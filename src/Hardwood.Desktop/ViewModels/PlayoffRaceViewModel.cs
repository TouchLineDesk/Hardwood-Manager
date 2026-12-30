using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 517: one club's row on the playoff race board.</summary>
public sealed record RaceBoardRow(PlayoffRace.Row Row, int Move, bool Hit, bool LineAfter, IBrush LineBrush, string Name)
{
    public Team Team => Row.Team;
    public string RankText => Row.Rank.ToString();
    /// <summary>The board names a club by its city, as the canvas does (the full name where two share a city).</summary>
    public double NameMax => (Row.Mine ? 190 : 236) - (Row.DivPlace > 0 ? 80 : 0);
    public IBrush Chip => Drawn.B(Row.Team.PrimaryColor);
    public IBrush Zone => Drawn.B(ZoneHex(Row.Zone));
    public string Wl => Row.Wl;
    public string Gb => PlayoffRace.Gb(Row.Gb);
    public string L10 => Row.L10;
    public string Streak => Row.Streak;
    public IBrush StreakInk => Row.Streak.StartsWith('W') ? Drawn.B("#34D399") : Row.Streak.StartsWith('L') ? Drawn.B("#FF7B72") : Drawn.B("#AEB7C6");
    /// <summary>The move since the night before, as an arrow and a number (never colour alone).</summary>
    public string MoveText => Move > 0 ? $"▲{Move}" : Move < 0 ? $"▼{-Move}" : "";
    public IBrush MoveInk => Move > 0 ? Drawn.B("#34D399") : Drawn.B("#FF7B72");
    public bool HasTag => Row.Tag.Length > 0;
    public string Tag => Row.Tag;
    public IBrush TagBg => Row.Tag switch { "CLINCHED" => Drawn.B("#13392A"), "ELIMINATED" or "SAFE" => Drawn.B("#2A2A2A"), "PROMO PLAYOFF" or "RELEGATED" => Drawn.B("#3A1A1A"), _ => Drawn.B("#3A2F12") };
    public IBrush TagFg => Row.Tag switch { "CLINCHED" => Drawn.B("#34D399"), "ELIMINATED" or "SAFE" => Drawn.B("#9A9A9A"), "PROMO PLAYOFF" or "RELEGATED" => Drawn.B("#FF7B72"), _ => Drawn.B("#F2C94C") };
    /// <summary>What the tag means, in plain words (the tag's tooltip).</summary>
    public string TagTip => Row.Tag switch
    {
        "CLINCHED" => Row.DivPlace > 0 ? "Sure of a top-two place in the division: a playoff place, whatever happens." : "Sure of a top-six place: straight into the playoffs, whatever happens.",
        "CLINCHED PLAY-IN" => "Sure of at least 10th: the play-in, whatever happens.",
        "ELIMINATED" => Row.DivPlace > 0 ? "Can't finish in the division's top three: no playoffs, no third-place event." : "Can't finish in the top ten: the season ends with the last game.",
        "PROMO PLAYOFF" => $"Sure to finish last in the {Row.Team.Division}: a best-of-three promotion playoff against the tier-2 division winner to stay up.",
        "RELEGATED" => $"Sure to finish last in the {Row.Team.Division}: down a tier at the end of the summer.",
        "SAFE" => $"Can't reach the top two any more, but can't finish last in the {Row.Team.Division}: no promotion playoff.",
        "THIRD-PLACE EVENT" => "Third in the division: into the third-place event.",
        "3RD AT BEST" => "Can't reach the division's top two any more: third (the third-place event) is the best left.",
        var t when t.StartsWith("MAGIC") => $"Magic number {Row.Magic}: wins by {Row.Team.City} plus losses by the club chasing them that clinch a playoff place.",
        var t when t.StartsWith("ELIM IN") => $"{Row.Tragic} more {Row.Team.City} losses (or wins by the club ahead) and they're out.",
        _ => "",
    };
    public bool Mine => Row.Mine;
    /// <summary>A row the night's results changed glows gold; your own club's is warm.</summary>
    public IBrush Bg => Hit ? Drawn.B("#3A3218") : Row.Mine ? Drawn.B("#262016") : Drawn.B("#1A2030");
    /// <summary>The division format: the club's division and place in it ("Atlantic 2"), since the seeds go by division.</summary>
    public string DivText => Row.DivPlace > 0 ? $"{Row.Team.Division} {Row.DivPlace}" : "";
    public bool HasDiv => Row.DivPlace > 0;
    public FontWeight Weight => Row.Mine ? FontWeight.ExtraBold : FontWeight.Bold;
    public IBrush NameInk => Row.Mine ? Drawn.B("#F2B632") : Brushes.White;

    public static string ZoneHex(PlayoffRace.Zone z) => z switch
    {
        PlayoffRace.Zone.Playoffs => "#34D399",
        PlayoffRace.Zone.PlayIn or PlayoffRace.Zone.ThirdPlace => "#F2B632",
        PlayoffRace.Zone.Bottom => "#FF7B72",
        _ => "#4A556E",
    };
}

/// <summary>Run 517: one of the night's games on the board's side panel.</summary>
public sealed record RaceBoardGame(string Head, string Line)
{
    public bool HasLine => Line.Length > 0;
}

/// <summary>Run 517: a key to the board's coloured edges.</summary>
public sealed record RaceLegend(string Text, IBrush Swatch);

/// <summary>
/// Run 517 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Playoff race",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the NBA's race in one conference as an HSN board: the table with the
/// playoff and play-in lines, CLINCHED / MAGIC / ELIM IN / ELIMINATED tags (certain, not projected), the last ten and the
/// streak, and the night's games: what to watch before the tip, and the results with the moves they made after. Standings'
/// fourth tab for a pro career; every number is read from the season's schedule and results (<see cref="PlayoffRace"/>).
/// </summary>
public sealed partial class PlayoffRaceViewModel : PageViewModel
{
    public PlayoffRaceViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.PlayoffRacePage;

    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<RaceBoardRow> _rows = Array.Empty<RaceBoardRow>();
    [ObservableProperty] private IReadOnlyList<RaceBoardGame> _games = Array.Empty<RaceBoardGame>();
    [ObservableProperty] private IReadOnlyList<RaceLegend> _legend = Array.Empty<RaceLegend>();
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private string _heading = "";
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _noGames = "";
    [ObservableProperty] private string _flipText = "";
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private bool _canFlip;
    [ObservableProperty] private bool _canPrev;
    [ObservableProperty] private bool _canNext;
    [ObservableProperty] private bool _isEast = true;
    /// <summary>Bumped whenever the board's data changes, so the view plays its snap-in.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>Run 528: an entrance the viewer hasn't seen yet; the view plays it once the board is on screen.</summary>
    public bool EntranceDue { get; set; }
    /// <summary>The night, side and conference last drawn (as the bubble board): a refresh of the same board plays nothing.</summary>
    private (GameSession, Conference, DateOnly, bool)? _shown;

    private Conference _conf = Conference.East;
    private DateOnly _date;
    private bool _results, _chosen;
    /// <summary>Run 517 review: the day a night was picked by hand; a later day (or a new season) opens on its own night again.</summary>
    private DateOnly _chosenOn;
    private DateOnly? _prev, _next;

    public bool IsWest => !IsEast;
    partial void OnIsEastChanged(bool value) => OnPropertyChanged(nameof(IsWest));

    public override void Refresh()
    {
        Tabs = LeagueTabs.For(Shell, LeagueTabs.PlayoffRace);
        var s = Session;
        if (_chosen && _chosenOn != s.Today) _chosen = false;
        if (!_chosen)
        {
            _conf = s.Employed && s.InNabl ? s.HumanTeam.Conference : Conference.East;
            if (PlayoffRace.DefaultNight(s, _conf) is { } n) (_date, _results) = n;
        }
        Draw();
    }

    [RelayCommand] private void East() => Pick(Conference.East);
    [RelayCommand] private void West() => Pick(Conference.West);

    private void Pick(Conference c)
    {
        if (c == _conf && _chosen) return;
        _conf = c; _chosen = true; _chosenOn = Session.Today;
        // The other conference may not play that night: stay on the date (its table is still the table that night).
        Draw();
    }

    [RelayCommand]
    private void Flip() { if (!CanFlip) return; _chosen = true; _chosenOn = Session.Today; _results = !_results; Draw(); }

    [RelayCommand]
    private void Prev() { if (_prev is not { } d) return; _chosen = true; _chosenOn = Session.Today; _date = d; _results = HasResults(d); Draw(); }

    [RelayCommand]
    private void Next() { if (_next is not { } d) return; _chosen = true; _chosenOn = Session.Today; _date = d; _results = HasResults(d); Draw(); }

    [RelayCommand]
    private void Tonight()
    {
        _chosen = false;
        Refresh();
    }

    /// <summary>The open conference played that night and its results are in (run 517 review: not the other conference's).</summary>
    private bool HasResults(DateOnly d) => Session.Schedule.Any(g => g.Date == d && (g.Home.Conference == _conf || g.Away.Conference == _conf) && Session.Results.ContainsKey(g.Index));

    private void Draw()
    {
        var s = Session;
        IsEast = _conf == Conference.East;
        var board = _date == default ? null : PlayoffRace.Of(s, _conf, _date, _results && HasResults(_date));
        HasBoard = board != null;
        if (board == null)
        {
            Rows = Array.Empty<RaceBoardRow>(); Games = Array.Empty<RaceBoardGame>(); Legend = Array.Empty<RaceLegend>();
            Kicker = $"HSN · THE RACE"; Heading = $"{_conf.ToString().ToUpperInvariant()}ERN CONFERENCE";
            Note = s.Schedule.Count == 0 ? "The race starts once the schedule is out." : $"The {Hardwood.Core.Names.Brand.TopShort} plays no conference table this season.";
            CanFlip = CanPrev = CanNext = false; Summary = ""; NoGames = ""; PanelTitle = "";
            _shown = null; EntranceDue = false;
            return;
        }
        _results = board.Results;
        bool played = HasResults(board.Date);
        CanFlip = played;
        FlipText = board.Results ? "Back to tip-off" : played ? "Final scores in" : "Scores after the games";
        (_prev, _next) = PlayoffRace.Neighbours(s, _conf, board.Date);
        CanPrev = _prev != null; CanNext = _next != null;
        string day = board.Date.ToDateTime(TimeOnly.MinValue).ToString("dddd, MMMM d", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
        Kicker = $"HSN · THE RACE · {day}{(board.Results ? " · FINAL" : "")}";
        Heading = $"{(board.Conf == Conference.East ? "EASTERN" : "WESTERN")} CONFERENCE";
        int played0 = board.Rows.Sum(r => r.W + r.L);
        Note = played0 == 0 ? "Opening night: everyone starts 0-0. The tags arrive as the season runs out." : "";
        var changed = board.Results ? board.Rows.Where(r => board.Move(r.Team) != 0).Select(r => r.Team.Id).ToHashSet() : new HashSet<int>();
        if (board.Results)
        {
            // A tag the night settled glows too.
            var before = PlayoffRace.Of(s, _conf, board.Date, false)!;
            foreach (var r in board.Rows)
                if (before.Rows.FirstOrDefault(b => b.Team == r.Team) is { } b && b.Tag != r.Tag && (r.ClinchedPlayoffs || r.Eliminated || r.ClinchedPlayIn || r.CertainBottom && !b.CertainBottom || r.SafeFromBottom && !b.SafeFromBottom)) changed.Add(r.Team.Id);
        }
        var shared = s.League.Teams.GroupBy(t => t.City).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        // H709 (run 540): before a game is played the order is no race, so no row is in a zone.
        Rows = board.Rows.Select(r => new RaceBoardRow(played0 == 0 ? r with { Zone = PlayoffRace.Zone.Out } : r, board.Move(r.Team), changed.Contains(r.Team.Id),
            !board.Divisions && (r.Rank == PlayoffRace.Direct || r.Rank == PlayoffRace.PlayInLast) && r.Rank < board.Rows.Count,
            Drawn.B(r.Rank == PlayoffRace.Direct ? "#34D399" : "#F2B632"), shared.Contains(r.Team.City) ? r.Team.FullName : r.Team.City)).ToList();
        Legend = board.Divisions
            ? board.Bottom != PlayoffRace.BottomFate.None
                // H704 (run 520): with a pyramid below, the last place in each division is the promotion playoff (or the drop).
                ? new[] { new RaceLegend("Top two in a division: playoffs", Drawn.B("#34D399")), new RaceLegend("Third: third-place event", Drawn.B("#F2B632")),
                          new RaceLegend(board.Bottom == PlayoffRace.BottomFate.Relegated ? "Last in a division: relegated" : "Last in a division: promotion playoff (relegation)", Drawn.B("#FF7B72")) }
                : new[] { new RaceLegend("Top two in a division: playoffs", Drawn.B("#34D399")), new RaceLegend("Third in a division: third-place event", Drawn.B("#F2B632")), new RaceLegend("The rest: the lottery", Drawn.B("#4A556E")) }
            : new[] { new RaceLegend($"1–{PlayoffRace.Direct}: playoffs", Drawn.B("#34D399")), new RaceLegend($"{PlayoffRace.Direct + 1}–{PlayoffRace.PlayInLast}: play-in", Drawn.B("#F2B632")),
                      new RaceLegend($"{PlayoffRace.PlayInLast + 1}–{board.Rows.Count}: lottery", Drawn.B("#4A556E")) };
        PanelTitle = board.Results ? (board.Date == s.Today.AddDays(-1) ? "LAST NIGHT'S RESULTS" : "THE NIGHT'S RESULTS")
            : board.Date == s.Today ? "WHAT TO WATCH TONIGHT" : board.Date > s.Today ? "NEXT GAME NIGHT" : "WHAT TO WATCH";
        Games = board.Games.Select(g => new RaceBoardGame(g.Score, g.Line)).ToList();
        NoGames = Games.Count == 0 ? $"No {(board.Conf == Conference.East ? "Eastern" : "Western")} games that night." : "";
        Summary = board.GamesLeft > 0 ? $"{Drawn.Plural(board.GamesLeft, "game")} left at most · tags are certain, never projected" : "The regular season is over: the table is final";
        var now = (s, _conf, board.Date, board.Results);
        if (_shown != now) { _shown = now; EntranceDue = true; Stamp++; }
    }
}

/// <summary>Run 517: the board's East / West switch: the open conference gold-edged dark, the other flat.</summary>
public static class RaceBoardBrushes
{
    public static readonly Avalonia.Data.Converters.FuncValueConverter<bool, IBrush> OnOff = new(on => on ? Drawn.B("#3A3218") : Drawn.B("#1D2433"));
}
