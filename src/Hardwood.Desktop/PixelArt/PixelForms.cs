using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 28 and 29): each man's own shot and his routine at the line, as the pixel view draws them. When the ball leaves his hands, where it goes and what it does are the
/// choreography's: this only shapes its way up from his waist, and what he does with it in the time he has.
/// </summary>
public static class PixelForms
{
    /// <summary>How long a shot takes from his waist to the release (s, as <see cref="BallPath"/> gathers it), and the flip and the breath at the line.</summary>
    public const double Rises = 0.4, Twirls = LineRoutine.Flips, Breathes = LineRoutine.Breathes;

    /// <summary>How much higher (or lower) than most men's his hands let it go (art pixels).</summary>
    public static double Lift(ShotForm f) => f switch { ShotForm.High => 4, ShotForm.Low => -7, _ => 0 };
    /// <summary>How far in front of him he lets it go (art pixels).</summary>
    public static double Ahead(ShotForm f) => f == ShotForm.Low ? 3 : 0;

    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    /// <summary>How far up the ball is, <paramref name="u"/> of the way through his rise (0 his waist, 1 the release). A hitch: up to his chin, down a little, and up again.</summary>
    public static double Way(ShotForm f, double u) => f != ShotForm.Hitch ? Smooth(u) : u < 0.45 ? 0.6 * Smooth(u / 0.45) : u < 0.68 ? 0.6 - 0.16 * Smooth((u - 0.45) / 0.23) : 0.44 + 0.56 * Smooth((u - 0.68) / 0.32);

    /// <summary>What his form adds to the ball at <paramref name="t"/>: ahead of him and up (art pixels). Nothing until the gather, and at the release all of it.</summary>
    /// <param name="deep">From his waist to the usual release (art pixels).</param>
    public static (double Ahead, double Up) Shift(ShotForm f, PixelBeats.Beat shot, double t, double deep)
    {
        double from = shot.Gathers > 0 ? shot.Gathers : shot.At - Rises, u = Math.Clamp((t - from) / Math.Max(0.05, shot.At - from), 0, 1), s = Smooth(u);
        return (Ahead(f) * s, Lift(f) * s + (Way(f, u) - s) * deep);
    }

    /// <summary>When he began to bring it up: 0.4 s before the release, or when he caught it if that was later.</summary>
    public static double From(Choreography c, int slot, double release)
    {
        double t = release - 0.02; if (c.Drawn is not { } d) return release - Rises;
        while (t > release - Rises && t > 0.02 && d.At(t - 0.02).Holder == slot) t -= 0.02; return Math.Max(t, release - Rises);
    }

    /// <summary>The flip and the breath before a man's first free throw, in the time before his first bounce (he gets to the line with the others, less than a second before the shot, so most of it is on his last steps); what doesn't fit isn't done.</summary>
    public static void Routines(Choreography c, List<PixelBeats.Beat> all)
    {
        if (c.Drawn is not { } d) return; int last = -1;
        foreach (var s in c.Ball)
        {
            if (!s.FreeThrow || s.Holder < 0 || s.Holder == last) continue; last = s.Holder; var his = LineRoutine.Of(c.Players[s.Holder].Id); if (!his.Spin && !his.Breath) continue;
            // (From where he stops on his way up, if he dribbled up to the line.)
            double after = -1; foreach (var a in d.Approaches) if (a.Slot == s.Holder && a.T < s.T0) after = a.T;
            double first = -1; foreach (var b in d.Bounces) if (b.Holder == s.Holder && b.T < s.T0 && b.T > Math.Max(after, s.T0 - 0.6 * (his.Dribbles + 1.5))) { first = b.T; break; }
            if (first < 0) continue;
            // (The breath is the last thing before the first bounce, at a walk; the flip can be on his way up to the line.)
            double end = first - 0.38; double Since(double to, double takes, double pace) { double from = to; while (to - from < takes && from > Math.Max(0.05, after + 0.04) && d.At(from - 0.05).Holder == s.Holder && Speed(c, s.Holder, from - 0.05) < pace) from -= 0.05; return to - from; }
            if (his.Breath && Since(end, Breathes, Strolls) >= Breathes - 0.01) { all.Add(new(s.Holder, Act.Breathe, end - Breathes, end, end - Breathes, end, 0)); end -= Breathes; }
            if (his.Spin && Since(end, Twirls, Walks) >= Twirls - 0.01) all.Add(new(s.Holder, Act.Twirl, end - Twirls, end, end - Twirls, end, 0));
        }
    }
    private const double Strolls = 3.8, Walks = 7;
    private static double Speed(Choreography c, int slot, double t) { var v = c.VelocityOf(slot, t); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }

    /// <summary>How far over his hands the flipped ball is (art pixels): up twice, spinning.</summary>
    public static double Tossed(PixelBeats.Beat b, double t) { double u = Math.Clamp((t - b.From) / (b.To - b.From), 0, 1) * 2 % 1; return 11 * 4 * u * (1 - u); }
}
