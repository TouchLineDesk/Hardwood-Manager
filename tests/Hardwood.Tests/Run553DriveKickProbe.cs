using System.Globalization;
using System.Text;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Tests;

/// <summary>Run 553 (MV1, `danny-movement-rules-dec25`): plays whole games through the choreographer and measures the drive and
/// kick-out (<c>drive-kick</c>) from the moment the set starts to the shot, with the definitions of
/// `claude/movement-stillness-2026-12-25.md` (25 frames a second, standing is under 1.5 ft/s, moving is over 3).</summary>
public static class DriveKickProbe
{
    public const double Dt = 0.04;

    public sealed class Stats
    {
        public int Plays, Frames, AllFourStill, Jolts;
        public double Seconds, StintSeconds;
        public List<double> Off = new(), Def = new(), Holder = new(), Movers = new(), Lag = new();
        public static double Q(List<double> v, double q) { if (v.Count == 0) return double.NaN; var s = v.OrderBy(x => x).ToList(); return s[(int)Math.Min(s.Count - 1, s.Count * q)]; }
        public double Median => Q(Off, .5);
        public double Standing => Off.Count(v => v < 1.5) / (double)Math.Max(1, Off.Count);
        public double DefStanding => Def.Count(v => v < 1.5) / (double)Math.Max(1, Def.Count);
        public double Moving => Movers.DefaultIfEmpty(0).Average();
        public double AllStill => AllFourStill / (double)Math.Max(1, Frames);
        /// <summary>Marker-frames that change speed by more than 40 ft/s² (a jolt you can see), a minute.</summary>
        public double JoltsAMinute => Jolts / Math.Max(1, Seconds) * 60;
        public double DefLag => Q(Lag, .5);
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"{Plays} plays, {Seconds:0} s | off the ball median/p90 {Median:0.0}/{Q(Off, .9):0.0} ft/s, standing {Standing:P0}, over 12 {Off.Count(v => v > 12) / (double)Math.Max(1, Off.Count):P1} | moving at once {Moving:0.00} of 5, all four still {AllStill:P0}, in spells over 2 s {StintSeconds / Math.Max(1, 4 * Seconds):P0} | ball {Q(Holder, .5):0.0} | defence {Q(Def, .5):0.0}/{Q(Def, .9):0.0}, standing {DefStanding:P0}, lag {DefLag:0.00} s | frames over 40 ft/s² a minute {JoltsAMinute:0.0}");
    }

    /// <summary>The set's time on the floor: from the set's start to the shot, the whistle or the loss.</summary>
    public static (double From, double To)? Window(Choreography c)
    {
        if (c.SetAction != "drive-kick" || c.Call == "DRAG") return null;
        double from = c.Actions.First(a => a.Tag == "four-out").T;
        double to = c.Flashes.Where(f => f.Kind == FlashKind.Shot).Select(f => f.T).Concat(c.Moments.Select(m => m.T)).DefaultIfEmpty(c.Length).Min();
        return to - from >= 1 ? (from, to) : null;
    }

    /// <summary>Run 555 (MV2): the same for any half-court set.</summary>
    public static (double From, double To)? SetWindow(Choreography c)
    {
        if (c.SetAction == null) return null;
        double from = c.Actions.First(a => a.Tag == c.SetAction).T;
        double to = c.Flashes.Where(f => f.Kind == FlashKind.Shot).Select(f => f.T).Concat(c.Moments.Select(m => m.T)).DefaultIfEmpty(c.Length).Min();
        return to - from >= 1 ? (from, to) : null;
    }

    /// <summary>Plays a game the way the live page does, one trip at a time.</summary>
    public static GameResult Play(Team h, Team a, Rules rules, ulong seed, Action<Choreography> each, OffensiveSystem? system = null, bool stoppages = false)
    {
        var live = new GameSimulator().StartLive(h, a, rules, seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        Dictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null; bool steal = false; int index = 0; Spot? dead = null; double deadZ = 0;
        List<RanPlay> homeRan = new(), awayRan = new();   // run 555: as the live page keeps them
        while (!live.Complete)
        {
            int before = r.Plays.Count; double elapsed = r.Elapsed;
            int hs = live.HomeScore, aws = live.AwayScore, stops = r.Timeouts.Count + r.MediaTimeouts.Count;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var tired = live.HomeOnCourt.Concat(live.AwayOnCourt).Concat(events.SelectMany(e => new[] { e.Actor, e.Other, e.Defender }).OfType<Player>()).Distinct().ToDictionary(p => p, p => live.EnergyOf(p));   // as it was then, so a trip can be drawn again
            var c = PossessionChoreographer.Build(new PossessionInput(index++, r.Seed, events, end + Math.Max(0, r.Elapsed - elapsed), end,
                live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots, hs, aws, true, h.Name, a.Name, h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = system ?? h.Tactic.System, AwaySystem = system ?? a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = p => tired.GetValueOrDefault(p, 1), BallWith = ballWith, AfterSteal = steal, StartVelocity = vel,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace, HomeThrees = h.Tactic.ThreePointEmphasis, AwayThrees = a.Tactic.ThreePointEmphasis,
                HomeRan = homeRan.ToList(), AwayRan = awayRan.ToList(), HomeDouble = h.Tactic.DoubleStar, AwayDouble = a.Tactic.DoubleStar,
                HomeAggression = h.Tactic.DefensiveAggression, AwayAggression = a.Tactic.DefensiveAggression,
                HomePress = h.Tactic.FullCourtPress, AwayPress = a.Tactic.FullCourtPress, HomeGlass = h.Tactic.CrashGlass, AwayGlass = a.Tactic.CrashGlass,
                // Run 557: the dead balls played out, as the live page draws them.
                ShowStoppages = stoppages, Timeout = stoppages && r.Timeouts.Count + r.MediaTimeouts.Count > stops, DeadBallAt = stoppages ? dead : null, DeadBallZ = deadZ,
            });
            each(c);
            if (c.Ran is { } ran) (c.HomeOffense ? homeRan : awayRan).Add(ran);
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder; steal = c.EndedOnSteal; (dead, deadZ) = c.Sample(c.Length) is var end1 ? (end1.Ball, end1.BallZ) : default;
        }
        return r;
    }

    public static (Team H, Team A) MadeUp(int seed)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var (h, a) = (l.Teams[seed % 10], l.Teams[seed % 10 + 1]);
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        return (h, a);
    }

    public static void Measure(Choreography c, Stats st, (double From, double To)? window = null)
    {
        if ((window ?? Window(c)) is not { } w) return;
        int offBase = c.HomeOffense ? 0 : 5, defBase = 5 - offBase, n = (int)((w.To - w.From) / Dt);
        st.Plays++; st.Seconds += n * Dt;
        var p = new Spot[10][];
        for (int i = 0; i < 10; i++) { int s = i; p[i] = Enumerable.Range(0, n + 1).Select(k => c.PositionOf(s, w.From + k * Dt)).ToArray(); }
        double V(int i, int k) { int a = Math.Max(0, k - 2), b = Math.Min(n, k + 2); return p[i][a].DistanceTo(p[i][b]) / ((b - a) * Dt); }
        int HolderAt(double t) => c.Ball.LastOrDefault(b => b.T0 <= t + 1e-9) is { Mode: BallMode.Held } b ? b.Holder : -1;
        for (int i = 0; i < 10; i++)
            for (int k = 3; k + 3 <= n; k++)
            {
                double ax = (p[i][k + 3].X - p[i][k].X - p[i][k].X + p[i][k - 3].X) / 0.0144, ay = (p[i][k + 3].Y - p[i][k].Y - p[i][k].Y + p[i][k - 3].Y) / 0.0144;
                if (Math.Sqrt(ax * ax + ay * ay) > 40) st.Jolts++;
            }
        var run = new int[10];
        for (int k = 0; k <= n; k++)
        {
            int held = HolderAt(w.From + k * Dt), movers = 0, still = 0;
            for (int i = offBase; i < offBase + 5; i++)
            {
                double v = V(i, k);
                if (v > 3) movers++;
                if (i == held) st.Holder.Add(v); else { st.Off.Add(v); if (v < 1.5) still++; }
                if (v < 1.5 && i != held && k < n) run[i]++;
                else { if (run[i] * Dt > 2) st.StintSeconds += run[i] * Dt; run[i] = 0; }
            }
            for (int i = defBase; i < defBase + 5; i++) st.Def.Add(V(i, k));
            st.Movers.Add(movers); st.Frames++; if (still >= 4) st.AllFourStill++;
        }
        // How far behind his man a defender runs: the shift at which their velocities match best.
        if (n < 100 || c.GuardsAt(w.From) is not { } g) return;
        for (int d = 0; d < 5; d++)
        {
            int a = defBase + d, b = offBase + g[d];
            if (Enumerable.Range(0, n + 1).Average(k => V(b, k)) < 2) continue;
            double best = -2; int lag = 0;
            for (int l = 0; l <= 25; l++)
            {
                double xy = 0, xx = 0, yy = 0;
                for (int k = 1; k + l < n; k++)
                {
                    double ax = p[a][k + l + 1].X - p[a][k + l - 1].X, ay = p[a][k + l + 1].Y - p[a][k + l - 1].Y;
                    double bx = p[b][k + 1].X - p[b][k - 1].X, by = p[b][k + 1].Y - p[b][k - 1].Y;
                    xy += ax * bx + ay * by; xx += ax * ax + ay * ay; yy += bx * bx + by * by;
                }
                double cor = xx * yy < 1e-12 ? 0 : xy / Math.Sqrt(xx * yy);
                if (cor > best) { best = cor; lag = l; }
            }
            st.Lag.Add(lag * Dt);
        }
    }

    public static Stats Season(IEnumerable<int> seeds, OffensiveSystem? system = null)
    {
        var st = new Stats();
        foreach (int s in seeds) { var (h, a) = MadeUp(s); Play(h, a, Rules.Nba, (ulong)s, c => Measure(c, st), system); }
        return st;
    }
}

/// <summary>Writes a real NBA game's drive and kick-outs as text, 20 frames a second, for the watch page: HW_DK_OUT=file, HW_DK_GAME=AWAY,HOME,seed.
/// HW_DK_TIMES=file (a line of index,from,to for each trip) writes those trips instead, so an older build can draw the same plays.</summary>
public class Run553ExportTests
{
    [Xunit.Fact]
    public void Export()
    {
        if (Environment.GetEnvironmentVariable("HW_DK_OUT") is not { Length: > 0 } file) return;
        var g = (Environment.GetEnvironmentVariable("HW_DK_GAME") ?? "DEN,OKC,3").Split(',');
        // Run 559: HW_DK_GAME=level,n,seed: the n-th of the level check's games (0-1 the NBA, 2-3 college, 4-5 tier 5).
        if (g[0] == "level")
        {
            var (level, lh, la, rules) = LiveBallProbe.Levels().ElementAt(int.Parse(g[1], CultureInfo.InvariantCulture));
            var lt = Environment.GetEnvironmentVariable("HW_DK_TIMES") is { Length: > 0 } ltf ? System.IO.File.ReadLines(ltf).Select(l => l.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToDictionary(x => (int)x[0], x => (x[1], x[2])) : null;
            var lsb = new StringBuilder($"G|{level}|{lh.Name}|{la.Name}\n");
            DriveKickProbe.Play(lh, la, rules, ulong.Parse(g[2], CultureInfo.InvariantCulture), c => Write(c, lsb, lt), stoppages: true);
            System.IO.File.WriteAllText(file, lsb.ToString());
            return;
        }
        var s = Hardwood.Core.Season.GameSession.NewGame(2026, 1, savePath: null);
        Team T(string a) => s.League.Teams.First(t => t.Abbreviation == a);
        Dictionary<int, (double, double)>? times = Environment.GetEnvironmentVariable("HW_DK_TIMES") is { Length: > 0 } tf
            ? System.IO.File.ReadLines(tf).Select(l => l.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToDictionary(x => (int)x[0], x => (x[1], x[2])) : null;
        var sb = new StringBuilder();
        DriveKickProbe.Play(T(g[1]), T(g[0]), Rules.Nba, ulong.Parse(g[2], CultureInfo.InvariantCulture), c => Write(c, sb, times));
        System.IO.File.WriteAllText(file, sb.ToString());
    }

    private static void Write(Choreography c, StringBuilder sb, Dictionary<int, (double From, double To)>? times)
    {
        bool all = Environment.GetEnvironmentVariable("HW_DK_ALL") is { Length: > 0 };   // run 555: every half-court set, not only the drive and kick
        (double From, double To) w;
        if (times != null) { if (!times.TryGetValue(c.Input.Index, out w)) return; }
        else if ((all ? DriveKickProbe.SetWindow(c) : DriveKickProbe.Window(c)) is { } own) w = own; else return;
        double from = Math.Max(0, w.From - 1), to = Math.Min(c.Length, w.To + 2.4);
        string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        var e = c.Input.Events[0];
        sb.Append("P|").Append(c.Input.Index).Append('|').Append(c.HomeOffense ? 1 : 0).Append('|').Append(N(w.From)).Append('|').Append(N(w.To)).Append('|')
          .Append(e.Kind).Append(' ').Append(e.Zone).Append(e.Made ? " made" : "").Append(all ? $" [{c.SetAction ?? c.Call}] {c.Scheme}" : "").Append('|').Append(e.Period).Append('|')
          .Append(string.Join(';', c.Players.Select(p => p.Name + "," + p.Overall + "," + p.PrimaryPosition))).Append('\n');
        foreach (var l in c.Lines.Where(l => l.T <= to)) sb.Append("L|").Append(N(l.T)).Append('|').Append(l.Text).Append('\n');
        for (double t = from; t <= to; t += 0.05)
        {
            var f = c.Sample(t);
            sb.Append("F|").Append(N(t)).Append('|').Append(f.Holder).Append('|').Append(N(f.Ball.X)).Append('|').Append(N(f.Ball.Y)).Append('|').Append(N(f.BallZ)).Append('|').Append(N(f.Clock));
            foreach (var p in f.Players) sb.Append('|').Append(N(p.X)).Append('|').Append(N(p.Y));
            sb.Append('\n');
        }
    }
}
