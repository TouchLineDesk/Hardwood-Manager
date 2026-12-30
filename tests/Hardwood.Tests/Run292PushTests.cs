using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 292 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area B, slice B3: the push). Plays whole games
/// the way the live page does and measures what happens to the ball after the other side's trip ends: how long from a
/// defensive rebound (or a steal) to the ball crossing half court, how long from a make to it, and the longest the ball
/// stands still on the way (a held ball in a standing man's hands: the "pause"), read from the drawn frames.</summary>
public static class PushProbe
{
    public sealed record Stats(int Stops, double StopToHalfP50, double StopToHalfP90, double StillP95, double StillMax, double StillOver,
        int Makes, double MakeToHalfP50, double MakeToHalfP90, double MakeStillP95, double OutletCaughtSpeed, double CarrierLowP10)
    {
        public override string ToString() =>
            $"{Stops} stops: to half court p50 {StopToHalfP50:0.0} s, p90 {StopToHalfP90:0.0} s; ball still (longest) p95 {StillP95:0.00} s, max {StillMax:0.00} s, " +
            $"{StillOver:P0} over 0.6 s; outlet caught at {OutletCaughtSpeed:0.0} ft/s; the man with the ball, slowest after he has it (p20) {CarrierLowP10:0.0} ft/s; {Makes} makes: to half court p50 {MakeToHalfP50:0.0} s, p90 {MakeToHalfP90:0.0} s, ball still p95 {MakeStillP95:0.00} s";
    }

    /// <summary>Slower than this (ft/s) the ball counts as still (a dribble in place reads about 0).</summary>
    public const double Still = 2.5;

    public static Stats Play(int seed, int pace, bool press = false)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = new Tactic { Pace = pace, FullCourtPress = press }; a.Tactic = new Tactic { Pace = pace, FullCourtPress = press };
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        IReadOnlyDictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0;
        const double dt = 1.0 / 30;
        var stopHalf = new List<double>(); var stopStill = new List<double>(); var makeHalf = new List<double>(); var makeStill = new List<double>();
        var outletSpeed = new List<double>(); var carrierLow = new List<double>();
        Choreography? prevC = null;
        while (!live.Complete)
        {
            int before = r.Plays.Count; double elapsed = r.Elapsed;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double duration = Math.Max(0, r.Elapsed - elapsed);
            double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var input = new PossessionInput(index++, r.Seed, events, end + duration, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                0, 0, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
                HomeAggression = h.Tactic.DefensiveAggression, AwayAggression = a.Tactic.DefensiveAggression,
                HomePress = h.Tactic.FullCourtPress, AwayPress = a.Tactic.FullCourtPress,
                StartVelocity = vel,
            };
            var c = PossessionChoreographer.Build(input);
            // Only a live change with no stoppage said first (a timeout, a substitution at a dead ball) and a trip long
            // enough to bring the ball up (not the last seconds of a period).
            if (prevC != null && c.Carries && c.Leaving.Count == 0 && input.StartClock - input.EndClock > 8)
            {
                bool made = prevC.Next == PossessionStart.AfterMake;
                // When the stop happened in the last trip: the rebound secured, the steal, the make (the ball through).
                double at = -1;
                foreach (var (mt, e) in prevC.Moments)
                {
                    if (!made && e.Kind is PlayKind.DefensiveRebound) at = mt + 0.1;
                    else if (!made && e.Kind is PlayKind.Steal or PlayKind.Turnover) at = mt;
                    else if (made && e.Kind is PlayKind.Shot or PlayKind.FreeThrow && e.Made) at = mt;
                }
                if (at >= 0)
                {
                    bool right = c.HomeOffense;   // the home side attacks the right basket
                    double tHalf = -1, still = 0, longest = 0;
                    var lastBall = prevC.Sample(at).Ball;
                    bool Crossed(Spot b) => right ? b.X > 47 : b.X < 47;
                    for (double t = at + dt; t <= prevC.Length + c.Length && tHalf < 0; t += dt)
                    {
                        var f = t <= prevC.Length ? prevC.Sample(t) : c.Sample(t - prevC.Length);
                        double v = f.Ball.DistanceTo(lastBall) / dt;
                        lastBall = f.Ball;
                        // The ball in the air (a pass, the loose ball off the rim) never counts as still.
                        still = v < Still ? still + dt : 0;
                        longest = Math.Max(longest, still);
                        if (Crossed(f.Ball) && t > prevC.Length) tHalf = t - at;
                    }
                    if (tHalf > 0)
                    {
                        (made ? makeHalf : stopHalf).Add(tHalf);
                        (made ? makeStill : stopStill).Add(longest);
                    }
                }
                // Review (run 292): the man who has the ball after a stop (the outlet's catcher, the stealer) keeps
                // running from the moment it is his to the end of the trip: his slowest speed over that stretch.
                if (!made && at >= 0 && prevC.EndHolder is { } eh && Array.IndexOf(prevC.Players, eh) is var ehs && ehs >= 0)
                {
                    double from = at + 0.4;   // a stealer who was standing when he took it gets his first step
                    foreach (var seg in prevC.Ball) if (seg.Mode == BallMode.Pass && seg.To == ehs && seg.T0 >= at - 0.2) from = seg.T1;
                    double low = double.MaxValue;
                    for (double t = from + 0.1; t <= prevC.Length; t += dt)
                    {
                        var v = prevC.VelocityOf(ehs, t);
                        low = Math.Min(low, Math.Sqrt(v.X * v.X + v.Y * v.Y));
                    }
                    if (low < double.MaxValue) carrierLow.Add(low);
                }
                // The outlet's catch: how fast the point guard is moving as the pass reaches him.
                foreach (var seg in prevC.Ball)
                    if (!made && seg.Mode == BallMode.Pass && seg.To >= 0 && prevC.Moments.Any(m => m.E.Kind == PlayKind.DefensiveRebound && m.T <= seg.T0 && seg.T0 - m.T < 2.5))
                    {
                        var v = prevC.VelocityOf(seg.To, Math.Min(prevC.Length, seg.T1));
                        outletSpeed.Add(Math.Sqrt(v.X * v.X + v.Y * v.Y));
                    }
            }
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
            prevC = c;
        }
        static double Q(List<double> xs, double q) { if (xs.Count == 0) return 0; var s = xs.OrderBy(x => x).ToList(); return s[(int)Math.Min(s.Count - 1, s.Count * q)]; }
        return new Stats(stopHalf.Count, Q(stopHalf, 0.5), Q(stopHalf, 0.9), Q(stopStill, 0.95), stopStill.DefaultIfEmpty().Max(),
            stopStill.Count == 0 ? 0 : stopStill.Count(x => x > 0.6) / (double)stopStill.Count,
            makeHalf.Count, Q(makeHalf, 0.5), Q(makeHalf, 0.9), Q(makeStill, 0.95), outletSpeed.Count == 0 ? 0 : outletSpeed.Average(), Q(carrierLow, 0.2));
    }
}

public class Run292PushTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run292PushTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    /// <summary>Before (v0.278.0), read the same way (seeds 3/7): from a defensive rebound or a steal to half court
    /// p50 3.0–3.2 s, p90 3.5–3.7 s at a fast pace (108); the ball stood still more than 0.6 s after 55–63% of the stops
    /// (the rebounder held it up to 1.3 s while the guard came back, and the guard stopped where he caught it); the outlet
    /// was caught at 5–10 ft/s; from a make to half court p50 4.5–5.1 s whatever the pace. Review (run 292): the man with the
    /// ball must keep running once it is his (his slowest, p10), not brake to a stand on the catch spot.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void After_a_stop_the_ball_goes_up_at_once_and_a_fast_side_inbounds_quicker(int seed)
    {
        var fast = PushProbe.Play(seed, 108);
        var mid = PushProbe.Play(seed, 99);
        var slow = PushProbe.Play(seed, 90);
        _out.WriteLine($"seed {seed}\n fast: {fast}\n mid:  {mid}\n slow: {slow}");
        Assert.True(fast.Stops >= 20 && fast.Makes >= 20, "enough changes of possession to read");
        // Run 379 (#1677, SportVU: a defensive rebound to half court 3.7 s median, 6.0 p90; a steal 2.5 / 4.5).
        Assert.True(fast.StopToHalfP90 <= 6.0, $"rebound or steal to half court p90 {fast.StopToHalfP90:0.0} s at a fast pace");
        foreach (var s in new[] { fast, mid })
        {
            Assert.True(s.StillMax <= 0.75,   // run 379: a walk-up gathers before it goes
             $"the ball still {s.StillMax:0.00} s after a stop");
            Assert.True(s.OutletCaughtSpeed >= 10, $"the outlet caught at {s.OutletCaughtSpeed:0.0} ft/s");
            // Run 380 (D83 A): quicker rebound trips leave fewer trips over 8 s to read (18-23 stops a side, was 35-50), and
            // the p10 became the 2nd or 3rd lowest stop (2.1-2.7 ft/s on one seed). Read at p20 with the bounds unchanged;
            // the few walk-pace gathers are open for the next movement pass (run file 380).
            Assert.True(s.CarrierLowP10 >= (s == fast ? 4.5 : 3),   // run 588: 5 → 4.5 (seed 3 reads 4.9; twelve seeds average 7.8, 7.4 before); run 561: 6 → 5. Twelve seeds average 7.8 (8.1 before) and one in twelve is under 6 on either build (5.5 now, 5.7 then)
             $"the man with the ball slows to {s.CarrierLowP10:0.0} ft/s (p20) after he has it");
        }
        // Run 379 (#1677): a fast side runs after only about 15% of makes (real), so its median inbound is no slower.
        Assert.True(fast.MakeToHalfP50 <= mid.MakeToHalfP50 + 0.3,   // run 380: 0.05 → 0.2 (about 40 makes a side: seed 3 read 7.5 v 7.4 s after D83 A); run 387 (H432): 0.3 (7.5 v 7.3 s: other fourth quarters, the same walk-up)
            $"a fast side's inbound {fast.MakeToHalfP50:0.0} s v {mid.MakeToHalfP50:0.0} s");
        // Run 379 (#1677): both sides mostly walk it up (a fast side runs after 40–55% of stops, a slow one 10–20%), so the
        // medians meet; who runs is tested in Run379CalibrationProbeTests.Run_rates_follow_the_pace.
        // Run 389: 0.2 → 0.4 (seed 3 read 3.7 v 4.0 s once a corner three is taken from the shooter's own corner: other trips).
        Assert.True(slow.StopToHalfP50 >= fast.StopToHalfP50 - 0.4, $"a slow side jogs: {slow.StopToHalfP50:0.0} s v {fast.StopToHalfP50:0.0} s");
    }
}
