using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 377: one button of a <see cref="ChoiceRow"/>: a name, and under it stars or one short word.</summary>
public sealed record Choice(string Label, bool On, Action Pick, string Tip = "", double Stars = -1, string Sub = "", Color? SubColor = null, bool Enabled = true, string Locked = "")
{
    public bool HasStars => Stars >= 0;
    public bool HasSub => Sub.Length > 0;
    public IBrush SubBrush => new SolidColorBrush(SubColor ?? Controls.StatChip.Muted);
    public IRelayCommand PickCommand => new RelayCommand(() => { if (Enabled && !On) Pick(); });
}

/// <summary>
/// Run 377 (Danny, Dec 8: "far to many options and they all have different UIs"): the Tactics page's only control. A
/// question, a row of same-sized buttons with the one in use ticked, and a short line on what that choice does.
/// </summary>
public sealed record ChoiceRow(string Ask, IReadOnlyList<Choice> Choices, string Line = "", string Sub = "", Player? Player = null)
{
    public bool IsPlayer => Player != null;
    public bool IsText => Player == null;
    public bool HasSub => Sub.Length > 0;
    public bool HasLine => Line.Length > 0;
    public Choice? Chosen => Choices.FirstOrDefault(c => c.On);
}

/// <summary>Run 377: one of the five numbered steps across the top: its name and what's chosen in it.</summary>
public sealed record TacticStep(int Index, string Name, string Now, Color NowColor, bool On, TacticsViewModel Owner)
{
    public string Number => $"{Index + 1}";
    public IBrush NowBrush => new SolidColorBrush(NowColor);
    public IRelayCommand GoCommand => new RelayCommand(() => Owner.SelectedTab = Index);
}

public sealed partial class TacticsViewModel
{
    // ---- Run 377: the page as five steps, in order, with one kind of control ----

    /// <summary>The steps (<see cref="SelectedTab"/>).</summary>
    public const int OffenceTab = 0, DefenceTab = 1, MatchupsTab = 2, RolesTab = 3, GameDayTab = 4;
    private static readonly string[] StepNames = { "Offence", "Defence", "Matchups", "Roles", "Game day" };
    /// <summary>The low and high ends of the three-way choices on the engine's 0–100 scales: just past where
    /// <see cref="RailWords"/> changes its word, so this page and the live game name a setting the same way.</summary>
    private const int Low = 30, Mid = 50, High = 70;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StepTitle), nameof(StepHint), nameof(NextText), nameof(HasNext), nameof(HasBack), nameof(OnOffence), nameof(OnGameDay), nameof(ShowCourt), nameof(ShowFine), nameof(StepAction), nameof(HasStepAction), nameof(CanStepAction), nameof(StepActionReason))]
    private int _selectedTab;
    partial void OnSelectedTabChanged(int value) { Status = ""; _deleting = false; BuildSteps(); }

    [ObservableProperty] private IReadOnlyList<TacticStep> _steps = Array.Empty<TacticStep>();
    /// <summary>The open step's questions.</summary>
    [ObservableProperty] private IReadOnlyList<ChoiceRow> _stepRows = Array.Empty<ChoiceRow>();
    /// <summary>Offence only, behind Fine-tune: how often each play is run.</summary>
    [ObservableProperty] private IReadOnlyList<ChoiceRow> _fineRows = Array.Empty<ChoiceRow>();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ShowFine), nameof(FineText))] private bool _fineOpen;

    private int Step => Math.Clamp(SelectedTab, 0, StepNames.Length - 1);
    public string StepTitle => $"Step {Step + 1} of {StepNames.Length}: {StepNames[Step]}";
    public string StepHint => Step switch
    {
        OffenceTab => "More stars = your players suit it better.",
        DefenceTab => "More stars = your players suit it better.",
        MatchupsTab => Pairs.Count > 0 && NextGame is { } g ? $"Who guards each {g.Opponent.Name} starter? Picking a man swaps him in." : NoMatchups + ".",
        RolesTab => "What each man does. More stars suit him better.",
        _ => "What happens once the game starts.",
    };
    public bool HasNext => Step < StepNames.Length - 1;
    public bool HasBack => Step > 0;
    public string NextText => HasNext ? $"Next: {StepNames[Step + 1]} ›" : "";
    public bool OnOffence => Step == OffenceTab;
    public bool OnGameDay => Step == GameDayTab;
    public bool ShowCourt => Step is OffenceTab or RolesTab;
    public bool ShowFine => OnOffence && FineOpen;
    [RelayCommand] private void NextStep() { if (HasNext) SelectedTab = Step + 1; }
    [RelayCommand] private void BackStep() { if (HasBack) SelectedTab = Step - 1; }
    [RelayCommand] private void ToggleFine() => FineOpen = !FineOpen;

    /// <summary>How many plays and shot dials are off Normal, so a closed Fine-tune never hides a change.</summary>
    private int FineChanged => PlayMap.Count(m => StepOf(m.Lever) != 0) + Enum.GetValues<LocationLever>().Count(l => Tac.Lever(l) != 0);
    public bool HasFineChanges => FineChanged > 0;
    public string FineText => (FineOpen ? "Hide fine-tuning" : "Fine-tune the plays (optional)") + (FineChanged > 0 ? $" · {FineChanged} changed" : "");
    private int StepOf(PossessionLever? l) => l is { } p ? Tac.Lever(p) : Tac.PickAndRollStep;

    [RelayCommand]
    private void ResetFine()
    {
        if (!CanPickPlan) return;
        SetIfEmployed(() =>
        {
            foreach (var m in PlayMap) if (m.Lever is { } p) Tac.SetLever(p, 0); else Tac.SetPickAndRoll(0);
            foreach (var l in Enum.GetValues<LocationLever>()) Tac.SetLever(l, 0);
        });
        UpdateFitSummary();
    }

    // The one button a step can have beside its title.
    public string StepAction => Step switch { MatchupsTab => "Pick the best matchups", RolesTab => "Best role for everyone", _ => "" };
    public bool HasStepAction => StepAction.Length > 0;
    public bool CanStepAction => Step == MatchupsTab ? CanPickPlan && Pairs.Count > 0 : Yours;
    public string StepActionReason => Step == MatchupsTab && Pairs.Count == 0 ? NoMatchups : LockedReason;
    private string NoMatchups => NextGame == null ? "No game ahead yet" : "Not enough healthy players";
    /// <summary>Roles and halftime are yours unless tactics are delegated on Staff &amp; Training (the staff then reset the roles every game).</summary>
    private bool Yours => Working && !Tac.Auto;
    [RelayCommand]
    private void DoStepAction()
    {
        if (!CanStepAction) return;
        if (Step == MatchupsTab) { SuggestMatchups(); return; }
        if (Step != RolesTab) return;
        Tac.Roles.Clear();
        Session.SaveNow();
        Refresh();
        Status = "Everyone is in his best role.";
    }

    // Who sets the plan: the same two-button choice as every other question.
    public ChoiceRow WhoRow => new("Who sets the plan?", new[]
    {
        new Choice("Me", !AssistantDecides, () => LetAssistantDecide = false, "You pick every step.", Enabled: CanToggleAssistant, Locked: LockedReason),
        new Choice("My assistant", AssistantDecides, () => LetAssistantDecide = true, AssistantStripTip, Enabled: CanToggleAssistant, Locked: LockedReason),
    });

    /// <summary>Run 377: one "do it for me" in place of three (the roster's set-up, the opponent's plan and the suggested
    /// cards): the assistant's call for the next game, the best matchups and everyone's best role. In college he calls the press too. Tempo, threes, rebounding,
    /// pressure, the plays and saved plans stay as they are.</summary>
    [RelayCommand]
    private void FillIn()
    {
        if (!CanPickPlan) { Status = LockedReason + "."; return; }
        string Key() => PlanKey(true) + string.Join(",", (Tac.Matchups ?? new()).OrderBy(m => m.Key));
        string before = Key();
        var next = NextGame;
        var others = Tac.Matchups;   // other opponents' matchups stay (Merge below replaces only this one's)
        CoachAi.AssistantSetup(Me, College);
        Tac.Matchups = others;
        if (next != null)
        {
            (Tac.System, Tac.Scheme, Tac.StarStopperId, Tac.DoubleStar) = CoachAi.HisCall(Me, next.Opponent, next.Date, College);
            if (Fives() is { } f)
            {
                var map = Best(f.Theirs, f.Ours);
                Tac.Matchups = Merge(map, f.Theirs);
                Tac.StarStopperId = f.Star != null ? map[f.Star.Id].Id : null;
            }
        }
        bool same = Key() == before;
        Session.SaveNow();
        Refresh();
        Status = same ? "Already your assistant's plan. Nothing changed." : next != null ? $"Your assistant filled in the plan for {next.Opponent.Name}." : "Your assistant filled in the plan for your roster.";
    }

    // How it looks: the engine's projection in plain words, and the plan's main strengths and risks.
    public string ExpectedTitle => NextGame is { } g ? $"NEXT: {g.Versus(g.Opponent.Name).ToUpperInvariant()} · {g.Date:MMM d}" : "NEXT GAME";
    [ObservableProperty] private string _expected = "";
    [ObservableProperty] private string _expectedTip = "";
    [ObservableProperty] private IBrush _expectedBrush = Brushes.White;
    public IReadOnlyList<TacticNote> TopNotes => Notes.Where(n => n.Good).Take(2).Concat(Notes.Where(n => !n.Good).Take(2)).ToList();

    private void BuildExpected()
    {
        var tile = Tiles.FirstOrDefault(t => t.Label == "PROJECTED NET");
        var p = ShownNet().Line;
        double pts = p == null ? 0 : p.Net * p.Possessions / 100;
        bool known = p != null && Math.Abs(p.Net) > 2 * p.NetSe && Math.Abs(pts) >= 0.5;
        Expected = p == null ? (Projecting ? "Playing it out…" : ProjectionNote) : !known ? "Too close to call" : pts > 0 ? $"Win by about {pts:0}" : $"Lose by about {-pts:0}";
        ExpectedBrush = new SolidColorBrush(!known ? Controls.StarRow.White3 : pts > 0 ? Controls.StatChip.Good : Controls.StatChip.Bad);
        ExpectedTip = (ScoutingReport.Length > 0 ? ScoutingReport + "\n\n" : "") + (tile?.Tip ?? "");
        OnPropertyChanged(nameof(ExpectedTitle));
    }

    /// <summary>The steps across the top and the open step's rows, from the plan that will be played.</summary>
    private void BuildSteps()
    {
        if (_loading || Systems.Count == 0) return;
        var white = Controls.StarRow.White3;
        // Only what you can fix: a man who plays, in a role clearly below his best. (A weak player is a weak fit in any role.)
        bool byMinutes = RoleRows.Any(r => r.Minutes > 0);
        var plays = CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today).Select(p => p.Id).ToHashSet();
        int misfits = RoleRows.Count(r => (byMinutes ? r.Minutes > 0 : plays.Contains(r.Player.Id)) && r.Selected != null && r.Choices.Max(c => c.Stars) - r.Selected.Stars >= 1);
        var now = new (string Text, Color Color)[]
        {
            (ShownSystemName, white),
            (ShownSchemeName, white),
            Pairs.Count == 0 ? (NextGame == null ? "No game yet" : "Too few players", Controls.StatChip.Muted) : ShowsHisPlan ? ("By position", white)
                : _mismatches > 0 ? ($"{_mismatches} to fix", Controls.StatChip.Bad) : ("All fine", Controls.StatChip.Good),
            misfits > 0 ? ($"{misfits} to fix", Controls.StatChip.Warn) : ("All fine", Controls.StatChip.Good),
            (Tac.LateGamePreset is { } lg ? $"Late: {lg}" : "Same plan late", white),
        };
        Steps = StepNames.Select((n, i) => new TacticStep(i, n, now[i].Text, now[i].Color, i == Step, this)).ToList();
        StepRows = Step switch { OffenceTab => OffenceRows(), DefenceTab => DefenceRows(), MatchupsTab => MatchupRows(), RolesTab => RolesRows(), _ => GameDayRows() };
        FineRows = OnOffence ? PlayChoices() : Array.Empty<ChoiceRow>();
        foreach (var n in new[] { nameof(StepHint), nameof(FineText), nameof(HasFineChanges), nameof(CanStepAction), nameof(StepActionReason), nameof(WhoRow), nameof(TopNotes), nameof(CanDeletePreset), nameof(DeletePresetText), nameof(HasUndo) }) OnPropertyChanged(n);
    }

    private Choice Pick(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null, bool yours = false) =>
        new(label, on, pick, tip, stars, sub, color, yours ? Working : CanPickPlan, LockedReason);

    /// <summary>A low / middle / high choice on one of the engine's 0–100 settings, in the live game's words.</summary>
    private ChoiceRow Three(string ask, double value, Func<double, string> word, Action<double> set, string low, string mid, string high, string tip, bool yours = false)
    {
        string now = word(value);
        return new ChoiceRow(ask, new[] { Low, Mid, High }.Select(v => Pick(word(v), word(v) == now, () => set(v), tip, yours: yours)).ToList(),
            now == word(Low) ? low : now == word(High) ? high : mid);
    }

    /// <summary>The chosen system or scheme in one line: what it is, and how it does against what they'll probably run.</summary>
    private string PlanLine(string describe, double matchup) =>
        FirstSentence(describe).TrimEnd('.') + (NextGame is { } g && Math.Abs(matchup) >= MatchupRead.Notable ? $". {(matchup > 0 ? "Good" : "Bad")} against {g.Opponent.Abbreviation}." : ".");

    private IReadOnlyList<ChoiceRow> OffenceRows()
    {
        double normal = PaceNormal;
        int pi = Paces.Index(Tac.Pace, normal);
        // Slow, Normal, Fast; a pace set further out (the live game, an older save) shows as itself until you change it.
        var paces = Enumerable.Range(0, Paces.Steps.Length).Where(i => i is >= 1 and <= 3 || i == pi)
            .Select(i => Pick(Paces.Steps[i].Label, i == pi, () => PickPace(normal + Paces.Steps[i].Offset), PaceTip)).ToList();
        return new[]
        {
            new ChoiceRow("What do you run?", Systems.Select(o => Pick(o.Name, o.System == ShownSystem, () => PickSystem(o), CardTip(o), o.Fit * 5)).ToList(),
                PlanLine(ShownSystemDescription, Systems.First(o => o.System == ShownSystem).Matchup)),
            new ChoiceRow("How fast?", paces, pi < 2 ? "Fewer possessions: helps the weaker team." : pi > 2 ? "More possessions: helps the better team." : "Your league's usual tempo."),
            Three("How many threes?", ThreeEmphasis, RailWords.Threes, v => ThreeEmphasis = v, "Fewer threes, more shots inside.", "The usual mix for your system.", "More threes, fewer shots inside.", ThreeTip, yours: true),
            Three("Who shoots?", StarUsage, RailWords.Stars, v => StarUsage = v, "Shots are spread around.", "Better scorers shoot a bit more.", "Your best scorers take more shots.", StarsTip, yours: true),
            Three("After you miss?", CrashGlass, RailWords.Glass, v => CrashGlass = v, "Fewer offensive rebounds.", "A normal share of offensive rebounds.", "More offensive rebounds.", GlassTip, yours: true),
        };
    }

    private static string CardTip(SystemOption o) => o.Description + (o.HasReasons ? "\n" + string.Join("\n", o.Reasons) : "");

    private IReadOnlyList<ChoiceRow> PlayChoices()
    {
        ChoiceRow Row(string ask, string sub, int step, string tip, Action<int> set) => new(ask, new[] { (-2, "Less"), (0, "Normal"), (2, "More") }
            .Select(x => Pick(x.Item2, Math.Sign(step) == Math.Sign(x.Item1), () => { SetIfEmployed(() => set(x.Item1)); UpdateFitSummary(); }, tip)).ToList(), Sub: sub);
        var rows = PlayMap.Select(m =>
        {
            string chip = Plays.FirstOrDefault(p => p.Name == m.Name)?.Chip ?? "";
            return Row(m.Name, chip.Length > 0 ? $"You're {(chip == "Average" ? "average" : chip.ToLowerInvariant())} at it" : "", StepOf(m.Lever), m.Tip,
                s => { if (m.Lever is { } p) Tac.SetLever(p, s); else Tac.SetPickAndRoll(s); });
        }).ToList();
        // The four shot-location dials said the same thing as the plays in another way. One you had set still plays, so it
        // stays here until you put it back to Normal.
        foreach (var l in Enum.GetValues<LocationLever>().Where(l => Tac.Lever(l) != 0))
            rows.Add(Row($"Shots: {TacticLevers.Name(l)}", "Set earlier", Tac.Lever(l), TacticLevers.Tip(l), s => Tac.SetLever(l, s)));
        return rows;
    }

    private IReadOnlyList<ChoiceRow> DefenceRows()
    {
        var star = Fives()?.Star;
        bool dbl = ShownDouble;
        var rows = new List<ChoiceRow>
        {
            new("How do you defend?", Schemes.Select(o => Pick(o.Name, o.Scheme == ShownScheme, () => PickSystem(o), CardTip(o), o.Fit * 5)).ToList(),
                PlanLine(ShownSchemeDescription, Schemes.FirstOrDefault(o => o.Scheme == ShownScheme)?.Matchup ?? 0)),
            Three("How aggressive?", Tac.DefensiveAggression, RailWords.Pressure, v => Aggression = v,
                "You force fewer turnovers.", "A normal number of turnovers forced.", "You force more turnovers.", PressureTip),
            new("Double their star?", new[]
            {
                Pick("No", !dbl, () => DoubleStar = false, "One man guards him."),
                Pick("Yes", dbl, () => DoubleStar = true, "He shoots less and worse; his teammates get open looks."),
            }, dbl ? $"{star?.LastName ?? "Their star"} shoots less. Others get open looks." : "One man guards him.", Sub: star?.Name ?? ""),
        };
        // The press is yours while your assistant plans; only a staff you've delegated tactics to call it themselves.
        bool press = Tac.Auto ? CoachAi.Presses(CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today), true) : FullCourtPress;
        if (IsCollege) rows.Add(new("Full-court press?", new[]
        {
            Pick("No", !press, () => FullCourtPress = false, PressFitText, yours: !Tac.Auto), Pick("Yes", press, () => FullCourtPress = true, PressFitText, yours: !Tac.Auto),
        }, press ? "More turnovers, but easy layups and tired legs." : "You pick them up at half court."));
        return rows;
    }

    private IReadOnlyList<ChoiceRow> MatchupRows()
    {
        var rows = new List<ChoiceRow>();
        if (Fives() is { } f)
            foreach (var p in Pairs)
            {
                var th = Threat(p.Them);
                rows.Add(new ChoiceRow(p.Them.Name, f.Ours.Select(d =>
                {
                    int g = Grade(d, p.Them);
                    var (word, color) = g >= 2 ? ("Edge", Controls.StatChip.Good) : g >= -1 ? ("Even", Controls.StatChip.Muted) : ("Mismatch", Controls.StatChip.Bad);
                    return Pick(Lineups.Label(d, Me.Roster), d.Id == p.You.Id, () => SwapDefenders(p.You.Id, d.Id),
                        $"{d.Name}: {(th.Interior ? "interior" : "perimeter")} defence {DefenceAgainst(d, th.Interior)} against {th.Word.ToLowerInvariant()} {th.Value}, and how good each man is overall.", sub: word, color: color);
                }).ToList(), Sub: $"{p.Them.PrimaryPosition}{(p.Stopper ? " · best scorer" : "")}", Player: p.Them));
            }
        // An assignment set on the old page still plays, so it shows until it's cleared.
        foreach (var a in AssignmentRows.Where(a => Tac.AssignmentOf(a.Player.Id) != DefAssignment.HeadCoach))
        {
            var v = Tac.AssignmentOf(a.Player.Id);
            rows.Add(new ChoiceRow(a.Player.Name, new[]
            {
                Pick(DefenceProfile.AssignmentName(v), true, () => { }, MatchupAssignments.Tip(v)),
                Pick("Clear it", false, () => { SetIfEmployed(() => Tac.SetAssignment(a.Player.Id, DefAssignment.HeadCoach)); UpdateFitSummary(); }, "He just guards his man."),
            }, Sub: "Old assignment", Player: a.Player));
        }
        return rows;
    }

    private readonly HashSet<int> _allRoles = new();
    /// <summary>The men who play (the starters first), and anyone else you gave a role. Three roles each, the rest behind More.</summary>
    private IReadOnlyList<ChoiceRow> RolesRows()
    {
        var play = CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today).Select(p => p.Id).ToHashSet();
        var shown = StarterRows.Concat(RoleRows.Where(r => !StarterRows.Contains(r) && (play.Contains(r.Player.Id) || r.Minutes > 0 || Tac.Roles.ContainsKey(r.Player.Id))));
        return shown.Where(r => r.Selected != null).Select(r =>
        {
            bool all = _allRoles.Contains(r.Player.Id);
            var best = Roles.Best(r.Player);
            var top = r.Choices.OrderByDescending(c => c.Role == best).Take(3).ToList();
            if (!top.Contains(r.Selected!)) top[^1] = r.Selected!;
            var picks = (all ? r.Choices : top).Select(c => new Choice(c.Name, c == r.Selected, () => r.Selected = c, Roles.Info(c.Role).Summary, c.Stars, Enabled: Yours, Locked: LockedReason)).ToList();
            picks.Add(new Choice(all ? "Fewer" : "More…", false, () => { if (!_allRoles.Add(r.Player.Id)) _allRoles.Remove(r.Player.Id); BuildSteps(); }, all ? "Show his three likeliest roles" : "Show every role"));
            return new ChoiceRow(r.Name, picks, Sub: r.Pos + (StarterRows.Contains(r) ? " · starter" : "") + (r.Minutes > 0 ? $" · {r.MinutesText} min" : ""), Player: r.Player);
        }).ToList();
    }

    private IReadOnlyList<ChoiceRow> GameDayRows()
    {
        Choice Mine(string label, bool on, Action pick, string tip) => new(label, on, pick, tip, Enabled: Yours, Locked: LockedReason);
        var rows = new List<ChoiceRow>
        {
            new("Adjust at halftime?", new[]
            {
                Mine("Yes", HalftimeAdjust, () => HalftimeAdjust = true, "Your assistant switches to the counter for the second half. Your saved plan doesn't change."),
                Mine("No", !HalftimeAdjust, () => HalftimeAdjust = false, "The plan stays the same all game."),
            }, Tac.Auto ? "Your staff play their own plan." : HalftimeAdjust ? "Your assistant counters what they're running." : "You keep the same plan all game."),
            new("Close game, late?", LateGameOptions.Select(o => Mine(o == NoPreset ? "Same plan" : o, o == LateGame, () => LateGame = o, "The last 5 minutes and overtime, within 6 points.")).ToList(),
                Presets.Count == 0 ? "Save a plan below to use it here." : "Last 5 minutes, within 6 points."),
        };
        if (Presets.Count > 0)
            rows.Add(_deleting ? new ChoiceRow("Delete which plan?", Tac.Presets.Select(p => new Choice(p.Name, false, () => DeletePlan(p.Name), "Deletes it for good.", Enabled: Working, Locked: LockedReason)).ToList(), "Press the plan to delete.")
              : new ChoiceRow("Use a saved plan?", Tac.Presets.Select(p => Pick(p.Name, IsInUse(p), () => { SelectedPreset = p.Name; LoadPreset(); },
                $"{Hardwood.Core.Model.Systems.Name(p.System)}, {Hardwood.Core.Model.Systems.Name(p.Scheme)}")).ToList(), "Replaces steps 1 and 2, except fine-tuning."));
        return rows;
    }

    private bool IsInUse(TacticPreset p) => !AssistantDecides && System.Text.Json.JsonSerializer.Serialize(TacticPreset.From(Tac, p.Name)) == System.Text.Json.JsonSerializer.Serialize(p);
    /// <summary>Delete swaps the saved plans' row for "Delete which plan?", so removing one never loads it and takes two presses.</summary>
    private bool _deleting;
    public bool CanDeletePreset => Working && Tac.Presets.Count > 0;
    public string DeletePresetText => _deleting ? "Cancel" : "Delete a plan";
    [RelayCommand] private void ToggleDelete() { _deleting = !_deleting; BuildSteps(); }
    private void DeletePlan(string name) { _deleting = false; SelectedPreset = name; DeletePreset(); Status = $"Deleted \"{name}\"."; }

    // Choosing Me starts you from the assistant's plan (Danny's rule, run 347). Your own plan is one press away for the rest of that day.
    private (OwnSetup Own, Team Team, DateOnly On)? _undo;
    public bool HasUndo => Working && !AssistantDecides && _undo is { } u && ReferenceEquals(u.Team, Me) && u.On == Session.Today;
    [RelayCommand]
    private void UndoKeepHis()
    {
        if (!HasUndo) return;
        _undo!.Value.Own.ApplyTo(Tac);
        _undo = null;
        Session.SaveNow();
        Refresh();
        Status = "Your own plan is back.";
    }
}
