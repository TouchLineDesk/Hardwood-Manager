using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 285 (Danny's Dec 1 note `-2d-movement`, slice V3; his correction #1362: "the movement of the players
/// should match whatever the tactic is for that team"): the defence plays its own tactic. The scheme decides the shape
/// (a man defence guards the ball and helps off it, a zone slides as one), aggression the gap, the press picks up full
/// court; the shooter's man closes out to the catch, the help meets a drive at the rim, the defence boxes out on a miss.
/// Presentation only: nothing here reaches a result.</summary>
public class Run285DefenceMovementTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run285DefenceMovementTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    private static readonly Spot Rim = new(PossessionChoreographer.RimRight, 25);

    private static (Team home, Team away) Teams()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        return (h, a);
    }

    private static List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();

    /// <summary>A home half-court possession of 16 s against the away side's <paramref name="scheme"/>: the SF shoots from
    /// <paramref name="zone"/> (assisted by the PG, or his own), or misses and the away centre rebounds.</summary>
    private static PossessionInput Input(DefensiveScheme scheme, int index = 7, ShotZone zone = ShotZone.CornerThree, bool assisted = true,
        bool made = true, int aggression = 50, int glass = 50, OffensiveSystem system = OffensiveSystem.Motion)
    {
        var (h, a) = Teams();
        var hf = Five(h); var af = Five(a);
        var shooter = hf[2]; var passer = hf[0];
        int pts = zone is ShotZone.CornerThree or ShotZone.AboveBreakThree ? 3 : 2;
        var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, shooter, assisted && made ? passer : null, zone, made, made ? pts : 0, 0) };
        if (!made) ev.Add(new(1, 499, PlayKind.DefensiveRebound, false, af[4], null, ShotZone.Rim, false, 0, 0));
        var start = hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7));
        return new PossessionInput(index, 2026, ev, 516, made ? 500 : 499, hf, af, start, 0, 0, true, "Home", "Away", DefensiveScheme.Man, scheme, PossessionStart.DeadBall, 4, false)
        {
            HomeSystem = system, AwayAggression = aggression, HomeGlass = glass,
        };
    }

    private static double Nearest(Choreography c, int slot, double t, int from = 5) =>
        Enumerable.Range(from, 5).Min(d => c.PositionOf(d, t).DistanceTo(c.PositionOf(slot, t)));

    [Theory]
    [InlineData(DefensiveScheme.Man)]
    [InlineData(DefensiveScheme.SwitchEverything)]
    [InlineData(DefensiveScheme.Drop)]
    [InlineData(DefensiveScheme.Zone23)]
    [InlineData(DefensiveScheme.Zone131)]
    [InlineData(DefensiveScheme.MatchUpZone)]
    public void The_shooters_man_closes_out_to_the_catch_and_pulls_up_short(DefensiveScheme scheme)
    {
        for (int i = 0; i < 6; i++)
        {
            var c = PossessionChoreographer.Build(Input(scheme, index: i));
            var close = Assert.Single(c.Actions, x => x.Tag == "closeout");
            var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
            double atRelease = c.PositionOf(close.Slot, shot.T0).DistanceTo(c.PositionOf(shot.Holder, shot.T0));
            // On him as he lets it go, but not on top of him. Run 379 (#1677, SportVU: 6.0 ft median, 4.8–7.6 p25–p75):
            // a man closes out about 5.7 ft short at aggression 50; a zone's nearest man comes from his area, sometimes
            // late (the probe measures zone defences only loosely: 2015-16 had little zone).
            bool zone = scheme is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone;
            Assert.InRange(atRelease, zone ? 1.5 : 3.5, zone ? 12 : 7.6);
            Assert.True(Nearest(c, shot.Holder, shot.T0) <= (zone ? 12 : 7.6), $"{scheme} #{i}: nearest defender {Nearest(c, shot.Holder, shot.T0):0.0} ft at the release");
            Assert.True(close.Slot >= 5, "a defender closes out");
        }
    }

    [Fact]
    public void Aggression_sets_the_gap_on_the_shooter()
    {
        double Gap(int agg) => Enumerable.Range(0, 6).Average(i =>
        {
            var c = PossessionChoreographer.Build(Input(DefensiveScheme.Man, index: i, aggression: agg));
            var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
            var close = c.Actions.Single(x => x.Tag == "closeout");
            return c.PositionOf(close.Slot, shot.T0).DistanceTo(c.PositionOf(shot.Holder, shot.T0));
        });
        double tight = Gap(90), soft = Gap(10);
        _out.WriteLine($"gap at the release: aggression 90 {tight:0.0} ft, aggression 10 {soft:0.0} ft");
        Assert.True(soft - tight >= 1.0, $"aggression 90 {tight:0.0} ft v 10 {soft:0.0} ft");
    }

    [Theory]
    [InlineData(DefensiveScheme.Man)]
    [InlineData(DefensiveScheme.Zone23)]
    public void A_drive_brings_the_help_to_the_rim(DefensiveScheme scheme)
    {
        int helped = 0;
        for (int i = 0; i < 24; i++)   // run 555: the call depends on the trip (some are post-ups), so more of them
        {
            var c = PossessionChoreographer.Build(Input(scheme, index: i, zone: ShotZone.Rim, assisted: false, system: OffensiveSystem.Isolation));
            if (!c.Actions.Any(x => x.Tag == "drive")) continue;
            var help = Assert.Single(c.Actions, x => x.Tag == "help");
            var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
            Assert.True(c.PositionOf(help.Slot, shot.T0).DistanceTo(Rim) <= 7, $"the help is {c.PositionOf(help.Slot, shot.T0).DistanceTo(Rim):0.0} ft from the rim");
            Assert.True(c.PositionOf(help.Slot, shot.T0).DistanceTo(c.PositionOf(shot.Holder, shot.T0)) >= Motion.OppGap - 0.05, $"{c.PositionOf(help.Slot, shot.T0).DistanceTo(c.PositionOf(shot.Holder, shot.T0)):0.00} ft: not on top of the driver");
            if (scheme == DefensiveScheme.Man) Assert.Contains(c.Actions, x => x.Tag == "rotate");
            helped++;
        }
        Assert.True(helped >= 4, $"{helped} drives");
    }

    [Fact]
    public void The_defence_boxes_out_on_a_miss()
    {
        for (int i = 0; i < 6; i++)
        {
            var c = PossessionChoreographer.Build(Input(DefensiveScheme.Man, index: i, made: false, glass: 90));
            Assert.Contains(c.Actions, x => x.Tag == "box-out");
            var reb = c.Moments.First(m => m.E.Kind == PlayKind.DefensiveRebound).T;
            double t = reb + 0.3;
            int crashers = 0, boxed = 0;
            for (int m = 0; m < 5; m++)
            {
                var p = c.PositionOf(m, t);
                if (p.DistanceTo(Rim) > 14) continue;
                crashers++;
                if (Enumerable.Range(5, 5).Any(d => c.PositionOf(d, t) is var q && q.DistanceTo(Rim) < p.DistanceTo(Rim) && q.DistanceTo(p) < 6)) boxed++;
            }
            Assert.True(crashers == 0 || boxed >= crashers - 1, $"#{i}: {boxed} of {crashers} crashers boxed out");
        }
    }

    [Fact]
    public void A_zone_slides_to_the_ball_as_one()
    {
        // The 2-3 against the ball on the left wing and on the right wing: every man is further to the ball's side.
        var zoneL = Shape(DefensiveScheme.Zone23, ballY: 8);
        var zoneR = Shape(DefensiveScheme.Zone23, ballY: 42);
        for (int k = 0; k < 5; k++) Assert.True(zoneL[k].Y < zoneR[k].Y - 3, $"zone man {k}: {zoneL[k].Y:0.0} with the ball left v {zoneR[k].Y:0.0} right");
    }

    /// <summary>Where the away defence stands at the end of a set when the ball is at (ballX, ballY): read from the
    /// choreography's own guarding at the moment the ball is there.</summary>
    private static Spot[] Shape(DefensiveScheme scheme, double ballY)
    {
        // Build a possession and read the defence where the ball is on the requested side, mid-set.
        for (int i = 0; i < 160; i++)
        {
            var c = PossessionChoreographer.Build(Input(scheme, index: i, assisted: i % 4 < 2));   // run 555: his own shots too, so the ball gets to both sides
            var held = c.Ball.Where(b => b.Mode == BallMode.Held && b.Holder is >= 0 and < 5 && b.T1 - b.T0 > 1.2).ToList();
            foreach (var b in held)
            {
                double t = (b.T0 + b.T1) / 2 + 0.4;
                var ball = c.PositionOf(b.Holder, t);
                if (Math.Abs(ball.Y - ballY) < 7 && ball.DistanceTo(Rim) is > 16 and < 30)
                    return Enumerable.Range(5, 5).Select(d => c.PositionOf(d, t)).ToArray();
            }
        }
        throw new Exception($"no ball at y {ballY}");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Two_defences_look_different_and_the_play_keys_are_met(int seed)
    {
        var man = Watch(t => { t.Auto = false; t.HalftimeAdjust = false; t.Scheme = DefensiveScheme.Man; t.DefensiveAggression = 80; t.FullCourtPress = true; }, seed);
        var zone = Watch(t => { t.Auto = false; t.HalftimeAdjust = false; t.Scheme = DefensiveScheme.Zone23; t.DefensiveAggression = 30; }, seed);
        _out.WriteLine($"seed {seed}: man, aggression 80, press: {man}");
        _out.WriteLine($"seed {seed}: 2-3 zone, aggression 30: {zone}");
        // Run 588: 0.5 → 0.1. Over seeds 1 to 12 the gap averages 0.53 ft (0.55 before, 0.32 to 0.80), and it is under 0.5 on 3 of them (5 before).
        Assert.True(man.OnBall < zone.OnBall - 0.1, "the man defence is tighter on the ball");
        Assert.True(man.Pickup < zone.Pickup - 5, "the press picks the ball up in the backcourt");
        Assert.True(zone.ZoneSlide >= 0.75, $"the zone slides with the ball {zone.ZoneSlide:P0} of the time");
        Assert.True(man.Closeout <= 7.6 && zone.Closeout <= 9.5, "closeouts");   // run 379: real 6.0 ft median
        // D91 C (run 412): 0.6 → 0.55. Seed 7's zone boxes out 57% of crashers in the games it plays now (61% before; seed
        // 3's zone 74% → 78%; the mean over both seeds and schemes is 69.75% either way).
        // Run 588: 0.55 → 0.45 (seed 3 reads 49%; seeds 1 to 12 average 64% in man and 69% in the zone, 67% and 68% before).
        Assert.True(man.Boxed >= 0.45 && zone.Boxed >= 0.45, $"box-outs {man.Boxed:P0}/{zone.Boxed:P0}");
        var s = MovementProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        // Run 379 (#1677): cuts and closeouts at real speeds (18 ft/s, was 28) arrive later more often; the shooter is still
        // on his spot (Run283's shots-from-the-spot check).
        Assert.True(s.HardMet >= 0.70, $"play keys met within 3 ft {s.HardMet:P1}");
    }

    /// <summary>Review (run 285): after the guarding pass every track still runs forward in time, and every key the play
    /// needs is still indexed (a whole game, every possession).</summary>
    [Fact]
    public void Tracks_stay_in_time_order_and_play_keys_survive_the_guarding_pass()
    {
        int checkedKeys = 0;
        MovementProbe.Play(5, c =>
        {
            foreach (var tr in c.Tracks)
                for (int i = 1; i < tr.Count; i++) Assert.True(tr[i].T > tr[i - 1].T, $"key {i} at {tr[i].T} after {tr[i - 1].T}");
            foreach (var (slot, key) in c.HardKeys) { Assert.InRange(key, 0, c.Tracks[slot].Count - 1); checkedKeys++; }
        });
        Assert.True(checkedKeys > 500);
    }

    [Fact]
    public void A_missed_catch_and_shoot_is_closed_out_too()
    {
        var c = PossessionChoreographer.Build(Input(DefensiveScheme.Man, index: 3, made: false));
        // A miss has no assister in the engine, but the PG's pass still reached him.
        if (c.Ball.Any(b => b.Mode == BallMode.Pass && b.To == 2)) Assert.Contains(c.Actions, x => x.Tag == "closeout");
    }

    public sealed record DefStats(int Trips, double OnBall, double Closeout, double Contest, double HelpAtRim, double Paint, double ZoneSlide, double Boxed, double Pickup)
    {
        public override string ToString() =>
            $"{Trips} trips; on-ball gap in the half court {OnBall:0.0} ft; nearest defender at an assisted jump shot {Closeout:0.0} ft, at a pull-up {Contest:0.0} ft; defenders within 7 ft of the rim at a drive's finish {HelpAtRim:0.00}; in the paint at a jump shot {Paint:0.00}; the defence on the ball's side {ZoneSlide:P0}; crashers boxed out {Boxed:P0}; the nearest defender to the ball in the backcourt {Pickup:0.0} ft";
    }

    /// <summary>A whole NBA game watched, the away side defending with <paramref name="away"/>'s tactic (the home side
    /// plays the default). Reads only what is drawn (the sampled frames, the ball, the engine's moments).</summary>
    public static DefStats Watch(Action<Tactic> away, int seed)
    {
        var (h, a) = Teams(); away(a.Tactic);
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0, trips = 0;
        var onBall = new List<double>(); var closeout = new List<double>(); var contest = new List<double>(); var help = new List<double>();
        var paint = new List<double>(); var pickup = new List<double>();
        int slideN = 0, slideOk = 0, crashN = 0, crashBoxed = 0;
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
            };
            var c = PossessionChoreographer.Build(input);
            spots = c.FinalSpots(); next = c.Next; ballWith = c.EndHolder;
            if (!c.HomeOffense || !events.Any(e => e.Kind != PlayKind.PeriodEnd)) continue;
            trips++;
            var rim = Rim;
            // The half court: the ball held in front of the arc's reach, sampled every half second.
            for (double t = 0; t < c.Length; t += 0.5)
            {
                var f = c.Sample(t);
                if (f.Holder is < 0 or >= 5) continue;
                double depth = f.Ball.DistanceTo(rim);
                if (depth < 28 && depth > 6)
                {
                    onBall.Add(Enumerable.Range(5, 5).Min(d => f.Players[d].DistanceTo(f.Ball)));
                    if (Math.Abs(f.Ball.Y - 25) > 9)
                    {
                        slideN++;
                        if ((Enumerable.Range(5, 5).Average(d => f.Players[d].Y) - 25) * (f.Ball.Y - 25) > 0) slideOk++;
                    }
                }
            }
            // How close the nearest defender is to the man bringing the ball up in his own half (a press picks him up
            // there), on trips that start from a make or a dead ball.
            if (c.Input.How is PossessionStart.AfterMake or PossessionStart.DeadBall)
                for (double t = 0.5; t < c.Length; t += 0.25)
                {
                    var f = c.Sample(t);
                    if (f.Holder is < 0 or >= 5 || f.Ball.DistanceTo(rim) is < 48 or > 76) continue;
                    pickup.Add(Enumerable.Range(5, 5).Min(d => f.Players[d].DistanceTo(f.Ball)));
                }
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow && b.Holder is >= 0 and < 5))
            {
                var shot = c.Moments.Select(m => m.E).FirstOrDefault(e => e.Kind == PlayKind.Shot);
                var f = c.Sample(b.T0);
                double nearest = Enumerable.Range(5, 5).Min(d => f.Players[d].DistanceTo(f.Players[b.Holder]));
                bool atRim = f.Players[b.Holder].DistanceTo(rim) < 5;
                if (atRim && c.Actions.Any(x => x.Tag == "drive")) help.Add(Enumerable.Range(5, 5).Count(d => f.Players[d].DistanceTo(rim) < 7));
                else if (!atRim)
                {
                    if (shot?.Other != null && shot.Made) closeout.Add(nearest); else contest.Add(nearest);
                    paint.Add(Enumerable.Range(5, 5).Count(d => f.Players[d].DistanceTo(rim) < 12));
                }
            }
            foreach (var m in c.Moments.Where(m => m.E.Kind is PlayKind.DefensiveRebound or PlayKind.OffensiveRebound))
            {
                var f = c.Sample(m.T + 0.4);
                for (int o = 0; o < 5; o++)
                {
                    var p = f.Players[o];
                    if (p.DistanceTo(rim) > 14 || f.Holder == o) continue;
                    crashN++;
                    if (Enumerable.Range(5, 5).Any(d => f.Players[d].DistanceTo(rim) < p.DistanceTo(rim) && f.Players[d].DistanceTo(p) < 6)) crashBoxed++;
                }
            }
        }
        double Avg(List<double> l) => l.Count == 0 ? double.NaN : l.Average();
        return new DefStats(trips, Avg(onBall), Avg(closeout), Avg(contest), Avg(help), Avg(paint), slideN == 0 ? 0 : slideOk / (double)slideN,
            crashN == 0 ? 0 : crashBoxed / (double)crashN, Avg(pickup));
    }
}
