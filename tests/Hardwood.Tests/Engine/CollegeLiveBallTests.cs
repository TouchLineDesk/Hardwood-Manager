using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>D91 C part 3 (Danny's notebook `danny-d91-c-dec12`, run 415): college and the 40-minute FIBA games run the
/// clock through a shot's flight and the rebound, as the NBA has since run 412. Their paces are fitted to real possession
/// counts, so the live-ball seconds come back off the half-court trip (<see cref="EngineConfig.LiveBallTripCredit"/>):
/// the possessions hold, and the 2D court's clock runs through the flights without a jump.</summary>
public sealed class CollegeLiveBallTests
{
    private readonly ITestOutputHelper _out;
    public CollegeLiveBallTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Only_the_fitted_games_take_the_trip_credit()
    {
        var cfg = new EngineConfig();
        Assert.Equal(0.0, cfg.For(Rules.Nba).LiveBallTripCredit);   // the NBA's real pace comes from the clock (run 412)
        foreach (var r in new[] { Rules.Fiba, Rules.FibaNational, Rules.College, Rules.CollegeMadness })
            Assert.Equal(cfg.CollegeLiveBallTripCredit, cfg.For(r).LiveBallTripCredit);
        Assert.InRange(cfg.CollegeLiveBallTripCredit, 0.9, 1.0);
    }

    /// <summary>The 40-minute games keep their possessions within 1.5% (`hardwood fibabox`/`collegebox`: within 0.4%),
    /// where the clock alone would cost about 7%.</summary>
    [Theory]
    [InlineData("fiba")]
    [InlineData("national")]
    public void The_forty_minute_games_keep_their_pace(string which)
    {
        var rules = which == "fiba" ? Rules.Fiba : Rules.FibaNational;
        double off = Possessions(rules, new EngineConfig { CollegeLiveBallClock = 0, CollegeLiveBallTripCredit = 0 });
        double clockOnly = Possessions(rules, new EngineConfig { CollegeLiveBallTripCredit = 0 });
        double on = Possessions(rules, new EngineConfig());
        _out.WriteLine($"{which}: possessions a side, live ball off {off:0.0}, clock only {clockOnly:0.0}, clock + credit {on:0.0}");
        Assert.InRange(clockOnly / off, 0.88, 0.96);
        Assert.InRange(on / off, 0.985, 1.015);
    }

    /// <summary>Review (run 415): college under its own rules keeps its possessions too, and a trip after a defensive
    /// rebound stays quicker than one after a make (the flat credit takes the same seconds off both).</summary>
    [Fact]
    public void College_keeps_its_pace_and_its_trip_shape()
    {
        var off = Run380ReboundPaceTests.Measure(300, Rules.College, new EngineConfig { CollegeLiveBallClock = 0, CollegeLiveBallTripCredit = 0 });
        var on = Run380ReboundPaceTests.Measure(300, Rules.College);
        _out.WriteLine($"college off: {off}\ncollege on:  {on}");
        Assert.InRange(on.PossessionsPerGame / off.PossessionsPerGame, 0.985, 1.015);
        double ratio = Run380ReboundPaceTests.Timing.Median(on.AfterRebound) / Run380ReboundPaceTests.Timing.Median(on.AfterMake);
        Assert.InRange(ratio, 0.45, 0.75);
    }

    private static double Possessions(Rules rules, EngineConfig cfg)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var clubs = l.Teams.ToList();
        var sim = new GameSimulator(cfg); var rng = new Rng(415);
        double poss = 0; int sides = 0;
        for (int i = 0; i < 150; i++)
        {
            var h = clubs[i % clubs.Count]; var a = clubs[(i * 7 + 3) % clubs.Count]; if (a == h) a = clubs[(i + 1) % clubs.Count];
            var r = sim.Simulate(h, a, rules, rng.NextULong());
            foreach (var b in new[] { r.Home, r.Away }) { sides++; poss += b.FGA - b.OReb + b.Turnovers + 0.44 * b.FTA; }
        }
        return poss / sides;
    }

    /// <summary>The picture under college rules (the standing rule): the clock runs through the flights and never jumps
    /// between possessions, stops at the line, and the markers keep their speeds.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void The_college_court_runs_the_clock_through_the_flight(int seed)
    {
        var on = ClockPicture.Measure(seed, null, Rules.College);
        var off = ClockPicture.Measure(seed, MovementProbeOff(), Rules.College);
        _out.WriteLine("college, live ball off: " + off);
        _out.WriteLine("college, live ball on:  " + on);
        Assert.True(off.FrozenFlightShare > 0.8, "before, the college clock stood still through the flights");
        Assert.True(on.FrozenFlightShare < 0.10, $"{on.FrozenFlightShare:P0} of flight time with the clock stopped");
        Assert.True(on.SeamJumpMax < 0.05, $"the clock jumped {on.SeamJumpMax:0.00} s between two possessions");
        Assert.True(on.RanAtTheLine < 0.01, $"the clock ran {on.RanAtTheLine:0.00} s while men were at the line");
        Assert.True(on.ClockRateMax <= 1.05, $"the clock ran {on.ClockRateMax:0.0}× real time somewhere in a flight");
        Assert.True(on.Moves.P99 <= MovementProbe.Sprint, $"p99 {on.Moves.P99:0.0} ft/s");
        Assert.True(on.Moves.P99 <= off.Moves.P99 + 1.0, $"p99 {off.Moves.P99:0.0} → {on.Moves.P99:0.0} ft/s");
        Assert.True(on.Moves.Jumps <= off.Moves.Jumps, $"jumps {off.Moves.Jumps} → {on.Moves.Jumps}");
    }

    private static EngineConfig MovementProbeOff()
    {
        var c = MovementProbe.NoRest;
        c.CollegeLiveBallClock = 0; c.CollegeLiveBallTripCredit = 0;
        return c;
    }
}
