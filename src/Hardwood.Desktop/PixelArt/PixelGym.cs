using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, 90): an old gym: long wooden benches in place of chairs, on frames that roll out from the wall, a section pushed back in on a thin night, and a stage at the end behind the
/// right basket, with its curtains and footlights. A gym that has been done up (level 4 and 5) has no stage.
/// </summary>
public static class PixelGym
{
    /// <summary>Under this full, one section of the upper bench stays shut.</summary>
    public const double ThinHouse = 0.72; public const int ShutFrom = 606, ShutTo = 782;
    public static bool HasStage(PixelHall h) => h.Gym && h.Level <= 3;
    public static bool Shut(PixelHall h, PixelHouse house, int x, int row) => h.Gym && house.Full < ThinHouse && house.Night is { Split: false } && row == 1 && x > ShutFrom && x < ShutTo;

    private static readonly uint Bench = Hex("#8A6238"), BenchL = Hex("#A87C4A"), Gap = Hex("#1C130C"), Frame = Hex("#6E7383"), Boards = Hex("#A8743E"), BoardsD = Hex("#7E532B"), Front = Hex("#4E321C"), Lamp = Hex("#FFE9A8");

    public static void Dress(PixelCanvas c, PixelHall hall, PixelHouse h)
    {
        if (!hall.Gym) return; uint club = h.Night != null ? Hex(h.Night.HomeColour) : h.Paint, trim = h.Night != null ? Hex(h.Night.HomeTrim) : h.Trim;
        bool Aisle(int x) => PixelArena.FarAisles.Any(a => x >= a - 1 && x < a + 33);
        // The frames under the benches: a dark gap with struts across it, and a wheel at each foot.
        foreach (int foot in Enumerable.Range(0, hall.FarRows).Select(r => PixelArena.FarFirst - r * 20).Concat(Enumerable.Range(0, hall.NearRows).Select(r => PixelArena.NearFirst + r * 20)))
            for (int x = 0; x < PixelArena.W; x++)
            {
                if (Aisle(x)) continue; c.Set(x, foot - 4, Gap); c.Set(x, foot - 3, Gap); c.Set(x, foot - 2, Gap); int k = x % 28; if (k is 0 or 1) c.Rect(x, foot - 4, 1, 5, Frame); else if (k is > 1 and < 5) c.Set(x, foot - 6 + k, Mul(Frame, 0.7)); if (k == 0) c.Rect(x, foot + 1, 2, 1, PixelHead.Ink);
                c.Set(x, foot - 9, BenchL); for (int y = foot - 8; y < foot - 4; y++) c.Set(x, y, y == foot - 5 ? Mul(Bench, 0.7) : Bench);
            }
        if (h.Full < ThinHouse && h.Night is { Split: false })
        {
            // One section pushed in: the edges of its boards one over the other, and two pulls.
            int top = PixelArena.FarFirst - 38; c.Rect(ShutFrom + 4, top, ShutTo - ShutFrom - 8, 27, PixelHead.Ink); for (int y = 0; y < 25; y++) c.Rect(ShutFrom + 5, top + 1 + y, ShutTo - ShutFrom - 10, 1, y % 6 == 5 ? Gap : y % 6 == 0 ? BenchL : Bench);
            foreach (int x in new[] { ShutFrom + 38, ShutTo - 52 }) { c.Rect(x, top + 11, 14, 4, PixelHead.Ink); c.Rect(x + 1, top + 12, 12, 1, Frame); }
        }
        if (HasStage(hall)) Stage(c, hall, club, trim);
    }

    /// <summary>The stage's near edge along the picture.</summary>
    public const int StageX = PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 24;
    private static void Stage(PixelCanvas c, PixelHall hall, uint club, uint trim)
    {
        const int top = 98, foot = PixelArena.Y0 + PixelArena.CourtH + 26, deep = foot - top; int back = PixelArena.SideX(true, hall.EndCols - 1) + 20; uint cloth = Mul(Luma(club) > 0.62 ? Mul(club, 0.8) : club, 0.8), fold = Shade(cloth, 0.62);
        // Its front, panelled, then the boards, laid across it.
        c.Rect(StageX - 7, top, 8, deep, PixelHead.Ink); c.Rect(StageX - 6, top + 1, 6, deep - 2, Front); for (int y = top + 6; y < foot - 8; y += 22) c.Frame(StageX - 5, y, 4, 16, Lit(Front, 0.16));
        for (int y = top; y < foot; y++) for (int x = StageX; x < PixelArena.W; x++) c.Set(x, y, (y - top) % 7 == 6 ? BoardsD : (x * 5 + (y - top) / 7 * 37) % 61 == 0 ? BoardsD : Mix(Boards, BoardsD, Math.Clamp((x - StageX) / 90.0, 0, 0.7)));
        c.Rect(StageX, top, 2, deep, Lit(Boards, 0.35)); for (int y = top + 9; y < foot - 6; y += 15) { c.Rect(StageX - 1, y, 4, 4, PixelHead.Ink); c.Rect(StageX, y + 1, 3, 2, Lamp); for (int x = 3; x < 11; x++) for (int j = -2; j < 4; j++) c.Set(StageX + x, y + 1 + j, Mix(c.Get(StageX + x, y + 1 + j), Lamp, 0.22 * (1 - x / 11.0))); }
        // The curtain at the back, and drawn to both sides.
        for (int y = top; y < foot; y++) { double w = Math.Sin(y * 0.5) * 0.5 + Math.Sin(y * 0.21) * 0.5; for (int x = back; x < PixelArena.W; x++) c.Set(x, y, Mix(fold, cloth, 0.5 + 0.5 * w)); } c.Rect(back, top, 1, deep, PixelHead.Ink); c.Rect(back + 1, top, 1, deep, trim);
        foreach (bool near in new[] { false, true }) for (int j = 0; j < 14; j++) { int y = near ? foot - 1 - j : top + j, from = StageX + 5 + j / 2; for (int x = from; x < PixelArena.W; x++) c.Set(x, y, j == 13 ? trim : Mix(fold, cloth, 0.5 + 0.5 * Math.Sin(x * 0.55))); c.Set(from, y, PixelHead.Ink); }
    }
}
