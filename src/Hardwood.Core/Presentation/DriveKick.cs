using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 553 (MV1, Danny's rules of Dec 25: `claude/danny-movement-rules-dec25.md`): the drive and kick-out, planned as one
/// play. The ball swings to the man who will attack, he works his defender, the other four keep changing places round
/// him, he drives a side, the help comes, and the ball finds the man the engine says shoots.
/// Every move has a cause: the players' abilities and roles, who guards them, where the ball is, how much time there is and
/// what the engine decided. Nothing here is drawn at random: where there is a choice, the options are scored and the best is
/// taken, so the same trip is always the same picture. Presentation only: it reads the engine's plays and changes none.
/// Positions are in the basket's own frame: X is feet out from the rim towards midcourt, Y runs 0–50 across the floor.
/// </summary>
public sealed class DriveKick
{
    /// <summary>How the drive ends. Own: he finishes it. PullUp: he stops for a jumper. Kick: out to a shooter. OneMore: out
    /// to a man who moves it on. Dump: to a big by the rim. Cut: to a man cutting to it. Lost: he loses the ball. PickedOff: his
    /// pass is stolen. Whistle: he is fouled.</summary>
    public enum Finish { Own, PullUp, Kick, OneMore, Dump, Cut, Lost, PickedOff, Whistle }

    /// <summary>A man (0–4) runs to a spot over [T0, T1] at up to <see cref="Cap"/> ft/s. Hard: the play needs him there.
    /// Burst: he goes at it as hard as he can (a drive, a cut, the run to the shot).</summary>
    public sealed record Move(int Man, double T0, double T1, Spot To, double Cap, bool Hard = false, bool Burst = false);
    public sealed record Pass(double T, double Fly, int From, int To);

    /// <summary>What the plan is made from. <paramref name="Guards"/>[m] is the defender on man m; <paramref name="Start"/> and
    /// <paramref name="End"/> are when the set starts and when the engine's play is due (seconds into the trip).</summary>
    public sealed record Ask(IReadOnlyList<Player> Men, IReadOnlyList<Player> Guards, IReadOnlyList<Spot> At, IReadOnlyList<Role> Roles,
        int From, int Target, int Assister, PlayEvent Event, double Start, double End, int Threes);

    public List<Move> Moves { get; } = new();
    public List<Pass> Passes { get; } = new();
    public Finish End { get; private set; }
    public int Driver { get; private set; }
    /// <summary>When the drive starts, when it ends (the pull-up, the pass or the finish) and when the play is due.</summary>
    public double DriveAt { get; private set; }
    public double DriveEnd { get; private set; }
    public double PlayAt { get; private set; }
    /// <summary>+1: he drives towards the high side of the floor (Y over 25), −1: the low side.</summary>
    public int Side { get; private set; }
    /// <summary>Where the drive gets to, and where the shot is taken (the frame's own feet).</summary>
    public Spot Deep { get; private set; }
    public Spot Shot { get; private set; }
    /// <summary>How well the driver beats his man, −1 to 1: his handle, his moves and his first step against the defender's.</summary>
    public double Beat { get; private set; }

    /// <summary>How far short of a jump shooter the closeout was asked to stop, from the engine's contest (ft); −1 when there was none.</summary>
    public double Room { get; set; } = -1;

    private static readonly Spot Rim = new(0, 25);
    // Where the four off the ball may stand: the corners, the wings, the slots and the top (outside the arc), and the dunker's spots
    // and the elbows (for a man who plays inside).
    private static readonly Spot[] Arc = { new(2.6, 2.9), new(15.5, 5.6), new(23.6, 14), new(26.6, 25), new(23.6, 36), new(15.5, 44.4), new(2.6, 47.1) };
    private static readonly Spot[] Inside = { new(3.5, 14.5), new(3.5, 35.5), new(15, 17), new(15, 33) };

    private readonly Ask _a;
    private readonly Spot[] _at;      // where each man is heading (his last move's end)
    private readonly Spot[] _was;     // the place he left for it
    private readonly double[] _free;  // when his last move ends
    private DriveKick(Ask a) { _a = a; _at = a.At.ToArray(); _was = a.At.ToArray(); _free = Enumerable.Repeat(a.Start, 5).ToArray(); }

    /// <summary>The plan, or null when there is no time to run it.</summary>
    public static DriveKick? Plan(Ask a) { var d = new DriveKick(a); return d.Build() ? d : null; }

    /// <summary>The average of some abilities, −0.9 (1 of 20) to 1 (20): 0 is a 10. The 1–20 scale is the same in every league, so a
    /// lower league looks slower.</summary>
    public static double Of(Player p, params Attr[] of) => (of.Average(x => (double)p.Attributes[x]) - 10) / 10;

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

    private bool Big(int m) => _a.Roles[m] is Role.PostScorer or Role.RimRunner or Role.RimProtector
        || _a.Men[m].PrimaryPosition >= Position.PF && _a.Men[m].Attributes[Attr.ThreePoint] <= 9;
    /// <summary>How good he is at attacking his man off the dribble, against the man guarding him.</summary>
    private double Attack(int m) => Of(_a.Men[m], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration, Attr.Layup) - (Big(m) ? 0.6 : 0)
        - 0.5 * Of(_a.Guards[m], Attr.PerimeterDefense, Attr.Agility);
    private double Work(int m) => Of(_a.Men[m], Attr.OffBallMovement, Attr.OffBallMovement, Attr.WorkRate);
    private double React(int m) => 0.22 - 0.12 * Of(_a.Men[m], Attr.BasketballIQ, Attr.OffBallMovement);

    private int Best(Func<int, bool> who, Func<int, double> score) =>
        Enumerable.Range(0, 5).Where(who).OrderByDescending(score).ThenBy(m => m).DefaultIfEmpty(-1).First();

    private bool Build()
    {
        var e = _a.Event;
        int t = _a.Target, from = _a.From, helper = _a.Assister;
        bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree, close = e.Zone is ShotZone.Rim;
        int relay = -1;
        // 1. Who attacks, and how it ends: read back from the engine's play.
        switch (e.Kind)
        {
            case PlayKind.Turnover: Driver = t; End = Finish.Lost; break;
            case PlayKind.Steal: Driver = t; End = Finish.PickedOff; break;
            case PlayKind.Foul: Driver = t; End = Finish.Whistle; break;
            case PlayKind.Shot when helper >= 0 && helper != t:
            {
                // The assister made the pass, so the drive is his, unless he is no driver or a much better one has the ball: then
                // that man drives, and the assister moves it on.
                int better = Best(m => m != t && m != helper, Attack);
                bool onward = !close && better >= 0 && (Big(helper) && Attack(helper) < 0 || from == better && Attack(better) > Attack(helper) + 0.35 && _a.End - _a.Start > 6.5);
                Driver = onward ? better : helper;
                relay = onward ? helper : -1;
                End = onward ? Finish.OneMore : !close ? Finish.Kick : Big(t) ? Finish.Dump : Finish.Cut;
                break;
            }
            case PlayKind.Shot:
            {
                // Nobody assisted it. A miss says nothing about the pass before it, so a man who lives off the catch gets it from a
                // drive; a make with no assist is his own work.
                int other = from != t ? from : Best(m => m != t && !Big(m), Attack);
                bool catches = !e.Made && other >= 0 && !(Big(other) && Attack(other) < 0)
                    && (close ? Big(t) : Of(_a.Men[t], Attr.CatchAndShoot) + (three ? 0.25 : 0) > Of(_a.Men[t], Attr.ShotCreation, Attr.BallHandling));
                Driver = catches ? other : t;
                End = catches ? close ? Finish.Dump : Finish.Kick : close ? Finish.Own : Finish.PullUp;
                break;
            }
            default: return false;
        }
        var guard = _a.Guards[Driver];
        Beat = Math.Clamp(Of(_a.Men[Driver], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration) - Of(guard, Attr.PerimeterDefense, Attr.Agility), -1, 1);

        // 2. The time: the drive, then the pass and the shot, worked back from when the engine's play is due.
        double quick = Of(_a.Men[Driver], Attr.Speed, Attr.Acceleration);
        double drive = (1 - 0.1 * quick) * End switch
        {
            Finish.Own => 1.9,
            Finish.PullUp => e.Zone switch { ShotZone.CornerThree => 2.5, ShotZone.AboveBreakThree => 2.0, ShotZone.LongMid => 1.75, _ => 1.85 },   // with time to stop
            Finish.Lost or Finish.PickedOff or Finish.Whistle => 1.5,
            _ => 1.65,
        };
        double gather = close ? 0.35 : 0.75 - 0.15 * Of(_a.Men[t], Attr.CatchAndShoot);
        const double fly = PossessionChoreographer.PassTime, on = 0.5;   // on: how long the man in between holds it
        double after = End switch
        {
            Finish.Kick => fly + gather,
            Finish.OneMore => fly + on + fly + gather,
            Finish.Dump or Finish.Cut => 0.4 + gather,
            Finish.PickedOff => fly * 0.55,
            _ => 0.1,
        };
        PlayAt = _a.End;
        DriveAt = PlayAt - after - drive; DriveEnd = PlayAt - after;
        double before = DriveAt - _a.Start;
        int swings = from == Driver ? before >= 3.8 ? 2 : 0 : before >= 4.4 ? 2 : 1;
        if (before >= 8.5) swings = 3;
        if (before < (swings == 0 ? 0.4 : 1.1)) return false;

        // 3. The swings that get the ball to him: each to the nearest good passer in range.
        var route = new List<int> { from };
        for (int i = 1; i < swings; i++)
        {
            int last = route[^1];
            int x = Best(m => m != last && m != Driver && !(route.Count > 1 && m == route[^2]),
                m => -0.12 * Math.Abs(_at[m].DistanceTo(_at[last]) - 15) + 0.6 * Of(_a.Men[m], Attr.Passing, Attr.CourtVision) - (Big(m) ? 1.5 : 0) - (m == t ? 0.4 : 0));
            if (x < 0) break;
            route.Add(x);
        }
        if (swings > 0) route.Add(Driver);
        double hold = before / route.Count;

        // 4. The build-up: whoever has it works his man, and at every beat (a pass, or every second and a half) the other four pick
        // their next place.
        for (int i = 0; i < route.Count; i++)
        {
            int has = route[i];
            double a = _a.Start + hold * i, b = a + hold;
            bool lastHold = i == route.Count - 1;
            int next = lastHold ? -1 : route[i + 1];
            double got = i == 0 ? a : a + fly;
            if (lastHold) ChooseSide(relay);
            int parts = Math.Max(1, (int)Math.Round(hold / 1.7));
            for (int q = 0; q < parts; q++)
            {
                double p0 = a + hold * q / parts, p1 = a + hold * (q + 1) / parts;
                var order = Enumerable.Range(0, 5).Where(m => m != has).OrderByDescending(m => m == next).ThenByDescending(Work).ThenBy(m => m).ToList();
                var placed = new List<int> { has };
                foreach (int m in order)
                {
                    // He gave it up and goes: a give-and-cut through the lane and out to an empty corner.
                    if (q == 0 && i > 0 && m == route[i - 1] && !Big(m) && Work(m) + Of(_a.Men[m], Attr.BasketballIQ) > -0.1 && DriveAt - p0 > 3.3 && CutThrough(m, p0, has)) { placed.Add(m); continue; }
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

        // 5. The drive, by the chosen side: a step back, then a burst past his man's hip.
        var p = _at[Driver];
        double burst = Burst(_a.Men[Driver]);
        if (End == Finish.Own) Shot = OpenSpot(e.Zone, new Spot(8, 25 + Side * 5), 0);
        else if (End == Finish.PullUp) Shot = OpenSpot(e.Zone, three ? new Spot(p.X, p.Y + Side * 6) : Polar(14, Side * 0.55), 0);
        Deep = End is Finish.Own or Finish.PullUp ? Shot : End == Finish.Lost ? Polar(12.5, Side * 0.45) : Polar(9.5 - 3.5 * Beat, Side * 0.6);
        if (End == Finish.PullUp && three)
            // One hard dribble at the rim to put his man on his heels, then back behind the line.
            Add(Driver, DriveAt, DriveAt + drive * 0.45, Toward(p, Rim, 3.5), burst, burst: true);
        else
        {
            var hip = Spot.Lerp(p, Deep, 0.4);
            Add(Driver, DriveAt, DriveAt + drive * 0.5, new Spot(hip.X, hip.Y + Side * 2.2), burst, burst: true);
        }
        Add(Driver, _free[Driver], DriveEnd, Deep, burst, End is Finish.Own or Finish.PullUp, true);

        // 6. The other four move with the drive: the shooter to his shot, one man behind the ball, the rest out of its way.
        var on2 = new List<int> { Driver };
        double catchAt = PlayAt - gather;
        if (End is Finish.Kick or Finish.OneMore)
        {
            Shot = OpenSpot(e.Zone, _at[t], 6);
            ToShot(t, End == Finish.Kick ? DriveAt + 0.3 * drive : DriveEnd - 0.2, catchAt);
            on2.Add(t);
            if (relay >= 0) { Relocate(relay, DriveAt, DriveEnd + 0.2, Deep, on2, true, true, 1); on2.Add(relay); }
        }
        else if (End is Finish.Dump or Finish.Cut)
        {
            Shot = OpenSpot(e.Zone, End == Finish.Dump ? new Spot(4, 25 - Side * 8) : _at[t], 0);
            if (End == Finish.Dump) Add(t, DriveAt + React(t), DriveAt + 0.7 * drive, new Spot(3.5, 25 - Side * 8.5), Pace(_a.Men[t]));
            Add(t, Math.Max(_free[t], DriveAt + 0.35 * drive), catchAt, Shot, Burst(_a.Men[t]), true);
            on2.Add(t);
        }
        foreach (int m in Enumerable.Range(0, 5).Where(m => !on2.Contains(m)).OrderByDescending(Work).ThenBy(m => m).ToList())
        {
            Relocate(m, DriveAt, DriveEnd + 0.1, Deep, on2, false, true, 1);
            on2.Add(m);
        }
        if (End is Finish.Kick or Finish.OneMore or Finish.Dump or Finish.Cut or Finish.PickedOff)
        {
            // (A stolen pass: to the thief's own man, whose lane he jumps.)
            int to = End == Finish.OneMore ? relay : End == Finish.PickedOff ? Best(m => m != Driver, m => -0.1 * Math.Abs(_at[m].DistanceTo(Deep) - 16) + 0.5 * Of(_a.Men[m], Attr.ThreePoint) + (_a.Guards[m] == e.Actor ? 2 : 0)) : t;
            double f = End is Finish.Dump or Finish.Cut ? 0.4 : fly;
            Passes.Add(new Pass(DriveEnd, f, Driver, to));
            // 7. The ball is out: the driver gets out of the lane and the rest shift to where it went.
            var after2 = new List<int> { to, t };
            if (relay >= 0)
            {
                Passes.Add(new Pass(DriveEnd + fly + on, fly, relay, t));
                Add(relay, DriveEnd + fly - 0.1, DriveEnd + fly + on, Toward(_at[relay], _at[t], 2.5), Pace(_a.Men[relay]));
            }
            if (PlayAt - DriveEnd > 0.8)
                foreach (int m in Enumerable.Range(0, 5).Where(m => m != t && m != relay).OrderByDescending(m => m == Driver).ThenByDescending(Work).ThenBy(m => m).ToList())
                {
                    Relocate(m, DriveEnd, PlayAt + 0.3, Shot, after2, false, false, m == Driver ? 2 : 1);
                    after2.Add(m);
                }
        }
        return true;
    }

    /// <summary>Which side he attacks: where the shot will come from (away from a corner shooter, whose man is the one who must help at the rim;
    /// towards a wing shooter, whose man is one pass away), away from the bigs by the basket and from bodies in his path.</summary>
    private void ChooseSide(int relay)
    {
        var p = _at[Driver];
        double Score(int side)
        {
            var end = Polar(8, side * 0.6);
            double v = -0.02 * Math.Abs(end.Y - p.Y);
            int to = End == Finish.OneMore ? relay : End is Finish.Kick or Finish.Cut or Finish.Dump ? _a.Target : -1;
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
    private void Probe(int m, double t0, double t1, int next)
    {
        double hands = Of(_a.Men[m], Attr.BallHandling);
        bool big = Big(m);
        double wide = (big ? 1.4 : 3.6) + 1.4 * hands, deep = (big ? 1.2 : 2.6) + 0.8 * hands;
        var home = _at[m];
        // (Towards him from range; away from a man already close, so they keep their room.)
        double dir = next >= 0 ? Math.Sign(_at[next].Y - home.Y) * (_at[next].DistanceTo(home) > 15 ? 1 : -1) : -Side;
        if (dir == 0) dir = 1;
        int n = Math.Max(1, (int)Math.Round((t1 - t0) / 0.8));
        double pace = Pace(_a.Men[m]);
        for (int i = 0; i < n; i++)
        {
            // Counted from the end, so the last touch is always the one that leads to the pass or the drive.
            bool go = (n - 1 - i) % 2 == 0;
            var to = go ? new Spot(home.X - deep, home.Y + dir * wide) : new Spot(home.X + 0.8, home.Y - dir * wide * 0.5);
            if (!big) { double r = to.DistanceTo(Rim); if (r < 23.5) to = Toward(Rim, to, 23.5); }
            Add(m, t0 + (t1 - t0) * i / n, t0 + (t1 - t0) * (i + 1) / n, new Spot(to.X, Math.Clamp(to.Y, 4, 46)), pace);
        }
    }

    /// <summary>He gives it up and cuts through the lane to the emptier corner. False: both are taken.</summary>
    private bool CutThrough(int m, double t, int has)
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
    private void Relocate(int m, double t0, double t1, Spot ball, List<int> placed, bool receives, bool drives, int phase)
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
            if (m == _a.Target && m != Driver && phase == 0 && _a.Event.Kind == PlayKind.Shot && End is Finish.Kick or Finish.OneMore)
                v -= 0.09 * Math.Abs(s.DistanceTo(OpenSpot(_a.Event.Zone, s, 0)) - 10);
            if (v > top + 1e-9) { top = v; best = s; }
        }
        Try(here, big ? 0.6 + 0.5 * inside : 0.6 + 0.4 * shoot);
        for (int i = 0; i < Arc.Length; i++) Try(Arc[i], big ? -0.6 + 0.8 * shoot : 0.6 + 0.4 * shoot + (corner && i is 0 or 6 ? 0.35 : 0));
        foreach (var s in Inside) Try(s, big ? 0.6 + 0.5 * inside : -2);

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

    /// <summary>The shooter to his spot: a step in to turn his man's head, then out to the ball as it comes.</summary>
    private void ToShot(int m, double t0, double t1)
    {
        double run = Burst(_a.Men[m]), needs = _at[m].DistanceTo(Shot) / (0.75 * run) + 0.5;
        double go = Math.Max(_free[m], Math.Min(t0, t1 - needs));
        if (Work(m) > -0.2 && go - _free[m] > 0.3 && go - DriveAt > -0.3)
            Add(m, Math.Max(_free[m], go - 0.55), go, Toward(_at[m], Rim, 2.6 + Work(m)), Pace(_a.Men[m]));
        Add(m, Math.Max(_free[m], go), t1, Shot, run, true);
    }

    private void Add(int m, double t0, double t1, Spot to, double cap, bool hard = false, bool burst = false)
    {
        t0 = Math.Max(t0, _free[m]);
        t1 = Math.Max(t1, t0 + 0.2);
        to = new Spot(Math.Clamp(to.X, -4, 40), Math.Clamp(to.Y, 1.5, 48.5));
        Moves.Add(new Move(m, t0, t1, to, cap, hard, burst || hard));
        if (_at[m].DistanceTo(to) >= 4) _was[m] = _at[m];
        _at[m] = to; _free[m] = t1;
    }

    /// <summary>Where a man coming from <paramref name="near"/> gets the zone's shot: the nearest place in the zone to him, and for a shooter
    /// with a move to make, at least <paramref name="slide"/> feet along from where he stood.</summary>
    public Spot OpenSpot(ShotZone zone, Spot near, double slide)
    {
        double angle = Math.Atan2(near.Y - 25, near.X), range = Of(_a.Men[_a.Target], Attr.ThreePoint);
        if (zone == ShotZone.CornerThree) return new Spot(0.3, near.Y < 25 ? 1.9 : 48.1);
        var (r, lim) = zone switch
        {
            ShotZone.Rim => (2.6, 1.1),
            ShotZone.ShortMid => (9.5, 1.0),
            ShotZone.LongMid => (17.6, 0.95),
            _ => (25.4 + 0.7 * range, 0.86),
        };
        double at = Math.Clamp(angle, -lim, lim);
        var spot = Polar(r, at);
        if (slide > 0 && near.DistanceTo(spot) < slide)
        {
            // Already there: he slides along the arc, away from the side the ball is driven.
            double step = slide / r, to = at - Side * step;
            if (Math.Abs(to) > lim) to = at + Side * step;
            spot = Polar(r, Math.Clamp(to, -lim, lim));
        }
        return spot;
    }

    private static Spot Polar(double r, double angle) => new(Math.Cos(angle) * r, 25 + Math.Sin(angle) * r);
    private static Spot Toward(Spot from, Spot to, double dist)
    {
        double len = from.DistanceTo(to);
        return len < 1e-6 ? to : Spot.Lerp(from, to, dist / len);
    }
    /// <summary>How far a point is from the way between two others (ft).</summary>
    private static double FromPath(Spot s, Spot a, Spot b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy;
        double u = l < 1e-9 ? 0 : Math.Clamp(((s.X - a.X) * dx + (s.Y - a.Y) * dy) / l, 0, 1);
        return s.DistanceTo(Spot.Lerp(a, b, u));
    }
}
