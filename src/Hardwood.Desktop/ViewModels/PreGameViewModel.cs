using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 353: a W or L block of the form tile.</summary>
public sealed record PreFormBlock(string R, IBrush Bg, IBrush Fg);
/// <summary>Run 353: one club's last five on the form tile.</summary>
public sealed record PreFormRow(string Team, IReadOnlyList<PreFormBlock> Games, string None)
{
    public bool HasNone => None.Length > 0;
}
/// <summary>Run 353: one game of a series so far (green yours, red theirs).</summary>
public sealed record SeriesPip(IBrush Bg, string Tip);
/// <summary>Run 353: one row of the starting fives: your man, the grade of him guarding theirs, and their man.</summary>
public sealed record FiveRow(string Slot, Player Us, string UsSub, string UsCa, IBrush UsCaFg, string Grade, IBrush GradeBg, IBrush GradeFg, string GradeTip,
                             Player Them, string ThemSub, string ThemCa, IBrush ThemCaFg);
/// <summary>Run 353: a bench chip (out players in red, with why).</summary>
public sealed record BenchChip(string Name, IBrush Bg, IBrush Fg, string Tip, IRelayCommand Open);
/// <summary>Run 353: a row of YOUR PLAN (stars for the system's and scheme's fit only).</summary>
public sealed record PlanRow(string Label, string Value, double Stars, string Tip)
{
    public bool HasStars => Stars >= 0;
}
/// <summary>Run 353: one of the speed buttons.</summary>
public sealed record SpeedChip(string Label, IBrush Bg, IBrush Fg, IBrush Edge, IRelayCommand Pick);

/// <summary>
/// Run 353 (queue item 7, Danny's match-night mock-up, "Pre-game" artboard, approved Dec 5): the first screen of a match day.
/// It opens BEFORE the day is played (nothing has been simulated yet), so Back, Change rotation, Change matchups and Change
/// tactics all still count. Watch live starts the day and opens the court; Simulate plays the day as Continue does with
/// Watch games off. The HSN studio show is one link ("Watch the pre-game show"), and airs first by itself on a big night.
/// </summary>
public sealed partial class PreGameViewModel : PageViewModel
{
    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static readonly IBrush Ink = B("#E8EBF0"), Muted = B("#9AA3B2"), Grey = B("#C8CDD6"), Green = B("#7FDCA0"), Red = B("#F3A0A0"), Amber = B("#F0C56A"),
        Gold = B("#C9A24A"), GoldText = B("#E2C172"), Dark = B("#14110A"), Line = B("#262C38"), Chip = B("#1D222C"), ChipEdge = B("#2C3340"),
        EdgeGreen = B("#22C55E"), EdgeRed = B("#EF4444"), EdgeAmber = B("#F59E0B"), EdgeGrey = B("#3A4150"), RedBg = B("#3A1F1F"), GreenBg = B("#1E3A2A");

    public override string Title => "Pre-game";
    private readonly DateOnly _date;
    private readonly Team _club;

    /// <param name="nation">Your nation's game (<see cref="NationReady"/>), not your club's.</param>
    public PreGameViewModel(MainViewModel shell, bool nation = false) : base(shell)
    {
        _date = Session.Today; _club = Session.HumanTeam;
        if (nation) _fixture = Session.NationFixtureAhead;
    }

    /// <summary>The page can show today's game: your club plays, the nation doesn't have you, and the fixture is known.</summary>
    public static bool Ready(GameSession s) => s.Employed && s.ClubPlaysToday && !(s.MyNationalGameToday is { } f && s.CoachesNation(f)) && TodaysGame(s) != null;

    /// <summary>N2 part 2 (run 587): the page can show your nation's game: the summer tournament's next one, or today's qualifier when it is yours to coach.</summary>
    public static bool NationReady(GameSession s) => s.NationFixtureAhead != null;

    /// <summary>Your club's game today, or null.</summary>
    public static MyGame? TodaysGame(GameSession s) => s.NextClubGame is { } n && n.Date == s.Today ? n : null;
    /// <summary>Still this page's match day (the game hasn't been played and you haven't changed jobs).</summary>
    public bool Current => _fixture != null ? !Shell.InLiveGame && Session.NationFixtureAhead == _fixture
        : Session.Today == _date && ReferenceEquals(Session.HumanTeam, _club) && !Shell.InLiveGame && Ready(Session);

    [ObservableProperty] private Team? _usTeam;
    [ObservableProperty] private Team? _themTeam;
    public string DayLine => $"Match day · {_fixture?.Day ?? _date:ddd, MMM d yyyy}";

    // The strip over the hero
    /// <summary>Run 357: the competition's mark, and the names the round's, division's or conference's own logo may have.</summary>
    public Hardwood.Core.Presentation.CompetitionBrand? Brand { get; private set; }
    public string RoundLogo { get; private set; } = "";
    public bool HasRoundLogo => CourtLogos.Named(RoundLogo).Image != null;
    public string CompName { get; private set; } = "";
    public string CompSub { get; private set; } = "";
    public string RoundMark { get; private set; } = "";
    public bool HasRoundMark => RoundMark.Length > 0;
    public IBrush RoundFg => Big ? GoldText : Grey;

    // The title card of a big night, and a holiday's banner
    public bool Big { get; private set; }
    public string BigTitle { get; private set; } = "";
    public string BigTag { get; private set; } = "";
    public bool HasBigTag => BigTag.Length > 0;
    public string BigRound { get; private set; } = "";
    public string SeriesText { get; private set; } = "";
    public bool HasSeriesText => SeriesText.Length > 0;
    public IReadOnlyList<SeriesPip> Pips { get; private set; } = Array.Empty<SeriesPip>();
    /// <summary>Run 358: the day's look, the same one the live court and the box score wear, or null.</summary>
    public Hardwood.Core.Presentation.HolidayLook? Holiday { get; private set; }
    public bool HasHoliday => Holiday != null;
    public string HolidayName => Holiday?.Name ?? "";
    public IBrush HolidayBack => B(Holiday?.Apron ?? "#171B23");
    public IBrush HolidayEdge => B(Holiday?.Edge ?? "#262C38");
    public IBrush HolidayInk => B(Holiday is { } h ? Hardwood.Core.Presentation.BroadcastPackage.Readable(h.Ink, h.Apron) : "#FFFFFF");
    public IBrush HolidayTagBack => B(Holiday?.Clock ?? "#12151C");
    public string HolidayTag { get; private set; } = "";
    public IBrush HeroEdge => Big ? Gold : HasHoliday ? HolidayEdge : NationEdge ?? Line;

    // The hero
    public string UsName { get; private set; } = "";
    public string ThemName { get; private set; } = "";
    public string UsRecord { get; private set; } = "";
    public string ThemRecord { get; private set; } = "";
    public string When { get; private set; } = "";
    public string Venue { get; private set; } = "";
    public bool HasVenue => Venue.Length > 0;
    /// <summary>Visual run V13: an away game on a college's own floor: their campus is a click away.</summary>
    public bool AwayCampus { get; private set; }
    [RelayCommand] private void SeeCampus() => Shell.ShowCampus(ThemTeam!);
    /// <summary>Visual run V14: a pro club's block, before an away game there.</summary>
    public bool AwayBlock { get; private set; }
    [RelayCommand] private void SeeBlock() => Shell.ShowBlock(ThemTeam!);
    public double WinShare { get; private set; }
    public Avalonia.Controls.GridLength UsBar => new(Math.Max(0.01, WinShare), Avalonia.Controls.GridUnitType.Star);
    public Avalonia.Controls.GridLength ThemBar => new(Math.Max(0.01, 1 - WinShare), Avalonia.Controls.GridUnitType.Star);
    public string UsChance => $"{WinShare * 100:0}%";
    public string ThemChance => $"{100 - Math.Round(WinShare * 100):0}%";

    public IReadOnlyList<PreFormRow> Form { get; private set; } = Array.Empty<PreFormRow>();
    [ObservableProperty] private IReadOnlyList<BoxTile> _tiles = Array.Empty<BoxTile>();
    public IReadOnlyList<FiveRow> Fives { get; private set; } = Array.Empty<FiveRow>();
    public bool HasFives => Fives.Count > 0;
    public bool NoFives => !HasFives;
    public string MismatchLine { get; private set; } = "";
    public IBrush MismatchFg { get; private set; } = Muted;
    public IReadOnlyList<BenchChip> Bench { get; private set; } = Array.Empty<BenchChip>();
    public IReadOnlyList<PlanRow> Plan { get; private set; } = Array.Empty<PlanRow>();
    public string PlanTitle { get; private set; } = "YOUR PLAN";
    public string TheirTitle { get; private set; } = "";
    public string TheirTip { get; private set; } = "";
    public IReadOnlyList<string> TheirPlan { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<BoxStoryLine> Keys { get; private set; } = Array.Empty<BoxStoryLine>();

    // The bottom bar
    /// <summary>The studio show airs first by itself: a big night, unless "Skip the show" is on.</summary>
    public bool ShowFirst => !ForNation && Big && AppSettings.Current.StudioShow;
    public string WatchText => ShowFirst ? "▶ Watch live · show first" : "▶ Watch live";
    public bool ShowLink => !ShowFirst && !ForNation;
    public IReadOnlyList<SpeedChip> Speeds => LiveGameViewModel.Speeds.Select((v, i) =>
    {
        bool on = Math.Clamp(AppSettings.Current.LiveSpeed, 0, LiveGameViewModel.Speeds.Length - 1) == i;
        return new SpeedChip($"{v:0}×", on ? Gold : Chip, on ? Dark : Grey, on ? Gold : ChipEdge, new RelayCommand(() =>
        {
            AppSettings.Current.LiveSpeed = i; AppSettings.Current.Save();
            OnPropertyChanged(nameof(Speeds));
        }));
    }).ToList();
    public bool Stops
    {
        get => AppSettings.Current.LiveStops;
        set
        {
            if (AppSettings.Current.LiveStops == value) return;
            AppSettings.Current.LiveStops = value; AppSettings.Current.Save();
            foreach (var n in new[] { nameof(Stops), nameof(StopText), nameof(StopBg), nameof(StopFg), nameof(StopEdge) }) OnPropertyChanged(n);
        }
    }
    public string StopText => Stops ? "✓ Stop at breaks" : "Stop at breaks";
    public IBrush StopBg => Stops ? B("#2A2414") : Chip;
    public IBrush StopFg => Stops ? Amber : Grey;
    public IBrush StopEdge => Stops ? Gold : ChipEdge;

    [RelayCommand] public void Back() => Shell.GoBack();
    [RelayCommand] private void ChangeRotation() { ToSide(); Shell.Navigate("Rotation"); }
    [RelayCommand] private void ChangeTactics() { ToSide(); Shell.Navigate("Tactics"); }
    [RelayCommand]
    private void ChangeMatchups()
    {
        ToSide();
        Shell.Navigate("Tactics");
        if (Shell.CurrentPage is TacticsViewModel t) t.SelectedTab = TacticsViewModel.MatchupsTab;
    }
    [RelayCommand] private void ToggleStops() => Stops = !Stops;
    [RelayCommand] public Task Watch() => Shell.StartMatch(ShowFirst);
    [RelayCommand] public Task WatchShow() => Shell.StartMatch(true);
    [RelayCommand] public Task Simulate() => Shell.SimulateMatch();

    public override void Refresh()
    {
        if (!Current) return;   // the day has gone: the shell leaves the page
        if (_fixture != null) { BuildNation(Session); OnPropertyChanged(string.Empty); return; }
        Build(Session, TodaysGame(Session)!);
        OnPropertyChanged(string.Empty);
    }

    private void Build(GameSession s, MyGame game)
    {
        _rest = s.InCollege ? null : Hardwood.Core.Engine.EngineConfig.Default;   // H357 (run 391): the engine's rest nights
        var us = s.HumanTeam; var them = game.Opponent;
        UsTeam = us; ThemTeam = them;
        var show = s.BuildStudioShow(game.Home ? us : them, game.Home ? them : us, game.Date);
        BuildHero(s, game, show);
        BuildStage(s, game, show);
        var ser = SeriesOf(s, them);
        Form = new[] { FormOf(s, us), FormOf(s, them) };
        BuildFives(s, game);
        BuildPlans(s, game);
        _baseTiles = new[] { RestTile(s, game), NewsTile(us, them), MeetingsTile(s, game, ser) };
        SetTiles();
        StartProjection(s, game);
    }

    // ---------------------------------------------------------------- the hero

    private void BuildHero(GameSession s, MyGame game, StudioShow show)
    {
        var us = s.HumanTeam; var them = game.Opponent;
        UsName = Hardwood.Core.College.CollegeWorld.WithRank(game.OurRank, us.FullName);
        ThemName = Hardwood.Core.College.CollegeWorld.WithRank(game.OpponentRank, them.FullName);
        string Side(bool home) => game.Neutral || show.Neutral ? "Neutral" : home ? "Home" : "Away";
        string ur = game.Home ? show.HomeRecord : show.AwayRecord, tr = game.Home ? show.AwayRecord : show.HomeRecord;
        UsRecord = string.Join(" · ", new[] { ur, Side(game.Home) }.Where(x => x.Length > 0));
        ThemRecord = string.Join(" · ", new[] { tr, Side(!game.Home) }.Where(x => x.Length > 0));
        // A club abroad has no US tip time.
        When = (show.Set == StudioSet.International ? $"{game.Date:ddd, MMM d}" : $"{game.Date:ddd, MMM d} · {show.TipTime}").ToUpperInvariant() + $" · {s.BroadcastFor(game).Code}";
        // No attendance figure: the game keeps none, so the line is the arena and its seats (college capacities aren't real).
        var host = game.Home ? us : them;
        bool neutral = game.Neutral || show.Neutral;
        Venue = neutral ? (game.Venue.Length > 0 ? game.Venue : game.Competition == NbaCup.Name ? NbaCup.Venue : "Neutral court")
            : show.Venue.Length > 0 ? (s.InCollege ? show.Venue : $"{show.Venue} · {host.ArenaCapacity:N0} seats") : host.City;
        AwayCampus = !neutral && !game.Home && s.IsCollegeProgram(them); AwayBlock = !neutral && !game.Home && s.HasBlock(them);
        WinShare = HomeViewModel.WinChance(s, game);
    }

    /// <summary>A league's short mark for the logo box ("NBA", "ACC", "LKL"): a short name as it is, its own capitals, or its initials.</summary>
    public static string MarkOf(string name) => Hardwood.Core.Presentation.CompetitionBrand.MarkOf(name);

    private static string CompetitionName(string name) => name == "National Basketball Association" ? "NBA" : name;

    private void BuildStage(GameSession s, MyGame game, StudioShow show)
    {
        var euro = s.ContinentalOn(game.Opponent, game.Date);   // H454 (run 372)
        bool season = euro != null && game.Stage == CompetitionSeason.RegularSeason || game.Group is ScheduleFilter.Regular or ScheduleFilter.Conference or ScheduleFilter.NonConference;
        string comp = CompetitionName(game.Competition);
        Brand = s.BrandFor(game); RoundLogo = s.RoundLogoNames(game);
        if (s.InCollege && season) CompName = game.Group == ScheduleFilter.Conference ? $"{s.MyConference!.Short} · Conference game" : $"College basketball · Non-conference";
        else CompName = game.Stage == game.Competition || s.InCollege && game.Stage == "Regular season" ? comp : $"{comp} · {game.Stage}";
        var mine = s.MyGames().Where(g => season ? g.Group == game.Group && (s.InCollege || g.Competition == game.Competition) : g.Competition == game.Competition && g.Stage == game.Stage).ToList();
        int n = mine.FindIndex(g => g.Date == game.Date && g.Opponent == game.Opponent) + 1;
        string where = s.InCollege ? s.MyConference?.Name ?? "" : s.InNabl ? $"{s.HumanTeam.Conference}ern Conference, {s.HumanTeam.Division} Division" : "";
        CompSub = string.Join(" · ", new[] { season && n > 0 && mine.Count > 1 ? $"Game {n} of {mine.Count}" : "", where, game.Rivalry is { Name: { } rivalry } ? rivalry : game.Rivalry != null ? "Rivalry game" : s.InCollege ? "" : s.DerbyOf(s.HumanTeam, game.Opponent)?.Title ?? "" }.Where(x => x.Length > 0));
        bool table = s.InCollege ? s.MyStandings.Has(s.HumanTeam) && s.MyStandings[s.HumanTeam].Games > 0 : s.MyRecord.Games > 0 && s.MyRank > 0;
        RoundMark = table ? $"{(s.InCollege ? s.MyConference!.Short : s.MyTableName)} · {Hardwood.Core.Presentation.GameCalls.Ordinal(s.MyRank)}".ToUpperInvariant() : "";

        if (euro != null) RoundMark = euro.Table[s.HumanTeam].Games > 0 ? $"{euro.TableName} · {Hardwood.Core.Presentation.GameCalls.Ordinal(euro.PlaceOf(s.HumanTeam))}".ToUpperInvariant() : "";

        // A big night: a series that can end tonight or the Finals, a cup knockout, March Madness.
        (Big, BigTitle, BigTag, BigRound, SeriesText) = (false, "", "", "", "");
        Pips = Array.Empty<SeriesPip>();
        if (SeriesOf(s, game.Opponent) is { } x)
        {
            (Big, BigTitle, BigTag) = SeriesNight(x.Round, x.Ours, x.Theirs, x.Need);
            BigRound = x.Round;
            SeriesText = x.Ours + x.Theirs > 0 ? $"SERIES {x.Ours}-{x.Theirs}" : "";
            Pips = x.Results.Select((won, i) => new SeriesPip(won ? EdgeGreen : EdgeRed, $"Game {i + 1}: {(won ? "won" : "lost")}")).ToList();
            if (!Postseason.IsThirdPlace(x.Round) && !UsaPyramid.IsPromotion(x.Round)) CompName = $"{comp} Playoffs";
            CompSub = $"{x.Round} · {(x.Need == 1 ? "one game" : $"Game {x.Ours + x.Theirs + 1} of a best of {x.Need * 2 - 1}")}";
            RoundMark = x.Round.ToUpperInvariant();
        }
        else if (s.InCollege && game.Competition == Hardwood.Core.College.CollegeWorld.Madness)
        {
            (Big, BigTitle, BigTag, BigRound) = (true, game.Stage.ToUpperInvariant(), game.Stage == "Championship" ? "FOR THE TITLE" : "WIN OR GO HOME", Hardwood.Core.College.CollegeWorld.Madness);
            CompSub = show.SetLine; RoundMark = game.Stage.ToUpperInvariant();
            // K61 C (run 440): the seeds beside the round ("ROUND OF 64 · 9 V 8").
            if (s.World.College is { } cw && cw.SeedOf(s.HumanTeam.Id) is > 0 and var ours && cw.SeedOf(game.Opponent.Id) is > 0 and var theirs)
                RoundMark = $"{RoundMark} · {ours} V {theirs}";
        }
        else if (!s.InCollege && game.Competition == NbaCup.Name)
        {
            (Big, BigTitle, BigTag, BigRound) = (true, game.Stage.ToUpperInvariant(), "ONE GAME", NbaCup.Name);
            RoundMark = game.Stage.ToUpperInvariant();
        }
        else if (!s.InCollege && game.Competition == Hardwood.Core.Season.NationalCup.Name)
        {
            // Run 499: a National Cup tie is a one-game knockout.
            (Big, BigTitle, BigTag, BigRound) = (true, game.Stage.ToUpperInvariant(), game.Stage == "Final" ? "FOR THE CUP" : "WIN OR GO HOME", Hardwood.Core.Season.NationalCup.Name);
            RoundMark = game.Stage.ToUpperInvariant();
        }
        var tv = s.BroadcastFor(game);
        Holiday = Big ? null : tv.Holiday;
        HolidayTag = tv.OnNationalTv ? "HOLIDAY GAME · NATIONAL TV" : "HOLIDAY GAME";
    }

    /// <summary>Whether a series game is a big night, its title and its tag. Losing a third-place or promotion series doesn't end
    /// a title run, so those say "Must win", not "Win or go home".</summary>
    public static (bool Big, string Title, string Tag) SeriesNight(string round, int ours, int theirs, int need)
    {
        bool playIn = round.Contains("Play-In", StringComparison.OrdinalIgnoreCase);
        if (playIn) return (true, "PLAY-IN", "ONE GAME");
        bool title = !Postseason.IsThirdPlace(round) && !UsaPyramid.IsPromotion(round);
        bool finals = title && round is ("Finals" or "Final" or "Grand Final");
        if (need == 1) return (true, round.ToUpperInvariant(), finals ? "FOR THE TITLE" : "ONE GAME");   // a Final Four semi-final or bronze game
        bool out_ = theirs == need - 1, through = ours == need - 1;
        string tag = out_ && through ? (finals ? "WINNER TAKES THE TITLE" : title ? "WIN OR GO HOME" : "WINNER TAKES THE SERIES")
            : out_ ? (title ? "WIN OR GO HOME" : "MUST WIN") : through ? (finals ? "ONE WIN FROM THE TITLE" : "ONE WIN FROM THE SERIES") : finals ? "THE FINALS" : "";
        return (out_ || through || finals, $"GAME {ours + theirs + 1}", tag);
    }

    private sealed record SeriesNow(string Round, int Ours, int Theirs, int Need, IReadOnlyList<bool> Results);

    /// <summary>The series today's game belongs to, from whichever book holds it (the top league's playoffs, the world's).</summary>
    private static SeriesNow? SeriesOf(GameSession s, Team them)
    {
        if (s.InCollege) return null;
        var us = s.HumanTeam;
        if (s.InNabl && s.Phase == SessionPhase.Postseason && s.HumanSeries is { Complete: false } h && (h.Higher == them || h.Lower == them))
        {
            bool high = h.Higher == us;
            return new(h.Round, high ? h.HigherWins : h.LowerWins, high ? h.LowerWins : h.HigherWins, h.WinsNeeded, h.Games.Select(g => g.Winner.Team == us).ToList());
        }
        foreach (var c in s.World.Playing)
        {
            var f = c.Season.Fixtures.FirstOrDefault(f => !f.Played && f.Date == s.Today && f.SeriesId != null && (f.HomeId == us.Id && f.AwayId == them.Id || f.HomeId == them.Id && f.AwayId == us.Id));
            if (f == null || c.Season.Series.FirstOrDefault(x => x.Id == f.SeriesId) is not { } x) continue;
            bool high = x.HighId == us.Id;
            return new(x.Round, high ? x.HighWins : x.LowWins, high ? x.LowWins : x.HighWins, x.WinsNeeded,
                c.Season.Fixtures.Where(g => g.SeriesId == x.Id && g.Played).OrderBy(g => g.Date).Select(g => g.WinnerId == us.Id).ToList());
        }
        return null;
    }

    // ---------------------------------------------------------------- the tiles

    private static PreFormRow FormOf(GameSession s, Team t)
    {
        var f = HomeViewModel.RecentForm(s, t, 5);
        return new(t.Abbreviation, f.Select(w => w ? new PreFormBlock("W", EdgeGreen, B("#06210F")) : new PreFormBlock("L", EdgeRed, Brushes.White)).ToList(), f.Count == 0 ? "No games yet" : "");
    }

    /// <summary>REST: the days off, as facts. The engine has no tired legs from the schedule, so the tile claims no edge.</summary>
    private static BoxTile RestTile(GameSession s, MyGame game)
    {
        int? Off(Team t) => HomeViewModel.PlayedGames(s, t).LastOrDefault(g => g.Date < game.Date) is { Date: var d } && d != default ? game.Date.DayNumber - d.DayNumber - 1 : null;
        static string Words(int? d) => d switch { null => "first game", 0 => "2nd night running", 1 => "1 day off", > 13 => "2 weeks or more off", _ => $"{d} days off" };
        int? u = Off(s.HumanTeam), t = Off(game.Opponent);
        string value = u == null ? "Season opener" : u == 0 ? "Back-to-back" : Words(u);
        // S3 part 2 (run 505): rest counts now (run 504's tiredness), so the tile says who is tired and goes amber when it bites.
        var tired = CoachAi.Rotation(s.HumanTeam, game.Date).Where(p => s.ShowsTired(p, game.Date)).ToList();
        string tip = "Days since each side's last game. A night's minutes leave players tired and days off take it away; tired legs shoot and defend a little worse, come off sooner and get hurt a little more."
            + (tired.Count > 0 ? $" Tired in your rotation: {string.Join(", ", tired.Select(p => p.Name))}." : " Nobody in your rotation is tired.");
        return new("REST", value, tired.Count > 0 ? Amber : Grey, $"{game.Opponent.Abbreviation}: {Words(t)}", tired.Count > 0 ? EdgeAmber : EdgeGrey, tip);
    }

    /// <summary>Who won't play: with fewer than eight fit, men with a knock make up the numbers (H940, run 572) and aren't listed as out.
    /// H357 (run 391): in a pro game a computer coach's rest night too (<see cref="Lineups.Sits"/>).</summary>
    private IEnumerable<Player> OutOf(Team t, DateOnly on) => t.Roster.Except(Lineups.Dressed(t, on, _rest));
    private Hardwood.Core.Engine.EngineConfig? _rest;
    /// <summary>Why a man is out: his injury or ineligibility, else a rest night (H571, run 508: on your side, your assistant's
    /// call while the rotation is his).</summary>
    private static string Why(Player p, DateOnly on, bool ours) => p.OutShort(on) is { Length: > 0 } s ? s : ours ? "Resting: your assistant's call (set his minutes on Rotation to play him)" : "Resting";

    private BoxTile NewsTile(Team us, Team them)
    {
        List<Player> Out(Team t) => OutOf(t, _date).OrderByDescending(p => p.CurrentAbility).ToList();
        var u = Out(us); var t = Out(them);
        string Names(List<Player> l) => string.Join(", ", l.Take(2).Select(p => Lineups.Label(p, (u.Contains(p) ? us : them).Roster))) + (l.Count > 2 ? $" +{l.Count - 2}" : "");
        // H940 (run 572): on a short night the men who play hurt are named; the ones who are out are in the tooltip.
        List<Player> uLimp = Lineups.PlayHurt(us, _date), tLimp = Lineups.PlayHurt(them, _date);
        string sub = string.Join(" · ", new[] { uLimp.Count > 0 ? $"{us.Roster.Count(p => p.PlaysFor(us, _date))} fit: {LimpNames()} hurt" : u.Count > 0 ? $"{Names(u)} out" : "You: all fit", t.Count > 0 ? $"their {Names(t)} out" : tLimp.Count > 0 ? $"{them.Abbreviation}: {tLimp.Count} play{(tLimp.Count == 1 ? "s" : "")} hurt" : $"{them.Abbreviation}: all fit" });
        string tip = string.Join("\n", u.Concat(t).Select(p => $"{p.Name} ({(u.Contains(p) ? us : them).Abbreviation}): {Why(p, _date, u.Contains(p))}")
            .Concat(uLimp.Concat(tLimp).Select(p => $"{p.Name} ({(uLimp.Contains(p) ? us : them).Abbreviation}): plays hurt ({p.OutShort(_date)})")));
        string LimpNames() => string.Join(", ", uLimp.Take(2).Select(p => Lineups.Label(p, us.Roster))) + (uLimp.Count > 2 ? $" +{uLimp.Count - 2}" : "") + (uLimp.Count == 1 ? " plays" : " play");
        return new("TEAM NEWS", u.Count + t.Count + uLimp.Count + tLimp.Count == 0 ? "All fit" : $"{u.Count} out · {t.Count} theirs", u.Count + uLimp.Count > 0 ? Amber : t.Count > 0 ? Green : Grey, sub,
            u.Count + uLimp.Count > 0 ? EdgeAmber : t.Count > 0 ? EdgeGreen : EdgeGrey, tip.Length > 0 ? tip : "Nobody is out on either side");
    }

    private static BoxTile MeetingsTile(GameSession s, MyGame game, SeriesNow? series)
    {
        if (series != null)
        {
            int n = series.Ours + series.Theirs;
            if (series.Need == 1) return new("SERIES", "One game", Grey, series.Round, EdgeGrey, "A single game, not a series");
            return new("SERIES", n == 0 ? "Game 1" : $"{series.Ours}-{series.Theirs}", series.Ours > series.Theirs ? Green : series.Ours < series.Theirs ? Red : Grey, $"First to {series.Need}",
                series.Ours > series.Theirs ? EdgeGreen : series.Ours < series.Theirs ? EdgeRed : EdgeGrey, series.Round);
        }
        var all = s.MyGames().Where(g => g.Opponent == game.Opponent).ToList();
        var played = all.Where(g => g.Played).ToList();
        int w = played.Count(g => g.Won), l = played.Count - w;
        var next = all.FirstOrDefault(g => !g.Played && g.Date > game.Date);
        string sub = next != null ? $"Again {next.Date:MMM d}, {(next.Neutral ? "neutral" : next.Home ? "home" : "away")}"
            : played.Count > 0 ? $"Last: {(played[^1].Won ? "W" : "L")} {played[^1].Us}-{played[^1].Them}" : "No other game drawn";
        return new("THIS SEASON", played.Count == 0 ? "First meeting" : $"{w}-{l}", w > l ? Green : w < l ? Red : Grey, sub, w > l ? EdgeGreen : w < l ? EdgeRed : EdgeGrey,
            $"Your games against {game.Opponent.FullName} this season");
    }

    // ---------------------------------------------------------------- the projection (the Tactics page's own)

    private BoxTile[] _baseTiles = Array.Empty<BoxTile>();
    private TacticProjection.Line? _proj;
    private bool _projecting;
    private string _projKey = "";
    /// <summary>Tests wait on this (the projection runs off the UI thread).</summary>
    public Task ProjectionTask { get; private set; } = Task.CompletedTask;

    private void SetTiles() => Tiles = _baseTiles.Append(ProjectedTile()).ToList();

    private BoxTile ProjectedTile()
    {
        const string tip = "The game engine plays your plan against them 24 times, half at home. \"About even\" means the gap is inside the games' own noise.";
        if (_proj is not { } p) return new("PROJECTED", _projecting ? "Projecting…" : "-", Grey, "Net points per 100", EdgeGrey, tip);
        double se = NetNoise(p); bool clear = Math.Abs(p.Net) > se;
        return new("PROJECTED", clear ? $"{p.Net:+0.0;-0.0} net" : "About even", !clear ? Grey : p.Net > 0 ? Green : Red, $"{p.ScoredPer100:0.0} v {p.AllowedPer100:0.0} per 100 (±{se:0})",
            !clear ? EdgeGrey : p.Net > 0 ? EdgeGreen : EdgeRed, tip);
    }

    /// <summary>Twice the standard error of a projection's net (H424: 24 games swing by several points).</summary>
    public static double NetNoise(TacticProjection.Line p) =>
        2 * Math.Sqrt(Math.Pow(p.Se.GetValueOrDefault(TacticProjection.Stat.ScoredPer100), 2) + Math.Pow(p.Se.GetValueOrDefault(TacticProjection.Stat.AllowedPer100), 2));

    private void StartProjection(GameSession s, MyGame game)
    {
        var us = UsTeam!;
        var plan = TacticProjection.Clone(us.Tactic);
        (plan.System, plan.Scheme) = (_system, _scheme);
        string key = System.Text.Json.JsonSerializer.Serialize(plan) + System.Text.Json.JsonSerializer.Serialize(us.DepthChart);
        if (key == _projKey) return;
        _projKey = key;
        var snap = TacticProjection.Take(us, plan, game.Opponent, On(game));
        _proj = null; _projecting = snap != null;
        SetTiles();
        if (snap == null) return;
        var rules = ForNation ? game.Neutral ? Rules.FibaNational : GameSession.WindowRules : s.InCollege ? Rules.College : s.HumanLeague?.Profile.Rules ?? s.League.Rules;
        ProjectionTask = Task.Run(() =>
        {
            TacticProjection.Line? r = null;
            try { r = TacticProjection.Run(snap, rules); } catch (Exception) { /* the tile shows "-" */ }
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (key != _projKey) return; _proj = r; _projecting = false; SetTiles(); });
        });
    }

    // ---------------------------------------------------------------- the fives, the plans and the keys

    private OffensiveSystem _system;
    private DefensiveScheme _scheme;
    private (Player Us, Player Them, int Grade)? _worst;
    private (Player Us, Player Them, int Gap, string Word)? _best;
    private Player? _star; private Player? _onScorer; private bool _double;   // _star: the man the stopper and a double are set on
    private OpponentRead? _read;

    private void BuildFives(GameSession s, MyGame game)
    {
        var us = UsTeam!; var them = game.Opponent; bool college = s.InCollege && !ForNation; var on = On(game);
        var t = us.Tactic;
        bool his = t.Auto || t.AssistantPlans;
        (_system, _scheme) = (t.System, t.Scheme);
        int? stopper = t.StarStopperId; _double = t.DoubleStar;
        if (his && CoachAi.Rotation(us, on).Count > 0) (_system, _scheme, stopper, _double) = CoachAi.HisCall(us, them, on, college);
        else if (t.AssistantMatches && CoachAi.Rotation(us, on).Count > 0) (_, _, stopper, _double) = CoachAi.HisCall(us, them, on, college);   // K52: his matchup at tip-off

        _bothRosters = us.Roster.Concat(them.Roster).ToList();
        var ours = TacticSetups.StartingFive(us, on, _rest); var theirs = TacticSetups.StartingFive(them, on, _rest);
        _worst = null; _best = null; _star = null; _onScorer = null;
        _read = s.ReadOpponent(us, them, game.Date);   // K111 (run 580): one read for Home, this page and Tactics
        Fives = Array.Empty<FiveRow>(); MismatchLine = ""; MismatchFg = Muted;
        var ppg = ForNation ? NationScoring(s, us, them) : s.ScoringOf(us, them);
        string Avg(Player p) => ppg.TryGetValue(p.Id, out var v) ? $" · {v.Ppg:0.0} ppg" : "";
        if (ours.Count >= 5 && theirs.Count >= 5)
        {
            var star = _read.GoTo; var scorer = _read.Scorer;
            _star = star != null && theirs.Contains(star) ? star : null;
            var map = TacticsViewModel.Pairing(his ? new Tactic() : t, theirs, ours, _star, stopper);
            if (scorer != null) _onScorer = map.GetValueOrDefault(scorer.Id);
            (string Text, IBrush Fg) Ca(Player p) { var x = Scouting.Ability(p, Scouting.Knowledge(us, p)).ToString(); return (x, new SolidColorBrush(AbilityBadge.CaColor(x))); }
            var attacks = new List<(Player Us, Player Them, int Gap, string Word)>();
            var rows = new List<FiveRow>(); var bad = new List<string>(); var beaten = new HashSet<(Player, Player)>();
            for (int i = 0; i < 5; i++)
            {
                var d = ours[i]; var man = theirs.First(p => map[p.Id].Id == d.Id);
                int g = TacticsViewModel.Grade(d, man); var threat = TacticsViewModel.Threat(man);
                string word = g >= 2 ? "EDGE" : g >= -1 ? "EVEN" : "MISMATCH";
                if (g < -1) { bad.Add($"{Nm(d)} on {Nm(man)}"); beaten.Add((d, man)); }
                if (_worst == null || g < _worst.Value.Grade) _worst = (d, man, g);
                var mine = TacticsViewModel.Threat(d);   // who has the better of it when he attacks (their man at his position)
                int gap = -TacticsViewModel.Grade(theirs[i], d);
                attacks.Add((d, theirs[i], gap, $"{mine.Word.ToLowerInvariant()} {mine.Value}"));
                var (uc, uf) = Ca(d); var (tc, tf) = Ca(man);
                bool onStar = man == _star && stopper == d.Id;
                rows.Add(new(((Position)i).ToString(), d, onStar ? $"Stopper on {Nm(man)}" : d.PrimaryPosition + (d.SecondaryPosition is { } sp ? $"/{sp}" : "") + Avg(d), uc, uf,
                    word, g >= 2 ? GreenBg : g >= -1 ? Line : RedBg, g >= 2 ? Green : g >= -1 ? Grey : Red,
                    $"{d.Name} guarding {man.Name}: {(threat.Interior ? "interior" : "perimeter")} defence {TacticsViewModel.DefenceAgainst(d, threat.Interior)} against {threat.Word.ToLowerInvariant()} {threat.Value}, and how good each man is overall",
                    man, threat.Word[..1] + threat.Word[1..].ToLowerInvariant() + Avg(man), tc, tf));
            }
            Fives = rows;
            // The same two men both ways ("go at Bennett", "Bennett has the better of Fox") reads as a contradiction: name another pair.
            var others = attacks.Where(x => !beaten.Any(b => b.Item2 == x.Them) && x.Them != scorer && x.Them != star).ToList();   // K108 (run 580): nor the man named as their threat.   // H469: never a man who is beating one of ours, whoever guards him
            if (others.Count > 0) _best = others.MaxBy(x => x.Gap);
            MismatchLine = bad.Count == 0 ? "No man of yours is outmatched" : $"{bad.Count} mismatch{(bad.Count == 1 ? "" : "es")}: {string.Join(", ", bad.Take(2))}" + (bad.Count > 2 ? $" +{bad.Count - 2}" : "");
            MismatchFg = bad.Count == 0 ? Green : Red;
        }
        var start = ours.Select(p => p.Id).ToHashSet();
        var bench = CoachAi.RotationTonight(us, on, college).Where(p => !start.Contains(p.Id)).Take(6).Select(p => s.ShowsTired(p, game.Date)
            ? new BenchChip($"{Lineups.Label(p, us.Roster)} · tired", Chip, Amber, $"{p.Name} is {Hardwood.Core.Engine.Tiredness.Word(s.TirednessOn(p, game.Date)).ToLowerInvariant()}: open his profile", new RelayCommand(() => Shell.ShowPlayerCard(p)))   // S3 part 2 (run 505)
            : new BenchChip(Lineups.Label(p, us.Roster), Chip, Grey, $"Open {p.Name}'s profile", new RelayCommand(() => Shell.ShowPlayerCard(p)))).ToList();
        if (!ForNation) bench.AddRange(Lineups.PlayHurt(us, game.Date).Where(p => !start.Contains(p.Id))
            .Select(p => new BenchChip($"{Lineups.Label(p, us.Roster)} · plays hurt", Chip, Amber, $"{p.Name} ({p.OutShort(game.Date)}): he makes up the numbers", new RelayCommand(() => Shell.ShowPlayerCard(p)))));   // H940 (run 572)
        if (!ForNation) bench.AddRange(OutOf(us, game.Date).OrderByDescending(p => p.CurrentAbility).Take(3)
            .Select(p => p.OutShort(game.Date) is { Length: > 0 }
                ? new BenchChip($"{Lineups.Label(p, us.Roster)} · out", RedBg, Red, $"{p.Name}: {Why(p, game.Date, true)}", new RelayCommand(() => Shell.ShowPlayerCard(p)))
                : new BenchChip($"{Lineups.Label(p, us.Roster)} · rests", Chip, Amber, $"{p.Name}: {Why(p, game.Date, true)}", new RelayCommand(() => Shell.ShowPlayerCard(p)))));   // H571 (run 508): your assistant's rest night
        Bench = bench;
    }

    /// <summary>H460 (run 373): a surname, with an initial (or the first name) when anyone else in tonight's game shares it.</summary>
    private string Nm(Player p) => Lineups.Label(p, _bothRosters);
    private List<Player> _bothRosters = new();

    private void BuildPlans(GameSession s, MyGame game)
    {
        var us = UsTeam!; var them = game.Opponent; bool college = s.InCollege && !ForNation; var on = On(game);
        var t = us.Tactic; bool his = t.Auto || t.AssistantPlans;
        var rot = CoachAi.Rotation(us, on);
        PlanTitle = us.AssistantRunsGames ? "THE PLAN · YOUR ASSISTANT RUNS THE GAME" : his ? "YOUR PLAN · ASSISTANT DECIDES" : "YOUR PLAN";
        Plan = new[]
        {
            new PlanRow("Offence", Systems.Name(_system), rot.Count == 0 ? -1 : Systems.Fit(_system, rot, FitLevel.Between(us, them, college)) * 5, "Stars: how well your rotation suits it"),
            new PlanRow("Defence", Systems.Name(_scheme), rot.Count == 0 ? -1 : Systems.Fit(_scheme, rot, FitLevel.Between(us, them, college)) * 5, "Stars: how well your rotation suits it"),
            new PlanRow("Pace", Paces.Word(t.Pace, s.PaceNormalOf(us)), -1, "Your pace setting, against your league's normal"),
            new PlanRow("Late game", t.LateGamePreset is { Length: > 0 } late && t.Presets.Any(p => p.Name == late) ? late : "As is", -1, "The preset that takes over late in a close game"),
        };
        var (sys, sch) = (_read!.System, _read.Scheme);
        // K88 (run 532): how sure he is, from his Coaching rating (the read allows for what they expect of you, and can be wrong).
        string sure = CoachAi.ReadWord(us); int coaching = CoachAi.AssistantCoaching(us);
        TheirTitle = "THEIR LIKELY PLAN" + (sure.Length > 0 ? $" · {sure.ToUpperInvariant()}" : "");
        TheirTip = sure.Length == 0 ? "What their roster suits. The real answer comes at the tip."
            : $"{sure}: your assistant (Coaching {coaching}) works out what their roster suits and what they'll expect of you. He gets each side right about {(1 - CoachAi.ReadMissChance(coaching)) * 100:0}% of the time; a better assistant is right more often. The live game shows what they really run.";
        var chips = new List<string> { Systems.Name(sys), Systems.Name(sch) };
        if (college && (them.Tactic.Auto ? CoachAi.Presses(CoachAi.Rotation(them, game.Date), true) : them.Tactic.FullCourtPress)) chips.Add("Full-court press");
        TheirPlan = chips;

        // KEYS: what helps (+), what hurts (−), and their star (!), each from the numbers on this page.
        var read = new MatchupRead(sys, sch, college);
        var keys = new List<BoxStoryLine>();
        if (read.Attack(_system) >= MatchupRead.Notable) keys.Add(new("+", $"{Systems.Name(_system)} is a good answer to their defence ({Systems.Name(sch).ToLowerInvariant()}).", "", Green));
        else if (read.Defence(_scheme) >= MatchupRead.Notable) keys.Add(new("+", $"{Systems.Name(_scheme)} is a good answer to their offence ({Systems.Name(sys).ToLowerInvariant()}).", "", Green));
        else if (_best is { Gap: >= 2 } b) keys.Add(new("+", $"Go at {Nm(b.Them)}: {Nm(b.Us)} ({b.Word}) has the better of him.", "", Green));
        if (_worst is { Grade: < -1 } w) { var th = TacticsViewModel.Threat(w.Them); keys.Add(new("−", $"{Nm(w.Them)} ({th.Word.ToLowerInvariant()} {th.Value}) has the better of {Nm(w.Us)}.", "", Red)); }
        else if (read.Attack(_system) <= -MatchupRead.Notable) keys.Add(new("−", $"Their defence ({Systems.Name(sch).ToLowerInvariant()}) is set up for {Systems.Name(_system).ToLowerInvariant()}.", "", Red));
        else if (read.Defence(_scheme) <= -MatchupRead.Notable) keys.Add(new("−", $"Their offence ({Systems.Name(sys).ToLowerInvariant()}) suits playing against {Systems.Name(_scheme).ToLowerInvariant()}.", "", Red));
        // K108 (run 580): the man who has scored for them, with his average, and who has him. The double-team is set on their go-to man, who
        // can be somebody else.
        if (_read.Scorer is { } top && Fives.Count > 0)
            keys.Add(new("!", $"{Nm(top)} is {_read.ScorerIs}. " + (_onScorer == null ? "He comes off the bench." : $"{Nm(_onScorer)} has him{(_double && _star == top ? ", with a double-team" : "")}.")
                + (_double && _star != null && _star != top ? $" The double-team goes to {Nm(_star)}." : ""), "", Amber));
        // S3 part 2 (run 505): tired legs in your rotation (the engine plays them below full energy and sits them sooner);
        // a rested opponent's tired men are an edge.
        var tiredUs = rot.Where(p => s.ShowsTired(p, game.Date)).OrderByDescending(p => s.TirednessOn(p, game.Date)).ToList();
        var tiredThem = CoachAi.RotationTonight(them, on, college).Take(8)   // review: who their coach plays tonight
           .Where(p => s.ShowsTired(p, game.Date)).ToList();
        if (tiredUs.Count > 0)
            keys.Add(new("−", $"Tired legs: {string.Join(", ", tiredUs.Take(3).Select(p => $"{Nm(p)} ({Hardwood.Core.Engine.Tiredness.Word(s.TirednessOn(p, game.Date)).ToLowerInvariant()})"))}"
                + (tiredUs.Count > 3 ? $" +{tiredUs.Count - 3}" : "") + (us.AssistantRunsGames ? ". Your assistant sets the minutes." : ". Fewer minutes or a night off is your call (Rotation)."), "", Amber));
        else if (tiredThem.Count >= 2)
            keys.Add(new("+", $"Their legs are tired: {string.Join(", ", tiredThem.Take(3).Select(Nm))}.", "", Green));
        if (keys.Count == 0) keys.Add(new("·", "Nothing stands out: an even matchup.", "", Grey));
        Keys = keys;
    }
}
