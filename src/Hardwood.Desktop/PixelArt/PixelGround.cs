using System.Collections.Concurrent;
using Hardwood.Core.Graphics;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V22: a picture in the wood, a value for each of the floor's pixels: 0 bare, 1 a faint stain (what is far off), 2 a stain, 3 a darker line.</summary>
public sealed class WoodMap
{
    public const int W = PixelArena.CourtW, H = PixelArena.CourtH; private readonly byte[] _at = new byte[W * H];
    private static readonly uint Stain = Hex("#5C300E"); private static readonly double[] Deep = { 0, 0.085, 0.19, 0.3 };
    public int Of(int x, int y) => (uint)x < W && (uint)y < H ? _at[y * W + x] : 0;
    internal void Set(int x, int y, int v) { if ((uint)x < W && (uint)y < H) _at[y * W + x] = (byte)v; }
    internal void Rect(int x, int y, int w, int h, int v) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Set(i, j, v); }
    public uint On(uint wood, double fx, double fy) => Of(R(fx * PixelArena.FootX), R(fy * PixelArena.FootY)) is > 0 and var v ? Mix(wood, Stain, Deep[v]) : wood;
}

/// <summary>Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, 89): the paint of a cup's floor, one picture in two bold colours with a bright line between them.</summary>
/// <param name="Shape">Which of the <see cref="Shapes"/> pictures it is.</param>
public sealed record CupPaint(int Shape, uint Base, uint Band, uint Line)
{
    public const int Shapes = 8;
    /// <summary>What is painted at a point in feet: 0 the ground, 1 the band, 2 the line.</summary>
    public static int Part(int shape, double x, double y)
    {
        double ex = Math.Min(x, 94 - x), dy = Math.Abs(y - 25), dx = x - 47; static double Mod(double a, double m) => a - m * Math.Floor(a / m); static int Edge(double inside) => inside > 1 ? 1 : inside > 0 ? 2 : 0;
        switch (shape)
        {
            case 0: { double t = Mod(x, 32), mid = 25 + (t < 16 ? t - 8 : 24 - t) * 1.9; return Edge(8 - Math.Abs(y - mid)); }                                      // a bolt from end to end
            case 1: { double a = Math.Atan2(58 - y, dx) / Math.PI * 15, k = Mod(a, 2), r = Math.Sqrt(dx * dx + (58 - y) * (58 - y)) * Math.PI / 15; return Edge(Math.Min(k, 1 - k) * r); }   // a fan from the near side
            case 2: return Edge(((44 - ex) * 0.55 - dy) * 0.9);                                                                                                      // two great wedges
            case 3: { double m = Mod(y + 5 * Math.Sin(x / 9), 17); return Edge(4.5 - Math.Abs(m - 8.5)); }                                                          // waves
            case 4: { int i = (int)Math.Floor(x / 15.67), j = (int)Math.Floor(y / 10); double u = Mod(x, 15.67), v = Mod(y, 10); return (i * 2 + j) % 5 is 0 or 3 ? Math.Min(Math.Min(u, 15.67 - u), Math.Min(v, 10 - v)) < 0.8 ? 2 : 1 : 0; }   // blocks that climb
            case 5: { double r = Math.Sqrt((ex - 5.25) * (ex - 5.25) + dy * dy), m = Mod(r - 26, 11); return r < 26 ? 0 : Edge(3.4 - Math.Abs(m - 5)); }              // rings from both baskets
            case 6: { double a = Math.Abs(dy - Math.Abs(dx) * 25 / 47); return Edge(6.4 - a); }                                                                     // a cross from corner to corner
            default: { double u = Math.Clamp((x - 8) / 78, 0, 1), mid = 43 - 36 * (u * u * (3 - 2 * u)); return Edge(9 - Math.Abs(y - mid)); }                       // one broad sweep
        }
    }
    public uint At(double x, double y) => Part(Shape, x, y) switch { 1 => Band, 2 => Line, _ => Base };

    /// <summary>Deep, strong colours: white lines, both sides' shirts and the words all read on them.</summary>
    internal static readonly uint[] Bold = { Hex("#4A1D8C"), Hex("#0F4C9C"), Hex("#8E1650"), Hex("#0A5F63"), Hex("#A33A16"), Hex("#1A2468"), Hex("#7A1426"), Hex("#17603A"), Hex("#5E2A7A"), Hex("#0C3B5C") };
    /// <summary>The most light a painted colour may have.</summary>
    public const double Brightest = 0.33;
    public static double Apart(uint a, uint b) { double D(int s) => (a >> s & 255) - (double)(b >> s & 255); return Math.Sqrt(D(16) * D(16) + D(8) * D(8) + D(0) * D(0)); }

    /// <summary>A cup's floor: the home club's own colours, made deep, in its own building; else the cup's. Either way neither shirt is lost on it.</summary>
    public static CupPaint For(CupLook cup, uint club, uint second, uint homeKit, uint awayKit)
    {
        bool Shows(uint c, double far) => Apart(c, homeKit) > far && Apart(c, awayKit) > far; int turn = cup.Seed / Shapes % Bold.Length; var bold = Enumerable.Range(0, Bold.Length).Select(i => Bold[(turn + i * 3) % Bold.Length]).ToList();
        IEnumerable<uint> Own(uint c) => new[] { 0.8, 0.62, 0.45 }.Select(k => Mul(c, k)).Where(x => Luma(x) <= Brightest);
        var first = (cup.Own ? Own(club) : Enumerable.Empty<uint>()).Concat(bold).ToList(); uint ground = first.Where(c => Shows(c, 66)).Append(first.OrderByDescending(c => Math.Min(Apart(c, homeKit), Apart(c, awayKit))).First()).First();
        var next = (cup.Own && Luma(second) < 0.5 ? Own(second).Prepend(second).Where(c => Luma(c) <= Brightest) : Enumerable.Empty<uint>()).Concat(bold).Where(c => Apart(c, ground) > 74).ToList(); uint band = next.Where(c => Shows(c, 58)).Append(next.OrderByDescending(c => Math.Min(Apart(c, homeKit), Apart(c, awayKit))).First()).First();
        uint line = new[] { cup.Own ? second : Hex("#F2C230"), Hex("#F2C230"), PixelHead.White }.First(c => c == PixelHead.White || Luma(c) > 0.45 && PixelKit.Contrast(c, ground) >= 3 && PixelKit.Contrast(c, band) >= 3);
        int shape = cup.Seed % Shapes; return new(shape == 1 && !cup.Own ? 7 : shape, ground, band, line);   // (no rays on a cup's own floor: it may be played in East Asia)
    }
}

/// <summary>
/// Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, 88 and 89): what a club has in its wood (a skyline made up for the town, the outline of its state, a second tone inside the arcs) and the painted floor of a cup night.
/// It follows <see cref="ArenaNight.Wood"/> and <see cref="ArenaNight.CupNight"/>. No building is a real one and no design is a real cup's.
/// </summary>
public static class PixelGround
{
    public static PixelHouse Dress(PixelHouse h)
    {
        if (h.Night is not { Nation: false } n) return h; var floor = h.Floor ?? new PixelFloor(FloorPattern.Plain, false, "", "", false, h.Paint, null, "", 0, 0, null);
        if (n.CupNight is { } cup)
        {
            var p = CupPaint.For(cup, Hex(n.HomeColour), Hex(n.HomeTrim), h.HomeKit, h.AwayKit); uint apron = Mul(p.Band, 0.72);
            return h with { Paint = apron, Trim = p.Line, Lettering = PixelKit.InkOn(apron), CentreInk = p.Line, Lane = Mul(p.Base, 0.6), Wood = p.Base, Inner = null, Floor = floor with { Pattern = FloorPattern.Plain, Dark = true, Cup = p, NameInk = PixelHead.White } };
        }
        if (n.Wood is not { } art) return h;
        // Two tones: a darker wood inside the arcs, or outside them.
        if (art.Kind == WoodArt.TwoTone) { uint dark = Mix(h.Wood, Hex("#5C300E"), 0.3); return art.Seed % 2 == 0 ? h with { Inner = dark, Floor = floor with { Pattern = FloorPattern.Plain } } : h with { Wood = dark, Inner = Lit(h.Wood, 0.12), Floor = floor with { Pattern = FloorPattern.Plain, NameInk = floor.NameInk } }; }
        return Map(art) is { } map ? h with { Floor = floor with { Pattern = FloorPattern.Plain, Picture = map } } : h;
    }

    private static readonly ConcurrentDictionary<FloorArt, WoodMap> Maps = new();
    /// <summary>The picture itself, painted once for each club.</summary>
    public static WoodMap? Map(FloorArt a) => a.Kind is not (WoodArt.Skyline or WoodArt.State) ? null : Maps.GetOrAdd(a, x => x.Kind == WoodArt.State ? State(x.State) : Skyline(x));

    // ---------------------------------------------------------------- the state
    /// <summary>How much of the floor an outline may take (feet).</summary>
    public const double StateWide = 72, StateDeep = 43;
    private static WoodMap State(string code)
    {
        var m = new WoodMap(); var pieces = StateShapes.Of(code); if (pieces.Count == 0) return m; double wide = pieces.SelectMany(p => p).Max(q => q.X), deep = pieces.SelectMany(p => p).Max(q => q.Y), k = Math.Min(StateWide / wide, StateDeep / deep);
        // (A point of the outline in the floor's pixels: six to a foot along it, four across.)
        double X(double u) => (47 + (u - wide / 2) * k) * PixelArena.FootX; double Y(double v) => (25 + (v - deep / 2) * k) * PixelArena.FootY;
        var inside = new bool[WoodMap.W * WoodMap.H];
        foreach (var p in pieces)
            for (int y = 0; y < WoodMap.H; y++)
            {
                var cross = new List<double>(); for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) { double y0 = Y(p[j].Y), y1 = Y(p[i].Y), at = y + 0.5; if (y0 > at != y1 > at) cross.Add(X(p[j].X) + (at - y0) / (y1 - y0) * (X(p[i].X) - X(p[j].X))); }
                cross.Sort(); for (int i = 0; i + 1 < cross.Count; i += 2) for (int x = Math.Max(0, R(cross[i])); x < Math.Min(WoodMap.W, R(cross[i + 1])); x++) inside[y * WoodMap.W + x] = true;
            }
        bool In(int x, int y) => (uint)x < WoodMap.W && (uint)y < WoodMap.H && inside[y * WoodMap.W + x];
        for (int y = 0; y < WoodMap.H; y++) for (int x = 0; x < WoodMap.W; x++) if (In(x, y)) m.Set(x, y, In(x - 3, y) && In(x + 3, y) && In(x, y - 2) && In(x, y + 2) ? 2 : 3);
        return m;
    }

    // ---------------------------------------------------------------- the skyline
    /// <summary>Where the town stands (the floor's pixels, down it): the near side of the wood.</summary>
    private const int Ground = 178;
    private static WoodMap Skyline(FloorArt a)
    {
        var m = new WoodMap(); int turn = 0; int Roll(int of) { unchecked { uint x = (uint)(a.Seed * 7919 + ++turn * 104729) * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return (int)(x % (uint)of); } }
        // What is behind it, faint: hills, a low sun, mesas.
        double p1 = Roll(628) / 100.0, p2 = Roll(628) / 100.0; int sun = 130 + Roll(300);
        for (int x = 0; x < WoodMap.W; x++)
        {
            int top = a.Place switch
            {
                "high" or "wood" => 62 + (int)(26 * Math.Abs(Math.Sin(x / 46.0 + p1)) + 16 * Math.Abs(Math.Sin(x / 19.0 + p2))),
                "dry" => Math.Sin(x / 40.0 + p1) + 0.6 * Math.Sin(x / 17.0 + p2) > 0.55 ? 96 : 128 + (int)(4 * Math.Sin(x / 30.0)),
                _ => WoodMap.H,
            };
            for (int y = top; y < Ground; y++) m.Set(x, y, 1);
        }
        if (a.Place is "sea" or "warm" or "south" or "latin" or "down under" or "dry") for (int y = -44; y <= 44; y++) for (int x = -66; x <= 66; x++) if (x * x / (66.0 * 66) + y * y / (44.0 * 44) <= 1 && (y < 0 || y % 9 < 6)) m.Set(sun + x, 84 + y, 1);
        // The town: taller towards two middles, for the club's own mark is over the third.
        double c1 = 150 + Roll(50), c2 = 370 + Roll(50);
        for (int at = 14 + Roll(8); at < WoodMap.W - 26;)
        {
            int w = 15 + Roll(17), mid = at + w / 2; double near = Math.Max(Math.Exp(-Math.Pow((mid - c1) / 80, 2)), Math.Exp(-Math.Pow((mid - c2) / 80, 2))); int tall = 26 + (int)(near * 92) + Roll(24), top = Ground - tall, roof = Roll(7);
            m.Rect(at, top, w, tall, 2);
            switch (roof)
            {
                case 0 when tall > 70: m.Rect(mid - 1, top - 16, 2, 16, 2); m.Rect(mid - 3, top - 5, 6, 5, 2); break;                     // a mast
                case 1: m.Rect(at + 3, top - 5, w - 6, 5, 2); m.Rect(at + 6, top - 9, Math.Max(2, w - 12), 4, 2); break;                 // steps
                case 2: for (int i = 0; i < w; i++) m.Rect(at + i, top - i / 2, 1, i / 2, 2); break;                                    // a slant
                case 3: for (int i = 0; i < w; i++) { double u = (i - (w - 1) / 2.0) / (w / 2.0); int up = (int)(Math.Sqrt(Math.Max(0, 1 - u * u)) * w / 3); m.Rect(at + i, top - up, 1, up, 2); } break;   // a dome
                case 4 when tall > 50: for (int i = 0; i < w; i++) { int up = Math.Max(0, w / 2 - Math.Abs(i - w / 2)); m.Rect(at + i, top - up, 1, up, 2); } m.Rect(mid, top - w / 2 - 6, 1, 6, 2); break;   // a spire
                case 5: m.Rect(at + 2, top - 6, 2, 6, 2); m.Rect(at + w - 4, top - 6, 2, 6, 2); break;                                 // two chimneys
            }
            // Its windows: bare wood, in rows or in strips.
            if (Roll(3) == 0) for (int x = at + 3; x < at + w - 3; x += 4) m.Rect(x, top + 5, 1, tall - 10, 0);
            else for (int y = top + 5; y < Ground - 5; y += 7) for (int x = at + 3; x < at + w - 4; x += 5) if (Roll(5) > 0) m.Rect(x, y, 2, 3, 0);
            at += w + (Roll(3) == 0 ? 2 + Roll(5) : 1);
        }
        if (a.Place is "wood" or "high" or "cold") for (int i = 0; i < 9; i++) { int x = 6 + Roll(WoodMap.W - 12), h = 14 + Roll(10); for (int j = 0; j < h; j++) { int half = (j % 6 + 1 + j / 3) / 2 + 1; m.Rect(x - half, Ground - h + j, half * 2, 1, 3); } }
        // Under it the line it stands on, and water where there is some.
        m.Rect(0, Ground, WoodMap.W, 2, 3); bool wet = a.Place is "sea" or "warm" or "latin" or "down under" or "west" or "east" || a.Place.Length == 0;
        if (wet) for (int y = Ground + 5; y < WoodMap.H - 3; y += 5) for (int x = 0; x < WoodMap.W; x++) if ((x + y * 7) % 34 < 20 + 6 * Math.Sin(x / 40.0 + y)) m.Rect(x, y, 1, 2, 1);
        return m;
    }
}
