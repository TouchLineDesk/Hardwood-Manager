using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Controls;

/// <summary>A place on the campus that can be picked.</summary>
public enum CampusSpot { Arena, Practice, Center }

/// <summary>
/// Visual run V12 (`danny-campus-dec24`): draws a <see cref="CampusRead"/> from above, in <see cref="W"/> × <see cref="H"/> units: flat shaded blocks in the program's colours, no people, no real building's likeness. A building's shape is its
/// level, the arena's size its seats. The same read draws the same picture (the cars' places and colours come from <see cref="StudioScene.Rnd"/>, not from a game stream).
/// </summary>
public sealed class CampusPainter
{
    public const double W = 1480, H = 690;
    private const double U = 12.3, OX = 740, OY = 56;
    public static Point Ip(double x, double y, double z = 0) => new(OX + (x - y) * U, OY + (x + y) * U * .5 - z * U);

    /// <summary>A building's ground and its height, in campus units (about four feet each).</summary>
    public readonly record struct Block(double X, double Y, double W, double D, double H)
    {
        public Point[] Outline => new[] { Ip(X, Y + D), Ip(X + W, Y + D), Ip(X + W, Y), Ip(X + W, Y, H), Ip(X, Y, H), Ip(X, Y + D, H) };
        public Point Top => Ip(X + W / 2, Y + D / 2, H);
    }

    /// <summary>The ground a building stands on at its level (the arena's by its seats too).</summary>
    public static Block BlockOf(CampusRead r, CampusSpot spot)
    {
        if (spot == CampusSpot.Arena)
        {
            double k = ArenaHall.SizeOf(r.Seats) switch { HallSize.Gym => .78, HallSize.Hall => .88, _ => 1 };
            var (w, d, h) = r.Arena switch { 1 => (13.5, 10.5, 5.6), 2 => (15.0, 11.5, 6.6), 3 => (17.0, 13.0, 8.0), 4 => (18.0, 16.0, 7.8), _ => (19.0, 17.0, 8.9) };
            w *= k; d *= k; h *= .5 + k / 2; return new(14.5 - w / 2, 36.5 - d / 2, w, d, h);
        }
        if (spot == CampusSpot.Practice) { var (w, d, h) = r.Gym switch { 1 => (6.0, 5.0, 2.8), 2 => (7.5, 6.0, 3.5), 3 => (9.0, 7.5, 4.6), 4 => (10.0, 9.0, 5.4), _ => (11.0, 10.0, 6.6) }; return new(37, 8, w, d, h); }
        return new(37, 26.6, 7.5, 6, r.Center == 0 ? 1 : 1.1 + 1.5 * r.Center);
    }

    /// <summary>The building under a point of the picture (the nearest one first), or null.</summary>
    public static CampusSpot? At(CampusRead r, Point p)
    {
        foreach (var s in new[] { CampusSpot.Arena, CampusSpot.Center, CampusSpot.Practice }) if (Inside(BlockOf(r, s).Outline, p)) return s;
        return null;
    }
    private static bool Inside(Point[] q, Point p)
    {
        bool on = false;
        for (int i = 0, j = q.Length - 1; i < q.Length; j = i++) if (q[i].Y > p.Y != q[j].Y > p.Y && p.X < (q[j].X - q[i].X) * (p.Y - q[i].Y) / (q[j].Y - q[i].Y) + q[i].X) on = !on;
        return on;
    }

    private readonly DrawingContext _g; private readonly CampusRead _r; private readonly bool _night, _winter, _fall; private readonly string _a, _b, _ink;
    private readonly Dictionary<string, IBrush> _brushes = new();
    private const string Brick = "#B5654A", BrickTop = "#8D4A38", Cream = "#E6DFD0", Stone = "#CDC1A8", StoneTop = "#8F8571", White = "#FFFFFF", Black = "#000000";

    private CampusPainter(DrawingContext g, CampusRead r, bool night)
    {
        _g = g; _r = r; _night = night; _winter = r.Time == CampusTime.Winter; _fall = r.Time == CampusTime.Fall;
        _a = r.Program.PrimaryColor; _b = r.Program.SecondaryColor;
        // A white or very pale first colour would vanish on the walls: the second one paints them.
        if (ClubIdentity.Luma(_a) > .85 && ClubIdentity.Luma(_b) < .85) (_a, _b) = (_b, _a);
        _ink = ClubIdentity.Luma(_a) > .6 ? "#15181E" : ClubIdentity.Luma(_b) - ClubIdentity.Luma(_a) > .35 ? _b : White;
    }

    public static void Paint(DrawingContext g, CampusRead r, bool night) => new CampusPainter(g, r, night).All();

    // --- brushes and shapes -------------------------------------------------------------------------------------------------------------
    private static string Mix(string a, string b, double t) => ClubIdentity.Mix(a, b, Math.Clamp(t, 0, 1));
    private string C(string c, double k = 0)
    {
        if (_r.Fading) c = Mix(c, "#8A8577", .3);
        if (_night) c = Mix(c, "#0C1430", .6);
        return k == 0 ? c : Mix(c, k < 0 ? Black : White, Math.Abs(k));
    }
    private IBrush Fill(string c) { if (!_brushes.TryGetValue(c, out var b)) _brushes[c] = b = new SolidColorBrush(Color.Parse(c)); return b; }
    private void Poly(string c, params Point[] p) => Poly(Fill(c), p);
    private void Poly(IBrush b, params Point[] p)
    {
        var geo = new StreamGeometry();
        using (var x = geo.Open()) { x.BeginFigure(p[0], true); for (int i = 1; i < p.Length; i++) x.LineTo(p[i]); x.EndFigure(true); }
        _g.DrawGeometry(b, null, geo);
    }
    private void Flat(double x, double y, double w, double d, string c, double z = 0) => Poly(C(c), Ip(x, y, z), Ip(x + w, y, z), Ip(x + w, y + d, z), Ip(x, y + d, z));
    private void Line(Point a, Point b, string c, double w) => _g.DrawLine(new Pen(Fill(c), w, lineCap: PenLineCap.Round), a, b);
    private void Shade(double x, double y, double w, double d, double h) =>
        Poly(new SolidColorBrush(Color.Parse("#0A1420"), _night ? .3 : .2), Ip(x, y + d), Ip(x + w, y + d), Ip(x + w + h * .55, y + d + h * .1), Ip(x + w + h * .55, y + h * .1), Ip(x + w, y));
    private string Snowed(string c) => _winter ? Mix(c, White, .72) : c;
    private void Box(double x, double y, double w, double d, double z, double h, string c, string? top = null)
    {
        Poly(C(c), Ip(x, y + d, z), Ip(x + w, y + d, z), Ip(x + w, y + d, z + h), Ip(x, y + d, z + h));
        Poly(C(c, -.24), Ip(x + w, y, z), Ip(x + w, y + d, z), Ip(x + w, y + d, z + h), Ip(x + w, y, z + h));
        string t = top ?? Mix(c, White, .22); if (w > 2.5 && h > .6) t = Snowed(t);
        Poly(C(t), Ip(x, y, z + h), Ip(x + w, y, z + h), Ip(x + w, y + d, z + h), Ip(x, y + d, z + h));
    }
    /// <summary>A row of windows on the wall that faces left (<paramref name="left"/>) or right; <paramref name="dark"/> leaves some of them unlit at night.</summary>
    private void Windows(bool left, double x, double y, double len, double z, double h, int n, double ww = .55, bool dark = false)
    {
        for (int i = 0; i < n; i++)
        {
            double a = (i + .5 - ww / 2) * len / n, b = (i + .5 + ww / 2) * len / n; string c = !_night ? C("#A9C6D6") : dark && (i * 7 + n) % 3 != 0 ? C("#3A4A5C") : "#FFE19A";
            if (left) Poly(c, Ip(x + a, y, z), Ip(x + b, y, z), Ip(x + b, y, z + h), Ip(x + a, y, z + h));
            else Poly(_night ? c : Mix(c, Black, .15), Ip(x, y + a, z), Ip(x, y + b, z), Ip(x, y + b, z + h), Ip(x, y + a, z + h));
        }
    }
    /// <summary>Words on a wall that faces left, no wider than <paramref name="max"/> campus units.</summary>
    private void Words(string s, double x, double y, double z, double size, double max, string c)
    {
        FormattedText T(double fs) => new(s.ToUpperInvariant(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(MadnessBracketView.Display, FontStyle.Normal, FontWeight.Black), fs, Fill(c));
        var t = T(size); if (t.Width > max * U) t = T(Math.Max(5, size * max * U / t.Width)); var p = Ip(x, y, z);
        using (_g.PushTransform(new Matrix(1, .5, 0, 1, p.X, p.Y))) _g.DrawText(t, new Point(-t.Width / 2, -t.Height / 2));
    }
    private void Glow(double x, double y, double z, double r, string c, double a)
    {
        if (!_night) return; var k = Color.Parse(c); var p = Ip(x, y, z);
        _g.DrawEllipse(new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb((byte)(255 * a), k.R, k.G, k.B), 0), new GradientStop(Color.FromArgb(0, k.R, k.G, k.B), 1) } }, null, p, r, r);
    }
    private void Tree(double x, double y, double s = 1)
    {
        var p = Ip(x, y); double r = U * .75 * s;
        _g.DrawEllipse(new SolidColorBrush(Color.Parse("#0A1420"), .18), null, new Point(p.X + r * .5, p.Y + 1), r, r * .45);
        _g.FillRectangle(Fill(C("#6B4A30")), new Rect(p.X - 1.5, p.Y - r * .8, 3, r * .8));
        var (dark, light) = _winter ? ("#C9D4DA", "#EEF3F6") : _fall ? ((int)(x * 3 + y) % 3) switch { 0 => ("#C4622D", "#E08A3C"), 1 => ("#B8862F", "#E0B04A"), _ => ("#A63D2F", "#CC5A3F") } : ("#3F7D4A", "#5A9A5C");
        if (_r.Fading) (dark, light) = (Mix(dark, "#A08A4A", .4), Mix(light, "#A08A4A", .4));
        _g.DrawEllipse(Fill(C(dark)), null, new Point(p.X, p.Y - 1.5 * r), r, r); _g.DrawEllipse(Fill(C(light)), null, new Point(p.X - .25 * r, p.Y - 1.75 * r), r * .62, r * .62);
    }
    private void Car(double x, double y, string c) { Box(x, y, .85, 1.7, .12, .42, c); Box(x + .1, y + .4, .65, .85, .54, .3, "#33404E", "#C9D6DF"); }
    private void Crane(double x, double y, double h, double a)
    {
        double dx = Math.Cos(a), dy = Math.Sin(a); string c = C("#F0A020"); var t = Ip(x, y, h); var e = Ip(x + dx * 8, y + dy * 8, h); var m = Ip(x + dx * 6, y + dy * 6, h);
        Line(Ip(x, y), t, c, 5); Line(Ip(x - dx * 3, y - dy * 3, h), e, c, 4); Line(Ip(x, y, h + 1.4), e, c, 1.5); Line(m, new Point(m.X, m.Y + U * 2.4), C("#2A2F38"), 1.5);
        _g.FillRectangle(Fill(C("#8B94A3")), new Rect(m.X - 8, m.Y + U * 2.4, 16, 5));
    }
    /// <summary>A project on a standing building: steel up its two near walls as far as it has got, a fence in the program's colour, and a crane behind.</summary>
    private void Works(Block b, double p)
    {
        const double o = .7; double x = b.X - o, y = b.Y + b.D + o, x2 = b.X + b.W + o, y1 = b.Y - o, top = 1 + (b.H + .6) * p; string steel = C("#C0392B"), plank = C("#D9A24A");
        for (int i = 0; i <= 6; i++) { double a = x + (x2 - x) * i / 6, c = y1 + (y - y1) * i / 6; Line(Ip(a, y), Ip(a, y, top), steel, 2.2); Line(Ip(x2, c), Ip(x2, c, top), steel, 2.2); }
        for (double z = 1.5; z <= top; z += 1.5) { Line(Ip(x, y, z), Ip(x2, y, z), plank, 2); Line(Ip(x2, y, z), Ip(x2, y1, z), C("#D9A24A", -.2), 2); }
        Poly(C(_a), Ip(x, y), Ip(x2, y), Ip(x2, y, .9), Ip(x, y, .9)); Poly(C(_a, -.2), Ip(x2, y), Ip(x2, y1), Ip(x2, y1, .9), Ip(x2, y, .9));
    }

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

        var arena = BlockOf(_r, CampusSpot.Arena); var gym = BlockOf(_r, CampusSpot.Practice); var center = BlockOf(_r, CampusSpot.Center);
        // The arena's own ground: a plaza to the road, and the lot the trucks use.
        Flat(3, 26.6, 23, 20.2, "#CFC7B4"); Flat(26, 34, 6.4, 3, "#CFC7B4"); Flat(26.6, 26.8, 5, 6.4, "#8B929B");
        Flat(36.5, 36, 13, 13.5, "#6A727D"); for (int i = 0; i < 4; i++) for (int j = 0; j <= 9; j++) Flat(37.2 + j * 1.3, 36.6 + i * 3.3, .08, 2.1, "#C9CED5");
        var all = new List<(double Depth, Action Draw)>(); void Add(double depth, Action a) => all.Add((depth, a));

        Add(14, OldMain); Add(23, () => { Shade(14, 1.5, 9, 4.5, 4); Box(14, 1.5, 9, 4.5, 0, 3.2, "#C98F63", BrickTop); Windows(true, 14, 6, 9, 1, 1.2, 8, .5, true); Windows(false, 23, 1.5, 4.5, 1, 1.2, 3, .5, true); });
        Add(29.5, Library); Add(39.5, () => Fountain(27.4, 9.6)); Add(gym.X + gym.Y + 9.5, () => Practice(gym)); Add(center.X + center.Y + 6.7, () => Center(center)); Add(arena.X + arena.Y + 19, () => Arena(arena));
        if (n ? _r.Tents : _r.Camping) for (int i = 0; i < 10; i++) { double x = 7 + i % 5 * 2.4 + i / 5 * 1.1, y = 46.6 + i / 5 * 1.7; int k = i; Add(x + y + 1, () => Tent(x, y, new[] { _a, _b, "#F3EFE4" }[k % 3])); }
        for (int i = 0; i < _r.Trucks && (n || _r.Tonight); i++) { double y = 27.3 + i * 1.95; Add(27 + y + 3, () => Truck(27.4, y)); }
        // Cars: as many as the crowd brings; a few by day.
        for (int i = 0; i < 36; i++) if (StudioScene.Rnd(i + 11) < (n ? fill : fill * .45)) { double x = 37.45 + i % 9 * 1.3, y = 36.8 + i / 9 * 3.3; string c = new[] { "#E9E9EA", "#8C2434", "#39506E", "#B9BFC6", "#2F343C", "#D8A93A" }[(int)(StudioScene.Rnd(i + 71) * 6)]; Add(x + y + 1, () => Car(x, y, c)); }
        foreach (var (x, y, s) in Trees) Add(x + y, () => Tree(x, y, s));
        foreach (var d in all.OrderBy(d => d.Depth)) d.Draw();
        if (n) foreach (var (x, y) in new[] { (36.0, 36.0), (49, 36), (36, 49), (31.6, 21.6), (15, 21.8), (31.8, 38.4), (3.0, 47.4), (26.0, 47.4) }) { Line(Ip(x, y), Ip(x, y, 3.4), "#39435C", 2.5); Glow(x, y, 3.4, 26, "#FFECBE", .8); Glow(x, y, 0, 60, "#FFCD82", .22); }
    }

    private static readonly (double X, double Y, double S)[] Trees =
    {
        (1, 12, 1), (3, 15, 1.1), (6, 13.5, .9), (4, 19, 1), (7.5, 18, 1.1), (12.6, 8, 1), (13.5, 18.5, .9), (17, 19, 1.1), (21, 18.3, 1), (24, 19.6, .9), (25.5, 3, 1.1), (30.8, 2, 1), (30.5, 5.6, .9), (30.6, 14, 1), (30.4, 19, 1), (36, 2, 1.1), (40, 3.5, 1),
        (45, 2, 1.1), (49, 5, 1), (49.4, 11, 1), (35.9, 21.6, .9), (46.4, 19.8, .9), (48.4, 20.8, 1), (1, 26.5, 1), (1, 31, .9), (1.2, 36, 1), (1, 41, 1.1), (2, 48.6, 1), (28, 40, 1), (30.4, 42.4, 1), (28.4, 45.4, 1.1), (30.6, 48, 1), (24, 49, 1), (47, 27.6, 1), (48.6, 31, 1.1), (46.8, 33.6, .9),
    };

    private void OldMain()
    {
        Shade(2, 3, 8, 5, 5); Box(2, 3, 8, 5, 0, 4.2, Brick, BrickTop); foreach (double z in new[] { .8, 2.5 }) { Windows(true, 2, 8, 8, z, 1.1, 7, .5, true); Windows(false, 10, 3, 5, z, 1.1, 4, .5, true); }
        Box(5, 4.5, 2, 2, 4.2, 4, Mix(Brick, White, .12), BrickTop); var c = Ip(6, 6.5, 7); _g.DrawEllipse(Fill(_night ? "#FFF3C9" : C("#F6F1E2")), null, c, 7, 8); Line(c, new Point(c.X, c.Y - 5), "#2A2F38", 1.5); Line(c, new Point(c.X + 3.5, c.Y + 1.5), "#2A2F38", 1.5);
    }
    private void Library()
    {
        const double x = 13, y = 9.2, w = 10, d = 5; Shade(x, y, w, d, 4); Box(x, y, w, d, 0, 3.6, Stone, StoneTop); Windows(false, x + w, y, d, .8, 2, 4, .4, true); Box(x + 2.4, y + d, 5.2, .9, 0, .4, "#E4DCC8"); Windows(true, x, y + d, 2.4, .8, 2, 2, .4, true); Windows(true, x + 7.6, y + d, 2.4, .8, 2, 2, .4, true);
        Poly(C("#5E5646"), Ip(x + 2.6, y + d, .4), Ip(x + 7.4, y + d, .4), Ip(x + 7.4, y + d, 3), Ip(x + 2.6, y + d, 3));
        for (int i = 0; i < 6; i++) Box(x + 2.6 + i * .9, y + d + .4, .28, .28, .4, 2.6, "#F1EBDC"); Box(x + 2.4, y + d, 5.2, .9, 3, .5, "#F1EBDC"); Poly(C(Snowed("#E4DCC8")), Ip(x + 2.4, y + d + .9, 3.5), Ip(x + 7.6, y + d + .9, 3.5), Ip(x + 5, y + d + .9, 4.7));
    }
    private void Fountain(double x, double y)
    {
        Flat(x - 2.1, y - 2.1, 4.2, 4.2, "#DCCFAE"); var p = Ip(x, y);
        foreach (var (a, c) in new[] { (1.5, "#C9CED3"), (1.2, _winter ? "#DFEAF0" : _r.Fading ? "#9FA89A" : "#6FB6D6") }) _g.DrawEllipse(Fill(C(c)), null, new Point(p.X, p.Y - 3), a * U * 1.1, a * U * .55);
        if (!_winter && !_r.Fading) foreach (int d in new[] { -9, -4, 4, 9 })
        {
            var geo = new StreamGeometry(); using (var q = geo.Open()) { q.BeginFigure(new Point(p.X, p.Y - 20), false); q.QuadraticBezierTo(new Point(p.X + d * .7, p.Y - 28), new Point(p.X + d, p.Y - 4)); q.EndFigure(false); }
            _g.DrawGeometry(null, new Pen(Fill(_night ? "#BFE3F5" : White), 2), geo);
        }
        Glow(x, y, .4, 34, "#96D2FF", .4);
    }
    private void Tent(double x, double y, string c)
    {
        Poly(C(c), Ip(x, y + 1.3), Ip(x + 1.3, y + 1.3), Ip(x + .65, y + 1.3, 1.2)); Poly(C(c, -.2), Ip(x + 1.3, y + 1.3), Ip(x + 1.3, y), Ip(x + .65, y, 1.2), Ip(x + .65, y + 1.3, 1.2)); Glow(x + .65, y + .8, .3, 12, "#FFBE64", .5);
    }
    private void Truck(double x, double y)
    {
        Box(x, y, 3, 1.3, .25, 1.5, "#F4F6F7"); Box(x, y, 3, 1.3, 1, .28, "#2F7BBF"); var p = Ip(x + 1, y + .6, 1.8); Line(p, new Point(p.X, p.Y - 12), C("#CFD5DA"), 2); _g.DrawEllipse(Fill(C("#F4F6F7")), new Pen(Fill(C("#AEB6BE")), 1), new Point(p.X + 1, p.Y - 15), 8, 5);
    }

    private void Practice(Block b)
    {
        int l = _r.Gym; var (x, y, w, d, h) = (b.X, b.Y, b.W, b.D, b.H); bool works = _r.Pending == FacilityKind.Practice; if (works) Crane(x + w * .7, y - 1.2, h + 5, 1.9);
        // Two levels share the campus with the outdoor court; a real practice centre has its own.
        if (l <= 2)
        {
            double cy = y + d + 2; Flat(x, cy, 8, 5, "#6F8F86"); var pen = new Pen(Fill(C("#F4F1EA")), 1.5); var q = new[] { Ip(x + .4, cy + .4), Ip(x + 7.6, cy + .4), Ip(x + 7.6, cy + 4.6), Ip(x + .4, cy + 4.6) }; for (int i = 0; i < 4; i++) _g.DrawLine(pen, q[i], q[(i + 1) % 4]); _g.DrawLine(pen, Ip(x + 4, cy + .4), Ip(x + 4, cy + 4.6));
            foreach (double e in new[] { .8, 7.2 }) { var o = Ip(x + e, cy + 2.5); var t = Ip(x + e, cy + 2.5, 2); Line(o, t, C("#E4E7EA"), 1.8); _g.FillRectangle(Fill(C("#F4F1EA")), new Rect(t.X - 6, t.Y - 6, 12, 8)); }
        }
        Shade(x, y, w, d, h);
        if (l <= 2) { Box(x, y, w, d, 0, h, l == 1 ? "#A8583F" : Brick, l == 1 ? "#77675A" : _a); Windows(true, x, y + d, w, h - 1.2, .7, l == 1 ? 4 : 6, .6); Windows(false, x + w, y, d, h - 1.2, .7, 3, .6); Box(x + w / 2 - .8, y + d, 1.6, .5, 0, 1.6, BrickTop); }
        else
        {
            double wall = h - .7; if (l == 5) wall -= 1; Box(x, y, w, d, 0, wall, l == 3 ? Cream : "#E9ECEE", "#CFD5DA"); Box(x, y, w, d, wall, .7, _a);
            double glass = wall - 1.9; Windows(true, x, y + d, w, .4, glass, l + 3, l == 3 ? .7 : .86); Windows(false, x + w, y, d, .4, glass, l + 1, l == 3 ? .7 : .86); Words("Practice gym", x + w / 2, y + d, wall - .75, 11, w * .9, C(ClubIdentity.Luma(_a) > .6 ? "#2A2F38" : _a));
            if (l == 5) { Box(x + 1.5, y + 1.5, w - 3, d - 3, wall + .7, 1, "#DFE6EA", "#B9C6CD"); Windows(true, x + 1.5, y + d - 1.5, w - 3, wall + .85, .6, 8, .8); }
        }
        if (works) Works(b, _r.Progress); Glow(x + w / 2, y + d + 1, 1, 75, "#FFBE64", .28);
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

    /// <summary>Levels 1 to 3: an old field house, one with a new lobby and a fresh roof, and a big one with glass above.</summary>
    private void Barrel(Block b)
    {
        int l = _r.Arena; var (x, y, w, d) = (b.X, b.Y, b.W, b.D); double rh = b.H * .42, h = b.H - rh; string wall = l == 1 ? "#A8583F" : l == 2 ? Brick : Cream, roof = l == 1 || _r.Fading ? "#77675A" : _a;
        Box(x, y, w, d, 0, h, wall); Windows(true, x, y + d, w, h * .56, h * .26, l == 1 ? 7 : 10, .6); Windows(false, x + w, y, d, h * .56, h * .26, l == 1 ? 5 : 7, .6); if (l == 3) { Windows(true, x, y + d, w, .4, h * .34, 12, .8); Windows(false, x + w, y, d, .4, h * .34, 8, .8); }
        const int seg = 10; (double Y, double Z) P(double a) => (y + d / 2 - Math.Cos(a) * d / 2, h + Math.Sin(a) * rh);
        for (int i = 0; i < seg; i++) { double a0 = Math.PI * i / seg, a1 = Math.PI * (i + 1) / seg; var (y0, z0) = P(a0); var (y1, z1) = P(a1); Poly(C(_winter ? Mix(roof, White, .55) : roof, .2 * Math.Sin((a0 + a1) / 2) - .06 + (i >= seg / 2 ? -.03 : .08)), Ip(x, y0, z0), Ip(x + w, y0, z0), Ip(x + w, y1, z1), Ip(x, y1, z1)); }
        Poly(C(wall, -.2), Enumerable.Range(0, 13).Select(i => { var (yy, z) = P(Math.PI * i / 12); return Ip(x + w, yy, z); }).ToArray());
        if (_r.Fading || l == 1) foreach (double q in new[] { .2, .62 }) { var (ya, za) = P(Math.PI * .72); var (yb, zb) = P(Math.PI * .86); Poly(C(Snowed(l == 1 ? "#8E7D6D" : "#C8BDA6")), Ip(x + w * q, ya, za), Ip(x + w * q + 1.5, ya, za), Ip(x + w * q + 1.5, yb, zb), Ip(x + w * q, yb, zb)); }
        double lw = l == 1 ? 2.8 : w * .5, lh = l == 1 ? 1.9 : h * .8, ld = l == 1 ? .9 : 1.8, lx = x + w / 2 - lw / 2; Box(lx, y + d, lw, ld, 0, lh, l == 1 ? BrickTop : "#E9E2D2", l == 1 ? null : _a); Windows(true, lx, y + d + ld, lw, .15, l == 1 ? 1.3 : lh * .55, l == 1 ? 2 : 6, .8);
        if (l == 1) Words(_r.School, x + w * .2, y + d, h * .28, 9, w * .34, C("#F1EBDC")); else Words(_r.School, x + w / 2, y + d + ld, lh * .8, 13, lw * .92, C(ClubIdentity.Luma(_a) > .6 ? "#2A2F38" : _a));
    }

    /// <summary>Levels 4 and 5: an arena with cut corners; the last one is glass all round, with a second roof and the crest on it.</summary>
    private void Bowl(Block b)
    {
        bool best = _r.Arena >= 5; var (ax, ay, aw, ad) = (b.X, b.Y, b.W, b.D); double f = b.H / (best ? 8.9 : 7.8), cut = 5 * aw / 19;
        (double X, double Y)[] Oct(double i) { double k = cut, x0 = ax + i, y0 = ay + i, x1 = ax + aw - i, y1 = ay + ad - i; return new[] { (x0 + k, y0), (x1 - k, y0), (x1, y0 + k), (x1, y1 - k), (x1 - k, y1), (x0 + k, y1), (x0, y1 - k), (x0, y0 + k) }; }
        void Wall(double i, double z0, double z1, string c, bool glass = false)
        {
            var q = Oct(i);
            foreach (var (m, n, s) in new[] { (2, 1, -.3), (3, 2, -.24), (4, 3, -.1), (5, 4, 0.0), (6, 5, .08) })
            {
                var A = q[m]; var B = q[n]; Poly(glass && _night ? Mix(c, Black, Math.Max(0, -s) * .6) : C(c, s), Ip(A.X, A.Y, z0), Ip(B.X, B.Y, z0), Ip(B.X, B.Y, z1), Ip(A.X, A.Y, z1)); if (!glass) continue;
                int bars = (int)Math.Round(Math.Sqrt(Math.Pow(A.X - B.X, 2) + Math.Pow(A.Y - B.Y, 2)) * .8); for (int j = 0; j <= bars; j++) { double x = A.X + (B.X - A.X) * j / bars, y = A.Y + (B.Y - A.Y) * j / bars; Line(Ip(x, y, z0), Ip(x, y, z1), C("#DFE3E6"), best ? 2 : 3.5); }
            }
        }
        void Cap(double i, double z, string c) => Poly(C(Snowed(c)), Oct(i).Select(q => Ip(q.X, q.Y, z)).ToArray());
        string lit = _night ? "#FFD98A" : "#9FC3D6"; double gz0 = best ? 1.2 * f : 2.6 * f, gz1 = 5 * f, band = best ? 7.6 * f : 7 * f;
        Wall(0, 0, gz0, best ? "#D9D2C4" : Brick); Wall(0, gz0, gz1, lit, true); Wall(0, gz1, band, _a); Cap(0, band, "#C9CED3"); double top = b.H; if (best) { Wall(2.4, band, top, "#ECEFF1"); Cap(2.4, top, "#F4F6F7"); } else { Wall(3, band, top, "#DADFE3"); Cap(3, top, "#E4E8EA"); }
        // The program's own crest, flat on the roof: the player's logo file if he has one, else the game's drawing.
        var c = Ip(ax + aw / 2, ay + ad / 2, top); double r = aw * U * .19; var (img, _) = CourtLogos.For(_r.Program);
        using (_g.PushTransform(new Matrix(1, .5, -1, .5, c.X, c.Y))) using (_g.PushOpacity(_night ? .6 : 1)) { var box = new Rect(-r, -r, 2 * r, 2 * r); if (img != null) _g.DrawImage(img, CourtLogos.Fit(img, box)); else ClubCrest.Draw(_g, _r.Program, box); }
        Words(_r.ArenaName, ax + aw / 2, ay + ad, (gz1 + band) / 2, 17, aw - 2 * cut - .4, _night ? "#FFF1C4" : C(_ink));
        for (int i = 0; i < 3 && best; i++) { double x = ax + cut + 1 + i * (aw - 2 * cut - 2) / 2; Line(Ip(x, ay + ad + 1), Ip(x, ay + ad + 1, 4.4), C("#C9CED3"), 2); Poly(C(_b), Ip(x, ay + ad + 1, 4.4), Ip(x + 1.2, ay + ad + 1, 4.1), Ip(x, ay + ad + 1, 3.3)); }
    }
}
