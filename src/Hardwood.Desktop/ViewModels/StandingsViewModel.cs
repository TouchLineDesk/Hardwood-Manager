using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed class StandingRow
{
    public int Rank { get; init; }
    public required Team Team { get; init; }
    /// <summary>A shorter name (a college program goes by its school, C2).</summary>
    public string? Label { get; init; }
    public string Name => Label ?? Team.FullName;
    /// <summary>Run 548: "Kansas City Basketball Club" ran out of its column on a division card; a long name is a size down, as on Standings.</summary>
    public double NameSize => Name.Length > 22 ? 12 : 14;
    /// <summary>The team link puts a college program's Top 25 rank before the name (#528); off in the Top 25 table itself.</summary>
    public bool ShowRank { get; init; } = true;
    public string Division => Team.Division;
    /// <summary>The division column (#318): the NABL's divisions, a pyramid league's, or blank.</summary>
    public string Div { get; init; } = "";
    public int W { get; init; }
    public int L { get; init; }
    public string Pct { get; init; } = "";
    public string GB { get; init; } = "";
    public string Diff { get; init; } = "";
    public string Home { get; init; } = "";
    public string Last10 { get; init; } = "";
    public bool IsHuman { get; init; }
    public string Zone { get; init; } = "";
    /// <summary>The league sends its winners up, so first place is the green one and the other playoff places are teal.</summary>
    public bool LeagueGoesUp { get; init; }
    /// <summary>The rank chip's colour, by the Standings page's key (H820, run 548: blue meant third there and first here): green for
    /// the best place, teal for a playoff place under a promotion one, blue for third, amber for the play-in, red for the drop.</summary>
    public Avalonia.Media.IBrush ZoneBrush => Zone switch
    {
        "Playoffs" when LeagueGoesUp => RunnerUpBrush,
        "Playoffs" or "Promotion" or Hardwood.Core.Season.LeagueBook.QuarterZone => PlayoffBrush,
        "Third place" => ThirdBrush,
        "Play-in" or Hardwood.Core.Season.LeagueBook.EighthZone => PlayInBrush,
        "Relegation" => RelegationBrush,
        _ => Avalonia.Media.Brushes.Transparent,
    };
    /// <summary>H85 (run 103): a zone whose meaning depends on the league (tier 2's winners and the NBA's last play the
    /// promotion playoff, #873) says so here instead of the general wording.</summary>
    public string? ZoneNote { get; init; }
    public string ZoneTip => ZoneNote ?? Zone switch
    {
        "" => "Outside the postseason places",
        "Third place" => "Third in the division: the third-place tournament",
        "Promotion" => "Division winner: promoted, and in the playoffs",
        Hardwood.Core.Season.LeagueBook.QuarterZone => "Top two in the group: straight to the quarter-finals",
        Hardwood.Core.Season.LeagueBook.EighthZone => "3rd-6th in the group: the eighth-finals",
        _ => Zone,
    };
    /// <summary>Your club's row on a division card stands out.</summary>
    public Avalonia.Media.FontWeight Weight => IsHuman ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
    public Avalonia.Media.IBrush RowBrush => IsHuman ? HumanBrush : Avalonia.Media.Brushes.Transparent;
    public static readonly Avalonia.Media.IBrush HumanBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#332F6FB3"));
    /// <summary>W-L in one column on the division cards.</summary>
    public string Record => $"{W}-{L}";
    public static readonly Avalonia.Media.IBrush PromotionBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2F6FB3"));
    public static readonly Avalonia.Media.IBrush PlayoffBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2E8B57"));
    public static readonly Avalonia.Media.IBrush RunnerUpBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1F8F86"));
    public static readonly Avalonia.Media.IBrush ThirdBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#2F6FB3"));
    public static readonly Avalonia.Media.IBrush PlayInBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#B7832A"));
    public static readonly Avalonia.Media.IBrush RelegationBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#B23A3A"));

    /// <summary>Tier 2's name, for the promotion playoff's wording ("NBA G League").</summary>
    public static string Tier2Name(GameSession s) =>
        s.World.Competitions.FirstOrDefault(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2)?.Profile.Name ?? "tier 2";
    /// <summary>H85 (run 103): tier 2's division winners don't go straight up any more (#873).</summary>
    public static string PromotionPlayoffKey => $"Division winner: promotion playoff v the {Hardwood.Core.Names.Brand.Top}'s last (best of 3)";
    /// <summary>H85 (run 103): the NBA's last in each division plays for its place (#873). Short for the legend chip.</summary>
    public const string StayUpKey = "Last in division: promotion playoff to stay up (best of 3)";
    /// <summary>The same, in full, for a row's tooltip.</summary>
    public static string StayUpTip(string tier2) => $"Last in division: plays the {tier2} division winner, best of 3, to stay up";
    /// <summary>Said once on the page, not on every chip (H85).</summary>
    public const string LevelRecords = "Level records: point difference decides.";
}

/// <summary>One four-team division as its own small table (Danny, #448 / D55: "a view that breaks out each 4some division").</summary>
public sealed record DivisionCard(string Title, IReadOnlyList<StandingRow> Rows)
{
    /// <summary>The last column's heading: the last ten games on Standings; the points difference (or conference record) on Leagues.</summary>
    public string LastHeader { get; init; } = "L10";
}

public sealed partial class StandingsViewModel : PageViewModel
{
    public override string Title => "Standings";
    // College only since run 363 (the pros' page is drawn: StandingsViewModel.AsDrawn.cs): your conference and the Top 25, reached
    // from a link; the sidebar opens the drawn college page (run 346).
    public ObservableCollection<StandingRow> East { get; } = new();
    public ObservableCollection<StandingRow> West { get; } = new();
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _leftTitle = "";
    [ObservableProperty] private string _rightTitle = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsPro))] private bool _isCollege;
    public bool IsPro => !IsCollege;

    /// <summary>A division's place in its conference's order (Danny's map: Cascade, Mojave, Frontier, Gulf...), else last.</summary>
    internal static int DivOrder(Team t)
    {
        int i = Array.IndexOf(Hardwood.Core.World.UsaPyramid.DivisionNames(t.Conference, true), t.Division);
        if (i < 0) i = Array.IndexOf(Hardwood.Core.World.UsaPyramid.DivisionNames(t.Conference, false), t.Division);
        return i < 0 ? 99 : i;
    }

    /// <summary>"East" → "Eastern Conference"; other names as they are.</summary>
    public static string ConfName(string c) => c is "East" ? "Eastern Conference" : c is "West" ? "Western Conference" : c;

    public IReadOnlyList<Hardwood.Desktop.Controls.LineSeries> Race { get; private set; } = Array.Empty<Hardwood.Desktop.Controls.LineSeries>();
    public string[] RaceLabels { get; private set; } = Array.Empty<string>();
    public bool HasRace => RaceLabels.Length >= 3;

    public StandingsViewModel(MainViewModel shell) : base(shell) { }

    public override void Refresh()
    {
        var s = Session;
        Tabs = LeagueTabs.For(Shell, LeagueTabs.Table);
        IsCollege = s.Employed && s.InCollege && s.World.College != null;
        Race = Array.Empty<Hardwood.Desktop.Controls.LineSeries>(); RaceLabels = Array.Empty<string>();
        if (IsCollege) BuildCollege(s, s.World.College!); else BuildDrawn();
        OnPropertyChanged(nameof(Race)); OnPropertyChanged(nameof(RaceLabels)); OnPropertyChanged(nameof(HasRace));
    }

    private void BuildCollege(GameSession s, Hardwood.Core.College.CollegeWorld cw)
    {
        // College (C2): your conference on the left (its top eight play the conference tournament), the Top 25 on the right.
        // H134 (run 132): before conference play every team is 0-0, and the table read in alphabetical order with the top
        // eight shaded for the tournament. Until the first conference game it's ordered by overall record, as Home does,
        // with no tournament shading, and the title says so.
        var conf = s.MyStandings.All();
        bool before = conf.Count > 0 && conf.All(r => r.Games == 0);
        if (before) conf = conf.Select(r => s.CollegeRecord(r.Team)).OrderByDescending(r => r.WinPct).ThenByDescending(r => r.Wins).ThenByDescending(r => r.PointDiff).ToList();
        FillRecords(East, conf, r => !before && r <= 8 ? "Playoffs" : "", school: true);
        var top = cw.Top25().Select(s.CollegeRecord).ToList();
        FillRecords(West, top, _ => "");
        for (int i = 0; i < West.Count; i++) West[i] = new StandingRow
        {
            Rank = i + 1, Team = West[i].Team, Label = West[i].Team.City, W = West[i].W, L = West[i].L, Pct = West[i].Pct, GB = "", Diff = West[i].Diff,
            Home = West[i].Home, IsHuman = West[i].IsHuman, ShowRank = false,
        };
        LeftTitle = before ? $"{s.MyConference!.Name} (overall records until conference play starts in January)" : $"{s.MyConference!.Name} (conference games)";
        RightTitle = cw.FinalPoll ? "Final Top 25 (after March Madness)" : "Top 25 poll (rating and record)";
        Note = "Tournament winners get automatic March Madness bids.";
    }

    /// <summary>Games above .500 by week for the human team's conference; your team is emphasised.</summary>
    private void BuildRace()
    {
        var s = Session; var conf = s.HumanTeam.Conference;
        var played = s.Schedule.Where(g => s.Results.ContainsKey(g.Index)).OrderBy(g => g.Date).ToList();
        if (played.Count < 15) return;
        var start = played.First().Date; var end = played.Last().Date;
        var weeks = new List<DateOnly>();
        for (var d = start.AddDays(6); d <= end; d = d.AddDays(7)) weeks.Add(d);
        if (weeks.Count == 0 || weeks.Last() < end) weeks.Add(end);
        var teams = s.League.Teams.Where(t => t.Conference == conf).ToList();
        var list = new List<Hardwood.Desktop.Controls.LineSeries>();
        foreach (var t in teams)
        {
            var values = new double[weeks.Count];
            int w = 0, l = 0, k = 0;
            foreach (var g in played)
            {
                if (g.Home != t && g.Away != t) { }
                else if (s.Results[g.Index].Winner.Team == t) w++; else l++;
                while (k < weeks.Count && g.Date > weeks[k]) { values[k] = w - l; k++; }
            }
            for (; k < weeks.Count; k++) values[k] = w - l;
            list.Add(new Hardwood.Desktop.Controls.LineSeries { Name = t.Abbreviation, Values = values, Color = Avalonia.Media.Color.Parse(t.PrimaryColor), Emphasis = t == s.HumanTeam });
        }
        Race = list;
        RaceLabels = weeks.Select(d => d.ToString("MMM d")).ToArray();
    }

    /// <summary>A plain table.</summary>
    private void FillRecords(ObservableCollection<StandingRow> list, List<TeamRecord> table, Func<int, string> zone, bool school = false)
    {
        list.Clear();
        var leader = table.FirstOrDefault();
        int rank = 1;
        foreach (var r in table)
        {
            double gb = leader == null ? 0 : ((leader.Wins - r.Wins) + (r.Losses - leader.Losses)) / 2.0;
            list.Add(new StandingRow
            {
                Rank = rank, Team = r.Team, Label = school ? r.Team.City : null, W = r.Wins, L = r.Losses, Zone = zone(rank),
                Pct = r.WinPct.ToString(".000"), GB = gb <= 0 ? "-" : gb.ToString("0.#"),
                Diff = r.PointDiff.ToString("+0.0;-0.0;0.0"), Home = $"{r.HomeWins}-{r.HomeLosses}",
                IsHuman = r.Team == Session.HumanTeam,
            });
            rank++;
        }
    }

    /// <summary>A club's last ten regular-season games from a league book (a pyramid or overseas league, H31).</summary>
    public static string Last10Of(Team team, IEnumerable<BookGame> games)
    {
        var last10 = games.Where(g => g.Played && g.Involves(team) && g.Stage == Hardwood.Core.World.CompetitionSeason.RegularSeason)
            .OrderByDescending(g => g.Date).Take(10).Select(g => (g.Home == team) == (g.HomePts > g.AwayPts)).ToList();
        return last10.Count > 0 ? $"{last10.Count(x => x)}-{last10.Count(x => !x)}" : "";
    }
}

public sealed class LeaderRow
{
    public int Rank { get; init; }
    public required Player Player { get; init; }
    public string Name => Player.Name;
    public string Team { get; init; } = "";
    public string Pos => Player.PrimaryPosition.ToString();
    public int GP { get; init; }
    public double MPG { get; init; }
    public double PPG { get; init; }
    public double RPG { get; init; }
    public double APG { get; init; }
    public double SPG { get; init; }
    public double BPG { get; init; }
    public string FG { get; init; } = "";
    public string TP { get; init; } = "";
    public double Value { get; init; }
}

public sealed partial class LeadersViewModel : PageViewModel
{
    public override string Title => "League Leaders";
    public ObservableCollection<LeaderRow> Rows { get; } = new();
    public string[] Categories { get; } = { "Points", "Rebounds", "Assists", "Steals", "Blocks", "Minutes", "FG%", "3P%" };
    [ObservableProperty] private string _category = "Points";

    // Run 64 (review #13 rank 3, #464): leader cards first, the full table one click away.
    [ObservableProperty] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    public ObservableCollection<LeaderCard> Cards { get; } = new();
    partial void OnViewChanged(string value) { OnPropertyChanged(nameof(ShowCards)); OnPropertyChanged(nameof(ShowTable)); OnPropertyChanged(nameof(ShowStrip)); }

    // Run 71 (bug hunt H13): the page shows your own league's leaders (a G League or college coach saw the NBA's and
    // the page never said so). The League box lists your league first and the NBA second.
    public ObservableCollection<string> LeagueNames { get; } = new();
    [ObservableProperty] private string? _leagueName;
    public bool HasLeagueChoice => LeagueNames.Count > 1;
    private readonly Dictionary<string, string> _keys = new();
    partial void OnLeagueNameChanged(string? value) { if (!_filling) Refresh(); }
    private bool _filling;
    private string? _homeKey;

    public LeadersViewModel(MainViewModel shell) : base(shell) => FillLeagues();
    partial void OnCategoryChanged(string value) => FillTable();

    /// <summary>Your league first (where your club plays), then the NBA when that isn't yours.</summary>
    private void FillLeagues()
    {
        var s = Session;
        _filling = true;
        LeagueNames.Clear(); _keys.Clear();
        _homeKey = LeagueBook.HomeOf(s, s.HumanTeam)?.Key;
        void Add(LeagueBook? b) { if (b != null && !_keys.ContainsValue(b.Key)) { LeagueNames.Add(b.Name); _keys[b.Name] = b.Key; } }
        Add(LeagueBook.HomeOf(s, s.HumanTeam));
        Add(LeagueBook.Get(s, LeagueBook.NablKey));
        LeagueName = LeagueNames.FirstOrDefault();
        _filling = false;
        OnPropertyChanged(nameof(HasLeagueChoice));
    }

    /// <summary>The key of the league on show (the NBA when nothing else is known).</summary>
    public string LeagueKey => LeagueName != null && _keys.TryGetValue(LeagueName, out var k) ? k : LeagueBook.NablKey;

    /// <summary>A card's "Full list": that stat as the table.</summary>
    public void ShowFull(string category) { Category = category; View = "Full table"; }
    [RelayCommand] private void BackToCards() => View = "Cards";

    /// <summary>One player's season in the league on show, in one shape whatever league runs it.</summary>
    public sealed record Line(Player Player, int TeamId, int Games, double Mpg, double Ppg, double Rpg, double Apg, double Spg, double Bpg,
        double FgPct, double TpPct, int Fga, int Tpa)
    {
        /// <summary>Run 363: the season's totals, as counted (never the average times the games).</summary>
        public int Pts { get; init; }
        public int Reb { get; init; }
        public int Ast { get; init; }
        public int Stl { get; init; }
        public int Blk { get; init; }
        public int Doubles { get; init; }
        public bool Qualifies { get; init; } = true;
    }
    private List<Line> _all = new(), _qualified = new();

    private Func<Line, double> LineKey(string category) => LineKey(category, LeagueKey == LeagueBook.CollegeKey);

    /// <summary>
    /// K-review #18 item 3 (run 133): shooting leaders need volume. The NCAA's minimums are 5 field goals and 2.5 threes
    /// made a game (a 65% three-point "leader" in December had a handful of attempts). Run 363: the pros' percentages need 3
    /// attempts a game (`danny-pro-leaders-mockup-dec5`).
    /// </summary>
    public static Func<Line, double> LineKey(string category, bool college) => category switch
    {
        "Rebounds" => x => x.Rpg, "Assists" => x => x.Apg, "Steals" => x => x.Spg, "Blocks" => x => x.Bpg,
        "Minutes" => x => x.Mpg, LeaderCards.DoubleDoubles => x => x.Doubles,
        "FG%" => x => LeaderCards.Shoots(x.Games, x.Fga, x.FgPct * x.Fga, college, three: false) ? x.FgPct : 0,
        "3P%" => x => LeaderCards.Shoots(x.Games, x.Tpa, x.TpPct * x.Tpa, college, three: true) ? x.TpPct : 0,
        _ => x => x.Ppg,
    };

    private void FillTable()
    {
        Rows.Clear();
        var s = Session;
        var key = LineKey(Category);
        int rank = 1;
        foreach (var x in _qualified.Where(q => key(q) > 0).OrderByDescending(key).ThenBy(q => q.Games).ThenBy(q => q.Player.Id).Take(40))
        {
            Rows.Add(new LeaderRow
            {
                Rank = rank++, Player = x.Player, Team = s.FindTeam(x.TeamId)?.Abbreviation ?? "", GP = x.Games,
                MPG = Math.Round(x.Mpg, 1), PPG = Math.Round(x.Ppg, 1), RPG = Math.Round(x.Rpg, 1), APG = Math.Round(x.Apg, 1),
                SPG = Math.Round(x.Spg, 1), BPG = Math.Round(x.Bpg, 1),
                FG = $"{x.FgPct * 100:F1}", TP = x.Tpa > 0 ? $"{x.TpPct * 100:F1}" : "-", Value = Math.Round(key(x), 3),
            });
        }
    }
}
