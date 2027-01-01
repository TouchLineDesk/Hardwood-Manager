using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class OnCourtRow : ObservableObject
{
    public required Player Player { get; init; }
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition.ToString();
    [ObservableProperty] private string _line = "";
    [ObservableProperty] private bool _onCourt;
}

/// <summary>One row of the live game's compact box score (the tracker's second slice, run 83).</summary>
public sealed record LiveBoxRow(string Name, string Min, string Pts, string Reb, string Ast, string Fg, string Three, string Pf, bool OnCourt, bool Total = false)
{
    public Avalonia.Media.FontWeight Weight => Total ? Avalonia.Media.FontWeight.Bold : Avalonia.Media.FontWeight.Normal;
}

/// <summary>B2b (run 141): one row of an arena "On the floor" panel, with its energy bar drawn to <see cref="BarMax"/>.</summary>
public sealed record FloorPanelRow(Hardwood.Core.Engine.FloorRow Row)
{
    public const double BarMax = 210;
    public string Pos => Row.Pos;
    public string Name => Row.Name;
    public string Pts => Row.Pts.ToString();
    public string Reb => Row.Reb.ToString();
    public string Ast => Row.Ast.ToString();
    public string Pf => Row.Pf.ToString();
    public string Fg => Row.Fg;
    public double BarWidth => Math.Max(4, BarMax * Row.Energy);
    private static readonly Avalonia.Media.IBrush Fresh = Avalonia.Media.SolidColorBrush.Parse("#7AD85F"), Ok = Avalonia.Media.SolidColorBrush.Parse("#E9C440"),
        Tired = Avalonia.Media.SolidColorBrush.Parse("#E86040"), Trouble = Avalonia.Media.SolidColorBrush.Parse("#F0A33A"), Plain = Avalonia.Media.Brushes.White;
    public Avalonia.Media.IBrush BarBrush => Row.EnergyBand switch { "fresh" => Fresh, "ok" => Ok, _ => Tired };
    public Avalonia.Media.IBrush PfBrush => Row.FoulTrouble ? Trouble : Plain;
}

/// <summary>B2b (run 141): one line of the jumbotron, the leading side's value lit.</summary>
public sealed record JumboRow(Hardwood.Core.Engine.BoardRow Row)
{
    public string Label => Row.Label;
    public string Away => Row.Away;
    public string Home => Row.Home;
    private static readonly Avalonia.Media.IBrush Lit = Avalonia.Media.SolidColorBrush.Parse("#FFD24A");
    private static readonly Avalonia.Media.IBrush Dim = Avalonia.Media.SolidColorBrush.Parse("#C9D1D9");
    public Avalonia.Media.IBrush AwayBrush => Row.Lead < 0 ? Lit : Dim;
    public Avalonia.Media.IBrush HomeBrush => Row.Lead > 0 ? Lit : Dim;
}

public sealed partial class LineupSlot : ObservableObject
{
    public LiveGameViewModel Owner { get; init; } = null!;
    public ObservableCollection<Player> Options { get; } = new();
    [ObservableProperty] private Player? _selected;
}

/// <summary>Streams a live game: steps the engine on a timer, shows the scoreboard, floor and play log, and lets you pause and change things.</summary>
public sealed partial class LiveGameViewModel : PageViewModel
{
    private readonly GameSimulator.LiveGame _live;
    private readonly List<GameResult> _played;
    private readonly DispatcherTimer _timer;
    private int _logShown;

    public override string Title => "Live game";
    public Team Us => _us ??= Watching ? _live.Result.Home.Team : Session.LiveNational is { } n
        ? (_live.Result.Home.Team.Abbreviation == Session.NationalJobState.Code ? _live.Result.Home.Team : _live.Result.Away.Team)
        : Session.HumanTeam;
    private Team? _us;
    /// <summary>I6b (run 215): this is your nation's qualifier (FIBA rules, home and away), not a club game.</summary>
    public bool IsNationalGame => _national ??= Session.LiveNational != null;
    private bool? _national;
    /// <summary>A college game: the college presentation (the arena, the band, the broadcast names). Never a national game.</summary>
    private bool CollegeGameNow => Session.InCollege && !IsNationalGame && !Watching;
    public Team Them => _live.Result.Home.Team == Us ? _live.Result.Away.Team : _live.Result.Home.Team;
    // The college Top 25 rank travels with the team (#528).
    public string Headline => $"{Hardwood.Desktop.Controls.CollegeRank.Prefix(_live.Result.Away.Team, _live.Result.Away.Team.FullName)} at {Hardwood.Desktop.Controls.CollegeRank.Prefix(_live.Result.Home.Team, _live.Result.Home.Team.FullName)}";
    public string AwayName => _live.Result.Away.Team.Abbreviation;
    public string HomeName => _live.Result.Home.Team.Abbreviation;
    public Team AwayTeam => _live.Result.Away.Team;
    public Team HomeTeam => _live.Result.Home.Team;
    public Avalonia.Media.IBrush AwayBrush => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(AwayTeam.PrimaryColor));
    public Avalonia.Media.IBrush HomeBrush => new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(HomeTeam.PrimaryColor));
    public Avalonia.Media.Color HomeColor => ThemeService.AccentFor(HomeTeam);

    /// <summary>The live panel shows the court (default) or the game flow chart.</summary>
    [ObservableProperty] private bool _showCourt = true;
    public bool ShowFlow => !ShowCourt;
    /// <summary>H57 (run 86): at a break the card takes the court panel; the court or the flow chart shows otherwise.</summary>
    public bool CourtShown => ShowCourt && !ShowBreak;
    public bool FlowShown => ShowFlow && !ShowBreak;
    [RelayCommand] private void ToCourt() { ShowCourt = true; ShowBreak = false; }
    [RelayCommand] private void ToFlow() { ShowCourt = false; ShowBreak = false; }

    /// <summary>The big view (run 85, tracker slice 3): the court takes the room the window has, the play by play and
    /// box score folding under it; off keeps the court at 300 px. Remembered in the settings.</summary>
    [ObservableProperty] private bool _bigCourt = AppSettings.Current.LiveBigCourt;
    public string BigCourtLabel => BigCourt ? "Smaller court" : "Bigger court";
    partial void OnBigCourtChanged(bool value)
    {
        OnPropertyChanged(nameof(BigCourtLabel));
        var settings = AppSettings.Current;
        if (settings.LiveBigCourt == value) return;
        settings.LiveBigCourt = value;
        settings.Save();   // never throws
    }
    [RelayCommand] private void ToggleBigCourt() => BigCourt = !BigCourt;

    // Run 83: the compact live box score (since run 355 a sheet over the court).
    [ObservableProperty] private IReadOnlyList<LiveBoxRow> _awayBox = Array.Empty<LiveBoxRow>();
    [ObservableProperty] private IReadOnlyList<LiveBoxRow> _homeBox = Array.Empty<LiveBoxRow>();
    public string AwayBoxTitle => $"{Hardwood.Core.Presentation.ClubNames.Call(AwayTeam, HomeTeam)} (away)";
    public string HomeBoxTitle => $"{Hardwood.Core.Presentation.ClubNames.Call(HomeTeam, AwayTeam)} (home)";

    /// <summary>The compact box score: everyone who has played (or is on the floor), starters first, then by minutes,
    /// and the team's totals. Only rebuilt while its tab is showing.</summary>
    private void UpdateBox()
    {
        if (!ShowBox) return;
        var r = _live.Result;
        // Run 542 (review): opened while a possession is being drawn, it is as that possession found it.
        (AwayBox, HomeBox) = _script != null && _boxShown is { } kept ? kept : (BoxRows(r.Away, _live.AwayOnCourt), BoxRows(r.Home, _live.HomeOnCourt));
    }

    public static IReadOnlyList<LiveBoxRow> BoxRows(TeamBox box, IReadOnlyList<Player> floor)
    {
        var on = floor.ToHashSet();
        static string Pct(int m, int a) => $"{m}-{a}";
        var rows = box.Lines.Where(l => l.Seconds > 0 || l.Started || on.Contains(l.Player))
            .OrderByDescending(l => l.Started).ThenByDescending(l => l.Seconds)
            .Select(l => new LiveBoxRow(l.Player.Name + (l.FouledOut ? " (out)" : ""), $"{l.Minutes:0}", l.Points.ToString(), l.Rebounds.ToString(),
                l.Assists.ToString(), Pct(l.FGM, l.FGA), Pct(l.ThreePM, l.ThreePA), l.Fouls.ToString(), on.Contains(l.Player)))
            .ToList();
        rows.Add(new LiveBoxRow("Team", "", box.Points.ToString(), box.Lines.Sum(l => l.Rebounds).ToString(), box.Lines.Sum(l => l.Assists).ToString(),
            Pct(box.FGM, box.FGA), Pct(box.ThreePM, box.ThreePA), box.Lines.Sum(l => l.Fouls).ToString(), false, Total: true));
        return rows;
    }

    /// <summary>How long the tracker's motion lasts (run 83): most of a tick at Slow and Normal, none at Fast (too quick
    /// to follow), and the full glide when you Step while paused.</summary>
    public double MotionMs => 0;
    partial void OnShowCourtChanged(bool value) { OnPropertyChanged(nameof(ShowFlow)); OnPropertyChanged(nameof(CourtShown)); OnPropertyChanged(nameof(FlowShown)); }
    partial void OnShowBreakChanged(bool value)
    {
        if (value) { CloseQuick(); BenchMan = null; }   // run 543: one thing over the court at a time
        OnPropertyChanged(nameof(CourtShown)); OnPropertyChanged(nameof(FlowShown)); OnPropertyChanged(nameof(CanReopenBreak)); OnPropertyChanged(nameof(BreakVisible)); OnPropertyChanged(nameof(CourtTickerVisible)); OnPropertyChanged(nameof(PopVisible));   // run 514
        OnPropertyChanged(nameof(DeskUp)); OnPropertyChanged(nameof(CardUp)); OnPropertyChanged(nameof(DeskSpan));
        if (!value) { HalftimeReel?.StopAutorun(); HalftimeReel?.Silence(); }
        UpdateDuck();
    }

    // B4a (run 143): the halftime desk on the HSN set takes the break card's place at halftime (the card, with the
    // assistant's read, is one button away). "Skip the show" in Settings keeps the card only.
    [ObservableProperty] private DeskReelViewModel? _halftimeReel;
    [ObservableProperty] private bool _deskShown;
    partial void OnHalftimeReelChanging(DeskReelViewModel? value) { HalftimeReel?.StopAutorun(); HalftimeReel?.Silence(); }   // review, run 143: Sim to end with autorun on
    partial void OnHalftimeReelChanged(DeskReelViewModel? value) { OnPropertyChanged(nameof(DeskName)); OnPropertyChanged(nameof(DeskUp)); OnPropertyChanged(nameof(CardUp)); OnPropertyChanged(nameof(DeskSpan)); OnPropertyChanged(nameof(HasDesk)); UpdateDuck(); }
    partial void OnDeskShownChanged(bool value) { OnPropertyChanged(nameof(DeskUp)); OnPropertyChanged(nameof(CardUp)); OnPropertyChanged(nameof(DeskSpan)); if (!value) { HalftimeReel?.StopAutorun(); HalftimeReel?.Silence(); } UpdateDuck(); }
    /// <summary>Run 241: the crowd is lowered under the studio voices while a speaking desk is up.</summary>
    public bool CrowdDucked => DeskUp && !FinalUp && !HalfUp && HalftimeReel?.Voiced == true;   // run 513 review: not under the silent final board
    private void UpdateDuck() { if (_audio != null) _audio.Duck(CrowdDucked); }
    /// <summary>The halftime desk is on screen (in the court's place).</summary>
    public bool DeskUp => ShowBreak && DeskShown && HalftimeReel != null;
    /// <summary>The desk takes both columns while it's up (the lineup tabs come back with the card or Hide).</summary>
    public int DeskSpan => DeskUp ? 2 : 1;
    /// <summary>The break card is on screen.</summary>
    public bool CardUp => ShowBreak && !DeskUp;
    /// <summary>This break has a halftime desk to go back to.</summary>
    public bool HasDesk => HalftimeReel != null;
    /// <summary>B4b (run 145): the desk up now is the postgame show (at the final), not the halftime desk.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DeskName), nameof(DeskButton), nameof(DeskButtonTip), nameof(CardTip))]
    private bool _postgameDesk;
    public string DeskName => HalftimeReel?.ShowName ?? (PostgameDesk ? "POSTGAME SHOW" : "HALFTIME REPORT");
    public string DeskButton => Watching || IsNationalGame ? "Highlights" : PostgameDesk ? "Postgame show" : "Halftime desk";
    public string DeskButtonTip => PostgameDesk ? "Back to the postgame show: the final, the player of the game, how it was won and what it means"
        : "Back to the desk: the half's story, the stat that decided it and the pick";
    public string CardTip => PostgameDesk ? "The final's numbers and highlights" : "The numbers and the assistant's halftime read";
    [RelayCommand] private void ToDesk() { if (HalftimeReel != null) { Sheet = -1; DeskShown = true; ShowBreak = true; } }
    [RelayCommand] private void ToCard() { Sheet = -1; DeskShown = false; ShowBreak = true; }
    // The card of the current break or the final, put away with Hide / On the floor / Game flow, comes back with "Break card"
    // until play goes on (code review, run 86).
    private bool _breakCardUp;
    public bool CanReopenBreak => _breakCardUp && !ShowBreak;
    [RelayCommand] private void ReopenBreak() { if (_breakCardUp) { Sheet = -1; ShowBreak = true; } }
    private void EndBreakCard() { CloseHalf(); if (_breakCardUp) _audio?.FadeBand(); _breakCardUp = false; ShowBreak = false; DeskShown = false; HalftimeReel = null; OnPropertyChanged(nameof(CanReopenBreak)); }
    public Avalonia.Media.Color HomeDot => Bright(Avalonia.Media.Color.Parse(HomeTeam.PrimaryColor));
    public Avalonia.Media.Color AwayDot => Bright(Distinct(AwayTeam, Avalonia.Media.Color.Parse(HomeTeam.PrimaryColor)));

    /// <summary>Dark club colours (navy, black) lifted so the dots read on a wooden floor.</summary>
    private static Avalonia.Media.Color Bright(Avalonia.Media.Color c)
    {
        double lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        if (lum >= 0.35) return c;
        double t = Math.Min(0.6, 0.35 - lum + 0.3);
        return Avalonia.Media.Color.FromRgb((byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));
    }

    private static Avalonia.Media.Color Distinct(Team t, Avalonia.Media.Color other)
    {
        var c = Avalonia.Media.Color.Parse(t.PrimaryColor);
        int d = Math.Abs(c.R - other.R) + Math.Abs(c.G - other.G) + Math.Abs(c.B - other.B);
        return d >= 120 ? c : Avalonia.Media.Color.Parse(t.SecondaryColor);
    }


    // Match day (roadmap 2): the game's shape as it happens.
    public GameResult Result => _live.Result;
    public Avalonia.Media.Color FlowHome => GameFlowInfo.Colours(_live.Result).Home;
    public Avalonia.Media.Color FlowAway => GameFlowInfo.Colours(_live.Result).Away;
    [ObservableProperty] private int _flowVersion;
    [ObservableProperty] private string _winChance = "";
    [ObservableProperty] private string? _runAlert;
    [ObservableProperty] private List<SplitRow> _splits = new();
    [ObservableProperty] private int[] _awayZoneAttempts = new int[5];
    [ObservableProperty] private int[] _awayZoneMakes = new int[5];
    [ObservableProperty] private int[] _homeZoneAttempts = new int[5];
    [ObservableProperty] private int[] _homeZoneMakes = new int[5];
    // Match day part 2: highlight cards, team stats and the ticker.
    [ObservableProperty] private List<Highlight> _highlights = new();
    [ObservableProperty] private List<TeamStatRow> _teamStats = new();
    [ObservableProperty] private string _ticker = "";
    private int _tickerIndex, _tickerTicks;
    /// <summary>The ticker moves on to its next fact every this many refreshes.</summary>
    public const int TickerEvery = 6;
    public bool HasRunAlert => RunAlert != null;
    partial void OnRunAlertChanged(string? value) => OnPropertyChanged(nameof(HasRunAlert));
    private string? _lastRunKey;

    [ObservableProperty] private int _awayScore;
    [ObservableProperty] private int _homeScore;
    [ObservableProperty] private string _clock = "";
    [ObservableProperty] private bool _running;
    [ObservableProperty] private bool _complete;
    [ObservableProperty] private string _speedLabel = "1×";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _periodLine = "";
    public ObservableCollection<string> Log { get; } = new();
    public ObservableCollection<OnCourtRow> OurPlayers { get; } = new();
    public ObservableCollection<OnCourtRow> TheirFloor { get; } = new();
    public ObservableCollection<LineupSlot> Lineup { get; } = new();
    public string PlayPauseText => Complete ? "Final" : Running ? "Pause" : "Play";
    public string PlayPauseIcon => Running ? "Pause" : "Play";

    // Tactics bound straight to the team: the engine reads them every possession.
    public double Pace { get => Us.Tactic.Pace; set { Us.Tactic.Pace = value; OnPropertyChanged(); OnPropertyChanged(nameof(PaceOffset)); NotifyRail(); } }
    /// <summary>H437 (run 374): the slider, as possessions from your league's normal (see <see cref="TacticsViewModel.PaceOffset"/>).</summary>
    public double PaceOffset
    {
        get => Pace - PaceNormal;
        set { if (Math.Abs(PaceOffset) > Paces.Reach && Math.Abs(value) >= Paces.Reach) return; Pace = PaceNormal + value; }
    }
    private double PaceNormal => Session.PaceNormalOf(Us);
    public double ThreeEmphasis { get => Us.Tactic.ThreePointEmphasis; set { Us.Tactic.ThreePointEmphasis = (int)value; OnPropertyChanged(); NotifyRail(); } }
    public double CrashGlass { get => Us.Tactic.CrashGlass; set { Us.Tactic.CrashGlass = (int)value; OnPropertyChanged(); NotifyRail(); } }
    public double Aggression { get => Us.Tactic.DefensiveAggression; set { Us.Tactic.DefensiveAggression = (int)value; OnPropertyChanged(); NotifyRail(); } }
    public double StarUsage { get => Us.Tactic.StarUsage; set { Us.Tactic.StarUsage = (int)value; OnPropertyChanged(); NotifyRail(); } }
    public List<SystemOption> SystemChoices { get; } = Enum.GetValues<Hardwood.Core.Model.OffensiveSystem>()
        .Select(x => new SystemOption { Name = Hardwood.Core.Model.Systems.Name(x), Description = "", Fit = 0.5, System = x }).ToList();
    /// <summary>Run 194: college games offer the college zones too; built once the session is known.</summary>
    public List<SystemOption> SchemeChoices => _schemeChoices ??= Hardwood.Core.Engine.Tactics.Schemes(CollegeGameNow)
        .Select(x => new SystemOption { Name = Hardwood.Core.Model.Systems.Name(x), Description = "", Fit = 0.5, Scheme = x }).ToList();
    private List<SystemOption>? _schemeChoices;
    public bool IsCollegeGame => CollegeGameNow;
    public bool FullCourtPress { get => Us.Tactic.FullCourtPress; set { Us.Tactic.FullCourtPress = value; OnPropertyChanged(); NotifyRail(); } }
    public SystemOption? OffenseChoice
    {
        get => SystemChoices.FirstOrDefault(o => o.System == Us.Tactic.System);
        set { if (value?.System is { } x) { Us.Tactic.System = x; OnPropertyChanged(); NotifyRail(); } }
    }
    public SystemOption? DefenseChoice
    {
        get => SchemeChoices.FirstOrDefault(o => o.Scheme == Us.Tactic.Scheme);
        set { if (value?.Scheme is { } x) { Us.Tactic.Scheme = x; OnPropertyChanged(); NotifyRail(); } }
    }
    public bool DoubleStar { get => Us.Tactic.DoubleStar; set { Us.Tactic.DoubleStar = value; OnPropertyChanged(); NotifyRail(); } }


    public LiveGameViewModel(MainViewModel shell, GameSimulator.LiveGame live, List<GameResult> played, bool watch = false, GameSimulator.LiveGame? own = null, CompetitionBrand? ownBrand = null) : base(shell)
    {
        _live = live; _played = played; Watching = watch; _own = own; _ownBrand = ownBrand;
        SpeedIndex = Math.Clamp(AppSettings.Current.LiveSpeed, 0, Speeds.Length - 1);   // run 353: as picked on the Pre-game page
        PauseAtBreaks = AppSettings.Current.LiveStops;
        _ = Us; _ = IsNationalGame; // I6b: fixed now, before the day is recorded
        if (watch || AssistantRuns) _panelTab = SubsTab;   // run 604: with the assistant running the game it opens on your players, not on his plan's choices
        // M1 (run 148): a frame clock (about 60 a second) plays each possession out over its real game-clock time.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        // S2 (run 607): an error in a tick stopped the timer for good, and the match stood still without a word. Now it is logged and the next frame is drawn.
        _timer.Tick += (_, _) => { try { FrameTick(); } catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught(CrashReport.Place(e), e); } };

        var ours = _live.Result.Home.Team == Us ? _live.Result.Home : _live.Result.Away;
        var limp = Hardwood.Core.Engine.Lineups.PlayHurt(Us, Session.Today);   // H940 (run 572): the men who play hurt can be on the floor too
        foreach (var p in ours.Lines.Where(l => Us.Roster.Contains(l.Player) && (l.Player.PlaysFor(Us, Session.Today) || limp.Contains(l.Player))).Select(l => l.Player).OrderByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall))
            OurPlayers.Add(new OnCourtRow { Player = p });
        for (int i = 0; i < 5; i++)
        {
            var slot = new LineupSlot { Owner = this };
            foreach (var row in OurPlayers) slot.Options.Add(row.Player);
            Lineup.Add(slot);
        }
        // K10 (run 136): the assistant's panel reads this game while it's on.
        // K32 (run 186): the period and clock the score bug shows (before the tip: the first period at its full clock).
        Shell.Guide.SetLive(() => Watching ? WatchRead() : Hardwood.Core.Guide.Assistant.LiveRead(_live.Result, Us,
            _live.Period == 0 ? (_live.Result.Periods == 2 ? "H1" : "Q1") : BetweenPeriods ? BreakSaid(_live.Period - 1, _live.Result.Periods) : _live.PeriodText,
            BetweenPeriods ? "" : string.IsNullOrEmpty(BarClock) ? _live.ClockText : BarClock, _live.Complete));
        InitMatch();
        Refresh();
        Status = Watching ? "Press Play to tip off." : "Press Play to tip off. Pause any time to make changes.";
        OpenPregame();   // run 513: the tale of the tape and the fives before the tip
    }

    public static string BugRank(Team t) => Hardwood.Desktop.Controls.CollegeRank.For(t) is { } r ? r.ToString() : "";
    // K61 C (run 440): in March the bug shows each side's seed in the rank's place.
    public string AwayRank => BugSeed(AwayTeam) ?? BugRank(AwayTeam);
    public string HomeRank => BugSeed(HomeTeam) ?? BugRank(HomeTeam);
    public bool AwayRanked => AwayRank.Length > 0;
    public bool HomeRanked => HomeRank.Length > 0;
    /// <summary>"1ST HALF", "2ND HALF", "OT", "2OT" (or quarters in the pros), and FINAL at the end.</summary>
    public string BugPeriod => _live.Complete ? (_live.Period > _live.Result.Periods ? (_live.Period - _live.Result.Periods == 1 ? "FINAL/OT" : $"FINAL/{_live.Period - _live.Result.Periods}OT") : "FINAL")
        : BetweenPeriods ? BreakName(_live.Period - 1, _live.Result.Periods)   // run 141: it read "2ND HALF 0:00" at halftime
        : BugPeriodName(Math.Max(1, _live.Period), _live.Result.Periods);   // before the tip the game is in period 0
    /// <summary>True between periods: the engine has closed one (its clock at 0) and not yet opened the next.</summary>
    public bool BetweenPeriods => !_live.Complete && _live.Period > 1 && _live.Clock <= 0;
    /// <summary>"HALFTIME", "END OF 1ST QTR", "END OF 2ND HALF" (heading to overtime), "END OF OT".</summary>
    public static string BreakName(int ended, int periods) => ended * 2 == periods ? "HALFTIME" : $"END OF {BugPeriodName(ended, periods)}";
    /// <summary>H703 (run B6): the same in a sentence: "Halftime", "End of the 3rd quarter", "End of the 2nd half", "End of overtime".</summary>
    public static string BreakSaid(int ended, int periods) => ended * 2 == periods ? "Halftime"
        : ended > periods ? ended - periods == 1 ? "End of overtime" : $"End of overtime {ended - periods}"
        : $"End of the {Hardwood.Core.Presentation.GameCalls.Ordinal(ended)} {(periods == 2 ? "half" : "quarter")}";
    public static string BugPeriodName(int period, int periods) =>
        period > periods ? (period - periods == 1 ? "OT" : $"{period - periods}OT")
        : periods == 2 ? (period == 1 ? "1ST HALF" : "2ND HALF")
        : period switch { 1 => "1ST QTR", 2 => "2ND QTR", 3 => "3RD QTR", _ => "4TH QTR" };
    public string BugClock => _live.Complete || BetweenPeriods ? "" : _live.Period == 0 ? $"{_live.MinutesPerPeriod}:00" : Hardwood.Core.Engine.GameFlow.ClockText(_live.Clock);
    public string AwayFouls => $"FOULS {_live.AwayTeamFouls}";
    public string HomeFouls => $"FOULS {_live.HomeTeamFouls}";
    /// <summary>#1064 (run 168): timeouts left, under the clock between the two sides ("4 · TOL · 3", away first).</summary>
    public string TimeoutsLine => $"{_live.TimeoutsLeft(false)} · TOL · {_live.TimeoutsLeft(true)}";
    /// <summary>"BONUS" (a one-and-one in college) or "DBL BONUS" beside the side that shoots free throws on a common foul.</summary>
    public static string BonusLabel(int shots, bool oneAndOne) => shots == 0 ? "" : oneAndOne && shots == 1 ? "BONUS" : oneAndOne ? "DBL BONUS" : "BONUS";
    public string AwayBonus => NoBonusNow ? "" : BonusLabel(_live.BonusFor(homeShoots: false), _live.OneAndOne);
    public string HomeBonus => NoBonusNow ? "" : BonusLabel(_live.BonusFor(homeShoots: true), _live.OneAndOne);
    /// <summary>H471 (run 381): at a break inside regulation (a quarter's or the half's horn) the next period starts with no
    /// team fouls, so nobody is in the bonus: "BOTH IN THE BONUS" at halftime read last period's fouls.</summary>
    private bool NoBonusNow => _live.Complete || (_live.Clock <= 0 && _live.Period < _live.Result.Periods);
    public bool AwayInBonus => AwayBonus.Length > 0;
    public bool HomeInBonus => HomeBonus.Length > 0;
    // B2b (run 141): the jumbotron (the team comparison, live), the two "On the floor" panels with energy bars, the
    // offence and defence tags and the momentum chip. Presentation only: read from the box score and the engine.
    [ObservableProperty] private IReadOnlyList<Hardwood.Core.Engine.BoardRow> _board = Array.Empty<Hardwood.Core.Engine.BoardRow>();
    /// <summary>The rows the jumbotron shows (all but FG%, which the FG line's light already says).</summary>
    [ObservableProperty] private IReadOnlyList<JumboRow> _jumboRows = Array.Empty<JumboRow>();
    partial void OnBoardChanged(IReadOnlyList<Hardwood.Core.Engine.BoardRow> value) => JumboRows = value.Where(b => b.Label != "FG%").Select(b => new JumboRow(b)).ToList();
    [ObservableProperty] private IReadOnlyList<FloorPanelRow> _awayFloor = Array.Empty<FloorPanelRow>();
    [ObservableProperty] private IReadOnlyList<FloorPanelRow> _homeFloor = Array.Empty<FloorPanelRow>();
    [ObservableProperty] private Hardwood.Core.Engine.MomentumRead _momentum = new(0, "EVEN");
    /// <summary>The jumbotron's title: the half and clock in play, the break's name at a break, FINAL at the end.</summary>
    public string BoardTitle => _live.Complete || BetweenPeriods ? BugPeriod
        : _live.Period == 0 ? "TIP-OFF" : $"{BugPeriod} · {BugClock}";
    public string AwayFloorTitle => $"ON THE FLOOR · {AwayName}";
    public string HomeFloorTitle => $"ON THE FLOOR · {HomeName}";
    /// <summary>The momentum bar is <see cref="MomentumBar"/> wide: the away colour from the left, the home colour from the right.</summary>
    public const double MomentumBar = 296;
    public double MomentumHomeWidth => MomentumBar * Hardwood.Core.Engine.ArenaBoard.HomeShare(Momentum);
    public double MomentumAwayWidth => MomentumBar - MomentumHomeWidth;
    partial void OnMomentumChanged(Hardwood.Core.Engine.MomentumRead value) { OnPropertyChanged(nameof(MomentumHomeWidth)); OnPropertyChanged(nameof(MomentumAwayWidth)); }
    /// <summary>Which side has the ball in the play shown (home attacks the right-hand basket).</summary>
    public bool HomeOffence => MatchFrame?.HomeOffense ?? true;
    /// <summary>No ball between periods or after the final: the tags then just name the sides (code review, run 141).</summary>
    private bool NoBall => _live.Complete || BetweenPeriods;
    public string AwayTag => NoBall ? AwayName : $"{(HomeOffence ? "DEFENCE" : "OFFENCE")} · {AwayName}";
    public string HomeTag => NoBall ? HomeName : $"{(HomeOffence ? "OFFENCE" : "DEFENCE")} · {HomeName}";
    public bool AwayOnOffence => !NoBall && !HomeOffence;
    public bool HomeOnOffence => !NoBall && HomeOffence;
    /// <summary>The side with the ball has its tag lit; the defence's is dimmed.</summary>
    public double AwayTagOpacity => AwayOnOffence || NoBall ? 1 : 0.6;
    public double HomeTagOpacity => HomeOnOffence || NoBall ? 1 : 0.6;

    private void UpdateBoard()
    {
        var r = _live.Result;
        // Code review (run 141): only hand the views new lists when something changed, so the rows aren't rebuilt every tick.
        var board = Hardwood.Core.Engine.ArenaBoard.Compare(r);
        if (!board.SequenceEqual(Board)) Board = board;
        IReadOnlyList<FloorPanelRow> Five(TeamBox box, IReadOnlyList<Player> five) => Hardwood.Core.Engine.ArenaBoard
            .OnFloor(box, five, _live.EnergyOf, _live.FoulsToFoulOut, _live.SubOutEnergy).Select(x => new FloorPanelRow(x)).ToList();
        var away = Five(r.Away, _live.AwayOnCourt);
        if (!away.SequenceEqual(AwayFloor)) AwayFloor = away;
        var home = Five(r.Home, _live.HomeOnCourt);
        if (!home.SequenceEqual(HomeFloor)) HomeFloor = home;
        Momentum = Hardwood.Core.Engine.ArenaBoard.Momentum(r);
        foreach (var n in BoardProps) OnPropertyChanged(n);
    }
    private static readonly string[] BoardProps = { nameof(BoardTitle), nameof(HomeOffence), nameof(AwayTag), nameof(HomeTag), nameof(AwayOnOffence), nameof(HomeOnOffence), nameof(AwayTagOpacity), nameof(HomeTagOpacity) };

    private static readonly string[] BugProps = { nameof(BugPeriod), nameof(BugClock), nameof(AwayFouls), nameof(HomeFouls), nameof(TimeoutsLine), nameof(AwayBonus), nameof(HomeBonus),
        nameof(AwayInBonus), nameof(HomeInBonus), nameof(AwayRank), nameof(HomeRank), nameof(AwayRanked), nameof(HomeRanked) };

    partial void OnRunningChanged(bool value) { UpdateBed(); OnPropertyChanged(nameof(MotionMs)); OnPropertyChanged(nameof(PlayPauseText)); OnPropertyChanged(nameof(PlayPauseIcon)); OnPropertyChanged(nameof(CanStep)); }
    partial void OnCompleteChanged(bool value)
    {
        OnPropertyChanged(nameof(SlotLine));   // run 585: a group record on the bug is out of date once this one is played
        OnPropertyChanged(nameof(PlayPauseText)); OnPropertyChanged(nameof(CanStep)); OnPropertyChanged(nameof(TickerTag)); OnPropertyChanged(nameof(TakeOverInPanel));
        // H471 (run 382 review): the header's plan tags read Complete; nothing else raises them after the last frame.
        OnPropertyChanged(nameof(OffenceTagHome)); OnPropertyChanged(nameof(OffenceTagAway)); OnPropertyChanged(nameof(OurTag)); OnPropertyChanged(nameof(TheirTag));
        if (value) TickShouts();   // run 545
        if (value) Refresh();   // H71: the top bar's line turns to the result
        UpdateBed();
    }

    /// <summary>While paused: play one possession and stop (the tracker's step control).</summary>
    [RelayCommand]
    public void StepOne()
    {
        if (Complete || Running) return;
        ClosePregame(); PassIntro(); PixelHonour = null;   // visual runs V10, V18
        EndBreakCard();
        string said = LeaveTimeout();   // run 549
        // M1: finish the possession on screen, or play the next one straight to its end.
        // Review (run 148): a possession paused mid-play jumps to its end too.
        if (_script == null) { _stepping = true; try { BeginPossession(); } finally { _stepping = false; } }
        if (InTimeout) return;   // run 549: stopped at the whiteboard
        if (_script != null) _scriptT = _script.Length;
        SkipSound();   // M6: a step jumps; its reactions aren't played late
        ShowFrame();
        FinishPossession();
        if (!Complete && !Running && !ShowBreak) Status = (said.StartsWith("No play", StringComparison.Ordinal) ? $"{said} " : "") + "Stepped one possession. Step again, or press Play.";
    }
    public bool CanStep => !Complete && !Running;

    /// <summary>After a possession has played out (or been stepped): the final, or a break, or play on.</summary>
    private void AfterStep(bool periodEnded)
    {
        if (_live.Complete)
        {
            _timer.Stop(); Running = false; Complete = true;
            RestoreRead();
            Status = $"Final: {AwayName} {AwayScore}, {HomeName} {HomeScore}. Continue to {(Watching ? "leave the game" : "record the result and move on")}.";
            if (OpenTrophy()) return;   // visual run V10: the boards come up after it
            ShowBreakCard(final: true);
            OpenFinal();   // run 513
        }
        else if (periodEnded && PauseAtBreaks)
        {
            // Match day part 3: the broadcast stops at the break for a recap card; press Play to go on.
            _timer.Stop(); Running = false;
            ShowBreakCard(final: false);
            Status = Watching ? "Break in play. Press Play for the next period." : "Break in play. Make changes now, or press Play for the next period.";
        }
    }

    // Match day part 3: the break card (end of a period, halftime, final).
    [ObservableProperty] private bool _pauseAtBreaks = true;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCall))] private bool _showBreak;
    /// <summary>H57 (run 86): put the break card away to see the court again.</summary>
    [RelayCommand] private void HideBreak() => ShowBreak = false;
    [ObservableProperty] private string _breakTitle = "";
    [ObservableProperty] private string _breakLine = "";
    [ObservableProperty] private List<Hardwood.Desktop.Controls.Chip> _breakChips = new();

    /// <summary>Fill the break card: the period just played, the leaders so far, and (at the final) the game's highlights.</summary>
    public void ShowBreakCard(bool final)
    {
        var r = _live.Result;
        int period = r.CurrentPeriod;
        // The period that just ended is the last "End of period" in the log.
        var endLine = _live.Log.LastOrDefault(l => l.Contains("End of period"));
        if (endLine != null && int.TryParse(endLine.Split("End of period ")[1].Split(':')[0], out var ended)) period = ended;
        BreakTitle = final ? (r.Overtimes > 0 ? $"Final ({(r.Overtimes == 1 ? "OT" : $"{r.Overtimes}OT")})" : "Final")
                   : period * 2 == r.Periods ? "Halftime"
                   : $"End of {Hardwood.Core.Engine.GameFlow.PeriodName(r, period)}";
        BreakLine = _live.Log.LastOrDefault(l => l.Contains("quarter goes") || l.Contains("half goes") || l.Contains("is even") || l.Contains("Overtime goes"))?.Split("  ", 2).Last() ?? "";
        var chips = new List<Hardwood.Desktop.Controls.Chip>();
        foreach (var box in new[] { r.Away, r.Home })
        {
            var top = box.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Points).FirstOrDefault();
            if (top != null) chips.Add(new($"{box.Team.Abbreviation} leader", Hardwood.Core.Presentation.GameCalls.Pts(top.Points), $"{top.Player.Name} · {top.Rebounds} reb · {top.Assists} ast", "team"));
        }
        string Pct(TeamBox b) => b.FGA == 0 ? "-" : $"{100.0 * b.FGM / b.FGA:0}%";
        chips.Add(new("Shooting", $"{Pct(r.Away)} · {Pct(r.Home)}", $"{r.Away.Team.Abbreviation} · {r.Home.Team.Abbreviation} from the field", "info"));
        if (!final) chips.Add(new("Win chance", WinChance, "heading into the next period", "info"));   // H71 (review): not on the final card
        bool halftime = !final && period * 2 == r.Periods;
        ReadSuggestion = null;
        if (!final && !Watching && _live.HalftimeRead(Us) is var (cs, cd))
        {
            // The in-game read (#268): what the other bench is really running, and the assistant's counter, worked out
            // exactly as Continue does at halftime (the players still able to play).
            bool already = cs == Us.Tactic.System && cd == Us.Tactic.Scheme;
            if (halftime && !already)
                // D75 A (run 69): at halftime the read is a one-click suggestion instead of a chip.
                ReadSuggestion = (cs, cd);
            else
                chips.Add(new($"{Them.Abbreviation} tactics", already ? "Countered" : "Switch?",
                    $"They run {N(Them.Tactic.System)} and {D(Them.Tactic.Scheme)}. " + (already ? "You're in the counter." : $"Counter: {N(cs)} and {D(cd)}."),
                    already ? "good" : "warn"));
        }
        if (final)
            foreach (var h in Hardwood.Core.Engine.GameHighlights.For(r, final: true, max: 3))
                chips.Add(new(h.Title, h.Value, h.Detail, h.Tone));
        BreakChips = chips;
        // B4a: at halftime the studio desk comes on first, unless the shows are skipped. B4b (run 145): so does the postgame
        // show at the final.
        PostgameDesk = final;
        if (halftime && AppSettings.Current.StudioShow && !IsNationalGame && !Watching)   // W1 (run 583): the desk talks about your club
        {
            var wp = Hardwood.Core.Engine.GameFlow.WinProbability(r);
            double home = wp.Count == 0 ? 0.5 : wp[^1].Percent / 100.0;
            HalftimeReel = new DeskReelViewModel(Session.StudioHalftime(r, home, t => _live.HalftimeRead(t), _played), r.Away.Team, r.Home.Team, "Halftime", Hardwood.Desktop.Audio.StudioSpeech.ForShows());
            DeskShown = true;
        }
        else if (final && AppSettings.Current.StudioShow && !IsNationalGame && !Watching)
        {
            HalftimeReel = new DeskReelViewModel(Session.StudioPostgame(r, _played), r.Away.Team, r.Home.Team, "Postgame", Hardwood.Desktop.Audio.StudioSpeech.ForShows());
            DeskShown = true;
        }
        else { HalftimeReel = null; DeskShown = false; }
        // K65 (run 354): the assistant's read goes on as it does on Continue (after the desk, which talks about the first
        // half's plans); Undo takes it off. With a plan you changed yourself, or the read off in Tactics, it's only offered.
        if (halftime && !Watching) _live.TakeHalftimeRead(Us);   // (the engine takes both benches' as the half opens)
        ClearPop();   // review: no pop-up beside a break card
        if (halftime) OpenHalf();   // run 514: the halftime comparison over the desk, which waits quietly behind it
        SyncRead();
        UpdateRead();
        _breakCardUp = true;
        Sheet = -1;
        ShowBreak = true;
        OnPropertyChanged(nameof(DeskUp)); OnPropertyChanged(nameof(CardUp)); OnPropertyChanged(nameof(DeskSpan));
    }

    private static string N(OffensiveSystem x) => Systems.Name(x).ToLower();
    private static string D(DefensiveScheme x) => Systems.Name(x).ToLower();

    // D75 A (run 69): the halftime read as a suggestion on the halftime card, applied with one click.
    /// <summary>The counter the assistant suggests at this halftime, or null (not halftime, or you're already in it).</summary>
    public (OffensiveSystem System, DefensiveScheme Scheme)? ReadSuggestion { get; private set; }
    /// <summary>Your own system and scheme under the read (the engine keeps them): put back when the game ends.</summary>
    private (OffensiveSystem System, DefensiveScheme Scheme)? _beforeRead;
    /// <summary>You pressed Apply yourself (else the assistant switched for you, K65).</summary>
    private bool _readByYou;
    [ObservableProperty] private bool _hasReadSuggestion;
    [ObservableProperty] private bool _readApplied;
    [ObservableProperty] private string _readTitle = "";
    [ObservableProperty] private string _readLine = "";
    [ObservableProperty] private string _readNote = "";
    public bool CanApplyRead => HasReadSuggestion && !ReadApplied;
    partial void OnHasReadSuggestionChanged(bool value) => OnPropertyChanged(nameof(CanApplyRead));
    partial void OnReadAppliedChanged(bool value) => OnPropertyChanged(nameof(CanApplyRead));

    /// <summary>Run 309 (T5): the read as the rail's two boxes ("OFFENCE  Motion → Pace and space"); its sentences in tooltips.</summary>
    [ObservableProperty] private IReadOnlyList<TacticWord> _readWords = Array.Empty<TacticWord>();
    [ObservableProperty] private string _readNoteTip = "";

    private static string R(OffensiveSystem x) => Hardwood.Core.Presentation.RailWords.Name(x);
    private static string R(DefensiveScheme x) => Hardwood.Core.Presentation.RailWords.Name(x);

    private void UpdateRead()
    {
        HasReadSuggestion = ReadSuggestion != null || ReadApplied;
        if (!HasReadSuggestion) { ReadWords = Array.Empty<TacticWord>(); return; }
        var t = Them.Tactic;
        var ink = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#E0A93B"));
        ReadLine = $"{Them.Abbreviation} run {R(t.System)} · {R(t.Scheme)}";
        if (ReadApplied && _applied is { } a)
        {
            ReadTitle = "Assistant's read: applied";
            // Review (run 354): what you picked yourself after the read isn't the read's any more.
            string who = _readByYou ? "You" : "Your assistant";
            var on = new List<TacticWord>();
            if (Us.Tactic.System == a.System) on.Add(new TacticWord("OFFENCE", R(a.System), $"{who} switched to {N(a.System)} against their {D(t.Scheme)}.", ink));
            if (Us.Tactic.Scheme == a.Scheme) on.Add(new TacticWord("DEFENCE", R(a.Scheme), $"{who} switched to {D(a.Scheme)} against their {N(t.System)}.", ink));
            if (on.Count == 0) ReadTitle = "Assistant's read: replaced by your plan";
            ReadWords = on;
            // Run 378: what you change in a game is for that game, so the plan from before the tip is what comes back.
            var b = _beforeRead ?? (Us.Tactic.System, Us.Tactic.Scheme);
            var then = (System: _changed.Contains("system") ? _before!.Own.System : Us.Tactic.System == a.System ? b.System : Us.Tactic.System,
                        Scheme: _changed.Contains("scheme") ? _before!.Own.Scheme : Us.Tactic.Scheme == a.Scheme ? b.Scheme : Us.Tactic.Scheme);
            ReadNote = $"Second half only · then {R(then.System)} · {R(then.Scheme)}";
            ReadNoteTip = $"For the second half only: after the game your tactics are {N(then.System)} and {D(then.Scheme)}.";
            return;
        }
        var (cs, cd) = ReadSuggestion!.Value;
        var words = new List<TacticWord>();
        if (cs != Us.Tactic.System) words.Add(new TacticWord("OFFENCE", $"{R(Us.Tactic.System)} → {R(cs)}", $"Our players suit {N(cs)} against their {D(t.Scheme)}.", ink));
        if (cd != Us.Tactic.Scheme) words.Add(new TacticWord("DEFENCE", $"{R(Us.Tactic.Scheme)} → {R(cd)}", $"Our players suit {D(cd)} against their {N(t.System)}.", ink));
        ReadWords = words;
        ReadTitle = "Assistant's halftime read";
        ReadNote = "Second half only";
        ReadNoteTip = Us.Tactic.HalftimeAdjust && !Us.Tactic.Auto
            ? "You've made the call on tonight's plan, so the switch is up to you. Second half only."
            : "Second half only: your Tactics page keeps your own plan.";
    }

    private (OffensiveSystem System, DefensiveScheme Scheme)? _applied;

    /// <summary>Apply the assistant's halftime read for the second half (D75 A).</summary>
    [RelayCommand]
    public void ApplyRead()
    {
        if (ReadSuggestion is not { } s || ReadApplied) return;
        _readByYou = true;
        _live.ApplyRead(Us, s.System, s.Scheme);
        SyncRead();
        // The chip strip's read is the same; no need to rebuild it.
        Status = $"Second half: OFFENCE {R(s.System)} · DEFENCE {R(s.Scheme)}. Press Play to go on.";
    }

    /// <summary>K65 (run 354): the card and the live controls follow the read the engine has in force (put on by you, by the
    /// halftime card, or as the second half opened with no card shown).</summary>
    private void SyncRead()
    {
        var on = _live.ReadInForce(Us);
        if (on?.Read == _applied && on != null == ReadApplied) return;
        _beforeRead = on?.Own; _applied = on?.Read;
        EndPlanCounts();   // run 543
        DropTip(); _planAt = _possIndex;   // run 545: his own read gets its chance before he offers another
        ReadApplied = on != null;
        if (on == null) _readByYou = false;
        OnPropertyChanged(nameof(OffenseChoice)); OnPropertyChanged(nameof(DefenseChoice)); NotifyRail();
        UpdateRead(); UpdateBenchRow();
    }

    /// <summary>Take the read back off and return to your own plan.</summary>
    [RelayCommand]
    public void UndoRead()
    {
        if (!ReadApplied) return;
        RestoreRead();
        Status = $"Back to your plan: OFFENCE {R(Us.Tactic.System)} · DEFENCE {R(Us.Tactic.Scheme)}.";
    }

    /// <summary>
    /// Put your own system and scheme back (at Undo, or when the game ends, so the read is for the second half only, as on
    /// Continue). Anything you changed yourself after applying it is kept.
    /// </summary>
    public void RestoreRead()
    {
        _live.EndRead(Us);
        SyncRead();
    }
    /// <summary>H121 (run 228): the scoreboard's period line says what its numbers are: "By quarter: SAS 28 31 · SEA 25 30"
    /// ("By half" in college; overtime periods follow the last one). It was two bare rows of numbers.</summary>
    public static string PeriodLineFor(string away, IEnumerable<int> awayPts, string home, IEnumerable<int> homePts, int periods) =>
        $"{(periods == 2 ? "By half" : "By quarter")}:  {away} {string.Join(" ", awayPts)}   |   {home} {string.Join(" ", homePts)}";


    /// <summary>H71 (run 106): the top bar talks about the game on screen ("Now: vs GSW · Q2"), not "Next:" about it, and gives
    /// the result after the final. The real next game comes back when Continue records this one.
    /// H555 (run 432): the live line carries the game's score ("Now: 50-48 vs GSW · Q2"), so the season record beside it
    /// (0-0 on opening night) is never read as the score. It is no longer than the final's line.</summary>
    public static string TopBarLine(bool home, string opponent, string period, bool final, int us, int them) =>
        final ? $"Final: {(us > them ? "W" : "L")} {us}-{them} {(home ? "vs" : "at")} {opponent}"
              : $"Now: {us}-{them} {(home ? "vs" : "at")} {opponent} · {period}";

    /// <summary>H106 (run 112): the top bar's record once the final is on screen, before Continue records the game.</summary>
    public static string RecordAfter(int wins, int losses, bool won) => won ? $"{wins + 1}-{losses}" : $"{wins}-{losses + 1}";

    /// <summary>The ticker's tag: LIVE during the game, FINAL after it (H71).</summary>
    public string TickerTag => Complete ? "FINAL" : "LIVE";

    public override void Refresh()
    {
        AwayScore = _live.AwayScore; HomeScore = _live.HomeScore;
        if (_script == null) { BarAwayScore = AwayScore; BarHomeScore = HomeScore; BarClock = BugClock; BarPeriod = BugPeriod; _playsShown = _live.Result.Plays.Count; ShowShotClock(); }
        // Run 144 (broadcast check): the top scoreboard read "H2 0:00" at halftime (the arena's bug was fixed in run 141).
        // Run 145: it read "H2 0:00" at the final too.
        string? breakText = _live.Complete ? (_live.Result.Overtimes == 0 ? "FINAL" : _live.Result.Overtimes == 1 ? "FINAL/OT" : $"FINAL/{_live.Result.Overtimes}OT")
            : BetweenPeriods ? ((_live.Period - 1) * 2 == _live.Result.Periods ? "HALFTIME" : "BREAK") : null;
        Clock = breakText ?? $"{_live.PeriodText}  {_live.ClockText}";
        foreach (var n in PanelBugProps) OnPropertyChanged(n);
        foreach (var n in BugProps) OnPropertyChanged(n);   // M1: the score bar on every game reads these
        OnPropertyChanged(nameof(TimeoutButtonText)); OnPropertyChanged(nameof(CanCallTimeout));
        Shell.Guide.LiveTick();
        var r = _live.Result;
        PeriodLine = PeriodLineFor(AwayName, r.Away.PointsByPeriod, HomeName, r.Home.PointsByPeriod, r.Periods);
        if (Watching) Shell.NextGameText = WatchLine(breakText == "HALFTIME" ? "Halftime" : _live.Period == 0 ? "Q1" : _live.PeriodText);
        else
        Shell.NextGameText = TopBarLine(r.Home.Team == Us || r.Neutral, (r.Home.Team == Us ? r.Away : r.Home).Team.Abbreviation, breakText == "HALFTIME" ? "Halftime" : _live.Period == 0 ? (r.Periods == 2 ? "H1" : "Q1") : _live.PeriodText, _live.Complete,
            r.Home.Team == Us ? HomeScore : AwayScore, r.Home.Team == Us ? AwayScore : HomeScore);
        // H106 (run 112): with FINAL on screen the bar said "1-0 · Final: L 123-129"; the record counts this game already.
        if (_live.Complete && Session.Employed && Session.LiveGameCountsInRecord)
            Shell.RecordText = RecordAfter(Session.MyRecord.Wins, Session.MyRecord.Losses, (r.Home.Team == Us ? HomeScore : AwayScore) > (r.Home.Team == Us ? AwayScore : HomeScore));

        var ourBox = r.Home.Team == Us ? r.Home : r.Away;
        var theirBox = ourBox == r.Home ? r.Away : r.Home;
        var ourFloor = (r.Home.Team == Us ? _live.HomeOnCourt : _live.AwayOnCourt).ToHashSet();
        foreach (var row in OurPlayers)
        {
            var l = ourBox.LineFor(row.Player);
            row.OnCourt = ourFloor.Contains(row.Player);
            row.Line = $"{l.Minutes:0} min · {l.Points} pts · {l.Rebounds} reb · {l.Assists} ast · {l.Fouls} pf{(l.FouledOut ? " · OUT" : "")}";
        }
        var theirFloor = r.Home.Team == Us ? _live.AwayOnCourt : _live.HomeOnCourt;
        TheirFloor.Clear();
        foreach (var p in theirFloor)
        {
            var l = theirBox.LineFor(p);
            TheirFloor.Add(new OnCourtRow { Player = p, OnCourt = true, Line = $"{l.Points} pts · {l.Rebounds} reb · {l.Assists} ast · {l.Fouls} pf" });
        }
        // Keep the lineup pickers in sync with who is actually out there (H55, run 86): after every play, Step, Sim to end
        // and the final, unless the user has changed a picker since the last sync (while paused) or an applied five is
        // still waiting for the next dead ball.
        if (ShouldSyncLineup(Running, _live.Complete, _live.LineupPending(Us), LineupEdited))
            SyncLineup(ourFloor.OrderBy(p => p.PrimaryPosition).Take(5).ToList());

        UpdateSubChip();
        var log = _live.Log;
        for (; _logShown < log.Count; _logShown++) Log.Insert(0, log[_logShown]);

        // Game flow: chart, quarter splits, shots and run alerts.
        FlowVersion++;
        WinChance = GameFlowInfo.WinChance(r);
        Splits = GameFlowInfo.Splits(r);
        AwayZoneAttempts = ZoneSum(r.Away, l => l.ZoneAttempts); AwayZoneMakes = ZoneSum(r.Away, l => l.ZoneMakes);
        HomeZoneAttempts = ZoneSum(r.Home, l => l.ZoneAttempts); HomeZoneMakes = ZoneSum(r.Home, l => l.ZoneMakes);
        UpdateBox();
        UpdateBoard();
        Highlights = GameHighlights.For(r, final: _live.Complete, max: 4);
        TeamStats = GameFlowInfo.TeamStats(r);
        var facts = GameHighlights.Ticker(r);
        if (++_tickerTicks >= TickerEvery) { _tickerTicks = 0; _tickerIndex++; }
        Ticker = facts.Count == 0 ? "Tip-off: the ticker fills in as the game goes." : facts[_tickerIndex % facts.Count];
        var run = GameFlow.CurrentRun(r);
        RunAlert = run == null ? null : $"{run.Team} on {Hardwood.Core.Presentation.Articles.With(run.Score)} run";
        // Call each run out in the play by play once, the first time it qualifies.
        if (run != null)
        {
            string key = $"{run.Team}@{run.StartElapsed:0.0}";
            if (key != _lastRunKey) { _lastRunKey = key; Log.Insert(0, $"{_live.PeriodText} {_live.ClockText}  >> {RunAlert}"); }
        }
        while (Log.Count > 300) Log.RemoveAt(Log.Count - 1);
        UpdateCourtTicker();   // run 514
        UpdateMomentum();
        UpdateStats();
        UpdateStar();
        UpdatePanel();
    }

    // What the pickers last showed from the floor (or the five last applied): a picker that differs is the user's edit.
    private readonly Player?[] _lastSynced = new Player?[5];
    public bool LineupEdited => Lineup.Select((s, i) => s.Selected != _lastSynced[i]).Any(d => d);

    /// <summary>H55: the pickers follow the floor while the game runs and at the final; while paused they follow it too,
    /// unless the user has changed one; and never while an applied five is still waiting to go in.</summary>
    public static bool ShouldSyncLineup(bool running, bool complete, bool pending, bool edited) =>
        complete || (!pending && (running || !edited));

    private void SyncLineup(IReadOnlyList<Player> floor)
    {
        for (int i = 0; i < 5; i++)
        {
            var p = i < floor.Count ? floor[i] : null;
            // A player the picker can't list (hurt but dressed) shows as empty, and that isn't counted as an edit.
            if (p != null && !Lineup[i].Options.Contains(p)) p = null;
            if (Lineup[i].Selected != p) Lineup[i].Selected = p;
            _lastSynced[i] = p;
        }
    }

    public static int[] ZoneSum(TeamBox b, Func<PlayerLine, int[]> f)
    {
        var z = new int[5];
        foreach (var l in b.Lines) { var a = f(l); for (int i = 0; i < 5; i++) z[i] += a[i]; }
        return z;
    }

    [RelayCommand]
    public void PlayPause()
    {
        if (Complete) return;
        if (Running) { _timer.Stop(); Running = false; Status = Watching ? "Paused." : "Paused. Change your lineup or tactics, then press Play."; }
        else { ClosePregame(); _sw.Restart(); _lastFrame = TimeSpan.Zero; _timer.Start(); Running = true; Status = ""; EndBreakCard(); if (LeaveTimeout() is { Length: > 0 } said) Status = said; }
    }

    /// <summary>Skip the ticker to its next fact.</summary>
    [RelayCommand]
    public void NextFact()
    {
        var facts = GameHighlights.Ticker(_live.Result);
        _tickerIndex++; _tickerTicks = 0;
        Ticker = facts.Count == 0 ? Ticker : facts[_tickerIndex % facts.Count];
    }

    [RelayCommand]
    public void CycleSpeed() => SpeedIndex = (SpeedIndex + 1) % (KeySpeed + 1);

    [RelayCommand]
    public void ApplyLineup()
    {
        if (Complete || LastTrip()) return;
        var five = Lineup.Select(s => s.Selected).Where(p => p != null).Distinct().ToList();
        if (five.Count < 5) { Status = "Pick five different players."; return; }
        // H55: say who can't go in, rather than quietly sending four.
        var ourBox = _live.Result.Home.Team == Us ? _live.Result.Home : _live.Result.Away;
        var out_ = five.Where(p => ourBox.LineFor(p!).FouledOut).ToList();
        if (out_.Count > 0) { Status = $"{string.Join(", ", out_.Select(p => Nm(p!)))} fouled out: pick someone else."; return; }
        AskFor(five!);
        Status = Running ? "Lineup goes in at the next dead ball." : "Lineup set; it goes in at the next dead ball once you press Play.";
    }

    [RelayCommand]
    public void SimToEnd()
    {
        _timer.Stop(); Running = false; PassIntro();
        LeaveTimeout(); _open = null;   // run 549
        SkipSound();
        ClearPop();   // run 514
        _script = null;
        // Run 545: the shouts wear off in the rest of the game as they would on screen.
        while (_shouts.Count > 0 && !_live.Complete) { WearOffShouts(simmed: true); if (!_live.Step()) break; }
        _live.Finish();
        ReadEnergy();   // run 541
        RestoreRead();
        Refresh();
        Complete = true;
        Status = $"Final: {AwayName} {AwayScore}, {HomeName} {HomeScore}.";
        CallTheResult();
        UpdatePanel();
        if (OpenTrophy(simmed: true)) return;   // visual run V10
        ShowBreakCard(final: true);
        OpenFinal();   // run 513
    }

    /// <summary>H997 (run 584): the career is left with your game over and its box score on screen: the result is kept and the day closed, as
    /// Continue does it. A game still being played isn't: it is saved as it was before the tip-off, and starts again.</summary>
    public void LeaveFinished()
    {
        if (Watching || _left || !_live.Complete) return;
        _left = true;
        _timer.Stop();
        ReleaseAudio();
        Session.FinishLiveDay(_live, _played);
    }

    [RelayCommand]
    public void Continue()
    {
        _timer.Stop(); PassIntro(); Moment = null;
        if (Watching) { ContinueWatching(); return; }
        if (_left) { Shell.Navigate("Home"); return; }   // H997 (run 584): the day is closed (Back from the box score comes here): once is enough
        while (_shouts.Count > 0 && !_live.Complete) { WearOffShouts(simmed: true); if (!_live.Step()) break; }
        if (!_live.Complete) _live.Finish();
        RestoreRead();
        ClearShouts();   // M3: shouts are for this game only
        ReleaseAudio();  // M6: the crowd goes home
        _left = true;
        if (Shell.OpenWatch(_live, _played, Brand)) return;   // W1 (run 583): the other game you asked for, then the day closes
        Session.FinishLiveDay(_live, _played);
        Shell.AfterTick();
        Shell.ShowBoxScore(_live.Result, Brand);
    }
}
