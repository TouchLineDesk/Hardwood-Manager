using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

public enum PixelLines { College, Nba, Fiba }

/// <summary>Everything about the building that stays the same all night.</summary>
/// <param name="Wood">The floor's middle tone; <paramref name="Inner"/> the wood inside the arcs when it is another (null: the same).</param>
/// <param name="Lane">The painted lane, or null: bare wood.</param>
/// <param name="Mark">The club's mark for half court (clear where there is none), or null: <paramref name="CentreText"/> is lettered instead.</param>
/// <param name="Night">Visual run V2: who is in tonight and what they hold up; null: a plain house.</param>
/// <param name="Floor">Visual run V9: the pattern in the wood, the names and the logos on it; null: a bare floor.</param>
/// <param name="AwayFans">The visitors' colour in the stands, or null: none of note.</param>
public sealed record PixelHouse(uint Paint, uint Trim, uint Lettering, uint Wood, uint? Inner, uint? Lane, uint Crowd, uint? AwayFans, double Full, string Left, string Right, string Side, string Table, string Code,
    string CentreText, uint CentreInk, PixelCanvas? Mark, PixelLines Lines, uint HomeKit, uint AwayKit, int Seed, Core.Presentation.ArenaNight? Night = null, PixelFloor? Floor = null);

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
    /// <summary>Visual run V9: what sort of building it is.</summary>
    public PixelHall Hall { get; }
    public PixelCanvas Still { get; } = new(W, H);
    public List<PixelFan> Fans { get; } = new();
    /// <summary>Visual run V2: what the ends hold up, and their flags.</summary>
    public List<PixelSign> Signs { get; } = new();
    public List<PixelFlag> Flags { get; } = new();
    /// <summary>Seats in the building (a fan or an empty chair), and how many of them the visitors were given.</summary>
    public int SeatCount { get; private set; }
    public int AwaySeats { get; private set; }
    /// <summary>Visual run V11: which of the baselines' names stand clear of the hoops' arms, which cross the apron further than this above its middle (art pixels).</summary>
    public (bool Left, bool Right) NamesLow { get; private set; }
    public const int UnderArm = 26;
    /// <summary>Where a row's people are drawn before the floor's (true) or over it (the near side).</summary>
    public const int NearRow = 100;

    private static readonly uint Dark = Hex("#0E0C18"), Step = Hex("#2C2A48"), Rail = Hex("#54597F");

    public PixelArena(PixelHouse h) { House = h; Hall = new PixelHall(h); Paint(); Seats(); }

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
        Hall.Surround(c);
        // The apron, in the club's paint.
        int ax = X0 - ApronX, ay = Y0 - ApronY, aw = CourtW + 2 * ApronX, ah = CourtH + 2 * ApronY;
        c.Rect(ax - 2, ay - 2, aw + 4, ah + 4, Dark); c.Rect(ax, ay, aw, ah, h.Paint);
        for (int y = ay; y < ay + ah; y += 3) for (int x = ax; x < ax + aw; x++) c.Dim(x, y, 0.95);
        c.Frame(ax, ay, aw, ah, Mix(h.Paint, h.Trim, 0.7));
        PixelHost.Edge(c, h);
        // The maple: boards along the floor, each a slightly different tone, darker at the joints.
        var (r, corner) = Three;
        for (int y = 0; y < CourtH; y++)
            for (int x = 0; x < CourtW; x++)
            {
                double fx = x / (double)FootX, fy = y / (double)FootY;
                uint wood = h.Inner is { } inner && InThree(fx, fy, r, corner) ? inner : h.Wood; if (h.Floor != null) wood = h.Floor.Wood(wood, fx, fy);
                int row = y / 5, off = row * 37 % 71, board = (x + off) / 71;
                double k = 0.97 + 0.025 * (((board * 7 + row * 3) % 5) - 1);
                if (y % 5 == 4) k -= 0.055; else if ((x + off) % 71 == 0) k -= 0.09; else if ((x * 13 + row * 31) % 53 == 0) k -= 0.03;
                // The lights lie across it in soft bands.
                double band = Math.Abs(((x - y * 0.7 + 600) % 188) - 94);
                if (band < 20 && Hall.Level > 2) k += band < 9 ? 0.055 : 0.028;
                c.Set(X0 + x, Y0 + y, Mul(wood, k));
            }
        Hall.Wear(c, Roll); Lines();
        Centre(); PixelNight.Floor(c, h); h.Floor?.Paint(c, h, PixelNight.HasFloor(h.Night?.Theme));
        // The baselines' lettering, the club's name as large as fits.
        // Visual run V11: below the hoop's arm, a size smaller if that is what it takes to have the room there; a very long one stays in the middle.
        bool Under(string s, int k) => PixelFont.Width(s, true, k) <= CourtH / 2 + UnderArm - 4;
        (string S, int K) Name(bool right) { string s = PixelFont.Plain(right ? h.Right : h.Left); int k = PixelFont.Width(s, true, 3) <= CourtH - 6 ? 3 : 2; return (s, k == 3 && !Under(s, 3) && Under(s, 2) ? 2 : k == 2 && PixelFont.Width(s, true, k) > CourtH + 10 ? 1 : k); }
        foreach (bool right in new[] { false, true })
        {
            var (s, k) = Name(right); bool low = Under(s, k); if (right) NamesLow = (NamesLow.Left, low); else NamesLow = (low, false);
            int len = PixelFont.Width(s, true, k), deep = PixelFont.Height(true, k), mid = Y0 + CourtH / 2 + (low ? Math.Max(0, len / 2 - UnderArm) : 0), x = (right ? X0 + CourtW + (ApronX - deep) / 2 + 1 : X0 - ApronX + (ApronX - deep) / 2 - 1);
            PixelFont.Draw(c, s, x, right ? mid - len / 2 : mid + len / 2, h.Lettering, true, k, right ? 1 : -1);
        }
        if (h.Side.Length > 0)
        {
            string s = PixelFont.Plain(h.Side); int w = PixelFont.Width(s, true);
            PixelFont.Draw(c, s, X0 + CourtW / 2 - w / 2, Y0 + CourtH + 2, h.Lettering, true);
        }
        Hall.Shadow(c); Stands();
        // The light falls off away from the floor; a black-out turns the stands down.
        double dark = PixelNight.House(h.Night?.Theme);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double v = Math.Sqrt(Math.Pow((x - W / 2.0) / (W * 0.62), 2) + Math.Pow((y - (Y0 + CourtH / 2.0)) / (H * 0.72), 2));
            if (v > 0.5) c.Dim(x, y, Math.Max(0.45, 1 - (v - 0.5) * 0.7));
            if (dark < 1 && (x < ax || x >= ax + aw || y < ay || y >= ay + ah)) c.Dim(x, y, dark);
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
        // Visual run V2: a long name ("CROWN JEWEL CLASSIC") goes on two or three lines, large enough to read, with a line round it no thicker than its strokes.
        var lines = new List<string>(); foreach (string word in s.Split(' ')) if (s.Length > 9 && lines.Count > 0 && (lines[^1] + " " + word).Length > Math.Max(9, s.Length / 3 + 2) || lines.Count == 0) lines.Add(word); else lines[^1] += " " + word;
        int k = s.Length == 1 ? 10 : 6; while (k > 1 && (lines.Max(l => PixelFont.Width(l, true, k)) > 200 || lines.Count * (PixelFont.Height(true, k) + 2 * k) > 120)) k--;
        int t = PixelFont.Height(true, k), step = t + 2 * k, round = Math.Min(2, k), y0 = my - (lines.Count * step - 2 * k) / 2;
        for (int i = 0; i < lines.Count; i++)
        {
            int w = PixelFont.Width(lines[i], true, k), y = y0 + i * step;
            for (int dx = -round; dx <= round; dx++) for (int dy = -round; dy <= round + 1; dy++) PixelFont.Draw(c, lines[i], mx - w / 2 + dx, y + dy, dy > round ? PixelHead.Ink : Luma(h.CentreInk) > 0.6 ? PixelHead.Ink : PixelHead.White, true, k);
            PixelFont.Draw(c, lines[i], mx - w / 2, y, h.CentreInk, true, k);
        }
    }

    // ---- the stands
    private const int Pitch = 16, RowDeep = 20;
    public const int FarAisles3 = 790; public static readonly int[] FarAisles = { 118, 342, 566, FarAisles3 };
    private static bool InAisle(int x) => FarAisles.Any(a => x > a - 14 && x < a + 46);
    public const int FarFirst = 73, NearFirst = Y0 + CourtH + ApronY + 64;

    private void Stands()
    {
        var c = Still;
        for (int row = 0; row < 6; row++)
        {
            int y = FarFirst - row * RowDeep; if (row < Hall.FarRows) { c.Rect(0, y - 16, W, RowDeep, Hall.Riser); c.Rect(0, y + 2, W, 2, Hall.Edge); }
            int n = NearFirst + row * RowDeep; if (row < Hall.NearRows || Hall.Size == Core.Presentation.HallSize.Arena) { c.Rect(0, n - 16, W, RowDeep, Hall.Riser); c.Rect(0, n + 1, W, 1, Hall.Edge); }
        }
        Hall.Walls(c);
        c.Rect(0, FarFirst + 3, W, 1, Rail); for (int x = 6; x < W; x += 24) c.Rect(x, FarFirst + 3, 1, 12, Rail); c.Rect(0, FarFirst + 15, W, 1, Step);
        foreach (int a in FarAisles)
            for (int row = -1; row < 7; row++) for (int half = 0; half < 2; half++)
                foreach (int y in new[] { FarFirst - row * RowDeep - 14 + half * 10, NearFirst + row * RowDeep - 14 + half * 10 })
                {
                    if (y > FarFirst + 2 && y < NearFirst - 24 || Hall.Size != Core.Presentation.HallSize.Arena && (y < Hall.WallFoot || y > NearFirst + (Hall.NearRows - 1) * RowDeep)) continue;
                    c.Rect(a, y, 32, 10, half == 0 ? Hall.Stair.A : Hall.Stair.B); c.Rect(a, y, 32, 1, Hall.Stair.Lip); c.Rect(a, y, 1, 10, Dark); c.Rect(a + 31, y, 1, 10, Dark);
                }
        // The ends: risers going back from each baseline.
        foreach (bool right in new[] { false, true })
            for (int col = 0; col < Hall.EndCols + (Hall.Size == Core.Presentation.HallSize.Arena ? 1 : 0); col++)
            {
                int x = SideX(right, col) - 11;
                c.Rect(x, 100, 22, Y0 + CourtH - 74, col % 2 == 0 ? Hall.Riser : Hall.RiserB); c.Rect(right ? x : x + 21, 100, 1, Y0 + CourtH - 74, Hall.Edge);
            }
        PixelGym.Dress(c, Hall, House); Hall.Lamps(c); PixelTunnel.Floor(c, House, Hall); PixelCase.Paint(c, House.Night, Hall);
    }
    internal static int SideX(bool right, int col) => right ? X0 + CourtW + ApronX + 37 + col * 21 : X0 - ApronX - 37 - col * 21;

    /// <summary>
    /// Everybody in the stands. Visual run V2: with a night to read, the visitors sit together at the top left, behind their own bench, as many as <see cref="Core.Presentation.ArenaNight.AwayShare"/> says (half the house on a
    /// neutral floor); the students, or the club's loudest, stand behind the basket the visitors shoot at; a college band plays behind the other.
    /// </summary>
    private void Seats()
    {
        var h = House; var night = h.Night; int n = 0; bool split = night is { Split: true }, students = night is { Students: true };
        uint white = Hex("#ECE9E2"), gray = Hex("#5A5F78"), navy = Hex("#2A2F4A"), home = night != null ? Hex(night.HomeColour) : h.Crowd, homeTrim = night != null ? Hex(night.HomeTrim) : h.Trim, away = night != null ? Hex(night.AwayColour) : h.AwayFans ?? h.Crowd, awayTrim = night != null ? Hex(night.AwayTrim) : white;
        // First the chairs, then who gets them.
        var seats = new List<(int X, int Y, int Row, Seat From, int Dir, double Light, int Col)>();
        for (int row = Hall.FarRows - 1; row >= 0; row--) for (int i = 0; i * Pitch < W + 20; i++) { int x = 6 + i * Pitch; if (!InAisle(x) && !Hall.Hides(x, row) && !PixelFolk.Hides(night, Hall, x, row)) seats.Add((x, FarFirst - row * RowDeep, row, Seat.Facing, 1, 0.8 - row * 0.05, 0)); }
        // (From the top down, so each head covers the one behind it; a gap for the way out under the basket.)
        for (int y = 132; y < Y0 + CourtH + 12; y += 15)
        {
            if (Math.Abs(y - (Y0 + CourtH / 2 + 12)) < 22) continue;
            foreach (bool right in new[] { false, true }) for (int col = 0; col < Hall.EndCols; col++) if (col != 4) seats.Add((SideX(right, col), y, col, Seat.Side, right ? -1 : 1, 0.86 - col * 0.05, col));
        }
        for (int row = 0; row < Hall.NearRows; row++) for (int i = 0; i * Pitch < W + 20; i++) { int x = 6 + i * Pitch; if (row == 0 || !InAisle(x)) seats.Add((x, NearFirst + row * RowDeep, NearRow + row, Seat.Away, 1, 0.74 - row * 0.05, 0)); }
        SeatCount = seats.Count; var worn = PixelNight.Shirts(night?.Theme, home); double towels = PixelNight.Towels(night?.Theme), hats = night?.Theme.Hats ?? 0, lamps = PixelNight.House(night?.Theme) < 1 ? 0.9 : 1;
        var theirs = new HashSet<int>();
        if (split) for (int i = 0; i < seats.Count; i++) { if (seats[i].X < W / 2) theirs.Add(i); }
        else if (night != null) foreach (int i in Enumerable.Range(0, seats.Count).Where(i => seats[i].From == Seat.Facing && seats[i].X < W / 2).OrderBy(i => seats[i].Row * 52 + Math.Abs(seats[i].X - 246) + (seats[i].X < FarAisles[0] ? 90 : seats[i].X > FarAisles[1] ? 1000 : 0)).ThenBy(i => i).Take(R(night.AwayShare * seats.Count))) theirs.Add(i);
        else if (h.AwayFans != null) for (int i = 0; i < seats.Count; i++) if (seats[i] is { From: Seat.Facing, Row: < 4, X: > 164 and < 328 }) theirs.Add(i);
        AwaySeats = theirs.Count; var guests = PixelGuests.Seat(night, seats.Select(x => (x.X, x.Y, x.Row, x.From)).ToList(), theirs.Contains, i => Own(i));   // visual run V18
        // Visual run V20: who has a seat of his own, whoever plays; the rest are whoever has come tonight.
        // (The front row by the scorers is kept for whoever has work to do at a college game.)
        bool Can(int i) => night is { Regulars: > 0 } && !theirs.Contains(i) && !(seats[i].From == Seat.Side && (students || seats[i].Dir > 0 && night.Ultras) || students && seats[i] is { From: Seat.Facing, Row: 0, X: > 388 and < 612 });
        bool Own(int i) => Can(i) && PixelFolk.Lot(night!.Regulars, seats[i].X, seats[i].Y, 1, 1000) < night.RegularShare * 1000;
        // (Where some are always in, fewer of the rest are taken, so that the house is as full as it was.)
        double others = night == null ? h.Full : Math.Clamp((h.Full - night.RegularShare) / (1 - night.RegularShare), 0, 1); int tonight = (night?.Turn ?? 0) % 9973 * 100_000; bool ultras = night is { Ultras: true };
        var old = night?.OldNumbers ?? Array.Empty<int>();
        for (int i = 0; i < seats.Count; i++)
        {
            var s = seats[i]; n++; bool visitor = theirs.Contains(i), leftEnd = s.From == Seat.Side && s.Dir > 0, rightEnd = s.From == Seat.Side && s.Dir < 0;
            // The loud ends: the students' (or the home end) on the left, the band on the right.
            bool loud = night != null && (leftEnd || rightEnd && split) && s.Col < (students && !split ? 2 + R(night.StudentSize * 5) : 4), band = students && rightEnd && s.Col < 3 && Math.Abs(s.Y - 178) < 40;
            bool own = Own(i); int Of(int salt, int of) => own ? PixelFolk.Lot(night!.Regulars, s.X, s.Y, salt, of) : Roll(n + salt * 40_000 + 10_000 + tonight, of);
            int seed = Of(1 + 1, 100000), pick = Of(3, 100), want = Of(4, 100);
            if (guests.TryGetValue(i, out var guest) && !band)
            {
                // (The painted man is himself whatever the night; the others are whoever has come.)
                bool super = guest == Guest.Super; int id = super ? night!.Superfan : seed; if (guest == Guest.Scout) { Fans.Add(PixelFolk.Scout(s.X, s.Y, s.Light, Hall.Chair, seed)); continue; }
                Fans.Add(new PixelFan(s.X, s.Y, s.Row, s.From, s.Dir, Math.Min(0.97, s.Light + 0.14) * (super ? 1 : lamps), true, home, homeTrim, Hall.Chair, id) { Bench = Hall.Gym, Gear = super ? FanGear.Foam : FanGear.None, Wears = PixelFolk.ShirtFor(night!.HomeShirts, id, guest == Guest.Kid) ?? -1, Super = super, Kid = guest == Guest.Kid, Carries = guest == Guest.Father }); continue;
            }
            bool drum = ultras && PixelFolk.Drums(s.X, s.Y, s.From);
            if (!visitor && !band && !own && !drum && Roll(n + tonight, 1000) >= (loud ? students && !split ? 0.4 + 0.6 * night!.StudentSize : Math.Min(1, h.Full + 0.25) : Can(i) ? others : h.Full) * 1000 || visitor && split && Roll(n, 1000) >= Math.Min(1, h.Full + 0.1) * 1000) { Empty(s.X, s.Y, s.From, s.Dir, s.Light); continue; }
            uint club = visitor ? away : home, trim = visitor ? awayTrim : homeTrim;
            bool keen = visitor || loud || band; int mine = keen ? 86 : 56;
            uint shirt = pick < mine ? club : pick < mine + (100 - mine) * 4 / 11 ? trim : pick < 84 || keen ? white : pick < 92 ? gray : navy;
            // Visual run V5: a night when the house dresses alike; the odd one out wears the second colour.
            if (worn is { } w && !visitor && !band) shirt = Of(6, 1000) < w.Share * 1000 ? w.Shirt : trim;
            // Visual run V8: the students' costume night.
            var dressed = loud && students && !visitor ? night!.Costume : Core.Presentation.StudentNight.None; if (PixelFan.ShirtFor(dressed, seed) is { } fancy) shirt = fancy; else if (dressed != Core.Presentation.StudentNight.None) shirt = club;
            var gear = band ? (Roll(n + 170000, 7) switch { 0 or 1 or 2 => FanGear.Trumpet, 3 or 4 => FanGear.Trombone, 5 => FanGear.Tuba, _ => FanGear.Drum })
                : visitor ? want < 48 ? FanGear.Scarf : want < 56 ? FanGear.Foam : FanGear.None : loud ? want < 20 ? FanGear.Foam : want < 30 ? FanGear.Scarf : FanGear.None
                : want < 6 ? FanGear.Foam : want < 13 ? FanGear.Popcorn : want < 18 ? FanGear.Scarf : want < 23 ? FanGear.Phone : want < 29 ? FanGear.Glasses : FanGear.None;
            if (!visitor && !band && Of(7, 1000) < towels * 1000) gear = FanGear.Rally; if (drum) gear = FanGear.BigDrum; else if (ultras && loud && want is >= 30 and < 55) gear = FanGear.Scarf;
            int? legend = old.Count > 0 && !keen && night!.Theme.Kind is not (Core.Presentation.NightKind.WhiteOut or Core.Presentation.NightKind.BlackOut) && Of(9, 100) < 9 ? old[Of(10, old.Count)] : null; if (legend != null) shirt = Mix(home, gray, 0.22);
            // Visual run V20: a shirt with a number is one of his side's own men's, in its colour unless the whole house wears another; painted faces for a country.
            var backs = night == null ? null : visitor ? night.AwayShirts : night.HomeShirts; int? number = backs == null ? null : PixelFolk.ShirtFor(backs, seed, dressed is Core.Presentation.StudentNight.Beach or Core.Presentation.StudentNight.Neon || band || drum || legend != null);
            if (number != null && (visitor || worn == null || worn.Value.Shirt == home)) shirt = club; (uint, uint)? face = night is { Nation: true } && Of(8, 100) < 26 ? (club, PixelKit.Contrast(club, trim) >= 1.5 ? trim : Luma(club) > 0.5 ? PixelHead.Ink : PixelHead.White) : null;
            // Visual run V21: about one in four at a national game has brought a flag.
            var flag = night is { Nation: true } && !band && !drum && Of(11, 100) < 24 ? PixelNation.Cloth(PixelFont.Plain(visitor ? night.AwayCode : night.HomeCode), club, trim, PixelFan.FlagW, PixelFan.FlagH) : null; if (flag != null) gear = FanGear.None;
            Fans.Add(new PixelFan(s.X, s.Y, s.Row, s.From, s.Dir, (keen ? Math.Min(0.97, s.Light + 0.12) : s.Light) * lamps, !visitor, band ? home : shirt, trim, Hall.Chair, seed) { Bench = Hall.Gym, Gear = gear, Flag = flag, Wears = backs == null ? null : number ?? -1, Colours = face, Regular = own, Old = legend, Hat = Roll(n + 290000, 1000) < hats * 1000, Standing = (loud || band) && students || leftEnd && loud && ultras, Young = (loud || band) && students, Paint = loud && students && want is >= 30 and < 52 ? want % 2 == 0 ? club : trim : 0, Costume = dressed, Spirit = loud && students ? night!.StudentSpirit : 0.35 });
        }
        if (night != null) Hold(night, split, home, homeTrim, away, awayTrim);
    }

    /// <summary>Who holds the signs and the flags: the end behind the visitors' basket most of them, a few along the far side, and the visitors' own.</summary>
    private void Hold(Core.Presentation.ArenaNight night, bool split, uint home, uint homeTrim, uint away, uint awayTrim)
    {
        int turn = 0; uint white = Hex("#F4F1EA"), hand = Hex("#C28655");
        void Up(string text, int x, int y, bool ours, bool side) { uint card = turn % 3 == 1 ? ours ? home : away : turn % 3 == 2 && Luma(ours ? homeTrim : awayTrim) > 0.4 ? ours ? homeTrim : awayTrim : white; Signs.Add(new PixelSign(text, x, y, ours, card, PixelKit.InkOn(card), hand, turn++, side && x < W / 2 ? 121 : side ? X0 + CourtW + ApronX + 4 : 0, side && x < W / 2 ? X0 - ApronX - 4 : side ? W - 121 : W)); }
        // Behind the baskets, clear of the hoops' stands; along the far side, over the second row.
        var left = new[] { (150, 154), (140, 198), (150, 288), (140, 330) }; int top = Hall.Gym ? FarFirst - 36 : FarFirst - 56; var far = new[] { (Hall.HasScreen ? 430 : 526, top), (690, FarFirst - 36), (762, top), (594, FarFirst - 36) }; var right = new[] { (852, 154), (Hall.Gym ? 852 : 872, 290), (852, 330) };
        var ours = night.Signs; int k = 0;
        if (night.Ultras) left = left.Where(p => p.Item2 is not (154 or 288)).ToArray(); if (night.Nation) left = left.Where(p => p.Item2 != 198).ToArray(); if (night.Nation) far = far.Where(p => p.Item1 != 690).ToArray();   // (somebody stands there, or a great flag flies: visual run V20)
        foreach (var (x, y) in split ? right.Concat(far.Where(p => p.Item1 > 560)) : left.Take(2).Concat(far.Take(1)).Concat(left.Skip(2)).Concat(far.Skip(1))) if (k < ours.Count) Up(ours[k++], x, y, true, x < 160 || x > 840);
        k = 0;
        foreach (var (x, y) in split ? left.Take(3).Append((246, FarFirst - 36)).Append((440, FarFirst - 56)) : new[] { (222, FarFirst - 36), (Hall.Gym ? 312 : 286, top) }.Take(AwaySeats >= 26 && !night.Nation ? 2 : AwaySeats >= 12 ? 1 : 0)) if (k < night.AwaySigns.Count) Up(night.AwaySigns[k++], x, y, false, x < 160);
        if (AwaySeats >= 16 && !night.Nation) Flags.Add(new PixelFlag(split ? 300 : 250, FarFirst - 22, away, awayTrim, false, PixelFont.Plain(night.AwayCode), night.AwayArt));
        // Visual run V8: their cloth on the rail in front of them, with the emblem at each end when there is room.
        if (AwaySeats >= 10)
        {
            string says = PixelFont.Plain(night.AwayName); if (PixelFont.Width(says) > 50) says = PixelFont.Plain(night.AwayCode); const int w = 66; int x = X0 - 4 - w, y = FarFirst + 3, mid = PixelFont.Width(says); var (ink, accent) = PixelIcon.Inks(away, awayTrim);
            Still.Rect(x - 1, y - 1, w + 2, 13, PixelHead.Ink); Still.Rect(x, y, w, 11, away); Still.Rect(x, y, w, 1, awayTrim); Still.Rect(x, y + 10, w, 1, awayTrim); PixelFont.Draw(Still, says, x + (w - mid) / 2, y + 3, ink);
            if (night.AwayArt.Length > 0 && mid <= w - 26) foreach (int at in new[] { x + 2, x + w - 11 }) PixelIcon.Draw(Still, night.AwayArt, at, y + 1, 9, ink, accent);
        }
        if (!night.Nation) foreach (var (x, y) in split ? new[] { (640, FarFirst - 22), (868, 210) } : new[] { (Hall.Gym ? 138 : 112, 206), (Hall.Gym ? 138 : 96, 316) }) Flags.Add(new PixelFlag(x, y, home, homeTrim, true, PixelFont.Plain(night.HomeCode), night.HomeArt));
    }

    private void Empty(int x, int y, Seat s, int dir, double light)
    {
        var c = Still; uint chair = Hall.Chair;
        // A gym's empty places are bare bench; in a worn building some chairs are another colour, or gone.
        if (Hall.Gym) { uint b = PixelFan.Plank(chair, light); if (s == Seat.Side) { c.Rect(x - 4, y - 14, 9, 15, b); c.Rect(dir > 0 ? x + 4 : x - 4, y - 14, 1, 15, Mul(b, 0.7)); } else { c.Rect(x - 8, y - 9, 16, 4, b); c.Rect(x - 8, y - 5, 16, 1, Mul(b, 0.7)); } return; }
        if (Hall.Level == 1) { int odd = Roll(x * 31 + y * 7 + 300000, 100); if (odd < 9) return; if (odd < 24) chair = Hex("#5E5348"); }
        uint seat = Mul(chair, light), edge = Mul(Lit(chair, 0.25), light);
        if (s == Seat.Side) { c.Rect(x - dir * 7 - (dir < 0 ? 1 : 0), y - 17, 2, 11, seat); c.Rect(dir > 0 ? x - 7 : x - 4, y - 6, 11, 2, edge); return; }
        c.Rect(x - 6, y - 16, 12, 10, seat); c.Frame(x - 6, y - 16, 12, 10, edge); c.Rect(x - 6, y - 5, 12, 3, edge);
    }
}
