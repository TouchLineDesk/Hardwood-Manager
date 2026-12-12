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

/// <summary>Run 296 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, area A, slice A3; `claude/band-intake-2026-12-02.md`):
/// Danny's private band folder. Files are found by name prefix, each game takes them in its own order with no repeat,
/// the next one is decoded ahead, the live game tags the band's moments (the tip, a timeout, a run's sting, halftime, a
/// home win), and the mixer plays a private tune as the band (one at a time), fading it under the play after its hold or
/// when play resumes. No test needs Danny's files: they're stand-in tones written to a temp folder. With the folder empty
/// the game asks for exactly the cues it asked for before.</summary>
[Collection(SharedUiState.Name)]
public class Run296BandFolderTests
{
    private readonly ITestOutputHelper _out;
    public Run296BandFolderTests(ITestOutputHelper output) => _out = output;

    private static void Tone(string path, double seconds, double hz = 440)
    {
        using var w = new NAudio.Wave.WaveFileWriter(path, new NAudio.Wave.WaveFormat(22050, 16, 1));
        for (int i = 0; i < (int)(seconds * 22050); i++) w.WriteSample((float)(0.3 * Math.Sin(2 * Math.PI * hz * i / 22050.0)));
    }

    private static T InFolder<T>(Func<string, T> body)
    {
        string old = BandLibrary.CustomFolder;
        string dir = Path.Combine(Path.GetTempPath(), "hw-band-" + Guid.NewGuid().ToString("N"));
        try { BandLibrary.CustomFolder = dir; return body(dir); }
        finally
        {
            BandLibrary.CustomFolder = old;
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }
    }

    [Fact]
    public void Files_are_found_by_name_and_an_empty_folder_means_no_private_band()
    {
        InFolder(dir =>
        {
            // No folder at all: nothing found, no band, and Settings says so.
            Assert.Null(PrivateBand.Open(1));
            Assert.Equal("Band music: none found", BandLibrary.CountLine());
            Directory.CreateDirectory(dir);
            foreach (var n in new[] { "band-pregame-1.wav", "band-timeout-1.wav", "band-timeout-2.wav", "BAND-Timeout-10.wav", "band-sting-1.wav",
                                       "band-halftime-1.wav", "band-postgame-1.wav", "band-timeout-3.txt", "fight-song.wav", "band-encore-1.wav" })
                File.WriteAllBytes(Path.Combine(dir, n), new byte[] { 1 });
            var s = BandLibrary.Scan();
            Assert.Single(s[BandMoment.Pregame]);
            Assert.Equal(3, s[BandMoment.Timeout].Count);   // case doesn't matter; a .txt, an unknown moment and a stray file are ignored
            Assert.Equal(BandMoment.Timeout, BandLibrary.MomentOf(Path.Combine("x", "band-timeout-60.ogg")));
            Assert.Equal(BandMoment.None, BandLibrary.MomentOf("band-timeout-1.flac"));
            _out.WriteLine(BandLibrary.CountLine());
            Assert.Equal("Band music: 7 files (pregame 1 · timeout 3 · sting 1 · halftime 1 · postgame 1)", BandLibrary.CountLine());
            return 0;
        });
    }

    [Fact]
    public void Each_game_has_its_own_order_with_no_tune_twice_and_the_next_one_is_ready()
    {
        var timeouts = Enumerable.Range(1, 60).Select(i => $"band-timeout-{i}.ogg").ToList();
        var files = new Dictionary<BandMoment, List<string>>
        {
            [BandMoment.Timeout] = timeouts,
            [BandMoment.Halftime] = new() { "band-halftime-1.ogg", "band-halftime-2.ogg" },
            [BandMoment.Sting] = new() { "band-sting-bad.ogg", "band-sting-2.ogg" },
            [BandMoment.Postgame] = new(),
        };
        var loads = new List<string>();
        float[]? Load(string p) { loads.Add(p); return p.Contains("bad") ? null : new float[] { 0.1f, 0.1f }; }
        var a = new PrivateBand(files, 31, Load, background: false);
        var b = new PrivateBand(files, 31, Load, background: false);
        var c = new PrivateBand(files, 32, Load, background: false);
        Assert.Equal(a.Order(BandMoment.Timeout), b.Order(BandMoment.Timeout));   // the same game hears the same tunes
        Assert.NotEqual(a.Order(BandMoment.Timeout), c.Order(BandMoment.Timeout)); // another game another order
        Assert.Equal(timeouts.OrderBy(x => x), a.Order(BandMoment.Timeout).OrderBy(x => x));
        Assert.False(a.Has(BandMoment.Postgame));
        Assert.False(a.Has(BandMoment.Pregame));

        // Nothing is decoded until asked: no clip yet means today's sound plays.
        Assert.Null(a.Take(BandMoment.Timeout));
        a.Warm(BandMoment.Timeout);
        var heard = new List<string>();
        for (int i = 0; i < 60; i++)
        {
            int before = loads.Count;
            Assert.NotNull(a.Take(BandMoment.Timeout));
            heard.Add(a.Order(BandMoment.Timeout)[i]);
            if (i < 59) Assert.Equal(before + 1, loads.Count);   // the next one decodes as this one plays
        }
        Assert.Equal(60, heard.Distinct().Count());
        Assert.Null(a.Take(BandMoment.Timeout));   // all 60 played: the fight song's hit again

        // Halftime comes once a game: nothing more is decoded after it.
        a.Warm(BandMoment.Halftime);
        Assert.NotNull(a.Take(BandMoment.Halftime));
        int n = loads.Count;
        a.Warm(BandMoment.Halftime);
        Assert.Equal(n, loads.Count);
        Assert.Null(a.Take(BandMoment.Halftime));

        // A once-a-game moment that passed unready is dropped, and nothing is decoded for it after.
        var d = new PrivateBand(files, 5, Load, background: false);
        d.Drop(BandMoment.Halftime);
        int before2 = loads.Count;
        d.Warm(BandMoment.Halftime);
        Assert.Equal(before2, loads.Count);
        Assert.Null(d.Take(BandMoment.Halftime));
        d.Drop(BandMoment.Timeout);   // a timeout isn't once a game: its tune waits for the next one
        d.Warm(BandMoment.Timeout);
        Assert.NotNull(d.Take(BandMoment.Timeout));

        // An unreadable file is skipped for the next one.
        var s = new PrivateBand(new Dictionary<BandMoment, List<string>> { [BandMoment.Sting] = new() { "band-sting-bad.ogg", "band-sting-2.ogg" } }, 1, Load, background: false);
        s.Warm(BandMoment.Sting);
        Assert.NotNull(s.Take(BandMoment.Sting));
        Assert.Null(s.Take(BandMoment.Sting));
    }

    [Fact]
    public void A_real_file_decodes_and_the_folder_band_opens()
    {
        InFolder(dir =>
        {
            Directory.CreateDirectory(dir);
            Tone(Path.Combine(dir, "band-timeout-1.wav"), 3);
            Tone(Path.Combine(dir, "band-pregame-1.wav"), 2, 330);
            var band = PrivateBand.Open(9)!;
            Assert.NotNull(band);
            float[]? clip = null;
            for (int i = 0; i < 200 && clip == null; i++) { clip = band.Take(BandMoment.Timeout); if (clip == null) Thread.Sleep(20); }
            Assert.NotNull(clip);
            Assert.InRange(clip!.Length / 2.0 / Synth.Rate, 2.95, 3.05);   // 22.05 kHz mono → 44.1 kHz stereo
            Assert.False(band.Has(BandMoment.Halftime));
            return 0;
        });
    }

    /// <summary>The planned cues of a whole college game, the way the live page plans them.</summary>
    private static (List<SoundCue> Cues, int Home, int Away, int Timeouts) PlayCollege(int seed, bool band)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[seed % 10]; var a = l.Teams[(seed % 10) + 1];
        var live = new GameSimulator().StartLive(h, a, Rules.College, (ulong)seed, new DateOnly(2026, 11, 5));
        var r = live.Result;
        Dictionary<Player, Spot>? spots = null;
        IReadOnlyDictionary<Player, (double X, double Y)>? vel = null;
        var next = PossessionStart.PeriodStart;
        Player? ballWith = null;
        int index = 0, timeouts = 0;
        var all = new List<SoundCue>();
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
            if (Reactions.TimeoutAtStart(input)) timeouts++;
            var c = PossessionChoreographer.Build(input);
            all.AddRange(Reactions.Plan(c, students: band).Concat(Reactions.Court(c, band)).Concat(band ? Reactions.Band(c, run) : Enumerable.Empty<SoundCue>()));
            spots = c.FinalSpots(); vel = c.FinalVelocities(); next = c.Next; ballWith = c.EndHolder;
        }
        return (all, live.HomeScore, live.AwayScore, timeouts);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(31)]
    public void A_college_game_tags_the_band_s_moments_and_nothing_else(int seed)
    {
        var (cues, home, away, timeouts) = PlayCollege(seed, band: true);
        var m = cues.Where(q => q.Moment != BandMoment.None).ToList();
        _out.WriteLine($"seed {seed}: final {home}-{away}; timeouts {timeouts}; " + string.Join(", ", m.GroupBy(q => q.Moment).Select(g => $"{g.Key} {g.Count()}")));
        Assert.Single(m, q => q.Moment == BandMoment.Pregame);
        Assert.Single(m, q => q.Moment == BandMoment.Halftime);
        Assert.Equal(home > away ? 1 : 0, m.Count(q => q.Moment == BandMoment.Postgame));
        Assert.Equal(timeouts, m.Count(q => q.Moment == BandMoment.Timeout));
        // Each tag rides on the band's own cue, so without the private files the game plays exactly what it did.
        Assert.All(m.Where(q => q.Moment is BandMoment.Pregame or BandMoment.Halftime or BandMoment.Postgame), q => Assert.Equal(Cue.FightSong, q.Kind));
        Assert.All(m.Where(q => q.Moment is BandMoment.Timeout or BandMoment.Sting), q => Assert.Equal(Cue.FightHit, q.Kind));
        Assert.Equal(cues.Count(q => q.Kind == Cue.FightHit), m.Count(q => q.Kind == Cue.FightHit));
        Assert.All(cues.Where(q => q.Kind is Cue.Drumline or Cue.Brass), q => Assert.Equal(BandMoment.None, q.Moment));
        // A game with no band (the pros, a national team) tags nothing.
        Assert.DoesNotContain(PlayCollege(seed, band: false).Cues, q => q.Moment != BandMoment.None);
    }

    private static void Run(CrowdMixer mix, double seconds)
    {
        var buf = new float[1024];
        for (int n = (int)(seconds * Synth.Rate * 2 / buf.Length); n > 0; n--) mix.Read(buf, 0, buf.Length);
    }

    private static float[] Clip(double seconds)
    {
        var x = new float[(int)(seconds * Synth.Rate) * 2];
        for (int i = 0; i < x.Length / 2; i++) x[2 * i] = x[2 * i + 1] = (float)(0.3 * Math.Sin(2 * Math.PI * 440 * i / Synth.Rate));
        return x;
    }

    [Fact]
    public void The_mixer_plays_a_private_tune_as_the_band_and_fades_it_under_the_play()
    {
        using var mix = new CrowdMixer(_ => null);
        mix.Volume = 1;
        // A 30 s timeout tune with a 10 s hold: still playing at 9 s, faded out by 10 + 2 s.
        mix.PlayPrivate(Clip(30), 1, BandLibrary.Hold(BandMoment.Timeout));
        Assert.Equal(1, mix.PrivateVoices);
        Run(mix, 9);
        Assert.Equal(1, mix.PrivateVoices);
        Run(mix, 1.3);
        Assert.Equal(0, mix.PrivateVoices);
        Run(mix, 2.2);
        Assert.Equal(0, mix.Voices);
        // A halftime tune (no hold) plays on until play resumes, then fades.
        mix.PlayPrivate(Clip(60), 0.8, BandLibrary.Hold(BandMoment.Halftime));
        Run(mix, 20);
        Assert.Equal(1, mix.PrivateVoices);
        mix.FadeBand();
        Assert.Equal(0, mix.PrivateVoices);
        Run(mix, CrowdMixer.BandFadeOut + 0.2);
        Assert.Equal(0, mix.Voices);
        // The band is one voice: a new tune takes over from the last, and the fight song's hit from a tune.
        mix.PlayPrivate(Clip(30), 0.7, 0);
        mix.PlayPrivate(Clip(30), 0.7, 0);
        Assert.Equal(1, mix.PrivateVoices);
        mix.Play(Cue.FightHit, 0.8);   // the composed hit (no song set: nothing to play) still clears the band's voice
        Assert.Equal(0, mix.PrivateVoices);
        // And the level, as played (gain 1): about 5 dB under a home basket's cheer as the live page plays it (cue gain 0.6).
        Assert.InRange(20 * Math.Log10(CrowdMixer.PrivateLevel / (CrowdMixer.Level(Cue.Cheer) * 0.6)), -6, -4);
        // A held tune is decoded only as far as its fade.
        Assert.Equal(12, BandLibrary.DecodeSeconds(BandMoment.Timeout));
        Assert.Equal(BandLibrary.MaxSeconds, BandLibrary.DecodeSeconds(BandMoment.Halftime));
        Assert.Equal(0, BandLibrary.Hold(BandMoment.Postgame));
    }
}
