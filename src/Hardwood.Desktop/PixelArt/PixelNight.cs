using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V5 (PV3): what a special night (<see cref="NightTheme"/>) changes in the building: what the crowd wears and waves, the words and the cup on the floor, the lights along the rail, the trophy by the scorers.</summary>
public static class PixelNight
{
    private static readonly uint White = Hex("#ECE9E2"), Black = Hex("#1D1B26"), Gold = Hex("#F2C230"), GoldL = Hex("#FFE58A"), GoldD = Hex("#B07A16"), Wire = Hex("#1F3B2A");
    /// <summary>The trophy (23 across, 24 high).</summary>
    internal static readonly PixelCanvas Prize = MakeCup(Gold, GoldD, PixelHead.Ink);
    private static readonly uint[] Bulbs = { Hex("#FF5A48"), Hex("#FFD35C"), Hex("#5BE08A"), Hex("#6FC3FF") };

    /// <summary>The shirt the home crowd is asked to wear and the share who do; null on an ordinary night.</summary>
    public static (uint Shirt, double Share)? Shirts(NightTheme? t, uint club) => t?.Kind switch
    {
        NightKind.WhiteOut => (White, 0.93), NightKind.BlackOut => (Black, 0.93), NightKind.Final or NightKind.Playoffs => (club, 0.86), NightKind.Cup or NightKind.Opener or NightKind.Rivalry => (club, 0.7), _ => null,
    };
    /// <summary>The share of the home crowd with a towel to wave.</summary>
    public static double Towels(NightTheme? t) => t?.Kind switch { NightKind.WhiteOut => 0.36, NightKind.Final or NightKind.Playoffs => 0.34, NightKind.BlackOut => 0.2, _ => 0 };
    /// <summary>A black-out turns the house lights down.</summary>
    public static double House(NightTheme? t) => t?.Kind == NightKind.BlackOut ? 0.72 : 1;

    /// <summary>Where the floor's words stand: the feet along the court of their middle, and their line across it.</summary>
    public static readonly double[] WordAt = { 30, 64 }; public const double WordLine = 41;

    /// <summary>Whether the near wings are taken by the night's own word or cup.</summary>
    public static bool HasFloor(NightTheme? t) => t != null && (t.Floor.Length > 0 || t.Kind is NightKind.Final or NightKind.Playoffs);
    /// <summary>The night's word on both wings, over it a cup when it is the playoffs or a final.</summary>
    public static void Floor(PixelCanvas c, PixelHouse h)
    {
        if (h.Night?.Theme is not { } t) return;
        string s = PixelFont.Plain(t.Floor); bool cup = t.Kind is NightKind.Final or NightKind.Playoffs; if (s.Length == 0 && !cup) return;
        // The club's paint when it reads on the wood, else its second colour, else ink.
        uint wood = h.Inner ?? h.Wood, ink = new[] { h.Paint, h.Trim, PixelHead.Ink }.First(k => k == PixelHead.Ink || PixelKit.Contrast(k, wood) >= 2.4);
        bool paint = h.Floor?.Cup != null; if (paint) ink = PixelHead.White;   // (visual run V22: two colours under one word)
        foreach (double at in WordAt)
        {
            int x = R(PixelArena.Sx(at)), y = R(PixelArena.Sy(WordLine)); if (paint) for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) PixelFont.Draw(c, s, x - PixelFont.Width(s, true) / 2 + dx, y + dy, PixelHead.Ink, true);
            PixelFont.Draw(c, s, x - PixelFont.Width(s, true) / 2, y, ink, true);
            if (cup && h.Night.Games > 0) PixelHost.Medals(c, x, y - 4, h.Paint);
            else if (cup) Cup(c, x, y - 4, t.Kind == NightKind.Final ? Gold : ink, t.Kind == NightKind.Final ? GoldD : ink, 0);
        }
    }

    /// <summary>A two-handled cup, 19 across and 20 high, standing on <paramref name="y"/>: nobody's real trophy.</summary>
    private static void Cup(PixelCanvas c, int x, int y, uint gold, uint shade, uint edge) => c.Blit(MakeCup(gold, shade, edge), x - 11, y - 20);
    private static PixelCanvas MakeCup(uint gold, uint shade, uint edge)
    {
        var a = new PixelCanvas(23, 24); const int m = 11;
        for (int j = 0; j < 11; j++) { int w = j < 5 ? 6 : 6 - (j - 4); if (w < 1) w = 1; a.Rect(m - w, 1 + j, w * 2 + 1, 1, gold); a.Rect(m + w - 1, 1 + j, 2, 1, shade); }
        foreach (int s in new[] { -1, 1 }) { a.Rect(s < 0 ? m - 9 : m + 6, 2, 4, 2, gold); a.Rect(m + s * 9 - (s > 0 ? 1 : 0), 3, 2, 4, s < 0 ? gold : shade); a.Rect(s < 0 ? m - 8 : m + 5, 7, 4, 1, s < 0 ? gold : shade); }
        a.Rect(m - 1, 11, 3, 4, gold); a.Rect(m - 3, 15, 7, 2, gold); a.Rect(m - 5, 17, 11, 3, shade); a.Rect(m - 5, 17, 11, 1, gold);
        if (edge != 0) { a.Rect(m - 4, 2, 2, 5, GoldL); a.Outline(edge); }
        return a;
    }

    /// <summary>The coloured lights along the far rail in the holidays, going on and off in turn.</summary>
    public static void Lights(PixelCanvas c, NightTheme? t, double clock)
    {
        if (t is not { Hats: > 0 }) return;
        int y = PixelArena.FarFirst - 3, turn = (int)Math.Floor(clock * 1.5);
        for (int x = 4, i = 0; x < PixelArena.W; x += 11, i++)
        {
            int sag = i % 4 is 1 or 2 ? 2 : i % 4 == 3 ? 1 : 1; c.Line(x - 11, y + 1, x, y + sag, Wire); uint b = Bulbs[i % 4]; bool lit = (i + turn) % 4 != 0;
            c.Rect(x - 1, y + sag, 3, 3, lit ? b : Shade(b, 0.55)); if (lit) c.Set(x, y + sag, White);
        }
    }

    /// <summary>The trophy on show at the end of the scorers' table.</summary>
    public static void Trophy(PixelCanvas c, NightTheme? t) { if (t is { Trophy: true }) c.Blit(Prize, PixelSideline.TableLeft + PixelSideline.TableWide - 23, PixelSideline.BenchY - 34); }

    /// <summary>The red hat with its white band, on a head whose hair begins at <paramref name="top"/>.</summary>
    public static void Hat(PixelCanvas c, int x, int top, int half, bool side)
    {
        uint red = Hex("#D42A36"), dark = Hex("#96182A");
        for (int j = 0; j < 5; j++) { int w = half - j; if (w < 1) break; c.Rect(x - w + (j > 2 ? 1 : 0), top - 1 - j, w * 2, 1, j == 0 ? dark : red); }
        c.Rect(x - half - 1, top, half * 2 + 2, 2, PixelHead.White); c.Rect(x + half - 1, top - 5, 3, 3, PixelHead.White);
    }
}
