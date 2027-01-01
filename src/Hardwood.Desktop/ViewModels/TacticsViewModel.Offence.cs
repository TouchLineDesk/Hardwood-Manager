using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 348: one of the five tiles over the tabs (Offence fit, Defence fit, Roles fit, Projected net rating, vs the next opponent).</summary>
public sealed record TacticTile(string Label, string Value, string Sub, Color ValueColor, string Tip, double Stars = -1)
{
    public bool HasStars => Stars >= 0;
    public IBrush ValueBrush => new SolidColorBrush(ValueColor);
}

/// <summary>Run 348: a system card (1 · SYSTEM): name, fit stars, one coloured reason; pressing it picks the system.</summary>
public sealed record SystemCard(SystemOption Option, bool Selected, bool Enabled, string Reason, Color ReasonColor, TacticsViewModel Owner)
{
    public string Name => Option.Name;
    /// <summary>The baseline (Balanced) is drawn at 3 stars: it asks nothing of anyone (its fit is the 50 the others are measured from).</summary>
    public double Stars => Option.Fit * 5;
    public IBrush ReasonBrush => new SolidColorBrush(ReasonColor);
    public string Tip => Option.Description + (Option.Reasons.Count > 0 ? "\n" + string.Join("\n", Option.Reasons) : "");
    public IRelayCommand PickCommand => new RelayCommand(() => Owner.PickSystem(Option));
}

/// <summary>Run 348: one segment of a play's bar; the white tick marks Normal (what the system runs).</summary>
public sealed record PlaySegment(int Step, bool Lit, Color Color, bool IsDefault)
{
    public IBrush Brush => new SolidColorBrush(Lit ? Color : Color.FromArgb(0x38, 0x9A, 0xA4, 0xB2));
    public IBrush TickBrush => IsDefault ? Brushes.White : Brushes.Transparent;
}

/// <summary>
/// Run 348 (PLAYS YOU RUN): one play type, mapped onto the engine's own lever (#1569): its talent chip against the league,
/// a five-step bar with the system's own mix (Normal) ticked, the step's word, and −/+ (one step each, ±2 at most).
/// </summary>
public sealed partial class PlayRow : ObservableObject
{
    public required string Name { get; init; }
    public required string Tip { get; init; }
    public required Func<int, bool> Apply { get; init; }
    public bool Enabled { get; init; }
    public string Chip { get; init; } = "";
    public Color ChipColor { get; init; } = Controls.StatChip.Muted;
    public string ChipTip { get; init; } = "";
    public bool HasChip => Chip.Length > 0;
    public IBrush ChipBrush => new SolidColorBrush(ChipColor);
    public string LockedReason { get; init; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Word), nameof(WordBrush), nameof(Segments), nameof(CanMinus), nameof(CanPlus))]
    private int _step;
    public string Word => LeverSteps.Word(Step);
    public IBrush WordBrush => new SolidColorBrush(LeverRow.ColorOf(Step));
    public IReadOnlyList<PlaySegment> Segments => Enumerable.Range(LeverSteps.Min, LeverSteps.Max - LeverSteps.Min + 1)
        .Select(s => new PlaySegment(s, s == 0 ? Step == 0 : Step != 0 && Math.Sign(s) == Math.Sign(Step) && Math.Abs(s) <= Math.Abs(Step), LeverRow.ColorOf(Step), s == 0)).ToList();
    public bool CanMinus => Enabled && Step > LeverSteps.Min;
    public bool CanPlus => Enabled && Step < LeverSteps.Max;
    [RelayCommand] private void Minus() { if (CanMinus && Apply(Step - 1)) Step--; }
    [RelayCommand] private void Plus() { if (CanPlus && Apply(Step + 1)) Step++; }
}

/// <summary>Run 348: a pace step (Crawl, Slow, Normal, Fast, Run) as a segmented button.</summary>
public sealed record PaceStep(string Label, double Value, bool On, bool Enabled, TacticsViewModel Owner)
{
    public IRelayCommand PickCommand => new RelayCommand(() => Owner.PickPace(Value));
}

/// <summary>Run 348: a line of the projected read-outs (WHAT IT MEANS, the shot list): label, value, and the change against the system default.</summary>
public sealed record MeansRow(string Label, string Value, string Vs, Color VsColor, string Tip)
{
    public IBrush VsBrush => new SolidColorBrush(VsColor);
}

public sealed partial class TacticsViewModel
{
    // ---- Run 348 (queue item 6, Tactics part 2, `danny-tactics-mockup-dec5`): the tiles and the Offence chain ----

    /// <summary>The five tiles over the tabs.</summary>
    [ObservableProperty] private IReadOnlyList<TacticTile> _tiles = Array.Empty<TacticTile>();
    /// <summary>1 · SYSTEM: a card per system.</summary>
    [ObservableProperty] private IReadOnlyList<SystemCard> _systemCards = Array.Empty<SystemCard>();
    /// <summary>2 · PLAYS YOU RUN.</summary>
    [ObservableProperty] private IReadOnlyList<PlayRow> _plays = Array.Empty<PlayRow>();
    [ObservableProperty] private IReadOnlyList<PaceStep> _paceSteps = Array.Empty<PaceStep>();
    [ObservableProperty] private string _pacePlus = "";
    [ObservableProperty] private string _paceMinus = "";
    /// <summary>3 · WHERE THE SHOTS COME FROM: the projected share per zone (rim, short two, long two, corner three, above the break).</summary>
    [ObservableProperty] private double[]? _shotShares;
    [ObservableProperty] private IReadOnlyList<MeansRow> _shotRows = Array.Empty<MeansRow>();
    /// <summary>4 · WHAT IT MEANS.</summary>
    [ObservableProperty] private IReadOnlyList<MeansRow> _meansRows = Array.Empty<MeansRow>();
    [ObservableProperty] private IReadOnlyList<TacticNote> _whyLines = Array.Empty<TacticNote>();
    /// <summary>The projection is still being played (the read-outs say "Projecting…").</summary>
    [ObservableProperty] private bool _projecting;
    [ObservableProperty] private string _projectionNote = "";
    public string PlaysHint => $"The white tick is what {ShownSystemName} runs. Lean towards plays your team is good at.";
    public string ShotsFoot => NextGame is { } g ? $"Projected over {TacticProjection.Games} games against {g.Opponent.Abbreviation}, against the system's own mix" : "";
    /// <summary>Tests wait on this (the projection runs off the UI thread).</summary>
    public Task ProjectionTask { get; private set; } = Task.CompletedTask;

    private TacticProjection.Line? _proj, _dflt;
    private string _projKey = "", _resultKey = "";

    /// <summary>Run 348: a system card was pressed.</summary>
    public void PickSystem(SystemOption o)
    {
        if (!CanPickPlan) return;
        if (o.Scheme is { } sch) { SelectedScheme = Schemes.FirstOrDefault(s => s.Scheme == sch); return; }   // run 349: a scheme card
        if (o.System == null) return;
        SelectedSystem = Systems.FirstOrDefault(s => s.System == o.System);   // Changed() refreshes the chain
    }

    /// <summary>Run 348: a pace step was pressed.</summary>
    public void PickPace(double value)
    {
        if (!CanPickPlan) return;
        Pace = value;   // OnPaceChanged applies it (ApplySliders) and refreshes the chain, like the slider did
    }

    /// <summary>The play rows: the mock-up's plays, each on the engine lever that plays it (#1569). Fast breaks aren't a
    /// play the engine leans (its transitions come from steals and rebounds), so they live under Pace's lines instead.</summary>
    internal static readonly (string Name, PossessionLever? Lever, string Tip)[] PlayMap =
    {
        ("Pick & roll", null, "Ball screens: more shots for your handlers and rolling bigs, and more at the rim."),
        ("Isolation", PossessionLever.PullUp, "One-on-one: jumpers off the dribble for your shot creators."),
        ("Post-ups", PossessionLever.PostUp, "Back-to-the-basket plays for your bigs: shots at the rim and on the block."),
        ("Spot-up threes", PossessionLever.CatchAndShoot, "Catch-and-shoot threes off a pass."),
        ("Drives", PossessionLever.DriveAndShoot, "Drives that finish at the rim."),
        ("Drive & kick", PossessionLever.DriveAndPass, "Drives that kick it out to a shooter in the corner."),
        ("Cuts & movement", PossessionLever.BallMovement, "Extra passes and cuts: the shots spread and more baskets are assisted."),
    };

    /// <summary>How good a player is at a play (1–20 scale), for the chips: the attributes the play leans on.</summary>
    private static double PlaySkill(PossessionLever? lever, Player p)
    {
        var a = p.Attributes;
        return lever switch
        {
            null => Math.Max(a[Attr.PickAndRollHandler], (a[Attr.Dunk] + a[Attr.CloseShot]) / 2.0),
            PossessionLever.PullUp => (a[Attr.ShotCreation] + a[Attr.MidRange]) / 2.0,
            PossessionLever.PostUp => (a[Attr.PostMoves] + a[Attr.CloseShot]) / 2.0,
            PossessionLever.CatchAndShoot => (a[Attr.CatchAndShoot] + a[Attr.ThreePoint]) / 2.0,
            PossessionLever.DriveAndShoot => (a[Attr.Layup] + a[Attr.Acceleration]) / 2.0,
            PossessionLever.DriveAndPass => (a[Attr.BallHandling] + a[Attr.Passing]) / 2.0,
            _ => (a[Attr.Passing] + a[Attr.OffBallMovement] + a[Attr.BasketballIQ]) / 3.0,
        };
    }

    /// <summary>A team's score for a play: its best two at it (the play runs through them); Cuts &amp; movement, the five.</summary>
    private static double TeamPlayScore(PossessionLever? lever, IReadOnlyCollection<Player> rot)
    {
        int n = lever == PossessionLever.BallMovement ? 5 : 2;
        var top = rot.Select(p => PlaySkill(lever, p)).OrderByDescending(x => x).Take(n).ToList();
        return top.Count == 0 ? 0 : top.Average();
    }

    private IEnumerable<Team> Peers => College ? Session.World.College?.Programs ?? Enumerable.Empty<Team>()
        : ForNation ? Enumerable.Empty<Team>()
        : Session.HumanLeague?.Clubs ?? (IEnumerable<Team>)Session.League.Teams;

    // Shared across page visits: every peer's rotation is read once a day, not on every visit or nudge.
    private static string _peerKey = "";
    private static Dictionary<int, double[]> _peerScores = new();

    /// <summary>Every peer's score per play, read once a day (it doesn't move with your nudges).</summary>
    private Dictionary<int, double[]> PeerScores(DateOnly on)
    {
        var peers = Peers.Append(Me).Distinct().ToList();
        string key = $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Session)}|{on}|{Me.Id}|{peers.Count}|{College}";   // this session only
        if (key == _peerKey) return _peerScores;
        _peerScores = peers.ToDictionary(t => t.Id, t =>
        {
            var rot = CoachAi.Rotation(t, on);
            return PlayMap.Select(m => TeamPlayScore(m.Lever, rot)).ToArray();
        });
        _peerKey = key;
        return _peerScores;
    }

    /// <summary>Run 348: builds the tiles' fit half, the system cards, the plays and pace, and starts the projection.</summary>
    private void RefreshOffence()
    {
        var t = Tac;
        var next = NextGame;
        var on = next?.Date ?? Session.Today;
        bool can = CanPickPlan;
        string locked = LockedReason;

        // 1 · SYSTEM: a card per system, the one in use (his, while he decides) picked.
        var shown = ShownSystem;
        var rot = CoachAi.Rotation(Me, on);
        var lvl = Lvl;
        SystemCards = Systems.Select(o =>
        {
            var why = Hardwood.Core.Model.Systems.Reasons(o.System!.Value, rot, lvl);
            var top = why.OrderByDescending(r => Math.Abs(r.Effect)).FirstOrDefault();
            string reason = o.System == OffensiveSystem.Balanced ? "The baseline: asks nothing special" : top == null ? "" : Short(top.Text);
            var col = o.System == OffensiveSystem.Balanced || top == null || Math.Abs(top.Effect) < 0.025 ? Controls.StatChip.Muted
                : top.Effect > 0 ? Controls.StatChip.Good : Controls.StatChip.Bad;
            return new SystemCard(o, o.System == shown, can, reason, col, this);
        }).ToList();

        // 2 · PLAYS YOU RUN: each row on its engine lever, with its talent chip against the league.
        var scores = PeerScores(on);
        var mine = scores.GetValueOrDefault(Me.Id);
        var rows = new List<PlayRow>();
        for (int i = 0; i < PlayMap.Length; i++)
        {
            var (name, lever, tip) = PlayMap[i];
            string chip = "", chipTip = ""; var chipColor = Controls.StatChip.Muted;
            if (mine != null && scores.Count >= 4)
            {
                int better = scores.Values.Count(v => v[i] > mine[i] + 1e-9);
                double pct = 1 - (double)better / scores.Count;
                (chip, chipColor) = pct >= 0.8 ? ("Great", Controls.StatChip.Good) : pct >= 0.55 ? ("Good", Controls.StarRow.White3)
                    : pct >= 0.25 ? ("Average", Controls.StatChip.Muted) : ("Weak", Controls.StatChip.Bad);
                var best = rot.OrderByDescending(p => PlaySkill(lever, p)).Take(lever == PossessionLever.BallMovement ? 3 : 2).Select(p => p.LastName);
                chipTip = $"Your talent for it: {better + 1} of {scores.Count} in your league (best: {string.Join(", ", best)}). Talent, not results: it says what's worth running.";
            }
            var l = lever;
            rows.Add(new PlayRow
            {
                Name = name, Tip = tip, Chip = chip, ChipColor = chipColor, ChipTip = chipTip, LockedReason = locked,
                Step = l is { } pl ? t.Lever(pl) : t.PickAndRollStep, Enabled = can && PossessionLive,
                Apply = s => SetIfEmployed(() => { if (l is { } pl2) Tac.SetLever(pl2, s); else Tac.SetPickAndRoll(s); }) && AfterNudge(),
            });
        }
        Plays = rows;

        // Pace: the five steps, the picked one's lines.
        int pi = Paces.Index(Tac.Pace, PaceNormal);   // review: the pace the engine plays (the hand-over writes Normal; an older hand-over keeps yours)
        PaceSteps = Paces.Steps.Select((p, i) => new PaceStep(p.Label, PaceNormal + p.Offset, i == pi, can, this)).ToList();
        StartProjection();
        RefreshPaceLines();
        OnPropertyChanged(nameof(PlaysHint));
    }

    private bool AfterNudge() { StartProjection(); return true; }

    private static string Short(string reason) => reason.IndexOf(" (", StringComparison.Ordinal) is var i and > 0 ? reason[..i] : reason;

    /// <summary>The pace step's + and − lines. The engine's pace sets how many possessions there are (not fast breaks or
    /// fatigue, which come from steals, rebounds and minutes), so the lines say what more or fewer trips do for this matchup.</summary>
    private void RefreshPaceLines()
    {
        int pi = Paces.Index(Tac.Pace, PaceNormal);
        bool better = (_proj?.Net ?? 0) > 0;
        double poss = _proj?.Possessions ?? 0, dposs = _proj != null && _dflt != null ? _proj.Possessions - _dflt.Possessions : 0;
        bool clear = _proj != null && _dflt != null && TacticProjection.Clear(_proj, _dflt, TacticProjection.Stat.Possessions, dposs);
        string trips = poss > 0 ? $"{poss:0} possessions a game" + (clear && Math.Abs(dposs) >= 0.5 ? $" ({dposs:+0;-0})" : "") : "possessions a game";
        (PacePlus, PaceMinus) = pi switch
        {
            2 => ($"Your league's normal tempo: {trips}", "No edge from tempo either way"),
            > 2 => better ? ($"More trips, so your edge grows: {trips}", "They get the extra shots too")
                          : ($"More shots for your scorers: {trips}", "More trips, so their edge grows"),
            _ => better ? ("Fewer trips: fewer turnovers a game", $"Fewer trips, so your edge shrinks: {trips}")
                        : ($"Fewer trips, so their edge shrinks: {trips}", "Fewer shots for your scorers"),
        };
    }

    /// <summary>
    /// Starts the projection for the plan that will be played next (his, while he decides) and its system default, off
    /// the UI thread; the snapshot (copies of both teams, the plan cloned) is taken here, so nothing is read from the
    /// world while it runs. A newer start supersedes an older one.
    /// </summary>
    private void StartProjection()
    {
        var next = NextGame;
        if (next == null) { _proj = _dflt = _defDflt = null; _projKey = _resultKey = ""; Projecting = false; ProjectionNote = "No game ahead to project against."; ApplyProjection(); return; }
        var plan = TacticProjection.Clone(Tac);
        if (ShowsHisPlan)
        {
            // While he decides, project his plan for that game (what Prepare writes at tip-off), not the saved one.
            plan.System = PlannedSystem; plan.Scheme = PlannedScheme;
        }
        var rules = College ? Rules.College : ForNation ? Hardwood.Core.Season.GameSession.WindowRules : Session.League.Rules;
        // Review: the key holds everything the games read: the plan, both depth charts and dressed men, their tactic.
        string Side(Team t) => System.Text.Json.JsonSerializer.Serialize(t.DepthChart) + ":" + string.Join(",", Lineups.Dressed(t, next.Date).Select(p => p.Id));
        string key = System.Text.Json.JsonSerializer.Serialize(plan) + $"|{next.Opponent.Id}|{next.Date}|{ForNation}|{Side(Me)}|{Side(next.Opponent)}|"
                     + System.Text.Json.JsonSerializer.Serialize(next.Opponent.Tactic);
        // H424 (run 374): the first plan projected for this game is the yardstick the net tile holds the others against.
        string yard = $"{Me.Id}|{next.Opponent.Id}|{next.Date}|{Side(Me)}|{Side(next.Opponent)}";
        if (yard != _netYardKey) { _netYardKey = yard; _netYard = null; }
        if (key == _resultKey) { Projecting = false; ApplyProjection(); return; }   // review: only a result that belongs to this plan is reused
        if (key == _projKey) return;   // already being played
        _projKey = key;
        var a = TacticProjection.Take(Me, plan, next.Opponent, next.Date);
        var b = TacticProjection.Take(Me, TacticProjection.SystemDefault(plan, PaceNormal), next.Opponent, next.Date);
        var c = TacticProjection.Take(Me, TacticProjection.DefenceDefault(plan), next.Opponent, next.Date);   // run 349: how they usually shoot
        if (a == null || b == null || c == null) { _proj = _dflt = _defDflt = null; _resultKey = ""; Projecting = false; ProjectionNote = "Not enough healthy players to project."; ApplyProjection(); return; }
        Projecting = true; ProjectionNote = "";
        Tiles = BuildTiles(); BuildExpected();   // review: the net tile says "Projecting…" while the new plan plays, not the old plan's number
        ProjectionTask = Task.Run(async () =>
        {
            await Task.Delay(200);   // review: a burst of clicks or a dragged slider plays only the last plan
            if (Volatile.Read(ref _projKey) != key) return;
            TacticProjection.Line? pa = null, pb = null, pc = null;
            try { Parallel.Invoke(() => pa = TacticProjection.Run(a, rules), () => pb = TacticProjection.Run(b, rules), () => pc = TacticProjection.Run(c!, rules)); }
            catch (Exception) { /* left null: the note below says so, and the next refresh projects again */ }
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (key != _projKey) return;   // a newer plan is being projected
                _proj = pa; _dflt = pb; _defDflt = pc; Projecting = false;
                if (_netYard == null && pa != null) { _netYard = pa; _netYardPlan = key; }
                _resultKey = pa != null && pb != null && pc != null ? key : "";
                if (pa == null || pb == null || pc == null) { _projKey = ""; ProjectionNote = "Couldn't project this time: change anything to try again."; }
                ApplyProjection();
            });
        });
    }

    /// <summary>H424 (run 374): 24 games swing a net rating by about five points, so six plans the engine plays the same read
    /// −11 to −18. A plan that isn't clear of the first one projected for this game shows that one's number.</summary>
    private TacticProjection.Line? _netYard;
    private string _netYardKey = "", _netYardPlan = "";
    private static string Signed(double v, string fmt = "0.0") => v.ToString("+" + fmt + ";-" + fmt + ";0");
    private static readonly string[] ZoneNames = { "At the rim", "Short twos", "Long twos", "Corner threes", "Above-the-break threes" };

    /// <summary>The tiles, the shots and WHAT IT MEANS from the finished projection.</summary>
    private void ApplyProjection()
    {
        var p = _proj; var d = _dflt;
        ShotShares = p?.ZoneShare;
        ShotRows = p == null || d == null ? Array.Empty<MeansRow>() : Enumerable.Range(0, 5).Select(i =>
        {
            double diff = (p.ZoneShare[i] - d.ZoneShare[i]) * 100;
            bool clear = Math.Abs(diff) >= 0.5 && TacticProjection.Clear(p, d, TacticProjection.Stat.Zone0 + i, diff / 100);
            return new MeansRow(ZoneNames[i], $"{p.ZoneShare[i] * 100:0}%", clear ? $"{Signed(diff, "0")} pts" : "about the same",
                clear ? Controls.StarRow.White3 : Controls.StatChip.Muted, $"The system's own mix: {d.ZoneShare[i] * 100:0}%.");
        }).ToList();
        MeansRows = p == null || d == null ? Array.Empty<MeansRow>() : new[]
        {
            Means(p, d, TacticProjection.Stat.ScoredPer100, "Points per 100", $"{p.ScoredPer100:0.0}", p.ScoredPer100 - d.ScoredPer100, 1, true, "0.0", "Points per 100 possessions, the truest measure of an attack."),
            Means(p, d, TacticProjection.Stat.PointsFor, "Points a game", $"{p.PointsFor:0.0}", p.PointsFor - d.PointsFor, 1, true, "0.0", "Points a game: per 100 and the number of possessions together."),
            Means(p, d, TacticProjection.Stat.Possessions, "Possessions", $"{p.Possessions:0}", p.Possessions - d.Possessions, 1, null, "0", "Possessions a game: pace sets them."),
            Means(p, d, TacticProjection.Stat.ThreeShare, "Threes share", $"{p.ThreeShare * 100:0}%", (p.ThreeShare - d.ThreeShare) * 100, 100, null, "0", "The share of your shots from three."),
            Means(p, d, TacticProjection.Stat.Turnovers, "Turnovers", $"{p.Turnovers:0.0}", p.Turnovers - d.Turnovers, 1, false, "0.0", "Turnovers a game."),
            Means(p, d, TacticProjection.Stat.AssistedShare, "Assisted baskets", $"{p.AssistedShare * 100:0}%", (p.AssistedShare - d.AssistedShare) * 100, 100, true, "0", "The share of your baskets that are assisted."),
        };

        // Why: the best play left at the system's mix, the weakest leaned on, and the nudges' net effect.
        var why = new List<TacticNote>();
        var bestIdle = Plays.Where(r => r.Chip == "Great" && r.Step <= 0).FirstOrDefault();
        if (bestIdle != null) why.Add(new TacticNote(true, $"{bestIdle.Name} is a strength: run more of it (+)", bestIdle.ChipTip));
        var weakUsed = Plays.Where(r => r.Chip == "Weak" && r.Step > 0).FirstOrDefault();
        if (weakUsed != null) why.Add(new TacticNote(false, $"{weakUsed.Name} is your weakest play, and you run more of it", weakUsed.ChipTip));
        if (p != null && d != null && TacticProjection.Clear(p, d, TacticProjection.Stat.ScoredPer100, p.ScoredPer100 - d.ScoredPer100))
            why.Add(new TacticNote(p.ScoredPer100 > d.ScoredPer100, $"Your nudges: {Signed(p.ScoredPer100 - d.ScoredPer100)} points per 100 against the system's own mix",
                $"Projected against {NextGame?.Opponent.Abbreviation}: {p.ScoredPer100:0.0} with your plays, {d.ScoredPer100:0.0} with the system's own."));
        WhyLines = why;
        ApplyDefenceProjection();   // run 349: the Defence chain's rows
        RefreshPaceLines();
        Tiles = BuildTiles(); BuildExpected();
        OnPropertyChanged(nameof(ShotsFoot));
    }

    /// <summary>A WHAT IT MEANS row. The change against the system default shows only when it is clear of the games' noise
    /// (<see cref="TacticProjection.Clear"/>); otherwise it reads "about the same".</summary>
    private static MeansRow Means(TacticProjection.Line p, TacticProjection.Line d, TacticProjection.Stat stat, string label, string value, double diff, double scale, bool? upIsGood, string fmt, string tip)
    {
        double eps = fmt == "0" ? 0.5 : 0.05;
        bool clear = Math.Abs(diff) >= eps && TacticProjection.Clear(p, d, stat, diff / scale);
        var col = !clear ? Controls.StatChip.Muted : upIsGood == null ? Controls.StarRow.White3
            : (diff > 0) == upIsGood.Value ? Controls.StatChip.Good : Controls.StatChip.Bad;
        return new MeansRow(label, value, clear ? Signed(diff, fmt) : "about the same", col,
            tip + " The change is against the system's own mix of plays at normal pace, shown when it's clear of the games' ups and downs.");
    }

    /// <summary>H424: the projection the page shows: this plan's, or the first one tried when it isn't clearly different from it.</summary>
    private (TacticProjection.Line? Line, bool Same) ShownNet()
    {
        bool same = _proj != null && _netYard is { } yard && _resultKey != _netYardPlan && !TacticProjection.ClearNet(_proj, yard);
        return (same ? _netYard : _proj, same);
    }

    /// <summary>Run 348: the five tiles: three fits (stars and the number), the projected net rating, and the next opponent's read.</summary>
    private IReadOnlyList<TacticTile> BuildTiles()
    {
        var white = Controls.StarRow.White3;
        var list = new List<TacticTile>
        {
            new("OFFENCE FIT", Pct(OffenceFit / 100), ShownSystemName, Controls.StarRow.TierColor(OffenceFit / 20), "How well your rotation's talent suits the offensive system, against an average rotation (50 = average; Balanced is the baseline).", OffenceFit / 20),
            new("DEFENCE FIT", Pct(DefenceFit / 100), ShownSchemeName, Controls.StarRow.TierColor(DefenceFit / 20), "How well your rotation's talent suits the defensive scheme, against an average rotation (50 = average; man-to-man is the baseline).", DefenceFit / 20),
            new("ROLES FIT", RolesFitText, RoleRows.Count(r => r.Minutes > 0 && r.Selected != null && r.Selected.Stars < 2.5) is var mis and > 0 ? $"{mis} misfit{(mis == 1 ? "" : "s")}" : "No misfits",
                Controls.StarRow.TierColor(RolesFit / 20), RolesTip, RolesFitText == "—" ? -1 : RolesFit / 20),
        };
        var next = NextGame;
        var (p, same) = ShownNet();
        bool known = p != null && Math.Abs(p.Net) > 2 * p.NetSe;
        list.Add(p == null
            ? new TacticTile("PROJECTED NET", Projecting ? "…" : "—", Projecting ? "Projecting…" : ProjectionNote, white, "Points per 100 possessions you're projected to score, less those you allow, against the next opponent.")
            : new TacticTile("PROJECTED NET", known ? Signed(p.Net, "0") : "Even", $"scores {p.ScoredPer100:0}, allows {p.AllowedPer100:0} (±{2 * p.NetSe:0})", known && p.Net > 0 ? Controls.StatChip.Good : known ? Controls.StatChip.Bad : white,
                $"{(same ? "Not clearly better or worse than the first plan tried for this game: the engine played that one" : "The engine played this plan")} {TacticProjection.Games} times against {next?.Opponent.FullName} (half at home): you scored {p.ScoredPer100:0.0} and allowed {p.AllowedPer100:0.0} per 100 possessions, give or take {2 * p.NetSe:0}. The number moves only for a plan that is clearly better or worse."));
        if (next == null) list.Add(new TacticTile("NEXT GAME", "—", "No game ahead", white, "No game on your schedule yet."));
        else
        {
            var read = MatchupRead.Of(Me, next.Opponent, next.Date, College);
            double a = read.Attack(PlannedSystem), d = read.Defence(PlannedScheme);
            bool mismatch = a <= -MatchupRead.Notable || d <= -MatchupRead.Notable;
            list.Add(new TacticTile($"VS {next.Opponent.Abbreviation}", mismatch ? "Plan at risk" : "Ready",
                $"Attack: {MatchupRead.Words(a)} · Defence: {MatchupRead.Words(d)}", mismatch ? Controls.StatChip.Bad : Controls.StatChip.Good,
                $"Your plan against what {next.Opponent.FullName} will probably run ({Hardwood.Core.Model.Systems.Name(read.TheirSystem)}, {Hardwood.Core.Model.Systems.Name(read.TheirScheme)})."
                + (mismatch ? " This is about the two plans, not the two teams. One side is a disadvantage: see the lines under steps 1 and 2." : "")));
        }
        return list;
    }
}
