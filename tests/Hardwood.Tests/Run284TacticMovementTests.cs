using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 284 (Danny's Dec 1 note `-2d-movement`, slice V2; his correction #1362: "the movement of the players
/// should match whatever the tactic is for that team"): every trip is drawn from the offence's own tactic. The system
/// picks the half-court action (several per system, so trips vary: K50), pace decides whether the side runs or walks it
/// up, the glass lever how many crash, and two teams with different tactics look different. Presentation only.</summary>
public class Run284TacticMovementTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public Run284TacticMovementTests(Xunit.Abstractions.ITestOutputHelper output) => _out = output;

    private static readonly Spot Rim = new(PossessionChoreographer.RimRight, 25);

    private static (Team home, Team away) Teams()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        return (h, a);
    }

    private static List<Player> Five(Team t) => t.Roster.OrderByDescending(p => p.Overall).Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();

    /// <summary>A home half-court possession of 16 seconds: the SF hits a corner three (assisted by the PG, or his own).</summary>
    private static PossessionInput Input(OffensiveSystem system, int index = 7, PossessionStart how = PossessionStart.DeadBall, bool assisted = true,
        double pace = 99, int glass = 50, bool made = true)
    {
        var (h, a) = Teams();
        var hf = Five(h); var af = Five(a);
        var shooter = hf[2]; var passer = hf[0];
        var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, shooter, assisted && made ? passer : null, ShotZone.CornerThree, made, made ? 3 : 0, 0) };
        if (!made) ev.Add(new(1, 499, PlayKind.DefensiveRebound, false, af[4], null, ShotZone.Rim, false, 0, 0));
        var start = hf.Concat(af).Select((p, i) => (p, i)).ToDictionary(x => x.p, x => new Spot(how == PossessionStart.AfterStop ? 12 : 47 + (x.i < 5 ? -4 : 4), 10 + (x.i % 5) * 7));
        return new PossessionInput(index, 2026, ev, 516, made ? 500 : 499, hf, af, start, 0, 0, true, "Home", "Away", DefensiveScheme.Man, DefensiveScheme.Man, how, 4, false)
        {
            HomeSystem = system, HomePace = pace, HomeGlass = glass,
        };
    }

    /// <summary>Run 379 (#1678): a trip of <paramref name="system"/>'s own family, searched from <paramref name="index"/>
    /// on the same side's trips (every other number): since run 379 a side's system is a leaning on the league mix.</summary>
    internal static Choreography BuildSet(OffensiveSystem system, int index, bool assisted = true, Func<OffensiveSystem, int, bool, PossessionInput>? input = null)
    {
        for (int k = 0; k < 400; k++)
        {
            var c = PossessionChoreographer.Build((input ?? ((s, i, a) => Input(s, index: i, assisted: a)))(system, index + 2 * k, assisted));
            if (c.Set == system) return c;
        }
        throw new InvalidOperationException($"no {system} trip");
    }

    /// <summary>Run 379 (#1678, replaces run 284's "100% of sets from the system's own three actions"): each trip is drawn
    /// from the league's play-type mix with the side's own system about twice as likely. Its own actions all show and vary,
    /// the side still runs other families (it looks like basketball), and an action never repeats two trips running.</summary>
    [Theory]
    [InlineData(OffensiveSystem.PickAndRoll)]
    [InlineData(OffensiveSystem.Motion)]
    [InlineData(OffensiveSystem.PostCentric)]
    [InlineData(OffensiveSystem.PaceAndSpace)]
    [InlineData(OffensiveSystem.Isolation)]
    public void Each_system_leans_on_its_own_actions_and_trips_vary(OffensiveSystem system)
    {
        var own = PossessionChoreographer.ActionsOf(system);
        var seen = new List<string?>();
        var sets = new List<OffensiveSystem>();
        var ran = new[] { new List<RanPlay>(), new List<RanPlay>() };
        for (int i = 0; i < 200; i++)
        {
            var c = PossessionChoreographer.Build(Input(system, index: i, assisted: i % 2 == 0) with { HomeRan = ran[i % 2].ToList() });
            ran[i % 2].Add(c.Ran!.Value);   // run 555: each side's plays so far, as the live page keeps them
            Assert.NotNull(c.SetAction);
            Assert.Contains(c.SetAction, PossessionChoreographer.ActionsOf(c.Set));
            Assert.Contains(c.Actions, x => x.Tag == c.SetAction);
            seen.Add(c.SetAction); sets.Add(c.Set);
        }
        Assert.Equal(own.Count, seen.Where(own.Contains).Distinct().Count());
        // Never the same action two trips running for a side (the sides alternate, so its trips are i and i + 2).
        for (int i = 2; i < seen.Count; i++) Assert.NotEqual(seen[i - 2], seen[i]);
        // A leaning: its own family about twice the league's share, and at least three families in 200 trips.
        double ownShare = sets.Count(x => x == system) / (double)sets.Count;
        double baseShare = Enumerable.Range(0, 2000).Count(u => PossessionChoreographer.TripSet(OffensiveSystem.Balanced, Array.Empty<Role>(), u / 2000.0) == system) / 2000.0;
        _out.WriteLine($"{system}: own family {ownShare:P0} of trips (league {baseShare:P0})");
        Assert.True(ownShare > baseShare * 1.3, $"own family {ownShare:P0} v league {baseShare:P0}");
        Assert.True(sets.Distinct().Count() >= 3, "other families run too");
    }

    [Fact]
    public void Every_action_keeps_its_systems_signature()
    {
        for (int i = 0; i < 9; i++)
        {
            var pnr = BuildSet(OffensiveSystem.PickAndRoll, i);
            var screen = Assert.Single(pnr.Actions, x => x.Tag == "screen");
            Assert.Contains(pnr.Actions, x => x.Tag is "roll" or "pop" && x.Slot == screen.Slot);
            var f = pnr.Sample(screen.T);
            // A set squeezed into a few seconds can leave the screener arriving late (V1 draws him where he really is);
            // the shape is checked when the screen had time to be set (1.5 s after the set began).
            if (screen.T - pnr.Actions.First(x => x.Tag == pnr.SetAction).T >= 1.5)
            // Within a body or two (his defender is in there too: markers keep 2.3 ft apart. Run 559: 7 ft, was 6: it is set on the defender, a step further in).
            Assert.True(f.Players[screen.Slot].DistanceTo(f.Players[0]) < 7, $"{pnr.SetAction} (trip {i}): screener {f.Players[screen.Slot]} handler {f.Players[0]} at {screen.T:0.0}; keys " + string.Join(" ", pnr.Tracks[screen.Slot].Select(k => $"{k.T:0.0}:({k.P.X:0},{k.P.Y:0})")));

            var motion = BuildSet(OffensiveSystem.Motion, i);
            var cut = Assert.Single(motion.Actions, x => x.Tag == "cut");
            double closest = Enumerable.Range(0, 60).Select(k => cut.T + k * 0.1).Min(t => motion.PositionOf(cut.Slot, t).DistanceTo(Rim));
            double setLength = (motion.Ball.FirstOrDefault(b => b.Mode == BallMode.Pass)?.T0 ?? motion.Length) - motion.Actions.First(x => x.Tag == motion.SetAction).T;
            if (setLength >= 4) Assert.True(closest < 9, $"{motion.SetAction}: the cutter came within {closest:0.0} ft of the rim");

            var post = BuildSet(OffensiveSystem.PostCentric, i);
            var up = Assert.Single(post.Actions, x => x.Tag == "post-up");
            Assert.True(post.PositionOf(up.Slot, up.T).DistanceTo(Rim) < 8.5, $"{post.SetAction}: the post-up");

            var iso = BuildSet(OffensiveSystem.Isolation, i, assisted: false);
            var clear = Assert.Single(iso.Actions, x => x.Tag == "clear-out");
            var g = iso.Sample(clear.T + 3.5);
            double nearest = Enumerable.Range(0, 5).Where(k => k != clear.Slot).Min(k => g.Players[k].DistanceTo(g.Players[clear.Slot]));
            Assert.True(nearest > 8, $"{iso.SetAction}: a team-mate {nearest:0.0} ft from the isolation");
        }
    }

    /// <summary>Review (run 284): the ball-handler's own unassisted shot after a short set has no pass to himself.</summary>
    [Fact]
    public void No_pass_from_a_man_to_himself()
    {
        var (h, a) = Teams();
        var hf = Five(h); var af = Five(a);
        foreach (var system in Enum.GetValues<OffensiveSystem>())
            for (double span = 3; span <= 14; span += 0.5)
                for (int i = 0; i < 6; i++)
                {
                    var ev = new List<PlayEvent> { new(1, 500, PlayKind.Shot, true, hf[0], null, ShotZone.AboveBreakThree, true, 3, 0) };
                    var start = hf.Concat(af).Select((p, k) => (p, k)).ToDictionary(x => x.p, x => new Spot(47 + (x.k < 5 ? -4 : 4), 10 + (x.k % 5) * 7));
                    var c = PossessionChoreographer.Build(new PossessionInput(i, 2026, ev, 500 + span / 0.6, 500, hf, af, start, 0, 0, true, "Home", "Away",
                        DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false) { HomeSystem = system });
                    Assert.DoesNotContain(c.Ball, b => b.Mode == BallMode.Pass && b.Holder >= 0 && b.Holder == b.To);
                }
    }

    [Fact]
    public void A_post_team_plays_through_the_block()
    {
        int entries = 0, n = 0;
        for (int i = 0; i < 12; i++)
        {
            var c = BuildSet(OffensiveSystem.PostCentric, i);
            var up = Assert.Single(c.Actions, x => x.Tag == "post-up");
            var first = c.Ball.FirstOrDefault(b => b.Mode == BallMode.Pass && b.Holder >= 0 && b.Holder < 5);
            n++;
            if (first != null && first.To == up.Slot) entries++;
            else _out.WriteLine($"{i} {c.SetAction} post {up.Slot} ball=[{string.Join(" ", c.Ball.Select(b => $"{b.Mode}:{b.Holder}->{b.To}@{b.T0:0.0}"))}]");
        }
        Assert.True(entries == n, $"{entries} of {n} trips' first pass went to the post");
    }

    [Fact]
    public void A_slow_side_walks_it_up_after_a_stop_and_a_fast_side_pushes_after_a_make()
    {
        // Run 557 (MV3): it depends on how soon the chance comes too (it was a rate and a hash): the same trips, the shot five and a half seconds away.
        PossessionInput Soon(PossessionStart how, double pace) => Input(OffensiveSystem.PickAndRoll, how: how, pace: pace) with { StartClock = 505.6 };
        var slow = PossessionChoreographer.Build(Soon(PossessionStart.AfterStop, 90));
        Assert.False(slow.Pushed);
        Assert.Contains(slow.Actions, x => x.Tag == "walk-up");
        Assert.DoesNotContain(slow.Actions, x => x.Tag == "lanes");
        Assert.DoesNotContain(slow.Lines, l => l.Text.Contains("push", StringComparison.OrdinalIgnoreCase));

        var normal = PossessionChoreographer.Build(Soon(PossessionStart.AfterStop, 99));
        Assert.True(normal.Pushed);

        var fast = PossessionChoreographer.Build(Soon(PossessionStart.AfterMake, 108));
        Assert.True(fast.Pushed);
        Assert.Contains(fast.Actions, x => x.Tag == "lanes");
        var plain = PossessionChoreographer.Build(Soon(PossessionStart.AfterMake, 99));
        Assert.False(plain.Pushed);
        Assert.False(PossessionChoreographer.Build(Input(OffensiveSystem.PickAndRoll, how: PossessionStart.AfterStop, pace: 108)).Pushed);   // a shot 16 s away isn't a break
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, 0)]
    [InlineData(40, 2)]
    [InlineData(50, 2)]
    [InlineData(65, 3)]
    [InlineData(70, 4)]
    [InlineData(100, 4)]
    public void The_glass_lever_sets_how_many_crash(int glass, int crashers)
    {
        Assert.Equal(crashers, PossessionChoreographer.Crashers(glass));
        var c = PossessionChoreographer.Build(Input(OffensiveSystem.Motion, glass: glass, made: false));
        Assert.Contains(c.Actions, x => x.Tag == $"crashers:{crashers}");
    }

    [Fact]
    public void Balanced_leans_on_the_fives_roles()
    {
        var posts = Enumerable.Repeat(Role.PostScorer, 2).Concat(Enumerable.Repeat(Role.GlueGuy, 3)).ToList();
        var shooters = new[] { Role.FloorGeneral, Role.SpotUpShooter, Role.ThreeAndD, Role.SpotUpShooter, Role.StretchBig };
        int Count(IReadOnlyList<Role> roles, OffensiveSystem s) => Enumerable.Range(0, 1000).Count(i => PossessionChoreographer.BalancedSet(roles, i / 1000.0) == s);
        Assert.True(Count(posts, OffensiveSystem.PostCentric) > Count(shooters, OffensiveSystem.PostCentric) * 2);
        Assert.True(Count(shooters, OffensiveSystem.PaceAndSpace) > Count(posts, OffensiveSystem.PaceAndSpace) * 2);
        // Every system keeps some weight.
        foreach (var s in Enum.GetValues<OffensiveSystem>().Where(s => s != OffensiveSystem.Balanced))
            Assert.True(Count(posts, s) > 0 && Count(shooters, s) > 0, s.ToString());
    }

    /// <summary>What a side's trips looked like over a game.</summary>
    public sealed record SideStats(int Trips, double OwnActionShare, double SetShare, double PassesPerTrip, double PushedAfterStop, double Spacing, int Variants)
    {
        public override string ToString() =>
            $"{Trips} trips; own system's actions {OwnActionShare:P0} of sets (a set in {SetShare:P0} of trips, {Variants} different); passes a trip {PassesPerTrip:0.00}; ran after a stop {PushedAfterStop:P0}; off-ball spacing at the shot {Spacing:0.0} ft from the rim";
    }

    /// <summary>A whole NBA game watched through the choreographer with each side's own tactic, the way the live page
    /// builds its input. Returns each side's stats and the engine's score (to compare with an unwatched game).</summary>
    public static (SideStats Home, SideStats Away, int Hs, int As) Watch(Action<Tactic> home, Action<Tactic> away, int seed, Action<Choreography>? sink = null)
    {
        var (h, a) = Teams(); home(h.Tactic); away(a.Tactic);
        var live = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0;
        var trips = new[] { new List<Choreography>(), new List<Choreography>() };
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
                HomeThrees = h.Tactic.ThreePointEmphasis, AwayThrees = a.Tactic.ThreePointEmphasis,
                HomeGlass = h.Tactic.CrashGlass, AwayGlass = a.Tactic.CrashGlass,
            };
            var c = PossessionChoreographer.Build(input);
            sink?.Invoke(c);
            // Review (run 284): every pass goes from one man to another.
            Assert.DoesNotContain(c.Ball, b => b.Mode == BallMode.Pass && b.Holder >= 0 && b.Holder == b.To);
            if (events.Any(e => e.Kind != PlayKind.PeriodEnd)) trips[c.HomeOffense ? 0 : 1].Add(c);
            spots = c.FinalSpots(); next = c.Next; ballWith = c.EndHolder;
        }
        SideStats Of(List<Choreography> cs, OffensiveSystem system)
        {
            var sets = cs.Where(c => c.SetAction != null).ToList();
            var own = system == OffensiveSystem.Balanced ? null : PossessionChoreographer.ActionsOf(system);
            int offBase(Choreography c) => c.HomeOffense ? 0 : 5;
            double passes = cs.Average(c => c.Ball.Count(b => b.Mode == BallMode.Pass && b.Holder >= offBase(c) && b.Holder < offBase(c) + 5 && b.To >= offBase(c) && b.To < offBase(c) + 5));
            var afterStop = cs.Where(c => c.Input.How == PossessionStart.AfterStop).ToList();
            var spacing = new List<double>();
            foreach (var c in cs)
            {
                var shot = c.Ball.FirstOrDefault(b => b.Mode == BallMode.Shot && !b.FreeThrow && b.Holder >= 0);
                if (shot == null) continue;
                var rim = new Spot(c.HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
                spacing.Add(Enumerable.Range(offBase(c), 5).Where(k => k != shot.Holder).Average(k => c.PositionOf(k, shot.T0).DistanceTo(rim)));
            }
            return new SideStats(cs.Count,
                sets.Count == 0 ? 0 : sets.Count(c => own == null ? PossessionChoreographer.ActionsOf(c.Set).Contains(c.SetAction!) : own.Contains(c.SetAction!)) / (double)sets.Count,
                sets.Count / (double)Math.Max(1, cs.Count), passes,
                afterStop.Count == 0 ? 0 : afterStop.Count(c => c.Pushed) / (double)afterStop.Count,
                spacing.Count == 0 ? 0 : spacing.Average(), sets.Select(c => c.SetAction).Distinct().Count());
        }
        return (Of(trips[0], h.Tactic.System), Of(trips[1], a.Tactic.System), r.Home.Points, r.Away.Points);
    }

    // K65 (run 354): the halftime read is off, so each side plays its own plan all game (a live game takes the read since then).
    private static void Runners(Tactic t) { t.Auto = false; t.HalftimeAdjust = false; t.System = OffensiveSystem.Motion; t.Pace = 108; t.ThreePointEmphasis = 80; t.CrashGlass = 25; }
    private static void Grinders(Tactic t) { t.Auto = false; t.HalftimeAdjust = false; t.System = OffensiveSystem.Isolation; t.Pace = 90; t.ThreePointEmphasis = 25; t.CrashGlass = 75; }

    /// <summary>The measure #1362 asks for: two sides with different tactics, one game. A fast, passing, three-hunting
    /// motion side against a slow isolation side that attacks the paint: each runs its own actions, and they differ in
    /// passes, running and spacing.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void Two_teams_with_different_tactics_look_different(int seed)
    {
        var (run, grind, hs, aws) = Watch(Runners, Grinders, seed);
        _out.WriteLine($"seed {seed}: motion, pace 108, threes 80: {run}");
        _out.WriteLine($"seed {seed}: isolation, pace 90, threes 25: {grind}");
        // Run 379 (#1678): a leaning, not a script: each side's own family runs about twice the league's share.
        Assert.True(run.OwnActionShare >= 0.15 && grind.OwnActionShare >= 0.12, $"own actions {run.OwnActionShare:P0} v {grind.OwnActionShare:P0}");
        Assert.True(run.Variants >= 3 && grind.Variants >= 3, "trips vary");
        // Run 389 (H394): the two rates below are read over three games (Rates_follow_the_plan): one game's ~40 stops a
        // side left seed 3 at 21% v 18% once more turnovers and offensive rebounds made other games of it.
        // Run 482 (H666): the passes too. With stretch bigs a single game's pass rates swing about ±0.15 a side (seed 3: 2.33 v
        // 2.40), so the comparison is read over twenty games in Rates_follow_the_plan.
        Assert.True(run.Spacing > grind.Spacing + 2, $"spacing {run.Spacing:0.0} v {grind.Spacing:0.0}");

        // Presentation only: the same game unwatched scores the same.
        var (h, a) = Teams(); Runners(h.Tactic); Grinders(a.Tactic);
        var plain = new GameSimulator().StartLive(h, a, Rules.Nba, (ulong)seed, new DateOnly(2026, 11, 5)); plain.Finish();
        Assert.Equal((plain.Result.Home.Points, plain.Result.Away.Points), (hs, aws));
    }

    /// <summary>Run 389: the pass and run rates of <see cref="Two_teams_with_different_tactics_look_different"/>, averaged
    /// over seeds 3, 7 and 11 (one game is about 40 stops a side). Run 482 (H666): over seeds 1-20. Once stretch bigs kept
    /// their threes, three games read 2.43 v 2.38 passes a trip while twenty read 2.57 v 2.40 (single games from 2.33 v 2.40
    /// to 2.77 v 2.20).</summary>
    [Fact]
    public void Rates_follow_the_plan()
    {
        var games = Enumerable.Range(1, 20).Select(sd => Watch(Runners, Grinders, sd)).ToList();
        double runPass = games.Average(g => g.Home.PassesPerTrip), grindPass = games.Average(g => g.Away.PassesPerTrip);
        double runPush = games.Average(g => g.Home.PushedAfterStop), grindPush = games.Average(g => g.Away.PushedAfterStop);
        _out.WriteLine($"passes {runPass:0.00} v {grindPass:0.00}; ran after a stop {runPush:P0} v {grindPush:P0}");
        // Run 379 (#1678; NBA.com 2025-26: 2.3–3.0 passes a possession by team): every side passes, motion the most.
        Assert.True(runPass > grindPass + 0.15, $"passes {runPass:0.00} v {grindPass:0.00}");
        // Run 379 (#1677): running is a rate by pace (about 40–55% at 104+, 10–20% at 94 or slower; after a stop includes steals).
        Assert.True(runPush > grindPush + 0.15 && grindPush < 0.25, $"ran after a stop {runPush:P0} v {grindPush:P0}");
        // Review (run 389): and the fast side really runs (pooled 36% on these seeds after H394; the target is 40-55%, open).
        Assert.True(runPush >= 0.30, $"a fast side ran after {runPush:P0} of stops");
    }

    [Fact]
    public void A_balanced_side_still_runs_real_actions()
    {
        var (home, away, _, _) = Watch(t => { t.Auto = false; t.HalftimeAdjust = false; t.System = OffensiveSystem.Balanced; }, t => { t.Auto = false; t.HalftimeAdjust = false; }, 5);
        _out.WriteLine($"balanced: {home}");
        Assert.True(home.OwnActionShare >= 0.99, "every set is one of its system's actions");
        Assert.True(home.Variants >= 8, $"{home.Variants} different actions");
    }
}
