using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

public enum HeadView { Front, Side, Back }

/// <summary>Visual run V1: a head as the match draws it: 12 pixels wide and 11 tall in an 18 x 22 box (room for the hair), facing the camera, to the right, or away.
/// Players, the bench and the fans all wear these.</summary>
public static class PixelHead
{
    public const int W = 18, H = 22, Left = 3, Top = 8, Chin = 18;
    public static readonly uint Ink = Hex("#15111D"), White = Hex("#FBF8F1");

    private static readonly (int From, int To)[] FrontRows = { (5, 12), (4, 13), (3, 14), (3, 14), (3, 14), (3, 14), (3, 14), (3, 14), (4, 13), (4, 13), (5, 12) };
    private static readonly (int From, int To)[] SideRows = { (6, 12), (5, 13), (4, 14), (4, 14), (4, 14), (4, 14), (4, 14), (4, 14), (5, 14), (6, 13), (7, 12) };

    public static uint SkinOf(PlayerLook l) => Hex(PlayerLook.Skins[l.Tone]);
    public static uint HairOf(PlayerLook l) => l.Dye >= 0 && !l.DyedTips ? Hex(PlayerLook.Dyes[l.Dye]) : Mix(Hex(PlayerLook.Hairs[l.Hair]), Hex("#A7A3A8"), l.Gray * 0.75);
    /// <summary>His beard and brows keep his own colour when the hair is dyed.</summary>
    public static uint BeardOf(PlayerLook l) => Mix(Hex(PlayerLook.Hairs[l.Hair]), Hex("#A7A3A8"), l.Gray * 0.75);

    /// <param name="look">Where the eyes look, across the picture: −1, 0 or 1.</param>
    public static PixelCanvas Draw(PlayerLook l, HeadView view, int look = 0, bool blink = false, bool shout = false, uint band = 0)
    {
        var c = new PixelCanvas(W, H);
        uint skin = SkinOf(l), dark = Shade(skin), lit = Lit(skin, 0.18), hair = HairOf(l), hd = Shade(hair, 0.62), hl = l.DyedTips ? Hex(PlayerLook.Dyes[l.Dye]) : Mix(hair, Hex("#FFE9CF"), 0.2), own = BeardOf(l);
        int seed = (int)(l.Extras % 997);
        Behind(c, l, view, hair, hd, hl);
        var rows = view == HeadView.Side ? SideRows : FrontRows;
        for (int i = 0; i < rows.Length; i++)
        {
            c.Rect(rows[i].From, Top + i, rows[i].To - rows[i].From + 1, 1, skin);
            // Light from the upper left: a shaded cheek and jaw.
            if (view != HeadView.Side) { c.Set(rows[i].To, Top + i, dark); if (i is > 1 and < 8) c.Set(rows[i].From, Top + i, lit); }
            else if (i > 6) c.Set(rows[i].From, Top + i, dark);
        }
        c.Rect(rows[^1].From, Chin, rows[^1].To - rows[^1].From + 1, 1, dark);
        if (view == HeadView.Front) Face(c, l, skin, dark, own, look, blink, shout);
        else if (view == HeadView.Side) Profile(c, l, skin, dark, own, blink, shout);
        else { c.Rect(4, Chin - 2, 10, 1, dark); c.Rect(2, 12, 1, 3, skin); c.Rect(15, 12, 1, 3, dark); }
        Cut(c, l, view, skin, hair, hd, hl, seed);
        // Coloured ends: the top two rows of a cut that stands up, the last of one that hangs.
        if (l.DyedTips)
            for (int x = 0; x < W; x++)
            {
                int first = -1; for (int y = 0; y < 9 && first < 0; y++) if (c.Get(x, y) is var p && (p == hair || p == hd)) first = y;
                if (first >= 0 && l.Cut is HairCut.Twists or HairCut.HighTop or HairCut.Afro or HairCut.Curls or HairCut.Messy or HairCut.Bun or HairCut.Mohawk or HairCut.Puff) for (int j = 0; j < 2; j++) if (c.Get(x, first + j) is var q && (q == hair || q == hd)) c.Set(x, first + j, hl);
                if (l.Cut is HairCut.Locs or HairCut.Long or HairCut.Cornrows) for (int y = 16; y < H; y++) if (c.Get(x, y) is var q && (q == hair || q == hd)) c.Set(x, y, hl);
            }
        if (l.Goggles && view != HeadView.Back)
        {
            uint strap = Hex("#24202E");
            if (view == HeadView.Side) { c.Rect(4, 12, 6, 1, strap); c.Frame(10, 11, 5, 4, strap); }
            else { c.Rect(3, 12, 12, 1, strap); c.Frame(4 + look, 11, 4, 4, strap); c.Frame(10 + look, 11, 4, 4, strap); }
        }
        if (l.Glasses && view != HeadView.Back)
        {
            uint rim = Luma(skin) < 0.35 ? Hex("#C9CDDC") : Hex("#24202E");
            if (view == HeadView.Side) { c.Rect(7, 12, 3, 1, rim); c.Frame(10, 11, 5, 4, rim); }
            else { c.Frame(4 + look, 11, 4, 4, rim); c.Frame(10 + look, 11, 4, 4, rim); c.Rect(8 + look, 12, 2, 1, rim); }
        }
        if (band != 0 && l.Cut is not (HairCut.SideSweep or HairCut.Messy or HairCut.Curtains))
        {
            int y = 9;
            for (int x = 0; x < W; x++) for (int j = 0; j < 2; j++) if (c.Get(x, y + j) != 0 && x is > 1 and < 16) c.Set(x, y + j, j == 0 ? band : Shade(band));
        }
        return c;
    }

    private static void Face(PixelCanvas c, PlayerLook l, uint skin, uint dark, uint hair, int look, bool blink, bool shout)
    {
        c.Rect(2, 12, 1, 3, skin); c.Rect(15, 12, 1, 3, dark);
        uint brow = Luma(hair) > 0.45 ? Shade(hair, 0.6) : hair;
        int o = look;
        foreach (int x in new[] { 5 + o, 11 + o })
        {
            c.Rect(x, 11, 2, 1, Mix(brow, skin, 0.1));
            if (blink) { c.Rect(x, 13, 2, 1, Mix(Ink, skin, 0.25)); continue; }
            c.Rect(x, 12, 2, 2, White);
            int pupil = look < 0 ? x : look > 0 ? x + 1 : x < 9 ? x + 1 : x;
            c.Rect(pupil, 12, 1, 2, Ink);
        }
        c.Rect(8 + o, 14, 2, 1, dark);
        // Visual run V7: a man whose hair has turned has lines under his eyes, as on his card.
        if (l.Gray > 0.25) { c.Rect(5 + o, 14, 2, 1, Mix(skin, dark, 0.6)); c.Rect(11 + o, 14, 2, 1, Mix(skin, dark, 0.8)); }
        uint lip = Mix(Mul(skin, 0.52), Hex("#6A1E28"), 0.25), beard = Mix(hair, skin, 0.08);
        switch (l.Beard)
        {
            case BeardCut.Full:
                c.Rect(3, 14, 1, 2, beard); c.Rect(14, 14, 1, 2, beard);
                c.Rect(4, 15, 2, 1, beard); c.Rect(12, 15, 2, 1, beard); c.Rect(6, 15, 6, 1, beard);
                c.Rect(4, 16, 10, 2, beard); c.Rect(5, 18, 8, 1, beard); c.Rect(6, 19, 6, 1, Shade(beard)); break;
            case BeardCut.Goatee: c.Rect(6 + o, 15, 6, 1, beard); c.Rect(6 + o, 16, 6, 2, beard); c.Rect(7 + o, 18, 4, 1, beard); break;
            case BeardCut.Moustache: c.Rect(6 + o, 15, 6, 1, beard); break;
            case BeardCut.Stubble: c.Rect(4, 16, 10, 2, Mix(skin, hair, 0.3)); c.Rect(5, 18, 8, 1, Mix(dark, hair, 0.3)); break;
        }
        if (shout) { c.Rect(7 + o, 16, 4, 2, Hex("#3A1218")); c.Rect(7 + o, 16, 4, 1, White); }
        else c.Rect(7 + o, 16, 4, 1, lip);
    }

    private static void Profile(PixelCanvas c, PlayerLook l, uint skin, uint dark, uint hair, bool blink, bool shout)
    {
        c.Set(15, 13, skin); c.Set(15, 14, skin);   // the nose
        uint brow = Luma(hair) > 0.45 ? Shade(hair, 0.6) : hair;
        c.Rect(11, 11, 3, 1, Mix(brow, skin, 0.1));
        if (blink) c.Rect(11, 13, 2, 1, Mix(Ink, skin, 0.25)); else { c.Rect(11, 12, 2, 2, White); c.Rect(12, 12, 1, 2, Ink); }
        uint lip = Mix(Mul(skin, 0.52), Hex("#6A1E28"), 0.25), beard = Mix(hair, skin, 0.08);
        switch (l.Beard)
        {
            case BeardCut.Full: c.Rect(8, 15, 2, 1, beard); c.Rect(12, 15, 3, 1, beard); c.Rect(8, 16, 7, 1, beard); c.Rect(8, 17, 6, 1, beard); c.Rect(8, 18, 6, 1, beard); c.Rect(10, 19, 4, 1, Shade(beard)); break;
            case BeardCut.Goatee: c.Rect(12, 15, 3, 1, beard); c.Rect(11, 16, 4, 2, beard); c.Rect(11, 18, 3, 1, beard); break;
            case BeardCut.Moustache: c.Rect(12, 15, 3, 1, beard); break;
            case BeardCut.Stubble: c.Rect(9, 16, 6, 1, Mix(skin, hair, 0.3)); c.Rect(8, 17, 6, 1, Mix(skin, hair, 0.3)); break;
        }
        if (shout) { c.Rect(12, 16, 3, 2, Hex("#3A1218")); c.Set(13, 16, White); } else c.Rect(12, 16, 2, 1, lip);
    }

    /// <summary>The hair that hangs or stands behind the head.</summary>
    private static void Behind(PixelCanvas c, PlayerLook l, HeadView v, uint h, uint hd, uint hl)
    {
        switch (l.Cut)
        {
            case HairCut.Afro:
                c.Oval(v == HeadView.Side ? 8 : 8.5, 7.5, 8.4, 7.4, h); break;
            case HairCut.Curls:
                c.Oval(v == HeadView.Side ? 8 : 8.5, 8, 7.6, 5, h); break;
            case HairCut.Long when v != HeadView.Side:
                c.Rect(2, 8, 14, 11, h); c.Rect(1, 11, 1, 7, hd); c.Rect(16, 11, 1, 7, hd); break;
            case HairCut.Locs when v != HeadView.Side:
                for (int i = 0; i < 16; i++) if (i is < 4 or > 11) c.Rect(1 + i, 8, 1, 10 + (i * 5 % 3), i % 2 == 0 ? h : hd); break;
        }
    }

    private static void Cut(PixelCanvas c, PlayerLook l, HeadView v, uint skin, uint h, uint hd, uint hl, int seed)
    {
        bool side = v == HeadView.Side, back = v == HeadView.Back;
        uint fade = Mix(h, skin, 0.5), thin = Mix(h, skin, 0.38);
        // The usual cap: the crown, the temples, and the back of the head down to the nape.
        void Cap(int top, uint col, int nape, int line = 9)
        {
            if (side)
            {
                for (int y = top; y <= line; y++) { int cut = y == top ? 2 : y == top + 1 ? 1 : 0; c.Rect(4 + cut, y, 11 - 2 * cut + (y == top ? 0 : 0), 1, col); }
                c.Rect(3, 9, 1, Math.Max(0, nape - 10), col);
                for (int y = line + 1; y <= nape; y++) c.Rect(4, y, y <= 11 ? 6 : 3, 1, col);
                c.Rect(8, 12, 2, 1, col); c.Rect(8, 13, 2, 2, Shade(skin, 0.86));   // the ear
                return;
            }
            for (int y = top; y <= line; y++) { int cut = y == top ? 2 : y == top + 1 ? 1 : 0; c.Rect(3 + cut, y, 12 - 2 * cut, 1, col); }
            if (back) { for (int y = line + 1; y <= nape; y++) c.Rect(3, y, 12, 1, col); if (nape >= 14) c.Rect(4, nape + 1, 10, 1, col); }
            else { c.Rect(3, line + 1, 1, 2, col); c.Rect(14, line + 1, 1, 2, col); }
        }
        void Sheen(int y, int x0, int w) { for (int i = 0; i < w; i++) if (i % 5 != 3) c.Set(x0 + i, y, hl); }
        switch (l.Cut)
        {
            case HairCut.Bald:
                c.Rect(side ? 7 : 6, 9, 3, 1, Lit(skin, 0.4)); c.Set(side ? 7 : 6, 10, Lit(skin, 0.3)); break;
            case HairCut.Buzz:
                Cap(8, thin, 13); break;
            case HairCut.Fade:
                Cap(7, fade, 13, 10);
                if (back) c.Rect(3, 9, 12, 2, h);
                c.Rect(side ? 5 : 5, 6, side ? 9 : 8, 1, h); c.Rect(4, 7, side ? 11 : 10, 2, h); c.Rect(side ? 5 : 4, 9, side ? 10 : 10, 1, h);
                Sheen(7, 6, 4); break;
            case HairCut.Waves:
                Cap(7, h, 13);
                for (int y = 7; y <= (back ? 13 : 9); y += 2) for (int x = 5; x < 13; x += 3) { c.Set(x + (y / 2 % 2), y, hl); }
                break;
            case HairCut.Afro:
                Cap(6, h, 15, 9);
                for (int i = 0; i < 40; i++)
                {
                    int x = (i * 7 + seed) % 16 + 1, y = (i * 5 + seed / 3) % (back ? 14 : 9) + 1;
                    if (c.Get(x, y) == h) c.Set(x, y, i % 3 == 0 ? hl : hd);
                }
                break;
            case HairCut.HighTop:
                Cap(8, fade, 13);
                c.Rect(4, 2, side ? 10 : 10, 7, h); c.Rect(side ? 5 : 4, 9, 10, 1, h); c.Rect(5, 1, 8, 1, h);
                Sheen(2, 5, 8); c.Rect(13, 3, 1, 6, hd); break;
            case HairCut.Twists:
                Cap(7, h, 13, 9);
                for (int i = 0; i < 7; i++) { int x = 3 + i * 2 - (side ? 0 : 1) + 0, t = 4 + (i * 3 + seed) % 3; c.Rect(x, t, 2, 9 - t, h); c.Set(x, t, hl); c.Rect(x + 1, t + 1, 1, 7 - t + 1, hd); }
                if (!back && !side) for (int i = 0; i < 4; i++) c.Rect(4 + i * 3 - (seed + i) % 2, 10, 1, 1, h);
                if (back) for (int i = 0; i < 6; i++) c.Rect(3 + i * 2, 9, 1, 5, hd); break;
            case HairCut.Cornrows:
                Cap(7, h, 14);
                if (side) { for (int y = 8; y <= 12; y += 2) c.Rect(4, y, y < 10 ? 10 : 5, 1, Mix(skin, h, 0.35)); c.Rect(2, 13, 2, 6, h); c.Set(2, 15, hd); c.Set(3, 17, hd); c.Rect(2, 19, 2, 1, hl); }
                else
                {
                    for (int x = 5; x <= 13; x += 2) c.Rect(x, 7, 1, back ? 7 : 3, Mix(skin, h, 0.35));
                    if (back) for (int x = 4; x <= 13; x += 3) { c.Rect(x, 14, 2, 5, h); c.Set(x, 16, hd); c.Set(x + 1, 18, hd); }
                    else { c.Rect(1, 13, 2, 5, h); c.Rect(15, 13, 2, 5, h); c.Set(1, 15, hd); c.Set(16, 15, hd); c.Rect(1, 18, 2, 1, hl); c.Rect(15, 18, 2, 1, hl); }
                }
                break;
            case HairCut.Locs:
                Cap(5, h, 14);
                if (side) for (int i = 0; i < 6; i++) c.Rect(2 + i, 9, 1, 9 + (i + seed) % 3, i % 2 == 0 ? h : hd);
                else if (back) for (int i = 0; i < 14; i++) c.Rect(2 + i, 9, 1, 9 + (i * 5 + seed) % 3, i % 2 == 0 ? h : hd);
                else for (int i = 0; i < 3; i++) { c.Rect(2 + i, 9, 1, i == 2 ? 2 : 8 + i, i % 2 == 0 ? h : hd); c.Rect(15 - i, 9, 1, i == 2 ? 2 : 8 + i, i % 2 == 0 ? h : hd); }
                for (int i = 0; i < 5; i++) c.Set(4 + i * 2, 6 + i % 2, hl); break;
            case HairCut.Crop:
                Cap(6, h, 13); Sheen(7, 5, 7);
                if (!back) { if (side) { c.Rect(12, 10, 2, 1, h); } else { c.Rect(4, 10, 3, 1, h); c.Rect(8, 10, 2, 1, h); c.Rect(12, 10, 2, 1, h); } }
                else c.Rect(5, 12, 8, 1, hd); break;
            case HairCut.SideSweep:
                Cap(5, h, 14);
                if (side) { c.Rect(7, 4, 7, 1, h); c.Rect(12, 5, 4, 3, h); c.Rect(13, 8, 2, 3, h); Sheen(6, 6, 7); }
                else if (back) { c.Rect(4, 4, 7, 1, h); Sheen(7, 5, 7); c.Rect(5, 13, 8, 1, hd); }
                else { c.Rect(4, 4, 7, 1, h); c.Rect(2, 6, 1, 4, h); c.Rect(3, 10, 6, 1, h); c.Rect(3, 11, 3, 1, h); c.Rect(11, 6, 1, 3, hd); Sheen(6, 4, 6); }
                break;
            case HairCut.Curls:
                Cap(6, h, 14, 9);
                for (int i = 0; i < 9; i++) { int x = 1 + i * 2, y = 4 + (i * 5 + seed) % 3; if (i is > 0 and < 8) { c.Rect(x, y, 2, 2, h); c.Set(x, y, hl); } }
                for (int y = 7; y < (back ? 14 : 10); y += 2) for (int x = 3 + y % 4 / 2; x < 15; x += 3) if (c.Get(x, y) == h) c.Set(x, y, (x + y) % 2 == 0 ? hd : hl);
                if (!back && !side) { c.Rect(4, 10, 2, 1, h); c.Rect(9, 10, 2, 1, h); } break;
            case HairCut.Long:
                Cap(5, h, 15);
                if (side) { c.Rect(2, 8, 6, 11, h); c.Rect(2, 18, 5, 1, hd); c.Rect(4, 9, 1, 8, hd); Sheen(6, 6, 6); }
                else if (back) { c.Rect(2, 9, 14, 10, h); for (int x = 4; x < 15; x += 3) c.Rect(x, 10, 1, 8, hd); Sheen(7, 5, 7); }
                else { c.Rect(3, 10, 2, 3, h); c.Rect(13, 10, 2, 3, h); c.Rect(8, 5, 1, 4, hd); Sheen(6, 4, 4); Sheen(6, 10, 3); }
                break;
            case HairCut.Bun:
                Cap(6, h, 14); Sheen(7, 5, 6);
                if (side) { c.Oval(3.5, 6, 2.4, 2.4, h); c.Set(3, 5, hl); } else { c.Oval(8.5, 3.5, 2.6, 2.4, h); c.Set(8, 2, hl); c.Rect(7, 6, 4, 1, hd); }
                break;
            case HairCut.Messy:
                Cap(6, h, 14);
                for (int i = 0; i < 6; i++) { int x = 3 + i * 2, t = 3 + (i * 7 + seed) % 3; c.Rect(x, t + 1, 2, 7 - t, h); c.Set(x + (i % 2), t, h); if (i % 2 == 0) c.Set(x, t + 2, hl); }
                if (!back && !side) { c.Rect(3, 10, 2, 2, h); c.Rect(6, 10, 1, 1, h); c.Rect(8, 10, 2, 1, h); c.Rect(12, 10, 2, 1, h); }
                if (side) c.Rect(12, 10, 2, 1, h);
                if (back) for (int x = 4; x < 14; x += 3) c.Rect(x, 11, 1, 3, hd); break;
            case HairCut.Mohawk:   // visual run V2: these four
                Cap(8, fade, 13);
                if (side) { for (int i = 0; i < 11; i++) { int t = 3 + (i * 5 + seed) % 2 + (i > 8 ? 1 : 0); c.Rect(3 + i, t, 1, 9 - t, h); if (i % 3 == 0) c.Set(3 + i, t, hl); } c.Rect(3, 8, 2, 6, h); }
                else { c.Rect(6, 3, 6, back ? 12 : 7, h); c.Rect(7, 2, 4, 1, h); c.Rect(11, 4, 1, back ? 10 : 5, hd); Sheen(3, 6, 4); }
                break;
            case HairCut.Puff:
                Cap(7, h, 13);
                c.Oval(side ? 6 : 8.5, 3.2, 5, 3.4, h); for (int i = 0; i < 9; i++) { int x = (side ? 2 : 5) + i * 5 % 8, y = 1 + i * 3 % 5; if (c.Get(x, y) == h) c.Set(x, y, i % 2 == 0 ? hl : hd); }
                c.Rect(side ? 4 : 6, 6, 6, 1, hd); break;
            case HairCut.SlickBack:
                Cap(6, h, 15, 8);
                if (side) { c.Rect(3, 8, 2, 7, h); for (int y = 7; y < 11; y += 2) c.Rect(5, y, 6, 1, hl); }
                else for (int x = 5; x < 14; x += 2) c.Rect(x, 6 + x % 4 / 2, 1, back ? 8 : 2, x % 4 == 1 ? hl : hd); break;
            case HairCut.Curtains:
                Cap(5, h, 14, 8);
                if (side) { c.Rect(11, 8, 3, 4, h); c.Set(13, 11, hd); Sheen(6, 6, 6); }
                else if (back) { Sheen(7, 5, 7); c.Rect(5, 13, 8, 1, hd); }
                else { c.Rect(3, 8, 5, 2, h); c.Rect(10, 8, 5, 2, h); c.Rect(3, 10, 3, 2, h); c.Rect(12, 10, 3, 2, h); c.Rect(9, 5, 1, 4, hd); Sheen(6, 4, 4); Sheen(6, 11, 3); }
                break;
        }
    }
}
