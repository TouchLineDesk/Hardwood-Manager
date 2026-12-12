using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>D84 B (Danny's chat Dec 9): both kinds of trip at real timing in the pros. Since D83 A a trip after a defensive
/// rebound reaches its first shot in about 9.5 s (SportVU 2015-16), and the other half-court trips were stretched to keep
/// the pace's possessions, so a trip after a make took 16.7 s (real 14.2). The pros now leave those trips at the pace's own
/// mean (<see cref="EngineConfig.HalfCourtStretch"/> 0): the game has more possessions and points, as Danny chose. College
/// and the 40-minute FIBA games keep the stretch (their paces are fitted to real possessions).</summary>
public sealed class AfterMakeTimingTests
{
    private readonly ITestOutputHelper _out;
    public AfterMakeTimingTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_trip_after_a_make_takes_real_time_and_pace_rises()
    {
        var kept = Run380ReboundPaceTests.Measure(60, cfg: new EngineConfig { HalfCourtStretch = 1.0 });
        var now = Run380ReboundPaceTests.Measure(60);
        _out.WriteLine("stretch on (D84 A): " + kept);
        _out.WriteLine("stretch off (D84 B): " + now);
        // Real (SportVU 2015-16): after a make 14.2 s, after a defensive rebound 9.5 s.
        Assert.InRange(Run380ReboundPaceTests.Timing.Median(now.AfterMake), 13.0, 15.5);
        Assert.InRange(Run380ReboundPaceTests.Timing.Median(now.AfterRebound), 8.5, 10.5);
        Assert.True(Run380ReboundPaceTests.Timing.Median(kept.AfterMake) - Run380ReboundPaceTests.Timing.Median(now.AfterMake) >= 1.0);
        // Danny's "about 8%": more possessions (and points with them).
        double rise = now.PossessionsPerGame / kept.PossessionsPerGame;
        Assert.InRange(rise, 1.04, 1.12);
        Assert.True(now.PointsPerGame > kept.PointsPerGame);
    }

    [Fact]
    public void Only_the_48_minute_game_drops_the_stretch()
    {
        var cfg = new EngineConfig();
        Assert.Equal(0.0, cfg.For(Rules.Nba).HalfCourtStretch);
        Assert.Equal(1.0, cfg.For(Rules.Fiba).HalfCourtStretch);
        Assert.Equal(1.0, cfg.For(Rules.FibaNational).HalfCourtStretch);
        Assert.Equal(1.0, cfg.For(Rules.College).HalfCourtStretch);
        Assert.Equal(1.0, cfg.For(Rules.CollegeMadness).HalfCourtStretch);
    }
}
