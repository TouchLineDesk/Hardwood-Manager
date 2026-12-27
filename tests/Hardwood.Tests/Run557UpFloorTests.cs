using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 557 (MV3, Danny's rules `danny-movement-rules-dec25`): the floor between the two half courts. Reads what is drawn from the
/// moment the ball changes hands to the start of the half-court play.</summary>
public static class UpFloorProbe
{
    public sealed class Stats
    {
        public readonly SortedDictionary<string, DriveKickProbe.Stats> By = new();
        public readonly Dictionary<string, List<double>> Cross = new() { ["make"] = new(), ["rebound"] = new(), ["steal"] = new() };
        public readonly List<double> Back = new(), Running = new(), Carrier = new();
        public readonly Dictionary<string, (int Ran, int All)> Ran = new();
        public int WrongHands;
    }

    /// <summary>The time from the ball in hand (or the inbound's catch) to the start of the half-court play.</summary>
    public static (double From, double To)? Window(Choreography c)
    {
        if (c.Play is not { } p || c.LastPlay) return null;
        double from = c.InboundCaught ?? 0, to = p.Made.Start;
        return to - from >= 1 ? (from, to) : null;
    }

    public static Stats Read(IEnumerable<int> seeds, Action<Tactic>? tactic = null, Rules? rules = null, Action<Choreography>? each = null)
    {
        var st = new Stats();
        foreach (int s in seeds)
        {
            var (h, a) = DriveKickProbe.MadeUp(s);
            tactic?.Invoke(h.Tactic); tactic?.Invoke(a.Tactic);
            Choreography? prev = null;
            DriveKickProbe.Play(h, a, rules ?? Rules.Nba, (ulong)s, c => { Trip(c, prev, st); each?.Invoke(c); prev = c; }, stoppages: true);
        }
        return st;
    }

    private static void Trip(Choreography c, Choreography? prev, Stats st)
    {
        string how = c.Input.How == PossessionStart.AfterStop ? c.Input.AfterSteal ? "steal" : "rebound" : c.Input.How == PossessionStart.AfterMake ? "make" : "dead";
        if (c.InboundCaught != null) how = "dead";
        if (Window(c) is { } w)
            foreach (string k in new[] { "all", c.Pushed ? "break" : "walk-up", "after " + how })
            { if (!st.By.TryGetValue(k, out var x)) st.By[k] = x = new(); DriveKickProbe.Measure(c, x, w); }
        if (how == "dead" || c.Play == null) return;
        var (r, n) = st.Ran.GetValueOrDefault(how); st.Ran[how] = (r + (c.Pushed ? 1 : 0), n + 1);
        if (prev == null || !c.Carries) return;
        double at = prev.Moments.Where(m => m.E.Kind is PlayKind.Steal or PlayKind.DefensiveRebound || m.E.Made).Select(m => m.T).DefaultIfEmpty(-1).Last();
        if (at < 0) return;
        double lead = prev.Length - at;
        int off = c.HomeOffense ? 0 : 5, def = 5 - off;
        bool Over(Spot p) => c.HomeOffense ? p.X > 47 : p.X < 47;
        double end = c.Moments.Select(m => m.T).DefaultIfEmpty(c.Length).Min(), cross = -1, back = -1;
        for (double t = 0; t < end; t += 0.05)
        {
            if (cross < 0 && Over(c.Sample(t).Ball)) cross = t;
            if (back < 0 && Enumerable.Range(def, 5).All(i => Over(c.PositionOf(i, t)))) back = t;
        }
        if (cross >= 0) st.Cross[how].Add(lead + cross);
        if (back >= 0 && how == "rebound") st.Back.Add(lead + back);
        if (Window(c) is not { } v) return;
        double Speed(int i, double t) { var q = c.VelocityOf(i, t); return Math.Sqrt(q.X * q.X + q.Y * q.Y); }
        for (double t = v.From; t < v.To; t += 0.1)
        {
            var f = c.Sample(t);
            if (Over(f.Ball)) break;
            if (c.Pushed) for (int i = 0; i < 10; i++) st.Running.Add(Speed(i, t));
            if (f.Holder >= off && f.Holder < off + 5) st.Carrier.Add(Speed(f.Holder, t));
        }
    }

    public static string Q(List<double> v) => v.Count == 0 ? "-" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{DriveKickProbe.Stats.Q(v, .5):0.0}/{DriveKickProbe.Stats.Q(v, .9):0.0}/{DriveKickProbe.Stats.Q(v, .99):0.0} (n {v.Count})");

    public static IEnumerable<string> Lines(Stats s)
    {
        foreach (var (k, v) in s.By) yield return $"{k}: {v}";
        foreach (var (k, v) in s.Cross) yield return $"over half court after a {k}: {Q(v)} s";
        yield return $"all five back after a rebound: {Q(s.Back)} s";
        yield return $"speed on a break, before half court: {Q(s.Running)}; the man with the ball {Q(s.Carrier)}";
        foreach (var (k, v) in s.Ran) yield return $"ran after a {k}: {v.Ran} of {v.All} ({v.Ran / (double)v.All:P0})";
    }
}

public class Run557UpFloorTests
{
    private readonly ITestOutputHelper _out;
    public Run557UpFloorTests(ITestOutputHelper output) => _out = output;

    /// <summary>The floor between the half courts against real tracking (`movement-calibration-sportvu`: over half court 5.2 s after a make, 3.7 after a
    /// rebound, 2.5 after a steal; all five back 3.6 s after a rebound; the man bringing it up 8.4 ft/s). Before run 557 on these games, over half court
    /// 7.9 / 4.0 / 3.0 s, all five back 4.7 s, a lane run at exactly 17 ft/s by everyone, and on a walk-up 17% of the men off the ball standing.</summary>
    [Fact]
    public void The_ball_comes_up_the_floor_like_the_tracking_data()
    {
        var s = UpFloorProbe.Read(new[] { 3, 7, 11, 14 });
        foreach (var l in UpFloorProbe.Lines(s)) _out.WriteLine(l);
        double Q(List<double> v, double q) => DriveKickProbe.Stats.Q(v, q);
        Assert.True(s.By["all"].Plays > 600, $"{s.By["all"].Plays} trips");
        Assert.InRange(Q(s.Cross["make"], .5), 4.5, 7.2);
        Assert.InRange(Q(s.Cross["rebound"], .5), 3.2, 4.4);
        Assert.InRange(Q(s.Cross["steal"], .5), 2, 3.6);
        Assert.InRange(Q(s.Back, .5), 3.2, 4.4);
        Assert.InRange(Q(s.Running, .99), 17.5, 20.5);   // real 19.9 in transition
        foreach (var (k, v) in s.By)
        {
            Assert.True(v.Standing < 0.14 && v.Moving > 3.5, $"{k}: {v}");
            Assert.True(v.AllStill < 0.05, $"{k}: all four still {v.AllStill:P1}");
            Assert.True(v.JoltsAMinute < 12, $"{k}: {v.JoltsAMinute:0.0} jolts a minute");
        }
    }

    /// <summary>A side runs for its reasons (how soon its chance comes, the pace, the legs), and over games it comes out near what real sides do
    /// (<see cref="PossessionChoreographer.RunRate"/>, which was a rate to draw from before).</summary>
    [Fact]
    public void Who_runs_comes_out_near_the_real_rates()
    {
        foreach (int pace in new[] { 92, 100, 106 })
        {
            var s = UpFloorProbe.Read(new[] { 3, 7, 11 }, t => { t.Auto = false; t.HalftimeAdjust = false; t.System = OffensiveSystem.Balanced; t.Pace = pace; });
            foreach (var (how, start, steal) in new[] { ("rebound", PossessionStart.AfterStop, false), ("steal", PossessionStart.AfterStop, true), ("make", PossessionStart.AfterMake, false) })
            {
                var (ran, all) = s.Ran[how]; double got = ran / (double)all, real = PossessionChoreographer.RunRate(start, steal, pace);
                _out.WriteLine($"pace {pace}, after a {how}: ran {ran} of {all} ({got:P0}), real sides {real:P0}");
                Assert.InRange(got, real - (steal ? 0.2 : 0.1), real + (steal ? 0.2 : 0.1));   // (a steal: about 50 a pace)
            }
        }
        // The same men and the same chance: a sooner one, a faster side, better legs, more men ahead.
        var five = Enumerable.Range(0, 5).Select(_ => Man(12)).ToList(); var slow = Enumerable.Range(0, 5).Select(_ => Man(7)).ToList();
        bool R(double due, double pace, List<Player> men, List<Player> guards, double ahead) => UpFloor.Runs(PossessionStart.AfterStop, false, due, pace, men, guards, ahead);
        Assert.True(R(5, 100, five, five, 0) && !R(12, 100, five, five, 0));
        Assert.True(R(8, 106, five, five, 0) && !R(8, 95, five, five, 0));
        Assert.True(R(7.8, 100, five, slow, 0) && !R(7.8, 100, five, five, 0));
        Assert.True(R(7.6, 100, five, five, 3) && !R(7.6, 100, five, five, -1));
        Assert.False(UpFloor.Runs(PossessionStart.DeadBall, false, 1, 106, five, slow, 3));
    }

    private static Player Man(int speed)
    {
        var p = DriveKickProbe.MadeUp(3).H.Roster[0];
        p.Attributes[Attr.Speed] = p.Attributes[Attr.Stamina] = speed;
        return p;
    }

    /// <summary>On a break each man has a job: one wide on each side, one straight to the rim, one behind the ball, and the man the engine has shooting
    /// is in the lane his shot comes from.</summary>
    [Fact]
    public void A_break_fills_its_lanes_and_the_shooter_is_in_the_right_one()
    {
        int breaks = 0, wide = 0, corners = 0, rims = 0, right = 0, low = 0;
        UpFloorProbe.Read(new[] { 3, 5, 7 }, t => { t.Auto = false; t.Pace = 106; }, null, c =>
        {
            if (!c.Pushed) return;
            breaks++;
            // Review: once it is over half court the ball isn't thrown back.
            double X(Spot p) => c.HomeOffense ? p.X : 94 - p.X;
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Pass && b.Holder >= 0 && b.To >= 0 && b.Holder / 5 == b.To / 5 && b.Holder / 5 == (c.HomeOffense ? 0 : 1)))
                Assert.False(X(c.PositionOf(b.Holder, b.T0)) > 48 && X(c.PositionOf(b.To, b.T1)) < 45.5, $"trip {c.Input.Index}: over and back at {b.T0:0.0}");
            int off = c.HomeOffense ? 0 : 5; string? JobOf(int slot) => c.Actions.FirstOrDefault(a => a.Slot == slot && UpFloor.Jobs.Contains(a.Tag))?.Tag;
            foreach (string j in UpFloor.Jobs) Assert.Single(c.Actions, a => a.Tag == j);
            double at = c.Play!.Made.Start;
            double YOf(string j) => c.PositionOf(c.Actions.First(a => a.Tag == j).Slot, at).Y;
            if (YOf("wide-low") < 14 && YOf("wide-high") > 36) wide++;
            var e = c.Input.Events[0];
            if (e.Kind != PlayKind.Shot || JobOf(Array.IndexOf(c.Players, e.Actor)) is not { } job) return;
            if (e.Zone == ShotZone.CornerThree) { corners++; if (job.StartsWith("wide", StringComparison.Ordinal)) right++; }
            if (e.Zone == ShotZone.Rim) { rims++; if (job == "rim-run") low++; }
        });
        _out.WriteLine($"{breaks} breaks: both wide lanes filled on {wide}; corner threes from a wide lane {right} of {corners}, shots at the rim by the rim runner {low} of {rims}");
        Assert.True(breaks > 60);
        Assert.True(wide >= breaks * 0.8, $"{wide} of {breaks}");
        Assert.True(right == corners && low == rims && rims > 3);
    }

    /// <summary>"Great players should really show": the same breaks with a 19 for speed and work rate in a lane, then an 8.</summary>
    [Fact]
    public void A_great_runner_stands_out_on_the_break()
    {
        var attrs = new[] { Attr.Speed, Attr.Acceleration, Attr.WorkRate };
        double slow = 0, fast = 0, back8 = 0, back19 = 0; int n = 0;
        UpFloorProbe.Read(new[] { 3, 7 }, t => { t.Auto = false; t.Pace = 106; }, null, c =>
        {
            if (!c.Pushed || c.Actions.FirstOrDefault(a => a.Tag == "wide-low") is not { } lane) return;
            var roles = c.Players.ToDictionary(x => x, x => c.Input.RoleOf!(x)); var input = c.Input with { RoleOf = x => roles[x] };
            int def = c.HomeOffense ? 9 : 4;
            (double, double) Top(int v)
            {
                double t0 = 0, t1 = 0;
                foreach (var (slot, first) in new[] { (lane.Slot, true), (def, false) })
                {
                    var man = c.Players[slot]; var kept = attrs.Select(x => man.Attributes[x]).ToArray();
                    foreach (var x in attrs) man.Attributes[x] = v;
                    var y = PossessionChoreographer.Build(input);
                    for (int i = 0; i < attrs.Length; i++) man.Attributes[attrs[i]] = kept[i];
                    double top = 0;
                    for (double t = 0; t < (y.Play?.Made.Start ?? 3); t += 0.05) { var w = y.VelocityOf(Array.IndexOf(y.Players, man), t); top = Math.Max(top, Math.Sqrt(w.X * w.X + w.Y * w.Y)); }
                    if (first) t0 = top; else t1 = top;
                }
                return (t0, t1);
            }
            var (a, b) = Top(8); var (d, e) = Top(19);
            n++; slow += a; fast += d; back8 += b; back19 += e;
        });
        _out.WriteLine($"{n} breaks, 8 v 19: top speed in the lane {slow / n:0.0} v {fast / n:0.0} ft/s; getting back {back8 / n:0.0} v {back19 / n:0.0}");
        Assert.True(n > 20 && fast / n > slow / n + 2 && back19 / n > back8 / n + 1.5);
    }

    /// <summary>Against a press the ball is turned from side to side, a second man jumps it near half court, and a poor handler gives it up to the
    /// man who comes back to the middle where a good one dribbles through.</summary>
    [Fact]
    public void A_press_turns_the_ball_and_traps_it()
    {
        double Side(bool press, out int traps, out int outs, out double near)
        {
            double side = 0; int n = 0, tr = 0, ou = 0; double gap = 0; int far = 0;
            UpFloorProbe.Read(new[] { 3, 7 }, t => { t.Auto = false; t.FullCourtPress = press; }, Rules.College, c =>
            {
                if (c.Input.How != PossessionStart.AfterMake || c.Pushed || c.InboundCaught != null || UpFloorProbe.Window(c) is not { } w) return;
                double moved = 0; n++;
                for (double t = w.From + 1.5; t < w.To - 2; t += 0.1) moved += Math.Abs(c.Sample(t).Ball.Y - c.Sample(t - 0.1).Ball.Y);
                side += moved;
                if (c.Actions.FirstOrDefault(a => a.Tag == "trap") is not { } trap) return;
                tr++;
                if (c.Lines.Any(l => l.T >= trap.T && (l.Text.StartsWith("Trapped", StringComparison.Ordinal) || l.Text.Contains("jumps him")))) ou++;
                // The second man himself, not whoever is nearest (review); and nobody says the press is beaten before it is.
                double d = Enumerable.Range(-2, 6).Min(k => c.PositionOf(trap.Slot, trap.T + 0.1 * k).DistanceTo(c.Sample(trap.T + 0.1 * k).Ball));
                gap += d; if (d > 9) far++;
                Assert.DoesNotContain(c.Lines, l => l.T < trap.T && (l.Text.Contains("breaks the pressure") || l.Text.Contains("handle the press") || l.Text.Contains("against the press") && l.Text.Contains("beats")));
            });
            _out.WriteLine($"{tr} traps in {n} trips, {far} with the second man over 9 ft away");
            Assert.True(far <= tr * 0.05, $"{far} of {tr}");
            (traps, outs, near) = (tr, ou, gap / Math.Max(1, tr));
            return side / n;
        }
        double with = Side(true, out int traps, out int outs, out double second), without = Side(false, out int none, out _, out _);
        _out.WriteLine($"the ball goes {with:0} ft across the floor against a press, {without:0} without; {traps} traps, the second man {second:0.0} ft from the ball; {outs} times it went to the middle");
        Assert.True(with > without * 1.4 && none == 0);
        Assert.True(traps > 40 && outs > 5 && outs < traps, $"{traps} traps, {outs} passes out");
        Assert.True(second < 6, $"the second man is {second:0.0} ft away");
    }

    /// <summary>A period's last shot: with the clock to hold the side holds it, and on a last play drawn from a dead ball the shooter works for it
    /// instead of standing on his spot until the horn.</summary>
    [Fact]
    public void The_last_shot_is_held_and_worked_for()
    {
        int holds = 0, plays = 0; double still = 0;
        UpFloorProbe.Read(Enumerable.Range(1, 14), null, null, c =>
        {
            if (c.Actions.FirstOrDefault(a => a.Tag == "hold") != null)
            {
                holds++;
                var e = c.Input.Events[0];
                Assert.True(e.Clock < 4 && c.Input.Events.Any(x => x.Kind == PlayKind.PeriodEnd));
                Assert.InRange(c.ClockAt(c.Play!.Made.Start), 4, 14);   // the play starts late
            }
            if (!c.LastPlay || c.InboundCaught is not { } caught || c.Input.StartClock < 3) return;
            var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
            plays++; double run = 0, most = 0;
            for (double t = caught; t < shot.T0; t += 0.05) { var v = c.VelocityOf(shot.Holder, t); run = v.X * v.X + v.Y * v.Y < 2.25 ? run + 0.05 : 0; most = Math.Max(most, run); }
            still += most;
        });
        _out.WriteLine($"{holds} trips held for the last shot; {plays} last plays, the shooter's longest stand {still / Math.Max(1, plays):0.0} s");
        Assert.True(holds >= 5 && plays >= 5, $"{holds} and {plays}");
        Assert.True(still / plays < 1.3, $"{still / plays:0.0} s");
    }
}
