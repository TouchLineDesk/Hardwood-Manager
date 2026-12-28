using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V1 (`claude/danny-pixel-match-view-dec25.md`): the match in pixels. It takes the same <see cref="ChoreoFrame"/> the disc view does and draws it as people: everybody is where
/// the frame says, and the picture adds poses only (the one exception: a dunker in the air leans up to 8 pixels, 1.3 feet, to an arm's length from the rim). It reads the game and never writes to it or draws from its random
/// streams. No UI types: <see cref="Frame"/> is a plain picture for a control to show.
/// </summary>
public sealed class PixelMatch
{
    private sealed class Man { public required PixelMan Art; public double Stride, Turned = -9; public Spot? Last; public double Fx, Fy = 1; }

    private readonly Dictionary<Player, Man> _men = new();
    private readonly PixelArena _arena;
    private readonly Func<Player, PlayerLook> _look; private readonly Func<Player, int> _number;
    private readonly PixelKit _home, _away;
    private readonly PixelMan _refNear, _refFar; private double _refAt = 47, _refStride;
    private readonly List<PixelFan> _photographers = new();
    private readonly PixelSideline _side; private string _shout = ""; private double _shoutAt = -9;
    /// <summary>Visual run V2: the people at work round the floor.</summary>
    public PixelSideline Sideline => _side;
    private List<PixelFan> _bench = new(); private string _benchKey = "";
    private PixelBeats? _beats; private double _last; private string _cheered = "";
    private readonly double[] _joy = new double[2], _gloom = new double[2];

    public PixelCanvas Frame { get; } = new(PixelArena.W, PixelArena.H);
    public PixelArena Arena => _arena;
    /// <summary>The picture's own clock (seconds of play drawn), for breathing and cheering: it stands still while the game is paused.</summary>
    public double Clock { get; private set; }
    /// <summary>The name shown under the man with the ball, and what everybody did in the last frame (tests read these).</summary>
    public string Tagged { get; private set; } = "";
    public Act[] Acts { get; } = new Act[10];
    /// <summary>Where each man's feet were drawn in the last frame, before any jump (art pixels).</summary>
    public (double X, double Y)[] Feet { get; } = new (double X, double Y)[10];
    /// <summary>Where the ball was drawn (art pixels).</summary>
    public (double X, double Y) BallAt { get; private set; }
    /// <summary>What the Filters list says to draw: the name and the ring of the man with the ball, and the words for a block or a steal.</summary>
    public bool Names { get; set; } = true;
    public bool Rings { get; set; } = true;
    public bool Words { get; set; } = true;

    public PixelMatch(PixelArena arena, PixelKit home, PixelKit away, Func<Player, PlayerLook> look, Func<Player, int> number)
    {
        (_arena, _home, _away, _look, _number) = (arena, home, away, look, number);
        var stripes = new PixelKit(Hex("#F2EFEA"), Hex("#24202E"), Hex("#24202E"), Stripes: true, Shorts: Hex("#262338"));
        PlayerLook Official(int k) => PlayerLook.Of(9_100_000 + arena.House.Seed % 9973 * 2 + k, k == 0 ? Ethnicity.African : Ethnicity.Caucasian, 41, 185, 84) with { Extras = 1, Gear = 0, Cut = k == 0 ? HairCut.Fade : HairCut.Crop };
        _refNear = new PixelMan(Official(0), stripes, -1); _refFar = new PixelMan(Official(1), stripes, -1);
        int i = 0;
        foreach (int dir in new[] { 1, -1 }) foreach (int y in new[] { 170, 186, 292, 308 })
            _photographers.Add(new PixelFan(dir > 0 ? PixelArena.X0 - PixelArena.ApronX - 11 : PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 11, y, dir, Hex("#343A63"), arena.House.Seed + 31 * ++i));
        _side = new PixelSideline(arena);
    }

    /// <summary>The man on the floor nearest a point of the picture, within half a body of it; null on the empty floor.</summary>
    public int ManAt(double x, double y)
    {
        int best = -1; double near = 15;
        for (int i = 0; i < 10; i++) { double dx = Feet[i].X - x, dy = (Feet[i].Y - 15 - y) * 0.75, d = Math.Sqrt(dx * dx + dy * dy); if (d < near) (best, near) = (i, d); }
        return best;
    }

    private Man Of(Player p, bool home) => _men.TryGetValue(p, out var m) ? m : _men[p] = new Man { Art = new PixelMan(_look(p), home ? _home : _away, _number(p)) };

    /// <summary>The height of the ball above the floor, in art pixels, for the choreography's own heights (0 the floor, 0.6 a man's waist, 1 over his head or at the rim).</summary>
    private static double Lift(double z, double waist, double top) => z <= 0.6 ? 3 + z / 0.6 * (waist - 3) : z <= 1 ? waist + (z - 0.6) / 0.4 * (top - waist) : top + (z - 1) * 13;

    /// <summary>Draws the moment.</summary>
    public PixelCanvas Draw(ChoreoFrame f)
    {
        var to = Frame; var a = _arena;
        double t = f.Time;
        bool same = _beats != null && ReferenceEquals(_beats.Script, f.Script);
        double dt = same ? Math.Clamp(t - _last, 0, 0.25) : f.Script == null ? 0 : 1 / 60.0;
        if (!same) _beats = f.Script == null ? null : new PixelBeats(f.Script);
        _last = t; Clock += dt;
        React(f, dt);

        Array.Copy(a.Still.Px, to.Px, to.Px.Length);
        foreach (var fan in a.Fans) if (fan.Row < PixelArena.NearRow) fan.Draw(to, 0, 0, _joy[fan.Home ? 0 : 1], _gloom[fan.Home ? 0 : 1], Clock);
        foreach (var flag in a.Flags) flag.Draw(to, _joy[flag.Home ? 0 : 1], Clock);
        foreach (var p in _photographers) p.Draw(to, 0, 0, 0, 0, Clock);
        foreach (var sign in a.Signs) if (sign.Up(_joy[sign.Home ? 0 : 1], Clock, a.Signs.Count / 2)) sign.Draw(to, _joy[sign.Home ? 0 : 1], Clock);
        _side.Far(to, f, _joy, _gloom, Clock - _shoutAt < 2.2 ? _shout : "", Clock);
        Bench(to, f);
        _side.Coaches(to, f, _joy, _gloom, Clock);

        // ---- everybody on the floor
        var poses = new Pose[10]; var men = new Man[10]; var ys = new double[10];
        for (int i = 0; i < 10; i++) { men[i] = Of(f.Who[i], i < 5); }
        var (ball, bz, order) = Ball(f, men, poses);
        for (int i = 0; i < 10; i++) if (i != f.Holder) poses[i] = Strike(f, i, men[i], dt, null);
        for (int i = 0; i < 10; i++)
        {
            double x = PixelArena.Sx(f.Players[i].X), y = PixelArena.Sy(f.Players[i].Y);
            Feet[i] = (x, y); Acts[i] = poses[i].Act; ys[i] = y;
        }
        int refY = PixelArena.Y0 + PixelArena.CourtH + 6; double want = Math.Clamp(f.Ball.X + (f.HomeOffense ? -9 : 9), 8, 86), step = Math.Clamp(want - _refAt, -13 * dt, 13 * dt);
        if (Math.Abs(want - _refAt) > 30 && !same) { _refAt = want; step = 0; }
        _refAt += step; _refStride += Math.Abs(step) * Turn;
        double refRun = dt > 0 ? Math.Min(1, Math.Abs(step) / dt / 13) : 0;

        bool OnFloor(int x, int y) => x >= PixelArena.X0 && x < PixelArena.X0 + PixelArena.CourtW && y > PixelArena.Y0 && y < PixelArena.Y0 + PixelArena.CourtH;
        for (int i = 0; i < 10; i++) Shadow(to, Feet[i].X, Feet[i].Y, 7 - Math.Min(3, poses[i].Air / 5));
        Shadow(to, ball.X, ball.Y, 4);
        if (Rings && f.Holder >= 0) Ring(to, Feet[f.Holder].X, Feet[f.Holder].Y, f.Holder < 5 ? _home : _away);

        var draw = new List<(double Y, int What)>();
        for (int i = 0; i < 10; i++) draw.Add((ys[i], i));
        draw.Add((PixelArena.Sy(25) - 13, 20)); draw.Add((PixelArena.Sy(25) + 1, 21));
        if (f.Holder < 0) draw.Add((ball.Y + 0.1, 30));
        foreach (var x in f.Exits) draw.Add((PixelArena.Sy(x.At.Y), 40 + IndexOf(f.Exits, x)));
        foreach (var (_, what) in draw.OrderBy(d => d.Y).ThenBy(d => d.What))
        {
            if (what < 10)
            {
                double lean = Lean(f, what, poses[what]);
                bool behind = what == f.Holder && order < 0;
                if (behind) Leather(to, ball.X, ball.Y - bz, t);
                men[what].Art.Draw(to, Feet[what].X + lean, Feet[what].Y, poses[what], Clock);
                men[what].Art.Reflect(to, Feet[what].X + lean, Feet[what].Y, poses[what].Air, OnFloor);
                if (what == f.Holder && !behind) Leather(to, ball.X, ball.Y - bz, t);
            }
            else if (what == 20) { Hoop(to, false, f); Hoop(to, true, f); }
            else if (what == 21) { Net(to, false, f); Net(to, true, f); }
            else if (what == 30) Leather(to, ball.X, ball.Y - bz, t);
            else
            {
                var x = f.Exits[what - 40]; var m = Of(x.Who, x.Home);
                m.Stride += 5 * dt * Turn;
                m.Art.Draw(to, PixelArena.Sx(x.At.X), PixelArena.Sy(x.At.Y), new Pose(Act.Idle, 0, 0, m.Stride, 0.45, 0, -1), Clock);
            }
        }
        BallAt = (ball.X, ball.Y - bz);
        _refFar.Draw(to, PixelArena.Sx(47 + (_refAt - 47) * 0.6), PixelArena.Y0 - 3, new Pose(Act.Idle, 0, 0, _refStride, refRun * 0.6, step == 0 ? 0 : Math.Sign(step), step == 0 ? 1 : 0), Clock, 0.97);
        Shadow(to, PixelArena.Sx(_refAt), refY, 6);
        _refNear.Draw(to, PixelArena.Sx(_refAt), refY, new Pose(Act.Idle, 0, 0, _refStride, refRun, refRun > 0.2 ? Math.Sign(step) : 0, refRun > 0.2 ? 0 : -1), Clock);
        _side.Near(to, f, _joy, _beats?.Stops(f.Time) == true, Clock);
        foreach (var fan in a.Fans) if (fan.Row >= PixelArena.NearRow) fan.Draw(to, 0, 0, _joy[fan.Home ? 0 : 1], _gloom[fan.Home ? 0 : 1], Clock);
        Tag(to, f, poses);
        Pops(to, f);
        return to;
    }

    private static int IndexOf(IReadOnlyList<ExitingPlayer> all, ExitingPlayer x) { for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], x)) return i; return 0; }

    /// <summary>How far a stride's cycle turns over with each foot run.</summary>
    public const double Turn = 0.62;

    // ---- the poses
    private Pose Strike(ChoreoFrame f, int i, Man m, double dt, (double X, double Y)? ball)
    {
        double t = f.Time, speed = f.Speeds.Length > i ? f.Speeds[i] : 0;
        var at = f.Players[i];
        double wx = Math.Cos(f.Headings[i]) * PixelArena.FootX, wy = Math.Sin(f.Headings[i]) * PixelArena.FootY, len = Math.Max(1e-6, Math.Sqrt(wx * wx + wy * wy));
        (wx, wy) = (wx / len, wy / len);
        // A shooter looks at the rim.
        var beat = _beats?.Of(i, t);
        if (beat is { Act: Act.Shoot or Act.Dunk or Act.Layup })
        {
            double rx = ((i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - at.X) * PixelArena.FootX, ry = (25 - at.Y) * PixelArena.FootY, l = Math.Max(1e-6, Math.Sqrt(rx * rx + ry * ry));
            (wx, wy) = beat.Value.Act == Act.Shoot ? (rx / l, ry / l) : (Math.Sign(rx == 0 ? 1 : rx), 0);
        }
        // He turns to another of his drawn sides at most eight times a second, so he doesn't flicker between two.
        int Side(double x, double y) => PixelMan.IsSide(x, y) ? x < 0 ? 0 : 1 : y < 0 ? 2 : 3;
        // (The man with the ball never turns his back on it: he backs up with it instead.)
        if (ball is { } b0 && beat is not { Act: Act.Shoot or Act.Dunk or Act.Layup } && Math.Abs(b0.X) > 3 && wx * b0.X < 0) (wx, wy) = (Math.Sign(b0.X), 0);
        if (Side(wx, wy) == Side(m.Fx, m.Fy) || beat is { Act: Act.Dunk or Act.Layup } || Clock - m.Turned > 0.12 || dt == 0 && Clock == 0) { if (Side(wx, wy) != Side(m.Fx, m.Fy)) m.Turned = Clock; (m.Fx, m.Fy) = (wx, wy); }
        // His legs turn over with the distance he covers, backwards when he backs up.
        if (m.Last is { } was)
        {
            double dx = at.X - was.X, dy = at.Y - was.Y, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 4) m.Stride += d * Turn * (dx * PixelArena.FootX * m.Fx + dy * PixelArena.FootY * m.Fy < 0 ? -1 : 1);
        }
        m.Last = at;
        double run = Math.Clamp(speed / 11, 0, 1);
        if (beat is { } b && !(b.Act is Act.Cheer or Act.Screen && speed > 6) && !(b.Act == Act.Cheer && i == f.Holder))
            return new Pose(b.Act, b.Act is Act.Shoot or Act.Dunk or Act.Layup ? PixelMan.Release + t - b.At : t - b.At, PixelBeats.Air(b, t), m.Stride, run, m.Fx, m.Fy, ball);
        if (i == f.Holder) return new Pose(_beats?.Dribbles(i, t) == true ? Act.Dribble : Act.Hold, 0, 0, m.Stride, run, m.Fx, m.Fy, ball);
        if (f.HandsUp.Length > i && f.HandsUp[i]) return new Pose(Act.Contest, 0, 0, m.Stride, run, m.Fx, m.Fy);
        bool defends = i < 5 != f.HomeOffense && f.Script is { } c && t < c.DefenceUntil;
        if (f.Guard == i || defends && speed < 7 && at.DistanceTo(f.Ball) < 13) return new Pose(Act.Guard, 0, 0, m.Stride, run, m.Fx, m.Fy);
        return new Pose(Act.Idle, 0, 0, m.Stride, run, m.Fx, m.Fy);
    }

    /// <summary>In the air at the rim a dunker's body is drawn an arm's length from it (moved at most 8 pixels, and back as he comes down).</summary>
    private static double Lean(ChoreoFrame f, int i, in Pose p)
    {
        if (p.Act != Act.Dunk || p.Air <= 0) return 0;
        // An arm's length short of the rim, on the floor's side of it.
        double gap = PixelArena.Sx(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - (i < 5 ? 12 : -12) - PixelArena.Sx(f.Players[i].X);
        return Math.Clamp(gap, -8, 8) * Math.Min(1, p.Air / 9);
    }

    // ---- the ball
    private ((double X, double Y) At, double Height, int Order) Ball(ChoreoFrame f, Man[] men, Pose[] poses)
    {
        double x = PixelArena.Sx(f.Ball.X), y = PixelArena.Sy(f.Ball.Y), t = f.Time;
        if (f.Holder is >= 0 and < 10)
        {
            var m = men[f.Holder]; var at = f.Players[f.Holder]; double fx = PixelArena.Sx(at.X), fy = PixelArena.Sy(at.Y);
            double air = _beats?.Of(f.Holder, t) is { } b ? PixelBeats.Air(b, t) : 0, h = Lift(f.BallZ, m.Art.WaistAt, m.Art.ReachAt + 2) + air;
            poses[f.Holder] = Strike(f, f.Holder, m, Math.Max(0, 1 / 60.0), (x - fx, y - fy - h + air));
            return ((x, y), h, !PixelMan.IsSide(poses[f.Holder].FaceX, poses[f.Holder].FaceY) && poses[f.Holder].FaceY < 0 && Math.Abs(x - fx) < 5 && poses[f.Holder].Act is not (Act.Shoot or Act.Layup or Act.Dunk) ? -1 : 1);
        }
        if (f.Script is { } c)
            foreach (var s in c.Ball)
                if (s.Mode == BallMode.Shot && t >= s.T0 && t < s.T1)
                {
                    double u = (t - s.T0) / (s.T1 - s.T0), from = PixelArena.Rim; bool dunk = false;
                    if (s.Holder is >= 0 and < 10)
                    {
                        var hit = _beats!.Of(s.Holder, s.T0);
                        dunk = hit is { Act: Act.Dunk };
                        from = men[s.Holder].Art.ReachAt + 2 + (hit is { } b ? PixelBeats.Air(b, s.T0) : 0);
                    }
                    return ((x, y), from + (PixelArena.Rim + 3 - from) * u + Math.Sin(Math.PI * u) * (dunk ? 5 : s.Arc * 6.5), 1);
                }
        return ((x, y), Lift(f.BallZ, 13, PixelArena.Rim + 3), 1);
    }

    private static readonly uint Orange = Hex("#E8752A"), OrangeD = Hex("#A84A18"), OrangeL = Hex("#FFB25E");
    private static void Leather(PixelCanvas c, double x, double y, double t)
    {
        int X = R(x), Y = R(y); uint k = PixelHead.Ink;
        c.Rect(X - 2, Y - 4, 5, 9, k); c.Rect(X - 4, Y - 2, 9, 5, k); c.Rect(X - 3, Y - 3, 7, 7, k);
        c.Rect(X - 3, Y - 2, 7, 5, Orange); c.Rect(X - 2, Y - 3, 5, 7, Orange); c.Rect(X - 2, Y + 2, 5, 2, OrangeD); c.Rect(X - 2, Y - 3, 3, 1, OrangeL); c.Set(X - 3, Y - 2, OrangeL); c.Set(X - 2, Y - 2, OrangeL);
        if ((int)(t * 9) % 2 == 0) { c.Rect(X, Y - 3, 1, 7, OrangeD); c.Rect(X - 3, Y, 7, 1, OrangeD); }
        else for (int i = -2; i <= 2; i++) { c.Set(X + i, Y + i, OrangeD); c.Set(X + i, Y - i, OrangeD); }
    }

    private static void Shadow(PixelCanvas c, double x, double y, double w)
    {
        int X = R(x), Y = R(y);
        for (int j = -2; j <= 2; j++) { int n = R(w) - (Math.Abs(j) == 2 ? 3 : Math.Abs(j) == 1 ? 1 : 0); for (int i = -n; i <= n; i++) c.Dim(X + i, Y + j, 0.66); }
    }
    private static void Ring(PixelCanvas c, double x, double y, PixelKit kit)
    {
        uint col = Luma(kit.Shirt) > 0.6 ? kit.Trim : kit.Shirt;
        for (double a = 0; a < Math.PI * 2; a += 0.05) { int X = R(x + Math.Cos(a) * 11), Y = R(y + Math.Sin(a) * 5); c.Set(X, Y, PixelHead.White); c.Set(X, Y + 1, col); }
    }

    // ---- the hoops
    private void Hoop(PixelCanvas c, bool right, ChoreoFrame f)
    {
        int d = right ? 1 : -1; double rimX = PixelArena.Sx(right ? 88.75 : 5.25); int y = R(PixelArena.Sy(25)), board = R(rimX + d * 9), pole = R(PixelArena.Sx(right ? 94 : 0) + d * 50), k = Shake(right, f);
        var h = _arena.House; uint ink = PixelHead.Ink, steel = Hex("#5B6184"), steelL = Hex("#9AA0C4");
        // The stand, padded in the club's paint, and its arm to the board.
        Shadow(c, pole, y + 6, 14);
        c.Rect(pole - 11, y - 26, 22, 34, ink); c.Rect(pole - 10, y - 25, 20, 32, h.Paint); c.Rect(right ? pole + 5 : pole - 10, y - 25, 5, 32, Shade(h.Paint)); c.Rect(pole - 10, y - 25, 20, 2, h.Trim); c.Rect(pole - 10, y + 5, 20, 2, Shade(h.Paint, 0.6));
        string code = PixelFont.Plain(h.Code.Length > 4 ? h.Code[..4] : h.Code); int cw = PixelFont.Width(code, true);
        PixelFont.Draw(c, code, pole - 3, right ? y - 9 - cw / 2 : y - 9 + cw / 2, h.Lettering, true, 1, right ? 1 : -1);
        for (int j = 0; j < 7; j++) { uint col = j is 0 or 6 ? ink : j == 1 ? steelL : j < 4 ? steel : Shade(steel); c.Line(pole + d * 2, y - 32 + j, board + d * 3, y - 52 + j + k, col); }
        for (int j = 0; j < 4; j++) c.Line(pole - d * 3 + j - 1, y - 26, pole - d * 1 + j - 1, y - 31, j is 0 or 3 ? ink : steel);
        // The board, seen nearly from its edge: glass in a white frame.
        for (int i = -14; i <= 14; i++) c.Rect(R(board - d * i * 0.34) - 1, y - 71 + i + k, 6, 30, ink);
        for (int i = -14; i <= 14; i++)
        {
            int x = R(board - d * i * 0.34); bool e = Math.Abs(i) >= 13;
            c.Rect(x, y - 70 + i + k, 4, 28, e ? PixelHead.White : (i + 30) % 9 < 3 ? Hex("#E3F3FB") : Hex("#B4D3E4"));
            if (!e) { c.Rect(x, y - 70 + i + k, 4, 2, PixelHead.White); c.Rect(x, y - 44 + i + k, 4, 2, PixelHead.White); if (Math.Abs(i) is 5) c.Rect(right ? x : x + 3, y - 60 + i + k, 1, 12, Orange); }
        }
        c.Rect(Math.Min(board, R(rimX + d * 6)), y - PixelArena.Rim + k, Math.Abs(board - R(rimX + d * 6)) + 2, 3, ink); c.Rect(Math.Min(board, R(rimX + d * 6)), y - PixelArena.Rim + 1 + k, Math.Abs(board - R(rimX + d * 6)) + 2, 1, OrangeD);
        // The shot clock over it.
        string clock = f.Script?.ShotClockAt(f.Time) is { } left ? Math.Max(0, Math.Ceiling(left - 1e-6)).ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "";
        c.Rect(board - 7, y - 92 + k, 16, 10, ink); if (clock.Length > 0) PixelFont.Draw(c, clock, board + 1 - PixelFont.Width(clock) / 2, y - 89 + k, Hex("#FF5A48"));
    }

    private void Net(PixelCanvas c, bool right, ChoreoFrame f)
    {
        int x = R(PixelArena.Sx(right ? 88.75 : 5.25)), y = R(PixelArena.Sy(25)) - PixelArena.Rim + Shake(right, f); double age = Scored(right, f), sway = age < 0.45 ? Math.Sin(age * 26) * 2.4 : 0;
        for (int j = 2; j < 16; j++)
        {
            double w = 8.4 - j * 0.36; int dx = R(j > 4 ? sway * j / 11 : 0);
            for (int i = -(int)w; i <= w; i++) if ((i + j + 40) % 4 == 0 || (i - j + 40) % 4 == 0 || Math.Abs(i) > w - 1) c.Set(x + i + dx, y + j, j % 3 != 0 ? PixelHead.White : Hex("#C9C6D2"));
        }
        // The rim: a ring seen from above its height, its near edge over the net.
        for (double a = 0; a < Math.PI * 2; a += 0.04) { int X = R(x + Math.Cos(a) * 9), Y = R(y + Math.Sin(a) * 3.4); c.Rect(X - 1, Y - 1, 3, 3, PixelHead.Ink); }
        for (double a = 0; a < Math.PI * 2; a += 0.04) { int X = R(x + Math.Cos(a) * 9), Y = R(y + Math.Sin(a) * 3.4); c.Set(X, Y, Math.Sin(a) < -0.2 ? OrangeD : Orange); if (Math.Sin(a) > 0.2) c.Set(X, Y - 1, OrangeL); }
    }

    /// <summary>Seconds since a basket went in at this end (long, if none has).</summary>
    private static double Scored(bool right, ChoreoFrame f)
    {
        double age = 99; if (f.Script is not { } c) return age;
        foreach (var b in c.Bursts) if (b.Made && b.At.X > 47 == right && f.Time >= b.T) age = Math.Min(age, f.Time - b.T);
        return age;
    }
    private int Shake(bool right, ChoreoFrame f) => Scored(right, f) is < 0.35 and var s && _beats!.All.Any(b => b.Act == Act.Dunk && Math.Abs(b.End - (f.Time - s)) < 0.05) ? R(Math.Sin(s * 60) * (1 - s / 0.35) * 2) : 0;

    // ---- the crowd, the benches, the words
    /// <summary>The stands answer a basket: the scoring side's people rise, the other's hold their heads, and both settle in a couple of seconds.</summary>
    private void React(ChoreoFrame f, double dt)
    {
        for (int s = 0; s < 2; s++) { _joy[s] = Math.Max(0, _joy[s] - dt * 0.42); _gloom[s] = Math.Max(0, _gloom[s] - dt * 0.5); }
        if (f.Script is not { } c) return;
        foreach (var b in c.Bursts)
        {
            string key = $"{c.Input.Index}|{b.T:0.000}";
            if (!b.Made || f.Time < b.T || f.Time - b.T > 0.4 || _cheered == key) continue;
            _cheered = key;
            var e = c.Moments.Where(m => m.E.Made && Math.Abs(m.T - b.T) < 0.02).Select(m => m.E).FirstOrDefault();
            bool home = e?.Home ?? f.HomeOffense, big = e != null && (Choreography.IsDunk(e) || e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree);
            _joy[home ? 0 : 1] = big ? 1.15 : e?.Kind == PlayKind.FreeThrow ? 0.3 : 0.62; _gloom[home ? 1 : 0] = big ? 0.8 : 0;
            if (big && home) (_shout, _shoutAt) = (Choreography.IsDunk(e!) ? "DUNK!" : "THREE!", Clock);
        }
    }

    private void Bench(PixelCanvas c, ChoreoFrame f)
    {
        var h = _arena.House; int y = PixelArena.Y0 - PixelArena.ApronY - 1;
        if (f.Script?.Input is { Dressed: { } all, HomeDressed: { } ours })
        {
            var off = f.Exits.Select(x => x.Who).ToHashSet();
            string key = string.Join(",", f.Who.Select(p => p.Id)) + "|" + string.Join(",", off.Select(p => p.Id));
            if (key != _benchKey)
            {
                _benchKey = key; _bench = new();
                foreach (bool home in new[] { false, true })
                {
                    var men = all.Where(p => ours.Contains(p) == home && Array.IndexOf(f.Who, p) < 0 && !off.Contains(p)).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(8).ToList();
                    for (int i = 0; i < men.Count; i++) _bench.Add(new PixelFan(PixelSideline.SeatX(home, i + 2), y, _look(men[i]), home ? _home : _away, _number(men[i]), Shade(home ? h.Paint : _away.Trim), men[i].Id));
                }
            }
        }
        foreach (var b in _bench) b.Draw(c, 0, 0, _joy[b.X > PixelArena.X0 + PixelArena.CourtW / 2 ? 0 : 1] * 0.95, 0, Clock);
        // The scorer's table, with three people at it.
        int l = R(PixelArena.Sx(37.5)), w = 19 * PixelArena.FootX;
        _desk ??= Enumerable.Range(0, 3).Select(i => new PixelFan(l + 20 + i * 37, y - 1, PlayerLook.Of(9_200_000 + h.Seed % 997 * 3 + i, i == 1 ? Ethnicity.Caucasian : Ethnicity.African, 45, 180, 85), new PixelKit(Hex("#3B4058"), h.Paint, h.Paint, Suit: true), -1, Hex("#24202E"), i)).ToList();
        foreach (var p in _desk) p.Draw(c, 0, 0, 0, 0, Clock);
        c.Rect(l, y - 15, w, 17, PixelHead.Ink); c.Rect(l + 1, y - 14, w - 2, 3, Hex("#8389AE")); c.Rect(l + 1, y - 11, w - 2, 12, h.Paint);
        string s = PixelFont.Plain(h.Table); bool big = PixelFont.Width(s, true) <= w - 8;
        PixelFont.Draw(c, s, l + w / 2 - PixelFont.Width(s, big) / 2, y - (big ? 9 : 8), h.Lettering, big);
        for (int i = 0; i < 3; i++) { c.Rect(l + 30 + i * 37, y - 18, 8, 5, PixelHead.Ink); c.Rect(l + 31 + i * 37, y - 17, 6, 3, Hex("#9FD8FF")); }
    }
    private List<PixelFan>? _desk;

    private void Tag(PixelCanvas c, ChoreoFrame f, Pose[] poses)
    {
        Tagged = "";
        if (!Names || f.Holder is < 0 or >= 10 || poses[f.Holder].Air > 0) return;
        Tagged = PixelFont.Plain(Lineups.Label(f.Who[f.Holder], f.Who));
        int w = PixelFont.Width(Tagged) + 6, x = R(Feet[f.Holder].X) - w / 2, y = R(Feet[f.Holder].Y) + 7;
        c.Rect(x, y, w, 9, PixelHead.Ink); c.Rect(x, y + 8, w, 1, f.Holder < 5 ? _home.Shirt : _away.Trim);
        PixelFont.Draw(c, Tagged, x + 3, y + 2, PixelHead.White);
    }

    private void Pops(PixelCanvas c, ChoreoFrame f)
    {
        void Word(string s, double x, double y, uint col, int k)
        {
            int X = R(x) - PixelFont.Width(s, true, k) / 2, Y = R(y);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 2; dy++) PixelFont.Draw(c, s, X + dx, Y + dy, PixelHead.Ink, true, k);
            PixelFont.Draw(c, s, X, Y, col, true, k);
        }
        if (f.Script is not { } sc) return;
        foreach (var (t, e) in sc.Moments)
        {
            double age = f.Time - t; if (!e.Made || age is < 0 or > 1.1) continue;
            int pts = e.Kind == PlayKind.FreeThrow ? 1 : e.Kind != PlayKind.Shot ? 0 : e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree ? 3 : 2; if (pts == 0) continue;
            Word("+" + pts, PixelArena.Sx(e.Home ? 88.75 : 5.25) + (e.Home ? -16 : 16), PixelArena.Sy(25) - PixelArena.Rim - 30 - age * 12, Hex("#FFD35C"), 2);
        }
        if (Words && f.Stop is { } stop && f.StopAge < 1) Word(stop.Kind == FlashKind.Block ? "BLOCK" : "STEAL", PixelArena.Sx(f.StopAt.X), PixelArena.Sy(f.StopAt.Y) - 52 - f.StopAge * 8, PixelHead.White, 1);
    }
}
