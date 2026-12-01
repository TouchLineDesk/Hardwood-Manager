using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 283 (Danny's Dec 1 note `-2d-movement`): plays whole games through the choreographer the way the live
/// page does (each possession starts where the last one left everyone) and measures how the markers move: speeds in
/// feet per second at 1×, how long anyone runs faster than a sprint, jumps, and markers drawn on top of each other.</summary>
public static class MovementProbe
{
    public sealed record Stats(int Possessions, double Seconds, double P50, double P95, double P99, double Max,
        double OverSprintShare, int Jumps, double OverlapShare, double StackedShare, double HardMet, double HardLateP95, double ShotMet, int OffMiss, int DefMiss)
    {
        public override string ToString() =>
            $"{Possessions} possessions, {Seconds / 60:0.0} min at 1×; speed ft/s p50 {P50:0.0}, p95 {P95:0.0}, p99 {P99:0.0}, max {Max:0}; " +
            $"over 24 ft/s {OverSprintShare:P1} of player-time; jumps (>40 ft/s) {Jumps}; markers touching {OverlapShare:P1}, stacked (<1 ft) {StackedShare:P2} of frames; play keys met within 3 ft {HardMet:P1} (p95 miss {HardLateP95:0.0} ft; offence {OffMiss}, defence {DefMiss} missed); shots from the planned spot (3 ft) {ShotMet:P1}";
    }

    /// <summary>A sprint: about 16 mph. NBA players' top game speeds are 15–20 mph (22–29 ft/s); 24 is a hard run.</summary>
    public const double Sprint = 24;
    /// <summary>A marker's radius on the court is 1.05 ft (MatchCourt), so two touch when their centres are closer than 2.1.</summary>
    public const double Touch = 2.1;

    public static Stats Play(int seed, Func<Team, Team, (Team, Team)>? setup = null)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        setup?.Invoke(h, a);
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0;
        var speeds = new List<double>();
        int jumps = 0, frames = 0, touching = 0, stacked = 0;
        double seconds = 0;
        var misses = new List<double>();
        var shots = new List<double>();
        int offMiss = 0, defMiss = 0;
        while (!live.Complete)
        {
            int before = r.Plays.Count; double elapsed = r.Elapsed;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double duration = Math.Max(0, r.Elapsed - elapsed);
            double end = events.Count > 0 ? events[^1].Clock : live.Clock;
            var input = new PossessionInput(index++, r.Seed, events, end + duration, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                0, 0, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
            };
            var c = PossessionChoreographer.Build(input);
            const double dt = 1.0 / 30;
            var prev = c.Sample(0);
            for (double t = dt; t <= c.Length; t += dt)
            {
                var f = c.Sample(t);
                frames++;
                bool touch = false, stack = false;
                for (int i = 0; i < 10; i++)
                {
                    double v = f.Players[i].DistanceTo(prev.Players[i]) / dt;
                    speeds.Add(v);
                    if (v > 40) jumps++;
                    for (int j = i + 1; j < 10; j++)
                    {
                        double d = f.Players[i].DistanceTo(f.Players[j]);
                        if (d < Touch) touch = true;
                        if (d < 1) stack = true;
                    }
                }
                if (touch) touching++;
                if (stack) stacked++;
                prev = f;
            }
            foreach (var (slot, key) in c.HardKeys)
            {
                var k = c.Tracks[slot][key];
                double m = c.PositionOf(slot, k.T).DistanceTo(k.P);
                misses.Add(m);
                if (m > 3) { if (slot / 5 == (c.HomeOffense ? 0 : 1)) offMiss++; else defMiss++; }
            }
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow && b.Holder >= 0))
            {
                var plan = c.Tracks[b.Holder].Where(k => k.T <= b.T0 + 0.01).Last().P;
                shots.Add(c.PositionOf(b.Holder, b.T0).DistanceTo(plan));
            }
            seconds += c.Length;
            spots = c.FinalSpots(); next = c.Next; ballWith = c.EndHolder;
        }
        speeds.Sort();
        double Q(double q) => speeds[(int)Math.Min(speeds.Count - 1, speeds.Count * q)];
        return new Stats(index, seconds, Q(0.5), Q(0.95), Q(0.99), speeds[^1], speeds.Count(v => v > Sprint) / (double)speeds.Count, jumps,
            touching / (double)Math.Max(1, frames), stacked / (double)Math.Max(1, frames),
            misses.Count(m => m <= 3) / (double)Math.Max(1, misses.Count), misses.OrderBy(m => m).ElementAtOrDefault((int)(misses.Count * 0.95)),
            shots.Count(m => m <= 3) / (double)Math.Max(1, shots.Count), offMiss, defMiss);
    }
}

public class Run283MovementProbeTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run283MovementProbeTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    /// <summary>Before (v0.269.0) on these seeds: p99 69/65 ft/s, single frames up to 590/697 ft/s, 6.1% of player-time
    /// over 24 ft/s, two markers touching in 29%/39% of frames, shots 70–80% from their planned spot.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Markers_run_at_believable_speeds_keep_their_spacing_and_shoot_from_the_plays_spot(int seed)
    {
        var s = MovementProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        Assert.True(s.P99 <= Motion.Run + 1, $"p99 {s.P99:0.0} ft/s");
        Assert.True(s.Max <= 60, $"fastest frame {s.Max:0} ft/s");
        Assert.True(s.OverSprintShare < 0.01, $"over a sprint {s.OverSprintShare:P1}");
        Assert.True(s.Jumps <= 5, $"{s.Jumps} jumps");
        Assert.True(s.OverlapShare < 0.02, $"touching {s.OverlapShare:P1}");
        Assert.True(s.ShotMet >= 0.93, $"shots from the planned spot {s.ShotMet:P1}");
    }

    [Fact]
    public void The_same_possession_runs_the_same_paths()
    {
        var a = MovementProbe.Play(5); var b = MovementProbe.Play(5);
        Assert.Equal(a, b);
    }
}
