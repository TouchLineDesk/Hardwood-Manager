using Avalonia.Media.Imaging;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Graphics;

/// <summary>
/// The logo pack chosen in settings: finds a club's image and keeps the decoded bitmaps.
/// Clubs without a matching file keep the drawn crest.
/// </summary>
public static class LogoPackService
{
    private static LogoPack? _pack;
    private static string? _root;
    private static readonly Dictionary<int, string?> Matches = new();
    private static readonly Dictionary<string, Bitmap?> Bitmaps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every club in the current game, so short names (nickname, abbreviation) only match when unique.</summary>
    public static IReadOnlyCollection<Team>? AllTeams { get; private set; }

    /// <summary>Raised after the folder or the club list changes, so crests redraw.</summary>
    public static event Action? Changed;

    public static LogoPack Pack
    {
        get
        {
            var root = AppSettings.Current.LogoFolder;
            if (_pack == null || _root != root) { _pack = LogoPack.Scan(root); _root = root; Matches.Clear(); ChannelsRead = Hardwood.Core.Presentation.Broadcasters.Use(root); }
            return _pack;
        }
    }

    /// <summary>Run 356: the folder's own broadcasters.json: null (none), true (in use), false (there, but it doesn't read).</summary>
    public static bool? ChannelsRead { get; private set; }

    public static void UseTeams(IEnumerable<Team>? teams)
    {
        AllTeams = teams?.DistinctBy(t => t.Id).ToList();
        _ = Pack;   // run 356: a career opens with the folder's own TV channels read
        Matches.Clear();
        Changed?.Invoke();
    }

    /// <summary>Rescan the folder (after the setting changes or files are added).</summary>
    public static void Reload()
    {
        _pack = null; Matches.Clear();
        GraphicsPackService.Reload();
        foreach (var b in Bitmaps.Values) b?.Dispose();
        Bitmaps.Clear(); Dark.Clear();
        Changed?.Invoke();
    }

    public static string? FileFor(Team team)
    {
        var pack = Pack;
        // The chosen logo pack wins; then Danny's graphics pack for real NBA teams and college programs (#350).
        if (!Matches.TryGetValue(team.Id, out var f)) Matches[team.Id] = f = pack.Find(team, AllTeams) ?? GraphicsPackService.LogoFor(team);
        return f;
    }

    public static Bitmap? BitmapFor(Team team) => FileFor(team) is { } file ? BitmapForFile(file) : null;

    /// <summary>The decoded image for a pack file (kept until <see cref="Reload"/>), or null if it can't be read.</summary>
    public static Bitmap? BitmapForFile(string file)
    {
        if (Bitmaps.TryGetValue(file, out var b)) return b;
        try { b = new Bitmap(file); } catch (Exception) { b = null; }
        return Bitmaps[file] = b;
    }

    private static readonly Dictionary<Bitmap, bool> Dark = new();
    /// <summary>Run 357: the logo's ink is so dark it would vanish on the game's dark pages (the mean of its solid pixels).</summary>
    public static bool IsDark(Bitmap b)
    {
        if (Dark.TryGetValue(b, out var dark)) return dark;
        try
        {
            const int n = 24;
            using var small = new WriteableBitmap(new Avalonia.PixelSize(n, n), new Avalonia.Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
            using var target = new RenderTargetBitmap(new Avalonia.PixelSize(n, n));
            using (var ctx = target.CreateDrawingContext()) ctx.DrawImage(b, new Avalonia.Rect(b.Size), new Avalonia.Rect(0, 0, n, n));
            using var fb = small.Lock();
            target.CopyPixels(fb, Avalonia.Platform.AlphaFormat.Premul);
            double sum = 0; int count = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int px = System.Runtime.InteropServices.Marshal.ReadInt32(fb.Address, y * fb.RowBytes + x * 4);
                    if (((px >> 24) & 255) < 160) continue;
                    sum += 0.114 * (px & 255) + 0.587 * ((px >> 8) & 255) + 0.299 * ((px >> 16) & 255); count++;
                }
            dark = count > 0 && sum / count < 70;
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LogoPackService.IsDark", e); }
        return Dark[b] = dark;
    }

    /// <summary>How many of these clubs have a logo in the pack.</summary>
    public static int Matched(IEnumerable<Team> teams) => teams.Count(t => FileFor(t) != null);
}
