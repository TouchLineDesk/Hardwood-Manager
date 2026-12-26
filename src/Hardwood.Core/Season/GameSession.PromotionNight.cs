using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 554 (K98, H850): the promotion playoff between the top league's last club and tier 2's division winner, told as what it is:
/// a place in the top league. The assistant, Home, the Board, the studio and the voice read it from here. Read only: nothing here
/// draws a random number or is saved.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>What the promotion playoff decides, for the voice: the league above ("the NBA"), the league below ("the NBA G League"),
    /// and whether the home side is the one trying to go up.</summary>
    public sealed record PromotionPrize(string Up, string Down, bool HomeFromBelow);

    /// <summary>Your promotion playoff while it is on.</summary>
    public sealed record PromotionTie(Team Opponent, bool FromBelow, int Ours, int Theirs, int Need, string Up, string Down)
    {
        public int Game => Ours + Theirs + 1;
        private string Best => FromBelow ? $"you go up to {Up}" : $"you stay in {Up}";
        private string Worst => FromBelow ? $"you stay in {Down}" : $"you go down to {Down}";

        /// <summary>"Game 1 of 3: win two and you stay in the NBA; lose two and you go down to the NBA G League."</summary>
        public string Stakes
        {
            get
            {
                bool canWin = Ours == Need - 1, canLose = Theirs == Need - 1;
                string score = Ours + Theirs == 0 ? "" : Ours == Theirs ? $", level at {Ours}-{Theirs}" : Ours > Theirs ? $", you lead {Ours}-{Theirs}" : $", you trail {Ours}-{Theirs}";
                string what = canWin && canLose ? $"win and {Best}; lose and {Worst}" : canWin ? $"win and {Best}" : canLose ? $"lose and {Worst}"
                    : $"win {Number(Need - Ours)} and {Best}; lose {Number(Need - Theirs)} and {Worst}";
                return $"Game {Game} of {Need * 2 - 1}{score}: {what}.";
            }
        }
        private static string Number(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture) };
    }

    private string Tier2Name => The(World.Competitions.FirstOrDefault(x => x.Key == UsaPyramid.Tier2)?.Profile.Name) ?? "the tier below";

    /// <summary>Your promotion playoff, from the day it is drawn to its last game; null otherwise.</summary>
    public PromotionTie? MyPromotionTie
    {
        get
        {
            if (!Employed || InCollege || ShowsLastSeason || UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is not { Complete: false } x) return null;
            bool below = x.HighId == HumanTeam.Id;
            if (World.FixtureTeam(below ? x.LowId : x.HighId) is not { } opp) return null;
            return new(opp, below, below ? x.HighWins : x.LowWins, below ? x.LowWins : x.HighWins, x.WinsNeeded, "the " + Hardwood.Core.Names.Brand.Top, Tier2Name);
        }
    }

    /// <summary>The season's goal still hangs on a promotion playoff, drawn or about to be: "win the promotion playoff and you stay in the
    /// NBA". Null when there is none to come.</summary>
    public string? PromotionStillOn => MyPromotionTie is { } t ? Decides(t.FromBelow)
        : !Employed || InCollege || ShowsLastSeason ? null
        : AwaitingPromotionPlayoff ? Decides(true) : Phase == SessionPhase.Postseason && PromotionPlayoffAhead ? Decides(false) : null;

    /// <summary>Where the owner's goal stands while the promotion playoff is still to be won, as the review will judge it: true when it is
    /// met already (first in the division is worth a playoff round), null when the playoff decides it, false when it is missed whatever happens
    /// (an NBA club that kept its place is no "make the playoffs" met; review of PR #649).</summary>
    public bool? GoalBeforePromotion => Job.Current is not { } e ? null
        : InNabl ? e.Survive ? null : false
        : e.Survive || !e.PromotionGoal && e.Goal <= Jobs.SeasonGoal.SecondRound ? true : null;

    /// <summary>The promotion is yours: a coach hired once his club's division was won (tiers 3 to 5) didn't win it.</summary>
    private bool PromotionIsYours => HumanLeague is { } c && (Job.HiredSeason != League.Season || c.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2()
        || UsaPyramid.DivisionFate(c, HumanTeam, Job.HiredOn) != UsaPyramid.Fate.Up);

    /// <summary>K98: <see cref="PromotedTo"/> when it counts as your honour.</summary>
    internal string? YourPromotion() => PromotedTo() is { } up && PromotionIsYours ? up : null;

    private static string Decides(bool below) => $"win the promotion playoff and you {(below ? "go up to" : "stay in")} the {Hardwood.Core.Names.Brand.Top}";

    /// <summary>The league your club has won promotion to this season ("the NBA"), from the night it is certain until the summer moves the
    /// clubs; null otherwise.</summary>
    public string? PromotedTo()
    {
        if (!Employed || InCollege || InNabl || ShowsLastSeason || HumanLeague is not { } c || !UsaPyramid.IsNational(c.Key)) return null;
        bool up = c.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2()
            ? UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: true } x && x.WinnerId == HumanTeam.Id
            : UsaPyramid.DivisionFate(c, HumanTeam, Today) == UsaPyramid.Fate.Up;
        return up ? TierNameAbove(c) : null;
    }

    /// <summary>How the message that tells a promotion begins, whatever the tier.</summary>
    public const string PromotedLead = "Promoted: up to ";

    /// <summary>K82 (run 554): what a finished series' score hides: a lead of 3-0 or 3-1 thrown away, or one overturned. Empty otherwise.</summary>
    internal static string SeriesTurn(IEnumerable<bool> won, int need)
    {
        if (need < 4) return "";
        int us = 0, them = 0, worstUs = 0, worstThem = 0;
        var games = won.ToList();
        foreach (bool w in games)
        {
            if (w) us++; else them++;
            if (us == need - 1 && them <= 1 && worstUs == 0) { worstUs = us; worstThem = them; }
            else if (them == need - 1 && us <= 1 && worstThem == 0) { worstUs = us; worstThem = them; }
        }
        if (us >= need && worstThem == need - 1) return $"You were {worstThem}-{worstUs} down.";
        return them >= need && worstUs == need - 1 ? $"You led it {worstUs}-{worstThem}." : "";
    }
}
