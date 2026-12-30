using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 377: one button of a <see cref="ChoiceRow"/>: a name, and under it stars or one short word.</summary>
public sealed record Choice(string Label, bool On, Action Pick, string Tip = "", double Stars = -1, string Sub = "", Color? SubColor = null, bool Enabled = true, string Locked = "", Action? Again = null)
{
    public bool HasStars => Stars >= 0;
    public bool HasSub => Sub.Length > 0;
    public IBrush SubBrush => new SolidColorBrush(SubColor ?? Controls.StatChip.Muted);
    public IRelayCommand PickCommand => new RelayCommand(() => { if (!Enabled) return; if (!On) Pick(); else Again?.Invoke(); });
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
        MatchupsTab => Pairs.Count > 0 && NextGame is { } g ? $"Who guards each {NickOf(g.Opponent)} starter? Picking a man swaps him in." : NoMatchups + ".",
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
    /// <summary>Roles and halftime are yours unless your assistant runs the games (he then sets the roles every game).</summary>
    private bool Yours => Working && !Tac.BenchCalls;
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

    // Who sets the plan: the same choice as every other question. SA1 (run 579): the third hands him the lineup, halftime and the rest too.
    public ChoiceRow WhoRow => new("Who sets the plan?", new[]
    {
        new Choice("Me", !AssistantDecides, () => LetAssistantDecide = false, RunsGames ? "You pick every step, starting from your own plan." : "You pick every step.", Enabled: CanToggleAssistant, Locked: LockedReason),
        new Choice("My assistant", AssistantDecides && !RunsGames, () => { if (Tac.AssistantRuns) OnlyThePlan(); else LetAssistantDecide = true; }, AssistantStripTip, Enabled: CanToggleAssistant, Locked: LockedReason),
        new Choice("My assistant runs the games", RunsGames, () => { if (!RunsGames) SetRunsGames(true); }, RunsTip, Enabled: CanToggleAssistant, Locked: LockedReason),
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
        Tac.Matchups = others; Tac.OwnMatchups = false; Tac.AssistantsMatchups = true;   // N1 (run 577): his calls, so he goes on making them for each opponent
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
        Status = same ? "Already your assistant's plan. Nothing changed." : next != null ? $"Your assistant filled in the plan for {NickOf(next.Opponent)}." : "Your assistant filled in the plan for your roster.";
    }

    // How it looks: the engine's projection in plain words, and the plan's main strengths and risks.
    /// <summary>H978 (run 580): the side's short name; a nation has only its country's.</summary>
    /// <summary>H1000 (run 586): "Tacoma", not "FC", and "Austin", not "United": half the clubs in the lower tiers have a last name that says nothing.</summary>
    private static string NickOf(Team t) => Hardwood.Core.Presentation.ClubNames.Alone(t);
    public string ExpectedTitle => NextGame is { } g ? $"NEXT: {g.Versus(NickOf(g.Opponent)).ToUpperInvariant()} · {g.Date:MMM d}" : "NEXT GAME";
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
        new(label, on, pick, tip, stars, sub, color, yours ? Yours : CanPickPlan, LockedReason);   // SA1 (run 579): what is yours isn't while he runs the games

    private Choice Mine(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null) => Pick(label, on, pick, tip, stars, sub, color, yours: true);
    private Choice His(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null) => Pick(label, on, pick, tip, stars, sub, color);
    private string? Against => NextGame?.Opponent.Abbreviation;

    private IReadOnlyList<ChoiceRow> OffenceRows() => new[]
    {
        PlanRows.System(His, Systems, ShownSystem, PickSystem, Against),
        PlanRows.Pace(His, Tac.Pace, PaceNormal, PickPace, PaceTip),
        PlanRows.Threes(Mine, ThreeEmphasis, v => ThreeEmphasis = v),
        PlanRows.Stars(Mine, StarUsage, v => StarUsage = v),
        PlanRows.Glass(Mine, CrashGlass, v => CrashGlass = v),
    };

    private IReadOnlyList<ChoiceRow> PlayChoices()
    {
        ChoiceRow Row(string ask, string sub, int step, string tip, Action<int> set) =>
            PlanRows.Play(His, ask, sub, step, tip, v => { SetIfEmployed(() => set(v)); UpdateFitSummary(); });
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
        var rows = new List<ChoiceRow>
        {
            PlanRows.Scheme(His, Schemes, ShownScheme, PickSystem, Against),
            PlanRows.Pressure(His, Tac.DefensiveAggression, v => Aggression = v, College),
            PlanRows.Double(His, ShownDouble, v => DoubleStar = v, Fives()?.Star, Tac.AssistantMatches ? ConfirmDouble : null),
        };
        // The press is yours while your assistant plans; only one who runs the games calls it himself.
        if (IsCollege) rows.Add(PlanRows.Press(Tac.BenchCalls ? His : Mine, Tac.BenchCalls ? CoachAi.Presses(CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today), true) : FullCourtPress, v => FullCourtPress = v, PressFitText));
        return rows;
    }

    private IReadOnlyList<ChoiceRow> MatchupRows()
    {
        var rows = new List<ChoiceRow>();
        if (Fives() is { } f)
            foreach (var p in Pairs) rows.Add(PlanRows.Guard(His, p.Them, p.Stopper, f.Ours, p.You, d => SwapDefenders(p.You.Id, d.Id), Me.Roster));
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
        Choice Role(string label, bool on, Action pick, string tip = "", double stars = -1, string sub = "", Color? color = null) => new(label, on, pick, tip, stars, sub, color, Yours, LockedReason);
        return shown.Where(r => r.Selected != null).Select(r => PlanRows.Role(Role, r.Player, r.Choices, r.Selected!, _allRoles.Contains(r.Player.Id), c => r.Selected = c,
            () => { if (!_allRoles.Add(r.Player.Id)) _allRoles.Remove(r.Player.Id); BuildSteps(); },
            r.Pos + (StarterRows.Contains(r) ? " · starter" : "") + (r.Minutes > 0 ? $" · {r.MinutesText} min" : ""))).ToList();
    }

    /// <summary>H648 (run 492): "Keep my system?" with No picked read only "Off.", and nothing said what Yes does.</summary>
    public const string KeepSystemOff = "Off. Yes keeps your system all game, so your players learn it.";
    /// <summary>N1 (run 577): a plan is not learned in college, so the page doesn't promise it there.</summary>
    public const string KeepSystemOffCollege = "Off. Yes keeps your system all game.";

    private IReadOnlyList<ChoiceRow> GameDayRows()
    {
        Choice Mine(string label, bool on, Action pick, string tip) => new(label, on, pick, tip, Enabled: Yours, Locked: LockedReason);
        var rows = new List<ChoiceRow>
        {
            new("Adjust at halftime?", new[]
            {
                Mine("Yes", HalftimeAdjust, () => HalftimeAdjust = true, "Your assistant switches to the counter for the second half. Your saved plan doesn't change."),
                Mine("No", !HalftimeAdjust, () => HalftimeAdjust = false, "The plan stays the same all game."),
            }, Tac.BenchCalls ? "He counters what they're running." : KeepSystem && !Tac.AssistantPlans ? "Off while you keep your system." : HalftimeAdjust ? "Your assistant counters what they're running." : "You keep the same plan all game."),
            // K52 (run 463): keep your own system and scheme all game; the assistant sets the star matchup and the double per opponent.
            new("Keep my system?", new[]
            {
                Mine("Yes", KeepSystem, () => AnswerKeep(true), "Your system and scheme stay all game (a late-game plan you pick below still takes over)" + (!LearnsPlan ? "" : ", so your players keep learning them: about 20 games makes a plan fluid, and every shot gains a little") + ". Before every game your assistant sets the star matchup and the double for that opponent, until you set them yourself (No, then Yes, hands them back)."),
                Mine("No", !KeepSystem, () => AnswerKeep(false), "The halftime choice above decides."),
            }, Tac.Auto || Tac.AssistantPlans ? "Your staff play their own plan." : KeepSystem ? "Your plan all game" + (LearnsPlan ? ", so your players learn it" : "") + (Tac.OwnMatchups ? "; your matchups stay too." : "; the assistant only adjusts the matchups.") : LearnsPlan ? KeepSystemOff : KeepSystemOffCollege),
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
    private (OwnSetup Own, Team Team, DateOnly On, bool OwnMatchups)? _undo;
    public bool HasUndo => Working && !AssistantDecides && _undo is { } u && ReferenceEquals(u.Team, Me) && u.On == Session.Today;
    [RelayCommand]
    private void UndoKeepHis()
    {
        if (!HasUndo) return;
        _undo!.Value.Own.ApplyTo(Tac); Tac.OwnMatchups = _undo.Value.OwnMatchups; Tac.AssistantsMatchups = false;   // run 578: his matchups are his again
        _undo = null;
        Session.SaveNow();
        Refresh();
        Status = "Your own plan is back.";
    }
}
