using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.People;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 531: one club's card on the board. It opens the club.</summary>
public sealed record PowerCard(string Rank, string Team, string Record, string Take, string Move, IBrush MoveInk, IBrush Chip, IBrush Ring, bool Mine, string Tip, IRelayCommand Open);

/// <summary>
/// Run 531 (broadcast package item 6, `danny-broadcast-graphics-dec22`; Danny's canvas board "Power rankings",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the HSN power rankings, a Standings tab for your own league: every club
/// in order, its record, its move in a week and what the numbers say about it. Read from <see cref="PowerRankings"/>.
/// </summary>
public sealed partial class PowerRankingsViewModel : PageViewModel
{
    public PowerRankingsViewModel(MainViewModel shell) : base(shell) { }
    public override string Title => MainViewModel.PowerRankingsPage;

    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private bool _hasBoard;
    [ObservableProperty] private string _none = "";
    [ObservableProperty] private string _kicker = "";
    [ObservableProperty] private string _foot = "";
    [ObservableProperty] private IReadOnlyList<StageTab> _pages = Array.Empty<StageTab>();
    [ObservableProperty] private IReadOnlyList<PowerCard> _rows = Array.Empty<PowerCard>();
    [ObservableProperty] private int _pageAt;
    /// <summary>Bumped when the cards are new to the viewer, so the view plays its entrance.</summary>
    [ObservableProperty] private int _stamp;
    /// <summary>An entrance the viewer hasn't seen yet (as the Finals board: the page is filled before its view exists).</summary>
    public bool EntranceDue { get; set; }

    private PowerRankings? _now;
    private GameSession? _of;

    /// <summary>Clubs on a page: ten, as drawn, or eight or nine where that fills the last page better (the NBA's 32 make four
    /// pages of eight). Up to twelve clubs are one page.</summary>
    public static int PerPage(int clubs) => clubs <= 12 ? 12 : new[] { 10, 9, 8 }.OrderBy(k => (k - clubs % k) % k).ThenByDescending(k => k).First();

    public override void Refresh()
    {
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Power);
        var was = _now;
        _now = PowerRankings.Build(Session);
        if (_now is not { } now)
        {
            HasBoard = false;
            Pages = Array.Empty<StageTab>();
            Rows = Array.Empty<PowerCard>();
            None = Session is { Employed: true, InCollege: true } ? "College has its own rankings: the Top 25."
                : $"The first rankings come out on a Monday, once the clubs have played about {PowerRankings.OpensAfter} games each.";
            return;
        }
        bool other = was == null || _of != Session || was.LeagueKey != now.LeagueKey;
        bool fresh = other || (was!.AsOf, was.Before) != (now.AsOf, now.Before);
        _of = Session;
        // H745 (run 536): it opens on the page your club is on.
        if (other || PageAt * PerPage(now.Rows.Count) >= now.Rows.Count) PageAt = Math.Max(0, now.Rows.ToList().FindIndex(r => r.Mine)) / PerPage(now.Rows.Count);
        HasBoard = true;
        Draw(fresh);
    }

    private void Go(int page)
    {
        if (page == PageAt || _now == null) return;
        PageAt = page;
        Draw(true);
    }

    private static readonly IBrush Gold = Drawn.B("#F2B632"), GoldInk = Drawn.B("#141007"), Tile = Drawn.B("#1A2030"),
        Up = Drawn.B("#34D399"), Down = Drawn.B("#FF7B72"), Same = Drawn.B("#8E99AD");

    private static string Day(DateOnly d, string f) => d.ToString(f, CultureInfo.InvariantCulture);

    private void Draw(bool fresh)
    {
        var x = _now!;
        string league = x.LeagueKey == LeagueBook.NablKey ? Hardwood.Core.Names.Brand.TopShort
            : Session.World.Competitions.FirstOrDefault(c => c.Key == x.LeagueKey)?.Profile.Name ?? "";
        Kicker = $"HSN · {league.ToUpperInvariant()} · {(x.AsOf is { } monday ? $"WEEK {x.Week} · THROUGH {Day(monday.AddDays(-1), "MMM d").ToUpperInvariant()}" : "THE REGULAR SEASON, FINAL")}";
        Foot = (x.Rows.FirstOrDefault(r => r.Mine) is { } us ? $"You: {Drawn.Ord(us.Rank)}{(us.Move is { } mv && mv != 0 ? $", {(mv > 0 ? "up" : "down")} {Math.Abs(mv)}" : "")}. " : "")   // H745 (run 536)
            + $"By {MediaCast.Numbers.Byline}: record and points margin, " + (x.Final ? "over the whole season." : $"three quarters on the season and one quarter on the last {PowerRankings.FormGames} games.")
            + (x.Before is { } b ? $" Arrows: places since the rankings of {Day(b, "MMM d")}." : "");
        int per = PerPage(x.Rows.Count), pages = (x.Rows.Count + per - 1) / per;
        Pages = pages < 2 ? Array.Empty<StageTab>() : Enumerable.Range(0, pages).Select(i =>
        {
            int from = i * per + 1, to = Math.Min(x.Rows.Count, from + per - 1);
            bool on = i == PageAt;
            return new StageTab(from == to ? $"{from}" : $"{from}–{to}", on ? Gold : Tile, on ? GoldInk : Brushes.White, new RelayCommand(() => Go(i)), true,
                x.Rows.Skip(from - 1).Take(per).FirstOrDefault(r => r.Mine) is { } me ? $"{me.Team.FullName} are {Drawn.Ord(me.Rank)}." : $"Places {from} to {to}.");
        }).ToList();
        Rows = x.Rows.Skip(PageAt * per).Take(per).Select(r =>
        {
            string moved = r.Move is not { } m ? "" : m == 0 ? "Same place as last time. " : $"{(m > 0 ? "Up" : "Down")} {Math.Abs(m)} {(Math.Abs(m) == 1 ? "place" : "places")}. ";
            return new PowerCard(r.Rank.ToString(CultureInfo.InvariantCulture), r.Team.FullName.ToUpperInvariant(), $"{r.Wins}-{r.Losses}", r.Take,
                r.Move is not { } n ? "" : n == 0 ? "—" : n > 0 ? $"▲ {n}" : $"▼ {-n}", r.Move > 0 ? Up : r.Move < 0 ? Down : Same,
                Drawn.B(r.Team.PrimaryColor), r.Mine ? Gold : Brushes.Transparent, r.Mine, $"{moved}Open the club.", new RelayCommand(() => Shell.ShowTeam(r.Team)));
        }).ToList();
        if (fresh) { EntranceDue = true; Stamp++; }
    }
}
