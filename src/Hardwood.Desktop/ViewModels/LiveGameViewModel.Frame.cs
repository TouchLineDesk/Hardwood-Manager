using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 542: how the match screen is laid out: which panels are open and what the court draws. Kept in the app's
/// settings, never in a save. The defaults are how a new player finds it.</summary>
public sealed record MatchLayout
{
    public bool Shouts { get; init; }
    public bool Panel { get; init; } = true;
    public bool Controls { get; init; } = true;
    /// <summary>Run 545: the bench and the assistant's line over the controls. It costs the court next to nothing beside the panel, where
    /// width is what limits it, and 5 to 6% in Full court and at large text.</summary>
    /// <remarks>Null (and in settings saved before run 545): as the page decides, <see cref="BenchOn"/>.</remarks>
    public bool? Bench { get; init; }
    /// <summary>Unless you chose: beside a panel, and not in Full court or on a narrow page (1280 px at 130% text), where it takes the
    /// court's height.</summary>
    private bool BenchUsual(bool narrow) => (Panel || Shouts) && !narrow;
    public bool BenchOn(bool narrow) => Bench ?? BenchUsual(narrow);
    public MatchLayout WithBench(bool on, bool narrow) => this with { Bench = on == BenchUsual(narrow) ? null : on };
    public int Marks { get; init; } = (int)CourtMarks.Usual;
}

/// <summary>Run 542: one line of the Filters list.</summary>
public sealed partial class CourtFilterRow : ObservableObject
{
    /// <summary>What it draws on the court, or None for the row under it.</summary>
    public required CourtMarks Mark { get; init; }
    public required string Label { get; init; }
    public required string What { get; init; }
    public required Action<CourtMarks, bool> Set { get; init; }
    [ObservableProperty] private bool _on;
    partial void OnOnChanged(bool value) => Set(Mark, value);
}

/// <summary>Run 542: one of theirs on the floor, who has him, and how he has done against that man tonight.</summary>
public sealed record LiveMatchupRow(Player Them, string Name, string Tonight, Player? Us, string Guard, string OnHim);

/// <summary>
/// Run 542 (Danny's note `danny-match-screen-dec24`, slice 1): the frame of the match screen. The shouts (left), the players'
/// panel (right) and the controls (bottom) each fold to a small tab and the court takes the room; four views set all of it at
/// once; the Filters list says what the court draws; the score bug has a shot clock. Presentation only.
/// </summary>
public sealed partial class LiveGameViewModel
{
    // ---------------------------------------------------------------- the panels
    public static readonly MatchLayout FullCourtView = new() { Panel = false },
        CoachView = new() { Shouts = true, Marks = (int)(CourtMarks.Usual | CourtMarks.Matchups | CourtMarks.Lanes) },
        BroadcastView = new() { Panel = false, Controls = false, Marks = (int)(CourtMarks.Usual & ~CourtMarks.Tired) };

    [ObservableProperty] private MatchLayout _layout = AppSettings.Current.MatchLayout ?? new();
    partial void OnLayoutChanged(MatchLayout value)
    {
        foreach (var f in Filters) f.On = Shows(f.Mark);
        if (AppSettings.Current.MatchLayout != value) { AppSettings.Current.MatchLayout = value; AppSettings.Current.Save(); }
        RaiseLayout();
    }
    private static readonly string[] LayoutProps = { nameof(RailShown), nameof(PanelShown), nameof(ControlsShown), nameof(BenchShown), nameof(TakeOverInPanel), nameof(RailFolded), nameof(PanelFolded), nameof(ControlsFolded), nameof(Marks),
        nameof(IsFullCourt), nameof(IsCoach), nameof(IsBroadcast), nameof(IsMine), nameof(HasMine), nameof(CanSaveView) };
    private void RaiseLayout() { foreach (var n in LayoutProps) OnPropertyChanged(n); BenchCameBack(); }
    private bool? _benchWasShown;
    /// <summary>The row wasn't kept up while it was away.</summary>
    private void BenchCameBack()
    {
        bool was = _benchWasShown ?? false;
        _benchWasShown = BenchShown;
        if (BenchShown && !was && _live != null) { FindTip(); UpdateBenchRow(); }
    }

    /// <summary>The page is too narrow for both side panels: the one opened last is shown, the other waits as its tab.</summary>
    public bool Cramped { get => _cramped; set { if (_cramped == value) return; _cramped = value; RaiseLayout(); } }
    private bool _cramped, _railLast;
    public bool RailShown => Coaching && Layout.Shouts && (!Cramped || !Layout.Panel || _railLast);
    public bool PanelShown => Layout.Panel && (Watching || !Cramped || !Layout.Shouts || !_railLast);
    public bool ControlsShown => Layout.Controls;
    public bool BenchShown => Coaching && Layout.Controls && Layout.BenchOn(Narrow);
    /// <summary>The page is too narrow for the bench row to come without being asked for (the view says).</summary>
    public bool Narrow { get => _narrow; set { if (_narrow == value) return; _narrow = value; foreach (var f in Filters) f.On = Shows(f.Mark); RaiseLayout(); } }
    private bool _narrow;
    public bool RailFolded => Coaching && !RailShown;
    public bool PanelFolded => !PanelShown;
    public bool ControlsFolded => !ControlsShown;
    public CourtMarks Marks => (CourtMarks)Layout.Marks;

    [RelayCommand]
    public void Fold(string which)
    {
        if (Watching && which == "shouts") return;
        switch (which)
        {
            case "shouts":
                if (RailShown) Layout = Layout with { Shouts = false, Panel = Layout.Panel && !Cramped };   // cramped, the one behind it doesn't take its place
                else { _railLast = true; Layout = Layout with { Shouts = true }; RaiseLayout(); }
                break;
            case "panel":
                if (PanelShown) Layout = Layout with { Panel = false, Shouts = Layout.Shouts && !Cramped }; else ShowPanel();
                break;
            case "controls": Layout = Layout with { Controls = !Layout.Controls }; break;
        }
    }
    /// <summary>A tab was asked for (a button or a key): the panel opens for it.</summary>
    private void ShowPanel() { _railLast = false; Layout = Layout with { Panel = true }; RaiseLayout(); }

    // ---------------------------------------------------------------- the views
    public bool IsFullCourt => Layout == FullCourtView;
    public bool IsCoach => Layout == CoachView;
    public bool IsBroadcast => Layout == BroadcastView;
    public bool IsMine => AppSettings.Current.MyMatchLayout == Layout && !IsFullCourt && !IsCoach && !IsBroadcast;
    public bool HasMine => AppSettings.Current.MyMatchLayout != null;
    /// <summary>The layout on screen isn't one of the views yet.</summary>
    public bool CanSaveView => !IsFullCourt && !IsCoach && !IsBroadcast && !IsMine;

    [RelayCommand]
    public void SetView(string which)
    {
        _railLast = false;
        Layout = which switch { "court" => FullCourtView, "coach" => CoachView, "tv" => BroadcastView, "mine" => AppSettings.Current.MyMatchLayout ?? Layout, _ => Layout };
    }
    /// <summary>V: the next view.</summary>
    [RelayCommand]
    public void NextView() => SetView(Watching ? (IsFullCourt ? "tv" : "court") : IsFullCourt ? "coach" : IsCoach ? "tv" : IsBroadcast && AppSettings.Current.MyMatchLayout is { } my && my != FullCourtView && my != CoachView && my != BroadcastView ? "mine" : "court");
    [RelayCommand]
    public void SaveView()
    {
        AppSettings.Current.MyMatchLayout = Layout; AppSettings.Current.Save();
        Status = "Saved as My view. It is there for every game.";
        RaiseLayout();
    }

    // ---------------------------------------------------------------- the filters
    private IReadOnlyList<CourtFilterRow>? _filters;
    public IReadOnlyList<CourtFilterRow> Filters => _filters ??= new (CourtMarks M, string L, string W)[]
    {
        (CourtMarks.Names, "Names", "A surname by each player."),
        (CourtMarks.Ball, "Ball handler", "A white ring round the man with the ball."),
        (CourtMarks.Tired, "Tiredness", Watching ? "The players' rims empty as they tire: amber, then red. In pixels, a bar at their feet." : "Your players' rims empty as they tire: amber, then red. In pixels, a bar at their feet."),
        (CourtMarks.Flashes, "Shots, blocks and steals", "A flash when one happens."),
        (CourtMarks.Trails, "Sprint trails", "A streak behind a man at a full run."),
        (CourtMarks.Matchups, "Matchups", "A line from each defender to his man. None in a zone."),
        (CourtMarks.Lanes, "Passing lanes", "From the ball: white is open, red has a defender in it."),
        (CourtMarks.Shots, "Shots on the floor", "Where each shot you watched was taken: a dot went in, a cross missed."),
        (CourtMarks.None, "Bench row", "Under the court: your bench, and your assistant's tip. Full court and big text leave it out, for a bigger court."),
    }.Where(x => Coaching || x.M != CourtMarks.None).Select(x => new CourtFilterRow { Mark = x.M, Label = x.L, What = x.W, Set = SetMark, On = Shows(x.M) }).ToList();

    private bool Shows(CourtMarks m) => m == CourtMarks.None ? Layout.BenchOn(Narrow) : Marks.HasFlag(m);
    private void SetMark(CourtMarks m, bool on)
    {
        if (_filters == null || Shows(m) == on) return;   // the list being filled, or following a view
        if (m == CourtMarks.None) { Layout = Layout.WithBench(on, Narrow); return; }
        Layout = Layout with { Marks = (int)(on ? Marks | m : Marks & ~m) };
    }

    /// <summary>Every shot from the field played out on screen, for the Shots filter.</summary>
    [ObservableProperty] private IReadOnlyList<CourtShot> _courtShots = Array.Empty<CourtShot>();
    private void KeepShots(Choreography c)
    {
        var made = c.Moments.Where(m => m.E.Kind == PlayKind.Shot).Select(m => m.E.Made).ToList();
        var shots = c.Flashes.Where(f => f.Kind == FlashKind.Shot).ToList();
        if (shots.Count > 0) CourtShots = CourtShots.Concat(shots.Zip(made, (f, m) => new CourtShot(c.FlashSpot(f), m, f.Home))).ToList();
    }

    // ---------------------------------------------------------------- the shot clock
    /// <summary>The seconds on the shot clock, as an arena shows them (rounded up), or "" while it is off.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShotClockLow))] private string _shotClock = "";
    /// <summary>Five seconds or less.</summary>
    public bool ShotClockLow => int.TryParse(ShotClock, out int s) && s <= 5;
    public string ShotClockTip => $"Shot clock: {_live.Rules.ShotClockSeconds} seconds, back to {ShotClockRules.For(_live.Rules).Reset} after an offensive rebound. Off when the period has less left.";
    public static string ShotClockWords(double? left) => left is { } x ? Math.Max(0, Math.Ceiling(x - 1e-6)).ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "";
    private void ShowShotClock()
    {
        if (_script != null) ShotClock = ShotClockWords(_script.ShotClockAt(_scriptT));
        else if (_live.Complete || BetweenPeriods) ShotClock = "";
        else if (InTimeout) ShotClock = ShotClockWords(_live.Clock >= _live.Rules.ShotClockSeconds ? _live.Rules.ShotClockSeconds : null);   // run 549: off when the period has less left
        else if (_live.Period == 0) ShotClock = ShotClockWords(_live.Rules.ShotClockSeconds);
    }

    // ---------------------------------------------------------------- the Matchups tab
    /// <summary>How many of the engine's plays the picture has reached (it is a possession behind).</summary>
    private int _playsShown;
    [ObservableProperty] private IReadOnlyList<LiveMatchupRow> _matchupRows = Array.Empty<LiveMatchupRow>();
    [ObservableProperty] private string _matchupNote = "";
    private static bool IsZone(DefensiveScheme s) => s is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone;

    /// <summary>What a man's row on the panel shows, as the picture has it.</summary>
    private sealed record ShownLine(int Points, int Fouls, double Energy, bool FouledOut, bool Played);
    private Dictionary<Player, ShownLine> _shown = new();
    private ShownLine LineNow(TeamBox box, Player p) { var l = box.LineFor(p); return new(l.Points, l.Fouls, _live.EnergyOf(p), l.FouledOut, l.Seconds > 0); }
    /// <summary>Before the engine steps: everyone's line, for a tab opened while the possession is still being drawn.</summary>
    private void KeepShown()
    {
        _boxShown = (BoxRows(_live.Result.Away, _live.AwayOnCourt), BoxRows(_live.Result.Home, _live.HomeOnCourt));
        _shown = new[] { _live.Result.Home, _live.Result.Away }.SelectMany(b => b.Lines.Select(l => (l.Player, L: LineNow(b, l.Player)))).ToDictionary(x => x.Player, x => x.L);
    }
    private (IReadOnlyList<LiveBoxRow> Away, IReadOnlyList<LiveBoxRow> Home)? _boxShown;
    private ShownLine LineShown(TeamBox box, Player p) => _script != null && _shown.TryGetValue(p, out var l) ? l : LineNow(box, p);
    /// <summary>A side's five in the picture: the engine makes its subs as a possession ends, before that possession is drawn.</summary>
    private IReadOnlyList<Player> FiveShown(bool home) => _script is { } c ? c.Players[home ? ..5 : 5..] : home ? _live.HomeOnCourt : _live.AwayOnCourt;
    private Player? TheirStar(IReadOnlyList<Player> them) => them.MaxBy(p => GameSimulator.GoToWeight(p, Them.Tactic, null, BenchConfig));

    private void UpdateMatchups()
    {
        var (us, them) = (FiveShown(UsHome).ToList(), FiveShown(!UsHome).ToList());
        if (us.Count != 5 || them.Count != 5) return;
        var scheme = Playing(Us, UsHome ? _clutchHome : _clutchAway).Scheme;
        bool zone = IsZone(scheme);
        MatchupNote = zone ? $"You're in {TacticSnapshot.SchemeWords(scheme)}: your men guard areas, so nobody has one man."
            : scheme == DefensiveScheme.SwitchEverything ? "Who starts on whom. You switch every screen, so they trade men often." : "Who starts on whom. Anyone can be caught on another man by a screen or helping.";
        var map = GuardsOf(Us, us, them);
        var shots = _live.Result.Plays.Take(_playsShown).Where(e => e.Kind == PlayKind.Shot && e.Actor != null).ToList();
        static string Of(IReadOnlyCollection<PlayEvent> x) => x.Count == 0 ? "no shots" : $"{x.Count(e => e.Made)} of {x.Count}";
        var rows = them.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).Select(t =>
        {
            var his = shots.Where(e => e.Actor == t).ToList();
            var d = zone ? null : map[t];
            return new LiveMatchupRow(t, Nm(t), $"{Of(his)} tonight", d, d == null ? "" : Nm(d), d == null ? "" : $"{Of(his.Where(e => e.Defender == d).ToList())} on him");
        }).ToList();
        if (!rows.SequenceEqual(MatchupRows)) MatchupRows = rows;
    }

    /// <summary>To the Tactics tab's own matchups, where a defender's rating against each man is shown.</summary>
    [RelayCommand] private void ChangeMatchups() { PlanStep = TacticsViewModel.MatchupsTab; Open("calls"); }

    /// <summary>Who has whom, one of theirs → his defender, for the court and the panel alike.</summary>
    private Dictionary<Player, Player> GuardsOf(Team defence, IReadOnlyList<Player> five, IReadOnlyList<Player> offence)
    {
        var star = offence.MaxBy(p => GameSimulator.GoToWeight(p, (defence == HomeTeam ? AwayTeam : HomeTeam).Tactic, null, BenchConfig));
        var map = FloorPairing(defence.Tactic, five, offence, star);
        return offence.Where(p => map.ContainsKey(p.Id)).ToDictionary(p => p, p => map[p.Id]);
    }
}
