using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>
/// D91 C part 2 (run 414, Danny's note `danny-d91-c-dec12`: "the stoppages play out on the 2D court, not skipped", and his
/// standing rule: measure the picture before and after). A timeout sends both fives to their huddles; after it and after
/// any dead ball the ten walk back and the ball is inbounded from where it went dead, with the clock stopped until the
/// catch. Before, the ball jumped into the point guard's hands and the clock ran from the first frame.
/// </summary>
public sealed class StoppagePictureTests
{
    private readonly ITestOutputHelper _out;
    public StoppagePictureTests(ITestOutputHelper output) => _out = output;

    // Run 482 (H666): seed 3 → 5. Seed 3's game now has no timeout at all (stretch bigs make it another game), and this
    // test needs one to draw; seeds 5, 7 and 11 each have some.
    [Theory]
    [InlineData(5, false)]
    [InlineData(7, false)]
    [InlineData(5, true)]   // visual run V7: the pixel view's benches, along the far sideline
    [InlineData(7, true)]
    public void Dead_balls_and_timeouts_play_out_on_the_court(int seed, bool farBenches)
    {
        var before = StoppagePicture.Measure(seed, stoppages: false, farBenches);
        var after = StoppagePicture.Measure(seed, stoppages: true, farBenches);
        _out.WriteLine("before: " + before);
        _out.WriteLine("after:  " + after);

        Assert.True(after.DeadStarts > 10, $"only {after.DeadStarts} dead-ball starts");
        Assert.True(after.Timeouts > 0, "no timeout in the game");
        // Every dead ball and timeout is inbounded on the court, and the clock waits for the catch.
        Assert.Equal(after.DeadStarts + after.TimeoutStarts, after.Inbounds);
        Assert.True(after.ClockBeforeCatch < 0.01, $"the clock ran {after.ClockBeforeCatch:0.00} s before an inbound was caught");
        Assert.True(after.InbounderOffLine < 2.5, $"an inbounder passed from {after.InbounderOffLine:0.0} ft inside the line");
        // The ball no longer jumps into a man's hands at the seam.
        // (Run 559: nor for a caller who doesn't ask for the stoppages: it is thrown to him.)
        Assert.True(before.SeamBallJumpMax < 1, $"without them it jumped {before.SeamBallJumpMax:0} ft");
        Assert.True(after.SeamBallJumpMax < 1, $"the ball jumped {after.SeamBallJumpMax:0.0} ft at a dead-ball seam");
        // Both fives reach their huddles.
        Assert.Equal(after.Timeouts, after.Huddles);
        // The markers keep the probe's limits (no whiplash) and their spacing.
        Assert.True(after.Moves.P99 <= Motion.Sprint, $"p99 {after.Moves.P99:0.0} ft/s");
        Assert.True(after.Moves.Max <= 60, $"fastest frame {after.Moves.Max:0} ft/s");
        Assert.True(after.Moves.Jumps <= before.Moves.Jumps, $"jumps {before.Moves.Jumps} → {after.Moves.Jumps}");
        Assert.True(after.Moves.OverlapShare <= before.Moves.OverlapShare + 0.01, $"touching {before.Moves.OverlapShare:P1} → {after.Moves.OverlapShare:P1}");
        Assert.True(after.Moves.HardMet >= before.Moves.HardMet - 0.02, $"play keys met {before.Moves.HardMet:P1} → {after.Moves.HardMet:P1}");
    }

    [Fact]
    public void Old_callers_start_the_trip_as_before()
    {
        // ShowStoppages off (the default): the same choreography as before run 414, frame for frame.
        var a = StoppagePicture.Measure(5, stoppages: false);
        Assert.Equal(0, a.Inbounds);
        Assert.Equal(0, a.Huddles);
    }
}

/// <summary>Run 414: the dead balls as the 2D court shows them (over <see cref="MovementProbe"/>'s game).</summary>
public static class StoppagePicture
{
    public sealed record Stats(MovementProbe.Stats Moves, int DeadStarts, int TimeoutStarts, int Timeouts, int Inbounds, int Huddles,
        double SeamBallJumpMax, double SeamBallJumpMean, double ClockBeforeCatch, double InbounderOffLine, double StoppedSeconds)
    {
        public override string ToString() =>
            $"{DeadStarts} dead-ball starts, {Timeouts} timeouts ({TimeoutStarts} not after a dead ball); inbounds drawn {Inbounds}, huddles {Huddles}; " +
            $"ball jump at those seams max {SeamBallJumpMax:0.0} ft (mean {SeamBallJumpMean:0.0}); clock run before a catch {ClockBeforeCatch:0.00} s; " +
            $"inbounder at most {InbounderOffLine:0.0} ft inside the line; stopped-clock time on screen {StoppedSeconds / 60:0.0} min; markers: {Moves}";
    }

    public static Stats Measure(int seed, bool stoppages, bool farBenches = false)
    {
        int dead = 0, toStarts = 0, timeouts = 0, inbounds = 0, huddles = 0;
        double jumpMax = 0, jumpSum = 0, clock = 0, offLine = 0, stopped = 0;
        int jumpN = 0;
        Choreography? prev = null;
        var moves = MovementProbe.Play(seed, c =>
        {
            // K93 (run 539): a period's last play after a basket is set up with the clock stopped too.
            bool deadStart = c.Input.Events.Count > 0 && (c.Input.How == PossessionStart.DeadBall || c.LastPlay && c.Input.How == PossessionStart.AfterMake);
            if (deadStart) dead++;
            if (c.Input.Timeout && c.Input.How != PossessionStart.PeriodStart && c.Input.Events.Count > 0)
            {
                timeouts++;
                if (!deadStart) toStarts++;
            }
            if (prev != null && (deadStart || c.Input.Timeout) && c.Input.How != PossessionStart.PeriodStart)
            {
                double j = prev.Sample(prev.Length).Ball.DistanceTo(c.Sample(0).Ball);
                jumpMax = Math.Max(jumpMax, j); jumpSum += j; jumpN++;
            }
            if (c.InboundCaught is { } caught)
            {
                inbounds++;
                clock = Math.Max(clock, c.ClockAt(0) - c.ClockAt(caught));
                stopped += caught;
                var pass = c.Ball.First(b => b.Mode == BallMode.Pass && b.Holder == c.Inbounder);
                var at = c.PositionOf(c.Inbounder, pass.T0);
                double line = Math.Min(Math.Min(at.X, 94 - at.X), Math.Min(at.Y, 50 - at.Y));
                offLine = Math.Max(offLine, line);
            }
            if (c.HuddleAt is { } h)
            {
                double mid = h + PossessionChoreographer.HuddleHold / 2;
                bool all = Enumerable.Range(0, 10).All(k =>
                {
                    var hub = new Spot(47 + (k < 5 ? -12 : 12), 44.0 + PossessionChoreographer.HuddleRadius * 0.6 - PossessionChoreographer.HuddleRadius * 0.5);
                    hub = c.Input.ByBench(hub);
                    return c.PositionOf(k, mid).DistanceTo(hub) < PossessionChoreographer.HuddleRadius + 3;
                });
                if (all) huddles++;
            }
            prev = c;
        }, stoppages: stoppages, farBenches: farBenches);
        return new Stats(moves, dead, toStarts, timeouts, inbounds, huddles, jumpMax, jumpN == 0 ? 0 : jumpSum / jumpN, clock, offLine, stopped);
    }
}
