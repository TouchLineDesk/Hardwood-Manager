using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// K89 (run 532, critic #40): your proudest moments get a message of their own, told as yours, and a card on Home for a week.
/// Seen: Drake's coach was the national Coach of the Year and read it in the fourth line of a world story about somebody else;
/// his player's conference award came inside "This week: 4-0", and his conference title as a third-person headline.
/// <para>A story that would have come to the inbox anyway is rewritten, not added to, so the inbox stays about as full as it was.
/// Read only: nothing here draws a random number or adds a save field.</para>
/// </summary>
public sealed partial class GameSession
{
    /// <summary>How the two kinds of message begin (<see cref="IsProudMoment"/> finds them by it).</summary>
    public const string HonoursLead = "Honours: ", ChampionsLead = "Champions: ";

    /// <summary>How many days Home shows one.</summary>
    public const int ProudDays = 7;

    /// <summary>Whether a message tells one of your own honours or titles.</summary>
    public static bool IsProudMoment(InboxMessage m) => m.Category == "Awards"
        && (m.Title.StartsWith(HonoursLead, StringComparison.Ordinal) || m.Title.StartsWith(ChampionsLead, StringComparison.Ordinal));

    /// <summary>K82 (run 536): a message that tells a title you won (your league's, a continental cup's or March Madness), in the card's
    /// words ("we win the EuroLeague"), or null. The titles' own messages stay as they are; Home only had no card for them.</summary>
    public string? TitleWon(InboxMessage m)
    {
        if (!Employed) return null;
        string us = HumanTeam.FullName;
        if (InCollege) return m.Category == "World" && ($"{m.Title}. {m.Body}").Contains($"{us} win March Madness", StringComparison.Ordinal) ? "we win March Madness: national champions" : null;
        // K98 (run 554): a promotion, on the night it is certain.
        if (m.Category is "Board" or "Game" && m.Title.StartsWith(PromotedLead, StringComparison.Ordinal)) return $"we're going up to {m.Title[PromotedLead.Length..]}";
        if (m.Category == "League" && m.Title == $"{us} are champions") return $"we win the {Hardwood.Core.Names.Brand.TopShort} title";
        // K95 (run 546): the two US cups, in their own bulletins.
        foreach (string cup in new[] { NationalCup.Name, NbaCup.Name, Postseason.ThirdPlaceName })
            if (m.Category == "League" && m.Title == $"{us} win the {cup}") return $"we win the {Season.Postseason.InWords(cup)}";
        const string Lead = "You are the ", Tail = " champions.";
        string first = m.Body.Split('\n')[0];
        return m.Category == "Game" && first.StartsWith(Lead, StringComparison.Ordinal) && first.EndsWith(Tail, StringComparison.Ordinal) ? $"we win the {first[Lead.Length..^Tail.Length]}" : null;
    }

    /// <summary>H754 (run 536): how many of the picked men were hurt on All-Star day and who was called up for them. The ten starters
    /// stay for the board to reveal, so a hurt one isn't named here (only yours are, above).</summary>
    private string AllStarsOutLine(SeasonAwards a)
    {
        int n = a.AllStarsOut.Count;
        if (n == 0) return "";
        var called = a.AllStarsEast.Skip(12).Concat(a.AllStarsWest.Skip(12)).Select(id => AnyPlayer(id)?.Name).OfType<string>().ToList();
        return $"\n\n{(n == 1 ? "One of the players picked was hurt and sat" : $"{n} of the players picked were hurt and sat")} out."
            + (called.Count > 0 ? $" Called up: {string.Join(", ", called)}." : "");
    }

    /// <summary>H986 (run 595): your own man who would have been an All-Star but for the injury he already had when the teams were named.</summary>
    private static string PassedOverLine(IReadOnlyList<Player> men) => men.Count == 0 ? ""
        : $"\n\nYour {string.Join(", ", men.Select(p => p.Name))} would have been picked, but {(men.Count == 1 ? "was" : "were")} already out injured when the teams were named.";

    /// <summary>This week's at this job, newest first (empty when there are none, or once you have deleted them).</summary>
    public IReadOnlyList<InboxMessage> ProudMoments() => !Employed ? Array.Empty<InboxMessage>()
        : Inbox.Where(m => (IsProudMoment(m) || TitleWon(m) != null) && m.Date > Job.HiredOn && Today.DayNumber - m.Date.DayNumber is >= 0 and < ProudDays).OrderByDescending(m => m.Id).ToList();

    /// <summary>A college coach's story that is about him: his conference tournament won, or the national awards when one is his
    /// or his player's. True when it was told here (the world's version isn't posted as well).</summary>
    private bool TellAsYours(string title, string body)
    {
        if (!Employed || !InCollege || World.College is not { } c) return false;
        foreach (var (name, champ) in c.Season.EventWinners)
        {
            if (champ != HumanTeam.Id || !name.EndsWith(" tournament", StringComparison.Ordinal) || title != $"{HumanTeam.FullName} win the {name}") continue;
            var final = c.Season.Games.Where(g => g.Event == name && g.Played && g.WinnerId == champ).OrderBy(g => g.Round).LastOrDefault();
            string beat = final == null ? "We won it" : $"We beat {c.Program(final.HomeId == champ ? final.AwayId : final.HomeId)?.FullName ?? "them"} "
                + $"{Math.Max(final.HomePts!.Value, final.AwayPts!.Value)}-{Math.Min(final.HomePts!.Value, final.AwayPts!.Value)} in the final";
            var (w, l) = c.Record(HumanTeam.Id);
            Post($"{ChampionsLead}we win the {name}", $"{beat}. We're {w}-{l}, and the automatic bid is ours: we're going to March Madness.", "Awards");
            return true;
        }
        if (title.EndsWith(" is the National Player of the Year", StringComparison.Ordinal) && c.Awards.LastOrDefault(a => a.Year == c.Season.Year) is { } night)
            return TellNationalHonours(c, night, title, body);
        return false;
    }

    /// <summary>The national awards, the night one is yours or your player's: a message for each, the rest of the night under the
    /// first one posted.</summary>
    private bool TellNationalHonours(CollegeWorld c, CollegeAwards a, string title, string body)
    {
        var mine = new List<(int Id, int Order, string What)>();
        void Add(int? id, int order, string what) { if (id is { } i && a.ProgramOf.GetValueOrDefault(i) == HumanTeam.Id) mine.Add((i, order, what)); }
        Add(a.PlayerOfYearId, 0, "the National Player of the Year");
        Add(a.OutstandingId, 1, "the Final Four's Most Outstanding Player");
        Add(a.DefensiveId, 2, "the national Defensive Player of the Year");
        Add(a.FreshmanId, 3, "the national Freshman of the Year");
        for (int t = 0; t < a.AllAmerica.Count; t++)
            foreach (int id in a.AllAmerica[t]) Add(id, 4 + t, $"an All-American ({CollegeAwardsText.TeamName(t)})");
        bool coach = a.CoachProgramId == HumanTeam.Id && CoachingThisCollegeSeason;
        if (mine.Count == 0 && !coach) return false;
        string rest = $"\n\nThe rest of the night: {title}.\n{body}";
        if (mine.Count > 0)
        {
            var best = mine.OrderBy(x => x.Order).First();
            var lines = mine.GroupBy(x => x.Id).OrderBy(g => g.Min(x => x.Order))
                .Select(g => $"{a.NameOf(g.Key)} is {string.Join(", ", g.OrderBy(x => x.Order).Select(x => x.What))}.");
            Post($"{HonoursLead}{a.NameOf(best.Id)} is {best.What}", string.Join("\n", lines) + (coach ? "" : rest), "Awards");
        }
        if (coach)   // last, so it is the newest: Home leads with it
            Post($"{HonoursLead}you are the National Coach of the Year", $"{Coach.Name}, {HumanTeam.FullName}. {a.CoachNote}\nYour speech: {AwardsNight.Speech(Coach.Name, "Coach", a.Year, null)}{rest}", "Awards");
        return true;
    }

    /// <summary>K106 (run 578): your conference won, the night nobody can catch you any more (or the night the last of those level with you has played).
    /// Told once a season, before the field for March is out: a message of its own, and Home's card for a week.</summary>
    internal void TellLeagueTitle(CollegeWorld c)
    {
        int me = HumanTeam.Id;
        if (c.Season.LeagueTitleTold != 0 || c.Season.Selected || !CoachingThisCollegeSeason || MyConference is not { } conf) return;
        var won = c.ConferenceWinners(conf.Key);
        if (!won.Contains(me)) return;
        c.Season.LeagueTitleTold = me;
        var (w, l) = c.ConferenceRecord(me); var (aw, al) = c.Record(me);
        int left = c.GamesOf(me).Count(g => g.Stage == "Conference" && !g.Played);
        string tonight = c.GamesOf(me).LastOrDefault(g => g.Played) is { } last && last.Date == Today && last.WinnerId == me && last.Stage == "Conference"
            ? $"We beat {c.Program(last.HomeId == me ? last.AwayId : last.HomeId)?.FullName ?? "them"} {Math.Max(last.HomePts!.Value, last.AwayPts!.Value)}-{Math.Min(last.HomePts!.Value, last.AwayPts!.Value)}" : "";
        var level = won.Where(id => id != me).Select(id => c.Program(id)?.FullName).OfType<string>().ToList();
        string how = level.Count > 0 ? $"{(tonight.Length > 0 ? tonight + " and finish" : "We finish")} level at the top with {string.Join(" and ", level)}"
            : tonight.Length > 0 ? tonight + (left > 0 ? " and nobody can catch us now" : " and finish first") : left > 0 ? "Nobody can catch us now" : "We finish first";
        string body = $"{how}: {w}-{l} in the {conf.Short}{(left > 0 ? $", with {left} to play" : "")}. We're {aw}-{al} in all.";
        if (!c.Season.EventWinners.ContainsKey($"{conf.Short} tournament")) body += $" The automatic bid to March Madness goes to the winner of the {conf.Short} tournament.";
        Post($"{ChampionsLead}{(level.Count > 0 ? $"we share the {conf.Short} title" : $"we win the {conf.Short}")}", body, "Awards");
    }

    /// <summary>Your conference's honours when one of your players won an award (the Player, Defensive Player or Freshman of the
    /// Year): a message of its own, the day they are voted. True when it was told (it then isn't in the results message).</summary>
    private bool TellConferenceHonour()
    {
        if (!Employed || !InCollege || World.College is not { } c || MyConference is not { } conf) return false;
        if (c.HonoursOf(c.Season.Year, conf.Key) is not { Told: false } h) return false;
        var won = new[] { (Id: h.PlayerId, What: "Player of the Year"), (Id: h.DefensiveId, What: "Defensive Player of the Year"), (Id: h.FreshmanId, What: "Freshman of the Year") }
            .Where(x => x.Id is { } id && h.ProgramOf.GetValueOrDefault(id) == HumanTeam.Id).ToList();
        if (won.Count == 0) return false;
        h.Told = true;
        var first = won[0];
        string also = string.Concat(won.Skip(1).Select(x => x.Id == first.Id ? $" and {x.What}" : $" · {h.NameOf(x.Id!.Value)}: {x.What}"));
        Post($"{HonoursLead}{h.NameOf(first.Id!.Value)} is the {conf.Short} {first.What}{also}", ConferenceHonoursText(c, h, conf.Short), "Awards");
        return true;
    }

    /// <summary>The pros: your own Coach of the Year award, or a player of yours who won one of his league's awards.</summary>
    internal void TellProHonours(string league, bool coach, string coachNote, IReadOnlyList<(string Name, string What)> players)
    {
        if (!Employed || InCollege) return;
        if (players.Count > 0)
            Post($"{HonoursLead}{players[0].Name} is the {league}'s {players[0].What}", string.Join("\n", players.Select(x => $"{x.Name}: {x.What}.")) + "\nThe whole vote is in the awards message.", "Awards");
        if (coach) Post($"{HonoursLead}you are the {league}'s Coach of the Year", $"{Coach.Name}, {HumanTeam.FullName}. {coachNote}\nThe whole vote is in the awards message.", "Awards");
    }
}
