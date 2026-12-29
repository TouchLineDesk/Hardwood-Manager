using Avalonia;
using Hardwood.Core.College;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 575 (`danny-college-arena-dec24`): the brand-new arena on the campus. It goes up on the car park across the road from the old gym, by the real project's days and payments; the old gym stays where it was, and the cars move behind the practice gym.</summary>
public sealed partial class CampusPainter
{
    /// <summary>The ground of the new arena, and how high it stands so far.</summary>
    private static Block SiteOf(CampusRead r) => new(35.6, 35.3, 15.1, 15.1, r.NewOpen ? 9.6 : 1.6 + 7.4 * r.NewArena);

    private void SiteGround()
    {
        Flat(35.3, 34.9, 15.7, 16.1, _r.NewOpen ? "#CFC7B4" : _winter ? "#C9BEB0" : "#A98C68");
        // Where the cars are now.
        Flat(36.5, .1, 13, 6.4, "#6A727D"); for (int i = 0; i < 2; i++) for (int j = 0; j <= 9; j++) Flat(37.2 + j * 1.3, .5 + i * 3.3, .08, 2.1, "#C9CED5");
    }

    /// <summary>A tree that would stand in the site, in the cars' new place or among the tents is gone.</summary>
    private static bool OnSite(double x, double y, bool tents) => x > 35 && (y > 34.5 || y < 7) || tents && x is > 26.6 and < 31.4 && y > 37;

    private void NewArena(Block b)
    {
        // It stands on the corner of the picture: its shadow ends where the ground does.
        var ground = new Avalonia.Media.PolylineGeometry(new[] { Ip(-1, -1), Ip(51, -1), Ip(51, 51), Ip(-1, 51) }, true); using (_g.PushGeometryClip(ground)) Shade(b.X, b.Y, b.W, b.D, b.H);
        if (!_r.NewOpen) { Rising(b, _r.NewArena, _r.NewSeats, shade: false); return; }
        (int level, _arenaLevel) = (_arenaLevel, 5); Bowl(b); _arenaLevel = level; Glow(b.X + b.W / 2, b.Y + b.D, 1, 170, "#FFBE64", .3);
    }

    /// <summary>The building it replaced: smaller in the picture, with its own name, no crest or flags, and dark on a game night.</summary>
    private void OldGym(Block b)
    {
        string name = _arenaName; _arenaName = _r.OldName; _closed = true; Shade(b.X, b.Y, b.W, b.D, b.H); if (_r.Arena <= 3) Barrel(b); else Bowl(b); _arenaName = name; _closed = false;
    }
}
