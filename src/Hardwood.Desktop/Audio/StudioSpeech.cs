using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Hardwood.Core.Season;
using NAudio.Wave;

namespace Hardwood.Desktop.Audio;

/// <summary>The studio shows' voices (run 241, V2 of <c>claude/studio-voice-plan.md</c>). What a desk reel asks of
/// speech: make lines ahead, say one line (cutting off the one before), stop. A PC without the voice pack gets
/// nothing at all (<see cref="StudioSpeech.ForShows"/> returns null), so the shows stay text only, as before.</summary>
public interface IStudioSpeech
{
    /// <summary>Make these lines in the background, in order, so each is ready before its beat (already-made lines
    /// are skipped). A newer call replaces an older one's list.</summary>
    void Prepare(IReadOnlyList<(string Said, string Voice)> lines, float speed);
    /// <summary>Say one line now (made first if it isn't ready: the show waits for it). Cuts off any line playing.</summary>
    void Say(string said, string voice, float speed);
    /// <summary>Stop speaking at once (Skip, Continue, leaving the page).</summary>
    void Stop();
    /// <summary>A line is being made for <see cref="Say"/> or is playing.</summary>
    bool Busy { get; }
    /// <summary>0–1, the voices' own volume (Settings).</summary>
    double Volume { get; set; }
}

/// <summary>Plays a finished line (24 kHz mono floats). Tests record it; the game uses the PC's default output.</summary>
public interface ISpeechOutput : IDisposable
{
    /// <summary>Play <paramref name="clip"/> from the start, cutting off the one before; <paramref name="done"/> runs
    /// (on any thread) when it has played to the end, never when it was cut off.</summary>
    void Play(float[] clip, double gain, Action done);
    void Stop();
}

/// <summary>The voice pack, found and loaded, and what Settings says about it.</summary>
public static class StudioSpeech
{
    /// <summary>The voice pack's folder: <c>voice\</c> beside the game's exe.</summary>
    public static string PackFolder { get; set; } = Path.Combine(AppContext.BaseDirectory, "voice");

    private static readonly object Gate = new();
    private static Lazy<(IStudioSpeech? Speech, string Status)> _loaded = new(Load);

    /// <summary>Tests: what the shows get (null = no pack). Set to null to go back to the installed pack.</summary>
    public static Func<IStudioSpeech?>? Override { get; set; }

    /// <summary>Speech for a show starting now: null when the pack isn't installed or usable, or "Studio voices" is off.</summary>
    public static IStudioSpeech? ForShows()
    {
        if (Override != null) return AppSettings.Current.StudioVoices ? Override() : null;
        if (!AppSettings.Current.StudioVoices) return null;
        // Review (run 241): never wait on the UI thread for the pack's check; a show that opens before it's done
        // stays text only.
        if (!_loaded.IsValueCreated) { Warm(); return null; }
        var s = _loaded.Value.Speech;
        if (s != null) s.Volume = AppSettings.Current.StudioVoiceVolume;
        return s;
    }

    /// <summary>The pace Settings asks for (1.0× or 1.15×).</summary>
    public static float Speed => AppSettings.Current.StudioVoiceFast ? 1.15f : 1f;

    /// <summary>Settings' line about the pack ("Installed: Kokoro voices, checked", or why not). Loads the pack the
    /// first time it is asked.</summary>
    public static string Status => _loaded.Value.Status;
    public static bool Installed => _loaded.Value.Speech != null;

    /// <summary>The status without waiting: null while the pack is still being checked (the check runs in the background).</summary>
    public static string? StatusIfReady => _loaded.IsValueCreated ? _loaded.Value.Status : null;

    /// <summary>The status, checked off the UI thread (a checksum of the 120 MB model takes about a second).</summary>
    public static Task<string> StatusAsync() => Task.Run(() => { try { return Status; } catch (Exception e) { return e.Message; } });

    /// <summary>Starts the pack's check and load in the background at start-up, so the first show doesn't wait for it.</summary>
    public static void Warm()
    {
        if (!AppSettings.Current.StudioVoices || _loaded.IsValueCreated) return;
        Task.Run(() => { try { _ = _loaded.Value; } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StudioSpeech.Warm", e); } });
    }

    /// <summary>Stop any line playing (the shell calls this whenever the page changes).</summary>
    public static void StopAll()
    {
        try
        {
            if (Override == null && _loaded.IsValueCreated) _loaded.Value.Speech?.Stop();
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StudioSpeech.StopAll", e); }
    }

    /// <summary>Tests: forget the loaded pack (the next ask looks again).</summary>
    public static void Reset() { lock (Gate) _loaded = new(Load); }

    private static (IStudioSpeech?, string) Load()
    {
        var (speaker, problem) = VoicePackLoader.Open(PackFolder);
        if (speaker == null) { Console.Error.WriteLine($"Studio voices: {problem}"); return (null, problem); }
        return (new PackSpeech(speaker, SpeechOutput.Open()), "Installed and checked: the studio shows speak.");
    }
}

/// <summary>Loads <c>Hardwood.Voice.dll</c> from the voice pack into its own load context (the game never references
/// it, so the game zip carries none of its packages), checks the pack with its own <c>VoicePack.Check</c>, and hands
/// back its <c>KokoroSpeaker.Speak</c> as a plain function. Every failure is a plain reason, never an exception.</summary>
public static class VoicePackLoader
{
    public const string AssemblyName = "Hardwood.Voice";

    public static (Func<string, string, float, float[]>? Speak, string Problem) Open(string folder, bool hashes = true)
    {
        try
        {
            if (!File.Exists(Path.Combine(folder, "voice-pack.json"))) return (null, "No voice pack is installed.");
            var dll = Path.Combine(folder, AssemblyName + ".dll");
            if (!File.Exists(dll)) return (null, $"The voice pack is missing {AssemblyName}.dll: reinstall the voice pack.");
            var context = new PackContext(dll);
            var asm = context.LoadFromAssemblyPath(dll);
            var pack = asm.GetType("Hardwood.Voice.VoicePack", throwOnError: true)!;
            var check = pack.GetMethod("Check", new[] { typeof(string), typeof(bool) })
                ?? throw new MissingMethodException("VoicePack.Check");
            var result = check.Invoke(null, new object[] { folder, hashes })!;
            var manifest = result.GetType().GetField("Item1")!.GetValue(result);
            var problem = (string?)result.GetType().GetField("Item2")!.GetValue(result) ?? "";
            if (manifest == null) return (null, problem == "" ? "The voice pack can't be used." : problem);
            var open = pack.GetMethods().First(m => m.Name == "Open" && m.GetParameters().Length == 3);
            var speaker = open.Invoke(null, new[] { folder, manifest, (object)0 })!;
            var speak = speaker.GetType().GetMethod("Speak", new[] { typeof(string), typeof(string), typeof(float) })
                ?? throw new MissingMethodException("KokoroSpeaker.Speak");
            var fn = (Func<string, string, float, float[]>)Delegate.CreateDelegate(typeof(Func<string, string, float, float[]>), speaker, speak);
            return (fn, "");
        }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException { InnerException: { } i } ? i : e;
            return (null, $"The voice pack couldn't be loaded ({inner.GetType().Name}: {inner.Message}).");
        }
    }

    /// <summary>The pack's own load context: its packages (MisakiSharp, ONNX Runtime) and native onnxruntime come from
    /// the pack's folder, never the game's.</summary>
    private sealed class PackContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver _resolver;
        private readonly string _folder;

        public PackContext(string dll) : base("Hardwood voice pack", isCollectible: false)
        {
            _resolver = new AssemblyDependencyResolver(dll);
            _folder = Path.GetDirectoryName(dll)!;
        }

        protected override Assembly? Load(AssemblyName name)
        {
            var path = _resolver.ResolveAssemblyToPath(name);
            if (path == null)
            {
                var local = Path.Combine(_folder, name.Name + ".dll");
                if (File.Exists(local)) path = local;
            }
            // Framework assemblies (System.*) come from the default context.
            return path == null ? null : LoadFromAssemblyPath(path);
        }

        protected override IntPtr LoadUnmanagedDll(string name)
        {
            var path = _resolver.ResolveUnmanagedDllToPath(name);
            if (path == null)
            {
                foreach (var file in new[] { name, name + ".dll", "lib" + name + ".so", name + ".so", "lib" + name + ".dylib" })
                {
                    var local = Path.Combine(_folder, file);
                    if (File.Exists(local)) { path = local; break; }
                }
            }
            return path == null ? IntPtr.Zero : NativeLibrary.Load(path);
        }
    }
}

/// <summary>Lines made by the pack on a background thread, kept in memory for the session (a show's lines are made
/// once, so Back replays at once), and played through <see cref="ISpeechOutput"/>.</summary>
public sealed class PackSpeech : IStudioSpeech
{
    private readonly Func<string, string, float, float[]> _make;
    private readonly ISpeechOutput? _out;
    private readonly ConcurrentDictionary<string, float[]> _made = new();
    private readonly object _gate = new();
    private int _sayTicket;      // the newest Say (an older one that finishes making late is dropped)
    private int _prepareTicket;  // the newest Prepare list
    private volatile bool _busy;
    private volatile int _sayWaiting;
    /// <summary>The in-memory cache's limit, in samples (about 35 minutes of speech, ~200 MB).</summary>
    public const long CacheSamples = 50_000_000;
    private long _cached;

    public PackSpeech(Func<string, string, float, float[]> make, ISpeechOutput? output)
    {
        _make = make; _out = output;
    }

    public double Volume { get; set; } = 0.9;
    public bool Busy => _busy;

    private static string Key(string said, string voice, float speed) => $"{voice}|{speed:0.00}|{said}";

    private float[] Made(string said, string voice, float speed)
    {
        // V3 (run 242): each voice has its own pace on top of the one chosen in Settings.
        speed *= StudioVoiceCast.Pace(voice);
        var key = Key(said, voice, speed);
        if (_made.TryGetValue(key, out var clip)) return clip;
        clip = _make(said, voice, speed);
        if (Interlocked.Add(ref _cached, clip.Length) > CacheSamples) { _made.Clear(); Interlocked.Exchange(ref _cached, clip.Length); }
        _made[key] = clip;
        return clip;
    }

    public void Prepare(IReadOnlyList<(string Said, string Voice)> lines, float speed)
    {
        var ticket = Interlocked.Increment(ref _prepareTicket);
        var list = lines.Where(l => !string.IsNullOrWhiteSpace(l.Said)).ToList();
        Task.Run(() =>
        {
            foreach (var (said, voice) in list)
            {
                if (ticket != Volatile.Read(ref _prepareTicket)) return;
                // A line asked for now goes first: wait while one is being made for Say.
                while (_sayWaiting > 0) Thread.Sleep(20);
                try { Made(said, voice, speed); }
                catch (Exception e) { Console.Error.WriteLine($"Studio voices: a line couldn't be made ({e.Message})."); }
            }
        });
    }

    public void Say(string said, string voice, float speed)
    {
        int ticket;
        lock (_gate)
        {
            ticket = ++_sayTicket;
            _out?.Stop();
            if (string.IsNullOrWhiteSpace(said)) { _busy = false; return; }
            _busy = true;
        }
        Interlocked.Increment(ref _sayWaiting);
        Task.Run(() =>
        {
            float[] clip;
            try { clip = Made(said, voice, speed); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Studio voices: a line couldn't be made ({e.Message}).");
                lock (_gate) if (ticket == _sayTicket) _busy = false;
                return;
            }
            finally { Interlocked.Decrement(ref _sayWaiting); }
            lock (_gate)
            {
                if (ticket != _sayTicket) return;      // a newer line, or Stop, came first
                if (_out == null || clip.Length == 0) { _busy = false; return; }
                _out.Play(clip, Math.Clamp(Volume, 0, 1), () => { lock (_gate) if (ticket == _sayTicket) _busy = false; });
            }
            // Review (run 241): if the device stops mid-line (unplugged, a driver error) the end never comes; never let
            // Autorun wait past the line's own length.
            _ = Task.Delay(TimeSpan.FromSeconds(clip.Length / 24000.0 + 2)).ContinueWith(_ => { lock (_gate) if (ticket == _sayTicket) _busy = false; });
        });
    }

    public void Stop()
    {
        lock (_gate)
        {
            _sayTicket++;
            _busy = false;
            _out?.Stop();
        }
    }
}

/// <summary>The voices' own output on the PC's default device (Windows), beside the crowd's.</summary>
public static class SpeechOutput
{
    /// <summary>Tests swap this in.</summary>
    public static Func<ISpeechOutput?> Factory { get; set; } = OpenDevice;

    public static ISpeechOutput? Open()
    {
        try { return Factory(); } catch (Exception) { return null; }
    }

    private static ISpeechOutput? OpenDevice()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var source = new ClipSource();
        var player = new WaveOutEvent { DesiredLatency = 150, NumberOfBuffers = 3 };
        try
        {
            player.Init(source);
            player.Play();
            return new DeviceSpeech(source, player);
        }
        catch (Exception e)
        {
            Hardwood.Core.Diagnostics.Log.Caught("StudioSpeech.Open", e); // no sound device: the game plays silent
            try { player.Dispose(); } catch (Exception d) { Hardwood.Core.Diagnostics.Log.Caught("StudioSpeech.OpenDispose", d); }
            return null;
        }
    }

    private sealed class DeviceSpeech : ISpeechOutput
    {
        private readonly ClipSource _source;
        private readonly IWavePlayer _player;
        public DeviceSpeech(ClipSource source, IWavePlayer player) { _source = source; _player = player; }
        public void Play(float[] clip, double gain, Action done) => _source.Start(clip, (float)gain, done);
        public void Stop() => _source.Start(Array.Empty<float>(), 0, null);
        public void Dispose()
        {
            try { _player.Stop(); _player.Dispose(); } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("StudioSpeech.Dispose", e); }
        }
    }

    /// <summary>Always running: silence between lines, so the device stays open and a line starts at once.</summary>
    internal sealed class ClipSource : ISampleProvider
    {
        private readonly object _gate = new();
        private float[] _clip = Array.Empty<float>();
        private int _pos;
        private float _gain;
        private Action? _done;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(24000, 1);

        public void Start(float[] clip, float gain, Action? done)
        {
            lock (_gate) { _clip = clip; _pos = 0; _gain = gain; _done = done; }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            Action? finished = null;
            lock (_gate)
            {
                int n = Math.Min(count, _clip.Length - _pos);
                for (int i = 0; i < n; i++) buffer[offset + i] = _clip[_pos + i] * _gain;
                for (int i = Math.Max(n, 0); i < count; i++) buffer[offset + i] = 0;
                _pos += Math.Max(n, 0);
                if (_done != null && _pos >= _clip.Length) { finished = _done; _done = null; }
            }
            if (finished != null) ThreadPool.QueueUserWorkItem(_ => finished());
            return count;
        }
    }
}
