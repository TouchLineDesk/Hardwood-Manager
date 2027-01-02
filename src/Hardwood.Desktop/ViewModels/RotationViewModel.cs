using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Engine;

namespace Hardwood.Desktop.ViewModels;

public sealed partial class RotationRow : ObservableObject
{
    public required Player Player { get; init; }
    public RotationViewModel Owner { get; init; } = null!;
    public string Name => Player.Name;
    public string Pos => Player.PrimaryPosition + (Player.SecondaryPosition is { } s ? "/" + s : "");
    /// <summary>H135 (run 385): the page shows ability as every other page does (CA), not the attribute average over ten ("OVR").</summary>
    public int Ca => Player.CurrentAbility;
    public string Health { get; init; } = "";
    /// <summary>Fit for the next game (run 344: read at the next game's date, so a man back by then can start).</summary>
    public bool Healthy { get; init; }
    /// <summary>Run 344: hurt today but fit by the next game (the mock-up's amber "BACK TUE · FIT TO START").</summary>
    public bool Doubtful { get; init; }
    /// <summary>S3 part 2 (run 505): "Tired" or "Worn out" at the next game (empty below that), and the tip that explains it.</summary>
    public string Tired { get; init; } = "";
    public string TiredTip { get; init; } = "";
    /// <summary>Run 344: his mood is in the Unhappy band (the minutes list's "Wants minutes" when he gets none).</summary>
    public bool Restless { get; init; }
    public bool OutForNext => !Healthy;
    /// <summary>Run 471: out for the next game because he's away with his national team (the nation's name), not hurt.</summary>
    public string? AwayWith { get; init; }
    /// <summary>Run 344: the card's tag on the court: why it's red or amber, else position and ability.</summary>
    public string Tag => !Healthy ? (AwayWith != null ? "AWAY · DRAG A SUB HERE" : "INJURED · DRAG A SUB HERE") : Doubtful ? $"{Health.ToUpperInvariant()} · FIT TO START" : Tired.Length > 0 ? $"{Pos} · {Player.CurrentAbility} · {Tired.ToUpperInvariant()}" : $"{Pos} · {Player.CurrentAbility}";
    public Avalonia.Media.IBrush Ring => !Healthy ? Bad : Doubtful ? AmberBrush : GoodRing;
    public Avalonia.Media.IBrush TagBg => !Healthy ? Bad : Doubtful ? AmberBg : TagDark;
    public Avalonia.Media.IBrush TagFg => !Healthy ? White : Doubtful ? SoftAmber : TagInk;
    /// <summary>Run 344: the note beside his minutes (Tiring past 34, an injured player left in, a restless man with none).</summary>
    public string Note => !Healthy && IsStarter ? (AwayWith != null ? "Away starter" : "Injured starter") : !Healthy && Minutes > 0 ? (AwayWith != null ? "Away: set 0" : "Injured: set 0") : !Healthy ? (AwayWith != null ? $"With {AwayWith}" : "Injured")
        : Tired.Length > 0 && Minutes > 0 ? Tired : Minutes > TiringFrom ? "Tiring" : Minutes == 0 && Restless ? "Wants minutes" : "";
    public Avalonia.Media.IBrush NoteBrush => !Healthy && (IsStarter || Minutes > 0) ? SoftRed : !Healthy ? Muted : SoftAmber;
    public string BenchTag => !Healthy ? (AwayWith != null ? "AWAY" : "INJ") : Minutes > 0 ? $"{Minutes:0}'" : "";
    /// <summary>Run 344: the minutes list's tag: his spot (PG…C) for a starter, B off the bench, nothing out of the rotation.</summary>
    public string SlotTag => IsStarter ? SpotLabel : Minutes > 0 ? "B" : "";
    private string _spotLabel = "";
    public string SpotLabel { get => _spotLabel; set { _spotLabel = value; OnPropertyChanged(nameof(SlotTag)); } }
    private static readonly Avalonia.Media.IBrush AmberBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F59E0B")),
        AmberBg = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3A2E14")), SoftAmber = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F0C56A")),
        GoodRing = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#7FDCA0")), White = Avalonia.Media.Brushes.White,
        TagDark = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#E60F1218")), TagInk = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#C8CDD6")),
        SoftRed = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F3A0A0")), Muted = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#9AA3B2")),
        GreenBar = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#22C55E"));
    [ObservableProperty] private bool _isStarter;
    [ObservableProperty] private double _minutes;
    public string MinutesText => Minutes.ToString("0");

    // Run 73 (review #13 rank 10): the depth chart's cards, chips and minute bars.
    public Team? Team { get; init; }
    /// <summary>K76 (run 467): "J. Williams", or the full name when a team-mate has the same surname and initial.</summary>
    public string ShortName => Lineups.Initialled(Player, Team?.Roster ?? (IEnumerable<Player>)new[] { Player });
    /// <summary>The line under a starter's name on the court: rating and minutes, or why he can't play.</summary>
    public string CardLine => Healthy ? $"CA {Ca} · {Minutes:0} min" : $"CA {Ca} · {Health}";
    /// <summary>A bench chip: who, where, and how much he plays.</summary>
    public string ChipLine => $"{ShortName} · {Pos} · {Ca} · " + (!Healthy ? Health : Minutes > 0 ? $"{Minutes:0} min" : "DNP");
    public string ChipTip => !Healthy ? (AwayWith != null ? $"{Name} is away with {AwayWith} until {Player.AwayUntil:MMM d}. He can't start until he's back."
            : $"{Name} is out: {Player.Injury?.Name}. He can't start until he's back.")
        : (TiredTip.Length > 0 ? TiredTip + " " : "") + "Pick him to start: at the spot you picked on the court, or at his own position. He takes the starter's minutes.";
    /// <summary>Run 344 (the mock-up's bars): green, amber past 34 minutes, red for an injured player with minutes.</summary>
    public Avalonia.Media.IBrush BarBrush => !Healthy ? (Minutes > 0 ? Bad : Bench) : Minutes > TiringFrom ? AmberBrush : GreenBar;
    private static readonly Avalonia.Media.IBrush Bad = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F85149"));
    private static readonly Avalonia.Media.IBrush Bench = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#6E7C8F"));
    /// <summary>Run 613: his injury risk in the next game at these minutes, as five blocks (0 when he doesn't play), and its tip.</summary>
    public int RiskLevel => Healthy && !Owner.ForNation ? InjuryRisk.Level(Risk.Total) : 0;
    public bool ShowRisk => !Owner.ForNation;
    private InjuryRisk Risk => Owner.RiskOf(Player, Minutes);
    public string RiskTip
    {
        get
        {
            if (!Healthy) return $"{Name} doesn't play in the next game.";
            if (Owner.ForNation) return "Your club's games only: a national team's qualifiers bring no injuries.";
            if (Minutes <= 0) return "No minutes, no risk.";
            var r = Risk; int legs = new Controls.Impact(r.Tired).Percent;
            return $"{Name}'s injury risk in the next game at {MinutesText} minutes: {InjuryRisk.Word(r.Total).ToLowerInvariant()}, {new Controls.Impact(r.Total).Text} against normal."
                + (legs > 0 ? $" Tired legs add {legs}%." : "") + " His page shows every part.";
        }
    }
    public string Role => IsStarter ? "Starter" : Minutes > 0 ? "Bench" : "Out of the rotation";

    [RelayCommand] private void More() => Minutes = Math.Min(Most, Minutes + 2);
    /// <summary>Run 344: a player's minutes run 0–48 (the mock-up), in steps of two.</summary>
    public const double MaxMinutes = 48;
    /// <summary>K102 (run 562): the most one man can play in a game on this page: 48, or 40 where a game is 40 minutes.</summary>
    /// <summary>The minutes past which a man tires: 34 of a 48-minute game, the same share of a shorter one.</summary>
    public double TiringFrom => 34 * Most / MaxMinutes;
    public double Most => Owner?.GameLength ?? MaxMinutes;
    [RelayCommand] private void Less() => Minutes = Math.Max(0, Minutes - 2);
    /// <summary>Review (run 344): an injured player's minutes can still come down to 0 (the hold asks for that); only + needs him fit.</summary>
    public bool CanLess => Healthy || Minutes > 0;

    partial void OnMinutesChanged(double value)
    {
        OnPropertyChanged(nameof(MinutesText)); OnPropertyChanged(nameof(CardLine)); OnPropertyChanged(nameof(ChipLine)); OnPropertyChanged(nameof(Role));
        OnPropertyChanged(nameof(Note)); OnPropertyChanged(nameof(NoteBrush)); OnPropertyChanged(nameof(BarBrush)); OnPropertyChanged(nameof(BenchTag)); OnPropertyChanged(nameof(SlotTag)); OnPropertyChanged(nameof(CanLess));
        OnPropertyChanged(nameof(RiskLevel)); OnPropertyChanged(nameof(RiskTip));
        Owner.Recalc();
    }
    partial void OnIsStarterChanged(bool value) { OnPropertyChanged(nameof(BarBrush)); OnPropertyChanged(nameof(Role)); OnPropertyChanged(nameof(Note)); OnPropertyChanged(nameof(NoteBrush)); OnPropertyChanged(nameof(SlotTag)); }
}

public sealed partial class StarterSlot : ObservableObject
{
    public required Position Position { get; init; }
    public RotationViewModel Owner { get; init; } = null!;
    public string Label => Position.ToString();
    public ObservableCollection<Player> Options { get; } = new();
    [ObservableProperty] private Player? _selected;
    partial void OnSelectedChanged(Player? value) => Owner.StartersChanged();

    // Run 73: the slot as a card on the half court.
    [ObservableProperty] private RotationRow? _row;
    [ObservableProperty] private bool _picked;
    public double Left { get; init; }
    public double Top { get; init; }
    public bool Filled => Row != null;
    public bool Empty => Row == null;
    public string Tip => Row == null ? $"No {Label}: pick a bench player to start here."
        : $"{Row.Name} starts at {Label}. Click, then a bench player to swap him out, or another starter to swap spots.";
    partial void OnRowChanged(RotationRow? value) { OnPropertyChanged(nameof(Filled)); OnPropertyChanged(nameof(Empty)); OnPropertyChanged(nameof(Tip)); OnPropertyChanged(nameof(Ring)); OnPropertyChanged(nameof(SpotBg)); }
    /// <summary>Run 344: the spot's ring (red when its man is out for the next game or nobody's there, amber when he's back just in time).</summary>
    public Avalonia.Media.IBrush Ring => Row?.Ring ?? SquadHeaderModel.Red;
    public Avalonia.Media.IBrush SpotBg => Row is { Healthy: true } ? SpotGreen : SpotRed;
    private static readonly Avalonia.Media.IBrush SpotGreen = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1F7A4A")), SpotRed = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#7A2020"));
}

public sealed partial class RotationViewModel : PageViewModel
{
    /// <summary>Run 307 (T4): the page's "?" (it was a paragraph under the title).</summary>
    public static readonly string[] Help =
    {
        "Starters by position, then the minutes each player gets.",
        "The game follows these targets and adjusts for fatigue and foul trouble.",
        "\"Suggest rotation\" fills it from the best healthy players.",
        "It starts automatic: your assistant picks before every game, and looking here changes nothing. It becomes yours when you change something or press \"Set it myself\"; \"Back to automatic\" hands it back.",
        "The five blocks are a player's injury risk in the next game: three is normal. More minutes, age and tired legs add to it.",
        "The minutes should add up to five men for the whole game: 240 where a game is 48 minutes, 200 where it is 40. The total turns green when they do.",
    };

    public override string Title => "Rotation";
    /// <summary>N1 (run 323): the page is showing your national team (the top bar's switch).</summary>
    public bool ForNation => !ReferenceEquals(Shell.ActiveTeam, Session.HumanTeam);
    /// <summary>H389 (run 374): your club while you have one, your nation whether you do or not.</summary>
    private bool Working => Session.Employed || ForNation;
    /// <summary>N1: the nation's code beside the title, with the flag ("USA"); its tooltip says it's the national team.</summary>
    public string TeamPill => ForNation ? Shell.ActiveTeam.Abbreviation : "";
    /// <summary>Run 421: the pill's text ("ESP", or "ESP U23" for the U23 side).</summary>
    public string PillText => ForNation ? Shell.SidePill(Shell.ActiveTeam) : "";
    /// <summary>N1b (run 325): a FIBA game is 40 minutes, so the national team's minutes are shown out of 200. The chart keeps the
    /// 48-minute scale (the engine reads the targets as shares of the game), so a change is stored back at 240.
    /// K102 (run 562): a club's too, in a 40-minute league and in college.</summary>
    public double MinuteScale => ScaleFor(Session, Shell.ActiveTeam);
    /// <summary>The minutes the five spots share in a game on this page: 200 where a game is 40 minutes, else 240.</summary>
    public double GameTotal => 240 * MinuteScale;
    /// <summary>A game's length on this page, in minutes.</summary>
    public double GameLength => GameTotal / 5;
    /// <summary>K102: what a chart's 48-minute targets are multiplied by to read as minutes of <paramref name="side"/>'s games.</summary>
    public static double ScaleFor(Hardwood.Core.Season.GameSession s, Team side) =>
        !ReferenceEquals(side, s.HumanTeam) || s.InCollege ? FibaTotal / 240 : (s.HumanLeague?.Profile.Rules ?? s.League.Rules).GameMinutes / 48.0;
    public const double FibaTotal = 200;
    /// <summary>N1b: the chart's own minutes as loaded, so a row nobody touched is stored back exactly (viewing never rounds a saved plan).</summary>
    private Dictionary<int, double> _loadedMinutes = new();
    public ObservableCollection<RotationRow> Rows { get; } = new();
    public ObservableCollection<StarterSlot> Starters { get; } = new();
    [ObservableProperty] private string _totalText = "";
    [ObservableProperty] private bool _totalOk;
    [ObservableProperty] private string _status = "";

    private bool _loading;

    // Run 73 (review #13 rank 10): the depth chart. The five on a half court, the bench as chips, minutes as bars;
    // the table one switch away (the same words as Roster, Schedule and the market).
    public string[] Views { get; } = { "Cards", "Full table" };
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowTable))] private string _view = "Cards";
    public bool ShowCards => View == "Cards";
    public bool ShowTable => !ShowCards;
    public ObservableCollection<RotationRow> Bench { get; } = new();
    /// <summary>Everyone, starters first in court order, then the bench by minutes: the minute bars.</summary>
    public ObservableCollection<RotationRow> MinuteRows { get; } = new();
    [ObservableProperty] private Avalonia.Media.Color _accent = Avalonia.Media.Color.Parse("#F0A33A");
    [ObservableProperty] private string _hint = "";
    [ObservableProperty] private string _shareText = "";
    public StarterSlot? PickedSlot => Starters.FirstOrDefault(s => s.Picked);

    /// <summary>The court the cards sit on (50 × 47 ft, drawn to fill it exactly) and a card's size.</summary>
    public const double CourtWidth = 470, CourtHeight = CourtWidth * 47 / 50, CardWidth = 168, CardHeight = 100;
    /// <summary>Run 344: the court's panel (the court plus its padding).</summary>
    public const double CourtPanelWidth = CourtWidth + 26;
    /// <summary>Run 344: the fit players' minutes (the "N / 240" over the minutes list).</summary>
    [ObservableProperty] private double _fitTotal;
    /// <summary>Where each position stands, in feet from the left sideline and the baseline: the point guard up top,
    /// the wings out wide, the bigs on the blocks.</summary>
    private static readonly (double x, double y)[] Spots = { (25, 37), (43, 24), (7, 24), (36, 7.5), (14, 7.5) };
    public static (double left, double top) SpotFor(int slot)
    {
        var (x, y) = Spots[slot];
        double left = x / 50 * CourtWidth - CardWidth / 2, top = CourtHeight - y / 47 * CourtHeight - CardHeight / 2;
        return (Math.Clamp(left, 0, CourtWidth - CardWidth), Math.Clamp(top, 0, CourtHeight - CardHeight));
    }

    public RotationViewModel(MainViewModel shell) : base(shell) { }

    /// <summary>Run 613: a man's injury risk in your club's next game.</summary>
    internal InjuryRisk RiskOf(Player p, double minutes) => Session.InjuryRiskOf(p, minutes, _riskOn);
    private DateOnly _riskOn;



    private bool _keepAuto, _display;
    private DepthChart _chart = new();
    /// <summary>The chart the page edits: on your first change it becomes the club's (run 307 review: until then a
    /// "Keep automatic" club keeps no chart).</summary>
    private DepthChart EditChart()
    {
        var team = Shell.ActiveTeam;
        if (team.DepthChart == null && !_display) { TakeRotation(); team.DepthChart = _chart; }
        return team.DepthChart ?? _chart;
    }

    /// <summary>SA1 (run 579 review): a rotation of your own takes the games back from your assistant, all but the plan: the state Tactics calls "My assistant".</summary>
    private void TakeRotation() => CoachAi.TakeBackGames(Shell.ActiveTeam, Session.Today, planToo: false);

    public override void Refresh()
    {
        _loading = true;
        var team = Shell.ActiveTeam;
        // K102 (run 562, critic #44): with no rotation of yours the assistant picks before every game, for every coach; looking at
        // this page mustn't fix his suggestion as your rotation (run 307 kept that only for a coach who had pressed "Keep
        // automatic" on Home). The suggestion is shown, and becomes yours on your first change or "Set it myself".
        _keepAuto = team.DepthChart == null && Working;
        // H397 (run 336): left automatic, the page shows the five the engine will start at the next game (the Tactics
        // court's date).
        var chart = team.DepthChart ?? (_keepAuto ? Suggest(team, SuggestDate(Session, team)) : Suggest(team));
        _chart = chart;

        _loadedMinutes = new Dictionary<int, double>(chart.MinutesTargets);
        _resetTo ??= team.DepthChart == null ? null : Copy(team.DepthChart);
        _resetAuto ??= _keepAuto;
        if (!_resetRunsKnown) { _resetRunsKnown = true; _resetOwn = team.AssistantRunsGames && team.Tactic.Own is { } own ? own.Copy() : null; }
        Rows.Clear();
        // Run 344: fitness is read at the next game (a man back by then can start; one out then is "INJURED").
        var on = _riskOn = SuggestDate(Session, team);
        foreach (var p in team.Roster.OrderByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id)).ThenByDescending(p => p.CurrentAbility).ThenByDescending(p => p.Overall))
        {
            bool healthy = p.PlaysFor(team, on); // run 471: away with his nation counts as out
            Rows.Add(new RotationRow
            {
                Player = p, Owner = this, Healthy = healthy, Team = team,
                AwayWith = p.IsAvailable(on) && p.IsAwayFrom(team, on) ? p.AwayWith : null,
                Doubtful = healthy && !p.PlaysFor(team, Session.Today), Restless = Hardwood.Desktop.ViewModels.MoodRow.Band(p.Morale) == 0,
                Health = p.OutShort(Session.Today),
                Tired = healthy && Session.ShowsTired(p, on) ? Hardwood.Core.Engine.Tiredness.Word(Session.TirednessOn(p, on)) : "",
                TiredTip = healthy && Session.ShowsTired(p, on) ? $"{p.Name} is {Hardwood.Core.Engine.Tiredness.Word(Session.TirednessOn(p, on)).ToLowerInvariant()} for {on:ddd, MMM d}: tired legs shoot and defend a little worse and come off sooner. Fewer minutes, or a night off, is your call." : "",
                IsStarter = chart.Starters.Contains(p.Id),
                Minutes = Shown(chart.MinutesTargets.GetValueOrDefault(p.Id)),
            });
        }

        Starters.Clear();
        var positions = Enum.GetValues<Position>();
        for (int i = 0; i < 5; i++)
        {
            var (left, top) = SpotFor(i);
            var slot = new StarterSlot { Position = positions[i], Owner = this, Left = left, Top = top };
            foreach (var p in Lineups.BestFirst(team.Roster)) slot.Options.Add(p);
            slot.Selected = i < chart.Starters.Count ? team.Roster.FirstOrDefault(p => p.Id == chart.Starters[i]) : null;
            Starters.Add(slot);
        }

        _loading = false;
        Accent = ThemeService.AccentFor(team);
        var next = ForNation ? null : Session.NextClubGame;
        SuggestText = next == null ? "Suggest rotation" : $"Suggest rotation for {(next.Date == Session.Today ? "tonight" : next.Date.ToString("ddd"))}";
        _display = true;
        try { Recalc(); } finally { _display = false; }
        RebuildDepth();
        Header = SquadHeaderModel.Build(Shell, "Rotation", ForNation);
        ModeChanged();
    }

    // ------------------------------------------------------------------ K102 (run 562): whose rotation it is

    /// <summary>No rotation of yours: the assistant (the engine) picks before every game.</summary>
    public bool Automatic => Working && Shell.ActiveTeam.DepthChart == null;
    public bool Yours => Working && !Automatic;
    /// <summary>Hidden out of work: there is nobody to set a rotation for.</summary>
    public bool ShowMode => Working;
    public string ModeTitle => Automatic ? "AUTOMATIC" : "YOUR ROTATION";
    public string ModeLine => Automatic ? (Shell.ActiveTeam.AssistantRunsGames ? "Your assistant runs the games: he picks before each one. Change anything and the rotation and the roles are yours."
            : "Your assistant picks before every game, around injuries and tired legs. Change anything and it's yours.")
        : Shell.ActiveTeam.Tactic.AssistantPlans ? "It stays as you set it all season. Your assistant still sets the plan for each game."
        : "It stays as you set it all season, until you change it.";
    public string ModeButton => Automatic ? "Set it myself" : "Back to automatic";
    public string ModeTip => Automatic && Shell.ActiveTeam.Tactic is { AssistantRuns: true, Own.Games.Depth: not null } ? "The rotation you had before your assistant took the games comes back, and your roles with it. He goes on setting the plan"
        : Automatic ? "Take your assistant's usual five and minutes as your own, hurt men in their places: they stay the same from game to game until you change them"
        : "Your assistant picks the five and the minutes before every game again";

    private void ModeChanged()
    {
        foreach (var n in new[] { nameof(Automatic), nameof(ShowMode), nameof(Yours), nameof(ModeTitle), nameof(ModeLine), nameof(ModeButton), nameof(ModeTip) }) OnPropertyChanged(n);
    }

    /// <summary>Takes the assistant's rotation as your own, or hands yours back to him.</summary>
    [RelayCommand]
    public void SwitchMode()
    {
        if (!Working) return;
        bool mine = Automatic;
        if (mine) TakeRotation();   // the rotation you had before the switch comes back, if you had one
        Shell.ActiveTeam.DepthChart = mine ? Shell.ActiveTeam.DepthChart ?? Suggest(Shell.ActiveTeam) : null;   // H397: the whole roster's, so a man out for two days isn't benched for good
        Refresh();
        Session.SaveNow();
        Shell.RefreshHeader();
        if (!mine) Status = "Automatic again: your assistant picks before every game.";
    }

    // ------------------------------------------------------------------ run 344: the Squad page's Rotation tab

    /// <summary>Run 344: the Squad page's top (headline, tiles, tabs).</summary>
    [ObservableProperty] private SquadHeaderModel _header = new();
    [ObservableProperty] private string _suggestText = "Suggest rotation";
    /// <summary>"N to hand out" (amber), "Balanced" (green) or "N too many": the fit players' minutes against the game's total.</summary>
    [ObservableProperty] private string _handOut = "";
    /// <summary>The line over the court: a hurt player left in (red), minutes to balance (amber), or ready (green).</summary>
    [ObservableProperty] private string _rotLine = "";
    [ObservableProperty] private Avalonia.Media.IBrush _rotLineBrush = SquadHeaderModel.SoftGreen;
    public string StartingTitle => Session.NextClubGame is { } g && !ForNation ? $"STARTING FIVE · {g.Versus(g.Opponent.FullName).ToUpperInvariant()}, {g.Date:ddd MMM d}".ToUpperInvariant() : "STARTING FIVE";
    private DepthChart? _resetTo;
    private bool? _resetAuto;
    /// <summary>SA1 (run 579 review): your assistant ran the games when you opened the tab, and this is what of yours he was keeping: Reset gives both back.</summary>
    private OwnSetup? _resetOwn;
    private bool _resetRunsKnown;

    private static DepthChart Copy(DepthChart c) => new() { Starters = c.Starters.ToList(), MinutesTargets = new Dictionary<int, double>(c.MinutesTargets) };

    /// <summary>Run 344: back to the rotation as it was when you opened the tab.</summary>
    [RelayCommand]
    public void Reset()
    {
        if (!Working) return;
        if (_resetAuto != true && _resetTo != null) TakeRotation();
        Shell.ActiveTeam.DepthChart = _resetAuto == true || _resetTo == null ? null : Copy(_resetTo);
        var team = Shell.ActiveTeam;
        if (_resetOwn != null && team.DepthChart == null && team.Tactic.AssistantPlans && !team.Tactic.AssistantRuns)
        {
            var next = ForNation ? null : Session.NextClubGame;
            CoachAi.HandOverGames(team, next?.Opponent, next?.Date ?? Session.Today, Session.InCollege && !ForNation, Session.PaceNormalOf(team));
            team.Tactic.Own = _resetOwn.Copy();
        }
        Refresh();
        Session.SaveNow();
        Status = "Back to the rotation you opened the tab with.";
    }

    /// <summary>Opening the tab afresh (from the sidebar or a tile) starts a new Reset point.</summary>
    public void NewVisit() { _resetTo = null; _resetAuto = null; _resetOwn = null; _resetRunsKnown = false; }

    /// <summary>
    /// Run 344 (Danny: "i love that i can drag and drop"): a drag from <paramref name="from"/> (a court spot or a bench player)
    /// dropped on <paramref name="to"/>. A bench player on a spot starts there and takes that starter's minutes; two spots swap;
    /// a starter dropped on a bench player swaps with him. The same moves as click one, then the other.
    /// </summary>
    public void Move(object from, object to)
    {
        if (ReferenceEquals(from, to)) return;
        StarterSlot? SlotOf(object o) => o as StarterSlot ?? (o is RotationRow r && r.IsStarter ? Starters.FirstOrDefault(x => x.Row == r) : null);
        var a = SlotOf(from); var b = SlotOf(to);
        var slot = a ?? b;
        var bench = (a == null ? from : to) as RotationRow;
        if (a == null || b == null) { if (slot == null || bench == null || bench.IsStarter) return; }   // review: a drop that does nothing keeps your pick
        foreach (var x in Starters) x.Picked = false;
        if (a != null && b != null) { a.Picked = true; PickSlot(b); return; }
        slot!.Picked = true;
        SwapIn(bench!);
        if (slot.Picked) { slot.Picked = false; RebuildDepth(); }   // refused (he's hurt): nothing stays picked
    }

    /// <summary>Puts each starter on his spot, the rest on the bench, and orders the minute bars.</summary>
    private void RebuildDepth()
    {
        foreach (var slot in Starters) slot.Row = slot.Selected == null ? null : Rows.FirstOrDefault(r => r.Player == slot.Selected);
        foreach (var r in Rows) r.SpotLabel = Starters.FirstOrDefault(x => x.Row == r)?.Label ?? "";
        Bench.Clear();
        foreach (var r in Rows.Where(r => !r.IsStarter).OrderByDescending(r => r.Healthy).ThenByDescending(r => r.Minutes).ThenByDescending(r => r.Player.CurrentAbility).ThenByDescending(r => r.Player.Overall)) Bench.Add(r);
        MinuteRows.Clear();
        foreach (var slot in Starters) if (slot.Row != null) MinuteRows.Add(slot.Row);
        foreach (var r in Bench) MinuteRows.Add(r);
        Hint = PickedSlot is { } p
            ? p.Row == null ? $"Pick a bench player to start at {p.Label}." : $"{p.Row.ShortName} picked at {p.Label}: now a bench player to start in his place, or another starter to swap spots."
            : "";   // run 344: the drag line over the court says how
    }

    /// <summary>Click a starter's card: pick it; click it again to let go; click another starter to swap their spots.</summary>
    public void PickSlot(StarterSlot slot)
    {
        var picked = PickedSlot;
        if (picked == slot) { slot.Picked = false; RebuildDepth(); return; }
        if (picked != null && picked.Selected != null && slot.Selected != null)
        {
            var a = picked.Selected; var b = slot.Selected;
            _loading = true;
            picked.Selected = b; slot.Selected = a;
            picked.Picked = false;
            _loading = false;
            if (!StartersChanged())
            {
                // Code review (run 73): the five weren't valid (a duplicate pick in the table): undo, say why.
                _loading = true; picked.Selected = a; slot.Selected = b; _loading = false;
                RebuildDepth();
                Status = "Pick five different starters first, then swap.";
                return;
            }
            string warn = Status;
            Status = $"{a.LastName} and {b.LastName} swap spots: {a.LastName} at {slot.Label}, {b.LastName} at {picked.Label}." + (warn.Length > 0 ? " " + warn : "");
            return;
        }
        foreach (var s in Starters) s.Picked = s == slot;
        RebuildDepth();
    }

    /// <summary>Click a bench chip: he starts at the picked spot (or his own position) and takes that starter's minutes.</summary>
    public void SwapIn(RotationRow bench)
    {
        if (bench.IsStarter) return;
        if (!bench.Healthy) { Status = $"{bench.Name} is out ({bench.Health}): he can't start until he's back."; return; }
        var slot = PickedSlot
                   ?? Starters.FirstOrDefault(s => s.Selected == null)
                   ?? Starters.FirstOrDefault(s => s.Position == bench.Player.PrimaryPosition)
                   ?? Starters.FirstOrDefault(s => s.Position == bench.Player.SecondaryPosition);
        if (slot == null) { Status = $"Pick a spot on the court first, then {bench.ShortName}."; return; }
        var outRow = slot.Row;
        double minIn = bench.Minutes, minOut = outRow?.Minutes ?? 0;
        _loading = true;
        slot.Selected = bench.Player;
        slot.Picked = false;
        // Run 344 (the mock-up): an injured starter moved out drops to 0, leaving his old minutes "to hand out".
        if (outRow != null) { outRow.Minutes = outRow.Healthy ? minIn : 0; bench.Minutes = minOut; }
        _loading = false;
        if (!StartersChanged())
        {
            // Code review (run 73): the five weren't valid (a duplicate pick in the table): undo the swap and its minutes.
            _loading = true;
            slot.Selected = outRow?.Player;
            if (outRow != null) { outRow.Minutes = minOut; bench.Minutes = minIn; }
            _loading = false;
            RebuildDepth();
            Status = "Pick five different starters first, then swap.";
            return;
        }
        string warn = Status;
        Status = (outRow == null
            ? $"{bench.Name} starts at {slot.Label}."
            : $"{bench.Name} starts at {slot.Label} in place of {outRow.Name}; they swap minutes ({minOut:0} and {minIn:0}).") + (warn.Length > 0 ? " " + warn : "");
    }

    /// <summary>H397 (run 336): the day an automatic rotation is read for: the side's next game, else today (as the Tactics court).</summary>
    public static DateOnly SuggestDate(Hardwood.Core.Season.GameSession s, Team side) =>
        (ReferenceEquals(side, s.HumanTeam) ? s.NextClubGame?.Date
         : side.Id == Hardwood.Core.Season.GameSession.U23SideId ? s.U23CupStart   // run 421 review: the U23s play the cup, not the senior qualifier
         : s.MyNationalNextGame?.Date) ?? s.Today;

    /// <summary>A sensible default rotation: the five the engine would start; minutes by ability.</summary>
    public static DepthChart Suggest(Team team, DateOnly? on = null)
    {
        var chart = new DepthChart();
        // H397/H398 (run 336): the engine's own pick of the five (so a rotation left automatic shows the five that start),
        // drawn PG to C by the best fit (a guard never lands at centre while a centre starts).
        // H940 (run 572): a man who only plays hurt is never written into a rotation; the engine finds his minutes on the night.
        var pool = Lineups.CanStart(team, Lineups.Dressed(team, on), on);   // with fewer than five fit, the five who start
        var starters = Lineups.Starters(null, pool);
        var ordered = Lineups.BySlot(starters);
        chart.Starters = ordered.Select(p => p.Id).ToList();

        double[] starterMins = { 36, 34, 32, 30, 28 };
        double[] benchMins = { 24, 20, 16, 12, 8 };
        var s = Lineups.BestFirst(starters).ToList();
        for (int i = 0; i < s.Count; i++) chart.MinutesTargets[s[i].Id] = starterMins[i];
        var bench = pool.Where(p => !starters.Contains(p)).Take(5).ToList();
        for (int i = 0; i < bench.Count; i++) chart.MinutesTargets[bench[i].Id] = benchMins[i];
        // A short side's fit men share out the rest, so the page doesn't show minutes left to hand out.
        if (chart.MinutesTargets.Count is >= 5 and < Lineups.FullBench)
            for (double left = 240 - chart.MinutesTargets.Values.Sum(); left > 0;)
                foreach (var id in chart.MinutesTargets.OrderBy(k => k.Value).ThenBy(k => k.Key).Select(k => k.Key).ToList())
                    if (left > 0 && chart.MinutesTargets[id] < 48) { chart.MinutesTargets[id]++; left--; }
        return chart;
    }

    /// <summary>True when the five picks are valid and now the chart's starters.</summary>
    public bool StartersChanged()
    {
        if (_loading || !Working) return false;
        var ids = Starters.Select(s => s.Selected?.Id).ToList();
        if (ids.Any(id => id == null) || ids.Distinct().Count() < 5)
        {
            Status = "Pick five different starters.";
            // Code review (run 73): the cards follow the picks even when they're not valid yet, so they show what the table shows.
            RebuildDepth();
            return false;
        }
        var chart = EditChart();   // run 562 review: only a valid five makes the rotation yours
        chart.Starters = ids.Select(id => id!.Value).ToList();
        foreach (var row in Rows) row.IsStarter = chart.Starters.Contains(row.Player.Id);
        Status = "";
        Recalc();
        RebuildDepth();
        ModeChanged();
        return true;
    }

    public void Recalc()
    {
        if (_loading || !Working) return;
        var chart = EditChart();
        chart.MinutesTargets = Rows.Where(r => r.Minutes > 0).ToDictionary(r => r.Player.Id, Stored);
        // H143 (run 228): only fit players count. Two injured starters with 34 and 30 minutes read "240 of 240" in green,
        // though the engine plays neither; their minutes are named apart and the total says what will really happen.
        var fit = Rows.Where(r => r.Healthy).ToList();
        double total = fit.Sum(r => r.Minutes);
        FitTotal = total;
        double hurt = Rows.Where(r => !r.Healthy).Sum(r => r.Minutes);
        TotalOk = Math.Abs(total - GameTotal) <= 3;
        double starters = fit.Where(r => r.IsStarter).Sum(r => r.Minutes);
        ShareText = total > 0 ? $"Starters {starters:0} min ({starters / total * 100:0}%) · bench {total - starters:0} min · {fit.Count(r => r.Minutes > 0)} players in the rotation" : "";
        TotalText = TotalLine(total, hurt, GameTotal);
        HandOut = TotalOk ? "Balanced" : total < GameTotal ? $"{GameTotal - total:0} to hand out" : $"{total - GameTotal:0} too many";
        var hurtAll = Rows.Where(r => !r.Healthy && (r.IsStarter || r.Minutes > 0)).ToList();
        var hurtIn = hurtAll.FirstOrDefault();
        // H686 (run 512): red only when the hurt man holds the game (a rotation you set); with the assistant's chart, or too few fit
        // players to leave him out, the engine stands someone in on the day, so the line says that in amber.
        bool holds = hurtIn != null && !ForNation && SquadRules.InjuredInRotation(Session) != null;
        // H697 (run 516): with two or more hurt, the line names them all (it named one beside a red line naming two).
        string many = SquadRules.AndList(hurtAll.Select(r => r.Player.LastName));
        RotLine = hurtIn == null ? !TotalOk ? $"Starting five is fit. Balance the minutes to {GameTotal:0}." : "Rotation ready."
            : hurtAll.Count > 1 ? (holds || ForNation ? $"{many} are out but still in your rotation." : $"{many} are out: the assistant stands others in for them on the day.")
            : holds || ForNation ? $"{hurtIn.Name} is {(hurtIn.AwayWith != null ? "away" : "injured")} but still in your rotation."
            : $"{hurtIn.Name} is {(hurtIn.AwayWith != null ? "away" : "injured")}: the assistant stands someone in for him on the day.";
        RotLineBrush = hurtIn != null ? (holds || ForNation ? SquadHeaderModel.SoftRed : SquadHeaderModel.SoftAmber) : !TotalOk ? SquadHeaderModel.SoftAmber : SquadHeaderModel.SoftGreen;
        if (!_loading && !_display) { ModeChanged(); Header = SquadHeaderModel.Build(Shell, "Rotation", ForNation); Shell.RefreshHeader(); }   // review: the top bar's "Fix rotation first" follows
        var hurtStarters = Rows.Where(r => r.IsStarter && !r.Healthy).Select(r => r.Player.LastName).ToList();
        var starterNoMinutes = fit.Where(r => r.IsStarter && r.Minutes < Math.Round(20 * MinuteScale)).Select(r => r.Player.LastName).ToList();
        if (hurtStarters.Count > 0) Status = $"Injured starters: {string.Join(", ", hurtStarters)}. Pick fit players to start, or the engine starts someone else.";
        else if (starterNoMinutes.Count > 0) Status = $"Starters with under {Math.Round(20 * MinuteScale):0} minutes: {string.Join(", ", starterNoMinutes)}";
        else if (fit.Count(r => r.Minutes > 0) < Math.Min(8, fit.Count)) Status = fit.Count < 8 ? $"Only {fit.Count} are fit: give them all minutes." : "Give at least eight fit players minutes.";   // H940 (run 572)
        else Status = "";
        // K102 (run 562): a save restarts the random streams, so a look at the page mustn't save either.
        if (!_display) Session.SaveNow();
    }

    /// <summary>"238 of 240 minutes", the fit players' total; the minutes set for injured players are named apart.</summary>
    public static string TotalLine(double fitTotal, double injuredMinutes, double gameTotal = 240)
    {
        bool ok = Math.Abs(fitTotal - gameTotal) <= 3;
        return $"{fitTotal:0} of {gameTotal:0} minutes" + (ok ? "" : fitTotal > gameTotal ? " (over; the engine scales everyone down)" : " (under; the engine scales everyone up)")
            + (injuredMinutes > 0 ? $" · {injuredMinutes:0} more set for injured players, who won't play" : "");
    }

    [RelayCommand]
    public void AutoRotation()
    {
        if (!Working) return;   // H52 (run 84)
        var team = Shell.ActiveTeam;
        string before = ChartKey(team.DepthChart);
        TakeRotation();
        team.DepthChart = Suggest(team, SuggestDate(Session, team));   // run 344: for the next game (the button names its day)
        bool same = ChartKey(team.DepthChart) == before;
        Refresh();
        Session.SaveNow();
        // Bug list H2: say what happened, and say so when the suggestion was already in place.
        if (Status.Length == 0)
            Status = same ? "Already the assistant's rotation: the same starters and minutes. Nothing changed."
                : "The assistant's rotation is in: his starters and minutes.";
    }

    /// <summary>N1b: a stored (48-minute scale) target as this page shows it: whole minutes of a 40-minute game where that is the rule.</summary>
    private double Shown(double stored) => MinuteScale != 1 ? Math.Round(stored * MinuteScale) : stored;

    /// <summary>N1b: a row's minutes back on the chart's scale; a row still showing what was loaded keeps its exact value.</summary>
    private double Stored(RotationRow r) =>
        MinuteScale == 1 ? r.Minutes
        : _loadedMinutes.TryGetValue(r.Player.Id, out var v) && Shown(v) == r.Minutes ? v
        : r.Minutes / MinuteScale;

    public static string ChartKey(DepthChart? c) => c == null ? "" :
        string.Join(",", c.Starters) + "|" + string.Join(",", c.MinutesTargets.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{Math.Round(kv.Value)}"));

}
