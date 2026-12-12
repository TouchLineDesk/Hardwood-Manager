using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>D91 C (Danny's notebook `danny-d91-c-dec12`, run 412): keep D84 B's real trip timing and bring the NBA back to
/// real possessions by charging the clock a real game runs while the ball is live but no trip is being timed: a shot's
/// flight to the rim and the fight for the rebound (time to the first shot stops at the release). The 2D court runs its
/// clock through the same seconds (it stood still through them), and possessions join without a jump in the clock.
/// Free throws, timeouts and whistles stop a real clock and are not charged.</summary>
public sealed class LiveBallClockTests
{
    private readonly ITestOutputHelper _out;
    public LiveBallClockTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Every_game_runs_the_clock_through_the_live_ball()
    {
        // Run 415 (D91 C part 3): college and the 40-minute games too, with the trip credit that keeps their paces.
        var cfg = new EngineConfig();
        foreach (var r in new[] { Rules.Nba, Rules.Fiba, Rules.FibaNational, Rules.College, Rules.CollegeMadness })
            Assert.Equal(1.0, cfg.For(r).LiveBallClock);
    }

    [Fact]
    public void The_court_draws_the_flights_the_engine_charges()
    {
        Assert.Equal(LiveBall.Three, PossessionChoreographer.ShotFlight);
        Assert.Equal(LiveBall.Mid, PossessionChoreographer.MidFlight);
        Assert.Equal(LiveBall.Rebound, PossessionChoreographer.ReboundTime);
        Assert.Equal(LiveBall.Rim, LiveBall.Flight(ShotZone.Rim, false));
        Assert.Equal(LiveBall.Blocked, LiveBall.Flight(ShotZone.CornerThree, true));
    }

    /// <summary>A rebound comes the flight plus the scramble after the release on the clock (every game from run 415).</summary>
    [Fact]
    public void A_rebound_comes_after_the_flight_and_the_scramble()
    {
        int checkedPairs = 0;
        foreach (var (rules, charged) in new[] { (Rules.Nba, true), (Rules.College, true), (Rules.Fiba, true) })   // run 415: all
        {
            var r = PlayOne(rules, 4100);
            for (int i = 1; i < r.Plays.Count; i++)
            {
                var shot = r.Plays[i - 1]; var reb = r.Plays[i];
                if (shot.Kind != PlayKind.Shot || shot.Made || reb.Kind is not (PlayKind.OffensiveRebound or PlayKind.DefensiveRebound) || reb.Period != shot.Period) continue;
                double want = charged ? LiveBall.Flight(shot.Zone, shot.Blocked) + LiveBall.Rebound : 0;
                double got = shot.Clock - reb.Clock;
                if (reb.Clock <= 0) continue;   // the horn came first
                Assert.True(Math.Abs(got - want) < 1e-6, $"{rules.Periods}-period game: rebound {got:0.00} s after the release (want {want:0.00})");
                checkedPairs++;
            }
        }
        Assert.True(checkedPairs > 100, $"{checkedPairs} shot/rebound pairs");
    }

    private static GameResult PlayOne(Rules rules, int seed)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        var live = new GameSimulator().StartLive(h, a, rules, (ulong)seed, new DateOnly(2026, 11, 5));
        live.Finish();
        return live.Result;
    }

    /// <summary>Real possessions and points again with D84 B's trip timing (2024-25: ~99 a team, ~114 points).</summary>
    [Fact]
    public void Real_timing_and_real_pace_together()
    {
        var off = Run380ReboundPaceTests.Measure(60, cfg: new EngineConfig { LiveBallClock = 0 });
        var on = Run380ReboundPaceTests.Measure(60);
        _out.WriteLine("live ball off (D84 B): " + off);
        _out.WriteLine("live ball on (D91 C):  " + on);
        Assert.InRange(Run380ReboundPaceTests.Timing.Median(on.AfterMake), 13.0, 15.5);
        Assert.InRange(Run380ReboundPaceTests.Timing.Median(on.AfterRebound), 8.5, 10.5);
        Assert.InRange(on.PossessionsPerGame / 2, 95.5, 102.5);
        Assert.InRange(on.PossessionsPerGame / off.PossessionsPerGame, 0.88, 0.95);
    }

    /// <summary>The picture: the clock runs while a shot is in the air and joins the next possession without a jump; the
    /// markers keep their speeds and their spacing (the probe's own limits).</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void The_clock_on_the_court_runs_through_the_flight_and_never_jumps(int seed)
    {
        var on = ClockPicture.Measure(seed, null);
        var off = ClockPicture.Measure(seed, new EngineConfig { CoachDecisionChance = 0, VeteranRestBase = 0, VeteranRestPerYear = 0, VeteranRestMax = 0, StarRestChance = 0, HalfCourtStretch = 1.0, LiveBallClock = 0 });
        _out.WriteLine("live ball off: " + off);
        _out.WriteLine("live ball on:  " + on);
        // An and-one's whistle stops the clock as the ball flies (about 1 shot in 25), as it does in a real game.
        Assert.True(on.FrozenFlightShare < 0.10, $"{on.FrozenFlightShare:P0} of flight time with the clock stopped");
        Assert.True(off.FrozenFlightShare > 0.8, "before, the clock stood still through the flights");
        Assert.True(on.SeamJumpMax < 0.05, $"the clock jumped {on.SeamJumpMax:0.00} s between two possessions");
        Assert.True(on.RanAtTheLine < 0.01, $"the clock ran {on.RanAtTheLine:0.00} s while men were at the line");
        Assert.True(on.ClockRateMax <= 1.05, $"the clock ran {on.ClockRateMax:0.0}× real time somewhere in a flight");
        Assert.True(on.Moves.P99 <= Motion.Sprint, $"p99 {on.Moves.P99:0.0} ft/s");
        Assert.True(on.Moves.Max <= 60, $"fastest frame {on.Moves.Max:0} ft/s");
    }
}

/// <summary>D91 C (run 412): the game clock as the 2D court shows it.</summary>
public static class ClockPicture
{
    public sealed record Stats(MovementProbe.Stats Moves, double FlightSeconds, double FrozenFlightShare, int Seams, double SeamJumpMax, double ClockRateMax, double RanAtTheLine)
    {
        public override string ToString() =>
            $"flights {FlightSeconds:0} s on screen, clock stopped through {FrozenFlightShare:P0} of it; {Seams} seams, largest clock jump {SeamJumpMax:0.00} s; " +
            $"fastest clock in a flight {ClockRateMax:0.00}× real; clock run during free throws {RanAtTheLine:0.00} s; markers: {Moves}";
    }

    public static Stats Measure(int seed, EngineConfig? cfg, Rules? rules = null)
    {
        double flight = 0, frozen = 0, jump = 0, rate = 0, line = 0;
        int seams = 0;
        Choreography? prev = null;
        var moves = MovementProbe.Play(seed, c =>
        {
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && !b.FreeThrow))
            {
                double len = b.T1 - b.T0;
                if (len <= 0.05) continue;
                double ran = c.ClockAt(b.T0) - c.ClockAt(b.T1);
                flight += len;
                if (ran < 0.01) frozen += len;
                if (c.ClockAt(b.T1) > 0.01) rate = Math.Max(rate, ran / len);   // a shot at the horn runs out the period
            }
            // Review (run 412): a free throw stops the clock, also before a miss that goes out of bounds.
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && b.FreeThrow))
                line += Math.Max(0, c.ClockAt(b.T0 - 0.9) - c.ClockAt(b.T1));
            if (prev != null && prev.Next != PossessionStart.PeriodStart)
            {
                seams++;
                jump = Math.Max(jump, Math.Abs(prev.ClockAt(prev.Length) - c.Input.StartClock));
            }
            prev = c;
        }, cfg: cfg, rules: rules);
        return new Stats(moves, flight, flight == 0 ? 0 : frozen / flight, seams, jump, rate, line);
    }
}
