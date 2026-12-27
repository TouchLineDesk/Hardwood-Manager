using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 555 (MV2, Danny's rules of Dec 25: `claude/danny-movement-rules-dec25.md`): what every planned half-court trip is made of.
/// The parts were written for the drive and kick-out (<see cref="DriveKick"/>, run 553); <see cref="SetPlay"/> plans the rest with them.
/// Every move has a cause: the players' abilities and roles, who guards them, where the ball is, how much time there is and
/// what the engine decided. Nothing here is drawn at random: where there is a choice, the options are scored and the best is taken.
/// Presentation only: it reads the engine's plays and changes none.
/// Positions are in the basket's own frame: X is feet out from the rim towards midcourt, Y runs 0–50 across the floor.
/// </summary>
public abstract class HalfCourt
{
    /// <summary>How the drive ends. Own: he finishes it. PullUp: he stops for a jumper. Kick: out to a shooter. OneMore: out
    /// to a man who moves it on. Dump: to a big by the rim. Cut: to a man cutting to it. Lost: he loses the ball. PickedOff: his
    /// pass is stolen. Whistle: he is fouled. Catch: a pass to the shooter with no drive before it.</summary>
    public enum Finish { Own, PullUp, Kick, OneMore, Dump, Cut, Lost, PickedOff, Whistle, Catch }

    /// <summary>A man (0–4) runs to a spot over [T0, T1] at up to <see cref="Cap"/> ft/s. Hard: the play needs him there.
    /// Burst: he goes at it as hard as he can (a drive, a cut, the run to the shot). Carry: he runs on through it to his next move.</summary>
    public sealed record Move(int Man, double T0, double T1, Spot To, double Cap, bool Hard = false, bool Burst = false, bool Carry = false);
    public sealed record Pass(double T, double Fly, int From, int To);

    /// <summary>What the plan is made from. <paramref name="Guards"/>[m] is the defender on man m; <paramref name="Start"/> and
    /// <paramref name="End"/> are when the set starts and when the engine's play is due (seconds into the trip). <paramref name="Swings"/>: 1 for a side that moves the ball.
    /// <paramref name="Break"/>: it comes straight off a fast break, so with no time for an action it is finished on the run.</summary>
    public sealed record Ask(IReadOnlyList<Player> Men, IReadOnlyList<Player> Guards, IReadOnlyList<Spot> At, IReadOnlyList<Role> Roles,
        int From, int Target, int Assister, PlayEvent Event, double Start, double End, int Threes, int Swings = 0, bool Break = false);

    public List<Move> Moves { get; } = new();
    public List<Pass> Passes { get; } = new();
    public Finish End { get; protected set; }
    public int Driver { get; protected set; }
    /// <summary>When the drive starts, when it ends (the pull-up, the pass or the finish) and when the play is due.</summary>
    public double DriveAt { get; protected set; }
    public double DriveEnd { get; protected set; }
    public double PlayAt { get; protected set; }
    /// <summary>+1: he drives towards the high side of the floor (Y over 25), −1: the low side.</summary>
    public int Side { get; protected set; }
    /// <summary>Where the drive gets to, and where the shot is taken (the frame's own feet).</summary>
    public Spot Deep { get; protected set; }
    public Spot Shot { get; protected set; }
    /// <summary>How well the driver beats his man, −1 to 1: his handle, his moves and his first step against the defender's.</summary>
    public double Beat { get; protected set; }

    /// <summary>How far short of a jump shooter the closeout was asked to stop, from the engine's contest (ft); −1 when there was none.</summary>
    public double Room { get; set; } = -1;

    protected static readonly Spot Rim = new(0, 25);
    // Where the four off the ball may stand: the corners, the wings, the slots and the top (outside the arc), and the dunker's spots
    // and the elbows (for a man who plays inside).
    protected static readonly Spot[] Arc = { new(2.6, 2.9), new(15.5, 5.6), new(23.6, 14), new(26.6, 25), new(23.6, 36), new(15.5, 44.4), new(2.6, 47.1) };
    protected static readonly Spot[] Inside = { new(3.5, 14.5), new(3.5, 35.5), new(15, 17), new(15, 33) };

    protected readonly Ask _a;
    /// <summary>What it was made from.</summary>
    public Ask Made => _a;
    protected readonly Spot[] _at;      // where each man is heading (his last move's end)
    protected readonly Spot[] _was;     // the place he left for it
    protected readonly double[] _free;  // when his last move ends
    protected HalfCourt(Ask a) { _a = a; _at = a.At.ToArray(); _was = a.At.ToArray(); _free = Enumerable.Repeat(a.Start, 5).ToArray(); }

    /// <summary>The average of some abilities, −0.9 (1 of 20) to 1 (20): 0 is a 10. The 1–20 scale is the same in every league, so a
    /// lower league looks slower.</summary>
    public static double Of(Player p, params ReadOnlySpan<Attr> of)
    {
        double sum = 0;
        foreach (var x in of) sum += p.Attributes[x];
        return (sum / of.Length - 10) / 10;
    }

    /// <summary>How open the shot was, 0 (smothered) to 1 (alone), from the engine's own contest number (about 12 on average, 8.5 to
    /// 15 for four shots in five).</summary>
    public static double Openness(PlayEvent e) => e.Contest is { } c ? Math.Clamp(0.5 - (c - 12) / 7, 0, 1) : 0.5;

    /// <summary>How long after it happened a defender starts to react to it (s): 0.08 for an average one, 0.02 for the best reader of the
    /// game, 0.13 for the worst. His legs add about 0.2, so he runs about 0.28 s behind his man, as in real tracking.</summary>
    public static double Late(Player p) => 0.08 - 0.06 * Of(p, Attr.BasketballIQ, Attr.HelpDefense, Attr.PerimeterDefense);

    /// <summary>His top pace attacking with the ball, and relocating without it (ft/s; a sprint is 22).</summary>
    public static double Burst(Player p) => 16.5 + 3.5 * Of(p, Attr.Speed, Attr.Acceleration);
    public static double Pace(Player p) => 12.5 + 2.5 * Of(p, Attr.Speed);

    /// <summary>How fast he picks up speed (ft/s²): real players are at 9 for one start in ten and 16 for one in a hundred. The burst of a drive
    /// or a cut is 12 for an 8, 15 for a 14 and 18 for a 19.</summary>
    public static double FirstStep(Player p, bool burst) => burst ? 13 + 5.5 * Of(p, Attr.Acceleration, Attr.Agility) : 10 + 2 * Of(p, Attr.Acceleration, Attr.Agility);

    protected bool Big(int m) => _a.Roles[m] is Role.PostScorer or Role.RimRunner or Role.RimProtector
        || _a.Men[m].PrimaryPosition >= Position.PF && _a.Men[m].Attributes[Attr.ThreePoint] <= 9;
    /// <summary>D99 (run 563): a big man who passes like a guard and is used for it (<see cref="Unicorns"/>): the ball goes in to him and comes out of his hands.</summary>
    protected bool Hub(int m) => Unicorns.Playing(_a.Men[m], _a.Roles[m]) == UnicornGift.Passer;
    /// <summary>How good he is at attacking his man off the dribble, against the man guarding him.</summary>
    protected double Attack(int m) => Of(_a.Men[m], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration, Attr.Layup) - (Big(m) ? 0.6 : 0)
        - 0.5 * Of(_a.Guards[m], Attr.PerimeterDefense, Attr.Agility);
    protected double Work(int m) => Of(_a.Men[m], Attr.OffBallMovement, Attr.OffBallMovement, Attr.WorkRate);
    protected double React(int m) => 0.22 - 0.12 * Of(_a.Men[m], Attr.BasketballIQ, Attr.OffBallMovement);

    // Run 559 (MV4): a man's own way of playing, from his abilities: how he makes room for a jumper, gets by a man at the rim, or goes through him.
    /// <summary>He makes his own shot: the higher, the further he steps back from his man for a jumper (from about 0.15 up).</summary>
    protected double Craft(int m) => Of(_a.Men[m], Attr.ShotCreation, Attr.ShotCreation, Attr.Agility);
    /// <summary>+1: he goes round the last man with a long step across him; −1: straight through him.</summary>
    protected int AtTheRim(int m)
    {
        double round = Of(_a.Men[m], Attr.Agility, Attr.Layup, Attr.BallHandling), through = Of(_a.Men[m], Attr.Strength, Attr.Dunk);
        return round > 0.25 && round > through + 0.1 ? 1 : through > 0.25 && through > round + 0.1 ? -1 : 0;
    }
    /// <summary>How much better he is than the five he plays with, −1 to 1: a side works the ball through its best man.</summary>
    protected double Star(int m) => Math.Clamp((_a.Men[m].Overall - _a.Men.Average(p => (double)p.Overall)) / 3, -1, 1);

    protected int Best(Func<int, bool> who, Func<int, double> score) =>
        Enumerable.Range(0, 5).Where(who).OrderByDescending(score).ThenBy(m => m).DefaultIfEmpty(-1).First();

    /// <summary>True when the shooter gets it on the move, so he waits a run away from his spot.</summary>
    protected abstract bool RunsToShot { get; }
    /// <summary>How far out from the rim a move may go (ft): the half court, or for a trip up the floor all of it.</summary>
    protected virtual double Far => 40;
    /// <summary>Men who hold a formation or a job (a big at the elbow, the man on the block): they only shift on the spot.</summary>
    protected readonly HashSet<int> _stay = new();

    /// <summary>Run 559: how much a swing leans to the best man on the floor.</summary>
    public const double StarShare = 1.2;

    /// <summary>The swings that take the ball from one man to another: each to the nearest good passer in range.</summary>
    protected List<int> Route(int from, int to, int swings, int shooter)
    {
        var route = new List<int> { from };
        for (int i = 1; i < swings; i++)
        {
            int last = route[^1];
            int x = Best(m => m != last && m != to && !(route.Count > 1 && m == route[^2]) && !_stay.Contains(m),
                m => -0.12 * Math.Abs(_at[m].DistanceTo(_at[last]) - 15) + 0.6 * Of(_a.Men[m], Attr.Passing, Attr.CourtVision) + StarShare * Star(m)
                    - (Big(m) ? Math.Clamp(1.5 - 2.5 * Of(_a.Men[m], Attr.Passing, Attr.CourtVision), 0.2, 1.5) : 0) - (m == shooter ? 0.4 : 0));   // (run 559: a big who passes like a guard is played through)
            if (x < 0) break;
            route.Add(x);
        }
        if (swings > 0 && route[^1] != to) route.Add(to);
        return route;
    }

    /// <summary>The build-up over <paramref name="before"/> seconds: whoever has it works his man, and at every beat (a pass, or every second
    /// and a half) the other four pick their next place. <paramref name="until"/>: when the action starts.</summary>
    protected void BuildUp(List<int> route, double before, double until, Action? last)
    {
        const double fly = PossessionChoreographer.PassTime;
        // (Run 559: the best man on the floor keeps it longer than the rest.)
        double sum = route.Sum(Keeps), start = _a.Start;
        double Keeps(int m) => 1 + 0.5 * Math.Max(-0.4, Star(m));
        for (int i = 0; i < route.Count; i++)
        {
            int has = route[i];
            double hold = before * Keeps(has) / sum, a = start, b = a + hold;
            start = b;
            bool lastHold = i == route.Count - 1;
            int next = lastHold ? -1 : route[i + 1];
            double got = i == 0 ? a : a + fly;
            if (lastHold) last?.Invoke();
            int parts = Math.Max(1, (int)Math.Round(hold / 1.7));
            for (int q = 0; q < parts; q++)
            {
                double p0 = a + hold * q / parts, p1 = a + hold * (q + 1) / parts;
                var order = Enumerable.Range(0, 5).Where(m => m != has).OrderByDescending(m => m == next).ThenByDescending(Work).ThenBy(m => m).ToList();
                var placed = new List<int> { has };
                foreach (int m in order)
                {
                    // He gave it up and goes: a give-and-cut through the lane and out to an empty corner.
                    if (q == 0 && i > 0 && m == route[i - 1] && !Big(m) && !_stay.Contains(m) && Work(m) + Of(_a.Men[m], Attr.BasketballIQ) > -0.1 && until - p0 > 3.3 && CutThrough(m, p0, has)) { placed.Add(m); continue; }
                    Relocate(m, p0, p1, _at[has], placed, next == m && q == parts - 1, lastHold && q == parts - 1, 0);
                    placed.Add(m);
                }
            }
            Probe(has, got, b, next);
            if (!lastHold)
            {
                Passes.Add(new Pass(b, fly, has, next));
                // He steps to meet it.
                Add(next, b - 0.25, b + fly, Toward(_at[next], _at[has], 2.5), Pace(_a.Men[next]));
            }
        }
    }

    /// <summary>Which side he attacks: where the shot will come from (away from a corner shooter, whose man is the one who must help at the rim;
    /// towards a wing shooter, whose man is one pass away; <paramref name="to"/> is who gets it from the drive, or −1), away from the bigs by the basket and from bodies in his path.</summary>
    protected void ChooseSide(int to)
    {
        var p = _at[Driver];
        double Score(int side)
        {
            var end = Polar(8, side * 0.6);
            double v = -0.02 * Math.Abs(end.Y - p.Y);
            if (to >= 0)
            {
                double his = Math.Sign(_at[to].Y - 25) * side;
                v += End == Finish.Kick && _at[to].X > 10 && _a.Event.Zone != ShotZone.CornerThree ? 0.8 * his : -0.8 * his;
            }
            for (int m = 0; m < 5; m++)
            {
                if (m == Driver) continue;
                double room = FromPath(_at[m], p, end);
                if (room < 12) v -= (12 - room) * 0.08;
                // The defender who is the better helper is the one to stay away from.
                if ((_at[m].Y - 25) * side > 0) v -= 0.4 * Of(_a.Guards[m], Attr.HelpDefense, Attr.Block);
            }
            return v;
        }
        Side = Score(1) > Score(-1) ? 1 : -1;
    }

    /// <summary>The man with the ball while he waits: he goes at his defender, backs out and changes sides, more the better he handles it.
    /// Before a pass he dribbles towards the man he will throw to; before a drive he sets his man up the other way.</summary>
    protected void Probe(int m, double t0, double t1, int next)
    {
        double hands = Of(_a.Men[m], Attr.BallHandling);
        bool big = Big(m);
        double wide = (big ? 1.4 : 3.6) + 1.4 * hands, deep = (big ? 1.2 : 2.6) + 0.8 * hands;
        var home = _at[m];
        // (Towards him from range; away from a man already close, so they keep their room.)
        double dir = next >= 0 ? Math.Sign(_at[next].Y - home.Y) * (_at[next].DistanceTo(home) > 15 ? 1 : -1) : -Side;
        if (dir == 0) dir = 1;
        if (home.X < 9 && Math.Abs(home.Y - 25) > 15) deep = -deep;   // run 557: in a corner he works up out of it (he backed over the baseline)
        int n = Math.Max(1, (int)Math.Round((t1 - t0) / (0.85 - 0.2 * hands)));   // run 559: the better his handle, the quicker he goes from side to side
        double pace = Pace(_a.Men[m]);
        for (int i = 0; i < n; i++)
        {
            // Counted from the end, so the last touch is always the one that leads to the pass or the drive.
            bool go = (n - 1 - i) % 2 == 0;
            var to = go ? new Spot(home.X - deep, home.Y + dir * wide) : new Spot(home.X + 0.8, home.Y - dir * wide * 0.5);
            if (!big) { double r = to.DistanceTo(Rim); if (r < 23.5) to = Toward(Rim, to, 23.5); }
            Add(m, t0 + (t1 - t0) * i / n, t0 + (t1 - t0) * (i + 1) / n, new Spot(Math.Max(1.5, to.X), Math.Clamp(to.Y, 4, 46)), pace);
        }
    }

    /// <summary>He gives it up and cuts through the lane to the emptier corner. False: both are taken.</summary>
    protected bool CutThrough(int m, double t, int has)
    {
        double Room(Spot s) => Enumerable.Range(0, 5).Where(x => x != m).Min(x => _at[x].DistanceTo(s));
        var to = Room(Arc[0]) >= Room(Arc[^1]) ? Arc[0] : Arc[^1];
        if (Room(to) < 11.5) return false;
        double a = t + 0.15, side = to.Y < 25 ? 1 : -1;
        var lane = new Spot(5, 25 + side * 2.5);
        double run = Burst(_a.Men[m]), b = a + _at[m].DistanceTo(lane) / (0.82 * run) + 0.45;
        Add(m, a, b, lane, run, burst: true);
        Add(m, b, b + lane.DistanceTo(to) / (0.8 * Pace(_a.Men[m])) + 0.4, to, Pace(_a.Men[m]));
        return true;
    }

    /// <summary>A man off the ball picks his next place for the beat [t0, t1] and goes; with time to spare he jabs in and pops back out to
    /// shake his man. <paramref name="phase"/>: 0 the build-up, 1 as the ball is driven or kicked, 2 the driver getting out.</summary>
    protected void Relocate(int m, double t0, double t1, Spot ball, List<int> placed, bool receives, bool drives, int phase)
    {
        var man = _a.Men[m];
        double start = Math.Max(t0 + React(m), _free[m]), time = t1 - start;
        if (time < 0.35) return;
        double pace = phase == 2 ? Burst(man) * 0.85 : Pace(man), reach = Math.Max(0, time - 0.3) * pace * 0.8, work = Work(m);
        double shoot = Of(man, Attr.ThreePoint, Attr.CatchAndShoot), inside = Of(man, Attr.CloseShot, Attr.Dunk, Attr.PostMoves);
        bool big = Big(m), corner = _a.Roles[m] is Role.SpotUpShooter or Role.ThreeAndD;
        var here = _at[m];
        var best = here; double top = double.MinValue;
        void Try(Spot s, double fit)
        {
            if (_a.Threes <= 30 && s.DistanceTo(Rim) > 17) s = Toward(Rim, s, 16.5);   // attack the paint: everyone comes in
            double d = here.DistanceTo(s), v = fit;
            bool stay = d < 4;
            v -= stay ? 0.7 + 0.5 * work + (phase > 0 ? 0.5 : 0) : 0.03 * d;
            if (d > reach) v -= 0.22 * (d - reach);
            if (!stay && _was[m].DistanceTo(s) < 4) v -= 0.6;
            foreach (int q in Enumerable.Range(0, 5))
            {
                if (q == m) continue;
                double gap = _at[q].DistanceTo(s), want = placed.Contains(q) ? 12 : 9;
                if (gap < want) v -= 0.3 * (want - gap);
            }
            // Room round the ball, and round the way it will be driven.
            double near = s.DistanceTo(ball);
            if (near < 14) v -= 0.22 * (14 - near);
            if (drives && phase < 2 && Driver != m)
            {
                double off = FromPath(s, phase == 0 ? _at[Driver] : ball, phase == 0 ? Polar(8, Side * 0.6) : new Spot(ball.X * 0.3, 25));
                if (off < 9) v -= 0.3 * (9 - off);
            }
            // Behind the drive: somebody fills the place the ball left, so there is always a way out.
            if (phase == 1 && !big) v += 0.5 * Math.Max(0, 1 - s.DistanceTo(Arc[3]) / 12);
            if (receives) v -= 0.12 * Math.Abs(near - 17);
            // The man who will shoot starts a run away from where he'll get it.
            if (m == _a.Target && m != Driver && phase == 0 && _a.Event.Kind == PlayKind.Shot && RunsToShot)
                v -= 0.09 * Math.Abs(s.DistanceTo(OpenSpot(_a.Event.Zone, s, 0)) - 10);
            if (v > top + 1e-9) { top = v; best = s; }
        }
        if (!_stay.Contains(m))
        {
            Try(here, big ? 0.6 + 0.5 * inside : 0.6 + 0.4 * shoot);
            for (int i = 0; i < Arc.Length; i++) Try(Arc[i], big ? -0.6 + 0.8 * shoot : 0.6 + 0.4 * shoot + (corner && i is 0 or 6 ? 0.35 : 0));
            foreach (var s in Inside) Try(s, big ? 0.6 + 0.5 * inside : -2);
        }

        double dist = here.DistanceTo(best);
        if (dist >= 4)
        {
            double by = Math.Min(t1 + 0.15, start + dist / (0.72 * pace) + 0.35);
            Add(m, start, by, best, pace);
            start = by; time = t1 - by;
        }
        // Nobody admires the ball: a jab at the rim (or, inside, a step across the lane) and back out.
        if (time > 0.75 && work > -0.6 && phase < 2)
        {
            double size = (big ? 2.2 : 2.8) + 1.4 * work, half = Math.Min(0.75, time / 2);
            var jab = big ? new Spot(best.X + 0.8, best.Y + (best.Y < 25 ? size : -size)) : Toward(best, Rim, size);
            Add(m, start, start + half, jab, pace);
            Add(m, start + half, start + 2 * half, best, pace);
        }
    }

    protected void Add(int m, double t0, double t1, Spot to, double cap, bool hard = false, bool burst = false)
    {
        t0 = Math.Max(t0, _free[m]);
        t1 = Math.Max(t1, t0 + 0.2);
        to = new Spot(Math.Clamp(to.X, -4, Far), Math.Clamp(to.Y, 1.5, 48.5));
        Moves.Add(new Move(m, t0, t1, to, cap, hard, burst || hard));
        if (_at[m].DistanceTo(to) >= 4) _was[m] = _at[m];
        _at[m] = to; _free[m] = t1;
    }

    /// <summary>The place in a shot zone nearest to a man (the frame's own feet).</summary>
    public static Spot InZone(ShotZone zone, Spot near) => InZone(zone, near, 0, out _, out _);
    private static Spot InZone(ShotZone zone, Spot near, double range, out double r, out double lim)
    {
        (r, lim) = zone switch
        {
            ShotZone.Rim => (2.6, 1.1),
            ShotZone.ShortMid => (9.5, 1.0),
            ShotZone.LongMid => (17.6, 0.95),
            _ => (25.4 + 0.7 * range, 0.86),
        };
        if (zone == ShotZone.CornerThree) return new Spot(0.3, near.Y < 25 ? 1.9 : 48.1);
        return Polar(r, Math.Clamp(Math.Atan2(near.Y - 25, near.X), -lim, lim));
    }

    /// <summary>Where a man coming from <paramref name="near"/> gets the zone's shot: the nearest place in the zone to him, and for a shooter
    /// with a move to make, at least <paramref name="slide"/> feet along from where he stood.</summary>
    public Spot OpenSpot(ShotZone zone, Spot near, double slide)
    {
        var spot = InZone(zone, near, Of(_a.Men[_a.Target], Attr.ThreePoint), out double r, out double lim);
        if (zone == ShotZone.CornerThree) return spot;
        double at = Math.Clamp(Math.Atan2(near.Y - 25, near.X), -lim, lim);
        if (slide > 0 && near.DistanceTo(spot) < slide)
        {
            // Already there: he slides along the arc, away from the side the ball is driven.
            double step = slide / r, to = at - Side * step;
            if (Math.Abs(to) > lim) to = at + Side * step;
            spot = Polar(r, Math.Clamp(to, -lim, lim));
        }
        return spot;
    }

    protected static Spot Polar(double r, double angle) => new(Math.Cos(angle) * r, 25 + Math.Sin(angle) * r);
    protected static Spot Toward(Spot from, Spot to, double dist)
    {
        double len = from.DistanceTo(to);
        return len < 1e-6 ? to : Spot.Lerp(from, to, dist / len);
    }
    /// <summary>How far a point is from the way between two others (ft).</summary>
    protected static double FromPath(Spot s, Spot a, Spot b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy;
        double u = l < 1e-9 ? 0 : Math.Clamp(((s.X - a.X) * dx + (s.Y - a.Y) * dy) / l, 0, 1);
        return s.DistanceTo(Spot.Lerp(a, b, u));
    }
}
