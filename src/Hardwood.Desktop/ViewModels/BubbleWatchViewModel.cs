using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 518: one team's card in a bubble column.</summary>
public sealed record BubbleCard(BubbleWatch.Team Team, bool Hit, string When = "tonight")
{
    public string School => Team.School;
    public string Line => $"{Team.Record} · NET {Team.Net} · Q1 {Team.Q1}";
    public string Mark => Team.MarkText;
    public bool HasMark => Team.Move != BubbleWatch.Mark.None;
    public IBrush MarkInk => Team.Move is BubbleWatch.Mark.In or BubbleWatch.Mark.Up ? Drawn.B("#34D399") : Drawn.B("#FF7B72");
    public bool Mine => Team.Mine;
    /// <summary>A card the night moved glows gold; your own program's is warm.</summary>
    public IBrush Bg => Hit ? Drawn.B("#3A3218") : Team.Mine ? Drawn.B("#262016") : Drawn.B("#1D2433");
    public IBrush NameInk => Team.Mine ? Drawn.B("#F2B632") : Brushes.White;
    /// <summary>Room for the name beside the YOU badge and the move.</summary>
    public double NameMax => 236 - (Team.Mine ? 46 : 0) - (HasMark ? 70 : 0);
    public string Tip => Team.Move switch
    {
        BubbleWatch.Mark.In => $"{School} moved into the field {When}.",
        BubbleWatch.Mark.Out => $"{School} dropped out of the field {When}.",
        BubbleWatch.Mark.Up => $"{School} moved up a band {When}.",
        BubbleWatch.Mark.Down => $"{School} moved down a band {When}.",
        _ => $"{School}: {Team.Record}, NET rank {Team.Net}, {Team.Q1} in Quadrant 1 games.",
    };
}

/// <summary>Run 518: one of the four columns (title in its band's colour along the top edge).</summary>
public sealed record BubbleColumn(string Title, IBrush Ring, IReadOnlyList<BubbleCard> Cards, string Empty)
{
    public bool HasEmpty => Cards.Count == 0;
}

/// <summary>Run 518: a bubble team's game that night.</summary>
public sealed record BubbleGame(string Head, string Line);

/// <summary>
/// Run 518 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Bubble watch",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the March Madness bubble as an HSN board: the last four byes, the last four
/// in, the first four out and the next four out, each team's record, NET and Q1 record as they stood; the bubble teams' games
/// that night, and with the results in, the moves (IN / OUT / UP / DOWN) and the banner (BUBBLE BURST when a bid is stolen).
/// The college coach's Standings tab; everything is read from the season's results (<see cref="CollegeWorld.Bubble"/>).
/// </summary>
public sealed partial class BubbleWatchViewModel : PageViewModel
{
    public BubbleWatchViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.BubbleWatchPage;

    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<BubbleColumn> _columns = Array.Empty<BubbleColumn>();
    [ObservableProperty] private IReadOnlyList<BubbleGame> _games = Array.Empty<BubbleGame>();
    [ObservableProperty] private string _kicker = "HSN · BUBBLE WATCH";
    [ObservableProperty] private string _daysLabel = "";
    [ObservableProperty] private string _daysValue = "";
    [ObservableProperty] private string _bannerTitle = "";
    [ObservableProperty] private string _bannerText = "";
    [ObservableProperty] private IBrush _bannerBg = Drawn.B("#FF5E5E");
    [ObservableProperty] private bool _hasBanner;
    [ObservableProperty] private string _gamesTitle = "";
    [ObservableProperty] private string _noGames = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _mine = "";
    [ObservableProperty] private string _flipText = "";
    [ObservableProperty] private string _flipTip = "";
    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private bool _canFlip;
    [ObservableProperty] private bool _canPrev;
    [ObservableProperty] private bool _canNext;
    /// <summary>Bumped whenever the board's data changes, so the view plays its snap-in.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>Run 528: an entrance the viewer hasn't seen yet; the view plays it once the board is on screen.</summary>
    public bool EntranceDue { get; set; }

    private DateOnly _date;
    private bool _results, _chosen;
    /// <summary>The day a night was picked by hand; a later day (or a new season) opens on its own night again.</summary>
    private DateOnly _chosenOn;
    private DateOnly? _prev, _next;
    /// <summary>Run 518 review: the night last drawn; the snap-in plays only when the night (or its side) changes.</summary>
    private (DateOnly, bool)? _shown;

    private CollegeWorld? World => Session is { Employed: true, InCollege: true } s ? s.World.College : null;

    public override void Refresh()
    {
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Bubble);
        var s = Session;
        if (_chosen && _chosenOn != s.Today) _chosen = false;
        if (!_chosen && World is { } cw && cw.BubbleNight(s.Today) is { } n) (_date, _results) = n;
        if (World is { } w && _date != default && !w.BubbleNights().Contains(_date)) { _chosen = false; _date = w.BubbleNight(s.Today)?.Date ?? default; }
        Draw();
    }

    [RelayCommand]
    private void Flip() { if (!CanFlip) return; _chosen = true; _chosenOn = Session.Today; _results = !_results; Draw(); }

    [RelayCommand]
    private void Prev() { if (_prev is not { } d) return; Go(d); }

    [RelayCommand]
    private void Next() { if (_next is not { } d) return; Go(d); }

    [RelayCommand]
    private void Tonight() { _chosen = false; Refresh(); }

    private void Go(DateOnly d)
    {
        _chosen = true; _chosenOn = Session.Today; _date = d;
        _results = World?.Season.Games.Any(g => g.Date == d && g.Played) ?? false;
        Draw();
    }

    private void Draw()
    {
        var cw = World;
        if (cw == null || _date == default)
        {
            HasBoard = false; Columns = Array.Empty<BubbleColumn>(); Games = Array.Empty<BubbleGame>(); HasBanner = false;
            DaysLabel = DaysValue = GamesTitle = NoGames = Mine = "";
            CanFlip = CanPrev = CanNext = false;
            Note = cw == null ? "Bubble watch shows for a college coach: March Madness's bubble, night by night." : "Bubble watch starts once the season's schedule is out.";
            Kicker = "HSN · BUBBLE WATCH";
            _shown = null; EntranceDue = false;
            return;
        }
        var b = cw.Bubble(_date, _results);
        _results = b.Results;
        HasBoard = true;
        bool played = cw.Season.Games.Any(g => g.Date == b.Date && g.Played && CollegeWorld.IsBubbleGame(g));
        CanFlip = played;
        FlipText = b.Results ? "Back to tip-off" : played ? "Final scores in" : "Scores after the games";
        var nights = cw.BubbleNights();
        int at = nights.IndexOf(b.Date);
        _prev = at > 0 ? nights[at - 1] : null;
        _next = at >= 0 && at < nights.Count - 1 ? nights[at + 1] : null;
        CanPrev = _prev != null; CanNext = _next != null;

        bool tournaments = cw.Season.Games.Any(g => g.Date == b.Date && g.Stage == "Conference tournament");
        string phase = b.Selected ? "SELECTION SUNDAY" : tournaments ? "CHAMPIONSHIP WEEK" : b.Date.Month is 2 or 3 ? "THE STRETCH" : "EARLY BRACKETOLOGY";
        string day = b.Date.ToDateTime(TimeOnly.MinValue).ToString("dddd, MMMM d", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
        Kicker = $"HSN · {phase} · {day}{(b.Results ? " · FINAL" : "")}";
        int days = b.DaysToSelection;
        (DaysLabel, DaysValue) = b.Selected ? ("SELECTION SUNDAY", "FIELD SET") : days == 0 ? ("SELECTION SUNDAY", "TODAY") : ("SELECTION SUNDAY IN", Drawn.Plural(days, "DAY", "DAYS"));

        // Run 518 review: "tonight" only for last night's results (or today's); an older night is "that night".
        string when = b.Date >= Session.Today.AddDays(-1) ? "tonight" : "that night";
        var rings = new Dictionary<BubbleWatch.Band, string> { [BubbleWatch.Band.Bye] = "#34D399", [BubbleWatch.Band.LastIn] = "#F2B632", [BubbleWatch.Band.FirstOut] = "#FF7B72", [BubbleWatch.Band.NextOut] = "#7D889C" };
        Columns = b.Columns.Select(c => new BubbleColumn(c.Title, Drawn.B(rings[c.Band]), c.Teams.Select(t => new BubbleCard(t, t.Move != BubbleWatch.Mark.None, when)).ToList(),
            "Not enough teams yet")).ToList();

        HasBanner = b.Banner != null;
        BannerTitle = b.Banner?.Title ?? "";
        BannerText = b.Banner?.Text ?? "";
        BannerBg = b.Banner?.Stolen == true ? Drawn.B("#FF5E5E") : Drawn.B("#F2B632");

        GamesTitle = b.Results ? (b.Date == Session.Today.AddDays(-1) ? "LAST NIGHT ON THE BUBBLE" : "THE NIGHT'S RESULTS ON THE BUBBLE")
            : b.Date == Session.Today ? "ON THE BUBBLE TONIGHT" : b.Date > Session.Today ? "COMING UP ON THE BUBBLE" : "ON THE BUBBLE THAT NIGHT";
        Games = b.Games.Select(g => new BubbleGame(g.Head, g.Line)).ToList();
        NoGames = Games.Count == 0 ? "No bubble team plays that night." : "";
        bool onBoard = b.Columns.Any(c => c.Teams.Any(t => t.Mine));
        Mine = b.MyStatus.Length == 0 || onBoard ? "" : $"{Session.HumanTeam.City}: {(b.MyStatus == "Out" ? "outside the field and off the bubble" : b.MyStatus)}";
        FlipTip = CanFlip ? (b.Results ? "Back to the bubble as it stood before the night's games" : "The bubble with the night's results in") : "The night's results arrive once its games are played";
        Note = b.Selected ? "The field is picked: the bubble as the committee left it."
            : b.Results ? (b.Moved.Any() ? "" : $"No change on the bubble {when}.")
            : played ? "" : b.Date > Session.Today ? "Still to play: the bubble as it stands this morning." : "";
        if (_shown != (b.Date, b.Results)) { _shown = (b.Date, b.Results); EntranceDue = true; Stamp++; }
    }
}
