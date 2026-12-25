using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// L2 (run 475, USA depth plan; the critic's K81): named derbies on the night. Clubs in one city or metro (and, at tiers 3–5,
/// in one state) start as rivals (<see cref="RivalryFloor"/>); the studio, the voice, the floor's crowd, the weekly message,
/// the Schedule and the Team page all name the derby and your record in it. Reads the save only; no random numbers.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>"You lead the Milwaukee derby 3-2", "They lead it 2-1", "level at 2-2", or null before a meeting in your time
    /// here. Counts your games against them since your career began (<see cref="HeadToHead"/>), tonight not included.</summary>
    public string? DerbyRecordLine(Team opponent, Derby d)
    {
        var h = HeadToHead(opponent);
        if (h.Games == 0) return null;
        return h.Wins > h.Losses ? $"You lead {d.Name} {h.Wins}-{h.Losses}" : h.Wins < h.Losses ? $"{Cap(The(opponent, HumanTeam))} lead {d.Name} {h.Losses}-{h.Wins}"
            : $"{Cap(d.Name)} is level at {h.Wins}-{h.Losses}";
    }

    /// <summary>The commentator's lines before the tip of a derby your club plays (2 lines), or none.</summary>
    public List<string> DerbyTip(Team home, Team away)
    {
        var lines = new List<string>();
        if (!Employed || (home != HumanTeam && away != HumanTeam) || DerbyOf(home, away) is not { } d) return lines;
        var opp = home == HumanTeam ? away : home;
        lines.Add(d.SameCity ? $"It's {d.Name} tonight. {Cap(The(away, home))} have come across town, and this place is split down the middle."
            : d.SameMetro ? $"It's {d.Name} tonight. {Cap(The(away, home))} have made the short trip, and they've brought plenty of their own."
            : d.Abroad ? $"It's {d.Name} tonight, the biggest rivalry these two clubs have, and nobody here has forgotten the last one."
            : $"It's {d.Name} tonight: two clubs from one state, and the bragging rights go home with the winner.");
        var h = HeadToHead(opp);
        lines.Add(h.Games == 0 ? $"The first derby of this coach's time with {The(HumanTeam, opp)}. Nobody here needs telling what it means."
            : $"{Cap(The(HumanTeam, opp))} are {h.Wins}-{h.Losses} against {The(opp, HumanTeam)} in this coach's time here"
              + (h.LastDate != null ? $", and {(h.LastUs > h.LastThem ? The(HumanTeam, opp) : The(opp, HumanTeam))} took the last one, {Math.Max(h.LastUs, h.LastThem)}-{Math.Min(h.LastUs, h.LastThem)}." : "."));
        return lines;
    }

    /// <summary>The commentator's line as the second half of a derby starts, or null.</summary>
    public string? DerbySecondHalf(Team home, Team away, int homePts, int awayPts)
    {
        if (!Employed || (home != HumanTeam && away != HumanTeam) || DerbyOf(home, away) is not { } d) return null;
        if (homePts == awayPts) return $"Level at {homePts} in {d.Name}. Twenty-four minutes for the bragging rights.";
        var (lead, by) = homePts > awayPts ? (home, homePts - awayPts) : (away, awayPts - homePts);
        return $"The second half of {d.Name}, and {The(lead, lead == home ? away : home)} lead by {by}. Nobody in this building is sitting down.";
    }

    /// <summary>Tonight's derby title for the result call and the score bug ("Milwaukee derby"), or null.</summary>
    public string? DerbyTitle(Team home, Team away) => !InCollege ? DerbyOf(home, away)?.Title : null;

    /// <summary>The weekly message's note on a derby result ("won the Milwaukee derby"), or "".</summary>
    private string DerbyResultNote(Team opponent, bool won) =>
        !InCollege && DerbyOf(HumanTeam, opponent) is { } d ? $" · {(won ? "Won" : "Lost")} {d.Name}" : "";

    /// <summary>The Team page's derby line for <paramref name="club"/>: its derbies in its league, and your record in yours.</summary>
    public List<(string Label, string Value)> DerbyLines(Team club)
    {
        var lines = new List<(string, string)>();
        if (IsCollegeProgram(club)) return lines;
        var mates = (League.Teams.Contains(club) ? League.Teams : World.LeagueOf(club)?.Clubs ?? new List<Team>()).Where(t => t != club);
        foreach (var other in mates)
        {
            if (DerbyOf(club, other) is not { } d) continue;
            string you = Employed && (other == HumanTeam || club == HumanTeam) && HeadToHead(club == HumanTeam ? other : club) is { Games: > 0 } h
                ? $" · you {h.Wins}-{h.Losses}" : "";
            lines.Add(("Derby", $"{d.Title} v {other.FullName}{you}"));
        }
        return lines;
    }
}
