using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 379 (Danny's order `danny-movement-calibration-order-dec9`, #1677/#1678): the 2D movement measured against
/// real tracking data (`claude/movement-calibration-sportvu.md`: SportVU 2015-16 and NBA.com 2025-26). Plays whole NBA
/// games through the choreographer the way the live page does and measures speeds by context, touching (teammates and
/// opponents apart), the on-ball gap by the handler's distance from the rim, the closeout at a catch-and-shoot jumper,
/// defenders in the paint at a jumper, the defence on the ball's side, passes a trip, the action mix and run rates.</summary>
public static class CalibrationProbe
{
    public sealed class Stats
    {
        public List<double> HalfOff = new(), HalfDef = new(), Transition = new(), WalkUpHandler = new(), PushHandler = new();
        public int Frames, TeamTouch, OppTouch;
        public List<double>[] GapByBand = { new(), new(), new(), new() };
        public List<double> CatchShootGap = new();
        public List<int> PaintAtJumper = new();
        public int SideFrames, SideOn;
        public List<int> PassesPerTrip = new();
        public Dictionary<string, int> Actions = new();
        public int SetTrips, Trips;
        public int AfterStop, RanAfterStop, AfterMake, RanAfterMake;
        public int Home, Away;
        public int Assists, AssistsByAssister, BallJumps;

        public static double Q(List<double> v, double q) { if (v.Count == 0) return double.NaN; var s = v.OrderBy(x => x).ToList(); return s[(int)Math.Min(s.Count - 1, s.Count * q)]; }
        public double Share(string prefix) => SetTrips == 0 ? 0 : Actions.Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal)).Sum(kv => kv.Value) / (double)SetTrips;
        public override string ToString() =>
            $"half-court offence p50/p90 {Q(HalfOff, .5):0.0}/{Q(HalfOff, .9):0.0}; defence {Q(HalfDef, .5):0.0}/{Q(HalfDef, .9):0.0}; transition p50/p90/p99 {Q(Transition, .5):0.0}/{Q(Transition, .9):0.0}/{Q(Transition, .99):0.0}; " +
            $"handler walk-up p50 {Q(WalkUpHandler, .5):0.0}, push p50 {Q(PushHandler, .5):0.0}; touching teammates {TeamTouch / (double)Math.Max(1, Frames):P1}, opponents {OppTouch / (double)Math.Max(1, Frames):P1}; " +
            $"on-ball gap <15/15-23/23-30/30+ {Q(GapByBand[0], .5):0.0}/{Q(GapByBand[1], .5):0.0}/{Q(GapByBand[2], .5):0.0}/{Q(GapByBand[3], .5):0.0} ft; catch-and-shoot nearest {Q(CatchShootGap, .5):0.0} ft (n {CatchShootGap.Count}); " +
            $"in the paint at a jumper {(PaintAtJumper.Count == 0 ? 0 : PaintAtJumper.Average()):0.00}; ball side {SideOn / (double)Math.Max(1, SideFrames):P0}; passes a trip {(PassesPerTrip.Count == 0 ? 0 : PassesPerTrip.Average()):0.00}; " +
            $"sets {SetTrips}/{Trips}: pnr {Share("pnr"):P0}, iso {Share("iso"):P0}, post {Share("post") + Share("high-low"):P0}, motion {Share("down-screen") + Share("back-cut") + Share("ucla"):P0}, spot/handoff {Share("drive-kick") + Share("hammer") + Share("handoff"):P0}; " +
            $"ran after a stop {RanAfterStop / (double)Math.Max(1, AfterStop):P0}, after a make {RanAfterMake / (double)Math.Max(1, AfterMake):P0}; score {Home}-{Away}";
    }

    /// <summary>Both sides play <paramref name="tactic"/> (the away side's defence: <paramref name="defence"/> if given).</summary>
    public static Stats Play(int seed, Func<Tactic>? tactic = null, Func<Tactic>? defence = null, OffensiveSystem? system = null)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = tactic?.Invoke() ?? new Tactic(); a.Tactic = (defence ?? tactic)?.Invoke() ?? new Tactic();
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        Dictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        bool steal = false;
        int index = 0;
        var st = new Stats();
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
                HomeSystem = system ?? h.Tactic.System, AwaySystem = system ?? a.Tactic.System,   // the computer's plan picks its own system: drawn here as asked
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith, AfterSteal = steal,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
                HomeAggression = h.Tactic.DefensiveAggression, AwayAggression = a.Tactic.DefensiveAggression,
                StartVelocity = vel,
            };
            var c = PossessionChoreographer.Build(input);
            Measure(c, st);
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder; steal = c.EndedOnSteal;
        }
        st.Home = r.Home.Points; st.Away = r.Away.Points;
        return st;
    }

    private static void Measure(Choreography c, Stats st)
    {
        st.Trips++;
        if (c.Input.How == PossessionStart.AfterStop && !c.Input.AfterSteal) { st.AfterStop++; if (c.Pushed) st.RanAfterStop++; }
        if (c.Input.How == PossessionStart.AfterMake) { st.AfterMake++; if (c.Pushed) st.RanAfterMake++; }
        if (c.SetAction != null) { st.SetTrips++; st.Actions[c.SetAction] = st.Actions.GetValueOrDefault(c.SetAction) + 1; }
        int offBase = c.HomeOffense ? 0 : 5, defBase = 5 - offBase;
        var rim = new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
        bool Front(Spot p) => Math.Abs(p.X - rim.X) < 47;
        // Passes between teammates this trip (the inbound included, as a hand-off between teammates is).
        if (c.Ball.Any(b => b.Mode == BallMode.Shot && !b.FreeThrow))
            st.PassesPerTrip.Add(c.Ball.Count(b => b.Mode == BallMode.Pass && b.Holder >= offBase && b.Holder < offBase + 5 && b.To >= offBase && b.To < offBase + 5));
        const double dt = 1.0 / 25;
        var prev = c.Sample(0);
        for (double t = dt; t <= c.Length; t += dt)
        {
            var f = c.Sample(t);
            var seg = c.Ball.LastOrDefault(b => b.T0 <= t);
            bool live = seg != null && seg.Mode is BallMode.Held or BallMode.Pass && !c.OutOfBounds.Any(o => Math.Abs(o - t) < 1.5);
            if (live)
            {
                st.Frames++;
                bool tt = false, ot = false;
                for (int i = 0; i < 10; i++)
                    for (int j = i + 1; j < 10; j++)
                        if (f.Players[i].DistanceTo(f.Players[j]) < MovementProbe.Touch) { if (i / 5 == j / 5) tt = true; else ot = true; }
                if (tt) st.TeamTouch++;
                if (ot) st.OppTouch++;
                bool half = !c.Pushed && Front(f.Ball) && f.Ball.DistanceTo(rim) < 40;
                for (int i = 0; i < 10; i++)
                {
                    double v = f.Players[i].DistanceTo(prev.Players[i]) / dt;
                    bool off = i >= offBase && i < offBase + 5;
                    if (half) (off ? st.HalfOff : st.HalfDef).Add(v);
                    else if (c.Pushed && !Front(f.Ball)) st.Transition.Add(v);
                    if (seg!.Mode == BallMode.Held && seg.Holder == i && !Front(f.Ball)) (c.Pushed ? st.PushHandler : st.WalkUpHandler).Add(v);
                }
                if (half && seg!.Mode == BallMode.Held && seg.Holder >= offBase && seg.Holder < offBase + 5)
                {
                    var hp = f.Players[seg.Holder];
                    double gap = Enumerable.Range(defBase, 5).Min(k => f.Players[k].DistanceTo(hp));
                    double d = hp.DistanceTo(rim);
                    st.GapByBand[d < 15 ? 0 : d < 23 ? 1 : d < 30 ? 2 : 3].Add(gap);
                    if (Math.Abs(f.Ball.Y - 25) > 6)
                    {
                        st.SideFrames++;
                        double cy = Enumerable.Range(defBase, 5).Average(k => f.Players[k].Y);
                        if ((cy - 25) * (f.Ball.Y - 25) > 0) st.SideOn++;
                    }
                }
            }
            prev = f;
        }
        // Review (run 379): the engine's shooter takes the shot and its assister throws the last pass to him.
        var shotEvents = c.Input.Events.Where(e => e.Kind == PlayKind.Shot).ToList();   // a block draws a flight too
        var flights = c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow).ToList();
        for (int k = 0; k < Math.Min(shotEvents.Count, flights.Count); k++)
        {
            var e = shotEvents[k]; var b = flights[k];
            Assert.Equal(Array.IndexOf(c.Players, e.Actor), b.Holder);
            if (e.Made && e.Other != null)
            {
                var last = c.Ball.LastOrDefault(p => p.Mode == BallMode.Pass && p.T1 <= b.T0 + 0.01);
                if (last != null && last.To == b.Holder) { st.Assists++; if (last.Holder == Array.IndexOf(c.Players, e.Other)) st.AssistsByAssister++; }
            }
            var held = c.Ball.LastOrDefault(p => p.Mode == BallMode.Held && p.T0 < b.T0 - 0.01);
            if (held != null && held.Holder >= 0 && held.Holder != b.Holder && held.T1 >= b.T0 - 0.05) st.BallJumps++;
        }
        foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow && b.Holder >= 0))
        {
            var f = c.Sample(b.T0);
            var sp = f.Players[b.Holder];
            if (sp.DistanceTo(rim) < 10) continue;   // a jump shot
            st.PaintAtJumper.Add(Enumerable.Range(defBase, 5).Count(k => Math.Abs(f.Players[k].X - rim.X) < 19 - 5.25 + 4 && Math.Abs(f.Players[k].Y - 25) < 8));
            var pass = c.Ball.LastOrDefault(p => p.Mode == BallMode.Pass && p.To == b.Holder && p.T1 <= b.T0 + 0.01);
            if (pass != null && b.T0 - pass.T1 < 1.6)
                st.CatchShootGap.Add(Enumerable.Range(defBase, 5).Min(k => f.Players[k].DistanceTo(sp)));
        }
    }
}

public class Run379CalibrationProbeTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run379CalibrationProbeTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    private static Func<Tactic> Of(OffensiveSystem s, double pace = 99, int agg = 50) => () => new Tactic { System = s, Pace = pace, DefensiveAggression = agg };

    /// <summary>Default NBA games against the real figures (#1677's probe targets).</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Default_games_move_like_the_tracking_data(int seed)
    {
        var s = CalibrationProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        double Q(List<double> v, double q) => CalibrationProbe.Stats.Q(v, q);
        // Speeds by context (real: half court offence 4.4/10.9, defence 3.6/8.4, transition 8.3/15.2/19.9 ft/s).
        Assert.InRange(Q(s.HalfOff, .9), 7, 14.5);
        Assert.InRange(Q(s.HalfDef, .9), 5, 13);
        Assert.InRange(Q(s.Transition, .99), 14, 24.5);
        Assert.True(s.TeamTouch / (double)s.Frames < 0.04, $"teammates touching {s.TeamTouch / (double)s.Frames:P1}");
        // The on-ball gap grows with the distance from the rim (real 2.5/4.2/5.8/7.9 at aggression 50 × 1.0).
        Assert.True(Q(s.GapByBand[1], .5) < Q(s.GapByBand[2], .5) + 0.5 && Q(s.GapByBand[2], .5) < Q(s.GapByBand[3], .5) + 0.5);
        Assert.InRange(Q(s.CatchShootGap, .5), 4.5, 7.5);
        Assert.InRange(s.PaintAtJumper.Average(), 1.4, 2.6);
        Assert.InRange(s.SideOn / (double)s.SideFrames, 0.7, 0.92);
        Assert.True(s.PassesPerTrip.Average() >= 2, $"passes a trip {s.PassesPerTrip.Average():0.00}");
        // Review (run 379): the assist is the last pass, and the ball is never in another man's hands at the release.
        Assert.True(s.Assists > 20 && s.AssistsByAssister == s.Assists, $"{s.AssistsByAssister} of {s.Assists} last passes by the engine's assister");
        Assert.Equal(0, s.BallJumps);
    }

    /// <summary>#1678: every system is a leaning on the league mix, and every system passes at least twice a trip.</summary>
    [Fact]
    public void Systems_lean_on_the_league_mix_and_every_one_passes()
    {
        var iso = CalibrationProbe.Play(3, system: OffensiveSystem.Isolation);
        var post = CalibrationProbe.Play(3, system: OffensiveSystem.PostCentric);
        var motion = CalibrationProbe.Play(3, system: OffensiveSystem.Motion);
        var pnr = CalibrationProbe.Play(3, system: OffensiveSystem.PickAndRoll);
        foreach (var (n, s) in new[] { ("iso", iso), ("post", post), ("motion", motion), ("pnr", pnr) }) _out.WriteLine($"{n}: {s}");
        // An iso side isolates on about 1 set in 5 (about 1 trip in 7 with the breaks), not on every trip.
        Assert.InRange(iso.Share("iso"), 0.10, 0.32);
        Assert.InRange(post.Share("post") + post.Share("high-low"), 0.05, 0.18);
        Assert.True(pnr.Share("pnr") > iso.Share("pnr"));
        // Everyone still mostly plays spot-ups and pick-and-rolls.
        Assert.True(iso.Share("pnr") + iso.Share("drive-kick") + iso.Share("hammer") + iso.Share("handoff") > 0.45);
        foreach (var s in new[] { iso, post, motion, pnr }) Assert.True(s.PassesPerTrip.Average() >= 2, $"passes a trip {s.PassesPerTrip.Average():0.00}");
        Assert.True(motion.PassesPerTrip.Average() > iso.PassesPerTrip.Average());
    }

    /// <summary>#1677 (5): run rates by pace (real at pace 100: about 1 in 4 defensive rebounds, almost never after a make).</summary>
    [Fact]
    public void Run_rates_follow_the_pace()
    {
        var slow = CalibrationProbe.Play(7, Of(OffensiveSystem.Balanced, 92));
        var mid = CalibrationProbe.Play(7, Of(OffensiveSystem.Balanced, 100));
        var fast = CalibrationProbe.Play(7, Of(OffensiveSystem.Balanced, 106));
        foreach (var (n, s) in new[] { ("slow", slow), ("mid", mid), ("fast", fast) }) _out.WriteLine($"{n}: {s}");
        double R(CalibrationProbe.Stats s) => s.RanAfterStop / (double)Math.Max(1, s.AfterStop);
        Assert.True(R(slow) < R(mid) && R(mid) < R(fast), $"{R(slow):P0} {R(mid):P0} {R(fast):P0}");
        Assert.InRange(R(mid), 0.12, 0.45);
        Assert.True(mid.RanAfterMake / (double)Math.Max(1, mid.AfterMake) < 0.08);
    }

    /// <summary>Presentation only (#1024): a game drawn through the choreographer scores as an unwatched one.</summary>
    [Fact]
    public void A_watched_game_scores_the_same_as_an_unwatched_one()
    {
        foreach (int seed in new[] { 3, 7 })
        {
            var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
            var (h, a) = (l.Teams[seed % 10], l.Teams[seed % 10 + 1]);
            h.Tactic = new Tactic(); a.Tactic = new Tactic();
            var plain = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5)); plain.Finish();
            var s = CalibrationProbe.Play(seed);
            Assert.Equal((plain.Result.Home.Points, plain.Result.Away.Points), (s.Home, s.Away));
        }
    }
}
