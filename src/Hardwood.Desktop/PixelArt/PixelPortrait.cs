using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// The pixel player cards (sample sheet in visual run V1, in the game from V4): a man's head and shoulders in his club's jersey, a drawing of its own (not the match's little man made larger) from the same <see cref="PlayerLook"/>, so the two
/// can't disagree. The shape of his face (jaw, eyes, nose, brows, mouth) comes from his id too: general features, never a real man's.
/// <see cref="Hardwood.Desktop.Portraits.PixelCards"/> puts him on his card. Changing a pixel here needs its <c>Version</c> bumped, or the cards already drawn stay as they were.
/// </summary>
public static class PixelPortrait
{
    public const int W = 76, H = 93;
    private const double Cx = 37.5;
    private const int Crown = 17, Chin = 57;

    private static readonly int[,] Bayer = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

    /// <param name="looks">Visual run V19: which way his eyes are turned: 0 at you (his card), −1 to the left of the picture, 1 to the right.</param>
    public static PixelCanvas Draw(PlayerLook l, PixelKit kit, string number, uint band = 0, int looks = 0)
    {
        var c = new PixelCanvas(W, H);
        uint seed = l.Extras; int Bits(int at, int n) => (int)((seed >> at) % (uint)n);
        // (The light on dark skin is a warm brown: the cream that suits a pale face turned it gray.)
        uint skin = PixelHead.SkinOf(l), lit = l.Tone > 3 ? Mix(skin, Hex("#E09A5C"), 0.2) : Lit(skin, 0.2), glow = l.Tone > 3 ? Mix(skin, Hex("#EDAA6C"), 0.36) : Lit(skin, 0.38), dark = Shade(skin, 0.8), deep = Shade(skin, 0.6);
        uint hair = PixelHead.HairOf(l), hairD = Shade(hair, 0.62), hairL = l.DyedTips ? Hex(PlayerLook.Dyes[l.Dye]) : Mix(hair, Hex("#FFE2BE"), Luma(hair) > 0.35 ? 0.35 : 0.17), own = PixelHead.BeardOf(l), ownD = Shade(own, 0.62);
        // The shape of his face.
        double cheek = 15 + Bits(3, 3) * 0.7 + l.Build, jaw = 9.5 + Bits(7, 4) * 0.8 + l.Build * 1.5; int eyes = 7 + Bits(11, 2), nose = 3 + Bits(15, 3) / 2 + (l.Tone > 3 ? 1 : 0), brow = 1 + Bits(18, 2), mouth = 5 + Bits(23, 2);
        double Half(int y)
        {
            double v = (y - Crown) / (double)(Chin - Crown);
            if (v < 0 || v > 1) return -1;
            double top = Math.Sqrt(Math.Max(0, 1 - Math.Pow(Math.Max(0, 0.34 - v) / 0.36, 2)));
            double side = v < 0.55 ? cheek : v < 0.84 ? cheek + (jaw + 1.5 - cheek) * Math.Pow((v - 0.55) / 0.29, 1.35) : (jaw + 1.5) * Math.Sqrt(Math.Max(0.12, 1 - Math.Pow((v - 0.84) / 0.19, 2.4)));
            return side * top;
        }
        bool Face(int x, int y) => Math.Abs(x - Cx) <= Half(y);
        void Tone(int x, int y, double light, uint a, uint b, uint m, uint d, uint e)
        {
            double t = light + (Bayer[y & 3, x & 3] / 15.0 - 0.5) * 0.12;   // a little dither where two tones meet
            c.Set(x, y, t > 0.9 ? a : t > 0.62 ? b : t > 0.24 ? m : t > 0.04 ? d : e);
        }

        Behind(c, l, hair, hairD, seed);
        Body(c, l, kit, number, skin, lit, glow, dark, deep);

        // ---- the ears, then the face, lit from the upper left
        foreach (int s in new[] { -1, 1 })
        {
            int x = R(Cx + s * (cheek + 1.2));
            c.Rect(x - 1, 34, 3, 9, s < 0 ? skin : dark); c.Rect(x, 36, 1, 4, deep); c.Set(s < 0 ? x - 1 : x + 1, 34, 0); c.Set(s < 0 ? x - 1 : x + 1, 42, 0);
        }
        for (int y = Crown; y <= Chin; y++) for (int x = 0; x < W; x++)
        {
            if (!Face(x, y)) continue;
            double nx = (x - Cx) / cheek, ny = (y - 34) / 21.0;
            Tone(x, y, 0.56 - nx * 0.42 - ny * 0.2 - Math.Max(0, Math.Abs(nx) - 0.75) * 0.9 - Math.Max(0, ny - 0.75) * 0.7, glow, lit, skin, dark, deep);
        }

        // ---- eyes and brows
        uint iris = l.Tone < 2 && l.Hair >= 2 && Bits(26, 3) == 0 ? Hex(Bits(28, 2) == 0 ? "#4F7FA8" : "#5E8456") : Hex("#4A2B18"), browInk = Luma(own) > 0.4 ? Shade(own, 0.6) : Mix(own, Hex("#1A1218"), 0.2);
        int tired = l.Gray > 0.25 ? 1 : 0;
        foreach (int s in new[] { -1, 1 })
        {
            int x0 = R(Cx + s * eyes) - 3 + (s > 0 ? 1 : 0), y = 35;
            c.Rect(x0 - 1, y - 2, 8, 2, dark); c.Rect(x0, y + 4, 6, 1, dark); if (tired > 0) c.Rect(x0 + 1, y + 6, 5, 1, dark);
            c.Rect(x0, y, 6, 4, Hex("#F6F1EA")); c.Set(x0, y + 3, dark); c.Set(x0 + 5, y + 3, dark);
            c.Rect(x0, y - 1, 6, 1, Hex("#221821")); c.Set(s < 0 ? x0 - 1 : x0 + 6, y, Hex("#221821"));
            int at = x0 + 2 + (looks < 0 ? -2 : looks); c.Rect(at, y, 3, 4, iris); c.Rect(at + 1, y, 1, 3, Hex("#120D14")); c.Set(at, y, PixelHead.White);
            // The brow: thicker or thinner, straight or arched.
            int arch = Bits(20, 3);
            for (int i = -1; i < 7; i++) { int up = arch == 1 ? (i is 2 or 3 or 4 ? 1 : 0) : arch == 2 ? (s < 0 ? i < 2 ? 0 : 0 : i > 4 ? 0 : 0) + (s < 0 == i < 3 ? 1 : 0) : 0; c.Rect(x0 + i, y - 5 - up, 1, 1 + brow, browInk); }
        }
        // Small things that tell men apart: narrow eyes, a cut in the brow, freckles or a mole, studs in the ears.
        if (Bits(4, 4) == 0) foreach (int s in new[] { -1, 1 }) { int x0 = R(Cx + s * eyes) - 3 + (s > 0 ? 1 : 0); c.Rect(x0, 34, 6, 1, dark); c.Rect(x0, 35, 6, 1, Hex("#221821")); }
        if (Bits(5, 11) == 0) { int x0 = R(Cx + eyes) + 3; c.Rect(x0, 28, 1, 5, dark); }
        if (l.Tone < 3 && Bits(9, 5) == 0) for (int i = 0; i < 11; i++) { int x = 25 + Noise(i, 31, seed) % 26, y = 41 + Noise(i, 32, seed) % 4; if (Math.Abs(x - Cx) > nose + 1 && Face(x, y)) c.Set(x, y, Mix(skin, Hex("#9A5A34"), 0.45)); }
        else if (Bits(9, 7) == 1) c.Rect(R(Cx + (Bits(12, 2) == 0 ? -9 : 9)), 46, 1, 1, deep);
        if (Bits(14, 6) == 0) foreach (int s in new[] { -1, 1 }) { int x = R(Cx + s * (cheek + 1.2)); c.Rect(x - (s < 0 ? 1 : 0), 42, 2, 2, s < 0 ? PixelHead.White : Hex("#C9D6E2")); }
        // ---- the nose and the mouth
        c.Rect(R(Cx) - 1, 34, 2, 9, lit); c.Rect(R(Cx) + 1, 36, 1, 7, dark); c.Rect(R(Cx) - nose, 43, nose * 2, 2, skin); c.Rect(R(Cx) - 2, 42, 3, 2, glow);
        c.Rect(R(Cx) - nose, 45, nose * 2, 1, dark); c.Rect(R(Cx) - nose + 1, 45, 2, 1, deep); c.Rect(R(Cx) + nose - 3, 45, 2, 1, deep); c.Set(R(Cx) + nose - 1, 44, dark);
        Beard(c, l, own, ownD, skin, Face, jaw, seed);
        uint lip = Mix(Mul(skin, 0.72), Hex("#8E3A44"), 0.34), lipD = Mul(lip, 0.62); bool smile = Bits(24, 3) == 0;
        c.Rect(R(Cx) - mouth, 50, mouth * 2, 1, lipD); c.Rect(R(Cx) - mouth + 2, 49, mouth * 2 - 4, 1, lip); c.Rect(R(Cx) - mouth + 1, 51, mouth * 2 - 2, 2, lip); c.Rect(R(Cx) - mouth + 3, 51, mouth - 1, 1, Lit(lip, 0.25));
        if (smile) { c.Rect(R(Cx) - mouth + 2, 50, mouth * 2 - 4, 1, PixelHead.White); c.Set(R(Cx) - mouth - 1, 49, lipD); c.Set(R(Cx) + mouth, 49, lipD); }
        if (tired > 0) { c.Line(R(Cx) - mouth - 3, 45, R(Cx) - mouth - 4, 49, dark); c.Line(R(Cx) + mouth + 2, 45, R(Cx) + mouth + 3, 49, deep); }

        Hair(c, l, hair, hairD, hairL, skin, dark, Face, Half, seed);
        if (band != 0 && l.Cut is not (HairCut.SideSweep or HairCut.Messy or HairCut.Curtains))
            for (int y = 25; y < 30; y++) for (int x = 0; x < W; x++) if (Math.Abs(x - Cx) <= Half(y) + 1.2) c.Set(x, y, y == 25 ? Lit(band) : y == 29 || x > Cx + cheek * 0.55 ? Shade(band) : band);
        if (l.DyedTips)
            for (int x = 0; x < W; x++)
            {
                int top = 0; while (top < 40 && c.Get(x, top) == 0) top++;
                int deepTip = 4 + Noise(x / 2, 6, seed) % 3;
                if (l.Cut is not (HairCut.Locs or HairCut.Long or HairCut.Cornrows)) { for (int j = 0; j < deepTip; j++) if (c.Get(x, top + j) is var q && (q == hair || q == hairD)) c.Set(x, top + j, q == hair ? hairL : Shade(hairL, 0.75)); }
                else for (int y = 50; y < 74; y++) if (c.Get(x, y) is var q && (q == hair || q == hairD) && Math.Abs(x - Cx) > 13) c.Set(x, y, q == hair ? hairL : Shade(hairL, 0.75));
            }
        if (l.Goggles)
        {
            uint strap = Hex("#24202E");
            foreach (int s in new[] { -1, 1 }) { int x0 = R(Cx + s * eyes) - 4 + (s > 0 ? 1 : 0); c.Frame(x0 - 1, 32, 10, 9, strap); c.Set(x0 + 1, 33, PixelHead.White); c.Set(x0 + 2, 33, PixelHead.White); }
            c.Rect(R(Cx) - 1, 35, 3, 1, strap); c.Rect(R(Cx - cheek), 35, 3, 2, strap); c.Rect(R(Cx + cheek) - 2, 35, 3, 2, strap);
        }
        c.Outline(PixelHead.Ink);
        return c;
    }

    private static void Body(PixelCanvas c, PlayerLook l, PixelKit kit, string number, uint skin, uint lit, uint glow, uint dark, uint deep)
    {
        double wide = 31 + l.Build * 4, neck = 8.5 + l.Build * 2;
        uint sh = kit.Shirt, shD = Shade(sh, 0.8), shDD = Shade(sh, 0.62), shL = Lit(sh, 0.1);
        // The neck runs down into the shoulders, which round off at the arms.
        double Half(int y) => y < 61 ? neck : neck + 2 + (wide - neck - 2) * Math.Sin(Math.Clamp((y - 61) / 13.0, 0, 1) * Math.PI / 2);
        for (int y = 50; y < H; y++)
        {
            double half = Half(y);
            for (int x = R(Cx - half); x <= R(Cx + half); x++)
            {
                double nx = (x - Cx) / wide; uint s = y < 63 && Math.Abs(x - Cx) < neck + 1 ? (y < 60 ? deep : dark) : nx < -0.55 && nx > -0.8 ? lit : nx > 0.72 ? deep : nx > 0.42 || nx < -0.93 ? dark : skin;
                c.Set(x, y, s);
            }
        }
        // What he wears under the jersey, and his ink.
        if (l.Undershirt) { uint under = l.SleeveInk == 1 ? Hex("#ECE9F0") : l.SleeveInk == 2 ? kit.Trim : Hex("#24202E"); for (int y = 64; y < H; y++) for (int x = 0; x < W; x++) if (Math.Abs(x - Cx) > 11 - (y - 64) * 0.3 && c.Get(x, y) != 0 && y > 64 + (Math.Abs(x - Cx) < 14 ? 2 : 0)) c.Set(x, y, x > Cx + 20 ? Shade(under) : under); }
        else if (l.Ink > 0)
            foreach (int s in l.Ink == 2 ? new[] { -1, 1 } : new[] { 1 })
                for (int y = 74; y < H; y++) for (int i = 0; i < 9; i++) { int x = R(Cx + s * (26 + i)); if (c.Get(x, y) != 0 && Noise(i / 2, y / 3, l.Extras + 5) < 46 && (i + y) % 5 != 0) c.Set(x, y, Mix(c.Get(x, y), Hex("#1C2438"), l.Tone > 5 ? 0.5 : 0.42)); }
        // The collarbones, then the shirt: straps, armholes, a round neck with the club's trim.
        c.Line(Cx - 7, 67, Cx - 2, 69, dark); c.Line(Cx + 2, 69, Cx + 7, 67, dark);
        // (Danny, Dec 27: the straps lie on the shoulders. They start at the shoulder's own edge, so no skin shows between it and the shirt, and reach out to the arm.)
        for (int y = 61; y < H; y++) for (int x = 0; x < W; x++)
        {
            double dx = Math.Abs(x - Cx), scoop = y < 63 ? 11 : 9.5 * Math.Sqrt(Math.Max(0, 1 - Math.Pow((y - 63) / 10.0, 2))) + Math.Max(0, 65 - y) * 0.7, wideTop = 26.5 + l.Build * 2.5;
            double arm = y < 82 ? wideTop - Math.Sin(Math.Clamp((y - 66) / 16.0, 0, 1) * Math.PI * 0.62) * 4.2 : wideTop - 3.9 + (y - 82) * 0.12;
            if (dx < scoop || dx > arm || c.Get(x, y) == 0 || x < R(Cx - Half(y)) || x > R(Cx + Half(y))) continue;   // (long hair hangs beside the neck: the straps stay on his body)
            bool edge = dx < scoop + 2 && y < 75 || dx > arm - 1.9 || y is 73 or 74 && dx < 5;
            double nx = (x - Cx) / 27; bool top = c.Get(x, y - 1) == 0;
            c.Set(x, y, edge ? (nx > 0.5 ? Shade(kit.Trim) : kit.Trim) : nx > 0.72 ? shDD : nx > 0.36 || (x + y * 2) % 23 == 0 && y > 82 ? shD : top || nx < -0.5 && nx > -0.72 ? shL : sh);
        }
        int k = 2, w = PixelFont.Width(number, true, k), nx0 = R(Cx) - w / 2, ny = 76;
        // A trim that is hard to read on the shirt goes round a white or a dark number instead.
        bool reads = PixelKit.Contrast(kit.Number, sh) >= 4.5; uint ink = reads ? kit.Number : PixelKit.InkOn(sh), round = reads ? shDD : PixelKit.Contrast(ink, kit.Number) >= 3 ? kit.Number : shDD;
        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) PixelFont.Draw(c, number, nx0 + a, ny + b, round, true, k);
        PixelFont.Draw(c, number, nx0, ny, ink, true, k);
    }

    private static int Noise(int x, int y, uint seed) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263) ^ seed * 2246822519u; h = (h ^ h >> 13) * 1274126177; return (int)((h ^ h >> 16) % 100); } }

    /// <summary>One loc: three pixels wide, twisted, lit on its left, with a narrow end.</summary>
    private static void Rope(PixelCanvas c, int x, int top, int end, int i, uint h, uint hd)
    {
        uint light = Mix(h, Hex("#FFE2BE"), Luma(h) > 0.35 ? 0.3 : 0.2);
        for (int y = top; y < end; y++)
        {
            int at = x + ((y / 6 + i) % 3 == 0 ? 1 : 0); bool twist = (y + i * 2) % 5 == 0;
            if (y < end - 2) { c.Set(at - 1, y, twist ? hd : light); c.Set(at + 1, y, hd); }
            c.Set(at, y, twist ? hd : h);
        }
    }

    private static void Behind(PixelCanvas c, PlayerLook l, uint h, uint hd, uint seed)
    {
        if (l.Cut == HairCut.Long) for (int y = 22; y < 70; y++) for (int x = 0; x < W; x++) { double d = Math.Abs(x - Cx), w = 19 + (y > 30 ? 1.6 : (y - 22) * 0.2) - (y > 60 ? (y - 60) * 0.7 : 0); if (d < w) c.Set(x, y, x % 4 == 0 || d > w - 2 ? hd : h); }
        // Ropes of hair, each its own length, with the dark between them.
        if (l.Cut == HairCut.Locs)
        {
            int hang = seed % 5 < 2 ? 51 : 64;   // to the jaw, or to the shoulders
            foreach (int side in new[] { -1, 1 })
            {
                for (int y = 24; y < hang - 7; y++) for (int d = 9; d < 20; d++) c.Set(R(Cx + side * d), y, Shade(hd, 0.7));
                for (int i = 0; i < 4; i++) Rope(c, R(Cx + side * (10 + i * 3.7)), 22 + i, hang - i / 3 * 5 + Noise(i, side + 7, seed) % 8, i, h, hd);
            }
        }
    }

    private static void Beard(PixelCanvas c, PlayerLook l, uint hair, uint hairD, uint skin, Func<int, int, bool> face, double jaw, uint seed)
    {
        if (l.Beard == BeardCut.None) return;
        uint stub = Mix(skin, hair, 0.34);
        for (int y = 38; y < 63; y++) for (int x = 0; x < W; x++)
        {
            double d = Math.Abs(x - Cx); bool on = face(x, y);
            bool lips = y is > 47 and < 54 && d < 6.5, tache = y is 47 or 48 && d < 8 && !(d < 1 && y == 47);
            bool full = y > 46 && (d > 7.5 || y > 53) || y > 38 && y <= 46 && d > 14.4 - (y - 38) * 0.15;
            bool goat = y > 47 && d < 7.5 && !lips;
            // A full beard grows a little past the jaw.
            bool past = l.Beard == BeardCut.Full && !on && y > 50 && y < 61 && d < jaw + 3 - Math.Max(0, y - 54) * 1.1;
            bool draw = l.Beard switch { BeardCut.Full => (full || tache) && on && !lips || past, BeardCut.Goatee => (goat && y > 53 || tache || goat && d > 6) && on, BeardCut.Moustache => tache, _ => (full || tache) && on && !lips };
            if (!draw) continue;
            c.Set(x, y, l.Beard == BeardCut.Stubble ? ((x + y) % 2 == 0 ? stub : Mix(skin, hair, 0.2)) : x > Cx + 8 || Noise(x, y, seed) < 22 ? hairD : hair);
        }
    }

    private static void Hair(PixelCanvas c, PlayerLook l, uint h, uint hd, uint hl, uint skin, uint dark, Func<int, int, bool> face, Func<int, double> half, uint seed)
    {
        const int line = 25;                       // where the hair meets the forehead
        // One shape for every cut: inside an oval over the skull, above the hairline, and down the temples to the ears.
        void Over(double up, double side, int hairline, int burn, Func<int, int, uint> ink, Func<int, double>? edge = null)
        {
            for (int y = 0; y < 46; y++) for (int x = 0; x < W; x++)
            {
                double d = x - Cx, rx = 15.6 + side, top = Crown - up, ry = 32 - top;
                double q = y < 32 ? Math.Pow(Math.Abs(d) / rx, 2.3) + Math.Pow((32 - y) / ry, 2.3) : Math.Abs(d) <= rx ? 0 : 2;
                double low = edge?.Invoke(x) ?? hairline + Math.Max(0, Math.Abs(d) - 9) * 0.35;
                bool temple = Math.Abs(d) > 12.6 && y < burn;
                if (q <= 1 && (y < low || temple)) c.Set(x, y, ink(x, y));
            }
        }
        uint Straight(int x, int y) => x > Cx + 10 || Noise(x, y / 5, seed) < 16 ? hd : Noise(x + 50, y / 6, seed) < 12 || y < Crown + 3 && x < Cx && x > Cx - 9 ? hl : h;
        uint Tight(int x, int y) => x > Cx + 11 || Noise(x, y, seed) < 22 ? hd : Noise(x + 9, y, seed) < 10 ? hl : h;
        switch (l.Cut)
        {
            case HairCut.Bald:
                for (int y = 20; y < 24; y++) for (int x = 28; x < 35 - (y - 20); x++) c.Set(x, y, Lit(skin, 0.5)); break;
            case HairCut.Buzz: Over(0.6, 0.4, line, 35, (x, y) => (x + y) % 2 == 0 ? Mix(h, skin, 0.45) : Mix(h, skin, 0.28)); break;
            case HairCut.Fade:
                Over(0.8, 0.5, line, 36, (x, y) => y > 30 ? Mix(h, skin, 0.7) : y > 25 ? Mix(h, skin, 0.5) : Mix(h, skin, 0.3)); Over(4, -1.5, line, 20, Tight); break;
            case HairCut.Waves:
                Over(1.6, 0.8, line, 35, (x, y) => ((int)(Math.Sqrt((x - Cx) * (x - Cx) * 0.8 + (y - 10) * (y - 10) * 1.6)) % 4 == 0) ? hl : x > Cx + 10 ? hd : h); break;
            case HairCut.Afro:
                for (int y = 0; y < 42; y++) for (int x = 0; x < W; x++)
                {
                    double d = x - Cx, q = d * d / (26.5 * 26.5) + (y - 21.0) * (y - 21) / (21.0 * 21);
                    if (q > 1 - Noise(x, y, seed) % 9 * 0.004 || face(x, y) && y >= line - 1 + Math.Abs(d) * 0.04 && Math.Abs(d) < 14.6) continue;
                    if (y > 30 && Math.Abs(d) < 18.5 && y > 33) continue;
                    c.Set(x, y, d > 13 || y > 30 || Noise(x / 2, y / 2, seed) < 20 ? hd : Noise(x / 2 + 9, y / 2, seed) < 13 && d < 6 ? hl : h);
                }
                break;
            case HairCut.HighTop:
                Over(0.8, 0.5, line, 36, (x, y) => y > 28 ? Mix(h, skin, 0.6) : Mix(h, skin, 0.35));
                for (int y = 3; y < line; y++) for (int x = R(Cx - 14.5 - (line - y) * 0.06); x <= Cx + 14.5 + (line - y) * 0.06; x++) if (y > 3 || Math.Abs(x - Cx) < 13) c.Set(x, y, x > Cx + 9 || Noise(x / 2, y / 2, seed) < 18 ? hd : y < 6 && x < Cx + 4 ? hl : h); break;
            case HairCut.Twists:
                Over(1.5, 0.6, line, 36, (x, y) => y > 28 ? Mix(h, skin, 0.4) : hd);
                for (int i = 0; i < 26; i++)
                {
                    double a = Math.PI * (0.06 + 0.88 * (i % 13) / 12.0); int r = i < 13 ? 15 : 9; int x = R(Cx - Math.Cos(a) * r), y = R(23 - Math.Sin(a) * (i < 13 ? 14 : 7)), tall = 4 + Noise(i, 3, seed) % 3;
                    c.Rect(x - 1, y - tall, 3, tall + 2, h); c.Set(x - 1, y - tall, hl); c.Set(x + 1, y - tall + 2, hd); c.Set(x, y - tall + 3, hd); c.Set(x + 1, y, hd);
                }
                for (int i = 0; i < 6; i++) c.Rect(R(Cx - 12 + i * 4.4), line - 1, 2, 2 + Noise(i, 7, seed) % 3, i % 2 == 0 ? h : hd); break;
            case HairCut.Cornrows:
                Over(1, 0.5, line, 36, (x, y) => { double d = (x - Cx) / Math.Max(2, y - 6.0) * 9; int m = (int)Math.Floor(d * 1.15 + 60) % 4; return m == 0 ? Mix(skin, h, 0.3) : (y + x) % 4 == 0 ? hl : m == 3 ? hd : h; });
                foreach (int s in new[] { -1, 1 }) for (int y = 42; y < 68; y++) for (int w = 0; w < 4; w++) { int x = R(Cx + s * 18) - 2 + w; c.Set(x, y, y > 64 ? hl : (y + w) % 4 == 0 ? hd : h); } break;
            case HairCut.Locs:
                // They fall from the crown to both sides, then hang in front of the ears.
                Over(4.5, 2.2, line, 44, (x, y) => { double a = Math.Atan2(x - Cx, y - 4.0) * 7.5 + 60; double f = a - Math.Floor(a); return f < 0.3 ? Shade(hd, 0.8) : (y + (int)a * 2) % 5 == 0 ? hd : f < 0.62 && x < Cx + 9 ? Mix(h, hl, 0.7) : h; });
                foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) Rope(c, R(Cx + s * (14.5 + i * 3.6)), 24, 40 + i * 6 + Noise(i, s + 5, seed) % 6, i, h, hd); break;
            case HairCut.Crop:
                Over(4.5, 1, line, 37, Straight, x => line - 1 + Noise(x / 3, 4, seed) % 4 + Math.Max(0, Math.Abs(x - Cx) - 10) * 0.4); break;
            case HairCut.SideSweep:
                Over(7.5, 1.8, line, 38, (x, y) => x > Cx + 11 || (x * 2 + y * 3) % 13 == 0 ? hd : (x * 2 + y * 3) % 13 == 6 || y < 14 && x < Cx + 4 ? hl : h, x => x < Cx - 8 ? line + 5 : line + 5 - (x - Cx + 8) * 0.36); break;
            case HairCut.Curls:
                Over(5, 2.4, line, 38, Tight);
                for (int i = 0; i < 34; i++) { double a = Math.PI * (0.02 + 0.96 * (i % 17) / 16.0); double r = i < 17 ? 1 : 0.62; int x = R(Cx - Math.Cos(a) * 17.5 * r), y = R(25 - Math.Sin(a) * 14 * r - 1); c.Oval(x, y, 2.6, 2.6, h); c.Set(x - 1, y - 1, hl); c.Set(x, y - 1, hl); c.Rect(x, y + 2, 2, 1, hd); c.Set(x + 2, y, hd); } break;
            case HairCut.Long:
                Over(5, 2.6, line - 2, 58, Straight, x => line - 5 + Math.Abs(x - Cx) * 0.95); c.Rect(R(Cx), 13, 1, 9, hd); break;
            case HairCut.Bun:
                c.Oval(Cx, 7, 6.6, 6, h); c.Oval(Cx - 2, 5, 2, 1.6, hl); for (int x = 34; x < 43; x++) c.Set(x, 13, hd);
                Over(3, 1, line - 1, 36, (x, y) => (int)(Math.Abs(x - Cx) * 0.9 + 100 - y * 0.55) % 5 == 0 ? hd : (int)(Math.Abs(x - Cx) * 0.9 + 100 - y * 0.55) % 5 == 2 && x < Cx ? hl : h); break;
            case HairCut.Mohawk:   // visual run V2: these four
                Over(0.8, 0.5, line, 36, (x, y) => y > 28 ? Mix(h, skin, 0.62) : Mix(h, skin, 0.42));
                for (int x = R(Cx - 7); x <= Cx + 7; x++) { int t = 4 + Noise(x / 2, 5, seed) % 4 + (Math.Abs(x - Cx) > 5 ? 2 : 0); for (int y = t; y < line + 1; y++) c.Set(x, y, x > Cx + 4 || Noise(x / 2, y / 2, seed) < 20 ? hd : y < t + 2 ? hl : h); } break;
            case HairCut.Puff:
                Over(1.4, 0.6, line, 36, (x, y) => (x * 2 + y) % 7 == 0 ? hd : Noise(x, y, seed) < 10 ? hl : h);
                for (int y = 0; y < 16; y++) for (int x = 0; x < W; x++) { double q = (x - Cx) * (x - Cx) / 210 + (y - 8.0) * (y - 8) / 62; if (q < 1 - Noise(x, y, seed) % 9 * 0.02) c.Set(x, y, x > Cx + 7 || Noise(x / 2, y / 2, seed) < 22 ? hd : Noise(x / 2 + 9, y / 2, seed) < 16 ? hl : h); } c.Rect(R(Cx) - 8, 15, 17, 2, hd); break;
            case HairCut.SlickBack:
                Over(4.5, 1.2, line - 2, 38, (x, y) => x > Cx + 12 || (x + 60) % 5 == 0 ? hd : (x + 60) % 5 == 2 && y < 23 ? hl : h, x => line - 3 + Math.Abs(x - Cx) * 0.28); break;
            case HairCut.Curtains:
                Over(6, 2.4, line, 44, Straight, x => line - 5 + Math.Abs(x - Cx) * 0.95); c.Rect(R(Cx), 12, 1, 8, hd); break;
            case HairCut.Messy:
                Over(5, 2, line, 38, Straight, x => line + Noise(x / 4, 8, seed) % 6);
                for (int i = 0; i < 13; i++) { double a = Math.PI * (0.04 + 0.92 * i / 12.0); int x = R(Cx - Math.Cos(a) * 16), y = R(24 - Math.Sin(a) * 13), tall = 3 + Noise(i, 2, seed) % 5; for (int j = 0; j < tall; j++) c.Rect(x - (tall - j) / 3 + (Noise(i, 9, seed) % 3 - 1) * j / 3, y - j, 1 + (tall - j) / 2, 1, j > tall - 2 ? hl : h); } break;
        }
    }
}
