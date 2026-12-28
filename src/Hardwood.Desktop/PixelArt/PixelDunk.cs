using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>How a dunk is thrown down.</summary>
public enum DunkStyle { OneHand, TwoHand, Tomahawk, Windmill, Reverse, Hang }

/// <summary>
/// Visual run V7 (PV5): which dunk a man throws down, and where he takes the ball on the way. The engine says that he dunked; the kind goes by his size and his Dunk rating (a big man goes up with two hands, the showier
/// ones need the rating and nobody in the way) and is the same whenever the play is looked at. The ball leaves his hand and drops through when the choreography says, whichever it is.
/// </summary>
public static class PixelDunk
{
    public const int WindmillFrom = 17, ReverseFrom = 16, TomahawkFrom = 15, TallCm = 206;
    /// <summary>A shot contested harder than this (the 1 to 20 scale, 11 is average) isn't one to show off on.</summary>
    public const double Crowded = 11;
    /// <summary>The longest he hangs on the rim (s).</summary>
    public const double HangFor = 0.55;

    public static DunkStyle Of(Player p, PlayEvent e)
    {
        uint h = 2166136261; foreach (int v in new[] { p.Id, e.Period, (int)Math.Round(e.Clock * 10) }) h = unchecked((h ^ (uint)v) * 16777619); h ^= h >> 13; h = unchecked(h * 2246822519u); h ^= h >> 15;
        return Pick(p.HeightCm >= TallCm, p.Attributes[Attr.Dunk], p.Attributes[Attr.Strength], e.Contest ?? 0, h % 10000 / 10000.0);
    }

    public static DunkStyle Pick(bool tall, int dunk, int strength, double contest, double roll)
    {
        bool open = contest <= Crowded;
        var all = new (DunkStyle What, double Weight)[]
        {
            (DunkStyle.OneHand, tall ? 1.5 : 4), (DunkStyle.TwoHand, tall ? 4 : 1), (DunkStyle.Hang, strength >= 13 ? tall ? 2.5 : 1 : 0), (DunkStyle.Tomahawk, dunk >= TomahawkFrom ? 2 : 0),
            (DunkStyle.Windmill, open && dunk >= WindmillFrom ? tall ? 0.7 : 2 : 0), (DunkStyle.Reverse, open && dunk >= ReverseFrom ? tall ? 0.5 : 1.5 : 0),
        };
        double r = roll * all.Sum(a => a.Weight); foreach (var (what, w) in all) { r -= w; if (r < 0) return what; }
        return DunkStyle.OneHand;
    }

    /// <summary>How long before the release he starts it (s): the big ones take a longer run at it.</summary>
    public static double Lead(DunkStyle s) => s is DunkStyle.Windmill or DunkStyle.Tomahawk or DunkStyle.Reverse ? 0.42 : 0.3;
    /// <summary>When he leaves the floor before the release (s).</summary>
    public static double Jump(DunkStyle s) => s is DunkStyle.Windmill or DunkStyle.Tomahawk or DunkStyle.Reverse ? 0.3 : 0.14;

    /// <summary>Where the ball is taken off its straight way up, <paramref name="u"/> of the way (0 to 1; nothing at either end): x towards the rim, y up (art pixels, an arm's length at most).</summary>
    public static (double X, double Y) Swing(DunkStyle s, double u)
    {
        if (u is <= 0 or >= 1) return (0, 0);
        double b = Math.Sin(Math.PI * u);
        return s switch { DunkStyle.Tomahawk => (-11 * b, 1 * b), DunkStyle.Windmill => (-12 * b, -11 * Math.Sin(2 * Math.PI * u)), DunkStyle.TwoHand or DunkStyle.Hang => (-5 * b, 3 * b), DunkStyle.Reverse => (4 * b, -3 * b), _ => (-3 * b, 0) };
    }
}
