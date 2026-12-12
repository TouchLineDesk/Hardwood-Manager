using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 290 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area B, slice B1): measure how smoothly the
/// markers move, not only where the keys land. Plays whole games the way the live page does (each possession starts where
/// and how the last one left everyone) and samples at 30 frames a second: how hard the markers change speed (ft/s²), how
/// often a moving man doubles back, and what happens at a change of possession (the "odd pause": everyone standing).</summary>
public static class SmoothnessProbe
{
    public sealed record Stats(double Minutes, double AccP95, double AccP99, double SpikesPerMin, double ReversalsPerMin,
        int Changes, double ChangeSpeed, double ChangeStill, double ChangeKick)
    {
        public override string ToString() =>
            $"{Minutes:0.0} min at 1×; acceleration p95 {AccP95:0} ft/s², p99 {AccP99:0}; jolts (>45 ft/s²) {SpikesPerMin:0.0}/min; " +
            $"double-backs {ReversalsPerMin:0.0}/min; {Changes} changes of possession: mean speed around them {ChangeSpeed:0.0} ft/s, " +
            $"everyone still {ChangeStill:0.00} s each, velocity kick at the seam {ChangeKick:0.0} ft/s";
    }

    /// <summary>A jolt: harder than a man can plant and stop (Motion.Brake 28) plus a veer round a team-mate (14).</summary>
    public const double Spike = 45;

    public static Stats Play(int seed, Action<Tactic>? away = null)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        away?.Invoke(a.Tactic);
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        IReadOnlyDictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0;
        const double dt = 1.0 / 30;
        var acc = new List<double>();
        int spikes = 0, reversals = 0, changes = 0;
        double seconds = 0, changeSpeed = 0, changeStill = 0, changeKick = 0;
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
            // Velocity of slot i at t (ft/s), from the drawn frames.
            (double X, double Y) V(Choreography ch, int i, double t)
            {
                var p0 = ch.Sample(Math.Max(0, t - dt)).Players[i]; var p1 = ch.Sample(Math.Min(ch.Length, Math.Max(dt, t))).Players[i];
                double span = Math.Min(ch.Length, Math.Max(dt, t)) - Math.Max(0, t - dt);
                return span <= 0 ? (0, 0) : ((p1.X - p0.X) / span, (p1.Y - p0.Y) / span);
            }
            // The change of possession: the last 1.5 s of the trip before and the first 1.5 s of this one.
            if (prevC != null && prevC.Next is PossessionStart.AfterStop or PossessionStart.AfterMake)
            {
                changes++;
                double sum = 0; int n = 0; double still = 0;
                foreach (var (ch, from, to) in new[] { (prevC, Math.Max(0, prevC.Length - 1.5), prevC.Length), (c, 0.0, Math.Min(1.5, c.Length)) })
                    for (double t = from + dt; t <= to + 1e-9; t += dt)
                    {
                        var sp = Enumerable.Range(0, 10).Select(i => { var v = V(ch, i, t); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }).OrderBy(x => x).ToList();
                        sum += sp.Sum(); n += 10;
                        if (sp[7] < 2) still += dt;   // at most two of the ten moving
                    }
                changeSpeed += sum / Math.Max(1, n); changeStill += still;
                double kick = 0; int kn = 0;
                for (int i = 0; i < 10; i++)
                {
                    int j = Array.IndexOf(prevC.Players, c.Players[i]);
                    if (j < 0) continue;
                    var v0 = V(prevC, j, prevC.Length); var v1 = V(c, i, 2 * dt);
                    kick += Math.Sqrt((v1.X - v0.X) * (v1.X - v0.X) + (v1.Y - v0.Y) * (v1.Y - v0.Y)); kn++;
                }
                changeKick += kick / Math.Max(1, kn);
            }
            // Acceleration and double-backs, read from the baked paths themselves (every Motion.Step: what the frames
            // interpolate), so the frame grid doesn't add its own jolts.
            var paths = c.Paths!;
            int last = Math.Min(paths[0].Length - 1, (int)(c.Length / Motion.Step));
            for (int i = 0; i < 10; i++)
            {
                var p = paths[i];
                (double X, double Y, double T) ld = default;
                for (int s2 = 2; s2 <= last; s2++)
                {
                    double v1x = (p[s2].X - p[s2 - 1].X) / Motion.Step, v1y = (p[s2].Y - p[s2 - 1].Y) / Motion.Step;
                    double v0x = (p[s2 - 1].X - p[s2 - 2].X) / Motion.Step, v0y = (p[s2 - 1].Y - p[s2 - 2].Y) / Motion.Step;
                    double aa = Math.Sqrt((v1x - v0x) * (v1x - v0x) + (v1y - v0y) * (v1y - v0y)) / Motion.Step;
                    acc.Add(aa);
                    if (aa > Spike) spikes++;
                    double sp = Math.Sqrt(v1x * v1x + v1y * v1y), t = s2 * Motion.Step;
                    if (sp > 6)
                    {
                        if (ld.T > 0 && t - ld.T < 0.4 && (v1x * ld.X + v1y * ld.Y) / sp < -0.5) { reversals++; ld = default; }
                        else ld = (v1x / sp, v1y / sp, t);
                    }
                }
            }
            seconds += c.Length;
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
            prevC = c;
        }
        acc.Sort();
        double Q(double q) => acc[(int)Math.Min(acc.Count - 1, acc.Count * q)];
        double min = seconds / 60;
        return new Stats(min, Q(0.95), Q(0.99), spikes / min, reversals / min, changes,
            changeSpeed / Math.Max(1, changes), changeStill / Math.Max(1, changes), changeKick / Math.Max(1, changes));
    }
}

public class Run290SmoothnessTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run290SmoothnessTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    /// <summary>Before (v0.276.0) on these seeds, read the same way: 278–281 jolts a minute over 45 ft/s² (acceleration
    /// p99 85–86; most of them the spacing pass's step nudges), 1.5 double-backs a minute, and at a change of possession
    /// 1.44–1.50 s of the 3 s around it with at most two of the ten moving (mean speed 5.2–5.3 ft/s).</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Markers_move_smoothly_and_turn_at_once_when_the_ball_changes_hands(int seed)
    {
        var s = SmoothnessProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        Assert.True(s.SpikesPerMin <= 60, $"jolts {s.SpikesPerMin:0.0}/min");
        Assert.True(s.AccP99 <= 40, $"acceleration p99 {s.AccP99:0} ft/s²");
        Assert.True(s.ChangeStill <= 0.6, $"everyone still {s.ChangeStill:0.00} s at a change");
        // Run 379 (#1677): most trips walk it up now (a side runs after about 1 in 4 rebounds at pace 100).
        Assert.True(s.ChangeSpeed >= 6.5, $"mean speed around a change {s.ChangeSpeed:0.0} ft/s");
        Assert.True(s.ReversalsPerMin <= 1, $"double-backs {s.ReversalsPerMin:0.0}/min");
    }

    [Fact]
    public void A_possession_starts_exactly_where_and_how_the_last_one_ended()
    {
        // The smoothing keeps the first sample, and the speed carried in is what the steering starts from.
        var tracks = Enumerable.Range(0, 10).Select(i => new List<(double T, Spot P)> { (0, new Spot(20 + i * 5, 25)), (2, new Spot(20 + i * 5, 40)) }).ToList();
        var start = Enumerable.Range(0, 10).Select(_ => (X: 15.0, Y: 0.0)).ToList();
        var paths = Motion.Run10(tracks, new HashSet<(int, int)>(), Enumerable.Repeat(Motion.Run, 10).ToList(), 3, start);
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal(tracks[i][0].P, paths[i][0]);
            double vx = (paths[i][1].X - paths[i][0].X) / Motion.Step;
            Assert.True(vx > 10, $"slot {i} starts at {vx:0.0} ft/s across the floor (carried 15)");
        }
        var still = Motion.Run10(tracks, new HashSet<(int, int)>(), Enumerable.Repeat(Motion.Run, 10).ToList(), 3);
        Assert.True(Math.Abs(still[0][1].X - still[0][0].X) < 1e-9, "no carried speed: he doesn't drift sideways");
    }

    [Fact]
    public void Only_a_live_change_of_possession_carries_the_speed_in()
    {
        // Review (run 290): a new period, a dead ball or a timeout starts everyone still; a stop or a make with nothing
        // said first carries on.
        int carried = 0, still = 0;
        MovementProbe.Play(5, c =>
        {
            if (c.Input.StartVelocity == null) return;
            bool live = c.Input.How is PossessionStart.AfterStop or PossessionStart.AfterMake && c.Input.Notes.Count == 0;
            Assert.Equal(live, c.Carries);
            if (!live)
            {
                still++;
                // From a stand (the smoothing's first steps blend in his first acceleration: a few ft/s at most).
                double mean = Enumerable.Range(0, 10).Average(i => { var v = c.VelocityOf(i, Motion.Step); return Math.Sqrt(v.X * v.X + v.Y * v.Y); });
                Assert.True(mean < 4, $"{c.Input.How}: the ten start at {mean:0.0} ft/s on average");
            }
            else carried++;
        });
        Assert.True(carried > 50 && still > 5, $"{carried} carried, {still} from a stand");
    }

    [Fact]
    public void When_the_ball_changes_hands_everyone_is_already_running_the_other_way()
    {
        int turns = 0, away = 0, all = 0;
        MovementProbe.Play(5, c =>
        {
            if (c.Next is not (PossessionStart.AfterStop or PossessionStart.AfterMake) || !c.Actions.Any(a => a.Tag == "turn")) return;
            turns++;
            double far = c.HomeOffense ? -1 : 1;   // the other end from the basket this trip attacked
            foreach (var i in Enumerable.Range(0, 10))
            {
                var v = c.VelocityOf(i, c.Length);
                all++;
                if (v.X * far > 2) away++;
            }
        });
        _out.WriteLine($"{turns} changes; {away} of {all} players running towards the other end as the trip ends");
        Assert.True(turns > 50);
        Assert.True(away >= all * 0.6, $"{away} of {all}");
    }
}
