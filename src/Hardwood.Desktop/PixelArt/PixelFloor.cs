using Hardwood.Core.Graphics;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V9 (PV7): the floor's own details, the ones the disc view already painted: the pattern in a pro club's wood, the arena's and the court's names, a competition's logo from the player's own pack on the
/// wings, and the channel's tag in the far corner.</summary>
/// <param name="Arena">The building's name on the wood, or "".</param>
/// <param name="Court">A campus floor's own name under the mark, or "".</param>
/// <param name="Campus">The names go over and under the mark at half court; a pro floor has the arena's on a wing.</param>
/// <param name="Wings">The competition's logo, small; null when the player has no file for it.</param>
public sealed record PixelFloor(FloorPattern Pattern, bool Dark, string Arena, string Court, bool Campus, uint NameInk, PixelCanvas? Wings, string Net, uint NetBack, uint NetInk, PixelCanvas? NetLogo)
{
    /// <summary>The wood's stain, tone on tone (a point in feet: true where the pattern is).</summary>
    public static bool Stained(FloorPattern p, double x, double y)
    {
        double dx = x - 47, dy = y - 25; static double Mod(double a, double m) => a - m * Math.Floor(a / m);
        switch (p)
        {
            case FloorPattern.Rings: { double d = Math.Sqrt(dx * dx + dy * dy); int r = (int)Math.Round(d / 6) * 6; return r is >= 12 and < 60 && Math.Abs(d - r) < (r % 12 == 0 ? 1.5 : 0.8); }
            case FloorPattern.Sash: { double left = 20 + (50 - y) / 50 * 32; return x >= left && x < left + 22; }
            case FloorPattern.Strata: { double top = x < 30 ? 3 : x < 38 ? 3 + (x - 30) / 2 : x < 56 ? 7 : x < 64 ? 7 - (x - 56) * 0.75 : 1; return y >= top && Mod(y - top, 10) < 4; }
            case FloorPattern.Chevrons: return Mod(x - 8 * (1 - Math.Abs(dy) / 25), 16) < 7 && x >= 8 * (1 - Math.Abs(dy) / 25);
            case FloorPattern.Diamonds: return Math.Abs(dx) / 47 + Math.Abs(dy) / 33 <= 1 && Math.Abs(dx) / 27 + Math.Abs(dy) / 19 > 1;
            case FloorPattern.Checks: return ((int)(x / 5) + (int)(y / 5)) % 2 == 0;
            case FloorPattern.Sunburst: return Mod(Math.Atan2(dy, dx), Math.PI / 6) < Math.PI / 12;
            default: return false;
        }
    }
    /// <summary>Visual run V21: what is stained into a host country's floor, and the three ribbons of the Olympic Games.</summary>
    public Core.Presentation.HostScene Scene { get; init; } public bool Ribbons { get; init; }
    /// <summary>Visual run V22: the picture in a club's own wood (<see cref="PixelGround"/>), and the paint of a cup's floor.</summary>
    public WoodMap? Picture { get; init; } public CupPaint? Cup { get; init; }
    private static readonly uint Stain = Hex("#5C300E");
    public uint Wood(uint wood, double x, double y)
    {
        if (Cup != null) return Cup.At(x, y); if (Picture != null) return Picture.On(wood, x, y);
        if (Scene != Core.Presentation.HostScene.None && PixelHost.Stained(Scene, x, y)) wood = Mix(wood, Stain, 0.2);
        if (Ribbons && PixelHost.Ribbon(x, y) is >= 0 and var r) return Mix(wood, r == 0 ? PixelHost.Gold : r == 1 ? PixelHead.White : PixelHost.Bronze, r == 1 ? 0.5 : 0.42);
        return Stains(wood, x, y);
    }
    private uint Stains(uint wood, double x, double y) => Pattern != FloorPattern.Plain && Stained(Pattern, x, y) ? Mix(wood, Stain, Dark ? 0.2 : 0.13) : wood;

    /// <summary>The middles of the two wings beside half court (feet), clear of the arcs; the first is on the far side.</summary>
    public const double WingLeft = 34.5, WingRight = 59.5, FarLine = 8.5, NearLine = 41;

    /// <summary>The names and the logos: over the lines and the mark at half court. <paramref name="word"/>: the night's own words are on the near wings, so nothing else goes there.</summary>
    public void Paint(PixelCanvas c, PixelHouse h, bool word)
    {
        const int mid = PixelArena.X0 + PixelArena.CourtW / 2 + 1, half = PixelArena.Y0 + PixelArena.CourtH / 2;
        if (Campus)
        {
            // Over and under the mark, whatever its size.
            int off = Math.Max(46, (h.Mark?.H ?? 0) / 2 + 7);
            Name(c, Arena, mid, half - off - 7, 204, h); Name(c, Court, mid, half + off, 204, h);
        }
        else
        {
            Name(c, Arena, R(PixelArena.Sx(WingLeft)), R(PixelArena.Sy(FarLine)) - 3, 124, h);
            if (!word) Name(c, Arena, R(PixelArena.Sx(WingRight)), R(PixelArena.Sy(NearLine)), 124, h);
        }
        if (Wings is { } logo)
        {
            // (A campus floor's names run along the middle, so its logos stand further out, short of the arcs.)
            double right = Campus ? 68 : WingRight, left = 94 - (Campus ? 68 : WingRight);
            c.Blit(logo, R(PixelArena.Sx(right)) - logo.W / 2, R(PixelArena.Sy(FarLine)) - logo.H / 2);
            if (!word) c.Blit(logo, R(PixelArena.Sx(left)) - logo.W / 2, R(PixelArena.Sy(NearLine)) + 3 - logo.H / 2);
        }
        if (Net.Length == 0) return;
        // Just outside the shot clock over the far right basket, on the wood.
        string s = PixelFont.Plain(Net); int w = NetLogo?.W + 4 ?? PixelFont.Width(s) + 6, x = R(PixelArena.Sx(86.5)) - w, y = PixelArena.Y0 + 2;
        c.Rect(x, y, w, 9, NetBack); c.Frame(x, y, w, 9, Mix(NetBack, NetInk, 0.35));
        if (NetLogo != null) c.Blit(NetLogo, x + 2, y + (9 - NetLogo.H) / 2); else PixelFont.Draw(c, s, x + 3, y + 2, NetInk);
    }

    /// <summary>A name on the wood, in the large letters when they fit, on two lines when even the small ones don't.</summary>
    private void Name(PixelCanvas c, string name, int x, int y, int room, PixelHouse h)
    {
        string s = PixelFont.Plain(name); if (s.Length == 0) return; uint wood = h.Wood, ink = new[] { NameInk, h.Paint, PixelHead.Ink, PixelHead.White }.First(k => k == PixelHead.White || PixelKit.Contrast(k, wood) >= 2.6);
        bool big = PixelFont.Width(s, true) <= room;
        if (!big && PixelFont.Width(s) > room && s.LastIndexOf(' ', Math.Min(s.Length - 1, s.Length / 2 + 4)) is > 0 and var cut) { foreach (var (part, row) in new[] { (s[..cut], 0), (s[(cut + 1)..], 6) }) PixelFont.Draw(c, part, x - PixelFont.Width(part) / 2, y - 2 + row, ink); return; }
        PixelFont.Draw(c, s, x - PixelFont.Width(s, big) / 2, y + (big ? 0 : 1), ink, big);
    }
}
