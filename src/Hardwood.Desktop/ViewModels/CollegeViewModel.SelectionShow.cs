using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>A side of the matchup on the reveal card: the seed medallion, the crest, the school, its record and its bid.</summary>
public sealed record ScreenSide(string Seed, Team? Team, string School, string Record, string Tag, bool Mine)
{
    public bool HasTeam => Team != null;
    public bool HasTag => Tag.Length > 0;
    /// <summary>The top four seed lines get the gold medallion (the board's look, run 509).</summary>
    public bool TopLine => int.TryParse(Seed, out var n) && n <= 4;
    public IBrush SeedFill => TopLine ? SelectionLook.Gold : SelectionLook.Chip;
    public IBrush SeedInk => TopLine ? SelectionLook.GoldInk : Brushes.White;
    /// <summary>An automatic bid (a conference champion) reads blue, the last four in and the First Four gold, an at-large grey-gold.</summary>
    public IBrush TagFill => Tag.EndsWith("CHAMPION", StringComparison.Ordinal) ? SelectionLook.Chip : SelectionLook.AtLargeFill;
    public IBrush TagInk => Tag.EndsWith("CHAMPION", StringComparison.Ordinal) ? SelectionLook.AutoInk : SelectionLook.AtLargeInk;
    public IBrush Edge => Mine ? SelectionLook.Gold : Brushes.Transparent;
}

/// <summary>One line of a board slot: a seed and a school, or a dash until it's revealed.</summary>
public sealed record ScreenSlotRow(string Seed, string Name, bool Shown, bool Mine)
{
    public IBrush Ink => !Shown ? SelectionLook.Hidden : Mine ? SelectionLook.Gold : Brushes.White;
    /// <summary>Run 520 (layout gate): a long First Four pair ("UNC Greensboro / Tarleton State") shrinks to fit its slot
    /// rather than being cut.</summary>
    public double Size => Math.Max(10.5, 14 * Math.Min(1.0, 28.0 / Math.Max(1, Name.Length)));
}

/// <summary>A slot of the board beside the card: a pairing of the region (or the First Four, or a No. 1 seed), shown once revealed.</summary>
public sealed record ScreenBoardRow(List<ScreenSlotRow> Rows, bool Shown, bool Now, bool Mine)
{
    public double Fade => Shown ? 1.0 : 0.55;
    public IBrush Ring => Now ? SelectionLook.Gold : Mine && Shown ? SelectionLook.MineRing : Brushes.Transparent;
}

/// <summary>A region tab above the card: the region on screen is lit; pressing one jumps to its first game.</summary>
public sealed record ShowTab(string Label, int Region, bool On)
{
    public IBrush Fill => On ? SelectionLook.Gold : SelectionLook.Card;
    public IBrush Ink => On ? SelectionLook.GoldInk : Brushes.White;
}

/// <summary>The Selection Sunday board's colours (Danny's approved broadcast look, Dec 22: flat, HSN gold #f2b632).</summary>
public static class SelectionLook
{
    private static SolidColorBrush B(string c) => new(Color.Parse(c));
    public static readonly IBrush Gold = B("#F2B632"), GoldInk = B("#141007"), Chip = B("#2A3550"), Card = B("#1D2433"),
        Panel = B("#141B2E"), Ground = B("#0D1220"), Muted = B("#AEB7C6"), Hidden = B("#6B7690"),
        AutoInk = B("#C9D6F0"), AtLargeFill = B("#3A2F12"), AtLargeInk = B("#F2C94C"), MineRing = B("#8A6A1E");
}

/// <summary>
/// The Selection Show (B1, run 139; graphics-only since run 509, Danny's Dec 22 broadcast look): Selection Sunday as an
/// HSN board, no studio and no presenters. The beats come from
/// <see cref="SelectionShow.Build"/>; this keeps the place in the show per season while the game is open, drives
/// Reveal next / Autorun / Advance, and keeps the region reveal below in step (a region counts as revealed once its last
/// game has been shown).
/// </summary>
public sealed partial class CollegeViewModel
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CollegeSeason, System.Runtime.CompilerServices.StrongBox<int>> ShowAt = new();
    private List<ShowBeat> _beats = new();
    private CollegeSeason? _beatsFor;
    private DispatcherTimer? _autorun;

    [ObservableProperty] private bool _showOn;
    [ObservableProperty] private string _screenSite = "";
    [ObservableProperty] private string _screenRound = "";
    [ObservableProperty] private string _screenWhen = "";
    [ObservableProperty] private ScreenSide? _screenTop;
    [ObservableProperty] private ScreenSide? _screenBottom;
    [ObservableProperty] private bool _screenHasGame;
    [ObservableProperty] private string _screenTitle = "";
    [ObservableProperty] private string _screenBoardTitle = "";
    [ObservableProperty] private string _screenBoardSub = "";
    [ObservableProperty] private List<ScreenBoardRow> _screenBoard = new();
    [ObservableProperty] private string _bubbleText = "";
    [ObservableProperty] private string _bubbleSpeaker = "";
    [ObservableProperty] private bool _bubbleLeft = true;
    [ObservableProperty] private string _showProgress = "";
    [ObservableProperty] private bool _autorunning;
    [ObservableProperty] private bool _canShowNext;
    [ObservableProperty] private bool _canShowBack;
    /// <summary>The card's kicker: "EAST REGION · FIRST ROUND", "FIRST FOUR · DAYTON".</summary>
    [ObservableProperty] private string _screenKicker = "";
    /// <summary>Teams on the screen so far, of the 68 (the header's progress bar).</summary>
    [ObservableProperty] private int _showCount;
    [ObservableProperty] private List<ShowTab> _showTabs = new();
    /// <summary>Bumped on every step, so the view can play its snap-in (the card, the light sweep, the new slot).</summary>
    [ObservableProperty] private int _showStep;
    /// <summary>Run 528: a step the viewer hasn't seen snap in yet; the view plays it once the board is on screen.</summary>
    public bool ShowEntranceDue { get; set; }
    private (CollegeSeason, int)? _stepShown;
    public string ShowCountText => $"{ShowCount} of 68 revealed";
    /// <summary>The progress bar's fill, in pixels of its 220-pixel track.</summary>
    public double ShowCountWidth => 220.0 * Math.Clamp(ShowCount, 0, 68) / 68.0;
    partial void OnShowCountChanged(int value) { OnPropertyChanged(nameof(ShowCountText)); OnPropertyChanged(nameof(ShowCountWidth)); }
    public bool BubbleRight => !BubbleLeft;
    partial void OnBubbleLeftChanged(bool value) => OnPropertyChanged(nameof(BubbleRight));
    public string AutorunText => Autorunning ? "Stop" : "Autorun";
    partial void OnAutorunningChanged(bool value) => OnPropertyChanged(nameof(AutorunText));
    /// <summary>The region reveal below the show: only once the show is over (or skipped).</summary>
    public bool ShowRegions => ShowSelection && !ShowOn;
    partial void OnShowOnChanged(bool value) => OnPropertyChanged(nameof(ShowRegions));
    partial void OnShowSelectionChanged(bool value) => OnPropertyChanged(nameof(ShowRegions));

    /// <summary>Beats shown so far this season (1 = the open).</summary>
    private int ShowPosition(CollegeSeason s) => ShowAt.GetValue(s, _ => new System.Runtime.CompilerServices.StrongBox<int>(1)).Value;

    private void FillShow(CollegeWorld c)
    {
        var s = c.Season;
        int? me = Session.Employed && Session.InCollege ? Session.HumanTeam.Id : null;
        _beats = SelectionShow.Build(c, me);
        _beatsFor = s;
        bool over = RevealedRegions >= 4 || _beats.Count == 0;
        int at = Math.Min(ShowPosition(s), _beats.Count);
        ShowOn = !over;
        if (!ShowOn) { StopAutorun(); return; }
        var beat = _beats[Math.Max(0, at - 1)];
        ScreenSite = beat.Site;
        ScreenRound = beat.Round;
        ScreenWhen = beat.When;
        ScreenHasGame = beat.IsGame;
        ScreenTitle = beat.Kind switch
        {
            "Open" => "THE FIELD OF 68",
            "Close" => "THE FIELD IS SET",
            _ => "",
        };
        ScreenTop = beat.Top is { } t ? Side(c, t) : null;
        ScreenBottom = beat.Bottom is { } b ? Side(c, b) : null;
        ScreenKicker = beat.Kind switch
        {
            "First Four" => "FIRST FOUR · DAYTON",
            "Game" => $"{MadnessBracket.Regions[beat.Region].ToUpperInvariant()} REGION · FIRST ROUND",
            "Open" => "SELECTION SUNDAY",
            _ => "THE BRACKET IS OUT",
        };
        BubbleText = beat.Line;
        // The desk's line hangs off a name plate (no presenter on screen: Danny, Dec 22).
        BubbleSpeaker = $"{beat.Speaker.Name.ToUpperInvariant()} · {(beat.Speaker == SelectionShow.Host ? "HOST" : "ANALYST")}";
        BubbleLeft = beat.Speaker == SelectionShow.Host;
        ShowProgress = $"{at} of {_beats.Count}";
        CanShowNext = at < _beats.Count;
        CanShowBack = at > 1;
        ShowCount = _beats.Take(at).Where(x => x.IsGame).Sum(x => (x.Top!.TeamId > 0 ? 1 : 0) + (x.Bottom!.TeamId > 0 ? 1 : 0));
        int tabOn = beat.Kind == "First Four" ? -1 : beat.Region >= 0 ? beat.Region : -2;
        ShowTabs = (_beats.Any(x => x.Kind == "First Four") ? new[] { new ShowTab("FIRST FOUR", -1, tabOn == -1) } : Array.Empty<ShowTab>())
            .Concat(MadnessBracket.Regions.Select((r, i) => new ShowTab(r.ToUpperInvariant(), i, tabOn == i))).ToList();
        FillBoard(c, beat, at);
        // A refresh of the same step plays nothing.
        if (_stepShown != (s, at)) { _stepShown = (s, at); ShowEntranceDue = true; ShowStep++; }
    }

    private static ScreenSide Side(CollegeWorld c, ShowSide x) =>
        new(x.Seed.ToString(), x.TeamId > 0 ? c.Program(x.TeamId) : null, x.School, x.Record,
            x.TeamId <= 0 ? "" : x.Tag.Length > 0 ? x.Tag.ToUpperInvariant() : "AT-LARGE", x.Mine);

    /// <summary>The board beside the card: the current region's eight pairings in bracket order (the First Four's four
    /// games; the No. 1 seeds on the open and the close), each filled in once it has been on the card.</summary>
    private void FillBoard(CollegeWorld c, ShowBeat beat, int at)
    {
        var shownSoFar = _beats.Take(at).ToHashSet();
        ScreenSlotRow Row(ShowSide x, bool seen) => new(seen ? x.Seed.ToString() : "", seen ? x.School : "—", seen, seen && x.Mine);
        ScreenBoardRow Slot(ShowBeat x)
        {
            bool seen = shownSoFar.Contains(x);
            return new(new List<ScreenSlotRow> { Row(x.Top!, seen), Row(x.Bottom!, seen) }, seen, x == beat, x.Mine);
        }
        if (beat.Kind == "First Four")
        {
            ScreenBoardTitle = "FIRST FOUR";
            ScreenBoardSub = "DAYTON · PLAY-IN GAMES";
            ScreenBoard = _beats.Where(x => x.Kind == "First Four").Select(Slot).ToList();
            return;
        }
        if (beat.Region >= 0)
        {
            ScreenBoardTitle = $"{MadnessBracket.Regions[beat.Region].ToUpperInvariant()} REGION";
            ScreenBoardSub = "FIRST ROUND · BRACKET ORDER";
            ScreenBoard = _beats.Where(x => x.Kind == "Game" && x.Region == beat.Region).Select(Slot).ToList();
            return;
        }
        // The open and the close: the No. 1 seeds once they're out.
        ScreenBoardTitle = "THE NO. 1 SEEDS";
        ScreenBoardSub = beat.Kind == "Open" ? "STILL TO COME" : "THE TOP LINE";
        ScreenBoard = _beats.Where(x => x.Kind == "Game" && x.Pair == 0).Select(x =>
        {
            bool seen = shownSoFar.Contains(x);
            var rows = new List<ScreenSlotRow> { new(seen ? "1" : "", seen ? x.Top!.School : "—", seen, seen && x.Top!.Mine),
                new("", MadnessBracket.Regions[x.Region].ToUpperInvariant() + " REGION", true, false) };
            return new ScreenBoardRow(rows, seen, false, x.Top!.Mine);
        }).ToList();
    }

    [RelayCommand]
    private void ShowNext()
    {
        if (Shell.IsBusy || Session.World.College is not { } c || !c.Season.Selected || !ReferenceEquals(c.Season, _beatsFor)) return;
        var box = ShowAt.GetValue(c.Season, _ => new System.Runtime.CompilerServices.StrongBox<int>(1));
        if (box.Value >= _beats.Count) { ShowAdvance(); return; }
        box.Value++;
        MarkRevealed(c, box.Value);
        FillBracket();
        if (box.Value >= _beats.Count) StopAutorun();
    }

    /// <summary>Back: the game before (what's been revealed stays revealed below).</summary>
    [RelayCommand]
    private void ShowBack()
    {
        StopAutorun();
        if (Shell.IsBusy || Session.World.College is not { } c || !c.Season.Selected || !ReferenceEquals(c.Season, _beatsFor)) return;
        var box = ShowAt.GetValue(c.Season, _ => new System.Runtime.CompilerServices.StrongBox<int>(1));
        if (box.Value <= 1) return;
        box.Value = Math.Min(box.Value, _beats.Count) - 1;
        FillBracket();
    }

    /// <summary>A region tab: jump to its first game (the First Four's first game for "FIRST FOUR").</summary>
    [RelayCommand]
    private void ShowJump(ShowTab? tab)
    {
        StopAutorun();
        if (tab == null || Shell.IsBusy || Session.World.College is not { } c || !c.Season.Selected || !ReferenceEquals(c.Season, _beatsFor)) return;
        int i = tab.Region < 0 ? _beats.FindIndex(x => x.Kind == "First Four") : _beats.FindIndex(x => x.Kind == "Game" && x.Region == tab.Region);
        if (i < 0) return;
        var box = ShowAt.GetValue(c.Season, _ => new System.Runtime.CompilerServices.StrongBox<int>(1));
        box.Value = i + 1;
        MarkRevealed(c, box.Value);
        FillBracket();
    }

    /// <summary>A region counts as revealed below once its last first-round game has been on the screen. The show's last
    /// beat (the close) hands over to the full reveal only on Advance, so the desk's line can be read.</summary>
    private void MarkRevealed(CollegeWorld c, int position)
    {
        var shown = _beats.Take(position).ToHashSet();
        int done = Enumerable.Range(0, 4).Count(r => _beats.Where(x => x.Kind == "Game" && x.Region == r).All(shown.Contains));
        var rev = Revealed.GetValue(c.Season, _ => new System.Runtime.CompilerServices.StrongBox<int>(0));
        rev.Value = Math.Max(rev.Value, Math.Min(done, 3));
    }

    [RelayCommand]
    private void ShowAutorun()
    {
        if (Autorunning) { StopAutorun(); return; }
        _autorun ??= new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
        _autorun.Tick -= AutorunTick;
        _autorun.Tick += AutorunTick;
        _autorun.Start();
        Autorunning = true;
    }

    private void AutorunTick(object? sender, EventArgs e)
    {
        // Review (run 139): never tick behind the player's back: off this page, while the game is advancing on its
        // worker thread, after a different save was loaded, or once the season has moved on.
        if (!ShowOn || !CanShowNext || Shell.IsBusy || !ReferenceEquals(Shell.CurrentPage, this) || Shell.Session == null
            || Session.World.College is not { } c || !ReferenceEquals(c.Season, _beatsFor)) { StopAutorun(); return; }
        ShowNext();
    }

    private void StopAutorun()
    {
        _autorun?.Stop();
        Autorunning = false;
    }

    /// <summary>Advance: finish the show and show the whole field (the same bracket the College page has always shown).</summary>
    [RelayCommand]
    private void ShowAdvance()
    {
        StopAutorun();
        if (Session.World.College is not { } c || !c.Season.Selected) return;
        ShowAt.GetValue(c.Season, _ => new System.Runtime.CompilerServices.StrongBox<int>(1)).Value = int.MaxValue / 2;
        RevealAll();
    }
}
