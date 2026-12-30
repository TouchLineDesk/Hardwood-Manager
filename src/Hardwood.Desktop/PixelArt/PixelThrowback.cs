using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V28 (`claude/danny-pixel-100-ideas-dec28.md`, 80): a ball that went over a baseline and has been called out is caught by somebody in the front row behind the basket, who holds it up and throws it to the man who takes it
/// out. Every one of them really went out there (the choreography's own out of bounds); which of them reach the stands is a look given to it, by a stable hash. It is drawn between the whistle and the throw-in, when the ball lies on
/// the line and nobody has it: no man, clock or result is touched.
/// </summary>
public static class PixelThrowback
{
    /// <summary>One in this many of the balls over a baseline.</summary>
    public const int OneIn = 2;
    /// <summary>How long it takes from the line to his hands and from his hands to the floor (s), the least he keeps it, and how far to the side of its way he may sit (art pixels).</summary>
    public const double Flies = 0.7, Returns = 0.8, Keeps = 0.4, Aside = 46;
    /// <summary>How far he comes out of his row for it (art pixels), and how long that takes (s).</summary>
    public const double Out = 13, Steps = 0.45;
    /// <summary>How high it goes over the straight way there, and back (art pixels).</summary>
    public const double Up = 9, Over = 17;

    /// <summary>One ball in the stands: who has it, and when it crossed the line, in the trip's own seconds (below 0: in the trip before).</summary>
    public sealed record Toss(PixelFan Who, double Crossed)
    {
        public double Caught => Crossed + Flies;
        /// <summary>When it leaves his hands and is down again; not known before the next trip.</summary>
        public double Leaves { get; init; } = double.MaxValue;
        /// <summary>How long it is in the air on its way back.</summary>
        public double Takes { get; init; } = Returns;
        public double Lands => Leaves + Takes;
    }

    /// <summary>The ball this trip ends with in somebody's hands in the stands, or null.</summary>
    public static Toss? Of(Choreography c, PixelArena a, bool covered)
    {
        if (c.OutOfBounds.Count == 0 || c.Drawn is not { } drawn || c.OutOfBounds[^1] is var at && at > c.Length) return null; var ball = drawn.At(at).Ball; bool left = ball.X < 1; if (!left && ball.X < 93 || left && covered || !PixelGestures.OneIn(OneIn, c, 80)) return null;
        // (It was going away from the rim: a few feet further along by the time it is there.)
        double y = PixelArena.Sy(ball.Y) + (ball.Y > 25 ? 12 : -12); PixelFan? who = null; double near = Aside; int lean = PixelGestures.OneIn(2, c, 81) ? 9 : -9;
        foreach (var f in a.Fans) if (Free(f) && f.Dir == (left ? 1 : -1) && Math.Abs(f.Y - y) <= Aside && Math.Abs(f.Y - y - lean) is var d && d < near) (who, near) = (f, d);
        return who == null ? null : new(who, at);
    }
    /// <summary>In the front row at an end with both hands free.</summary>
    private static bool Free(PixelFan f) => f is { From: Seat.Side, Row: 0, Gone: false, Works: false, Gear: FanGear.None, Flag: null, Kid: false, Carries: false, Super: false };

    /// <summary>The same ball as the next trip begins: he throws it so that it is in the hands of the man taking it out as he is ready for it. At a timeout, or if nobody takes it out, straight away.</summary>
    public static Toss Next(Toss was, double length, Choreography c)
    {
        double crossed = was.Crossed - length, soonest = Math.Max(0.35, crossed + Flies + Keeps); double leaves = c.HuddleAt == null && c.InboundFrom != null && c.Ball.Count > 1 && c.Ball[0] is { Mode: BallMode.Loose, Holder: < 0 } ? c.Ball[0].T1 : soonest;
        // (A man who is at the line already has it sooner: he throws it at once, and harder.)
        leaves = Math.Max(soonest, leaves); double has = double.MaxValue; foreach (var s in c.Ball) if (s.Mode == BallMode.Held) { has = s.T0; break; }
        double lands = Math.Min(leaves + Returns, has); leaves = Math.Min(leaves, Math.Max(lands - Returns, crossed + Flies + 0.05)); return was with { Crossed = crossed, Leaves = leaves, Takes = Math.Max(0.05, lands - leaves) };
    }

    /// <summary>How far out of his row he is.</summary>
    public static double Step(Toss k, double t) { double u = Math.Clamp(Math.Min((t - k.Crossed - 0.1) / Steps, (k.Lands - 0.35 - t) / 0.3), 0, 1); return Out * u * u * (3 - 2 * u); }

    /// <summary>Where the ball is in his hands, from his feet: towards the floor, and up (art pixels).</summary>
    public static (double On, double High) Hands(Toss k, double t)
    {
        (double On, double High) low = (12, 27), high = (10, 35), back = (1, 42), gone = (9, 38); static (double, double) Mix((double On, double High) a, (double On, double High) b, double u) { u = Math.Clamp(u, 0, 1); u = u * u * (3 - 2 * u); return (a.On + (b.On - a.On) * u, a.High + (b.High - a.High) * u); }
        if (t > k.Leaves - 0.12) return Mix(back, gone, (t - k.Leaves + 0.12) / 0.12); if (t > k.Leaves - 0.36) return Mix(high, back, (t - k.Leaves + 0.36) / 0.22);
        double held = t - k.Caught - 0.12; var at = Mix(low, high, held / 0.3); return held > 0.3 ? (at.Item1, at.Item2 + Bob(held - 0.3, k.Leaves - 0.36 - t)) : at;
    }
    /// <summary>He shakes it over his head: nothing as it gets there and as he goes to throw it.</summary>
    private static double Bob(double since, double left) => 2 * Math.Sin(since * 11) * Math.Clamp(Math.Min(since, left) / 0.2, 0, 1);
}
