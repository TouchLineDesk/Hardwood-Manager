using Avalonia.Data.Converters;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 360: a box of the seed ladder.</summary>
public sealed record SeedBox(int Seed, string Tag, IBrush Bg, IBrush Border, IBrush Fg, string Tip);

/// <summary>Run 360: a "win 3 of 4" row.</summary>
public sealed record MarchRow(string If, string Then, string Tag, IBrush Bg, IBrush Fg);

/// <summary>Run 360: a bubble team's chip.</summary>
public sealed record BubbleChip(Team Team, string Name, string Record, string Tip, IBrush Border);
public sealed record BubbleGroup(string Label, IBrush Fg, IReadOnlyList<BubbleChip> Teams);

/// <summary>Run 360: one side of a game in the drawn region bracket.</summary>
public sealed record RegionSide(Team? Team, string Seed, string Name, string Score, IBrush Fg, IBrush Bg, FontWeight Weight, string Tip)
{
    public bool HasTeam => Team != null;
    /// <summary>The narrow bracket: a school's code, or (still to be decided) the schools it can be.</summary>
    public string Short => Team?.Abbreviation ?? "";
    public string Open => Team == null ? Name : "";
}
public sealed record RegionGame(RegionSide A, RegionSide B, string Tag, IBrush Border)
{
    public bool HasTag => Tag.Length > 0;
}
public sealed record RegionRound(string Label, IReadOnlyList<RegionGame> Games);
public sealed record FinalFourLine(string Region, string Text, IBrush Fg, IBrush Border);
public sealed record MarchNote(string Tag, string Text, IBrush Bg, IBrush Fg);

/// <summary>
/// Run 360 (queue item 9 of `danny-build-the-mockups-first-dec5`; the approved mock-up `danny-march-mockup-dec5`,
/// https://claude.ai/artifact/A6X5mtN5BQv5LM4M9eY7tc 'March Madness'): the March Madness tab as drawn. Until Selection Sunday a
/// college coach gets Bracketology (his tiles, the seed ladder, what the games left would do, the bubble); then the next game's
/// banner, a region's bracket as cards, the Final Four, the upsets and what the run is worth. The projections come from
/// <see cref="CollegeWorld.MarchScenarios"/> and <see cref="CollegeWorld.ProjectionsOn"/>.
/// </summary>
public sealed partial class CollegeViewModel
{
    private static IBrush Hex(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush MarchBase = Hex("#1D222C"), MarchLine = Hex("#262C38"), MineFill = Hex("#2A2414"), GoodFill = Hex("#1E3A2A"),
        WarnFill = Hex("#3A2E14"), BadFill = Hex("#3A1F1F"), PlainInk = Hex("#C8CDD6"), LostInk = Hex("#7D8696");

    /// <summary>"yours" on a region's tab.</summary>
    public static readonly IMultiValueConverter SameText = new FuncMultiValueConverter<string?, bool>(v => v.ToList() is [{ Length: > 0 } a, var b] && a == b);

    [ObservableProperty] private bool _marchCoach;
    [ObservableProperty] private CompetitionBrand? _marchBrand;
    [ObservableProperty] private string _marchTitle = "";
    [ObservableProperty] private string _marchHeadline = "";
    [ObservableProperty] private IBrush _marchHeadlineBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private bool _showMyOlogy;
    [ObservableProperty] private IReadOnlyList<RecruitTile> _marchTiles = Array.Empty<RecruitTile>();
    [ObservableProperty] private IReadOnlyList<SeedBox> _seedLadder = Array.Empty<SeedBox>();
    [ObservableProperty] private string _seedTrend = "";
    [ObservableProperty] private IBrush _seedTrendBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _movesTitle = "";
    [ObservableProperty] private string _movesNote = "";
    [ObservableProperty] private IReadOnlyList<MarchRow> _marchRows = Array.Empty<MarchRow>();
    [ObservableProperty] private IReadOnlyList<BubbleGroup> _bubbleWatch = Array.Empty<BubbleGroup>();
    /// <summary>The whole projected field under a coach's own Bracketology (a pro career always shows it).</summary>
    [ObservableProperty] private bool _fieldOpen;
    /// <summary>H1083 (bug run B15): a college coach has his own Bracketology instead of the note, but before the first game there is none, and the
    /// page was a title over nothing: then the note says when it starts.</summary>
    public bool ShowBracketNote => !MarchCoach || !FieldPicked && !HasBracketology;
    public bool ShowProjectedField => HasBracketology && (!ShowMyOlogy || FieldOpen);
    public string FieldToggleText => FieldOpen ? "Hide the projected field" : "Show the projected field: all 68 teams";
    partial void OnFieldOpenChanged(bool value) { OnPropertyChanged(nameof(ShowProjectedField)); OnPropertyChanged(nameof(FieldToggleText)); }
    partial void OnShowMyOlogyChanged(bool value) => OnPropertyChanged(nameof(ShowProjectedField));
    [RelayCommand] private void ToggleField() => FieldOpen = !FieldOpen;

    [ObservableProperty] private bool _hasMarchNext;
    [ObservableProperty] private string _marchNextRound = "";
    [ObservableProperty] private string _marchNextTeams = "";
    [ObservableProperty] private string _marchNextWhen = "";
    [ObservableProperty] private string _marchNextChance = "";
    [ObservableProperty] private IBrush _marchNextChanceBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private bool _canOpenPreGame;
    [ObservableProperty] private string _preGameReason = "";
    [RelayCommand] private void GoToPreGame() { if (Shell.CanOpenPreGame) Shell.ContinueCommand.Execute(null); }   // Continue, so a waiting question still holds it

    [ObservableProperty] private bool _showRegion;
    [ObservableProperty] private string _myRegionName = "";
    [ObservableProperty] private IReadOnlyList<RegionRound> _regionRounds = Array.Empty<RegionRound>();
    [ObservableProperty] private string _finalFourTitle = "";
    [ObservableProperty] private IReadOnlyList<FinalFourLine> _finalFourLines = Array.Empty<FinalFourLine>();
    [ObservableProperty] private IReadOnlyList<MarchNote> _marchUpsets = Array.Empty<MarchNote>();
    [ObservableProperty] private bool _hasWorth;
    [ObservableProperty] private string _worthNow = "";
    [ObservableProperty] private IBrush _worthNowBrush = SquadHeaderModel.Muted;
    [ObservableProperty] private string _worthNext = "";
    /// <summary>The chips over the whole field, the weekend and the reveal (a region's page shows the same in its side column).</summary>
    public bool ShowMadnessChips => FieldPicked && !ShowRegion;
    partial void OnShowRegionChanged(bool value) => OnPropertyChanged(nameof(ShowMadnessChips));
    partial void OnFieldPickedChanged(bool value) => OnPropertyChanged(nameof(ShowMadnessChips));

    private (CollegeSeason Season, int Played, DateOnly Day, int Me)? _ologyKey;
    private List<MarchSpot> _trend = new();
    private List<MarchScenario> _scenarios = new();

    private static string Places(int n) => $"{n} place{(n == 1 ? "" : "s")}";

    private void FillMarch(CollegeWorld c)
    {
        var s = c.Season;
        MarchCoach = Session.Employed && Session.InCollege;
        MarchBrand = CompetitionBrand.CollegeEvent(CollegeWorld.Madness, s.Year + 1);
        MarchTitle = !s.Selected ? "Bracketology" : ShowSelection ? "Selection Sunday" : ShowFinalFour ? "The Final Four" : "The bracket";
        int region = s.Selected ? MadnessBracket.Regions.ToList().IndexOf(BracketView) : -1;
        ShowMyOlogy = MarchCoach && HasBracketology;
        OnPropertyChanged(nameof(ShowBracketNote));
        ShowRegion = region >= 0;
        HasMarchNext = false; HasWorth = false; MarchHeadline = ""; MyRegionName = "";
        if (ShowMyOlogy) FillMyOlogy(c, Session.HumanTeam.Id);
        if (s.Selected && MarchCoach && !ShowSelection) FillMyMarch(c, Session.HumanTeam.Id);   // the reveal keeps its secret
        if (ShowRegion) FillRegion(c, region);
    }

    // ---- Bracketology ----

    private void FillMyOlogy(CollegeWorld c, int me)
    {
        var s = c.Season; var today = Session.Today;
        var p = c.Bracketology();
        var key = (s, s.Games.Count(g => g.Played), today, me);
        if (_ologyKey != key)
        {
            _ologyKey = key;
            // The trend starts in December: before that a projection is mostly last season.
            var days = Enumerable.Range(1, 4).Select(w => today.AddDays(-7 * w)).Where(d => d >= new DateOnly(s.Year, 12, 1)).ToList();
            _trend = c.ProjectionsOn(days).Select(x => PastSpot(x, me)).Reverse().ToList();
            _scenarios = c.MarchScenarios(me);
        }
        var now = c.SpotIn(p, me);
        var conf = c.Active.First(x => x.Key == c.ConferenceOf[me]);
        var (w, l) = c.Record(me); var (cw, cl) = c.ConferenceRecord(me);
        int place = c.ConferenceTable(conf.Key).FindIndex(r => r.TeamId == me) + 1;
        bool alive = TitleStillOpen(c, conf, me);
        IBrush tone = now.Standing switch { MarchStanding.Out => SquadHeaderModel.SoftRed, MarchStanding.LastFour or MarchStanding.TitleOnly => SquadHeaderModel.SoftAmber, _ => SquadHeaderModel.SoftGreen };
        IBrush edge = now.Standing switch { MarchStanding.Out => SquadHeaderModel.Red, MarchStanding.LastFour or MarchStanding.TitleOnly => SquadHeaderModel.Amber, _ => SquadHeaderModel.Green };
        MarchHeadlineBrush = tone;
        MarchHeadline = now.Standing switch
        {
            MarchStanding.Won => $"You're in: {conf.Short} champions, a No. {now.Seed} seed today.",
            MarchStanding.Safe => $"Safely in the field as a {now.Seed} seed today.",
            MarchStanding.In => $"In the field as a {now.Seed} seed today: keep winning to stay off the bubble.",
            MarchStanding.LastFour => "On the bubble: one of the last four in today.",
            MarchStanding.TitleOnly => $"In as the projected {conf.Short} champions: without the title you're out.",
            _ => -now.Cushion <= 8 ? $"On the wrong side of the bubble: {Places(-now.Cushion)} short today." + (alive ? "" : " It's in the committee's hands.")
                 : alive ? $"Out of the field today: the {conf.Short} tournament is the way in." : "Out of the field today.",
        };
        var last = Session.MyGames().Where(g => g.Played).TakeLast(10).ToList();
        int won = last.Count(g => g.Won), streak = last.Count == 0 ? 0 : last.AsEnumerable().Reverse().TakeWhile(g => g.Won == last[^1].Won).Count();
        string moved = _trend.Count == 0 ? "" : _trend[0] is var then && then.Seed == now.Seed ? now.In ? $" · the same {Ago(_trend.Count)}" : $" · out {Ago(_trend.Count)} too"
            : !then.In ? $" · out {Ago(_trend.Count)}" : !now.In ? $" · a {then.Seed} seed {Ago(_trend.Count)}" : $" · {(now.Seed < then.Seed ? "up" : "down")} from {then.Seed} {Ago(_trend.Count)}";
        MarchTiles = new List<RecruitTile>
        {
            new("PROJECTED SEED", now.In ? $"No. {now.Seed}" : "Out", tone, (now.In ? "In the field" : "Not in the field") + moved, edge, "Your seed if the field were picked today"),
            new("RECORD", $"{w}-{l}", PlainInk, cw + cl == 0 ? $"{conf.Short} play hasn't started" : $"{cw}-{cl} in the {conf.Short} · {GameCalls.Ordinal(place)}", SquadHeaderModel.Line, "Every game this season, and your conference place"),
            new("SELECTION RATING", $"No. {c.NetRank(me)}", PlainInk, "The committee's order for at-large bids", SquadHeaderModel.Line, $"{c.Quads(me).Line}: your record by how hard each game was (Q1 the hardest)"),
            new("LAST 10", last.Count == 0 ? "-" : $"{won}-{last.Count - won}", won * 2 > last.Count ? SquadHeaderModel.SoftGreen : won * 2 < last.Count ? SquadHeaderModel.SoftRed : PlainInk,
                streak == 0 ? "" : $"{(last[^1].Won ? "Won" : "Lost")} {(streak == last.Count && streak == 10 ? "all 10" : streak == 1 ? "the last one" : $"{streak} straight")}",
                won * 2 > last.Count ? SquadHeaderModel.Green : won * 2 < last.Count ? SquadHeaderModel.Red : SquadHeaderModel.Line, "Your last ten games"),
            now.Standing is MarchStanding.Won or MarchStanding.TitleOnly
                ? new("CUSHION", now.Standing == MarchStanding.Won ? "Not needed" : "None", tone, now.Standing == MarchStanding.Won ? "The automatic bid is yours" : "Only the automatic bid gets you in", edge, "At-large teams in the field rated below you")
                : new(now.In ? "CUSHION" : "PLACES SHORT", Places(Math.Abs(now.Cushion)), tone == SquadHeaderModel.SoftGreen && now.Standing == MarchStanding.In ? SquadHeaderModel.SoftAmber : tone,
                    now.In ? "Above the last team in" : "To climb to get in", now.Standing == MarchStanding.In ? SquadHeaderModel.Amber : edge, $"At-large teams between you and the line ({CollegeWorld.SafeCushion} or more reads as safe)"),
        };
        SeedLadder = Enumerable.Range(1, 16).Select(n =>
        {
            var line = p.Field.Where(i => p.Seeds[i] == n).ToList();
            bool mine = now.Seed == n, bubble = line.Any(p.LastFourIn.Contains), auto = !bubble && line.All(p.AutoBids.ContainsKey) && n >= 9;
            return new SeedBox(n, mine ? "YOU" : bubble ? "BUBBLE" : auto ? "AUTO" : "", mine ? MineFill : MarchBase, mine ? SquadHeaderModel.Gold : MarchLine,
                mine || bubble ? SquadHeaderModel.SoftAmber : auto ? SquadHeaderModel.Muted : SquadHeaderModel.SoftGreen,
                $"No. {n} seeds today: " + string.Join(", ", line.Select(i => c.Program(i)?.City)) + (auto ? ". Automatic bids only" : bubble ? ". The last four in play here" : ""));
        }).ToList();
        SeedTrend = _trend.Count == 0 ? "" : string.Join(" → ", _trend.Append(now).Select(x => x.In ? x.Seed.ToString() : "out"));
        SeedTrendBrush = _trend.Count == 0 || _trend[0].Seed == now.Seed ? PlainInk : now.In && (!_trend[0].In || now.Seed < _trend[0].Seed) ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftRed;

        int left = c.RegularGamesLeft(me).Count;
        bool drawn = s.Games.Any(g => g.Event == $"{conf.Short} tournament");
        MovesTitle = left > 0 ? $"WHAT MOVES YOU FROM HERE · {left} GAME{(left == 1 ? "" : "S")} LEFT + THE {conf.Short.ToUpperInvariant()} TOURNAMENT" : $"WHAT MOVES YOU FROM HERE · THE {conf.Short.ToUpperInvariant()} TOURNAMENT";
        var rows = _scenarios.Select(x => ScenarioRow(x, conf.Short)).ToList();
        if (left == 0)
        {
            if (now.Standing != MarchStanding.Won && alive) rows.Add(new("Win the title", "The automatic bid: in whatever happens", "IN", GoodFill, SquadHeaderModel.SoftGreen));
            string rest = alive ? "Don't win it" : "As it stands";
            rows.Add(now.Standing switch
            {
                MarchStanding.Won => new("Title won", $"In: a No. {now.Seed} seed today", "IN", GoodFill, SquadHeaderModel.SoftGreen),
                MarchStanding.Out or MarchStanding.TitleOnly => new(rest, "Out: the committee wouldn't pick you today", alive ? "AT RISK" : "OUT", BadFill, SquadHeaderModel.SoftRed),
                _ => ScenarioRow(new(0, 0, now, now), conf.Short) with { If = rest },
            });
        }
        MarchRows = rows;
        MovesNote = !alive && now.Standing != MarchStanding.Won ? "Your conference tournament is over: the committee decides by the selection rating."
            : now.Standing == MarchStanding.Won ? "" : drawn ? $"The committee picks by the selection rating and the automatic bids: win the {conf.Short} tournament and you're in whatever happens."
            : $"The committee picks by the selection rating and the automatic bids. {(c.TournamentPlaces(conf.Key) >= c.InConference(conf.Key).Count() ? $"All {c.TournamentPlaces(conf.Key)}" : $"The top {c.TournamentPlaces(conf.Key)}")} play the {conf.Short} tournament: win it and you're in whatever happens.";
        BubbleChip Chip(int id) => new(c.Program(id)!, c.Program(id)!.City, c.Record(id) is var (bw, bl) ? $"{bw}-{bl}" : "", c.Resume(id), id == me ? SquadHeaderModel.Gold : MarchLine);
        BubbleWatch = new List<BubbleGroup>
        {
            new("LAST FOUR IN", SquadHeaderModel.SoftAmber, p.LastFourIn.Select(Chip).ToList()),
            new("FIRST FOUR OUT", SquadHeaderModel.SoftRed, p.FirstFourOut.Select(Chip).ToList()),
        };
    }

    private static string Ago(int weeks) => weeks == 4 ? "a month ago" : weeks == 1 ? "a week ago" : $"{weeks} weeks ago";

    /// <summary>An earlier week needs only the seed (its ratings are gone by the time the page reads it).</summary>
    private static MarchSpot PastSpot(BracketProjection p, int id) => p.Seeds.TryGetValue(id, out var seed) ? new(MarchStanding.In, seed, 0) : new(MarchStanding.Out, 0, 0);

    /// <summary>Whether the program can still win its conference tournament.</summary>
    private static bool TitleStillOpen(CollegeWorld c, ConferenceInfo conf, int me)
    {
        string ev = $"{conf.Short} tournament";
        if (c.Season.EventWinners.ContainsKey(ev)) return false;
        var games = c.Season.Games.Where(g => g.Event == ev).ToList();
        if (games.Count == 0) return c.RegularGamesLeft(me).Count > 0 || c.ConferenceTable(conf.Key).FindIndex(r => r.TeamId == me) < c.TournamentPlaces(conf.Key);
        var mine = games.Where(g => g.HomeId == me || g.AwayId == me).ToList();
        // H382 (run 468): a top seed with a first-round bye has no game yet and is still alive.
        bool bye = c.WaitingOnBye(ev, me);
        return (mine.Count > 0 || bye) && mine.All(g => !g.Played || g.WinnerId == me);
    }

    /// <summary>A scenario in words: the seeds it runs to, and the tag of its worse end.</summary>
    public static MarchRow ScenarioRow(MarchScenario x, string conf)
    {
        string what = x.Of == 1 ? x.Wins == 1 ? "Win it" : "Lose it"
            : x.Wins == x.Of ? x.Of == 2 ? "Win both" : $"Win all {x.Of}" : x.Wins == 0 ? x.Of == 2 ? "Lose both" : $"Lose all {x.Of}"
            : x.Wins * 2 == x.Of ? $"Split {x.Wins}-{x.Wins}" : x.Wins * 2 > x.Of ? $"Win {x.Wins} of {x.Of}" : $"Lose {x.Of - x.Wins} of {x.Of}";
        MarchSpot a = x.Best, b = x.Worst;
        string seeds = a.Seed == b.Seed ? $"{a.Seed} seed" : Math.Abs(a.Seed - b.Seed) == 1 ? $"{Math.Min(a.Seed, b.Seed)} or {Math.Max(a.Seed, b.Seed)} seed" : $"{Math.Min(a.Seed, b.Seed)} to {Math.Max(a.Seed, b.Seed)} seed";
        string An(string n) => (n.StartsWith('8') || n.StartsWith("11") ? "An " : "A ") + n;
        string unless = b.InTournament ? $"unless you win the {conf} tournament" : $"and outside the {conf} tournament's field";
        return !a.In ? new(what, (-b.Cushion is >= 1 and <= 4 ? "First four out " : "Out ") + unless, "AT RISK", BadFill, SquadHeaderModel.SoftRed)
            : !b.In ? new(what, a.Standing == MarchStanding.TitleOnly ? $"Out {unless}" : $"{An($"{a.Seed} seed")} at best, or just out", a.Standing == MarchStanding.TitleOnly ? "AT RISK" : "BUBBLE",
                a.Standing == MarchStanding.TitleOnly ? BadFill : WarnFill, a.Standing == MarchStanding.TitleOnly ? SquadHeaderModel.SoftRed : SquadHeaderModel.SoftAmber)
            : a.Standing == MarchStanding.TitleOnly || b.Standing == MarchStanding.TitleOnly ? new(what, a.Standing == b.Standing ? $"{An(seeds)}, if you win the {conf} tournament" : $"{An(seeds)}, but you may need to win the {conf} tournament", "TITLE ONLY", WarnFill, SquadHeaderModel.SoftAmber)
            : b.Standing == MarchStanding.LastFour ? new(what, a.Standing == MarchStanding.LastFour ? "Last four in: a First Four game in Dayton" : $"{An($"{a.Seed} seed")} at best, or the First Four in Dayton", "BUBBLE", WarnFill, SquadHeaderModel.SoftAmber)
            : new(what, An(seeds), b.Standing == MarchStanding.Safe ? "SAFE" : "IN", GoodFill, SquadHeaderModel.SoftGreen);
    }

    // ---- The bracket ----

    private void FillMyMarch(CollegeWorld c, int me)
    {
        var s = c.Season;
        if (!s.Seeds.TryGetValue(me, out var seed))
        {
            MarchHeadlineBrush = SquadHeaderModel.SoftRed;
            MarchHeadline = "Left out this year." + (c.InNit(me) ? $" No. {c.NitSeedOf(me)} seed in the NIT." : "");
            return;
        }
        int region = c.RegionOf(me), wins = s.Games.Count(g => g.Event == CollegeWorld.Madness && g.Round >= 1 && g.WinnerId == me);
        MyRegionName = region >= 0 ? MadnessBracket.Regions[region] : "";
        bool playIn = s.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 0 && (g.HomeId == me || g.AwayId == me));
        bool lost = s.Games.Any(g => g.Event == CollegeWorld.Madness && g.Played && (g.HomeId == me || g.AwayId == me) && g.WinnerId != me);
        // The round you're in now: you've won your way to it (0 = still in the First Four).
        bool firstFour = playIn && !s.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 0 && g.WinnerId == me);
        int round = firstFour ? 0 : Math.Min(wins + 1, 7);
        string[] away = { "", "Four wins from the Final Four.", "Three wins from the Final Four.", "Two wins from the Final Four.", "One win from the Final Four.", "Two wins from the title.", "One win from the title." };
        MarchHeadlineBrush = s.ChampionId == me || !lost ? SquadHeaderModel.SoftGreen : SquadHeaderModel.SoftAmber;
        MarchHeadline = s.ChampionId == me ? "National champions!" : lost ? round == 6 ? "Runners-up: beaten in the final." : $"Out in the {CollegeWorld.RoundName(round)}."
            : round == 0 ? "In the First Four: win to reach the Round of 64." : $"{(round >= 3 ? CollegeWorld.RoundName(round) + "!" : $"A No. {seed} seed in the {MyRegionName}.")} {away[round]}";

        var next = Session.NextClubGame;
        if (!lost && s.ChampionId == null && next is { } n && n.Competition == CollegeWorld.Madness)
        {
            HasMarchNext = true;
            MarchNextRound = (CollegeWorld.RoundName(round) + (round <= 4 ? $" · {MyRegionName} region" : "")).ToUpperInvariant();
            MarchNextTeams = $"({seed}) {Session.HumanTeam.City} vs ({s.Seeds.GetValueOrDefault(n.Opponent.Id)}) {n.Opponent.City}";
            MarchNextWhen = string.Join(" · ", new[] { n.Date == Session.Today ? "Today" : n.Date.ToString("ddd, MMM d"), round >= 5 ? MadnessBracket.FinalFourHost(s.Year + 1).Split(',')[0] : "Neutral court", Session.BroadcastFor(n).Outlet.Name });
            double chance = HomeViewModel.WinChance(Session, n);
            MarchNextChance = $"{Math.Clamp(chance, 0.01, 0.99) * 100:0}%";
            MarchNextChanceBrush = chance >= 0.55 ? SquadHeaderModel.SoftGreen : chance >= 0.35 ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftRed;
            CanOpenPreGame = Shell.CanOpenPreGame;
            PreGameReason = CanOpenPreGame ? "" : n.Date != Session.Today ? $"Opens on game day, {n.Date:ddd MMM d}" : "Turn on Watch games to open it";
        }

        // What the run is worth, from the rules the summer reads: the AD's goal, prestige's mark (1.5 a win, 4 the title) and the boosters' mood.
        // A coach hired after the season has next season's goal, and that run wasn't his.
        HasWorth = !Session.HiredAfterSeason();
        if (!HasWorth) return;
        var e = Session.Job.Current;
        string Goal(int reached)
        {
            if (e == null) return "";
            // The review's own judgement, so beating your seed counts here too.
            var ctx = Session.ContextOf(Session.HumanTeam); var rec = Session.MyBoardRecord;
            if (Board.GoalMet(e, ctx) is { } verdict) return verdict ? "AD goal met" : $"AD goal missed ({Board.GoalText(e, ctx).TrimEnd('.')})";
            double step = Board.Judge(e, ctx, Board.Achieved(reached), rec.Wins, rec.Losses, seed: seed, madnessRound: reached, marchWins: Math.Max(c.MadnessWins(me), reached - 1)).Steps;
            return step >= 0.5 ? "AD goal beaten" : step >= 0 ? "AD goal met" 
                : $"AD goal {(lost ? "missed" : "not met yet")} ({Board.GoalText(e, Session.ContextOf(Session.HumanTeam)).TrimEnd('.')})";
        }
        int boosters = 3 + 2 * wins + (s.ChampionId == me ? 5 : 0);
        string stage = s.ChampionId == me ? "Champions" : CollegeWorld.RoundName(round);
        WorthNow = string.Join(" · ", new[] { $"{stage}: {Goal(round)}", $"prestige on course for {CollegeWorld.PrestigeLetter(c.PrestigeMove(me).After)}", $"boosters +{boosters}" });
        WorthNowBrush = Goal(round).EndsWith(')') ? lost ? SquadHeaderModel.SoftRed : SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftGreen;
        WorthNext = lost || s.ChampionId != null ? "" : round == 0 ? "Win and you're in the Round of 64."
            : $"Win {(round == 6 ? "the title" : $"to reach the {CollegeWorld.RoundName(round + 1)}")}: {Goal(round + 1)} · season mark +{(round == 6 ? 5.5 : 1.5):0.0}, which recruits read as prestige · boosters +{(round == 6 ? 7 : 2)}";
    }

    private void FillRegion(CollegeWorld c, int region)
    {
        var s = c.Season; int? me = MarchCoach ? Session.HumanTeam.Id : null;
        var boxes = MadnessBracket.Boxes(s);
        if (boxes.Count == 0) { ShowRegion = false; return; }
        var field = MadnessBracket.RegionField(s, region);
        RegionSide Side(BracketBox b, bool top)
        {
            int? id = top ? b.TeamA : b.TeamB; int seed = top ? b.SeedA : b.SeedB; int? score = top ? b.ScoreA : b.ScoreB;
            if (id is not { } x || c.Program(x) is not { } t)
            {
                // Who it will be: the First Four's two teams, or the winner of the game before.
                string text = "";
                if (b.Round == 1) { var pair = field[b.Slot % 8]; var line = top ? pair.Top : pair.Bottom; text = string.Join(" / ", line.Teams.Select(i => c.Program(i)?.Abbreviation)); return new(null, line.Seed.ToString(), text, "", SquadHeaderModel.Muted, Brushes.Transparent, FontWeight.SemiBold, "The winner of a First Four game"); }
                var from = boxes.First(y => y.Round == b.Round - 1 && y.Slot == b.Slot * 2 + (top ? 0 : 1));
                text = from.TeamA is { } f1 && from.TeamB is { } f2 ? $"{c.Program(f1)?.Abbreviation} / {c.Program(f2)?.Abbreviation}" : "";
                return new(null, "", text, "", SquadHeaderModel.Muted, Brushes.Transparent, FontWeight.SemiBold, text.Length == 0 ? "To be decided" : $"The winner of {c.Program(from.TeamA!.Value)?.City} and {c.Program(from.TeamB!.Value)?.City}");
            }
            bool mine = x == me, out_ = b.Played && b.Winner != x;
            return new(t, seed.ToString(), t.City, score?.ToString() ?? "", out_ ? LostInk : mine ? SquadHeaderModel.SoftAmber : SquadHeaderModel.Ink, mine ? MineFill : Brushes.Transparent,
                mine || b.Winner == x ? FontWeight.ExtraBold : FontWeight.SemiBold, c.Record(x) is var (w, l) ? $"{t.FullName}, {w}-{l}" : t.FullName);
        }
        string Tag(BracketBox b) => b.Winner is not { } w ? "" : CollegeWorld.IsCinderella(s.Seeds.GetValueOrDefault(w), b.Round + 1) && b.Round >= 2 ? "CINDERELLA" : b.Upset ? "UPSET" : "";
        string[] labels = { "FIRST ROUND", "SECOND ROUND", "SWEET 16", "ELITE EIGHT" };
        RegionRounds = Enumerable.Range(1, 4).Select(r =>
        {
            var games = boxes.Where(b => b.Round == r && MadnessBracket.RegionOf(b) == region).OrderBy(b => b.Slot).ToList();
            string when = games.All(g => g.Played) ? "" : games.Where(g => g.Date != null).Select(g => g.Date!.Value).DefaultIfEmpty().Min() is var d && d != default ? $" · {d.ToString("MMM d").ToUpperInvariant()}" : "";
            return new RegionRound(labels[r - 1] + when, games.Select(b => new RegionGame(Side(b, true), Side(b, false), Tag(b), me != null && (b.TeamA == me || b.TeamB == me) ? SquadHeaderModel.Gold : MarchLine)).ToList());
        }).ToList();

        // Around the tournament.
        var dates = new[] { c.MadnessDay(5, 0), c.MadnessDay(6, 0) };
        FinalFourTitle = $"FINAL FOUR · {MadnessBracket.FinalFourHost(s.Year + 1).Split(',')[0].ToUpperInvariant()}" + (dates[0] is { } d1 && dates[1] is { } d2 ? $", {d1.ToString("MMM d").ToUpperInvariant()}-{(d1.Month == d2.Month ? d2.Day.ToString() : d2.ToString("MMM d").ToUpperInvariant())}" : "");
        var out4 = s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Played).Select(g => g.WinnerId == g.HomeId ? g.AwayId : g.HomeId).ToHashSet();
        int myRegion = me is { } m ? c.RegionOf(m) : -1;
        FinalFourLines = Enumerable.Range(0, 4).Select(r =>
        {
            var final = boxes.First(b => b.Round == 4 && b.Slot == r);
            var alive = MadnessBracket.RegionField(s, r).SelectMany(p => p.Top.Teams.Concat(p.Bottom.Teams)).Distinct().Where(i => !out4.Contains(i)).OrderBy(i => s.Seeds.GetValueOrDefault(i)).ToList();
            string text = final.Winner is { } w ? $"({s.Seeds.GetValueOrDefault(w)}) {c.Program(w)?.City}" : alive.Count > 4 ? $"{alive.Count} teams alive" : string.Join(", ", alive.Select(i => c.Program(i)?.City));
            return new FinalFourLine(MadnessBracket.Regions[r].ToUpperInvariant(), text, r == myRegion ? SquadHeaderModel.SoftAmber : PlainInk, r == myRegion ? SquadHeaderModel.Gold : MarchLine);
        }).ToList();
        var notes = new List<MarchNote>();
        string Seeded(int id) => $"({s.Seeds.GetValueOrDefault(id)}) {c.Program(id)?.City}";
        var cinderellas = s.Seeds.Keys.Where(i => !out4.Contains(i)).Select(i => (Id: i, Won: boxes.Where(b => b.Winner == i).ToList())).Where(x => x.Won.Count >= 2)
            .Select(x => (x.Id, x.Won, Round: x.Won.Max(b => b.Round) + 1)).Where(x => CollegeWorld.IsCinderella(s.Seeds[x.Id], x.Round)).OrderByDescending(x => s.Seeds[x.Id]);
        foreach (var x in cinderellas.Take(2))
            notes.Add(new("CINDERELLA", $"{Seeded(x.Id)} {(x.Round > 6 ? "won it all" : $"in the {CollegeWorld.RoundName(x.Round)}")} after beating {string.Join(" and ", x.Won.OrderByDescending(b => b.Round).Take(2).Reverse().Select(b => c.Program((b.TeamA == x.Id ? b.TeamB : b.TeamA)!.Value)?.City))}", WarnFill, SquadHeaderModel.SoftAmber));
        // Your own first, then the newest and the biggest.
        foreach (var b in boxes.Where(b => b.Upset).OrderByDescending(b => me != null && (b.TeamA == me || b.TeamB == me)).ThenByDescending(b => b.Round).ThenByDescending(b => Math.Abs(b.SeedA - b.SeedB)).Take(4 - notes.Count))
        {
            int w = b.Winner!.Value, lo = (w == b.TeamA ? b.TeamB : b.TeamA)!.Value;
            notes.Add(new("UPSET", $"{Seeded(w)} {Math.Max(b.ScoreA!.Value, b.ScoreB!.Value)}, {Seeded(lo)} {Math.Min(b.ScoreA!.Value, b.ScoreB!.Value)}" + (w == me || lo == me ? ": you" : ""), MarchLine, PlainInk));
        }
        if (!boxes.Any(b => b.Upset)) notes.Add(new("UPSETS", boxes.Any(b => b.Played) ? "None yet (a seed four or more lines worse winning)" : "The games haven't started", MarchLine, PlainInk));
        var ones = s.Seeds.Where(kv => kv.Value == 1).Select(kv => kv.Key).ToList(); int up = ones.Count(i => !out4.Contains(i));
        notes.Add(new("1 SEEDS", s.ChampionId is { } champ ? s.Seeds.GetValueOrDefault(champ) == 1 ? "A 1-seed won it all" : "None of the four won it" : up == ones.Count ? "All four 1-seeds still alive" : up == 0 ? "No 1-seed left" : $"{up} of {ones.Count} 1-seeds still alive", up == ones.Count ? GoodFill : up == 0 ? BadFill : MarchLine, up == ones.Count ? SquadHeaderModel.SoftGreen : up == 0 ? SquadHeaderModel.SoftRed : PlainInk));
        MarchUpsets = notes;
    }
}
