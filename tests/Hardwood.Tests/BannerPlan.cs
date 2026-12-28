using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop.PixelArt;
using static Hardwood.Desktop.PixelArt.PixelCanvas;
namespace Hardwood.Tests;
/// <summary>The plan for Danny (his pick 7): two ways to hang the banners. A drawing only.</summary>
public static class BannerPlan
{
    public static List<int> Titles(string abbr) => RealWorldData.Seasons.Where(x => x.ChampionFranchise == abbr).Select(x => x.Season + 1).OrderByDescending(x => x).ToList();
    static void Title(PixelCanvas c, int x, int y, int w, int h, uint cloth, uint trim, string head, string year)
    {
        uint ink = PixelKit.InkOn(cloth); c.Rect(x - 1, y - 1, w + 2, h + 2, PixelHead.Ink); c.Rect(x, y, w, h, cloth); c.Rect(x, y, w, 2, trim);
        for (int i = 0; i < w; i++) { int cut = Math.Abs(i - w / 2) * 5 / w; c.Rect(x + i, y + h - cut, 1, cut + 1, 0xFF0E0C18); }
        c.Rect(x, y, 1, h - 3, trim); c.Rect(x + w - 1, y, 1, h - 3, trim);
        PixelFont.Draw(c, head, x + (w - PixelFont.Width(head) + 1) / 2, y + 5, ink); 
        Cup(c, x + w / 2, y + 12, ink); if (year.Length > 0) PixelFont.Draw(c, year, x + (w - PixelFont.Width(year) + 1) / 2, y + (h > 32 ? 25 : 21), ink);
    }
    static void Cup(PixelCanvas c, int x, int y, uint k) { c.Rect(x - 3, y, 7, 3, k); c.Rect(x - 5, y, 11, 1, k); c.Rect(x - 5, y, 1, 3, k); c.Rect(x + 5, y, 1, 3, k); c.Rect(x - 2, y + 3, 5, 1, k); c.Rect(x, y + 4, 1, 2, k); c.Rect(x - 2, y + 6, 5, 1, k); }
    static void Number(PixelCanvas c, int x, int y, int n, uint cloth, uint trim)
    {
        const int w = 15, h = 19; uint ink = PixelKit.InkOn(cloth); string s = n.ToString(); c.Rect(x - 1, y - 1, w + 2, h + 2, PixelHead.Ink); c.Rect(x, y, w, h, cloth); c.Rect(x, y, w, 2, trim); c.Rect(x, y + h - 2, w, 2, trim);
        PixelFont.Draw(c, s, x + (w - PixelFont.Width(s, true) + 1) / 2, y + 6, ink, true);
    }
    /// <summary>A: over the stairs. B: one row along the top.</summary>
    public static void Draw(PixelCanvas c, string plan, uint paint, uint trim, List<int> years, int[] numbers)
    {
        uint pale = 0xFFF2EFE6;
        if (plan == "A")
        {
            var a = PixelArena.FarAisles; int k = 0; var spots = new[] { a[1], a[2] }.SelectMany(g => new[] { g - 12, g + 18 }).ToList();
            foreach (int x in spots) { for (int hx = 4; hx < 26; hx += 17) c.Rect(x + hx, 0, 1, 24, 0xFF54597F); if (k == 0 && years.Count > 4) Title(c, x, 24, 26, 36, paint, trim, "NBA", $"{years.Count}X"); else { int i = years.Count > 4 ? k - 1 : k; if (i < years.Count) Title(c, x, 24, 26, 36, pale, paint, "NBA", years[i].ToString()); } k++; }
            int n = 0; foreach (int g in new[] { a[3], a[0] }) for (int row = 0; row < 2; row++) for (int i = 0; i < 3 && n < numbers.Length; i++) Number(c, g - 11 + i * 19, 20 + row * 23, numbers[n++], paint, trim);
        }
        else
        {
            c.Rect(0, 16, PixelArena.W, 2, 0xFF54597F); int x = 122, i = 0;
            foreach (int y in years) { Title(c, x + i++ * 27, 19, 24, 31, pale, paint, "NBA", y.ToString()); }
            for (int j = 0; j < numbers.Length; j++) Number(c, x + i * 27 + j * 19, 19, numbers[j], paint, trim);
        }
    }
}
