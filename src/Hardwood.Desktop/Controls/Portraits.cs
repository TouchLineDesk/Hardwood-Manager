using Avalonia;
using Avalonia.Media.Imaging;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Optional rendered portraits (player cards) stored next to the save:
/// <c>&lt;save folder&gt;\&lt;save name&gt;-portraits\&lt;playerId&gt;.png</c>, e.g.
/// <c>Documents\Hardwood Manager\career-portraits\123.png</c>.
/// When a file exists the app shows it; otherwise the procedural avatar is drawn.
/// The game draws these itself (see <see cref="Hardwood.Desktop.Portraits.PortraitService"/>); as each batch is
/// written, <see cref="Invalidate"/> drops those players from the cache and on-screen avatars and cards redraw.
/// </summary>
public static class Portraits
{
    private static readonly Dictionary<int, Bitmap?> Cache = new();

    /// <summary>The card's design units (<see cref="Hardwood.Desktop.Portraits.CardRenderer"/>: 228x342) and the head square small avatars show.</summary>
    public static readonly Size CardUnits = new(Hardwood.Desktop.Portraits.CardRenderer.UW, Hardwood.Desktop.Portraits.CardRenderer.UH);
    public static readonly Rect HeadSquare = new(Hardwood.Desktop.Portraits.CardRenderer.HeadSquare.Left, Hardwood.Desktop.Portraits.CardRenderer.HeadSquare.Top,
        Hardwood.Desktop.Portraits.CardRenderer.HeadSquare.Width, Hardwood.Desktop.Portraits.CardRenderer.HeadSquare.Height);

    public static string? Folder { get; private set; }

    /// <summary>Raised (on the UI thread) when portraits on disk changed; avatars and cards redraw.</summary>
    public static event Action? Changed;

    static Portraits() => PixelArt.PixelTones.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => Changed?.Invoke(), Avalonia.Threading.DispatcherPriority.Background);

    /// <summary>Folder used for a save path (created on demand by the card pipeline, not by the app).</summary>
    public static string FolderFor(string savePath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savePath)) ?? ".", Path.GetFileNameWithoutExtension(savePath) + "-portraits");

    public static void UseSave(string? savePath)
    {
        Folder = savePath == null ? null : FolderFor(savePath);
        Reload();
    }

    /// <summary>Drop cached images so changed files on disk are read again.</summary>
    public static void Reload()
    {
        foreach (var bmp in Cache.Values) bmp?.Dispose();
        Cache.Clear();
        foreach (var bmp in ArtCache.Values) bmp?.Dispose();
        ArtCache.Clear();
    }

    /// <summary>Visual run V4: pixel players or faces was chosen: everything on screen is drawn again.</summary>
    public static void Redraw() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { Reload(); Changed?.Invoke(); }, Avalonia.Threading.DispatcherPriority.Background);

    /// <summary>Drop these players' cached images (their files were just redrawn) and tell the UI to redraw.</summary>
    public static void Invalidate(IEnumerable<int> playerIds)
    {
        // Always hop onto the UI thread as a posted job: the portrait service reports from the thread pool, and redrawing
        // in the middle of a render pass crashes Avalonia ("Visual was invalidated during the render pass"; CI, Nov 10).
        var ids = playerIds.ToList();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => InvalidateNow(ids), Avalonia.Threading.DispatcherPriority.Background);
    }

    private static void InvalidateNow(IEnumerable<int> playerIds)
    {
        bool any = false;
        foreach (var id in playerIds)
        {
            any = true;
            if (Cache.Remove(id, out var bmp)) bmp?.Dispose();
            if (ArtCache.Remove(id, out var art)) art?.Dispose();
        }
        if (any) Changed?.Invoke();
    }

    /// <summary>Danny, Dec 3: the badge-free copy the collector card shows (its own CA / PA badge says the potential).</summary>
    public static string ArtFile(int playerId) => playerId + ".art.png";
    /// <summary>Visual run V4: the pixel cards' own files, beside the ones with faces, so changing the setting shows the other at once.</summary>
    public static string PixelFile(int playerId) => playerId + ".px.png";
    public static string PixelArtFile(int playerId) => playerId + ".px.art.png";
    private static readonly Dictionary<int, Bitmap?> ArtCache = new();

    /// <summary>The badge-free art, or none (the card then draws the procedural face): falling back to the full portrait would
    /// put its POT hexagon beside the card's own CA / PA badge (review: retired players keep their last, older portrait).</summary>
    public static Bitmap? GetArt(int playerId)
    {
        if (Folder == null) return null;
        if (ArtCache.TryGetValue(playerId, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            var file = Path.Combine(Folder, AppSettings.Current.PixelCards ? PixelArtFile(playerId) : ArtFile(playerId));
            if (File.Exists(file)) { using var fs = File.OpenRead(file); bmp = new Bitmap(fs); }
        }
        catch (Exception) { bmp = null; }
        ArtCache[playerId] = bmp;
        if (bmp == null && AppSettings.Current.PixelCards) Hardwood.Desktop.Portraits.PortraitService.Instance.Want(playerId);
        return bmp;
    }

    public static Bitmap? Get(int playerId)
    {
        if (Folder == null) return null;
        if (Cache.TryGetValue(playerId, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            var file = Path.Combine(Folder, AppSettings.Current.PixelCards ? PixelFile(playerId) : playerId + ".png");
            if (File.Exists(file))
            {
                using var fs = File.OpenRead(file);
                bmp = new Bitmap(fs);
            }
        }
        catch (Exception)
        {
            bmp = null; // a half-written or corrupt file falls back to the avatar
        }
        Cache[playerId] = bmp;
        if (bmp == null && AppSettings.Current.PixelCards) Hardwood.Desktop.Portraits.PortraitService.Instance.Want(playerId);
        return bmp;
    }
}
