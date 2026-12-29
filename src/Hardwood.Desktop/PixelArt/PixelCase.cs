using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, 81): the club's trophies behind glass at the foot of the last stairs, beside the tunnel. One cup for each kind it has won, with how many or the year of the last, so the case is the same size
/// after one title or thirty (Danny's word on the banners, Dec 28). A gold star is on a kind you have won with this club. No cup is a real one.
/// </summary>
public static class PixelCase
{
    public const int X = PixelArena.FarAisles3 - 4, W = 40, H = 48, Foot = PixelArena.FarFirst + 3;
    private static readonly uint Wood = Hex("#6B4426"), WoodL = Hex("#9A6A3C"), WoodD = Hex("#42291A"), Gold = Hex("#F2C230"), GoldL = Hex("#FFE58A"), GoldD = Hex("#B07A16"), Silver = Hex("#D5DBE6"), SilverD = Hex("#8E96AC"), Bronze = Hex("#D08A48"), BronzeD = Hex("#8A5326");

    public static void Paint(PixelCanvas to, ArenaNight? n, PixelHall hall) { if (n?.Case is { } won) to.Blit(Make(won, Hex(n.HomeColour), Hex(n.HomeTrim)), X, Foot - H); }

    public static PixelCanvas Make(IReadOnlyList<CaseCup> won, uint club, uint trim)
    {
        var c = new PixelCanvas(W, H); uint back = Mix(Mul(club, 0.5), Hex("#1A1624"), 0.35), ink = PixelHead.Ink;
        c.Rect(0, 0, W, H, ink); c.Rect(1, 1, W - 2, H - 2, Wood); c.Rect(1, 1, W - 2, 1, WoodL); c.Rect(W - 2, 1, 1, H - 2, WoodD); c.Rect(1, H - 5, W - 2, 4, WoodD);
        // Two shelves, each lit from above.
        foreach (var (top, deep) in new[] { (3, 17), (27, 10) }) for (int y = 0; y < deep; y++) for (int x = 3; x < W - 3; x++) c.Set(x, top + y, Mix(back, Hex("#FFD98A"), Math.Max(0, 0.34 - y * 0.026 - Math.Abs(x - W / 2) * 0.008)));
        void Plate(string s, int mid, int y) { int w = PixelFont.Width(s); c.Rect(mid - w / 2 - 1, y, w + 2, 7, ink); PixelFont.Draw(c, s, mid - w / 2, y + 1, GoldL); }
        string N(int k) => k.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (won.Count == 0)
        {
            // Nothing won yet that the game knows of: the ball of the first game, and room beside it.
            c.Rect(W / 2 - 4, 17, 9, 3, WoodL); c.Oval(W / 2, 12, 5.4, 5.4, ink); c.Oval(W / 2, 12, 4.4, 4.4, Hex("#E8752A")); c.Rect(W / 2, 8, 1, 9, Hex("#A84A18")); c.Rect(W / 2 - 4, 12, 9, 1, Hex("#A84A18")); c.Rect(9, 29, 22, 8, ink); c.Rect(10, 30, 20, 6, club); c.Rect(10, 33, 20, 1, trim);
        }
        else
        {
            var first = won[0]; Cup(c, W / 2, 20, true, first.Kind); Plate(Says(first), W / 2, 20); if (first.Yours) Star(c, W / 2 + 11, 7);
            for (int i = 1; i < won.Count; i++) { int mid = won.Count == 2 ? W / 2 : i == 1 ? 11 : W - 11; Cup(c, mid, 37, false, won[i].Kind); Plate(N(won[i].Last ?? won[i].Count), mid, 37); if (won[i].Yours) Star(c, mid + 6, 30); }
        }
        // The glass: a streak across each pane, and the frame.
        for (int k = 0; k < 2; k++) foreach (var (top, deep) in new[] { (3, 17), (27, 10) }) for (int j = 0; j < deep; j++) { int x = 31 + k * 3 - j; if (x > 3 && x < W - 4) c.Set(x, top + j, Mix(c.Get(x, top + j), PixelHead.White, 0.2)); }
        return c;
    }

    /// <summary>The words under the first cup: its name with how many, or the year of the last; as much of that as the shelf has room for.</summary>
    public static string Says(CaseCup c)
    {
        string name = PixelFont.Plain(c.Label).Trim(), n = (c.Last ?? c.Count).ToString(System.Globalization.CultureInfo.InvariantCulture), many = c.Last != null ? n : $"X{n}"; bool Fits(string s) => s.Length > 0 && PixelFont.Width(s) <= W - 5;
        return new[] { c.Last == null && c.Count == 1 ? name : name.Length > 0 ? $"{name} {many}" : "", c.Last == null && name.Length > 0 ? $"{name} {n}" : "", c.Last == null && c.Count == 1 ? "TITLE" : many }.First(Fits);
    }

    private static void Star(PixelCanvas c, int x, int y) { c.Rect(x - 2, y - 2, 5, 5, PixelHead.Ink); c.Rect(x - 1, y, 3, 1, GoldL); c.Rect(x, y - 1, 1, 3, GoldL); c.Set(x, y, PixelHead.White); }

    /// <summary>A cup standing on <paramref name="foot"/>: the kinds differ in shape as well as metal.</summary>
    private static void Cup(PixelCanvas to, int mid, int foot, bool big, CaseKind kind)
    {
        var (a, b) = kind switch { CaseKind.Cup or CaseKind.Conference => (Silver, SilverD), CaseKind.FinalFour => (Bronze, BronzeD), _ => (Gold, GoldD) }; int w = big ? 5 : 3, h = big ? 15 : 9; var c = new PixelCanvas(2 * w + 9, h + 2); int m = c.W / 2, bowl = big ? 7 : 4;
        switch (kind)
        {
            // A wide bowl on a tall stem, no handles.
            case CaseKind.Continental: for (int y = 0; y < bowl - 1; y++) { int half = w - (y < 2 ? 0 : y - 1); c.Rect(m - Math.Max(1, half), 2 + y, 2 * Math.Max(1, half) + 1, 1, a); c.Set(m + Math.Max(1, half), 2 + y, b); } c.Rect(m, 1 + bowl, 1, h - bowl - 3, a); c.Rect(m - 1, h - 4, 3, 1, b); break;
            // A plate on its stand.
            case CaseKind.FinalFour or CaseKind.Conference: c.Rect(m - w, 1, 2 * w + 1, h - 3, a); c.Rect(m - w, h - 3, 2 * w + 1, 1, b); c.Rect(m - w + 1, 2, 2 * w - 1, h - 6, b); c.Oval(m, h / 2.0 - 0.5, big ? 2.6 : 1.4, big ? 2.6 : 1.4, a); break;
            // Two handles and a bowl.
            default: for (int y = 0; y < bowl; y++) { int half = Math.Max(1, w - y / 2); c.Rect(m - half, 1 + y, 2 * half + 1, 1, a); c.Set(m + half, 1 + y, b); } foreach (int s in new[] { -1, 1 }) { c.Rect(m + s * (w + 1) - (s < 0 ? 1 : 0), 2, 2, 1, s < 0 ? a : b); c.Rect(m + s * (w + 2), 2, 1, bowl / 2, s < 0 ? a : b); c.Rect(m + s * (w + 1) - (s < 0 ? 1 : 0), 1 + bowl / 2, 2, 1, s < 0 ? a : b); } c.Rect(m - 1, 1 + bowl, 3, h - bowl - 3, b); break;
        }
        c.Rect(m - w + 1, h - 2, 2 * w - 1, 2, b); c.Rect(m - w + 1, h - 2, 2 * w - 1, 1, a); if (kind is not (CaseKind.FinalFour or CaseKind.Conference)) c.Set(m - (big ? 2 : 1), 3, GoldL); c.Outline(PixelHead.Ink); to.Blit(c, mid - m, foot - h);
    }
}
