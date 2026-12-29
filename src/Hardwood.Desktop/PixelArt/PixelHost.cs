using Hardwood.Core.Graphics;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V21 (`claude/danny-pixel-100-ideas-dec28.md`, I1 to I3): what makes a national game's building the host country's own (<see cref="HostLook"/>): its paint, the edge of its floor, its wood and what is stained into it, the
/// chairs; the look of the Olympic Games; both nations' flags on the big screen, and those of everybody at the tournament along the rail. No flag is ever laid on the floor, and nothing here is a real venue's or an event's own mark.
/// </summary>
public static class PixelHost
{
    public static readonly uint Gold = Hex("#F2C230"), Silver = Hex("#C9D1DC"), Bronze = Hex("#C8803E");

    /// <summary>The Games' colours, another set each time: the apron, the trim and the lanes. They are nobody's own.</summary>
    public static (uint Apron, uint Trim, uint Lane) Palette(int year) => (year / 4 % 4) switch
    {
        3 => (Hex("#3B2470"), Hex("#FF8A66"), Hex("#0E8C8C")), 0 => (Hex("#0B5563"), Hex("#FFC845"), Hex("#C23A72")), 1 => (Hex("#1E2A6B"), Hex("#7FE0C0"), Hex("#D9622B")), _ => (Hex("#6A1F4F"), Hex("#8FD3F5"), Hex("#2B6CB0")),
    };
    private static uint Wood(HostWood w) => w switch { HostWood.Light => Hex("#EBCB98"), HostWood.Dark => Hex("#B98654"), _ => Hex("#DDB07A") };

    /// <summary>The neutral floor in the host's paint, or the Games'. A house whose host nobody knows stays as it is.</summary>
    public static PixelHouse Dress(PixelHouse h)
    {
        if (h.Night is not { Nation: true } n || n.Host == null && n.Games == 0) return h; var floor = h.Floor ?? new PixelFloor(FloorPattern.Plain, false, "", "", false, h.Paint, null, "", 0, 0, null);
        if (n.Games > 0)
        {
            var (apron, trim, lane) = Palette(n.Games);
            return h with { Paint = apron, Trim = trim, Lettering = PixelKit.InkOn(apron), CentreInk = apron, Lane = lane, Wood = Wood(HostWood.Light), Inner = null, Floor = floor with { Pattern = FloorPattern.Plain, Dark = false, Scene = n.Host?.Scene ?? HostScene.None, Ribbons = true, NameInk = apron } };
        }
        var host = n.Host!; uint paint = Hex(host.Colour);
        return h with { Paint = paint, Trim = Hex(host.Trim), Lettering = PixelKit.InkOn(paint), CentreInk = paint, Lane = paint, Wood = Wood(host.Wood), Inner = null, Floor = floor with { Pattern = host.Scene != HostScene.None ? FloorPattern.Plain : host.Pattern, Dark = host.Wood == HostWood.Dark, Scene = host.Scene, NameInk = paint } };
    }

    // ---------------------------------------------------------------- the wood
    /// <summary>Where a scene is stained into the wood (a point in feet): dunes, one behind the other; two palms in front of a low sun; a river that winds from one end to the other.</summary>
    public static bool Stained(HostScene s, double x, double y)
    {
        switch (s)
        {
            case HostScene.Dunes: { double a = 16 + 6 * Math.Sin(x / 11) + 2 * Math.Sin(x / 4.6 + 1), b = 30 + 5 * Math.Sin(x / 14 + 2.4), c = 42 + 3.5 * Math.Sin(x / 9 + 4.2); return y > a && y < a + 4 + 2 * Math.Sin(x / 11 + 0.8) || y > b && y < b + 3.4 + 1.6 * Math.Sin(x / 14 + 3) || y > c && y < c + 2.6; }
            case HostScene.Palms:
            {
                double dx = x - 47, dy = y - 25; if (dx * dx + dy * dy < 15 * 15 && (y < 25 || (int)Math.Floor((y - 25) / 1.6) % 2 == 0)) return true;
                foreach (var (px, top, dir) in new[] { (27.0, 9.0, 1.0), (67.0, 9.0, -1.0) })
                {
                    double trunk = px + dir * Math.Pow((y - top) / 34, 2) * -5; if (y > top && y < 46 && Math.Abs(x - trunk) < 0.55 + (y - top) / 60) return true;
                    // (Six fronds, each an arc that falls away from the crown.)
                    for (int i = 0; i < 6; i++) { double q = Math.PI * (0.06 + i * 0.176), reach = 8.5, ux = Math.Cos(q), u = (x - px) / (ux * reach); if (u is <= 0 or > 1) continue; double line = top - Math.Sin(q) * reach * u * 0.75 + u * u * 6.5; if (Math.Abs(y - line) < 0.95 * (1.1 - u)) return true; }
                }
                return false;
            }
            case HostScene.River: { double mid = 25 + 13 * Math.Sin((x - 4) / 12.5) * (0.75 + 0.25 * Math.Sin(x / 23)); double off = Math.Abs(y - mid); return off < 3.4 || off > 4.4 && off < 5; }
            default: return false;
        }
    }
    /// <summary>Three ribbons side by side, as a medal hangs on, that sweep up the floor from one corner to the other: gold, silver, bronze (0 to 2), or −1.</summary>
    public static int Ribbon(double x, double y) { double u = Math.Clamp((x - 4) / 86, 0, 1), mid = 45 - 40 * (u * u * (3 - 2 * u)), off = y - mid; return off is >= -4.2 and < 4.2 ? (int)((off + 4.2) / 2.8) : -1; }

    // ---------------------------------------------------------------- the edge of the floor
    private static readonly string[] Star = { "0010000", "1111100", "0111000", "0101000" };
    /// <summary>Whether a pixel of the edge is painted: so many along it, 0 to 4 across.</summary>
    public static bool Painted(HostEdge e, int i, int j)
    {
        static int Mod(int a, int m) => (a % m + m) % m;
        switch (e)
        {
            case HostEdge.Teeth: return j >= Math.Abs(Mod(i, 8) - 4) * 1.25;
            case HostEdge.Stars: { int k = Mod(i, 9); return j < 4 && k < 7 && Star[j][k] == '1'; }
            case HostEdge.Waves: return Math.Abs(j - 2 - 2 * Math.Sin(i * Math.PI / 6)) < 0.95;
            case HostEdge.Lozenges: return Math.Abs(Mod(i, 7) - 3) + Math.Abs(j - 2) <= 2;
            case HostEdge.Steps: { int k = Mod(i, 14), up = k < 7 ? k / 2 : (13 - k) / 2; return j >= 4 - up; }
            case HostEdge.Chevrons: return Mod(i + Math.Abs(j - 2), 6) < 2;
            case HostEdge.Checks: return j < 4 && (Mod(i, 4) / 2 + j / 2) % 2 == 0;
            case HostEdge.Braid: { double s = 2 * Math.Sin(i * Math.PI / 7); return Math.Abs(j - 2 - s) < 0.7 || Math.Abs(j - 2 + s) < 0.7; }
            case HostEdge.Dots: return j is 1 or 2 or 3 && Mod(i, 6) < 3;
            default: return j is >= 1 and <= 3 && Mod(i, 8) < 5;
        }
    }

    /// <summary>The edge round the apron, before the words go on it: the host's pattern, or the three ribbons of the Games. It stops short of the words along the near side.</summary>
    public static void Edge(PixelCanvas c, PixelHouse h)
    {
        if (h.Night is not { Nation: true } n || n.Host == null && n.Games == 0) return; const int x0 = PixelArena.X0 - PixelArena.ApronX, y0 = PixelArena.Y0 - PixelArena.ApronY, w = PixelArena.CourtW + 2 * PixelArena.ApronX, d = PixelArena.CourtH + 2 * PixelArena.ApronY;
        if (n.Games > 0) { var inks = new[] { Gold, Silver, Bronze }; for (int k = 0; k < 3; k++) { c.Rect(x0 + k, y0 + k, w - 2 * k, 1, inks[k]); c.Rect(x0 + k, y0 + d - 1 - k, w - 2 * k, 1, inks[k]); foreach (int x in new[] { x0 + 2 * k, x0 + w - 2 - 2 * k }) c.Rect(x, y0 + k, 2, d - 2 * k, inks[k]); } return; }
        uint ink = PixelKit.Contrast(h.Trim, h.Paint) >= 1.5 ? h.Trim : PixelKit.InkOn(h.Paint); var edge = n.Host!.Edge; int half = PixelFont.Width(PixelFont.Plain(h.Side), true) / 2 + 8, mid = PixelArena.X0 + PixelArena.CourtW / 2;
        for (int i = 10; i < w - 10; i++) for (int j = 0; j < 5; j++) if (Painted(edge, i - w / 2, j)) { c.Set(x0 + i, y0 + 3 + j, ink); if (Math.Abs(x0 + i - mid) > half) c.Set(x0 + i, y0 + d - 8 + j, ink); }
        for (int i = 10; i < d - 10; i++) for (int j = 0; j < 5; j++) if (Painted(edge, i - d / 2, j)) { c.Set(x0 + 6 - j, y0 + i, ink); c.Set(x0 + w - 7 + j, y0 + i, ink); }
    }

    // ---------------------------------------------------------------- the big screen and the rail
    /// <summary>Both flags over the score and the clock; every other few seconds the flags alone, larger.</summary>
    public static void Screen(PixelCanvas c, ArenaNight n, int l, int t, int w, int home, int away, string time, double clock)
    {
        string a = PixelFont.Plain(n.HomeCode), b = PixelFont.Plain(n.AwayCode); void Mid(string s, int at, int y, uint ink, bool big = false, int k = 1) => PixelFont.Draw(c, s, at - PixelFont.Width(s, big, k) / 2, y, ink, big, k);
        void Flag(bool ours, int x, int y, int fw, int fh) { c.Rect(x - 1, y - 1, fw + 2, fh + 2, PixelHead.Ink); c.Blit(ours ? PixelNation.Cloth(a, Hex(n.HomeColour), Hex(n.HomeTrim), fw, fh) : PixelNation.Cloth(b, Hex(n.AwayColour), Hex(n.AwayTrim), fw, fh), x, y); }
        int left = l + w / 4, right = l + w - w / 4; if ((int)Math.Floor(clock / 7) % 3 == 1) { Flag(true, left - 20, t + 3, 39, 26); Flag(false, right - 19, t + 3, 39, 26); Mid(a, left, t + 31, PixelHead.White); Mid(b, right, t + 31, PixelHead.White); return; }
        int size = Math.Max(home, away) > 99 ? 1 : 2; Flag(true, l + 5, t + 3, 24, 16); Flag(false, l + w - 29, t + 3, 24, 16); Mid(time, l + w / 2, t + 9, Hex("#5BE08A"));
        Mid(home.ToString(System.Globalization.CultureInfo.InvariantCulture), l + 17, t + (size == 2 ? 22 : 25), Hex("#FFC23C"), true, size); Mid(away.ToString(System.Globalization.CultureInfo.InvariantCulture), l + w - 17, t + (size == 2 ? 22 : 25), Hex("#FFC23C"), true, size); Mid(a, l + w / 2, t + 23, PixelHead.White); Mid(b, l + w / 2, t + 30, PixelHead.White);
    }

    /// <summary>A small flag along the rail: its size, from one to the next, the seconds a set stays up, and the room for them left and right of the board (the visitors' own cloth hangs between).</summary>
    public const int RailW = 12, RailH = 8, RailStep = 15; public const double RailHold = 9; private const int RailLeft = 4, RailLeftEnd = 146, RailRight = 820;
    public static int RailRoom => Slots.Length;
    private static readonly int[] Slots = Enumerable.Range(0, (RailLeftEnd - RailLeft) / RailStep).Select(i => RailLeft + i * RailStep).Concat(Enumerable.Range(0, (PixelArena.W - RailRight) / RailStep).Select(i => RailRight + i * RailStep)).ToArray();
    /// <summary>The nations whose flags hang along the rail at a moment: all of them when there is room, else a set at a time.</summary>
    public static IReadOnlyList<string> OnRail(ArenaNight? n, double clock)
    {
        if (n is not { Nation: true, Nations.Count: > 0 }) return Array.Empty<string>(); int sets = (n.Nations.Count + Slots.Length - 1) / Slots.Length, turn = (int)Math.Floor(Math.Max(0, clock) / RailHold) % sets; return n.Nations.Skip(turn * Slots.Length).Take(Slots.Length).ToList();
    }
    public static void Rail(PixelCanvas c, ArenaNight? n, double clock)
    {
        var up = OnRail(n, clock); const int y = PixelArena.FarFirst + 5; for (int i = 0; i < up.Count; i++) { var (p, q) = Core.International.NationColours.Of(up[i]); c.Rect(Slots[i] - 1, y - 1, RailW + 2, RailH + 2, PixelHead.Ink); c.Blit(PixelNation.Cloth(up[i], Hex(p), Hex(q), RailW, RailH), Slots[i], y); }
    }

    /// <summary>A nation's mark for the middle of its own floor: its letters on a disc in its colours. (Its flag is never laid down, and a club's emblem says nothing about a country.)</summary>
    public static PixelCanvas Badge(string code, uint paint, uint trim)
    {
        const int w = 104, h = 78; var c = new PixelCanvas(w, h); if (PixelKit.Contrast(trim, paint) < 1.5) trim = PixelKit.InkOn(paint); foreach (var (r, ink) in new[] { (0, PixelHead.Ink), (1, trim), (5, paint), (8, trim), (10, paint) }) c.Oval(w / 2.0 - 0.5, h / 2.0 - 0.5, w / 2.0 - r, h / 2.0 - r, ink);
        string s = PixelFont.Plain(code); int k = PixelFont.Width(s, true, 4) <= w - 26 ? 4 : 3, x = (w - PixelFont.Width(s, true, k)) / 2, y = (h - PixelFont.Height(true, k)) / 2; uint letters = PixelKit.InkOn(paint); PixelFont.Draw(c, s, x + 1, y + 2, letters == PixelHead.Ink ? PixelHead.White : PixelHead.Ink, true, k); PixelFont.Draw(c, s, x, y, letters, true, k); return c;
    }

    /// <summary>A medal on its ribbon, for the wings of a final's floor (<paramref name="y"/>: its foot).</summary>
    public static void Medal(PixelCanvas c, int x, int y, uint metal, uint ribbon) { c.Line(x - 5, y - 19, x - 1, y - 9, ribbon, 2); c.Line(x + 4, y - 19, x, y - 9, ribbon, 2); c.Oval(x + 0.5, y - 5, 5.6, 5.6, PixelHead.Ink); c.Oval(x + 0.5, y - 5, 4.6, 4.6, metal); c.Oval(x, y - 5.6, 2.2, 2.2, Lit(metal, 0.45)); }
    public static void Medals(PixelCanvas c, int x, int y, uint ribbon) { Medal(c, x - 13, y, Silver, ribbon); Medal(c, x + 13, y, Bronze, ribbon); Medal(c, x, y, Gold, ribbon); }
}
