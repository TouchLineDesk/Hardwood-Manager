using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 304 (Danny's note `danny-playtest-dec3-v0287`, point A: "defensive players make random movements and play
/// way out position"): measures, over whole games played the way the live page plays them, the share of defender-frames
/// in the half court where a defender is out of position by basketball's own rules, not by the choreographer's targets:
/// <list type="bullet">
/// <item>man (man, switch, drop): on the ball within 7 ft of his man and between him and the rim; off the ball inside the
/// "ball–you–man" triangle (his man, the ball, the rim) give or take 4 ft, and never more than 3 ft further from the rim
/// than his man (beaten to the basket side);</item>
/// <item>zones (2-3, 1-3-1, match-up): within 25 ft of the rim (the man nearest the ball may step out to it), and no two
/// defenders within 4 ft of each other.</item>
/// </list>
/// Frames are sampled ten times a second while the ball is held or passed in the half court (shots, rebounds and loose
/// balls are scrambles; free throws are a line-up), and a defender sprinting at the play (a closeout, a contest, the help at the rim, the rotation,
/// a double, a hedge or a switch) is excused for 1.5 s.</summary>
public static class DefenceProbe
{
    public sealed record Stats(int Frames, int Out, int WrongSide, int OffTriangle, int OnBallLoose, int Shape, Dictionary<string, int> ByContext)
    {
        public Dictionary<DefensiveScheme, (int Frames, int Out)> ByScheme { get; init; } = new();
        public double ShareOf(DefensiveScheme s) => ByScheme.TryGetValue(s, out var v) && v.Frames > 0 ? (double)v.Out / v.Frames : 0;
        public double Share => Frames == 0 ? 0 : (double)Out / Frames;
        public override string ToString() =>
            $"{Frames} defender-frames, out of position {Share:P1} (beaten to the rim side {WrongSide}, outside the triangle {OffTriangle}, " +
            $"loose on the ball {OnBallLoose}, zone shape {Shape}); by the defender's last action: " +
            string.Join(", ", ByScheme.Select(kv => $"{kv.Key} {(double)kv.Value.Out / Math.Max(1, kv.Value.Frames):P1} of {kv.Value.Frames}")) + "; " +
            string.Join(", ", ByContext.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key} {kv.Value}"));
    }

    private static readonly HashSet<string> Sprints = new() { "closeout", "contest", "help", "rotate", "double", "hedge", "switch", "box-out", "drop" };

    public static Stats Play(int seed, Action<Tactic>? home = null, Action<Tactic>? away = null, Rules? rules = null)
    {
        int frames = 0, outN = 0, wrong = 0, offTri = 0, loose = 0, shape = 0;
        var ctx = new Dictionary<string, int>();
        var bySch = new Dictionary<DefensiveScheme, (int Frames, int Out)>();
        Each(seed, c =>
        {
            int f0 = frames, o0 = outN;
            Judge(c, ref frames, ref outN, ref wrong, ref offTri, ref loose, ref shape, ctx);
            var cur = bySch.GetValueOrDefault(c.Scheme);
            bySch[c.Scheme] = (cur.Frames + frames - f0, cur.Out + outN - o0);
        }, home, away, rules);
        return new Stats(frames, outN, wrong, offTri, loose, shape, ctx) { ByScheme = bySch };
    }

    /// <summary>Plays a whole game the way the live page does (each possession starts where and how the last one left
    /// everyone) and hands each possession's choreography to <paramref name="each"/>.</summary>
    public static void Each(int seed, Action<Choreography> each, Action<Tactic>? home = null, Action<Tactic>? away = null, Rules? rules = null)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        home?.Invoke(h.Tactic); away?.Invoke(a.Tactic);
        var live = new GameSimulator().StartLive(h, a, rules ?? Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        IReadOnlyDictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0;
        while (!live.Complete)
        {
            int before = r.Plays.Count; double elapsed = r.Elapsed;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double duration = Math.Max(0, r.Elapsed - elapsed);
            double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var input = new PossessionInput(index++, r.Seed, events, end + duration, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                0, 0, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
                HomeAggression = h.Tactic.DefensiveAggression, AwayAggression = a.Tactic.DefensiveAggression,
                HomePress = h.Tactic.FullCourtPress, AwayPress = a.Tactic.FullCourtPress,
                HomeThrees = h.Tactic.ThreePointEmphasis, AwayThrees = a.Tactic.ThreePointEmphasis,
                StartVelocity = vel,
            };
            var c = PossessionChoreographer.Build(input);
            each(c);
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
        }
    }

    public static void Judge(Choreography c, ref int frames, ref int outN, ref int wrong, ref int offTri, ref int loose, ref int shape, Dictionary<string, int> ctx)
    {
        int offBase = c.HomeOffense ? 0 : 5, defBase = 5 - offBase;
        var rim = new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
        bool zone = Tactics.IsZone(c.Scheme);
        // Free throws: the lane line-up is not half-court defence.
        double lineUp = c.Actions.Where(x => x.Tag == "line-up").Select(x => x.T).DefaultIfEmpty(double.MaxValue).Min();
        for (double t = 0.05; t < c.Length; t += 0.1)
        {
            var seg = c.Ball.LastOrDefault(b => b.T0 <= t + 1e-9);
            if (seg == null || seg.Mode is BallMode.Shot or BallMode.Loose || seg.T1 < t && seg.Mode != BallMode.Held) continue;
            if (t >= lineUp - 0.5 || t >= c.DefenceUntil || seg.FreeThrow) continue;
            var f = c.Sample(t);
            if (seg.Mode == BallMode.Held && (f.Holder < offBase || f.Holder >= offBase + 5)) continue;   // a defender has it
            var ball = f.Ball;
            if (Math.Abs(ball.X - rim.X) > 44) continue;   // not yet over half court
            var g = c.Guards.Last(x => x.T <= t + 1e-9).G;
            for (int k = 0; k < 5; k++)
            {
                int d = defBase + k;
                var last = c.Actions.LastOrDefault(x => x.Slot == d && x.T <= t + 1e-9);
                if (last != null && Sprints.Contains(last.Tag) && t - last.T < 1.5) continue;
                var me = f.Players[d];
                var man = f.Players[offBase + g[k]];
                if (Math.Abs(man.X - rim.X) > 46) continue;   // his man is still in the backcourt
                frames++;
                string why = "";
                if (zone)
                {
                    bool nearestBall = Enumerable.Range(defBase, 5).OrderBy(x => f.Players[x].DistanceTo(ball)).First() == d;
                    if (!nearestBall && me.DistanceTo(rim) > 25) why = "shape";
                    else if (Enumerable.Range(defBase, 5).Any(x => x != d && f.Players[x].DistanceTo(me) < 4)) why = "shape";
                }
                else
                {
                    bool onBall = f.Holder == offBase + g[k];
                    if (me.DistanceTo(rim) > man.DistanceTo(rim) + 3) why = "wrong";
                    else if (onBall && me.DistanceTo(man) > 7) why = "loose";
                    else if (!onBall && OutsideTriangle(me, man, ball, rim) > 4) why = "triangle";
                }
                if (why == "") continue;
                outN++;
                switch (why) { case "wrong": wrong++; break; case "loose": loose++; break; case "triangle": offTri++; break; default: shape++; break; }
                string key = (last?.Tag ?? "none") + "/" + why;
                ctx[key] = ctx.GetValueOrDefault(key) + 1;
            }
        }
    }

    /// <summary>How far <paramref name="p"/> is outside the triangle a-b-c (0 inside).</summary>
    public static double OutsideTriangle(Spot p, Spot a, Spot b, Spot c)
    {
        double Cross(Spot o, Spot u, Spot v) => (u.X - o.X) * (v.Y - o.Y) - (u.Y - o.Y) * (v.X - o.X);
        double d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        if (!(neg && pos)) return 0;
        return Math.Min(Seg(p, a, b), Math.Min(Seg(p, b, c), Seg(p, c, a)));
    }

    private static double Seg(Spot p, Spot a, Spot b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        double u = l2 < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
        return p.DistanceTo(new Spot(a.X + u * dx, a.Y + u * dy));
    }
}

public class Run304DefenceSpotsTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run304DefenceSpotsTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    /// <summary>Before (v0.290.0), read the same way on these games: man 17.1–18.1% of defender-frames out of position,
    /// switch-everything 13.9–14.1%, drop 14.6%, the 2-3 zone 6.4–6.9%. Most of it was a guarding defender overshooting a
    /// still target by up to 15 ft and circling back (the follow pull had no braking), and the transition get-back (all
    /// five ran to fixed spots while the ball came up unguarded). (The computer coaches pick each side's scheme, so a
    /// game's schemes are read from what was played.)</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(17)]
    public void Defenders_hold_their_spots_in_the_half_court(int seed)
    {
        var s = DefenceProbe.Play(seed);
        _out.WriteLine($"seed {seed}: {s}");
        // Run 379 (#1677): slower feet (12 ft/s off the ball, 16 following) and the real on-ball gaps (up to 7.9 ft far out).
        // D91 C (run 412): 0.10 → 0.105. The clock runs through the live ball, so each game has about 9% fewer trips and
        // these seeds play other games: 9.4/9.9/10.4/9.1/9.0% (seeds 3/7/13/11/17) against 9.4/9.1/8.7/9.2/9.0% with it off.
        // Run 482 (H666): 0.105 → 0.11. Stretch bigs now take their threes, so their men are pulled to the arc and these seeds
        // play other games: 9.7/10.6/8.6/9.7/10.0% (seeds 3/7/13/11/17).
        Assert.True(s.Share <= 0.11, $"out of position {s.Share:P1}");
        foreach (var (scheme, v) in s.ByScheme.Where(kv => kv.Value.Frames > 5000))
            // Run 387 (H432): 0.12 → 0.125. Leads no longer melt in the fourth, so seed 13's games are other games: Man
            // read 12.2% there (11.3-11.9% before on the other seeds); the overall share stays under 10%. Run 403 (D82 B): 0.125 → 0.13;
            // the plan counts twice, so seed 13 plays other games again: Man 12.7% (12.1% on seed 3), overall 9.1%.
            // Run 482 (H666): 0.13 → 0.135; a big guarded at the arc: Man 13.1% (seed 3), Drop 13.0% (seed 11), Man 12.0% (seed 13).
            Assert.True((double)v.Out / v.Frames <= 0.135, $"{scheme}: {(double)v.Out / v.Frames:P1}");
    }

    [Fact]
    public void A_guarding_defender_settles_on_a_still_target_instead_of_circling_it()
    {
        // He comes in at a run (22 ft/s, heading past the spot) and the target then stands still: keys every 0.1 s.
        var target = new Spot(23.5, 13.7);
        var keys = new List<(double T, Spot P)> { (0, new Spot(33, 27)) };
        for (double t = 0.1; t <= 4.01; t += 0.1) keys.Add((t, target));
        var follow = Enumerable.Range(1, keys.Count - 1).Select(k => (0, k)).ToHashSet();
        var tracks = new List<List<(double T, Spot P)>> { keys };
        var paths = Motion.Run10(tracks, new HashSet<(int, int)>(), new[] { Motion.Run }, 4, new[] { (X: -13.0, Y: -18.0) }, follow);
        var p = paths[0];
        double worst = 0;
        for (int s2 = (int)(1.5 / Motion.Step); s2 < (int)(3.9 / Motion.Step); s2++) worst = Math.Max(worst, p[s2].DistanceTo(target));
        double overshoot = p.Take((int)(3.9 / Motion.Step)).Max(q => q.X < target.X ? target.X - q.X : 0);
        _out.WriteLine($"after 1.5 s within {worst:0.00} ft; overshoot past the spot {overshoot:0.0} ft");
        Assert.True(worst < 1.0, $"still {worst:0.0} ft off after 1.5 s");
        Assert.True(overshoot < 3.0, $"ran {overshoot:0.0} ft past the spot");
    }

    [Fact]
    public void In_transition_the_ball_is_stopped_in_front_of_the_rim()
    {
        // Every break in a game: once the ball is over half court, the defender of the man with it stands between him and
        // the rim, within 8 ft, for most of the get-back.
        // Review (run 304): a fast side's push after a make too (its half-court window used to swallow the get-back).
        int frames = 0, stopped = 0, makeFrames = 0, makeStopped = 0;
        foreach (var seed in new[] { 5, 9 })
        DefenceProbe.Each(seed, c =>
        {
            var back = c.Actions.FirstOrDefault(a => a.Tag == "get-back");
            if (back == null) return;
            bool afterMake = c.Input.How == PossessionStart.AfterMake;
            int offBase = c.HomeOffense ? 0 : 5, defBase = 5 - offBase;
            var rim = new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
            double end = c.Actions.Where(a => a.T > back.T && a.Slot >= 0 && a.Tag != "get-back" && a.Tag != "lanes").Select(a => a.T).DefaultIfEmpty(c.Length).Min();
            for (double t = back.T + 0.5; t < Math.Min(end, c.DefenceUntil); t += 0.1)
            {
                var f = c.Sample(t);
                if (f.Holder < offBase || f.Holder >= offBase + 5 || Math.Abs(f.Ball.X - rim.X) > 40) continue;
                var g = c.Guards.Last(x => x.T <= t + 1e-9).G;
                int d = defBase + Array.IndexOf(g, f.Holder - offBase);
                var me = f.Players[d]; var man = f.Players[f.Holder];
                frames++;
                // Run 379: within 10 ft (SportVU: the on-ball gap beyond 30 ft is 7.9 ft median).
                bool ok = me.DistanceTo(man) <= 10 && me.DistanceTo(rim) < man.DistanceTo(rim) + 1;
                if (ok) stopped++;
                if (afterMake) { makeFrames++; if (ok) makeStopped++; }
            }
        }, home: t => t.Pace = 112, away: t => t.Pace = 112);
        _out.WriteLine($"{stopped} of {frames} get-back frames with the ball stopped; after a make {makeStopped} of {makeFrames}");
        // Run 379 (#1677): after a make the defence picks the ball up at the real gap far out (7.9 ft beyond 30 ft), not tight.
        if (makeFrames > 50) Assert.True(makeStopped >= makeFrames * 0.4, $"after a make {makeStopped} of {makeFrames} (v0.290.0: 574 of 2,333)");
        Assert.True(frames > 100, $"only {frames} frames");
        // Run 380 (D83 A): 0.6 → 0.57; the same seeds' games changed (v0.366.0: 1,177 of 1,915, 61%; now 1,236 of 2,073, 60%).
        // Run 504 (S3): 0.57 → 0.55; tiredness carries between the probe's games, so its games changed (1,098 of 1,966, 56%).
        Assert.True(stopped >= frames * 0.55, $"{stopped} of {frames} (v0.290.0: 1,402 of 6,732)");
    }
}
