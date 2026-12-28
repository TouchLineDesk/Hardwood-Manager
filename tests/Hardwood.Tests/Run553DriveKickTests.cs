using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 553 (MV1, Danny's rules `danny-movement-rules-dec25`): the drive and kick-out. Every man has a job, every move a cause,
/// a great player stands out, nothing is drawn at random, and the picture matches how open the shot was.</summary>
public class Run553DriveKickTests
{
    private readonly ITestOutputHelper _out;
    public Run553DriveKickTests(ITestOutputHelper output) => _out = output;

    private static List<Choreography> Trips(params int[] seeds)
    {
        var l = new List<Choreography>();
        foreach (int s in seeds) { var (h, a) = DriveKickProbe.MadeUp(s); DriveKickProbe.Play(h, a, Rules.Nba, (ulong)s, c => { if (c.Plan != null) l.Add(c); }); }
        return l;
    }

    /// <summary>The half court as real tracking has it (`movement-stillness-2026-12-25`: median 3.9 ft/s off the ball, 20% standing,
    /// 3.1 of 5 moving, never all four still, defenders 0.28 s behind). Before run 553 on these games: 0.1, 86%, 0.55, 61%, 0.</summary>
    [Fact]
    public void The_five_move_like_the_tracking_data()
    {
        var s = DriveKickProbe.Season(new[] { 3, 7, 11, 14 });
        _out.WriteLine(s.ToString());
        Assert.True(s.Plays >= 40, $"{s.Plays} plays");
        Assert.InRange(s.Median, 3, 5);
        Assert.InRange(s.Standing, 0.13, 0.30);
        Assert.InRange(s.Moving, 2.6, 3.6);
        Assert.True(s.AllStill < 0.03, $"all four still {s.AllStill:P1}");
        Assert.InRange(s.DefLag, 0.2, 0.36);
        Assert.InRange(s.DefStanding, 0.1, 0.32);
    }

    [Fact]
    public void Nothing_in_it_is_drawn_at_random()
    {
        int seen = 0;
        foreach (var c in Trips(3, 7))
        {
            seen++;
            var again = PossessionChoreographer.Build(c.Input);
            for (int i = 0; i < 10; i++) Assert.Equal(c.Paths![i], again.Paths![i]);
        }
        Assert.True(seen >= 15, $"{seen} trips");
    }

    /// <summary>The same trip with a 19 in the driver's place, then an 8 (his handle, his moves, his speed): the 19 is faster, gets
    /// closer to the rim and leaves his man further behind.</summary>
    [Fact]
    public void A_great_driver_stands_out()
    {
        var attrs = new[] { Attr.Speed, Attr.Acceleration, Attr.Agility, Attr.BallHandling, Attr.ShotCreation };
        double speed8 = 0, speed19 = 0, deep8 = 0, deep19 = 0, free8 = 0, free19 = 0; int n = 0;
        foreach (var c in Trips(3, 7, 11).Where(c => c.Plan!.End == DriveKick.Finish.Kick))
        {
            var man = c.Players[(c.HomeOffense ? 0 : 5) + c.Plan!.Driver];
            var roles = c.Players.ToDictionary(p => p, p => c.Input.RoleOf!(p));
            var input = c.Input with { RoleOf = p => roles[p] };
            var kept = attrs.Select(a => man.Attributes[a]).ToArray();
            (double, double, double)? With(int v)
            {
                foreach (var a in attrs) man.Attributes[a] = v;
                var x = PossessionChoreographer.Build(input);
                if (x.Plan is not { End: DriveKick.Finish.Kick } d) return null;
                int slot = (x.HomeOffense ? 0 : 5) + d.Driver, def = (x.HomeOffense ? 5 : 0) + Array.IndexOf(x.GuardsAt(d.DriveAt) ?? new[] { 0, 1, 2, 3, 4 }, d.Driver);
                if (x.Players[slot] != man) return null;
                var rim = new Spot(x.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
                double top = 0, near = 99, gap = 0;
                for (double t = d.DriveAt; t <= d.DriveEnd + 0.3; t += 0.05)
                {
                    var v2 = x.VelocityOf(slot, t); top = Math.Max(top, Math.Sqrt(v2.X * v2.X + v2.Y * v2.Y));
                    near = Math.Min(near, x.PositionOf(slot, t).DistanceTo(rim));
                    // How far his man is behind the ball, towards the rim (more: further beaten).
                    gap = Math.Max(gap, x.PositionOf(def, t).DistanceTo(rim) - x.PositionOf(slot, t).DistanceTo(rim));
                }
                return (top, near, gap);
            }
            var lo = With(8); var hi = With(19);
            for (int i = 0; i < attrs.Length; i++) man.Attributes[attrs[i]] = kept[i];
            if (lo is not { } a8 || hi is not { } a19) continue;
            n++; speed8 += a8.Item1; speed19 += a19.Item1; deep8 += a8.Item2; deep19 += a19.Item2; free8 += a8.Item3; free19 += a19.Item3;
        }
        _out.WriteLine($"{n} drives, 8 v 19: top speed {speed8 / n:0.0} v {speed19 / n:0.0} ft/s; closest to the rim {deep8 / n:0.0} v {deep19 / n:0.0} ft; past his man {free8 / n:0.0} v {free19 / n:0.0} ft");
        Assert.True(n >= 5, $"{n} drives");
        Assert.True(speed19 / n > speed8 / n + 1.0);
        Assert.True(deep19 / n < deep8 / n - 1.2);
        Assert.True(free19 / n > free8 / n + 0.8);
    }

    /// <summary>And off the ball: the same four trips with a 19 for movement, reading and work rate, then an 8.</summary>
    [Fact]
    public void A_great_mover_works_harder_off_the_ball()
    {
        var attrs = new[] { Attr.OffBallMovement, Attr.WorkRate, Attr.BasketballIQ, Attr.Speed };
        double run8 = 0, run19 = 0; int n = 0;
        foreach (var c in Trips(3, 7))
        {
            int off = c.HomeOffense ? 0 : 5, m = Enumerable.Range(0, 5).First(k => k != c.Plan!.Driver && k > 0);
            var man = c.Players[off + m];
            var roles = c.Players.ToDictionary(p => p, p => c.Input.RoleOf!(p));
            var input = c.Input with { RoleOf = p => roles[p] };
            var kept = attrs.Select(a => man.Attributes[a]).ToArray();
            double Ran(int v)
            {
                foreach (var a in attrs) man.Attributes[a] = v;
                var x = PossessionChoreographer.Build(input);
                if (DriveKickProbe.Window(x) is not { } w) return double.NaN;
                double d = 0; for (double t = w.From; t < w.To; t += 0.1) d += x.PositionOf(off + m, t).DistanceTo(x.PositionOf(off + m, t + 0.1));
                return d / (w.To - w.From);
            }
            double lo = Ran(8), hi = Ran(19);
            for (int i = 0; i < attrs.Length; i++) man.Attributes[attrs[i]] = kept[i];
            if (double.IsNaN(lo) || double.IsNaN(hi)) continue;
            n++; run8 += lo; run19 += hi;
        }
        _out.WriteLine($"{n} trips, 8 v 19: {run8 / n:0.0} v {run19 / n:0.0} ft a second off the ball");
        Assert.True(n >= 15 && run19 / n > run8 / n + 0.8, $"{run8 / n:0.0} v {run19 / n:0.0}");
    }

    /// <summary>The engine's own contest number is on every shot from the field, and the defender is drawn by it.</summary>
    [Fact]
    public void The_defender_is_as_close_as_the_engine_says()
    {
        var gaps = new List<(double Open, double Gap)>();
        foreach (var c in Trips(3, 7, 11, 14))
        {
            Assert.All(c.Input.Events, e => Assert.Equal(e.Kind == PlayKind.Shot, e.Contest != null));
            var e = c.Input.Events[0];
            if (e.Kind != PlayKind.Shot || e.Zone == ShotZone.Rim) continue;
            var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
            int def = c.HomeOffense ? 5 : 0;
            gaps.Add((DriveKick.Openness(e), Enumerable.Range(def, 5).Min(d => c.PositionOf(d, shot.T0).DistanceTo(c.PositionOf(shot.Holder, shot.T0)))));
        }
        var s = gaps.OrderBy(g => g.Open).ToList(); int k = s.Count / 3;
        double tight = s.Take(k).Average(g => g.Gap), open = s.TakeLast(k).Average(g => g.Gap);
        _out.WriteLine($"{s.Count} jumpers: the nearest man is {tight:0.0} ft away on the tightest third, {s.Skip(k).Take(k).Average(g => g.Gap):0.0} on the middle one, {open:0.0} on the most open");
        Assert.True(open > tight + 1.5, $"tight {tight:0.0} ft, open {open:0.0} ft");
    }

    /// <summary>Review (run 553): not only on average. Each kick-out's closeout gets about as near as it was asked to, in every kind of
    /// defence, and a jump shooter is set on his spot, behind the line for a three, when he lets it go.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_closeout_gets_there_and_every_shooter_is_set(bool doubled)
    {
        int kicks = 0, late = 0, alone = 0, jumpers = 0, running = 0, threes = 0, inside = 0; double worst = 0, wait = 0;
        // (Run 565: four worlds, were two: 98 closeouts swing from 5% to 13% late by the luck of the draw; over 839 it is 7%.)
        foreach (var scheme in Enum.GetValues<DefensiveScheme>())
            foreach (int seed in new[] { 3, 11, 21, 63 })
            {
                var (h, a) = DriveKickProbe.MadeUp(seed);
                h.Tactic = new Tactic { Auto = false, Scheme = scheme, System = OffensiveSystem.PaceAndSpace, DoubleStar = doubled }; a.Tactic = new Tactic { Auto = false, Scheme = scheme, System = OffensiveSystem.PaceAndSpace, DoubleStar = doubled };
                DriveKickProbe.Play(h, a, Rules.Nba, (ulong)seed, c =>
                {
                    var e = c.Input.Events.FirstOrDefault();
                    if (c.Plan == null || e?.Kind != PlayKind.Shot || e.Zone == ShotZone.Rim) return;
                    var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
                    var at = c.PositionOf(shot.Holder, shot.T0); var v = c.VelocityOf(shot.Holder, shot.T0);
                    jumpers++; wait += shot.T0 - c.Plan.PlayAt;
                    if (Math.Sqrt(v.X * v.X + v.Y * v.Y) > 6) running++;
                    if (e.Zone.IsThree())
                    {
                        threes++;
                        double rim = at.DistanceTo(new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25));
                        if (e.Zone == ShotZone.CornerThree ? Math.Abs(at.Y - 25) < 22 : rim < 23.75) inside++;
                    }
                    if (c.Plan.Room < 0) return;
                    int def = c.HomeOffense ? 5 : 0;
                    double off = Enumerable.Range(def, 5).Min(d => c.PositionOf(d, shot.T0).DistanceTo(at)) - c.Plan.Room;
                    kicks++; worst = Math.Max(worst, off); if (off > 2) late++; if (off > 5) alone++;
                });
            }
        _out.WriteLine($"{(doubled ? "doubling the star: " : "")}{kicks} closeouts: over 2 ft short of where the engine has him {late}, over 5 ft {alone}, worst {worst:0.0} ft; {jumpers} jumpers: {running} let go at a run, {inside} of {threes} threes inside the line; waited {wait / Math.Max(1, jumpers):0.00} s");
        Assert.True(kicks >= 60, $"{kicks} closeouts");
        Assert.True(late <= kicks * 0.12, $"{late} of {kicks} closeouts 2 ft short");
        Assert.True(alone <= kicks * 0.03, $"{alone} of {kicks} shooters left alone");
        Assert.True(running <= jumpers * 0.05, $"{running} of {jumpers} on the run");
        // Run 557: one in a hundred (1 of 103): a pull-up is let go where the defence, drawn last, leaves him, up to 2 ft short of his spot.
        Assert.True(inside <= threes * 0.01, $"{inside} of {threes} inside the line");
    }

    /// <summary>The man with the ball has room, the shooter is on his spot, and nobody snaps.</summary>
    [Fact]
    public void There_is_room_round_the_ball_and_no_snapping()
    {
        int frames = 0, crowded = 0; double top = 0; var st = new DriveKickProbe.Stats();
        foreach (var c in Trips(3, 7, 11))
        {
            if (DriveKickProbe.Window(c) is not { } w) continue;
            DriveKickProbe.Measure(c, st);
            int off = c.HomeOffense ? 0 : 5;
            for (double t = w.From; t < w.To; t += 0.1)
            {
                int h = c.Sample(t).Holder;
                if (h >= off && h < off + 5)
                {
                    frames++;
                    if (Enumerable.Range(off, 5).Any(m => m != h && c.PositionOf(m, t).DistanceTo(c.PositionOf(h, t)) < 7)) crowded++;
                }
                for (int i = 0; i < 10; i++)
                {
                    var v = c.VelocityOf(i, t);
                    top = Math.Max(top, Math.Sqrt(v.X * v.X + v.Y * v.Y));
                }
            }
        }
        _out.WriteLine($"a teammate within 7 ft of the ball {crowded / (double)frames:P0} of the time; fastest {top:0.0} ft/s, {st.JoltsAMinute:0.0} jolts a minute (14.7 before run 553)");
        Assert.True(crowded / (double)frames < 0.15, $"{crowded / (double)frames:P0}");
        Assert.True(top <= Motion.Sprint + 0.5, $"{top:0.0} ft/s");
        Assert.True(st.JoltsAMinute < 9, $"{st.JoltsAMinute:0.0} jolts a minute");
    }
}
