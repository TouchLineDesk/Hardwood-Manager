using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Game night part 2 (run 514, broadcast package item 3): the score bug's pop-ups and the scores ticker on the disc court.
/// A pop-up (a player's line at 20, a run, a made three, a milestone) is worked out when the engine plays a possession and
/// shown when that possession has played out on screen, never ahead of the picture. It stays about 4 s (wall clock); a more
/// important one replaces it, a less important one waits its turn only if it is still fresh. A run or a milestone opens with the
/// team-colour replay wipe across the court. The ticker shows the day's other games in your league at your game's point.
/// </summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>How long a pop-up stays, and how long before a less important one may replace it.</summary>
    public static readonly TimeSpan PopHold = TimeSpan.FromSeconds(4), PopFresh = TimeSpan.FromSeconds(1.5);

    private static readonly Avalonia.Media.Immutable.ImmutableSolidColorBrush PopGold = new(0xFFF2B632);
    private readonly BugPops _pops = new();
    private BugPop? _pendingPop;
    private DateTime _popShownAt, _popUntil;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(PopOpacity), nameof(PopVisible))] private bool _popUp;
    /// <summary>Shown unless a sheet (box score, shots, flow) is open over the court.</summary>
    public bool PopVisible => PopUp && !SheetOpen && !ShowBreak;
    /// <summary>The pop-up fades in and out (0.3 s) rather than blinking.</summary>
    public double PopOpacity => PopUp ? 1 : 0;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PopKicker), nameof(PopHead), nameof(PopSub))] private BugPop? _pop;
    // Read through here so the card's bindings never meet a null pop.
    public string PopKicker => Pop?.Kicker ?? "";
    public string PopHead => Pop?.Head ?? "";
    public string PopSub => Pop?.Sub ?? "";
    [ObservableProperty] private IBrush _popFill = Brushes.Black;
    [ObservableProperty] private IBrush _popInk = Brushes.White;
    /// <summary>Run 544: gold, or the headline's ink on a club colour gold doesn't read on (the Spurs' silver).</summary>
    [ObservableProperty] private IBrush _popKickerInk = Brushes.White;
    /// <summary>Counts the replay wipes asked for; the view plays one each time it moves.</summary>
    [ObservableProperty] private int _wipeTick;
    [ObservableProperty] private IBrush _wipeA = Brushes.Black;
    [ObservableProperty] private IBrush _wipeB = Brushes.White;
    /// <summary>Every pop-up shown this game, for tests.</summary>
    public List<BugPop> PopsForTest { get; } = new();

    /// <summary>Show a pop-up (when the possession it came from has played out).</summary>
    public void ShowPop(BugPop? p, DateTime? now = null)
    {
        if (p == null) return;
        var t = now ?? DateTime.UtcNow;
        if (PopUp && Pop is { } cur && t < _popUntil && cur.Priority > p.Priority && t < _popShownAt + PopFresh) return;
        var team = p.Home ? HomeTeam : AwayTeam;
        var (fill, ink, _, _) = GameNightViewModel.Colours(team);
        PopFill = fill; PopInk = ink;
        PopKickerInk = fill is ISolidColorBrush f && ThemeService.Contrast(f.Color, PopGold.Color) >= 3 ? PopGold : ink;
        Pop = p; PopUp = true; _popShownAt = t; _popUntil = t + PopHold;
        PopsForTest.Add(p);
        // Review: the pop goes when its time is up whether or not the frames run (paused, Step, a break).
        if (now == null)
            try { Avalonia.Threading.DispatcherTimer.RunOnce(() => TickPop(), PopHold + TimeSpan.FromMilliseconds(50)); }
            catch (Exception) { /* no dispatcher (a core test): the frames or the next possession clear it */ }
        if (p.Kind is BugPopKind.Run or BugPopKind.Milestone)
        {
            // H912 (run 564): two clubs in one colour still wipe in two; the pop-up keeps the club's own, as the score bug beside it does.
            IBrush home = GameNightViewModel.Colours(HomeTeam).Fill, away = GameNightViewModel.Colours(AwayTeam, HomeTeam).Fill;
            (WipeA, WipeB) = p.Home ? (home, away) : (away, home);
            WipeTick++;
        }
    }

    /// <summary>Each frame: the pop-up goes when its time is up.</summary>
    private void TickPop(DateTime? now = null)
    {
        if (PopUp && (now ?? DateTime.UtcNow) >= _popUntil) PopUp = false;
    }

    /// <summary>Sim to end, the final or a board: no pop-up left over.</summary>
    private void ClearPop() { PopUp = false; _pendingPop = null; PixelHonour = null; }

    // ---- The scores ticker ----

    [ObservableProperty] private string _courtTickerLabel = "";
    [ObservableProperty] private string _courtTickerText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CourtTickerVisible))] private bool _hasCourtTicker;
    /// <summary>Shown on the court only: not under a sheet, the break card or the desk.</summary>
    public bool CourtTickerVisible => HasCourtTicker && !SheetOpen && !ShowBreak;
    private List<string> _courtItems = new();
    private int _courtAt = -1;

    /// <summary>The ticker's games at this point of your game (refreshed when a period ends), one at a time with the
    /// ticker's cadence.</summary>
    private void UpdateCourtTicker()
    {
        if (IsNationalGame) { HasCourtTicker = false; return; }
        // Playing period p (or at the break before it), p - 1 periods are done; overtime counts as the last period.
        int done = _live.Complete ? _live.Result.Periods : Math.Min(_live.Result.Periods, Math.Max(0, _live.Period - 1));
        int key = _live.Complete ? 999 : done;
        if (key != _courtAt)
        {
            _courtAt = key;
            try
            {
                var (label, items) = Session.CourtTicker(HomeTeam, AwayTeam, _played, done, _live.Complete);
                CourtTickerLabel = label; _courtItems = items;
            }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("LiveGame.CourtTicker", e); _courtItems = new(); }
        }
        HasCourtTicker = _courtItems.Count > 0;
        if (!HasCourtTicker) { CourtTickerText = ""; return; }
        // Two games at a time (they fit the narrowest court at big text), moving on with the ticker's cadence.
        int per = Math.Min(2, _courtItems.Count);
        int start = (_tickerIndex * per) % _courtItems.Count;
        CourtTickerText = string.Join("     ", Enumerable.Range(0, per).Select(i => _courtItems[(start + i) % _courtItems.Count]));
    }
}
