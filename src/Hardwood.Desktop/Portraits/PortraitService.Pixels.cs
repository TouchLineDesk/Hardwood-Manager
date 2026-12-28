using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.Portraits;

/// <summary>
/// Visual run V4: the pixel cards. Your squad's and your league's are drawn as the career opens; anybody else's when a page first shows him (a world has some 13,000 players, and most are never looked at),
/// with the same pixel man drawn plainly in his place for the moment it takes. A card already drawn is drawn again when it would look different. No face pack is needed.
/// </summary>
public sealed partial class PortraitService
{
    /// <summary>Tests: draw nothing (hundreds of them open a career).</summary>
    public static bool Off { get; set; }

    public const string PixelStateFile = "portraits-pixel.json";
    /// <summary>Cards drawn before the loop looks again at who is on screen.</summary>
    private const int Batch = 16;

    // All of these are touched on the UI thread only; the background work gets its own copies.
    private readonly HashSet<int> _wanted = new();
    private Dictionary<int, PortraitCard> _pixelCards = new();
    private List<PortraitCard> _early = new();
    private readonly HashSet<int> _retired = new();
    private string _pixelFolder = "";
    private string? _pixelRoot;
    private bool _pixelsRunning, _look, _scanning;
    /// <summary>What each card in <c>_bookFolder</c> was drawn as (its key), read from the state file once and handed to the background work a batch at a time.</summary>
    private Dictionary<string, string> _book = new();
    private string _bookFolder = "", _wantedFolder = "";
    /// <summary>A face pack that couldn't be read: the cards are drawn without it, until the folder is looked at again.</summary>
    private string? _badRoot;
    /// <summary>Whether the game is being played on another thread, set by the main window: then nothing here reads it, and the window asks again when it is done.</summary>
    public static Func<bool>? Busy { get; set; }

    /// <summary>The last pixel run (tests can await it).</summary>
    public Task CurrentPixels { get; private set; } = Task.CompletedTask;

    /// <summary>A page shows a man who has no card yet.</summary>
    public void Want(int playerId)
    {
        // (Someone the last copy of the game didn't have, a player made since, or a recruit, stays asked for: the next copy may.)
        if (Off || !_wanted.Add(playerId)) return;
        if (_pixelCards.ContainsKey(playerId) && Controls.Portraits.Folder == _pixelFolder) StartPixels();
    }

    private void RequestPixels(GameSession session, string savePath, string faceFolder)
    {
        // UI thread: a copy of what every card shows, so nothing below reads the game while it plays on.
        var folder = Controls.Portraits.FolderFor(savePath);
        if (folder != _wantedFolder) { _wanted.Clear(); _wantedFolder = folder; }   // another career's men
        bool pack = faceFolder != _badRoot && FaceLibrary.LooksLikePack(faceFolder);
        if (pack && (_library == null || _libraryRoot != faceFolder))
        {
            _next = session;
            if (!_scanning) { _scanning = true; CurrentPixels = ScanFirst(faceFolder); }
            return;
        }
        if (pack) AssignFaces(session, _library!);
        var league = session.League; var world = session.World;
        var prospects = session.Phase == SessionPhase.Offseason ? session.Offseason?.Prospects : null;
        var college = world.College?.Programs ?? new List<Team>();
        var cards = PortraitCard.For(league, prospects, world.Clubs.Concat(college), Graphics.LogoPackService.FileFor, AppSettings.Current.CardJerseys, Graphics.GraphicsPackService.PhotoFor, session.Today);
        _pixelCards = new(cards.Count);
        foreach (var c in cards) _pixelCards[c.PlayerId] = c;
        foreach (var p in world.Players) if (!_pixelCards.ContainsKey(p.Id)) _pixelCards[p.Id] = PortraitCard.One(p, null, null, false, Graphics.GraphicsPackService.PhotoFor, session.Today);
        _retired.Clear();
        foreach (var p in league.Retired)
            if (!_pixelCards.ContainsKey(p.Id)) { _pixelCards[p.Id] = RetiredCard(session, p); _retired.Add(p.Id); }

        var mine = session.HumanTeam.Roster.Select(p => p.Id).ToHashSet();
        var early = (session.InNabl ? league.Teams : world.LeagueOf(session.HumanTeam)?.Clubs ?? new List<Team>()).SelectMany(t => t.Roster).Select(p => p.Id).ToHashSet();
        _early = cards.Where(c => mine.Contains(c.PlayerId)).Concat(cards.Where(c => early.Contains(c.PlayerId) && !mine.Contains(c.PlayerId))).ToList();
        _pixelFolder = folder; _pixelRoot = pack ? faceFolder : null;
        _look = true;
        StartPixels();
    }

    private Task _loop = Task.CompletedTask;
    /// <summary>The career waiting for the face pack to be read (once, in the background).</summary>
    private GameSession? _next;
    private async Task ScanFirst(string root)
    {
        try
        {
            SetStatus("Portraits: scanning faces…");
            _library = await Task.Run(() => FaceLibrary.Scan(root)); _libraryRoot = root;
        }
        catch (Exception ex) { Hardwood.Core.Diagnostics.Log.Caught("PortraitService.Pixels", ex); _badRoot = root; }
        finally { _scanning = false; }
        SetStatus("");
        var session = _next; _next = null;
        if (Busy?.Invoke() == true) return;
        try { Request(session); }
        catch (Exception ex) { Hardwood.Core.Diagnostics.Log.Caught("PortraitService.Pixels", ex); }
        await _loop;   // (not CurrentPixels: that may be this very task)
    }

    /// <summary>A retired man wears the shirt of the club he played most for, and stays the age players retire at.</summary>
    private static PortraitCard RetiredCard(GameSession session, Player p)
    {
        Team? club = null;
        if (session.League.Careers.TryGetValue(p.Id, out var c) && c.GamesByTeam.Count > 0)
        {
            int id = c.GamesByTeam.OrderByDescending(g => g.Value).ThenBy(g => g.Key).First().Key;
            club = session.League.Teams.FirstOrDefault(t => t.Id == id);
        }
        var card = PortraitCard.One(p, club == null ? null : CrestSpec.Of(club, Graphics.LogoPackService.FileFor), club, AppSettings.Current.CardJerseys, Graphics.GraphicsPackService.PhotoFor, session.Today);
        return card with { Seed = card.Seed! with { Age = Math.Min(card.Seed.Age, 38) } };
    }

    private void StartPixels()
    {
        if (_pixelsRunning) return;
        _pixelsRunning = true;
        _loop = PixelLoop();
        if (!_scanning) CurrentPixels = _loop;
    }

    private async Task PixelLoop()
    {
        try
        {
            await Task.Yield();   // (asked for in the middle of a page being drawn: begin after it)
            var queue = new Queue<PortraitCard>(); int total = 0, done = 0, failed = 0;
            while (AppSettings.Current.PixelCards && !Off)
            {
                string folder = _pixelFolder;
                if (folder != _bookFolder)
                {
                    var file = Path.Combine(folder, PixelStateFile); var read = await Task.Run(() => ReadBook(folder, file));
                    if (folder != _pixelFolder) continue;
                    (_book, _bookFolder) = (read, folder);
                }
                var state = _book;
                if (_look)
                {
                    _look = false;
                    var (cards, early, retired, root) = (_pixelCards, _early, _retired.ToHashSet(), _pixelRoot);
                    var stale = await Task.Run(() =>
                    {
                        // Your league, then whoever has a card already and would look different now. A retired man keeps the card he retired with, until the drawing itself changes.
                        var ids = early.Select(c => c.PlayerId).ToHashSet();
                        var had = state.Keys.Select(k => int.TryParse(k, out int id) ? id : -1).Where(id => !ids.Contains(id) && cards.ContainsKey(id)
                            && (!retired.Contains(id) || !state[id.ToString(System.Globalization.CultureInfo.InvariantCulture)].StartsWith($"{PixelCards.Style}{PixelCards.Version}|", StringComparison.Ordinal))).Select(id => cards[id]);
                        return early.Concat(had).Where(c => Stale(c, folder, state, root != null)).ToList();
                    });
                    if (_look) continue;
                    queue = new(stale); total = queue.Count; done = 0;
                }
                var now = _wanted.Where(_pixelCards.ContainsKey).Take(Batch).Select(id => _pixelCards[id]).ToList();
                foreach (var c in now) _wanted.Remove(c.PlayerId);
                while (now.Count < Batch && queue.Count > 0) { now.Add(queue.Dequeue()); done++; }
                if (now.Count == 0) break;
                var faces = _pixelRoot;
                var drawn = await Task.Run(() => DrawPixels(now, folder, state, faces));
                failed += now.Count - drawn.Count;
                Controls.Portraits.Invalidate(drawn);
                if (AppSettings.Current.PixelCards) SetStatus(done < total ? $"Portraits: drawing {done}/{total}" : "");
            }
            if (AppSettings.Current.PixelCards) SetStatus(failed > 0 ? $"Portraits: {failed} card{(failed == 1 ? "" : "s")} couldn't be drawn" : "");
        }
        catch (Exception ex) { Hardwood.Core.Diagnostics.Log.Caught("PortraitService.Pixels", ex); SetStatus("Portraits: " + ex.Message); }
        finally { _pixelsRunning = false; }
    }

    private static bool Stale(PortraitCard c, string folder, Dictionary<string, string> state, bool pack) =>
        !state.TryGetValue(c.PlayerId.ToString(System.Globalization.CultureInfo.InvariantCulture), out var k) || k != PixelCards.Key(c, pack) || !File.Exists(Path.Combine(folder, Controls.Portraits.PixelFile(c.PlayerId)));

    private static List<int> DrawPixels(List<PortraitCard> cards, string folder, Dictionary<string, string> state, string? root)
    {
        Directory.CreateDirectory(folder);
        var drawn = new List<int>();
        foreach (var c in cards)
        {
            try
            {
                PixelCards.RenderPairToFiles(c, root, Path.Combine(folder, Controls.Portraits.PixelFile(c.PlayerId)), Path.Combine(folder, Controls.Portraits.PixelArtFile(c.PlayerId)));
                state[c.PlayerId.ToString(System.Globalization.CultureInfo.InvariantCulture)] = PixelCards.Key(c, root != null);
                drawn.Add(c.PlayerId);
            }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("PortraitService.Pixels", e); }
        }
        // (A locked file, by a virus scanner or OneDrive, costs nothing: the book is written again with the next cards, and a card it lacks is drawn again next time.)
        try { SaveState(Path.Combine(folder, PixelStateFile), state); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Hardwood.Core.Diagnostics.Log.Caught("PortraitService.Pixels", e); }
        return drawn;
    }

    /// <summary>The state file, and every card on disk it doesn't know (the game closed in between, or the file was lost): those are drawn again.</summary>
    private static Dictionary<string, string> ReadBook(string folder, string file)
    {
        var book = LoadState(file);
        if (Directory.Exists(folder))
            foreach (var f in Directory.EnumerateFiles(folder, "*.px.png")) book.TryAdd(Path.GetFileName(f)[..^".px.png".Length], "");
        return book;
    }
}
