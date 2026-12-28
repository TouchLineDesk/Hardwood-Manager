namespace Hardwood.Desktop.PixelArt;

/// <summary>How a man is getting about.</summary>
public enum Gait { Stand, Walk, Jog, Run, Sprint, Back, Slide }

/// <summary>
/// Visual run V3 (Danny, Dec 27: "It needs to move and flow like real basketball too"): one man's feet. A foot that comes down stays on its spot on the floor until it is lifted, however he
/// turns, so nobody skates; the other swings through to where the next step lands. How long a step is, how high it is lifted and how far he leans come from how fast he is going, and which
/// way against the way he faces: he runs, sprints, backpedals or slides. The path itself is the simulation's: this only finds the feet for it. Distances are feet on the court; feet and leans are art pixels.
/// </summary>
public sealed class PixelGait
{
    private struct Foot { public bool Down; public double X, Y, FromX, FromY, W0, Timed, Lift, OffX, OffY; }
    private readonly Foot[] _f = new Foot[2];
    private double _phase, _x, _y, _kindFor; private bool _known, _air;

    public Gait Kind { get; private set; }
    /// <summary>His speed (ft/s), smoothed.</summary>
    public double Speed { get; private set; }
    /// <summary>1 with the first foot forward and the other back, −1 the other way round: his arms swing against it.</summary>
    public double Swing { get; private set; }
    /// <summary>How far he is lifted between two steps, and how far his shoulders are ahead of his hips across the picture (art pixels).</summary>
    public double Bob { get; private set; }
    public double Lean { get; private set; }
    /// <summary>How far his knees are bent (art pixels off his height): to stop, to cut, to slide, and as he lands.</summary>
    public double Bend { get; private set; }
    private double _landed = 9;
    public bool Landing => _landed < Lands;
    public const double Lands = 0.17;

    /// <summary>A foot against his own spot (art pixels, y towards the camera), how high it is lifted, and whether it is on the floor.</summary>
    public (double X, double Y, double Lift, bool Down) At(int foot) => (_f[foot].OffX, _f[foot].OffY, _f[foot].Lift, _f[foot].Down);

    /// <summary>The length of a step and of the part of it a foot is on the floor for (ft).</summary>
    public static (double Step, double Floor) Stride(Gait k, double speed) => k switch
    {
        Gait.Slide => (Math.Clamp(0.75 + 0.13 * speed, 0.9, 2.4), 0.95),
        Gait.Back => (Math.Clamp(0.8 + 0.15 * speed, 1, 2.6), 1.1),
        _ => (Math.Clamp(0.9 + 0.205 * speed, 1.2, 4.7), Math.Clamp(1 + 0.062 * speed, 1.05, 2.1)),
    };

    /// <summary>What he is doing with his feet at a speed (ft/s), going <paramref name="along"/> the way he faces (1) or against it (−1).</summary>
    public static Gait Of(double speed, double along) =>
        speed < 0.9 ? Gait.Stand : along < -0.5 && speed < 15 ? Gait.Back : Math.Abs(along) < 0.55 && speed < 13 ? speed < 1.6 ? Gait.Walk : Gait.Slide : speed < 5.5 ? Gait.Walk : speed < 10 ? Gait.Jog : speed < 15 ? Gait.Run : Gait.Sprint;

    /// <summary>How long a stretch of time his feet are worked out in at once (s): a fast game's long frames are walked through in parts, or a foot would be left a frame's run behind him.</summary>
    public const double Part = 1 / 30.0;

    /// <summary>One frame. (x, y) is his spot on the picture; the velocity and the push are in feet a second (and a second again); he faces (fx, fy).</summary>
    public void Step(double x, double y, double vx, double vy, double ax, double ay, double fx, double fy, double wide, bool guard, bool air, double dt)
    {
        double dx = x - _x, dy = y - _y;
        if (_known && dt <= 0 && dx == 0 && dy == 0) return;   // paused
        // (A man who is suddenly elsewhere, by a skip or a new trip, is stood there: no stride gets him to it.)
        if (!_known || Far(dx, dy) > 12 + 200 * dt) { _known = true; _x = x; _y = y; Speed = Math.Sqrt(vx * vx + vy * vy); for (int i = 0; i < 2; i++) Put(ref _f[i], x, y, Home(i, fx, fy, wide)); (dx, dy) = (0, 0); Lean = Bend = 0; }
        int parts = (int)Math.Ceiling(dt / Part - 1e-6);
        // (Over a long frame his speed is what took him from the last spot to this one, not what it happens to be now.)
        if (parts > 1) (vx, vy) = (dx / PixelArena.FootX / dt, dy / PixelArena.FootY / dt);
        if (parts > 1 && !air) { double x0 = _x, y0 = _y; for (int i = 1; i <= parts; i++) Go(x0 + dx * i / parts, y0 + dy * i / parts, dx / parts, dy / parts, vx, vy, ax, ay, fx, fy, wide, guard, air, dt / parts); for (int i = 0; i < 2; i++) if (Far(_f[i].OffX, _f[i].OffY) > 13) Put(ref _f[i], x, y, Home(i, fx, fy, wide)); }
        else Go(x, y, dx, dy, vx, vy, ax, ay, fx, fy, wide, guard, air, dt);
    }

    private void Go(double x, double y, double dx, double dy, double vx, double vy, double ax, double ay, double fx, double fy, double wide, bool guard, bool air, double dt)
    {
        double px = PixelArena.FootX, py = PixelArena.FootY; (_x, _y) = (x, y);
        double ran = Math.Sqrt(dx * dx / (px * px) + dy * dy / (py * py)), v = Math.Sqrt(vx * vx + vy * vy), k = 1 - Math.Exp(-dt / 0.05);
        Speed += (v - Speed) * k;
        double ux = v > 0.3 ? vx / v : 0, uy = v > 0.3 ? vy / v : 0;
        double face = Math.Max(1e-6, Math.Sqrt(fx * fx / (px * px) + fy * fy / (py * py))), along = (ux * fx / px + uy * fy / py) / face;
        var now = Of(Speed, along); _kindFor += dt;
        if (now != Kind && (_kindFor > 0.14 || Kind == Gait.Stand)) { if (Kind == Gait.Stand) _phase = _f[0].OffX * ux + _f[0].OffY * uy < _f[1].OffX * ux + _f[1].OffY * uy ? 0.35 : 0.85; Kind = now; _kindFor = 0; }

        // ---- the body over them
        double push = Math.Sqrt(ax * ax + ay * ay), going = Kind switch { Gait.Walk => 0.4, Gait.Jog => 1.1, Gait.Run => 2, Gait.Sprint => 3, Gait.Back => -0.5, _ => 0 };
        double lean = Math.Clamp(going * ux + ax * 0.055, -3.4, 3.4), bend = (guard || Kind == Gait.Slide ? 2 : Kind == Gait.Back ? 1 : 0) + Math.Clamp((push - 16) / 14, 0, 1.6);
        _landed += dt;
        if (_air && !air) _landed = 0;
        if (Landing && !air) bend = Math.Max(bend, 3 * Math.Sin(Math.PI * Math.Clamp(_landed / Lands * 0.8 + 0.2, 0, 1)));
        k = 1 - Math.Exp(-dt / 0.06); Lean += (lean - Lean) * k; Bend += (Math.Min(bend, 3) - Bend) * (Landing ? 1 - Math.Exp(-dt / 0.02) : k);

        if (air)
        {
            _air = true; Bob = 0; Swing *= 1 - k;
            for (int i = 0; i < 2; i++) { var h = Home(i, fx, fy, wide); ref var f = ref _f[i]; f.Down = false; f.Timed = 0; (f.OffX, f.OffY, f.Lift) = (h.X, h.Y, 0); }
            return;
        }
        if (_air) { _air = false; for (int i = 0; i < 2; i++) { var h = Home(i, fx, fy, wide + 1); Put(ref _f[i], x, y, h); } }

        if (Kind == Gait.Stand)
        {
            // He sets his feet one at a time where they belong, and then they stay.
            Bob += (0 - Bob) * k; Swing += (0 - Swing) * k;
            for (int i = 0; i < 2; i++)
            {
                ref var f = ref _f[i]; var h = Home(i, fx, fy, wide);
                if (f.Down) { (f.OffX, f.OffY) = (f.X - x, f.Y - y); if (_f[1 - i].Down && Far(f.OffX - h.X, f.OffY - h.Y) > 1.7) Lift(ref f, 0); }
                else if (f.Timed <= 0) Lift(ref f, 0);
                if (!f.Down) Quick(ref f, h, x, y, dt, 0.15, 1.3);
            }
            return;
        }
        var (step, floor) = Stride(Kind, Speed); double duty = floor / (2 * step), high = Kind switch { Gait.Walk => 1.4, Gait.Jog => 2.6, Gait.Run => 4, Gait.Sprint => 5, Gait.Back => 1.8, _ => 1.2 };
        _phase = (_phase + ran / (2 * step)) % 1;
        double w = 2 * Math.PI * (_phase - duty / 2);
        Swing = -Math.Sin(w); Bob = (Kind switch { Gait.Sprint => 2.2, Gait.Run => 1.8, Gait.Jog => 1.3, Gait.Slide or Gait.Walk => 0.5, _ => 0.7 }) * (1 - Math.Cos(2 * w)) / 2;
        for (int i = 0; i < 2; i++)
        {
            ref var f = ref _f[i]; var h = Home(i, fx, fy, wide); double at = (_phase + i * 0.5) % 1;
            (double X, double Y) To(double ahead) => (h.X + ux * px * ahead, h.Y + uy * py * ahead);
            if (f.Timed > 0) { Quick(ref f, To(floor / 2), x, y, dt, 0.09, high * 0.6); if (!f.Down || at < duty) continue; }
            if (f.Down)
            {
                (f.OffX, f.OffY) = (f.X - x, f.Y - y);
                if (at >= duty) Lift(ref f, (at - duty) / (1 - duty));
                // (A turn or a stop has left it behind or across him: a quick step brings it back.)
                else if (Far((f.OffX - h.X) / px, (f.OffY - h.Y) / py) > floor / 2 + 0.7) { Lift(ref f, 0); f.Timed = 1e-3; continue; }
            }
            if (f.Down) continue;
            if (at < duty) { Put(ref f, x, y, To(floor / 2 - at * 2 * step)); continue; }
            double u = Math.Clamp(((at - duty) / (1 - duty) - f.W0) / Math.Max(0.05, 1 - f.W0), 0, 1), s = u * u * (3 - 2 * u); var to = To(floor / 2);
            (f.OffX, f.OffY, f.Lift) = (f.FromX + (to.X - f.FromX) * s, f.FromY + (to.Y - f.FromY) * s, high * Math.Sin(Math.PI * Math.Pow(u, 0.8)));
        }
    }

    /// <summary>Where a foot stands under him: side by side from the front, one behind the other from the side. Foot 0 is the near one (or the one on the left of the picture).</summary>
    private static (double X, double Y) Home(int i, double fx, double fy, double wide) =>
        PixelMan.IsSide(fx, fy) ? ((i == 0 ? -1 : 1) * Math.Sign(fx) * wide * 0.9, i == 0 ? 0.5 : -1) : (i == 0 ? -wide : wide, 0);
    private static double Far(double x, double y) => Math.Sqrt(x * x + y * y);
    private static void Put(ref Foot f, double x, double y, (double X, double Y) off) { f.Down = true; f.Timed = 0; f.Lift = 0; (f.OffX, f.OffY) = off; (f.X, f.Y) = (x + off.X, y + off.Y); }
    private static void Lift(ref Foot f, double w0) { f.Down = false; f.W0 = w0; f.Timed = 0; (f.FromX, f.FromY) = (f.OffX, f.OffY); }
    /// <summary>A step that takes its own time rather than the ground he covers.</summary>
    private static void Quick(ref Foot f, (double X, double Y) to, double x, double y, double dt, double takes, double high)
    {
        f.Timed += dt; double u = Math.Clamp(f.Timed / takes, 0, 1);
        if (u >= 1) { Put(ref f, x, y, to); return; }
        (f.OffX, f.OffY, f.Lift) = (f.FromX + (to.X - f.FromX) * u, f.FromY + (to.Y - f.FromY) * u, high * Math.Sin(Math.PI * u));
    }
}
