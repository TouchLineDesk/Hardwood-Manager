using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 361: a season on the champions list. <paramref name="Third"/> is the other Final Four teams, or the Finals MVP.</summary>
public sealed record ChampionLine(string Year, Team? Team, string Champion, Team? RunnerTeam, string RunnerUp, string Third, Player? ThirdPlayer, string You, bool Career, bool Mine)
{
    public bool HasLink => ThirdPlayer != null;
    public IBrush Bg => Mine ? Drawn.GoldBg : Brushes.Transparent;
    public IBrush Edge => Mine ? Drawn.Gold : Career ? Drawn.B("#3A4250") : Brushes.Transparent;
    public IBrush YearFg => Career ? Drawn.Ink : Drawn.Muted;
    public IBrush YouFg => Mine ? Drawn.Gold : Drawn.Grey;
}

/// <summary>Run 361: a club's titles: before the career (grey) and in it (gold).</summary>
public sealed record TitleBar(Team? Team, string Name, int Before, int Career, int Most, bool Ours)
{
    public int Total => Before + Career;
    public IReadOnlyList<Controls.BarPart> Parts => new[] { new Controls.BarPart(Before, Color.Parse("#6B7383")), new Controls.BarPart(Career, Color.Parse("#C9A24A")) };
    public IBrush Fg => Ours ? Drawn.SoftGold : Drawn.Ink;
    public string Tip => $"{Name}: {Total} ({Before} before your career, {Career} in it)";
}

/// <summary>Run 361: a record as drawn: the mark, its holder, when, and your club's best beside it.</summary>
public sealed record RecordTile(string Title, string Value, string Who, Player? Player, string Context, bool Ours, string Best, string Tip)
{
    public string Cat => Title.ToUpperInvariant();
    public bool HasLink => Player != null;
    public IBrush Fg => Ours ? Drawn.Gold : Drawn.Ink;
    public IBrush Edge => Ours ? Drawn.GoldLine : Drawn.Line;
    public IBrush BestFg => Ours ? Drawn.Gold : Drawn.Grey;
}

/// <summary>Run 361: a line of "your path to an era": its count and its pips.</summary>
public sealed record PathLine(string Label, int Have, int Need)
{
    public string Value => $"{Math.Min(Have, Need)} of {Need}";
    public IBrush Fg => Have >= Need ? Drawn.Green : Have > 0 ? Drawn.Amber : Drawn.Muted;
    public IReadOnlyList<IBrush> Pips => Enumerable.Range(0, Need).Select(i => i < Have ? Drawn.Gold : Drawn.Track).ToList();
}

/// <summary>Run 361 (queue item 10, `danny-history-awards-mockup-dec5`): the History page as drawn: one design, filled from the
/// college game, the NBA, or (below it and abroad) your own league.</summary>
public sealed partial class HistoryViewModel
{
    [ObservableProperty] private CompetitionBrand? _brand;
    [ObservableProperty] private List<ViewTab> _tabs = new();
    public bool ShowChampions => Tab == 0;
    public bool ShowRecords => Tab == 1;
    public bool ShowRealRecords => Tab == 2;
    public bool ShowMilestones => Tab == 3;
    public bool ShowHonours => Tab == 4;
    public bool ShowAlmanac => Tab == 5;
    public bool ShowEras => Tab == 6;
    partial void OnTabChanged(int value)
    {
        foreach (var n in new[] { nameof(ShowChampions), nameof(ShowRecords), nameof(ShowRealRecords), nameof(ShowMilestones), nameof(ShowHonours), nameof(ShowAlmanac), nameof(ShowEras) }) OnPropertyChanged(n);
        BuildTabs();
    }
    private void BuildTabs()
    {
        var list = new List<(int Tab, string Label)> { (0, "Champions"), (1, "Records book"), (6, "Eras and dynasties"), (5, "Almanac") };
        if (IsCollege) list.Add((4, "Program honours"));
        else { if (IsReal) list.Add((2, "Real NBA records")); list.Add((3, "Milestones")); }
        Tabs = list.Select(t => new ViewTab(t.Label, Tab == t.Tab, new RelayCommand(() => Tab = t.Tab))).ToList();
    }

    // The latest champion's banner.
    [ObservableProperty] private bool _hasLatest;
    [ObservableProperty] private Team? _latestTeam;
    [ObservableProperty] private IBrush _latestBanner = Brushes.Transparent;
    [ObservableProperty] private string _latestKicker = "";
    [ObservableProperty] private string _latestLine = "";
    [ObservableProperty] private string _latestStarLabel = "";
    [ObservableProperty] private Player? _latestStar;
    [ObservableProperty] private string _latestStarName = "";
    [ObservableProperty] private bool _hasLatestStar;
    [ObservableProperty] private string _latestExtra = "";
    [ObservableProperty] private List<DrawnFact> _latestFacts = new();

    [ObservableProperty] private string _championsTitle = "";
    [ObservableProperty] private string _thirdHeader = "";
    [ObservableProperty] private string _championsNote = "";
    [ObservableProperty] private string _titlesTitle = "";
    [ObservableProperty] private string _beforeLabel = "";
    [ObservableProperty] private List<ChampionLine> _championLines = new();
    [ObservableProperty] private List<DrawnPill> _championFilters = new();
    [ObservableProperty] private List<DrawnPill> _leaguePills = new();
    [ObservableProperty] private List<TitleBar> _titleBars = new();
    [ObservableProperty] private List<RecordTile> _recordTiles = new();
    [ObservableProperty] private List<DrawnPill> _recordScopes = new();
    [ObservableProperty] private string _recordsNote = "";
    [ObservableProperty] private string _recordsToSet = "";
    [ObservableProperty] private List<PathLine> _eraPath = new();
    [ObservableProperty] private bool _hasPath;
    [ObservableProperty] private string _pathTitle = "";
    [ObservableProperty] private string _pathNote = "";
    private List<(ChampionLine Line, bool Near)> _allChampions = new();
    private int _filter, _scope;
    private bool _ownLeague = true;
    private string _nearLabel = "";
    private Dictionary<int, Player> _players = new();

    private void BuildDrawn(Dictionary<int, Player> players)
    {
        _players = players;
        if (!IsCollege && (Tab == 4 || Tab == 2 && !IsReal)) Tab = 0; // review: a college tab doesn't follow you to the pros
        BuildTabs();
        if (IsCollege) CollegeChampionsDrawn(); else ProChampionsDrawn();
        ShowFiltered();
        BuildRecordTiles();
        BuildPath();
    }

    private void ShowFiltered()
    {
        if (_filter == 2 && _nearLabel.Length == 0) _filter = 0;
        var names = new List<string> { "All", "Your career" };
        if (_nearLabel.Length > 0) names.Add(_nearLabel);
        ChampionFilters = names.Select((n, i) => new DrawnPill(n, _filter == i, new RelayCommand(() => { _filter = i; ShowFiltered(); }))).ToList();
        ChampionLines = _allChampions.Where(x => _filter switch { 1 => x.Line.Career, 2 => x.Near, _ => true }).Select(x => x.Line).ToList();
    }

    private void Latest(Team? team, string kicker, string line, string starLabel, Player? star, string starName, string extra, List<DrawnFact> facts)
    {
        HasLatest = true; LatestTeam = team; LatestBanner = Drawn.Banner(team); LatestKicker = kicker; LatestLine = line;
        LatestStarLabel = starLabel; LatestStar = star; LatestStarName = starName; HasLatestStar = starName.Length > 0; LatestExtra = extra; LatestFacts = facts;
    }

    private void CollegeChampionsDrawn()
    {
        var s = Session; var cw = s.World.College!; Brand = CompetitionBrand.Ncaa();
        LeaguePills = new();
        var coached = s.CoachedSeasons(toTheEnd: true);
        string? conf = s.MyConference?.Key;
        _nearLabel = s.MyConference is { } mc ? $"{mc.Short} in the final" : "";
        bool Near(Team? a, Team? b) => conf != null && new[] { a, b }.Any(t => t != null && cw.ConferenceOf.GetValueOrDefault(t.Id) == conf);
        var bySchool = cw.Programs.GroupBy(t => t.City).ToDictionary(g => g.Key, g => g.First());
        _allChampions = new();
        HasLatest = false;
        foreach (var h in cw.History.OrderByDescending(h => h.Year))
        {
            var a = cw.Awards.FirstOrDefault(x => x.Year == h.Year);
            Team? champ = cw.Program(h.ChampionId), runner = cw.Program(h.RunnerUpId);
            var fours = a?.Records.Where(kv => kv.Value.Length >= 3 && kv.Value[2] == 5).Select(kv => cw.Program(kv.Key)?.City ?? "-").OrderBy(x => x).ToList() ?? new();
            int? mineId = coached.Where(x => x.Season == h.Year && cw.Program(x.TeamId) != null).Select(x => (int?)x.TeamId).FirstOrDefault();
            int reach = mineId is { } m && a?.Records.GetValueOrDefault(m) is { Length: >= 3 } r ? r[2] : -2; // -2: that season kept no record
            bool mine = mineId != null && (mineId == h.ChampionId || mineId == h.RunnerUpId);
            string you = mineId == null ? "" : mineId == h.ChampionId ? "CHAMPIONS" : mineId == h.RunnerUpId ? "RUNNER-UP" : reach == -2 ? "" : ProfileViewModel.Reach(reach);
            _allChampions.Add((new ChampionLine((h.Year + 1).ToString(), champ, champ?.City ?? h.Champion, runner, runner?.City ?? h.RunnerUp, fours.Count > 0 ? string.Join(", ", fours) : "–", null, you, true, mine), Near(champ, runner)));
            if (HasLatest) continue;
            var final = cw.Season.Year == h.Year ? cw.Season.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played).OrderByDescending(g => g.Round).FirstOrDefault(g => g.WinnerId == h.ChampionId && g.Round >= 6) : null;
            string score = final != null ? $" {Math.Max(final.HomePts!.Value, final.AwayPts!.Value)}-{Math.Min(final.HomePts.Value, final.AwayPts.Value)}" : "";
            var facts = new List<DrawnFact> { new("CHAMPION", champ?.City ?? h.Champion, Drawn.Ink), new("RUNNER-UP", runner?.City ?? h.RunnerUp, Drawn.Grey) };
            facts.AddRange(fours.Select(f => new DrawnFact("FINAL FOUR", f, Drawn.Grey)));
            if (you.Length > 0 && !mine) facts.Add(new((cw.Program(mineId!.Value)?.City ?? "YOU").ToUpperInvariant(), you, Drawn.Gold));
            int titles = champ != null ? cw.PastOf(champ).Titles : 0;
            Latest(champ, $"{h.Year + 1} NATIONAL CHAMPIONS" + (final != null && final.Date.AddDays(1) == s.Today ? " · LAST NIGHT" : ""), $"{champ?.City ?? h.Champion} beat {runner?.City ?? h.RunnerUp}{score}", "Most Outstanding Player:",
                a?.OutstandingId is { } id && _players.TryGetValue(id, out var p) ? p : null, a?.OutstandingId is { } id2 ? a.NameOf(id2) : "", titles > 0 ? $"{champ!.City}'s {Drawn.Ord(titles)} national title" : "", facts);
        }
        // The real tournaments before the career (never one the career played itself).
        int first = cw.History.Count > 0 ? cw.History.Min(h => h.Year) + 1 : int.MaxValue;
        var real = cw.IsReal ? RealCollegeHistory.Tournaments.Where(t => t.Year < first).OrderByDescending(t => t.Year).ToList() : new();
        foreach (var t in real)
        {
            Team? champ = bySchool.GetValueOrDefault(t.Champion), runner = bySchool.GetValueOrDefault(t.RunnerUp);
            _allChampions.Add((new ChampionLine(t.Year.ToString(), champ, t.Champion, runner, t.RunnerUp, string.Join(", ", t.Semifinalists) + (t.Vacated.Count > 0 ? $" (vacated: {string.Join(", ", t.Vacated)})" : ""), null, "", false, false), Near(champ, runner)));
        }
        if (!HasLatest && real.Count > 0)
        {
            var t = real[0]; var champ = bySchool.GetValueOrDefault(t.Champion);
            Latest(champ, $"{t.Year} NATIONAL CHAMPIONS · BEFORE YOUR CAREER", $"{t.Champion} beat {t.RunnerUp} {t.Score}", "", null, "", champ != null ? $"{t.Champion}'s {Drawn.Ord(cw.PastOf(champ).Titles)} national title" : "",
                new[] { new DrawnFact("CHAMPION", t.Champion, Drawn.Ink), new DrawnFact("RUNNER-UP", t.RunnerUp, Drawn.Grey) }.Concat(t.Semifinalists.Select(x => new DrawnFact("FINAL FOUR", x, Drawn.Grey))).ToList());
        }
        ChampionsTitle = "EVERY NATIONAL CHAMPION"; ThirdHeader = "FINAL FOUR"; TitlesTitle = "CHAMPIONSHIPS BY PROGRAM";
        ChampionsNote = cw.IsReal ? $"Champions before your career are the real ones since {RealCollegeHistory.FirstYear}; 2020 had no tournament." : "";
        var pasts = cw.Pasts().Where(p => p.Titles > 0).OrderByDescending(p => p.Titles).ThenByDescending(p => p.SaveTitles).ThenBy(p => p.Program.City, StringComparer.Ordinal).ToList();
        Bars(pasts.Select(p => (p.Program, p.Program.City, p.Titles - p.SaveTitles, p.SaveTitles)).ToList()!);
    }

    /// <summary>The top twelve, and every club with a title in this career, and yours.</summary>
    private void Bars(List<(Team? Team, string Name, int Before, int Career)> all)
    {
        int most = all.Select(x => x.Before + x.Career).DefaultIfEmpty(1).Max();
        TitleBars = all.Where((x, i) => i < 12 || x.Career > 0 || x.Team == Session.HumanTeam && Session.Employed).Select(x => new TitleBar(x.Team, x.Name, x.Before, x.Career, most, x.Team == Session.HumanTeam && Session.Employed)).ToList();
        int start = Session.Coach.History.Select(h => h.FromSeason).Append(Session.League.Season).Min();
        int firstSeason = IsCollege ? Session.World.College!.History.Select(h => h.Year).DefaultIfEmpty(start).Min() : Session.League.History.Select(h => h.Season).DefaultIfEmpty(start).Min();
        BeforeLabel = $"before {firstSeason}-{(firstSeason + 1) % 100:00}";
    }

    private void ProChampionsDrawn()
    {
        var s = Session; var own = s.Employed && !s.InNabl ? s.HumanLeague : null;
        LeaguePills = own == null ? new() : new[] { (own.Profile.Name, true), (s.League.Name, false) }.Select(x => new DrawnPill(x.Item1, _ownLeague == x.Item2, new RelayCommand(() => { _ownLeague = x.Item2; ProChampionsDrawn(); ShowFiltered(); }), true)).ToList();
        _allChampions = new(); HasLatest = false; _nearLabel = "";
        var coached = s.CoachedSeasons(toTheEnd: true);
        TitlesTitle = "CHAMPIONSHIPS BY CLUB"; ChampionsNote = "";
        if (own != null && _ownLeague)
        {
            Brand = CompetitionBrand.League(own.Profile.Name, "");
            // H534 (run 390): a league with no third-place game (the Liga ACB) kept a column of dashes: leave it blank.
            bool thirds = own.History.Any(h => h.ThirdPlaceName != null);
            ThirdHeader = thirds ? "THIRD PLACE" : "";
            foreach (var h in own.History.OrderByDescending(h => h.Season))
            {
                Team? champ = s.FindTeam(h.ChampionId), runner = s.FindTeam(h.RunnerUpId);
                string you = You(h.Season, h.ChampionId, h.RunnerUpId, out bool mine);
                _allChampions.Add((new ChampionLine(SeasonText(h.Season), champ, h.ChampionName, runner, h.RunnerUpName, h.ThirdPlaceName ?? (thirds ? "–" : ""), null, you, true, mine), false));
                if (!HasLatest) Latest(champ, $"{SeasonText(h.Season)} CHAMPIONS", $"{h.ChampionName} beat {h.RunnerUpName}", "", null, "", "", Facts(h.ChampionName, h.RunnerUpName, you, mine));
            }
            // H514 (run 388): the game keeps a league abroad's or a lower tier's champions only from the world's first season,
            // so the list doesn't say "every" champion and says where it starts.
            ChampionsTitle = $"{own.Profile.Name.ToUpperInvariant()} CHAMPIONS";
            ChampionsNote = own.History.Count == 0 ? "No season finished yet: the first champions join the list when the final is played."
                : $"Champions since {SeasonText(own.History.Min(h => h.Season))}, the first season of this world: earlier titles aren't kept.";
            Bars(own.History.GroupBy(h => h.ChampionId).Select(g => (s.FindTeam(g.Key), g.Last().ChampionName, 0, g.Count())).OrderByDescending(x => x.Item4).ToList());
            return;
        }
        Brand = CompetitionBrand.League(s.League.Name, Hardwood.Core.Names.Brand.TopShort, true);
        ChampionsTitle = $"EVERY {Hardwood.Core.Names.Brand.TopShort.ToUpperInvariant()} CHAMPION"; ThirdHeader = "FINALS MVP";
        string div = s.Employed && s.InNabl ? s.HumanTeam.Division : "";
        _nearLabel = div.Length > 0 ? $"{div} in the final" : "";
        bool Near(Team? a, Team? b) => div.Length > 0 && (a?.Division == div || b?.Division == div);
        foreach (var h in s.League.History.OrderByDescending(h => h.Season))
        {
            Team? champ = s.FindTeam(h.ChampionTeamId), runner = s.FindTeam(h.RunnerUpTeamId);
            var mvp = h.FinalsMvpPlayerId is { } f ? _players.GetValueOrDefault(f) : null;
            string you = You(h.Season, h.ChampionTeamId, h.RunnerUpTeamId, out bool mine, h.Records);
            _allChampions.Add((new ChampionLine(SeasonText(h.Season), champ, champ?.FullName ?? "-", runner, runner?.FullName ?? "-", mvp?.Name ?? "–", mvp, you, true, mine), Near(champ, runner)));
            if (!HasLatest)
            {
                int n = (IsReal && champ != null && Abbr(champ) is { } ab ? RealWorldData.Titles(ab) : 0) + s.League.History.Count(x => x.ChampionTeamId == h.ChampionTeamId);
                Latest(champ, $"{SeasonText(h.Season)} CHAMPIONS", $"{champ?.FullName ?? "-"} beat {runner?.TheFullName ?? "-"}", "Finals MVP:", mvp, mvp?.Name ?? "", $"their {Drawn.Ord(n)} title", Facts(champ?.Name ?? "-", runner?.Name ?? "-", you, mine));
            }
        }
        int first = s.League.History.Count > 0 ? s.League.History.Min(h => h.Season) : s.League.Season;
        if (IsReal)
        {
            foreach (var x in RealWorldData.Seasons.Where(x => x.Season < first).OrderByDescending(x => x.Season))
            {
                Team? champ = Franchise(x.ChampionFranchise), runner = Franchise(x.RunnerUpFranchise);
                _allChampions.Add((new ChampionLine(x.Label, champ, x.Champion, runner, x.RunnerUp, x.FinalsMvp ?? "–", null, "", false, false), Near(champ, runner)));
                if (!HasLatest) Latest(champ, $"{x.Label} CHAMPIONS · BEFORE YOUR CAREER", $"{x.Champion} beat the {x.RunnerUp}", "Finals MVP:", x.FinalsMvp != null ? _players.Values.FirstOrDefault(p => p.Name == x.FinalsMvp) : null, x.FinalsMvp ?? "",
                    x.ChampionFranchise is { } cf ? $"their {Drawn.Ord(RealWorldData.Titles(cf))} title" : "", Facts(champ?.Name ?? x.Champion, runner?.Name ?? x.RunnerUp, "", false));
            }
            ChampionsNote = "Champions before your career are the real ones since 1946-47.";
        }
        string? Abbr(Team t) => t.Id >= 1 && t.Id <= RealWorldData.Teams.Count() ? RealWorldData.Teams.ElementAt(t.Id - 1).Abbr : null;
        var titles = new Dictionary<int, (Team? T, string N, int B, int C)>();
        if (IsReal) foreach (var x in RealWorldData.TitleTable()) if (Franchise(x.Team.Abbr) is { } t) titles[t.Id] = (t, t.FullName, x.Titles, 0);
        foreach (var h in s.League.History)
        {
            var (t, n, b, c) = titles.GetValueOrDefault(h.ChampionTeamId, (s.FindTeam(h.ChampionTeamId), s.FindTeam(h.ChampionTeamId)?.FullName ?? "-", 0, 0));
            titles[h.ChampionTeamId] = (t, n, b, c + 1);
        }
        Bars(titles.Values.OrderByDescending(x => x.B + x.C).ThenByDescending(x => x.C).ThenBy(x => x.N, StringComparer.Ordinal).ToList());

        string You(int season, int champId, int runnerId, out bool mine, List<(int teamId, int wins, int losses)>? records = null)
        {
            mine = coached.Contains((champId, season)) || coached.Contains((runnerId, season));
            if (mine) return coached.Contains((champId, season)) ? "CHAMPIONS" : "RUNNER-UP";
            if (records != null) foreach (var r in records) if (coached.Contains((r.teamId, season))) return $"{r.wins}-{r.losses} {s.FindTeam(r.teamId)?.Abbreviation}";
            var log = s.Coach.SeasonLog.FirstOrDefault(x => x.Season == season && records == null && x.League == own?.Profile.Name);
            return log != null ? $"{log.Wins}-{log.Losses}" : "";
        }
        static List<DrawnFact> Facts(string champ, string runner, string you, bool mine)
        {
            var f = new List<DrawnFact> { new("CHAMPION", champ, Drawn.Ink), new("RUNNER-UP", runner, Drawn.Grey) };
            if (you.Length > 0 && !mine) f.Add(new("YOU", you, Drawn.Gold));
            return f;
        }
    }

    private void BuildRecordTiles()
    {
        var s = Session; int us = s.HumanTeam.Id; string yours = s.Employed ? "" : "–";
        RecordScopes = new[] { "Single game", "Single season", "Career" }.Select((n, i) => new DrawnPill(n, _scope == i, new RelayCommand(() => { _scope = i; BuildRecordTiles(); }), true)).ToList();
        if (IsCollege) { CollegeTiles(); return; }
        var tables = _scope switch { 0 => GameRecords, 1 => SeasonRecords, _ => CareerRecords };
        string nba = Hardwood.Core.Names.Brand.TopShort;
        RecordsNote = _scope == 2 ? $"{nba} players' whole careers{(IsReal ? ", their real seasons included" : "")}. Gold: plays for you." : $"{nba} marks since your career began. Gold: held by your club.";
        RecordTiles = tables.Where(t => !t.Empty).Select(t =>
        {
            var top = t.Top!;
            return new RecordTile(t.Title, top.Value, top.Who, t.Leader, top.When, top.Ours && s.Employed, yours.Length > 0 || !s.InNabl || t.OurBest.Length == 0 ? "–" : t.OurBest,
                string.Join("\n", t.Rows.Select(r => $"{r.Rank}. {r.Value}  {r.Who} · {r.When}")));
        }).ToList();
        RecordsToSet = ToSet(tables);
    }

    /// <summary>The college records: every program's book (<see cref="ProgramLegacy"/>), so they start with the career.</summary>
    private void CollegeTiles()
    {
        var s = Session; var cw = s.World.College!; int us = s.Employed ? s.HumanTeam.Id : -1;
        var tiles = new List<RecordTile>(); var unset = new List<string>();
        Player? P(int id) => _players.GetValueOrDefault(id);
        string City(int id) => cw.Program(id)?.City ?? "another school";
        void Tile(string title, List<(int Team, double Value, string Show, int Player, string Who, string Context)> all)
        {
            var ranked = all.Where(x => x.Value > 0).OrderByDescending(x => x.Value).ToList();
            if (ranked.Count == 0) { unset.Add(title); return; }
            var top = ranked[0]; var best = ranked.FirstOrDefault(x => x.Team == us);
            tiles.Add(new RecordTile(title, top.Show, top.Who, P(top.Player), top.Context, top.Team == us, best.Show == null ? "–" : $"{best.Show} · {best.Who}", string.Join("\n", ranked.Take(5).Select((x, i) => $"{i + 1}. {x.Show}  {x.Who} · {x.Context}"))));
        }
        // This season's lines join the books' until the night the books count them (the national final).
        var live = cw.Season.Stats.Where(kv => kv.Value.G > 0 && cw.LegacyOfYear(kv.Value.TeamId) < cw.Season.Year).ToList();
        string Now = SeasonText(cw.Season.Year) + " so far";
        if (_scope == 0)
        {
            foreach (var (key, title) in new[] { ("pts", "Most points, tracked games"), ("reb", "Most rebounds, tracked games"), ("ast", "Most assists, tracked games"), ("blk", "Most blocks, tracked games") })
                Tile(title, cw.Legacy.Where(b => b.Highs.ContainsKey(key)).Select(b => { var h = b.Highs[key]; return (b.TeamId, (double)h.Value, h.Value.ToString(), h.PlayerId, h.Name, $"{City(b.TeamId)} vs {City(h.OpponentId)} · {h.Date:MMM yyyy}"); }).ToList());
            RecordsNote = "Tracked games: yours and the biggest, since your career began. Other games keep no box score, so these aren't national records. Gold: held by your program.";
        }
        else if (_scope == 1)
        {
            foreach (var (title, of, ofLive) in new (string, Func<LegacySeason, int>, Func<StatLine, int>)[] { ("Points in a season", x => x.Pts, x => x.Pts), ("Rebounds in a season", x => x.Reb, x => x.Reb), ("Assists in a season", x => x.Ast, x => x.Ast) })
                Tile(title, cw.Legacy.SelectMany(b => b.Seasons.Select(x => (b.TeamId, (double)of(x), of(x).ToString("N0"), x.PlayerId, x.Name, $"{City(b.TeamId)} · {SeasonText(x.Year)}")))
                    .Concat(live.Where(kv => P(kv.Key) != null).Select(kv => (kv.Value.TeamId, (double)ofLive(kv.Value), ofLive(kv.Value).ToString("N0"), kv.Key, P(kv.Key)!.Name, $"{City(kv.Value.TeamId)} · {Now}"))).ToList());
            Tile("Wins in a season", cw.Awards.SelectMany(a => a.Records.Where(kv => kv.Value.Length >= 3).Select(kv => (kv.Key, (double)kv.Value[0], kv.Value[0].ToString(), -1, City(kv.Key), $"{SeasonText(a.Year)} · {kv.Value[0]}-{kv.Value[1]}"))).ToList());
            RecordsNote = "Records start with your career. Gold: held by your program.";
        }
        else
        {
            var now = live.ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var (title, of, ofLive) in new (string, Func<LegacyCareer, int>, Func<StatLine, int>)[] { ("Career points", x => x.Pts, x => x.Pts), ("Career rebounds", x => x.Reb, x => x.Reb), ("Career assists", x => x.Ast, x => x.Ast) })
            {
                var rows = cw.Legacy.SelectMany(b => b.Careers.Select(x => { int v = of(x) + (!x.Done && now.TryGetValue(x.PlayerId, out var st) && st.TeamId == b.TeamId ? ofLive(st) : 0); return (b.TeamId, (double)v, v.ToString("N0"), x.PlayerId, x.Name, $"{City(b.TeamId)} · {x.Years}{(x.Done ? "" : " and counting")}"); })).ToList();
                var known = rows.Select(r => r.PlayerId).ToHashSet();
                rows.AddRange(live.Where(kv => !known.Contains(kv.Key) && P(kv.Key) != null).Select(kv => (kv.Value.TeamId, (double)ofLive(kv.Value), ofLive(kv.Value).ToString("N0"), kv.Key, P(kv.Key)!.Name, $"{City(kv.Value.TeamId)} · {Now}")));
                Tile(title, rows);
            }
            RecordsNote = "Records start with your career, so nobody's seasons before it count. Gold: held by your program.";
        }
        RecordTiles = tiles;
        RecordsToSet = unset.Count == 0 ? "" : (tiles.Count == 0 ? "No records yet. Each is set the first time it happens: " : "Still to be set: ") + string.Join(" · ", unset) + ".";
    }

    private void BuildPath()
    {
        var s = Session;
        HasPath = s.Employed && (IsCollege || s.InNabl);
        if (!HasPath) return;
        var run = Eras.PathOf(s, s.HumanTeam, IsCollege);
        int t = run.Titles.Count, f = run.Fours.Count;
        string who = IsCollege ? s.HumanTeam.City : s.HumanTeam.Name;
        bool era = IsCollege ? Eras.CollegeBar(f, t) : t >= 3;
        PathTitle = era ? $"{who.ToUpperInvariant()}: AN ERA UNDER WAY" : $"{who.ToUpperInvariant()}: THE PATH TO AN ERA";
        EraPath = IsCollege ? new() { new("Four Final Fours, with a title", f, 4), new("Titles", t, 1), new("Or three titles", t, 3) } : new() { new("Titles for an era", t, 3), new("Titles for a dynasty", t, 5) };
        string alive = run.KeepBy is { } by ? $" The run so far ({string.Join(", ", IsCollege ? run.Fours : run.Titles)}) stays alive with {(IsCollege ? "a Final Four" : "a title")} by {by}." : $" No run is going: the next {(IsCollege ? "Final Four" : "title")} starts one.";
        string closest;
        if (!IsCollege) closest = t >= 5 ? "A dynasty." : t >= 3 ? $"{Drawn.Plural(5 - t, "more title")} for a dynasty." : $"{Drawn.Plural(3 - t, "more title")} for an era.";
        else if (t >= 3) closest = "A dynasty.";
        else if (era) closest = $"{Drawn.Plural(3 - t, "more title")} for a dynasty.";
        else
        {
            // The fewest seasons that reach the bar (a title is won at a Final Four, so it counts as both).
            var (more, titles) = Enumerable.Range(1, 4).SelectMany(n => Enumerable.Range(0, n + 1).Select(k => (n, k))).First(x => Eras.CollegeBar(f + x.n, t + x.k));
            closest = $"Closest: {Drawn.Plural(more, "more Final Four")}" + (titles > 0 ? $", winning {(titles == more ? (more == 1 ? "it" : more == 2 ? "both" : "all of them") : titles == 1 ? "one" : titles.ToString())}." : ".");
        }
        PathNote = closest + alive;
    }

    public string EraRule => IsCollege ? $"A college era is four Final Fours and a title, three Final Fours and two titles, or three titles, none more than {Eras.CollegeGap} seasons apart. Three titles make it a dynasty."
        : $"An era is three titles by one franchise, none more than {Eras.ProGap} seasons apart. Five titles make it a dynasty.";
}
