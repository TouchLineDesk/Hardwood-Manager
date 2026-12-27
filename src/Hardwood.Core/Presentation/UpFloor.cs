using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 557 (MV3, `claude/danny-movement-rules-dec25.md`): the ball coming up the floor, planned as one move by the five men of the side that has
/// it: the break and its lanes, the walk-up, the press break and holding for the last shot. The parts are <see cref="HalfCourt"/>'s, in the frame of
/// the basket attacked (X can be the whole floor). Every man runs at his own speed, and nothing is drawn at random.
/// Presentation only.
/// </summary>
public sealed class UpFloor : HalfCourt
{
    public enum Kind { Walk, Break, Press, Hold }

    /// <summary>What the trip up the floor is made from. <paramref name="Spots"/>[m]: where each man starts the half court (the man with the ball
    /// goes to <paramref name="Top"/>). <paramref name="Latest"/>: when the half court has to start for the engine's play to come on time.
    /// <paramref name="Earliest"/>: not before this. <paramref name="Hold"/>: the clock is run down until then. <paramref name="Quick"/>: how much faster he comes with
    /// the floor open in front of him (a rebound, a steal), no time to waste or a play to get into (ft/s). <paramref name="Keeps"/>: he brings it himself, whoever he is. <paramref name="Legs"/>: how much of his speed each man has left (tired legs).</summary>
    public sealed record Trip(Kind Kind, IReadOnlyList<Spot> Spots, Spot Top, double Latest, double Earliest, double Pace, double Hold = -1, double Quick = 0, bool Keeps = false, bool Trap = false, IReadOnlyList<double>? Legs = null);

    private readonly Trip _t;
    private readonly Spot[] _spots;
    protected override bool RunsToShot => false;
    protected override double Far => 90;

    /// <summary>Who brings it up, and when the half court starts.</summary>
    public int Carrier { get; private set; }
    public double Arrive { get; private set; }
    /// <summary>The man who gets the ball out of the trap, or −1, and when he gets it.</summary>
    public int Release { get; private set; } = -1;
    public double ReleaseAt { get; private set; } = -1;
    /// <summary>Each man's job on a break (see <see cref="Jobs"/>), by man; empty otherwise.</summary>
    public string[] Job { get; private set; } = Array.Empty<string>();
    public Kind How => _t.Kind;
    /// <summary>Where a man is heading as the half court starts (the frame's own feet).</summary>
    public Spot EndOf(int m) => _at[m];

    private UpFloor(Ask a, Trip t) : base(a) { _t = t; _spots = t.Spots.ToArray(); Carrier = a.From; Driver = a.From; Side = 1; }

    public static UpFloor Plan(Ask a, Trip t)
    {
        var p = new UpFloor(a, t);
        p.HandOver();
        // The point guard takes the place of the man who brings it up instead of him (outside, if that is a big man's place).
        if (p.Carrier != 0) p._spots[0] = p._spots[p.Carrier] is { X: < 14 } s ? new Spot(24, s.Y < 25 ? 13 : 37) : p._spots[p.Carrier];
        // Nobody crosses the floor for nothing: a pair of wings, or of bigs, whose places are on each other's side take the same place on their own.
        foreach (var (x, y) in new[] { (1, 2), (3, 4) })
        {
            if (p.Carrier == x || p.Carrier == y || (p._spots[x].Y - 25) * (p._spots[y].Y - 25) >= 0) continue;
            Spot Over(Spot q) => q with { Y = 50 - q.Y };
            double now = p._at[x].DistanceTo(p._spots[x]) + p._at[y].DistanceTo(p._spots[y]), swapped = p._at[x].DistanceTo(Over(p._spots[x])) + p._at[y].DistanceTo(Over(p._spots[y]));
            if (swapped < now - 4) (p._spots[x], p._spots[y]) = (Over(p._spots[x]), Over(p._spots[y]));
        }
        switch (t.Kind)
        {
            case Kind.Break: p.Break(); break;
            case Kind.Press: p.PressBreak(); break;
            default: p.Walk(); break;
        }
        return p;
    }

    // ---- The men's own speeds ---------------------------------------------------------------------------------------

    /// <summary>A lane on a break, or getting back (ft/s; real tracking has transition at 15.2 for one man in ten and 19.9 for one in a hundred): 14 for
    /// an 8 who doesn't try, 20 for a 19 who does.</summary>
    public static double Lane(Player p) => 16.2 + 3.4 * Of(p, Attr.Speed, Attr.Speed, Attr.Acceleration) + 0.8 * Of(p, Attr.WorkRate);
    /// <summary>The same with the ball: a good handler loses less.</summary>
    public static double Push(Player p) => 14.4 + 2.6 * Of(p, Attr.Speed, Attr.Speed, Attr.Acceleration) + 1.2 * Of(p, Attr.BallHandling);
    /// <summary>Coming up without hurrying: a jog.</summary>
    public static double Jog(Player p) => 11.5 + 1.8 * Of(p, Attr.Speed) + 0.8 * Of(p, Attr.WorkRate);

    // ---- Does the side run? -----------------------------------------------------------------------------------------

    /// <summary>
    /// Whether the side runs: it does when its chance comes early enough (<paramref name="due"/>: how long until the engine's play). How early is
    /// early enough depends on how it got the ball, how fast it likes to play, whose legs are better, and who is ahead of the ball
    /// (<paramref name="ahead"/>: its men in front of the ball, less the defenders between the ball and the rim). Over many games it comes out near what
    /// <see cref="PossessionChoreographer.RunRate"/> says real teams do; that is a check, nothing is drawn from it.
    /// </summary>
    public static bool Runs(PossessionStart how, bool steal, double due, double pace, IReadOnlyList<Player> men, IReadOnlyList<Player> guards, double ahead)
    {
        if (how is not (PossessionStart.AfterStop or PossessionStart.AfterMake)) return false;
        double legs = men.Average(p => Of(p, Attr.Speed, Attr.Stamina)) - guards.Average(p => Of(p, Attr.Speed, Attr.Stamina));
        return due <= RunBefore(how, steal, pace) + 2 * legs + 0.25 * Math.Clamp(ahead, -3, 3);
    }

    /// <summary>The latest a chance can come for a side of this pace to be running, all else level (s).</summary>
    public static double RunBefore(PossessionStart how, bool steal, double pace)
    {
        double p = Math.Clamp(pace, 94, 106) - 100;
        return how == PossessionStart.AfterMake ? 4.4 + (p > 0 ? 0.55 * p : 0.2 * p) : steal ? 7 + (p < 0 ? 0.3 * p : 0.1 * p) : 7.1 + 0.25 * p;
    }

    // ---- The plan ---------------------------------------------------------------------------------------------------

    private double Legs(int m) => _t.Legs?[m] ?? 1;
    private double Handles(int m) => Of(_a.Men[m], Attr.BallHandling, Attr.BallHandling, Attr.Passing) - (Big(m) ? 0.6 : 0);

    /// <summary>A big man who has it gives it to a man who can bring it up (never back over half court).</summary>
    private void HandOver()
    {
        int h = _a.From;
        if (_t.Keeps) return;
        int to = Best(m => m != h && _at[m].DistanceTo(_at[h]) < 34 && (_at[h].X > 45 || _at[m].X < 45), m => Handles(m) - 0.012 * _at[m].DistanceTo(_at[h]));
        if (to < 0 || !Big(h) && _at[h].X < 60 || Handles(to) < Handles(h) + (Big(h) ? 0.15 : 0.6)) return;   // (already on his way: he keeps it)
        double at = _a.Start + 0.3, fly = Math.Clamp(_at[h].DistanceTo(_at[to]) / 38, 0.4, 0.85);
        // He takes it a few steps up the floor, on the run.
        var take = new Spot(_at[to].X - 6, _at[to].Y + (25 - _at[to].Y) * 0.15);
        Passes.Add(new Pass(at, fly, h, to));
        Go(to, _a.Start, at + fly, take, Push(_a.Men[to]), carry: true);
        Carrier = Driver = to;
    }

    private void Go(int m, double t0, double t1, Spot to, double cap, bool carry = false)
    {
        Add(m, t0, t1, to, cap / Legs(m));   // (the caller takes the tiredness off again)
        if (carry) Moves[^1] = Moves[^1] with { Carry = true };
    }

    /// <summary>He runs a way through some places without stopping until the last, in the time his pace takes; it says when he is there.
    /// (In legs of a second and a bit: a longer one is a place to stop at.)</summary>
    private double Way(int m, double t0, double pace, params ReadOnlySpan<Spot> through) => Way(m, t0, pace, false, through);
    /// <param name="on">He runs on from the last of them into his next move.</param>
    private double Way(int m, double t0, double pace, bool on, params ReadOnlySpan<Spot> through)
    {
        t0 = Math.Max(t0, _free[m]);
        bool going = t0 <= _free[m] + 0.01 && Moves.Count > 0 && Moves.FindLast(x => x.Man == m) is { Carry: true };
        double t = t0 + (going ? 0 : 0.25);   // his first step
        for (int i = 0; i < through.Length; i++)
        {
            var from = _at[m]; double d = from.DistanceTo(through[i]), time = d / (0.92 * pace);
            int legs = Math.Max(1, (int)Math.Ceiling(time / 1.25));
            for (int l = 1; l <= legs; l++)
            {
                bool last = !on && i == through.Length - 1 && l == legs;
                double t1 = t + time / legs + (last ? 0.25 : 0);
                Go(m, _free[m], t1, Spot.Lerp(from, through[i], l / (double)legs), pace, !last);
                t = t1;
            }
        }
        return _free[m];
    }

    private static double Length(Spot from, params ReadOnlySpan<Spot> through) { double d = 0; foreach (var s in through) { d += from.DistanceTo(s); from = s; } return d; }

    /// <summary>The side of the floor with more room for a man bringing it up: +1 high (Y over 25), −1 low.</summary>
    private int Open(int not)
    {
        double low = 0, high = 0;
        for (int m = 0; m < 5; m++)
        {
            if (m == not) continue;
            double y = _spots[m].Y;
            if (_spots[m].X < 12) continue;
            if (y < 25) low += 1 - Math.Abs(y - 15) / 30; else high += 1 - Math.Abs(y - 35) / 30;
        }
        if (Math.Abs(low - high) < 0.05) return _at[not].Y >= 25 ? 1 : -1;
        return low > high ? 1 : -1;
    }

    /// <summary>The walk-up: he jogs it to half court, looks, and walks into the set; the others get ahead of him at their own pace and are in
    /// their places about as he is.</summary>
    private void Walk()
    {
        int h = Carrier; var p = _a.Men[h];
        double back = Legs(h) * (12 + _t.Quick + 1.6 * Of(p, Attr.Speed) + 1.4 * _t.Pace), front = Legs(h) * (8.8 + 1.2 * Of(p, Attr.Speed) + _t.Pace);
        var at = _at[h]; double start = Math.Max(_a.Start, _free[h]);
        Side = Open(h);
        var top = _t.Kind == Kind.Hold ? new Spot(31, _t.Top.Y) : _t.Top;
        back = Math.Min(back, Math.Max(12, Push(p)) * Legs(h));
        // From his own half he comes up a side of it, then in to the top.
        var half = new Spot(_t.Quick > 0 ? 38 : 43, Math.Clamp(at.Y + (25 + Side * 7 - at.Y) * 0.7, 10, 40));
        bool far = at.X > half.X + 6;
        double needs = far ? at.DistanceTo(half) / (0.92 * back) + half.DistanceTo(top) / (0.92 * front) + 0.5 : at.DistanceTo(top) / (0.92 * front) + 0.5;
        double can = Math.Max(0.6, _t.Latest - start), hurry = needs > can ? Math.Min(1.9, needs / can) : 1;
        back = Math.Min(Push(p), back * hurry); front = Math.Min(Push(p), front * hurry);
        if (far) Way(h, start, back, true, half);
        double there = Way(h, start, front, top);
        // He looks the floor over until all but the last of them have jogged into place (as long as there is time for it): a set starts from its places.
        var coming = Enumerable.Range(0, 5).Where(m => m != h).Select(m => _a.Start + _at[m].DistanceTo(_spots[m]) / (0.8 * Legs(m) * (Jog(_a.Men[m]) + 1.2 * _t.Pace)) + 0.8).OrderDescending().ToArray();
        Arrive = Math.Max(Math.Max(there, _t.Earliest), Math.Min(coming[1], _t.Latest));
        if (_t.Kind == Kind.Hold) Arrive = Math.Max(there, _t.Hold);
        Others(h, _t.Kind == Kind.Hold ? there : Arrive);
        if (_t.Kind == Kind.Hold) RunItDown(h, there);
        else if (Arrive - there > 0.8) Probe(h, there, Arrive, -1);
    }

    /// <summary>The four without it come up to their places. Who gets there early (the quick, the hard workers) finds something to do.</summary>
    private void Others(int h, double by)
    {
        foreach (int m in Enumerable.Range(0, 5).Where(m => m != h).OrderByDescending(Work).ThenBy(m => m))
        {
            var p = _a.Men[m]; var to = _spots[m];
            double start = Math.Max(_a.Start + (0.1 + React(m) * 0.5), _free[m]), d = _at[m].DistanceTo(to), jog = Legs(m) * (Jog(p) + 1.2 * _t.Pace);
            if (d / (0.85 * jog) + 0.4 > by - start) jog = Math.Min(Lane(p) * Legs(m), d / (0.85 * Math.Max(0.5, by - start - 0.4)));
            double t1 = start + d / (0.85 * jog) + 0.4;
            // No sooner than he has to: the slower he likes to work, the nearer to when the ball gets there.
            double share = 0.8 - 0.1 * Work(m) + 0.6 * (1 - Legs(m));
            t1 = Math.Max(t1, start + (by - start) * share);
            if (d > 2) Stride(m, start, t1, to, jog);
            Shake(m, by);
        }
    }

    /// <summary>To a place in the time given, without a stop on the way.</summary>
    private void Stride(int m, double t0, double t1, Spot to, double cap)
    {
        var from = _at[m]; int legs = Math.Max(1, (int)Math.Ceiling((t1 - t0) / 1.3));
        for (int l = 1; l <= legs; l++) Go(m, _free[m], t0 + (t1 - t0) * l / legs, Spot.Lerp(from, to, l / (double)legs), cap, l < legs);
    }

    /// <summary>In his place with time to spare: a step at the rim to move his man, and back out.</summary>
    private void Shake(int m, double until)
    {
        double left = until - _free[m];
        if (left < 0.9) return;
        var here = _at[m]; double half = Math.Min(0.8, left / 2), size = 2.6 + Work(m);
        Go(m, _free[m], _free[m] + half, Big(m) ? new Spot(here.X, here.Y + (here.Y < 25 ? size : -size)) : Toward(here, Rim, size), Pace(_a.Men[m]));
        Go(m, _free[m], _free[m] + half, here, Pace(_a.Men[m]));
    }

    /// <summary>Holding for the last shot: he keeps it out top, dribbling, and the others keep changing places wide of him until it is time to go.</summary>
    private void RunItDown(int h, double from)
    {
        double left = Arrive - from;
        if (left < 0.8) return;
        int beats = Math.Max(1, (int)Math.Round(left / 2.4));
        for (int b = 0; b < beats; b++)
        {
            double t0 = from + left * b / beats, t1 = from + left * (b + 1) / beats;
            var placed = new List<int> { h };
            foreach (int m in Enumerable.Range(0, 5).Where(m => m != h).OrderByDescending(Work).ThenBy(m => m)) { Relocate(m, t0, t1, _at[h], placed, false, false, 0); placed.Add(m); }
        }
        // And in to where the last play starts from as it starts.
        double in1 = 0.5 + new Spot(31, _t.Top.Y).DistanceTo(_t.Top) / 8;
        Probe(h, from, Math.Max(from + 0.4, Arrive - in1), -1);
        Way(h, _free[h], 9, _t.Top);
    }

    // ---- The break --------------------------------------------------------------------------------------------------

    /// <summary>The jobs of the four without the ball: wide on each side, straight to the rim, and behind the ball.</summary>
    public static readonly string[] Jobs = { "wide-low", "wide-high", "rim-run", "trail" };

    private double Shoots(int m) => Of(_a.Men[m], Attr.ThreePoint, Attr.CatchAndShoot);

    /// <summary>How well a job suits a man: how soon he gets there, what he does there, and where the engine has him shooting from.</summary>
    private double Suits(int m, int job)
    {
        var p = _a.Men[m]; var at = _at[m];
        double v = -(job switch { 0 => at.DistanceTo(new Spot(14, 5)), 1 => at.DistanceTo(new Spot(14, 45)), 2 => at.DistanceTo(new Spot(5, 25)), _ => 40 - 0.6 * at.X }) / (Lane(p) * Legs(m));
        v += job switch { 0 or 1 => 0.7 * Shoots(m) - (Big(m) ? 0.8 : 0), 2 => 0.7 * Of(p, Attr.Dunk, Attr.Layup, Attr.Speed) + (Big(m) ? 0.5 : 0), _ => 0.4 * Shoots(m) - 0.5 * Of(p, Attr.Speed) };
        if (m == _a.Target && _a.Event.Kind == PlayKind.Shot)
            v += _a.Event.Zone switch { ShotZone.Rim or ShotZone.ShortMid => job == 2 ? 4 : 0, ShotZone.CornerThree => job < 2 ? 4 : 0, ShotZone.AboveBreakThree => job == 3 ? 2 : job < 2 ? 1 : 0, _ => job < 2 ? 1 : 0 };
        return v;
    }

    private void Break()
    {
        int h = Carrier; var four = Enumerable.Range(0, 5).Where(m => m != h).ToArray();
        // Who runs where: the best of the 24 ways.
        int[]? best = null; double top = double.MinValue;
        void Try(int[] jobs, int n, int used, double sum)
        {
            if (n == 4) { if (sum > top + 1e-9) { top = sum; best = (int[])jobs.Clone(); } return; }
            for (int j = 0; j < 4; j++) if ((used & 1 << j) == 0) { jobs[n] = j; Try(jobs, n + 1, used | 1 << j, sum + Suits(four[n], j)); }
        }
        Try(new int[4], 0, 0, 0);
        Job = Enumerable.Repeat("ball", 5).ToArray();
        for (int i = 0; i < 4; i++) Job[four[i]] = Jobs[best![i]];
        // He pushes it up the middle and comes down the side away from the man who will shoot (his own shot: the open side), so the defence has two to guard.
        int t = _a.Target;
        Side = t != h ? _at[t].Y > 25 && Job[t] != "wide-low" || Job[t] == "wide-high" ? -1 : 1 : _at[h].Y >= 25 ? 1 : -1;
        var at = _at[h]; double pace = Push(_a.Men[h]) * Legs(h), start = Math.Max(_a.Start, _free[h]);
        var top3 = new Spot(26, 25 + Side * 4.5);
        double needs = at.DistanceTo(top3) / (0.92 * pace) + 0.5, can = Math.Max(0.6, _t.Latest - start);
        if (needs > can) { pace = Math.Min(20, pace * needs / can); }
        var mid = new Spot((at.X + top3.X) / 2, 25 + (at.Y - 25) * 0.35);
        // (He doesn't stop there: what comes next goes on from his run.)
        Arrive = Math.Max(at.X > 40 ? Way(h, start, pace, true, mid, top3) : Way(h, start, pace, true, top3), _t.Earliest);
        foreach (int m in four)
        {
            var p = _a.Men[m]; double go = _a.Start + 0.4 * React(m), lane = Lane(p) * Legs(m); var from = _at[m];
            bool his = m == _a.Target && _a.Event.Kind == PlayKind.Shot;
            switch (Job[m])
            {
                case "wide-low" or "wide-high":
                {
                    double y(double v) => Job[m] == "wide-low" ? v : 50 - v;
                    bool corner = his ? _a.Event.Zone == ShotZone.CornerThree : Shoots(m) > 0.1;
                    var end = corner ? new Spot(4, y(3.5)) : new Spot(14, y(6));
                    if (from.X > 34) Way(m, go, lane, new Spot(Math.Max(30, from.X * 0.6), y(4.5)), end); else Way(m, go, lane, end);
                    break;
                }
                case "rim-run":
                {
                    // Down the middle to the front of the rim, then out of the way to the side the ball isn't on.
                    double run = Way(m, go, lane, new Spot(6, 25 - Side * 2.5));
                    if (!his && Arrive - run > 0.5) Way(m, run, Pace(p), new Spot(4, 25 - Side * 9));
                    break;
                }
                default:
                {
                    // Behind the ball, on its open side.
                    var end = new Spot(27, 25 - Side * 11);
                    double sum = from.DistanceTo(end), lag = Math.Max(0, Arrive + 0.3 - go - sum / (0.92 * lane) - 0.5);
                    Way(m, go, lag > 0.4 ? Math.Max(Jog(p), 0.92 * lane * (1 - lag / Math.Max(1, Arrive - go))) : lane, end);
                    break;
                }
            }
            Shake(m, Arrive);
        }
    }

    // ---- Against the press ------------------------------------------------------------------------------------------

    /// <summary>
    /// Against a full-court press: he is turned from side to side by the man on him, more the better that man is; a man comes back to the middle to
    /// help. Near half court a second man may jump him: a good handler splits it, another gives it to the man in the middle and gets it back on the run.
    /// </summary>
    private void PressBreak()
    {
        int h = Carrier; var p = _a.Men[h]; var g = _a.Guards[h];
        var at = _at[h]; double start = Math.Max(_a.Start, _free[h]);
        if (at.X < 56) { Walk(); return; }   // already over half court
        double edge = Of(p, Attr.BallHandling, Attr.Agility) - Of(g, Attr.PerimeterDefense, Attr.Agility, Attr.WorkRate);
        double pace = Legs(h) * (11.5 + 1.8 * Of(p, Attr.Speed, Attr.BallHandling) + _t.Pace), wide = Math.Clamp(5.5 - 2 * edge, 3.5, 8);
        Side = at.Y >= 25 ? 1 : -1;
        // Turned every ten feet or so, and out towards a sideline, where the press wants him.
        int turns = Math.Max(1, (int)Math.Round((at.X - 54) / 11));
        double jam = 25 + Side * 11;
        var way = new List<Spot>();
        for (int i = 1; i <= turns; i++)
        {
            double u = i / (double)turns, y = at.Y + (jam - at.Y) * u;
            way.Add(new Spot(at.X + (54 - at.X) * u, Math.Clamp(i == turns ? jam : y + ((turns - i) % 2 == 0 ? 1 : -1) * Side * wide, 6, 44)));
        }
        double can = Math.Max(1, _t.Latest - start), needs = (Length(at, way.ToArray()) + 32) / (0.92 * pace) + 0.6;
        if (needs > can) pace = Math.Min(Push(p) + 1, pace * needs / can);
        double there = Way(h, start, pace, true, way.ToArray());
        int r = Best(m => m != h, m => Of(_a.Men[m], Attr.Passing, Attr.Decisions, Attr.CourtVision) - 0.03 * _at[m].DistanceTo(new Spot(52, 25)));
        // The man who comes back to the middle for him.
        var middle = new Spot(50, 25 - Side * 3);
        double from = Math.Max(_a.Start + 0.4, there - 1.4 - _at[r].DistanceTo(middle) / Lane(_a.Men[r]) * Legs(r));
        Stride(r, Math.Max(from, _free[r]), Math.Max(there - 0.1, _free[r] + 0.6), middle, Lane(_a.Men[r]) * Legs(r));
        bool splits = !_t.Trap || edge > 0.35 || there + 3.2 > _t.Latest;
        if (_t.Trap) ReleaseAt = there;
        if (splits) Way(h, there, pace, new Spot(44, 25 + Side * 6), _t.Top);
        else
        {
            const double fly = PossessionChoreographer.PassTime;
            Release = r;
            Passes.Add(new Pass(there + 0.15, fly, h, r));
            // Out of the trap he goes by on the inside and gets it back.
            var again = new Spot(40, 25 + Side * 4);
            Go(h, there, there + 0.35, new Spot(54.5, _at[h].Y - Side * 1.5), pace);
            Way(h, _free[h], Push(p), true, again);
            Go(r, _free[r], there + fly + 0.6, new Spot(47, 25 - Side * 4), Pace(_a.Men[r]));
            Passes.Add(new Pass(Math.Max(there + fly + 0.7, _free[h] - fly), fly, r, h));
            Way(h, _free[h], 10 + _t.Pace, _t.Top);
        }
        Arrive = Math.Max(_free[h], _t.Earliest);
        Others(h, Arrive);
        if (Arrive - _free[h] > 0.8) Probe(h, _free[h], Arrive, -1);
    }
}
