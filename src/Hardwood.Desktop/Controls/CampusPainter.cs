using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Controls;

/// <summary>A place on the campus that can be picked.</summary>
public enum CampusSpot { Arena, Practice, Center, Street, Hall, Walk, Site }

/// <summary>
/// Visual run V12 (`danny-campus-dec24`): draws a <see cref="CampusRead"/> from above, in <see cref="W"/> × <see cref="H"/> units: flat shaded blocks in the program's colours, no people, no real building's likeness. A building's shape is its
/// level, the arena's size its seats. The same read draws the same picture (the cars' places and colours come from <see cref="StudioScene.Rnd"/>, not from a game stream).
/// </summary>
public sealed partial class CampusPainter : PlacePainter
{
    /// <summary>The ground a building stands on at its level (the arena's by its seats too).</summary>
    public static Block BlockOf(CampusRead r, CampusSpot spot)
    {
        // Run 575: once a brand-new arena is open it is the arena, and the old gym is the other place.
        if (spot == (r.NewOpen ? CampusSpot.Arena : CampusSpot.Site)) return SiteOf(r);
        if (spot is CampusSpot.Arena or CampusSpot.Site)
        {
            double k = ArenaHall.SizeOf(r.NewOpen ? r.OldSeats : r.Seats) switch { HallSize.Gym => .78, HallSize.Hall => .88, _ => 1 };
            var (w, d, h) = r.Arena switch { 1 => (13.5, 10.5, 5.6), 2 => (15.0, 11.5, 6.6), 3 => (17.0, 13.0, 8.0), 4 => (18.0, 16.0, 7.8), _ => (19.0, 17.0, 8.9) };
            if (r.NewOpen) { k *= .8; h *= .8; }   // the campus isn't drawn to scale: the place that matters is the big one
            w *= k; d *= k; h *= .5 + k / 2; return new(14.5 - w / 2, 36.5 - d / 2, w, d, h);
        }
        if (spot == CampusSpot.Practice) { var (w, d, h) = r.Gym switch { 1 => (6.0, 5.0, 2.8), 2 => (7.5, 6.0, 3.5), 3 => (9.0, 7.5, 4.6), 4 => (10.0, 9.0, 5.4), _ => (11.0, 10.0, 6.6) }; return new(37, 8, w, d, h); }
        if (spot == CampusSpot.Hall) return HallBlock; if (spot == CampusSpot.Walk) return WalkBlock;
        if (spot == CampusSpot.Street) return Lots[2];   // (the marker's place: every lot of the row can be clicked)
        return new(37, 26.6, 7.5, 6, r.Center == 0 ? 1 : 1.1 + 1.5 * r.Center);
    }

    /// <summary>The building under a point of the picture (the nearest one first), or null.</summary>
    public static CampusSpot? At(CampusRead r, Point p)
    {
        if (r.NewArena > 0 && (r.NewOpen ? CampusSpot.Arena : CampusSpot.Site) is var site && Inside(r.NewOpen ? Bowled(BlockOf(r, site)) : BlockOf(r, site).Outline, p)) return site;
        foreach (var s in new[] { CampusSpot.Walk, r.NewOpen ? CampusSpot.Site : CampusSpot.Arena, CampusSpot.Center, CampusSpot.Practice, CampusSpot.Hall }) if (Inside(s is CampusSpot.Arena or CampusSpot.Site && r.Arena >= 4 ? Bowled(BlockOf(r, s)) : BlockOf(r, s).Outline, p)) return s;
        return Lots.Any(b => Inside(b.Outline, p)) ? CampusSpot.Street : null;
    }

    private readonly CampusRead _r;
    private CampusPainter(DrawingContext g, CampusRead r, bool night) : base(g, r.Program, r.Time, night) { _r = r; _fading = r.Fading; (_arenaLevel, _school, _arenaName) = (r.Arena, r.School, r.ArenaName); Dress(); }

    public static void Paint(DrawingContext g, CampusRead r, bool night) => new CampusPainter(g, r, night).All();

    // --- the campus ---------------------------------------------------------------------------------------------------------------------
    private void All()
    {
        bool down = _r.Fading, n = _night; double fill = n ? _r.NextFill : _r.Fill;
        _g.FillRectangle(StudioScene.Down(n ? "#0B1230" : down ? "#B9C0C2" : "#A9D3E6", n ? "#1A2447" : down ? "#CFCDC4" : "#DCEDEA"), new Rect(0, 0, W, H));
        string grass = down ? "#A5A56B" : _winter ? "#E9EFF2" : _fall ? "#A3AC5E" : "#7FB069", mown = down ? "#A2A066" : _winter ? "#F2F6F8" : _fall ? "#AAB465" : "#86B670", road = "#59616C", path = "#DCCFAE", paint = "#F1E9C8";
        Box(-1, -1, 52, 52, -1, 1, "#8A6A48", grass); for (int i = 0; i < 50; i += 5) Flat(-1, -1 + i, 52, 2.5, mown);
        Flat(32.4, -1, 2.6, 52, road); Flat(-1, 22.4, 52, 2.6, road);
        for (int i = 0; i < 50; i += 3) { if (i is < 21 or > 25) Flat(33.6, i, .2, 1.5, paint); if (i is < 31 or > 35) Flat(i, 23.6, 1.5, .2, paint); }
        Flat(10, 9.6, 1.4, 12.8, path); Flat(11.4, 15.2, 15.6, 1.3, path); Flat(19.4, 6, 1.4, 9.2, path); Flat(26.2, 16.5, 1.4, 5.9, path);

        bool site = _r.NewArena > 0, open = _r.NewOpen; var arena = BlockOf(_r, open ? CampusSpot.Site : CampusSpot.Arena); var gym = BlockOf(_r, CampusSpot.Practice); var center = BlockOf(_r, CampusSpot.Center);
        // The arena's own ground: a plaza to the road, and the lot the trucks use.
        Flat(3, 26.6, 23, 20.2, "#CFC7B4"); Flat(26, 34, 6.4, 3, "#CFC7B4"); Flat(26.6, 26.8, 5, 6.4, "#8B929B");
        if (site) SiteGround(); else { Flat(36.5, 36, 13, 13.5, "#6A727D"); for (int i = 0; i < 4; i++) for (int j = 0; j <= 9; j++) Flat(37.2 + j * 1.3, 36.6 + i * 3.3, .08, 2.1, "#C9CED5"); }
        var all = new List<(double Depth, Action Draw)>(); void Add(double depth, Action a) => all.Add((depth, a));

        Add(14, OldMain); Add(23, HallOfFame); Add(64, Walk);
        Add(29.5, Library); Add(39.5, () => Green(27.4, 9.6)); Add(gym.X + gym.Y + 9.5, () => Practice(gym)); Add(center.X + center.Y + 6.7, () => Center(center)); Add(arena.X + arena.Y + 19, () => { if (open) OldGym(arena); else Arena(arena); }); if (site) Add(SiteOf(_r) is var up ? up.X + up.Y + 17 : 0, () => NewArena(up));
        if (n ? _r.Tents : _r.Camping) for (int i = 0; i < 10; i++) { double x = open ? 23.0 + i % 2 * 1.7 : 7 + i % 5 * 2.4 + i / 5 * 1.1, y = open ? 35.8 + i / 2 * 2.1 : 46.6 + i / 5 * 1.7; int k = i; Add(x + y + 1, () => Tent(x, y, new[] { _a, _b, "#F3EFE4" }[k % 3])); }
        for (int i = 0; i < _r.Trucks && (n || _r.Tonight); i++) { double y = 27.3 + i * 1.95; Add(27 + y + 3, () => Truck(27.4, y)); }
        // Cars: as many as the crowd brings; a few by day.
        for (int i = 0; i < 36; i++) if (StudioScene.Rnd(i + 11) < (n ? fill : fill * .45)) { double x = 37.45 + i % 9 * 1.3, y = 36.8 + i / 9 * 3.3; if (site) { if (i >= 18) break; y = .7 + i / 9 * 3.3; } string c = new[] { "#E9E9EA", "#8C2434", "#39506E", "#B9BFC6", "#2F343C", "#D8A93A" }[(int)(StudioScene.Rnd(i + 71) * 6)]; Add(x + y + 1, () => Car(x, y, c)); }
        for (int i = 0; i < _r.Street.Count; i++) if (_r.Street[i] is { } shop && shop.State != ShopState.Lot && Lots[i] is var lot) { int k = i; Add(lot.X + lot.Y + 3, () => Shop(shop, lot, k)); }
        if (_r.Life.Parade.Length > 0) Parade(Add);
        foreach (var (x, y, s) in Trees) if (!Built(x, y) && !(site && OnSite(x, y))) Add(x + y, () => Tree(x, y, s));
        foreach (var d in all.OrderBy(d => d.Depth)) d.Draw();
        if (n) foreach (var (x, y) in new[] { (36.0, 36.0), (49, 36), (36, 49), (31.6, 21.6), (15, 21.8), (31.8, 38.4), (3.0, 47.4), (26.0, 47.4) }) if (!site || x < 35.3 || y < 35) { Line(Ip(x, y), Ip(x, y, 3.4), "#39435C", 2.5); Glow(x, y, 3.4, 26, "#FFECBE", .8); Glow(x, y, 0, 60, "#FFCD82", .22); }
    }

    private static readonly (double X, double Y, double S)[] Trees =
    {
        (1, 12, 1), (3, 15, 1.1), (6, 13.5, .9), (4, 19, 1), (7.5, 18, 1.1), (12.6, 8, 1), (13.5, 18.5, .9), (17, 19, 1.1), (21, 18.3, 1), (24, 19.6, .9), (25.5, 3, 1.1), (30.8, 2, 1), (30.5, 5.6, .9), (30.6, 14, 1), (30.4, 19, 1), (36, 2, 1.1), (40, 3.5, 1),
        (45, 2, 1.1), (49, 5, 1), (49.4, 11, 1), (35.9, 21.6, .9), (46.4, 19.8, .9), (48.4, 20.8, 1), (1, 26.5, 1), (1, 31, .9), (1.2, 36, 1), (1, 41, 1.1), (2, 48.6, 1), (26.7, 38.6, .9), (26.7, 42.4, 1), (26.7, 45.4, .9), (26.7, 49, 1), (24, 49, 1), (47, 27.6, 1), (48.6, 31, 1.1), (46.8, 33.6, .9),
    };

    private void OldMain()
    {
        Shade(2, 3, 8, 5, 5); Box(2, 3, 8, 5, 0, 4.2, _brick, _brickTop); foreach (double z in new[] { .8, 2.5 }) { Windows(true, 2, 8, 8, z, 1.1, 7, .5, true); Windows(false, 10, 3, 5, z, 1.1, 4, .5, true); }
        Box(5, 4.5, 2, 2, 4.2, 4, Mix(_brick, White, .12), _brickTop); var c = Ip(6, 6.5, 7); _g.DrawEllipse(Fill(_night ? "#FFF3C9" : C("#F6F1E2")), null, c, 7, 8); Line(c, new Point(c.X, c.Y - 5), "#2A2F38", 1.5); Line(c, new Point(c.X + 3.5, c.Y + 1.5), "#2A2F38", 1.5);
    }
    private void Library()
    {
        const double x = 13, y = 9.2, w = 10, d = 5; Shade(x, y, w, d, 4); Box(x, y, w, d, 0, 3.6, Stone, StoneTop); Windows(false, x + w, y, d, .8, 2, 4, .4, true); Box(x + 2.4, y + d, 5.2, .9, 0, .4, "#E4DCC8"); Windows(true, x, y + d, 2.4, .8, 2, 2, .4, true); Windows(true, x + 7.6, y + d, 2.4, .8, 2, 2, .4, true);
        Poly(C("#5E5646"), Ip(x + 2.6, y + d, .4), Ip(x + 7.4, y + d, .4), Ip(x + 7.4, y + d, 3), Ip(x + 2.6, y + d, 3));
        for (int i = 0; i < 6; i++) Box(x + 2.6 + i * .9, y + d + .4, .28, .28, .4, 2.6, "#F1EBDC"); Box(x + 2.4, y + d, 5.2, .9, 3, .5, "#F1EBDC"); Poly(C(Snowed("#E4DCC8")), Ip(x + 2.4, y + d + .9, 3.5), Ip(x + 7.6, y + d + .9, 3.5), Ip(x + 5, y + d + .9, 4.7));
    }
    private void Fountain(double x, double y)
    {
        var p = Ip(x, y); string water = Prank ?? "#6FB6D6";
        foreach (var (a, c) in new[] { (1.5, "#C9CED3"), (1.2, _winter ? "#DFEAF0" : _r.Fading ? "#9FA89A" : water) }) _g.DrawEllipse(Fill(C(c)), null, new Point(p.X, p.Y - 3), a * U * 1.1, a * U * .55);
        if (!_winter && !_r.Fading) foreach (int d in new[] { -9, -4, 4, 9 })
        {
            var geo = new StreamGeometry(); using (var q = geo.Open()) { q.BeginFigure(new Point(p.X, p.Y - 20), false); q.QuadraticBezierTo(new Point(p.X + d * .7, p.Y - 28), new Point(p.X + d, p.Y - 4)); q.EndFigure(false); }
            _g.DrawGeometry(null, new Pen(Fill(Prank is { } dyed ? Mix(dyed, White, .45) : _night ? "#BFE3F5" : White), 2), geo);
        }
        Glow(x, y, .4, 34, "#96D2FF", .4);
    }
    private void Tent(double x, double y, string c)
    {
        Poly(C(c), Ip(x, y + 1.3), Ip(x + 1.3, y + 1.3), Ip(x + .65, y + 1.3, 1.2)); Poly(C(c, -.2), Ip(x + 1.3, y + 1.3), Ip(x + 1.3, y), Ip(x + .65, y, 1.2), Ip(x + .65, y + 1.3, 1.2)); Glow(x + .65, y + .8, .3, 12, "#FFBE64", .5);
    }

    private void Practice(Block b)
    {
        bool works = _r.Pending == FacilityKind.Practice; if (works) Crane(b.X + b.W * .7, b.Y - 1.2, b.H + 5, 1.9);
        // Two levels share the campus with the outdoor court; a real practice centre has its own.
        if (_r.Gym <= 2) Hoops(b.X, b.Y + b.D + 2);
        PracticeHall(b, _r.Gym, CollegeWorld.GivenGym(_team) ?? "Practice gym"); GymName(b); if (works) Works(b, _r.Progress); Glow(b.X + b.W / 2, b.Y + b.D + 1, 1, 75, "#FFBE64", .28);
    }

    private void Center(Block b)
    {
        var (x, y, w, d, h) = (b.X, b.Y, b.W, b.D, b.H);
        if (_r.Center == 0) { Flat(x, y, w, d, _winter ? "#DDE4E8" : "#A9A06A"); foreach (var (a, c, s) in new[] { (1.2, 1.2, .8), (6.2, 1.6, .9), (2.2, 4.4, .85) }) Tree(x + a, y + c, s); Box(x + 3.6, y + 4.8, 2, .15, .7, 1, "#F1EBDC"); Line(Ip(x + 3.8, y + 4.95), Ip(x + 3.8, y + 4.95, .7), C("#6B4A30"), 2); Line(Ip(x + 5.4, y + 4.95), Ip(x + 5.4, y + 4.95, .7), C("#6B4A30"), 2); return; }
        Shade(x, y, w, d, h); Box(x, y, w, d, 0, h - .4, "#DFE6EA", "#B9C6CD"); for (int i = 0; i < _r.Center; i++) { Windows(true, x, y + d, w, .4 + i * 1.5, .9, 7, .7, i > 0); Windows(false, x + w, y, d, .4 + i * 1.5, .9, 5, .7, i > 0); }
        Box(x, y, w, d, h - .4, .4, ClubIdentity.Luma(_b) > .85 ? _a : _b); Box(x + w / 2 - .9, y + d, 1.8, .7, 0, 1.3, _a);
    }

    private void Arena(Block b)
    {
        bool works = _r.Pending == FacilityKind.Arena; if (works) Crane(b.X + b.W * .75, b.Y - 1.4, b.H + 5, 2.2);
        Shade(b.X, b.Y, b.W, b.D, b.H); if (_r.Arena <= 3) Barrel(b); else Bowl(b); if (works) Works(b with { H = b.H * .7 }, _r.Progress); Glow(b.X + b.W / 2, b.Y + b.D, 1, 170, "#FFBE64", .3);
    }
}
