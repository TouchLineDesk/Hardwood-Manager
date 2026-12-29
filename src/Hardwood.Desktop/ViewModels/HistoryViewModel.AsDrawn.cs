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
    /// <summary>The Milestones tab (run 529: the HSN milestone chase, over the list of marks passed).</summary>
    public const int MilestonesTab = 3;
    public bool ShowMilestones => Tab == MilestonesTab;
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
        if (IsCollege) { list.Add((4, "Program honours")); list.Add((MilestonesTab, "Milestones")); }
        else { if (IsReal) list.Add((2, "Real NBA records")); list.Add((MilestonesTab, "Milestones")); }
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
    /// <summary>Run 473: the league the Champions and Records tabs show: "" the NBA, else a world league's key (your league
    /// abroad, or any US tier). Null until the page first opens, then your own league outside the NBA.</summary>
    private string? _leagueKey;
    /// <summary>The league the default was picked for (review, run 473: a club that moves tier opens on its new league).</summary>
    private string? _defaultFor;
    [ObservableProperty] private string _movesTitle = "";
    [ObservableProperty] private List<string> _moveLines = new();
    [ObservableProperty] private bool _hasMoves;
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
        FillChase();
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

    /// <summary>Run 499 (L11 part 3): the National Cup's key among the league pills.</summary>
    private const string CupKey = "national-cup";
    /// <summary>The cup's pill shows in a world with the cup's shape (the US pyramid under the NBA).</summary>
    private bool CupShown => Session.World != null && Hardwood.Core.Season.NationalCup.Fits(Session.World);

    /// <summary>Run 499 (USA depth plan L11, part 3): the National Cup's card: every final (winner, runner-up, the score and the
    /// winner's tier), the latest on the banner, and this season's cup so far in the note.</summary>
    private void NationalCupDrawn(HashSet<(int TeamId, int Season)> coached)
    {
        var s = Session;
        string name = Hardwood.Core.Season.NationalCup.Name;
        Brand = CompetitionBrand.NationalCup();
        ChampionsTitle = $"{name.ToUpperInvariant()} WINNERS"; ThirdHeader = "FINAL"; TitlesTitle = "CUPS BY CLUB";
        var finals = s.League.NationalCup.Winners.Where(w => w.WinnerId > 0).OrderByDescending(w => w.Season).ToList();
        foreach (var w in finals)
        {
            Team? champ = s.FindTeam(w.WinnerId), runner = s.FindTeam(w.RunnerUpId);
            bool won = coached.Contains((w.WinnerId, w.Season)), lost = coached.Contains((w.RunnerUpId, w.Season));
            string you = won ? "WINNERS" : lost ? "RUNNER-UP" : "";
            string final = w.Score + (w.WinnerTier > 1 ? $" · {Hardwood.Core.Season.NationalCup.TierWord(w.WinnerTier)}" : "");
            _allChampions.Add((new ChampionLine(SeasonText(w.Season), champ, champ?.FullName ?? "-", runner, runner?.FullName ?? "-", final, null, you, true, won || lost), false));
            if (HasLatest) continue;
            int n = finals.Count(x => x.WinnerId == w.WinnerId);
            var facts = new List<DrawnFact> { new("WINNER", champ?.Name ?? "-", Drawn.Ink), new("RUNNER-UP", runner?.Name ?? "-", Drawn.Grey), new("FINAL", w.Score, Drawn.Grey) };
            if (w.WinnerTier > 1) facts.Add(new("FROM", Hardwood.Core.Season.NationalCup.TierWord(w.WinnerTier), Drawn.Green));
            if (you.Length > 0) facts.Add(new("YOU", you, Drawn.Gold));
            Latest(champ, $"{SeasonText(w.Season)} {name.ToUpperInvariant()} WINNERS", $"{champ?.FullName ?? "-"} beat {runner?.TheFullName ?? "-"} {w.Score} in the final",
                "", null, "", n > 1 ? $"their {Drawn.Ord(n)} {name}" : "", facts);
        }
        Bars(finals.GroupBy(w => w.WinnerId).Select(g => (s.FindTeam(g.Key), s.FindTeam(g.Key)?.FullName ?? "-", 0, g.Count()))
            .OrderByDescending(x => x.Item4).ThenBy(x => x.Item2, StringComparer.Ordinal).ToList());
        string kept = finals.Count == 0
            ? "No final played yet: the winners join this list after each season's final."
            : $"Every US club enters, from tier 5 up; the NBA's clubs join in the Round of 64. Finals since {SeasonText(finals.Min(w => w.Season))}.";
        ChampionsNote = string.Join(" ", new[] { kept, CupNow(s) }.Where(x => x.Length > 0));
    }

    /// <summary>Run 499: this season's cup in a sentence: the round reached, and where your club stands in it.</summary>
    private static string CupNow(GameSession s)
    {
        var cup = s.NationalCupNow;
        int season = s.League.Season;
        if (cup == null || cup.RoundsDrawn == 0)
            return s.Today < new DateOnly(season, 10, 20) || s.Today > Hardwood.Core.Season.NationalCup.LastStart(season)
                ? "" : $"This season's first round is drawn soon (it's played from {Hardwood.Core.Season.NationalCup.Nominal(season, 0):MMM d}).";
        if (cup.WinnerId is > 0) return "";
        if (cup.WinnerId == 0) return "This season's cup was called off.";   // review (run 499)
        string round = Hardwood.Core.Season.NationalCup.Word(cup.Newest);
        string state = cup.RoundDone ? $"This season: the {round} is played." : $"This season: the {round} is under way.";
        if (!s.Employed || s.InCollege) return state;
        var tie = s.MyNationalCupTie;
        if (tie == null)
        {
            int tier = s.UsTier(s.HumanTeam.Id);
            if (tier < 1) return state;
            int enter = Hardwood.Core.Season.NationalCup.EntryRound(tier);
            return enter > cup.Newest ? $"{state} Your club enters in the {Hardwood.Core.Season.NationalCup.Word(enter)}." : state;
        }
        string theirs = s.FindTeam(tie.Other(s.HumanTeam.Id))?.FullName ?? "?";
        string tr = Hardwood.Core.Season.NationalCup.Word(tie.Round);
        if (!tie.Played) return $"{state} You play {theirs} in the {tr} on {tie.Date:MMM d}.";
        return tie.WinnerId == s.HumanTeam.Id
            ? $"{state} You beat {theirs} in the {tr}{(tie.Round == Hardwood.Core.Season.NationalCup.Final ? " and won the cup" : " and are through")}."
            : $"{state} You went out to {theirs} in the {tr}.";
    }

    /// <summary>Run 473 (USA depth plan L1, part 2): the leagues History can show for a pro career: your league abroad, the
    /// NBA, and every US tier below it.</summary>
    private List<WorldCompetition> HistoryLeagues()
    {
        var s = Session;
        var list = new List<WorldCompetition>();
        if (s.Employed && !s.InNabl && s.HumanLeague is { } own && !UsaPyramid.IsPyramid(own.Key)) list.Add(own);
        list.AddRange((s.World?.Competitions ?? new()).Where(c => UsaPyramid.IsNational(c.Key)).OrderBy(c => UsaPyramid.Level(c.Key)));
        return list;
    }

    private WorldCompetition? ShownLeague(List<WorldCompetition> leagues)
    {
        var s = Session;
        string ownKey = s.Employed && !s.InNabl && s.HumanLeague is { } mine ? mine.Key : "";
        if (_defaultFor != ownKey) { _leagueKey = null; _defaultFor = ownKey; }
        _leagueKey ??= s.Employed && !s.InNabl && s.HumanLeague is { } own && leagues.Contains(own) ? own.Key : "";
        if (_leagueKey == CupKey && !CupShown) _leagueKey = "";
        if (_leagueKey.Length > 0 && _leagueKey != CupKey && leagues.All(c => c.Key != _leagueKey)) _leagueKey = "";
        return leagues.FirstOrDefault(c => c.Key == _leagueKey);
    }

    private void PickLeague(string key) { _leagueKey = key; ProChampionsDrawn(); ShowFiltered(); BuildRecordTiles(); }

    private void ProChampionsDrawn()
    {
        var s = Session;
        var leagues = HistoryLeagues();
        var shown = ShownLeague(leagues);
        string nbaName = Hardwood.Core.Names.Brand.TopShort;
        var own = s.Employed && !s.InNabl ? s.HumanLeague : null;
        LeaguePills = leagues.Count == 0 ? new()
            : leagues.Take(own != null && leagues[0] == own && !UsaPyramid.IsPyramid(own.Key) ? 1 : 0).Select(c => (c.Key, c.Profile.Name))
                .Append(("", nbaName))
                .Concat(leagues.Where(c => UsaPyramid.IsNational(c.Key)).Select(c => (c.Key, c.Profile.Name + (c == own ? " (yours)" : ""))))
                .Concat(CupShown ? new[] { (CupKey, Hardwood.Core.Season.NationalCup.Name) } : Array.Empty<(string, string)>())   // run 499
                .Select(x => new DrawnPill(x.Item2, (_leagueKey ?? "") == x.Item1, new RelayCommand(() => PickLeague(x.Item1)), true)).ToList();
        _allChampions = new(); HasLatest = false; _nearLabel = "";
        var coached = s.CoachedSeasons(toTheEnd: true);
        TitlesTitle = "CHAMPIONSHIPS BY CLUB"; ChampionsNote = "";
        MovesTitle = ""; MoveLines = new(); HasMoves = false;
        if (_leagueKey == CupKey) { NationalCupDrawn(coached); return; }
        if (shown != null)
        {
            Brand = CompetitionBrand.League(shown.Profile.Name, "");
            // Run 473: a league whose seasons keep their MVP shows him in the third column; H534 (run 390): a league with no
            // third-place game (the Liga ACB) and no kept MVP leaves it blank.
            bool mvps = shown.History.Any(h => h.Book?.Mvp != null);
            bool anyThird = shown.History.Any(h => h.ThirdPlaceName != null);
            bool thirds = !mvps && anyThird;
            ThirdHeader = mvps ? "MVP" : thirds ? "THIRD PLACE" : "";
            foreach (var h in shown.History.OrderByDescending(h => h.Season))
            {
                Team? champ = s.FindTeam(h.ChampionId), runner = s.FindTeam(h.RunnerUpId);
                string you = You(h.Season, h.ChampionId, h.RunnerUpId, out bool mine, league: shown.Profile.Name);
                var mvp = h.Book?.Mvp;
                var mvpPlayer = mvp != null ? _players.GetValueOrDefault(mvp.PlayerId) : null;
                string third = mvps ? (mvp != null ? $"{mvp.Name} ({mvp.Club})" : "–") : h.ThirdPlaceName ?? (thirds ? "–" : "");
                _allChampions.Add((new ChampionLine(SeasonText(h.Season), champ, h.ChampionName, runner, h.RunnerUpName, third, null, you, true, mine), false));
                if (HasLatest) continue;
                var facts = Facts(h.ChampionName, h.RunnerUpName, you, mine);
                // Review (run 473): with the MVP in the third column, the third-place club stays on the banner.
                if (mvps && h.ThirdPlaceName != null) facts.Add(new("THIRD PLACE", h.ThirdPlaceName, Drawn.Grey));
                if (h.Book is { HasBest: true } b) facts.Add(new("BEST RECORD", $"{b.BestName} {b.BestWins}-{b.BestLosses}", Drawn.Grey));
                if (h.Book is { Moved: true } m)
                {
                    if (m.Up.Count > 0) facts.Add(new("WENT UP", string.Join(", ", m.Up.Select(x => x.Name)), Drawn.Green));
                    if (m.Down.Count > 0) facts.Add(new("WENT DOWN", string.Join(", ", m.Down.Select(x => x.Name)), Drawn.Amber));
                }
                Latest(champ, $"{SeasonText(h.Season)} {shown.Profile.Name.ToUpperInvariant()} CHAMPIONS", $"{h.ChampionName} beat {h.RunnerUpName}",
                    mvp != null ? "MVP:" : "", mvpPlayer, mvp != null ? $"{mvp.Name} ({mvp.Club})" : "", mvp != null && h.Book!.MvpLine.Length > 0 ? h.Book.MvpLine : "", facts);
            }
            // H514 (run 388): the game keeps a league abroad's or a lower tier's champions only from the world's first season,
            // so the list doesn't say "every" champion and says where it starts.
            ChampionsTitle = $"{shown.Profile.Name.ToUpperInvariant()} CHAMPIONS";
            ChampionsNote = shown.History.Count == 0 ? "No season finished yet: the first champions join the list when the final is played."
                : $"Champions since {SeasonText(shown.History.Min(h => h.Season))}, the first season of this world: earlier titles aren't kept."
                  + (mvps && shown.History.Any(h => h.Book == null) ? " This career's first seasons kept no MVPs." : "")
                  + (shown.History.Any(h => h.Book != null && h.Book.Mvp == null) ? " A season with too few games to vote has no MVP." : "")
                  + (mvps && anyThird ? " Third places: the banner, for the latest season." : "");
            Bars(shown.History.GroupBy(h => h.ChampionId).Select(g => (s.FindTeam(g.Key), g.Last().ChampionName, 0, g.Count())).OrderByDescending(x => x.Item4).ToList());
            // Run 473: the pyramid's ups and downs, season by season.
            if (UsaPyramid.IsPyramid(shown.Key))
            {
                MovesTitle = "UP AND DOWN";
                // Review (run 473): "(you)" only on a season you coached that club.
                string Mark(LeagueClubRef c, int season) => coached.Contains((c.Id, season)) ? $"{c.Name} (you)" : c.Name;
                MoveLines = shown.History.Where(h => h.Book is { Moved: true }).OrderByDescending(h => h.Season).Select(h =>
                    $"{SeasonText(h.Season)}: " + string.Join(" · ", new[]
                    {
                        h.Book!.Up.Count > 0 ? "up " + string.Join(", ", h.Book.Up.Select(c => Mark(c, h.Season))) : "",
                        h.Book.Down.Count > 0 ? "down " + string.Join(", ", h.Book.Down.Select(c => Mark(c, h.Season))) : "",
                    }.Where(x => x.Length > 0).DefaultIfEmpty("nobody moved"))).ToList();
                HasMoves = true;
                if (MoveLines.Count == 0)
                    MoveLines = new() { "The clubs move at the end of each summer: each season's ups and downs join this list then" + (shown.History.Any(h => h.Book == null) ? " (this career's first seasons kept only their champions)." : ".") };
            }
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

        string You(int season, int champId, int runnerId, out bool mine, List<(int teamId, int wins, int losses)>? records = null, string? league = null)
        {
            mine = coached.Contains((champId, season)) || coached.Contains((runnerId, season));
            if (mine) return coached.Contains((champId, season)) ? "CHAMPIONS" : "RUNNER-UP";
            if (records != null) foreach (var r in records) if (coached.Contains((r.teamId, season))) return $"{r.wins}-{r.losses} {s.FindTeam(r.teamId)?.Abbreviation}";
            var log = s.Coach.SeasonLog.FirstOrDefault(x => x.Season == season && records == null && league != null && x.League == league);
            if (log != null) return $"{log.Wins}-{log.Losses}";
            // Run 473: this season, before the review logs it: your club's record in the league you coach now.
            if (shown != null && league == shown.Profile.Name && s.Employed && shown.Season.Year == season && shown.Clubs.Contains(s.HumanTeam)
                && shown.Season.Table().FirstOrDefault(r => r.TeamId == s.HumanTeam.Id) is { Games: > 0 } row) return $"{row.Wins}-{row.Losses}";
            return "";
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
        if (!IsCollege && ShownLeague(HistoryLeagues()) is { } league) { LeagueTiles(league); return; }
        if (!IsCollege && _leagueKey == CupKey)
        {
            // Run 499: the cup keeps its finals, not a records book.
            RecordTiles = new(); RecordsToSet = "";
            RecordsNote = $"The {Hardwood.Core.Season.NationalCup.Name} keeps no records book: its finals are on the Champions tab.";
            return;
        }
        var tables = _scope switch { 0 => GameRecords, 1 => SeasonRecords, _ => CareerRecords };
        string nba = Hardwood.Core.Names.Brand.TopShort;
        RecordsNote = _scope == 2 ? $"{nba} players' whole careers{(IsReal ? ", their real seasons included" : "")}. Gold: plays for you." : $"{nba} marks since your career began. Gold: held by your club.";
        RecordTiles = tables.Where(t => !t.Empty).Select(t =>
        {
            var top = t.Top!;
            return new RecordTile(t.Title, top.Value, top.Who, t.Leader, top.When, top.Ours && s.Employed, yours.Length > 0 || !s.InNabl || t.OurBest.Length == 0 ? "–" : t.OurBest,
                string.Join("\n", t.Rows.Select(r => $"{r.Rank}. {r.Value}  {r.Who}{(r.When.Length > 0 ? $" · {r.When}" : "")}")));
        }).ToList();
        RecordsToSet = ToSet(tables);
    }

    /// <summary>
    /// Run 473 (USA depth plan L1, part 2): a world league's records book, from the seasons it kept (<see cref="LeagueSeasonBook"/>):
    /// single-season marks (the best record and each leader's average) and the clubs' and players' honours (titles, finals,
    /// promotions, MVPs). Gold: your club.
    /// </summary>
    private void LeagueTiles(WorldCompetition league)
    {
        var s = Session; int us = s.Employed ? s.HumanTeam.Id : -1;
        if (_scope > 1) _scope = 1;
        RecordScopes = new[] { "Single season", "Clubs and players" }.Select((n, i) => new DrawnPill(n, _scope == i, new RelayCommand(() => { _scope = i; BuildRecordTiles(); }), true)).ToList();
        var tiles = new List<RecordTile>(); var unset = new List<string>();
        var seasons = league.History.Where(h => h.Book != null).ToList();
        void Tile(string title, List<(int Team, double Value, string Show, Player? Player, string Who, string Context)> all)
        {
            var ranked = all.Where(x => x.Value > 0).OrderByDescending(x => x.Value).ThenBy(x => x.Context, StringComparer.Ordinal).ToList();
            if (ranked.Count == 0) { unset.Add(title); return; }
            var top = ranked[0]; var best = ranked.FirstOrDefault(x => x.Team == us);
            tiles.Add(new RecordTile(title, top.Show, top.Who, top.Player, top.Context, top.Team == us, best.Show == null ? "–" : $"{best.Show} · {best.Context}",
                string.Join("\n", ranked.Take(5).Select((x, i) => $"{i + 1}. {x.Show}  {x.Who} · {x.Context}"))));
        }
        if (_scope == 0)
        {
            Tile("Best record", seasons.Where(h => h.Book!.HasBest).Select(h =>
            {
                var b = h.Book!; int g = b.BestWins + b.BestLosses;
                return (b.BestId, g == 0 ? 0 : (double)b.BestWins / g + b.BestWins / 1000.0, $"{b.BestWins}-{b.BestLosses}", (Player?)null, b.BestName, SeasonText(h.Season) + (b.BestId == h.ChampionId ? " · champions" : ""));
            }).ToList());
            foreach (var (key, label, _, _) in LeagueHonours.Stats)
                Tile(label, seasons.Where(h => h.Book!.Leader(key) != null).Select(h =>
                {
                    var l = h.Book!.Leader(key)!;
                    return (l.TeamId, l.Value, l.Value.ToString("F1"), _players.GetValueOrDefault(l.PlayerId), $"{l.Name} ({l.Club})", SeasonText(h.Season));
                }).ToList());
            RecordsNote = $"{league.Profile.Name} seasons since your world began: each season's leader (60% of the most games played). Gold: held by your club.";
        }
        else
        {
            var history = league.History;
            string Name(int id, string fallback) => s.FindTeam(id)?.FullName ?? fallback;
            List<(int, double, string, Player?, string, string)> Count(IEnumerable<(int Id, string Name, int Season)> rows) =>
                rows.GroupBy(x => x.Id).Select(g => (g.Key, (double)g.Count(), g.Count().ToString(), (Player?)null, Name(g.Key, g.Last().Name),
                    g.Count() == 1 ? SeasonText(g.First().Season) : $"last {SeasonText(g.Max(x => x.Season))}")).ToList();
            Tile("League titles", Count(history.Select(h => (h.ChampionId, h.ChampionName, h.Season))));
            Tile("Finals reached", Count(history.SelectMany(h => new[] { (h.ChampionId, h.ChampionName, h.Season), (h.RunnerUpId, h.RunnerUpName, h.Season) })));
            if (UsaPyramid.IsPyramid(league.Key))
            {
                Tile("Promotions", Count(seasons.SelectMany(h => h.Book!.Up.Select(c => (c.Id, c.Name, h.Season)))));
                Tile("Relegations", Count(seasons.SelectMany(h => h.Book!.Down.Select(c => (c.Id, c.Name, h.Season)))));
            }
            Tile("MVP awards", seasons.Where(h => h.Book!.Mvp != null).GroupBy(h => h.Book!.Mvp!.PlayerId).Select(g =>
            {
                var last = g.OrderBy(h => h.Season).Last().Book!.Mvp!;
                return (last.TeamId, (double)g.Count(), g.Count().ToString(), _players.GetValueOrDefault(g.Key), $"{last.Name} ({last.Club})",
                    string.Join(", ", g.Select(h => SeasonText(h.Season))));
            }).ToList());
            RecordsNote = $"{league.Profile.Name} honours since your world began. Gold: your club.";
        }
        if (seasons.Count < league.History.Count)
            RecordsNote += $" This career's first seasons kept only their champions ({league.History.Count - seasons.Count} of {league.History.Count}).";
        RecordTiles = tiles;
        RecordsToSet = unset.Count == 0 ? "" : (tiles.Count == 0 ? $"No {league.Profile.Name} records yet: the first are set when {(league.History.Count > 0 ? "this season" : "its first season")} ends: " : "Still to be set: ") + string.Join(" · ", unset) + "."
            + (unset.Contains("Promotions") ? " Promotions and relegations are written at the end of each summer, when the clubs move." : "");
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
