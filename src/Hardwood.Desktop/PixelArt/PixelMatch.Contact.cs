using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V27: the ball with a man who is down on the floor, and his hips into the man behind him at a box-out.</summary>
public sealed partial class PixelMatch
{
    /// <summary>Where the ball is in the hands of a man who is down (art pixels: on the picture, and how high).</summary>
    private static (double X, double Y, double High) Held(PixelBeats.Beat low, double t, Man m, double fx, double fy) { var (l, b) = m.Art.Built; var (body, way) = PixelContact.At(low, t, l, b); return (fx + body.BallX * way, fy + 1, Math.Max(3, body.BallY)); }

    /// <summary>A blocked shot a man is diving for: it hops along the floor, lower each time, to where his hands will be. (The choreography has it come up to a standing man's hands.)</summary>
    private bool Loose(ChoreoFrame f, Man[] men, double t, ref double x, ref double y, ref double high)
    {
        if (_beats?.DivesFor(t) is not { } d || f.Script is not { } c) return false;
        double u = Math.Clamp((t - d.At + 0.5) / 0.5, 0, 1), k = u * u; var at = c.PositionOf(d.Slot, d.At); var to = Held(d, d.At, men[d.Slot], PixelArena.Sx(at.X), PixelArena.Sy(at.Y)); var (had, _, _) = c.Drawn!.At(d.At);
        x += (to.X - PixelArena.Sx(had.X)) * k; y += (to.Y - PixelArena.Sy(had.Y)) * k; high = 3 + 7 * Math.Abs(Math.Sin(Math.PI * 2 * u)) * (1 - 0.6 * u) + (to.High - 3) * k; return true;
    }

    /// <summary>A pass thrown from his knee starts where he has it, and is any other pass by the time it is there.</summary>
    private void FromTheFloor(ChoreoFrame f, Man[] men, PixelBeats.Beat pass, double t, ref double x, ref double y, ref double high)
    {
        if (f.Script is not { } c || _beats!.Low(pass.Slot, pass.At) is not { } low) return;
        double left = 1 - Math.Clamp((t - pass.At) / Math.Max(0.05, pass.End - pass.At), 0, 1), w = PixelContact.Carries(low, pass.At) * left; var at = c.PositionOf(pass.Slot, pass.At); var from = Held(low, pass.At, men[pass.Slot], PixelArena.Sx(at.X), PixelArena.Sy(at.Y)); var (had, z, _) = c.Drawn!.At(pass.At);
        x += (from.X - PixelArena.Sx(had.X)) * w; y += (from.Y - PixelArena.Sy(had.Y)) * w; high += (from.High - Lift(z, 13, PixelArena.Rim + 3)) * w;
    }

    /// <summary>How far his body goes back over his feet, into the man he is holding off (art pixels).</summary>
    private (double X, double Y) Hips(int slot, double t)
    {
        if (_beats?.Of(slot, t) is not { Act: Act.Box, With: >= 0 } b) return default; var c = _beats.Script; var to = Towards(c.PositionOf(slot, t), c.PositionOf(b.With, t)); double k = 2 * PixelContact.Ease(b, t); return (to.X * k, to.Y * k);
    }


    /// <summary>A man on the floor throws a longer shadow (art pixels each way).</summary>
    private static double Wider(in Pose p) => p.Low is { } low ? (low.Act == Act.Dive ? 7 : 4) * Math.Clamp(Math.Min((p.T + low.At - low.From) / 0.2, (low.To - low.At - p.T) / 0.3), 0, 1) : 0;
}
