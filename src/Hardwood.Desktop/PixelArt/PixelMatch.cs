using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V1 (`claude/danny-pixel-match-view-dec25.md`): the match in pixels. It takes the same <see cref="ChoreoFrame"/> the disc view does and draws it as people: everybody is where
/// the frame says, and the picture adds poses only (the one exception: a dunker in the air leans up to 8 pixels, 1.3 feet, to an arm's length from the rim; in a euro step a man's body goes up to a foot to the side over feet that stay: <see cref="PixelSteps"/>). It reads the game and never writes to it or draws from its random
/// streams. No UI types: <see cref="Frame"/> is a plain picture for a control to show.
/// </summary>
public sealed partial class PixelMatch
{
    private sealed class Man { public double Vx, Vy; public required PixelMan Art; public double Stride, Turned = -9; public double Fx, Fy = 1, Ex, Ey = 1, Glanced = -9, Bumped = -9, Hit, Rock, Guarded = -9, Wanted, Held; public int Want = -1; public Act Was; public Spot? Left; public bool Known, Watches, Half; public readonly PixelGait Gait = new(); public ShotForm Form; }

    private readonly Dictionary<Player, Man> _men = new();
    private readonly PixelArena _arena;
    private readonly Func<Player, PlayerLook> _look; private readonly Func<Player, int> _number;
    private readonly PixelKit _home, _away;
    /// <summary>Visual run V23: the officials: two in college, three in the pros.</summary>
    public PixelOfficials Officials { get; }
    private readonly List<PixelFan> _photographers = new();
    /// <summary>Visual run V18: the ushers, the carts, the shirt stand and the children's cards.</summary>
    public PixelGuests Guests { get; }
    /// <summary>Visual run V20: the owner's suite, the man who leads the songs, a country's great flags.</summary>
    public PixelFolk Folk { get; }
    /// <summary>Visual run V22: the players' tunnel and the people over it.</summary>
    public PixelTunnel Tunnel { get; }
    private readonly PixelSideline _side; private string _shout = ""; private double _shoutAt = -9;
    /// <summary>Visual run V2: the people at work round the floor.</summary>
    public PixelSideline Sideline => _side;
    private PixelBeats? _beats; private double _last, _dt; private string _cheered = "";
    private readonly double[] _joy = new double[2], _gloom = new double[2];

    public PixelCanvas Frame { get; } = new(PixelArena.W, PixelArena.H);
    public PixelArena Arena => _arena;
    /// <summary>The picture's own clock (seconds of play drawn), for the men's poses and turns: it stands still while the game is paused.</summary>
    public double Clock { get; private set; }
    /// <summary>Visual run V6: seconds as they pass for the one watching, at any speed of play: the stands, the benches, the boards and the points go by it, so a crowd at 8x claps as it does at 1x.</summary>
    public double RealClock { get; private set; }
    /// <summary>How many seconds of play go by in one of his.</summary>
    public double Pace { get; set; } = 1;
    /// <summary>Visual run V6: the names, lines, dots and bars the Filters list asks for.</summary>
    public PixelMarks Marks { get; }
    /// <summary>Visual run V8: what the stands do together.</summary>
    public PixelCrowd Crowd { get; }
    /// <summary>What everybody did in the last frame (tests read it).</summary>
    public Act[] Acts { get; } = new Act[10];
    public Pose[] Poses { get; private set; } = new Pose[10];
    /// <summary>Visual run V3: where a man's hands are, from his feet (tests read it).</summary>
    public ((double X, double Y) Left, (double X, double Y) Right) HandsOf(Player p) => _men.TryGetValue(p, out var m) ? m.Art.Hands : default;
    /// <summary>Where each man's feet were drawn in the last frame, before any jump (art pixels).</summary>
    public (double X, double Y)[] Feet { get; } = new (double X, double Y)[10];
    /// <summary>Where the ball was drawn (art pixels).</summary>
    public (double X, double Y) BallAt { get; private set; }
    public PixelMatch(PixelArena arena, PixelKit home, PixelKit away, Func<Player, PlayerLook> look, Func<Player, int> number)
    {
        (_arena, _home, _away, _look, _number) = (arena, home, away, look, number);
        Officials = new PixelOfficials(arena.House.Seed, arena.House.Lines == PixelLines.College ? 2 : 3);
        int i = 0;
        foreach (int dir in new[] { 1, -1 }) foreach (int y in new[] { 170, 186, 292, 308 }) if (!(dir > 0 && y > 200 && arena.House.Night is { Ultras: true }))   // (the man who leads the songs stands there)
            _photographers.Add(new PixelFan(dir > 0 ? PixelArena.X0 - PixelArena.ApronX - 11 : PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 11, y, dir, Hex("#343A63"), arena.House.Seed + 31 * ++i));
        _side = new PixelSideline(arena); Crowd = new PixelCrowd(arena); Marks = new PixelMarks(arena.House, home, away); _benches = new PixelBench(arena, home, away, look, number); Guests = new PixelGuests(arena, home, number); Folk = new PixelFolk(arena); Tunnel = new PixelTunnel(arena);
    }

    /// <summary>The man on the floor nearest a point of the picture, within half a body of it; null on the empty floor.</summary>
    public int ManAt(double x, double y)
    {
        // (His name is his too. A man in the air is where he is drawn, not over his feet's place on the floor.)
        if (Marks.NameAt(x, y) is >= 0 and var named) return named;
        int best = -1; double near = 15;
        for (int i = 0; i < 10; i++) { double dx = _drawn[i].X - x, dy = (_drawn[i].Y - _drawn[i].Air - 15 - y) * 0.75, d = Math.Sqrt(dx * dx + dy * dy); if (d < near) (best, near) = (i, d); }
        return best;
    }

    /// <summary>Visual run V26: where a man was drawn last, his feet and any lean (tests read it).</summary>
    public (double X, double Y) DrawnAt(int slot) => (_drawn[slot].X, _drawn[slot].Y);
    private readonly (double X, double Y, double Air, int Tall)[] _drawn = new (double, double, double, int)[10];

    private Man Of(Player p, bool home) => _men.TryGetValue(p, out var m) ? m : _men[p] = new Man { Art = new PixelMan(_look(p), home ? _home : _away, _number(p)) { Captain = People.Captains.Contains(p.Id), NightShoes = PixelWear.Shoes(_arena.House.Night?.Theme, p.Id, home ? _home : _away), Sore = People.Carrying.TryGetValue(p, out var sore) ? sore : null }, Form = LineRoutine.FormOf(p) };

    /// <summary>The height of the ball above the floor, in art pixels, for the choreography's own heights (0 the floor, 0.6 a man's waist, 1 over his head or at the rim).</summary>
    private static double Lift(double z, double waist, double top) => z <= 0.6 ? 3 + z / 0.6 * (waist - 3) : z <= 1 ? waist + (z - 0.6) / 0.4 * (top - waist) : top + (z - 1) * 13;

    /// <summary>Draws the moment.</summary>
    public PixelCanvas Draw(ChoreoFrame f)
    {
        var to = Frame; var a = _arena; LeaveStage();
        double t = f.Time;
        bool same = _beats != null && ReferenceEquals(_beats.Script, f.Script);
        double dt = same ? Math.Clamp(t - _last, 0, 0.25) : f.Script == null ? 0 : 1 / 60.0;
        if (!same) { Carry(f); Toss(f); Breaks(f); _beats = f.Script == null ? null : new PixelBeats(f.Script); Feud(); NewTrip(f); }
        bool skipped = !same || Math.Abs(t - _last) > 1, first = _beats == null || Clock == 0;
        double before = same ? _last : t - 0.4; Celebrate(f); _last = t; Clock += dt; _dt = dt; double real = dt / Math.Max(1, Pace); RealClock += real;
        React(f, real); Announce(f); Surge(f, before); Crowd.Follow(f, _beats, Final(f), _joy, real, RealClock, skipped && (first || t > 1)); Catching(t);

        Array.Copy(a.Still.Px, to.Px, to.Px.Length);
        Crowd.Draw(to, false, _joy, _gloom, RealClock); Guests.Draw(to, _joy, RealClock); Folk.Draw(to, f.HomeScore - f.AwayScore, Final(f) != null, _joy, Crowd.Song, RealClock);
        bool early = f.Script is { Input.Index: <= 1 } && a.House.Night is { Shared: false, Split: false, Nation: false }; Tunnel.Draw(to, Final(f) != null && f.HomeScore > f.AwayScore ? Math.Max(0.6, _joy[0]) : _joy[0], early ? Math.Clamp(9 - RealClock, 0, 1) : 0, early ? Math.Clamp(1 - RealClock / 6, 0, 1) : 0, RealClock);
        a.Hall.Screen(to, f.HomeScore, f.AwayScore, f.Clock, Shouted(true), RealClock);
        PixelNight.Lights(to, a.House.Night?.Theme, RealClock);
        foreach (var flag in a.Flags) flag.Draw(to, _joy[flag.Home ? 0 : 1], RealClock);
        Crowd.Banner(to, RealClock);
        foreach (var p in _photographers) p.Draw(to, 0, 0, 0, 0, RealClock);
        foreach (var sign in a.Signs) if (!Before(sign) && !((Crowd.OnTheFloor > 0 || Crowd.Hangs > 0) && sign.Home && sign.X < PixelArena.X0 - PixelArena.ApronX) && sign.Up(_joy[sign.Home ? 0 : 1], RealClock, a.Signs.Count / 2)) sign.Draw(to, _joy[sign.Home ? 0 : 1], RealClock);
        Crowd.Ball(to, _beats?.Huddled(t) == true, RealClock); Reach(to, t);
        _side.Far(to, f, _joy, _gloom, Shouted(false), RealClock);
        _benches.Draw(to, f, People, _been, _lastOn, _joy, Over(f), RealClock); Table(to);
        _side.Coaches(to, f, _joy, _gloom, RealClock);

        // ---- everybody on the floor
        var poses = new Pose[10]; var men = new Man[10]; var ys = new double[10];
        for (int i = 0; i < 10; i++) { men[i] = Of(f.Who[i], i < 5); }
        var (ball, bz, order) = Ball(f, men, poses); if (f.Holder < 0) (ball, bz) = InTheStands(f, ball, bz); _loose = f.Holder < 0 ? (ball.X, ball.Y, bz) : null;
        for (int i = 0; i < 10; i++) if (i != f.Holder) poses[i] = Strike(f, i, men[i], dt, null);
        Touch(f, men, poses, dt); Meet(f, poses); Condition(f, men, poses);
        Poses = poses;
        for (int i = 0; i < 10; i++)
        {
            double x = PixelArena.Sx(f.Players[i].X), y = PixelArena.Sy(f.Players[i].Y);
            Feet[i] = (x, y); Acts[i] = poses[i].Act; ys[i] = y;
        }
        Officials.Follow(f, _beats, skipped && (first || t > 1), dt);

        bool OnFloor(int x, int y) => x >= PixelArena.X0 && x < PixelArena.X0 + PixelArena.CourtW && y > PixelArena.Y0 && y < PixelArena.Y0 + PixelArena.CourtH;
        Marks.Floor(to, f);
        for (int i = 0; i < 10; i++) Shadow(to, Feet[i].X, Feet[i].Y, 7 - Math.Min(3, poses[i].Air / 5) + Wider(poses[i]));
        if (!OffTheFloor(ball.X)) SoftShadow(to, ball.X, ball.Y, bz);
        if ((Marks.Show & Controls.CourtMarks.Ball) != 0 && f.Holder >= 0) Ring(to, Feet[f.Holder].X, Feet[f.Holder].Y, f.Holder < 5 ? _home : _away);

        var draw = new List<(double Y, int What)>();
        for (int i = 0; i < 10; i++) draw.Add((ys[i], i));
        draw.Add((PixelArena.Sy(25) - 13, 20)); draw.Add((PixelArena.Sy(25) + 1, 21));
        if (f.Holder < 0) draw.Add((ball.Y + 0.1, 30));
        foreach (var x in f.Exits) draw.Add((PixelArena.Sy(x.At.Y), 40 + IndexOf(f.Exits, x)));
        Helpers(f, dt); for (int s = 0; s < 2; s++) if (_help[s].Out) draw.Add((_help[s].Y, 60 + s));
        foreach (var (y, i) in Crowd.Runners()) draw.Add((y, 100 + i));
        if (Officials.UnderTheBasket is { } lead) draw.Add((lead, 90)); draw.Add((PixelArena.Y0 - 3, 91));
        foreach (var (_, what) in draw.OrderBy(d => d.Y).ThenBy(d => d.What))
        {
            if (what < 10)
            {
                double lean = Lean(f, what, poses[what].Act, poses[what].Air);
                bool behind = what == f.Holder && order < 0;
                if (behind) Leather(to, ball.X, ball.Y - bz, t);
                var over = poses[what].Sway; double mx = Feet[what].X + lean + over.X, my = Feet[what].Y + over.Y;
                men[what].Art.Draw(to, mx, my, poses[what], Clock);
                men[what].Art.Reflect(to, mx, my, poses[what].Air, OnFloor);
                Marks.Bar(to, f, what, Feet[what].X, Feet[what].Y); _drawn[what] = (mx, my, poses[what].Air, men[what].Art.Tall);
                if (what == f.Holder && !behind) Leather(to, ball.X, ball.Y - bz, poses[what].Act == Act.Twirl ? t * 3 : t);
            }
            else if (what == 20) { Hoop(to, false, f); Hoop(to, true, f); }
            else if (what == 21) { Net(to, false, f); Net(to, true, f); }
            else if (what == 30) Leather(to, ball.X, ball.Y - bz, t);
            else if (what == 90) Officials.Lead(to, Clock); else if (what == 91) Officials.Across(to, Clock);
            else if (what >= 100) Crowd.Runner(to, what - 100, RealClock);
            else if (what >= 60) Help(to, what - 60, dt);
            else
            {
                var x = f.Exits[what - 40]; var m = Of(x.Who, x.Home);
                double ex = PixelArena.Sx(x.At.X), ey = PixelArena.Sy(x.At.Y); 
                if (dt > 0) { (m.Vx, m.Vy) = m.Left is { } l ? ((x.At.X - l.X) / dt, (x.At.Y - l.Y) / dt) : (0, 0); m.Left = x.At; }
                bool across = Math.Abs(m.Vx) > Math.Abs(m.Vy); double way = across ? Math.Sign(m.Vx) : 0, up = across ? 0 : -1;
                m.Gait.Step(ex, ey, m.Vx, m.Vy, 0, 0, way, up, 1.4, false, false, dt);
                m.Art.Draw(to, ex, ey, new Pose(Act.Idle, 0, 0, 0, 0, way, up, Gait: m.Gait), Clock);
            }
        }
        BallAt = (ball.X, ball.Y - bz);
        Officials.Beside(to, Clock);
        _side.Near(to, f, _joy, _beats?.Stops(f.Time) == true, RealClock);
        Crowd.Draw(to, true, _joy, _gloom, RealClock);
        Marks.Label(to, f, _drawn, RealClock, skipped);
        // (A name never hides the ball.)
        bool hidden = f.Holder >= 0 && order < 0; for (int i = 0; i < 10 && f.Holder >= 0; i++) hidden |= i != f.Holder && _drawn[i].Y > Feet[f.Holder].Y && Math.Abs(_drawn[i].X - ball.X) < 9 && ball.Y - bz > _drawn[i].Y - _drawn[i].Air - _drawn[i].Tall && ball.Y - bz < _drawn[i].Y;   // (a man in front of it does)
        if (!hidden) foreach (var n in Marks.Names) if (ball.X > n.X - 4 && ball.X < n.X + n.W + 4 && ball.Y - bz > n.Y - 4 && ball.Y - bz < n.Y + n.H + 4) { Leather(to, ball.X, ball.Y - bz, t); break; }
        Tosses(to, f); Pops(to, f); Cloth(to); Wipe(to);
        return to;
    }

    private static int IndexOf(IReadOnlyList<ExitingPlayer> all, ExitingPlayer x) { for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], x)) return i; return 0; }

    // ---- the poses
    /// <summary>Which of a man's four drawn sides a direction shows: 0 left, 1 right, 2 his back, 3 his front.</summary>
    private static int SideOf(double x, double y) => PixelMan.IsSide(x, y) ? x < 0 ? 0 : 1 : y < 0 ? 2 : 3;
    /// <summary>The side to draw next: the one shown stays while the direction is near its edge, so he doesn't flicker between two, and a man who turns about shows his front or back on the way.</summary>
    private static int Turned(int was, double x, double y)
    {
        double ax = Math.Abs(x), ay = Math.Abs(y);
        bool side = was < 2 ? ax > ay * 0.6 : ax > ay * 1.05; int now = side ? x < 0 ? 0 : 1 : y < 0 ? 2 : 3;
        return was + now == 1 ? y < 0 ? 2 : 3 : was + now == 5 ? x < 0 ? 0 : 1 : now;
    }
    private static (double X, double Y) Shown(int side, double x, double y) => SideOf(x, y) == side ? (x, y) : side switch { 0 => (-1, 0), 1 => (1, 0), 2 => (Math.Sign(x) * 0.35, -1), _ => (Math.Sign(x) * 0.35, 1) };
    private static (double X, double Y) Unit(double x, double y) { double l = Math.Sqrt(x * x + y * y); return l < 1e-6 ? (0, 1) : (x / l, y / l); }
    private static (double X, double Y) Towards(Spot a, Spot b) => Unit((b.X - a.X) * PixelArena.FootX, (b.Y - a.Y) * PixelArena.FootY);

    private Pose Strike(ChoreoFrame f, int i, Man m, double dt, (double X, double Y)? ball)
    {
        double t = f.Time, speed = f.Speeds.Length > i ? f.Speeds[i] : 0;
        var at = f.Players[i]; var toBall = Towards(at, f.Ball);
        var (wx, wy) = Unit(Math.Cos(f.Headings[i]) * PixelArena.FootX, Math.Sin(f.Headings[i]) * PixelArena.FootY);
        var beat = _beats?.Of(i, t) ?? Carried(f, i); bool shoots = beat is { Act: Act.Shoot or Act.Dunk or Act.Layup };
        // Off the ball a man standing about, or drifting, watches it; at a run he looks where he goes. (A defender's heading already does this.)
        m.Watches = speed < (m.Watches ? 4.5 : 3);
        if (i != f.Holder && i < 5 == f.HomeOffense && m.Watches && at.DistanceTo(f.Ball) > 1.5) (wx, wy) = toBall;
        // A shooter looks at the rim; a man throwing it, at the man he throws it to.
        if (shoots) { var rim = Towards(at, new Spot(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)); (wx, wy) = beat!.Value is { Act: Act.Shoot, Shot: ShotKind.Plain } ? rim : beat.Value.Shot == ShotKind.Hook ? (0.3 * Math.Sign(rim.X), 1) /* (his shoulder to it) */ : ((rim.X < 0 ? -1 : 1) * (beat.Value is { Act: Act.Dunk, Style: DunkStyle.Reverse } or { Shot: ShotKind.Reverse } && t > beat.Value.At - 0.24 ? -1 : 1), 0); }   // (a reverse: his back to the rim)
        else if (beat is { Act: Act.Fall or Act.Dive } low) (wx, wy) = (PixelContact.At(low, t, 8, 8).Way < 0 ? -1 : 1, 0);   // (visual run V27)
        else if (beat is { Act: Act.Box, With: >= 0 } holds) (wx, wy) = Towards(f.Players[holds.With], at);   // (his back to his man)
        else if (beat is { Act: Act.Crash, With: >= 0 } kept) (wx, wy) = Towards(at, f.Players[kept.With]);
        else if (beat is { Act: Act.Hop }) (wx, wy) = Towards(at, new Spot(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25));   // (visual run V25: square to the rim)
        else if (beat is { Act: Act.Post }) { var rim = Towards(at, new Spot(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)); (wx, wy) = (-rim.X, -rim.Y); }   // his back to the rim
        else if (beat is { Act: Act.Pass, Pass: PassKind.NoLook or PassKind.Behind } sly) (wx, wy) = sly.Faces;   // (visual run V24)
        else if (beat is { Act: Act.Pass or Act.Inbound, With: >= 0 } p) (wx, wy) = Towards(at, f.Players[p.With]);
        else if (beat is { Act: Act.Catch or Act.Reach or Act.Rebound or Act.Call or Act.Scoop } && at.DistanceTo(f.Ball) > 1.5) (wx, wy) = toBall;
        else if (beat is { } said && Speaks(f, said) is { } way) (wx, wy) = way;   // (visual run V17)
        // (The man with the ball never turns his back on it: he backs up with it instead.)
        if (ball is { } b0 && !shoots && beat is not ({ Act: Act.Post or Act.Fall or Act.Dive } or { Act: Act.Pass, Pass: not PassKind.Chest }) && Math.Abs(b0.X) > 3 && wx * b0.X < 0) (wx, wy) = (Math.Sign(b0.X), 0);
        int was = SideOf(m.Fx, m.Fy), now = Turned(was, wx, wy); bool first = !m.Known; (m.Known, m.Left) = (true, null);
        if (first || beat is { Act: Act.Dunk or Act.Layup or Act.Fall or Act.Dive }) { m.Turned = Clock; (m.Fx, m.Fy) = (wx, wy); }
        // (He turns when a new side has been the right one for a moment; the half-way side of a man turning about goes by quicker.)
        if (now == was) m.Want = -1; else if (now != m.Want) (m.Want, m.Wanted) = (now, Clock);
        if (first || beat is { Act: Act.Dunk or Act.Layup or Act.Fall or Act.Dive }) { }
        else if (now == was || Clock - m.Wanted >= (shoots ? 0 : 0.1) && Clock - m.Turned > (m.Half ? 0.07 : 0.16)) { if (now != was) (m.Turned, m.Half) = (Clock, now != SideOf(wx, wy)); (m.Fx, m.Fy) = Shown(now, wx, wy); }
        // His head follows the ball as far as his neck lets it.
        (double X, double Y) eyes = i == f.Holder || shoots || at.DistanceTo(f.Ball) < 1.5 ? (m.Fx, m.Fy) : beat is { Act: Act.Stare or Act.Bump, With: >= 0 } him1 ? Towards(at, f.Players[him1.With]) : toBall;
        if (beat is { Pass: PassKind.NoLook, With: >= 0 } no) { var there = Towards(at, f.Players[no.With]); eyes = Unit(m.Fx - there.X, m.Fy - there.Y); }   // (anywhere but at him)
        if (eyes.X * m.Fx + eyes.Y * m.Fy < -0.25) eyes = (m.Fx, m.Fy);
        int saw = SideOf(m.Ex, m.Ey), sees = Turned(saw, eyes.X, eyes.Y);
        if (first || sees == saw || Clock - m.Glanced > 0.22) { if (sees != saw) m.Glanced = Clock; (m.Ex, m.Ey) = first ? eyes : Shown(sees, eyes.X, eyes.Y); }
        if (m.Ex * m.Fx + m.Ey * m.Fy < -0.75) (m.Ex, m.Ey, m.Glanced) = (m.Fx, m.Fy, Clock);

        Act act = Act.Idle; double when = 0, air = 0; var hands = ball;
        bool defends = i < 5 != f.HomeOffense && f.Script is { } c && t < c.DefenceUntil;
        if (beat is { } b && !(b.Act is Act.Cheer or Act.Screen && speed > 6) && !(b.Act == Act.Stare && speed > StareUnder) && !(b.Act is Act.Cheer or Act.Three && i == f.Holder) && !(b.Act == Act.Catch && i == f.Holder))
        {
            (act, when, air) = (b.Act, b.Act is Act.Shoot or Act.Dunk or Act.Layup ? PixelMan.Release + t - b.At : t - b.At, PixelBeats.Air(b, t));
            if (act is Act.Catch or Act.Reach or Act.Scoop && ball == null) { double x = (f.Ball.X - at.X) * PixelArena.FootX, y = (f.Ball.Y - at.Y) * PixelArena.FootY; hands = (x, act == Act.Scoop ? y - Lift(f.BallZ, m.Art.WaistAt, m.Art.ReachAt + 2) : y); }
            else if (act == Act.Dunk) hands = AtTheRim(f, i, b, ball, air);
            else if (act == Act.Block) hands = _loose is { } l ? (l.X - PixelArena.Sx(at.X) - Lean(f, i, act, air), l.Y - PixelArena.Sy(at.Y) - l.High + air) : null;
            else if (act == Act.Hop && when < 0) (act, when) = (_beats!.Dribbles(i, t) ? Act.Dribble : Act.Hold, (f.Ball.Y - at.Y) * PixelArena.FootY);
        }
        else if (i == f.Holder) { act = _beats?.Dribbles(i, t) == true ? Act.Dribble : Act.Hold; when = (f.Ball.Y - at.Y) * PixelArena.FootY; }
        else if (f.HandsUp.Length > i && f.HandsUp[i]) act = Act.Contest;
        else if (f.Holder < 0 && _beats?.Boxing(t) == true && !_beats.Boxed(i, t) && speed < 7 && at.DistanceTo(new Spot(f.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)) < 15 && Nearest(f, i) < 5) act = Act.Seal;
        else if (_beats?.AtTheLine(i, t) == true && speed < 2) act = at.DistanceTo(new Spot(f.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)) < 17 ? Act.Ready : Breath(f, i);
        else
        {
            // He gets down into his stance near the ball, and stays in it a moment when play moves off.
            if (f.Guard == i || defends && speed < 9 && at.DistanceTo(f.Ball) < 13) m.Guarded = Clock;
            if (defends && speed < 11 && Clock - m.Guarded < 0.35) act = Act.Guard;
            else if (speed < 1.2 && _beats?.Dead(t) == true && !_beats.Stops(t)) act = Breath(f, i);
        }
        // (What he does between two of the game's moments isn't changed for less than a blink.)
        if (m.Was is Act.Idle or Act.Guard or Act.Contest or Act.Rest or Act.Hips or Act.Ready && beat == null && i != f.Holder && Clock - m.Held < 0.2) act = m.Was;
        if (act != m.Was) (m.Was, m.Held) = (act, Clock);
        // His feet: the simulation's own speed and change of speed at this moment.
        double vx = 0, vy = 0, px = 0, py = 0;
        if (f.Script is { } s)
        {
            (vx, vy) = s.VelocityOf(i, t);
            var (a, z) = (s.VelocityOf(i, Math.Max(0, t - 0.08)), s.VelocityOf(i, Math.Min(s.Length, t + 0.08))); (px, py) = ((z.X - a.X) / 0.16, (z.Y - a.Y) / 0.16);
        }
        m.Gait.Step(PixelArena.Sx(at.X), PixelArena.Sy(at.Y), vx, vy, px, py, m.Fx, m.Fy, PixelMan.StandWide(act), act is Act.Guard or Act.Seal or Act.Post or Act.Call or Act.Box, air > 0, dt);
        return new Pose(act, when, air, 0, Math.Clamp(speed / 11, 0, 1), m.Fx, m.Fy, hands, m.Gait, Eyes: (m.Ex, m.Ey))
        {
            Form = PixelShots.FormOf(beat?.Shot ?? ShotKind.Plain, m.Form), Shot = beat?.Shot ?? ShotKind.Plain, Pass = beat?.Pass ?? PassKind.Chest, Throws = beat is { Act: Act.Pass, With: >= 0 } thrown ? Towards(at, f.Players[thrown.With]) : beat is { Shot: ShotKind.Hook } ? (i < 5 ? 1 : -1, 0) : beat is { Act: Act.Hop } hop ? Unit(hop.Off.X * PixelArena.FootX, hop.Off.Y * PixelArena.FootY) : default, Sway = SwayOf(i, t), Block = beat?.Block ?? BlockKind.None, Chases = beat?.Chases == true, Low = beat is { Act: Act.Fall or Act.Dive } ? beat : null, Into = beat is { Act: Act.Box or Act.Crash } leans ? PixelContact.Ease(leans, t) : 0, Raise = i == f.Holder && act is Act.Dribble or Act.Hold && _beats?.Calls(i, t) == true,
            Points = beat is { Act: Act.Thank or Act.Five, With: >= 0 } to ? Towards(at, f.Players[to.With]) : act is Act.Idle or Act.Guard && _beats?.PointsAt(i, t) is >= 0 and var him ? Towards(at, f.Players[him]) : null,
        };
    }

    /// <summary>Visual run V25: how far his body is over to a side of his feet in a euro step (art pixels).</summary>
    private (double X, double Y) SwayOf(int slot, double t) => _beats?.Euro(slot, t) is { } e ? PixelSteps.Sway(e, t) : Hips(slot, t);

    private static double Nearest(ChoreoFrame f, int i) { double near = 99; for (int k = 0; k < 5; k++) near = Math.Min(near, f.Players[i < 5 ? 5 + k : k].DistanceTo(f.Players[i])); return near; }

    /// <summary>Two men of the two sides against each other: whoever is run into is rocked back for a moment, and two who hold their ground (a man backing in, a box-out) lean on each other. Their feet don't move for it.</summary>
    private void Touch(ChoreoFrame f, Man[] men, Pose[] poses, double dt)
    {
        if (f.Script is not { } s) return;
        Span<double> rock = stackalloc double[10]; rock.Clear();
        for (int i = 0; i < 5; i++) for (int j = 5; j < 10; j++)
        {
            var (a, b) = (f.Players[i], f.Players[j]); double d = a.DistanceTo(b);
            if (d > 2.7 || poses[i].Air > 0 || poses[j].Air > 0) continue;
            var (va, vb) = (s.VelocityOf(i, f.Time), s.VelocityOf(j, f.Time)); double nx = (b.X - a.X) / Math.Max(0.1, d), ny = (b.Y - a.Y) / Math.Max(0.1, d), closing = (va.X - vb.X) * nx + (va.Y - vb.Y) * ny;
            if (closing > 5 && Math.Abs(nx) > 0.3)
            {
                // The slower of the two takes it.
                bool first = va.X * va.X + va.Y * va.Y < vb.X * vb.X + vb.Y * vb.Y; var hit = men[first ? i : j];
                if (Clock - hit.Bumped > 0.6) (hit.Bumped, hit.Hit) = (Clock, first ? -Math.Sign(nx) : Math.Sign(nx));
            }
            else if (closing > -2 && Math.Abs(nx) > 0.3 && (poses[i].Act is Act.Seal or Act.Screen or Act.Box || poses[j].Act is Act.Seal or Act.Screen or Act.Box || i == f.Holder && poses[i].Act is Act.Dribble or Act.Post || j == f.Holder && poses[j].Act is Act.Dribble or Act.Post))
                (rock[i], rock[j]) = (1.2 * Math.Sign(nx), -1.2 * Math.Sign(nx));
        }
        for (int i = 0; i < 10; i++)
        {
            var m = men[i]; if (Clock - m.Bumped is >= 0 and < 0.3 and var age) rock[i] = m.Hit * 2.4 * Math.Sin(Math.PI * age / 0.3);
            m.Rock += (rock[i] - m.Rock) * (1 - Math.Exp(-dt / 0.05)); poses[i] = poses[i] with { Rock = m.Rock };
        }
    }

    /// <summary>In the air at the rim a dunker's body is drawn an arm's length from it (moved at most 8 pixels, and back as he comes down).</summary>
    private double Lean(ChoreoFrame f, int i, Act act, double air)
    {
        if (act is not (Act.Dunk or Act.Block) || air <= 0) return 0;
        if (act == Act.Block) return _beats?.Of(i, f.Time) is { Block: BlockKind.Pin } pin ? Math.Clamp(PixelArena.Sx(i >= 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - (i >= 5 ? 8 : -8) - PixelArena.Sx(f.Players[i].X), -8, 8) * PixelRim.Over(pin, f.Time, air) : 0;   // (visual run V26: to the glass)
        // An arm's length short of the rim, on the floor's side of it.
        double gap = PixelArena.Sx(i < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - (i < 5 ? 12 : -12) - PixelArena.Sx(f.Players[i].X);
        return Math.Clamp(gap, -8, 8) * Math.Min(1, air / 9);
    }

    // ---- the ball
    private ((double X, double Y) At, double Height, int Order) Ball(ChoreoFrame f, Man[] men, Pose[] poses)
    {
        double x = PixelArena.Sx(f.Ball.X), y = PixelArena.Sy(f.Ball.Y), t = f.Time; _slam = null;
        if (f.Holder is >= 0 and < 10)
        {
            var m = men[f.Holder]; var at = f.Players[f.Holder]; double fx = PixelArena.Sx(at.X), fy = PixelArena.Sy(at.Y);
            double air = _beats?.Of(f.Holder, t) is { } b ? PixelBeats.Air(b, t) : 0, h = Lift(f.BallZ, m.Art.WaistAt, m.Art.ReachAt + 2) + air;
            // Visual run V11: over his head for a throw-in; on the far side of him from the man he is backing in.
            if (_beats?.Of(f.Holder, t) is { Act: Act.Inbound } inb) { double over = PixelMoves.Over(inb, t); h += (m.Art.ReachAt + 1 - h) * over; x += Ahead(f, inb) * over; }   // (a little in front of him, so his arms show)
            else if (_beats?.Of(f.Holder, t) is { Act: Act.Post } post)
            {
                double rx = (f.Holder < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - at.X, ry = 25 - at.Y, far = Math.Max(0.5, Math.Sqrt(rx * rx + ry * ry)), way = ((f.Ball.X - at.X) * rx + (f.Ball.Y - at.Y) * ry) / far;
                if (way > 0) { double k = 2 * way * PixelMoves.Shield(post, t) / far; x -= rx * k * PixelArena.FootX; y -= ry * k * PixelArena.FootY; }
            }
            if (_beats?.Of(f.Holder, t) is { Act: Act.Dunk } up) { double since = up.Lobbed > 0 ? up.Lobbed : up.From; var (sx, sy) = PixelDunk.Swing(up.Style, (t - since) / (up.At - since)); x += sx * (f.Holder < 5 ? 1 : -1); h += sy; }
            // Visual run V23: his own way up to the release, and the ball flipped up at the line.
            if (_beats?.Rising(f.Holder, t) is { } shot) { var (on, more) = PixelForms.Shift(PixelShots.FormOf(shot.Shot, m.Form), shot, t, m.Art.ReachAt + 2 - m.Art.WaistAt); x += on * RimSide(f.Holder, at); h += more; }
            else if (_beats?.Of(f.Holder, t) is { Act: Act.Twirl } flip) h += PixelForms.Tossed(flip, t);
            // Visual run V24: a shot of another sort, a pass that isn't from his chest.
            bool behind = false; if (_beats?.Of(f.Holder, t) is { } now && now.Shot != ShotKind.Plain) { var (on, more) = PixelShots.Shift(now, t); x += on * (f.Holder < 5 ? 1 : -1); h += more; }
            else if (_beats?.Of(f.Holder, t) is { Act: Act.Pass } sent) { var (dx, dy, over) = PixelPasses.Carry(sent, t); x += dx; y += dy; h += (m.Art.ReachAt + 1 - h) * over; behind = sent.Pass == PassKind.Behind && t > sent.At - 0.12; }
            // Visual run V25: a euro step: with his body, and from hip to hip.
            if (_beats?.Euro(f.Holder, t) is { } round) { var (sx, sy) = PixelSteps.Sway(round, t); var (ox, oy) = PixelSteps.Sweep(round, t); x += sx + ox; y += sy + oy; fx += sx; fy += sy; }
            if (_beats?.Lob(f.Holder, t) is { } lob) h = m.Art.ReachAt + 2 + PixelBeats.Air(lob, t) + PixelDunk.Swing(lob.Style, (t - lob.Lobbed) / (lob.At - lob.Lobbed)).Y;   // (visual run V26: he never brings it down)
            if (_beats?.Low(f.Holder, t) is { } low) { var (gx, gy, gh) = Held(low, t, m, fx, fy); double w = PixelContact.Carries(low, t); x += (gx - x) * w; y += (gy - y) * w; h += (gh - h) * w; }   // (visual run V27)
            poses[f.Holder] = Strike(f, f.Holder, m, _dt, (x - fx, y - fy - h + air));
            if (behind) return ((x, y), h, !PixelMan.IsSide(poses[f.Holder].FaceX, poses[f.Holder].FaceY) && poses[f.Holder].FaceY < 0 ? 1 : -1);
            return ((x, y), h, !PixelMan.IsSide(poses[f.Holder].FaceX, poses[f.Holder].FaceY) && poses[f.Holder].FaceY < 0 && y < fy + 1.5 ? -1 : 1);   // (his back to us: the ball is in front of him, so behind him in the picture)
        }
        if (f.Script is { } c)
            foreach (var s in c.Ball)
                if (s.Mode == BallMode.Shot && t >= s.T0 - 1e-6 && t < s.T1)   // (the choreography has let it go by then: a frame on the very moment is the shot's)
                {
                    double u = (t - s.T0) / (s.T1 - s.T0), from = PixelArena.Rim, arc = 1; bool dunk = false;
                    if (s.Holder is >= 0 and < 10)
                    {
                        var hit = _beats!.Of(s.Holder, s.T0);
                        dunk = hit is { Act: Act.Dunk };
                        from = men[s.Holder].Art.ReachAt + 2 + (hit is { } b ? PixelBeats.Air(b, s.T0) : 0);
                        if (hit is { } sort && sort.Shot != ShotKind.Plain) { var (on, more) = PixelShots.Off(sort.Shot); from += more; x += on * (s.Holder < 5 ? 1 : -1) * (1 - u); arc = PixelShots.Arc(sort.Shot); }
                        if (hit is { Act: Act.Shoot }) { var form = PixelShots.FormOf(hit.Value.Shot, men[s.Holder].Form); from += PixelForms.Lift(form); x += PixelForms.Ahead(form) * RimSide(s.Holder, c.PositionOf(s.Holder, s.T0)) * (1 - u); }
                    }
                    double high = from + (PixelArena.Rim + 3 - from) * u + Math.Sin(Math.PI * u) * (dunk ? 5 : s.Arc * 6.5 * arc); if (dunk) _slam = (s.Holder, x, y, high);
                    if (_beats!.Blocked(t) is { } hits) (x, y, high) = PixelRim.Carry(hits, t, x, y, high, f.BallZ, s.Holder < 5 ? -1 : 1);
                    return ((x, y), high, 1);
                }
        double high0 = Lift(f.BallZ, 13, PixelArena.Rim + 3);
        if (_beats?.Blocked(t) is { } hit1) { (x, y, high0) = PixelRim.Carry(hit1, t, x, y, high0, f.BallZ, hit1.Slot >= 5 ? -1 : 1); return ((x, y), high0, 1); }
        if (Loose(f, men, t, ref x, ref y, ref high0)) return ((x, y), high0, 1);
        if (_beats?.ThrowIn is { } thrown && t > thrown.At - 0.03 && t < thrown.End) { double over = PixelMoves.Over(thrown, t); var by = men[thrown.Slot]; high0 += Math.Max(0, by.Art.ReachAt + 1 - high0) * over; x += Ahead(f, thrown) * over; }
        else if (_beats?.Flying(t) is { Pass: PassKind.Lob, With: >= 0 } lob1) high0 = PixelRim.Over(lob1, t, high0, men[lob1.With].Art.ReachAt + 2 + (_beats.Of(lob1.With, lob1.End) is { } goes ? PixelBeats.Air(goes, lob1.End) : 0));
        else if (_beats?.Flying(t) is { Slot: var by1 } sent1) { var (dx, dy, over) = PixelPasses.Carry(sent1, t); x += dx; y += dy; high0 += Math.Max(0, men[by1].Art.ReachAt + 1 - high0) * over; FromTheFloor(f, men, sent1, t, ref x, ref y, ref high0); }
        return ((x, y), high0, 1);
    }

    /// <summary>Visual run V11: how far across the picture a throw-in is held in front of him, towards the man it is for. (From the frame alone, not the way he is drawn facing, so a paused picture drawn again is the same.)</summary>
    private static double Ahead(ChoreoFrame f, PixelBeats.Beat b) => b.With < 0 ? 0 : 7 * Towards(f.Players[b.Slot], f.Players[b.With]).X;

    /// <summary>How much of the way to his basket is across the picture (−1 to 1).</summary>
    private static double RimSide(int slot, Spot at) => Towards(at, new Spot(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25)).X;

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
        // The board, seen nearly from its edge: glass in a white frame, which lights up red as time runs out (visual run V17).
        bool lit = Expired(f); uint edge = lit ? Red : PixelHead.White; if (lit) Glare(c, board, y, d, k);
        for (int i = -14; i <= 14; i++) c.Rect(R(board - d * i * 0.34) - 1, y - 71 + i + k, 6, 30, ink);
        for (int i = -14; i <= 14; i++)
        {
            int x = R(board - d * i * 0.34); bool e = Math.Abs(i) >= 13;
            c.Rect(x, y - 70 + i + k, 4, 28, e ? edge : (i + 30) % 9 < 3 ? Hex("#E3F3FB") : Hex("#B4D3E4"));
            if (!e) { c.Rect(x, y - 70 + i + k, 4, 2, edge); c.Rect(x, y - 44 + i + k, 4, 2, edge); if (Math.Abs(i) is 5) c.Rect(right ? x : x + 3, y - 60 + i + k, 1, 12, Orange); }
        }
        c.Rect(Math.Min(board, R(rimX + d * 6)), y - PixelArena.Rim + k, Math.Abs(board - R(rimX + d * 6)) + 2, 3, ink); c.Rect(Math.Min(board, R(rimX + d * 6)), y - PixelArena.Rim + 1 + k, Math.Abs(board - R(rimX + d * 6)) + 2, 1, OrangeD);
        // The shot clock over it.
        string clock = f.Script?.ShotClockAt(f.Time) is { } left ? Math.Max(0, Math.Ceiling(left - 1e-6)).ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "";
        c.Rect(board - 7, y - 92 + k, 16, 10, ink); if (clock.Length > 0) PixelFont.Draw(c, clock, board + 1 - PixelFont.Width(clock) / 2, y - 89 + k, f.Script?.ShotClockAt(f.Time) < Hurry ? Red : Calm);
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
            if (e != null && Choreography.IsDunk(e)) _benches.Leap(home, RealClock);
            if (big && home && !Announcing) Say(Choreography.IsDunk(e!) ? _beats?.Lob(Array.IndexOf(f.Who, e!.Actor), b.T) != null ? "ALLEY-OOP!" : "DUNK!" : "THREE!");
        }
    }

    private void Table(PixelCanvas c)
    {
        var h = _arena.House; int y = PixelArena.Y0 - PixelArena.ApronY - 1;
        // The scorer's table, with three people at it.
        int l = R(PixelArena.Sx(37.5)), w = 19 * PixelArena.FootX;
        _desk ??= Enumerable.Range(0, 3).Select(i => new PixelFan(l + 20 + i * 37, y - 1, PlayerLook.Of(9_200_000 + h.Seed % 997 * 3 + i, i == 1 ? Ethnicity.Caucasian : Ethnicity.African, 45, 180, 85), new PixelKit(Hex("#3B4058"), h.Paint, h.Paint, Suit: true), -1, Hex("#24202E"), i)).ToList();
        foreach (var p in _desk) p.Draw(c, 0, 0, 0, 0, RealClock);
        c.Rect(l, y - 15, w, 17, PixelHead.Ink); c.Rect(l + 1, y - 14, w - 2, 3, Hex("#8389AE")); c.Rect(l + 1, y - 11, w - 2, 12, h.Paint);
        string s = PixelFont.Plain(h.Table); bool big = PixelFont.Width(s, true) <= w - 8;
        PixelFont.Draw(c, s, l + w / 2 - PixelFont.Width(s, big) / 2, y - (big ? 9 : 8), h.Lettering, big);
        for (int i = 0; i < 3; i++) { c.Rect(l + 30 + i * 37, y - 18, 8, 5, PixelHead.Ink); c.Rect(l + 31 + i * 37, y - 17, 6, 3, Hex("#9FD8FF")); }
        if (_stage is not { TrophyOut: true }) PixelNight.Trophy(c, h.Night?.Theme);
    }
    private List<PixelFan>? _desk;

    /// <summary>How many "+2"s the last frame drew (tests read it).</summary>
    public int Popped { get; private set; }
    /// <summary>Where the last frame's words over the play are (tests read them).</summary>
    public List<(int X, int Y, int W, int H)> PopAt { get; } = new();
    private readonly Dictionary<string, int> _lifted = new();
    private void Pops(PixelCanvas c, ChoreoFrame f)
    {
        void Word(string key, string s, double x, double y, uint col, int k)
        {
            int w = PixelFont.Width(s, true, k), h = PixelFont.Height(true, k), X = R(x) - w / 2, Y = R(y);
            // Visual run V11 (H946): over the names, not on them: it goes up as far as it must, and doesn't come down again.
            int lift = _lifted.GetValueOrDefault(key);
            for (bool on = true; on && lift < 60;) { on = false; foreach (var n in Marks.Names) if (X - 2 < n.X + n.W && n.X < X + w + 2 && Y - lift - 2 < n.Y + n.H && n.Y < Y - lift + h + 3) { lift = Y - (n.Y - h - 4); on = true; } }
            if (_lifted.Count > 12) _lifted.Clear(); _lifted[key] = lift; Y -= lift; PopAt.Add((X, Y, w, h));
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 2; dy++) PixelFont.Draw(c, s, X + dx, Y + dy, PixelHead.Ink, true, k);
            PixelFont.Draw(c, s, X, Y, col, true, k);
        }
        PopAt.Clear(); if (f.Script is not { } sc) return;
        // (One at a time: the next basket's takes the last one's place.)
        var last = double.MinValue; foreach (var (t, e) in sc.Moments) if (e.Made && t <= f.Time && e.Kind is PlayKind.Shot or PlayKind.FreeThrow) last = Math.Max(last, t);
        Popped = 0;
        foreach (var (t, e) in sc.Moments)
        {
            if (t < last) continue;
            double age = (f.Time - t) / Math.Max(1, Pace); if (!e.Made || age is < 0 or > 1.1) continue;
            int pts = e.Kind == PlayKind.FreeThrow ? 1 : e.Kind != PlayKind.Shot ? 0 : e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree ? 3 : 2; if (pts == 0) continue; Popped++;
            Word($"{sc.Input.Index}|{t:0.00}", "+" + pts, PixelArena.Sx(e.Home ? 88.75 : 5.25) + (e.Home ? -16 : 16), PixelArena.Sy(25) - PixelArena.Rim - 30 - age * 12, Hex("#FFD35C"), 2);
        }
        if ((Marks.Show & Controls.CourtMarks.Flashes) != 0 && f.Stop is { } stop && f.StopAge < 1) Word($"{sc.Input.Index}|{stop.T:0.00}|{stop.Kind}", stop.Kind == FlashKind.Block ? "BLOCK" : "STEAL", PixelArena.Sx(f.StopAt.X), PixelArena.Sy(f.StopAt.Y) - (stop.Kind == FlashKind.Block ? 74 : 52) - f.StopAge * 8, PixelHead.White, 1);
    }
}
