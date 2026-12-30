using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>How a pass is thrown.</summary>
public enum PassKind { Chest, Bounce, Overhead, OneHand, NoLook, Behind, Lob }

/// <summary>
/// Visual run V24 (`claude/danny-pixel-100-ideas-dec28.md`, 21 and 22): a pass by how far it goes: from the chest, over his head, a long one thrown like a baseball; off the floor when the ball's own path bounces; and, now and then, the best
/// passers don't look at the man or go behind their back. Who throws it, to whom, when, and whether it bounces are the choreography's; this shapes only the ball's way out of his hands.
/// </summary>
public static class PixelPasses
{
    /// <summary>From here it goes over his head, and from here with one hand (ft).</summary>
    public const double Long = 24, Outlet = 36;
    /// <summary>One of the best passers there are: the average of his Passing and Court Vision (1 to 20). How often he doesn't look when the pass is there for it, and how often he goes behind his back.</summary>
    public const double Best = 17, Shows = 0.16, Wraps = 0.07;
    /// <summary>The turn from the way he faces to his man that makes it worth not looking, or going behind his back (degrees).</summary>
    public const double Aside = 45, Round = 70, Past = 160;

    /// <summary>How long he takes over each (s): he must have had it that long.</summary>
    public static double Takes(PassKind k) => k switch { PassKind.Overhead => 0.28, PassKind.OneHand => 0.36, PassKind.Behind => 0.26, _ => 0.14 };

    /// <summary>The pass as he throws it.</summary>
    /// <param name="b">The plain one, already timed.</param>
    public static PixelBeats.Beat Of(Choreography c, PixelBeats.Beat b)
    {
        if (c.Drawn is not { } d || b.With < 0) return b;
        var at = c.PositionOf(b.Slot, b.At); var to = c.PositionOf(b.With, b.End); double far = at.DistanceTo(to), had = 0; if (far < 6) return b;   // (a handoff)
        while (had < 0.5 && b.At - had - 0.02 > 0 && d.At(b.At - had - 0.02).Holder == b.Slot) had += 0.02;
        var kind = far >= Outlet ? PassKind.OneHand : far >= Long ? PassKind.Overhead : d.Bounces.Any(x => x.Holder < 0 && x.T > b.At && x.T < b.End) ? PassKind.Bounce : PassKind.Chest;
        var p = c.Players[b.Slot]; var way = Unit((to.X - at.X) * PixelArena.FootX, (to.Y - at.Y) * PixelArena.FootY); (double X, double Y) faces = way;
        double lot = PixelShots.Lot(p.Id, c.Input.Index, (int)Math.Round(b.At * 10), 21);
        if (far < Long && (p.Attributes[Attr.Passing] + p.Attributes[Attr.CourtVision]) / 2.0 >= Best && lot < Shows && Live(c, b.At, at))
        {
            double h = c.Sample(Math.Max(0, b.At - 0.15)).Headings[b.Slot]; var on = Unit(Math.Cos(h) * PixelArena.FootX, Math.Sin(h) * PixelArena.FootY); double turn = Math.Acos(Math.Clamp(on.X * way.X + on.Y * way.Y, -1, 1)) * 180 / Math.PI; var v = c.VelocityOf(b.Slot, b.At - 0.1);
            // (Behind his back only on the move, and never off the floor.)
            if (lot < Wraps && turn is >= Round and <= Past && kind == PassKind.Chest && had >= Takes(PassKind.Behind) && v.X * v.X + v.Y * v.Y > 9) (kind, faces) = (PassKind.Behind, on);
            else if (turn is >= Aside and <= Past) (kind, faces) = (PassKind.NoLook, on);
        }
        if (had < Takes(kind)) (kind, faces) = (PassKind.Chest, way);
        var ball = d.At(b.At).Ball;
        (double X, double Y) off = kind switch
        {
            PassKind.Overhead => (5 * way.X, 0), PassKind.OneHand => (6 * way.X, 0),
            PassKind.Behind => ((at.X - ball.X) * PixelArena.FootX - 5 * faces.X + 3 * way.X, (at.Y - ball.Y) * PixelArena.FootY - 2.5 * faces.Y),
            _ => (0, 0),
        };
        return b with { From = Math.Min(b.From, b.At - Takes(kind)), Pass = kind, Faces = faces, Off = off };
    }

    /// <summary>Nobody shows off with the clock stopped, or throwing it in as it starts.</summary>
    private static bool Live(Choreography c, double t, Spot at) => t > 0.4 && c.ClockAt(t - 0.4) - c.ClockAt(t - 0.1) > 1e-6 && at.X is > 1.6 and < 92.4 && at.Y is > 0.8 and < 49.2;

    private static (double X, double Y) Unit(double x, double y) { double l = Math.Sqrt(x * x + y * y); return l < 1e-6 ? (0, 1) : (x / l, y / l); }
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>How the ball is off its plain way at <paramref name="t"/>: across and down the picture (art pixels), and how much of the way from there to over his head (0 to 1). Nothing at first, most at the release, and nothing again as it is caught.</summary>
    public static (double X, double Y, double Over) Carry(PixelBeats.Beat b, double t)
    {
        if (b.Pass is PassKind.Chest or PassKind.Bounce or PassKind.NoLook or PassKind.Lob) return (0, 0, 0);
        double takes = Takes(b.Pass), k = t <= b.At ? Smooth((t - (b.At - takes)) / takes) : 1 - Smooth((t - b.At) / Math.Max(0.05, (b.End - b.At) * 0.85)), over = b.Pass == PassKind.Behind ? 0 : b.Pass == PassKind.OneHand ? 0.9 : 1;
        // (With one hand he takes it back past his ear first, and then through.)
        double back = b.Pass == PassKind.OneHand && t < b.At ? Math.Sin(Math.PI * Math.Clamp((t - (b.At - takes)) / takes, 0, 1)) * -13 * Math.Sign(b.Off.X) : 0;
        return (b.Off.X * k + back, b.Off.Y * k, over * k);
    }
}
