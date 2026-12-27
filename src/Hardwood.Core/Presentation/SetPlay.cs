using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>A trip a side has already run: the action, whether it scored (null: not known), and the action called if the time left made it another.
/// The next call is made from these.</summary>
public readonly record struct RanPlay(string Action, bool? Scored, string? Asked = null);

/// <summary>
/// Run 555 (MV2, `claude/danny-movement-rules-dec25.md`): every half-court action but the drive and kick-out, planned as one play:
/// the ball gets to the man who starts it, the action runs at the pace of the men in it, and the ball goes on to the man the engine
/// says shoots. The men who aren't in it keep changing places round it. The parts are <see cref="HalfCourt"/>'s; nothing is drawn at random.
/// </summary>
public sealed class SetPlay : HalfCourt
{
    /// <summary>Something the picture is marked with (a screen, a cut, a post-up), and something the commentary says.</summary>
    public sealed record Mark(double T, string Tag, int Man);
    public sealed record Say(double T, string What, int A, int B);
    /// <summary>The man guarding <paramref name="Man"/> is held up (on a screen, or beaten off the dribble) by up to <paramref name="By"/> seconds more.</summary>
    public sealed record HeldUp(int Man, double From, double To, double By);
    /// <summary>A ball screen as the defence must answer it.</summary>
    public sealed record BallScreen(double T, int User, int Screener, Spot At, Spot Round);

    public List<Mark> Marks { get; } = new();
    public List<Say> Says { get; } = new();
    public List<HeldUp> Held { get; } = new();
    /// <summary>Run 559 (MV4): a screen set on the man guarding <paramref name="Man"/>, who runs into it at <paramref name="T"/> and is held there <paramref name="For"/> seconds.</summary>
    public sealed record Pick(double T, int Screener, int Man, double For);
    public List<Pick> Picks { get; } = new();
    public BallScreen? Screen { get; private set; }
    /// <summary>The action run (a tag from <see cref="PossessionChoreographer.ActionsOf"/>), or null: no time for one, just the ball to the shot.</summary>
    public string? Action { get; }
    /// <summary>The man it is run for or by: the ball handler of a screen, the man on the block, the isolation.</summary>
    public int User { get; private set; } = -1;
    /// <summary>True when the last pass (or the shot) came out of a drive, so the defence had to help.</summary>
    public bool Drove { get; private set; }

    /// <summary>Run 559: his jumper came off a step back.</summary>
    public bool StepsBack { get; private set; }

    private readonly bool _drag;
    private bool _plain, _ownMove;
    private readonly Players _cast;
    private int _has;
    private double _now;
    private bool _spotted;   // the action itself has already sent the shooter to his spot
    private bool _posting;   // the man with the ball has his back to the basket

    /// <summary>Who does what in an action: the man with the ball (or the one it is for), the screener, the cutter or curler, and a fourth man.</summary>
    private sealed record Players(int U, int B, int C, int X);

    protected override bool RunsToShot => _a.Target != _cast.U;

    private SetPlay(Ask a, string? action, bool drag, Players cast) : base(a) { Action = action; _drag = drag; _cast = cast; Side = 1; _has = a.From; }

    /// <summary>The plan of <paramref name="action"/>, or null when there isn't the time for it. With no action (null) there is always a plan: the ball
    /// goes to the shooter in the time there is. <paramref name="man"/>: the man a called play is for, or −1.</summary>
    public static SetPlay? Plan(Ask a, string? action, bool drag = false, int man = -1) => Plan(a, action, drag, man, false);
    /// <param name="plain">Run 559: he finishes it the short way: his own moves (a step back, a step across) didn't fit the time.</param>
    private static SetPlay? Plan(Ask a, string? action, bool drag, int man, bool plain)
    {
        var cast = action == null ? new Players(a.From, -1, -1, -1) : new SetPlay(a, action, drag, new(0, 1, 2, 3)).Cast(action, man);
        if (cast == null) return null;
        // The action takes the time its men need, so how long to swing it first is found by trying (the later it starts, the later the shot).
        SetPlay? best = null; double pre = Math.Max(0.3, a.End - a.Start - 5), off = double.MaxValue, early = -1, over = double.MaxValue; int swings = -1;
        for (int k = 0; k < 12; k++)
        {
            var p = new SetPlay(a, action, drag, cast) { _plain = plain };
            swings = p.Build(pre, k < 3 ? -1 : swings);   // (settled after a few tries: one more swing moves the men, and the end jumps)
            double late = p.PlayAt - a.End;
            // Early is only a wait on the spot; late stretches the trip.
            double miss = late > 0 ? late * 2 : -late;
            if (miss < off) { off = miss; best = p; }
            if (Math.Abs(late) < 0.1 || late > 0 && pre <= 0.3 || over - early < 0.03) break;
            if (k == 3) { early = -1; over = double.MaxValue; }
            // (The end can still jump: between a start that was too early and one that was too late, halve it.)
            if (late < 0) early = Math.Max(early, pre); else over = Math.Min(over, pre);
            double next = Math.Max(0.3, pre - late);
            pre = early >= 0 && next <= early || next >= over ? early < 0 ? Math.Max(0.3, over - 0.7) : over == double.MaxValue ? early + 0.7 : (early + over) / 2 : next;
        }
        if (action != null && best!.PlayAt > a.End + 0.5) return plain || !best._ownMove ? null : Plan(a, action, drag, man, true);
        // Run 557: a break with time in hand isn't finished on the run: they pull it out and work the ball to the shot.
        if (action == null && a.Break && best!.PlayAt < a.End - 0.6) return Plan(a with { Break = false }, null, drag, man, plain);
        best!.PlayAt = Math.Max(best.PlayAt, a.End);
        return best;
    }

    /// <summary>How long an action takes from its start to the shot when it isn't kept waiting (s), or null: nobody to run it.</summary>
    public static double? Needs(Ask a, string action)
    {
        if (new SetPlay(a, action, false, new(0, 1, 2, 3)).Cast(action, -1) is not { } cast) return null;
        var p = new SetPlay(a, action, false, cast); p.Build(0.3);
        return p.PlayAt - a.Start;
    }

    // ---- Which play -------------------------------------------------------------------------------------------------

    private static readonly (OffensiveSystem S, string A)[] All = Enum.GetValues<OffensiveSystem>()
        .SelectMany(s => PossessionChoreographer.ActionsOf(s).Select(x => (s, x))).ToArray();

    /// <summary>
    /// The action a trip runs, called for a reason: how much the system wants it (the league's play mix, leaning to the side's own system),
    /// how long it is since it was run, how well it fits the men and the matchups on the floor and the look it has to end in, the time there is, and what
    /// worked last time. Over a game the mix comes out as the system asks; nothing is drawn. <paramref name="among"/>: only these (a play the coach called). <paramref name="ran"/>: this side's trips so far
    /// (null: a caller that doesn't keep them; the same men are taken to have run it <paramref name="before"/> times).
    /// </summary>
    public static string Choose(Ask a, OffensiveSystem system, IReadOnlyList<RanPlay>? ran, int before, IReadOnlyList<string>? among = null)
    {
        var mix = PossessionChoreographer.PlayMix(system, a.Roles);
        var share = All.Select(x => mix[x.S] / PossessionChoreographer.ActionsOf(x.S).Count).ToArray();
        double sum = share.Sum();
        var fit = All.Select(x => new SetPlay(a, x.A, false, new(0, 1, 2, 3)).Fit(x.A)).ToArray();
        // A play that needs longer than the clock leaves waits for a longer trip.
        double time = a.End - a.Start;
        for (int i = 0; i < All.Length; i++) fit[i] -= 1.5 * Math.Max(0, (All[i].A == "drive-kick" ? 2.4 : Needs(a, All[i].A) ?? 9) + 0.5 - time);
        var count = new double[All.Length]; int n = 0, last = -1;
        // (A play the side hardly runs needs more of a reason than one of its own.)
        int Next(bool any = true)
        {
            int best = -1; double top = double.MinValue;
            for (int i = 0; i < All.Length; i++)
            {
                if (!any && among != null && !among.Contains(All[i].A)) continue;
                double v = share[i] / sum * (n + 1) - count[i] + 0.35 * fit[i] * (0.3 + 0.7 * Math.Min(1.5, share[i] / sum * All.Length)) - (i == last ? 100 : 0);
                if (ran != null)
                    for (int k = ran.Count - 1; k >= 0; k--)
                        if (ran[k].Action == All[i].A) { v += ran[k].Scored switch { true => 0.15, false => -0.05, _ => 0 }; break; }
                if (v > top + 1e-9) { top = v; best = i; }
            }
            return best;
        }
        void Ran(int i) { if (i < 0) return; count[i]++; n++; last = i; }
        if (ran != null) foreach (var r in ran)
            {
                Ran(Array.FindIndex(All, x => x.A == (r.Asked ?? r.Action)));   // (counted as called, so one that keeps running out of time isn't called for ever)
                last = Array.FindIndex(All, x => x.A == r.Action);
            }
        else for (int k = 0; k < before; k++) Ran(Next());
        return All[Next(false)].A;
    }

    /// <summary>How well an action suits the men and the look the engine's play ends in, about −1 to 1.5.</summary>
    private double Fit(string action)
    {
        if (Cast(action, -1) is not { } c) return -3;
        var e = _a.Event; int t = _a.Target, h = _a.Assister;
        bool shot = e.Kind == PlayKind.Shot, set = shot && h >= 0 && h != t, own = shot && !set, bigT = Big(t);
        bool rim = e.Zone == ShotZone.Rim, corner = e.Zone == ShotZone.CornerThree;
        double v = action switch
        {
            "pnr-high" or "pnr-side" or "pnr-horns" => !shot ? 0.2 : set ? h == c.U ? t == c.B ? 1.1 : corner ? 0.4 : 0.2 : -0.7 : t == c.U ? corner ? -0.8 : 0.6 : -0.4,
            "down-screen" => !shot ? 0 : set ? t == c.C ? corner ? 0.2 : 0.9 : -0.4 : t == c.C ? 0.1 : -0.5,
            "back-cut" => !shot ? 0 : set ? t == c.X && rim ? 1.2 : t == c.C ? 0.5 : -0.4 : -0.5,
            "ucla-cut" => !shot ? 0 : set ? t == c.C && rim ? 1.1 : t == c.X ? 0.6 : -0.4 : -0.5,
            "post-entry" or "high-low" or "post-split" => shot && t == c.U && e.Zone.IsThree() ? -1.5 : !shot ? bigT ? 0.5 : -0.2 : t == c.U ? own ? 1.2 : 0.3 : h == c.U ? 1.0 : -0.6,
            "hammer" => !shot ? 0 : set ? t == c.C && corner ? 1.3 : h == c.U ? 0.3 : -0.4 : t == c.U && rim ? 0.4 : -0.4,
            "handoff" => !shot ? 0 : set ? h == c.B && t == c.X ? 1.2 : h == c.X ? 0.2 : -0.4 : t == c.X && !corner ? 0.4 : -0.5,
            "iso-wing" or "iso-top" or "iso-elbow" => !shot ? t == c.U ? 0.3 : -0.2 : t == c.U ? corner ? -0.5 : 1.0 : h == c.U ? 0 : -0.7,
            _ => !shot ? 0.1 : set ? Big(h) ? -0.5 : 0.5 : bigT ? -0.4 : 0.1,   // the drive and kick
        };
        // The matchup: the man it is for against the man on him.
        int main = action is "handoff" ? c.X : c.U;
        return v + (action.StartsWith("post", StringComparison.Ordinal) || action == "high-low" ? Post(main) : 0.5 * Attack(main));
    }

    private double Post(int m) => Of(_a.Men[m], Attr.PostMoves, Attr.Strength, Attr.CloseShot) - 0.5 * Of(_a.Guards[m], Attr.InteriorDefense, Attr.Strength) - (Big(m) ? 0 : 0.6);
    private double Handles(int m) => Of(_a.Men[m], Attr.BallHandling, Attr.PickAndRollHandler, Attr.CourtVision) - (Big(m) ? 0.8 : 0) + (m == _a.From ? 0.25 : 0);
    private double Feeds(int m) => Of(_a.Men[m], Attr.Passing, Attr.CourtVision) - (Big(m) ? 0.6 : 0) + (m == _a.From ? 0.6 : 0);
    private double Screens(int m) => Of(_a.Men[m], Attr.Strength, Attr.WorkRate, Attr.Discipline) + (Big(m) ? 0.7 : 0) + 0.25 * (int)_a.Men[m].PrimaryPosition;
    private double Shoots(int m) => Of(_a.Men[m], Attr.ThreePoint, Attr.CatchAndShoot, Attr.OffBallMovement) - (Big(m) ? 0.8 : 0);

    /// <summary>Who does what, from the engine's play first (the assister starts it, the shooter finishes it) and the men's abilities after that.</summary>
    private Players? Cast(string action, int man)
    {
        var e = _a.Event; int t = _a.Target, h = _a.Assister >= 0 && _a.Assister != _a.Target ? _a.Assister : -1;
        bool rim = e.Zone == ShotZone.Rim && e.Kind == PlayKind.Shot;
        int Rest(Func<int, double> score, params int[] not) => Best(m => !not.Contains(m), score);
        int u, b, c, x;
        switch (action)
        {
            case "drive-kick" when !_drag: return new(h >= 0 ? h : t, -1, -1, -1);
            case "drive-kick" or "pnr-high" or "pnr-side" or "pnr-horns":
                u = man >= 0 ? man : h >= 0 && !Big(h) ? h : !Big(t) ? t : Rest(Handles, t);
                // The shooter screens and rolls (or pops) if he is a big; so does a big who makes the last pass.
                b = t != u && _a.Men[t].PrimaryPosition >= Position.PF && e.Zone != ShotZone.CornerThree ? t
                    : h >= 0 && h != u && _a.Men[h].PrimaryPosition >= Position.PF ? h : Rest(m => Screens(m) - (m == t ? 1 : 0), u);
                break;
            case "down-screen" or "back-cut" or "ucla-cut":
            {
                bool cut = rim && !Big(t);   // he finishes at the rim: he is the cutter
                // Who curls (or fades), and who cuts. In a UCLA cut the cutter is the one the big screens for first.
                int first = man >= 0 ? man : -1, second = -1;
                if (first < 0 && !Big(t)) { if ((action == "ucla-cut") == cut) first = t; else second = t; }
                u = Rest(m => Feeds(m) + (m == h ? 5 : 0), t, man);
                b = Rest(m => Screens(m) - (m == t ? 0.5 : 0), u, first, second);
                if (first < 0) first = Rest(m => Shoots(m) + (m == t ? 1 : 0), u, b, second);
                if (second < 0) second = Rest(Work, u, b, first);
                (c, x) = (first, second);
                return new(u, b, c, x);
            }
            case "post-entry" or "high-low" or "post-split":
                u = man >= 0 ? man : (Big(t) || Hub(t)) && h < 0 && !(e.Kind == PlayKind.Shot && e.Zone.IsThree()) ? t : h >= 0 && (Big(h) || Hub(h)) ? h : Best(m => m != _a.From || Big(m), m => Post(m) + (_a.Roles[m] == Role.PostScorer || Hub(m) ? 1 : 0) + 0.3 * (int)_a.Men[m].PrimaryPosition);
                b = Rest(m => Feeds(m), u);   // he throws it in
                c = Rest(m => Screens(m) + (m == h ? 1 : 0), u, b);
                break;
            case "hammer":
                u = h >= 0 && !Big(h) ? h : !Big(t) ? t : Rest(m => Attack(m) + 0.3 * Handles(m), t);
                c = t != u && !Big(t) ? t : Rest(Shoots, u);
                b = Rest(Screens, u, c);
                return new(u, b, c, Rest(Work, u, b, c));
            case "handoff":
                b = h >= 0 && (Big(h) || Hub(h)) ? h : Rest(m => Screens(m) - (m == t && !Big(t) ? 2 : 0), !Big(t) ? t : -1);
                x = h >= 0 && h != b && !Big(h) ? h : !Big(t) ? t : Rest(Attack, b);
                u = Rest(Feeds, b, x);
                return new(u, b, Rest(Shoots, u, b, x), x);
            default:
                u = man >= 0 ? man : !Big(t) && h < 0 ? t : h >= 0 && !Big(h) ? h : Best(m => !Big(m) || m == t, m => Attack(m) + 0.5 * Of(_a.Men[m], Attr.ShotCreation));
                b = u == _a.From ? -1 : _a.From;
                return new(u, b, -1, -1);
        }
        c = Rest(Shoots, u, b);
        return new(u, b, c, Rest(Work, u, b, c));
    }

    // ---- The plan ---------------------------------------------------------------------------------------------------

    private int Build(double pre, int swings = -1)
    {
        User = _cast.U;
        var (u, b, c, x) = (_cast.U, _cast.B, _cast.C, _cast.X);
        DriveAt = -1;
        int starts = Action switch { null => _a.From, "post-entry" or "high-low" or "post-split" => b, "iso-wing" or "iso-top" or "iso-elbow" => b < 0 ? u : b, _ => u };
        int target = _a.Target;
        // Who must be where the action needs him when it starts.
        if (Action == "pnr-horns" && _a.Men[b].PrimaryPosition >= Position.PF) foreach (int m in Enumerable.Range(0, 5)) if (_a.At[m].X is > 12 and < 21 && Math.Abs(_a.At[m].Y - 25) < 9) _stay.Add(m);
        bool post = Action is "post-entry" or "high-low" or "post-split";
        if (post && u != _a.From) _stay.Add(u);
        if (swings < 0) swings = Swings(pre, starts, post);
        // (Nobody whips it round faster than a man can catch it, look and throw.)
        while (swings > (_a.From == starts ? 0 : 1) && pre / (swings + 1) < 1.1) swings--;
        if (starts != target && target != u) Side = _at[target].Y > 25 ? 1 : -1;
        Driver = starts;
        bool onTheRun = Action == null && _a.Break;   // run 557: nobody stops to work it round at the end of a break
        if (onTheRun) swings = 0; else BuildUp(Route(_a.From, starts, swings, target), pre, _a.Start + pre, null);
        _has = starts; _now = onTheRun ? _a.Start : _a.Start + pre;
        _stay.Clear();
        double from = _now;
        switch (Action)
        {
            case null: break;
            case "pnr-high" or "pnr-side" or "pnr-horns": PickAndRoll(Action); break;
            case "drive-kick": PickAndRoll("drag"); break;
            case "down-screen": DownScreen(); break;
            case "back-cut": BackCut(); break;
            case "ucla-cut": Ucla(); break;
            case "hammer": Hammer(); break;
            case "handoff": Handoff(); break;
            case "iso-wing" or "iso-top" or "iso-elbow": Isolation(); break;
            default: PostUp(); break;
        }
        Others(from, _now, false, 0);
        PlayOut();
        // Review (run 555): what the play didn't get to isn't marked or said (the far-side screen of a drive that ended in the driver's own shot).
        Marks.RemoveAll(m => m.T > PlayAt - TooLate); Says.RemoveAll(l => l.T > PlayAt - TooLate);
        return swings;
    }

    /// <summary>How long before the engine's play something must happen to be marked or said (s).</summary>
    public const double TooLate = 0.3;

    /// <summary>How many passes swing it before the action, by the time there is and how much the side moves the ball. (A post trip has none: the
    /// first pass is the one to the block.)</summary>
    private int Swings(double pre, int starts, bool post)
    {
        if (post) return _a.From == starts ? 0 : 1;
        int n = pre >= 8.5 ? 3 : _a.From == starts ? pre < 3.4 ? 0 : 2 : pre >= 4.4 ? 2 : 1;
        return _a.Swings > 0 && pre >= 2.6 ? Math.Max(n, pre >= 5 ? 3 : 2) : n;
    }

    /// <summary>What a man needs to pull up and stand on a spot, over a run through it (s): a screener has to be set.</summary>
    private const double Set = 0.65;

    /// <summary>Run 559: he gets to where he screens a moment early and stands, feet set, before it is used; it says when that is.</summary>
    private double Plant(int m, double t0, Spot to, double pace)
    {
        double there = Run(m, t0, to, pace, burst: true, stops: Set - 0.3);
        Add(m, there, there + 0.35, to, pace);
        return _free[m];
    }

    /// <summary>He runs to a spot in the time his legs need, and it says when he is there.</summary>
    private double Run(int m, double t0, Spot to, double pace, bool hard = false, bool burst = false, double stops = 0.38)
    {
        t0 = Math.Max(t0, _free[m]);
        double t1 = t0 + _at[m].DistanceTo(to) / (0.76 * pace) + stops;
        Add(m, t0, t1, to, pace, hard, burst);
        return _free[m];
    }

    /// <summary>Everyone with nothing to do keeps moving over [a, b]: to a better place, or a jab and back.</summary>
    private void Others(double a, double b, bool driven, int phase)
    {
        if (b - a < 0.5) return;
        int parts = Math.Max(1, (int)Math.Round((b - a) / 1.7));
        for (int q = 0; q < parts; q++)
        {
            double p0 = a + (b - a) * q / parts, p1 = a + (b - a) * (q + 1) / parts;
            var placed = new List<int> { _has };
            if (_spotted) placed.Add(_a.Target);
            foreach (int m in Enumerable.Range(0, 5).Where(m => m != _has && !(_spotted && m == _a.Target)).OrderBy(m => _free[m] <= p0 ? 1 : 0).ThenByDescending(Work).ThenBy(m => m))
            {
                Relocate(m, p0, p1, _at[_has], placed, false, driven, phase);
                placed.Add(m);
            }
        }
    }

    /// <summary>The ball goes to a man at <paramref name="at"/>; he steps to meet it.</summary>
    private void Give(int to, double at, double fly = PossessionChoreographer.PassTime, bool meets = true)
    {
        at = Math.Max(at, _now);
        if (at - _now > 0.5 && _free[_has] < at - 0.5) Probe(_has, Math.Max(_now, _free[_has]), at, to);
        Passes.Add(new Pass(at, fly, _has, to));
        if (meets) Add(to, at - 0.1, at + fly, Toward(_at[to], _at[_has], 2), Pace(_a.Men[to]));
        _has = to; _now = at + fly;
    }

    /// <summary>The shortest drive the help can get to (s).</summary>
    public const double HelpTime = 1;

    private static double Low(Spot p) => p.Y < 25 ? 1 : -1;   // +1 when he is on the low side of the floor, so towards the middle is up

    /// <summary>How long the screen holds the man guarding <paramref name="m"/> up.</summary>
    private void Hold(int m, int screener, double t, double least = 0.1)
    {
        double by = Math.Clamp(least + 0.09 + 0.15 * Of(_a.Men[screener], Attr.Strength) - 0.13 * Of(_a.Guards[m], Attr.Agility, Attr.PerimeterDefense, Attr.BasketballIQ), 0, 0.4);
        Held.Add(new(m, t, t + 1.5, by));
        Picks.Add(new(t, screener, m, 0.15 + by));
        // Run 559: he stands there until the man has gone by (he was on his way again as it was set).
        Add(screener, t, t + Stands, _at[screener], Pace(_a.Men[screener]));
    }
    /// <summary>How long a screener stands still after the man he frees comes off him (s).</summary>
    public const double Stands = 0.35;

    private void PickAndRoll(string kind)
    {
        int u = _cast.U, b = _cast.B, t = _a.Target;
        double a = _now;
        if (kind == "pnr-side" && Math.Abs(_at[u].Y - 25) < 8)
        {
            // He takes it to the emptier wing and the big comes out to him there.
            double Room(double y) => Enumerable.Range(0, 5).Where(m => m != u && m != b).Min(m => _at[m].DistanceTo(new Spot(22, y))) - 0.4 * Math.Abs(_at[b].Y - y);
            Run(u, a, new Spot(24, Room(14.5) >= Room(35.5) ? 14.5 : 35.5), Pace(_a.Men[u]));
        }
        // A man who got it inside steps out to where a ball screen is set.
        else if (_at[u].DistanceTo(Rim) < 19) Run(u, a, new Spot(23.5, Math.Clamp(_at[u].Y, 13, 37)), Pace(_a.Men[u]));
        var h = _at[u];
        // Off the screen towards the middle; from the top, away from the side the shooter is on (or to the screener's far side).
        double side = Math.Abs(h.Y - 25) > 4 ? Low(h) : t != u && t != b ? (_at[t].Y > 25 ? -1 : 1) : _at[b].Y > h.Y ? 1 : -1;
        Side = side > 0 ? 1 : -1;
        var set = new Spot(h.X - 2.8, h.Y + side * 2.5);   // run 559: at his defender's side (it was in front of him, and nobody ran into it)
        double tb = Plant(b, a, set, Pace(_a.Men[b]) + 2.5);
        double at = Math.Max(tb, _free[u] + 0.1);
        // Meanwhile he walks his man away from it, and comes back as it is set.
        double wait = at - _free[u];
        if (wait > 1.3)
        {
            Add(u, _free[u], at - Math.Min(1, wait * 0.55), new Spot(h.X + 0.4, Math.Clamp(h.Y - side * 2.6, Math.Min(5, h.Y), Math.Max(45, h.Y))), Pace(_a.Men[u]));
            Add(u, _free[u], at - 0.1, h, Pace(_a.Men[u]));
        }
        Marks.Add(new(at, kind == "drag" ? "drag" : "screen", b));
        Says.Add(new(kind == "pnr-horns" ? Math.Min(at - 0.3, a + 0.6) : a + 0.1, kind == "drag" ? "drag" : kind == "pnr-side" ? "side" : "ball", b, u));
        Hold(u, b, at);
        double run = Burst(_a.Men[u]);
        var round = new Spot(h.X + 0.8, h.Y + side * 6);
        Add(u, at, at + 0.7, round, run, true, true);
        double off = _free[u];
        Screen = new(at, u, b, set, round);
        DriveAt = at; Drove = true;
        Beat = Math.Clamp(Of(_a.Men[u], Attr.PickAndRollHandler, Attr.BallHandling, Attr.Acceleration) - Of(_a.Guards[u], Attr.PerimeterDefense, Attr.Agility), -1, 1);

        // The screener: to the rim, or out to the arc if that is his game (or his shot).
        bool gets = t == b && (_a.Assister == u || _a.Assister < 0 && !_a.Event.Made) && _a.Event.Kind == PlayKind.Shot;
        bool pop = kind != "drag" && (gets ? _a.Event.Zone is ShotZone.AboveBreakThree or ShotZone.LongMid : _a.Roles[b] == Role.StretchBig || _a.Men[b].Attributes[Attr.ThreePoint] >= 13);
        var to = pop ? new Spot(24, Math.Clamp(h.Y - side * 9, 8, 42)) : new Spot(4.5, 25 - side * 2.5);
        if (gets) { Shot = to = OpenSpot(_a.Event.Zone, pop ? to : new Spot(5, 25 - side), 0); _spotted = true; }
        double there = Run(b, at + 0.45, to, Burst(_a.Men[b]), gets, true);
        Marks.Add(new(at + 0.45, pop ? "pop" : "roll", b)); Says.Add(new(at + 0.6, pop ? "pop" : "roll", b, u));
        _has = u; _now = off;
        if (gets)
        {
            // He turns the corner and draws the big's man before he gives it up.
            Add(u, off, Math.Max(off + 0.45, there - 0.5), new Spot(h.X - 5, h.Y + side * 9), run, burst: true);
            _now = _free[u];
        }
        else if (t != u) AttackPaint(u, side);
    }

    /// <summary>The man with the ball goes at the paint until the help has to come: as deep as he is good against his man.</summary>
    private void AttackPaint(int m, double side)
    {
        if (DriveAt < 0) DriveAt = _now;
        Drove = true;
        var to = Polar(10.5 - 4 * Beat, side * 0.45);
        double pace = Burst(_a.Men[m]), t0 = Math.Max(_now, _free[m]);
        Add(m, t0, t0 + _at[m].DistanceTo(to) / (0.88 * pace) + 0.25, to, pace, true, true);
        _now = _free[m];
    }

    /// <summary>True when the ball goes to him for the engine's shot straight from the action.</summary>
    private bool ForShot(int m) => m == _a.Target && _a.Event.Kind == PlayKind.Shot && (_a.Assister == _has || _a.Assister < 0 && !_a.Event.Made);

    /// <summary>Who runs into the action's own shot, where from; else <paramref name="usual"/> is where he goes.</summary>
    private Spot ShotOr(int m, Spot usual)
    {
        if (!ForShot(m)) return usual;
        _spotted = true;
        return Shot = OpenSpot(_a.Event.Zone, usual, 0);
    }

    private void DownScreen()
    {
        int u = _cast.U, b = _cast.B, c = _cast.C, x = _cast.X;
        double a = _now;
        var c0 = _at[c]; double low = Low(c0);
        // He dips towards the baseline to pin his man on the screen, then curls up off it.
        var dip = new Spot(Math.Max(5, c0.X - 5), Math.Clamp(c0.Y, 5, 45));
        double tb = Plant(b, a, new Spot(dip.X + 2, dip.Y + low * 2.6), Pace(_a.Men[b]) + 2);
        double at = Math.Max(tb, _free[c] + 0.9);
        Add(c, Math.Max(_free[c], at - 1), at - 0.05, dip, Pace(_a.Men[c]));
        Marks.Add(new(at, "screen", b)); Says.Add(new(Math.Max(a + 0.1, at - 0.4), "down", c, b));
        Hold(c, b, at);
        // The other man clears the lane first: a cut through it and out to the far side.
        Through(x, a + 0.25, low);
        var curl = ShotOr(c, new Spot(20.5, 25 - low * 8));
        double tc = Run(c, at + 0.05, curl, Burst(_a.Men[c]), _spotted, true);
        After(u, c, tc);
    }

    /// <summary>The curl (or the fade, or the pin-down) is there: the ball goes to him, or is kept for the man it is for.</summary>
    private void After(int u, int c, double there)
    {
        _has = u;
        if (_spotted) { _now = Math.Max(_now, Math.Max(_free[u], there - PossessionChoreographer.PassTime - 0.35)); if (_now - _free[u] > 0.5) Probe(u, _free[u], _now, c); return; }
        if (u == _a.Target && _a.Assister < 0) { Probe(u, _free[u], Math.Max(_free[u] + 0.5, there - 0.4), -1); _now = _free[u]; return; }
        Give(c, Math.Max(_now + 0.2, there - PossessionChoreographer.PassTime));
    }

    /// <summary>A cut through the lane and out to the far side (or, if the ball is for him there, to the finish).</summary>
    private void Through(int m, double t0, double from)
    {
        double y = Low(_at[m]), far = 25 + from * 19;
        Marks.Add(new(Math.Max(t0, _free[m]), "cut", m)); Says.Add(new(Math.Max(t0, _free[m]) + 0.1, "through", m, -1));
        Run(m, t0, new Spot(5, 25 - y * 1.5), Burst(_a.Men[m]), burst: true, stops: 0.6);   // (run 559: with the time to turn into it from whatever he was doing)
        Run(m, _free[m], new Spot(18, far), Pace(_a.Men[m]) + 1);
    }

    private void BackCut()
    {
        int u = _cast.U, b = _cast.B, c = _cast.C, x = _cast.X;
        double a = _now, y = Low(_at[x]);
        // His man is overplaying him: he steps up for the ball, then goes behind him to the rim.
        double up = Run(x, a, new Spot(23.5, 25 - y * 17), Pace(_a.Men[x]) + 1);
        Marks.Add(new(up, "cut", x)); Says.Add(new(up + 0.05, "backdoor", x, -1));
        Held.Add(new(x, up, up + 1.4, Math.Clamp(0.2 + 0.2 * Of(_a.Men[x], Attr.OffBallMovement, Attr.Acceleration) - 0.2 * Of(_a.Guards[x], Attr.BasketballIQ, Attr.PerimeterDefense), 0, 0.45)));
        bool his = ForShot(x);
        var rim = ShotOr(x, new Spot(4.2, 25 - y * 3));
        double tx = Run(x, up, rim, Burst(_a.Men[x]), his, true);
        // The other shooter fades off a flare screen.
        var c0 = _at[c]; double low = Low(c0);
        double tb = Plant(b, a, new Spot(Math.Max(8, c0.X - 1.5), c0.Y + low * 3), Pace(_a.Men[b]) + 2);
        double at = Math.Max(tb, _free[c] + 0.3);
        Marks.Add(new(at, "screen", b)); Says.Add(new(Math.Max(at - 0.2, up + 1.2), "flare", b, c));
        if (his) { After(u, x, tx); return; }
        Run(x, tx, new Spot(3, 25 + y * 22), Pace(_a.Men[x]) + 1);
        Hold(c, b, at);
        var fade = ShotOr(c, new Spot(24, c0.Y < 25 ? 8 : 42));
        double tc = Run(c, at, fade, Burst(_a.Men[c]), _spotted, true);
        After(u, c, tc);
    }

    private void Ucla()
    {
        int u = _cast.U, b = _cast.B, c = _cast.C, x = _cast.X;
        double a = _now, low = Low(_at[c]);
        double at = Plant(b, a, new Spot(17, 25 - low * 4), Pace(_a.Men[b]) + 2);
        // He walks his man up into the screen, then cuts off it to the rim.
        Run(c, a, new Spot(23, 25 - low * 9), Pace(_a.Men[c]));
        at = Math.Max(at, _free[c]);
        Marks.Add(new(at, "screen", b)); Marks.Add(new(at, "cut", c)); Says.Add(new(at + 0.05, "ucla", c, b));
        Hold(c, b, at);
        bool his = ForShot(c);
        var rim = ShotOr(c, new Spot(4.5, 25 - low * 3));
        double tc = Run(c, at, rim, Burst(_a.Men[c]), his, true);
        if (his) { After(u, c, tc); return; }
        Run(c, tc, new Spot(3, 25 - low * 22), Pace(_a.Men[c]) + 1);
        // Then the big pins down for the shooter on the far side.
        var x0 = _at[x]; double y = Low(x0);
        double pin = Plant(b, at + 0.7, new Spot(Math.Max(7, x0.X - 2), x0.Y + y * 3), Pace(_a.Men[b]) + 2);
        Hold(x, b, pin);
        var spot = ShotOr(x, new Spot(22, 25 - y * 11));
        double tx = Run(x, Math.Max(pin - 0.1, _free[x]), spot, Burst(_a.Men[x]), _spotted, true);
        After(u, x, tx);
    }

    private void Hammer()
    {
        int u = _cast.U, b = _cast.B, c = _cast.C;
        double a = _now;
        var h = _at[u];
        // He attacks the baseline on the side away from the shooter.
        double s = Math.Abs(h.Y - 25) > 11 ? -Low(h) : _at[c].Y > 25 ? -1 : 1;
        Side = s > 0 ? 1 : -1;
        if (Math.Abs(h.Y - 25) < 11) Run(u, a, new Spot(22.5, 25 + s * 14), Pace(_a.Men[u]) + 1);
        double go = _free[u];
        Beat = Math.Clamp(Of(_a.Men[u], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration) - Of(_a.Guards[u], Attr.PerimeterDefense, Attr.Agility), -1, 1);
        DriveAt = go; Drove = true;
        Held.Add(new(u, go, go + 1.6, 0.12 + 0.3 * Math.Max(0, Beat)));
        Marks.Add(new(go, "drive", u)); Says.Add(new(go, "baseline", u, -1));
        double run = Burst(_a.Men[u]);
        Run(u, go, new Spot(12, 25 + s * 17), run, burst: true);
        // The far side: a big screens in, and the shooter slides behind him to the corner.
        double at = Plant(b, a, new Spot(8.5, 25 - s * 15), Pace(_a.Men[b]) + 2);
        // (Run 559: a shooter on the ball's side of the floor, or already in the corner, comes to where the screen is first: it was set for a man 30 ft away.)
        var wait = new Spot(16, 25 - s * 19);
        if ((_at[c].Y - 25) * -s < 8 || _at[c].DistanceTo(new Spot(1.5, 25 - s * 22.5)) < 6 || _at[c].DistanceTo(wait) > 14) Run(c, a, wait, Pace(_a.Men[c]) + 1.5);
        at = Math.Max(Math.Max(at, go + 0.35), _free[c] - 0.2);
        Marks.Add(new(at, "screen", b)); Says.Add(new(at + 0.05, "hammer", b, c));
        var corner = new Spot(1.5, 25 - s * 22.5);
        _has = u;
        var to = ShotOr(c, corner);
        Hold(c, b, at);
        double there = Run(c, at - 0.1, to, Burst(_a.Men[c]), _spotted, true);
        if (_a.Target == u && _a.Assister < 0) { _now = _free[u]; return; }
        _now = Run(u, _free[u], new Spot(5.5 - Beat, 25 + s * (11 - 2 * Beat)), run, burst: true);
        _now = Math.Max(_now, there - PossessionChoreographer.PassTime - 0.25);
    }

    private void Handoff()
    {
        int u = _cast.U, b = _cast.B, w = _cast.X;
        double a = _now, s = _at[w].Y > 25 ? 1 : -1;
        // The big comes out to the wing's side and gets the ball; the wing runs off him and takes it.
        var spot = new Spot(20.5, 25 + s * 9);
        double tb = Plant(b, a, spot, Pace(_a.Men[b]) + 2.5);
        if (_at[w].DistanceTo(spot) < 9) Run(w, a, new Spot(12, 25 + s * 20), Pace(_a.Men[w]));
        // He runs past him the way he was going: into the middle from outside, or on to the outside from the top.
        double way = _at[w].Y > spot.Y ? -1 : 1;
        Side = way > 0 ? 1 : -1;
        Give(b, tb - 0.35, meets: false);
        double run = Burst(_a.Men[w]);
        var take = new Spot(spot.X + 1.6, spot.Y - way * 2.8);
        double ready = Math.Max(_now + 0.2, _free[w]);
        double tw = Run(w, ready, take, run, burst: true) - 0.15;
        Marks.Add(new(tw, "screen", b)); Says.Add(new(tw - 0.4, way == -s ? "handoff" : "handoff-on", b, w));
        Hold(w, b, tw);
        Passes.Add(new Pass(Math.Max(tw - 0.1, _now), 0.2, b, w)); _has = w; _now = Math.Max(tw - 0.1, _now) + 0.2;
        Beat = Math.Clamp(Of(_a.Men[w], Attr.PickAndRollHandler, Attr.BallHandling, Attr.Acceleration) - Of(_a.Guards[w], Attr.PerimeterDefense, Attr.Agility), -1, 1);
        Add(w, _free[w], _free[w] + 0.6, new Spot(spot.X + 1.5, spot.Y + way * 5), run, burst: true);
        _now = _free[w]; DriveAt = tw; Drove = true;
        bool gets = b == _a.Target && ForShot(b);
        var roll = gets ? ShotOr(b, new Spot(5, 25 + s * 2)) : new Spot(4.5, 25 + s * 3);
        Run(b, tw + 0.35, roll, Burst(_a.Men[b]), gets, true);
        Marks.Add(new(tw + 0.35, "roll", b));
        if (gets) { Run(w, _now, new Spot(16, spot.Y + way * 9), run, burst: true); _now = _free[w]; }
        else if (_a.Target != w) AttackPaint(w, way);
    }

    private void Isolation()
    {
        int i = _cast.U, from = _cast.B;
        double a = _now, weak = Low(_at[i]);
        var spot = Action == "iso-top" ? new Spot(24, 25 - 2 * weak) : Action == "iso-elbow" ? new Spot(17, 25 - 7 * weak) : new Spot(22, 25 - 11 * weak);
        double ti = _at[i].DistanceTo(spot) > 3 ? Run(i, a, spot, Pace(_a.Men[i]) + 1) : a;
        // The others clear out: to the weak side, or for the top one to both corners and wings.
        var to = Action == "iso-top" ? new List<Spot> { new(3, 2.9), new(3, 47.1), new(18, 6), new(18, 44) }
            : new List<Spot> { new(3, 25 + weak * 22), new(18, 25 + weak * 18), new(7, 25 + weak * 12), new(25, 25 + weak * 8) };
        Marks.Add(new(a + 0.2, "clear-out", i)); Says.Add(new(a + 0.3, "clear", i, -1));
        double cleared = a;
        foreach (int m in Enumerable.Range(0, 5).Where(m => m != i && m != from).OrderByDescending(m => Big(m)).ThenBy(m => m))
        {
            int at = Enumerable.Range(0, to.Count).OrderBy(q => to[q].DistanceTo(_at[m]) + (to[q].X < 9 && Math.Abs(to[q].Y - 25) < 15 && !Big(m) ? 12 : 0)).ThenBy(q => q).First();
            var s = _a.Threes <= 30 && to[at].DistanceTo(Rim) > 17 ? Toward(Rim, to[at], 16.5) : to[at];
            to.RemoveAt(at);
            cleared = Math.Max(cleared, Run(m, a + React(m), s, Pace(_a.Men[m]) + 1));
        }
        Side = weak > 0 ? 1 : -1;
        if (from >= 0) { Give(i, Math.Max(a + 0.2, ti - 0.4)); Run(from, _now + 0.1, new Spot(20, 25 + weak * 15), Pace(_a.Men[from])); }
        // He sizes his man up: longer the more moves he has.
        // (With little time left he goes as soon as he has it, before everybody is out of the way.)
        bool quick = _a.End - _a.Start < 7;
        double size = (1.5 + 0.6 * Of(_a.Men[i], Attr.ShotCreation, Attr.BallHandling)) * (quick ? 0.5 : 1), go = Math.Max(_now + size, Math.Max(ti, quick ? 0 : cleared - 0.4) + 0.5);
        Probe(i, Math.Max(_now, _free[i]), go, -1);
        _has = i; _now = go;
        ChooseSide(_a.Target != i ? _a.Target : -1);
        Beat = Math.Clamp(Of(_a.Men[i], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration) - Of(_a.Guards[i], Attr.PerimeterDefense, Attr.Agility), -1, 1);
        if (_a.Target != i) { Held.Add(new(i, _now, _now + 1.6, 0.12 + 0.3 * Math.Max(0, Beat))); AttackPaint(i, Side); }
    }

    private void PostUp()
    {
        int p = _cast.U, u = _cast.B;
        double a = _now, s = _at[p].Y < 25 ? -1 : 1;
        var block = new Spot(5, 25 + s * 5.9);
        double tp = Run(p, a, block, Pace(_a.Men[p]) + 2, burst: true);
        // He is fed from the wing, not from the top: the angle.
        double tu = Run(u, a, new Spot(21, 25 + s * 13.5), Pace(_a.Men[u]));
        Marks.Add(new(tp + 0.1, "post-up", p)); Says.Add(new(a + 0.1, "post", p, -1));
        double at = Math.Max(tp, tu) + 0.15;
        if (Action == "high-low")
        {
            int hi = _cast.C;
            Run(hi, a + 0.3, new Spot(16.5, 25 - s * 4), Pace(_a.Men[hi]) + 2);
            Marks.Add(new(a + 0.3, "high-low", hi)); Says.Add(new(a + 0.9, "high", hi, p));
            _stay.Add(hi);
        }
        Probe(u, _free[u], at, p);
        Give(p, at, meets: false);
        if (Action == "post-split")
        {
            // The man who threw it in screens for the next one, and they cut off each other.
            int o = Best(m => m != p && m != u && !Big(m), m => -_at[m].DistanceTo(new Spot(21, 25)));
            if (o >= 0)
            {
                Run(o, a + 0.3, new Spot(23.5, 25 - s * 2), Pace(_a.Men[o]));   // run 559: he is there for it (he came to it from wherever he stood)
                Plant(u, _now - 0.3, new Spot(18.5, 25 + s * 5), Pace(_a.Men[u]) + 1);
                Marks.Add(new(_free[u], "split", u)); Says.Add(new(_free[u], "split", u, o));
                Hold(o, u, _free[u]);
                bool his = o == _a.Target && ForShot(o);
                double to = Run(o, Math.Max(_free[o], _free[u] - 0.4), ShotOr(o, new Spot(20, 25 + s * 13)), Burst(_a.Men[o]), his, true);
                if (!_spotted) Run(u, _free[u] + 0.3, new Spot(22, 25 - s * 6), Pace(_a.Men[u]));
                else _now = Math.Max(_now, to - PossessionChoreographer.PassTime - 0.3);
            }
        }
        // He backs his man down: further the stronger he is.
        double wins = Math.Clamp(Post(p), -0.5, 1);
        double work = 1.1 + 0.4 * Of(_a.Men[p], Attr.PostMoves);
        Add(p, _now, _now + work * 0.5, new Spot(5.4, 25 + s * (5.6 - wins)), 8);
        Add(p, _free[p], _now + work, new Spot(4.8, 25 + s * (4.6 - 1.6 * wins)), 8);
        _now = _free[p]; _posting = true;
        _stay.Add(p);
    }

    // ---- The end ----------------------------------------------------------------------------------------------------

    /// <summary>From where the action left the ball to the engine's play: to its passer, then to its shooter; or his own shot; or the loss.</summary>
    private void PlayOut()
    {
        var e = _a.Event; int t = _a.Target, h = _a.Assister != t ? _a.Assister : -1;
        if (e.Kind == PlayKind.Shot)
        {
            bool close = e.Zone == ShotZone.Rim, three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
            bool given = h >= 0 && _has == t && Passes.Count > 0 && Passes[^1].From == h;   // the handoff was the assist
            if (h >= 0 && !given)
            {
                if (_has != h) Link(h);
                GiveShot();
                return;
            }
            // Nobody assisted a miss: a man who lives off the catch still gets it that way.
            if (_has != t && !e.Made && (_spotted || (close ? Big(t) : Of(_a.Men[t], Attr.CatchAndShoot) + (three ? 0.25 : 0) > Of(_a.Men[t], Attr.ShotCreation, Attr.BallHandling)))) { GiveShot(); return; }
            if (_has != t) Link(t);
            Own();
            return;
        }
        if (_has != t) Link(t);
        Driver = t; if (DriveAt < 0) DriveAt = _now;
        Deep = _at[t]; DriveEnd = _now;
        if (e.Kind == PlayKind.Steal)
        {
            // He looks for the man whose defender jumps the lane.
            int to = Best(m => m != t, m => -0.1 * Math.Abs(_at[m].DistanceTo(_at[t]) - 16) + 0.5 * Of(_a.Men[m], Attr.ThreePoint) + (_a.Guards[m] == e.Actor ? 2 : 0));
            double at = _now + 0.35;
            Probe(t, _now, at, to);
            End = Finish.PickedOff;
            Passes.Add(new Pass(at, PossessionChoreographer.PassTime, t, to));
            DriveEnd = at; Deep = _at[t];
            PlayAt = at + PossessionChoreographer.PassTime * 0.55;
        }
        else
        {
            End = e.Kind == PlayKind.Foul ? Finish.Whistle : Finish.Lost;
            // He makes his move, and it goes wrong.
            double at = _now + 0.7;
            if (!_posting) { ChooseSide(-1); Add(t, _now, at, Toward(_at[t], Polar(8, Side * 0.5), Math.Min(6, _at[t].DistanceTo(Rim) * 0.4)), Burst(_a.Men[t]), burst: true); }
            PlayAt = at;
        }
        Others(_now, PlayAt, true, 1);
    }

    /// <summary>Run 557: how far from the rim a man is safely over half court (ft; the line is 41.75 out).</summary>
    private const double OverHalf = 39;

    /// <summary>One more pass, to the man who has to have it next.</summary>
    private void Link(int to)
    {
        if (_a.Break && _at[to].X > OverHalf) Run(to, _now, new Spot(OverHalf - 3, _at[to].Y), Burst(_a.Men[to]), burst: true);
        double at = Math.Max(_now + (Drove && _now - DriveAt < 3 || Action == null && _a.Break ? 0.1 : 0.4), _free[to] - PossessionChoreographer.PassTime);
        int was = _has; double from = _now;
        Give(to, at);
        Others(from, _now + 0.3, false, 1);
        // The man who gave it up gets out of the way.
        if (_at[was].DistanceTo(Rim) < 17 && !_posting) Relocate(was, at, at + 1.8, _at[to], new List<int> { to }, false, false, 2);
        _posting = false;
        if (Drove) { Drove = false; DriveAt = -1; }
    }

    /// <summary>The last pass and the shot off it: thrown so the shooter and the ball get there together.</summary>
    private void GiveShot()
    {
        var e = _a.Event; int g = _has, t = _a.Target;
        bool close = e.Zone == ShotZone.Rim;
        double fly = close ? 0.4 : PossessionChoreographer.PassTime;
        Driver = g; Deep = _at[g];
        double over = 0;
        if (!_spotted)
        {
            var from = _at[t]; double leaves = Math.Max(_free[t], _now - 0.5);
            Shot = close ? OpenSpot(e.Zone, Big(t) ? new Spot(4, 25 + (_at[t].Y < 25 ? -6 : 6)) : _at[t], 0) : OpenSpot(e.Zone, _at[t], Action == null && _a.Break ? 0 : 5);
            // (He leaves as the passer turns to look for him, not only when the ball does.)
            Run(t, leaves, Shot, Burst(_a.Men[t]), true, true);
            // (On a break he may still be in his own half: the ball doesn't go back there.)
            if (_a.Break && from.X > OverHalf) over = leaves + 0.6 + (_free[t] - leaves) * (from.X - OverHalf) / Math.Max(1, from.X - Shot.X);
        }
        double at = Math.Max(Math.Max(_now + 0.12, over - fly), _free[t] - fly - 0.05);
        if (at - Math.Max(_now, _free[g]) > 0.5 && !_posting) Probe(g, Math.Max(_now, _free[g]), at, t);
        Passes.Add(new Pass(at, fly, g, t));
        DriveEnd = at;
        End = close ? Big(t) ? Finish.Dump : Finish.Cut : Drove ? Finish.Kick : Finish.Catch;
        PlayAt = at + fly + (close ? 0.35 : 0.75 - 0.15 * Of(_a.Men[t], Attr.CatchAndShoot));
        _spotted = true; _has = g;
        Others(_now, at, Drove, 1);
        _has = t;
        Others(at, PlayAt + 0.3, false, 1);
    }

    /// <summary>His own shot: he goes on with the drive he is in, or makes his man lean and goes; from the block he turns and shoots.</summary>
    private void Own()
    {
        var e = _a.Event; int t = _a.Target;
        bool close = e.Zone == ShotZone.Rim, three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
        double run = Burst(_a.Men[t]), from = _now;
        Driver = t; End = close ? Finish.Own : Finish.PullUp;
        if (_posting && !three)
        {
            Shot = OpenSpot(e.Zone, _at[t], 0);
            Run(t, _now, Shot, 11, true, true);
            Deep = Shot; DriveEnd = _free[t]; DriveAt = -1;
            PlayAt = _free[t] + 0.15;
        }
        else
        {
            bool going = Drove && DriveAt >= 0;
            if (!going)
            {
                ChooseSide(-1);
                Beat = Math.Clamp(Of(_a.Men[t], Attr.BallHandling, Attr.ShotCreation, Attr.Acceleration) - Of(_a.Guards[t], Attr.PerimeterDefense, Attr.Agility), -1, 1);
                bool run1 = Action == null && _a.Break;
                double go = Math.Max(_now + (run1 ? 0 : 0.35), _free[t]);
                if (!run1) Probe(t, Math.Max(_now, _free[t]), go, -1);
                DriveAt = go;
                Held.Add(new(t, go, go + 1.6, 0.12 + 0.3 * Math.Max(0, Beat)));
            }
            var p = _at[t];
            Shot = close ? OpenSpot(e.Zone, new Spot(8, 25 + Side * 5), 0) : three ? OpenSpot(e.Zone, new Spot(p.X, p.Y + Side * (going ? 2 : 6)), 0)
                : OpenSpot(e.Zone, going ? Toward(p, Rim, 7) : Polar(14, Side * 0.55), 0);
            if (three && !going && !(Action == null && _a.Break)) Run(t, _free[t], Toward(p, Rim, 3.5 + 2 * Math.Max(-0.5, Craft(t))), run, burst: true);   // one hard dribble at the rim to put his man on his heels
            else if (p.DistanceTo(Shot) > 12)
            {
                var hip = Spot.Lerp(p, Shot, 0.4);
                int way = close && Action != null && !_plain ? AtTheRim(t) : 0;   // (with the time for it)
                hip = new Spot(hip.X, hip.Y + Side * (way < 0 ? 0.6 : 2));
                Add(t, _free[t], _free[t] + p.DistanceTo(hip) / (0.7 * run) + 0.2, hip, run, burst: true);
                // Run 559: a long step across the last man, then back to the rim.
                if (way > 0) { _ownMove = true; var step = Toward(Shot, hip, 4.5); step = step with { Y = step.Y - Side * 2 }; Add(t, _free[t], _free[t] + hip.DistanceTo(step) / (0.8 * run) + 0.1, step, run, true, true); }
            }
            // Run 559: a man who makes his own shot takes a mid-range one stepping back: a dribble past the spot, and back to it.
            if (!close && !three && Action != null && !_plain && Craft(t) > 0.15 && Shot.DistanceTo(Rim) > 8)
            {
                Run(t, _free[t], Toward(Shot, Rim, Math.Min(2 + 2.5 * Craft(t), Shot.DistanceTo(Rim) - 5)), run, true, true, 0.3);
                StepsBack = _ownMove = true;
            }
            Run(t, _free[t], Shot, run, true, true, close ? 0.38 : 0.7);   // (a jumper needs him stopped)
            Deep = Shot; DriveEnd = _free[t];
            PlayAt = _free[t] + (close ? 0.05 : 0.3);
            // (A step and a lay-in from where he caught it is no drive: nobody has time to help on it.)
            if (close && PlayAt - DriveAt >= HelpTime && !Marks.Any(m => m.Tag == "drive")) { Marks.Add(new(Math.Max(DriveAt, from), "drive", t)); Says.Add(new(Math.Max(DriveAt, from) + 0.05, "drive", t, -1)); }
        }
        _spotted = true;
        Others(from, PlayAt, true, 1);
    }
}
