using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 60 and 62): the officials. In college there are two, as before: one on each sideline. In the pros there are three, who work as a real crew does: one across the floor,
/// one behind the play on this sideline and one under the basket; when the ball goes the other way the one behind the play runs ahead to the other basket and the one under it follows. They signal what the game says
/// happened and nothing else: the engine has no charge and gives no reason for a turnover, so nobody calls a charge or a travel.
/// </summary>
public sealed class PixelOfficials
{
    /// <summary>One signal: what, from when to when in the trip, where it happened, and which way play goes (1 right, −1 left, 0 neither).</summary>
    public readonly record struct Call(Act Act, double From, double To, Spot At, int Way = 0);

    private sealed class Man { public required PixelMan Art; public readonly PixelGait Gait = new(); public double P, V, X, Y; public bool Runs; }
    private readonly Man _across; private readonly Man[] _near;
    /// <summary>How far outside the lines they stand (ft), how far up the baseline from the corner the one under the basket does, and how fast they run and get going (ft/s).</summary>
    private const double Out = 1.6, Side = 51.5, UpTheLine = 13, Top = 19, Push = 34;

    public int Count => 1 + _near.Length;
    private List<Call> _calls = new(); private Choreography? _trip; private int _said = -1, _who = -1; private Call? _now; private double _t; private int _index = -9;
    /// <summary>What is being signalled in the last frame and by whom (0 the one across the floor), or null (tests read it).</summary>
    public (Act Act, int Who)? Signal => _now is { } c ? (c.Act, _who) : null;
    /// <summary>Where each of them stands (art pixels): the one across the floor first.</summary>
    public IEnumerable<(double X, double Y)> Spots => _near.Prepend(_across).Select(m => (m.X, m.Y));

    public PixelOfficials(int seed, int count)
    {
        var stripes = new PixelKit(Hex("#F2EFEA"), Hex("#24202E"), Hex("#24202E"), Stripes: true, Shorts: Hex("#262338"));
        Man Of(int k) => new() { Art = new PixelMan(PlayerLook.Of(9_100_000 + seed % 9973 * 2 + (k == 2 ? 20_011 : k), k == 0 ? Ethnicity.African : k == 1 ? Ethnicity.Caucasian : Ethnicity.SpanMed, k == 2 ? 36 : 41, 185, 84) with { Extras = 1, Gear = 0, Cut = k == 0 ? HairCut.Fade : k == 1 ? HairCut.Crop : HairCut.SlickBack, Dye = -1, DyedTips = false }, stripes, -1) };
        _near = count > 2 ? new[] { Of(0), Of(2) } : new[] { Of(0) }; _across = Of(1); foreach (var m in _near) m.P = 47; _across.P = 47;
    }

    // ---------------------------------------------------------------- what they signal
    /// <summary>A trip's signals, from what happened in it: a three tried and made; a fist for a foul, and with the basket good and one to come, the arm brought down and one finger; a ball gone out, and whose it is.</summary>
    public static List<Call> Calls(Choreography c)
    {
        var all = new List<Call>(); int Toward(bool home) => home ? 1 : -1;
        foreach (var s in c.Ball)
        {
            if (s.Mode != BallMode.Shot || s.FreeThrow || s.Holder < 0 || PixelBeats.ShotOf(c, s) is not { Zone: ShotZone.CornerThree or ShotZone.AboveBreakThree } e) continue;
            var at = c.PositionOf(s.Holder, s.T0); all.Add(new(Act.TryThree, s.T0 + 0.05, s.T1, at)); if (e.Made) all.Add(new(Act.Good, s.T1, s.T1 + 1.1, at));
        }
        void Gone(double t, bool home, Spot at) { all.Add(new(Act.Halt, t + 0.05, t + 0.5, at)); all.Add(new(Act.Way, t + 0.5, t + 1.7, at, Toward(home))); }
        for (int i = 0; i < c.Moments.Count; i++)
        {
            var (t, e) = c.Moments[i];
            if (e.Kind == PlayKind.Turnover) Gone(t, !e.Home, Place(c, e.Actor, t));
            if (e.Kind != PlayKind.Foul) continue; var where = Place(c, e.Actor, t);
            bool counts = i > 0 && c.Moments[i - 1].E is { Kind: PlayKind.Shot, Made: true } hit && hit.Actor == e.Other && CrowdCalls.IsAndOne(c.Moments, i - 1);
            all.Add(new(Act.Fist, t + 0.05, t + (counts ? 0.7 : 1.15), where)); if (counts) { all.Add(new(Act.Count, t + 0.7, t + 1.2, where)); all.Add(new(Act.One, t + 1.2, t + 2.3, where)); }
        }
        foreach (double t in c.OutOfBounds) Gone(t, !c.HomeOffense, c.Sample(t).Ball);
        // (A whistle ends what was being signalled before it.)
        all = all.OrderBy(x => x.From).ToList(); for (int i = 0; i + 1 < all.Count; i++) if (all[i].To > all[i + 1].From) all[i] = all[i] with { To = all[i + 1].From };
        return all;
    }
    private static Spot Place(Choreography c, Player? p, double t) => p != null && Array.IndexOf(c.Players, p) is >= 0 and var i ? c.PositionOf(i, t) : c.Sample(t).Ball;

    // ---------------------------------------------------------------- where they are
    /// <summary>A place on the path along this sideline and round its corners: x along the sideline, and past a baseline up that baseline.</summary>
    private static (double X, double Y) Feet(double p) => p < -Out ? (-Out, Side + (p + Out)) : p > 94 + Out ? (94 + Out, Side - (p - 94 - Out)) : (p, Side);

    public void Follow(ChoreoFrame f, PixelBeats? beats, bool skipped, double dt)
    {
        int index = f.Script?.Input.Index ?? _index; bool jump = skipped || Math.Abs(index - _index) > 1; _index = index;
        double behind = Math.Clamp(f.Ball.X + (f.HomeOffense ? -9 : 9), 8, 86);
        if (_near.Length == 1) Move(_near[0], behind, 13, jump, dt);
        else for (int k = 0; k < 2; k++) { bool under = k == 1 == f.HomeOffense; Move(_near[k], under ? k == 1 ? 94 + Out + UpTheLine : -Out - UpTheLine : behind, Top, jump, dt); }
        Move(_across, 47 + (behind - 47) * 0.6, 13, jump, dt);
        foreach (var m in _near) { var (x, y) = Feet(m.P); (m.X, m.Y) = (PixelArena.Sx(x), PixelArena.Sy(y)); } (_across.X, _across.Y) = (PixelArena.Sx(_across.P), PixelArena.Y0 - 3);

        if (!ReferenceEquals(_trip, beats?.Script)) { _trip = beats?.Script; _calls = _trip == null ? new() : Calls(_trip); _said = -1; }
        _t = f.Time; _now = null; int at = -1; for (int i = 0; i < _calls.Count; i++) if (_t >= _calls[i].From && _t < _calls[i].To) at = i;
        if (at >= 0)
        {
            var c = _calls[at]; _now = c;
            // The nearest of them has it, and keeps it for what follows from it. (The one under the basket leaves the threes to the others.)
            bool goesOn = _said >= 0 && at > _said && c.From - _calls[_said].To < 0.02 && c.Act is Act.Good or Act.Count or Act.One or Act.Way;
            if (at != _said && !goesOn) { double best = 1e9; for (int k = 0; k < Count; k++) { var m = k == 0 ? _across : _near[k - 1]; if (c.Act is Act.TryThree or Act.Good && m.Y < PixelArena.Sy(50) && k > 0) continue; double d = Math.Abs(m.X - PixelArena.Sx(c.At.X)) + Math.Abs(m.Y - PixelArena.Sy(c.At.Y)) * 1.5; if (d < best) (best, _who) = (d, k); } }
            _said = at;
        }
        Walk(_across, 0, dt); for (int k = 0; k < _near.Length; k++) Walk(_near[k], k + 1, dt);
    }

    private static void Move(Man m, double to, double top, bool jump, double dt)
    {
        if (jump) { (m.P, m.V) = (to, 0); return; }
        for (double left = dt; left > 1e-9; left -= 1 / 30.0) { double k = Math.Min(left, 1 / 30.0), want = Math.Clamp((to - m.P) * 2.6, -top, top); m.V += Math.Clamp(want - m.V, -Push * k, Push * k); m.P += m.V * k; }
    }

    /// <summary>Which way he looks, and his feet under him: he turns to run when the ball gets away from him, and slides with it otherwise.</summary>
    private void Walk(Man m, int who, double dt)
    {
        double v = m.V; bool up = who > 0 && (m.P < -Out || m.P > 94 + Out); double vx = up ? 0 : v, vy = up ? m.P > 47 ? -v : v : 0; m.Runs = Math.Abs(v) > (m.Runs ? 2.5 : 6.5) && Says(who) == null; var (fx, fy) = Faces(m, who);
        m.Gait.Step(m.X, m.Y, vx, vy, 0, 0, fx, fy, 1.4, false, false, dt);
    }
    private Call? Says(int who) => _now is { } c && _who == who ? c : null;
    private (double X, double Y) Faces(Man m, int who)
    {
        bool up = who > 0 && (m.P < -Out || m.P > 94 + Out); double inside = m.P > 47 ? -1 : 1;
        if (m.Runs) return up ? (0, m.P > 47 == m.V > 0 ? -1 : 1) : (Math.Sign(m.V), 0);
        return who == 0 ? (0, 1) : !up ? (0, -1) : Says(who) != null ? (inside * 0.3, 1) : (inside, 0);
    }

    // ---------------------------------------------------------------- drawing
    private void Draw(PixelCanvas to, Man m, int who, double clock)
    {
        var (fx, fy) = Faces(m, who); var say = Says(who); if (who > 0) for (int j = -2; j <= 2; j++) { int n = 6 - (Math.Abs(j) == 2 ? 3 : Math.Abs(j) == 1 ? 1 : 0); for (int i = -n; i <= n; i++) to.Dim(R(m.X) + i, R(m.Y) + j, 0.66); }
        m.Art.Draw(to, m.X, m.Y, new Pose(say?.Act ?? Act.Idle, say is { } c ? _t - c.From : 0, 0, 0, 0, fx, fy, Gait: m.Gait) { Points = say is { Act: Act.Way } w ? (w.Way, 0) : null }, clock, who == 0 ? 0.97 : 1);
    }
    private int Lower { get { for (int k = 0; k < _near.Length; k++) if (_near[k].Y < PixelArena.Sy(50)) return k; return -1; } }
    /// <summary>How far down the picture the one under a basket is, to be drawn among the players; null: nobody is.</summary>
    public double? UnderTheBasket => Lower is >= 0 and var k ? _near[k].Y : null;
    public void Lead(PixelCanvas to, double clock) { for (int k = 0; k < _near.Length; k++) if (_near[k].Y < PixelArena.Sy(50)) Draw(to, _near[k], k + 1, clock); }
    public void Across(PixelCanvas to, double clock) => Draw(to, _across, 0, clock);
    /// <summary>Those on this sideline, in front of everybody on the floor.</summary>
    public void Beside(PixelCanvas to, double clock) { for (int k = 0; k < _near.Length; k++) if (_near[k].Y >= PixelArena.Sy(50)) Draw(to, _near[k], k + 1, clock); }
}
