using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.Controls;

/// <summary>A place on a pro club's block that can be picked. <see cref="Site"/> is the lot across the street, where a new arena goes up.</summary>
public enum BlockSpot { Arena, Practice, Medical, Site }

/// <summary>
/// Visual run V14 (`danny-campus-dec24`, slice 3): draws a <see cref="BlockRead"/>: the arena, the practice facility and the medical center on a street, with a place round them that follows the league: towers in the top one, a small town in
/// tiers 4 and 5. A new arena rises on the lot across the street and the club moves there; the old lot becomes a park.
/// </summary>
public sealed class BlockPainter : PlacePainter
{
    /// <summary>Whether the arena stands on the front lot (it does until the first new one opens, then they take turns).</summary>
    private static bool Front(BlockRead r) => r.ArenasBuilt % 2 == 0;
    private static bool Big(BlockRead r) => ArenaHall.SizeOf(r.Seats) == HallSize.Arena;
    private static Block On(bool front, double w, double d, double h) { var (x, y) = front ? (14.5, 36.5) : (15.5, 12.3); return new(x - w / 2, y - d / 2, w, d, h); }

    public static Block BlockOf(BlockRead r, BlockSpot spot)
    {
        switch (spot)
        {
            case BlockSpot.Arena:
                double k = ArenaHall.SizeOf(r.Seats) switch { HallSize.Gym => .78, HallSize.Hall => .88, _ => 1 };
                var (w, d, h) = Big(r) ? r.Arena switch { 1 => (17.0, 14.5, 6.6), 2 => (17.5, 15.0, 7.0), 3 => (18.0, 15.5, 7.4), 4 => (18.4, 16.2, 7.8), _ => (19.0, 17.0, 8.9) }
                    : r.Arena switch { 1 => (13.5, 10.5, 5.6), 2 => (15.0, 11.5, 6.6), 3 => (17.0, 13.0, 8.0), 4 => (18.0, 16.0, 7.8), _ => (19.0, 17.0, 8.9) };
                return On(Front(r), w * k, d * k, h * (.5 + k / 2));
            case BlockSpot.Practice:
                var (pw, pd, ph) = r.Practice switch { 1 => (6.0, 5.0, 2.8), 2 => (7.5, 6.0, 3.5), 3 => (9.0, 7.5, 4.6), 4 => (10.0, 9.0, 5.4), _ => (11.0, 10.0, 6.6) }; return new(37, 8, pw, pd, ph);
            case BlockSpot.Medical:
                var (mw, md, mh) = r.Medical switch { 1 => (5.0, 4.4, 1.9), 2 => (6.0, 5.0, 2.7), 3 => (7.4, 5.6, 3.8), 4 => (8.6, 6.2, 5.0), _ => (9.8, 6.8, 6.2) }; return new(37, 26.6, mw, md, mh);
            default: return On(!Front(r), 19, 17, r.NewArena is { } n ? 1.6 + 7.3 * n.Progress : .6);
        }
    }

    /// <summary>The building under a point of the picture (the nearest one first), or null. The empty lot isn't one.</summary>
    public static BlockSpot? At(BlockRead r, Point p)
    {
        foreach (var s in new[] { BlockSpot.Medical, BlockSpot.Practice, BlockSpot.Arena, BlockSpot.Site }.OrderByDescending(s => BlockOf(r, s) is var b ? b.X + b.Y : 0)) if ((s != BlockSpot.Site || r.NewArena != null) && Inside(BlockOf(r, s).Outline, p)) return s;
        return null;
    }

    /// <summary>A club's short name for a wall: "Lakers", or its city where the name is only "Basketball Club".</summary>
    internal static string Short(Team t) => t.Name.Length == 0 || t.Name.Contains("Basketball", StringComparison.OrdinalIgnoreCase) || t.Name is "BC" or "BBC" ? t.City : t.Name;

    private readonly BlockRead _r; private readonly bool _paved;
    private BlockPainter(DrawingContext g, BlockRead r, bool night) : base(g, r.Club, r.Time, night)
    {
        _r = r; _paved = r.Town >= BlockTown.Downtown; (_arenaLevel, _school, _arenaName) = (r.Arena, Short(r.Club), r.ArenaName);
    }
    public static void Paint(DrawingContext g, BlockRead r, bool night) => new BlockPainter(g, r, night).All();

    private void All()
    {
        bool n = _night, front = Front(_r), down = _r.Moved < 0; double fill = n ? _r.NextFill : _r.Fill;
        _g.FillRectangle(StudioScene.Down(n ? "#0B1230" : down ? "#B9C0C2" : "#A9D3E6", n ? "#1A2447" : down ? "#CFCDC4" : "#DCEDEA"), new Rect(0, 0, W, H));
        Horizon();
        string grass = _winter ? "#E9EFF2" : _fall ? "#A3AC5E" : "#7FB069", walk = _winter ? "#D5D9DB" : "#C6C1B6", ground = _paved ? walk : grass, road = "#59616C", paint = "#F1E9C8", plaza = _winter ? "#DCDDDB" : "#D3CBB9";
        Box(-1, -1, 52, 52, -1, 1, "#8A6A48", ground);
        Flat(31.4, -1, 4.6, 52, walk); Flat(-1, 21.4, 52, 4.6, walk); Flat(32.4, -1, 2.6, 52, road); Flat(-1, 22.4, 52, 2.6, road);
        for (int i = 0; i < 50; i += 3) { if (i is < 21 or > 25) Flat(33.6, i, .2, 1.5, paint); if (i is < 31 or > 35) Flat(i, 23.6, 1.5, .2, paint); }
        for (int i = 0; i < 4; i++) { Flat(32.6 + i * .6, 21.5, .35, .9, paint); Flat(32.6 + i * .6, 25.1, .35, .9, paint); Flat(31.5, 22.6 + i * .6, .9, .35, paint); Flat(35.1, 22.6 + i * .6, .9, .35, paint); }
        var arena = BlockOf(_r, BlockSpot.Arena); var gym = BlockOf(_r, BlockSpot.Practice); var med = BlockOf(_r, BlockSpot.Medical); var site = BlockOf(_r, BlockSpot.Site);
        if (front) Flat(2.6, 26.4, 28.6, 23.4, plaza); else Flat(4.5, 2.4, 22, 19, plaza);
        Flat(36.5, 36, 13, 13.5, "#6A727D"); for (int i = 0; i < 4; i++) for (int j = 0; j <= 9; j++) Flat(37.2 + j * 1.3, 36.6 + i * 3.3, .08, 2.1, "#C9CED5");
        var all = new List<(double Depth, Action Draw)>(); void Add(double depth, Action a) => all.Add((depth, a));

        // The other lot: a building site, the old arena's park, or the neighbourhood that was always there.
        if (_r.NewArena is { } rising) { Flat(site.X - 1.4, site.Y - 1.2, site.W + 2.8, site.D + 2.4, _winter ? "#C9BEB0" : "#A98C68"); Add(site.X + site.Y + 18, () => Rising(site, rising)); }
        else if (!front || _r.ArenasBuilt > 0) Park(!front, Add);
        else foreach (var (x, y, w, d, h, i) in Lots) Add(x + y + (w + d) / 2, () => House(x, y, w, d, h, i));
        foreach (var (x, y, w, d, h, i) in Edge) Add(x + y + (w + d) / 2, () => House(x, y, w, d, h, i));

        Add(gym.X + gym.Y + 9.5, () => Practice(gym)); Add(med.X + med.Y + 6.7, () => Medical(med)); Add(arena.X + arena.Y + 17, () => Arena(arena));
        for (int i = 0; i < Math.Min(3, _r.Statues); i++) { double x = arena.X + arena.W + 1.1, y = arena.Y + arena.D - 2 - i * 3; Add(x + y + 1, () => Statue(x, y)); }
        for (int i = 0; i < _r.Trucks && _r.Tonight; i++) { double y = 27.2 + i * 1.95; Add(27 + y + 3, () => Truck(27.6, y)); }
        for (int i = 0; i < 36; i++) if (StudioScene.Rnd(i + 11) < (n ? fill : fill * .45)) { double x = 37.45 + i % 9 * 1.3, y = 36.8 + i / 9 * 3.3; string c = Paints[(int)(StudioScene.Rnd(i + 71) * 6)]; Add(x + y + 1, () => Car(x, y, c)); }
        // Traffic: more of it in a big city, and on a game night.
        for (int i = 0; i < 12; i++) if (StudioScene.Rnd(i + 131) < (_r.Town switch { BlockTown.City => .75, BlockTown.Downtown => .55, BlockTown.Town => .35, _ => .15 }) + (n ? .15 : 0)) { double x = i % 2 == 0 ? 32.6 : 34.0, y = 1 + i * 4.1; if (y is > 20 and < 26) continue; string c = Paints[(int)(StudioScene.Rnd(i + 171) * 6)]; Add(x + y + 1, () => Car(x, y, c)); }
        Add(200, Sign);
        foreach (var (x, y, s) in _paved ? Street : Street.Concat(Yard)) if (!Covered(x, y, arena) && !(_r.NewArena != null && Covered(x, y, site))) Add(x + y, () => Tree(x, y, s));
        foreach (var (x, y) in Lamps) if (!Covered(x, y, arena)) Add(x + y, () => Lamp(x, y));
        foreach (var d in all.OrderBy(d => d.Depth)) d.Draw();
    }

    /// <summary>A street lamp with the club's pennant, which comes down after a relegation.</summary>
    private void Lamp(double x, double y)
    {
        Line(Ip(x, y), Ip(x, y, 3.4), _night ? "#39435C" : "#5A616C", 2.2); if (_r.Moved >= 0) { Poly(C(_a), Ip(x, y, 3.2), Ip(x + .8, y, 3.2), Ip(x + .8, y, 1.7), Ip(x, y, 1.7)); Poly(C(_b), Ip(x, y, 1.95), Ip(x + .8, y, 1.95), Ip(x + .8, y, 1.7), Ip(x, y, 1.7)); }
        Glow(x, y, 3.4, 26, "#FFECBE", .8); Glow(x, y, 0, 60, "#FFCD82", .22);
    }

    private static bool Covered(double x, double y, Block b) => x > b.X - 1 && x < b.X + b.W + 1 && y > b.Y - 1 && y < b.Y + b.D + 1;
    private static readonly string[] Paints = { "#E9E9EA", "#8C2434", "#39506E", "#B9BFC6", "#2F343C", "#D8A93A" };
    private static readonly (double X, double Y)[] Lamps = { (31.7, 3), (31.7, 12), (31.7, 20.6), (31.7, 30), (31.7, 40), (31.7, 48.6), (36.0, 36), (49.4, 36), (36.0, 49.4), (4, 26.2), (14, 26.2), (24, 26.2) };
    private static readonly (double X, double Y, double S)[] Street = { (35.8, 6, .8), (35.8, 20.4, .8), (35.8, 27, .8), (35.8, 34, .8), (49.6, 20, .9), (48.8, 34.6, .9), (1, 47.5, 1), (1, 41, 1), (1, 34, .9), (1, 28, .9), (29.4, 38, .9), (29.4, 42.6, .9), (29.4, 47.4, 1) };
    private static readonly (double X, double Y, double S)[] Yard = { (1, 1, 1), (9.6, 3, 1), (10, 9, .9), (18.6, 4, 1), (18.4, 9.6, 1), (1, 10, 1.1), (9.7, 15, 1), (18.6, 15.6, .9), (26, 10, 1), (30.4, 10.6, .9), (36.6, 6.6, .9), (43, 6.4, 1), (49.6, 7, 1), (49.4, 13, 1), (48.8, 28, 1.1) };
    /// <summary>The neighbourhood on the empty lot, and the houses that are always there (x, y, width, depth, a share of the tallest that fits, a number).</summary>
    private static readonly (double X, double Y, double W, double D, double H, int I)[] Lots = { (2, 2, 6.6, 6, .8, 0), (11, 2, 6.6, 6, .95, 1), (19.6, 2, 5.6, 6, .8, 2), (2, 12.4, 6.8, 6.6, .62, 3), (11, 12.4, 6.6, 6.6, .42, 4), (19.8, 12.4, 5.6, 6.6, .5, 5) };
    private static readonly (double X, double Y, double W, double D, double H, int I)[] Edge = { (27, 2.4, 3.8, 6, .72, 6), (27, 12.6, 3.8, 6.4, .34, 7), (37, 0, 5, 5.6, .62, 8), (44, 0, 5.4, 5.6, .5, 9) };

    /// <summary>What stands behind it all: a far skyline in a city, low roofs downtown, hills in the country.</summary>
    private void Horizon()
    {
        string c = _night ? "#18213F" : _r.Moved < 0 ? "#A9B0B2" : "#93BDD2";
        if (_r.Town == BlockTown.Village || _r.Town == BlockTown.Town)
        {
            c = _night ? "#142038" : _winter ? "#D9E3E8" : _fall ? "#B79F6A" : "#93B58E"; _g.DrawEllipse(Fill(c), null, new Point(180, 330), 420, 130); _g.DrawEllipse(Fill(Mix(c, Black, .06)), null, new Point(1330, 340), 460, 150); return;
        }
        double tall = _r.Town == BlockTown.City ? 210 : 95;
        for (int i = 0; i < 38; i++) { double x = i * 40 - 10, h = tall * (.3 + .7 * StudioScene.Rnd(i + 301)), y = 250 + Math.Abs(x - 740) * .12; _g.FillRectangle(Fill(c), new Rect(x, y - h, 26 + 16 * StudioScene.Rnd(i + 341), h + 120)); if (_night) for (int q = 0; q < 5; q++) if (StudioScene.Rnd(i * 7 + q) > .5) _g.FillRectangle(Fill("#5F6276"), new Rect(x + 5 + q % 2 * 11, y - h + 9 + q * 13, 4, 5)); }
    }

    /// <summary>One building of the neighbourhood, in the size of the place. After a relegation some of the shops are boarded up.</summary>
    private void House(double x, double y, double w, double d, double share, int i)
    {
        bool shut = _r.Moved < 0 && i % 2 == 1; string[] walls = { "#B97F62", "#C9B79C", "#8E9CA8", "#A9705A", "#D3C7B0", "#7F8E9E" }; string wall = shut ? Mix(walls[i % 6], "#8A8577", .35) : walls[i % 6];
        if (_r.Town == BlockTown.Village || _r.Town == BlockTown.Town && i % 3 == 0)
        {
            double hw = Math.Min(w, 5), hd = Math.Min(d, 4.4), hh = 1.9; string roof = Snowed(new[] { "#7A4A3C", "#5D6570", "#6E5A48" }[i % 3]); Shade(x, y, hw, hd, hh + 1); Box(x, y, hw, hd, 0, hh, Mix(wall, White, .3)); Windows(true, x, y + hd, hw, .7, .7, 3, .4, true);
            Poly(C(Mix(wall, White, .3), -.24), Ip(x + hw, y + hd, hh), Ip(x + hw, y, hh), Ip(x + hw, y + hd / 2, hh + 1.5)); Poly(C(roof, -.12), Ip(x - .2, y - .2, hh), Ip(x + hw + .2, y - .2, hh), Ip(x + hw + .2, y + hd / 2, hh + 1.6), Ip(x - .2, y + hd / 2, hh + 1.6));
            Poly(C(roof), Ip(x - .2, y + hd + .2, hh - .1), Ip(x + hw + .2, y + hd + .2, hh - .1), Ip(x + hw + .2, y + hd / 2, hh + 1.6), Ip(x - .2, y + hd / 2, hh + 1.6)); if (shut) Boards(x + .4, y + hd, hw - .8); return;
        }
        // As tall as the picture has room for, at most a dozen floors.
        double room = (OY + (x + y) * U * .5) / U - .6, h = _r.Town switch { BlockTown.City => Math.Min(room, 17) * share, BlockTown.Downtown => Math.Min(room, 9.5) * share, _ => 2.6 + i % 2 * .9 }; h = Math.Max(2.6, h);
        bool glass = _r.Town == BlockTown.City && i % 3 != 1; if (glass) wall = new[] { "#7D95A6", "#9FB0B8", "#6F8799" }[i % 3];
        Shade(x, y, w, d, Math.Min(h, 7)); Box(x, y, w, d, 0, h, wall); int floors = Math.Max(1, (int)((h - 1.7) / 1.25)), across = Math.Max(3, (int)w);
        for (int q = 0; q < floors && h > 3; q++) { double z = 1.8 + q * 1.25; Windows(true, x, y + d, w, z, .75, across, glass ? .82 : .5, true); Windows(false, x + w, y, d, z, .75, Math.Max(3, (int)d), glass ? .82 : .5, true); }
        if (h > 9) Box(x + w * .25, y + d * .25, w * .4, d * .4, h, .8, Mix(wall, Black, .15));
        // The ground floor is a shop: an awning and a name, or boards.
        if (shut) { Boards(x + .5, y + d, w - 1); return; }
        Windows(true, x, y + d, w, .2, .95, 4, .8); string a = new[] { "#B8433A", "#2F6F62", "#D8A93A", "#39506E" }[i % 4]; for (int s = 0; s < 6; s++) { double q = x + .3 + s * (w - .6) / 6, e = (w - .6) / 6; Poly(C(s % 2 == 0 ? a : "#F1EBDC"), Ip(q, y + d, 1.6), Ip(q + e, y + d, 1.6), Ip(q + e, y + d + .7, 1.2), Ip(q, y + d + .7, 1.2)); }
        if (_r.Town != BlockTown.City && i is >= 3 and <= 5 && i - 3 < _r.Shops.Count) Words(_r.Shops[i - 3], x + w / 2, y + d, 2.0, 7.5, w * .94, C(ClubIdentity.Luma(wall) > .5 ? "#2A2F38" : "#F6F1E2"));
    }
    private void Boards(double x, double y, double w)
    {
        Poly(C("#A98A5E"), Ip(x, y, .2), Ip(x + w, y, .2), Ip(x + w, y, 1.4), Ip(x, y, 1.4)); for (int i = 1; i < 4; i++) Line(Ip(x, y, .2 + i * .3), Ip(x + w, y, .2 + i * .3), C("#7E6440"), 1); Words("For lease", x + w / 2, y, .8, 8, w * .8, C("#3A2C18"));
    }

    /// <summary>The old arena's lot after the club has moved: grass, trees, a path and an outdoor court.</summary>
    private void Park(bool front, Action<double, Action> add)
    {
        double y0 = front ? 27 : 2.6; string grass = _winter ? "#EDF2F4" : _fall ? "#AAB465" : "#86B670"; Flat(3, y0, 25, 18, grass); Flat(3, y0 + 8, 25, 1.3, "#DCCFAE"); Flat(14.5, y0, 1.3, 18, "#DCCFAE");
        add(30 + y0, () => Hoops(18, y0 + 11)); add(y0 + 14, () => { Box(6, y0 + 3.4, 2.2, 2.2, 0, .5, "#CDC1A8"); Box(6.7, y0 + 4.1, .8, .8, .5, 1.5, "#E4DCC8"); });
        foreach (var (x, y, s) in new[] { (4.6, 1.6, 1.1), (10.6, 2.2, 1.0), (12.8, 5.6, .9), (17.6, 2.0, 1.1), (22, 5.4, 1.0), (26, 2.2, 1.1), (4.4, 11.6, 1.0), (8, 15.6, 1.1), (12, 12.4, 1.0), (27, 16.6, 1.0) }) add(x + y + y0, () => Tree(x, y + y0, s));
    }

    /// <summary>A new arena on its way: raw concrete as high as it has got, steel round it, two cranes and the club's fence with the seats it will have.</summary>
    private void Rising(Block b, BlockWork w)
    {
        double p = w.Progress, h = 7.6 * p; Crane(b.X + b.W * .8, b.Y - .8, Math.Min(10, 5 + h * .6), 2.4); Shade(b.X, b.Y, b.W, b.D, h);
        Box(b.X + 1.4, b.Y + 1.4, b.W - 2.8, b.D - 2.8, 0, h, "#B7B2A8", "#9C978D"); for (double z = 1.4; z < h; z += 1.4) { Line(Ip(b.X + 1.4, b.Y + b.D - 1.4, z), Ip(b.X + b.W - 1.4, b.Y + b.D - 1.4, z), C("#8F8A80"), 2); Line(Ip(b.X + b.W - 1.4, b.Y + b.D - 1.4, z), Ip(b.X + b.W - 1.4, b.Y + 1.4, z), C("#7F7A70"), 2); }
        // The bowl inside shows from above until the roof is on.
        if (p < .75) { Poly(C("#6E6A62"), Ip(b.X + 4, b.Y + 4, h), Ip(b.X + b.W - 4, b.Y + 4, h), Ip(b.X + b.W - 4, b.Y + b.D - 4, h), Ip(b.X + 4, b.Y + b.D - 4, h)); Poly(C("#8B7355"), Ip(b.X + 6.4, b.Y + 6.4, h), Ip(b.X + b.W - 6.4, b.Y + 6.4, h), Ip(b.X + b.W - 6.4, b.Y + b.D - 6.4, h), Ip(b.X + 6.4, b.Y + b.D - 6.4, h)); }
        // Late on, the club's colours go up along the top.
        if (p >= .6) { double x = b.X + 1.4, y = b.Y + b.D - 1.4, x2 = b.X + b.W - 1.4; Poly(C(_a), Ip(x, y, h - 1), Ip(x2, y, h - 1), Ip(x2, y, h), Ip(x, y, h)); Poly(C(_a, -.2), Ip(x2, y, h - 1), Ip(x2, b.Y + 1.4, h - 1), Ip(x2, b.Y + 1.4, h), Ip(x2, y, h)); }
        Works(b with { H = 7.6, X = b.X + .7, Y = b.Y + .7, W = b.W - 1.4, D = b.D - 1.4 }, p); Words($"New arena  {w.Seats:N0} seats", b.X + b.W / 2, b.Y + b.D, .46, 10, b.W * .8, C(_ink)); Crane(b.X + 2.2, b.Y + b.D + .4, Math.Min(12, 6 + h * .6), -.7);
    }

    private void Practice(Block b)
    {
        var works = _r.WorkOn(FacilityKind.Practice); _fading = _r.Dated.Contains(FacilityKind.Practice); if (works != null) Crane(b.X + b.W * .7, b.Y - 1.2, b.H + 5, 1.9);
        if (_r.Practice <= 2) Hoops(b.X, b.Y + b.D + 2); PracticeHall(b, _r.Practice, "Practice"); _fading = false; if (works != null) Works(b, works.Progress); Glow(b.X + b.W / 2, b.Y + b.D + 1, 1, 75, "#FFBE64", .28);
    }

    /// <summary>The medical center: a brick clinic at first, white with a band of glass a floor higher at each level.</summary>
    private void Medical(Block b)
    {
        var works = _r.WorkOn(FacilityKind.Medical); _fading = _r.Dated.Contains(FacilityKind.Medical); int l = _r.Medical; var (x, y, w, d, h) = (b.X, b.Y, b.W, b.D, b.H); if (works != null) Crane(x + w * .7, y - 1, h + 4.5, 1.9);
        Shade(x, y, w, d, h); Box(x, y, w, d, 0, h, l == 1 ? "#A8806A" : l == 2 ? Cream : "#EEF1F2", l == 1 ? "#77675A" : "#CFD5DA"); int floors = Math.Max(1, l - 1); double step = (h - 1) / floors;
        for (int i = 0; i < floors; i++) { Windows(true, x, y + d, w, .4 + i * step, step * .55, l + 3, l >= 3 ? .86 : .55, i > 0); Windows(false, x + w, y, d, .4 + i * step, step * .55, l + 2, l >= 3 ? .86 : .55, i > 0); }
        Box(x, y, w, d, h, .35, _a, l >= 3 ? "#DFE6EA" : null); Words("Medical", x + w * .62, y + d, h - .42, 9, w * .6, C(l == 1 ? "#F1EBDC" : "#2A2F38"));
        // A plain teal cross on the wall.
        double cx = x + w * .14, z = h - .45; string teal = C("#1E8F8A"); Poly(teal, Ip(cx - .12, y + d, z - .36), Ip(cx + .12, y + d, z - .36), Ip(cx + .12, y + d, z + .36), Ip(cx - .12, y + d, z + .36)); Poly(teal, Ip(cx - .36, y + d, z - .12), Ip(cx + .36, y + d, z - .12), Ip(cx + .36, y + d, z + .12), Ip(cx - .36, y + d, z + .12));
        Box(x + w / 2 - .8, y + d, 1.6, .7, 0, 1, _a); _fading = false; if (works != null) Works(b, works.Progress); Glow(x + w / 2, y + d + 1, .8, 60, "#CFE9FF", .25);
    }

    private void Arena(Block b)
    {
        var works = _r.WorkOn(FacilityKind.Arena); _fading = _r.Dated.Contains(FacilityKind.Arena); if (works != null) Crane(b.X + b.W * .75, b.Y - 1.4, b.H + 4, 2.2);
        Shade(b.X, b.Y, b.W, b.D, b.H); if (_r.Arena <= 3 && !Big(_r)) Barrel(b); else Bowl(b); _fading = false; if (works != null) Works(b with { H = b.H * .7 }, works.Progress); Glow(b.X + b.W / 2, b.Y + b.D, 1, 170, "#FFBE64", .3);
    }

    /// <summary>A bronze ball on a plinth: one for each statue the club has put up (<c>Statues</c>); no man's likeness.</summary>
    private void Statue(double x, double y)
    {
        Box(x, y, 1.1, 1.1, 0, 1, "#CDC1A8", "#E4DCC8"); var p = Ip(x + .55, y + .55, 1); Line(p, new Point(p.X, p.Y - 13), C("#8A6232"), 4); _g.DrawEllipse(Fill(C("#A87A3E")), new Pen(Fill(C("#6E4C24")), 1), new Point(p.X, p.Y - 18), 7, 7); Line(new Point(p.X - 7, p.Y - 18), new Point(p.X + 7, p.Y - 18), C("#6E4C24"), 1);
    }

    /// <summary>The sign at the front of the block: tonight's game, the league the club has just come up to, or whose home this is.</summary>
    private void Sign()
    {
        string home = Short(_r.Club) == _r.Club.City ? $"Home of {_r.Club.City}" : $"Home of the {_r.Club.Name}", text = _r.Tonight && _r.Next is { } g ? $"Tonight  v {Short(g.Opponent)}" : _r.Moved > 0 ? $"Up to {(_r.League.StartsWith("The ", StringComparison.Ordinal) ? "the " + _r.League[4..] : "the " + _r.League)}" : home;
        const double x = 3, y = 49.4, w = 13; foreach (double q in new[] { x + 1, x + w - 1 }) Line(Ip(q, y), Ip(q, y, .6), C("#5A616C"), 4);
        string cloth = _r.Moved > 0 && !_r.Tonight ? "#F2B632" : _a; Box(x, y, w, .3, .5, 1.7, cloth, "#E9E9EA"); Words(text, x + w / 2, y + .3, 1.35, 14, w * .92, C(cloth == _a ? _ink : "#15181E"));
    }
}
