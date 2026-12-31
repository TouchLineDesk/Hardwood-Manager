using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 355: a player on the floor in the Subs tab: his condition (the engine's energy) and his fouls.</summary>
public sealed record LiveFloorRow(Player Player, string Name, int Cond, IBrush CondFg, string Fouls, IBrush FoulFg, string Line)
{
    public const double BarMax = 84;
    public double BarWidth => Math.Max(3, BarMax * Cond / 100.0);
    public string CondText => $"{Cond}%";
    /// <summary>Run 541: what the disc's rim says (your five only; null shows no tip).</summary>
    public string? Tip { get; init; }
}
/// <summary>Run 355: a player on the bench: press to send him in for the most tired man on the floor.</summary>
public sealed record LiveBenchRow(Player Player, string Name, string Line, string Action, IBrush ActionFg, bool Enabled, string Tip, IRelayCommand Pick)
{
    public bool HasAction => Action.Length > 0;
}
/// <summary>Run 355: one line of the Stats tab, your side on the left: green when you lead it, red when they do.</summary>
public sealed record LiveStatRow(string Us, string Label, string Them, Avalonia.Controls.GridLength UsShare, Avalonia.Controls.GridLength ThemShare, IBrush UsFg)
{
    /// <summary>H682 (bug run B8): who leads a line, without telling green from red: 1 your side, -1 theirs, 0 level. The leader's number is bold.</summary>
    public int Lead { get; init; }
    public FontWeight UsWeight => Lead >= 0 ? FontWeight.ExtraBold : FontWeight.Normal;
    public FontWeight ThemWeight => Lead <= 0 ? FontWeight.ExtraBold : FontWeight.Normal;
    public double UsFade => Lead >= 0 ? 1 : 0.7;
    public double ThemFade => Lead <= 0 ? 1 : 0.7;
}
/// <summary>Run 355: one line of the play-by-play: the clock, the side's colour, the words and the score after a basket.</summary>
public sealed record LivePlayRow(string Time, IBrush Side, string Text, string Score);
/// <summary>Run 355: one minute of the momentum strip: up and green for your points over theirs, down and red for theirs.</summary>
public sealed record MomentumBarRow(double Up, double Down, string Tip);
/// <summary>Run 355: a timeout pip, lit while it's left.</summary>
public sealed record TimeoutPip(IBrush Fill);
/// <summary>Run 355: a top performer's name and line.</summary>
public sealed record PerformerRow(Player Player, string Name, string Line);

/// <summary>
/// Run 355 (queue item 8, Danny's match-night mock-up, "Live court" artboard, approved Dec 5): one right panel with four
/// tabs (Calls, Subs, Stats, Plays) in place of the controls' column, the eight drawer tabs and the drawer. The box score,
/// the shot charts and the game flow are sheets over the court, opened from Stats. Presentation only, except that Sub in
/// asks the engine for a five exactly as Apply lineup does.
/// </summary>
public sealed partial class LiveGameViewModel
{
    private static IBrush Hex(string c) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse(c));
    private static readonly IBrush LvGold = Hex("#C9A24A"), LvGoldText = Hex("#E2C172"), LvDim = Hex("#2C3340"), LvMuted = Hex("#9AA3B2"), LvGreen = Hex("#22C55E"), LvAmber = Hex("#F59E0B"),
        LvRed = Hex("#EF4444"), LvGreenText = Hex("#7FDCA0"), LvRedText = Hex("#F3A0A0"), LvAmberText = Hex("#F0C56A"), LvGrey = Hex("#6B7383");

    // ---------------------------------------------------------------- the tabs and the sheets
    public const int CallsTab = 0, SubsTab = 1, StatsTab = 2, PlaysTab = 3, MatchupsTab = 4, TheirsTab = 5;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCalls), nameof(IsSubs), nameof(IsStats), nameof(IsPlays), nameof(IsMatchups), nameof(IsTheirs))]
    private int _panelTab;
    public bool IsCalls => PanelTab == CallsTab;
    public bool IsSubs => PanelTab == SubsTab;
    public bool IsStats => PanelTab == StatsTab;
    public bool IsPlays => PanelTab == PlaysTab;
    public bool IsMatchups => PanelTab == MatchupsTab;
    public bool IsTheirs => PanelTab == TheirsTab;
    partial void OnPanelTabChanged(int value) => UpdatePanel();

    public const int BoxSheet = 0, ShotsSheet = 1, FlowSheet = 2;
    private static readonly string[] SheetNames = { "Box score", "Shot charts", "Game flow" };
    /// <summary>The sheet over the court (the box score, the shot charts, the game flow), or −1.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasCall), nameof(SheetOpen), nameof(PopVisible), nameof(CourtTickerVisible), nameof(ShowBox), nameof(ShowShots), nameof(ShowFlowSheet), nameof(SheetTitle))]
    private int _sheet = -1;
    public bool SheetOpen => Sheet >= 0;
    public bool ShowBox => Sheet == BoxSheet;
    public bool ShowShots => Sheet == ShotsSheet;
    public bool ShowFlowSheet => Sheet == FlowSheet;
    public string SheetTitle => SheetOpen ? SheetNames[Sheet] : "";
    partial void OnSheetChanged(int value)
    {
        if (value >= 0) { CloseQuick(); BenchMan = null; }   // run 543: one thing over the court at a time
        // A sheet and the break card share the court's place: opening one puts the other away ("Break card" brings it back).
        if (value >= 0 && ShowBreak) ShowBreak = false;
        if (value == BoxSheet) UpdateBox();
        if (value == FlowSheet) FlowVersion++;
    }

    /// <summary>Open a tab or a sheet by name; the open sheet's name again closes it.</summary>
    [RelayCommand]
    public void Open(string view)
    {
        if (Watching && view is ("calls" or "matchups")) return;   // W1 (run 583)
        if (view is not ("box" or "shots" or "flow")) ShowPanel();   // run 542: a folded panel opens for its tab
        
        switch (view)
        {
            case "calls": PanelTab = CallsTab; break;
            case "subs": PanelTab = SubsTab; break;
            case "stats": PanelTab = StatsTab; break;
            case "plays": PanelTab = PlaysTab; break;
            case "matchups": PanelTab = MatchupsTab; break;
            case "theirs": PanelTab = TheirsTab; break;
            case "box": Sheet = Sheet == BoxSheet ? -1 : BoxSheet; break;
            case "shots": Sheet = Sheet == ShotsSheet ? -1 : ShotsSheet; break;
            case "flow": Sheet = Sheet == FlowSheet ? -1 : FlowSheet; break;
        }
    }
    [RelayCommand] private void CloseSheet() { if (WhiteboardUp) SeeCourt(); else if (BenchMan != null) BenchMan = null; else if (QuickOpen) CloseQuick(); else Sheet = -1; }

    // ---------------------------------------------------------------- the score bug
    /// <summary>Run 356: who shows tonight's game and why, and its look.</summary>
    public BroadcastNight Night { get; private set; } = null!;
    public BroadcastLook Look { get; private set; } = null!;
    /// <summary>Run 357: the competition's mark under the channel's bug.</summary>
    public CompetitionBrand Brand { get; private set; } = null!;
    /// <summary>The slot line over the score ("HSN SATURDAY NIGHT BASKETBALL", "BAY STATE SPORTS · CELTICS LIVE").</summary>
    // K61 C (run 440): a rivalry is named over the score ("ESPN · BACKYARD BRAWL").
    public string SlotLine => _bigNight != null && !IsNationalGame && Session.World.College?.RivalryOf(HomeTeam.Id, AwayTeam.Id) is { } rv
        ? $"{SlotNow} · {rv.Title.ToUpperInvariant()}"
        : !IsNationalGame && !CollegeGameNow && Session.DerbyTitle(HomeTeam, AwayTeam) is { } derby ? $"{SlotNow} · {derby.ToUpperInvariant()}"   // L2 (run 475)
        : !IsNationalGame && !CollegeGameNow && Session.TableChip(HomeTeam, AwayTeam) is { Length: > 0 } chip ? $"{SlotNow} · {chip}"   // L10 (run 494): your place in the division
        : IsNationalGame && NationStakes.Length > 0 && !(Complete && Hardwood.Core.Season.GameSession.IsRecordChip(NationStakes)) ? $"{SlotNow} · {NationStakes}"   // N2 (run 585): what a national game is for
        : SlotNow;
    /// <summary>K82 (bug run B9): once a series game is over the bug has the series as it now stands: it read "SET LEAD 1-0" under a final that took
    /// the series 2-0.</summary>
    private string SlotNow => Complete && _seriesTip is { } st ? Hardwood.Core.Season.GameSession.SlotAfter(Night.Slot, st, HomeTeam, AwayTeam, _live.HomeScore > _live.AwayScore) : Night.Slot;
    /// <summary>N2 (run 585): read once: the finished game is in the record before the page closes.</summary>
    private string NationStakes => _nationStakes ??= Session.NationChip();
    private string? _nationStakes;
    public string NetworkTip => $"{Look.Name} · {(Night.OnNationalTv ? "national TV" : Night.Small ? "the club's own stream" : "regional TV")}";
    /// <summary>H805 (run 544): the ink for the colour it is printed on, the club's own (<see cref="HomeBrush"/>). It was picked for
    /// the kit, which turns dark for a light club: the Spurs' score was white on their silver.</summary>
    public IBrush HomeInk => new SolidColorBrush(BugInkOn(HomeTeam.PrimaryColor));
    public static Color BugInkOn(string background) => ThemeService.ReadableOn(Color.Parse(background), Colors.White);
    /// <summary>H462 (run 373): white, like the away score: a club's blue or grey didn't read on the dark box.</summary>
    public IBrush AwayInk => Brushes.White;
    /// <summary>H460 (run 373): a surname, with an initial (or the first name) when someone shares it; K76 (run 467): over
    /// both rosters, as the engine's lines say it (Portland's Z. Hunt against Auburn's C. Hunt).</summary>
    private string Nm(Player p) => CallsTonight.Of(p);
    private CallNames? _callsTonight;
    private CallNames CallsTonight => _callsTonight ??= CallNames.For(HomeTeam.Roster.Concat(AwayTeam.Roster));

    /// <summary>What each side runs, yours first like the lines above it (review: home first read as yours to an away coach).</summary>
    public string OurTag => (Watching ? Us.Abbreviation + " " : "") + (UsHome ? OffenceTagHome : OffenceTagAway);
    public string TheirTag => (Watching ? Them.Abbreviation + " " : "THEM ") + (UsHome ? OffenceTagAway : OffenceTagHome);

    private int OurFouls => UsHome ? _live.HomeTeamFouls : _live.AwayTeamFouls;
    private int TheirFouls => UsHome ? _live.AwayTeamFouls : _live.HomeTeamFouls;
    /// <summary>"Team fouls 3 · them 5": the fouls each side has committed this period.</summary>
    public string FoulsLine => Watching ? $"Team fouls {Us.Abbreviation} {OurFouls} · {Them.Abbreviation} {TheirFouls}" : $"Team fouls {OurFouls} · them {TheirFouls}";
    /// <summary>Who shoots free throws on a common foul ("YOU'RE IN THE BONUS"), or "".</summary>
    public string BonusLine => Watching ? WatchBonus(UsHome ? HomeBonus : AwayBonus, UsHome ? AwayBonus : HomeBonus) : BonusWords(UsHome ? HomeBonus : AwayBonus, UsHome ? AwayBonus : HomeBonus);
    public static string BonusWords(string ours, string theirs)
    {
        static string B(string b) => b == "DBL BONUS" ? "DOUBLE BONUS" : "BONUS";
        return ours.Length > 0 && theirs.Length > 0 ? (ours == theirs ? $"BOTH IN THE {B(ours)}" : $"YOU: {B(ours)} · THEM: {B(theirs)}")
            : ours.Length > 0 ? $"YOU'RE IN THE {B(ours)}" : theirs.Length > 0 ? $"THEY'RE IN THE {B(theirs)}" : "";
    }
    private string WatchBonus(string us, string them) => us.Length > 0 && them.Length > 0 ? BonusWords(us, us) : us.Length > 0 ? $"{Us.Abbreviation} IN THE BONUS" : them.Length > 0 ? $"{Them.Abbreviation} IN THE BONUS" : "";
    public IBrush BonusFg => Watching || (UsHome ? HomeBonus : AwayBonus).Length > 0 ? LvAmberText : LvRedText;
    public string TimeoutsText => Watching ? $"{Us.Abbreviation} {OurTimeouts} · {Them.Abbreviation} {_live.TimeoutsLeft(!UsHome)}" : $"{OurTimeouts} left · them {_live.TimeoutsLeft(!UsHome)}";
    private TimeoutRules Timeouts => _live.Result.Periods == 2 ? TimeoutRules.College : _live.MinutesPerPeriod == 10 ? TimeoutRules.Fiba : TimeoutRules.Nba;
    /// <summary>The period being played, or the one just ended at a break (the engine has already moved on).</summary>
    private int PeriodNow => BetweenPeriods ? _live.Period - 1 : _live.Period;
    private (int Left, int Of) _pipsFor = (-1, -1);
    private IReadOnlyList<TimeoutPip> _pips = Array.Empty<TimeoutPip>();
    /// <summary>Your timeouts as pips: the game's allowance (FIBA: this half's), lit while left.</summary>
    public IReadOnlyList<TimeoutPip> TimeoutPips
    {
        get
        {
            var t = Timeouts;
            int of = Math.Max(OurTimeouts, PeriodNow > _live.Result.Periods && !t.CarryIntoOvertime ? t.PerOvertime
                : t.CarryToSecondHalf == 0 && PeriodNow > _live.Result.Periods / 2 ? t.SecondHalfAdd : t.AtTip);
            if (_pipsFor == (OurTimeouts, of)) return _pips;
            _pipsFor = (OurTimeouts, of);
            return _pips = Enumerable.Range(0, of).Select(i => new TimeoutPip(i < OurTimeouts ? LvGold : LvDim)).ToList();
        }
    }
    /// <summary>The limits the engine plays by, under the timeout button.</summary>
    public string TimeoutRule => PeriodNow > _live.Result.Periods ? (Timeouts.CarryIntoOvertime ? "Overtime adds one; unused ones carry over." : $"{Timeouts.PerOvertime} for each overtime.")
        : ReferenceEquals(Timeouts, TimeoutRules.College) ? "4 a game, at most 3 in the second half."
        : ReferenceEquals(Timeouts, TimeoutRules.Fiba) ? "2 in the first half, 3 in the second." : "7 a game, at most 4 in the 4th quarter.";

    private static readonly string[] PanelBugProps = { nameof(FoulsLine), nameof(BonusLine), nameof(BonusFg), nameof(TimeoutsText), nameof(TimeoutPips), nameof(TimeoutRule) };

    // ---------------------------------------------------------------- calls: what the last shout does
    private Shout _lastShout = Shout.PushPace;
    public string ShoutHead => Shouts.Info(_lastShout).Label;
    public IReadOnlyList<ProCon> ShoutLines => LinesOf(_lastShout);
    /// <summary>What a shout gives and costs, as the engine plays it (#1350, run 405: the glass costs run-outs, the pressure costs fouls).</summary>
    private IReadOnlyList<ProCon> LinesOf(Shout shout)
    {
        switch (shout)
        {
            case Shout.PushPace: return new ProCon[] { new(true, "More trips: good when you're the better side"), new(false, "They get the extra trips too") };
            case Shout.SlowDown: return new ProCon[] { new(true, "Fewer trips: protects a lead"), new(false, "Fewer chances to catch up") };
            case Shout.AttackPaint: return new ProCon[] { new(true, "More shots at the rim and in the mid-range"), new(false, "Fewer threes") };
            case Shout.HuntThrees: return new ProCon[] { new(true, "More threes"), new(false, "Fewer shots at the rim") };
            case Shout.CrashGlass: return new ProCon[] { new(true, "More second chances"), new(false, "They run out more, and get open looks") };
            case Shout.GetBack: return new ProCon[] { new(false, "Fewer second chances"), new(true, "Fewer run-outs, and tougher first shots") };
            case Shout.Pressure: return new ProCon[] { new(true, "More turnovers forced"), new(false, "More fouls: more free throws for them") };
            case Shout.PackPaint: return new ProCon[] { new(false, "Fewer turnovers forced"), new(true, "Fewer fouls") };
            case Shout.FeedStar:
                return new ProCon[] { new(true, _starLine), new(false, "Fewer touches for the rest") };
            default:
                return new ProCon[] { new(true, _theirStar), new(false, "His teammates get open looks") };
        }
    }
    private string _starLine = "More shots for your best scorers", _theirStar = "Their go-to man shoots less, and worse";
    /// <summary>Run 542: the rail's buttons say what each shout gives and costs (read as a possession ends).</summary>
    private void FillShouts() { foreach (var r in ShoutRows) r.Lines = LinesOf(r.Info.Shout); }
    /// <summary>The go-to man on the floor and his shooting, read as a possession ends (never ahead of the picture).</summary>
    private EngineConfig? _benchConfig;
    /// <summary>H537 review (run 406): the config "their star" is ranked by in this game's world, made once (it was built per player per read).</summary>
    private EngineConfig BenchConfig => _benchConfig ??= EngineConfig.Default.ForBench(_live.Result.Periods == 2, _live.Result.Periods * _live.MinutesPerPeriod < 48); // H581 review (run 443)

    private void UpdateStar()
    {
        var bench = BenchConfig;
        var star = FiveShown(UsHome).MaxBy(p => GameSimulator.GoToWeight(p, Us.Tactic, null, bench));
        if (star == null) return;
        // Run 542: from the shots on screen so far (it is read as a possession starts too, when a sub has changed who he is).
        var shots = _live.Result.Plays.Take(_playsShown).Where(e => e.Kind == PlayKind.Shot && e.Actor == star).ToList();
        _starLine = $"More shots for {Nm(star)}: {(shots.Count == 0 ? "no shots yet" : $"{shots.Count(e => e.Made)} of {shots.Count} tonight")}";
        if (TheirStar(FiveShown(!UsHome)) is { } theirs) _theirStar = $"{Nm(theirs)} shoots less, and worse";
        FillShouts();
        if (_lastShout == Shout.FeedStar) NotifyShoutLines();
    }
    private void NotifyShoutLines() { OnPropertyChanged(nameof(ShoutHead)); OnPropertyChanged(nameof(ShoutLines)); }

    // ---------------------------------------------------------------- subs
    [ObservableProperty] private IReadOnlyList<LiveFloorRow> _ourFive = Array.Empty<LiveFloorRow>();
    [ObservableProperty] private IReadOnlyList<LiveFloorRow> _theirFive = Array.Empty<LiveFloorRow>();
    [ObservableProperty] private IReadOnlyList<LiveBenchRow> _benchRows = Array.Empty<LiveBenchRow>();
    public string TheirFiveTitle => $"{Them.Abbreviation} ON THE FLOOR";
    /// <summary>The five pickers ("› Pick your five") are folded away until asked for.</summary>
    [ObservableProperty] private bool _pickersOpen;
    [RelayCommand] private void TogglePickers() => PickersOpen = !PickersOpen;

    private LiveFloorRow FloorRowOf(TeamBox box, Player p)
    {
        var l = LineShown(box, p);   // run 542: as the picture has it
        double e = l.Energy;
        return new LiveFloorRow(p, Nm(p), (int)Math.Round(100 * e), e >= Hardwood.Desktop.Controls.MatchCourt.TiredBelow ? LvGreen : e >= _live.SubOutEnergy ? LvAmber : LvRed,
            $"{l.Fouls}F", l.Fouls >= 4 ? LvRedText : l.Fouls >= 3 ? LvAmberText : LvMuted, Hardwood.Core.Presentation.GameCalls.Pts(l.Points))
        {
            Tip = box.Team == Us || Watching ? $"{p.Name}: {100 * e:0}% energy. His disc's rim on the court empties with it: amber under {100 * Hardwood.Desktop.Controls.MatchCourt.TiredBelow:0}%, red under {100 * Hardwood.Desktop.Controls.MatchCourt.WornBelow:0}%." : null,
        };
    }

    /// <summary>The five that will be out there next: the one asked for while it waits for a dead ball, else the floor.</summary>
    private List<Player> NextFive()
    {
        var floor = (UsHome ? _live.HomeOnCourt : _live.AwayOnCourt).ToList();
        return _live.LineupPending(Us) && _asked is { Count: 5 } a ? a.ToList() : floor;
    }
    private List<Player>? _asked;

    /// <summary>Who makes way for a man off the bench: the most tired of the five who are out there and staying.</summary>
    public Player? MostTired()
    {
        var floor = (UsHome ? _live.HomeOnCourt : _live.AwayOnCourt).ToHashSet();
        return NextFive().Where(floor.Contains).OrderBy(_live.EnergyOf).FirstOrDefault();
    }

    /// <summary>Send a man in at the next dead ball for the most tired player on the floor.</summary>
    public void SubIn(Player p)
    {
        if (Complete || LastTrip()) return;
        // Review: a five part-picked by hand is kept, and this man goes into it.
        var box = UsHome ? _live.Result.Home : _live.Result.Away;
        var picked = Lineup.Select(s => s.Selected).OfType<Player>().Distinct().ToList();
        var next = LineupEdited && picked.Count == 5 && !picked.Any(x => box.LineFor(x).FouledOut) ? picked : NextFive();
        var floor = (UsHome ? _live.HomeOnCourt : _live.AwayOnCourt).ToHashSet();
        if (floor.Contains(p) && next.Contains(p)) { Status = $"{Nm(p)} is already in."; UpdatePanel(); return; }   // the engine's own sub beat you to it
        if (next.Contains(p)) { AskFor(next); Status = $"{Nm(p)} goes in at the next dead ball."; return; }
        if (next.Where(floor.Contains).OrderBy(_live.EnergyOf).FirstOrDefault() is not { } tired) return;
        next[next.IndexOf(tired)] = p;
        AskFor(next);
        Status = $"{Nm(p)} for {Nm(tired)} at the next dead ball.";
    }

    /// <summary>Ask the engine for a five, and show it in the pickers as the one applied.</summary>
    private void AskFor(IReadOnlyList<Player> five)
    {
        // Run 545: his line lets it play (a sub called off gives the count back).
        if (!_live.LineupPending(Us)) _subsWas = _subsAt;
        DropTip(); _subsAt = _possIndex;
        _asked = five.ToList();
        _live.RequestLineup(Us, five);
        SyncLineup(five.OrderBy(x => x.PrimaryPosition).ToList());
        UpdateSubChip();
        UpdatePanel();
    }

    private void UpdateSubs()
    {
        var r = _live.Result;
        var (ours, theirs) = UsHome ? (r.Home, r.Away) : (r.Away, r.Home);
        var (floor, their) = (FiveShown(UsHome), FiveShown(!UsHome));
        var five = floor.OrderBy(p => p.PrimaryPosition).Select(p => FloorRowOf(ours, p)).ToList();
        if (!five.SequenceEqual(OurFive)) OurFive = five;
        var them = their.OrderBy(p => p.PrimaryPosition).Select(p => FloorRowOf(theirs, p)).ToList();
        if (!them.SequenceEqual(TheirFive)) TheirFive = them;
        var next = NextFive();
        var tired = MostTired();
        var rows = OurPlayers.Select(x => x.Player).Where(p => !floor.Contains(p)).Select(p =>
        {
            var l = LineShown(ours, p);
            bool waiting = next.Contains(p);
            string line = !l.Played ? "Not played" : $"{l.Points} pts · {l.Fouls}F · {100 * l.Energy:0}%";
            if (Session.ShowsTired(p, Session.Today)) line += " · tired legs";   // S3 part 2 (run 505): he came in tired (his energy tops out lower)
            string action = l.FouledOut ? "Fouled out" : Watching ? "" : waiting ? "Going in" : "Sub in";
            bool on = !Watching && !Complete && !l.FouledOut && !waiting && tired != null;
            string tip = l.FouledOut ? $"{Nm(p)} has fouled out" : Watching ? "" : waiting ? "He goes in at the next dead ball" : Complete ? "The game is over"
                : tired == null ? "All five are already coming off" : $"In for {Nm(tired)} ({100 * LineShown(ours, tired).Energy:0}%), the most tired of the five";
            return new LiveBenchRow(p, Nm(p), line, action, l.FouledOut ? LvRedText : waiting ? LvGreenText : LvGoldText, on, tip, new RelayCommand(() => SubIn(p)));
        }).ToList();
        // The command is new each time, so compare what's drawn.
        static string Key(IEnumerable<LiveBenchRow> x) => string.Join("|", x.Select(b => $"{b.Player.Id},{b.Line},{b.Action},{b.Enabled},{b.Tip}"));
        if (Key(rows) != Key(BenchRows)) BenchRows = rows;
    }

    // ---------------------------------------------------------------- stats
    [ObservableProperty] private IReadOnlyList<LiveStatRow> _statRows = Array.Empty<LiveStatRow>();
    [ObservableProperty] private IReadOnlyList<PerformerRow> _ourTop = Array.Empty<PerformerRow>();
    [ObservableProperty] private IReadOnlyList<PerformerRow> _theirTop = Array.Empty<PerformerRow>();

    private void UpdateStats()
    {
        StatRows = TeamStats.Select(t =>
        {
            double us = UsHome ? t.Home : t.Away, them = UsHome ? t.Away : t.Home, sum = us + them;
            double share = sum <= 0 ? 0.5 : us / sum;
            static Avalonia.Controls.GridLength G(double x) => new(Math.Max(0.02, x), Avalonia.Controls.GridUnitType.Star);
            return new LiveStatRow(UsHome ? t.HomeText : t.AwayText, t.Label, UsHome ? t.AwayText : t.HomeText, G(share), G(1 - share),
                Math.Abs(us - them) < 1e-9 ? LvGrey : us > them ? LvGreen : LvRed) { Lead = Math.Abs(us - them) < 1e-9 ? 0 : us > them ? 1 : -1 };
        }).ToList();
        IReadOnlyList<PerformerRow> Top(TeamBox b) => b.Lines.Where(l => l.Seconds > 0).OrderByDescending(GameHighlights.RawRating).ThenByDescending(l => l.Points).Take(2)
            .Select(l => new PerformerRow(l.Player, Nm(l.Player), $"{l.Points} pts, {(l.Assists > l.Rebounds ? $"{l.Assists} ast" : $"{l.Rebounds} reb")}")).ToList();
        var r = _live.Result;
        OurTop = Top(UsHome ? r.Home : r.Away); TheirTop = Top(UsHome ? r.Away : r.Home);
    }

    // ---------------------------------------------------------------- plays
    [ObservableProperty] private IReadOnlyList<LivePlayRow> _playRows = Array.Empty<LivePlayRow>();
    /// <summary>How many lines the Plays tab keeps.</summary>
    public const int PlaysKept = 300;
    private IBrush SideBrush(bool home) => new SolidColorBrush(home ? Bright(HomeKit) : AwayDot);

    private void UpdatePlays()
    {
        var r = _live.Result;
        var at = r.Plays.ToLookup(e => (e.Period, (int)e.Clock));
        PlayRows = Log.Take(PlaysKept).Select(line => PlayRow(line, at)).ToList();
    }

    /// <summary>A log line ("Q3 04:12  Tatum hits the jumper") as a row: whose play it was and the score after a basket come
    /// from the engine's events at that clock.</summary>
    private LivePlayRow PlayRow(string line, ILookup<(int, int), PlayEvent> at)
    {
        int gap = line.IndexOf("  ", StringComparison.Ordinal);
        if (gap < 0) return new("", LvGrey, line, "");
        string stamp = line[..gap], text = line[(gap + 2)..];
        bool note = text.StartsWith(">> ", StringComparison.Ordinal);
        if (note) text = text[3..];
        var parts = stamp.Split(' ');
        string clock = parts.Length > 1 ? parts[1].TrimStart('0') is var c && c.StartsWith(':') ? "0" + c : c : "";
        IBrush side = note ? LvGold : LvGrey; string score = "";
        if (!note && parts.Length == 2 && PeriodOf(parts[0], _live.Result.Periods) is { } period && SecondsOf(parts[1]) is { } sec)
        {
            // A putback is logged in the same second as its rebound: a basket's line takes the basket's event first.
            bool rebound = text.StartsWith("Offensive rebound ", StringComparison.Ordinal);
            foreach (var e in at[(period, sec)].OrderBy(e => (e.Kind == PlayKind.Shot && e.Made) != rebound ? 0 : 1))
            {
                // K76 (run 467): the engine names a man as CallNames does ("Jalen Williams" beside "Jaylin Williams").
                var who = new[] { e.Actor, e.Other }.OfType<Player>().FirstOrDefault(p => Nm(p) is var n && (text.StartsWith(n + " ", StringComparison.Ordinal)
                    || text == $"Turnover by {n}" || text == $"Offensive rebound {n}"));
                if (who == null) continue;
                side = SideBrush(HomeTeam.Roster.Contains(who));
                // Our score first, as the rest of the panel reads.
                if (e.Kind == PlayKind.Shot && e.Made && who == e.Actor) score = UsHome ? $"{e.HomeScore}-{e.AwayScore}" : $"{e.AwayScore}-{e.HomeScore}";
                break;
            }
        }
        foreach (var t in new[] { HomeTeam, AwayTeam })
            if (text.StartsWith($"Timeout, {t.Abbreviation} ", StringComparison.Ordinal)) side = SideBrush(t == HomeTeam);
        return new(stamp.Length == 0 ? "" : $"{parts[0]} {clock}", side, text, score);
    }

    /// <summary>The period in a log stamp: "Q3", "H2" or "OT1" ("OT" is the first).</summary>
    public static int? PeriodOf(string p, int periods) =>
        p.StartsWith("OT", StringComparison.Ordinal) ? (p.Length == 2 ? periods + 1 : int.TryParse(p[2..], out int o) ? periods + o : null)
        : p.Length > 1 && int.TryParse(p[1..], out int n) ? n : null;
    private static int? SecondsOf(string c) => c.Split(':') is { Length: 2 } x && int.TryParse(x[0], out int m) && int.TryParse(x[1], out int s) ? m * 60 + s : null;

    // ---------------------------------------------------------------- the momentum strip
    public const int MomentumMinutes = 16;
    public const double MomentumHalf = 16;
    [ObservableProperty] private IReadOnlyList<MomentumBarRow> _momentumBars = Array.Empty<MomentumBarRow>();
    [ObservableProperty] private string _runText = "";
    [ObservableProperty] private IBrush _runFg = LvMuted;

    /// <summary>Your points minus theirs in each of the last <see cref="MomentumMinutes"/> minutes played, oldest first.</summary>
    public static IReadOnlyList<int> MinuteSwings(GameResult r, bool home)
    {
        int last = (int)(Math.Max(0, r.Elapsed - 1e-6) / 60), first = Math.Max(0, last - MomentumMinutes + 1);
        var net = new int[last - first + 1];
        int h = 0, a = 0;
        foreach (var p in r.Flow)
        {
            int swing = (p.Home - h) - (p.Away - a);
            (h, a) = (p.Home, p.Away);
            int m = Math.Min(last, (int)(Math.Max(0, p.Elapsed - 1e-6) / 60));
            if (m >= first) net[m - first] += home ? swing : -swing;
        }
        return net;
    }

    private void UpdateMomentum()
    {
        var r = _live.Result;
        MomentumBars = MinuteSwings(r, UsHome).Select(v => new MomentumBarRow(v > 0 ? Math.Min(MomentumHalf, v * 3) : v == 0 ? 1.5 : 0, v < 0 ? Math.Min(MomentumHalf, -v * 3) : 0,
            v == 0 ? "Level that minute" : $"{(v > 0 ? Us : Them).Abbreviation} +{Math.Abs(v)} that minute")).ToList();
        var run = GameFlow.CurrentRun(r);
        string lead = run != null ? run.Team : Momentum.Swing == 0 ? "" : (Momentum.Swing > 0 ? HomeTeam : AwayTeam).Abbreviation;
        // H595/H611 (run 444): the swing is the last four minutes', not the score: say so, so "AUB +3" beside a 1-point Auburn
        // lead and "Even" beside an 18-point rout no longer read as the margin.
        // H649 (run 468): "4 min: UIC +4" still read as a lead while UIC trailed 28-34: give both sides' points of the spell.
        RunText = run != null ? $"{run.Team} {run.Score} run" : Momentum.Swing == 0 ? "4 min: level"
            : $"{(Momentum.Swing > 0 ? HomeTeam : AwayTeam).Abbreviation} {Momentum.For}-{Momentum.Against}, 4 min";
        RunFg = lead.Length == 0 ? LvMuted : Watching ? LvGoldText : lead == Us.Abbreviation ? LvGreenText : LvRedText;
    }

    /// <summary>The open tab's numbers (the others wait until they're opened).</summary>
    private void UpdatePanel()
    {
        SettleMatchups();
        if (IsSubs || IsTheirs) UpdateSubs();
        else if (IsMatchups) UpdateMatchups();
        else if (IsPlays) UpdatePlays();
        else if (IsCalls) BuildPlan();
        BuildQuick(); RaiseWaiting();   // run 543
        UpdateBenchRow();   // run 545
    }
}
