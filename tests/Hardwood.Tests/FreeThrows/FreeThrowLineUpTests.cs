using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.FreeThrows;

/// <summary>Run 566 (Danny, Dec 27: "send them to proper locations"): where the ten stand for a free throw, measured on whole games as they are drawn.</summary>
public class FreeThrowLineUpTests
{
    private readonly ITestOutputHelper _out;
    public FreeThrowLineUpTests(ITestOutputHelper output) => _out = output;

    /// <summary>What the picture shows as the ball leaves the shooter's hands, over all the free throws of a game.</summary>
    private sealed class Tally
    {
        public int Throws, OnMarks, Inside, NearArc, Moving, OneSided, Early; public double Shooter, LineUp, Longest; public int Trips; public readonly List<string> Odd = new(); public int Rewritten, Boards, Wrong, Empty, Crash, Boxed; public double Idle, Off, WorstOff, Enter = 9, Follows = 9;
        public override string ToString() => FormattableString.Invariant(
            $"{Throws} free throws, {Trips} trips: on the marks {OnMarks / (double)Throws:0.00}, inside the lane or circle {Inside / (double)Throws:0.00}, between the lane and the arc {NearArc / (double)Throws:0.00}, moving {Moving / (double)Throws:0.00}, all on one side {OneSided}, in early {Early}, shooter off his spot {Shooter / Throws:0.00} ft; line-up {LineUp / Trips:0.0} s, longest {Longest:0.0}, still for {Idle / Trips:0.0} s before the shot, written again {Rewritten}, {Empty} with no time left; {Boards} rebounds, the man {Off / Math.Max(1, Boards):0.0} ft from the ball as he takes it, worst {WorstOff:0.0}; boxed out {Boxed} of {Crash}; first man over the lane line {Enter:0.00} s after the release");
    }

    private static Tally Measure(int seed, Rules rules)
    {
        var s = new Tally(); double half = rules.Periods == 2 ? 6 : 8;
        MovementProbe.Play(seed, c =>
        {
            foreach (var a in c.Actions.Where(a => a.Tag == "line-up"))
            { double took = c.Ball.First(b => b.FreeThrow && b.T0 > a.T).T0 - a.T; s.Trips++; s.LineUp += took; s.Longest = Math.Max(s.Longest, took); s.Rewritten += c.LineUpWaits.Count > 0 ? 1 : 0;
                double up = c.Ball.First(b => b.FreeThrow && b.T0 > a.T).T0, still = up; while (still > a.T && Enumerable.Range(0, 10).All(i => c.PositionOf(i, still).DistanceTo(c.PositionOf(i, up)) < 0.3)) still -= 0.05; s.Idle += up - still; }
            for (int n = 1; n < c.Moments.Count; n++)
                if (c.Moments[n].E.Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound && c.Moments[n - 1].E.Kind == PlayKind.FreeThrow)
                {
                    double rim = c.Moments[n - 1].T; int r = Array.IndexOf(c.Players, c.Moments[n].E.Actor);
                    double off = c.PositionOf(r, rim + 0.5).DistanceTo(c.Sample(rim + 0.5).Ball); s.Boards++; s.Off += off; s.WorstOff = Math.Max(s.WorstOff, off);
                    var hoop = c.Ball.First(b => b.FreeThrow).Dest; int side = c.Ball.First(b => b.FreeThrow).Holder / 5; var f = c.Sample(rim + 0.8);
                    foreach (int m in Enumerable.Range(side * 5, 5).Where(m => m != r && f.Players[m].DistanceTo(hoop) < 14))
                    {
                        s.Crash++;
                        if (Enumerable.Range(5 - side * 5, 5).Any(d => f.Players[d].DistanceTo(hoop) < f.Players[m].DistanceTo(hoop) && f.Players[d].DistanceTo(f.Players[m]) < 6)) s.Boxed++;
                    }
                    for (int i = 0; i < 10; i++) for (double t = rim - 1; t < rim + 1; t += 0.05)
                        if (c.PositionOf(i, t) is var p && Math.Abs(p.Y - 25) < half && Math.Abs(p.X - c.Ball.First(b => b.FreeThrow).Dest.X) < 13.75) { if (i == Array.IndexOf(c.Players, c.Moments[n - 1].E.Actor)) s.Follows = Math.Min(s.Follows, t - rim); else s.Enter = Math.Min(s.Enter, t - rim + 1); break; }
                }
            foreach (var b in c.Ball.Where(b => b.FreeThrow))
            {
                double bx = b.Dest.X, o = bx > 47 ? -1 : 1; s.Throws++; int left = 0, right = 0;
                double Out(Spot p) => (p.X - bx) * o + 5.25;   // from the baseline
                bool In(Spot p) => Math.Abs(p.Y - 25) < half - 0.1 && Out(p) < 19 || p.DistanceTo(new Spot(bx + o * 13.75, 25)) < 6;
                for (int i = 0; i < 10; i++)
                {
                    var p = c.PositionOf(i, b.T0);
                    if (i == b.Holder) { s.Shooter += p.DistanceTo(new Spot(bx + o * 15, 25)); continue; }
                    double side = Math.Abs(p.Y - 25) - half;
                    bool mark = side is >= -0.1 and < 2.5 && Out(p) is > 7 and < 17.5;
                    if (mark) { s.OnMarks++; if (p.Y < 25) left++; else right++; }
                    else if (In(p)) s.Inside++;
                    else if (p.DistanceTo(new Spot(bx, 25)) < 23.75) s.NearArc++;
                    double v = c.PositionOf(i, b.T0 - 0.1).DistanceTo(p) / 0.1;
                    if (v > 1) { s.Moving++; if (s.Odd.Count < 12) s.Odd.Add(FormattableString.Invariant($"trip {c.Input.Index} slot {i} {v:0.0} ft/s at {Out(p):0.0},{p.Y:0.0}, {string.Join(" ", c.Input.Events.Select(e => e.Kind))}")); }
                    for (double t = b.T0 - 0.8; t < b.T0; t += 0.1) if (!mark && In(c.PositionOf(i, t)) || mark && In(c.PositionOf(i, t))) { s.Early++; if (s.Odd.Count < 12) s.Odd.Add($"trip {c.Input.Index} slot {i} early at {t - b.T0:0.0}"); break; }
                }
                // Three defenders and two attackers on the lane (college: four and two), a defender nearest the basket on each side and an attacker next to him; nobody when time is up.
                bool over = c.ClockAt(b.T0) <= 0.01 && !c.Moments.Any(m => m.T > b.T0 && m.E.Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound);
                var lane = Enumerable.Range(0, 10).Where(i => i != b.Holder && c.PositionOf(i, b.T0) is var p && Math.Abs(p.Y - 25) - half < 2.5 && Out(p) < 17.5).ToList();
                int off = b.Holder / 5;
                string Side(bool low) => string.Concat(lane.Where(i => c.PositionOf(i, b.T0).Y < 25 == low).OrderBy(i => Out(c.PositionOf(i, b.T0))).Select(i => i / 5 == off ? 'O' : 'D'));
                string l = Side(true), r = Side(false);
                bool right5 = rules.Periods == 2 ? l == "DOD" && r == "DOD" : l == "DOD" && r == "DO" || l == "DO" && r == "DOD";
                if (over) s.Empty++;
                if (over ? lane.Count > 0 : !right5) { s.Wrong++; s.Odd.Add($"trip {c.Input.Index}: {l} and {r}"); }
                if (left + right > 1 && (left == 0 || right == 0)) s.OneSided++;
            }
        }, stoppages: true, rules: rules);
        return s;
    }

    [Theory]
    [InlineData(3, "nba")] [InlineData(4, "nba")] [InlineData(6, "nba")] [InlineData(3, "fiba")] [InlineData(3, "college")] [InlineData(5, "college")]
    // (Two men who met on the way round; a man off early for a later block.)
    [InlineData(10, "fiba")] [InlineData(14, "college")] [InlineData(25, "college")]
    public void Everyone_is_in_his_place_before_the_shot(int seed, string rules)
    {
        var s = Measure(seed, rules == "nba" ? Rules.Nba : rules == "fiba" ? Rules.Fiba : Rules.College);
        _out.WriteLine($"{rules} {seed}: {s}"); foreach (var x in s.Odd) _out.WriteLine(x);
        Assert.True(s.Throws > 10);
        Assert.Equal((0, 0, 0, 0, 0), (s.Wrong, s.Inside, s.NearArc, s.Moving, s.OneSided));
        Assert.True(s.Shooter / s.Throws < 0.5);
        // Nobody on the lane goes before it has left his hands, and the man who gets it is there as it comes down.
        Assert.True(s.Enter > 0.1 && s.Follows > -0.01 && s.WorstOff < 3, $"{s.Enter:0.00} s, the shooter {s.Follows:0.00} s after the rim, {s.WorstOff:0.0} ft");
        // They walk or jog there, and the game doesn't stand still for it.
        Assert.True(s.LineUp / s.Trips < 6.5 && s.Longest < 12, $"{s.LineUp / s.Trips:0.0} s, {s.Longest:0.0} s");
    }
}
