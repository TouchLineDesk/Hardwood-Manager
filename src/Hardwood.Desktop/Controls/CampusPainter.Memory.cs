using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V16 (`danny-campus-extras-dec24`, 3): the old hall that keeps the Hall of Fame, the plaque walk in front of the arena and the name over the practice gym. However long the list, each keeps its size.</summary>
public sealed partial class CampusPainter
{
    /// <summary>The Hall of Fame's building, and the walk's ground.</summary>
    private static readonly Block HallBlock = new(14, 1.5, 9, 4.5, 3.2), WalkBlock = new(27.7, 37.6, 2.9, 12.2, .15);
    /// <summary>The most cloths on the hall's front and plaques in the ground that are drawn.</summary>
    public const int ClothsMost = 6, PlaquesMost = 20;

    private void HallOfFame()
    {
        var (x, y, w, d, h) = (HallBlock.X, HallBlock.Y, HallBlock.W, HallBlock.D, HallBlock.H); int n = Math.Min(ClothsMost, _r.Memory.Hall.Count); string gold = _r.Fading ? "#B9A46A" : "#E0B23C";
        Shade(x, y, w, d, 4); Box(x, y, w, d, 0, h, _hall, _brickTop); Windows(false, x + w, y, d, 1, 1.2, 3, .5, true);
        // A cloth for each member between the windows, then a gilt band with the name over them.
        double f = y + d; Windows(true, x, f, w, .55, 1.3, 7, .42, true);
        for (int i = 0; i < n; i++) { double a = x + (i + 1) * w / 7 - .3; Poly(C(i % 2 == 0 || ClubIdentity.Luma(_b) > .85 ? _a : _b), Ip(a, f, 1.95), Ip(a + .6, f, 1.95), Ip(a + .6, f, .75), Ip(a + .3, f, .55), Ip(a, f, .75)); Poly(C(gold), Ip(a + .12, f, 1.6), Ip(a + .48, f, 1.6), Ip(a + .48, f, 1.3), Ip(a + .12, f, 1.3)); }
        Poly(C("#2C2A33"), Ip(x, f, 2.1), Ip(x + w, f, 2.1), Ip(x + w, f, h), Ip(x, f, h)); Words("Hall of Fame", x + w / 2, f, 2.66, 13, w * .9, _night ? "#FFE19A" : C(gold));
        foreach (double z in new[] { 2.08, h - .06 }) Line(Ip(x, f, z), Ip(x + w, f, z), C(gold), 1.5); Glow(x + w / 2, f + .4, 1.4, 70, "#FFD98A", .35);
    }

    /// <summary>Paving with a stone set for each graduate in the pros: gold for a man in the top league now, bronze for the rest, a pale one where the next will go.</summary>
    private void Walk()
    {
        var (x, y, w, d) = (WalkBlock.X, WalkBlock.Y, WalkBlock.W, WalkBlock.D); var walk = _r.Memory.Walk; int n = walk.Count;
        Flat(x - .2, y - .7, w + .4, d + .9, "#A79C84"); Flat(x, y - .7, w, d + .7, _winter ? "#E6E3DA" : "#DCCFAE");
        // Past twenty it is the latest that show; the card names them all.
        var show = walk.Skip(Math.Max(0, n - PlaquesMost)).ToList();
        for (int i = 0; i < PlaquesMost; i++)
        {
            double a = x + .35 + i % 2 * 1.3, b = y + .1 + i / 2 * 1.2;
            if (i >= show.Count) { Flat(a, b, .9, .85, _winter ? "#D6D3CA" : "#CDBF9C"); continue; }
            string metal = show[i].Top ? "#E9BC45" : "#A5713C"; Flat(a, b, .9, .85, "#5B4A33"); Flat(a + .08, b + .08, .74, .69, metal); for (int k = 0; k < 2; k++) Flat(a + .2, b + .24 + k * .22, .5, .08, "#5B4A33"); if (show[i].Top) Glow(a + .45, b + .4, 0, 9, "#FFE19A", .5);
        }
        foreach (double e in new[] { x - .15, x + w - .15 }) Box(e, y + d - .1, .3, .3, 0, .9, "#8B8F94"); Glow(x + w / 2, y + d / 2, 0, 60, "#FFD98A", .25);
    }

    /// <summary>The practice gym under the name it was given: over the glass from level 3, else on a board on the grass in front.</summary>
    private void GymName(Block b)
    {
        if (_r.Gym > 2 || CollegeWorld.GivenGym(_team) is not { } name) return; double x = b.X - 1.6, y = b.Y + b.D + 1.2;
        foreach (double e in new[] { x + .3, x + 4.9 }) Line(Ip(e, y), Ip(e, y, 1), C("#6B4A30"), 2); Box(x, y, 5.2, .15, .7, 1, "#F1EBDC"); Words(name.Length > 20 ? _r.Look.Gym.Split(' ').Last(w => w is not ("Jr." or "Sr." or "II" or "III" or "IV")) + " Center" : name, x + 2.6, y + .15, 1.2, 9, 4.9, C("#2A2F38"));
    }
}
