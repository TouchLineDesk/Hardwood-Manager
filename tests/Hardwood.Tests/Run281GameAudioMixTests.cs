using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Presentation;
using Hardwood.Desktop;
using Hardwood.Desktop.Audio;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Cue = Hardwood.Desktop.Audio.Cue;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 281, Danny's Dec 1 play-test note `danny-playtest-dec1-game-audio`: "in game audio is a little goofy, the
/// sounds dont really mesh well." The mix is made one arena: the crowd's reactions are one voice (a stronger one takes
/// over and the old one fades under it; a weaker one inside the first 0.9 s is part of it), a reaction swells in and the
/// bed lifts under it, the reactions follow the house, the dribbles and squeaks sit under a big reaction, no two plays of
/// a sound are quite alike, and the dribbles keep a hand's rhythm. Presentation only: nothing reads the engine's random
/// stream. The licensed pack is never in this repo (#1070): stand-in files as in Run160.</summary>
[Collection(SharedUiState.Name)]
public class Run281GameAudioMixTests
{
    private readonly ITestOutputHelper _out;
    public Run281GameAudioMixTests(ITestOutputHelper output) => _out = output;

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
    public void The_crowd_is_one_voice_that_swells_in_and_lifts_the_bed()
    {
        using var mix = new CrowdMixer(StandIn);
        mix.Volume = 1;
        mix.SetBed(CrowdMix.Target(1.0, 0, false, false, false));
        Run(mix, 2);
        // A cheer, then a stronger reaction 0.3 s later: the stronger one takes over and the cheer fades out under it.
        mix.Play(Cue.Cheer, 1.0);
        Run(mix, 0.3);
        mix.Play(Cue.Erupt, 1.0);
        Assert.Equal(1, mix.CrowdVoices);
        Run(mix, 0.5);
        Assert.Equal(1, mix.Voices);   // the cheer's fade (0.35 s) is over
        // A weaker reaction inside the first 0.9 s is part of the eruption, not a second cheer on top of it.
        mix.Play(Cue.Cheer, 1.0);
        Assert.Equal(1, mix.Voices);
        // The students' chant is a layer on the eruption, not a rival to it.
        mix.Play(Cue.Student, 0.6);
        Assert.Equal(1, mix.CrowdVoices);
        // Applause a second into the eruption doesn't cut it short (a weaker reaction waits 2 s).
        Run(mix, 0.6);
        mix.Play(Cue.Applause, 0.9);
        Assert.Equal(1, mix.CrowdVoices);
        Assert.Equal(2, mix.Voices);   // run 295: the eruption and the students' layer (a stand-in chant is in AudioFixtures now)
        // The bed lifts under the eruption and settles after it.
        Assert.True(mix.BedLift > 1.3, $"lift {mix.BedLift:0.00}");
        Run(mix, CrowdMix.LiftTime - 0.6);
        Assert.Equal(1, mix.BedLift);
        // Later than 0.9 s, a new reaction is the crowd's next one: it plays, and the eruption fades under it.
        mix.Play(Cue.Cheer, 1.0);
        Assert.Equal(1, mix.CrowdVoices);
        mix.StopReactions(); Run(mix, 0.2);

        // A reaction swells in over 80 ms, so it rises out of the bed rather than slapping on top of it: the first 10 ms
        // carry far less than the next 70.
        using var dry = new CrowdMixer(_ => null);
        dry.Volume = 1;
        Run(dry, 0.1);   // the master's glide up from silence; no bed (no target)
        dry.Play(Cue.BigCheer, 1.0);
        var first = new float[2 * 441]; dry.Read(first, 0, first.Length);
        var next = new float[2 * 3087]; dry.Read(next, 0, next.Length);
        double Rms(float[] b) => Math.Sqrt(b.Sum(x => (double)x * x) / b.Length);
        _out.WriteLine($"cheer rms: first 10 ms {Rms(first):0.0000}, next 70 ms {Rms(next):0.0000}");
        Assert.True(Rms(first) < 0.35 * Rms(next));
    }

    [Fact]
    public void The_house_sets_the_reactions_and_no_two_plays_are_alike()
    {
        // The reaction belongs to the house: whole when the bed is full, 0.6 when it's empty.
        Assert.Equal(1.0, CrowdMixer.HouseScale(0.9), 6);
        Assert.Equal(0.6, CrowdMixer.HouseScale(0), 6);
        double sellOut = CrowdMixer.HouseScale(CrowdMix.Target(1.0, 0, false, false, false).Total);
        double thin = CrowdMixer.HouseScale(CrowdMix.Target(0.1, 0, false, false, false).Total);
        double beaten = CrowdMixer.HouseScale(CrowdMix.Target(1.0, 0, false, false, false, homeMargin: -22).Total);
        _out.WriteLine($"reaction scale: sell-out {sellOut:0.00}, thin house {thin:0.00}, down 22 {beaten:0.00}");
        Assert.True(sellOut > thin + 0.1 && sellOut > beaten + 0.1);

        // Seven pitches and five levels, every one within 3% and 12% of the file; the band, whistle and buzzer never vary.
        var rates = Enumerable.Range(0, 7).Select(CrowdMixer.VaryRate).ToList();
        var gains = Enumerable.Range(0, 5).Select(CrowdMixer.VaryGain).ToList();
        Assert.Equal(7, rates.Select(r => Math.Round(r, 4)).Distinct().Count());
        Assert.Equal(5, gains.Select(r => Math.Round(r, 4)).Distinct().Count());
        Assert.All(rates, r => Assert.InRange(r, 0.969, 1.031));
        Assert.All(gains, g => Assert.InRange(g, 0.879, 1.0001));
        Assert.False(CrowdMixer.Varies(Cue.FightSong) || CrowdMixer.Varies(Cue.Drumline) || CrowdMixer.Varies(Cue.Whistle) || CrowdMixer.Varies(Cue.Buzzer));
        Assert.True(CrowdMixer.Varies(Cue.Bounce) && CrowdMixer.Varies(Cue.Cheer) && CrowdMixer.Varies(Cue.Swish));

        // The dribble's rhythm drifts (run 293: around a gap set by the handler's speed), never the same gap three times running.
        var gaps = Enumerable.Range(0, 8).Select(k => Reactions.DribbleGap(11, k)).ToList();
        Assert.All(gaps, g => Assert.InRange(g, 0.29, 0.61));
        for (int k = 2; k < gaps.Count; k++) Assert.False(gaps[k] == gaps[k - 1] && gaps[k] == gaps[k - 2]);

        // A dribble under a big reaction plays at about half its level (stand-in: the swish's file stands in for a
        // bounce's loudness through the same rule).
        Assert.Equal(0.55, CrowdMixer.CourtUnderCrowd, 6);
        Assert.True(CrowdMixer.Level(Cue.Bounce) < CrowdMixer.Level(Cue.Swish) && CrowdMixer.Level(Cue.Whistle) < 0.8);
    }

    /// <summary>A whole college game, played through the live page at 1×: every possession's planned sounds, laid end to end
    /// and played through the mixer with the stand-in pack. Measured: how often the old mix stacked one crowd reaction on
    /// another (every clip played out, 4.5–7.5 s), and the new mix's crowd voices, dribble rhythm and clipping.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_whole_game_sounds_like_one_crowd()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        var path = Path.Combine(Path.GetTempPath(), $"hw-run281-{Guid.NewGuid():N}.hwsave");
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "31";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;
            while (!s.HumanPlaysToday) s.AdvanceDay();
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false };
            var timeline = new List<(double T, SoundCue Cue)>();
            var dribbleGaps = new List<double>();
            double clock = 0;
            live.ScriptPlannedForTest = (c, cues) =>
            {
                foreach (var q in cues) timeline.Add((clock + q.T, q));
                var bounces = cues.Where(q => q.Kind == Cue.Bounce).Select(q => q.T).ToList();
                for (int i = 1; i < bounces.Count; i++) if (bounces[i] - bounces[i - 1] < 0.6) dribbleGaps.Add(bounces[i] - bounces[i - 1]);
                // Run 293: the dribble runs on under the handler; past the first few it is softer, not gone.
                Assert.True(cues.Count(q => q.Kind == Cue.Bounce && q.Gain > 0.75) <= (Reactions.LoudBounces + 1) / 2);
                clock += c.Length;
            };
            while (!live.Complete) live.StepOne();
            s.FinishLiveDay(game!, played);
            Assert.NotEmpty(timeline);

            using var mix = new CrowdMixer(StandIn);
            mix.Volume = 1;
            mix.SetBed(CrowdMix.Target(1.0, 0, false, false, false));
            // The old mix: every crowd reaction played its whole clip, so a reaction that started while another was still
            // sounding stacked on it.
            double ClipSeconds(Cue k) => k switch { Cue.Erupt => 7, Cue.Boo => 7.5, Cue.BigCheer => 6, Cue.Cheer => 4.5, Cue.Applause => 4, _ => 3 };
            var crowdCues = timeline.Where(x => CrowdMixer.IsCrowdBus(x.Cue.Kind)).OrderBy(x => x.T).ToList();
            int stackedBefore = 0, peakBefore = 0;
            for (int i = 0; i < crowdCues.Count; i++)
            {
                int sounding = crowdCues.Take(i).Count(p => p.T + ClipSeconds(p.Cue.Kind) > crowdCues[i].T);
                if (sounding > 0) stackedBefore++;
                peakBefore = Math.Max(peakBefore, sounding + 1);
            }

            // The new mix, played block by block (23 ms).
            var buf = new float[2048];
            double t = 0; int next = 0, peakAfter = 0, blocks = 0, twoBlocks = 0, peakAll = 0, overlapBlocks = 0, takeovers = 0; long hot = 0, samples = 0;
            var ordered = timeline.OrderBy(x => x.T).ToList();
            double end = ordered[^1].T + 3;
            while (t < end)
            {
                while (next < ordered.Count && ordered[next].T <= t)
                {
                    var q = ordered[next++].Cue;
                    if (!Reactions.Plays(q, 1, false)) continue;
                    int before = mix.CrowdVoices;
                    mix.Play(q.Kind, q.Gain, q.Pan);
                    if (CrowdMixer.IsCrowdBus(q.Kind) && before > 0 && mix.CrowdVoicesFading > before) takeovers++;
                }
                mix.Read(buf, 0, buf.Length);
                foreach (var x in buf) { if (Math.Abs(x) > 0.8f) hot++; samples++; }
                int c = mix.CrowdVoices;
                peakAfter = Math.Max(peakAfter, c);
                if (c >= 2) twoBlocks++;
                int all = mix.CrowdVoicesFading;
                peakAll = Math.Max(peakAll, all);
                if (all >= 2) overlapBlocks++;
                blocks++;
                t += buf.Length / 2.0 / Synth.Rate;
            }
            double mean = dribbleGaps.Average(), sd = Math.Sqrt(dribbleGaps.Average(g => (g - mean) * (g - mean)));
            _out.WriteLine($"{live.AwayTeam.City} at {live.HomeTeam.City}: {clock / 60:0.0} min of play, {timeline.Count} sounds, {crowdCues.Count} crowd reactions");
            _out.WriteLine($"before: {stackedBefore} of {crowdCues.Count} reactions ({100.0 * stackedBefore / crowdCues.Count:0}%) stacked on one still sounding; peak {peakBefore} at once");
            _out.WriteLine($"after: peak {peakAfter} crowd reaction at once; {takeovers} take-overs, {overlapBlocks} blocks of {blocks} inside a cross-fade (peak {peakAll} with fades); samples over the knee {100.0 * hot / samples:0.000}%");
            _out.WriteLine($"dribble gaps: mean {mean:0.000} s, spread {sd:0.000} s (was 0.42 s every time)");
            Assert.True(stackedBefore > 0);
            Assert.Equal(1, peakAfter);
            Assert.Equal(0, twoBlocks);
            // Review: two reactions sound together only inside a take-over's 0.35 s cross-fade (16 blocks of 23 ms).
            Assert.True(peakAll <= 2);
            Assert.True(overlapBlocks <= takeovers * ((int)(CrowdMixer.CrossFade * Synth.Rate / 1024) + 2), $"{overlapBlocks} overlapping blocks for {takeovers} take-overs");
            Assert.True(sd > 0.02);
            Assert.True(100.0 * hot / samples < 0.5);
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
