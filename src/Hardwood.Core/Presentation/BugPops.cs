using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>What a score-bug pop-up is about, in the order a busier one replaces a quieter one.</summary>
public enum BugPopKind { Three = 1, Stat = 2, Run = 3, Milestone = 4 }

/// <summary>One pop-up under the score bug: whose it is (home or away, for the team colour), a kicker in gold ("THREE",
/// "10-0 RUN", "MILESTONE"), the headline (a name or the run) and the line under it.</summary>
public sealed record BugPop(BugPopKind Kind, bool Home, string Kicker, string Head, string Sub)
{
    public int Priority => (int)Kind;
    /// <summary>Visual run V18: the career step passed, when that is what it tells.</summary>
    public Season.CareerMark? Mark { get; init; }
}

/// <summary>
/// Broadcast package item (3), game night part 2 (run 514, `danny-broadcast-graphics-dec22`): the in-game score bug's
/// pop-ups, as drawn on the art-direction canvas: a player's line when he reaches 20, a run (8-0, then every 4 more), a made
/// three with his night from deep, and the milestones (30 and 40 points, a triple-double, a career mark in reach tonight).
/// Read from the plays and the box score the engine already kept; pure and read-only, like <see cref="GameCalls"/>: it never
/// touches the engine or its random stream. One pop-up a possession at most, the most important.
/// </summary>
public sealed class BugPops
{
    private readonly HashSet<(Player, string)> _said = new();
    private int _runSide, _runPoints, _runShown;

    /// <summary>The career steps in reach tonight (<see cref="Season.CareerWatch"/>); passing one is a milestone pop-up.</summary>
    public IReadOnlyList<Season.CareerMark> Watch { get; set; } = Array.Empty<Season.CareerMark>();

    /// <summary>The pop-up for one possession just played, or null.</summary>
    public BugPop? For(IReadOnlyList<PlayEvent> events, TeamBox home, TeamBox away, int startHome, int startAway)
    {
        // Each candidate carries what it would mark as said; only the one shown is marked (review), so a 20-point line that
        // loses to a run on the same trip can still show the next time he scores.
        var pops = new List<(BugPop Pop, Player? Who, string[] Keys)>();
        var names = CallNames.For(home.Lines.Concat(away.Lines).Select(l => l.Player));
        int hs = startHome, aw = startAway;
        var involved = new HashSet<Player>(ReferenceEqualityComparer.Instance);
        PlayEvent? lastThree = null;
        foreach (var e in events)
        {
            if (e.Actor != null) involved.Add(e.Actor);
            if (e.Other != null) involved.Add(e.Other);
            int dh = e.HomeScore - hs, da = e.AwayScore - aw;
            if (dh <= 0 && da <= 0) continue;
            hs = e.HomeScore; aw = e.AwayScore;
            int side = dh > 0 ? 1 : -1, pts = dh > 0 ? dh : da;
            if (side == _runSide) _runPoints += pts;
            else { _runSide = side; _runPoints = pts; _runShown = 0; }
            if (e.Kind == PlayKind.Shot && e.Made && e.Zone.IsThree() && e.Actor != null) lastThree = e;
        }
        int step = _runPoints < GameCalls.FirstRun ? 0 : GameCalls.FirstRun + (_runPoints - GameCalls.FirstRun) / GameCalls.RunStep * GameCalls.RunStep;
        if (step > _runShown)
        {
            _runShown = step;
            var box = _runSide > 0 ? home : away;
            pops.Add((new BugPop(BugPopKind.Run, _runSide > 0, $"{_runPoints}-0 RUN", ClubNames.Call(box.Team, (box == home ? away : home).Team).ToUpperInvariant(), $"{_runPoints} unanswered · {Score(home, away, hs, aw)}"), null, Array.Empty<string>()));
        }

        foreach (var (box, isHome) in new[] { (home, true), (away, false) })
            foreach (var line in box.Lines)
            {
                if (!involved.Contains(line.Player)) continue;
                string who = names.Of(line.Player).ToUpperInvariant();
                foreach (var m in Watch)
                {
                    if (m.PlayerId != line.Player.Id || m.Stat == "games") continue;
                    int tonight = m.Stat switch { "points" => line.Points, "rebounds" => line.Rebounds, _ => line.Assists };
                    if (tonight >= m.Need && !Said(line.Player, $"career-{m.Stat}"))
                        pops.Add((new BugPop(BugPopKind.Milestone, isHome, "MILESTONE", $"{m.Threshold:N0} {(m.Lower ? m.Stat.ToUpperInvariant() : $"CAREER {m.Stat.ToUpperInvariant()}")}", $"{line.Player.Name}{(m.Lower ? $" · {m.Where}" : "")}") { Mark = m }, line.Player, new[] { $"career-{m.Stat}" }));
                }
                int tens = (line.Points >= 10 ? 1 : 0) + (line.Rebounds >= 10 ? 1 : 0) + (line.Assists >= 10 ? 1 : 0) + (line.Blocks >= 10 ? 1 : 0) + (line.Steals >= 10 ? 1 : 0);
                if (tens >= 3 && !Said(line.Player, "triple"))
                    pops.Add((new BugPop(BugPopKind.Milestone, isHome, "TRIPLE-DOUBLE", who, Line(line)), line.Player, new[] { "triple", "double" }));
                bool big = false;
                foreach (int mark in new[] { 40, 30 })
                    if (line.Points >= mark && !Said(line.Player, $"pts{mark}"))
                    {
                        pops.Add((new BugPop(BugPopKind.Milestone, isHome, $"{mark}-POINT NIGHT", who, Line(line)), line.Player, new[] { "pts40", "pts30", "pts20" }.Where(k => int.Parse(k[3..]) <= mark).ToArray()));
                        big = true;
                        break;
                    }
                if (!big && line.Points >= 20 && !Said(line.Player, "pts20"))
                    pops.Add((new BugPop(BugPopKind.Stat, isHome, "PLAYER STAT", who, Line(line)), line.Player, new[] { "pts20" }));
                else if (!big && tens == 2 && !Said(line.Player, "double"))
                    pops.Add((new BugPop(BugPopKind.Stat, isHome, "DOUBLE-DOUBLE", who, Line(line)), line.Player, new[] { "double" }));
            }

        if (lastThree is { Actor: { } shooter })
        {
            var box = lastThree.Home ? home : away;
            if (box.Lines.FirstOrDefault(l => l.Player == shooter) is { } l)
                pops.Add((new BugPop(BugPopKind.Three, lastThree.Home, "THREE", names.Of(shooter).ToUpperInvariant(),
                    $"{l.ThreePM} of {l.ThreePA} from deep tonight · {l.Points} {(l.Points == 1 ? "point" : "points")}"), null, Array.Empty<string>()));
        }
        if (pops.Count == 0) return null;
        var top = pops.OrderByDescending(p => p.Pop.Priority).First();
        if (top.Who != null) foreach (var k in top.Keys) _said.Add((top.Who, k));
        return top.Pop;
    }

    private bool Said(Player p, string what) => _said.Contains((p, what));

    /// <summary>"24 PTS · 9 REB · 6 AST · 9-15 FG".</summary>
    public static string Line(PlayerLine l)
    {
        var parts = new List<string> { $"{l.Points} PTS", $"{l.Rebounds} REB", $"{l.Assists} AST" };
        if (l.Blocks >= 5) parts.Add($"{l.Blocks} BLK");
        if (l.Steals >= 5) parts.Add($"{l.Steals} STL");
        parts.Add($"{l.FGM}-{l.FGA} FG");
        return string.Join(" · ", parts);
    }

    /// <summary>The score as the bug says it, leader first: "NYK 64, BOS 58" (or "64-64").</summary>
    public static string Score(TeamBox home, TeamBox away, int hs, int aw) =>
        hs == aw ? $"tied {hs}-{aw}" : hs > aw ? $"{home.Team.Abbreviation} {hs}, {away.Team.Abbreviation} {aw}" : $"{away.Team.Abbreviation} {aw}, {home.Team.Abbreviation} {hs}";
}
