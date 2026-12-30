using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V25 (`claude/danny-pixel-100-ideas-dec28.md`, 13 and 14): what a man's feet do just before a shot: a euro step round the man in front of him, a step back or to the side behind the three-point line. The choreography runs him
/// off the line and in to the rim by itself; this finds the moments where that is one of these, and gives them their pose. Nobody is moved: his feet are where the game has them, and in a euro step only his body goes from side to side over them.
/// Like the sort of a shot it never looks at whether the shot went in or was blocked.
/// </summary>
public static class PixelSteps
{
    /// <summary>He has a man in front of him, this near (ft), and is this quick (ft/s) for a euro step; and the least he needs for it (the average of his Ball Handling and Agility, 1 to 20).</summary>
    public const double InFront = 7, Runs = 7, Handles = 13;
    /// <summary>He is still going back or across this fast (ft/s) for a step back, with a man this near as he starts it (ft), and the least he needs for it (Ball Handling and Shot Creation).</summary>
    public const double Goes = 3.5, Guarded = 6, Creates = 13;
    /// <summary>When his body starts over to the first side (he may still have a hand on his last dribble), when the second step is down, and when it is a shot like any other again (s before the release).</summary>
    public const double First = 0.64, Second = 0.26, Up = 0.3;
    /// <summary>How long a hop takes, and when he must be down again to shoot (s before the release); how long before it he squares up.</summary>
    public const double Hops = 0.26, Down = 0.27, Squares = 0.32;
    /// <summary>How far his body goes over his feet (ft).</summary>
    public const double Far = 0.95;

    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>The step before a shot from the field, if there was one. <see cref="PixelBeats.Beat.Off"/> is the way of it, a unit vector on the court: the first side of a euro step, or the way he hops.</summary>
    public static PixelBeats.Beat? Of(Choreography c, PixelBeats.Beat shot, PlayEvent e)
    {
        int i = shot.Slot; double at = shot.At; if (c.Drawn is not { } d || at < 1.2 || shot.Shot == ShotKind.Reverse) return null;
        // (He has it off the dribble: one who catches it and goes up has no time for either.)
        double last = -1; foreach (var b in d.Bounces) if (b.Holder == i && b.T < at) last = Math.Max(last, b.T);
        if (last < at - 0.95 || d.At(at - 0.8).Holder != i) return null;
        var a = c.Players[i].Attributes; var rim = Rim(i);
        if (e.Zone == ShotZone.Rim)
        {
            var from = c.PositionOf(i, at - 0.7); var v = c.VelocityOf(i, at - 0.6); double speed = Math.Sqrt(v.X * v.X + v.Y * v.Y), gap = from.DistanceTo(rim);
            if (speed < Runs || gap < 5 || (a[Attr.BallHandling] + a[Attr.Agility]) / 2.0 < Handles || PixelShots.Lot(c.Players[i].Id, e.Period, (int)Math.Round(e.Clock * 10), 13) >= 0.6) return null;
            // The man in front of him: nearer the rim, and not off to the side.
            double ux = (rim.X - from.X) / gap, uy = (rim.Y - from.Y) / gap, near = InFront, across = 0;
            for (int k = 0; k < 5; k++) { var q = c.PositionOf(i < 5 ? 5 + k : k, at - 0.6); double on = (q.X - from.X) * ux + (q.Y - from.Y) * uy, off = -(q.X - from.X) * uy + (q.Y - from.Y) * ux, far = q.DistanceTo(from); if (on > 0.5 && Math.Abs(off) < on * 1.2 && far < near) (near, across) = (far, off == 0 ? 0.01 : off); }
            if (across == 0) return null;
            // At him first, then round the other side.
            double s = Math.Sign(across); return new(i, Act.Euro, Math.Max(last + 0.14, at - First), at - Up, at, at, 0) { Off = (-uy * s, ux * s) };
        }
        if (e.Zone is not (ShotZone.CornerThree or ShotZone.AboveBreakThree) || shot.Shot != ShotKind.Plain || (a[Attr.BallHandling] + a[Attr.ShotCreation]) / 2.0 < Creates) return null;
        // He lands when he has all but stopped, or when he must.
        double Speed(double t) { var v = c.VelocityOf(i, t); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }
        double down = at - Down; while (down > at - 0.45 && Speed(down) < 1.5) down -= 0.02;
        double go = down - Hops; var w = c.VelocityOf(i, go + Hops * 0.4); double pace = Math.Sqrt(w.X * w.X + w.Y * w.Y); if (pace < Goes || last > go - 0.02) return null;
        var spot = c.PositionOf(i, go); double r = Math.Max(1, spot.DistanceTo(rim)), way = ((spot.X - rim.X) * w.X + (spot.Y - rim.Y) * w.Y) / r / pace;
        if (way < -0.35) return null;   // (going in at the rim: a pull-up)
        double guard = 99; for (int k = 0; k < 5; k++) guard = Math.Min(guard, c.PositionOf(i < 5 ? 5 + k : k, go).DistanceTo(spot)); if (guard > Guarded) return null;
        return new(i, Act.Hop, go - Squares, down, go, down, 7) { Off = (w.X / pace, w.Y / pace) };
    }

    /// <summary>A hop more to the side than away from the rim.</summary>
    public static bool Sideways(Choreography c, PixelBeats.Beat hop) { var p = c.PositionOf(hop.Slot, hop.At); var rim = Rim(hop.Slot); return ((p.X - rim.X) * hop.Off.X + (p.Y - rim.Y) * hop.Off.Y) / Math.Max(1, p.DistanceTo(rim)) < 0.7; }

    /// <summary>How far to the first side he is in a euro step (−1 to 1) at <paramref name="t"/>: over to it, across to the other, and over his feet again as he goes up.</summary>
    public static double Side(PixelBeats.Beat b, double t)
    {
        double left = b.At - t, one = First - 0.18; if (b.Act != Act.Euro || left is >= First or <= 0.02) return 0;
        return left > one ? Smooth((First - left) / (First - one)) : left > Second ? 1 - 2 * Smooth((one - left) / (one - Second)) : -1 + Smooth((Second - left) / (Second - 0.02));
    }
    /// <summary>Where his body is over his feet (art pixels).</summary>
    public static (double X, double Y) Sway(PixelBeats.Beat b, double t) { double s = Side(b, t) * Far; return (b.Off.X * PixelArena.FootX * s, b.Off.Y * PixelArena.FootY * s); }
    /// <summary>The ball goes further than he does, from hip to hip (art pixels).</summary>
    public static (double X, double Y) Sweep(PixelBeats.Beat b, double t) { double s = Side(b, t) * Smooth((t - b.From) / 0.12); return (b.Off.X * 6 * s, b.Off.Y * 4 * s); }
}
