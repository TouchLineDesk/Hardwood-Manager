namespace Hardwood.Core.Engine;

/// <summary>
/// D91 C (run 412): the live-ball seconds between a release and the next thing a side can do with the ball, which a real
/// game clock keeps running through: the shot's flight to the rim (or into a block) and, after a miss, the fight for the
/// rebound. The 2D court draws them at the same lengths (<see cref="Presentation.PossessionChoreographer"/> reads these),
/// so the clock on screen runs through the flight and the rebound instead of standing still.
/// <para>Flights from SportVU 2015-16 (run 379, #1677): about 1.16 s to the rim for a three, 0.96 s (drawn 1.0) for a
/// mid-range jumper; a shot at the rim is 0.45 s; a block is met 0.3 s out and the deflection lands 0.6 s later.</para>
/// </summary>
public static class LiveBall
{
    public const double Three = 1.15, Mid = 1.0, Rim = 0.45, Blocked = 0.9, Rebound = 0.9,
        /// <summary>A miss nobody takes: off the rim (or the block) and over the line (the court's out-of-bounds flight).</summary>
        OutOfBounds = 0.7;

    /// <summary>Seconds from the release until the ball reaches the rim (or the block comes down).</summary>
    public static double Flight(ShotZone zone, bool blocked) =>
        blocked ? Blocked : zone.IsThree() ? Three : zone == ShotZone.Rim ? Rim : Mid;
}
