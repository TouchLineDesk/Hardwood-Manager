using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 363: Standings' tabs (`danny-pro-leaders-mockup-dec5`): Table, Leaders and Awards race; a college coach's are his
/// conference, the Top 25 and the leaders. Each is a page of its own; the sidebar lights Standings for all of them.</summary>
public static class LeagueTabs
{
    public const string Table = "Table", Leaders = "Leaders", Race = "Awards race", PlayoffRace = "Playoff race", Power = "Power rankings", Preview = "Season preview", Finals = "The Finals", Bubble = "Bubble watch";
    public static IReadOnlyList<ViewTab> For(MainViewModel shell, string on)
    {
        ViewTab Tab(string label, string page, bool active) => new(label, active, new RelayCommand(() => shell.Navigate(page)));
        if (shell.Session is { Employed: true, InCollege: true } s && s.World.College != null)
        {
            ViewTab College(string label, bool conference) => new(label, false, new RelayCommand(() =>
            {
                shell.Navigate(MainViewModel.CollegeStandingsPage);
                if (shell.CurrentPage is CollegeStandingsViewModel c) { c.IsConference = conference; c.Refresh(); }
            }));
            // Run 518: the HSN bubble watch board, March Madness's bubble night by night.
            return new[] { College("Conference", true), College("Top 25", false), Tab(Leaders, MainViewModel.LeadersPage, on == Leaders), Tab(Bubble, MainViewModel.BubbleWatchPage, on == Bubble) };
        }
        // Run 517: the HSN playoff race board, the top league's race (its own conferences). H712 (run 524): it is the NBA's
        // race, so a coach outside the NBA (abroad, or in the pyramid's lower tiers; his own league's table is Table) doesn't get it.
        if (shell.Session is { Employed: true, InNabl: false })
            return new[] { Tab(Table, "Standings", on == Table), Tab(Leaders, MainViewModel.LeadersPage, on == Leaders), Tab(Race, MainViewModel.AwardsRacePage, on == Race),
                           Tab(Power, MainViewModel.PowerRankingsPage, on == Power) }   // run 531: his own league's
                .Concat(SeasonPreview.Drawn(shell.Session) ? new[] { Tab(Preview, MainViewModel.SeasonPreviewPage, on == Preview) } : Array.Empty<ViewTab>()).ToList();   // run 534
        var nba = new List<ViewTab> { Tab(Table, "Standings", on == Table), Tab(Leaders, MainViewModel.LeadersPage, on == Leaders), Tab(Race, MainViewModel.AwardsRacePage, on == Race),
                       Tab(PlayoffRace, MainViewModel.PlayoffRacePage, on == PlayoffRace), Tab(Power, MainViewModel.PowerRankingsPage, on == Power) };
        // Run 534: the HSN season preview, until the season is a week old.
        if (shell.Session is { } y && SeasonPreview.Drawn(y)) nba.Add(Tab(Preview, MainViewModel.SeasonPreviewPage, on == Preview));
        // Run 525: the HSN Finals board, from the day the Finals are set until the next season's schedule is out.
        if (shell.Session is { } x && FinalsShow.Drawn(x)) nba.Add(Tab(Finals, MainViewModel.FinalsPage, on == Finals));
        return nba;
    }
}

/// <summary>Run 363: what a place in the table leads to: the chip, the coloured edge, the legend and the card that explains it.</summary>
public sealed record EndZone(string Text, string Places, string Title, string Rule, IBrush Edge, IBrush Bg, IBrush Fg)
{
    public string Legend => Places.Length > 0 ? $"{Places}: {Text}" : Text;
}

/// <summary>Run 363: one club's row of the drawn table.</summary>
public sealed record ProRow(int Pos, int Place, Team Team, string Tag, int W, int L, string Pct, string Gb, string Home, string Away, IReadOnlyList<FormBlock> Last5,
                            string Streak, IBrush StreakFg, string Ppg, string Opp, string Diff, IBrush DiffFg, EndZone Zone, string Chip, bool Mine)
{
    public string Name => Team.FullName;
    /// <summary>"Colorado Springs Basketball Club" fits the column a size down.</summary>
    public double NameSize => Name.Length > 26 ? 12 : 13;
    public bool HasTag => Tag.Length > 0;
    public IBrush RowBg => Mine ? Drawn.GoldBg : Drawn.Card;
    public IBrush NameFg => Mine ? Drawn.Amber : Drawn.Ink;
    public FontWeight NameWeight => Mine ? FontWeight.ExtraBold : FontWeight.SemiBold;
}

/// <summary>Run 363: a labelled band of rows (a division, a conference, a cup group).</summary>
public sealed record ProGroup(string Head, IReadOnlyList<ProRow> Rows) { public bool HasHead => Head.Length > 0; }

/// <summary>
/// Run 363 (queue item 12, `danny-pro-standings-mockup-dec5`, https://claude.ai/artifact/WhbYBu95MDsF7z5nvCWFDu 'Standings (pro)'):
/// one FM-style table for every tier of the pyramid, and for a league abroad. Every number is read from the league's own book
/// (<see cref="LeagueBook"/>): its table, its regular-season games and its zones.
/// </summary>
public sealed partial class StandingsViewModel
{
    public const string ByDivision = "Division", ByConference = "Conference", ByLeague = "League", ByGroup = "Group";
    [ObservableProperty] private IReadOnlyList<ViewTab> _tabs = Array.Empty<ViewTab>();
    [ObservableProperty] private IReadOnlyList<ViewTab> _views = Array.Empty<ViewTab>();
    [ObservableProperty] private bool _hasViews;
    [ObservableProperty] private IReadOnlyList<DrawnPill> _tiers = Array.Empty<DrawnPill>();
    private List<string> _tierKeys = new();
    private bool _compact;
    /// <summary>Run 383 (H272): on a narrow page (1280 px at 130%) the league chips use the leagues' short names, so the five
    /// tiers stay on one row; the full name is the chip's tooltip. Set by the view from the table's width.</summary>
    public bool Compact { get => _compact; set { if (_compact == value) return; _compact = value; OnPropertyChanged(); if (_tierKeys.Count > 0) Tiers = TierPills(); } }

    private List<DrawnPill> TierPills() => _tierKeys.Select(k =>
    {
        string full = k == LeagueBook.NablKey ? Hardwood.Core.Names.Brand.TopShort : LeagueBook.Get(Session, k)?.Name ?? k;
        string? shortName = k == LeagueBook.NablKey ? null : Session.World.Competitions.FirstOrDefault(c => c.Key == k) is { } comp ? Hardwood.Core.World.WorldLeagues.ShortAlone(comp.Profile) : null;
        bool small = Compact && !string.IsNullOrEmpty(shortName) && shortName.Length < full.Length;
        return new DrawnPill(small ? shortName! : full, k == LeagueKey, new RelayCommand(() => ShowLeague(k)), true, small ? full : null);
    }).ToList();
    [ObservableProperty] private IReadOnlyList<DrawnPill> _conferences = Array.Empty<DrawnPill>();
    [ObservableProperty] private bool _hasConferences;
    [ObservableProperty] private IReadOnlyList<EndZone> _ends = Array.Empty<EndZone>();
    [ObservableProperty] private string _endsTitle = "";
    /// <summary>Run 376: the NBA conference on screen, whose logo stands by the title when the player has the file.</summary>
    [ObservableProperty] private string _confLogo = "";
    [ObservableProperty] private IReadOnlyList<ProGroup> _groups = Array.Empty<ProGroup>();
    [ObservableProperty] private CompetitionBrand? _brand;
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private IBrush _headlineFg = Drawn.Muted;
    /// <summary>The view picked (Division, Conference or League); a league without divisions shows its one table.</summary>
    public string View { get; private set; } = ByDivision;
    /// <summary>The league on show.</summary>
    public string LeagueKey { get; private set; } = "";
    private string? _home, _conf;

    public void ShowView(string view) { View = view; Refresh(); }
    public void ShowLeague(string key) { LeagueKey = key; _conf = null; Refresh(); }

    private static readonly IBrush GreenEdge = Drawn.B("#22C55E"), BlueEdge = Drawn.B("#3B82F6"), RedEdge = Drawn.B("#EF4444"), AmberEdge = Drawn.B("#F59E0B"), TealEdge = Drawn.B("#2DD4BF"), GreyEdge = Drawn.B("#3A4150"),
        BlueBg = Drawn.B("#14243F"), RedBg = Drawn.B("#3A1F1F"), TealBg = Drawn.B("#12322F"), TealFg = Drawn.B("#8CEBDD"), WinInk = Drawn.B("#06210F");
    private static EndZone Green(string text, string places, string title, string rule) => new(text, places, title, rule, GreenEdge, Drawn.GreenBg, Drawn.Green);
    private static EndZone Blue(string text, string places, string title, string rule) => new(text, places, title, rule, BlueEdge, BlueBg, Drawn.Blue);
    private static EndZone Red(string text, string places, string title, string rule) => new(text, places, title, rule, RedEdge, RedBg, Drawn.Red);
    private static EndZone Amber(string text, string places, string title, string rule) => new(text, places, title, rule, AmberEdge, Drawn.AmberBg, Drawn.Amber);
    private static EndZone Teal(string text, string places, string title, string rule) => new(text, places, title, rule, TealEdge, TealBg, TealFg);
    private static EndZone Grey(string text, string places, string title, string rule) => new(text, places, title, rule, GreyEdge, Drawn.Row, Drawn.Muted);
    /// <summary>H429: a 0-0 table says nothing about where anyone ends.</summary>
    private static readonly EndZone NotYet = Grey("–", "", "", "No games yet");

    private void BuildDrawn()
    {
        var s = Session;
        var me = s.Employed ? s.HumanTeam : null;
        var mine = me == null ? null : LeagueBook.HomeOf(s, me);
        if (mine?.Key == LeagueBook.CollegeKey) mine = null;
        string home = mine?.Key ?? LeagueBook.NablKey;
        if (home != _home) { _home = home; LeagueKey = home; _conf = null; }   // a new job, a promotion
        var keys = new List<string>();
        void Add(string k) { if (!keys.Contains(k) && LeagueBook.Get(s, k) != null) keys.Add(k); }
        if (home == LeagueBook.NablKey || UsaPyramid.IsPyramid(home))
        {
            Add(LeagueBook.NablKey);
            foreach (var t in UsaPyramid.LowerTiers) Add(t);
            Add(home);
        }
        else
        {
            foreach (var x in LeagueBook.Of(s, me!)) Add(x.Key);
            Add(LeagueBook.NablKey);
        }
        if (!keys.Contains(LeagueKey)) LeagueKey = home;
        var book = LeagueBook.Get(s, LeagueKey)!;
        _tierKeys = keys;
        Tiers = TierPills();
        bool top = LeagueKey == LeagueBook.NablKey;
        var profile = top ? null : s.World.Competitions.First(c => c.Key == LeagueKey).Profile;
        Brand = profile == null ? CompetitionBrand.League(Hardwood.Core.Names.Brand.TopShort, Hardwood.Core.Names.Brand.TopShort, true)
            : profile.Kind == CompetitionKind.Continental ? CompetitionBrand.Continental(profile.Name, profile.Short) : CompetitionBrand.League(profile.Name, profile.Short);

        var table = book.Table();
        var zones = Zones(s, book, profile, table);
        Ends = zones.Values.Where(z => z.Title.Length > 0).Distinct().ToList();
        EndsTitle = $"HOW THE SEASON ENDS · {(top ? Hardwood.Core.Names.Brand.TopShort : book.Name).ToUpperInvariant()}";

        // Each club's regular season, oldest first: home and away, the last five and the streak.
        var log = table.GroupBy(r => r.Team).ToDictionary(g => g.Key, _ => new List<BookGame>());
        bool left = false;
        foreach (var g in book.Games().Where(g => g.Stage == CompetitionSeason.RegularSeason))
        {
            if (!g.Played) { left = true; continue; }
            if (log.TryGetValue(g.Home, out var h)) h.Add(g);
            if (log.TryGetValue(g.Away, out var a)) a.Add(g);
        }
        // A club that came up: in the top league now and not in last season's records (the career's own 32-club seasons only:
        // the real seasons before it had 30, and Seattle and Las Vegas weren't promoted).
        var before = top ? s.League.History.FirstOrDefault(h => h.Season == s.League.Season - 1 && h.Records.Count == table.Count)?.Records.Select(r => r.teamId).ToHashSet() : null;

        bool split = table.Count > 0 && table.All(r => r.Group.Contains(" · ")), grouped = !split && table.Any(r => r.Group.Length > 0);
        bool cup = profile?.Kind == CompetitionKind.Continental;
        string[] views = split ? new[] { ByDivision, ByConference, ByLeague } : grouped && !cup ? new[] { ByDivision, ByLeague } : grouped ? new[] { ByGroup } : new[] { ByLeague };
        string view = views.Contains(View) ? View : views[0];
        Views = views.Select(v => new ViewTab(v, v == view, new RelayCommand(() => ShowView(v)))).ToList();
        HasViews = views.Length > 1;

        // Places inside the division (or group, or the whole table) are the book's own order.
        var places = table.GroupBy(r => r.Group).SelectMany(g => g.Select((r, i) => (r, place: i + 1, started: g.Any(x => x.G > 0)))).ToList();
        static string ConfOf(BookTableRow r) => r.Group.Split(" · ")[0];
        var myRow = places.FirstOrDefault(x => x.r.Team == me);
        var confs = split ? table.Select(ConfOf).Distinct().ToList() : new List<string>();
        if (split && (_conf == null || !confs.Contains(_conf))) _conf = myRow.r != null ? ConfOf(myRow.r) : confs[0];
        HasConferences = split && view != ByLeague;
        Conferences = HasConferences ? confs.Select(c => new DrawnPill(c, c == _conf, new RelayCommand(() => { _conf = c; Refresh(); }))).ToList() : Array.Empty<DrawnPill>();

        EndZone ZoneOf((BookTableRow r, int place, bool started) x) => !x.started || x.r.G == 0 ? NotYet : Settled(s, x.r) ?? zones.GetValueOrDefault(x.r.Zone) ?? zones.GetValueOrDefault("") ?? NotYet;
        ProRow Row((BookTableRow r, int place, bool started) x, int pos, BookTableRow lead, bool overall)
        {
            var r = x.r; var games = log[r.Team]; var zone = ZoneOf(x);
            bool Won(BookGame g) => g.Home == r.Team == (g.HomePts > g.AwayPts);
            string Rec(IEnumerable<BookGame> list) { var l = list.ToList(); return $"{l.Count(Won)}-{l.Count(g => !Won(g))}"; }
            int run = 0;
            for (int i = games.Count - 1; i >= 0 && Won(games[i]) == Won(games[^1]); i--) run++;
            var last5 = games.TakeLast(5).Select(g =>
            {
                bool w = Won(g), h = g.Home == r.Team;
                return new FormBlock(w ? "W" : "L", w ? GreenEdge : RedEdge, w ? WinInk : Brushes.White,
                    $"{g.Date:MMM d}: {(w ? "beat" : "lost")} {(w ? "" : h ? "to " : "at ")}{(h ? g.Away : g.Home).FullName} {Math.Max(g.HomePts!.Value, g.AwayPts!.Value)}-{Math.Min(g.HomePts.Value, g.AwayPts.Value)}");
            }).ToList();
            double gb = ((lead.W - r.W) + (r.L - lead.L)) / 2.0, d = r.Diff;
            string place = overall && split && x.started ? $"{Drawn.Ord(x.place)} in div · " : "";
            return new ProRow(pos, x.place, r.Team, before != null && !before.Contains(r.Team.Id) ? "promoted" : "", r.W, r.L, r.G == 0 ? ".000" : Drawn.Pct(r.W, r.L), gb <= 0 ? "—" : gb.ToString("0.#"),
                Rec(games.Where(g => g.Home == r.Team)), Rec(games.Where(g => g.Away == r.Team)), last5,
                games.Count == 0 ? "–" : (Won(games[^1]) ? "W" : "L") + run, games.Count == 0 ? Drawn.Muted : Won(games[^1]) ? Drawn.Green : Drawn.Red,
                r.G == 0 ? "–" : ((double)r.PointsFor / r.G).ToString("0.0"), r.G == 0 ? "–" : ((double)r.PointsAgainst / r.G).ToString("0.0"),
                r.G == 0 ? "–" : d.ToString("+0.0;-0.0;0.0"), d >= 3 ? Drawn.Green : d <= -3 ? Drawn.Red : Drawn.Grey, zone, place + zone.Text, r.Team == me);
        }
        ProGroup Ranked(string head, IEnumerable<(BookTableRow r, int place, bool started)> rows, bool overall)
        {
            var list = rows.ToList();
            return new ProGroup(head, list.Select((x, i) => Row(x, i + 1, list[0].r, overall)).ToList());
        }
        if (view is ByDivision or ByGroup)
            Groups = places.Where(x => !split || ConfOf(x.r) == _conf).GroupBy(x => x.r.Group)
                .OrderByDescending(g => g.Any(x => x.r.Team == me)).ThenBy(g => split ? DivOrder(g.First().r.Team) : 0)
                .Select(g => Ranked(g.Key.ToUpperInvariant() + (g.Any(x => x.r.Team == me) ? cup ? " · YOUR GROUP" : " · YOUR DIVISION" : ""), g, false)).ToList();
        else
        {
            var ordered = places.Where(x => view != ByConference || ConfOf(x.r) == _conf);
            if (split || grouped) ordered = ordered.OrderByDescending(x => x.r.Pct).ThenByDescending(x => x.r.Diff);   // one table's order is the book's
            Groups = new[] { Ranked(view == ByConference ? ConfName(_conf!).ToUpperInvariant() : "", ordered, true) };
        }
        ConfLogo = top && split && _conf != null && view is ByDivision or ByConference ? ConfName(_conf) : "";
        Say(me, myRow, places, split, grouped, cup, left, myRow.r == null ? NotYet : ZoneOf(myRow));
        if (top && me != null && s.League.Teams.Contains(me)) BuildRace();
    }

    /// <summary>The line beside the title: your place, how far back, and where that leads.</summary>
    private void Say(Team? me, (BookTableRow r, int place, bool started) my, List<(BookTableRow r, int place, bool started)> places, bool split, bool grouped, bool cup, bool left, EndZone zone)
    {
        HeadlineFg = Drawn.Muted;
        if (places.All(x => x.r.G == 0)) { Headline = "No games yet: the table starts with the first night."; return; }
        if (my.r == null || !my.started)
        {
            var best = places.OrderByDescending(x => x.r.Pct).ThenByDescending(x => x.r.Diff).First().r;
            Headline = $"{best.Team.FullName} {(left ? "have the best record" : "finished with the best record")}, {best.W}-{best.L}.";
            return;
        }
        var lead = places.First(x => x.r.Group == my.r.Group).r;
        double gb = ((lead.W - my.r.W) + (my.r.L - lead.L)) / 2.0;
        string where = split ? $" in the {my.r.Group.Split(" · ", 2)[1]}" : grouped ? cup ? $" in {my.r.Group}" : " in your division" : "";
        string back = my.place == 1 ? "" : gb <= 0 ? ", level with the leaders" : $", {gb:0.#} {(gb == 1 ? "game" : "games")} back";
        Headline = $"{(left ? "" : "Finished ")}{Drawn.Ord(my.place)}{where}{back}: {Means(zone)}.";
        HeadlineFg = zone.Fg;
        string Means(EndZone z) => z.Text switch
        {
            "Playoffs" => left ? "inside the playoff places" : "into the playoffs",
            "Play-in" => left ? "inside the play-in places" : "into the play-in",
            "Third-place tournament" => left ? "on course for the third-place tournament" : "into the third-place tournament",
            "Promotion playoff" => my.place == 1 ? "a promotion playoff to go up" : "a promotion playoff to stay up",
            "Promoted" => left ? "in the promotion place" : "promoted",
            "Relegated" => left ? "in the relegation place" : "relegated",
            "Stays" => left ? "neither up nor down" : "staying in this league",
            "No playoffs" or "No postseason" => left ? "outside the playoff places" : "no playoffs",
            "Table decides" => my.place == 1 ? left ? "top of the table" : "champions" : "the table decides the title",
            _ => char.ToLowerInvariant(z.Text[0]) + z.Text[1..],
        };
    }

    /// <summary>H463: once a promotion playoff is over, the chip says how it ended, not that it's to come.</summary>
    private static EndZone? Settled(GameSession s, BookTableRow row)
    {
        var t = row.Team;
        // A summer held by your nation's tournament: the series are gone with tier 2's old season, but the league has its new clubs.
        if (s.ShowsLastSeason && row.Zone == "Relegation" && s.Standings.Has(t))
            return s.League.Teams.Contains(t) ? Green("Stayed up", "", "", "In this league again next season") : Red("Relegated", "", "", "In the league below next season");
        if (UsaPyramid.PromotionSeriesOf(s.World, t.Id) is not { Complete: true } x) return null;
        bool topClub = s.Standings.Has(t), won = x.WinnerId == t.Id;
        string rule = $"The promotion playoff is over: {Math.Max(x.HighWins, x.LowWins)}-{Math.Min(x.HighWins, x.LowWins)}";
        return won ? Green(topClub ? "Stayed up" : "Promoted", "", "", rule) : topClub ? Red("Relegated", "", "", rule) : Grey("Lost the playoff", "", "", rule);
    }

    /// <summary>What each of the book's zones means in this league, from its real rules, best first.</summary>
    private static Dictionary<string, EndZone> Zones(GameSession s, LeagueBook book, CompetitionProfile? p, List<BookTableRow> table)
    {
        var z = new Dictionary<string, EndZone>();
        string topName = Hardwood.Core.Names.Brand.TopShort, level = " Level records: point difference decides.";
        string Name(string key) => Competitions.Get(key).Name is var n && n.StartsWith("The ") ? n : "the " + Competitions.Get(key).Name;
        bool playoff = UsaPyramid.PlaysPromotion(s.World, s.League) || s.World.Competitions.Any(c => c.Key == UsaPyramid.Tier2 && c.Season.Series.Any(x => UsaPyramid.IsPromotion(x.Round)));
        bool pyramid = s.World.Competitions.Any(c => c.Key == UsaPyramid.Tier2);
        string third = $"The eight third-placed teams, best of three, for a trophy and {(p == null ? Franchise.Money(Postseason.ThirdPlacePrizeFor(true)) + " in " : "")}prize money.";
        if (p == null)
        {
            if (Postseason.UsesDivisions(s.League))
            {
                z["Playoffs"] = Green("Playoffs", "1st-2nd", "1st and 2nd: the playoffs", "Two from each division, seeded by record in each conference. Best of seven, for the title.");
                z["Third place"] = Blue("Third-place tournament", "3rd", "3rd: the third-place tournament", third);
                if (pyramid) z["Relegation"] = playoff
                    ? Red("Promotion playoff", "4th", "4th: the promotion playoff", $"Best of three against the same division's winner from {Name(UsaPyramid.Tier2)}, their floor in Games 1 and 3. Lose and you go down.{level}")
                    : Red("Relegated", "4th", "4th goes down", $"To the same division of {Name(UsaPyramid.Tier2)}.{level}");
            }
            else
            {
                z["Playoffs"] = Green("Playoffs", "Top 6", "Top six: the playoffs", "The first six in each conference. Best of seven, for the title.");
                z["Play-in"] = Amber("Play-in", "7th-10th", "7th to 10th: the play-in", "Four teams in each conference for its last two playoff places.");
                if (pyramid) z["Relegation"] = Red("Relegated", "Last in division", "Last in the division goes down", $"To {Name(UsaPyramid.Tier2)}.{level}");
            }
            z[""] = Grey("No postseason", "", "", "Outside the postseason places");
            return z;
        }
        if (UsaPyramid.IsPyramid(p.Key))
        {
            bool full = p.DivisionPlayoffs && table.Count == UsaPyramid.ProSize, tier2 = p.Key == UsaPyramid.Tier2;
            int tier = UsaPyramid.Level(p.Key);
            string up = tier switch { 2 => $"the {topName}", 3 => Name(UsaPyramid.Tier2), 4 => Name(UsaPyramid.Tier3), _ => Name(UsaPyramid.Tier4) }, down = tier switch { 2 => Name(UsaPyramid.Tier3), 3 => Name(UsaPyramid.Tier4), _ => Name(UsaPyramid.Tier5) };
            if (!UsaPyramid.IsNational(p.Key)) z["Promotion"] = Green("Promoted", "Best record", "The best record goes up", $"Across the whole league, not each division.{level}");
            else if (tier2 && playoff) z["Promotion"] = Green("Promotion playoff", "1st", "1st: the promotion playoff", $"Best of three against the {topName}'s last in the same division, the division winner's floor in Games 1 and 3. Win and you're in the {topName}.{level}");
            else z["Promotion"] = Green("Promoted", "1st", "Division winners go up", $"To the same division of {up}{(full ? ", after this league's playoffs" : "")}.{level}");
            if (full)
            {
                z["Playoffs"] = Teal("Playoffs", "2nd", "2nd: the playoffs", tier2 && playoff ? "The runners-up play for this league's title." : "With the division winners, for this league's title.");
                z["Third place"] = Blue("Third-place tournament", "3rd", "3rd: the third-place tournament", third);
            }
            if (table.Any(r => r.Zone == "Relegation")) z["Relegation"] = Red("Relegated", "Last", "Last place goes down", $"To {(full ? "the same division of " : "")}{down}.");
            z[""] = Grey("Stays", "", "", p.Key == UsaPyramid.Tier5 ? "Nobody goes down from here" : "Neither up nor down");
            return z;
        }
        int n = p.Playoffs.Length > 0 ? p.Playoffs[0].Teams : 0;
        string rounds = string.Join(", ", p.Playoffs.Select(r => r.BestOf == 1 ? $"{r.Name.ToLowerInvariant()} (one game)" : $"{r.Name.ToLowerInvariant()} (best of {r.BestOf})"));
        if (rounds.Length > 0) rounds = char.ToUpperInvariant(rounds[0]) + rounds[1..] + (p.FinalFour ? ", at a Final Four in late May." : ".");
        var used = table.Select(r => r.Zone).ToHashSet();
        if (used.Contains(LeagueBook.QuarterZone))
        {
            z[LeagueBook.QuarterZone] = Green("Quarter-finals", "1st-2nd", "1st and 2nd: the quarter-finals", "The top two in each group go straight there. " + rounds);
            z[LeagueBook.EighthZone] = Amber("Eighth-finals", "3rd-6th", "3rd to 6th: the eighth-finals", "One game across the groups, at the better-placed club.");
        }
        else if (used.Contains("Playoffs"))
        {
            int direct = table.GroupBy(r => r.Group).Max(g => g.Count(r => r.Zone == "Playoffs"));
            z["Playoffs"] = Green("Playoffs", $"Top {direct}", $"Top {direct}: the playoffs", rounds);
            if (used.Contains("Play-in")) z["Play-in"] = Amber("Play-in", $"{Drawn.Ord(n - 1)}-{Drawn.Ord(n + 2)}", $"{Drawn.Ord(n - 1)} to {Drawn.Ord(n + 2)}: the play-in",
                $"{n - 1} v {n} for {Drawn.Ord(n - 1)}; the loser hosts the {n + 1} v {n + 2} winner for {Drawn.Ord(n)}.");
        }
        else z[""] = Grey("Table decides", "", "No playoffs", "The table decides the title.");
        if (!z.ContainsKey("")) z[""] = Grey("No playoffs", "", "", "Outside the playoff places");
        return z;
    }
}
