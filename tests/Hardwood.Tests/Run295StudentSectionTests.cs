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

/// <summary>Run 295 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area A, slice A2: the student section). Plays
/// whole games the way the live page builds them (the scores, the timeouts said at the start of a trip) and lays each
/// possession's planned sounds end to end. Measured (K63): the longest stretch with no sound at all at 1×, and how many
/// kinds of sound a minute of real time carries at 8×; and the students' own cues.</summary>
public static class StudentSectionProbe
{
    public sealed record Stats(int Possessions, double LongestGap1x, int GapsOver6, double TypesPerMinute8x, int MinTypes8x,
        double OldTypesPerMinute8x, int Defence, int Student, int Distract, int Airballs, int AwayThreeMisses, int Timeouts, int FightHits,
        int ChantsOnHomeTrips, int StudentsWithoutStudents, int AwaySets, int AwaySetsClose, string Final, int StompsPastAWhistle)
    {
        public override string ToString() =>
            $"{Possessions} trips; 1×: longest gap {LongestGap1x:0.0} s, {GapsOver6} over 6 s; 8×: {TypesPerMinute8x:0.0} kinds a minute " +
            $"(fewest {MinTypes8x}; run 294's rules {OldTypesPerMinute8x:0.0}); students: {Defence} DE-FENSE, {Student} chants, {Distract} free-throw " +
            $"noises; {Airballs} airballs of {AwayThreeMisses} missed threes; {Timeouts} timeouts, {FightHits} band hits; " +
            $"{ChantsOnHomeTrips} chants on home trips; {StudentsWithoutStudents} student cues with the students off; " +
            $"visitors' half-court trips {AwaySets} ({AwaySetsClose} within {Reactions.ChantMargin}); final {Final}";
    }

    /// <summary>Run 294's 4×/8× rule, to measure against.</summary>
    private static bool OldBig(Cue k) => k is Cue.BigCheer or Cue.Erupt or Cue.Buzzer or Cue.Drumline or Cue.FightSong;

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
        int awaySets = 0, awayClose = 0, pastWhistle = 0;
        int index = 0, defence = 0, student = 0, distract = 0, airballs = 0, threeMisses = 0, timeouts = 0, hits = 0, homeChants = 0, leaked = 0;
        double clock = 0;
        var all = new List<(double T, Cue K)>();
        var old = new List<(double T, Cue K)>();
        var run = new BandRun();
        while (!live.Complete)
        {
            int before = r.Plays.Count; double elapsed = r.Elapsed;
            int hs = live.HomeScore, aws = live.AwayScore, tBefore = r.Timeouts.Count, mBefore = r.MediaTimeouts.Count;
            live.Step();
            var events = r.Plays.Skip(before).ToList();
            double duration = Math.Max(0, r.Elapsed - elapsed);
            double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
            var notes = r.MediaTimeouts.Skip(mBefore).Select(LiveGameViewModel.MediaLine)
                .Concat(r.Timeouts.Skip(tBefore).Select(t => LiveGameViewModel.TimeoutLine(t.Home ? "Home" : "Away", t))).ToList();
            var input = new PossessionInput(index++, r.Seed, events, end + duration, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(), spots,
                hs, aws, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, next, r.Periods, false)
            {
                HomeSystem = h.Tactic.System, AwaySystem = a.Tactic.System,
                RoleOf = p => (h.Roster.Contains(p) ? h : a).Tactic.RoleOf(p),
                EnergyOf = live.EnergyOf, BallWith = ballWith,
                HomePace = h.Tactic.Pace, AwayPace = a.Tactic.Pace,
                StartVelocity = vel, Notes = notes,
            };
            var c = PossessionChoreographer.Build(input);
            var cues = Reactions.Plan(c, students: true).Concat(Reactions.Court(c, band: true)).Concat(Reactions.Band(c, run)).ToList();
            foreach (var q in cues.Where(q => q.Kind != Cue.Hush)) all.Add((clock + q.T, q.Kind));
            foreach (var q in Reactions.Plan(c).Concat(Reactions.Court(c, band: true)).Where(q => !c.Airballs.Any() || q.Kind != Cue.Oh)) old.Add((clock + q.T, q.Kind));
            leaked += Reactions.Plan(c).Count(q => CrowdMixer.IsStudents(q.Kind));
            defence += cues.Count(q => q.Kind == Cue.Defence);
            // The stomp's hush comes no later than the trip's first whistle.
            if (cues.Any(q => q.Kind == Cue.Defence) && c.Moments.FirstOrDefault(m => m.E.Kind is PlayKind.Foul or PlayKind.FreeThrow) is { E: not null } w
                && cues.Single(q => q.Kind == Cue.Hush).T > w.T + 1e-9) pastWhistle++;
            if (c.HomeOffense) homeChants += cues.Count(q => q.Kind == Cue.Defence);
            student += cues.Count(q => q.Kind == Cue.Student);
            distract += cues.Count(q => q.Kind == Cue.Distract);
            airballs += c.Airballs.Count;
            threeMisses += events.Count(e => e.Kind == PlayKind.Shot && !e.Made && !e.Blocked && e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree);
            if (Reactions.TimeoutAtStart(input)) timeouts++;
            hits += cues.Count(q => q.Kind == Cue.FightHit);
            if (!c.HomeOffense && c.SetAction != null && c.DefenceUntil - c.Actions.Where(x => x.Tag == c.SetAction).Select(x => x.T).DefaultIfEmpty(1e9).First() >= Reactions.ChantMinWindow)
            { awaySets++; if (Math.Abs(hs - aws) <= Reactions.ChantMargin) awayClose++; }
            clock += c.Length;
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
        }
        // 1×: every planned sound (the groan is the bed's dip, still a sound) laid end to end.
        var ts = all.Select(x => x.T).Append(0).Append(clock).OrderBy(x => x).ToList();
        var gaps = ts.Zip(ts.Skip(1), (x, y) => y - x).ToList();
        // 8×: what plays at that speed, by minute of real time (the game's screen time / 8).
        static (double Mean, int Min) Kinds(List<(double T, Cue K)> cs, Func<Cue, bool> plays, double length)
        {
            int minutes = (int)(length / 8 / 60);
            if (minutes == 0) return (0, 0);
            var per = Enumerable.Range(0, minutes).Select(m => cs.Where(x => plays(x.K) && x.T / 8 >= m * 60 && x.T / 8 < (m + 1) * 60).Select(x => x.K).Distinct().Count()).ToList();
            return (per.Average(), per.Min());
        }
        var now = Kinds(all, k => Reactions.Plays(new SoundCue(0, k), 8, false), clock);
        var was = Kinds(old, OldBig, clock);
        return new Stats(index, gaps.Max(), gaps.Count(g => g > 6), now.Mean, now.Min, was.Mean, defence, student, distract, airballs, threeMisses,
            timeouts, hits, homeChants, leaked, awaySets, awayClose, $"{live.HomeScore}-{live.AwayScore}", pastWhistle);
    }
}

public sealed class Run295StudentSectionTests
{
    private readonly ITestOutputHelper _out;
    public Run295StudentSectionTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(3)]
    [InlineData(31)]
    public void A_college_game_has_a_student_section_and_never_goes_quiet(int seed)
    {
        var s = StudentSectionProbe.Play(seed, Rules.College);
        _out.WriteLine($"college seed {seed}: {s}");
        // K63: no stretch over 6 s without a sound at 1×; at least 3 kinds of sound in every minute at 8×.
        Assert.Equal(0, s.GapsOver6);
        Assert.True(s.MinTypes8x >= 3, $"fewest kinds in a minute at 8×: {s.MinTypes8x}");
        // The students chant on the visitors' trips only, never through a foul trip's whistle, and only when the student
        // section is there.
        Assert.Equal(0, s.StompsPastAWhistle);
        Assert.InRange(s.Defence, 8, 60);
        Assert.Equal(0, s.ChantsOnHomeTrips);
        Assert.Equal(0, s.StudentsWithoutStudents);
        Assert.True(s.Distract > 0, "no free-throw noise");
        // Timeouts bring a cheer and the band.
        Assert.True(s.Timeouts > 0);
        Assert.True(s.FightHits >= s.Timeouts);
        // Airballs are rare (a few per cent of missed threes).
        Assert.InRange((double)s.Airballs / Math.Max(1, s.AwayThreeMisses), 0, 0.12);
    }

    [Fact]
    public void An_airball_is_drawn_short_and_touches_nothing()
    {
        // Over many games' missed threes, a few per cent are airballs; each lands short of the rim, sounds no rim or net,
        // its rebound comes off the floor there, and the call says so.
        int found = 0, misses = 0;
        for (int seed = 1; seed <= 6 && found < 6; seed++)
        {
            var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
            var h = l.Teams[seed]; var a = l.Teams[seed + 1];
            var live = new GameSimulator().StartLive(h, a, Rules.College, (ulong)(seed * 101), new DateOnly(2026, 11, 5));
            var r = live.Result;
            int index = 0;
            while (!live.Complete)
            {
                int before = r.Plays.Count; double elapsed = r.Elapsed;
                int hs = live.HomeScore, aws = live.AwayScore;
                live.Step();
                var events = r.Plays.Skip(before).ToList();
                double end = events.Count > 0 && events[^1].Kind == PlayKind.PeriodEnd ? events[^1].Clock : live.Clock;
                var input = new PossessionInput(index++, r.Seed, events, end + Math.Max(0, r.Elapsed - elapsed), end, live.HomeOnCourt.ToList(),
                    live.AwayOnCourt.ToList(), null, hs, aws, true, "Home", "Away", h.Tactic.Scheme, a.Tactic.Scheme, PossessionStart.DeadBall, r.Periods, false);
                var c = PossessionChoreographer.Build(input);
                misses += events.Count(e => e.Kind == PlayKind.Shot && !e.Made && !e.Blocked && e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree);
                foreach (var e in c.Airballs)
                {
                    found++;
                    var (t, _) = c.Moments.Single(m => ReferenceEquals(m.E, e));
                    var shot = c.Ball.Single(b => b.Mode == BallMode.Shot && Math.Abs(b.T1 - t) < 1e-6);
                    double rimX = shot.Dest.X < 47 ? PossessionChoreographer.RimLeft : PossessionChoreographer.RimRight;
                    double d = shot.Dest.DistanceTo(new Spot(rimX, 25));
                    Assert.InRange(d, 2, 4);
                    // The rebound starts where it landed.
                    Assert.Contains(c.Ball, b => b.Mode == BallMode.Loose && Math.Abs(b.T0 - t) < 1e-6 && b.From.DistanceTo(shot.Dest) < 1e-6);
                    var near = Reactions.Court(c, band: true).Where(q => q.T >= t - 0.2 && q.T <= t + 0.3).Select(q => q.Kind).ToList();
                    Assert.DoesNotContain(near, k => k is Cue.Rim or Cue.RimIn or Cue.BackIron or Cue.Backboard or Cue.Swish);
                    Assert.Contains(Cue.Bounce, near);
                    Assert.Contains(c.Lines, x => x.Text.StartsWith("AIRBALL!") && Math.Abs(x.T - t) < 1e-6);
                    var plan = Reactions.Plan(c, students: true);
                    if (e.Home) Assert.DoesNotContain(plan, q => q.Kind == Cue.Student && Math.Abs(q.T - t - 0.6) < 1e-6);
                    else
                    {
                        Assert.Contains(plan, q => q.Kind == Cue.Oh && Math.Abs(q.T - t) < 1e-6);
                        Assert.Contains(plan, q => q.Kind == Cue.Student && Math.Abs(q.T - t - 0.6) < 1e-6);
                        Assert.DoesNotContain(Reactions.Plan(c), q => q.Kind == Cue.Student);
                    }
                }
            }
        }
        _out.WriteLine($"{found} airballs in {misses} missed threes");
        Assert.True(found >= 2, $"only {found} airballs");
        Assert.InRange((double)found / misses, 0.01, 0.08);
    }

    [Fact]
    public void The_pros_have_no_student_section()
    {
        var s = StudentSectionProbe.Play(7, Rules.Nba);
        _out.WriteLine($"nba seed 7 (students forced on in the probe): {s}");
        // The probe forces the students on; the live page passes them only for a college home side (HasBand), and with
        // them off Plan has none.
        Assert.Equal(0, s.StudentsWithoutStudents);
    }

    private static Stream? StandIn(string file)
    {
        var p = Path.Combine(AppContext.BaseDirectory, "AudioFixtures", file);
        return File.Exists(p) ? File.OpenRead(p) : null;
    }

    private static void Run(CrowdMixer mix, double seconds)
    {
        var buf = new float[1024];
        for (int n = (int)(seconds * Synth.Rate * 2 / buf.Length); n > 0; n--) mix.Read(buf, 0, buf.Length);
    }

    [Fact]
    public void The_student_section_sings_one_thing_at_a_time_and_the_stomp_stops_with_the_trip()
    {
        using var mix = new CrowdMixer(StandIn);
        Assert.True(mix.HasPack);
        mix.Play(Cue.Defence, 0.8);
        Assert.Equal(1, mix.Voices);
        // A second stomp is part of the first.
        mix.Play(Cue.Defence, 0.8);
        Assert.Equal(1, mix.Voices);
        // Review: the free-throw noise takes over from the stomp (the trip went to the line).
        mix.Play(Cue.Distract, 0.7);
        Run(mix, CrowdMixer.CrossFade + 0.05);
        Assert.Equal(1, mix.Voices);
        // The stomp waits while a chant is fresh, and takes over once it has had its StudentHold.
        mix.StopReactions(); Run(mix, 0.2);
        mix.Play(Cue.Student, 0.8);
        Run(mix, 0.5);
        mix.Play(Cue.Defence, 0.8);
        Assert.Equal(1, mix.Voices);
        Run(mix, CrowdMixer.StudentHold);
        mix.Play(Cue.Defence, 0.8);
        Run(mix, CrowdMixer.CrossFade + 0.05);
        Assert.Equal(1, mix.Voices);
        Run(mix, 0.2);
        mix.Play(Cue.Student, 0.8);
        Run(mix, CrowdMixer.CrossFade + 0.05);
        Assert.Equal(1, mix.Voices);
        // A second chant inside the first one's opening is part of it.
        mix.Play(Cue.Student, 0.8);
        Assert.Equal(1, mix.Voices);
        mix.StopReactions(); Run(mix, 0.2);
        Assert.Equal(0, mix.Voices);
        // The visitors' trip ends: the stomp fades out.
        mix.Play(Cue.Defence, 0.8);
        Run(mix, 1);
        mix.Play(Cue.Hush, 1);
        Run(mix, CrowdMixer.HushFade + 0.05);
        Assert.Equal(0, mix.Voices);
    }

    [Fact]
    public void A_timeout_brings_the_students_and_the_band()
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[2]; var a = l.Teams[3];
        var hf = h.Roster.Take(5).ToList(); var af = a.Roster.Take(5).ToList();
        var ev = new List<PlayEvent> { new(1, 600, PlayKind.Shot, true, hf[0], null, ShotZone.LongMid, true, 12, 10) };
        PossessionInput In(params string[] notes) => new(5, 9, ev, 620, 600, hf, af, null, 10, 10, true, "H", "A",
            DefensiveScheme.Man, DefensiveScheme.Man, PossessionStart.DeadBall, 2, false) { Notes = notes };
        var withTimeout = PossessionChoreographer.Build(In(LiveGameViewModel.MediaLine(new MediaTimeoutCall(1, 700, 720, 10, 10))));
        Assert.Contains(Reactions.Plan(withTimeout, students: true), q => q.Kind == Cue.Student && q.T < 1);
        Assert.Contains(Reactions.Court(withTimeout, band: true), q => q.Kind == Cue.FightHit);
        Assert.DoesNotContain(Reactions.Court(withTimeout, band: false), q => q.Kind == Cue.FightHit);
        Assert.DoesNotContain(Reactions.Plan(withTimeout), q => q.Kind == Cue.Student);
        var plain = PossessionChoreographer.Build(In());
        Assert.DoesNotContain(Reactions.Plan(plain, students: true), q => q.Kind == Cue.Student);
        Assert.DoesNotContain(Reactions.Court(plain, band: true), q => q.Kind == Cue.FightHit);
    }
}
