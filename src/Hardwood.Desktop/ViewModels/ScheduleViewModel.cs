using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

public sealed class GameRow
{
    public required MyGame Game { get; init; }
    public GameResult? Result => Game.Result;
    public string Date => Game.Date.ToString("MMM d");
    public string Opponent { get; init; } = "";
    public Hardwood.Core.Model.Team? OpponentTeam { get; init; }
    public string Competition { get; init; } = "";
    /// <summary>Run 357: the competition's mark on the tile and in the table.</summary>
    public Hardwood.Core.Presentation.CompetitionBrand? Brand { get; init; }
    /// <summary>Run 358: the holiday the game is played on, or null.</summary>
    public Hardwood.Core.Presentation.HolidayLook? Holiday { get; init; }
    public string Score { get; init; } = "";
    public string Outcome { get; init; } = "";
    public string ResultText => Outcome.Length > 0 ? $"{Outcome} {Score}" : Score;
    public string Record { get; init; } = "";
    public string TopPerformer { get; init; } = "";
    /// <summary>H531 (run 404): the tile's short form ("Antetokounmpo 32p 12r 8a"): the tile is 204 px wide, so the table's
    /// "32 pts, 12 reb, 8 ast" was cut with "…" on every card. The full line is the tile foot's tooltip and the table's column.</summary>
    public string TopShort { get; init; } = "";
    public string? TopTip => Played && TopPerformer.Length > 0 ? TopPerformer : null;
    /// <summary>#529: your record against this opponent since the career began, as of today.</summary>
    public string HeadToHead { get; init; } = "";
    /// <summary>N6b (run 433): a national game's tile foot (its competition and round), in place of the club's lines.</summary>
    public string FootOverride { get; init; } = "";
    public bool Played => Game.Played;
    public bool HasBox => Result != null && Result.Home.Lines.Count > 0;
    /// <summary>H8 (run 65): played before you took the job, so only the score is kept.</summary>
    public bool NotCoached => Game.NotCoached;

    // Run 72 (review #13 rank 9): the game as a scoreboard tile: a W/L stripe, the opponent's logo, the score big.
    /// <summary>"W", "L", "next" (your next game) or "later" (to come): picks the tile's stripe colour.</summary>
    public string Kind { get; init; } = "later";
    public bool IsNext => Kind == "next";
    /// <summary>"vs Boston Celtics" / "at #5 Duke": the opponent alone, without the event.</summary>
    public string TileOpponent { get; init; } = "";
    /// <summary>"Sat, Nov 22 · home", then the event when it isn't a league game.</summary>
    public string TileWhen => $"{Game.Date:ddd, MMM d} · {Site(Game)}";
    /// <summary>Run 136: "home", "away" or "neutral" (the layout gate: "neutral site" was cut on Sundays in December) (invitationals, showcases, tournaments).</summary>
    public static string Site(MyGame g) => g.Neutral ? "neutral" : g.Home ? "home" : "away";
    /// <summary>C5 part 1 (run 94): "RIVALRY" / "IN-STATE", else "#5 v #9" for two ranked sides; empty otherwise.</summary>
    public string Tag => Game.Rivalry?.Tag ?? (Derby != null ? Hardwood.Core.Season.Derby.Tag : CupGroupGame ? "CUP" : Game.OurRank is { } a && Game.OpponentRank is { } b ? $"#{a} v #{b}" : "");
    /// <summary>L2 (run 475): the derby this game is, if any (pro clubs).</summary>
    public Hardwood.Core.Season.Derby? Derby { get; init; }
    /// <summary>Run 223: a league game that is also one of the in-season cup's group games.</summary>
    public bool CupGroupGame => Game.Group == ScheduleFilter.Regular && Game.Stage == NbaCup.Name;
    public bool HasTag => Tag.Length > 0;
    public string TagTip => Game.Rivalry is { } r ? $"{r.Title}: {(r.InState ? "in-state conference rivals" : "a real college rivalry")}"
        : Derby is { } d ? $"{d.Title}: {(d.SameCity ? "two clubs from one city" : d.SameMetro ? "two clubs from one metro area" : d.Abroad ? "one of the great derbies" : "two clubs from one state")}"
        : CupGroupGame ? $"An {NbaCup.Name} group game: it counts in the league table and the cup's group" : HasTag ? "Both sides ranked in the Top 25 at tip-off" : "";
    public bool HasEvent => Competition.Length > 0;
    /// <summary>H886 (run B7): a tile is too narrow for the table's words ("Before you took over (score on…"), and a cup tie from before you came gave
    /// no reason at all for its missing box score. Its tooltip has the whole sentence.</summary>
    public string BeforeYou { get; init; } = "";
    private bool WasBefore => NotCoached && BeforeYou.Length > 0;
    /// <summary>The tile's line about the event: its round (or its name, where the round is only "Regular season"), and that it was before you came.</summary>
    public string TileEvent => !WasBefore ? Competition : $"{(Game.Stage == "Regular season" ? Competition : Game.Stage)} · {char.ToLowerInvariant(BeforeYou[0])}{BeforeYou[1..]}";
    /// <summary>Visual run V15: a college game's arena, over the tile's own tooltip.</summary>
    public string Arena { get; init; } = "";
    public string TileTip => (Arena.Length > 0 ? Arena + "\n" : "") + (WasBefore ? $"{(HasEvent ? Competition + "\n" : "")}{TopPerformer} · click to see the head-to-head" : "Click to see the head-to-head · double-click to open the box score");
    /// <summary>The big line: "W 112-104" for a result, "Next game" or "To come".</summary>
    public string TileScore => Played ? ResultText : IsNext ? "Next game" : "To come";
    /// <summary>H1039 (bug run B8): the clubs have met this season, but before you came: "No meetings yet" would be wrong.</summary>
    public bool MetBefore { get; init; }
    /// <summary>The small line: the top performer for a result; the head-to-head going in for one to come.</summary>
    public string TileFoot => FootOverride.Length > 0 ? FootOverride : Played ? (WasBefore ? BeforeYou : TopShort.Length > 0 ? TopShort : TopPerformer.Length > 0 ? TopPerformer : "Score only")
        : HeadToHead is "–" or "" ? MetBefore ? "None with you yet" : "No meetings yet" : $"Head-to-head {HeadToHead} going in";
}

/// <summary>Run 72: one box of the form strip (the last ten results in the games shown).</summary>
public sealed class FormBox
{
    public required string Letter { get; init; }
    public bool Won => Letter == "W";
    public string Tip { get; init; } = "";
}

/// <summary>A Schedule &amp; Results filter chip (#529): its name, how many games and the record in them.</summary>
public sealed class FilterChip
{
    public required string Name { get; init; }
    public string Record { get; init; } = "";
    public bool Selected { get; init; }
    public string Tip { get; init; } = "";
}

public sealed class SeriesRow
{
    public Hardwood.Core.Model.Team? High { get; init; }
    public Hardwood.Core.Model.Team? Low { get; init; }
    public required string Round { get; init; }
    public required string Matchup { get; init; }
    public required string Score { get; init; }
    public bool Involved { get; init; }
}

public sealed partial class ScheduleViewModel : PageViewModel
{
    public override string Title => "Schedule & Results";
    public ObservableCollection<GameRow> Games { get; } = new();
    public ObservableCollection<SeriesRow> Series { get; } = new();
    public ObservableCollection<string> LeagueScores { get; } = new();
    [ObservableProperty] private string _scoresTitle = "Around the league (yesterday)";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanOpenBox)), NotifyPropertyChangedFor(nameof(OpenBoxTip))] private GameRow? _selected;
    /// <summary>The hover line on Open box score: why it's greyed out for the game picked (H8, run 65).</summary>
    public string OpenBoxTip => Selected switch
    {
        { NotCoached: true } => Session.Employed ? NotCoachedTip : OutOfWorkTip,
        { HasBox: true } => "Open this game's box score (or double-click it)",
        _ => "Pick a game that has been played (or double-click one)",
    };
    public const string NotCoachedTip = "Played before you took the job: the score is kept, but box scores only for the games you coached.";
    public const string NotCoachedText = "Before you took over (score only)";
    /// <summary>H531 (run 404): a result tile's top scorer in the tile's width: "Antetokounmpo 32p 12r 8a".</summary>
    public static string ShortLine(string lastName, int points, int rebounds, int assists) => $"{lastName} {points}p {rebounds}r {assists}a";
    public const string OutOfWorkTip = "Played while you were out of work: the score is kept, but box scores only for the games you coached.";
    public const string OutOfWorkText = "Not coached by you (score only)";
    public const string BeforeYouTile = "Before you came", OutOfWorkTile = "Not coached by you";
    /// <summary>Open box score is greyed out until a played game is picked (D71 A, bug #5).</summary>
    public bool CanOpenBox => Selected is { Result: not null, HasBox: true };
    [ObservableProperty] private string _summary = "";
    /// <summary>Run 346: "The year" / "Games and results" for a college coach.</summary>
    [ObservableProperty] private bool _hasViewTabs;
    [ObservableProperty] private IReadOnlyList<ViewTab> _viewTabs = Array.Empty<ViewTab>();
    [ObservableProperty] private bool _showPlayoffs;
    /// <summary>H993 (run B2): a college coach's own schedule had the NBA's series under "Playoffs".</summary>
    [ObservableProperty] private string _playoffsTitle = "Playoffs";

    /// <summary>H994 (run B2): "at home, " / "away, " / "on a neutral court, ". The book of past seasons doesn't know a neutral court, so
    /// for a college program, which plays on many, a meeting before this season says nothing about it.</summary>
    private string LastCourt(Hardwood.Core.Model.Team opp, DateOnly day, bool home) =>
        _all.FirstOrDefault(g => g.Played && g.Date == day && g.Opponent.Id == opp.Id) is { Neutral: true }
            ? "on a neutral court, " : Session.InCollege && !_all.Any(g => g.Played && g.Date == day && g.Opponent.Id == opp.Id) ? "" : home ? "at home, " : "away, ";
    /// <summary>College (C2): the event gets its own column and opponents go by their school's name, so long names fit.</summary>
    [ObservableProperty] private bool _showEvent;

    // Danny's #529: filter by the season's parts, each tournament and the playoffs; the head-to-head since the career began.
    public ObservableCollection<FilterChip> Filters { get; } = new();
    [ObservableProperty] private string _filter = ScheduleFilter.All;
    [ObservableProperty] private string _filterSummary = "";
    [ObservableProperty] private bool _hasRival;
    [ObservableProperty] private Hardwood.Core.Model.Team? _rivalTeam;
    [ObservableProperty] private string _rivalName = "";
    [ObservableProperty] private string _rivalRecord = "";
    [ObservableProperty] private string _rivalPoints = "";
    [ObservableProperty] private string _rivalLast = "";
    [ObservableProperty] private string _rivalSince = "";
    [ObservableProperty] private bool _hasMeetings;
    /// <summary>C5 part 1: "Crosstown Shootout · You lead the series 2-1 since 2026-27" for a rival; empty otherwise.</summary>
    [ObservableProperty] private string _rivalryLine = "";
    public ObservableCollection<string> RivalMeetings { get; } = new();
    private List<MyGame> _all = new();

    // Run 72 (review #13 rank 9): the games as scoreboard tiles with a form strip first; the table one click away.
    public string[] GameViews { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _gameView = "Cards";
    public bool ShowCards => GameView == "Cards";
    public bool ShowTable => !ShowCards;
    /// <summary>The last ten results in the games shown, oldest first.</summary>
    public ObservableCollection<FormBox> Form { get; } = new();
    [ObservableProperty] private string _formText = "";
    [ObservableProperty] private bool _hasForm;
    /// <summary>H20 (run 72): once your club is out of the postseason, the page says so.</summary>
    [ObservableProperty] private string _seasonOver = "";
    private Dictionary<int, H2HRecord> _h2h = new();

    public ScheduleViewModel(MainViewModel shell) : base(shell) { }

    /// <summary>C5 part 1: a college coach's filter for the games against rivals.</summary>
    public const string RivalryFilter = "Rivalry games";
    /// <summary>Visual run V15: the arena a college game is played in, by the name its coach gave it or its own; "" on a neutral floor and for the pros.</summary>
    private string Floor(MyGame g) => Session.InCollege && !g.Neutral ? Hardwood.Core.College.CollegeWorld.ArenaInWords(g.Home ? Session.HumanTeam : g.Opponent) ?? "" : "";

    /// <summary>"The league: 41-20"; in college the whole season's record first, then the conference's own (H916, run 564: "Coastal
    /// Athletic Association: 16-16" stood over a team that went 11-7 in it).</summary>
    private string SeasonRecord(GameSession s, TeamRecord rec)
    {
        if (!s.InCollege) return $"{s.HumanLeagueName}: {rec.Wins}-{rec.Losses}";
        var conf = _all.Where(g => g.Played && Matches(g, ScheduleFilter.Conference)).ToList();
        int won = conf.Count(g => g.Won);
        return $"Season: {rec.Wins}-{rec.Losses} · {s.HumanLeagueName}: {won}-{conf.Count - won}";
    }

    private static bool Matches(MyGame g, string filter) => filter == RivalryFilter ? g.Rivalry != null : ScheduleFilter.Matches(g, filter);
    /// <summary>Run 72: raised at the end of <see cref="Refresh"/> (and a filter change) so the tiles scroll to the game picked.</summary>
    public event Action? Refreshed;

    [RelayCommand]
    public void SetFilter(string? name)
    {
        if (name == null || name == Filter) return;
        Filter = name;
        Refresh();
    }

    partial void OnSelectedChanged(GameRow? value) => ShowRival(value?.OpponentTeam);

    /// <summary>The head-to-head card for the selected game's opponent.</summary>
    private void ShowRival(Hardwood.Core.Model.Team? opp)
    {
        HasRival = opp != null;
        RivalMeetings.Clear();
        HasMeetings = false;
        RivalryLine = "";
        if (opp == null) return;
        var s = Session;
        var r = _h2h.TryGetValue(opp.Id, out var rec) ? rec : s.HeadToHead(opp);
        RivalTeam = opp;
        RivalName = s.InCollege ? Hardwood.Core.College.CollegeWorld.WithRank(s.World.College?.Rank(opp.Id), opp.FullName) : opp.FullName;
        RivalRecord = r.Games == 0 ? _all.Any(g => g.Played && g.Opponent == opp && !s.WasMine(g)) ? "None with you" : "None yet" : $"{r.Wins}-{r.Losses}";
        RivalPoints = r.Games == 0 ? "" : $"{r.PointsFor / (double)r.Games:F1} for, {r.PointsAgainst / (double)r.Games:F1} against a game · {r.Games} game{(r.Games == 1 ? "" : "s")}";
        RivalLast = r.LastDate is { } d ? $"Last meeting: {(r.LastUs > r.LastThem ? "W" : "L")} {r.LastUs}-{r.LastThem} {LastCourt(opp, d, r.LastHome)}{d:MMM d, yyyy}" : "";
        RivalSince = $"Your record {s.HeadToHeadSince}.";
        if (s.InCollege && s.World.College is { } cw && cw.RivalryOf(s.HumanTeam.Id, opp.Id) is { } rv)
        {
            var series = cw.SeriesOf(s.HumanTeam.Id, opp.Id);
            string last = series?.LastDate is { } ld ? $" · last: {cw.Program(series.LastWinner)?.City} {series.LastWinnerPts}-{series.LastLoserPts}, {ld:MMM yyyy}" : "";
            RivalryLine = $"{rv.Title} · " + (cw.SeriesLine(s.HumanTeam.Id, opp.Id) ?? "no meetings yet in this career") + last;
        }
        // L2 (run 475): a derby is named with your record in it.
        if (!s.InCollege && s.DerbyOf(s.HumanTeam, opp) is { } derby)
            RivalryLine = $"{derby.Title} · " + (s.DerbyRecordLine(opp, derby) ?? "no meetings yet in your time here");
        // W5 (run 246): how hot the rivalry is, and why (pros and college).
        if (s.RivalryHeatLine(opp) is { } heat) RivalryLine = RivalryLine.Length > 0 ? $"{RivalryLine}\n{heat}" : heat;
        foreach (var g in _all.Where(g => g.Opponent == opp))
            RivalMeetings.Add(g.Played ? $"{g.Date:MMM d} · {GameRow.Site(g)} · {(g.Won ? "W" : "L")} {g.Us}-{g.Them}{(s.Employed && !s.WasMine(g) ? " · before you came" : "")}{(g.Group != ScheduleFilter.Regular && g.Group != ScheduleFilter.NonConference ? $" · {g.Group}" : "")}"
                : $"{g.Date:MMM d} · {GameRow.Site(g)}{(Floor(g) is { Length: > 0 } floor ? $", {floor}" : "")} · to come{(g.Group != ScheduleFilter.Regular && g.Group != ScheduleFilter.NonConference ? $" · {g.Group}" : "")}");
        HasMeetings = RivalMeetings.Count > 0;
    }

    [RelayCommand]
    public void OpenBox(GameRow? row)
    {
        if (row?.Result != null && row.HasBox) Shell.ShowBoxScore(row.Result);
    }

    public override void Refresh()
    {
        var s = Session; var us = s.HumanTeam;
        ShowEvent = s.InCollege;
        FillWatch(s);
        // Run 346: a college coach's Schedule has two views, the year (first) and this one.
        HasViewTabs = s is { Employed: true, InCollege: true } && s.World.College != null;
        ViewTabs = HasViewTabs ? ViewTab.Schedule(Shell, year: false) : Array.Empty<ViewTab>();
        Games.Clear();
        _all = s.NeverCoached ? new() : s.MyGames().Concat(s.SeriesGamesAhead()).ToList();   // H785 (run 540): the club he only looked at isn't his
        bool between = !s.Employed && !s.NeverCoached;
        if (between) _all = _all.Where(g => g.Played).ToList();   // H829 (run 548): his old club's games to come aren't his next games
        _h2h = s.HeadToHeads(_all);
        var names = ScheduleFilter.For(_all);
        if (_all.Any(g => g.Rivalry != null)) names.Insert(Math.Min(names.Count, 1 + names.Count(n => n is ScheduleFilter.Regular or ScheduleFilter.NonConference or ScheduleFilter.Conference)), RivalryFilter);
        // N6b (run 433): your nation's games get a chip of their own (never in the club's games or records).
        var nat = s.MyNationalGames();
        string? natName = nat.Count > 0 ? s.NationalJobState.Name : null;
        if (natName != null && names.Contains(natName)) natName += " (national team)";
        NationFilter = natName;
        if (!names.Contains(Filter) && Filter != natName) Filter = ScheduleFilter.All;
        Filters.Clear();
        foreach (var name in names)
        {
            var part = _all.Where(g => Matches(g, name)).ToList();
            int pw = part.Count(g => g.Played && g.Won), pl = part.Count(g => g.Played && !g.Won);
            // H241 (run 240): a college season's event and tournament games are added as their brackets are drawn, so on day
            // one the count is what is scheduled so far ("29 to play" read as the whole of a 32-game season).
            Filters.Add(new FilterChip { Name = name, Record = pw + pl == 0 ? $"{part.Count} scheduled" : $"{pw}-{pl}", Selected = name == Filter,
                Tip = $"{part.Count} game{(part.Count == 1 ? "" : "s")} scheduled: {pw + pl} played, {part.Count - pw - pl} to come"
                      + (s.InCollege && name is ScheduleFilter.All or ScheduleFilter.NonConference ? ". Event and tournament games are added as their brackets are drawn." : "") });
        }
        if (natName != null)
        {
            int nw = nat.Count(g => g.Played && g.Won), nl = nat.Count(g => g.Played && !g.Won);
            Filters.Add(new FilterChip { Name = natName, Record = nw + nl == 0 ? $"{nat.Count} scheduled" : $"{nw}-{nl}", Selected = natName == Filter,
                Tip = $"{s.NationalJobState.Name}'s games: the last year's windows and tournaments, and the next ones drawn ({nat.Count - nw - nl} to come). Not part of your club's record." });
        }
        if (Filter == natName && natName != null) { FillNation(nat, natName); return; }
        // The H2H column reads as of each game (#529, "as of the current game"): before this season, plus this season's
        // meetings up to and including that game; a game to come shows the record going into it.
        var running = new Dictionary<int, H2HRecord>();
        var asOf = new Dictionary<MyGame, string>();
        foreach (var g in _all.OrderBy(g => g.Date))
        {
            if (!running.TryGetValue(g.Opponent.Id, out var h))
                running[g.Opponent.Id] = h = s.HeadToHeadBook.Past.TryGetValue(HeadToHeadBook.Key(us.Id, g.Opponent.Id), out var past) ? past.Copy() : new H2HRecord();
            // Out of work: his games there are the first ones, as many as the book kept.
            if (g.Played && s.WasMine(g) && (s.Employed || h.Games < _h2h[g.Opponent.Id].Games)) h.Add(g.Date, g.Us!.Value, g.Them!.Value, g.Home);
            asOf[g] = h.Line;
        }
        int w = 0, l = 0;
        // H748 (run 540): a card carries the record of its own competition: after a cup defeat the NBA cards read one loss too many.
        var groups = new Dictionary<string, (int W, int L)>();
        var nextGame = _all.Where(g => !g.Played).OrderBy(g => g.Date).FirstOrDefault();
        foreach (var g in _all.Where(g => Matches(g, Filter)))
        {
            var r = g.Result;
            string score = "", outcome = "", top = "", topShort = "";
            if (g.Played)
            {
                if (g.Won) w++; else l++;
                string own = s.InCollege ? "" : g.Group;
                var (gw, gl) = groups.GetValueOrDefault(own);
                groups[own] = g.Won ? (gw + 1, gl) : (gw, gl + 1);
                score = $"{g.Us}-{g.Them}" + (r is { Overtimes: > 0 } ? (r.Overtimes == 1 ? " OT" : $" {r.Overtimes}OT") : "");
                outcome = g.Won ? "W" : "L";
                var ours = r == null ? null : r.Home.Team == us ? r.Home : r.Away;
                var best = ours?.Lines.OrderByDescending(x => x.Points).FirstOrDefault();
                top = best != null ? $"{best.Player.LastName} {best.Points} pts, {best.Rebounds} reb, {best.Assists} ast"
                    : g.NotCoached ? (s.Employed ? NotCoachedText : OutOfWorkText) : "";
                topShort = best != null ? ShortLine(best.Player.LastName, best.Points, best.Rebounds, best.Assists) : "";
            }
            // Run 223: a cup group game is tagged "CUP" (the tag), not named after the opponent (the layout gate).
            string comp = g.Competition == s.HumanLeagueName ? (g.Stage == "Regular season" || g.Stage == NbaCup.Name ? "" : g.Stage) : (g.Stage == "Regular season" ? g.Competition : $"{g.Competition}: {g.Stage}");
            if (s.InCollege && g.Competition == Hardwood.Core.College.CollegeWorld.Madness) comp = $"Madness: {g.Stage}";
            // The rank at tip-off for a result, the rank now for a game to come (#528).
            string opponent = s.InCollege ? g.Versus(Hardwood.Core.College.CollegeWorld.WithRank(g.OpponentRank, g.Opponent.City))
                : $"{g.At} {g.Opponent.FullName}" + (comp.Length > 0 ? $" · {comp}" : "");
            string tileOpp = s.InCollege ? $"{g.At} {Hardwood.Core.College.CollegeWorld.WithRank(g.OpponentRank, g.Opponent.City)}" // the tile's header names the site
                : $"{g.At} {g.Opponent.FullName}";
            string kind = g.Played ? (g.Won ? "W" : "L") : nextGame == g ? "next" : "later";
            Games.Add(new GameRow
            {
                Game = g, Brand = s.BrandFor(g), Holiday = s.HolidayOf(g), Opponent = opponent, OpponentTeam = g.Opponent, Kind = kind, TileOpponent = tileOpp, Arena = Floor(g),
                Competition = comp, BeforeYou = s.Employed ? ScheduleViewModel.BeforeYouTile : ScheduleViewModel.OutOfWorkTile, Score = score, Outcome = outcome, Record = g.Played && groups[s.InCollege ? "" : g.Group] is var (rw, rl) ? $"{rw}-{rl}" : "", TopPerformer = top, TopShort = topShort,
                HeadToHead = asOf.TryGetValue(g, out var line) ? line : "–", MetBefore = _all.Any(x => x.Played && x.Opponent == g.Opponent && x.Date < g.Date && !s.WasMine(x)),
                Derby = s.InCollege ? null : s.DerbyOf(s.HumanTeam, g.Opponent),
            });
        }
        FilterSummary = Filter == ScheduleFilter.All ? "" : $"{Filter}: {w}-{l}" + (Games.Count(g => !g.Played) is > 0 and var left ? $", {left} to play" : "");
        var next = Games.FirstOrDefault(g => !g.Played);
        Selected = next ?? Games.LastOrDefault();
        (FormText, var boxes) = FormLine(Games.Where(g => g.Played).Select(g => g.Game).ToList());
        Form.Clear();
        foreach (var b in boxes) Form.Add(b);
        HasForm = Form.Count > 0;
        // Run 474 (H661): the summer's date, and the one button that gets there; a lower-tier or overseas club past its last game too.
        SeasonOver = between ? $"You're between jobs. {(_all.Count > 0 ? $"These are the results of {us.TheFullName}, your last club; the" : "The")} open jobs are on the Board page."
            : s.NeverCoached ? "You don't have a team yet, so there are no games of yours to show. The open jobs are on the Board page."
            : MainViewModel.SeasonOverText(s) is { } over ? $"{char.ToUpper(over[0])}{over[1..]}: the rest of the playoffs go on without you. The summer opens {MainViewModel.SummerOpensWords}: {MainViewModel.SkipToSummerText} takes you there."
            : MainViewModel.WaitingForSummer(s) && !s.InCollege ? $"Your season is over. The summer opens {MainViewModel.SummerOpensWords}: {MainViewModel.SkipToSummerText} takes you there." : "";
        ShowRival(Selected?.OpponentTeam);

        Series.Clear();
        PlayoffsTitle = s.InNabl || s.HumanLeague?.Season.Series.Count > 0 ? "Playoffs" : $"{Hardwood.Core.Names.Brand.TopShort} playoffs";
        ShowPlayoffs = s.Postseason != null || s.HumanLeague?.Season.Series.Count > 0;
        // A top-league club's promotion playoff (run 102) is in tier 2's season.
        if (s.InNabl && Hardwood.Core.World.UsaPyramid.PromotionSeriesOf(s.World, us.Id) is { } ps)
        {
            var hi = s.FindTeam(ps.HighId)!; var lo = s.FindTeam(ps.LowId)!;
            Series.Add(new SeriesRow { High = hi, Low = lo, Round = ps.Round, Matchup = $"{hi.FullName} vs {lo.FullName}",
                Score = ps.Complete ? $"{s.FindTeam(ps.WinnerId!.Value)!.Abbreviation} wins {ps.Score}" : ps.Score, Involved = true });
        }
        if (s.HumanLeague is { } hl)
            foreach (var se in hl.Season.Series)
            {
                var hi = s.FindTeam(se.HighId)!; var lo = s.FindTeam(se.LowId)!;
                Series.Add(new SeriesRow { High = hi, Low = lo, Round = se.Round, Matchup = $"{hi.FullName} vs {lo.FullName}",
                    Score = se.Complete ? $"{s.FindTeam(se.WinnerId!.Value)!.Abbreviation} wins {se.Score}" : se.Score, Involved = hi == us || lo == us });
            }
        if (s.Postseason != null)
            foreach (var se in s.Postseason.Series)
                Series.Add(new SeriesRow { High = se.Higher, Low = se.Lower, Round = se.Round, Matchup = $"{se.Higher.FullName} vs {se.Lower.FullName}", Score = se.Complete ? $"{se.Winner!.Abbreviation} wins {Math.Max(se.HigherWins, se.LowerWins)}-{Math.Min(se.HigherWins, se.LowerWins)}" : se.Score, Involved = se.Higher == us || se.Lower == us });

        LeagueScores.Clear();
        var yesterday = s.Today.AddDays(-1);
        // K14 (run 133): a college coach's side panel is college basketball, not the NBA: yesterday's games with a ranked
        // team first (by the better rank), then his conference's, then the rest, up to 30.
        if (s.Employed && s.InCollege && s.World.College is { } cw)
        {
            ScoresTitle = "Around college basketball (yesterday)";
            string conf = cw.ConferenceOf.GetValueOrDefault(us.Id, "");
            string Name(int id, int? rank) => Hardwood.Core.College.CollegeWorld.WithRank(rank, cw.Program(id)?.Abbreviation ?? "?");
            var games = cw.Season.Games.Where(g => g.Date == yesterday && g.Played && g.HomeId != us.Id && g.AwayId != us.Id)
                .OrderBy(g => Math.Min(g.HomeRank ?? 99, g.AwayRank ?? 99))
                .ThenByDescending(g => cw.ConferenceOf.GetValueOrDefault(g.HomeId) == conf || cw.ConferenceOf.GetValueOrDefault(g.AwayId) == conf)
                .Take(30);
            foreach (var g in games)
                LeagueScores.Add($"{Name(g.AwayId, g.AwayRank)} {g.AwayPts} {(g.IsNeutral() ? "vs" : "@")} {Name(g.HomeId, g.HomeRank)} {g.HomePts}"); // K24: neutral courts read "vs"
            if (LeagueScores.Count == 0) LeagueScores.Add("No other college games yesterday.");
        }
        else
        {
        ScoresTitle = "Around the league (yesterday)";
        // H239 (run 240): a club below the top league saw the NBA's scores mixed with its own league's, unlabelled
        // ("EDM @ HAE" beside NBA games). Its own league comes first, and each line says which league it is from.
        var top = new List<string>();
        foreach (var g in s.Schedule.Where(g => g.Date == yesterday && s.Results.ContainsKey(g.Index)))
            top.Add(s.Results[g.Index].Summary());
        if (s.Postseason != null)
            foreach (var se in s.Postseason.Series)
            foreach (var r in se.Games.Where(r => r.Date == yesterday)) top.Add($"{se.Round}: {r.Summary()}");
        var own = new List<string>();
        if (s.HumanLeague is { } league)
            foreach (var f in league.Season.Fixtures.Where(f => f.Date == yesterday && f.Played))
                own.Add($"{s.FindTeam(f.AwayId)!.Abbreviation} {f.AwayPts} @ {s.FindTeam(f.HomeId)!.Abbreviation} {f.HomePts}");
        // The review of PR #308: the top league's short name (never its long real name), and labels on any day a club below
        // the top league sees the top league's scores, even when its own league didn't play.
        if (top.Count > 0 && s.HumanLeague is { } mine)
        {
            if (own.Count > 0) ScoresTitle = "Around the leagues (yesterday)";
            foreach (var line in own) LeagueScores.Add($"{mine.Profile.Short} · {line}");
            foreach (var line in top) LeagueScores.Add($"{Hardwood.Core.Names.Brand.TopShort} · {line}");
        }
        else
            foreach (var line in own.Concat(top)) LeagueScores.Add(line);
        // H828 (run 548): a night nobody played says so, as the college panel does.
        if (LeagueScores.Count == 0) LeagueScores.Add("No games yesterday.");
        }

        var rec = s.MyRecord;
        Summary = $"{SeasonRecord(s, rec)} · home {rec.HomeWins}-{rec.HomeLosses} · {rec.PointsFor / Math.Max(1.0, rec.Games):F1} for, {rec.PointsAgainst / Math.Max(1.0, rec.Games):F1} against";
        Refreshed?.Invoke();
    }
}

public sealed partial class ScheduleViewModel
{
    /// <summary>N6b (run 433): the national team's chip name while you coach a nation (null otherwise).</summary>
    public string? NationFilter { get; private set; }

    /// <summary>N6b: the national team's games as the page's tiles and table (no box scores or head-to-head: score only).</summary>
    private void FillNation(IReadOnlyList<MyGame> nat, string name)
    {
        var s = Session;
        int w = 0, l = 0;
        var nextGame = nat.FirstOrDefault(g => !g.Played);
        foreach (var g in nat)
        {
            string score = "", outcome = "";
            if (g.Played)
            {
                if (g.Won) w++; else l++;
                score = $"{g.Us}-{g.Them}";
                outcome = g.Won ? "W" : "L";
            }
            // The layout gate: the tile's event line is short ("Qualifier · Americas B", "World Cup 2027 · Group B"); the filter's
            // summary and the side panel name the whole competition.
            string ev = g.Neutral ? $"{g.Competition} · {g.Stage}" : $"Qualifier · {g.Stage}";
            Games.Add(new GameRow
            {
                Game = g, Opponent = $"{g.At} {g.Opponent.FullName}", OpponentTeam = null, TileOpponent = $"{g.At} {g.Opponent.FullName}",
                Kind = g.Played ? outcome : g == nextGame ? "next" : "later", Competition = ev, Score = score, Outcome = outcome,
                Record = g.Played ? $"{w}-{l}" : "", HeadToHead = "–", FootOverride = g.Competition,
            });
        }
        FilterSummary = $"{name}: {w}-{l}" + (Games.Count(g => !g.Played) is > 0 and var left ? $", {left} to come" : "");
        Selected = Games.FirstOrDefault(g => !g.Played) ?? Games.LastOrDefault();
        (FormText, var boxes) = FormLine(Games.Where(g => g.Played).Select(g => g.Game).ToList());
        Form.Clear();
        foreach (var b in boxes) Form.Add(b);
        HasForm = Form.Count > 0;
        SeasonOver = "";
        ShowRival(null);
        Series.Clear();
        ShowPlayoffs = false;
        LeagueScores.Clear();
        ScoresTitle = $"{name}: the next game";
        if (nextGame is { } n)
        {
            LeagueScores.Add($"{n.Date:ddd, MMM d} · {n.At} {n.Opponent.FullName}");
            LeagueScores.Add(n.Competition);
            LeagueScores.Add(n.Stage);
        }
        else LeagueScores.Add("Nothing drawn yet");
        var rec = s.MyRecord;
        Summary = $"{SeasonRecord(s, rec)} · {name}: {w}-{l}";
        Refreshed?.Invoke();
    }

    /// <summary>Run 72: the form strip's boxes (the last ten results, oldest first) and its line:
    /// "Last 10: 7-3 · won 3 in a row". Empty with no game played.</summary>
    public static (string text, List<FormBox> boxes) FormLine(IReadOnlyList<MyGame> played)
    {
        var all = played.OrderBy(g => g.Date).ToList();
        var last = all.TakeLast(10).ToList();
        if (last.Count == 0) return ("", new());
        var boxes = last.Select(g => new FormBox { Letter = g.Won ? "W" : "L",
            Tip = $"{g.Date:MMM d} · {g.Versus(g.Opponent.FullName)} · {(g.Won ? "W" : "L")} {g.Us}-{g.Them}" }).ToList();
        int lw = last.Count(g => g.Won);
        bool won = last[^1].Won;
        int run = all.AsEnumerable().Reverse().TakeWhile(g => g.Won == won).Count();   // H824 (run 548): the whole season's run, not the ten boxes'
        string streak = run >= 2 ? $"{(won ? "won" : "lost")} {run} in a row" : won ? "won the last one" : "lost the last one";
        return ($"Last {last.Count}: {lw}-{last.Count - lw} · {streak}", boxes);
    }
}

public sealed class BoxLineRow
{
    public required PlayerLine Line { get; init; }
    /// <summary>Run 342: the name is a link to his profile card.</summary>
    public Hardwood.Core.Model.Player Player => Line.Player;
    public string Name => Line.Player.Name + (Line.Started ? "" : "");
    public string Pos => Line.Player.PrimaryPosition.ToString();
    public string Min => Line.Minutes.ToString("0.0");
    public int Pts => Line.Points;
    public string FG => $"{Line.FGM}-{Line.FGA}";
    public string TP => $"{Line.ThreePM}-{Line.ThreePA}";
    public string FT => $"{Line.FTM}-{Line.FTA}";
    public int Reb => Line.Rebounds;
    public int Ast => Line.Assists;
    public int Stl => Line.Steals;
    public int Blk => Line.Blocks;
    public int Tov => Line.Turnovers;
    public int PF => Line.Fouls;
    public string PM => Line.PlusMinus.ToString("+#;-#;0");
    public bool Started => Line.Started;
}

public sealed partial class BoxScoreViewModel : PageViewModel
{
    public GameResult Result { get; }
    public override string Title => Result.Summary();
    public string Headline => Result.Summary();
    public string Periods { get; }
    public string AwayName => Result.Away.Team.FullName;
    public string HomeName => Result.Home.Team.FullName;
    public Hardwood.Core.Model.Team AwayTeam => Result.Away.Team;
    public Hardwood.Core.Model.Team HomeTeam => Result.Home.Team;
    public string AwayTotals => Totals(Result.Away);
    public string HomeTotals => Totals(Result.Home);
    public ObservableCollection<BoxLineRow> Away { get; } = new();
    public ObservableCollection<BoxLineRow> Home { get; } = new();
    public ObservableCollection<string> Log { get; } = new();
    public bool HasLog => Log.Count > 0;
    // Match day (roadmap 2): the game's shape, for games with a timeline (yours).
    public bool HasFlow => Result.Flow.Count > 0;
    public Avalonia.Media.Color FlowHome => GameFlowInfo.Colours(Result).Home;
    public Avalonia.Media.Color FlowAway => GameFlowInfo.Colours(Result).Away;
    public List<SplitRow> Splits => GameFlowInfo.Splits(Result);
    public List<string> RunLines => GameFlowInfo.RunLines(Result);
    /// <summary>Match day part 3: the commentary's recap of each period ("The 3rd quarter goes to BOS, 31-22. Parker led the way with 12").</summary>
    public List<string> PeriodRecaps => Result.PlayLog.Where(l => l.Contains(" goes to ") || l.Contains(" is even")).Select(l => l.Split("  ", 2).Last()).ToList();
    public bool HasPeriodRecaps => PeriodRecaps.Count > 0;
    public bool HasRuns => RunLines.Count > 0;
    public List<Hardwood.Desktop.Controls.Chip> FlowChips => GameFlowInfo.Chips(Result);
    // Match day part 2: the game's highlight cards and the team comparison.
    public List<Highlight> Highlights => GameHighlights.For(Result);
    public bool HasHighlights => Result.Home.Lines.Any(l => l.Seconds > 0);
    public List<TeamStatRow> TeamStats => GameFlowInfo.TeamStats(Result);
    public int[] AwayZoneAttempts => Sum(Result.Away, l => l.ZoneAttempts);
    public int[] AwayZoneMakes => Sum(Result.Away, l => l.ZoneMakes);
    public int[] HomeZoneAttempts => Sum(Result.Home, l => l.ZoneAttempts);
    public int[] HomeZoneMakes => Sum(Result.Home, l => l.ZoneMakes);
    private static int[] Sum(TeamBox b, Func<PlayerLine, int[]> f)
    {
        var r = new int[5];
        foreach (var l in b.Lines) { var z = f(l); for (int i = 0; i < 5; i++) r[i] += z[i]; }
        return r;
    }

    public BoxScoreViewModel(MainViewModel shell, GameResult result) : base(shell)
    {
        Result = result;
        Periods = $"{result.Away.Team.Abbreviation}  {string.Join("  ", result.Away.PointsByPeriod)}  |  {result.Away.Points}\n{result.Home.Team.Abbreviation}  {string.Join("  ", result.Home.PointsByPeriod)}  |  {result.Home.Points}";
        foreach (var l in result.Away.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Started).ThenByDescending(l => l.Seconds)) Away.Add(new BoxLineRow { Line = l });
        foreach (var l in result.Home.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Started).ThenByDescending(l => l.Seconds)) Home.Add(new BoxLineRow { Line = l });
        foreach (var line in result.PlayLog) Log.Add(line);
        BuildAsDrawn();
    }

    /// <summary>Roadmap 1: the game's leaders (points, rebounds, assists) as cards under the score.</summary>
    public List<Hardwood.Desktop.Controls.Chip> Leaders
    {
        get
        {
            var all = Result.Away.Lines.Select(l => (l, t: Result.Away.Team)).Concat(Result.Home.Lines.Select(l => (l, t: Result.Home.Team)))
                .Where(x => x.l.Seconds > 0).ToList();
            var chips = new List<Hardwood.Desktop.Controls.Chip>();
            if (all.Count == 0) return chips;
            void Add(string label, Func<PlayerLine, int> stat, string unit)
            {
                var top = all.OrderByDescending(x => stat(x.l)).ThenByDescending(x => x.l.Points).First();
                chips.Add(new(label, $"{stat(top.l)} {unit}", $"{top.l.Player.Name} ({top.t.Abbreviation})", "team"));
            }
            Add("Top scorer", l => l.Points, "pts");
            Add("Rebounds", l => l.Rebounds, "reb");
            Add("Assists", l => l.Assists, "ast");
            var plus = all.OrderByDescending(x => x.l.PlusMinus).First();
            chips.Add(new("Best +/-", plus.l.PlusMinus.ToString("+#;-#;0"), $"{plus.l.Player.Name} ({plus.t.Abbreviation})", "info"));
            return chips;
        }
    }

    public List<Hardwood.Desktop.Controls.Chip> AwayChips => TeamChips(Result.Away, Result.Home);
    public List<Hardwood.Desktop.Controls.Chip> HomeChips => TeamChips(Result.Home, Result.Away);
    public Avalonia.Media.Color AwayAccent => ThemeService.AccentFor(Result.Away.Team);
    public Avalonia.Media.Color HomeAccent => ThemeService.AccentFor(Result.Home.Team);

    /// <summary>A team's shooting, boards, assists and turnovers as chips; green where it beat the other side.</summary>
    public static List<Hardwood.Desktop.Controls.Chip> TeamChips(TeamBox b, TeamBox o)
    {
        static double Pct(int m, int a) => a > 0 ? 100.0 * m / a : 0;
        static string Edge(double mine, double theirs, bool lowerIsBetter = false) =>
            Math.Abs(mine - theirs) < 1e-9 ? "" : (mine > theirs) != lowerIsBetter ? "good" : "";
        return new List<Hardwood.Desktop.Controls.Chip>
        {
            new("FG", $"{Pct(b.FGM, b.FGA):0.0}%", $"{b.FGM}-{b.FGA}", Edge(Pct(b.FGM, b.FGA), Pct(o.FGM, o.FGA))),
            new("3PT", $"{Pct(b.ThreePM, b.ThreePA):0.0}%", $"{b.ThreePM}-{b.ThreePA}", Edge(Pct(b.ThreePM, b.ThreePA), Pct(o.ThreePM, o.ThreePA))),
            new("FT", $"{b.FTM}-{b.FTA}", $"{Pct(b.FTM, b.FTA):0}%", Edge(b.FTM, o.FTM)),
            new("Rebounds", (b.OReb + b.DReb).ToString(), $"{b.OReb} offensive", Edge(b.OReb + b.DReb, o.OReb + o.DReb)),
            new("Assists", b.Assists.ToString(), $"{b.Steals} stl · {b.Blocks} blk", Edge(b.Assists, o.Assists)),
            new("Turnovers", b.Turnovers.ToString(), $"{b.Possessions} possessions", Edge(b.Turnovers, o.Turnovers, lowerIsBetter: true)),
        };
    }

    private static string Totals(TeamBox b) => $"FG {b.FGM}-{b.FGA} ({(b.FGA > 0 ? 100.0 * b.FGM / b.FGA : 0):F1}%) · 3P {b.ThreePM}-{b.ThreePA} · FT {b.FTM}-{b.FTA} · Reb {b.OReb + b.DReb} ({b.OReb} off) · Ast {b.Assists} · Stl {b.Steals} · Blk {b.Blocks} · TO {b.Turnovers} · Poss {b.Possessions}";

    [RelayCommand] public void Back() => Shell.GoBack();
    public override void Refresh() { }
}
