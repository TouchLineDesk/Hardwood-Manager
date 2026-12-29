using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Visual run V14: what the drawn places share (<see cref="CampusPainter"/>, <see cref="BlockPainter"/>; both were one class until a pro club got its own): the view from above, in <see cref="W"/> × <see cref="H"/> units, the shaded blocks, windows,
/// trees, cars, cranes and building works, and the arenas themselves. No people, no real building's likeness.
/// </summary>
public abstract class PlacePainter
{
    public const double W = 1480, H = 690;
    protected const double U = 12.3, OX = 740, OY = 56;
    public static Point Ip(double x, double y, double z = 0) => new(OX + (x - y) * U, OY + (x + y) * U * .5 - z * U);

    /// <summary>A building's ground and its height, in campus units (about four feet each).</summary>
    public readonly record struct Block(double X, double Y, double W, double D, double H)
    {
        public Point[] Outline => new[] { Ip(X, Y + D), Ip(X + W, Y + D), Ip(X + W, Y), Ip(X + W, Y, H), Ip(X, Y, H), Ip(X, Y + D, H) };
        public Point Top => Ip(X + W / 2, Y + D / 2, H);
    }

    protected readonly DrawingContext _g; protected readonly Team _team; protected readonly bool _night, _winter, _fall; protected readonly string _a, _b, _ink;
    /// <summary>Faded paint and tired roofs: the whole campus of a sliding program, or one dated building.</summary>
    protected bool _fading;
    /// <summary>An arena nobody plays in: its glass is dark at night, and no crest is on the roof.</summary>
    protected bool _closed;
    /// <summary>The arena to draw: its level, the short name over the door and the building's own name.</summary>
    protected int _arenaLevel = 1; protected string _school = "", _arenaName = "";
    private readonly Dictionary<string, IBrush> _brushes = new();
    /// <summary>What the older walls are made of (visual run V15: a college coach can choose): the walls, their roofs, and the oldest walls.</summary>
    protected string _brick = Brick, _brickTop = BrickTop, _oldBrick = "#A8583F";
    protected const string Brick = "#B5654A", BrickTop = "#8D4A38", Cream = "#E6DFD0", Stone = "#CDC1A8", StoneTop = "#8F8571", White = "#FFFFFF", Black = "#000000";

    protected PlacePainter(DrawingContext g, Team team, CampusTime time, bool night)
    {
        _g = g; _team = team; _night = night; _winter = time == CampusTime.Winter; _fall = time == CampusTime.Fall;
        _a = team.PrimaryColor; _b = team.SecondaryColor;
        // A white or very pale first colour would vanish on the walls: the second one paints them.
        if (ClubIdentity.Luma(_a) > .85 && ClubIdentity.Luma(_b) < .85) (_a, _b) = (_b, _a);
        _ink = ClubIdentity.Luma(_a) > .6 ? "#15181E" : ClubIdentity.Luma(_b) - ClubIdentity.Luma(_a) > .35 ? _b : White;
    }

    /// <summary>Whether a point of the picture is inside an outline.</summary>
    protected static bool Inside(Point[] q, Point p)
    {
        bool on = false;
        for (int i = 0, j = q.Length - 1; i < q.Length; j = i++) if (q[i].Y > p.Y != q[j].Y > p.Y && p.X < (q[j].X - q[i].X) * (p.Y - q[i].Y) / (q[j].Y - q[i].Y) + q[i].X) on = !on;
        return on;
    }

    // --- brushes and shapes -------------------------------------------------------------------------------------------------------------
    protected static string Mix(string a, string b, double t) => ClubIdentity.Mix(a, b, Math.Clamp(t, 0, 1));
    protected string C(string c, double k = 0)
    {
        if (_fading) c = Mix(c, "#8A8577", .3);
        if (_night) c = Mix(c, "#0C1430", .6);
        return k == 0 ? c : Mix(c, k < 0 ? Black : White, Math.Abs(k));
    }
    protected IBrush Fill(string c) { if (!_brushes.TryGetValue(c, out var b)) _brushes[c] = b = new SolidColorBrush(Color.Parse(c)); return b; }
    protected void Poly(string c, params Point[] p) => Poly(Fill(c), p);
    protected void Poly(IBrush b, params Point[] p)
    {
        var geo = new StreamGeometry();
        using (var x = geo.Open()) { x.BeginFigure(p[0], true); for (int i = 1; i < p.Length; i++) x.LineTo(p[i]); x.EndFigure(true); }
        _g.DrawGeometry(b, null, geo);
    }
    protected void Flat(double x, double y, double w, double d, string c, double z = 0) => Poly(C(c), Ip(x, y, z), Ip(x + w, y, z), Ip(x + w, y + d, z), Ip(x, y + d, z));
    protected void Line(Point a, Point b, string c, double w) => _g.DrawLine(new Pen(Fill(c), w, lineCap: PenLineCap.Round), a, b);
    protected void Shade(double x, double y, double w, double d, double h) =>
        Poly(new SolidColorBrush(Color.Parse("#0A1420"), _night ? .3 : .2), Ip(x, y + d), Ip(x + w, y + d), Ip(x + w + h * .55, y + d + h * .1), Ip(x + w + h * .55, y + h * .1), Ip(x + w, y));
    protected string Snowed(string c) => _winter ? Mix(c, White, .72) : c;
    protected void Box(double x, double y, double w, double d, double z, double h, string c, string? top = null)
    {
        Poly(C(c), Ip(x, y + d, z), Ip(x + w, y + d, z), Ip(x + w, y + d, z + h), Ip(x, y + d, z + h));
        Poly(C(c, -.24), Ip(x + w, y, z), Ip(x + w, y + d, z), Ip(x + w, y + d, z + h), Ip(x + w, y, z + h));
        string t = top ?? Mix(c, White, .22); if (w > 2.5 && h > .6) t = Snowed(t);
        Poly(C(t), Ip(x, y, z + h), Ip(x + w, y, z + h), Ip(x + w, y + d, z + h), Ip(x, y + d, z + h));
    }
    /// <summary>A row of windows on the wall that faces left (<paramref name="left"/>) or right; <paramref name="dark"/> leaves some of them unlit at night.</summary>
    protected void Windows(bool left, double x, double y, double len, double z, double h, int n, double ww = .55, bool dark = false)
    {
        for (int i = 0; i < n; i++)
        {
            double a = (i + .5 - ww / 2) * len / n, b = (i + .5 + ww / 2) * len / n; string c = !_night ? C("#A9C6D6") : dark && (i * 7 + n) % 3 != 0 ? C("#3A4A5C") : "#FFE19A";
            if (left) Poly(c, Ip(x + a, y, z), Ip(x + b, y, z), Ip(x + b, y, z + h), Ip(x + a, y, z + h));
            else Poly(_night ? c : Mix(c, Black, .15), Ip(x, y + a, z), Ip(x, y + b, z), Ip(x, y + b, z + h), Ip(x, y + a, z + h));
        }
    }
    /// <summary>Words on a wall that faces left, no wider than <paramref name="max"/> campus units.</summary>
    protected void Words(string s, double x, double y, double z, double size, double max, string c)
    {
        FormattedText T(double fs) => new(s.ToUpperInvariant(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(MadnessBracketView.Display, FontStyle.Normal, FontWeight.Black), fs, Fill(c));
        var t = T(size); if (t.Width > max * U) t = T(Math.Max(5, size * max * U / t.Width)); var p = Ip(x, y, z);
        using (_g.PushTransform(new Matrix(1, .5, 0, 1, p.X, p.Y))) _g.DrawText(t, new Point(-t.Width / 2, -t.Height / 2));
    }
    protected void Glow(double x, double y, double z, double r, string c, double a)
    {
        if (!_night) return; var k = Color.Parse(c); var p = Ip(x, y, z);
        _g.DrawEllipse(new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb((byte)(255 * a), k.R, k.G, k.B), 0), new GradientStop(Color.FromArgb(0, k.R, k.G, k.B), 1) } }, null, p, r, r);
    }
    protected void Tree(double x, double y, double s = 1)
    {
        var p = Ip(x, y); double r = U * .75 * s;
        _g.DrawEllipse(new SolidColorBrush(Color.Parse("#0A1420"), .18), null, new Point(p.X + r * .5, p.Y + 1), r, r * .45);
        _g.FillRectangle(Fill(C("#6B4A30")), new Rect(p.X - 1.5, p.Y - r * .8, 3, r * .8));
        var (dark, light) = _winter ? ("#C9D4DA", "#EEF3F6") : _fall ? ((int)(x * 3 + y) % 3) switch { 0 => ("#C4622D", "#E08A3C"), 1 => ("#B8862F", "#E0B04A"), _ => ("#A63D2F", "#CC5A3F") } : ("#3F7D4A", "#5A9A5C");
        if (_fading) (dark, light) = (Mix(dark, "#A08A4A", .4), Mix(light, "#A08A4A", .4));
        _g.DrawEllipse(Fill(C(dark)), null, new Point(p.X, p.Y - 1.5 * r), r, r); _g.DrawEllipse(Fill(C(light)), null, new Point(p.X - .25 * r, p.Y - 1.75 * r), r * .62, r * .62);
    }
    protected void Car(double x, double y, string c) { Box(x, y, .85, 1.7, .12, .42, c); Box(x + .1, y + .4, .65, .85, .54, .3, "#33404E", "#C9D6DF"); }
    protected void Crane(double x, double y, double h, double a)
    {
        double dx = Math.Cos(a), dy = Math.Sin(a); string c = C("#F0A020"); var t = Ip(x, y, h); var e = Ip(x + dx * 8, y + dy * 8, h); var m = Ip(x + dx * 6, y + dy * 6, h);
        Line(Ip(x, y), t, c, 5); Line(Ip(x - dx * 3, y - dy * 3, h), e, c, 4); Line(Ip(x, y, h + 1.4), e, c, 1.5); Line(m, new Point(m.X, m.Y + U * 2.4), C("#2A2F38"), 1.5);
        _g.FillRectangle(Fill(C("#8B94A3")), new Rect(m.X - 8, m.Y + U * 2.4, 16, 5));
    }
    /// <summary>A project on a standing building: steel up its two near walls as far as it has got, a fence in the program's colour, and a crane behind.</summary>
    protected void Works(Block b, double p)
    {
        const double o = .7; double x = b.X - o, y = b.Y + b.D + o, x2 = b.X + b.W + o, y1 = b.Y - o, top = 1 + (b.H + .6) * p; string steel = C("#C0392B"), plank = C("#D9A24A");
        for (int i = 0; i <= 6; i++) { double a = x + (x2 - x) * i / 6, c = y1 + (y - y1) * i / 6; Line(Ip(a, y), Ip(a, y, top), steel, 2.2); Line(Ip(x2, c), Ip(x2, c, top), steel, 2.2); }
        for (double z = 1.5; z <= top; z += 1.5) { Line(Ip(x, y, z), Ip(x2, y, z), plank, 2); Line(Ip(x2, y, z), Ip(x2, y1, z), C("#D9A24A", -.2), 2); }
        Poly(C(_a), Ip(x, y), Ip(x2, y), Ip(x2, y, .9), Ip(x, y, .9)); Poly(C(_a, -.2), Ip(x2, y), Ip(x2, y1), Ip(x2, y1, .9), Ip(x2, y, .9));
    }
    protected void Truck(double x, double y)
    {
        Box(x, y, 3, 1.3, .25, 1.5, "#F4F6F7"); Box(x, y, 3, 1.3, 1, .28, "#2F7BBF"); var p = Ip(x + 1, y + .6, 1.8); Line(p, new Point(p.X, p.Y - 12), C("#CFD5DA"), 2); _g.DrawEllipse(Fill(C("#F4F6F7")), new Pen(Fill(C("#AEB6BE")), 1), new Point(p.X + 1, p.Y - 15), 8, 5);
    }

    /// <summary>An outdoor court, 8 by 5.</summary>
    protected void Hoops(double x, double cy)
    {
        Flat(x, cy, 8, 5, "#6F8F86"); var pen = new Pen(Fill(C("#F4F1EA")), 1.5); var q = new[] { Ip(x + .4, cy + .4), Ip(x + 7.6, cy + .4), Ip(x + 7.6, cy + 4.6), Ip(x + .4, cy + 4.6) }; for (int i = 0; i < 4; i++) _g.DrawLine(pen, q[i], q[(i + 1) % 4]); _g.DrawLine(pen, Ip(x + 4, cy + .4), Ip(x + 4, cy + 4.6));
        foreach (double e in new[] { .8, 7.2 }) { var o = Ip(x + e, cy + 2.5); var t = Ip(x + e, cy + 2.5, 2); Line(o, t, C("#E4E7EA"), 1.8); _g.FillRectangle(Fill(C("#F4F1EA")), new Rect(t.X - 6, t.Y - 6, 12, 8)); }
    }

    /// <summary>A practice building at its level, 1 (an old brick gym) to 5 (glass with a second floor).</summary>
    protected void PracticeHall(Block b, int l, string sign)
    {
        var (x, y, w, d, h) = (b.X, b.Y, b.W, b.D, b.H);
        Shade(x, y, w, d, h);
        if (l <= 2) { Box(x, y, w, d, 0, h, l == 1 ? _oldBrick : _brick, l == 1 ? "#77675A" : _a); Windows(true, x, y + d, w, h - 1.2, .7, l == 1 ? 4 : 6, .6); Windows(false, x + w, y, d, h - 1.2, .7, 3, .6); Box(x + w / 2 - .8, y + d, 1.6, .5, 0, 1.6, _brickTop); }
        else
        {
            double wall = h - .7; if (l == 5) wall -= 1; Box(x, y, w, d, 0, wall, l == 3 ? Cream : "#E9ECEE", "#CFD5DA"); Box(x, y, w, d, wall, .7, _a);
            double glass = wall - 1.9; Windows(true, x, y + d, w, .4, glass, l + 3, l == 3 ? .7 : .86); Windows(false, x + w, y, d, .4, glass, l + 1, l == 3 ? .7 : .86); Words(sign, x + w / 2, y + d, wall - .75, 11, w * .9, C(ClubIdentity.Luma(_a) > .6 ? "#2A2F38" : _a));
            if (l == 5) { Box(x + 1.5, y + 1.5, w - 3, d - 3, wall + .7, 1, "#DFE6EA", "#B9C6CD"); Windows(true, x + 1.5, y + d - 1.5, w - 3, wall + .85, .6, 8, .8); }
        }
    }

    /// <summary>Levels 1 to 3: an old field house, one with a new lobby and a fresh roof, and a big one with glass above.</summary>
    /// <summary>A new arena on its way: raw concrete as high as it has got, steel round it, two cranes and the club's fence with the seats it will have.</summary>
    protected void Rising(Block b, double p, int seats, bool shade = true)
    {
        double h = 7.6 * p; Crane(b.X + b.W * .8, b.Y - .8, Math.Min(10, 5 + h * .6), 2.4); if (shade) Shade(b.X, b.Y, b.W, b.D, h);
        Box(b.X + 1.4, b.Y + 1.4, b.W - 2.8, b.D - 2.8, 0, h, "#B7B2A8", "#9C978D"); for (double z = 1.4; z < h; z += 1.4) { Line(Ip(b.X + 1.4, b.Y + b.D - 1.4, z), Ip(b.X + b.W - 1.4, b.Y + b.D - 1.4, z), C("#8F8A80"), 2); Line(Ip(b.X + b.W - 1.4, b.Y + b.D - 1.4, z), Ip(b.X + b.W - 1.4, b.Y + 1.4, z), C("#7F7A70"), 2); }
        // The bowl inside shows from above until the roof is on.
        if (p < .75) { Poly(C("#6E6A62"), Ip(b.X + 4, b.Y + 4, h), Ip(b.X + b.W - 4, b.Y + 4, h), Ip(b.X + b.W - 4, b.Y + b.D - 4, h), Ip(b.X + 4, b.Y + b.D - 4, h)); Poly(C("#8B7355"), Ip(b.X + 6.4, b.Y + 6.4, h), Ip(b.X + b.W - 6.4, b.Y + 6.4, h), Ip(b.X + b.W - 6.4, b.Y + b.D - 6.4, h), Ip(b.X + 6.4, b.Y + b.D - 6.4, h)); }
        // Late on, the club's colours go up along the top.
        if (p >= .6) { double x = b.X + 1.4, y = b.Y + b.D - 1.4, x2 = b.X + b.W - 1.4; Poly(C(_a), Ip(x, y, h - 1), Ip(x2, y, h - 1), Ip(x2, y, h), Ip(x, y, h)); Poly(C(_a, -.2), Ip(x2, y, h - 1), Ip(x2, b.Y + 1.4, h - 1), Ip(x2, b.Y + 1.4, h), Ip(x2, y, h)); }
        Works(b with { H = 7.6, X = b.X + .7, Y = b.Y + .7, W = b.W - 1.4, D = b.D - 1.4 }, p); Words($"New arena  {seats:N0} seats", b.X + b.W / 2, b.Y + b.D, .46, 10, b.W * .8, C(_ink)); Crane(b.X + 2.2, b.Y + b.D + .4, Math.Min(12, 6 + h * .6), -.7);
    }

    protected void Barrel(Block b)
    {
        int l = _arenaLevel; var (x, y, w, d) = (b.X, b.Y, b.W, b.D); double rh = b.H * .42, h = b.H - rh; string wall = l == 1 ? _oldBrick : l == 2 ? _brick : Cream, roof = l == 1 || _fading ? "#77675A" : _a;
        Box(x, y, w, d, 0, h, wall); Windows(true, x, y + d, w, h * .56, h * .26, l == 1 ? 7 : 10, .6); Windows(false, x + w, y, d, h * .56, h * .26, l == 1 ? 5 : 7, .6); if (l == 3) { Windows(true, x, y + d, w, .4, h * .34, 12, .8); Windows(false, x + w, y, d, .4, h * .34, 8, .8); }
        const int seg = 10; (double Y, double Z) P(double a) => (y + d / 2 - Math.Cos(a) * d / 2, h + Math.Sin(a) * rh);
        for (int i = 0; i < seg; i++) { double a0 = Math.PI * i / seg, a1 = Math.PI * (i + 1) / seg; var (y0, z0) = P(a0); var (y1, z1) = P(a1); Poly(C(_winter ? Mix(roof, White, .55) : roof, .2 * Math.Sin((a0 + a1) / 2) - .06 + (i >= seg / 2 ? -.03 : .08)), Ip(x, y0, z0), Ip(x + w, y0, z0), Ip(x + w, y1, z1), Ip(x, y1, z1)); }
        Poly(C(wall, -.2), Enumerable.Range(0, 13).Select(i => { var (yy, z) = P(Math.PI * i / 12); return Ip(x + w, yy, z); }).ToArray());
        if (_fading || l == 1) foreach (double q in new[] { .2, .62 }) { var (ya, za) = P(Math.PI * .72); var (yb, zb) = P(Math.PI * .86); Poly(C(Snowed(l == 1 ? "#8E7D6D" : "#C8BDA6")), Ip(x + w * q, ya, za), Ip(x + w * q + 1.5, ya, za), Ip(x + w * q + 1.5, yb, zb), Ip(x + w * q, yb, zb)); }
        double lw = l == 1 ? 2.8 : w * .5, lh = l == 1 ? 1.9 : h * .8, ld = l == 1 ? .9 : 1.8, lx = x + w / 2 - lw / 2; Box(lx, y + d, lw, ld, 0, lh, l == 1 ? _brickTop : "#E9E2D2", l == 1 ? null : _a); Windows(true, lx, y + d + ld, lw, .15, l == 1 ? 1.3 : lh * .55, l == 1 ? 2 : 6, .8);
        if (l == 1) Words(_school, x + w * .2, y + d, h * .28, 9, w * .34, C(ClubIdentity.Luma(wall) > .6 ? "#2A2F38" : "#F1EBDC")); else Words(_school, x + w / 2, y + d + ld, lh * .8, 13, lw * .92, C(ClubIdentity.Luma(_a) > .6 ? "#2A2F38" : _a));
    }

    /// <summary>Levels 4 and 5 (and a big club's arena at any level: less glass, tired concrete and a flat roof the lower it is): an arena with cut corners; the last one is glass all round, with a second roof and the crest on it.</summary>
    protected void Bowl(Block b)
    {
        bool best = _arenaLevel >= 5; var (ax, ay, aw, ad) = (b.X, b.Y, b.W, b.D); double f = b.H / (best ? 8.9 : 7.8), cut = 5 * aw / 19;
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
        string lit = _night && _closed ? "#2A3550" : _night ? "#FFD98A" : "#9FC3D6"; int l = _arenaLevel; double gz0 = (best ? 1.2 : l == 4 ? 2.6 : l == 3 ? 3.2 : l == 2 ? 3.8 : 4.3) * f, gz1 = 5 * f, band = best ? 7.6 * f : 7 * f;
        Wall(0, 0, gz0, best ? "#D9D2C4" : l >= 3 ? _brick : l == 2 ? "#A98F7C" : "#9B958A"); Wall(0, gz0, gz1, lit, true); Wall(0, gz1, band, _a); Cap(0, band, l <= 2 ? "#A7A79F" : "#C9CED3"); double top = l <= 2 ? band : b.H; if (l <= 2) foreach (var (q, e) in new[] { (.3, .3), (.62, .25), (.4, .6) }) Box(ax + aw * q, ay + ad * e, 1.8, 1.4, band, .7, "#8F938F"); else if (best) { Wall(2.4, band, top, "#ECEFF1"); Cap(2.4, top, "#F4F6F7"); } else { Wall(3, band, top, "#DADFE3"); Cap(3, top, "#E4E8EA"); }
        // The program's own crest, flat on the roof: the player's logo file if he has one, else the game's drawing.
        var c = Ip(ax + aw / 2, ay + ad / 2, top); double r = aw * U * .19; var (img, _) = CourtLogos.For(_team);
        if (!_closed) using (_g.PushTransform(new Matrix(1, .5, -1, .5, c.X, c.Y))) using (_g.PushOpacity(_night ? .6 : 1)) { var box = new Rect(-r, -r, 2 * r, 2 * r); if (img != null) _g.DrawImage(img, CourtLogos.Fit(img, box)); else ClubCrest.Draw(_g, _team, box); }
        Words(_arenaName, ax + aw / 2, ay + ad, (gz1 + band) / 2, 17, aw - 2 * cut - .4, _night ? "#FFF1C4" : C(_ink));
        for (int i = 0; i < 3 && best && !_closed; i++) { double x = ax + cut + 1 + i * (aw - 2 * cut - 2) / 2; Line(Ip(x, ay + ad + 1), Ip(x, ay + ad + 1, 4.4), C("#C9CED3"), 2); Poly(C(_b), Ip(x, ay + ad + 1, 4.4), Ip(x + 1.2, ay + ad + 1, 4.1), Ip(x, ay + ad + 1, 3.3)); }
    }
}
