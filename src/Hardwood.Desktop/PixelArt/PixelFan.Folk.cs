using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V20: somebody whose own seat it is, a shirt with a real number, a face in a country's colours, and a scout with his notebook.</summary>
public sealed partial class PixelFan
{
    /// <summary>He is in this seat at every home game.</summary>
    public bool Regular { get; init; }
    /// <summary>The number on his shirt: a man's of his side. −1: his shirt has none.</summary>
    public int? Wears { get => _wears; init { _wears = value; if (value != null) _jersey = value >= 0; } }
    private readonly int? _wears;
    /// <summary>His face, half in each of these.</summary>
    public (uint A, uint B)? Colours { get; init; }

    /// <summary>Each half of the face in a colour of its own; seen from the side, its front and its back.</summary>
    private void Halves(PixelCanvas c, int mid, int hy, uint skin, uint skinD, (uint A, uint B) own)
    {
        int brow = hy + PixelHead.Top + 3, split = _from == Seat.Side ? mid + 2 : mid;
        for (int y = brow - 2; y < hy + PixelHead.Chin + 1; y++) for (int x = mid - 7; x < mid + (_from == Seat.Side ? 8 : 7); x++) if (c.Get(x, y) is var q && (q == skin || q == skinD || q == Lit(skin, 0.18))) { uint half = x < split ? own.A : own.B; c.Set(x, y, q == skinD ? Shade(half, 0.85) : half); }
    }

    /// <summary>The strap of a big drum (<see cref="PixelFolk"/> draws it before him) and the beater in his hand.</summary>
    private static void Beater(PixelCanvas c, int mid, int top, bool hit, uint skin)
    {
        c.Line(mid - 2, top + 1, mid + 3, top + 5, Hex("#24202E")); int x = mid + 8, y = hit ? top + 3 : top - 4; c.Line(mid, top + 3, x - 1, y + 1, skin, 2); c.Rect(x, y, 3, 3, Hex("#F2C94C"));
    }

    /// <summary>He writes for a few seconds, then looks up for a few.</summary>
    private bool Writes(double clock) => Math.Sin(clock * 0.9 + _own) > 0 && Math.Sin(clock * 9 + _own) > 0;
    /// <summary>An open notebook on his knees, a pen going along its lines, and a pass round his neck.</summary>
    private static void Notes(PixelCanvas c, int mid, int top, bool beat, uint skin)
    {
        uint paper = PixelHead.White, line = Hex("#8FA0C4"), cord = Hex("#E2374F");
        c.Set(mid - 3, top, cord); c.Set(mid - 2, top + 1, cord); c.Set(mid + 2, top, cord); c.Set(mid + 1, top + 1, cord); c.Rect(mid - 1, top + 2, 2, 2, paper);
        c.Rect(mid - 6, top + 5, 12, 7, PixelHead.Ink); c.Rect(mid - 5, top + 6, 5, 5, paper); c.Rect(mid + 1, top + 6, 4, 5, paper); for (int j = 7; j < 11; j += 2) { c.Rect(mid - 4, top + j, 3, 1, line); c.Rect(mid + 1, top + j, beat ? 3 : 2, 1, line); }
        int x = mid + (beat ? 5 : 3); c.Line(x, top + 8, x + 2, top + 4, Hex("#2456B0")); c.Rect(x, top + 8, 3, 2, skin); c.Rect(mid - 7, top + 9, 3, 2, skin);
    }
}
