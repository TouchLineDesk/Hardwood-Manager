using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>An offensive system or defensive scheme as a pickable card, with how well the roster fits it.</summary>
public sealed class SystemOption
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required double Fit { get; init; }
    public OffensiveSystem? System { get; init; }
    public DefensiveScheme? Scheme { get; init; }
    /// <summary>How it fares against what the next opponent is likely to run (critic review: show the matchup before you choose).</summary>
    public double Matchup { get; init; }
    public bool Recommended { get; init; }
    /// <summary>Why it fits or doesn't (roadmap 4): each ingredient against an average rotation, naming the player who supplies it.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = Array.Empty<string>();
    public bool HasReasons => Reasons.Count > 0;
    public string FitText => (System is OffensiveSystem.Balanced || Scheme is DefensiveScheme.Man ? "baseline" : $"fit {TacticsViewModel.StarText(Fit * 5)}")
        + (MatchupRead.Tag(Matchup) is { Length: > 0 } tag ? " · " + tag : "")
        // K2: the assistant's pick can be a poor matchup when the roster's fit outweighs it; say so instead of contradicting.
        + (Recommended ? (Matchup <= -MatchupRead.Notable ? " · assistant's pick: the fit outweighs it" : " · assistant's pick") : "");
    public override string ToString() => Name;
}

public sealed class RoleChoice
{
    public required Role Role { get; init; }
    public required double Stars { get; init; }
    public string Label => $"{Roles.Info(Role).Name}  {TacticsViewModel.StarText(Stars)}";
    /// <summary>Run 306: the role's name alone, for the squad table's closed picker (the stars sit beside it).</summary>
    public string Name => Roles.Info(Role).Name;
    public override string ToString() => Label;
}

public sealed partial class RoleRow : ObservableObject
{
    public required Player Player { get; init; }
    public required TacticsViewModel Owner { get; init; }
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition + (Player.SecondaryPosition is { } s ? "/" + s : "");
    public double Minutes { get; init; }
    public string MinutesText => Minutes > 0 ? $"{Minutes:0}" : "-";
    public List<RoleChoice> Choices { get; init; } = new();
    public string Best { get; init; } = "";
    [ObservableProperty] private RoleChoice? _selected;
    public string Summary => Selected != null ? Roles.Info(Selected.Role).Summary : "";
    /// <summary>Run 306 (T1): his fit in the chosen role, as stars, beside the picker.</summary>
    public string FitStars => Selected != null ? TacticsViewModel.StarText(Selected.Stars) : "";
    /// <summary>Run 322 (H368): the filled half of <see cref="FitStars"/>, drawn in the fit colour; the hollow half is dimmed.</summary>
    public string FitStarsOn => TacticsViewModel.StarsOn(FitStars);
    public string FitStarsOff => TacticsViewModel.StarsOff(FitStars);
    public Avalonia.Media.IBrush FitBrush => new Avalonia.Media.SolidColorBrush(Selected == null ? Controls.StatChip.Muted
        : Selected.Stars >= 3.5 ? Controls.StatChip.Good : Selected.Stars >= 2.5 ? Controls.StatChip.Warn : Controls.StatChip.Bad);
    /// <summary>Run 306 (T1): the sentences the old table showed as columns ("What he does", "Best fit") now live here.</summary>
    public string Tip => Selected == null ? Name : $"{Name}, {Selected.Name}: {Summary} Best fit: {Best}.";
    /// <summary>Run 308 (T2): his surname, for the diagram and the bench chips; H386 (run 336): with his initial when a
    /// team-mate shares it.</summary>
    public string Short { get; init; } = "";
    /// <summary>Run 308 (T2, FM's role chips): the chosen role as one or two words ("Floor gen", "3&amp;D").</summary>
    public string RoleShort => Selected != null ? TacticsViewModel.RoleShort(Selected.Role) : "";
    public bool PoorFit => Selected is { Stars: < 2.5 };
    public Avalonia.Media.Color FitColor => Selected == null ? Controls.StatChip.Muted
        : Selected.Stars >= 3.5 ? Controls.StatChip.Good : Selected.Stars >= 2.5 ? Controls.StatChip.Warn : Controls.StatChip.Bad;
    partial void OnSelectedChanged(RoleChoice? value)
    {
        OnPropertyChanged(nameof(Summary)); OnPropertyChanged(nameof(FitStars)); OnPropertyChanged(nameof(FitStarsOn)); OnPropertyChanged(nameof(FitStarsOff)); OnPropertyChanged(nameof(FitBrush)); OnPropertyChanged(nameof(Tip));
        OnPropertyChanged(nameof(RoleShort)); OnPropertyChanged(nameof(FitColor));
        Owner.RoleChanged(this);
    }
}

/// <summary>Run 306 (T1, the FM-style rail): one instruction as a short label and a word or two, with its sentence as a tooltip.</summary>
public sealed record TacticWord(string Label, string Value, string Tip, Avalonia.Media.IBrush ValueBrush);

/// <summary>Run 306 (T1): one positive or negative under the diagram (FM's Recent Matches Analysis): one line, a coloured arrow.</summary>
public sealed record TacticNote(bool Good, string Text, string Tip)
{
    /// <summary>A fit reason ("Ball handler: a real strength (best is X, 19.7)") as one short line, the detail in the tooltip.</summary>
    public static TacticNote Of(bool good, string side, string reason) =>
        new(good, $"{side} · {(reason.IndexOf(" (") is var i and > 0 ? reason[..i] : reason)}", $"{side}: {reason}.");
    public string Icon => Good ? "TrendingUp" : "TrendingDown";
    public Avalonia.Media.IBrush Brush => new Avalonia.Media.SolidColorBrush(Good ? Controls.StatChip.Good : Controls.StatChip.Bad);
}

public sealed class StopperOption
{
    public Player? Player { get; init; }
    public string Label => Player == null ? "Normal matchups" : $"{Player.Name} ({Player.PrimaryPosition}, perimeter D {Player.Attributes[Attr.PerimeterDefense]})";
    public override string ToString() => Label;
}

/// <summary>A suggested setup as a card (Danny, #475, D60 A): what it is, how well the roster fits it, and Apply.</summary>
public sealed class SetupCard
{
    public required TacticSetup Setup { get; init; }
    public required TacticsViewModel Owner { get; init; }
    public string Title => Setup.Title;
    public string Pitch => Setup.Pitch;
    public string Plan => $"{Systems.Name(Setup.System)} · {Systems.Name(Setup.Scheme)}";
    public string FitStars => TacticsViewModel.StarText(Setup.Score * 5);
    /// <summary>
    /// Run 322 (H368): the hollow stars (☆) read as filled ones at card size, so Clemson's ★★☆☆☆ "Ride Greer" looked like
    /// five stars beside a ★★★½☆ assistant's pick. The filled stars are drawn in the card's colour, the hollow ones dimmed,
    /// and the card's points (<see cref="TacticSetup.Value"/> × 100, the number the GAME PLAN box compares) sit beside them.
    /// </summary>
    public string StarsOn => TacticsViewModel.StarsOn(FitStars);
    public string StarsOff => TacticsViewModel.StarsOff(FitStars);
    public long Points => (long)Math.Round(Setup.Value * 100);
    public string PointsText => Points.ToString();
    /// <summary>The assistant's pick (the highest-rated card), for the tooltip's comparison; null on the pick itself.</summary>
    public TacticSetup? Pick { get; init; }
    public string Tip => Pitch + "\n" + RatingLine(Setup, Pick);
    /// <summary>The card's rating in words: its points, and why the assistant's pick is ahead of it when it is.</summary>
    public static string RatingLine(TacticSetup s, TacticSetup? pick)
    {
        long pts = (long)Math.Round(s.Value * 100);
        string line = $"Rates {pts}: roster fit plus the matchup.";
        if (s.Recommended || pick == null) return line + " The best of these cards: the assistant's pick.";
        long pp = (long)Math.Round(pick.Value * 100);
        return line + (pp > pts ? $" The assistant's pick, \"{pick.Title}\", rates {pp}." : $" Level with the assistant's pick, \"{pick.Title}\".")
            + (s.Edge >= MatchupRead.PlanNotable && pp > pts
                ? (Fit(s) < Fit(pick) ? " It wins the matchup, but your players suit it less." : " It wins the matchup; the pick wins it by more.")
                : "");
        static double Fit(TacticSetup x) => (x.SystemFit + x.SchemeFit) / 2;
    }
    public bool Recommended => Setup.Recommended;
    public bool Active { get; init; }
    /// <summary>The matchup edge of the tactic in use, so a card only says it plays into their hands when it's worse (K2).</summary>
    public double CurrentEdge { get; init; }
    public string Badge => Active ? "IN USE" : Recommended ? "ASSISTANT'S PICK" : "";
    public bool HasBadge => Badge.Length > 0;
    public string EdgeText => EdgeOf(Setup, CurrentEdge);
    /// <summary>
    /// The card's matchup line on the one model (K2): "Beats their plan" when its edge is good; for the assistant's pick
    /// with a poor edge, "Fit outweighs the matchup"; "Plays into their hands" only when it's poor and worse than what's in use.
    /// </summary>
    public static string EdgeOf(TacticSetup s, double currentEdge) =>
        s.Edge >= MatchupRead.PlanNotable ? "Beats their plan"
        : s.Edge <= -MatchupRead.PlanNotable && s.Recommended ? "Fit outweighs the matchup"
        : s.Edge <= -MatchupRead.PlanNotable && s.Edge < currentEdge - 1e-9 ? "Plays into their hands"
        : "";
    public bool HasEdge => EdgeText.Length > 0;
    public Avalonia.Media.IBrush EdgeBrush => new Avalonia.Media.SolidColorBrush(Setup.Edge >= 0 ? Controls.StatChip.Good : Setup.Recommended ? Controls.StatChip.Warn : Controls.StatChip.Bad);
    public Avalonia.Media.IBrush ScoreBrush => new Avalonia.Media.SolidColorBrush(Setup.Score >= 0.5 ? Controls.StatChip.Good : Setup.Score >= 0.35 ? Controls.StatChip.Warn : Controls.StatChip.Bad);
    public double ScoreWidth => Math.Max(4, Setup.Score * 150);
    public IRelayCommand ApplyCommand => new RelayCommand(() => Owner.ApplySetup(Setup));
}

/// <summary>One line of the matchup board: our starter against theirs at a position.</summary>
public sealed class MatchupRow
{
    public required PositionMatchup M { get; init; }
    public string Pos => M.Position.ToString();
    public string Ours => M.Ours?.Name ?? "—";
    public string Theirs => M.Theirs?.Name ?? "—";
    public double OursWidth => Math.Max(4, (M.Ours?.CurrentAbility ?? 0) / 200.0 * 120);
    public double TheirsWidth => Math.Max(4, (M.Theirs?.CurrentAbility ?? 0) / 200.0 * 120);
    public string EdgeText => M.Edge >= 8 ? "◀ edge" : M.Edge <= -8 ? "edge ▶" : "even";
    public Avalonia.Media.IBrush EdgeBrush => new Avalonia.Media.SolidColorBrush(M.Edge >= 8 ? Controls.StatChip.Good : M.Edge <= -8 ? Controls.StatChip.Bad : Controls.StatChip.Muted);
}

/// <summary>
/// The Tactics page (decisions #58-61): offensive system and defensive scheme with roster fit, the fine-tuning sliders,
/// player roles with suitability stars, who guards their star and whether to double him, saved presets with a late-game
/// switch, and the assistant's scouting report on the next opponent.
/// </summary>
public sealed partial class TacticsViewModel : PageViewModel
{
    public override string Title => "Tactics";
    public TacticsViewModel(MainViewModel shell) : base(shell) { }

    public static string StarText(double stars)
    {
        stars = Math.Clamp(Math.Round(stars * 2) / 2, 0, 5);
        int full = (int)stars; bool half = stars - full >= 0.5;
        return new string('★', full) + (half ? "½" : "") + new string('☆', 5 - full - (half ? 1 : 0));
    }

    /// <summary>Run 322 (H368): the filled part of a <see cref="StarText"/> (★ and ½), drawn in colour.</summary>
    public static string StarsOn(string stars) { int i = stars.IndexOf('☆'); return i < 0 ? stars : stars[..i]; }
    /// <summary>Run 322 (H368): the hollow part (☆), drawn dimmed so it can't be read as filled.</summary>
    public static string StarsOff(string stars) { int i = stars.IndexOf('☆'); return i < 0 ? "" : stars[i..]; }

    private bool _loading;

    public ObservableCollection<SystemOption> Systems { get; } = new();
    public ObservableCollection<SystemOption> Schemes { get; } = new();
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SystemDescription), nameof(SystemReasons), nameof(HasSystemReasons), nameof(SystemMatchup))]
    private SystemOption? _selectedSystem;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SchemeDescription), nameof(SchemeReasons), nameof(HasSchemeReasons), nameof(SchemeMatchup))]
    private SystemOption? _selectedScheme;
    // Bug list #13: the panels bind to these, never to SelectedSystem.X, so a cleared selection (the lists are rebuilt
    // on every refresh) shows a hint instead of logging a binding error.
    public string SystemDescription => SelectedSystem?.Description ?? "Pick an offensive system above.";
    public IReadOnlyList<string> SystemReasons => SelectedSystem?.Reasons ?? Array.Empty<string>();
    public bool HasSystemReasons => SystemReasons.Count > 0;
    public string SchemeDescription => SelectedScheme?.Description ?? "Pick a defensive scheme above.";
    public IReadOnlyList<string> SchemeReasons => SelectedScheme?.Reasons ?? Array.Empty<string>();
    public bool HasSchemeReasons => SchemeReasons.Count > 0;
    partial void OnSelectedSystemChanged(SystemOption? value) { if (!_loading && value?.System is { } s) { Tac.System = s; OwnPlanPicked(); } }
    partial void OnSelectedSchemeChanged(SystemOption? value) { if (!_loading && value?.Scheme is { } d) { Tac.Scheme = d; OwnPlanPicked(); } }

    // Fine-tuning sliders (moved from the Rotation page).
    [ObservableProperty] private double _pace;
    /// <summary>H437 (run 374): your league's normal pace; the steps, the slider and the words are read against it.</summary>
    public double PaceNormal => Session.PaceNormalOf(Me);
    /// <summary>The slider: possessions from your league's normal. A pace outside its reach isn't pulled in by the slider's own limit.</summary>
    public double PaceOffset
    {
        get => Pace - PaceNormal;
        set { if (Math.Abs(PaceOffset) > Paces.Reach && Math.Abs(value) >= Paces.Reach) return; Pace = PaceNormal + value; }
    }
    [ObservableProperty] private double _threeEmphasis;
    [ObservableProperty] private double _crashGlass;
    [ObservableProperty] private double _aggression;
    [ObservableProperty] private double _starUsage;
    public string PaceText => Hardwood.Core.Engine.Tactics.PaceShift(Tac.System) is var shift && shift != 0
        ? $"{Pace:0} possessions / 48 ({shift:+0.#;-0.#} from the system)" : $"{Pace:0} possessions / 48";
    public string ThreeText => Hardwood.Core.Presentation.RailWords.Threes(ThreeEmphasis);   // run 309 (T5): one vocabulary
    public string CrashText => Hardwood.Core.Presentation.RailWords.Glass(CrashGlass);
    public string AggressionText => Hardwood.Core.Presentation.RailWords.Pressure(Aggression);
    public string StarText2 => Hardwood.Core.Presentation.RailWords.Stars(StarUsage);
    partial void OnPaceChanged(double value) { OnPropertyChanged(nameof(PaceOffset)); OnPropertyChanged(nameof(PaceText)); OnPropertyChanged(nameof(PaceWord)); OnPropertyChanged(nameof(PaceNumber)); OnPropertyChanged(nameof(PaceValue)); ApplySliders(); }
    partial void OnThreeEmphasisChanged(double value) { OnPropertyChanged(nameof(ThreeText)); OnPropertyChanged(nameof(ThreeNumber)); ApplySliders(); }
    partial void OnCrashGlassChanged(double value) { OnPropertyChanged(nameof(CrashText)); OnPropertyChanged(nameof(CrashNumber)); ApplySliders(); }
    partial void OnAggressionChanged(double value) { OnPropertyChanged(nameof(AggressionText)); OnPropertyChanged(nameof(AggressionNumber)); ApplySliders(); }
    partial void OnStarUsageChanged(double value) { OnPropertyChanged(nameof(StarText2)); OnPropertyChanged(nameof(StarNumber)); ApplySliders(); }

    public ObservableCollection<RoleRow> RoleRows { get; } = new();

    /// <summary>Run 308 (T2): FM's role chips. The five on the diagram (PG to C, as drawn), their labels, and the bench.</summary>
    [ObservableProperty] private IReadOnlyList<RoleRow> _starterRows = Array.Empty<RoleRow>();
    [ObservableProperty] private IReadOnlyList<Controls.DiagramChip> _diagramChips = Array.Empty<Controls.DiagramChip>();
    public ObservableCollection<RoleRow> BenchRows { get; } = new();
    public bool HasBench => BenchRows.Count > 0;
    /// <summary>The bench shown beside the diagram: the next seven by minutes (then ability), as the squad table orders them.</summary>
    public const int BenchShown = 7;

    /// <summary>Run 308 (T2): a role as the chip says it.</summary>
    public static string RoleShort(Role r) => r switch
    {
        Role.FloorGeneral => "Floor gen",
        Role.ScoringGuard => "Scorer",
        Role.Slasher => "Slasher",
        Role.SpotUpShooter => "Spot-up",
        Role.ThreeAndD => "3&D",
        Role.PointForward => "Point fwd",
        Role.StretchBig => "Stretch",
        Role.PostScorer => "Post",
        Role.RimRunner => "Rim runner",
        Role.RimProtector => "Rim prot",
        Role.GlueGuy => "Glue",
        _ => r.ToString(),
    };

    /// <summary>Run 308 (T2): starter <paramref name="i"/>'s row (the diagram's dot i+1), or null.</summary>
    public RoleRow? StarterRow(int i) => i >= 0 && i < StarterRows.Count ? StarterRows[i] : null;

    /// <summary>Run 308 (T2): the diagram's labels follow each starter's role and fit.</summary>
    private void RefreshChips() =>
        DiagramChips = StarterRows.Select(r => new Controls.DiagramChip(r.Short, r.RoleShort, r.FitColor) { Poor = r.PoorFit }).ToList();

    public ObservableCollection<StopperOption> Stoppers { get; } = new();
    [ObservableProperty] private StopperOption? _selectedStopper;
    [ObservableProperty] private bool _doubleStar;
    partial void OnSelectedStopperChanged(StopperOption? value) { if (!_loading) { Tac.StarStopperId = value?.Player?.Id; MatchupsPicked(); KeepPairingWhole(); Changed(); } }
    partial void OnDoubleStarChanged(bool value) { if (!_loading) { Tac.DoubleStar = value; MatchupsPicked(); Changed(); } }
    /// <summary>Run 194: the full-court press (college only), and how well the rotation suits it.</summary>
    [ObservableProperty] private bool _fullCourtPress;
    partial void OnFullCourtPressChanged(bool value) { if (!_loading) { Tac.FullCourtPress = value; Changed(); } }
    public bool IsCollege => Session.InCollege && !ForNation;
    [ObservableProperty] private string _pressFitText = "";
    [ObservableProperty] private bool _halftimeAdjust;
    partial void OnHalftimeAdjustChanged(bool value) { if (!_loading) { Tac.HalftimeAdjust = value; Changed(); } }
    /// <summary>K52 (run 463): how many more games of this plan until it is fluid (85%).</summary>
    private static string FamiliarGames(double fo, double fd)
    {
        int n = Math.Max(Familiarity.GamesTo(fo), Familiarity.GamesTo(fd));
        return n == 0 ? " Fluid now." : $" {n} more game{(n == 1 ? "" : "s")} of this plan to make it fluid.";
    }
    /// <summary>K52 (run 463): "keep my system, adjust per opponent".</summary>
    [ObservableProperty] private bool _keepSystem;
    partial void OnKeepSystemChanged(bool value) { if (!_loading) { Tac.KeepSystem = value; Changed(); } }
    /// <summary>N1 (run 577): the coach's own answer, which picking a system never changes after this.</summary>
    private void AnswerKeep(bool yes) { Tac.KeepSystemAnswered = true; Tac.OwnMatchups = false; if (KeepSystem == yes) Changed(); else KeepSystem = yes; }
    /// <summary>N1 (run 577): he picked a system or scheme himself: "Keep my system" comes on the first time, and the page says so.</summary>
    private void OwnPlanPicked()
    {
        bool on = KeepTurnedOn();
        Changed();
        if (on) Status = KeepNowOn;
    }
    /// <summary>Review (run 577): his own star matchup, double or pairing stays his while he keeps his system.</summary>
    private void MatchupsPicked() { Tac.AssistantsMatchups = false; if (Tac.KeepSystem) Tac.OwnMatchups = true; }
    /// <summary>Run 578 (577's review): pressing the double call already on makes it his own, where the assistant would call it again for the next opponent.</summary>
    private void ConfirmDouble()
    {
        MatchupsPicked();
        Changed();
        Status = Tac.DoubleStar ? "Your call now: their star is doubled every game." : "Your call now: no double-team, whoever you play.";
    }
    /// <summary>This side learns the plan it runs: not in college, and an under-23 side meets for one cup.</summary>
    private bool LearnsPlan => !IsCollege && !ForU23;
    private bool KeepTurnedOn()
    {
        if (!LearnsPlan || !Tac.ChoseOwnPlan()) return false;   // where a plan isn't learned it would only cost him the halftime read
        bool was = _loading; _loading = true; KeepSystem = true; _loading = was;
        return true;
    }
    public const string KeepNowOn = "\"Keep my system\" is on: your players learn your plan by playing it. Change it in Game day.";
    [ObservableProperty] private bool _assistantPlans;
    partial void OnAssistantPlansChanged(bool value) { if (!_loading) SetAssistantDecides(value); }   // run 347: one hand-over for both switches

    public ObservableCollection<string> Presets { get; } = new();
    public ObservableCollection<string> LateGameOptions { get; } = new();
    [ObservableProperty] private string? _selectedPreset;
    [ObservableProperty] private string _newPresetName = "";
    [ObservableProperty] private string? _lateGame;
    partial void OnLateGameChanged(string? value) { if (!_loading) { Tac.LateGamePreset = value is null or NoPreset ? null : value; Changed(); } }
    private const string NoPreset = "Keep current tactics";

    [ObservableProperty] private string _opponentHeadline = "";
    [ObservableProperty] private string _scoutingReport = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _fitSummary = "";

    // Run 279 (Danny's Dec 1 note `-tactics`): the page's guide, from the engine's own constants (TacticsGuide).
    [ObservableProperty] private IReadOnlyList<TacticsGuideSection> _guide = Array.Empty<TacticsGuideSection>();
    /// <summary>The guide in two columns (sections 1, 3, 5 and 2, 4), so a short section doesn't leave a gap beside a long one.</summary>
    public IReadOnlyList<TacticsGuideSection> GuideLeft => Guide.Where((_, i) => i % 2 == 0).ToList();
    public IReadOnlyList<TacticsGuideSection> GuideRight => Guide.Where((_, i) => i % 2 == 1).ToList();
    partial void OnGuideChanged(IReadOnlyList<TacticsGuideSection> value) { OnPropertyChanged(nameof(GuideLeft)); OnPropertyChanged(nameof(GuideRight)); }
    /// <summary>Run 306 (T1, Danny's "text everywhere"): the guide starts closed; "How it works" opens it, and it stays as
    /// you left it for the rest of the session.</summary>
    [ObservableProperty] private bool _guideOpen;
    private static bool _guideShown;
    partial void OnGuideOpenChanged(bool value) { _guideShown = value; OnPropertyChanged(nameof(GuideButton)); }
    public string GuideButton => GuideOpen ? "Hide the guide" : "How it works";
    [RelayCommand] private void ToggleGuide() => GuideOpen = !GuideOpen;
    [ObservableProperty] private string _assistantPickLine = "";
    public bool HasAssistantPick => AssistantPickLine.Length > 0;
    partial void OnAssistantPickLineChanged(string value) => OnPropertyChanged(nameof(HasAssistantPick));
    public string SystemMatchup => SelectedSystem?.System is { } s ? TacticsGuide.MatchupLine(s, College) : "";
    public string SchemeMatchup => SelectedScheme?.Scheme is { } d ? TacticsGuide.MatchupLine(d) : "";
    /// <summary>What each fine-tuning slider does at its current value.</summary>
    public IReadOnlyList<string> SliderLines => new[]
    {
        TacticsGuide.SliderLine(TacticsGuide.Slider.Pace, Pace, Tac.System, College, Tac.FullCourtPress, PaceNormal),
        TacticsGuide.SliderLine(TacticsGuide.Slider.ThreeEmphasis, ThreeEmphasis),
        TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, CrashGlass),
        TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, Aggression, college: College),
        TacticsGuide.SliderLine(TacticsGuide.Slider.StarUsage, StarUsage),
    };

    /// <summary>Run 306: each slider's line as its own property, for the editors' tooltips.</summary>
    public string PaceTip => SliderLines[0];
    public string ThreeTip => SliderLines[1];
    public string GlassTip => SliderLines[2];
    public string PressureTip => SliderLines[3];
    public string StarsTip => SliderLines[4];
    private void NotifySliderLines()
    {
        OnPropertyChanged(nameof(SliderLines));
        foreach (var n in new[] { nameof(PaceTip), nameof(ThreeTip), nameof(GlassTip), nameof(PressureTip), nameof(StarsTip) }) OnPropertyChanged(n);
    }

    private Tactic Tac => Me.Tactic;
    private bool College => Session.InCollege && !ForNation;
    /// <summary>H517 (run 410): fits on this page against the club's own league (the NBA's for the NBA and a nation),
    /// or the next opponent's when that league is the stronger (H1077, run L5): the scale the game will be played on.</summary>
    private FitLevel Lvl => FitLevel.Between(Me, NextGame?.Opponent, College);
    /// <summary>H357 (run 391): the engine's rest rule for the opponent's five in a pro game (none in college).</summary>
    private Hardwood.Core.Engine.EngineConfig? Rest => Session.InCollege ? null : Hardwood.Core.Engine.EngineConfig.Default;
    /// <summary>N1 (run 323): the team this page shows: your club, or your national team when the top bar's switch is on it.</summary>
    private Team Me => Shell.ActiveTeam;
    /// <summary>N1: the page is showing your national team.</summary>
    public bool ForNation => !ReferenceEquals(Me, Session.HumanTeam);
    /// <summary>H389 (run 374): the team shown is yours to set: your club while you have one, your nation whether you do or not.</summary>
    private bool Working => Session.Employed || ForNation;
    /// <summary>Run 347 review: the pill beside the title only when the page's own club/nation switch isn't showing the flag.</summary>
    public bool ShowNationPill => ForNation && !Shell.HasNation;
    /// <summary>N1: the nation's code beside the title, with the flag ("USA"); its tooltip says it's the national team.</summary>
    public string TeamPill => ForNation ? Me.Abbreviation : "";
    /// <summary>N1: the club's next game, or (N1b, run 325) the nation's next qualifier, so the matchup parts read it too.
    /// Summer tournament games come with N3.</summary>
    private Hardwood.Core.Season.MyGame? NextGame => ForU23 ? null : ForNation ? Session.MyNationalNextGame : Session.NextClubGame;
    /// <summary>Run 421: the U23 side is shown (its games are the U23 Nations Cup's, played whole at the summer's end).</summary>
    private bool ForU23 => Me.Id == Hardwood.Core.Season.GameSession.U23SideId;   // run 353: the playoffs too

    // The overhaul (Danny, #475, D60 A): the play diagram, suggested setups, gauges and the matchup board.
    public ObservableCollection<SetupCard> Setups { get; } = new();
    public ObservableCollection<MatchupRow> Board { get; } = new();
    [ObservableProperty] private IReadOnlyList<string> _playLabels = Array.Empty<string>();
    [ObservableProperty] private OffensiveSystem _diagramSystem;
    [ObservableProperty] private DefensiveScheme _diagramScheme;
    [ObservableProperty] private string _defenceNote = "";
    public Avalonia.Media.Color Accent => Bright(Avalonia.Media.Color.Parse(Me.PrimaryColor));
    [ObservableProperty] private bool _hasOpponent;
    [ObservableProperty] private string _boardTitle = "";
    [ObservableProperty] private string _ourAttack = "";
    [ObservableProperty] private string _theirAttack = "";
    [ObservableProperty] private string _ourAttackEdge = "";
    [ObservableProperty] private string _theirAttackEdge = "";
    /// <summary>The assistant's word under the board when a side is a disadvantage (K2): why he picked it, or what he'd run.</summary>
    [ObservableProperty] private string _boardNote = "";
    public bool HasBoardNote => BoardNote.Length > 0;
    partial void OnBoardNoteChanged(string value) => OnPropertyChanged(nameof(HasBoardNote));
    /// <summary>Run 317 (H350): the system and scheme the next game will be played with (the assistant's when he sets it).</summary>
    public OffensiveSystem PlannedSystem { get; private set; }
    private double _plannedAttack, _plannedDefence;
    public DefensiveScheme PlannedScheme { get; private set; }
    /// <summary>Run 317 (H350): the GAME PLAN box's one instruction (<see cref="PlanAdvice"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdviceText), nameof(AdviceTip), nameof(HasAdvice), nameof(CanUsePick), nameof(AdviceBrush))]
    private PlanAdvice _advice = PlanAdvice.Nothing;
    public string AdviceText => Advice.Text;
    public string AdviceTip => Advice.Tip;
    public bool HasAdvice => Advice.Kind != PlanAdviceKind.None;
    public bool CanUsePick => Advice.Kind == PlanAdviceKind.UsePick && Working;
    public Avalonia.Media.IBrush AdviceBrush => new Avalonia.Media.SolidColorBrush(Advice.Kind switch
    {
        PlanAdviceKind.InUse => Controls.StatChip.Good,
        PlanAdviceKind.UsePick => _plannedAttack <= -MatchupRead.Notable || _plannedDefence <= -MatchupRead.Notable ? Controls.StatChip.Bad : Controls.StatChip.Warn,
        _ => Controls.StatChip.Muted,
    });
    [RelayCommand] private void UsePick() { if (Advice.Pick is { } p && CanUsePick) ApplySetup(p, own: false); }
    [ObservableProperty] private string _rolesTip = "";
    [ObservableProperty] private Avalonia.Media.IBrush _ourAttackBrush = Avalonia.Media.Brushes.Gray;
    [ObservableProperty] private Avalonia.Media.IBrush _theirAttackBrush = Avalonia.Media.Brushes.Gray;
    public string PaceWord => Hardwood.Core.Presentation.RailWords.Pace(Pace, PaceNormal);
    public string PaceNumber => $"{Pace:0} poss.";
    /// <summary>Run 306 review: the editors show each slider's number beside its word.</summary>
    public string PaceValue => $"{Pace:0}";
    public string ThreeNumber => $"{ThreeEmphasis:0}";
    public string CrashNumber => $"{CrashGlass:0}";
    public string AggressionNumber => $"{Aggression:0}";
    public string StarNumber => $"{StarUsage:0}";

    private static Avalonia.Media.Color Bright(Avalonia.Media.Color c)
    {
        double lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        if (lum >= 0.3) return c;
        double t = Math.Min(0.6, 0.3 - lum + 0.3);
        return Avalonia.Media.Color.FromRgb((byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));
    }

    private static string EdgeWords(double edge) => MatchupRead.Words(edge);
    private static Avalonia.Media.IBrush EdgeBrushOf(double edge) => new Avalonia.Media.SolidColorBrush(edge >= MatchupRead.Notable ? Controls.StatChip.Good : edge <= -MatchupRead.Notable ? Controls.StatChip.Bad : Controls.StatChip.Muted);

    /// <summary>The diagram, the cards and the board follow the current tactic.</summary>
    private void RefreshOverhaul()
    {
        var team = Me;
        var next = NextGame;
        var on = next?.Date ?? Session.Today;
        bool assistantSets = Tac.Auto || Tac.AssistantPlans;
        (PlannedSystem, PlannedScheme) = assistantSets && next != null ? CoachAi.PlanFor(team, next.Opponent, on, College) : (Tac.System, Tac.Scheme);
        DiagramSystem = ShownSystem; DiagramScheme = ShownScheme;   // run 347 review: the plan he'll play while he decides
        DefenceNote = PlayBook.DefenceNote(ShownScheme);
        var five = TacticSetups.StartingFive(team, on, Rest);   // H571 (run 508)
        PlayLabels = five.Select(p => Lineups.Label(p, team.Roster)).ToList();   // H386
        // Run 308 (T2): the starters' rows, as drawn; the bench is the next seven of the squad table. Rebuilt only when
        // the rows themselves change, so a chip's open role picker isn't torn down by the change it makes.
        var starters = five.Select(p => RoleRows.FirstOrDefault(r => r.Player.Id == p.Id)).Where(r => r != null).Cast<RoleRow>().ToList();
        if (!starters.SequenceEqual(StarterRows)) StarterRows = starters;
        var bench = RoleRows.Where(r => !starters.Contains(r)).Take(BenchShown).ToList();
        if (!bench.SequenceEqual(BenchRows)) { BenchRows.Clear(); foreach (var r in bench) BenchRows.Add(r); OnPropertyChanged(nameof(HasBench)); }
        RefreshChips();
        var read = next == null ? null : MatchupRead.Of(team, next.Opponent, on, College);
        double currentEdge = read?.Edge(Tac.System, Tac.Scheme) ?? 0;
        Setups.Clear();
        var suggested = TacticSetups.Suggest(team, next?.Opponent, on, College, PaceNormal);
        foreach (var s in suggested)
            Setups.Add(new SetupCard { Setup = s, Owner = this, Active = s.Matches(Tac), CurrentEdge = currentEdge,
                Pick = s.Recommended ? null : suggested.FirstOrDefault(x => x.Recommended) });
        // Run 317 (H350): with the assistant setting the plan before tip-off (Auto or AssistantPlans), the Attack and Defend
        // lines read his plan, the one that will be played, not the one saved here.
        _plannedAttack = _plannedDefence = 0;
        var rotNow = CoachAi.Rotation(team, on);
        double currentValue = MatchupRead.Value(Hardwood.Core.Model.Systems.Fit(Tac.System, rotNow, Lvl), Hardwood.Core.Model.Systems.Fit(Tac.Scheme, rotNow, Lvl),
            currentEdge, Tac.System, Tac.Scheme);
        Board.Clear();
        HasOpponent = next != null;
        BoardNote = "";
        if (next != null && read != null)
        {
            var opp = next.Opponent;
            var (ts, td) = (read.TheirSystem, read.TheirScheme);
            BoardTitle = $"Matchup board: {Hardwood.Core.Presentation.ClubNames.Call(team, opp)} vs {Hardwood.Core.Presentation.ClubNames.Call(opp, team)}";
            double ours = read.Attack(PlannedSystem), theirs = read.Defence(PlannedScheme);
            (_plannedAttack, _plannedDefence) = (ours, theirs);
            BoardNote = BoardNoteFor(read, rotNow, PlannedSystem, PlannedScheme, Lvl);
            string whose = assistantSets ? "The assistant's" : "Your";
            OurAttack = $"{whose} {Hardwood.Core.Model.Systems.Name(PlannedSystem).ToLower()} vs their {Hardwood.Core.Model.Systems.Name(td).ToLower()}";
            TheirAttack = $"Their {Hardwood.Core.Model.Systems.Name(ts).ToLower()} vs {whose.ToLower()} {Hardwood.Core.Model.Systems.Name(PlannedScheme).ToLower()}";
            OurAttackEdge = EdgeWords(ours); OurAttackBrush = EdgeBrushOf(ours);
            TheirAttackEdge = EdgeWords(theirs); TheirAttackBrush = EdgeBrushOf(theirs);
            foreach (var m in TacticSetups.Board(team, opp, on, Rest)) Board.Add(new MatchupRow { M = m });
        }
        else BoardTitle = "Matchup board: no game scheduled";
        Advice = PlanAdvice.For(suggested, Tac, currentValue, assistantSets, next?.Opponent.Abbreviation, read, Working);
        OnPropertyChanged(nameof(AdviceBrush));        RefreshStrategy();   // TX1 (run 329)
    }

    /// <summary>
    /// The assistant's line under the board (K2; run 350 review: "the best fit", since a weak assistant's own pick can differ): when a side of the plan in use is a disadvantage, either why he picked
    /// it (the fit outweighs it) or what he'd run instead. Empty when neither side is a disadvantage.
    /// </summary>
    public static string BoardNoteFor(MatchupRead read, IReadOnlyCollection<Player> rot, OffensiveSystem system, DefensiveScheme scheme, FitLevel level = default)
    {
        if (rot.Count == 0) return "";
        var pickS = CoachAi.BestSystem(rot, read.TheirScheme, level); var pickD = CoachAi.BestScheme(rot, read.TheirSystem, level);
        var lines = new List<string>();
        if (read.Attack(system) <= -MatchupRead.Notable)
            lines.Add(system == pickS ? read.WhySystem(system) : $"On offense the best fit is {Hardwood.Core.Model.Systems.Name(pickS).ToLower()}." + (read.WhySystem(pickS) is { Length: > 0 } w ? " " + w : ""));
        if (read.Defence(scheme) <= -MatchupRead.Notable)
            lines.Add(scheme == pickD ? read.WhyScheme(scheme) : $"On defense the best fit is {Hardwood.Core.Model.Systems.Name(pickD).ToLower()}." + (read.WhyScheme(pickD) is { Length: > 0 } w2 ? " " + w2 : ""));
        return lines.Count == 0 ? "" : "Assistant: " + string.Join(" ", lines);
    }

    /// <param name="own">He picked the card himself (not "Use the assistant's pick", a plan for one opponent).</param>
    public void ApplySetup(TacticSetup s, bool own = true)
    {
        if (AssistantDecides) { Status = LockedReason + "."; return; }   // run 347 review: the plan is his while he decides
        s.ApplyTo(Tac);
        bool on = own && KeepTurnedOn();   // N1 (run 577)
        Session.SaveNow();
        Refresh();
        Status = $"\"{s.Title}\" is set: {Hardwood.Core.Model.Systems.Name(s.System).ToLower()} and {Hardwood.Core.Model.Systems.Name(s.Scheme).ToLower()}." + (on ? " " + KeepNowOn : "");
    }

    public override void Refresh()
    {
        _loading = true;
        var team = Me;
        var t = team.Tactic;
        // K2 review: the option list reads the same rotation as the cards and the board (the next game's date).
        var rot = CoachAi.Rotation(team, NextGame?.Date ?? Session.Today);

        // What the next opponent will probably run, to show each option's matchup.
        var nextOpp = NextGame?.Opponent;
        var optRead = nextOpp == null ? null : MatchupRead.Of(team, nextOpp, NextGame?.Date ?? Session.Today, College);
        DefensiveScheme? theirScheme = optRead?.TheirScheme;
        OffensiveSystem? theirSystem = optRead?.TheirSystem;
        var lvl = Lvl;   // once: it looks up the next game
        var bestSystem = CoachAi.BestSystem(rot, theirScheme, lvl);
        var bestScheme = CoachAi.BestScheme(rot, theirSystem, lvl);
        Systems.Clear();
        foreach (var s in Enum.GetValues<OffensiveSystem>())
            Systems.Add(new SystemOption { Name = Hardwood.Core.Model.Systems.Name(s), Description = Hardwood.Core.Model.Systems.Describe(s), Fit = Hardwood.Core.Model.Systems.Fit(s, rot, lvl), System = s,
                Reasons = Hardwood.Core.Model.Systems.Reasons(s, rot, lvl).Select(r => (r.Effect >= 0.025 ? "+ " : r.Effect <= -0.025 ? "− " : "· ") + r.Text).ToList(),
                Matchup = optRead?.Attack(s) ?? 0, Recommended = s == bestSystem });
        Schemes.Clear();
        // Run 194: college benches also get the 1-3-1 and the match-up zone; a pro save keeps the four schemes it had.
        foreach (var d in Tactics.Schemes(College))
            Schemes.Add(new SystemOption { Name = Hardwood.Core.Model.Systems.Name(d), Description = Hardwood.Core.Model.Systems.Describe(d), Fit = Hardwood.Core.Model.Systems.Fit(d, rot, lvl), Scheme = d,
                Reasons = Hardwood.Core.Model.Systems.Reasons(d, rot, lvl).Select(r => (r.Effect >= 0.025 ? "+ " : r.Effect <= -0.025 ? "− " : "· ") + r.Text).ToList(),
                Matchup = optRead?.Defence(d) ?? 0, Recommended = d == bestScheme });
        // Run 347 (danny-assistant-decides-dec5): with the assistant deciding, the controls show his plan for the next game
        // (the one Prepare writes at tip-off), read here, not written.
        var his = HisPlanForNext(team);
        SelectedSystem = Systems.First(o => o.System == (his?.System ?? t.System));
        SelectedScheme = Schemes.FirstOrDefault(o => o.Scheme == (his?.Scheme ?? t.Scheme)) ?? Schemes[0];

        Guide = TacticsGuide.HowItWorks(College, team.Coach?[Hardwood.Core.Jobs.CoachAttr.Tactics]);
        GuideOpen = _guideShown;
        AssistantPickLine = TacticsGuide.AssistantPick(CoachAi.Rotation(team, null), FitLevel.Of(team, College), ownLeague: lvl != FitLevel.Of(team, College)); // the rotation AssistantSetup reads
        Pace = t.Pace; OnPropertyChanged(nameof(PaceOffset)); ThreeEmphasis = t.ThreePointEmphasis; CrashGlass = t.CrashGlass; Aggression = t.DefensiveAggression; StarUsage = t.StarUsage;

        RoleRows.Clear();
        var chart = team.DepthChart;
        foreach (var p in team.Roster.OrderByDescending(p => chart?.MinutesTargets.GetValueOrDefault(p.Id) ?? 0).ThenByDescending(p => p.CurrentAbility))
        {
            var choices = Roles.All.Select(i => new RoleChoice { Role = i.Role, Stars = Roles.Stars(p, i.Role) })
                .OrderByDescending(c => Roles.Natural(p, c.Role)).ThenByDescending(c => c.Stars).ToList();
            var current = t.RoleOf(p);
            var best = Roles.Best(p);
            var row = new RoleRow
            {
                Player = p, Owner = this, Choices = choices, Minutes = (chart?.MinutesTargets.GetValueOrDefault(p.Id) ?? 0) * RotationViewModel.ScaleFor(Session, team), // N1b: a FIBA game's minutes; K102 (run 562): and a 40-minute league's
                Best = $"{Roles.Info(best).Name} {StarText(Roles.Stars(p, best))}",
                Short = Lineups.Label(p, team.Roster),
            };
            row.Selected = choices.First(c => c.Role == current);
            RoleRows.Add(row);
        }

        Stoppers.Clear();
        Stoppers.Add(new StopperOption());
        foreach (var p in team.Roster.OrderByDescending(p => p.Attributes[Attr.PerimeterDefense])) Stoppers.Add(new StopperOption { Player = p });
        SelectedStopper = Stoppers.FirstOrDefault(s => s.Player?.Id == (his != null ? his.Value.Stopper : t.StarStopperId)) ?? Stoppers[0];
        DoubleStar = his?.Double ?? t.DoubleStar;
        FullCourtPress = t.FullCourtPress;
        double pf = Hardwood.Core.Model.Systems.PressFit(rot);
        PressFitText = $"Your rotation suits the press {StarText(pf * 5)}"
                       + (Hardwood.Core.Model.Systems.PressReasons(rot).FirstOrDefault() is { } why ? $": {char.ToLowerInvariant(why.Text[0])}{why.Text[1..]}." : ".");
        HalftimeAdjust = t.HalftimeAdjust;
        KeepSystem = t.KeepSystem;
        AssistantPlans = t.AssistantPlans;

        Presets.Clear();
        foreach (var pr in t.Presets) Presets.Add(pr.Name);
        LateGameOptions.Clear();
        LateGameOptions.Add(NoPreset);
        foreach (var pr in t.Presets) LateGameOptions.Add(pr.Name);
        LateGame = t.LateGamePreset is { } lg && t.Presets.Any(p => p.Name == lg) ? lg : NoPreset;

        var next = NextGame;
        if (next != null)
        {
            var opp = next.Opponent;
            OpponentHeadline = $"Next: {next.Versus(opp.FullName)}, {next.Date:MMM d}" + (next.Competition != Session.League.Name ? $" ({next.Competition})" : "");
            ScoutingReport = CoachAi.ScoutingReport(team, opp, next.Date, College, Session.ReadOpponent(team, opp, next.Date));
        }
        else { OpponentHeadline = ForU23 ? "U23 Nations Cup: its draw is made and played at the summer's end, with this tactic" : ForNation ? "No qualifier to play: the next window's games aren't drawn yet" : "No game scheduled"; ScoutingReport = ""; }

        _loading = false;
        UpdateFitSummary();
    }

    private void UpdateFitSummary()
    {
        if (!_loading) RefreshOverhaul();
        // Run 306 review: the rotation for the next game's date, as the pickers, the diagram and the board read it.
        var rot = CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today);
        var (shSys, shSch) = (ShownSystem, ShownScheme);   // run 347 review
        double sf = Hardwood.Core.Model.Systems.Fit(shSys, rot, Lvl), df = Hardwood.Core.Model.Systems.Fit(shSch, rot, Lvl);
        var misfits = RoleRows.Where(r => r.Minutes > 0 && r.Selected != null && r.Selected.Stars < 2.5).Select(r => r.Player.LastName).ToList();
        FitSummary = $"Your rotation fits {Hardwood.Core.Model.Systems.Name(shSys).ToLower()} {StarText(sf * 5)} and {Hardwood.Core.Model.Systems.Name(shSch).ToLower()} {StarText(df * 5)}."
                     + (misfits.Count > 0 ? $" Poor role fits among players who get minutes: {string.Join(", ", misfits)}." : "");
        OnPropertyChanged(nameof(PaceText));
        NotifySliderLines();
        if (!_loading) { RefreshRail(rot, sf, df); RefreshDefence(); RefreshOffence(); BuildSteps(); }   // run 348: the tiles and the Offence chain; run 349: the Defence chain
    }

    // ---- Run 306 (T1): the FM-style Overview (`claude/tactics-overhaul-design.md`) ----

    /// <summary>The rail's box headers, in the club's colour with an ink that reads on it (run 301's Staff panels).</summary>
    public Avalonia.Media.IBrush HeaderBrush => new Avalonia.Media.SolidColorBrush(ThemeService.AccentFor(Me));
    public Avalonia.Media.IBrush HeaderInk => new Avalonia.Media.SolidColorBrush(ThemeService.ReadableOn(ThemeService.AccentFor(Me), Avalonia.Media.Colors.White));
    [ObservableProperty] private string _offenceName = "";
    [ObservableProperty] private string _defenceName = "";
    [ObservableProperty] private IReadOnlyList<TacticWord> _offenceWords = Array.Empty<TacticWord>();
    [ObservableProperty] private IReadOnlyList<TacticWord> _defenceWords = Array.Empty<TacticWord>();
    [ObservableProperty] private IReadOnlyList<TacticWord> _planWords = Array.Empty<TacticWord>();
    [ObservableProperty] private IReadOnlyList<TacticNote> _notes = Array.Empty<TacticNote>();
    public bool HasNotes => Notes.Count > 0;
    partial void OnNotesChanged(IReadOnlyList<TacticNote> value) => OnPropertyChanged(nameof(HasNotes));
    /// <summary>The header's three bars (FM's familiarity): how well the rotation suits the system, the scheme and its roles, 0–100.</summary>
    [ObservableProperty] private double _offenceFit;
    [ObservableProperty] private double _defenceFit;
    [ObservableProperty] private double _rolesFit;
    [ObservableProperty] private string _offenceFitText = "";
    [ObservableProperty] private string _defenceFitText = "";
    [ObservableProperty] private string _rolesFitText = "";

    /// <summary>Which box's editor is open in place of the squad: "", "Offence", "Defence" or "Plan".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditingOffence), nameof(EditingDefence), nameof(EditingPlan), nameof(ShowSquad), nameof(EditorTitle))]
    private string _editor = "";
    public bool EditingOffence => Editor == "Offence";
    public bool EditingDefence => Editor == "Defence";
    public bool EditingPlan => Editor == "Plan";
    public bool ShowSquad => Editor.Length == 0;
    public string EditorTitle => Editor switch { "Offence" => "OFFENCE", "Defence" => "DEFENCE", "Plan" => "GAME PLAN", _ => "SQUAD" };
    [RelayCommand] private void EditOffence() => Editor = Editor == "Offence" ? "" : "Offence";
    [RelayCommand] private void EditDefence() => Editor = Editor == "Defence" ? "" : "Defence";
    [RelayCommand] private void EditPlan() => Editor = Editor == "Plan" ? "" : "Plan";
    [RelayCommand] private void CloseEditor() => Editor = "";

    private static Avalonia.Media.IBrush TextBrush =>
        Avalonia.Application.Current is { } app && Avalonia.Controls.ResourceNodeExtensions.TryFindResource(app, "HwTextBrush", out var b) && b is Avalonia.Media.IBrush br
            ? br : new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#E6EAF0"));

    private static string Pct(double fit) => $"{Math.Round(fit * 100):0}";

    /// <summary>The rail's words, the header's bars and the notes, from the tactic in use.</summary>
    private void RefreshRail(IReadOnlyCollection<Player> rot, double sf, double df)
    {
        var text = TextBrush;
        var t = Tac;
        OffenceName = Hardwood.Core.Model.Systems.Name(t.System);
        DefenceName = Hardwood.Core.Model.Systems.Name(t.Scheme);
        var lines = SliderLines;
        OffenceWords = new[]
        {
            new TacticWord("Pace", PaceWord, lines[0], text),
            new TacticWord("3PT", ThreeText, lines[1], text),
            new TacticWord("Glass", CrashText, lines[2], text),
            new TacticWord("Stars", StarText2, lines[4], text),
        };
        // Run 309 review: the DEFENCE words come from the same place as the live game's.
        DefenceWords = Hardwood.Core.Presentation.RailWords.Defence(t, Me.Roster, College, PressFitText)
            .Select(x => new TacticWord(x.Label, x.Value, x.Tip, text)).ToList();

        var pw = new List<TacticWord>();
        var next = NextGame;
        if (next != null)
        {
            pw.Add(new TacticWord("Next", $"{next.Opponent.Abbreviation} ({(next.Neutral ? "N" : next.Home ? "H" : "A")}) · {next.Date:MMM d}", OpponentHeadline, text));
            pw.Add(new TacticWord("Attack", OurAttackEdge, OurAttack, OurAttackBrush));
            pw.Add(new TacticWord("Defend", TheirAttackEdge, TheirAttack, TheirAttackBrush));
        }
        else pw.Add(new TacticWord("Next", "No game", "No game on your schedule yet.", text));
        pw.Add(new TacticWord("Plans", t.AssistantPlans ? "Assistant" : "You", t.AssistantPlans ? "Before every game the assistant sets the system, scheme and star matchup from his scouting report." : t.KeepSystem ? "Your system and scheme all game; " + (t.OwnMatchups ? "your matchups too." : "before every game the assistant sets the star matchup and the double.") : "You set the plan; the assistant only advises.", text));
        // K52 (run 463): how well the side knows the plan it would run (familiarity grows with use).
        var (fs, fsc) = (ShownSystem, ShownScheme);   // review: the plan that will be played
        double fo = Familiarity.Of(t, fs), fd = Familiarity.Of(t, fsc);
        if (LearnsPlan) pw.Add(new TacticWord("Familiar",   // N1 (run 577)
             $"{Familiarity.Word(Math.Min(fo, fd))} · {fo * 100:F0}/{fd * 100:F0}",
            $"How well your players know {Hardwood.Core.Model.Systems.Name(fs).ToLower()} ({fo * 100:F0}%) and {Hardwood.Core.Model.Systems.Name(fsc).ToLower()} defence ({fd * 100:F0}%). "
            + "Every game you run a plan they learn it a little more, and forget the others a little: about 20 games of one plan makes it fluid. "
            + "A plan above the league's usual is worth a little on every shot; one they rarely run costs a little." + FamiliarGames(fo, fd), text));
        pw.Add(new TacticWord("Late", t.LateGamePreset ?? "As is", "Late-game tactics (last 5 minutes, within 6 points): " + (t.LateGamePreset is { } lg ? $"the \"{lg}\" preset." : "keep the current tactics."), text));
        PlanWords = pw;

        // The header's bars: the system and scheme fits, and the share of minutes played in a role that suits the player.
        double mins = 0, good = 0;
        foreach (var r in RoleRows) if (r.Minutes > 0 && r.Selected != null) { mins += r.Minutes; good += r.Minutes * Math.Clamp(r.Selected.Stars / 5, 0, 1); }
        // With no minutes set (an automatic depth chart), the rotation the sim plays counts equally.
        if (mins <= 0)
        {
            var inRot = rot.Select(p => p.Id).ToHashSet();
            foreach (var r in RoleRows) if (inRot.Contains(r.Player.Id) && r.Selected != null) { mins += 1; good += Math.Clamp(r.Selected.Stars / 5, 0, 1); }
        }
        double rf = mins > 0 ? good / mins : 0;
        // Run 317 (H348): the bar rates the players' talent in their roles; say how much of it is the choice you made.
        double inBest = 0, all = 0;
        bool byMinutes = RoleRows.Any(r => r.Minutes > 0 && r.Selected != null);
        var rotIds = rot.Select(p => p.Id).ToHashSet();
        foreach (var r in RoleRows)
        {
            double w = r.Selected == null ? 0 : byMinutes ? r.Minutes : rotIds.Contains(r.Player.Id) ? 1 : 0;
            if (w <= 0) continue;
            all += w; if (r.Selected!.Role == Roles.Best(r.Player)) inBest += w;
        }
        RolesTip = "How well the players who get minutes suit their roles, weighted by minutes (100 = every one a five-star fit; a weaker player is a weaker fit in any role)."
            + (all > 0 ? $" {Math.Round(inBest / all * 100):0}% of the minutes are in each player's best role." : "");
        OffenceFit = sf * 100; DefenceFit = df * 100; RolesFit = rf * 100;
        OffenceFitText = Pct(sf);   // H371 (run 320): a number, as the bar shows; the tooltip says Balanced is the baseline
        DefenceFitText = Pct(df);
        RolesFitText = mins > 0 ? Pct(rf) : "—";

        // Positives and negatives: the fit ingredients, role misfits among players who play, the matchup edges.
        var notes = new List<(double w, TacticNote n)>();
        var lvl = Lvl;
        foreach (var r in Hardwood.Core.Model.Systems.Reasons(ShownSystem, rot, lvl))
            if (Math.Abs(r.Effect) >= 0.025) notes.Add((Math.Abs(r.Effect), TacticNote.Of(r.Effect > 0, "Offence", r.Text)));
        foreach (var r in Hardwood.Core.Model.Systems.Reasons(ShownScheme, rot, lvl))
            if (Math.Abs(r.Effect) >= 0.025) notes.Add((Math.Abs(r.Effect), TacticNote.Of(r.Effect > 0, "Defence", r.Text)));
        var misfits = RoleRows.Where(r => r.Minutes > 0 && r.Selected != null && r.Selected.Stars < 2.5).Select(r => r.Player.LastName).ToList();
        if (misfits.Count > 0) notes.Add((0.07, new TacticNote(false, $"Roles · poor fit: {string.Join(", ", misfits.Take(3))}{(misfits.Count > 3 ? $" +{misfits.Count - 3}" : "")}",
            $"Under 2½ stars in their roles among players who get minutes: {string.Join(", ", misfits)}.")));
        if (next != null && OurAttackEdge.Length > 0)
        {
            var read = MatchupRead.Of(Me, next.Opponent, next.Date, College);
            double a = read.Attack(PlannedSystem), d = read.Defence(PlannedScheme);
            if (Math.Abs(a) >= MatchupRead.Notable) notes.Add((Math.Abs(a), new TacticNote(a > 0, $"Matchup · attack: {OurAttackEdge}", OurAttack)));
            if (Math.Abs(d) >= MatchupRead.Notable) notes.Add((Math.Abs(d), new TacticNote(d > 0, $"Matchup · defence: {TheirAttackEdge}", TheirAttack)));
        }
        Notes = notes.Where(x => x.n.Good).OrderByDescending(x => x.w).Take(3).Select(x => x.n)
            .Concat(notes.Where(x => !x.n.Good).OrderByDescending(x => x.w).Take(3).Select(x => x.n)).ToList();
    }

    public void RoleChanged(RoleRow row)
    {
        if (_loading || row.Selected == null || !Working) return;   // run 308 review: as the sliders (H52)
        if (row.Selected.Role == Roles.Best(row.Player)) Tac.Roles.Remove(row.Player.Id);
        else Tac.Roles[row.Player.Id] = row.Selected.Role;
        Changed();
    }

    private void ApplySliders()
    {
        if (!_loading) NotifySliderLines();   // run 279: the lines follow the value even out of work
        if (_loading || !Working) return;   // H52 (run 84)
        var t = Tac;
        t.Pace = Pace; t.ThreePointEmphasis = (int)ThreeEmphasis; t.CrashGlass = (int)CrashGlass; t.DefensiveAggression = (int)Aggression; t.StarUsage = (int)StarUsage;
        Changed();
    }

    private void Changed()
    {
        Status = "";   // run 377: the last button's message isn't about this change
        UpdateFitSummary();
        Session.SaveNow();
    }

    /// <summary>What the assistant's buttons set, as one string to compare before and after (bug list H2).</summary>
    private string PlanKey(bool roles)
    {
        var t = Tac;
        string key = $"{t.System}|{t.Scheme}|{t.StarStopperId}|{t.DoubleStar}|{t.FullCourtPress}|{t.BenchCalls}";
        if (roles) key += "|" + string.Join(",", Me.Roster.OrderBy(p => p.Id).Select(p => $"{p.Id}:{t.RoleOf(p)}"));
        return key;
    }

    [RelayCommand]
    public void AssistantSetup()
    {
        if (!Working) return;
        if (AssistantDecides) { Status = LockedReason + "."; return; }   // run 347 review: the plan is his while he decides
        var presets = Tac.Presets; var late = Tac.LateGamePreset;
        string before = PlanKey(true);
        CoachAi.AssistantSetup(Me, College);
        Tac.Presets = presets; Tac.LateGamePreset = late;
        bool same = PlanKey(true) == before;
        Session.SaveNow();
        Refresh();
        // Bug list H2: say so when nothing changed.
        Status = same ? "Already the assistant's set-up: the system, scheme and roles were his picks. Nothing changed."
            : "Your assistant picked the system and scheme that suit the roster and put everyone in his best role.";
    }

    [RelayCommand]
    public void UseSuggestion()
    {
        if (!Working) return;
        if (AssistantDecides) { Status = LockedReason + "."; return; }   // run 347 review: the plan is his while he decides
        var next = NextGame;
        // H2 (the run 62 finder, start of the playoffs): with no game scheduled yet, say so instead of nothing.
        if (next == null) { Status = "No game on your schedule yet, so there's no opponent to plan for. Try again once your next game is set."; return; }
        var team = Me;
        var opp = next.Opponent;
        var rot = CoachAi.Rotation(team, next.Date);
        string before = PlanKey(false);
        // Run 350: his suggestion is his call (the scouting report's), so a weak assistant's misses come with it.
        (Tac.System, Tac.Scheme, Tac.StarStopperId, Tac.DoubleStar) = CoachAi.HisCall(team, opp, next.Date, College);
        Tac.OwnMatchups = false; Tac.AssistantsMatchups = true;   // N1 (run 577)
        if (College) Tac.FullCourtPress = CoachAi.Presses(rot, true);
        bool same = PlanKey(false) == before;
        Session.SaveNow();
        Refresh();
        Status = same ? $"Already the assistant's game plan for {NickOf(opp)}. Nothing changed." : $"Game plan set for {NickOf(opp)}.";
    }

    [RelayCommand]
    public void SavePreset()
    {
        if (!Working) return;
        var name = NewPresetName.Trim();
        if (name.Length == 0) { Status = "Name the plan first."; return; }
        Tac.Presets.RemoveAll(p => p.Name == name);
        var plan = TacticPreset.From(Tac, name);
        if (ShowsHisPlan) { plan.System = ShownSystem; plan.Scheme = ShownScheme; plan.DoubleStar = ShownDouble; }   // run 377: the plan on screen, his
        Tac.Presets.Add(plan);
        NewPresetName = "";
        Session.SaveNow();
        Refresh();
        Status = $"Saved \"{name}\".";
    }

    [RelayCommand]
    public void LoadPreset()
    {
        if (!Working) return;
        if (AssistantDecides) { Status = LockedReason + "."; return; }   // run 347 review: the plan is his while he decides
        var pr = Tac.Presets.FirstOrDefault(p => p.Name == SelectedPreset);
        if (pr == null) { Status = "Pick a plan to load."; return; }
        pr.ApplyTo(Tac);
        bool on = KeepTurnedOn();   // N1 (run 577)
        if (Tac.DoubleStar) MatchupsPicked();
        Session.SaveNow();
        Refresh();
        Status = $"Loaded \"{pr.Name}\"." + (on ? " " + KeepNowOn : "");
    }

    [RelayCommand]
    public void DeletePreset()
    {
        if (!Working) return;
        if (SelectedPreset == null) return;
        Tac.Presets.RemoveAll(p => p.Name == SelectedPreset);
        if (Tac.LateGamePreset == SelectedPreset) Tac.LateGamePreset = null;
        if (Tac.Own?.Games is { } kept && kept.LateGamePreset == SelectedPreset) kept.LateGamePreset = null;
        Session.SaveNow();
        Refresh();
    }

    /// <summary>Run 306 review: the Offence editor's reset leaves Pressure (the Defence editor's slider) alone.</summary>
    [RelayCommand]
    public void ResetOffenceSliders()
    {
        if (!Working) return;
        var d = new Tactic();
        Tac.Pace = PaceNormal; Tac.ThreePointEmphasis = d.ThreePointEmphasis; Tac.CrashGlass = d.CrashGlass; Tac.StarUsage = d.StarUsage;
        Session.SaveNow();
        Refresh();
    }

    [RelayCommand]
    public void ResetSliders()
    {
        if (!Working) return;
        var d = new Tactic();
        Tac.Pace = PaceNormal; Tac.ThreePointEmphasis = d.ThreePointEmphasis; Tac.CrashGlass = d.CrashGlass; Tac.DefensiveAggression = d.DefensiveAggression; Tac.StarUsage = d.StarUsage;
        Session.SaveNow();
        Refresh();
    }
}
