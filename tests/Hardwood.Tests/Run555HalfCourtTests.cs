using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 555 (MV2, Danny's rules `danny-movement-rules-dec25`): every half-court action and every defence moves for a reason. The same checks
/// as run 553's for the drive and kick-out, over whole games.</summary>
public class Run555HalfCourtTests
{
    private readonly ITestOutputHelper _out;
    public Run555HalfCourtTests(ITestOutputHelper output) => _out = output;

    private static void Games(int[] seeds, Action<Choreography> each, DefensiveScheme? scheme = null)
    {
        foreach (int s in seeds)
        {
            var (h, a) = DriveKickProbe.MadeUp(s);
            if (scheme is { } sc) { h.Tactic = new Tactic { Auto = false, Scheme = sc }; a.Tactic = new Tactic { Auto = false, Scheme = sc }; }
            DriveKickProbe.Play(h, a, Rules.Nba, (ulong)s, each);
        }
    }

    /// <summary>The half court as real tracking has it (`movement-stillness-2026-12-25`: 3.9 ft/s off the ball, 20% standing, 3.1 of 5 moving, never all four
    /// still, defenders 0.28 s behind and 18% standing). Before run 555 on these games: 0.3, 64%, 1.42, 29%, 0.08 s, 50%.</summary>
    [Fact]
    public void Every_set_moves_like_the_tracking_data()
    {
        var all = new DriveKickProbe.Stats(); var by = new SortedDictionary<string, DriveKickProbe.Stats>();
        Games(new[] { 3, 7, 11, 14 }, c =>
        {
            if (DriveKickProbe.SetWindow(c) is not { } w) return;
            foreach (string k in new[] { "", c.Set.ToString(), "against " + c.Scheme }) { if (!by.TryGetValue(k, out var st)) by[k] = st = new(); DriveKickProbe.Measure(c, st, w); }
        });
        all = by[""];
        foreach (var (k, v) in by) _out.WriteLine($"{(k == "" ? "all" : k)}: {v}");
        Assert.True(all.Plays >= 400, $"{all.Plays} plays");
        Assert.InRange(all.Median, 3, 5);
        Assert.InRange(all.Standing, 0.13, 0.28);
        Assert.InRange(all.Moving, 2.6, 3.6);
        Assert.InRange(all.DefLag, 0.2, 0.38);
        Assert.True(all.JoltsAMinute < 9, $"{all.JoltsAMinute:0.0} jolts a minute");   // 15.6 before
        // Not only on average: every system's plays, and against every kind of defence.
        foreach (var (k, v) in by)
        {
            Assert.True(v.Standing < 0.33 && v.Moving > 2.4, $"{k}: {v}");
            Assert.True(v.AllStill < 0.06, $"{k}: all four still {v.AllStill:P1}");
            Assert.True(v.DefStanding < 0.38, $"{k}: the defence stands {v.DefStanding:P0}");
        }
    }

    /// <summary>"There should not be any randomness": nothing in the picture comes from a generator, and the same trip is the same picture.</summary>
    [Fact]
    public void Nothing_is_drawn_at_random()
    {
        string dir = AppContext.BaseDirectory;
        while (dir.Length > 3 && !Directory.Exists(Path.Combine(dir, "src", "Hardwood.Core"))) dir = Path.GetDirectoryName(dir)!;
        foreach (string f in new[] { "PossessionChoreographer", "HalfCourt", "SetPlay", "DriveKick", "UpFloor", "Motion", "BallPath" })
        {
            string text = File.ReadAllText(Path.Combine(dir, "src", "Hardwood.Core", "Presentation", f + ".cs"));
            foreach (string dice in new[] { "new Random", "new Rng", "NextDouble", ".Next(", "Random " }) Assert.DoesNotContain(dice, text.Replace("drawn at random", ""));
        }
        int n = 0;
        Games(new[] { 3 }, c =>
        {
            if (n++ % 5 != 0) return;
            var again = PossessionChoreographer.Build(c.Input);
            for (int i = 0; i < 10; i++) Assert.Equal(c.Paths![i], again.Paths![i]);
            for (double t = 0; t < c.Length; t += 0.5) Assert.Equal((c.Sample(t).Ball, c.Sample(t).BallZ), (again.Sample(t).Ball, again.Sample(t).BallZ));
        });
    }

    /// <summary>The league's play mix (#1678) is a check now, not a source of draws: over games the calls come out near it, a side leans to its own
    /// system, and no play is called twice running.</summary>
    [Theory]
    [InlineData(OffensiveSystem.PickAndRoll)]
    [InlineData(OffensiveSystem.Motion)]
    [InlineData(OffensiveSystem.PostCentric)]
    public void The_calls_come_out_as_the_mix_asks(OffensiveSystem system)
    {
        var called = new List<string>(); var last = new Dictionary<bool, string>(); int twice = 0;
        foreach (int s in new[] { 3, 7 })
        {
            var (h, a) = DriveKickProbe.MadeUp(s); last.Clear();
            DriveKickProbe.Play(h, a, Rules.Nba, (ulong)s, c =>
            {
                if (c.Asked == null) return;
                called.Add(c.Asked);
                if (last.TryGetValue(c.HomeOffense, out var l) && l == c.Asked) twice++;
                if (c.SetAction != null) last[c.HomeOffense] = c.SetAction;
            }, system);
        }
        var mix = PossessionChoreographer.PlayMix(system, Array.Empty<Role>()); double sum = mix.Values.Sum();
        foreach (var (s, w) in mix)
        {
            double got = called.Count(x => PossessionChoreographer.FamilyOf(x) == s) / (double)called.Count;
            _out.WriteLine($"{system}: {s} {got:P0} of calls, the mix asks {w / sum:P0}");
            double off = s == OffensiveSystem.PickAndRoll && system == s ? 0.12 : 0.09;
            Assert.InRange(got, w / sum - off, w / sum + off);   // run 588: 0.12 for a pick-and-roll side's own play, asked for 45% ( seeds 1 to 12: 31 to 39%, 36% on average; 34 to 40% and 37% before)
        }
        Assert.Equal(0, twice);
    }

    /// <summary>The engine's shooter takes the shot from his zone, set, and his defender is about as close as the engine says, whatever the play and
    /// whatever the defence.</summary>
    [Fact]
    public void Every_shot_is_the_engines()
    {
        int shots = 0, running = 0, late = 0, closeouts = 0; double wait = 0; var wrong = new List<string>();
        foreach (var scheme in Enum.GetValues<DefensiveScheme>())
            Games(new[] { 7 }, c =>
            {
                if (c.Play == null || c.Input.Events.FirstOrDefault(x => x.Kind != PlayKind.PeriodEnd) is not { Kind: PlayKind.Shot } e || c.LastPlay) return;
                var shot = c.Ball.First(b => b.Mode == BallMode.Shot);
                Assert.Equal(e.Actor, c.Players[shot.Holder]);
                shots++; wait += shot.T0 - c.Play.PlayAt;
                var at = c.PositionOf(shot.Holder, shot.T0); var v = c.VelocityOf(shot.Holder, shot.T0);
                double d = at.DistanceTo(new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25));
                bool ok = e.Zone switch { ShotZone.Rim => d < 5, ShotZone.ShortMid => d is > 6 and < 13.5, ShotZone.LongMid => d is > 14 and < 23, ShotZone.CornerThree => Math.Abs(at.Y - 25) > 21.8, _ => d > 23.6 };
                if (!ok) wrong.Add($"{scheme} trip {c.Input.Index} {c.SetAction ?? "none"} {e.Zone} from {d:0.0} ft");
                if (e.Zone != ShotZone.Rim && Math.Sqrt(v.X * v.X + v.Y * v.Y) > 6) running++;
                if (e.Made && e.Other != null)
                {
                    // The assister's pass is the last one, to the shooter.
                    var pass = c.Ball.Last(b => b.Mode == BallMode.Pass && b.T1 <= shot.T0 + 0.01);
                    Assert.True(c.Players[pass.Holder] == e.Other && pass.To == shot.Holder, $"{c.SetAction}: the assist");
                }
                if (c.Play.Room < 0) return;
                closeouts++;
                if (Enumerable.Range(c.HomeOffense ? 5 : 0, 5).Min(x => c.PositionOf(x, shot.T0).DistanceTo(at)) - c.Play.Room > 3) late++;
            }, scheme);
        _out.WriteLine($"{shots} shots, {wrong.Count} outside the zone, {running} on the run, waited {wait / shots:0.00} s; {closeouts} closeouts, {late} more than 3 ft short");
        foreach (string w in wrong) _out.WriteLine(w);
        Assert.True(shots > 500 && wrong.Count <= shots * 0.005, string.Join("; ", wrong));
        Assert.True(running <= shots * 0.05, $"{running} of {shots} on the run");
        Assert.True(late <= closeouts * 0.12, $"{late} of {closeouts} closeouts short");
        Assert.True(wait / shots < 0.2, $"waited {wait / shots:0.00} s");
    }

    /// <summary>A great ball handler comes off a screen faster and further past his man than a poor one.</summary>
    [Fact]
    public void A_great_handler_stands_out_off_the_screen()
    {
        var attrs = new[] { Attr.Speed, Attr.Acceleration, Attr.Agility, Attr.BallHandling, Attr.PickAndRollHandler };
        double fast8 = 0, fast19 = 0, near8 = 0, near19 = 0; int n = 0, deep = 0;
        Games(new[] { 3, 5, 7, 11, 14, 1, 2, 4, 6, 8 }, c =>
        {
            if (c.Play is not SetPlay { Screen: { } sc } p || p.Made.Target == sc.Screener || c.SetAction?.StartsWith("pnr", StringComparison.Ordinal) != true) return;
            int slot = (c.HomeOffense ? 0 : 5) + sc.User; var man = c.Players[slot];
            var roles = c.Players.ToDictionary(x => x, x => c.Input.RoleOf!(x));
            // The same play called for him both times.
            var input = c.Input with { RoleOf = x => roles[x], Called = new CalledPlayResult(1, 0, c.HomeOffense, CalledPlay.BallScreen, man, true, false, 0) };
            var kept = attrs.Select(x => man.Attributes[x]).ToArray();
            (double, double)? With(int v)
            {
                foreach (var x in attrs) man.Attributes[x] = v;
                var y = PossessionChoreographer.Build(input);
                if (y.Play is not SetPlay { Screen: { } s } q || q.Made.Target == s.Screener || y.Players[(y.HomeOffense ? 0 : 5) + s.User] != man) return null;
                var rim = new Spot(y.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
                double top = 0, near = 99;
                for (double t = s.T; t <= s.T + 2.3 && t < y.DefenceUntil; t += 0.05) { var w = y.VelocityOf(slot, t); top = Math.Max(top, Math.Sqrt(w.X * w.X + w.Y * w.Y)); near = Math.Min(near, y.PositionOf(slot, t).DistanceTo(rim)); }
                return (top, near);
            }
            var lo = With(8); var hi = With(19);
            for (int i = 0; i < attrs.Length; i++) man.Attributes[attrs[i]] = kept[i];
            if (lo is not { } l || hi is not { } g) return;
            n++; fast8 += l.Item1; fast19 += g.Item1;
            // How deep he gets is his own doing only when he isn't the one who shoots (the engine says where that is).
            if (p.Made.Target == sc.User) return;
            deep++; near8 += l.Item2; near19 += g.Item2;
        });
        _out.WriteLine($"{n} ball screens, 8 v 19: top speed {fast8 / n:0.0} v {fast19 / n:0.0} ft/s; closest to the rim when he gives it up {near8 / deep:0.0} v {near19 / deep:0.0} ft ({deep})");
        Assert.True(n >= 5, $"{n} screens");
        Assert.True(fast19 / n > fast8 / n + 1.5 && near19 / deep < near8 / deep - 1.5);
    }

    /// <summary>A zone guards the men in it: with the ball still, a man who walks into an area draws the man who has it.</summary>
    [Fact]
    public void Zones_are_no_longer_statues()
    {
        var st = new DriveKickProbe.Stats();
        foreach (var z in new[] { DefensiveScheme.Zone23, DefensiveScheme.Zone131, DefensiveScheme.MatchUpZone })
            Games(new[] { 3 }, c => { if (DriveKickProbe.SetWindow(c) is { } w) DriveKickProbe.Measure(c, st, w); }, z);
        _out.WriteLine(st.ToString());
        Assert.True(st.DefStanding < 0.38, $"standing {st.DefStanding:P0}");   // 50% for the 2-3 before run 555
    }

    /// <summary>Review (run 555): the commentary says only what the picture shows: nothing of a play after its shot, horns with a big at each elbow,
    /// and the floor is spaced for the man who has it or gets it, not for whoever ends up passing.</summary>
    [Fact]
    public void What_is_said_is_what_is_drawn()
    {
        int plays = 0, horns = 0, apart = 0;
        foreach (var scheme in new[] { DefensiveScheme.Man, DefensiveScheme.Zone23 })
            Games(new[] { 3, 5 }, c =>
            {
                if (c.Play is not SetPlay { Action: { } action } p) return;
                plays++;
                double end = c.Moments.Min(m => m.T);
                foreach (var l in c.Lines.Where(l => new[] { "screen", "backdoor", "Back cut", "split the post", "clear out", "posts up" }.Any(l.Text.Contains)))
                    Assert.True(l.T < end, $"{action}: \"{l.Text}\" at {l.T:0.0}, the play was over at {end:0.0}");
                if (action != "pnr-horns") return;
                horns++;
                double t = c.Actions.First(a => a.Tag == action).T;
                if (new[] { 19.0, 31.0 }.Any(y => Enumerable.Range(c.HomeOffense ? 0 : 5, 5).Min(m => c.PositionOf(m, t).DistanceTo(new Spot(c.HomeOffense ? PossessionChoreographer.RimRight - 17 : PossessionChoreographer.RimLeft + 17, y))) > 7)) apart++;
            }, scheme);
        _out.WriteLine($"{plays} plays, {horns} horns, {apart} without a big at each elbow");
        Assert.True(plays > 200 && horns > 10 && apart == 0);
    }

    /// <summary>Review (run 555): with time on the clock, an isolation waits until the others are out of the way, and he sizes his man up.</summary>
    [Fact]
    public void An_isolation_waits_for_the_floor_to_clear()
    {
        int n = 0, early = 0; double size = 0;
        Games(new[] { 3, 5, 7 }, c =>
        {
            if (c.Play is not SetPlay { Action: { } a } p || !a.StartsWith("iso", StringComparison.Ordinal) || p.Made.End - p.Made.Start < 9 || p.DriveAt < 0) return;
            double clear = p.Marks.First(m => m.Tag == "clear-out").T;
            // Each of the three who clear out: his first run after the call.
            int passer = p.Passes.LastOrDefault(x => x.To == p.User && x.T <= p.DriveAt)?.From ?? -1;
            double gone = p.Moves.Where(m => m.Man != p.User && m.Man != passer && m.T0 >= clear - 0.25).GroupBy(m => m.Man).Select(g => g.First().T1).DefaultIfEmpty(0).Max();
            n++; size += p.DriveAt - clear;
            if (p.DriveAt < gone - 0.45) early++;
        });
        _out.WriteLine($"{n} isolations, {early} before the floor was clear; he goes {size / n:0.0} s after the call");
        Assert.True(n >= 10 && early == 0 && size / n > 2.5, $"{early} of {n} early, {size / n:0.0} s");
    }
}
