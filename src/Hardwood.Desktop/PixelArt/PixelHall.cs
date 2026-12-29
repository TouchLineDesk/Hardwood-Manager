using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V9 (`claude/danny-pixel-match-view-dec25.md`, PV7): what sort of building it is. A gym has two rows of wooden bleachers, painted block walls and a scoreboard on the far one; a small hall has fewer rows with a
/// curtain over them; an arena goes up out of the picture. How well it is kept shows too, by the level the club's own books give it: 1 is worn and dull, 2 plain, 3 polished, 4 has chairs in the club's colour, lit stairs and
/// lights along the ends, 5 a big screen over the far side. At level 3 an arena is as it was before this run.
/// </summary>
public sealed class PixelHall
{
    public HallSize Size { get; }
    public int Level { get; }
    public int FarRows { get; } public int NearRows { get; } public int EndCols { get; }
    public bool Gym => Size == HallSize.Gym;
    /// <summary>The scoreboard on a gym's wall, or the big screen of the best buildings: its middle is over half court. Nobody sits behind it.</summary>
    public bool HasScreen => Gym || Level >= 5 || HasCube || _h.Night is { Nation: true };
    /// <summary>Visual run V22: a scoreboard with four faces hangs over half court in every arena that is kept up.</summary>
    public bool HasCube => Size == HallSize.Arena && Level >= 3;
    public int ScreenHalf => Gym ? Level >= 5 ? 46 : 30 : Level >= 5 || _h.Night is { Nation: true } ? 45 : 38;
    public const int ScreenX = PixelArena.X0 + PixelArena.CourtW / 2;
    public int ScreenTop => Gym ? 7 : 24;
    public int ScreenDeep => Gym ? 21 : 38;
    public bool Hides(int x, int row) => PixelTunnel.Hides(_h.Night, x, row) || PixelGym.Shut(this, _h, x, row) || HasScreen && row >= (Gym ? 1 : 0) && row < PixelArena.NearRow && Math.Abs(x - ScreenX) < ScreenHalf + 7;
    /// <summary>The top of the far stand: the wall is above it.</summary>
    public int WallFoot => PixelArena.FarFirst - (FarRows - 1) * 20 - 16;

    public uint Chair { get; } public uint Riser { get; } public uint RiserB { get; } public uint Edge { get; }
    /// <summary>The stairs: the upper and the lower half of a step, and its lit edge.</summary>
    public (uint A, uint B, uint Lip) Stair => Gym ? (Hex("#5E5A55"), Hex("#4E4A46"), Hex("#8C867C")) : (Hex("#3B3B5E"), Hex("#30304F"), Hex("#6A6B92"));
    private readonly uint _paint, _trim, _wall, _wallD, _joint; private readonly PixelHouse _h;
    private static readonly uint Bench = Hex("#8A6238"), Plank = Hex("#5C4028"), PlankB = Hex("#523822"), PlankE = Hex("#7C5A38"), Dark = Hex("#0E0C18"), Lamp = Hex("#FFD98A"), Amber = Hex("#FFC23C"), Glass = Hex("#0B0A14"), Rim = Hex("#54597F");

    public PixelHall(PixelHouse h)
    {
        _h = h; var hall = h.Night?.Hall ?? ArenaHall.Plain; bool students = h.Night is { Students: true };
        (Size, Level) = (hall.Size, hall.Level);
        (FarRows, NearRows, EndCols) = Size switch { HallSize.Gym => (2, 3, students ? 2 : 1), HallSize.Hall => (3, 4, 4), _ => (6, 5, 8) };
        _paint = h.Night != null ? Hex(h.Night.HomeColour) : h.Paint; _trim = h.Night != null ? Hex(h.Night.HomeTrim) : h.Trim;
        Chair = Gym ? Level >= 4 ? Mix(_paint, Bench, 0.3) : Bench : Level switch { 1 => Hex("#4B4A58"), 2 => Hex("#3C4058"), 3 => Hex("#343A63"), _ => Mix(_paint, Dark, 0.42) };
        (Riser, RiserB, Edge) = Gym ? (Plank, PlankB, PlankE) : (Hex("#1B1930"), Hex("#211F39"), Hex("#2C2A48"));
        if (h.Night?.Host is { } host) { uint own = Hex(host.Colour); Chair = Mix(own, Dark, 0.42); (Riser, RiserB) = (Mix(Riser, own, 0.13), Mix(RiserB, own, 0.13)); }   // (visual run V21)
        // A gym's walls: pale blocks above, the club's colour below; the shade is the house lights'.
        _wall = Gym ? Hex("#8F8A80") : Hex("#17152A"); _wallD = Mix(_paint, Dark, Gym ? 0.3 : 0.62); _joint = Gym ? Hex("#7B766D") : Hex("#110F20");
    }

    /// <summary>The bowl's floor round the court: dark matting, or a gym's own boards running on past the lines.</summary>
    public void Surround(PixelCanvas c)
    {
        for (int y = 91; y < PixelArena.NearFirst - 16; y++) for (int x = 60; x < PixelArena.W - 60; x++)
            if (Gym) c.Set(x, y, Mul(_h.Wood, 0.4 + (y % 5 == 4 ? -0.05 : 0) + ((x + y / 5 * 37) % 71 == 0 ? -0.06 : 0)));
            else if (y >= 96 && (x / 9 + y / 7) % 2 == 0) c.Set(x, y, Hex("#110F1E"));
    }

    /// <summary>What is behind the last rows: over the far side, past the ends and under the near side.</summary>
    public void Walls(PixelCanvas c)
    {
        if (Size == HallSize.Arena) return;
        int foot = WallFoot, near = PixelArena.NearFirst + (NearRows - 1) * 20 + 5;
        if (Gym) Blocks(c, 0, 0, PixelArena.W, foot, foot - 14); else Curtain(c, foot);
        c.Rect(0, near, PixelArena.W, PixelArena.H - near, Dark);
        foreach (bool right in new[] { false, true })
        {
            int edge = PixelArena.SideX(right, EndCols - 1) + (right ? 11 : -11), x = right ? edge : 0, w = right ? PixelArena.W - edge : edge; const int top = 91, deep = PixelArena.NearFirst - 16 - top;
            if (!Gym) { c.Rect(x, top, w, deep, _wall); c.Rect(right ? edge : edge - 3, top, 3, deep, _wallD); continue; }
            Blocks(c, x, top, w, deep, top + deep);
            // Mats on the wall behind the basket, in the club's colour, and a door.
            int mat = right ? edge + 1 : edge - 9; c.Rect(mat, top, 8, deep, _wallD); for (int y = top; y < top + deep; y += 26) c.Rect(mat, y, 8, 1, Shade(_wallD)); c.Rect(right ? mat + 7 : mat, top, 1, deep, Lit(_wallD, 0.2));
            int door = right ? edge + 14 : edge - 34; c.Rect(door, 168, 20, 34, PixelHead.Ink); c.Rect(door + 1, 169, 18, 33, Hex("#6A4A34")); c.Rect(door + 10, 169, 1, 33, PixelHead.Ink); c.Rect(door + 4, 173, 4, 7, Hex("#A9C4D4")); c.Rect(door + 13, 173, 4, 7, Hex("#A9C4D4"));
        }
        if (!Gym) return;
        // The nickname on the wall, either side of the scoreboard.
        string s = PixelFont.Plain(_h.Night is { HomeName.Length: > 0 } own ? own.HomeName : _h.Right); if (s.Length == 0 || PixelFont.Width(s, true, 2) > 260) s = PixelFont.Plain(_h.Code); int k = PixelFont.Width(s, true, 2) <= 260 ? 2 : 1, wide = PixelFont.Width(s, true, k);
        foreach (int mid in new[] { 312, 688 }) { uint ink = PixelKit.Contrast(_paint, _wall) >= 1.9 ? _paint : PixelHead.Ink; PixelFont.Draw(c, s, mid - wide / 2, 5, ink, true, k); }
    }

    private void Blocks(PixelCanvas c, int x0, int y0, int w, int h, int band)
    {
        for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++)
        {
            bool low = y >= band; int row = y / 7; bool joint = y % 7 == 6 || (x + row % 2 * 8) % 16 == 0; uint wall = low ? _wallD : _wall;
            c.Set(x, y, joint ? low ? Shade(_wallD, 0.88) : _joint : (x / 16 * 7 + row * 13) % 11 == 0 ? Mul(wall, 0.96) : wall);
        }
        if (band > y0 && band < y0 + h) c.Rect(x0, band - 2, w, 2, _trim);
    }
    private void Curtain(PixelCanvas c, int foot)
    {
        for (int x = 0; x < PixelArena.W; x++) { double fold = Math.Sin(x * 0.42) * 0.12 + Math.Sin(x * 0.13) * 0.06; c.Rect(x, 0, 1, foot, Mul(_wallD, 0.8 + fold)); }
        c.Rect(0, foot - 2, PixelArena.W, 2, Shade(_wallD, 0.6));
    }

    /// <summary>The lights of a well-kept building: along the stairs and up the front of both ends.</summary>
    public void Lamps(PixelCanvas c)
    {
        // Under a big screen nobody could see over, there is the way in to the seats.
        if (HasScreen && !Gym) { int l = ScreenX - 34, y = PixelArena.FarFirst - 17; c.Rect(l, y, 68, 20, PixelHead.Ink); c.Rect(l + 2, y + 4, 64, 16, Hex("#08070F")); c.Rect(l, y, 68, 3, _paint); c.Rect(l + 2, y + 17, 64, 3, Hex("#26243C")); }
        if (Level < 4) return;
        foreach (int a in PixelArena.FarAisles) for (int row = 0; row < FarRows; row++) foreach (int x in new[] { a + 2, a + 28 }) { int y = PixelArena.FarFirst - row * 20 - 6; c.Rect(x, y, 2, 2, Lamp); c.Rect(x - 1, y + 2, 4, 1, Mix(Lamp, Hex("#30304F"), 0.6)); }
        uint glow = Luma(_paint) > 0.16 ? Lit(_paint, 0.3) : Lit(_trim, 0.1);
        foreach (bool right in new[] { false, true })
        {
            int x = PixelArena.SideX(right, 0) + (right ? -14 : 11); c.Rect(x - 1, 100, 5, PixelArena.Y0 + PixelArena.CourtH - 74, PixelHead.Ink);
            for (int y = 101; y < PixelArena.Y0 + PixelArena.CourtH + 25; y++) c.Rect(x, y, 3, 1, y % 12 < 9 ? glow : Shade(glow, 0.6));
            // Along the rail beside the board (the visitors' cloth goes over it).
            int from = right ? PixelArena.X0 + PixelArena.CourtW + 6 : 0, to = right ? PixelArena.W : PixelArena.X0 - 6; c.Rect(from, PixelArena.FarFirst + 7, to - from, 5, PixelHead.Ink);
            for (int i = from; i < to; i++) c.Rect(i, PixelArena.FarFirst + 8, 1, 3, i % 16 < 12 ? glow : Shade(glow, 0.6));
        }
    }

    /// <summary>Scuffs on the boards of a worn floor, where the feet go.</summary>
    public void Wear(PixelCanvas c, Func<int, int, int> roll)
    {
        if (Level > 1) return;
        for (int i = 0; i < 150; i++)
        {
            int x = PixelArena.X0 + roll(i + 7000, PixelArena.CourtW - 14), y = PixelArena.Y0 + 3 + roll(i + 8000, PixelArena.CourtH - 6), w = 3 + roll(i + 9000, 9);
            for (int k = 0; k < w; k++) c.Dim(x + k, y + (k > w / 2 ? 1 : 0), 0.82);
        }
    }

    /// <summary>Visual run V22: the rest of the hanging scoreboard round its near face: the frame it hangs from, the two faces turned away and the lit ring under it.</summary>
    private void Cube(PixelCanvas c, int l, int t, int w, int d)
    {
        const int deep = 9; uint side = Hex("#1A1830"), lamp = Luma(_paint) > 0.16 ? Lit(_paint, 0.3) : Lit(_trim, 0.1);
        foreach (int hang in new[] { l + 6, l + w / 2, l + w - 7 }) { c.Rect(hang - 1, 0, 3, t - 9, PixelHead.Ink); c.Rect(hang, 0, 1, t - 9, Rim); }
        c.Rect(l - 6, t - 10, w + 12, 9, PixelHead.Ink); c.Rect(l - 5, t - 9, w + 10, 6, Hex("#3A3E5C")); c.Rect(l - 5, t - 9, w + 10, 1, Rim); for (int x = l - 3; x < l + w + 3; x += 8) c.Line(x, t - 8, x + 4, t - 4, Rim);
        for (int i = 0; i <= deep; i++)
        {
            int off = i / 2, y = t - 2 + off, h = d + 4 - 2 * off;
            foreach (int x in new[] { l - 2 - i, l + w + 1 + i }) { c.Rect(x, y, 1, h, i == deep ? PixelHead.Ink : side); c.Set(x, y, PixelHead.Ink); c.Rect(x, y + h, 1, 5 - off / 2, i == deep ? PixelHead.Ink : Shade(lamp, 0.6)); c.Set(x, y + h + 5 - off / 2, PixelHead.Ink); if (i is > 1 and < 8) { for (int j = 5; j < h - 4; j += 4) c.Set(x, y + j, i % 3 == 0 ? Shade(Amber, 0.5) : Hex("#2E2A4A")); } }
        }
        c.Rect(l - 2, t + d + 2, w + 4, 7, PixelHead.Ink); for (int x = l - 1; x <= l + w; x++) c.Rect(x, t + d + 2, 1, 5, (x - l + 1) % 12 < 9 ? lamp : Shade(lamp, 0.6));
    }

    /// <summary>Its shadow on the floor: soft, and longer than it is deep, for the lamps are all round it.</summary>
    public void Shadow(PixelCanvas c)
    {
        if (!HasCube) return; double half = ScreenHalf + 34, tall = 36; int mx = ScreenX, my = PixelArena.Y0 + PixelArena.CourtH / 2 + 6;
        for (int y = -(int)tall - 6; y <= tall + 6; y++) for (int x = -(int)half - 9; x <= half + 9; x++) { double u = Math.Max(Math.Abs(x) - half + 24, 0) / 33, v = Math.Max(Math.Abs(y) - tall + 16, 0) / 22, far = Math.Sqrt(u * u + v * v); if (far < 1) c.Dim(mx + x, my + y, 1 - 0.13 * Math.Min(1, (1 - far) * 1.4)); }
    }

    /// <summary>The scoreboard on the wall, or the big screen: the score and the clock of the moment; on the screen the club's emblem and the word of a big play as well.</summary>
    /// <param name="shout">The word of a big play just made ("" most of the time).</param>
    public void Screen(PixelCanvas c, int home, int away, double left, string shout, double clock)
    {
        if (!HasScreen) return; var n = _h.Night; int l = ScreenX - ScreenHalf, w = ScreenHalf * 2, t = ScreenTop, d = ScreenDeep; string time = Core.Engine.GameFlow.ClockText(left);
        string a = PixelFont.Plain(n?.HomeCode is { Length: > 0 } x ? x : "HOME"), b = PixelFont.Plain(n?.AwayCode is { Length: > 0 } y ? y : "AWAY");
        void Mid(string s, int at, int top, uint ink, bool big = false, int k = 1) => PixelFont.Draw(c, s, at - PixelFont.Width(s, big, k) / 2, top, ink, big, k);
        if (Gym)
        {
            c.Rect(l - 1, t - 1, w + 2, d + 2, PixelHead.Ink); c.Rect(l, t, w, d, _wallD); c.Rect(l + 1, t + 1, w - 2, d - 2, Glass);
            Mid(time, ScreenX, t + 3, Hex("#5BE08A"));
            // The best of them has the club's emblem at each end.
            if (Level >= 5 && n is { HomeArt.Length: > 0 }) { var (i1, i2) = PixelIcon.Inks(Glass, _trim); foreach (int at in new[] { l + 2, l + w - 17 }) PixelIcon.Draw(c, n.HomeArt, at, t + 3, 15, i1, i2); (l, w) = (l + 18, w - 36); }
            Mid(home.ToString(System.Globalization.CultureInfo.InvariantCulture), l + 12, t + 11, Amber, true); Mid(away.ToString(System.Globalization.CultureInfo.InvariantCulture), l + w - 12, t + 11, Amber, true); Mid(a, l + 11, t + 3, PixelHead.White); Mid(b, l + w - 11, t + 3, PixelHead.White); return;
        }
        if (HasCube) Cube(c, l, t, w, d); else foreach (int hang in new[] { l + 8, l + w - 9 }) c.Rect(hang, 0, 1, t, Rim);
        c.Rect(l - 2, t - 2, w + 4, d + 4, PixelHead.Ink); c.Rect(l - 1, t - 1, w + 2, d + 2, Rim); c.Rect(l, t, w, d, Glass);
        int page = (int)Math.Floor(clock / 7) % 3; uint ink = PixelKit.InkOn(_paint);
        if (shout.Length > 0) { bool on = (int)(clock * 3) % 2 == 0; c.Rect(l, t, w, d, on ? _paint : Glass); int big = PixelFont.Width(shout, true, 2) <= w - 6 ? 2 : 1; Mid(shout, ScreenX, t + d / 2 - PixelFont.Height(true, big) / 2, on ? ink : PixelHead.White, true, big); }
        else if (n is { Nation: true }) PixelHost.Screen(c, n, l, t, w, home, away, time, clock);
        else if (page == 1 && n is { HomeArt.Length: > 0 }) { c.Rect(l, t, w, d, _paint); var (i1, i2) = PixelIcon.Inks(_paint, _trim); PixelIcon.Draw(c, n.HomeArt, ScreenX - 15, t + 4, 30, i1, i2); }
        else
        {
            int k = Math.Max(home, away) > 99 ? 1 : 2, q = w / 4;
            Mid(a, l + q, t + 4, PixelHead.White, true); Mid(b, l + w - q, t + 4, PixelHead.White, true);
            Mid(home.ToString(System.Globalization.CultureInfo.InvariantCulture), l + q, t + 13, Amber, true, k); Mid(away.ToString(System.Globalization.CultureInfo.InvariantCulture), l + w - q, t + 13, Amber, true, k); Mid(time, ScreenX, t + 30, Hex("#5BE08A"));
        }
        for (int j = 1; j < d; j += 2) for (int i = 0; i < w; i++) c.Dim(l + i, t + j, 0.9);
    }
}
