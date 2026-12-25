using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Audio;
using Hardwood.Desktop.ViewModels;
using Cue = Hardwood.Desktop.Audio.Cue;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 303 (Danny's note `danny-playtest-dec3-v0287`, B: "need whistles to be consistent. out of bounds, fouls,
/// time outs, end of halfs/quarters, etc."). Plays whole games the way the live page builds them (the timeouts said at
/// the start of a trip) and counts the stoppages from the engine's own records, independently of
/// <see cref="Reactions.Stoppages"/>: every foul, dead-ball turnover and period end in the play log, every timeout and
/// media timeout the engine took, every miss nobody rebounded that ended a trip (the engine's team rebound), and every
/// substitution at a dead ball. Measured: the share of them with a planned whistle (now and under run 302's rule, which
/// whistled fouls and turnovers only).</summary>
public static class WhistleProbe
{
    public sealed record Stats(int Stoppages, int Whistled, int WhistledBefore, int Fouls, int Turnovers, int OutOfBounds, int Timeouts,
        int Subs, int PeriodEnds, int Whistles, int StrayWhistles, string Final)
    {
        public double Share => Stoppages == 0 ? 1 : Whistled / (double)Stoppages;
        public double ShareBefore => Stoppages == 0 ? 1 : WhistledBefore / (double)Stoppages;
        public override string ToString() =>
            $"{Stoppages} stoppages ({Fouls} fouls, {Turnovers} dead-ball turnovers, {OutOfBounds} out of bounds, {Timeouts} timeouts, " +
            $"{Subs} dead-ball subs, {PeriodEnds} period ends): whistled {Whistled} ({Share:P0}; run 302's rule {WhistledBefore}, {ShareBefore:P0}); " +
            $"{Whistles} whistles, {StrayWhistles} with no stoppage; final {Final}";
    }

    public static Stats Play(int seed, Rules rules)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        var live = new GameSimulator().StartLive(h, a, rules, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        IReadOnlyDictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0, stoppages = 0, whistled = 0, before302 = 0, fouls = 0, tos = 0, oob = 0, timeouts = 0, subs = 0, ends = 0, whistles = 0, stray = 0;
        while (!live.Complete)
        {
            int before = r.Plays.Count, tBefore = r.Timeouts.Count, mBefore = r.MediaTimeouts.Count;
            double elapsed = r.Elapsed;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double duration = Math.Max(0, r.Elapsed - elapsed);
            double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var notes = r.MediaTimeouts.Skip(mBefore).Select(LiveGameViewModel.MediaLine)
                .Concat(r.Timeouts.Skip(tBefore).Select(t => LiveGameViewModel.TimeoutLine(t.Home ? "Home" : "Away", t))).ToList();
            var input = new PossessionInput(index++, r.Seed, events, end + duration, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                0, 0, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
                StartVelocity = vel, Notes = notes,
            };
            var c = PossessionChoreographer.Build(input);
            var w = Reactions.Plan(c).Where(q => q.Kind == Cue.Whistle).Select(q => q.T).ToList();
            whistles += w.Count;
            // The stoppages, from the engine's records and the trip's own start.
            var stops = new List<(double T, bool Before)>();
            foreach (var (t, e) in c.Moments)
            {
                if (e.Kind == PlayKind.Foul) { fouls++; stops.Add((t, true)); }
                else if (e.Kind == PlayKind.Turnover) { tos++; stops.Add((t, true)); }
                else if (e.Kind == PlayKind.PeriodEnd) { ends++; stops.Add((Reactions.EndWhistle(c, t) - Reactions.HornWhistleAfter, false)); }
            }
            bool timeoutHere = r.Timeouts.Count > tBefore || r.MediaTimeouts.Count > mBefore;
            if (timeoutHere) { timeouts++; stops.Add((0, false)); }
            if (next is PossessionStart.DeadBall or PossessionStart.AfterMake && c.Leaving.Count > 0) { subs++; stops.Add((0, false)); }
            // A trip whose last play is a miss nobody rebounded (not a buzzer-beater's miss: the horn follows).
            if (events.Count > 0 && events[^1] is { Made: false } last && last.Kind is PlayKind.Shot or PlayKind.FreeThrow)
            {
                Assert.Single(c.OutOfBounds);
                oob++;
                stops.Add((c.OutOfBounds[0], false));
            }
            else Assert.Empty(c.OutOfBounds);
            foreach (var (t, wasBefore) in stops)
            {
                stoppages++;
                // Its whistle: from the moment it shows to just after (a horn's whistle follows the horn; one blast covers a
                // timeout and the subs made in it).
                if (w.Any(x => x >= t - 1e-9 && x <= t + Reactions.HornWhistleAfter + Reactions.WhistleMerge)) whistled++;
                if (wasBefore) before302++;
            }
            stray += w.Count(x => !stops.Any(s => x >= s.T - 1e-9 && x <= s.T + Reactions.HornWhistleAfter + Reactions.WhistleMerge));
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
        }
        return new Stats(stoppages, whistled, before302, fouls, tos, oob, timeouts, subs, ends, whistles, stray, $"{live.HomeScore}-{live.AwayScore}");
    }
}

public sealed class Run303WhistleTests
{
    private readonly ITestOutputHelper _out;
    public Run303WhistleTests(ITestOutputHelper output) => _out = output;

    public static IEnumerable<object[]> Games() => new[]
    {
        // Run 351: college seed 3 → 13 (college benches now run systems; seed 3's game had no out of bounds).
        new object[] { "NBA", 3 }, new object[] { "NBA", 31 }, new object[] { "College", 13 }, new object[] { "College", 31 }, new object[] { "FIBA", 9 },
    };

    private static Rules RulesOf(string name) => name switch { "College" => Rules.College, "FIBA" => Rules.Fiba, _ => Rules.Nba };

    [Fact]
    public void Timeouts_are_whistled_across_the_games()
    {
        int timeouts = 0;
        foreach (var row in Games()) { var g = WhistleProbe.Play((int)row[1], RulesOf((string)row[0])); timeouts += g.Timeouts; Assert.Equal(g.Stoppages, g.Whistled); }
        Assert.True(timeouts > 0);
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Every_stoppage_has_a_whistle(string league, int seed)
    {
        var s = WhistleProbe.Play(seed, RulesOf(league));
        _out.WriteLine($"{league} seed {seed}: {s}");
        Assert.Equal(s.Stoppages, s.Whistled);
        Assert.Equal(0, s.StrayWhistles);
        // Every kind Danny named turns up in a whole game. Run 389 (H394): timeouts are checked over the set below (NBA seed
        // 31 is now a game neither bench stopped: 105-124, no run long enough to call one).
        Assert.True(s.Fouls > 0 && s.OutOfBounds > 0 && s.PeriodEnds > 0, s.ToString());
    }

    [Fact]
    public void A_miss_nobody_rebounds_goes_out_of_bounds_and_the_other_side_has_it()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var hf = l.Teams[0].Roster.Take(5).ToList(); var af = l.Teams[1].Roster.Take(5).ToList();
        var miss = new PlayEvent(1, 600, PlayKind.Shot, true, hf[0], null, ShotZone.AboveBreakThree, false, 10, 10);
        var c = PossessionChoreographer.Build(new PossessionInput(4, 7, new List<PlayEvent> { miss }, 620, 600, hf, af, null, 10, 10, true, "Home", "Away",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false));
        var t = Assert.Single(c.OutOfBounds);
        // The ball ends over a line, the bar says whose ball it is, the whistle goes as it crosses, and the next trip is an inbound.
        var last = c.Ball[^1];
        Assert.Equal(BallMode.Loose, last.Mode);
        Assert.True(last.Dest.X <= 0.5 || last.Dest.X >= 93.5 || last.Dest.Y <= 0.5 || last.Dest.Y >= 49.5, $"{last.Dest}");
        // The miss's call stays up for its hold first (review).
        var line = Assert.Single(c.Lines, x => x.Text == "Out of bounds. Away ball");
        Assert.True(line.T >= t - 1e-9 && line.T - c.Lines.Where(x => x.T < line.T).Max(x => x.T) >= PossessionChoreographer.ResultHold - 1e-9, $"{line.T}");
        Assert.Contains(Reactions.Plan(c), q => q.Kind == Cue.Whistle && Math.Abs(q.T - t) < 1e-9);
        Assert.Equal(PossessionStart.DeadBall, c.Next);
        Assert.True(c.Length >= t);
        // A rebounded miss is live: no whistle.
        var reb = new PlayEvent(1, 598, PlayKind.DefensiveRebound, false, af[4], null, ShotZone.Rim, false, 10, 10);
        var live = PossessionChoreographer.Build(new PossessionInput(4, 7, new List<PlayEvent> { miss, reb }, 620, 598, hf, af, null, 10, 10, true, "Home", "Away",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false));
        Assert.Empty(live.OutOfBounds);
        Assert.DoesNotContain(Reactions.Plan(live), q => q.Kind == Cue.Whistle);
    }

    [Fact]
    public void A_period_end_has_the_horn_then_the_whistle()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var hf = l.Teams[0].Roster.Take(5).ToList(); var af = l.Teams[1].Roster.Take(5).ToList();
        var endQ = new PlayEvent(1, 0, PlayKind.PeriodEnd, true, null, null, ShotZone.Rim, false, 20, 18);
        var c = PossessionChoreographer.Build(new PossessionInput(30, 7, new List<PlayEvent> { endQ }, 5, 0, hf, af, null, 20, 18, true, "Home", "Away",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 4, false));
        var cues = Reactions.Plan(c);
        double horn = cues.Single(q => q.Kind == Cue.Buzzer).T;
        double whistle = cues.Single(q => q.Kind == Cue.Whistle).T;
        Assert.Equal(horn + Reactions.HornWhistleAfter, whistle, 6);
    }

    [Fact]
    public void The_whistle_is_never_the_voice_that_gives_way()
    {
        using var mix = new CrowdMixer(_ => null) { Volume = 1 };
        mix.SetBed(new BedLevels(0, 0));
        var buf = new float[4410 * 2];
        mix.Play(Cue.Whistle, 1);
        // A busy moment: more sounds than the mixer has voices (the fans' whistles are the files a test build has).
        for (int i = 0; i < 12; i++) mix.Play(Cue.FanWhistle, 1, 0.3);
        mix.Read(buf, 0, buf.Length);
        Assert.Equal(1, mix.OfficialVoices);
        Assert.True(mix.Voices <= CrowdMixer.MaxVoices, $"{mix.Voices}");
    }
}
