using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Hardwood.Core.Diagnostics;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop;

/// <summary>
/// S2 (run 607): an error nobody caught still ends the game, but it leaves <c>crash-2027-01-01-155218.txt</c> beside the saves:
/// the version, the page, the career and its day, when it was last saved, the error and the last errors the game had caught. The
/// next start screen offers to open it, once.
/// <para>A fault below .NET (a graphics driver, the stack running out) ends a program without a word, and leaves no report.</para>
/// </summary>
public static partial class CrashReport
{
    /// <summary>The newest reports that are kept.</summary>
    public const int Keep = 10;
    private const int LoggedLines = 15;
    private static readonly object Gate = new();
    private static bool _written;

    [GeneratedRegex(@"^crash-\d{4}-\d\d-\d\d-\d{6}\.txt$")] private static partial Regex Name();

    /// <summary>Beside the saves, or beside the settings when that folder can't be used (it may be the very thing that stopped the game).</summary>
    private static IEnumerable<string> Folders()
    {
        string? saves = null;
        try { saves = StartViewModel.CareersFolder; } catch (Exception) { }
        if (saves != null) yield return saves;
        if (Path.GetDirectoryName(AppSettings.FilePath) is { Length: > 0 } settings && settings != saves) yield return settings;
    }

    /// <summary>The game on screen: set when the real program's window is made (a test has many, and none).</summary>
    public static MainViewModel? Shell { get; set; }

    /// <summary>Called before anything else in <c>Main</c>. An error on any thread that nothing catches arrives here, and the program then ends.</summary>
    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject);
        // A failed task that nobody asked about doesn't end the game: one line in the log, once .NET clears the task away. An error in
        // a DispatcherTimer's tick is one of these: Avalonia keeps it in the tick's own task, and that timer never ticks again.
        TaskScheduler.UnobservedTaskException += (_, e) => { foreach (var x in e.Exception.Flatten().InnerExceptions) Log.Caught(Place(x), x); };
    }

    /// <summary>Where in the game's own code it happened: "unseen error in Hardwood.Desktop.ViewModels.LiveGameViewModel.Tick()".</summary>
    public static string Place(Exception e) => "unseen error" + (Own().Match(e.ToString()) is { Success: true } m ? " in " + m.Groups[1].Value : "");
    [GeneratedRegex(@"^ +at (Hardwood\.[^\r\n]*?)( in |\r?$)", RegexOptions.Multiline)] private static partial Regex Own();

    /// <summary>Write the report: the first error only, since any after it come from a game already ending. Never throws. A second
    /// thread that fails meanwhile waits for the first one's report: the program ends when its handler returns.</summary>
    public static void Write(object error)
    {
        if (!Monitor.TryEnter(Gate, TimeSpan.FromSeconds(3))) return;
        try
        {
            if (_written) return;
            _written = true;
            foreach (var folder in Folders()) if (WriteTo(folder, error, Shell, DateTime.Now) != null) return;
        }
        finally { Monitor.Exit(Gate); }
    }

    /// <summary>The report's path, or null when it couldn't be written. The folder is only ever cleared of old crash reports.</summary>
    public static string? WriteTo(string folder, object error, MainViewModel? shell, DateTime now)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"crash-{now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}.txt");
            File.WriteAllText(path, Text(error, shell, now));
            foreach (var old in All(folder).Skip(Keep).Where(f => f.Name != Path.GetFileName(path)))
                try { old.Delete(); } catch (Exception) { }   // open in another program: the next time, then
            return path;
        }
        catch (Exception) { return null; }   // nowhere to write: the game is ending anyway
    }

    public static string Text(object error, MainViewModel? shell, DateTime now)
    {
        var text = new StringBuilder("Hardwood Manager stopped because of an error.\r\n\r\n");
        // Each on its own: the error may have left any of them broken.
        void Line(string label, Func<string?> value)
        {
            string? v;
            try { v = value(); } catch (Exception e) { v = $"(can't be read: {e.GetType().Name})"; }
            if (!string.IsNullOrEmpty(v)) text.Append($"{label + ":",-14}{v}\r\n");
        }
        string Date(DateTime d) => d.ToString("MMM d, yyyy, h:mm:ss tt", CultureInfo.InvariantCulture);
        Line("Version", () => StartViewModel.VersionNumber);
        Line("When", () => Date(now));
        Line("System", () => RuntimeInformation.OSDescription);
        Line("Text size", () => UiScale.Current.ToString("P0", CultureInfo.InvariantCulture));
        if (shell == null) Line("Page", () => "none: the window wasn't open yet");
        else
        {
            Line("Page", () => shell.CurrentPage switch
            {
                null => "none",
                PageViewModel p => $"{p.Title} ({p.GetType().Name})",
                var p => p.GetType().Name,
            });
            if (shell.Session is { } s)
            {
                Line("Team", () => s.HumanTeam.FullName + (s.Employed ? "" : " (out of work)"));
                Line("Game date", () => s.Today.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture));
                Line("Seed", () => s.Seed.ToString(CultureInfo.InvariantCulture));
                Line("Save file", () => s.Save?.Path ?? "none");
                Line("Last saved", () => s.LastSavedAt == default ? "not yet" : Date(s.LastSavedAt));
            }
            else Line("Career", () => "none open");
        }
        text.Append($"\r\nThe error:\r\n{error}\r\n");
        try
        {
            if (File.Exists(Log.FilePath) && File.ReadLines(Log.FilePath).TakeLast(LoggedLines).ToList() is { Count: > 0 } lines)
                text.Append($"\r\nThe last errors the game caught and carried on from ({Path.GetFileName(Log.FilePath)}):\r\n{string.Join("\r\n", lines)}\r\n");
        }
        catch (Exception) { }
        return text.ToString();
    }

    private static IEnumerable<FileInfo> All(string folder) => new DirectoryInfo(folder).EnumerateFiles("crash-*.txt")
        .Where(f => Name().IsMatch(f.Name)).OrderByDescending(f => f.Name, StringComparer.Ordinal);

    /// <summary>When it happened, by its name: the file's own time moves when somebody adds a note to it.</summary>
    public static DateTime When(FileInfo report) =>
        DateTime.TryParseExact(report.Name, "'crash-'yyyy-MM-dd-HHmmss'.txt'", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : report.LastWriteTime;

    /// <summary>The newest report, unless it or a later one has been opened or dismissed.</summary>
    public static FileInfo? Unread()
    {
        try
        {
            return Folders().Where(Directory.Exists).SelectMany(All).MaxBy(f => f.Name, StringComparer.Ordinal) is { } f
                && string.CompareOrdinal(f.Name, AppSettings.Current.CrashSeen) > 0 ? f : null;
        }
        catch (Exception e) { Log.Caught("CrashReport.Unread", e); return null; }
    }

    public static void Seen(FileInfo report)
    {
        AppSettings.Current.CrashSeen = report.Name;
        AppSettings.Current.Save();
    }
}
