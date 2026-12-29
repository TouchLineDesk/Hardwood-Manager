using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Broadcast package item (3), game night part 2 (run 514): the scores ticker on the disc court. The day's other games in
/// your game's league, from the results the day already played (<paramref name="played"/>), shown at the same point as yours:
/// before your tip the matchups, after each of your periods their score at the end of that period (from the periods the engine
/// kept), and at your final their finals. Read only; nothing is invented for the screen.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The most games on the ticker.</summary>
    public const int CourtTickerMax = 8;

    /// <summary>The ticker's label and its items, or an empty list when no other game in the league is played today.</summary>
    /// <param name="periodsDone">The periods your game has finished (0 before the tip).</param>
    /// <param name="final">Your game is over: the others' finals.</param>
    public (string Label, List<string> Items) CourtTicker(Team home, Team away, IReadOnlyList<GameResult> played, int periodsDone, bool final)
    {
        string? key = TickerKey(home);
        var items = new List<string>();
        if (key == null) return ("", items);
        foreach (var r in OthersTonight(home, away, played).Take(CourtTickerMax)) items.Add(TickerItem(r, periodsDone, final));
        string label = key == "college" ? "AROUND COLLEGE" : InNabl && Phase == SessionPhase.Postseason && key == "nabl" ? "PLAYOFFS" : "AROUND THE LEAGUE";
        return (label, items);
    }

    /// <summary>The day's other games in the home side's league, in the order they were played.</summary>
    private IEnumerable<GameResult> OthersTonight(Team home, Team away, IReadOnlyList<GameResult> played) => TickerKey(home) is not { } key ? Enumerable.Empty<GameResult>()
        : played.Where(r => r.Home.Team != home && r.Away.Team != home && r.Home.Team != away && r.Away.Team != away && TickerKey(r.Home.Team) == key && TickerKey(r.Away.Team) == key);

    /// <summary>Visual run V19: the same games for the pixel arena's board, or null when there are none.</summary>
    public Presentation.NightScores? ScoresTonight(Team home, Team away, IReadOnlyList<GameResult> played) =>
        OthersTonight(home, away, played).ToList() is { Count: > 0 } others ? new(others) : null;

    /// <summary>One game at your game's point: "SAS at NOP", "SAS 31, NOP 28 · END Q1", "HALF: …", "FINAL: …".</summary>
    public static string TickerItem(GameResult r, int periodsDone, bool final)
    {
        string a = r.Away.Team.Abbreviation, h = r.Home.Team.Abbreviation;
        if (final || periodsDone >= r.Periods) return $"FINAL{(r.Overtimes > 0 ? "/OT" : "")}: {a} {r.Away.Points}, {h} {r.Home.Points}";
        if (periodsDone <= 0) return $"{a} at {h}";
        int n = Math.Min(periodsDone, Math.Min(r.Home.PointsByPeriod.Length, r.Away.PointsByPeriod.Length));
        if (n <= 0) return $"{a} at {h}";
        int hp = r.Home.PointsByPeriod.Take(n).Sum(), ap = r.Away.PointsByPeriod.Take(n).Sum();
        string when = n * 2 == r.Periods ? "HALF" : r.Periods == 2 ? $"END H{n}" : $"END Q{n}";
        return $"{when}: {a} {ap}, {h} {hp}";
    }

    /// <summary>Which league a club plays in, for the ticker: the NBA, a domestic league's key, or college.</summary>
    private string? TickerKey(Team t)
    {
        if (League.Teams.Contains(t)) return "nabl";
        if (World.LeagueOf(t) is { } c) return c.Key;
        if (World.College is { } col && col.Programs.Contains(t)) return "college";
        return null;
    }
}
