using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>What sort of shot it is, as drawn: a man's own jump shot or a plain layup unless it says otherwise.</summary>
public enum ShotKind { Plain, Floater, Fade, FingerRoll, Reverse }

/// <summary>
/// Visual run V24 (`claude/danny-pixel-100-ideas-dec28.md`, 15, 17 and 18): floaters over a big man, fadeaways, finger rolls and reverse layups. The engine says where a shot came from and how closely it was guarded, not what sort it
/// was, so like a dunk's (<see cref="PixelDunk"/>) the sort is read from how he got there: on the run at a big man, with somebody in his shirt, along the baseline. It never looks at whether the shot went in or was blocked, so it can't
/// tell anybody. Poses only: the ball leaves his hand and gets to the rim when the choreography says.
/// </summary>
public static class PixelShots
{
    /// <summary>A man this tall (cm) is one to float it over, and a man this tall doesn't float it.</summary>
    public const int Big = 203, TooBig = 208;
    /// <summary>He is going at the rim (ft/s), and a man this near is in his shirt (ft).</summary>
    public const double Goes = 5, Close = 4.5;
    /// <summary>The least ability for each (1 to 20).</summary>
    public const double Fades = 12, Rolls = 12, Reverses = 12;

    /// <summary>The same number from 0 to 1 for the same things, always.</summary>
    internal static double Lot(params ReadOnlySpan<int> of) { uint h = 2166136261; foreach (int v in of) h = unchecked((h ^ (uint)v) * 16777619); h ^= h >> 13; h = unchecked(h * 2246822519u); h ^= h >> 15; return h % 10000 / 10000.0; }

    /// <summary>The sort of shot, for one from the field that isn't a dunk.</summary>
    /// <param name="posted">He was backing his man in just before.</param>
    public static ShotKind Of(Choreography c, BallSegment s, PlayEvent e, bool posted)
    {
        var p = c.Players[s.Holder]; var a = p.Attributes; var rim = Rim(s.Holder); var at = c.PositionOf(s.Holder, s.T0); double lot = Lot(p.Id, e.Period, (int)Math.Round(e.Clock * 10), 24);
        double came = 0; for (double t = Math.Max(0, s.T0 - 0.7); t < s.T0 - 0.05; t += 0.05) { var q = c.PositionOf(s.Holder, t); var v = c.VelocityOf(s.Holder, t); double d = Math.Max(0.5, q.DistanceTo(rim)); came = Math.Max(came, (v.X * (rim.X - q.X) + v.Y * (rim.Y - q.Y)) / d); }
        if (e.Zone == ShotZone.Rim)
        {
            // (A man who dunks is drawn dunking whenever he scores here, so anything fancier would say that this one won't go in.)
            if (a[Attr.Dunk] >= Choreography.DunkRating) return ShotKind.Plain;
            // Along the baseline and under it to the far side: his back to the rim. Otherwise, with a step on them, off the ends of his fingers.
            var from = c.PositionOf(s.Holder, Math.Max(0, s.T0 - 0.6)); bool baseline = Math.Abs(from.X - rim.X) < Math.Abs(from.Y - rim.Y) && Math.Abs(from.Y - rim.Y) > 3 && ((from.Y - rim.Y) * (at.Y - rim.Y) <= 0 || Math.Abs(at.Y - rim.Y) < 1);
            if (baseline && (a[Attr.Layup] + a[Attr.Agility]) / 2.0 >= Reverses) return ShotKind.Reverse;
            return came >= Goes && a[Attr.Layup] >= Rolls && (e.Contest ?? 0) <= PixelDunk.Crowded && lot < 0.7 ? ShotKind.FingerRoll : ShotKind.Plain;
        }
        if (e.Zone is not (ShotZone.ShortMid or ShotZone.LongMid)) return ShotKind.Plain;
        double near = 99; bool big = false;
        for (int k = 0; k < 5; k++) { int o = s.Holder < 5 ? 5 + k : k; var q = c.PositionOf(o, s.T0); double d = q.DistanceTo(at); near = Math.Min(near, d); big |= d < 9 && c.Players[o].HeightCm >= Math.Max(Big, p.HeightCm + 1) && (d < Close || q.DistanceTo(rim) < at.DistanceTo(rim)); }
        if (e.Zone == ShotZone.ShortMid && came >= Goes && big && p.HeightCm < TooBig) return ShotKind.Floater;
        return near < Close && (a[Attr.ShotCreation] + Math.Max(a[Attr.MidRange], a[Attr.PostMoves])) / 2.0 >= Fades && lot < (posted ? 0.7 : 0.45) ? ShotKind.Fade : ShotKind.Plain;
    }

    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>How long before the release he starts it (s).</summary>
    private const double Starts = 0.26;
    /// <summary>Where the ball is when he lets it go, against his usual: towards the rim and up (art pixels).</summary>
    public static (double Ahead, double Up) Off(ShotKind k) => k switch { ShotKind.Floater => (3, 2), ShotKind.Fade => (-6, 1), ShotKind.FingerRoll => (3, 5), ShotKind.Reverse => (1, 2), _ => (0, 0) };
    /// <summary>The same at <paramref name="t"/>, on the way up: nothing at first, all of it at the release.</summary>
    public static (double Ahead, double Up) Shift(PixelBeats.Beat b, double t) { var (a, u) = Off(b.Shot); double s = Smooth((t - (b.At - Starts)) / Starts); return (a * s, u * s); }
    /// <summary>How much higher than usual it goes on its way: a floater and a finger roll are soft and high.</summary>
    public static double Arc(ShotKind k) => k switch { ShotKind.Floater => 1.55, ShotKind.Fade => 1.15, ShotKind.FingerRoll => 1.7, ShotKind.Reverse => 1.3, _ => 1 };
    /// <summary>How far back a man fading away is (0 to 1), <paramref name="t"/> seconds after the release: most as he lets it go, upright as he lands.</summary>
    public static double Back(double t) => t < 0 ? Smooth((t + Starts) / Starts) : 1 - Smooth((t - 0.12) / 0.22);
    /// <summary>A floater isn't his jump shot: his own form says nothing about it.</summary>
    public static ShotForm FormOf(ShotKind k, ShotForm his) => k == ShotKind.Floater ? ShotForm.Classic : his;
}
