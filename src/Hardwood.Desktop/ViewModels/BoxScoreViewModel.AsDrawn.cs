using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 352: one fixed-width cell of the box score's player table.</summary>
public sealed record BoxCell(string V, double W, IBrush Fg, FontWeight Weight);

/// <summary>Run 352: one row of the box score's player table (Danny's match-night mock-up, "Box score" artboard).</summary>
public sealed class BoxTableRow
{
    public required Player? Player { get; init; }
    public required string Name { get; init; }
    public required string Sub { get; init; }
    public required IReadOnlyList<BoxCell> Cells { get; init; }
    public string Rating { get; init; } = "";
    public IBrush RatingBg { get; init; } = Brushes.Transparent;
    public IBrush RatingFg { get; init; } = Brushes.Transparent;
    public string RatingTip { get; init; } = "";
    public IBrush Bg { get; init; } = Brushes.Transparent;
    /// <summary>The divider between the starters and the bench.</summary>
    public Avalonia.Thickness Top { get; init; }
    public bool IsTotals { get; init; }
    public bool HasPlayer => Player != null;
    public bool ShowName => Player == null;
    public bool HasRating => Rating.Length > 0;
}

/// <summary>Run 352: one tile under the final score (standings, board, injuries, next).</summary>
public sealed record BoxTile(string Label, string Value, IBrush ValueFg, string Sub, IBrush Edge, string Tip);

/// <summary>Run 352: one "+ / − / ·" line (what decided it, your calls from the bench).</summary>
public sealed record BoxStoryLine(string Icon, string Text, string Value, IBrush Fg);

/// <summary>Run 352: one team-stats comparison row, your side on the left, the better side green and the worse red.</summary>
public sealed record BoxStatRow(string Label, string Us, string Them, IBrush UsFg, IBrush ThemFg, double UsShare, double ThemShare, Color UsColor, Color ThemColor)
{
    /// <summary>H344 (bug run B8): the better number is bold as well as green, for whoever can't tell green from red. 1 yours, -1 theirs, 0 level.</summary>
    public int Lead { get; init; }
    public FontWeight UsWeight => Lead >= 0 ? FontWeight.ExtraBold : FontWeight.Normal;
    public FontWeight ThemWeight => Lead <= 0 ? FontWeight.ExtraBold : FontWeight.Normal;
}

/// <summary>Run 352: one quarter cell of the final banner's grid.</summary>
public sealed record BoxQuarterCell(string V, IBrush Fg, FontWeight Weight);

/// <summary>Run 352: one side's tab over the player table.</summary>
public sealed partial class BoxTeamTab : ObservableObject
{
    public required string Label { get; init; }
    public required TeamBox Box { get; init; }
    public required IRelayCommand Pick { get; init; }
    [ObservableProperty] private bool _selected;
    public IBrush Edge => Selected ? BoxScoreViewModel.Gold : Brushes.Transparent;
    public IBrush Fg => Selected ? BoxScoreViewModel.Ink : BoxScoreViewModel.Muted;
    partial void OnSelectedChanged(bool value) { OnPropertyChanged(nameof(Edge)); OnPropertyChanged(nameof(Fg)); }
}

/// <summary>
/// Run 352 (queue item 7, Danny's match-night mock-up, approved Dec 5 ~4:45 PM): the box score as drawn. A "Full time" bar
/// with Continue; the final score in a broadcast banner (slot line, crests, W/L and the record, the quarter grid); the player
/// of the game and, for your latest game, what it changed (standings, board, injuries, next); a fixed-width player table per
/// team with a 1–10 match rating; and on the right what decided it, the team stats and your calls from the bench. The older
/// sections (game flow, shot charts, play by play) sit under "More" at the bottom.
/// </summary>
public sealed partial class BoxScoreViewModel
{
    public static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#E2C172"));
    internal static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#E8EBF0"));
    internal static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#9AA3B2"));
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#7FDCA0"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F3A0A0"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F0C56A"));
    private static readonly IBrush Grey = new SolidColorBrush(Color.Parse("#C8CDD6"));
    private static readonly IBrush EdgeGreen = new SolidColorBrush(Color.Parse("#22C55E"));
    private static readonly IBrush EdgeRed = new SolidColorBrush(Color.Parse("#EF4444"));
    private static readonly IBrush EdgeGrey = new SolidColorBrush(Color.Parse("#3A4150"));
    private static readonly IBrush RowA = new SolidColorBrush(Color.Parse("#171B23"));
    private static readonly IBrush RowB = new SolidColorBrush(Color.Parse("#191E27"));
    private static readonly IBrush RowTotals = new SolidColorBrush(Color.Parse("#13161D"));
    private static readonly Color BarUs = Color.Parse("#1F7A4A"), BarThem = Color.Parse("#4A5060");

    /// <summary>The table's columns after PLAYER: label and width (fits 1440 without sideways scrolling).</summary>
    public static readonly IReadOnlyList<(string Label, double W)> Columns = new[]
    {
        ("MIN", 46.0), ("PTS", 46.0), ("REB", 46.0), ("AST", 46.0), ("STL", 42.0), ("BLK", 42.0), ("TO", 42.0),
        ("FG", 64.0), ("3P", 58.0), ("FT", 54.0), ("+/-", 50.0),
    };
    public IReadOnlyList<BoxCell> HeaderCells { get; } = Columns.Select(c => new BoxCell(c.Label, c.W, Muted, FontWeight.Bold)).ToList();

    private TeamBox? _mine;
    /// <summary>Your side of the game, or null when it isn't your club's (another club's box, a neutral look).</summary>
    public TeamBox? Mine => _mine;
    /// <summary>The side the page is told from: yours, or the winner's when it isn't your game.</summary>
    public TeamBox Us => _mine ?? Result.Winner;
    public TeamBox Them => Us == Result.Home ? Result.Away : Result.Home;
    /// <summary>This is your club's most recent played game, so "now" (records, standings, the board, next game) is after it.</summary>
    public bool IsLatestMine { get; private set; }
    private MyGame? _myGame;
    /// <summary>H440 (run 374): your nation's game (null for a club's, or another nation's).</summary>
    private GameSession.NationalBox? _nation;

    // ---------------------------------------------------------------- the top bar and the banner
    public string FullTime => Result.Date is { } d ? $"Full time · {d:ddd, MMM d yyyy}" : "Full time";
    /// <summary>Run 356: the banner in the look of the channel that showed it; another club's game keeps the house HSN look.</summary>
    public BroadcastLook Look { get; private set; } = HouseLook;
    internal static BroadcastLook HouseLook { get; } = new(new BroadcastPackage(BroadcastKind.National, StudioShow.NetworkName, StudioShow.Network, "#0D1B3D", "#E2C172", false,
        "", "#E2C172", "#0A1430", "#E2C172", "#0D1B3D", "#E2C172", "#0D1B3D", StudioShow.Network));
    /// <summary>The banner's slot line: the competition (college's own season reads "College basketball") and FINAL.</summary>
    public string SlotLine => $"{(_myGame == null ? CompetitionGuess() : Shell.Session is { } s && s.InCollege && _myGame.Competition == s.MyConference?.Name ? "College basketball" : _myGame.Competition).ToUpperInvariant()}{(Knockout || _nation is { Tournament: true } ? "" : " · FINAL")}";
    /// <summary>H442 (run 371): over a knockout game "FINAL" read as the round (it stays beside the score).</summary>
    private bool Knockout => _myGame is { } g && Shell.Session is { } s
        && (s.InCollege ? s.KnockoutNext(Result) != null : g.Group != ScheduleFilter.Regular && g.Stage != Hardwood.Core.World.CompetitionSeason.RegularSeason);
    /// <summary>Run 357: the competition's mark (your club's games, and your nation's).</summary>
    public CompetitionBrand? Brand { get; set; }
    public string StageLine { get; private set; } = "";
    public bool HasStage => StageLine.Length > 0;
    public string AwayAbbr => Result.Away.Team.Abbreviation;
    public string HomeAbbr => Result.Home.Team.Abbreviation;
    public string AwayScore => Result.Away.Points.ToString();
    public string HomeScore => Result.Home.Points.ToString();
    public IBrush AwayScoreFg => Result.Away == Result.Winner ? Ink : Muted;
    public IBrush HomeScoreFg => Result.Home == Result.Winner ? Ink : Muted;
    public string AwayResult => ResultLine(Result.Away);
    public string HomeResult => ResultLine(Result.Home);
    public IBrush AwayResultFg => ResultFg(Result.Away);
    public IBrush HomeResultFg => ResultFg(Result.Home);
    public string FinalWord => Result.Overtimes switch { 0 => "FINAL", 1 => "FINAL · OT", var n => $"FINAL · {n}OT" };
    public IReadOnlyList<string> QuarterHeads { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<BoxQuarterCell> AwayQuarters { get; private set; } = Array.Empty<BoxQuarterCell>();
    public IReadOnlyList<BoxQuarterCell> HomeQuarters { get; private set; } = Array.Empty<BoxQuarterCell>();

    // ---------------------------------------------------------------- the tiles
    public Player? PotgPlayer { get; private set; }
    public Team? PotgTeam { get; private set; }
    public string PotgName { get; private set; } = "";
    public string PotgLine { get; private set; } = "";
    public string PotgRating { get; private set; } = "";
    public IBrush PotgRatingFg { get; private set; } = Green;
    public bool HasPotg => PotgPlayer != null;
    public List<BoxTile> AfterTiles { get; } = new();
    public bool HasAfterTiles => AfterTiles.Count > 0;

    // ---------------------------------------------------------------- the table
    public List<BoxTeamTab> TeamTabs { get; } = new();
    [ObservableProperty] private List<BoxTableRow> _tableRows = new();

    // ---------------------------------------------------------------- the right column
    public List<BoxStoryLine> Story { get; } = new();
    public bool HasStory => Story.Count > 0;
    public List<BoxStatRow> StatRows { get; } = new();
    public string StatsUsAbbr => Us.Team.Abbreviation;
    public string StatsThemAbbr => Them.Team.Abbreviation;
    public List<BoxStoryLine> Calls { get; } = new();
    public bool HasCalls => Calls.Count > 0;
    public string CallsTip => "Your side's timeouts in this game, called by you or by your assistant. They are kept for the game just played; an older game's box score has none.";

    private void BuildAsDrawn()
    {
        var s = Shell.Session;
        var human = s?.HumanTeam;
        _mine = human == null ? null : Result.Home.Team == human ? Result.Home : Result.Away.Team == human ? Result.Away : null;
        // H440 (run 374): the nation you coach is your side too.
        _nation = s?.NationalBoxOf(Result);
        if (_nation != null)
        {
            _mine = Result.Home.Team.Abbreviation == _nation.Code ? Result.Home : Result.Away;
            StageLine = _nation.Stage;
        }
        if (GameSession.NationalPackage(Result.Home.Team, Result.Away.Team) is { } feed) { Look = new BroadcastLook(feed); Brand = CompetitionBrand.National("FIBA"); }
        if (s != null && _mine != null && _nation == null)
        {
            var mine = s.MyGames();
            _myGame = mine.FirstOrDefault(g => ReferenceEquals(g.Result, Result))
                      ?? mine.FirstOrDefault(g => g.Played && g.Date == Result.Date && g.Opponent == Them.Team);
            if (_myGame != null) { Look = new BroadcastLook(s.PackageOf(_myGame)); Brand = s.BrandFor(_myGame); }
            var lastPlayed = mine.LastOrDefault(g => g.Played);
            IsLatestMine = _myGame != null && lastPlayed != null && lastPlayed.Date == _myGame.Date && lastPlayed.Opponent == _myGame.Opponent;
            if (_myGame != null)
            {
                var same = mine.Where(g => g.Competition == _myGame.Competition && g.Group == _myGame.Group && (g.Stage == _myGame.Stage || g.Group == ScheduleFilter.Regular && !s.InCollege)).ToList();
                int n = same.FindIndex(g => g.Date == _myGame.Date && g.Opponent == _myGame.Opponent) + 1;
                bool season = _myGame.Group == ScheduleFilter.Regular || s.InCollege;
                StageLine = _myGame.Stage + (n > 0 && same.Count > 1 ? season && !(s.InCollege && _myGame.Group == ScheduleFilter.NonConference) ? $" · game {n} of {same.Count}" : $" · game {n}" : "");
                // H442 (bug run B8): a college's non-conference games are added as the brackets are drawn, so "game 1 of 9" wasn't the whole of them.
                // Bug run B10: and it left out the games of an event ("game 9" of a team that was now 9-2): every regular-season game before it counts.
                if (s.InCollege && _myGame.Group == ScheduleFilter.NonConference)
                    StageLine = $"{_myGame.Stage} · game {mine.Count(g => g.Date < _myGame.Date) + 1}";
                // H895 (run 560): "SOCON TOURNAMENT · Regular season" over a knockout game.
                if (s.InCollege && _myGame.Stage == "Regular season" && s.World.College is { } cw
                    && cw.GamesOf(s.HumanTeam.Id).FirstOrDefault(g => g.Date == _myGame.Date && g.Event != null && (g.HomeId == _myGame.Opponent.Id || g.AwayId == _myGame.Opponent.Id)) is { } eg
                    && cw.EventRound(eg) is { Length: > 0 } eventRound) StageLine = eventRound;
                if (n == 1 && same.Count == 1 && s.InNabl && s.PlayoffSeries.Any(x => x.WinsNeeded > 1 && x.Games.Contains(Result))) StageLine += " · game 1";   // H442
                if (IsLatestMine && s.KnockoutNext(Result) is { Short: "Champions" } title) StageLine = $"{title.Detail.ToUpperInvariant()} · {StageLine}";   // H458 (run 371)
                if (s.HolidayOf(_myGame) is { } day) StageLine = $"{day.Name} · {StageLine}";   // run 358: the colours come with the word
            }
        }
        BuildQuarters();
        BuildPotg();
        if (IsLatestMine && s != null) BuildAfterTiles(s);
        if (_nation is { Latest: true }) BuildNationTiles(_nation);
        foreach (var box in new[] { Us, Them })
        {
            var b = box;
            var tab = new BoxTeamTab { Label = b.Team.FullName, Box = b, Pick = new RelayCommand(() => PickTeam(b)) };
            TeamTabs.Add(tab);
        }
        PickTeam(Us);
        if (!HasLines) return;
        BuildStory();
        BuildStats();
        BuildCalls();
    }

    private string CompetitionGuess() => _nation is { } nat ? nat.Competition : Shell.Session is { } s && s.InCollege && s.World.College?.Programs.Contains(Result.Home.Team) == true ? "College basketball" : "Basketball";

    private string ResultLine(TeamBox b)
    {
        string wl = b == Result.Winner ? "W" : "L";
        // "now W-L" is the league record (in college, the overall record), so in the pros only after a regular-season game
        // (not the playoffs, a cup knockout or a game abroad).
        if (!IsLatestMine || Shell.Session is not { } s || _myGame == null || !s.InCollege && _myGame.Group != ScheduleFilter.Regular) return wl;
        var rec = RecordOf(s, b.Team);
        return rec == null ? wl : $"{wl} · now {rec.Value.W}-{rec.Value.L}";
    }

    private IBrush ResultFg(TeamBox b) => b == Result.Winner ? (_mine == null || b == _mine ? Green : Red) : Muted;

    private static (int W, int L)? RecordOf(GameSession s, Team t)
    {
        if (t == s.HumanTeam) { var r = s.MyRecord; return (r.Wins, r.Losses); }
        if (s.InCollege && s.World.College?.Programs.Contains(t) == true) { var r = s.CollegeRecord(t); return (r.Wins, r.Losses); }
        if (s.MyStandings.Has(t)) { var r = s.MyStandings[t]; return (r.Wins, r.Losses); }
        return null;
    }

    /// <summary>The quarter grid is drawn only when the periods are known (a game rebuilt from a save keeps only the score).</summary>
    public bool HasQuarters { get; private set; }
    /// <summary>A box score was kept (player lines); other clubs' games restored from a save have only the score.</summary>
    public bool HasLines => Result.Home.Lines.Any(l => l.Seconds > 0) || Result.Away.Lines.Any(l => l.Seconds > 0);
    public bool NoLines => !HasLines;

    private void BuildQuarters()
    {
        HasQuarters = Result.Flow.Count > 0 || (Result.Home.PointsByPeriod.Length > 0 && Result.Away.PointsByPeriod.Length > 0);
        if (!HasQuarters) return;
        var splits = GameFlowInfo.Splits(Result);
        QuarterHeads = splits[0].Cells.ToList();
        var a = splits[1].Cells; var h = splits[2].Cells;
        var ac = new List<BoxQuarterCell>(); var hc = new List<BoxQuarterCell>();
        for (int i = 0; i < a.Count; i++)
        {
            bool ok = int.TryParse(a[i], out int av) & int.TryParse(h[i], out int hv);
            IBrush Won(TeamBox b) => _mine == null ? Gold : b == _mine ? Green : Red;
            ac.Add(new(a[i], ok && av > hv ? Won(Result.Away) : Ink, ok && av > hv ? FontWeight.ExtraBold : FontWeight.Normal));
            hc.Add(new(h[i], ok && hv > av ? Won(Result.Home) : Ink, ok && hv > av ? FontWeight.ExtraBold : FontWeight.Normal));
        }
        AwayQuarters = ac; HomeQuarters = hc;
    }

    /// <summary>Run 352: a man's 1–10 rating for the night (<see cref="GameHighlights.MatchRating"/>).</summary>
    public static double MatchRating(PlayerLine l) => GameHighlights.MatchRating(l);

    private static (IBrush Bg, IBrush Fg) RatingColours(double r) => r >= 8 ? (new SolidColorBrush(Color.Parse("#1E3A2A")), Green)
        : r >= 7 ? (new SolidColorBrush(Color.Parse("#1B2E24")), new SolidColorBrush(Color.Parse("#A9E3BF")))
        : r >= 6 ? (new SolidColorBrush(Color.Parse("#262C38")), Grey)
        : (new SolidColorBrush(Color.Parse("#3A2E14")), Amber);

    private void BuildPotg()
    {
        if (PostgameDesk.PlayerOfTheGame(Result) is not var (box, line)) return;
        PotgPlayer = line.Player; PotgTeam = box.Team;
        PotgName = line.Player.Name;
        PotgLine = $"{line.Points} pts · {line.Rebounds} reb · {line.Assists} ast · {line.FGM} of {line.FGA}";
        double r = MatchRating(line);
        PotgRating = r.ToString("0.0");
        PotgRatingFg = RatingColours(r).Fg;
    }

    private void BuildAfterTiles(GameSession s)
    {
        // STANDINGS: your place now (this was your latest game, so it's the place after it).
        var rec = s.MyRecord;
        if (s.KnockoutNext(Result) is { Short: "Champions" } won)
            AfterTiles.Add(new("TITLE", "Champions", Gold, won.Detail, EdgeGreen, "What this game won you"));
        else if (s.InCollege && s.MyConference is { } cconf)
        {
            var cr = s.MyStandings.Has(s.HumanTeam) ? s.MyStandings[s.HumanTeam] : null;
            bool confPlay = cr != null && cr.Games > 0;
            AfterTiles.Add(new("STANDINGS", confPlay ? Hardwood.Core.Presentation.GameCalls.Ordinal(s.MyRank) : $"{rec.Wins}-{rec.Losses}", Ink,
                confPlay ? $"{cconf.Short} · {cr!.Wins}-{cr.Losses} · {rec.Wins}-{rec.Losses} overall" : "Conference play starts in January",
                EdgeGrey, "Your place in your conference after this game"));
        }
        else if (Result.Date is { } day && s.ContinentalOn(Result.Home.Team == s.HumanTeam ? Result.Away.Team : Result.Home.Team, day) is { } euro)   // H454 (run 372)
        {
            var er = euro.Table[s.HumanTeam];
            AfterTiles.Add(new("STANDINGS", Hardwood.Core.Presentation.GameCalls.Ordinal(euro.PlaceOf(s.HumanTeam)), Ink, $"{euro.Name} · {er.Wins}-{er.Losses}{(euro.Group.Length > 0 ? $" · {euro.Group}" : "")}",
                EdgeGrey, $"Your place in the {euro.TableName} table after this game"));
        }
        else if (s.MyTable.Count > 0)
        {
            // H472, H1014 (run B2): "17th, NBA G Leag…" was cut, and Home says 2nd in the division, which is what decides who goes up.
            var (place, table) = HomeViewModel.PlaceNow(s);
            AfterTiles.Add(new("STANDINGS", Hardwood.Core.Presentation.GameCalls.Ordinal(place), Ink, $"{table} · {rec.Wins}-{rec.Losses}",
                EdgeGrey, $"Your place in the {table} after this game"));
        }

        // BOARD APPROVAL: the value, its change since the last weekly check, and the pace against the target.
        if (s.Job.Employed)
        {
            double conf = s.Job.Confidence;
            var prev = s.Job.History.LastOrDefault(h => Result.Date == null || h.Date < Result.Date);
            int delta = prev == null ? 0 : (int)Math.Round(conf - prev.Confidence);
            var e = s.Job.Current;
            string pace = s.PromotionStillOn != null && s.GoalBeforePromotion == null ? "The promotion playoff decides it"   // H850 (run 554)
                : s.PlayoffsMeetGoal ? $"{s.PlayoffsPlace}: goal met"   // H845 (run 552)
                : e != null && !s.InCollege && rec.Games > 0 && rec.Games >= s.ContextOf(s.HumanTeam).SeasonGames ? $"Finished with {rec.Wins} wins (target {e.TargetWins})"   // H446 (run 371)
                : e != null && s.MyJudgedRecord is { Own: true } my ? $"{my.Wins}-{my.Losses} under you (target {e.TargetWins})"   // H265 (run 375)
                : e != null && rec.Games >= 5 && !s.InCollege
                ? $"On pace for {(double)rec.Wins / rec.Games * s.ContextOf(s.HumanTeam).SeasonGames:0} wins (target {e.TargetWins})"
                : s.InCollege ? $"Your {s.BossTitle}'s confidence" : e != null ? $"Target {e.TargetWins} wins" : "The owner's confidence";
            AfterTiles.Add(new(s.InCollege ? "AD APPROVAL" : "BOARD APPROVAL", $"{conf:0}" + (delta > 0 ? $"  ▲{delta}" : delta < 0 ? $"  ▼{-delta}" : ""),
                conf >= 60 ? Green : conf >= 40 ? Amber : Red, pace, conf >= 60 ? EdgeGreen : conf >= 40 ? EdgeGrey : EdgeRed,
                (prev == null ? "Out of 100." : $"Out of 100; the arrow is the change since {prev.Date:MMM d}.") + " The Board page has the goal."));
        }

        AddInjuries();

        // NEXT: the opponent, the day and the rest.
        if (s.NextMyGame is { } next)
        {
            int rest = Result.Date is { } d ? next.Date.DayNumber - d.DayNumber - 1 : -1;
            string restText = rest < 0 ? "" : rest == 0 ? "Back-to-back" : rest == 1 ? "1 day rest" : $"{rest} days rest";
            // Run 426: "vs KU (neutral), Thu" cut 6 px at 1280; the neutral floor reads in the line under it.
            AfterTiles.Add(new("NEXT", $"{next.At} {next.Opponent.Abbreviation}, {next.Date:ddd}", Grey,
                $"{next.Date:MMM d}{(next.Neutral ? " · neutral" : "")} · {s.BroadcastFor(next).Code}" + (restText.Length > 0 ? $" · {restText}" : ""), rest == 0 ? EdgeRed : EdgeGrey,
                $"{next.Competition} · {next.Stage}"));
        }
        else if (s.KnockoutNext(Result) is { } ko) AfterTiles.Add(new("NEXT", ko.Short, Grey, ko.Detail, EdgeGrey, "What comes after this game"));   // H478 (run 371)
        else AfterTiles.Add(new("NEXT", "No game drawn", Grey, "Nothing on the schedule yet", EdgeGrey, "Your next game"));
    }

    private void AddInjuries()
    {
        // INJURIES: new ones from this game, yours.
        var hurt = Result.Injuries.Where(x => _mine!.Lines.Any(l => l.Player == x.player)).ToList();
        AfterTiles.Add(hurt.Count == 0
            ? new("INJURIES", "None new", Green, "Nobody hurt tonight", EdgeGreen, "Injuries picked up in this game")
            : new("INJURIES", hurt.Count == 1 ? hurt[0].player.Name : $"{hurt.Count} hurt", Red,
                string.Join(" · ", hurt.Take(2).Select(x => hurt.Count == 1 ? $"{x.injury.Name}, back {x.injury.BackOn(x.injury.Occurred)}" : $"{x.player.LastName} back {x.injury.BackOn(x.injury.Occurred)}")) + (hurt.Count > 2 ? $" · {hurt.Count - 2} more" : ""), EdgeRed,
                string.Join("\n", hurt.Select(x => $"{x.player.Name}: {x.injury.Name}, back {x.injury.BackOn(x.injury.Occurred)}"))));
    }

    /// <summary>H440: a national game's tiles: your nation's record, the injuries and its next game.</summary>
    private void BuildNationTiles(GameSession.NationalBox n)
    {
        AfterTiles.Add(new(n.Tournament ? "TOURNAMENT" : "QUALIFYING", n.Record, Ink, n.RecordNote, EdgeGrey, $"Your nation's record after this game: {n.Competition}"));
        AddInjuries();
        AfterTiles.Add(new("NEXT", n.Next, Grey, n.NextNote, EdgeGrey, "Your nation's next game"));
    }

    private void PickTeam(TeamBox b)
    {
        foreach (var t in TeamTabs) t.Selected = t.Box == b;
        var played = b.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Started).ThenByDescending(l => l.Seconds).ToList();
        // The game-high (both sides) in gold.
        int best = Result.Home.Lines.Concat(Result.Away.Lines).Where(l => l.Seconds > 0).Select(l => l.Points).DefaultIfEmpty(-1).Max();
        var rows = new List<BoxTableRow>();
        for (int i = 0; i < played.Count; i++)
        {
            var l = played[i];
            string Pct(int m, int a) => $"{m}-{a}";
            var vals = new (string v, IBrush fg, FontWeight wt)[]
            {
                (l.Minutes.ToString("0"), Ink, FontWeight.Normal),
                (l.Points.ToString(), l.Points == best && best > 0 ? Gold : Ink, FontWeight.ExtraBold),
                (l.Rebounds.ToString(), Ink, FontWeight.Normal), (l.Assists.ToString(), Ink, FontWeight.Normal),
                (l.Steals.ToString(), Ink, FontWeight.Normal), (l.Blocks.ToString(), Ink, FontWeight.Normal), (l.Turnovers.ToString(), Ink, FontWeight.Normal),
                (Pct(l.FGM, l.FGA), Ink, FontWeight.Normal), (Pct(l.ThreePM, l.ThreePA), Ink, FontWeight.Normal), (Pct(l.FTM, l.FTA), Ink, FontWeight.Normal),
                (l.PlusMinus.ToString("+#;-#;0"), l.PlusMinus > 0 ? Green : l.PlusMinus < 0 ? Red : Grey, FontWeight.SemiBold),
            };
            double r = MatchRating(l);
            var (rb, rf) = RatingColours(r);
            bool firstBench = !l.Started && (i == 0 || played[i - 1].Started);
            rows.Add(new BoxTableRow
            {
                Player = l.Player, Name = l.Player.Name,
                Sub = $"{l.Player.PrimaryPosition} · {(l.Started ? "starter" : "bench")}" + (l.FouledOut ? " · fouled out" : ""),
                Cells = vals.Select((x, j) => new BoxCell(x.v, Columns[j].W, x.fg, x.wt)).ToList(),
                Rating = r.ToString("0.0"), RatingBg = rb, RatingFg = rf,
                RatingTip = "Match rating, 1 to 10: his game score against what an average player gets in his minutes, plus a little of his +/-. About 6 is an ordinary night.",
                Bg = i % 2 == 1 ? RowB : RowA,
                Top = firstBench && i > 0 ? new Avalonia.Thickness(0, 2, 0, 0) : default,
            });
        }
        int min = (int)Math.Round(played.Sum(l => l.Minutes));
        var tot = new[] { min.ToString(), b.Points.ToString(), (b.OReb + b.DReb).ToString(), b.Assists.ToString(), b.Steals.ToString(), b.Blocks.ToString(),
            b.Turnovers.ToString(), $"{b.FGM}-{b.FGA}", $"{b.ThreePM}-{b.ThreePA}", $"{b.FTM}-{b.FTA}", "" };
        rows.Add(new BoxTableRow
        {
            Player = null, Name = "Team", Sub = "", IsTotals = true, Bg = RowTotals,
            Cells = tot.Select((v, j) => new BoxCell(v, Columns[j].W, Ink, FontWeight.ExtraBold)).ToList(),
        });
        TableRows = rows;
    }

    /// <summary>
    /// WHAT DECIDED IT: the winner's two biggest edges in points, then the loser's biggest (H433, run 371: the three biggest of
    /// either side explained a loss with three reasons you won), told from your side: the shooting, the threes, the free-throw line, the turnovers, the offensive glass, the rim, the bench and the biggest run.
    /// </summary>
    private void BuildStory()
    {
        var u = Us; var t = Them;
        int Rim(TeamBox b) => b.Lines.Sum(l => l.ZoneMakes[0]) * 2;
        int Bench(TeamBox b) => b.Lines.Where(l => !l.Started).Sum(l => l.Points);
        string ua = u.Team.Abbreviation;
        var c = new List<(double pts, string text)>
        {
            (u.FGA == 0 || t.FGA == 0 ? 0 : ((double)u.FGM / u.FGA - (double)t.FGM / t.FGA) * (u.FGA + t.FGA) / 2.0 * 2 * 0.6,
                $"Shooting {100.0 * u.FGM / Math.Max(1, u.FGA):0}% to {100.0 * t.FGM / Math.Max(1, t.FGA):0}% from the field."),
            ((u.ThreePM - t.ThreePM) * 3, $"Threes {u.ThreePM}-{t.ThreePM}: {Signed((u.ThreePM - t.ThreePM) * 3)} points from deep."),
            (u.FTM - t.FTM, $"Free throws {u.FTM}-{u.FTA} against {t.FTM}-{t.FTA}: {Signed(u.FTM - t.FTM)} at the line."),
            ((t.Turnovers - u.Turnovers) * 1.1, $"Turnovers {u.Turnovers}-{t.Turnovers}: {Math.Abs(t.Turnovers - u.Turnovers)} {(t.Turnovers >= u.Turnovers ? "extra" : "fewer")} trips for {ua}."),
            ((u.OReb - t.OReb) * 1.1, $"Offensive rebounds {u.OReb}-{t.OReb}: {Math.Abs(u.OReb - t.OReb)} {(u.OReb >= t.OReb ? "more" : "fewer")} second chances for {ua}."),
            (Rim(u) - Rim(t), $"Points at the rim {Rim(u)}-{Rim(t)}."),
            (Bench(u) - Bench(t), $"Bench points {Bench(u)}-{Bench(t)}."),
        };
        var run = GameFlow.Runs(Result).OrderByDescending(x => x.For - x.Against).FirstOrDefault();
        if (run != null)
        {
            bool ours = run.Home == (u == Result.Home);
            c.Add((ours ? run.For - run.Against : -(run.For - run.Against), GameFlow.Describe(Result, run) + "."));
        }
        int side = u == Result.Winner ? 1 : -1;
        var big = c.Where(x => Math.Abs(x.pts) >= 2).OrderByDescending(x => Math.Abs(x.pts)).ToList();
        var won = big.Where(x => Math.Sign(x.pts) == side).ToList(); var kept = big.Where(x => Math.Sign(x.pts) != side).Take(1).ToList();
        foreach (var (pts, text) in won.Take(3 - kept.Count).Concat(kept))
            Story.Add(new(pts > 0 ? "+" : "−", text, "", pts > 0 ? Green : Red));
    }

    private static string Signed(double v) => v > 0 ? $"+{v:0}" : v < 0 ? $"−{-v:0}" : "0";

    private void BuildStats()
    {
        string Pct(int m, int a) => a == 0 ? "–" : $"{100.0 * m / a:0.0}%";
        double P(int m, int a) => a == 0 ? 0 : (double)m / a;
        int Rim(TeamBox b) => b.Lines.Sum(l => l.ZoneMakes[0]) * 2;
        int Bench(TeamBox b) => b.Lines.Where(l => !l.Started).Sum(l => l.Points);
        var u = Us; var t = Them;
        void Add(string label, string us, string them, double uv, double tv, bool lowerIsBetter = false)
        {
            int better = Math.Abs(uv - tv) < 1e-9 ? 0 : (uv > tv) != lowerIsBetter ? 1 : -1;
            // The bar shows each side's share; for turnovers the share is the other side's count (who protected the ball).
            double us_ = lowerIsBetter ? tv : uv, them_ = lowerIsBetter ? uv : tv;
            StatRows.Add(new(label, us, them, better > 0 ? Green : better < 0 ? Red : Grey, better < 0 ? Green : better > 0 ? Red : Grey,
                us_, them_, BarUs, BarThem) { Lead = better });
        }
        Add("Field goals", Pct(u.FGM, u.FGA), Pct(t.FGM, t.FGA), P(u.FGM, u.FGA), P(t.FGM, t.FGA));
        Add("Three-pointers", $"{u.ThreePM}-{u.ThreePA}", $"{t.ThreePM}-{t.ThreePA}", u.ThreePM, t.ThreePM);
        Add("Free throws", $"{u.FTM}-{u.FTA}", $"{t.FTM}-{t.FTA}", u.FTM, t.FTM);
        Add("Rebounds", (u.OReb + u.DReb).ToString(), (t.OReb + t.DReb).ToString(), u.OReb + u.DReb, t.OReb + t.DReb);
        Add("Assists", u.Assists.ToString(), t.Assists.ToString(), u.Assists, t.Assists);
        Add("Turnovers", u.Turnovers.ToString(), t.Turnovers.ToString(), u.Turnovers, t.Turnovers, lowerIsBetter: true);
        // H439 (run 371): a game read back from a save keeps no shot zones.
        if (Rim(u) + Rim(t) > 0) Add("Points at the rim", Rim(u).ToString(), Rim(t).ToString(), Rim(u), Rim(t));
        Add("Bench points", Bench(u).ToString(), Bench(t).ToString(), Bench(u), Bench(t));
    }

    /// <summary>YOUR SIDE'S TIMEOUTS (H1108, bug run B17: "your calls" when the assistant made them): each one and why (kept for the game just played, not saved).</summary>
    private void BuildCalls()
    {
        if (_mine == null || Result.Timeouts.Count == 0) return;
        bool home = _mine == Result.Home;
        var mine = Result.Timeouts.Where(x => x.Home == home).ToList();
        foreach (var x in mine.Where(x => x.Reason == TimeoutReason.StopRun).Take(3))
        {
            string when = $"{GameFlow.PeriodName(Result, x.Period)} {(int)(x.Clock / 60)}:{(int)(x.Clock % 60):00}";
            Calls.Add(new("·", $"Timeout {x.Why} ({when})", "", Grey));
        }
        int stops = mine.Count(x => x.Reason == TimeoutReason.StopRun);
        // Just the count: the allowance resets by period and by rules (FIBA halves, the NBA's last-quarter cap, overtime).
        Calls.Add(new("·", $"Timeouts used: {mine.Count}" + (stops > 0 ? $" · {stops} to stop a run" : ""), "", Grey));
    }
}
