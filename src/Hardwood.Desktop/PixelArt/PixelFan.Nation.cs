using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V21: somebody with his country's flag on a short stick.</summary>
public sealed partial class PixelFan
{
    public const int FlagW = 12, FlagH = 8;
    /// <summary>The flag in his hand (<see cref="FlagW"/> by <see cref="FlagH"/>), or null.</summary>
    public PixelCanvas? Flag { get; init; }

    /// <summary>Over his head and from side to side for a basket, beside his ear when he claps, on his knees otherwise. (A seat on the right is drawn turned round, so its flag is too.)</summary>
    private void Wave(PixelCanvas c, FanMood m, bool beat, int mid, uint skin)
    {
        if (Flag is not { } flag) return; bool side = _from == Seat.Side, back = _from == Seat.Away, up = m is FanMood.Cheer or FanMood.Sway, turned = side && Dir < 0; int x, y;
        if (up) (x, y) = (beat ? mid - 1 : mid - FlagW + 2, beat ? 0 : 2); else if (back) return; else if (m == FanMood.Clap) (x, y) = (mid + 1, beat ? 3 : 5); else (x, y) = (mid - (side ? 1 : 4), 24);
        int stick = up ? beat ? mid + 8 : mid - 9 : side ? mid + 10 : mid + 8; c.Rect(stick, y, 1, up ? 9 : FlagH + 4, Hex("#C9B48A")); if (!up) c.Rect(stick - 1, y + FlagH + 2, 2, 2, skin);
        for (int j = 0; j < FlagH; j++) for (int i = 0; i < FlagW; i++) if (y + j + (i / 4 % 2 == (beat ? 0 : 1) ? 1 : 0) is var v) { uint q = flag.Get(turned ? FlagW - 1 - i : i, j); c.Set(x + i, v, i / 4 % 2 == (beat ? 0 : 1) ? Shade(q, 0.88) : q); }
    }
}
