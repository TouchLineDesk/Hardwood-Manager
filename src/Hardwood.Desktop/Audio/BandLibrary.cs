namespace Hardwood.Desktop.Audio;

/// <summary>Run 296 (A3): the moments a college band plays, each its own set of files in Danny's band folder.</summary>
public enum BandMoment { None, Pregame, Timeout, Sting, Halftime, Postgame }

/// <summary>
/// Run 296 (match-day slice A3, <c>claude/band-intake-2026-12-02.md</c>): Danny's private band recordings. Like the
/// tier-3 fight songs (<see cref="FightSongLibrary.CustomFolder"/>), they live only on his PC: runs never fill this
/// folder, and nothing here is committed, embedded or shipped. Files are found by name: <c>band-pregame-*</c>,
/// <c>band-timeout-*</c>, <c>band-sting-*</c>, <c>band-halftime-*</c>, <c>band-postgame-*</c> (.ogg, .wav or .mp3), so a
/// rename moves a file to another moment. With the folder empty or missing the game sounds exactly as before.
/// </summary>
public static class BandLibrary
{
    /// <summary>Documents\Hardwood Manager\band (tests point it elsewhere).</summary>
    public static string CustomFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Hardwood Manager", "band");

    public static readonly BandMoment[] Moments = { BandMoment.Pregame, BandMoment.Timeout, BandMoment.Sting, BandMoment.Halftime, BandMoment.Postgame };

    /// <summary>"band-timeout-": the name prefix of a moment's files.</summary>
    public static string Prefix(BandMoment m) => "band-" + m.ToString().ToLowerInvariant() + "-";

    /// <summary>The moment a file belongs to (by its name), or <see cref="BandMoment.None"/>.</summary>
    public static BandMoment MomentOf(string path)
    {
        string name = Path.GetFileName(path).ToLowerInvariant();
        if (!FightSongLibrary.Extensions.Contains(Path.GetExtension(name))) return BandMoment.None;
        foreach (var m in Moments) if (name.StartsWith(Prefix(m), StringComparison.Ordinal)) return m;
        return BandMoment.None;
    }

    /// <summary>The folder's files, by moment, each list in name order (empty lists when the folder is missing).</summary>
    public static Dictionary<BandMoment, List<string>> Scan()
    {
        var all = Moments.ToDictionary(m => m, _ => new List<string>());
        try
        {
            if (!Directory.Exists(CustomFolder)) return all;
            foreach (var f in Directory.EnumerateFiles(CustomFolder).OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
                if (MomentOf(f) is var m && m != BandMoment.None) all[m].Add(f);
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("Band.Scan", e); }
        return all;
    }

    /// <summary>Settings' line: "Band music: 85 files (pregame 7 · timeout 60 · sting 5 · halftime 6 · postgame 7)".</summary>
    public static string CountLine()
    {
        var s = Scan();
        int n = s.Values.Sum(l => l.Count);
        return n == 0 ? "Band music: none found"
            : $"Band music: {n} file{(n == 1 ? "" : "s")} (" + string.Join(" · ", Moments.Select(m => $"{m.ToString().ToLowerInvariant()} {s[m].Count}")) + ")";
    }

    /// <summary>How long a moment's clip plays before it fades under the play (0 = all of it). A timeout's tune and a
    /// sting play over the restart about as long as the fight song's hit does (10 s); the pregame tune covers the walk-in
    /// and the tip; the halftime tune plays through the break (it fades when play resumes) and the postgame one to its end.</summary>
    public static double Hold(BandMoment m) => m switch
    {
        BandMoment.Pregame => 30,
        BandMoment.Timeout => 10,
        BandMoment.Sting => 12,
        _ => 0,
    };

    /// <summary>The longest a file is read (the longest halftime tune is about 3:02).</summary>
    public const int MaxSeconds = 200;

    /// <summary>How much of a moment's file is decoded (review, run 296): a held tune only as far as its fade, so a
    /// 1:30 walk-in tune costs 32 s of memory, not 90.</summary>
    public static int DecodeSeconds(BandMoment m) => Hold(m) > 0 ? (int)Math.Ceiling(Hold(m) + CrowdMixer.BandFadeOut) : MaxSeconds;
}

/// <summary>
/// One game's band from the private folder (run 296): each moment's files in a game's own order (a presentation pick
/// from the game's seed, never the engine's random stream), no file twice in a game, and the next clip of each moment
/// decoded ahead off the UI thread, so a cue never waits on the disk. A moment with no file left (or none at all) gives
/// null, and the game plays today's sound for it.
/// </summary>
public sealed class PrivateBand
{
    private readonly Dictionary<BandMoment, List<string>> _order = new();
    private readonly Dictionary<BandMoment, int> _next = new();
    private readonly Dictionary<BandMoment, float[]?> _ready = new();
    private readonly HashSet<BandMoment> _warming = new();
    /// <summary>Halftime and postgame come once a game: once played, nothing more is decoded for them.</summary>
    private readonly HashSet<BandMoment> _done = new();
    private readonly Func<string, float[]?> _load;
    private readonly bool _background;
    private readonly object _gate = new();

    /// <param name="files">Each moment's files (<see cref="BandLibrary.Scan"/>).</param>
    /// <param name="seed">The game's seed (the order of the files).</param>
    /// <param name="load">Decode a file (tests pass their own).</param>
    /// <param name="background">False in tests: decode at once on the caller's thread.</param>
    public PrivateBand(IReadOnlyDictionary<BandMoment, List<string>> files, ulong seed, Func<string, float[]?>? load = null, bool background = true)
    {
        _load = load ?? (p => FightSongLibrary.Load(p, BandLibrary.DecodeSeconds(BandLibrary.MomentOf(p))));
        _background = background;
        foreach (var (m, list) in files)
        {
            if (m == BandMoment.None || list.Count == 0) continue;
            _order[m] = Shuffle(list, seed ^ (ulong)m * 0x9E3779B97F4A7C15UL);
            _next[m] = 0;
        }
    }

    /// <summary>The folder's band for a game, or null when the folder has no band files.</summary>
    public static PrivateBand? Open(ulong seed)
    {
        var files = BandLibrary.Scan();
        if (files.Values.All(l => l.Count == 0)) return null;
        var band = new PrivateBand(files, seed);
        // The tip's tune and the first timeout and sting are decoded now; halftime and postgame when they're near.
        band.Warm(BandMoment.Pregame); band.Warm(BandMoment.Timeout); band.Warm(BandMoment.Sting);
        return band;
    }

    public bool Has(BandMoment m) => _order.ContainsKey(m);

    /// <summary>The files a moment will play in this game, in order (tests).</summary>
    public IReadOnlyList<string> Order(BandMoment m) => _order.TryGetValue(m, out var l) ? l : Array.Empty<string>();

    /// <summary>Decode the moment's next file ahead (off the UI thread), unless it's ready or on its way.</summary>
    public void Warm(BandMoment m)
    {
        string? path;
        lock (_gate)
        {
            if (!_order.TryGetValue(m, out var list) || _ready.GetValueOrDefault(m) != null || _warming.Contains(m) || _done.Contains(m)) return;
            int i = _next[m];
            if (i >= list.Count) return;
            path = list[i];
            _warming.Add(m);
        }
        void Decode()
        {
            float[]? clip = null;
            try { clip = _load(path); }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("Band.Warm", e); }
            lock (_gate)
            {
                _warming.Remove(m);
                if (_done.Contains(m)) return;   // its moment passed while it decoded
                if (clip is { Length: > 0 }) _ready[m] = clip;
                else _next[m]++;   // unreadable: skip it (the next Warm tries the one after)
            }
            if (clip is not { Length: > 0 }) Warm(m);
        }
        if (_background) System.Threading.Tasks.Task.Run(Decode); else Decode();
    }

    /// <summary>The moment's clip if one is decoded and ready (it won't play again this game), else null; the next one
    /// starts decoding.</summary>
    public float[]? Take(BandMoment m)
    {
        float[]? clip;
        lock (_gate)
        {
            clip = _ready.GetValueOrDefault(m);
            if (clip == null) return null;
            _ready[m] = null;
            _next[m]++;
            if (m is BandMoment.Halftime or BandMoment.Postgame or BandMoment.Pregame) _done.Add(m);
        }
        // Halftime and postgame come once a game: nothing to get ready after them.
        if (m is BandMoment.Timeout or BandMoment.Sting) Warm(m);
        return clip;
    }

    /// <summary>A once-a-game moment (the tip, halftime, a home win) came and went without its tune ready: let it go, so
    /// nothing stays decoded for the rest of the game. A timeout or sting keeps its next tune for the next one.</summary>
    public void Drop(BandMoment m)
    {
        if (m is not (BandMoment.Pregame or BandMoment.Halftime or BandMoment.Postgame)) return;
        lock (_gate) { _done.Add(m); _ready[m] = null; }
    }

    /// <summary>A stable shuffle (splitmix64 over the seed): the same game hears the same tunes, another game others.</summary>
    public static List<string> Shuffle(IReadOnlyList<string> list, ulong seed)
    {
        var a = list.ToList();
        ulong s = seed;
        for (int i = a.Count - 1; i > 0; i--)
        {
            s += 0x9E3779B97F4A7C15UL;
            ulong z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            int j = (int)(z % (ulong)(i + 1));
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }
}
