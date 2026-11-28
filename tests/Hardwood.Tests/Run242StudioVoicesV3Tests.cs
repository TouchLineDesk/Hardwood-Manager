using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop.Audio;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 242, V3 of <c>claude/studio-voice-plan.md</c>: the pronunciation list, each voice's pace, a pause
/// between speakers, the "1985 fans" year rule and the compiled patterns.</summary>
[Collection(SharedUiState.Name)]
public class Run242StudioVoicesV3Tests
{
    /// <summary>Kokoro v1.0's phoneme symbols (the voice pack's <c>KokoroVocab</c>, less punctuation): a sound using
    /// anything else would be dropped silently by the model.</summary>
    private const string KokoroSymbols = "̃ʣʥʦʨᵝꭧAIOQSTWYᵊabcdefhijklmnopqrstuvwxyzɑɐɒæβɔɕçɖðʤəɚɛɜɟɡɥɨɪʝɯɰŋɳɲɴøɸθœɹɾɻʁɽʂʃʈʧʊʋʌɣɤχʎʒʔˈˌːʰʲᵻ";

    [Fact]
    public void Listed_names_go_to_the_voice_with_their_sound()
    {
        var lex = SpeechNames.Lexicon();
        Assert.Equal("[Jokić](/jˈOkɪʧ/) had thirty and the [Celtics](/sˈɛltɪks/) won.",
            SpeechText.Say("Jokić had 30 and the Celtics won.", lex));
        // Without the accents, and possessive.
        Assert.Equal("[Jokic's](/jˈOkɪʧɪz/) line: twenty-eight points.", SpeechText.Say("Jokic's line: 28 PTS.", lex));
        Assert.Equal("[Wembanyama's](/wˌɛmbənjˈɑməz/) Spurs", SpeechText.Say("Wembanyama's Spurs", lex));
        // A screen abbreviation turned into a listed club is given its sound too.
        Assert.Equal("[Celtics](/sˈɛltɪks/) at Heat", SpeechText.Say("BOS @ MIA", SpeechNames.Lexicon().Add("BOS", "Celtics").Add("MIA", "Heat")));
        // Whole words only, and an unlisted name is left to the voice.
        Assert.Equal("Jokićs and Lucas", SpeechText.Say("Jokićs and Lucas", lex));
        Assert.Equal("Seventy-Sixers at [Celtics](/sˈɛltɪks/)", SpeechText.Say("76ers at Celtics", lex));
        // Review (run 242): a club abbreviation whose name is itself on the list ("PHI" → "76ers"), and a plural possessive.
        Assert.Equal("Seventy-Sixers at [Celtics](/sˈɛltɪks/)", SpeechText.Say("PHI @ BOS", SpeechNames.Lexicon().Add("PHI", "76ers").Add("BOS", "Celtics")));
        Assert.Equal("the [Celtics'](/sˈɛltɪks/) bench", SpeechText.Say("the Celtics' bench", lex));
    }

    [Fact]
    public void Nothing_after_the_lexicon_touches_a_held_sound()
    {
        // A sound that looks like a clock, a period and a number is passed on exactly as written.
        var lex = new SpeechLexicon().AddSound("Qwerty", "kwˈOT 3 Q3 4:12");
        Assert.Equal("[Qwerty](/kwˈOT 3 Q3 4:12/) leads sixteen to fourteen.", SpeechText.Say("Qwerty leads 16-14.", lex));
        // Markup characters can't be given as a sound.
        Assert.Empty(new SpeechLexicon().AddSound("Bad", "b/a(d)").Sounds);
        // Many held names in one line keep their places.
        var many = new SpeechLexicon();
        for (var i = 0; i < 30; i++) many.AddSound($"Name{(char)('A' + i % 26)}{(char)('a' + i / 26)}", "n" + new string('ə', i + 1));
        var line = string.Join(" ", Enumerable.Range(0, 30).Select(i => $"Name{(char)('A' + i % 26)}{(char)('a' + i / 26)}"));
        var said = SpeechText.Say(line, many);
        for (var i = 0; i < 30; i++) Assert.Contains($"/n{new string('ə', i + 1)}/", said);
    }

    [Fact]
    public void Every_listed_sound_uses_only_the_models_symbols()
    {
        Assert.True(SpeechNames.Sounds.Count >= 60);
        foreach (var (word, sound) in SpeechNames.Sounds)
        {
            Assert.All(sound, c => Assert.True(KokoroSymbols.Contains(c), $"{word}: '{c}' isn't one of Kokoro's symbols"));
            Assert.Contains('ˈ', sound);
        }
        Assert.Equal(SpeechNames.Sounds.Count, SpeechNames.Sounds.Select(s => s.Word).Distinct().Count());
        // Accented names also answer to their plain spelling.
        var sounds = SpeechNames.Lexicon().Sounds;
        Assert.Equal(sounds["Dončić"], sounds["Doncic"]);
        Assert.Equal(sounds["Şengün"], sounds["Sengun"]);
    }

    [Theory]
    [InlineData("A crowd of 1985 fans", "A crowd of one thousand nine hundred eighty-five fans")]
    [InlineData("2010 points in his career", "two thousand ten points in his career")]
    [InlineData("Back in 1985, 2005 Fans", "Back in nineteen eighty-five, two thousand five Fans")]
    [InlineData("The 2027 Final Four", "The twenty twenty-seven Final Four")]
    [InlineData("Since 1985 the fans have come", "Since nineteen eighty-five the fans have come")]
    public void A_year_like_number_before_a_counting_word_is_a_count(string onScreen, string said) =>
        Assert.Equal(said, SpeechText.Say(onScreen));

    [Fact]
    public void Each_voice_has_its_own_pace_and_pack_speech_uses_it()
    {
        Assert.True(StudioVoiceCast.Pace(StudioVoiceCast.Showtime) > 1f);
        Assert.True(StudioVoiceCast.Pace(StudioVoiceCast.Haskell) < 1f);
        Assert.True(StudioVoiceCast.Pace(StudioVoiceCast.OldSchool) < 1f);
        Assert.Equal(1f, StudioVoiceCast.Pace(StudioVoiceCast.Host));
        Assert.All(StudioVoiceCast.All, v => Assert.InRange(StudioVoiceCast.Pace(v), 0.85f, 1.15f));

        var speeds = new List<(string Voice, float Speed)>();
        float[] Make(string said, string voice, float speed) { lock (speeds) speeds.Add((voice, speed)); return new[] { 0.1f }; }
        var speech = new PackSpeech(Make, null);
        speech.Prepare(new[] { ("a", StudioVoiceCast.Showtime), ("b", StudioVoiceCast.Haskell), ("c", StudioVoiceCast.Host) }, 1.15f);
        SpinWait.SpinUntil(() => { lock (speeds) return speeds.Count == 3; }, 5000);
        lock (speeds)
        {
            Assert.Equal(1.15f * 1.08f, speeds.Single(s => s.Voice == StudioVoiceCast.Showtime).Speed, 3);
            Assert.Equal(1.15f * 0.92f, speeds.Single(s => s.Voice == StudioVoiceCast.Haskell).Speed, 3);
            Assert.Equal(1.15f, speeds.Single(s => s.Voice == StudioVoiceCast.Host).Speed, 3);
        }
    }

    private sealed class Recorder : IStudioSpeech
    {
        public readonly List<(string Said, string Voice)> Said = new();
        public bool Busy { get; set; }
        public double Volume { get; set; } = 0.9;
        public void Prepare(IReadOnlyList<(string Said, string Voice)> lines, float speed) { }
        public void Say(string said, string voice, float speed) { Said.Add((said, voice)); Busy = true; }
        public void Stop() => Busy = false;
    }

    private static readonly Team Away = new() { Id = 1, City = "Boston", Name = "Celtics", Abbreviation = "BOS", Division = "A" };
    private static readonly Team Home = new() { Id = 2, City = "Denver", Name = "Nuggets", Abbreviation = "DEN", Division = "A" };

    [AvaloniaFact]
    public void Autorun_pauses_longer_when_the_speaker_changes()
    {
        var beats = new List<DeskBeat>
        {
            new("HSN", "Tonight", Array.Empty<DeskRow>(), new StudioLine(StudioShow.HostDesk, "BOS at DEN.")),
            new("HSN", "Still the host", Array.Empty<DeskRow>(), new StudioLine(StudioShow.HostDesk, "Jokić is rolling.")),
            new("PICK", "Reggie's pick", Array.Empty<DeskRow>(), new StudioLine(StudioShow.BigMan, "I like DEN by 6.")),
        };
        var rec = new Recorder();
        var reel = new DeskReelViewModel(beats, Away, Home, "Pregame", speech: rec);
        Assert.Equal(DeskReelViewModel.SameSpeakerGap, reel.GapAfter(0));
        Assert.Equal(DeskReelViewModel.NewSpeakerGap, reel.GapAfter(1));
        Assert.Equal(DeskReelViewModel.SameSpeakerGap, reel.GapAfter(2));
        Assert.True(DeskReelViewModel.NewSpeakerGap > DeskReelViewModel.SameSpeakerGap);
        // The show's lines carry the list's sounds and tonight's clubs.
        Assert.Equal("[Celtics](/sˈɛltɪks/) at Nuggets.", rec.Said[0].Said);

        reel.Autorun();
        var t = DateTime.UtcNow;
        rec.Busy = false;
        reel.Tick(t);                     // the line has just ended (the quiet clock started with Autorun)
        reel.Tick(t.AddSeconds(0.6));     // same speaker next: 0.45 s is enough
        Assert.Equal(1, reel.Index);
        Assert.Equal("[Jokić](/jˈOkɪʧ/) is rolling.", rec.Said[^1].Said);
        var u = t.AddSeconds(5);
        reel.Tick(u);                     // still speaking at u
        rec.Busy = false;
        reel.Tick(u.AddSeconds(0.6));     // someone else next: not yet
        Assert.Equal(1, reel.Index);
        reel.Tick(u.AddSeconds(1.0));
        Assert.Equal(2, reel.Index);
        reel.Leave();
    }

    [Fact]
    public void The_patterns_are_built_once_and_a_show_is_said_quickly()
    {
        var lex = SpeechNames.Lexicon().Add("BOS", "Celtics").Add("DEN", "Nuggets");
        const string line = "BOS at DEN: the Celtics are 17-15, Jokić has 28.4 PPG on .579, and it's Q3 4:12 with $41.25M on the floor in 2026-27.";
        _ = SpeechText.Say(line, lex);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 500; i++) _ = SpeechText.Say(line, lex);
        // 500 lines is about ten full shows; well under a second even on a slow CI runner.
        Assert.True(clock.ElapsedMilliseconds < 2000, $"500 lines took {clock.ElapsedMilliseconds} ms");
        Assert.Same(lex.SoundPattern, lex.SoundPattern);
    }
}
