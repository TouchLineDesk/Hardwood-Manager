using Hardwood.Core.World;
using static Hardwood.Core.Season.PromotionRace;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>Run 476 (L3): the race stories fire when your league games left first reach these counts, while the race is live.</summary>
    internal static readonly int[] RaceMarks = { 10, 5, 1 };

    /// <summary>Run 476 (L3): Home shows the race once this many league games are left (and it's live).</summary>
    internal const int RaceCardFrom = 20;

    /// <summary>
    /// Run 476 (USA depth plan L3; K8): the promotion race tells itself. When your division games left first reach 10, 5 and 1,
    /// and the race is still open for first or for last, one Board message says where it stands, how far back or clear you are,
    /// what it takes (wins on your own, or the help you need), the games left against the club you're chasing, and where you'd
    /// end up if it ended today. Stateless, like <see cref="DivisionFateDay"/>: it fires on the day the count crosses a mark, so a
    /// cleared inbox doesn't bring it back. At most three a season, and none once the fate is settled (that message tells it).
    /// </summary>
    private void PromotionRaceDay()
    {
        if (!Employed || InCollege || InNabl || HumanLeague is not { } c || !UsaPyramid.IsNational(c.Key)) return;
        var now = PromotionRace.Of(c, HumanTeam, Today);
        var before = PromotionRace.Of(c, HumanTeam, Today.AddDays(-1));
        if (!Worth(now) || before == null) return;
        int mark = RaceMarks.FirstOrDefault(m => now!.Me.Left <= m && before.Me.Left > m, -1);
        if (mark < 0) return;
        var (title, body) = RaceStory(now!, Today);
        Post(title, body, "Board");
    }

    /// <summary>Run 476 (L3): a race worth a story or the card: open, and you're within half your games left of first or of last
    /// (a club 15 back with 10 to play is alive on paper, not in a race).</summary>
    internal static bool Worth(PromotionRace.State? r)
    {
        if (!Live(r)) return false;
        double reach = Math.Max(1, r!.Me.Left / 2.0);
        return r.UpAlive && (r.First || r.Back <= reach) || r.DownAlive && (r.Bottom || r.AboveLast <= reach);
    }

    /// <summary>Run 476 (L3): which halves of the race are worth telling: the open one, or both when they're within two games.</summary>
    private static (bool Up, bool Down) RaceHalves(PromotionRace.State r) =>
        (r.UpAlive && !r.Bottom && (!r.DownAlive || r.First || r.Back <= r.AboveLast + 2),
         r.DownAlive && (!r.UpAlive || r.Bottom || r.AboveLast <= r.Back + 2));

    /// <summary>Run 476 (L3): the race story's words for a day (title and body).</summary>
    internal (string Title, string Body) RaceStory(PromotionRace.State r, DateOnly asOf)
    {
        int left = r.Me.Left;
        bool playoff = r.Comp.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2();
        string up = playoff ? "the promotion playoff" : "promotion";
        string head = left == 1 ? "Final night" : left <= 5 ? $"{NumberWord(left)} to go" : $"{left} games left";
        var (tellUp, tellDown) = RaceHalves(r);
        bool upFirst = tellUp && (!tellDown || r.First || r.Back <= r.AboveLast);
        string where = upFirst
            ? r.First ? (r.Back < 0 ? $"top of the {r.Division} by {Games(-r.Back)}" : $"level at the top of the {r.Division}") : r.Back <= 0 ? $"level with the top of the {r.Division}" : $"{Games(r.Back)} back in the {r.Division}"
            : r.Bottom ? $"bottom of the {r.Division}"
            : r.AboveLast <= 0 ? $"level with the bottom of the {r.Division}" : $"{Games(r.AboveLast)} clear of the bottom";
        string kind = upFirst ? "The promotion race" : "The relegation fight";
        string title = $"{kind}: {where}, {head.ToLowerInvariant()}";
        if (left == 1) title = $"{kind}: it comes down to the final night";

        var lines = new List<string>();
        string record = $"{r.Me.W}-{r.Me.L} with {Games(left)} left";
        lines.Add($"{record}, {AwardsEngine.Ordinal(r.Place)} of {r.Order.Count} in the {r.Division} division.");
        if (upFirst) lines.Add(UpLine(r, up, asOf));
        if (tellDown) lines.Add(DownLine(r, asOf));
        if (tellUp && !upFirst) lines.Add(UpLine(r, up, asOf));
        lines.Add($"If it ended today, {IfEndedWords(r, playoff)}.");
        if (left == 1) lines.Add("Level on wins goes to point difference, so every basket counts.");
        return (title, string.Join("\n\n", lines));
    }

    /// <summary>H900 (run 564): "3 games back of the Knicks", or level with them. Point difference is named only when it decides: the same
    /// wins and losses (at 24-14 against 25-15 the games are level and the win share isn't).</summary>
    internal static string BackOf(PromotionRace.State r, string leader) => r.Back > 0 ? $"{Games(r.Back)} back of {leader}"
        : $"level with {leader}" + (r.Me.W == r.Leader.W && r.Me.L == r.Leader.L ? ", behind on point difference" : " on games");

    private string UpLine(PromotionRace.State r, string up, DateOnly asOf)
    {
        int left = r.Me.Left;
        var chief = r.Chief;
        string standing = r.First
            ? r.Back < 0 ? $"You lead {r.Order[1].Team.FullName} by {Games(-r.Back)}." : $"You're level at the top with {r.Order[1].Team.FullName}."
            : r.Back <= 0 ? $"You're {BackOf(r, r.Leader.Team.FullName)}."   // H900 (run 564): "0 games behind"
            : $"You're {Games(r.Back)} behind {r.Leader.Team.FullName}.";
        if (!r.EvenSchedule) return $"{standing} First place earns {up}.";
        int k = r.WinsToClinch;
        string need;
        if (k <= left)
            need = left == 1 ? $"Win and first place is yours, whatever anyone else does: that's {up}."
                : k == left ? $"Win all {left} and first place is yours, whatever anyone else does: that's {up}."
                : $"Win {k} of your last {left} and first place is yours, whatever anyone else does: that's {up}.";
        else
        {
            // Review (run 476): if you win out, your games against a rival are its losses; who else has to slip, and by how much.
            var helpers = r.Order.Where(o => o != r.Me)
                .Select(o => (o, other: o.Left - r.HeadToHeadLeft(o.Team, asOf)))
                .Select(x => (x.o, x.other, n: x.o.W + x.other - r.Me.MaxWins + 1)).Where(x => x.n > 0).ToList();
            if (helpers.Count == 0)
                need = $"Win {(left == 1 ? "tonight" : $"all {left}")} and first place is yours: your games against the clubs ahead decide it. That's {up}.";
            else if (helpers.All(h => h.other <= 0 && h.n == 1))
                need = $"Win {(left == 1 ? "tonight" : $"all {left}")} and the best you can do is draw level on wins with {string.Join(" and ", helpers.Select(h => h.o.Team.FullName))}: point difference decides.";
            else
                need = $"Winning out isn't enough on its own: you also need {string.Join(" and ", helpers.Take(2).Select(Help))}"
                    + (helpers.Count > 2 ? ", and others to slip" : "") + ".";
        }
        int h2h = r.HeadToHeadLeft(r.First ? chief.Team : r.Leader.Team, asOf);
        string meet = h2h > 0 ? $" {(h2h == 1 ? "One" : NumberWord(h2h))} of your games left {(h2h == 1 ? "is" : "are")} against {(r.First ? chief : r.Leader).Team.FullName}." : "";
        return $"{standing} {need}{meet}";
    }

    /// <summary>Review (run 476): when winning out alone isn't enough to stay up: winning out makes your games against them their
    /// losses, so the club with the fewest wins in reach after that is the one that must slip.</summary>
    private static string SafetyHelp(PromotionRace.State r, DateOnly asOf)
    {
        var best = r.Order.Where(o => o != r.Me)
            .Select(o => (o, other: o.Left - r.HeadToHeadLeft(o.Team, asOf)))
            .Select(x => (x.o, x.other, n: x.o.W + x.other - r.Me.MaxWins + 1)).OrderBy(x => x.n).First();
        string winOut = r.Me.Left == 1 ? "Win tonight" : $"Win all {r.Me.Left}";
        return best.n <= 0 ? $"{winOut} and you're safe: your games against {best.o.Team.FullName} decide it."
            : best.other <= 0 && best.n == 1 ? $"{winOut} and the best you can do is draw level on wins with {best.o.Team.FullName}: point difference decides."
            : $"Winning out isn't enough on its own: you also need {Help(best)}.";
    }

    /// <summary>Review (run 476): the help one club must give: losses among its games not against you, or a tie at best.</summary>
    private static string Help((PromotionRace.Club o, int other, int n) h)
    {
        string name = h.o.Team.FullName;
        string all = h.other == 1 ? "their other game" : $"all {h.other} of their other games";
        if (h.other <= 0) return $"to finish level on wins with {name}, with point difference deciding";
        if (h.n > h.other) return $"{name} to lose {all}, for a tie on wins that point difference decides";
        return h.n == h.other ? $"{name} to lose {all}" : $"{name} to lose {h.n} of their other {h.other}";
    }

    private string DownLine(PromotionRace.State r, DateOnly asOf)
    {
        int left = r.Me.Left;
        var floor = r.Floor;
        string standing = r.Bottom
            ? r.AboveLast == 0 ? $"You're bottom, level on record with {r.Order[^2].Team.FullName} but behind on point difference, and last goes down."
              : $"You're bottom, {Games(-r.AboveLast)} behind {r.Order[^2].Team.FullName}, and last goes down."
            : r.AboveLast <= 0 ? $"You're level with {r.Last.Team.FullName} at the bottom, and last goes down."
            : $"You're {Games(r.AboveLast)} clear of {r.Last.Team.FullName} at the bottom, and last goes down.";
        if (!r.EvenSchedule) return standing;
        int k = r.WinsToSafety;
        string need = k <= left
            ? left == 1 ? "Win and you're safe, whatever happens below."
              : $"Win {k} more and you're safe, whatever happens below."
            : SafetyHelp(r, asOf);
        int h2h = r.HeadToHeadLeft(floor.Team, asOf);
        string meet = h2h > 0 ? $" {(h2h == 1 ? "One" : NumberWord(h2h))} of your games left {(h2h == 1 ? "is" : "are")} against {floor.Team.FullName}." : "";
        return $"{standing} {need}{meet}";
    }

    private string IfEndedWords(PromotionRace.State r, bool playoff, bool who = true) => (who ? $"{HumanTeam.FullName} " : "you'd ") + IfItEndedToday(r) switch
    {
        UsaPyramid.Fate.Up when playoff => "win the division and play the promotion playoff",
        UsaPyramid.Fate.Up => $"go up to {TierNameAbove(r.Comp)}",
        UsaPyramid.Fate.Down => $"go down to {TierNameBelow(r.Comp)}",
        _ => $"stay in {The(r.Comp.Profile.Name)}",
    };

    /// <summary>Run 476 (L3): Home's one-line race card, or "" when there's no live race or more than 20 games are left.</summary>
    public string RaceCard()
    {
        if (!Employed || InCollege || InNabl || HumanLeague is not { } c) return "";
        var r = PromotionRace.Of(c, HumanTeam, Today);
        if (!Worth(r) || r!.Me.Left > RaceCardFrom || r.Me.Left == 0) return "";
        bool playoff = c.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2();
        var bits = new List<string>();
        var (tellUp, tellDown) = RaceHalves(r);
        bool upFirst = tellUp && (!tellDown || r.First || r.Back <= r.AboveLast);
        string upBit = r.First ? r.Back < 0 ? $"top by {Games(-r.Back)}" : "level at the top" : BackOf(r, r.Leader.Team.FullName);
        string downBit = r.Bottom ? r.AboveLast == 0 ? $"bottom on point difference, level with {r.Order[^2].Team.FullName}" : $"bottom, {Games(-r.AboveLast)} behind {r.Order[^2].Team.FullName}"
            : r.AboveLast <= 0 ? "level with the bottom" : $"{Games(r.AboveLast)} clear of the bottom";
        if (upFirst) bits.Add(upBit);
        if (tellDown) bits.Add(downBit);
        if (tellUp && !upFirst) bits.Add(upBit);
        if (r.EvenSchedule && upFirst && r.WinsToClinch <= r.Me.Left) bits.Add($"{r.WinsToClinch} win{(r.WinsToClinch == 1 ? "" : "s")} clinches first");
        else if (r.EvenSchedule && tellDown && r.WinsToSafety <= r.Me.Left) bits.Add($"{r.WinsToSafety} win{(r.WinsToSafety == 1 ? "" : "s")} makes you safe");
        return $"{(upFirst ? "The race" : "The fight")}: {string.Join(" · ", bits)} · {Games(r.Me.Left)} left · if it ended today, {IfEndedWords(r, playoff, who: false)}";
    }

    private string TierNameAbove(WorldCompetition c)
    {
        string? Name(string key) => World.Competitions.FirstOrDefault(x => x.Key == key)?.Profile.Name;
        return c.Key switch { UsaPyramid.Tier2 => "the " + Hardwood.Core.Names.Brand.Top, UsaPyramid.Tier3 => The(Name(UsaPyramid.Tier2)), UsaPyramid.Tier4 => The(Name(UsaPyramid.Tier3)), _ => The(Name(UsaPyramid.Tier4)) } ?? "the tier above";
    }

    private string TierNameBelow(WorldCompetition c)
    {
        string? Name(string key) => World.Competitions.FirstOrDefault(x => x.Key == key)?.Profile.Name;
        return c.Key switch { UsaPyramid.Tier2 => The(Name(UsaPyramid.Tier3)), UsaPyramid.Tier3 => The(Name(UsaPyramid.Tier4)), _ => The(Name(UsaPyramid.Tier5)) } ?? "the tier below";
    }

    /// <summary>A league's name in a sentence: "the American Basketball Association" (the NBA G League keeps its own "the").</summary>
    private static string? The(string? name) => name == null ? null : name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name : "the " + name;

    /// <summary>Review (run 476): the studio's last-night sentence, for the half of the race that matters most.</summary>
    internal string FinalNightNeed(PromotionRace.State r)
    {
        if (!r.EvenSchedule) return "";
        var (tellUp, tellDown) = RaceHalves(r);
        bool upFirst = tellUp && (!tellDown || r.First || r.Back <= r.AboveLast);
        int Best(PromotionRace.Club o) => o.W + o.Left - r.HeadToHeadLeft(o.Team, Today);
        var others = r.Order.Where(o => o != r.Me).ToList();
        if (upFirst) return others.All(o => Best(o) < r.Me.MaxWins) ? "A win settles it." : "A win isn't enough on its own: they need help from elsewhere.";
        if (tellDown) return others.Any(o => Best(o) < r.Me.MaxWins) ? "A win keeps them up." : "A win isn't enough on its own: they need help from elsewhere.";
        return "";
    }

    private static string NumberWord(int n) => n switch { 2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", 9 => "Nine", _ => n.ToString() };
}
