using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>A bounce of the ball on the floor, as drawn (and heard): a dribble by <see cref="Holder"/>, a bounce pass or a loose ball (−1).</summary>
public readonly record struct FloorBounce(double T, int Holder, Spot At);

/// <summary>
/// Run 559 (MV4, `claude/danny-movement-rules-dec25.md`; hunt 117's H887): the ball as it is drawn, worked out once from the trip's
/// <see cref="BallSegment"/>s and the paths the men really run. Each stretch starts where the last one ended, so the ball never jumps: a loose ball comes
/// down in the rebounder's hands, and at a dead ball it is thrown to the man who needs it. A man with the ball dribbles it on the side away from his
/// defender, changes hands on a bounce, stops his dribble once, and gathers it before a shot. How he does it comes from his abilities.
/// Nothing here is drawn at random, and it changes nothing else: the segments keep their times.
/// Heights are the picture's own: 0 the floor, 0.6 a man's hands at his waist, 1 a shot leaving his hand.
/// </summary>
public sealed class BallPath
{
    /// <summary>The fastest a pass is drawn when the passer had it long enough to let it go sooner (ft/s), and a dead ball thrown back.</summary>
    public const double PassSpeed = 55, TossSpeed = 40;
    /// <summary>Where a man holds the ball: this far in front of him; and dribbling it, this far in front and to the side (ft).</summary>
    public const double Front = 0.95, DribbleFront = 0.5, DribbleSide = 1.1;
    private const double Waist = 0.6, Settles = 0.25;

    private sealed class Leg
    {
        public double T0, T1; public BallMode Mode; public int Holder = -1, To = -1;
        public Spot A, B; public double ZA, ZB = Waist, Arc; public bool Bounces, Caught;
        // A hold: the touches of the dribble and the side of the body (−1 to 1) the ball is on at each, and when he gathers it.
        public double[] Touch = Array.Empty<double>(); public int[] Side = Array.Empty<int>(); public double High, Gather, Walks; public bool Shoots, Own, FreeThrow;
        // Where the ball was as the hold began, against where he holds it: it closes over a moment.
        public Spot Off; public double OffZ;
    }

    private readonly Choreography _c;
    private readonly List<Leg> _legs = new();
    public List<FloorBounce> Bounces { get; } = new();
    /// <summary>A man who catches it and goes straight up, or moves it straight on, plants his feet (heard as a squeak).</summary>
    public List<(double T, int Slot)> Plants { get; } = new();
    /// <summary>How many times a man changed hands with it, by slot.</summary>
    public int[] Changes { get; } = new int[10];

    /// <summary>Visual run V23: where a man's own routine at the line begins (his walk up to it, dribbling, is over), by slot and time.</summary>
    public List<(int Slot, double T)> Approaches { get; } = new();

    public BallPath(Choreography c)
    {
        _c = c;
        Lay(Raw());
    }

    // ---- What there is to draw --------------------------------------------------------------------------------------

    /// <summary>The segments in order without gaps or overlaps: one man's holds joined, and what the ball does between two moves (it stays).</summary>
    private List<Leg> Raw()
    {
        var o = new List<Leg>();
        void Put(Leg l)
        {
            if (l.T1 <= l.T0 + 1e-6) return;
            if (o.Count > 0 && l.Mode == BallMode.Held && o[^1] is { Mode: BallMode.Held } p && p.Holder == l.Holder && !Whistled(p.T1)) { p.T1 = l.T1; return; }
            o.Add(l);
        }
        // (A whistle ends a hold: what he does after it, at the line, is another one.)
        bool Whistled(double t) => _c.Moments.Any(m => m.E.Kind == PlayKind.Foul && Math.Abs(m.T - t) < 0.02);
        void Fill(double until)
        {
            if (o.Count == 0 || until <= o[^1].T1 + 1e-6) return;
            var p = o[^1];
            int has = p.Mode == BallMode.Held ? p.Holder : p.Mode == BallMode.Pass ? p.To : -1;
            Put(has >= 0 ? new Leg { T0 = p.T1, T1 = until, Mode = BallMode.Held, Holder = has } : new Leg { T0 = p.T1, T1 = until, Mode = BallMode.Loose, A = p.B, B = p.B, Arc = 0 });
        }
        foreach (var s in _c.Ball)
        {
            double from = o.Count == 0 ? 0 : o[^1].T1;
            if (s.T1 <= from + 1e-6) continue;
            if (o.Count > 0) { Fill(s.T0); from = o[^1].T1; }
            Put(new Leg { T0 = o.Count == 0 ? 0 : Math.Max(s.T0, from), T1 = s.T1, Mode = s.Mode, Holder = s.Holder, To = s.To, A = s.From, B = s.Dest, Arc = s.Arc, FreeThrow = s.FreeThrow });
        }
        Fill(_c.Length + 0.5);
        // A pass too quick to be thrown leaves his hands sooner.
        for (int i = 1; i < o.Count; i++)
            if (o[i] is { Mode: BallMode.Pass, Holder: >= 0, To: >= 0 } p && o[i - 1] is { Mode: BallMode.Held } h && h.Holder == p.Holder)
            {
                double needs = _c.PositionOf(p.Holder, p.T0).DistanceTo(_c.PositionOf(p.To, p.T1)) / PassSpeed;
                if (needs > p.T1 - p.T0) h.T1 = p.T0 = Math.Min(p.T0, Math.Max(h.T0 + Math.Min(0.25, (h.T1 - h.T0) * 0.5), p.T1 - needs));
            }
        return o;
    }

    private void Lay(List<Leg> raw)
    {
        Spot? at = _c.Input.DeadBallAt; double z = _c.Input.DeadBallZ;
        for (int i = 0; i < raw.Count; i++)
        {
            var l = raw[i]; var next = i + 1 < raw.Count ? raw[i + 1] : null;
            if (l.Mode == BallMode.Held && next is { FreeThrow: true } && Approach(l) is { } own) { raw.Insert(i + 1, own); next = own; }
            if (l.Mode == BallMode.Held)
            {
                var hands = Hands(l.Holder, l.T0);
                if (at is { } p && (p.DistanceTo(hands) > 2.4 || p.DistanceTo(_c.PositionOf(l.Holder, l.T0)) > 2.5))
                {
                    // It is somewhere else: thrown to him (the referee, for a free throw; the man who has it, after a whistle).
                    double d = p.DistanceTo(hands), took = Math.Min(Math.Clamp(d / TossSpeed, 0.2, 1), 0.8 * (l.T1 - l.T0));
                    var toss = new Leg { T0 = l.T0, T1 = l.T0 + took, Mode = BallMode.Loose, To = l.Holder, A = p, B = Hands(l.Holder, l.T0 + took), ZA = z, Arc = 0.35, Caught = true };
                    _legs.Add(toss); at = toss.B; z = toss.ZB;
                    l.T0 = toss.T1;
                }
                Hold(l, _legs.Count > 0 ? _legs[^1] : null, next);
                var (h0, z0) = Pose(l, l.T0);
                if (at is { } q) { l.Off = new Spot(q.X - h0.X, q.Y - h0.Y); l.OffZ = z - z0; }
                _legs.Add(l);
                (at, z) = At(l, l.T1);
                continue;
            }
            l.A = at ?? (l.Holder >= 0 ? Hands(l.Holder, l.T0) : l.A); l.ZA = at == null ? l.Mode == BallMode.Loose ? 0 : Waist : z;
            // It comes down in the hands of whoever has it next, if he is near enough to get there.
            int to = l.Mode == BallMode.Pass ? l.To : l.Mode == BallMode.Loose && next is { Holder: >= 0 } n && l.A.DistanceTo(l.B) + l.Arc > 0.01 ? n.Holder : -1;
            if (to >= 0 && Hands(to, l.T1) is var catches && (l.Mode == BallMode.Pass || l.A.DistanceTo(catches) <= PassSpeed * 1.1 * (l.T1 - l.T0))) { l.B = catches; l.Caught = true; }
            l.ZB = l.Mode == BallMode.Shot ? 1 : l.Caught ? Waist : 0;
            if (l.Mode == BallMode.Pass)
            {
                l.Bounces = OffTheFloor(l);
                if (l.Bounces) Bounces.Add(new(l.T0 + BounceAt * (l.T1 - l.T0), -1, Spot.Lerp(l.A, l.B, BounceAt)));
            }
            if (l.Mode == BallMode.Loose && l.T1 - l.T0 >= Rolls && l.A.DistanceTo(l.B) + l.Arc > 0.01)
                foreach (double u in l.Caught ? new[] { Hop1, Hop2 } : new[] { 0.5 }) Bounces.Add(new(l.T0 + u * (l.T1 - l.T0), -1, Spot.Lerp(l.A, l.B, u)));
            _legs.Add(l);
            (at, z) = At(l, l.T1);
        }
    }

    /// <summary>A ball loose for this long (s) bounces on the floor before somebody picks it up: this far along its way.</summary>
    private const double Rolls = 0.8, Hop1 = 0.35, Hop2 = 0.75;

    // ---- The pass ---------------------------------------------------------------------------------------------------

    /// <summary>How far along its way a bounce pass hits the floor.</summary>
    public const double BounceAt = 0.6;

    /// <summary>A bounce pass: into a man near the basket, or under the arms of a defender in its way, by a man who can throw one. Not a long one, not
    /// a handoff.</summary>
    private bool OffTheFloor(Leg l)
    {
        double d = l.A.DistanceTo(l.B);
        if (l.Holder < 0 || l.To < 0 || l.Holder / 5 != l.To / 5 || d is < 6 or > 21 || l.T1 - l.T0 > 0.75) return false;
        var rim = Basket(l.To);
        bool inside = l.B.DistanceTo(rim) < 9 && l.A.DistanceTo(rim) > 9;
        double mid = (l.T0 + l.T1) / 2, near = double.MaxValue;
        for (int k = 0; k < 5; k++)
        {
            var p = _c.PositionOf(l.To < 5 ? 5 + k : k, mid);
            double u = ((p.X - l.A.X) * (l.B.X - l.A.X) + (p.Y - l.A.Y) * (l.B.Y - l.A.Y)) / (d * d);
            if (u is > 0.15 and < 0.8) near = Math.Min(near, p.DistanceTo(Spot.Lerp(l.A, l.B, u)));
        }
        return inside ? near < 4 : near < 2.2 && HalfCourt.Of(_c.Players[l.Holder], Attr.Passing, Attr.CourtVision) > -0.1;
    }

    // ---- The man with the ball --------------------------------------------------------------------------------------

    private static Spot Basket(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);

    /// <summary>Which way he is playing: at the basket (at a point behind it, so it turns slowly as he gets there).</summary>
    private (double X, double Y) Way(int slot, Spot p)
    {
        double dx = Basket(slot).X + (slot < 5 ? 5 : -5) - p.X, dy = 25 - p.Y, d = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
        return (dx / d, dy / d);
    }

    private Spot Hands(int slot, double t) { var p = _c.PositionOf(slot, t); var f = Way(slot, p); return new(p.X + f.X * Front, p.Y + f.Y * Front); }

    /// <summary>The time between two touches (s): 0.55 standing, 0.32 at a sprint; a good handler's is quicker.</summary>
    public static double Rhythm(Player p, double speed) => (0.55 - 0.0115 * Math.Clamp(speed, 0, 20)) * (1 - 0.1 * HalfCourt.Of(p, Attr.BallHandling));
    /// <summary>How high he dribbles: a good handler keeps it low.</summary>
    public static double High(Player p) => 0.6 - 0.17 * HalfCourt.Of(p, Attr.BallHandling);
    /// <summary>How many touches he needs between two changes of hands: one for a 15 or better, two for a 10, three for a 6.</summary>
    public static int Between(Player p) => HalfCourt.Of(p, Attr.BallHandling, Attr.BallHandling, Attr.Agility) switch { >= 0.45 => 1, >= -0.05 => 2, _ => 3 };

    /// <summary>The ball is in play: the clock runs, or it has just changed hands on the run.</summary>
    private bool Live(double t) => _c.ClockAt(t) - _c.ClockAt(t + 0.15) > 1e-6 || _c.Next == PossessionStart.AfterStop && t >= _c.DefenceUntil;

    private double SpeedOf(int slot, double t) { var v = _c.VelocityOf(slot, t); return Math.Sqrt(v.X * v.X + v.Y * v.Y); }

    /// <summary>
    /// Visual run V23: a long way to the free-throw line in two parts. He dribbles as he walks up with it, picks it up, and then does what he always does before he shoots (<see cref="LineRoutine"/>), which is the hold returned. (Without the
    /// first part a man of one bounce walked up in silence.) Null: there is time only for the routine.
    /// </summary>
    private Leg? Approach(Leg l)
    {
        var p = _c.Players[l.Holder]; var his = LineRoutine.Of(p.Id); double gather = l.T1 - 0.4, own = gather - his.Lasts(Rhythm(p, 0));
        double from = Math.Max(l.T0 + 0.8, Math.Min(gather - Math.Max(1.1, 0.45 * (gather - l.T0)), own - 1.6)); if (own - from < 0.9) return null;
        var rest = new Leg { T0 = own, T1 = l.T1, Mode = BallMode.Held, Holder = l.Holder, Own = true }; (l.T1, l.Walks) = (own, from); Approaches.Add((l.Holder, own)); return rest;
    }

    /// <summary>How he has it over a hold: he catches it, dribbles if he has somewhere to go and the time, picks it up once, and gathers for what comes next.</summary>
    private void Hold(Leg l, Leg? before, Leg? next)
    {
        int s = l.Holder; var p = _c.Players[s];
        l.Shoots = next?.Mode == BallMode.Shot;
        l.High = High(p);
        double gather = l.Shoots ? 0.4 : next?.Mode == BallMode.Pass ? 0.15 : 0;
        l.Gather = Math.Max(l.T0, l.T1 - gather);
        // (A man already dribbling as the last trip ended goes on; one who caught it has it a moment first, longer standing.)
        double t = l.T0 + (before == null && _c.Carries ? 0 : before is { Mode: BallMode.Loose } ? 0.3 : SpeedOf(s, l.T0) > 7 ? 0.08 : 0.18);
        // At the free-throw line he bounces it a time or two (run 566: more when he waits longer for the others); with the ball dead anywhere else he holds it.
        // (Visual run V23: known from the shot itself. By the clock, an and-one that missed looked like live play from the basket on, so how he bounced it told the miss before he shot.)
        bool line = next is { FreeThrow: true };
        // (Visual run V23: as many times as he always does, if there is time for it.)
        if (line) t = Math.Max(t, l.Gather - Math.Min(l.Own ? 9 : Math.Max(1.1, 0.45 * (l.Gather - l.T0)), LineRoutine.Of(p.Id).Dribbles * Rhythm(p, 0) + 0.02)); else if (l.Walks > 0) t = Math.Max(t, l.Walks); else while (t < l.Gather && !Live(t)) t += 0.1;
        // (The man taking it out holds it.)
        if (s == _c.Inbounder && l.T1 <= (_c.InboundCaught ?? 0) || _c.Input.How == PossessionStart.AfterMake && _c.Ball[0].Mode == BallMode.Loose && _legs.Count > 0 && _legs.All(x => x.Mode == BallMode.Loose) && next?.Mode == BallMode.Pass) return;
        double room = l.Gather - t;
        // (So does a man who moves it straight on, when it has been round a few of them without a bounce.)
        if (!line && before is { Mode: BallMode.Pass } && l.T1 - l.T0 < 1.3 && (l.Shoots || l.T0 - Math.Max(Bounces.Select(b => b.T).DefaultIfEmpty(0).Max(), Plants.Select(q => q.T).DefaultIfEmpty(0).Max()) > 1.8)) Plants.Add((l.T0 + 0.05, s));
        if (room < 0.45) return;
        double far = 0; for (double x = t; x < l.Gather - 0.1; x += 0.2) far += _c.PositionOf(s, x).DistanceTo(_c.PositionOf(s, x + 0.2));
        if (!line && far < 1.5 && room < 0.8) return;   // he is going nowhere: he keeps it in his hands
        var at = new List<double> { t }; var side = new List<int> { 0 };
        side[0] = Lean(s, t, 0) >= 0 ? 1 : -1;
        int since = 9, least = Between(p);
        while (true)
        {
            double to = t + Rhythm(p, SpeedOf(s, t));
            if (to > l.Gather + 1e-9 || line && at.Count > LineRoutine.Of(p.Id).Dribbles || !line && l.Walks <= 0 && !Live(t)) break;
            int now = side[^1]; double lean = Lean(s, t, now);
            since++;
            if (lean * now < -0.25 && since > least) { now = -now; since = 0; Changes[s]++; }
            at.Add(to); side.Add(now);
            t = to;
        }
        if (at.Count < 2) return;
        // The last touch is the one he picks it up from (spread over the hold: he doesn't stop, and then wait).
        double k = Math.Min(1.25, (l.Gather - at[0]) / (at[^1] - at[0]));
        for (int i = 1; i < at.Count; i++) at[i] = at[0] + (at[i] - at[0]) * k;
        for (int i = 1; i < at.Count; i++) { double m = (at[i - 1] + at[i]) / 2; Bounces.Add(new(m, s, _c.PositionOf(s, m))); }
        l.Touch = at.ToArray(); l.Side = side.ToArray();
    }

    /// <summary>Which side of him the ball wants to be on (+1 one side, −1 the other): away from the man nearest him, and on the side he is going. A poor
    /// handler favours his right.</summary>
    private double Lean(int s, double t, int now)
    {
        var p = _c.PositionOf(s, t); var f = Way(s, p); double rx = -f.Y, ry = f.X;
        var v = _c.VelocityOf(s, t + 0.2);
        double lean = 0.09 * (v.X * rx + v.Y * ry), near = 9; int d = -1;
        for (int k = 0; k < 5; k++) { int o = s < 5 ? 5 + k : k; double x = _c.PositionOf(o, t).DistanceTo(p); if (x < near) { near = x; d = o; } }
        if (d >= 0)
        {
            var q = _c.PositionOf(d, t); double across = (q.X - p.X) * rx + (q.Y - p.Y) * ry;
            lean -= 0.5 * Math.Clamp(across / 1.5, -1, 1) * Math.Clamp((9 - near) / 5, 0, 1);
        }
        return lean + 0.25 * (1 - HalfCourt.Of(_c.Players[s], Attr.BallHandling)) * 0.6;
    }

    private static double Smooth(double u) { u = Math.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    /// <summary>Where a man has the ball at <paramref name="t"/> in a hold, and how high.</summary>
    private (Spot, double) Pose(Leg l, double t)
    {
        var p = _c.PositionOf(l.Holder, t); var f = Way(l.Holder, p); double rx = -f.Y, ry = f.X;
        double front = Front, side = 0, z = Waist;
        if (l.Shoots && t > l.Gather) z += (1 - Waist) * Smooth((t - l.Gather) / Math.Max(0.05, l.T1 - l.Gather));
        if (l.Touch.Length > 0 && t > l.Touch[0] - 0.15)
        {
            double w = Smooth(t < l.Touch[0] ? (t - l.Touch[0] + 0.15) / 0.15 : 1 - (t - l.Touch[^1]) / 0.18);
            if (w > 0)
            {
                double dz = l.High, ds = l.Side[t < l.Touch[0] ? 0 : ^1], df = DribbleFront;
                if (t >= l.Touch[0] && t < l.Touch[^1])
                {
                    int i = Array.BinarySearch(l.Touch, t); if (i < 0) i = ~i - 1;
                    double u = (t - l.Touch[i]) / (l.Touch[i + 1] - l.Touch[i]);
                    dz = l.High * Math.Abs(Math.Cos(Math.PI * u));
                    ds = l.Side[i] + (l.Side[i + 1] - l.Side[i]) * Smooth(u);
                    if (l.Side[i] != l.Side[i + 1]) df += (Front + 0.15 - df) * Math.Sin(Math.PI * u);   // across in front of him
                }
                front += (df - front) * w; side = ds * DribbleSide * w; z += (dz - z) * w;
            }
        }
        return (new Spot(p.X + f.X * front + rx * side, p.Y + f.Y * front + ry * side), z);
    }

    // ---- Reading it -------------------------------------------------------------------------------------------------

    private (Spot, double) At(Leg l, double t)
    {
        double u = Math.Clamp((t - l.T0) / Math.Max(1e-9, l.T1 - l.T0), 0, 1);
        switch (l.Mode)
        {
            case BallMode.Held:
            {
                var (p, z) = Pose(l, t);
                double k = 1 - Smooth((t - l.T0) / Settles);
                return k <= 0 ? (p, z) : (new Spot(p.X + l.Off.X * k, p.Y + l.Off.Y * k), Math.Max(0, z + l.OffZ * k));
            }
            case BallMode.Pass when l.Bounces:
            {
                double v = u < BounceAt ? u / BounceAt : (u - BounceAt) / (1 - BounceAt);
                return (Spot.Lerp(l.A, l.B, u), u < BounceAt ? l.ZA * (1 - v * v) : l.ZB * (1 - (1 - v) * (1 - v)));
            }
            case BallMode.Loose when l.Caught && l.T1 - l.T0 >= Rolls && l.Arc > 0:
            {
                // Down to the floor, a hop, and up into his hands.
                double v = u < Hop1 ? u / Hop1 : u < Hop2 ? 2 * (u - Hop1) / (Hop2 - Hop1) - 1 : (u - Hop2) / (1 - Hop2);
                return (Spot.Lerp(l.A, l.B, u), u < Hop1 ? l.ZA * (1 - v * v) : u < Hop2 ? l.Arc * (1 - v * v) : l.ZB * (1 - (1 - v) * (1 - v)));
            }
            case BallMode.Loose when !l.Caught:
                return (Spot.Lerp(l.A, l.B, u), l.ZA * (1 - Smooth((t - l.T0) / 0.3)) + Math.Abs(Math.Sin(u * Math.PI * 2)) * l.Arc);
            default:
                return (Spot.Lerp(l.A, l.B, u), l.ZA + (l.ZB - l.ZA) * u + Math.Sin(Math.PI * u) * l.Arc);
        }
    }

    /// <summary>Where the ball is at <paramref name="t"/>, how high, and who has it (0–9, or −1).</summary>
    public (Spot Ball, double Z, int Holder) At(double t)
    {
        if (_legs.Count == 0) return (_c.Input.DeadBallAt ?? new Spot(47, 25), 0, -1);
        int lo = 0, hi = _legs.Count - 1;
        while (lo < hi) { int m = (lo + hi + 1) / 2; if (_legs[m].T0 <= t + 1e-9) lo = m; else hi = m - 1; }
        var l = _legs[lo];
        var (p, z) = At(l, Math.Clamp(t, l.T0, l.T1));
        return (p, z, l.Mode == BallMode.Held ? l.Holder : -1);
    }
}
