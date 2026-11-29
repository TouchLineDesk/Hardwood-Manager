namespace Hardwood.Core.Diagnostics;

/// <summary>
/// P1 (run 256, Danny's Nov 29 platform note): a small error log for the places that catch an error and carry on (audio,
/// broadcast art, the court's floor texture). They still carry on; now they also leave one line in
/// <c>Documents/Hardwood Manager/hardwood.log</c>, next to the saves, so a silent failure can be found. Throttled: at most
/// <see cref="PerPlaceLimit"/> lines for any one place and <see cref="SessionLimit"/> in all per run of the game, so a
/// failing audio loop can't flood the disk; a log past <see cref="MaxBytes"/> is rolled to <c>hardwood.log.old</c> on the
/// first write. Never throws, takes no random numbers and touches no game state.
/// </summary>
public static class Log
{
    public const int PerPlaceLimit = 5;
    public const int SessionLimit = 200;
    public const long MaxBytes = 1_000_000;

    private static readonly object Gate = new();
    private static readonly Dictionary<string, int> Counts = new();
    private static int _total;
    private static bool _rolled;
    private static string? _path;

    /// <summary>Where the log goes. Settable for tests; by default the folder the saves are in.</summary>
    public static string FilePath
    {
        get
        {
            lock (Gate)
                return _path ??= System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Hardwood Manager", "hardwood.log");
        }
        set { lock (Gate) { _path = value; _rolled = false; } }
    }

    /// <summary>The lines written this run (for tests), newest last.</summary>
    public static int Written { get { lock (Gate) return _total; } }

    /// <summary>Record an error that was caught and handled by carrying on. <paramref name="place"/> names where (e.g.
    /// "GameAudio.Stop"); one line per call, within the limits.</summary>
    public static void Caught(string place, Exception e)
    {
        try
        {
            string line;
            lock (Gate)
            {
                if (_total >= SessionLimit) return;
                int n = Counts.GetValueOrDefault(place) + 1;
                Counts[place] = n;
                if (n > PerPlaceLimit) return;
                _total++;
                var inner = e is System.Reflection.TargetInvocationException { InnerException: { } i } ? i : e;
                string msg = inner.Message.Replace('\r', ' ').Replace('\n', ' ');
                line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {place}: {inner.GetType().Name}: {msg}"
                       + (n == PerPlaceLimit ? " (further errors here are not logged this run)" : "");
                var path = FilePath;
                var dir = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (!_rolled)
                {
                    _rolled = true;
                    var info = new FileInfo(path);
                    if (info.Exists && info.Length > MaxBytes) File.Move(path, path + ".old", overwrite: true);
                }
                File.AppendAllText(path, line + Environment.NewLine);
            }
            System.Diagnostics.Trace.WriteLine(line);
        }
        catch (Exception)
        {
            // The log itself must never be the thing that fails: nowhere to write means nothing is logged.
        }
    }

    /// <summary>Tests only: forget the counts, so each test starts with the full allowance.</summary>
    public static void ResetForTests()
    {
        lock (Gate) { Counts.Clear(); _total = 0; _rolled = false; }
    }
}
