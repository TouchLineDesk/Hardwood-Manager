using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Audio;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 241, V2 of <c>claude/studio-voice-plan.md</c>: the studio shows speak when the optional voice pack is
/// installed, and nothing changes when it isn't.</summary>
[Collection(SharedUiState.Name)]
public class Run241StudioVoicesTests
{
    private sealed class Recorder : IStudioSpeech
    {
        public readonly List<(string Said, string Voice, float Speed)> Said = new();
        public readonly List<IReadOnlyList<(string Said, string Voice)>> Prepared = new();
        public int Stops;
        public bool Busy { get; set; }
        public double Volume { get; set; }
        public void Prepare(IReadOnlyList<(string Said, string Voice)> lines, float speed) => Prepared.Add(lines);
        public void Say(string said, string voice, float speed) { Said.Add((said, voice, speed)); Busy = true; }
        public void Stop() { Stops++; Busy = false; }
    }

    private sealed class FakeOutput : ISpeechOutput
    {
        public readonly List<float[]> Played = new();
        public Action? Done;
        public int Stops;
        public void Play(float[] clip, double gain, Action done) { lock (Played) { Played.Add(clip); Done = done; } }
        public void Stop() => Stops++;
        public void Dispose() { }
    }

    private static readonly Team Away = new() { Id = 1, City = "Boston", Name = "Celtics", Abbreviation = "BOS", Division = "A" };
    private static readonly Team Home = new() { Id = 2, City = "Miami", Name = "Heat", Abbreviation = "MIA", Division = "A" };

    private static List<DeskBeat> Beats() => new()
    {
        new("HSN", "Tonight", Array.Empty<DeskRow>(), new StudioLine(StudioShow.HostDesk, "BOS at MIA, and the Heat lead the season series 2-1.")),
        new("TAPE", "Tale of the tape", Array.Empty<DeskRow>(), null),
        new("PICK", "Reggie's pick", Array.Empty<DeskRow>(), new StudioLine(StudioShow.BigMan, "I like MIA by 6.")),
        new("PICK", "Tasha's pick", Array.Empty<DeskRow>(), new StudioLine(StudioShow.Numbers, "The numbers say BOS.")),
    };

    private static string EmptyDir()
    {
        var d = Path.Combine(Path.GetTempPath(), $"hw-voice-{Guid.NewGuid():N}");
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public void Without_a_pack_the_shows_stay_text_only()
    {
        var dir = EmptyDir();
        var (speak, problem) = VoicePackLoader.Open(dir);
        Assert.Null(speak);
        Assert.Equal("No voice pack is installed.", problem);

        File.WriteAllText(Path.Combine(dir, "voice-pack.json"), "{}");
        (speak, problem) = VoicePackLoader.Open(dir);
        Assert.Null(speak);
        Assert.Contains("Hardwood.Voice.dll", problem);

        var oldFolder = StudioSpeech.PackFolder; var oldSettings = AppSettings.Current;
        try
        {
            AppSettings.Use(new AppSettings());
            StudioSpeech.Override = null;
            StudioSpeech.PackFolder = EmptyDir();
            StudioSpeech.Reset();
            Assert.Null(StudioSpeech.ForShows());
            Assert.False(StudioSpeech.Installed);
            Assert.Equal("No voice pack is installed.", StudioSpeech.Status);
            StudioSpeech.StopAll();   // never throws without a pack
        }
        finally { StudioSpeech.PackFolder = oldFolder; StudioSpeech.Reset(); AppSettings.Use(oldSettings); }
    }

    [AvaloniaFact]
    public void A_reel_without_a_voice_is_unchanged()
    {
        var reel = new DeskReelViewModel(Beats(), Away, Home, "Pregame");
        Assert.False(reel.Voiced);
        reel.Next(); reel.SkipToEnd(); reel.Silence();
        Assert.Equal(3, reel.Index);
    }

    [AvaloniaFact]
    public void The_reel_speaks_each_line_in_its_speakers_voice_and_skip_stops_it()
    {
        var rec = new Recorder();
        var reel = new DeskReelViewModel(Beats(), Away, Home, "Pregame", speech: rec);
        Assert.True(reel.Voiced);
        // Every line is made ahead, in order, in the fixed cast's voices.
        var prepared = Assert.Single(rec.Prepared);
        Assert.Equal(new[] { StudioVoiceCast.Host, StudioVoiceCast.OldSchool, StudioVoiceCast.NumbersDesk }, prepared.Select(p => p.Voice));
        // The first beat is said as it opens, as a broadcaster says it (club names, the record).
        var first = Assert.Single(rec.Said);
        Assert.Equal(StudioVoiceCast.Host, first.Voice);
        Assert.Contains("Celtics", first.Said);
        Assert.Contains("Heat", first.Said);
        Assert.DoesNotContain("BOS", first.Said);
        Assert.DoesNotContain("2-1", first.Said);
        Assert.Equal(prepared[0].Said, first.Said);
        // A beat with no line stops the voice; the next line is said in its own voice.
        reel.Next();
        Assert.Equal(1, rec.Stops);
        reel.Next();
        Assert.Equal(StudioVoiceCast.OldSchool, rec.Said[^1].Voice);
        // Skip to the end stops at once and says nothing more.
        int said = rec.Said.Count;
        reel.SkipToEnd();
        Assert.Equal(3, reel.Index);
        Assert.Equal(said, rec.Said.Count);
        Assert.False(rec.Busy);
        // Back says the line again.
        reel.Back();
        Assert.Equal(StudioVoiceCast.OldSchool, rec.Said[^1].Voice);
    }

    [AvaloniaFact]
    public void Autorun_waits_for_the_voice()
    {
        var rec = new Recorder();
        var reel = new DeskReelViewModel(Beats(), Away, Home, "Pregame", speech: rec);
        reel.Autorun();
        var t = DateTime.UtcNow;
        // Still speaking: the beat stays, however long the line is.
        reel.Tick(t.AddSeconds(20));
        Assert.Equal(0, reel.Index);
        // Done: a short gap, then the next beat.
        rec.Busy = false;
        reel.Tick(t.AddSeconds(20.1));
        Assert.Equal(0, reel.Index);
        reel.Tick(t.AddSeconds(21));
        Assert.Equal(1, reel.Index);
        // A beat with no line stays up for the usual time.
        reel.Tick(t.AddSeconds(22));
        Assert.Equal(1, reel.Index);
        reel.Tick(t.AddSeconds(30));
        Assert.Equal(2, reel.Index);
        reel.StopAutorun();
        reel.Silence();
        Assert.False(rec.Busy);
    }

    [AvaloniaFact]
    public void A_show_left_with_autorun_on_stays_quiet()
    {
        var rec = new Recorder();
        var reel = new DeskReelViewModel(Beats(), Away, Home, "Pregame", speech: rec);
        reel.Autorun();
        reel.Leave();   // the page changed (review, run 241)
        Assert.False(reel.Autorunning);
        int said = rec.Said.Count;
        reel.Tick(DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(0, reel.Index);
        Assert.Equal(said, rec.Said.Count);
        // Back on the show, a press speaks again.
        reel.Next();
        reel.Next();
        Assert.Equal(said + 1, rec.Said.Count);
    }

    [Fact]
    public void Pack_speech_makes_each_line_once_and_plays_only_the_newest()
    {
        int made = 0;
        var gate = new ManualResetEventSlim(true);
        float[] Make(string said, string voice, float speed) { gate.Wait(); Interlocked.Increment(ref made); return new float[] { 0.1f, -0.1f, 0.2f }; }
        var output = new FakeOutput();
        var speech = new PackSpeech(Make, output);
        speech.Say("one", "am_michael", 1f);
        Assert.True(speech.Busy);
        SpinWait.SpinUntil(() => { lock (output.Played) return output.Played.Count == 1; }, 5000);
        Assert.Single(output.Played);
        Assert.True(speech.Busy);
        output.Done!();
        Assert.False(speech.Busy);
        // Said again: from memory, not made again.
        speech.Say("one", "am_michael", 1f);
        SpinWait.SpinUntil(() => { lock (output.Played) return output.Played.Count == 2; }, 5000);
        Assert.Equal(1, made);
        // A line still being made when Stop comes is never played.
        gate.Reset();
        speech.Say("two", "am_fenrir", 1f);
        speech.Stop();
        Assert.False(speech.Busy);
        gate.Set();
        Thread.Sleep(200);
        lock (output.Played) Assert.Equal(2, output.Played.Count);
        // Prepare makes the lines ahead, once each.
        speech.Prepare(new[] { ("three", "am_puck"), ("three", "am_puck"), ("four", "am_onyx") }, 1f);
        SpinWait.SpinUntil(() => Volatile.Read(ref made) >= 4, 5000);
        Thread.Sleep(100);
        Assert.Equal(4, made);
    }

    [Fact]
    public void A_line_that_cant_be_made_leaves_the_show_quiet_not_stuck()
    {
        var speech = new PackSpeech((_, _, _) => throw new InvalidOperationException("boom"), new FakeOutput());
        speech.Say("one", "am_michael", 1f);
        SpinWait.SpinUntil(() => !speech.Busy, 5000);
        Assert.False(speech.Busy);
    }

    [Fact]
    public void Voices_follow_the_settings()
    {
        var oldSettings = AppSettings.Current;
        try
        {
            var rec = new Recorder();
            StudioSpeech.Override = () => rec;
            AppSettings.Use(new AppSettings());
            Assert.Same(rec, StudioSpeech.ForShows());
            Assert.Equal(1f, StudioSpeech.Speed);
            AppSettings.Use(new AppSettings { StudioVoiceFast = true });
            Assert.Equal(1.15f, StudioSpeech.Speed);
            AppSettings.Use(new AppSettings { StudioVoices = false });
            Assert.Null(StudioSpeech.ForShows());
        }
        finally { StudioSpeech.Override = null; AppSettings.Use(oldSettings); }
    }

    /// <summary>The real pack, loaded into its own context and speaking (env-gated: <c>HW_VOICE_PACK</c> = a folder with
    /// the published Hardwood.Voice, its packages and the pinned model, as the release's pack has).</summary>
    [Fact]
    public void The_real_pack_loads_in_its_own_context_and_speaks()
    {
        var dir = Environment.GetEnvironmentVariable("HW_VOICE_PACK");
        if (string.IsNullOrEmpty(dir)) return;
        var load = System.Diagnostics.Stopwatch.StartNew();
        var (speak, problem) = VoicePackLoader.Open(dir);
        Assert.True(speak != null, problem);
        Console.WriteLine($"Run241 real pack: checked and loaded in {load.Elapsed.TotalSeconds:0.0} s");
        var reel = new DeskReelViewModel(Beats(), Away, Home, "Pregame");
        var (said, voice) = reel.Spoken(Beats()[0].Line!);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var clip = speak!(said, voice, 1f);
        var seconds = clip.Length / 24000.0;
        Assert.InRange(seconds, 2, 12);
        Assert.True(Math.Sqrt(clip.Average(s => (double)s * s)) > 0.01, "silent");
        Console.WriteLine($"Run241 real pack: \"{said}\" {seconds:0.0} s made in {sw.Elapsed.TotalSeconds:0.0} s");
        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "MisakiSharp" &&
            System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(a) == System.Runtime.Loader.AssemblyLoadContext.Default);
    }
}
