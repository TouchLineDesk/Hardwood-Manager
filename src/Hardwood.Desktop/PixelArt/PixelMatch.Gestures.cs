using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V17 (`claude/danny-pixel-100-ideas-dec28.md`, group 1): the gestures between plays, a ball whose height its shadow tells, and the hoop's own clock and lights.</summary>
public sealed partial class PixelMatch
{
    /// <summary>The shot clock's digits are red from here down (s), and how long the board's edge stays lit after the horn (s): less than the 2.4 s the trip that ends a period runs on for, so it isn't left lit at the break.</summary>
    public const double Hurry = 5, HornGlow = 2;
    private static readonly uint Red = Hex("#FF3B30"), Calm = Hex("#FFD35C");

    // ---- gestures that outlast their trip
    private readonly List<PixelGestures.Left> _carried = new();
    /// <summary>What the last trip's men were still saying as it ended. (Only when this one follows straight on: a skip leaves nothing.)</summary>
    private void Carry(ChoreoFrame f)
    {
        var was = _beats; _carried.Clear();
        if (was != null && f.Script is { } s && s.Input.Index == was.Script.Input.Index + 1 && s.Input.Seed == was.Script.Input.Seed && _last > was.Script.Length - 0.3) _carried.AddRange(PixelGestures.Next(was));
    }
    private PixelBeats.Beat? Carried(ChoreoFrame f, int i)
    {
        foreach (var l in _carried)
        {
            if (l.Who != f.Who[i] || f.Time > l.Beat.To) continue;
            int at = l.At == null ? -1 : Array.IndexOf(f.Who, l.At); if (l.At == null || at >= 0) return l.Beat with { Slot = i, With = at };
        }
        return null;
    }

    /// <summary>Which way a man turns to say it: palms to the official on the near side (where he is going, from the frame alone, so a paused picture drawn again is the same), a hand to the man it is for; null: as he was.</summary>
    private (double X, double Y)? Speaks(ChoreoFrame f, PixelBeats.Beat b) => b.Act switch
    {
        Act.Plead => Unit((PixelArena.Sx(Math.Clamp(f.Ball.X + (f.HomeOffense ? -9 : 9), 8, 86)) - PixelArena.Sx(f.Players[b.Slot].X)) * 0.6, PixelArena.Y0 + PixelArena.CourtH + 6 - PixelArena.Sy(f.Players[b.Slot].Y)),
        Act.Stare when b.With >= 0 && f.Speeds.Length > b.Slot && f.Speeds[b.Slot] > StareUnder => null,
        Act.Five or Act.Stare or Act.Bump when b.With >= 0 => Towards(f.Players[b.Slot], f.Players[b.With]),
        _ => null,
    };

    // ---- the ball's shadow
    /// <summary>Small and dark under a ball near the floor, wider and fainter the higher it is, with a soft edge.</summary>
    /// <param name="up">How high the ball is (art pixels).</param>
    private static void SoftShadow(PixelCanvas c, double x, double y, double up)
    {
        var (wide, dark) = ShadowOf(up); double deep = wide * 0.45;
        for (int j = -(int)Math.Ceiling(deep); j <= Math.Ceiling(deep); j++) for (int i = -(int)Math.Ceiling(wide); i <= Math.Ceiling(wide); i++)
        {
            double r = Math.Sqrt(i * i / (wide * wide) + j * j / (deep * deep)); if (r >= 1) continue;
            c.Dim(R(x) + i, R(y) + j, 1 - dark * Math.Min(1, (1 - r) * 2.2));
        }
    }
    /// <summary>How wide the shadow is each way (art pixels) and how much light it takes at its middle, for a ball this high.</summary>
    public static (double Wide, double Dark) ShadowOf(double up) { double u = Math.Clamp(up / 75, 0, 1); return (4 + 6 * u, 0.6 - 0.34 * u); }

    // ---- time runs out
    /// <summary>The shot clock is at nothing with the shot in the air, or the period's horn has just gone. (Never with the ball still in a man's hands: the engine lets nobody hold it too long, and the picture must not say he did.)</summary>
    public static bool Expired(ChoreoFrame f) => f.Script is { } s && (f.Holder < 0 && s.ShotClockAt(f.Time) is <= 1e-6 || s.HornAt is { } h && f.Time >= h && f.Time < h + HornGlow);
    /// <summary>The light the board's edge throws round it.</summary>
    private static void Glare(PixelCanvas c, int board, int y, int d, int k)
    {
        for (int i = -17; i <= 17; i++) { int x = R(board - d * i * 0.34); for (int n = 0; n < 4; n++) foreach (int v in new[] { y - 72 + i + k - n, y - 40 + i + k + n }) c.Set(x + 1, v, Mix(c.Get(x + 1, v), Red, 0.4 - n * 0.09)); }
        foreach (int s in new[] { -1, 1 }) for (int n = 1; n < 4; n++) for (int j = 0; j < 30; j++) { int x = R(board - d * 14 * s * 0.34) + (s * -d > 0 ? 4 + n : -1 - n), v = y - 71 + 14 * s + k + j; c.Set(x, v, Mix(c.Get(x, v), Red, 0.42 - n * 0.09)); }
    }
}
