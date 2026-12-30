using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>What sort of shot it is, as drawn: a man's own jump shot or a plain layup unless it says otherwise.</summary>
public enum ShotKind { Plain, Floater, Fade, FingerRoll, Reverse, Hook, UpUnder }

/// <summary>
/// Visual run V25 (16): a hook over a man in the post, and a fake and a step under him.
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
    public const double Fades = 12, Rolls = 12, Reverses = 12, Hooks = 12, Fakes = 10;
    /// <summary>A man this tall (cm) throws a hook; and he has backed his man in or stands this near the rim (ft) with somebody this near him.</summary>
    public const int Tall = 198;
    public const double Post = 13, On = 6;
    /// <summary>The longest and the shortest a fake takes before he goes under (s, to the release).</summary>
    public const double Longest = 0.75, Shortest = 0.4;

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
            // Visual run V25: standing under it with somebody on him, he shows it and goes under his arms.
            if (came < Goes && a[Attr.PostMoves] >= Fakes && Near(c, s.Holder, s.T0) < On && lot < 0.6 && c.Drawn is { } d && s.T0 > 1 && d.At(s.T0 - Shortest - 0.12).Holder == s.Holder) return ShotKind.UpUnder;
            return came >= Goes && a[Attr.Layup] >= Rolls && (e.Contest ?? 0) <= PixelDunk.Crowded && lot < 0.7 ? ShotKind.FingerRoll : ShotKind.Plain;
        }
        if (e.Zone is not (ShotZone.ShortMid or ShotZone.LongMid)) return ShotKind.Plain;
        double near = 99; bool big = false;
        for (int k = 0; k < 5; k++) { int o = s.Holder < 5 ? 5 + k : k; var q = c.PositionOf(o, s.T0); double d = q.DistanceTo(at); near = Math.Min(near, d); big |= d < 9 && c.Players[o].HeightCm >= Math.Max(Big, p.HeightCm + 1) && (d < Close || q.DistanceTo(rim) < at.DistanceTo(rim)); }
        if (e.Zone == ShotZone.ShortMid && came >= Goes && big && p.HeightCm < TooBig) return ShotKind.Floater;
        // Visual run V25: a big man near the rim who isn't running at it, with a man on him: over his shoulder with one hand.
        if (e.Zone == ShotZone.ShortMid && came < Goes && near < On && p.HeightCm >= Tall && a[Attr.PostMoves] >= Hooks && c.Drawn is { } had && s.T0 > 1 && had.At(s.T0 - Sweeps - 0.05).Holder == s.Holder && at.DistanceTo(rim) < Post && lot < (posted ? 0.8 : 0.6)) return ShotKind.Hook;
        return near < Close && (a[Attr.ShotCreation] + Math.Max(a[Attr.MidRange], a[Attr.PostMoves])) / 2.0 >= Fades && lot < (posted ? 0.7 : 0.45) ? ShotKind.Fade : ShotKind.Plain;
    }

    private static double Near(Choreography c, int slot, double t) { double near = 99; for (int k = 0; k < 5; k++) near = Math.Min(near, c.PositionOf(slot < 5 ? 5 + k : k, t).DistanceTo(c.PositionOf(slot, t))); return near; }
    /// <summary>Visual run V25: when he begins to show it: as soon as he has it in both hands, if that isn't too long before.</summary>
    public static double Shows(Choreography c, int slot, double release)
    {
        double t = release - Shortest; if (c.Drawn is not { } d) return t;
        while (t > release - Longest && t > 0.3 && d.At(t - 0.12).Holder == slot && !d.Bounces.Any(b => b.Holder == slot && b.T < release && b.T > t - 0.34)) t -= 0.02; return t;
    }

    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>How long before the release he starts it (s).</summary>
    private const double Starts = 0.26;
    /// <summary>Where the ball is when he lets it go, against his usual: towards the rim and up (art pixels).</summary>
    public static (double Ahead, double Up) Off(ShotKind k) => k switch { ShotKind.Floater => (3, 2), ShotKind.Fade => (-6, 1), ShotKind.FingerRoll => (3, 5), ShotKind.Reverse => (1, 2), ShotKind.Hook => (-1, 7), ShotKind.UpUnder => (6, -5), _ => (0, 0) };
    /// <summary>The same at <paramref name="t"/>, on the way up: nothing at first, all of it at the release.</summary>
    public static (double Ahead, double Up) Shift(PixelBeats.Beat b, double t)
    {
        var (a, u) = Off(b.Shot); double s = Smooth((t - (b.At - Starts)) / Starts); 
        // Visual run V25: a hook goes out and round, away from the rim and over his head; a fake goes up over his eyes, down again, and then under.
        if (b.Shot == ShotKind.Hook) { double w = Math.Clamp((t - (b.At - Sweeps)) / Sweeps, 0, 1); s = Smooth(w); return (a * s - 13 * Math.Sin(Math.PI * Math.Pow(s, 0.85)), u * s); }
        if (b.Shot == ShotKind.UpUnder) { double w = Math.Clamp((t - b.Gathers) / Math.Max(0.1, b.At - b.Gathers), 0, 1), rises = Smooth((t - (b.At - PixelForms.Rises)) / PixelForms.Rises); s = Smooth((w - 0.62) / 0.38); return (a * s - 2 * Math.Sin(Math.PI * Math.Min(1, w / 0.62)), u * s + (Fake(w) - rises) * Deep); }
        return (a * s, u * s);
    }
    /// <summary>How long a hook takes to come round (s), and from a man's waist to over his head (art pixels).</summary>
    private const double Sweeps = 0.4, Deep = 24;
    /// <summary>How far up the ball of an up-and-under is (0 his waist, 1 the release).</summary>
    public static double Fake(double w) => w < 0.36 ? 0.85 * Smooth(w / 0.36) : w < 0.66 ? 0.85 - 0.6 * Smooth((w - 0.36) / 0.3) : 0.25 + 0.75 * Smooth((w - 0.66) / 0.34);
    /// <summary>How much higher than usual it goes on its way: a floater and a finger roll are soft and high.</summary>
    public static double Arc(ShotKind k) => k switch { ShotKind.Floater => 1.55, ShotKind.Fade => 1.15, ShotKind.FingerRoll => 1.7, ShotKind.Reverse => 1.3, ShotKind.Hook => 1.35, ShotKind.UpUnder => 1.5, _ => 1 };
    /// <summary>How far back a man fading away is (0 to 1), <paramref name="t"/> seconds after the release: most as he lets it go, upright as he lands.</summary>
    public static double Back(double t) => t < 0 ? Smooth((t + Starts) / Starts) : 1 - Smooth((t - 0.12) / 0.22);
    /// <summary>A floater or a hook isn't his jump shot: his own form says nothing about it.</summary>
    public static ShotForm FormOf(ShotKind k, ShotForm his) => k is ShotKind.Floater or ShotKind.Hook ? ShotForm.Classic : his;
}
