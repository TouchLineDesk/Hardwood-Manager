using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 362: one of the Overview's six tiles.</summary>
public sealed record TeamTile(string Label, string Value, string Note, IBrush Fg, string Tip = "");

/// <summary>Run 362: a man in THE CORE (most minutes). The ability numbers are tier-coloured by <see cref="AbilityBadge"/>.</summary>
public sealed record CoreCard(Player Player, Team Team, string Sub, string Line, string Ca, string Pa)
{
    public IBrush Edge => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(AbilityBadge.CaColor(Ca));
}

/// <summary>Run 362: one BY THE NUMBERS bar: where the club ranks in its own league.</summary>
public sealed record TeamRankBar(string Label, string Rank, string Value, double Fill, IBrush BarBrush, IBrush Fg, string Tip);

/// <summary>H516 (run 371): a club colour with its own brush (a colour bound from text drew nothing).</summary>
public sealed record ColourSwatch(string Label, string Value, IBrush Fill);

/// <summary>Run 362: a COMING UP row (the next games, with the night's channel).</summary>
public sealed record ComingRow(string Day, Team? Team, string Opponent, string Note, IBrush Fg, string? Tip = null);

/// <summary>Run 362: a roster row as drawn (no shirt numbers: Danny closed H461).</summary>
public sealed record DrawnRosterRow(Player Player, string Pos, string Age, string Nat, string Ca, string Pa,
    string Contract, IBrush ContractFg, string Mpg, string Ppg, string Rpg, string Apg, string Morale, int Band)
{
    public IBrush MoraleBg => Band == 2 ? Drawn.GreenBg : Band == 1 ? Drawn.Track : Drawn.B("#3A1E1E");
    public IBrush MoraleFg => Band == 2 ? Drawn.Green : Band == 1 ? Drawn.Grey : Drawn.Red;
}

/// <summary>Run 362: a banner in the rafters (a title, a cup or a final this career won or reached).</summary>
public sealed record BannerCard(string Year, string Label, CompetitionBrand? Brand, bool Won)
{
    public IBrush Bg => Won
        ? new LinearGradientBrush
        {
            StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new Avalonia.RelativePoint(0, 1, Avalonia.RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#C9A24A"), 0), new GradientStop(Color.Parse("#8A6B28"), 1) },
        }
        : new LinearGradientBrush
        {
            StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new Avalonia.RelativePoint(0, 1, Avalonia.RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#E8EBF0"), 0), new GradientStop(Color.Parse("#C8CDD6"), 1) },
        };
    public IBrush Fg => Won ? Drawn.B("#14110A") : Drawn.B("#1B2029");
}

/// <summary>Run 362: a line of THE BOOK SO FAR.</summary>
public sealed record BookLine(string Key, string Value, IBrush Fg, string Tip = "");

/// <summary>Run 362: one season of SEASON BY SEASON (the title season gold, this one blue).</summary>
public sealed record TeamSeasonLine(string Year, string Record, double Fill, string Result, bool Title, bool Now)
{
    public IBrush Bg => Title ? Drawn.GoldBg : Now ? Drawn.BlueBg : Brushes.Transparent;
    public IBrush BarBrush => Title ? Drawn.Gold : Drawn.GreenBar;
    public IBrush Fg => Title ? Drawn.Gold : Now ? Drawn.Blue : Drawn.Grey;
}

/// <summary>Run 362: a TEAM AWARDS row. <paramref name="Player"/> is null when the man has left the world (the name still shows).</summary>
public sealed record TeamAwardLine(string Award, string Who, string Year, Player? Player, bool You)
{
    public IBrush Fg => You ? Drawn.Gold : PlayerLink.Gold;
    public bool HasLink => Player != null;
}

/// <summary>Run 362: a jersey card on Club identity; clicking one says when it is worn.</summary>
public sealed record KitCard(string Label, string When, string Word, Color Body, Color Trim, bool On, IRelayCommand Pick, Hardwood.Core.Graphics.KitCut Cut = Hardwood.Core.Graphics.KitCut.Classic, Avalonia.Media.Imaging.Bitmap? Photo = null)
{
    public IBrush Bg => On ? Drawn.B("#222A38") : Drawn.Row;
    public IBrush Edge => On ? Drawn.Gold : Drawn.PillLine;
}

/// <summary>
/// Run 362 (queue item 11, `danny-team-page-mockup-dec5` and `danny-pages-both-worlds-dec5`): the Team page as drawn, for a
/// club and for a college program. View only (O1, #1485): every number is read from what the world records, and a fact the
/// world keeps no data for is left out rather than invented.
/// </summary>
public sealed partial class TeamViewModel
{
    public bool IsOverview => SelectedTab == 0;
    public bool IsRoster => SelectedTab == 1;
    public bool IsLegacy => SelectedTab == 2;
    public bool IsClub => SelectedTab == 3;
    public bool IsStats => SelectedTab == 4;
    public bool IsGames => SelectedTab == 5;

    [ObservableProperty] private List<ViewTab> _teamTabs = new();
    [ObservableProperty] private IBrush _bannerBrush = Brushes.Transparent;
    [ObservableProperty] private IBrush _accentBrush = Brushes.Gray;
    [ObservableProperty] private string _homeLine = "";
    [ObservableProperty] private List<string> _traitChips = new();
    [ObservableProperty] private string _bigRecord = "0-0";
    [ObservableProperty] private string _standingLine = "";
    [ObservableProperty] private IBrush _standingFg = Drawn.Grey;
    [ObservableProperty] private List<FormBlock> _form = new();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasFormNote))] private string _formNote = "";
    public bool HasFormNote => FormNote.Length > 0;
    [ObservableProperty] private List<TeamTile> _tiles = new();
    [ObservableProperty] private List<CoreCard> _core = new();
    [ObservableProperty] private string _coreHead = "";
    [ObservableProperty] private string _ranksHead = "";
    [ObservableProperty] private List<TeamRankBar> _rankBars = new();
    [ObservableProperty] private List<ComingRow> _coming = new();
    [ObservableProperty] private string _comingEmpty = "";
    [ObservableProperty] private List<DrawnRosterRow> _rosterRows = new();
    [ObservableProperty] private List<BannerCard> _banners2 = new();
    [ObservableProperty] private string _raftersNote = "";
    [ObservableProperty] private string _emptySlot = "";
    [ObservableProperty] private string _bookHead = "";
    [ObservableProperty] private List<BookLine> _book = new();
    [ObservableProperty] private string _bookNote = "";
    [ObservableProperty] private List<TeamSeasonLine> _seasonLines = new();
    [ObservableProperty] private string _seasonsNote = "";
    [ObservableProperty] private List<TeamAwardLine> _teamAwards = new();
    [ObservableProperty] private string _awardsEmpty = "";
    [ObservableProperty] private List<OverviewLine> _clubRecords = new();
    [ObservableProperty] private string _recordsNote = "";
    [ObservableProperty] private List<KitCard> _kits = new();
    [ObservableProperty] private string _courtNote = "";
    [ObservableProperty] private List<ColourSwatch> _colourSwatches = new();
    private int _kit;

    /// <summary>Run 537: the club's retired numbers, on the board over the Legacy tab.</summary>
    public JerseyBoardModel Raised { get; }
    public const int LegacyTab = 2;

    /// <summary>The Legacy tab with this man's banner on the board.</summary>
    public void ShowJersey(int playerId)
    {
        Raised.Show(JerseyShow.Build(Session, Team), playerId);
        SelectedTab = LegacyTab;
    }

    partial void OnSelectedTabChanged(int value)
    {
        foreach (var n in new[] { nameof(IsOverview), nameof(IsRoster), nameof(IsLegacy), nameof(IsClub), nameof(IsStats), nameof(IsGames) }) OnPropertyChanged(n);
        BuildTeamTabs();
    }

    /// <summary>H272 (run 408): short labels ("Club", "Schedule"), so the six tabs keep one row at 1280/130% with the assistant open.</summary>
    private void BuildTeamTabs() => TeamTabs = new[] { "Overview", "Roster", "Legacy", "Club", "Stats", "Schedule" }
        .Select((t, i) => new ViewTab(t, SelectedTab == i, new RelayCommand(() => SelectedTab = i))).ToList();

    /// <summary>Everything the four drawn tabs show. Called at the end of <see cref="Refresh"/>, with the overview already built.</summary>
    private void RefreshDrawn(GameSession s, Team t, TeamOverview o)
    {
        BuildTeamTabs();
        BannerBrush = Drawn.Banner(t);
        AccentBrush = Drawn.Accent(t);
        var today = s.Today;
        var home = LeagueBook.HomeOf(s, t);
        var table = home?.Table() ?? new List<BookTableRow>();
        var mine = table.FirstOrDefault(r => r.Team == t);
        var games = (home?.Games() ?? new List<BookGame>()).Where(g => g.Involves(t)).ToList();
        var played = games.Where(g => g.Played).OrderBy(g => g.Date).ToList();
        // Any total on this page must cover the same games as the record beside it (run 361's lesson): the pros' table is the
        // regular season's, so a playoff win doesn't go into the home record. College counts every game, as its table does.
        var counted = played.Where(g => o.College || g.Stage.Length == 0 || g.Stage == CompetitionSeason.RegularSeason || g.Stage == "Regular season").ToList();
        bool Won(BookGame g) => g.Home == t ? g.HomePts > g.AwayPts : g.AwayPts > g.HomePts;

        // ---- the club banner: where it plays, how it is doing, and the last ten.
        var where = new List<string>();
        if (home != null) where.Add(home.Name);
        if (o.Info.FirstOrDefault(x => x.Label is "Division" or "Conference") is { Value.Length: > 0 } div) where.Add(div.Value);
        if (RealClubs.ArenaOf(t) is { } arena) where.Add($"{arena}, {t.City}"); else where.Add(t.City);
        where.Add($"{t.ArenaCapacity:N0} seats");
        HomeLine = string.Join(" · ", where);
        BigRecord = o.Record.Length > 0 ? o.Record : "0-0";
        (StandingLine, StandingFg) = Standing(home, table, mine);
        // H499 (run 371): a club in Europe plays two competitions: the form and COMING UP show both, the record stays the league's.
        var every = games.Concat(OtherGames(s, t, home)).OrderBy(g => g.Date).ToList();
        // H1055 (bug run B10): "11-1" stood over ten results with three defeats: the EuroLeague's are among them, so it says so.
        FormNote = every.Where(g => g.Played).TakeLast(10).Any(g => !games.Contains(g)) ? "Last 10, all competitions" : "";
        Form = every.Where(g => g.Played).TakeLast(10).Select(g =>
        {
            bool win = Won(g);
            var opp = g.Home == t ? g.Away : g.Home;
            return new FormBlock(win ? "W" : "L", win ? Drawn.GreenBar : Drawn.RedBar, Drawn.B("#0F1218"),
                $"{(win ? "W" : "L")} {(g.Home == t ? g.HomePts : g.AwayPts)}-{(g.Home == t ? g.AwayPts : g.HomePts)} {(g.Home == t || g.Neutral ? "vs" : "at")} {opp.Abbreviation} · {g.Date:ddd MMM d}");
        }).ToList();

        // ---- the Overview.
        var (rates, of) = Rates(home, table, t, o.College);
        RanksHead = of > 0 ? $"BY THE NUMBERS · LEAGUE RANK OF {of}" : "BY THE NUMBERS";
        RankBars = rates;
        TraitChips = Traits(s, t, rates, o.College);
        Tiles = BuildTiles(s, t, o, mine, counted, rates);
        var stats = (home?.Stats() ?? new List<BookStat>()).Where(x => x.TeamId == t.Id).ToDictionary(x => x.PlayerId);
        CoreHead = stats.Count > 0 ? "THE CORE · MOST MINUTES THIS SEASON" : "THE CORE · THE BEST OF THE ROSTER, UNTIL THE GAMES START";
        bool prospect = s.World.College?.Programs.Contains(t) == true;
        double knowledge(Player p) => Scouting.Knowledge(s.HumanTeam, p, prospect: prospect);
        var order = t.Roster.OrderByDescending(p => stats.TryGetValue(p.Id, out var st) ? st.Min : 0).ThenByDescending(p => p.CurrentAbility).ToList();
        Core = order.Take(6).Select(p =>
        {
            stats.TryGetValue(p.Id, out var st);
            double k = knowledge(p);
            return new CoreCard(p, t, $"{p.PrimaryPosition} · {p.Age(today)} · {p.Nationality}",
                st is { G: > 0 } ? $"{st.Ppg:F1} ppg · {st.Rpg:F1} rpg · {st.Apg:F1} apg" : $"{(p.Contract is { } c ? Budgets.Money(c.Salary) : prospect ? s.World.College!.ClassYearOf(p, today)?.Long ?? "" : "no deal")}",
                Scouting.Ability(p, k).ToString(), PotentialOf(s, p, k, prospect));
        }).ToList();
        BuildComing(s, t, every);

        // ---- the Roster.
        RosterRows = order.Select(p =>
        {
            stats.TryGetValue(p.Id, out var st);
            double k = knowledge(p);
            bool expiring = p.Contract is { Years: <= 0 };
            return new DrawnRosterRow(p, p.PrimaryPosition.ToString(), p.Age(today).ToString(), p.Nationality,
                Scouting.Ability(p, k).ToString(), PotentialOf(s, p, k, prospect),
                p.Contract is { } c ? $"{Budgets.Money(c.Salary)} · {(c.Years <= 0 ? "expiring" : $"{c.Years} yr")}" : "-",
                expiring ? Drawn.Amber : Drawn.Grey,
                st is { G: > 0 } ? st.Mpg.ToString("0.0") : "-", st is { G: > 0 } ? st.Ppg.ToString("0.0") : "-",
                st is { G: > 0 } ? st.Rpg.ToString("0.0") : "-", st is { G: > 0 } ? st.Apg.ToString("0.0") : "-",
                PeopleEngine.Mood(p.Morale), MoodRow.Band(p.Morale));
        }).ToList();

        BuildLegacyDrawn(s, t, o, mine, counted);
        BuildClubIdentity(t);
    }

    /// <summary>A college player's potential is exact (run 289); a pro's is what your scouts believe.</summary>
    private static string PotentialOf(GameSession s, Player p, double k, bool prospect)
        => (prospect ? s.CollegePotentialOf(p)?.ToString() : null) ?? Scouting.Potential(p, k).ToString();

    /// <summary>The club's games outside its home league (the EuroLeague and the cups), with the competition's name as the stage.</summary>
    private static IEnumerable<BookGame> OtherGames(GameSession s, Team t, LeagueBook? home)
    {
        if (home == null || home.Key is LeagueBook.NablKey or LeagueBook.CollegeKey) yield break;
        foreach (var (comp, f) in s.World.FixturesOf(t.Id))
            if (comp.Key != home.Key && s.World.FixtureTeam(f.HomeId) is { } h && s.World.FixtureTeam(f.AwayId) is { } a)
                yield return new BookGame(f.Date, h, a, f.Played ? f.HomePts : null, f.Played ? f.AwayPts : null, comp.Profile.Name, null);
    }

    /// <summary>"1st in the Revolution · 2.5 games clear", from the club's own group (run 263: the club's own series).</summary>
    private static (string, IBrush) Standing(LeagueBook? home, List<BookTableRow> table, BookTableRow? mine)
    {
        if (home == null || mine == null) return ("", Drawn.Muted);
        var group = table.Where(r => r.Group == mine.Group).ToList();
        int rank = group.IndexOf(mine) + 1;
        // H518 (run 382): "West · Frontier" is a division inside a conference; "1st in the West" read as the conference's leader.
        string what = mine.Group.Split(" · ", 2) is { Length: 2 } cd ? $"{cd[1]} division ({cd[0]})" : mine.Group.Length > 0 ? mine.Group : home.Name;
        if (mine.G == 0) return ($"{char.ToUpperInvariant(what[0])}{what[1..]} · no games played yet", Drawn.Muted);
        string gap = "";
        if (group.Count > 1)
        {
            var other = rank == 1 ? group[1] : group[0];
            // H500 (run 371): a college table is ranked on the conference record, which the book keeps in the zone's words.
            var (ow, ol) = Ranked(other); var (mw, ml) = Ranked(mine);
            if (mw + ml + ow + ol == 0) return ($"{what} · conference play to come", Drawn.Grey);
            double gb = ((ow - mw) + (ml - ol)) / 2.0;
            double by = Math.Abs(gb);
            string games = Math.Abs(by - 1) < 0.01 ? "game" : "games";
            gap = by < 0.01 ? " · level" : rank == 1 ? $" · {by:0.#} {games} clear" : $" · {by:0.#} {games} behind";
        }
        return ($"{Drawn.Ord(rank)} in the {what}{gap}", rank == 1 ? Drawn.Green : rank <= Math.Max(1, group.Count / 2) ? Drawn.Grey : Drawn.Amber);
    }

    private static (int W, int L) Ranked(BookTableRow r) =>
        r.Zone.EndsWith(" in conf", StringComparison.Ordinal) && r.Zone[..^8].Split('-') is { Length: 2 } p && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int l) ? (w, l) : (r.W, r.L);

    /// <summary>
    /// The six league-rank bars, and the number of clubs they rank among. Points scored and allowed are added up from the
    /// games, not read off the table: the college table carries no points at all (`LeagueBook.College`), and a rank worked
    /// out from zeros would make every program first.
    /// </summary>
    private static (List<TeamRankBar> Bars, int Of) Rates(LeagueBook? home, List<BookTableRow> table, Team t, bool college)
    {
        var bars = new List<TeamRankBar>();
        if (home == null || table.Count == 0) return (bars, 0);
        var teams = table.Select(r => r.Team).Distinct().ToList();
        if (!teams.Contains(t)) return (bars, 0);
        // The pros' per-game numbers are the regular season's, as TeamOverview's are; college counts every game, as its table does.
        var gp = teams.ToDictionary(x => x, _ => 0);
        var forPts = teams.ToDictionary(x => x, _ => 0.0);
        var agPts = teams.ToDictionary(x => x, _ => 0.0);
        foreach (var g in home.Games().Where(g => g.Played && (college || g.Stage.Length == 0 || g.Stage == CompetitionSeason.RegularSeason || g.Stage == "Regular season")))
        {
            if (gp.ContainsKey(g.Home)) { gp[g.Home]++; forPts[g.Home] += g.HomePts!.Value; agPts[g.Home] += g.AwayPts!.Value; }
            if (gp.ContainsKey(g.Away)) { gp[g.Away]++; forPts[g.Away] += g.AwayPts!.Value; agPts[g.Away] += g.HomePts!.Value; }
        }
        var played = teams.Where(x => gp[x] > 0).ToList();
        int of = played.Count;
        if (of == 0 || gp[t] == 0) return (bars, 0);
        void Add(string label, Func<Team, double> value, bool higher, Func<double, string> text, string tip)
        {
            double mine = value(t);
            int rank = 1 + played.Count(x => higher ? value(x) > mine + 1e-9 : value(x) < mine - 1e-9);
            bars.Add(new TeamRankBar(label, Drawn.Ord(rank), text(mine), (of - rank + 1) / (double)of * 100,
                rank <= Math.Ceiling(of / 3.0) ? Drawn.GreenBar : rank > of - Math.Ceiling(of / 3.0) ? Drawn.RedBar : Drawn.Bar,
                rank <= Math.Ceiling(of / 3.0) ? Drawn.Green : rank > of - Math.Ceiling(of / 3.0) ? Drawn.Red : Drawn.Grey, tip));
        }
        double Pf(Team x) => forPts[x] / gp[x];
        double Pa(Team x) => agPts[x] / gp[x];
        Add("Offence", Pf, true, v => v.ToString("0.0"), "Points scored a game, and where that ranks in this league");
        Add("Defence", Pa, false, v => v.ToString("0.0"), "Points allowed a game: 1st is the fewest");
        Add("Margin", x => Pf(x) - Pa(x), true, v => (v >= 0 ? "+" : "\u2212") + Math.Abs(v).ToString("0.0"), "Points scored less points allowed, a game");
        // Assists, rebounds and the three-point share come from the players' totals in this league.
        var byTeam = home.Stats().GroupBy(x => x.TeamId).ToDictionary(g => g.Key, g => (Ast: g.Sum(x => x.Ast), Reb: g.Sum(x => x.Reb), Fga: g.Sum(x => x.Fga), Tpa: g.Sum(x => x.Tpa)));
        double Per(Team x, Func<(int Ast, int Reb, int Fga, int Tpa), int> pick) => byTeam.TryGetValue(x.Id, out var v) && gp[x] > 0 ? pick(v) / (double)gp[x] : 0;
        double Share(Team x) => byTeam.TryGetValue(x.Id, out var v) && v.Fga > 0 ? v.Tpa / (double)v.Fga : 0;
        if (byTeam.Count > 0)
        {
            Add("Assists", x => Per(x, v => v.Ast), true, v => v.ToString("0.0"), "Assists a game");
            Add("Rebounding", x => Per(x, v => v.Reb), true, v => v.ToString("0.0"), "Rebounds a game");
            if (byTeam.Values.Any(v => v.Fga > 0)) Add("Three-point rate", Share, true, v => v.ToString("0%"), "The share of the club's shots taken from three");
        }
        return (bars, of);
    }

    /// <summary>Trait chips drawn from the club's own numbers, never invented: each one is a rank or a number on this page.</summary>
    private static List<string> Traits(GameSession s, Team t, List<TeamRankBar> rates, bool college)
    {
        var chips = new List<string>();
        foreach (var r in rates)
        {
            int rank = int.TryParse(new string(r.Rank.TakeWhile(char.IsDigit).ToArray()), out var n) ? n : 99;
            if (rank <= 3)
                chips.Add(r.Label switch
                {
                    "Offence" => "Top-3 offence", "Defence" => "Top-3 defence", "Margin" => "Top-3 margin",
                    "Assists" => "Passing team", "Rebounding" => "Rebounding team", "Three-point rate" => "Three-point team", _ => r.Label,
                });
        }
        if (t.Roster.Count > 0)
        {
            double age = t.Roster.Average(p => (double)p.Age(s.Today));
            if (!college && age >= 29) chips.Add("Veteran roster");
            if (!college && age <= 24.5) chips.Add("Young roster");
        }
        if (!college && s.FanFavourite(t) is { } fav) chips.Insert(0, $"Fans' favourite: {fav.Name}");   // run 455
        if (t.Money.FanBase >= 75) chips.Add("Passionate support");
        else if (t.Money.FanBase < 35) chips.Add("Small following");
        return chips.Take(4).ToList();
    }

    /// <summary>
    /// The six tiles. Record, home form, the seats, the money and the squad's age are what the world records; the board's
    /// approval is kept for your own job only, so another club's sixth tile is its margin.
    /// </summary>
    private List<TeamTile> BuildTiles(GameSession s, Team t, TeamOverview o, BookTableRow? mine, List<BookGame> counted, List<TeamRankBar> rates)
    {
        var tiles = new List<TeamTile>();
        // College plays its invitationals, showcases, conference tournaments and March on neutral floors (`CollegeGame.IsNeutral`,
        // which the book keeps as the event's name in `Stage`), so those games are neither home nor away games.
        bool Neutral(BookGame g) => g.Neutral;
        var atHome = counted.Where(g => g.Home == t && !Neutral(g)).ToList();
        var away = counted.Where(g => g.Away == t && !Neutral(g)).ToList();
        var neutral = counted.Where(Neutral).ToList();
        static string Rec(List<BookGame> gs, bool home) => $"{gs.Count(g => home ? g.HomePts > g.AwayPts : g.AwayPts > g.HomePts)}-{gs.Count(g => home ? g.HomePts < g.AwayPts : g.AwayPts < g.HomePts)}";
        string neutralRec = $"{neutral.Count(g => (g.Home == t ? g.HomePts : g.AwayPts) > (g.Home == t ? g.AwayPts : g.HomePts))}-{neutral.Count(g => (g.Home == t ? g.HomePts : g.AwayPts) < (g.Home == t ? g.AwayPts : g.HomePts))}";
        tiles.Add(new("RECORD", BigRecord, StandingLine.Length > 0 ? StandingLine : "no games played yet", StandingFg));
        tiles.Add(new("HOME", atHome.Count == 0 ? "-" : Rec(atHome, true),
            // H559: "HOME - · no games away yet" before any game; say so once.
            counted.Count == 0 ? "no games played yet"
                : (atHome.Count == 0 ? "no home games yet · " : "") + (away.Count == 0 ? "no games away yet" : $"away {Rec(away, false)}") + (neutral.Count > 0 ? $" · neutral {neutralRec}" : ""),
            atHome.Count == 0 ? Drawn.Muted : Drawn.Grey,
            "This season's record at home, away and (where there are any) on a neutral floor. The three add up to the record above."));
        // Fan culture (run 455): your club's crowds this season (from the fans' mood each home night) and every pro club's favourite.
        var fav = o.College ? null : s.FanFavourite(t);
        string favLine = fav != null ? $" The crowd's favourite: {fav.Name}." : "";
        var nights = IsYours ? s.FanNights() : new List<FanNight>();
        if (nights.Count > 0)
        {
            int avg = (int)Math.Round(nights.Average(n => n.Crowd) / 10.0) * 10, sold = nights.Count(n => n.SoldOut);
            tiles.Add(new("SEATS", $"{avg:N0}", $"average, of {t.ArenaCapacity:N0} · {Drawn.Plural(sold, "sell-out")}", Drawn.Grey,
                $"The average home crowd in the league this season, of {t.ArenaCapacity:N0} seats. The fans' mood fills the seats: winning and a long run of wins pack the arena; a losing run empties it. Fans now: {FanCulture.Word(s.MyFanMood() ?? 50)}. Support: {TeamOverview.FanWord(t.Money.FanBase)} ({t.Money.FanBase:0}).{favLine}"));
        }
        else
            tiles.Add(new("SEATS", $"{t.ArenaCapacity:N0}", $"support: {TeamOverview.FanWord(t.Money.FanBase)} ({t.Money.FanBase:0})", Drawn.Grey,
                $"The arena's capacity and the club's following.{favLine}"));
        if (!o.College && t.Money.Ready)
        {
            // H528: in your summer the deals that have ended aren't payroll until you re-sign them: count what the summer page
            // counts (`MyCommittedWages` against `MySummerBudget`) and name the deals up for renewal beside it.
            var up = IsYours ? s.MyExpiring : Array.Empty<Player>();
            long payroll = up.Count > 0 ? s.MyCommittedWages : ContractMarket.Payroll(t);
            long budget = IsYours && s.Employed ? s.MySummerBudget : t.Money.WageBudget;   // review: the summer budget stays once every deal is decided
            long room = budget - payroll;
            long upWages = up.Sum(p => p.Contract?.Salary ?? 0);
            string upLine = up.Count > 0 ? $" · {Budgets.Money(upWages)} up for renewal" : "";
            tiles.Add(new("PAYROLL", Budgets.Money(payroll),
                (room >= 0 ? $"{Budgets.Money(room)} under the {(o.BossTitle == "Owner" ? "owner's" : "AD's")} {Budgets.Money(budget)}" : $"{Budgets.Money(-room)} over the budget") + upLine,
                room >= 0 ? Drawn.Green : Drawn.Red,
                up.Count > 0 ? $"Wages signed against the budget the owner allows. {Drawn.Plural(up.Count, "deal")} that ended this summer ({Budgets.Money(upWages)} a year as they were) count only once you re-sign them."
                    : "Wages signed against the budget the owner allows"));
        }
        else if (o.College && s.World.College is { } cw)
        {
            var past = cw.PastOf(t);
            tiles.Add(new("TOURNAMENTS", past.Appearances.ToString(), past.Titles > 0 ? Drawn.Plural(past.Titles, "title") : past.FinalFours > 0 ? Drawn.Plural(past.FinalFours, "Final Four") : "no Final Four yet",
                past.Titles > 0 ? Drawn.Gold : Drawn.Grey, "The program's tournament appearances in the game's records"));
        }
        if (IsYours && s.Employed)
        {
            var job = s.Job;
            var (mood, _) = BoardViewModel.MoodNow(s);   // H608 (run 444)
            tiles.Add(new(o.College ? "AD APPROVAL" : "BOARD APPROVAL", $"{job.Confidence:0}", $"{o.BossTitle}: {mood.ToLowerInvariant()}",
                job.Confidence >= 50 ? Drawn.Green : job.Confidence >= 35 ? Drawn.Amber : Drawn.Red, "Your board's confidence, as the Board page draws it"));
        }
        else if (rates.FirstOrDefault(r => r.Label == "Margin") is { } margin)
            tiles.Add(new("MARGIN", margin.Value, $"{margin.Rank} in the league", margin.Fg, "Points scored less points allowed, a game"));
        if (t.Roster.Count > 0)
        {
            double age = t.Roster.Average(p => (double)p.Age(s.Today));
            int old = t.Roster.Count(p => p.Age(s.Today) >= 33);
            tiles.Add(new("AVERAGE AGE", age.ToString("0.0"),
                o.College ? Drawn.Plural(t.Roster.Count, "player") : old > 0 ? $"{Drawn.Plural(old, "player")} 33 or older" : "nobody over 32",
                !o.College && (age >= 29.5 || old >= 2) ? Drawn.Amber : Drawn.Grey, "The roster's average age today"));
        }
        return tiles;
    }

    /// <summary>COMING UP: the club's next three games, with the night's channel (run 356) and the round where there is one.</summary>
    private void BuildComing(GameSession s, Team t, List<BookGame> games)
    {
        var next = games.Where(g => !g.Played && g.Date >= s.Today).OrderBy(g => g.Date).Take(3).ToList();
        Coming = next.Select(g =>
        {
            var opp = g.Home == t ? g.Away : g.Home;
            string note; string? tip = null;
            IBrush fg = Drawn.Muted;
            if (g.Stage.Length > 0 && g.Stage != CompetitionSeason.RegularSeason && g.Stage != "Regular season") { note = g.Stage; fg = Drawn.Amber; }
            else if (IsYours && s.Employed && s.MyGames().FirstOrDefault(mg => mg.Date == g.Date && mg.Opponent == opp && mg.Home == (g.Home == t)) is { } mg2)
            {
                // Only your own schedule can be asked what a FUTURE night looks like: `BroadcastTonight` answers for today.
                var night = s.BroadcastFor(mg2);
                note = night.Code; if (night.OnNationalTv) fg = Drawn.Gold;
                // H532 (run 390): the channel's code alone ("LES", "HSN") was unexplained: the tooltip names the channel.
                tip = $"On {night.Outlet.Name}{(night.OnNationalTv ? ", national TV" : ", the regional channel")}";
            }
            else note = g.Home == t ? "Home" : "Away";
            return new ComingRow(g.Date.ToString("MMM d").ToUpperInvariant(), opp, $"{(g.Home == t || g.Neutral ? "vs" : "at")} {opp.City}", note, fg, tip);
        }).ToList();
        ComingEmpty = Coming.Count == 0 ? "No game drawn yet." : "";
    }

    /// <summary>
    /// LEGACY: the rafters, the book, the seasons, the awards and the records. Everything comes from this career's history
    /// (<see cref="League.History"/>, the competitions' history and, in college, the program's legacy book), so the page says
    /// which seasons it covers rather than claiming an all-time record (run 361's lesson).
    /// </summary>
    private void BuildLegacyDrawn(GameSession s, Team t, TeamOverview o, BookTableRow? mine, List<BookGame> counted)
    {
        Raised.Show(JerseyShow.Build(s, t));
        var cw = s.World.College;
        var banners = new List<BannerCard>();
        string Season(int y) => $"{y}-{(y + 1) % 100:00}";
        if (o.College && cw != null)
        {
            var past = cw.PastOf(t);
            foreach (var y in past.TitleYears.OrderByDescending(x => x))
                banners.Add(new(Season(y - 1), cw.IsReal ? "NATIONAL CHAMPIONS" : "CHAMPIONS", CompetitionBrand.CollegeEvent(CollegeWorld.Madness, y), true));
            // H502 (run 371): the title years start in 1985; the older titles hang together.
            if (past.Titles - past.TitleYears.Count() is > 0 and var older)
                banners.Add(new($"+{older}", $"{(older == 1 ? "TITLE" : "TITLES")} BEFORE 1985", CompetitionBrand.CollegeEvent(CollegeWorld.Madness, 1984), true));
            RaftersNote = $"Banners from the program's record in this game · {Drawn.Plural(past.Appearances, "tournament")}, {Drawn.Plural(past.FinalFours, "Final Four")}";
            EmptySlot = "A senior's jersey hangs here when his honours, his teams' runs and his totals add up on the night of his last national final.";
        }
        else
        {
            foreach (var h in s.League.History.OrderByDescending(h => h.Season))
            {
                if (h.ChampionTeamId == t.Id) banners.Add(new(Season(h.Season), Hardwood.Core.Names.Brand.TopShort.ToUpperInvariant() + " CHAMPIONS", CompetitionBrand.League(s.League.Name, Hardwood.Core.Names.Brand.TopShort, top: true), true));
                else if (h.RunnerUpTeamId == t.Id) banners.Add(new(Season(h.Season), Hardwood.Core.Names.Brand.TopShort.ToUpperInvariant() + " FINALS", CompetitionBrand.League(s.League.Name, Hardwood.Core.Names.Brand.TopShort, top: true), false));
            }
            foreach (var c in s.World.Competitions)
                foreach (var h in c.History.OrderByDescending(h => h.Season))
                {
                    var brand = c.Profile.Kind == CompetitionKind.Continental ? CompetitionBrand.Continental(c.Profile.Name, c.Profile.Short) : CompetitionBrand.League(c.Profile.Name, c.Profile.Short);
                    if (h.ChampionId == t.Id) banners.Add(new(Season(h.Season), (c.Profile.Kind == CompetitionKind.Continental ? c.Profile.Name.ToUpperInvariant() : CompetitionBrand.MarkOf(c.Profile.Name)) + " WINNERS", brand, true));
                    else if (h.RunnerUpId == t.Id) banners.Add(new(Season(h.Season), CompetitionBrand.MarkOf(c.Profile.Name) + " FINAL", brand, false));
                    // Run 490 (L7): a promotion hangs too (not gold), from the pyramid league's own book.
                    if (h.Book?.Up.Any(x => x.Id == t.Id) == true) banners.Add(new(Season(h.Season), "PROMOTED FROM " + CompetitionBrand.MarkOf(c.Profile.Name), brand, false));
                }
            // H391 (run 371): a real franchise's real titles hang here too, the older ones together.
            var real = RealTitles(s, t);
            foreach (var y in real.Take(RealBanners)) banners.Add(new(Season(y), "NBA CHAMPIONS", CompetitionBrand.League(s.League.Name, Hardwood.Core.Names.Brand.TopShort, top: true), true));
            if (real.Count > RealBanners)
                banners.Add(new($"+{real.Count - RealBanners}", $"NBA TITLES {real[^1] + 1} TO {real[RealBanners] + 1}", CompetitionBrand.League(s.League.Name, Hardwood.Core.Names.Brand.TopShort, top: true), true));
            RaftersNote = (real.Count > 0 ? "The franchise's real titles, and banners" : "Banners") + " this career has won or reached · competition logos come from your logo pack";
            EmptySlot = s.League.Teams.Contains(t) || s.ClubBookOf(t) == null
                ? "A retired number hangs here when a Hall of Famer has played 360 games or more for this club."
                : $"A retired number hangs here when a club legend retires: {ClubLegacy.LegendSeasons}+ seasons, {ClubLegacy.LegendGames}+ games and {ClubLegacy.LegendPoints:N0}+ points ({ClubLegacy.LegendPpg:0}+ a game) for this club.";
        }
        Banners2 = banners.OrderBy(b => b.Year[0] == '+').ThenByDescending(b => b.Year).ToList();
        int realTitles = o.College ? 0 : RealTitles(s, t).Count;

        // ---- THE BOOK SO FAR.
        BookHead = "THE BOOK SO FAR";
        var book = new List<BookLine>();
        foreach (var (label, value) in o.Numbers)
            book.Add(new BookLine(realTitles > 0 && label is "Finals" or "Championships" ? $"{label}, this career" : label, value, label switch
            {
                "Championships" => value != "0" ? Drawn.Gold : Drawn.Muted,
                "Win %" => value.StartsWith(".6") || value.StartsWith(".7") || value.StartsWith(".8") || value.StartsWith(".9") || value == "1.000" ? Drawn.Green : Drawn.Ink,
                _ => Drawn.Ink,
            }));
        if (realTitles > 0) book.Add(new BookLine("Championships before it", realTitles.ToString(), Drawn.Gold));
        book.Add(new BookLine(o.College ? "Retired jerseys" : "Retired numbers", o.Retired.Count == 0 ? "None yet" : o.Retired.Count.ToString(), o.Retired.Count == 0 ? Drawn.Muted : Drawn.Gold));
        Book = book;
        BookNote = o.College
            ? "The book covers the seasons the game's records hold for this program."
            : s.League.Teams.Contains(t)
                ? "The book starts with this career: records from the seasons before it aren't in the game."
                : s.ClubBookOf(t) is { } clubKept
                    ? (clubKept.Founded > 0 ? $"Founded in {clubKept.Founded}. " : "") + "The club's book keeps its seasons from the summer after this career began; the seasons before it aren't in the game"
                        + (s.Coach.SeasonLog.Any(g => !g.College && g.TeamId == t.Id) ? ", except the ones you coached here." : ".")
                : s.Coach.SeasonLog.Any(g => !g.College && g.TeamId == t.Id)
                    ? "Outside the top league the game keeps no past seasons' tables: the record above is this season's, and the seasons below are the ones you coached here."
                    : "Outside the top league the game keeps no past seasons' tables, so the record above is this season's.";

        // ---- SEASON BY SEASON.
        var lines = new List<TeamSeasonLine>();
        if (o.College && cw != null)
        {
            foreach (var a in cw.Awards.OrderByDescending(a => a.Year))
                if (a.Records.TryGetValue(t.Id, out var r) && r.Length >= 2 && r[0] + r[1] > 0)
                {
                    bool title = r.Length >= 3 && r[2] == 7;
                    lines.Add(new TeamSeasonLine(CollegeAwards.SeasonText(a.Year), $"{r[0]}-{r[1]}", r[0] / (double)Math.Max(1, r[0] + r[1]) * 100,
                        title ? "NATIONAL CHAMPIONS" : r.Length >= 3 && r[2] >= 1 ? CollegeAwardsText.Reached(r[2]) : r.Length >= 3 && r[2] == 0 ? "the First Four" : "No tournament", title, false));
                }
        }
        else
        {
            foreach (var h in s.League.History.OrderByDescending(h => h.Season))
                foreach (var (tid, w, l) in h.Records.Where(x => x.teamId == t.Id))
                {
                    bool title = h.ChampionTeamId == t.Id;
                    string result = title ? $"{Hardwood.Core.Names.Brand.TopShort} CHAMPIONS" : h.RunnerUpTeamId == t.Id ? "Lost the final" : "";
                    lines.Add(new TeamSeasonLine($"{h.Season}-{(h.Season + 1) % 100:00}", $"{w}-{l}", w / (double)Math.Max(1, w + l) * 100, result, title, false));
                }
            // Run 490 (L7): a lower US club's own seasons, from its book.
            if (s.League.Honours.Clubs.TryGetValue(t.Id, out var clubBook))
                foreach (var y in clubBook.Years.OrderByDescending(y => y.Season))
                {
                    string year = $"{y.Season}-{(y.Season + 1) % 100:00}";
                    if (lines.Any(l => l.Year == year)) continue;
                    bool won = y.Result == "Champions";
                    string what = won ? $"{y.League} CHAMPIONS" : y.Result.Length > 0 ? $"{y.Result} · {y.League}" : y.Place > 0 ? $"{TeamOverview.Ordinal(y.Place)} in the {y.League}" : y.League;
                    lines.Add(new TeamSeasonLine(year, $"{y.Wins}-{y.Losses}", y.Wins / (double)Math.Max(1, y.Wins + y.Losses) * 100, what, won, false));
                }
            // H513 (run 384): below the top league and abroad the game keeps no club tables, but your own seasons here are in your log.
            foreach (var g in s.Coach.SeasonLog.Where(g => !g.College && g.TeamId == t.Id).OrderByDescending(g => g.Season))
            {
                string year = $"{g.Season}-{(g.Season + 1) % 100:00}";
                if (lines.Any(l => l.Year == year)) continue;
                lines.Add(new TeamSeasonLine(year, $"{g.Wins}-{g.Losses}", g.Wins / (double)Math.Max(1, g.Wins + g.Losses) * 100, g.Result, false, false));
            }
            lines = lines.OrderByDescending(l => l.Year, StringComparer.Ordinal).ToList();
        }
        // H498 (run 371): once the season is in the history it has its row; elsewhere a season that's done isn't "in progress".
        bool done = s.Phase == SessionPhase.Offseason || s.World.Competitions.FirstOrDefault(c => c.Key == LeagueBook.HomeOf(s, t)?.Key)?.Season.IsComplete == true
            || o.College && cw?.Season.ChampionId != null;
        if (mine is { G: > 0 } && lines.All(l => l.Year != home0(s, t)))
            lines.Insert(0, new TeamSeasonLine(home0(s, t), $"{mine.W}-{mine.L}", mine.W / (double)Math.Max(1, mine.G) * 100,
                $"{(done ? "Finished" : "In progress")}{(StandingLine.Length > 0 ? " · " + StandingLine : "")}", false, !done));
        SeasonLines = lines;
        SeasonsNote = lines.Count == 0 ? "No season is in the records for this club yet." : "";

        // ---- TEAM AWARDS and CLUB RECORDS.
        var awards = new List<TeamAwardLine>();
        foreach (var a in o.Awards)
            foreach (var (season, winner) in a.Winners)
            {
                var who = s.AnyPlayer(t.Roster.FirstOrDefault(p => p.Name == winner)?.Id ?? -1);
                awards.Add(new TeamAwardLine(a.Name, winner, season, who, winner == s.Coach.Name));
            }
        TeamAwards = awards.OrderByDescending(a => a.Year).ToList();
        AwardsEmpty = awards.Count == 0 ? "No award has come to this club in this career yet." : "";
        var records = new List<OverviewLine>();
        if (o.College && LegacyTables.Count > 0)
            foreach (var tb in LegacyTables.Take(3))
                if (tb.Rows.Count > 0) records.Add(new OverviewLine(tb.Title, $"{tb.Rows[0].Value} · {tb.Rows[0].Name}"));
        if (!o.College)
        {
            var best = s.League.History.SelectMany(h => h.Records.Where(x => x.teamId == t.Id).Select(x => (h.Season, x.wins, x.losses)))
                .OrderByDescending(x => x.wins).FirstOrDefault();
            if (best.wins > 0) records.Add(new OverviewLine("Most wins, one season", $"{best.wins} · {best.Season}-{(best.Season + 1) % 100:00}"));
            // H501 (run 449): the top league's clubs keep their biggest win and longest streak across seasons in the league's
            // record book; this season's games still count for a club the book hasn't seen (an older save, a league abroad).
            // A club outside the top league now shows this season's games only, as before: its kept bests are top-league ones.
            var kept = s.League.Teams.Contains(t) ? s.League.Records.Clubs.GetValueOrDefault(t.Id) : null;
            var big = counted.Select(g => (g, m: g.Home == t ? g.HomePts!.Value - g.AwayPts!.Value : g.AwayPts!.Value - g.HomePts!.Value)).Where(x => x.m > 0).OrderByDescending(x => x.m).FirstOrDefault();
            if (kept?.BiggestWin is { } bw && (big.g == null || bw.Value >= big.m))
                records.Add(new OverviewLine("Biggest win", $"{bw.Value:0} · {bw.Detail} {bw.Opponent}, {Season(bw.Season)}"));
            else if (big.g != null)
                records.Add(new OverviewLine("Biggest win", $"{big.m} · {(big.g.Home == t ? "vs" : "at")} {(big.g.Home == t ? big.g.Away : big.g.Home).Abbreviation}, {home0(s, t)}"));
            int streak = 0, run = 0;
            foreach (var g in counted) { bool w = g.Home == t ? g.HomePts > g.AwayPts : g.AwayPts > g.HomePts; run = w ? run + 1 : 0; streak = Math.Max(streak, run); }
            if (kept != null && kept.LongestStreak > 0 && kept.LongestStreak >= streak)
                records.Add(new OverviewLine("Longest win streak", $"{kept.LongestStreak} · {Season(kept.StreakSeason)}"));
            else if (streak > 0) records.Add(new OverviewLine("Longest win streak", $"{streak} · {home0(s, t)}"));
        }
        ClubRecords = records;
        RecordsNote = records.Count == 0
            ? "Club records start with this career: they fill in as seasons are played."
            : o.College ? "The program's full record book is further down this tab."
            : s.League.Teams.Contains(t)
                ? "Regular-season records from this career's seasons in the top league."
                : "Outside the top league the biggest win and the streak are this regular season's (the book keeps top-league seasons only).";
    }

    private const int RealBanners = 6;
    /// <summary>The seasons (first year) this real franchise won the NBA before the career, newest first; empty for any other club.</summary>
    private static List<int> RealTitles(GameSession s, Team t)
    {
        if (!Hardwood.Core.RealWorld.RealWorldData.IsReal(s.League)) return new();
        int i = t.Id - 1;   // a franchise keeps the slot it was made in, wherever it plays (as History reads it)
        var teams = Hardwood.Core.RealWorld.RealWorldData.Teams;
        return i < 0 || i >= teams.Count ? new() : Hardwood.Core.RealWorld.RealWorldData.Seasons.Where(x => x.ChampionFranchise == teams[i].Abbr).Select(x => x.Season).OrderByDescending(x => x).ToList();
    }

    private static string home0(GameSession s, Team t) => LeagueBook.HomeOf(s, t) is { } b && b.Season.Length > 0 ? b.Season : "This season";

    /// <summary>CLUB IDENTITY: the club's own facts, its colours, its jerseys and its floor. No affiliate row (`danny-no-affiliates-dec5`).</summary>
    private void BuildClubIdentity(Team t)
    {
        ColourSwatches = new List<ColourSwatch> { new("Primary", t.PrimaryColor.ToUpperInvariant(), Drawn.B(t.PrimaryColor)), new("Secondary", t.SecondaryColor.ToUpperInvariant(), Drawn.B(t.SecondaryColor)) };
        var kits = new List<KitCard>();
        var whens = new[] { "Home games", "Road games", "Alternate nights", "Dark nights" };
        for (int i = 0; i < CodeJerseys.Count; i++)
        {
            int at = i;
            var j = CodeJerseys[i];
            kits.Add(new KitCard(j.Label, at < whens.Length ? whens[at] : "", j.Word,
                j.Body, j.Trim, _kit == at, new RelayCommand(() => { _kit = at; BuildClubIdentity(Team); }), Hardwood.Core.Graphics.ClubIdentity.Kit(t), Graphics.GraphicsPackService.KitFor(t, at)));
        }
        Kits = kits;
        CourtNote = kits.Count > 0 ? $"Wearing: {kits[Math.Min(_kit, kits.Count - 1)].Label} · {kits[Math.Min(_kit, kits.Count - 1)].When}" : "";
    }
}
