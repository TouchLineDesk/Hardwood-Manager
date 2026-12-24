using System.Globalization;
using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 534: a man in one of the board's two tiles. It opens his card.</summary>
public sealed record PreviewMan(string Name, string Note, IRelayCommand Open);
/// <summary>Run 534: a number under the win range, centred on its place.</summary>
public sealed record PreviewTick(string Text, Thickness At);
/// <summary>Run 534: a club in the list under the card. It puts the club on the card.</summary>
public sealed record PreviewRow(string Rank, string Team, string Wins, IBrush Chip, IBrush Ink, IBrush Ring, string Tip, IRelayCommand Go);

/// <summary>
/// Run 534 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Season preview",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the HSN season preview, a Standings tab for your own league until the
/// season is a week old: one club at a time (yours first), with every club's projection under it. Read from <see cref="SeasonPreview"/>.
/// </summary>
public sealed partial class SeasonPreviewViewModel : PageViewModel
{
    public SeasonPreviewViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.SeasonPreviewPage;

    /// <summary>The win range's track, and the room kept at each end for the numbers under it.</summary>
    public const double Track = 688, Inset = 24;
    /// <summary>Men named in a tile.</summary>
    public const int Named = 3;

    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private string _none = "";
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private IBrush _back = Brushes.Transparent;
    [ObservableProperty] private string _head = "";
    [ObservableProperty] private string _team = "";
    [ObservableProperty] private string _line = "";
    [ObservableProperty] private string _wins = "";
    [ObservableProperty] private string _place = "";
    [ObservableProperty] private string _playoffs = "";
    [ObservableProperty] private bool _mine;
    [ObservableProperty] private string _range = "";
    [ObservableProperty] private Thickness _barAt;
    [ObservableProperty] private double _barWidth;
    [ObservableProperty] private Thickness _dotAt;
    [ObservableProperty] private IReadOnlyList<PreviewTick> _ticks = Array.Empty<PreviewTick>();
    [ObservableProperty] private string _leftHead = "";
    [ObservableProperty] private string _rightHead = "";
    [ObservableProperty] private IBrush _leftInk = Brushes.White;
    [ObservableProperty] private IBrush _rightInk = Brushes.White;
    [ObservableProperty] private IReadOnlyList<PreviewMan> _left = Array.Empty<PreviewMan>();
    [ObservableProperty] private IReadOnlyList<PreviewMan> _right = Array.Empty<PreviewMan>();
    [ObservableProperty] private string _leftMore = "";
    [ObservableProperty] private string _rightMore = "";
    [ObservableProperty] private string _best = "";
    [ObservableProperty] private string _worst = "";
    [ObservableProperty] private string _pos = "";
    [ObservableProperty] private bool _canGoMine;
    [ObservableProperty] private string _listHead = "";
    [ObservableProperty] private IReadOnlyList<PreviewRow> _rows = Array.Empty<PreviewRow>();
    [ObservableProperty] private string _foot = "";
    /// <summary>Bumped when a club is new to the viewer, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>An entrance the viewer hasn't seen yet (the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private SeasonPreview? _now;
    private GameSession? _of;
    private int _season, _club = -1;
    /// <summary>The club on the card, by its place in the projections.</summary>
    public int At { get; private set; }

    public override void Refresh()
    {
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Preview);
        _now = SeasonPreview.Build(Session);
        if (_now is not { } now)
        {
            HasBoard = false;
            Rows = Array.Empty<PreviewRow>();
            None = Session is { Employed: true, InCollege: true } ? "College has its own preseason polls, in your inbox a week before the first game."
                : "The season preview is up from the day the schedule is out until a week after the league's first game.";
            return;
        }
        // The club stays on the card through a refresh (its place may move); a new season or career opens on yours.
        bool fresh = !HasBoard || _of != Session || _season != now.Season;
        int at = fresh ? -1 : IndexOf(now, x => x.Team.Id == _club);
        if (at < 0) { at = Math.Max(0, IndexOf(now, x => x.Mine)); fresh = true; }
        (_of, _season) = (Session, now.Season);
        HasBoard = true;
        Draw(at, fresh);
    }

    private static int IndexOf(SeasonPreview x, Func<SeasonPreview.Club, bool> f) { for (int i = 0; i < x.Clubs.Count; i++) if (f(x.Clubs[i])) return i; return -1; }

    private void Go(int at) { if (_now != null && at != At) Draw(at, true); }
    [RelayCommand] private void Next() { if (_now is { } x) Go((At + 1) % x.Clubs.Count); }
    [RelayCommand] private void Previous() { if (_now is { } x) Go((At + x.Clubs.Count - 1) % x.Clubs.Count); }
    [RelayCommand] private void ShowMine() { if (_now is { } x && IndexOf(x, c => c.Mine) is >= 0 and var i) Go(i); }
    [RelayCommand] private void OpenClub() { if (_now is { } x) Shell.ShowTeam(x.Clubs[At].Team); }

    private static readonly IBrush Gold = Drawn.B("#F2B632"), Green = Drawn.B("#34D399"), Red = Drawn.B("#FF7B72"), Soft = Drawn.B("#D5DBE6");

    private void Draw(int at, bool fresh)
    {
        var x = _now!;
        At = at;
        var c = x.Clubs[at];
        _club = c.Team.Id;
        string league = x.LeagueKey == LeagueBook.NablKey ? Hardwood.Core.Names.Brand.TopShort : Session.World.Competitions.FirstOrDefault(k => k.Key == x.LeagueKey)?.Profile.Name ?? "";
        string day = x.Opens.ToString("MMM d", CultureInfo.InvariantCulture).ToUpperInvariant();
        Kicker = $"HSN · {league.ToUpperInvariant()} · {JobSeason(x.Season)} PREVIEW · {(Session.Today <= x.Opens ? "OPENS" : "OPENED")} {day}";
        Back = Drawn.B(Hardwood.Core.College.FinalFourShow.Colours(c.Team).Back);
        Head = c.Last.Length > 0 ? $"LAST SEASON {c.Last.ToUpperInvariant()}{(c.Champions ? " · CHAMPIONS" : "")}" : "";
        Team = c.Team.FullName.ToUpperInvariant();
        Mine = c.Mine;
        Line = c.Line;
        Wins = c.Wins.ToString(CultureInfo.InvariantCulture);
        Place = $"wins of {c.Games} · {c.Place}";
        Playoffs = c.Playoffs is { } p ? $"In the playoffs in {Share(p)} of the simulations" : "";

        // One scale for the league, so the clubs compare as you go through them.
        int step = c.Games > 60 ? 10 : 5;
        int from = x.Clubs.Min(k => k.Low) / step * step, to = (x.Clubs.Max(k => k.High) + step - 1) / step * step;
        double X(double wins) => Inset + (Track - 2 * Inset) * (wins - from) / Math.Max(1, to - from);
        Range = $"{c.Low} TO {c.High} WINS";
        BarAt = new Thickness(X(c.Low) - 9, 0, 0, 0);
        BarWidth = X(c.High) - X(c.Low) + 18;
        DotAt = new Thickness(X(c.Mean) - 9, 8, 0, 0);
        Ticks = Enumerable.Range(0, (to - from) / step + 1).Select(i => new PreviewTick((from + i * step).ToString(CultureInfo.InvariantCulture), new Thickness(X(from + i * step) - 20, 0, 0, 0))).ToList();

        PreviewMan Man(Player m, string note) => new($"{m.Name}, {m.PrimaryPosition}", note, new RelayCommand(() => Shell.ShowPlayerCard(m)));
        if (c.Moves)
        {
            (LeftHead, RightHead, LeftInk, RightInk) = ("IN", "OUT", Green, Red);
            bool record = Session.League.History.Count == 0;   // the first season reads the real clubs of the year before, which aren't complete
            Left = c.Ins.Take(Named).Select(m => Man(m.Player, m.Note)).ToList();
            Right = c.Outs.Take(Named).Select(m => Man(m.Player, m.Note)).ToList();
            LeftMore = c.Ins.Count == 0 ? record ? "Nobody on record." : "Nobody new." : More(c.Ins.Count);
            RightMore = c.Outs.Count == 0 ? record ? "Nobody on record." : "Nobody left." : More(c.Outs.Count);
        }
        else
        {
            (LeftHead, RightHead, LeftInk, RightInk) = ("THE CORE", "ON THE WAY UP", Gold, Green);
            Left = c.Core.Select(m => Man(m, $"CA {m.CurrentAbility}")).ToList();
            Right = c.Rising.Select(m => Man(m, $"{m.Age(Session.Today)}, CA {m.CurrentAbility}, PA {m.PotentialAbility}")).ToList();
            LeftMore = "";
            RightMore = c.Rising.Count == 0 ? "Nobody under 25 with much room to grow." : "";
        }
        Best = c.Best;
        Worst = c.Worst;
        Pos = $"{at + 1} of {x.Clubs.Count}";
        CanGoMine = !c.Mine && x.Clubs.Any(k => k.Mine);
        ListHead = $"ALL {x.Clubs.Count}, BY PROJECTED WINS";
        Rows = x.Clubs.Select((k, i) => new PreviewRow((i + 1).ToString(CultureInfo.InvariantCulture), k.Team.FullName, k.Wins.ToString(CultureInfo.InvariantCulture),
            Drawn.B(k.Team.PrimaryColor), k.Mine ? Gold : Soft, i == at ? Gold : Brushes.Transparent, $"{k.Team.FullName}: {k.Low} to {k.High} wins, {k.Place}.", new RelayCommand(() => Go(i)))).ToList();
        bool real = x.LeagueKey == LeagueBook.NablKey && Session.League.History.Count == 0;
        Foot = $"HSN plays the {league} schedule {SeasonPreview.Runs.ToString("N0", CultureInfo.InvariantCulture)} times from today's squads. The range holds about four seasons in five."
            + (real ? " In and out go by each man's club in 2025-26; one who changed clubs during that season, or has left the league, isn't listed."
                : !x.Clubs.Any(k => k.Moves) ? " This career has no record of last season's squads, so who came and who left isn't shown." : "");
        if (fresh) { EntranceDue = true; Stamp++; }
    }

    private static string More(int n) => n > Named ? $"and {n - Named} more" : "";
    private static string Share(double p) => p >= 0.995 ? "over 99%" : p > 0 && p < 0.005 ? "under 1%" : $"{Math.Round(p * 100):0}%";
    private static string JobSeason(int year) => Hardwood.Core.Jobs.JobRecords.Season(year);
}
