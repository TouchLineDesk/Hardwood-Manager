// Run 239, V1 of claude/studio-voice-plan.md: checks a voice pack folder and makes one line in every cast voice.
//   dotnet run --project tools/Voice/VoiceCheck -- <pack folder> [<out folder>]
// The pack folder holds voice-pack.json, the model and the voices. Exits non-zero if the pins don't match, a voice is
// missing, or a line comes out silent or the wrong length. Writes one WAV per voice to the out folder when given.
// Run 242 (V3): also checks that the pronunciation list's sounds (SpeechNames) reach the model as written.
//   dotnet run --project tools/Voice/VoiceCheck -- names <names.tsv> <report.tsv>
// is the name sweep: every name (one "count<TAB>word" a line, from Run242NameSweepDump with HW_NAME_SWEEP set) through
// misaki, with the list's sound beside it where it has one. It needs no model.
using System.Diagnostics;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Voice;

if (args.Length < 1)
{
    Console.Error.WriteLine("usage: VoiceCheck <pack folder> [<out folder>]");
    return 2;
}

if (args[0] == "names")
{
    if (args.Length < 3) { Console.Error.WriteLine("usage: VoiceCheck names <names.tsv> <report.tsv>"); return 2; }
    var g2p = new MisakiSharp.EnglishG2P(british: false);
    var sounds = SpeechNames.Lexicon().Sounds;
    var report = new List<string> { "count\tword\tmisaki\tlisted" };
    foreach (var line in File.ReadLines(args[1]))
    {
        var parts = line.Split('\t');
        if (parts.Length < 2) continue;
        report.Add($"{parts[0]}\t{parts[1]}\t{g2p.Phonemize(parts[1]).Item1}\t{(sounds.TryGetValue(parts[1], out var listed) ? listed : "")}");
    }
    File.WriteAllLines(args[2], report);
    Console.WriteLine($"{report.Count - 1} names; {report.Count(r => r.Split('\t')[3] != "") - 1} on the list.");
    return 0;
}

var folder = args[0];
var outDir = args.Length > 1 ? args[1] : null;
if (outDir != null) Directory.CreateDirectory(outDir);

var (pack, problem) = VoicePack.Check(folder);
if (pack == null)
{
    Console.Error.WriteLine($"FAIL: {problem}");
    return 1;
}
Console.WriteLine($"Pack {pack.Pack}: pins match ({string.Join(", ", pack.Files.Select(f => $"{f.Name} {f.Bytes:N0} bytes"))}).");

var clock = Stopwatch.StartNew();
using var speaker = VoicePack.Open(folder, pack);
Console.WriteLine($"Loaded in {clock.Elapsed.TotalSeconds:F1} s; {speaker.Voices.Count} voices in the file.");

var missing = StudioVoiceCast.All.Where(v => !speaker.Voices.Contains(v)).ToList();
if (missing.Count > 0)
{
    Console.Error.WriteLine($"FAIL: the voice file has no {string.Join(", ", missing)}.");
    return 1;
}

// One line a voice, written as the studio show shows it, then said the broadcaster's way.
const string onScreen = "Welcome to the HSN Tip-Off. The Hornets are 17-15 and lead the season series 2-1. Last time they were up 16-14 at Q3 4:12, and it got away.";
var said = SpeechText.Say(onScreen);
Console.WriteLine($"Said: {said}");
Console.WriteLine($"Phonemes: {speaker.Phonemes(said)}");

var failed = 0;
foreach (var voice in StudioVoiceCast.All)
{
    clock.Restart();
    var audio = speaker.Speak(said, voice);
    var seconds = audio.Length / (double)KokoroSpeaker.SampleRate;
    var rms = Wav.Rms(audio);
    var ok = seconds is > 3 and < 30 && rms > 0.01;
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {voice,-11} {seconds,5:F1} s of speech in {clock.Elapsed.TotalSeconds,5:F1} s, level {rms:F3}");
    if (!ok) failed++;
    if (outDir != null) Wav.Write(Path.Combine(outDir, $"{voice}.wav"), audio);
}

// V3: the pronunciation list's sounds reach the model exactly as listed (misaki's [word](/phonemes/) markup).
var namesLine = SpeechText.Say("Jokić and the BOS host Wembanyama's Spurs; the Celtics' bench is deep.", SpeechNames.Lexicon().Add("BOS", "Celtics"));
var namesPhonemes = speaker.Phonemes(namesLine);
Console.WriteLine($"Names: {namesLine}");
Console.WriteLine($"Phonemes: {namesPhonemes}");
foreach (var sound in new[] { "jˈOkɪʧ", "sˈɛltɪks", "wˌɛmbənjˈɑməz" })
    if (!namesPhonemes.Contains(sound)) { Console.Error.WriteLine($"FAIL: the listed sound {sound} didn't reach the model."); failed++; }
var namesAudio = speaker.Speak(namesLine, StudioVoiceCast.Host);
if (namesAudio.Length / (double)KokoroSpeaker.SampleRate is < 1 or > 15 || Wav.Rms(namesAudio) <= 0.01) { Console.Error.WriteLine("FAIL: the names line came out silent or the wrong length."); failed++; }
if (outDir != null) Wav.Write(Path.Combine(outDir, "names.wav"), namesAudio);

if (failed > 0)
{
    Console.Error.WriteLine($"FAIL: {failed} voice(s) came out silent or the wrong length.");
    return 1;
}
Console.WriteLine("Voice pack OK.");
return 0;
