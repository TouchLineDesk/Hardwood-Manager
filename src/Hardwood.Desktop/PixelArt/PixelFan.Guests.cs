using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V18: what makes the painted man and a father with a little one on his shoulders.</summary>
public sealed partial class PixelFan
{
    /// <summary>A striped wig, and each half of the face in one of the club's colours.</summary>
    private void Painted(PixelCanvas c, int mid, int hy, uint skin, uint skinD)
    {
        uint a = _shirt, b = PixelKit.Contrast(_shirt, _trim) >= 1.5 ? _trim : Luma(_shirt) > 0.5 ? PixelHead.Ink : PixelHead.White; int brow = hy + PixelHead.Top + 3;
        for (int y = brow - 2; y < hy + PixelHead.Chin + 1; y++) for (int x = mid - 7; x < mid + 7; x++) if (c.Get(x, y) is var q && (q == skin || q == skinD || q == Lit(skin, 0.18))) { uint half = x < mid ? a : b; c.Set(x, y, q == skinD ? Shade(half, 0.85) : half); }
        for (int y = hy - 1; y < brow + 6; y++) for (int x = mid - 11; x < mid + 11; x++)
        {
            double dx = (x + 0.5 - mid) / 10.5, dy = (y - (hy + 10)) / 11.0; if (dx * dx + dy * dy > 1 || y >= brow && Math.Abs(x + 0.5 - mid) < 6.5) continue;
            uint stripe = (x - mid + 32) / 4 % 2 == 0 ? a : b; c.Set(x, y, (x * 5 + y * 3) % 7 == 0 ? Shade(stripe, 0.82) : dy < -0.6 ? Lit(stripe, 0.15) : stripe);
        }
    }

    /// <summary>The same picture made taller, with the little one astride his neck and his hands on both ankles.</summary>
    private PixelCanvas Lifted(PixelCanvas him, int mid, bool glee, bool beat)
    {
        const int more = 13; var c = new PixelCanvas(W, him.H + more); c.Blit(him, 0, more); int neck = 21 + more, seat = neck - 12;
        uint skin = PixelHead.SkinOf(_look), skinD = Shade(skin), hair = PixelHead.HairOf(_look with { Gray = 0, Dye = -1 }), sh = _seed % 3 == 0 ? _trim : _shirt, jean = Hex(_seed % 2 == 0 ? "#2B3F6E" : "#7A3040"); bool girl = _seed / 3 % 2 == 0;
        // His own arms are up to the ankles.
        c.Rect(mid - 6, neck + 8, 12, 2, 0); c.Rect(mid - 5, neck + 8, 10, 1, _shirt); c.Rect(mid - 5, neck + 9, 10, 1, c.Get(mid, neck + 10));
        foreach (int s in new[] { -1, 1 }) { int x = s < 0 ? mid - 9 : mid + 7; c.Rect(s < 0 ? mid - 7 : mid + 5, neck + 2, 2, 8, 0); c.Rect(x, neck - 1, 2, 6, _shirt); c.Rect(x + (s < 0 ? 1 : -1), neck + 3, 2, 2, _shirt); c.Rect(x + (s < 0 ? 0 : -1), neck - 4, 3, 3, skin); }
        foreach (int s in new[] { -1, 1 }) { int x = s < 0 ? mid - 8 : mid + 6; c.Rect(x, seat - 1, 2, 9, jean); c.Rect(x - (s < 0 ? 1 : 0), seat + 8, 3, 2, PixelHead.White); }
        // Body, head and hair; arms in the air for a basket, holding on otherwise.
        c.Rect(mid - 4, seat - 9, 8, 8, sh); c.Rect(mid + 3, seat - 8, 1, 7, Shade(sh)); c.Rect(mid - 6, seat - 2, 12, 2, jean);
        if (glee) { int up = beat ? 0 : 2; c.Rect(mid - 7, seat - 17 + up, 2, 10 - up, sh); c.Rect(mid + 5, seat - 15 - up, 2, 8 + up, sh); c.Rect(mid - 7, seat - 19 + up, 2, 2, skin); c.Rect(mid + 5, seat - 17 - up, 2, 2, skin); }
        else { c.Rect(mid - 6, seat - 8, 2, 6, sh); c.Rect(mid + 4, seat - 8, 2, 6, sh); c.Rect(mid - 5, seat - 3, 3, 2, skin); c.Rect(mid + 2, seat - 3, 3, 2, skin); }
        int top = seat - 17; c.Rect(mid - 4, top + 1, 8, 8, skin); c.Rect(mid - 5, top + 3, 10, 4, skin); c.Rect(mid + 3, top + 3, 1, 5, skinD); c.Rect(mid - 5, top, 10, 3, hair); c.Rect(mid - 4, top - 1, 8, 1, hair);
        if (girl) { c.Rect(mid - 7, top + 1, 2, 4, hair); c.Rect(mid + 5, top + 1, 2, 4, hair); } c.Rect(mid - 3, top + 4, 1, 2, PixelHead.Ink); c.Rect(mid + 1, top + 4, 1, 2, PixelHead.Ink); c.Rect(mid - 1, top + 7, glee ? 3 : 2, 1, Hex("#8A2F3A"));
        return c;
    }
}
