using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Audio;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 293 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area A, slice A1: the court's own sounds). Plays
/// whole games the way the live page builds them and lays each possession's planned court sounds end to end at 1×.
/// Measured: the longest stretch of live ball with no court sound (a dribble, a squeak, the rim, the glass, the net or a
/// whistle), how many stretches run past 3 s, and whether each shot's sound agrees with the engine's result.</summary>
public static class CourtSoundProbe
{
    public sealed record Stats(double LiveMinutes, int GapsOver3, double LongestGap, double GapP95, double CourtPerMinute, int Shots, int Disagree,
        int Squeaks, int Makes, int RimIns, int Banks, int Misses, int BackIrons)
    {
        public override string ToString() =>
            $"{LiveMinutes:0.0} min of live ball: {GapsOver3} gaps over 3 s with no court sound, longest {LongestGap:0.0} s, p95 {GapP95:0.00} s; " +
            $"{CourtPerMinute:0} court sounds a minute; {Squeaks} squeaks; {Shots} shots, {Disagree} disagree with the result; " +
            $"makes {Makes} ({RimIns} in off the rim, {Banks} off the glass); misses {Misses} ({BackIrons} back iron)";
    }

    /// <summary>The court's sounds (the crowd and the band aren't).</summary>
    public static bool IsCourtSound(Cue k) => CrowdMixer.IsCourt(k) || k == Cue.Whistle;

    public static Action<string>? Debug;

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
        int index = 0;
        double clock = 0;
        var liveSpans = new List<(double A, double B)>();
        var sounds = new List<double>();
        int shots = 0, disagree = 0, squeaks = 0, makes = 0, rimIns = 0, banks = 0, misses = 0, backIrons = 0;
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
                StartVelocity = vel,
            };
            var c = PossessionChoreographer.Build(input);
            var cues = Reactions.Court(c, band: false).Concat(Reactions.Plan(c)).Where(q => IsCourtSound(q.Kind)).ToList();
            foreach (var q in cues) sounds.Add(clock + q.T);
            squeaks += cues.Count(q => q.Kind == Cue.Squeak);
            // The ball is live while it's held, passed, shot or loose, but not on a free-throw trip.
            // A period's end (the buzzer) ends live ball for the rest of the trip.
            double over = c.Moments.Where(m => m.E.Kind == PlayKind.PeriodEnd).Select(m => m.T).DefaultIfEmpty(double.MaxValue).First();
            // Run 566: nor on the walk to the line before it.
            bool ToTheLine(BallSegment b) => c.Actions.Any(x => x.Tag == "line-up" && b.T0 >= x.T - 0.01 && b.T0 < c.Ball.First(q => q.FreeThrow && q.T0 > x.T).T0);
            foreach (var b in c.Ball.Where(b => !b.FreeThrow && !ToTheLine(b) && b.T1 > b.T0 && b.T0 < over)) liveSpans.Add((clock + b.T0, clock + Math.Min(b.T1, over)));
            if (Debug != null)
            {
                var ts = cues.Select(q => q.T).Append(0).Append(c.Length).OrderBy(x => x).ToList();
                for (int i = 1; i < ts.Count; i++)
                    if (ts[i] - ts[i - 1] > 3)
                    {
                        double m0 = ts[i - 1], m1 = ts[i];
                        var segs = c.Ball.Where(b => b.T1 > m0 && b.T0 < m1).Select(b => $"{b.Mode}{(b.FreeThrow ? "FT" : "")}[{b.T0:0.0}-{b.T1:0.0} h{b.Holder} @{c.PositionOf(Math.Max(0, b.Holder), (b.T0 + b.T1) / 2).X:0}]");
                        Debug($"poss {input.Index} {input.How} len {c.Length:0.0} gap {m0:0.0}-{m1:0.0}: {string.Join(" ", segs)} | {string.Join(",", c.Moments.Select(m => $"{m.T:0.0}{m.E.Kind}"))}");
                    }
            }
            // Each shot's sound agrees with its result: a make ends in the net (the slam, the glass finish or the swish) at
            // the moment it lands; a miss never sounds the net; a block sounds no rim at all.
            foreach (var (t, e) in c.Moments.Where(m => m.E.Kind == PlayKind.Shot))
            {
                shots++;
                var near = cues.Where(q => q.T >= t - 0.2 && q.T <= t + 0.3).Select(q => q.Kind).ToList();
                bool net = near.Any(k => k is Cue.Swish or Cue.Finish or Cue.Slam);
                bool iron = near.Any(k => k is Cue.Rim or Cue.Backboard or Cue.BackIron or Cue.RimIn);
                // Run 295: an airball touches nothing (no rim, no net).
                bool ok = e.Blocked || c.Airballs.Contains(e) ? !net && !iron : e.Made ? cues.Any(q => Math.Abs(q.T - t) < 1e-6 && q.Kind is Cue.Swish or Cue.Finish or Cue.Slam)
                    : !net && iron;
                if (!ok) disagree++;
                if (e.Made && !e.Blocked) { makes++; if (near.Contains(Cue.RimIn)) rimIns++; if (near.Contains(Cue.Backboard)) banks++; }
                if (!e.Made && !e.Blocked) { misses++; if (near.Contains(Cue.BackIron)) backIrons++; }
            }
            clock += c.Length;
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
        }
        // Merge the live spans and walk the sounds through them.
        var merged = new List<(double A, double B)>();
        foreach (var s in liveSpans.OrderBy(s => s.A))
            if (merged.Count > 0 && s.A <= merged[^1].B + 0.05) merged[^1] = (merged[^1].A, Math.Max(merged[^1].B, s.B));
            else merged.Add(s);
        sounds.Sort();
        var gaps = new List<double>();
        foreach (var (sa, sb) in merged)
        {
            double last = sa;
            foreach (var t in sounds.Where(t => t > sa && t < sb)) { gaps.Add(t - last); last = t; }
            gaps.Add(sb - last);
        }
        gaps.Sort();
        double liveMin = merged.Sum(m => m.B - m.A) / 60;
        return new Stats(liveMin, gaps.Count(g => g > 3), gaps.Count == 0 ? 0 : gaps[^1], gaps.Count == 0 ? 0 : gaps[(int)(0.95 * (gaps.Count - 1))],
            sounds.Count / Math.Max(1e-9, clock / 60), shots, disagree, squeaks, makes, rimIns, banks, misses, backIrons);
    }
}

public sealed class Run293CourtSoundTests
{
    private readonly ITestOutputHelper _out;
    public Run293CourtSoundTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(3, "college")]
    [InlineData(7, "nba")]
    public void The_court_is_never_silent_for_long_and_every_shot_sounds_like_its_result(int seed, string league)
    {
        if (Environment.GetEnvironmentVariable("HW_SOUND_DEBUG") == "1") CourtSoundProbe.Debug = _out.WriteLine;
        var s = CourtSoundProbe.Play(seed, league == "college" ? Rules.College : Rules.Nba);
        CourtSoundProbe.Debug = null;
        _out.WriteLine($"{league} seed {seed}: {s}");
        Assert.Equal(0, s.Disagree);
        // Run 559: the bounces heard are the ones drawn, so three quick passes and nobody dribbling can be 3.5 s (1 in a game).
        Assert.True(s.GapsOver3 <= 2, $"{s.GapsOver3} gaps over 3 s");
        Assert.True(s.LongestGap <= 4, $"longest gap {s.LongestGap:0.0} s");
        // The makes and misses vary: some rattle in, some come off the back iron; the swish is still the common one.
        Assert.InRange((double)s.RimIns / s.Makes, 0.05, 0.35);
        Assert.InRange((double)s.BackIrons / s.Misses, 0.1, 0.5);
        Assert.True(s.Squeaks > 100, $"{s.Squeaks} squeaks");
    }

    [Fact]
    public void The_picks_are_the_presentations_own_and_the_whistles_vary()
    {
        // The pick is a pure hash of the game's seed, the possession and the moment: the same every time, spread over [0, 1).
        var input = new PossessionInput(12, 99, Array.Empty<PlayEvent>(), 600, 590, new List<Player>(), new List<Player>(), null,
            0, 0, true, "H", "A", default, default, PossessionStart.PeriodStart, 4, false);
        var picks = Enumerable.Range(0, 2000).Select(i => Reactions.Pick(input, i)).ToList();
        Assert.Equal(picks, Enumerable.Range(0, 2000).Select(i => Reactions.Pick(input, i)));
        Assert.All(picks, u => Assert.InRange(u, 0, 0.999999));
        Assert.InRange(picks.Average(), 0.45, 0.55);
        Assert.InRange(picks.Count(u => u < 0.25), 430, 570);

        // Four whistles, each a pea whistle of its own length.
        var w = Synth.Whistles();
        Assert.Equal(4, w.Length);
        var lengths = w.Select(x => Math.Round(x.Length / 2.0 / Synth.Rate, 2)).ToList();
        _out.WriteLine(string.Join(", ", lengths));
        Assert.Equal(4, lengths.Distinct().Count());
        Assert.All(lengths, s => Assert.InRange(s, 0.25, 0.7));
        Assert.All(w, x => Assert.True(x.Max(Math.Abs) < 0.5));

        // The rim-in plays lighter and higher, the back iron heavier and lower, from the rim's clips.
        Assert.True(CrowdMixer.BaseRate(Cue.RimIn) > 1 && CrowdMixer.BaseRate(Cue.BackIron) < 1);
        Assert.True(CrowdMixer.Level(Cue.RimIn) < CrowdMixer.Level(Cue.Rim) && CrowdMixer.Level(Cue.BackIron) > CrowdMixer.Level(Cue.Rim));
        Assert.True(CrowdMixer.IsCourt(Cue.RimIn) && CrowdMixer.IsCourt(Cue.BackIron));
    }
}
