using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

public enum PixelLines { College, Nba, Fiba }

/// <summary>Everything about the building that stays the same all night.</summary>
/// <param name="Wood">The floor's middle tone; <paramref name="Inner"/> the wood inside the arcs when it is another (null: the same).</param>
/// <param name="Lane">The painted lane, or null: bare wood.</param>
/// <param name="Mark">The club's mark for half court (clear where there is none), or null: <paramref name="CentreText"/> is lettered instead.</param>
/// <param name="AwayFans">The visitors' colour in the stands, or null: none of note.</param>
public sealed record PixelHouse(uint Paint, uint Trim, uint Lettering, uint Wood, uint? Inner, uint? Lane, uint Crowd, uint? AwayFans, double Full, string Left, string Right, string Side, string Table, string Code,
    string CentreText, uint CentreInk, PixelCanvas? Mark, PixelLines Lines, uint HomeKit, uint AwayKit, int Seed);

/// <summary>
/// Visual run V1 (Danny's Dec 27 samples): the building in pixels, painted once a game: a bright floor, the club's mark at half court, its name down each baseline, and dark stands with people in
/// chairs on all four sides. The floor is 6 pixels a foot across and 4 down, as if seen from high in the stands.
/// </summary>
public sealed class PixelArena
{
    public const int W = 1000, H = 484, X0 = 218, Y0 = 134, FootX = 6, FootY = 4, CourtW = 94 * FootX, CourtH = 50 * FootY;
    /// <summary>The rim's height, and how far out the painted apron goes past each baseline and sideline (art pixels).</summary>
    public const int Rim = 41, ApronX = 36, ApronY = 11;
    public static double Sx(double feet) => X0 + feet * FootX;
    public static double Sy(double feet) => Y0 + feet * FootY;

    public PixelHouse House { get; }
    public PixelCanvas Still { get; } = new(W, H);
    public List<PixelFan> Fans { get; } = new();
    /// <summary>Where a row's people are drawn before the floor's (true) or over it (the near side).</summary>
    public const int NearRow = 100;

    private static readonly uint Dark = Hex("#0E0C18"), Concrete = Hex("#1B1930"), Step = Hex("#2C2A48"), SeatBlue = Hex("#343A63"), Rail = Hex("#54597F");

    public PixelArena(PixelHouse h) { House = h; Paint(); Seats(); }

    private int Roll(int i, int n) { unchecked { uint x = (uint)(House.Seed * 7919 + i) * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return (int)(x % (uint)n); } }

    private static bool InThree(double fx, double fy, double r, double corner)
    {
        double ex = Math.Min(fx, 94 - fx), dy = Math.Abs(fy - 25), straight = Math.Sqrt(Math.Max(0, r * r - corner * corner));
        return ex <= 5.25 + straight ? dy <= corner : (ex - 5.25) * (ex - 5.25) + dy * dy <= r * r;
    }
    private (double R, double Corner) Three => House.Lines switch { PixelLines.College => (22.146, 21.65), PixelLines.Fiba => (22.15, 21.65), _ => (23.75, 22) };

    private void Paint()
    {
        var c = Still; var h = House;
        c.Rect(0, 0, W, H, Dark);
        // The bowl's floor round the court.
        for (int y = 96; y < Y0 + CourtH + 60; y++) for (int x = 60; x < W - 60; x++) if ((x / 9 + y / 7) % 2 == 0) c.Set(x, y, Hex("#110F1E"));
        // The apron, in the club's paint.
        int ax = X0 - ApronX, ay = Y0 - ApronY, aw = CourtW + 2 * ApronX, ah = CourtH + 2 * ApronY;
        c.Rect(ax - 2, ay - 2, aw + 4, ah + 4, Dark); c.Rect(ax, ay, aw, ah, h.Paint);
        for (int y = ay; y < ay + ah; y += 3) for (int x = ax; x < ax + aw; x++) c.Dim(x, y, 0.95);
        c.Frame(ax, ay, aw, ah, Mix(h.Paint, h.Trim, 0.7));
        // The maple: boards along the floor, each a slightly different tone, darker at the joints.
        var (r, corner) = Three;
        for (int y = 0; y < CourtH; y++)
            for (int x = 0; x < CourtW; x++)
            {
                double fx = x / (double)FootX, fy = y / (double)FootY;
                uint wood = h.Inner is { } inner && InThree(fx, fy, r, corner) ? inner : h.Wood;
                int row = y / 5, off = row * 37 % 71, board = (x + off) / 71;
                double k = 0.97 + 0.025 * (((board * 7 + row * 3) % 5) - 1);
                if (y % 5 == 4) k -= 0.055; else if ((x + off) % 71 == 0) k -= 0.09; else if ((x * 13 + row * 31) % 53 == 0) k -= 0.03;
                // The lights lie across it in soft bands.
                double band = Math.Abs(((x - y * 0.7 + 600) % 188) - 94);
                if (band < 20) k += band < 9 ? 0.055 : 0.028;
                c.Set(X0 + x, Y0 + y, Mul(wood, k));
            }
        Lines();
        Centre();
        // The baselines' lettering, the club's name as large as fits.
        foreach (bool right in new[] { false, true })
        {
            string s = PixelFont.Plain(right ? h.Right : h.Left);
            int k = PixelFont.Width(s, true, 3) <= CourtH - 6 ? 3 : 2; bool big = PixelFont.Width(s, true, k) <= CourtH + 10; if (!big && k == 2) k = 1;
            int len = PixelFont.Width(s, true, k), deep = PixelFont.Height(true, k), mid = Y0 + CourtH / 2, x = (right ? X0 + CourtW + (ApronX - deep) / 2 + 1 : X0 - ApronX + (ApronX - deep) / 2 - 1);
            PixelFont.Draw(c, s, x, right ? mid - len / 2 : mid + len / 2, h.Lettering, true, k, right ? 1 : -1);
        }
        if (h.Side.Length > 0)
        {
            string s = PixelFont.Plain(h.Side); int w = PixelFont.Width(s, true);
            PixelFont.Draw(c, s, X0 + CourtW / 2 - w / 2, Y0 + CourtH + 2, h.Lettering, true);
        }
        Stands();
        // The light falls off away from the floor.
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double v = Math.Sqrt(Math.Pow((x - W / 2.0) / (W * 0.62), 2) + Math.Pow((y - (Y0 + CourtH / 2.0)) / (H * 0.72), 2));
            if (v > 0.5) c.Dim(x, y, Math.Max(0.45, 1 - (v - 0.5) * 0.7));
        }
    }

    private void Lines()
    {
        var c = Still; uint w = PixelHead.White; double lane = House.Lines == PixelLines.College ? 6 : 8;
        int X(double f) => R(Sx(f)); int Y(double f) => R(Sy(f));
        void Arc(double cx, double cy, double r, Func<double, double, double, bool> on) { for (double a = 0; a < Math.PI * 2; a += 0.0025) { double x = cx + Math.Cos(a) * r, y = cy + Math.Sin(a) * r; if (on(x, y, a)) c.Set(X(x), Y(y), w); } }
        var (r3, corner) = Three; double straight = Math.Sqrt(r3 * r3 - corner * corner);
        foreach (bool right in new[] { false, true })
        {
            double F(double x) => right ? 94 - x : x; bool Out(double x, double at) => (right ? 94 - x : x) >= at;
            int l = Math.Min(X(F(0)), X(F(19))), wide = 19 * FootX;
            if (House.Lane is { } paint)
                for (int y = Y(25 - lane); y < Y(25 + lane); y++) for (int x = l; x < l + wide; x++) c.Set(x, y, Mul(paint, (y - Y0) % 5 == 4 ? 0.93 : 1));
            c.Rect(l, Y(25 - lane), wide + 1, 1, w); c.Rect(l, Y(25 + lane), wide + 1, 1, w); c.Rect(X(F(19)), Y(25 - lane), 1, (int)(2 * lane * FootY) + 1, w);
            foreach (double f in new[] { 7.0, 8, 11, 14 }) { c.Rect(X(F(f)), Y(25 - lane) - 3, f < 9 ? 2 : 1, 3, w); c.Rect(X(F(f)), Y(25 + lane) + 1, f < 9 ? 2 : 1, 3, w); }
            Arc(F(19), 25, 6, (x, _, a) => Out(x, 19) || (int)(a * 8) % 2 == 0);
            Arc(F(5.25), 25, 4, (x, _, _) => Out(x, 5.25));
            c.Line(X(F(4)), Y(21), X(F(5.25)), Y(21), w); c.Line(X(F(4)), Y(29), X(F(5.25)), Y(29), w);
            Arc(F(5.25), 25, r3, (x, y, _) => Out(x, 5.25 + straight) && Math.Abs(y - 25) <= corner);
            c.Line(X(F(0)), Y(25 - corner), X(F(5.25 + straight)), Y(25 - corner), w); c.Line(X(F(0)), Y(25 + corner), X(F(5.25 + straight)), Y(25 + corner), w);
            if (House.Lines != PixelLines.Fiba) { c.Rect(X(F(28)), Y0, 1, 12, w); c.Rect(X(F(28)), Y0 + CourtH - 12, 1, 12, w); }
        }
        c.Rect(X(47), Y0, 2, CourtH, w);
        Arc(47, 25, 6, (_, _, _) => true);
        c.Frame(X0 - 1, Y0 - 1, CourtW + 2, CourtH + 2, w); c.Frame(X0 - 2, Y0 - 2, CourtW + 4, CourtH + 4, w);
    }

    private void Centre()
    {
        var c = Still; var h = House; int mx = X0 + CourtW / 2 + 1, my = Y0 + CourtH / 2;
        if (h.Mark is { } mark) { c.Blit(mark, mx - mark.W / 2, my - mark.H / 2); return; }
        string s = PixelFont.Plain(h.CentreText); if (s.Length == 0) return;
        int k = s.Length == 1 ? 10 : 6; while (k > 1 && PixelFont.Width(s, true, k) > 200) k--;
        int w = PixelFont.Width(s, true, k), t = PixelFont.Height(true, k);
        for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 3; dy++) PixelFont.Draw(c, s, mx - w / 2 + dx, my - t / 2 + dy, dy > 2 ? PixelHead.Ink : Luma(h.CentreInk) > 0.6 ? PixelHead.Ink : PixelHead.White, true, k);
        PixelFont.Draw(c, s, mx - w / 2, my - t / 2, h.CentreInk, true, k);
    }

    // ---- the stands
    private const int Pitch = 16, RowDeep = 20;
    private static readonly int[] FarAisles = { 118, 342, 566, 790 };
    private static bool InAisle(int x) => FarAisles.Any(a => x > a - 14 && x < a + 46);
    private const int FarFirst = 93, NearFirst = Y0 + CourtH + ApronY + 38;

    private void Stands()
    {
        var c = Still;
        for (int row = 0; row < 6; row++)
        {
            int y = FarFirst - row * RowDeep;
            c.Rect(0, y - 16, W, RowDeep, Concrete); c.Rect(0, y + 2, W, 2, Step);
            int n = NearFirst + row * RowDeep;
            c.Rect(0, n - 16, W, RowDeep, Concrete); c.Rect(0, n + 1, W, 1, Step);
        }
        c.Rect(0, FarFirst + 3, W, 1, Rail); for (int x = 6; x < W; x += 24) c.Rect(x, FarFirst + 3, 1, 5, Rail);
        foreach (int a in FarAisles)
            for (int row = -1; row < 7; row++) for (int half = 0; half < 2; half++)
                foreach (int y in new[] { FarFirst - row * RowDeep - 14 + half * 10, NearFirst + row * RowDeep - 14 + half * 10 })
                {
                    if (y > FarFirst + 2 && y < NearFirst - 24) continue;
                    c.Rect(a, y, 32, 10, half == 0 ? Hex("#3B3B5E") : Hex("#30304F")); c.Rect(a, y, 32, 1, Hex("#6A6B92")); c.Rect(a, y, 1, 10, Dark); c.Rect(a + 31, y, 1, 10, Dark);
                }
        // The ends: risers going back from each baseline.
        foreach (bool right in new[] { false, true })
            for (int col = 0; col < 9; col++)
            {
                int x = SideX(right, col) - 11;
                c.Rect(x, 100, 22, Y0 + CourtH - 74, col % 2 == 0 ? Concrete : Hex("#211F39")); c.Rect(right ? x : x + 21, 100, 1, Y0 + CourtH - 74, Step);
            }
    }
    private static int SideX(bool right, int col) => right ? X0 + CourtW + ApronX + 44 + col * 21 : X0 - ApronX - 44 - col * 21;

    private void Seats()
    {
        var h = House; int n = 0;
        uint white = Hex("#ECE9E2"), gray = Hex("#5A5F78"), navy = Hex("#2A2F4A");
        uint Shirt(int seed, uint club) { int v = seed % 100; return v < 56 ? club : v < 72 ? h.Trim : v < 84 ? white : v < 92 ? gray : navy; }
        void Add(int x, int y, int row, Seat s, int dir, double light, bool away)
        {
            n++;
            bool there = Roll(n, 1000) < h.Full * 1000; int seed = Roll(n + 50000, 100000);
            if (!there) { Empty(x, y, s, dir, light); return; }
            uint club = away && h.AwayFans is { } a ? a : h.Crowd;
            Fans.Add(new PixelFan(x, y, row, s, dir, light, !away, Shirt(Roll(n + 90000, 100), club), away ? white : h.Trim, SeatBlue, seed));
        }
        for (int row = 5; row >= 0; row--)
            for (int i = 0; i * Pitch < W + 20; i++)
            {
                int x = 6 + i * Pitch; if (InAisle(x)) continue;
                Add(x, FarFirst - row * RowDeep, row, Seat.Facing, 1, 0.8 - row * 0.05, row < 4 && x is > 640 and < 780);
            }
        // (From the top down, so each head covers the one behind it; a gap for the way out under the basket.)
        for (int y = 132; y < Y0 + CourtH + 12; y += 15)
        {
            if (Math.Abs(y - (Y0 + CourtH / 2 + 12)) < 22) continue;
            foreach (bool right in new[] { false, true }) for (int col = 0; col < 8; col++) if (col != 4) Add(SideX(right, col), y, col, Seat.Side, right ? -1 : 1, 0.84 - col * 0.05, false);
        }
        for (int row = 0; row < 5; row++)
            for (int i = 0; i * Pitch < W + 20; i++)
            {
                int x = 6 + i * Pitch; if (row > 0 && InAisle(x)) continue;
                Add(x, NearFirst + row * RowDeep, NearRow + row, Seat.Away, 1, 0.74 - row * 0.05, false);
            }
    }

    private void Empty(int x, int y, Seat s, int dir, double light)
    {
        var c = Still; uint seat = Mul(SeatBlue, light), edge = Mul(Lit(SeatBlue, 0.25), light);
        if (s == Seat.Side) { c.Rect(x - dir * 7 - (dir < 0 ? 1 : 0), y - 17, 2, 11, seat); c.Rect(dir > 0 ? x - 7 : x - 4, y - 6, 11, 2, edge); return; }
        c.Rect(x - 6, y - 16, 12, 10, seat); c.Frame(x - 6, y - 16, 12, 10, edge); c.Rect(x - 6, y - 5, 12, 3, edge);
    }
}
