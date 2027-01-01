using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.ViewModels;

/// <summary>TX1: one step of a lever, drawn as a segment; pressing it sets the lever to this step.</summary>
public sealed class LeverSegment
{
    public required LeverRow Row { get; init; }
    public required int Step { get; init; }
    /// <summary>Filled from Normal out to the lever's step, in the step's colour; the rest dimmed.</summary>
    public Avalonia.Media.IBrush Brush => new Avalonia.Media.SolidColorBrush(Lit ? LeverRow.ColorOf(Row.Step) : Avalonia.Media.Color.FromArgb(0x38, 0x9A, 0xA4, 0xB2));
    private bool Lit => Step == 0 ? Row.Step == 0 : Row.Step != 0 && Math.Sign(Step) == Math.Sign(Row.Step) && Math.Abs(Step) <= Math.Abs(Row.Step);
    public string Tip => LeverSteps.Word(Step);
    public IRelayCommand PickCommand => new RelayCommand(() => Row.Pick(Step));
}

/// <summary>TX1: one lever row (Location influence, Possession influence, Pick &amp; roll usage): name, five segments, arrow and word.</summary>
public sealed partial class LeverRow : ObservableObject
{
    public required string Name { get; init; }
    public required string Tip { get; init; }
    /// <summary>Applies a new step to the tactic; returns false when the step can't be set (out of work, locked).</summary>
    public required Func<int, bool> Apply { get; init; }
    /// <summary>False until the lever's engine slice lands (location TX2, possession and pick &amp; roll TX3).</summary>
    public bool Enabled { get; init; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Word), nameof(Arrow), nameof(WordBrush), nameof(Segments))]
    private int _step;
    public string Word => LeverSteps.Word(Step);
    public string Arrow => LeverSteps.Arrow(Step);
    public Avalonia.Media.IBrush WordBrush => new Avalonia.Media.SolidColorBrush(ColorOf(Step));
    public IReadOnlyList<LeverSegment> Segments => Enumerable.Range(LeverSteps.Min, LeverSteps.Max - LeverSteps.Min + 1)
        .Select(s => new LeverSegment { Row = this, Step = s }).ToList();

    public void Pick(int step) { if (Enabled && Apply(step)) Step = LeverSteps.Clamp(step); }

    /// <summary>Cuts are amber to red, boosts green, Normal the muted grey; the arrows and the word carry it too (H344).</summary>
    public static Avalonia.Media.Color ColorOf(int step) => step switch
    {
        <= -2 => Controls.StatChip.Bad, -1 => Controls.StatChip.Warn, 0 => Controls.StatChip.Muted, _ => Controls.StatChip.Good,
    };
}

/// <summary>TX1: one Defensive strategy read-out (Pressure, Help defence, Switching, Paint protection, 3-point risk). A meter
/// isn't good or bad (high paint protection gives up threes), so it's drawn in the club's accent, stronger as it rises,
/// and the word says the level.</summary>
public sealed record DefenceMeter(string Name, double Value, string Word, string Tip, Avalonia.Media.Color Accent)
{
    public Avalonia.Media.IBrush Brush => new Avalonia.Media.SolidColorBrush(Value < 35 ? Controls.StatChip.Muted
        : Avalonia.Media.Color.FromArgb((byte)(Value >= 80 ? 255 : Value >= 60 ? 210 : 160), Accent.R, Accent.G, Accent.B));
}

/// <summary>TX1: an assignment as a pickable item.</summary>
public sealed record AssignmentChoice(DefAssignment Value)
{
    public string Label => DefenceProfile.AssignmentName(Value);
    public override string ToString() => Label;
}

/// <summary>TX1: one Defensive matchup row: your starter, his assignment and the man across from him (TX4: the man his
/// assignment picks up, <see cref="MatchupAssignments.Guards"/>; "Helps" for a Free safety).</summary>
public sealed partial class AssignmentRow : ObservableObject
{
    public required Player Player { get; init; }
    public required TacticsViewModel Owner { get; init; }
    public string Pos { get; init; } = "";
    public string Defender => Player.Name;
    /// <summary>The man at his position on their board (the head coach's matchup).</summary>
    public Player? Positional { get; init; }
    /// <summary>Their probable five (empty with no game ahead).</summary>
    public IReadOnlyList<Player> TheirFive { get; init; } = Array.Empty<Player>();
    /// <summary>TX4: who he guards under his assignment.</summary>
    public string Opponent => Selected?.Value switch
    {
        DefAssignment.FreeSafety => "Helps",
        null or DefAssignment.HeadCoach => Positional?.Name ?? "—",
        { } a => MatchupAssignments.Guards(a, TheirFive, MatchupAssignments.Positional(Player, TheirFive))?.Name ?? (TheirFive.Count == 0 ? "—" : "No match"),
    };
    public static IReadOnlyList<AssignmentChoice> Choices { get; } = Enum.GetValues<DefAssignment>().Select(a => new AssignmentChoice(a)).ToList();
    public IReadOnlyList<AssignmentChoice> Options => Choices;
    /// <summary>The picker shows once assignments play (TX4); until then the row reads the assignment as a word.</summary>
    public bool CanAssign => Owner.CanAssign;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Opponent), nameof(Tip))]
    private AssignmentChoice? _selected;
    partial void OnSelectedChanged(AssignmentChoice? value) { if (value != null) Owner.AssignmentChanged(this); }
    public string Tip => $"{Player.Name}: {MatchupAssignments.Tip(Selected?.Value ?? DefAssignment.HeadCoach)}";
}

public sealed partial class TacticsViewModel
{
    // ---- TX1 (run 329, `claude/team-overview-tactics-design.md`): the redone page's Strategy tab ----

    /// <summary>The engine slices that make each group of levers play (TX2: location; TX3: possession and pick &amp; roll;
    /// TX4: assignments). Until then the controls show their saved value and are locked; nothing on screen promises a build.</summary>
    public const bool LocationLive = true, PossessionLive = true, AssignmentsLive = true;   // TX2 (run 330): location plays; TX3 (run 331): possession and P&R play; TX4 (run 333): assignments play

    /// <summary>The top strip's switch: the assistant sets the system, scheme and star matchup before every game
    /// (<see cref="Tactic.AssistantPlans"/>; a computer coach's <see cref="Tactic.Auto"/> reads the same).</summary>
    public bool AssistantDecides => Tac.Auto || Tac.AssistantPlans;
    /// <summary>The switch: on when the assistant decides; it writes <see cref="Tactic.AssistantPlans"/> through the existing property.</summary>
    public bool LetAssistantDecide { get => AssistantDecides; set { if (value != Tac.AssistantPlans && Working) SetAssistantDecides(value); OnPropertyChanged(); NotifyStrategy(); } }

    // ---- Run 347 (danny-assistant-decides-dec5, queue item 6): "Assistant decides" moves the page ----

    /// <summary>Run 347: turning it on keeps your own set-up and writes his plan for the next game into the controls
    /// (<see cref="CoachAi.HandOver"/>); turning it off is "Take control: keep his" (Danny's note: the switch off leaves his
    /// plan as your starting point).</summary>
    private void SetAssistantDecides(bool on)
    {
        if (!Working || on == Tac.AssistantPlans) { Refresh(); return; }
        if (Tac.AssistantRuns) { SetRunsGames(false, planToo: true); return; }   // SA1: he had more than the plan, so all of it comes back
        Status = "";
        var next = NextGame;
        if (on) CoachAi.HandOver(Me, next?.Opponent, next?.Date ?? Session.Today, College, PaceNormal);
        else
        {
            _undo = Tac.Own is { } own ? (own, Me, Session.Today, Tac.OwnMatchups) : null;
            CoachAi.TakeBack(Me, next?.Opponent, next?.Date ?? Session.Today, keepHis: true, College);
        }
        Session.SaveNow();
        Refresh();   // the banner and the controls are the feedback (less text, danny-less-text-fm-layout-dec2)
    }

    /// <summary>Run 347: the banner's "Take control: keep his".</summary>
    [RelayCommand]
    private void TakeControlKeepHis() => SetAssistantDecides(false);

    /// <summary>Run 347: the banner's "Take control: go back to mine": your own set-up from before the hand-over.</summary>
    [RelayCommand]
    private void TakeControlMine()
    {
        if (!Working || !Tac.AssistantPlans) return;
        if (Tac.AssistantRuns) { SetRunsGames(false); return; }
        var next = NextGame;
        Status = "";
        CoachAi.TakeBack(Me, next?.Opponent, next?.Date ?? Session.Today, keepHis: false, College);
        Session.SaveNow();
        Refresh();
    }

    // ---- SA1 (run 579): "My assistant runs the games" ----

    /// <summary>The assistant runs this side's games: the plan, the lineup, the roles, halftime, subs and timeouts.</summary>
    public bool RunsGames => Working && Me.AssistantRunsGames;

    /// <summary>One press hands everything over, or takes it back as it was before the switch (<paramref name="planToo"/>: "Me", the plan as well).</summary>
    private void SetRunsGames(bool on, bool? planToo = null)
    {
        if (!Working) return;
        var next = NextGame;
        _undo = null;
        bool rotation = Tac.Own?.Games?.Depth != null && Me.DepthChart == null;
        if (on) CoachAi.HandOverGames(Me, next?.Opponent, next?.Date ?? Session.Today, College, PaceNormal);
        else CoachAi.TakeBackGames(Me, Session.Today, planToo);
        Session.SaveNow();
        Refresh();
        Shell.RefreshHeader();
        Status = !on && rotation ? "Your own rotation is back too." : "";   // the plan is on the page; the rotation isn't
    }

    /// <summary>He keeps the plan for each opponent; the lineup, the roles and the rest come back to you.</summary>
    private void OnlyThePlan()
    {
        if (!Working || !Tac.AssistantRuns) return;
        CoachAi.TakeBackGames(Me, Session.Today, planToo: false);
        Session.SaveNow();
        Refresh();
        Shell.RefreshHeader();
        Status = "Your assistant still sets the plan. The rest is yours again.";
    }

    /// <summary>Run 347: your own set-up is kept (so "go back to mine" has something to bring back).</summary>
    public bool HasOwnSetup => Tac.AssistantPlans && (Tac.Own != null || RunsGames);
    public string TakeControlText => RunsGames ? "Take the games back" : "Go back to my plan";
    public string TakeControlTip => !RunsGames ? "You decide again, with the plan you had before. (Choosing Me keeps his.)"
        : $"You run the games again, with the {(Tac.Own?.Games?.HePlanned == true ? "roles" : "plan, roles")}{(Tac.Own?.Games?.Depth != null ? " and rotation" : "")} you had before."
          + (Tac.Own?.Games?.HePlanned == true ? " He goes on setting the plan." : "");
    /// <summary>Run 347: the amber banner shows while the assistant (or the delegated staff) decide.</summary>
    public bool ShowAssistantBanner => AssistantDecides && Working;   // review: out of work the old club's Auto isn't yours
    public bool CanTakeControl => Working;
    /// <summary>Run 347: the banner names his plan: "Your assistant is in charge. His plan for Tue: Pace and space · Switch everything · Smith on Hale".</summary>
    public string AssistantBannerLine
    {
        get
        {
            if (!AssistantDecides) return "";
            string who = RunsGames ? "Your assistant runs the games." : "Your assistant is in charge.";
            var next = NextGame;
            if (next == null) return $"{who} He sets the plan before every game.";
            var his = HisPlanForNext(Me);
            string sys = Hardwood.Core.Model.Systems.Name(his?.System ?? Tac.System), sch = Hardwood.Core.Model.Systems.Name(his?.Scheme ?? Tac.Scheme);
            var star = Hardwood.Core.Season.OpponentRead.GoToMan(Me, next.Opponent, next.Date, College);
            bool dbl = his?.Double ?? false;   // run 350: his double call (a weak assistant can miss it)
            var stopper = his?.Stopper is int id ? Me.Roster.FirstOrDefault(p => p.Id == id) : null;
            string matchup = star == null ? "his matchups"
                : (stopper != null ? $"{Lineups.Label(stopper, Me.Roster)} on {Lineups.Label(star, next.Opponent.Roster)}" : $"{Lineups.Label(star, next.Opponent.Roster)}: normal matchups") + (dbl ? ", doubled" : "");
            return $"{who} His plan for {next.Date:ddd, MMM d}: {sys} · {sch} · {matchup}." + MisreadNote;
        }
    }
    /// <summary>H426 (run 374): a plan that suits nobody needs its reason on the page, not only in the tooltip.</summary>
    private string MisreadNote
    {
        get
        {
            int c = CoachAi.AssistantCoaching(Me);
            string read = CoachAi.CoachingWord(c).Split(", ")[^1];
            // H894 (bug run B16): his system can be the one the page rates worst, and the banner didn't say why.
            if (BetterSystem() is { } better)
                return $" {better} suits these players better" + (ForNation || c >= 15 ? ", but he picked this one for the opponent." : $": at Coaching {c} he {read}.");
            return ForNation || c >= 15 ? "" : $" Coaching {c}: {read}.";
        }
    }
    /// <summary>H894: the system that suits the men who play by a full star or more over the one he has picked; null when there is none.</summary>
    private string? BetterSystem()
    {
        var rot = CoachAi.Rotation(Me, NextGame?.Date ?? Session.Today);
        if (rot.Count == 0) return null;
        double Fit(OffensiveSystem x) => Hardwood.Core.Model.Systems.Fit(x, rot, Lvl);
        var best = Enum.GetValues<OffensiveSystem>().OrderByDescending(Fit).First();
        return Fit(best) - Fit(ShownSystem) >= 0.2 ? Hardwood.Core.Model.Systems.Name(best) : null;
    }
    public string AssistantBannerTip => HisRatingLine + (RunsGames
        ? RunsTip
        : Tac.Own == null
            ? "Before each game he sets the system, scheme and star matchup for that opponent. Your roles, pace, pressure and plays stay as you left them (turn him off and on again to hand him those too)."
            : "He writes his plan into every control below: the system and scheme he picks for the opponent, the system's own plays, normal pace, balanced pressure and his star matchup. Your roles stay yours. Before each game he sets it again for that opponent.");
    /// <summary>Run 350: his Coaching rating decides how often his calls go wrong (Staff &amp; Training shows it on his card).</summary>
    private string HisRatingLine
    {
        get
        {
            int c = CoachAi.AssistantCoaching(Me);
            bool none = Me.Staff.All(x => x.Role != StaffRole.AssistantCoach);
            return (none ? $"No assistant coach hired: the plan is made at Coaching {c}" : $"His Coaching {c}") + $" ({CoachAi.CoachingWord(c)}). ";
        }
    }
    /// <summary>Run 347: why a locked control is greyed.</summary>
    public string LockedReason => !Working ? "Out of work: the page shows, it doesn't change"
        : "Your assistant sets this: choose Me at the top to change it";
    /// <summary>Run 347: the plan's controls are lightly dimmed (about 85%) while he decides, so his plan stays readable.</summary>
    public double PlanOpacity => AssistantDecides && Working ? 0.85 : 1.0;

    /// <summary>Run 347: the assistant's plan for the next game (system, scheme, his stopper and double call), as
    /// <see cref="CoachAi.Prepare"/> will write it at tip-off. Null when you decide or with no game ahead.</summary>
    private (OffensiveSystem System, DefensiveScheme Scheme, int? Stopper, bool Double)? HisPlanForNext(Team team)
    {
        var t = team.Tactic;
        var next = NextGame;
        if (!(t.Auto || t.AssistantPlans) || next == null) return null;
        var rot = CoachAi.Rotation(team, next.Date);
        if (rot.Count == 0) return null;
        return CoachAi.HisCall(team, next.Opponent, next.Date, College);   // run 350: his call, misses and all
    }
    /// <summary>The switch can be pressed: in work.</summary>
    public bool CanToggleAssistant => Working;
    public bool Employed => Working;
    public bool CanPickPlan => !AssistantDecides && Working;
    /// <summary>SA1 (run 579): what the one switch hands over.</summary>
    public const string RunsTip = "He picks the lineup, the plan and the roles for every game, adjusts at halftime, and makes the subs and calls the timeouts. Your own set-up is kept: take the games back any time, during a game too.";
    public string AssistantStripTip => "Before every game your assistant picks the system, pace, defence and matchups. Anything not greyed out stays yours.";
    /// <summary>Review: with the assistant deciding, the boxes show the system and scheme he'll play next, not the saved ones.</summary>
    private bool ShowsHisPlan => AssistantDecides && NextGame != null;
    public OffensiveSystem ShownSystem => ShowsHisPlan ? PlannedSystem : Tac.System;
    public DefensiveScheme ShownScheme => ShowsHisPlan ? PlannedScheme : Tac.Scheme;
    public string ShownSystemName => Hardwood.Core.Model.Systems.Name(ShownSystem);
    public string ShownSchemeName => Hardwood.Core.Model.Systems.Name(ShownScheme);
    /// <summary>With the assistant deciding: the plan he'll play next ("Next game: Motion · 2-3 zone").</summary>
    public string AssistantPlanLine => ShowsHisPlan
        ? $"Next game: {ShownSystemName} · {ShownSchemeName}" : "";
    public bool HasAssistantPlanLine => AssistantPlanLine.Length > 0;

    /// <summary>The system's one-line breakdown and the scheme's profile (the full sentence in the tooltip), for the ones shown.</summary>
    public string SystemBreakdown => FirstSentence(ShownSystemDescription);
    public string SchemeProfile => FirstSentence(ShownSchemeDescription);
    public string ShownSystemDescription => Hardwood.Core.Model.Systems.Describe(ShownSystem);
    public string ShownSchemeDescription => Hardwood.Core.Model.Systems.Describe(ShownScheme);
    private static string FirstSentence(string s) { int i = s.IndexOf(". ", StringComparison.Ordinal); return i > 0 ? s[..(i + 1)] : s; }

    public IReadOnlyList<LeverRow> LocationRows { get; private set; } = Array.Empty<LeverRow>();
    public IReadOnlyList<LeverRow> PossessionRows { get; private set; } = Array.Empty<LeverRow>();
    public LeverRow? PickAndRollRow { get; private set; }
    public IReadOnlyList<DefenceMeter> Meters { get; private set; } = Array.Empty<DefenceMeter>();
    public IReadOnlyList<AssignmentRow> AssignmentRows { get; private set; } = Array.Empty<AssignmentRow>();
    public bool HasAssignmentRows => AssignmentRows.Count > 0;
    public bool CanAssign => AssignmentsLive && Working && !AssistantDecides;   // run 347: his matchups while he decides
    public string PossessionNote => "These shift your players' tendencies within their ratings and roles; they don't force a player into shots he can't take.";

    private bool SetIfEmployed(Action set)
    {
        if (!Working) return false;   // H52: out of work the page shows, it doesn't change
        Status = ""; set(); Session.SaveNow(); return true;
    }

    /// <summary>TX1: the Strategy tab's levers, meters and matchups, from the tactic in use.</summary>
    private void RefreshStrategy()
    {
        var t = Tac;
        bool employed = Working;
        LocationRows = Enum.GetValues<LocationLever>().Select(l => new LeverRow
        {
            Name = TacticLevers.Name(l), Tip = TacticLevers.Tip(l), Step = t.Lever(l), Enabled = LocationLive && employed && !AssistantDecides,
            Apply = s => SetIfEmployed(() => Tac.SetLever(l, s)),
        }).ToList();
        PossessionRows = Enum.GetValues<PossessionLever>().Select(p => new LeverRow
        {
            Name = TacticLevers.Name(p), Tip = TacticLevers.Tip(p), Step = t.Lever(p), Enabled = PossessionLive && employed && !AssistantDecides,
            Apply = s => SetIfEmployed(() => Tac.SetLever(p, s)),
        }).ToList();
        PickAndRollRow = new LeverRow
        {
            Name = "Pick & roll usage", Tip = "How much you run the ball screen: more shots for your pick-and-roll handlers and rolling bigs, and more at the rim.", Step = t.PickAndRollStep,
            Enabled = PossessionLive && employed && !AssistantDecides, Apply = s => SetIfEmployed(() => Tac.SetPickAndRoll(s)),
        };

        // Defensive matchups: your five starters as the diagram draws them, and the man across from each.
        var next = NextGame;
        var on = next?.Date ?? Session.Today;
        var five = TacticSetups.StartingFive(Me, on, Rest);   // H571 (run 508): your assistant's rest nights too
        var board = next != null ? TacticSetups.Board(Me, next.Opponent, on, Rest).ToList() : new List<PositionMatchup>();
        var theirFive = next != null ? TacticSetups.StartingFive(next.Opponent, on, Rest) : (IReadOnlyList<Player>)Array.Empty<Player>();
        var rows = new List<AssignmentRow>();
        for (int i = 0; i < five.Count; i++)
        {
            var p = five[i];
            var m = board.FirstOrDefault(b => b.Ours?.Id == p.Id);
            var row = new AssignmentRow { Player = p, Owner = this, Pos = m?.Position.ToString() ?? p.PrimaryPosition.ToString(), Positional = m?.Theirs, TheirFive = theirFive };
            _loadingAssignments = true;
            row.Selected = AssignmentRow.Choices.First(c => c.Value == t.AssignmentOf(p.Id));
            _loadingAssignments = false;
            rows.Add(row);
        }
        // TX4 review: an assignment stays with the player off the five (it plays when he subs in), so a bench player who
        // has one gets a row too (to see and clear it). (A departed player's id stays in the save, unread: it never takes
        // the floor, so it plays nothing; the page doesn't write state when it opens.)
        if (t.Assignments != null)
        {
            foreach (var p in Me.Roster.Where(p => t.AssignmentOf(p.Id) != DefAssignment.HeadCoach && five.All(f => f.Id != p.Id)))
            {
                var row = new AssignmentRow { Player = p, Owner = this, Pos = "BN", TheirFive = theirFive };
                _loadingAssignments = true;
                row.Selected = AssignmentRow.Choices.First(c => c.Value == t.AssignmentOf(p.Id));
                _loadingAssignments = false;
                rows.Add(row);
            }
        }
        AssignmentRows = rows;
        RefreshMeters();
        NotifyStrategy();
    }

    private bool _loadingAssignments;

    private void RefreshMeters()
    {
        var t = Tac;
        // With the assistant deciding, the meters read the scheme he'll play. TX4: and your starters' assignments.
        var scheme = ShownScheme;
        var asg = AssignmentRows.Take(5).Select(r => t.AssignmentOf(r.Player.Id)).ToList();   // the five who start; a bench row's plays when he's on
        Meters = DefenceProfile.All.Select(m =>
        {
            double v = DefenceProfile.Read(m, scheme, t.DefensiveAggression, College && t.FullCourtPress, asg);
            return new DefenceMeter(DefenceProfile.Name(m), v, DefenceProfile.Word(v), DefenceProfile.Tip(m), Accent);
        }).ToList();
        OnPropertyChanged(nameof(Meters));
    }

    public void AssignmentChanged(AssignmentRow row)
    {
        if (_loadingAssignments || _loading || row.Selected == null || !CanAssign) return;
        if (SetIfEmployed(() => Tac.SetAssignment(row.Player.Id, row.Selected.Value))) RefreshMeters();   // TX4: the meters read the assignments
    }

    private void NotifyStrategy()
    {
        foreach (var n in new[] { nameof(LocationRows), nameof(PossessionRows), nameof(PickAndRollRow), nameof(Meters), nameof(AssignmentRows), nameof(HasAssignmentRows),
                     nameof(AssistantDecides), nameof(LetAssistantDecide), nameof(CanPickPlan), nameof(AssistantPlanLine), nameof(HasAssistantPlanLine),
                     nameof(SystemBreakdown), nameof(SchemeProfile), nameof(CanAssign), nameof(Employed), nameof(CanToggleAssistant), nameof(AssistantStripTip),
                     nameof(ShownSystemName), nameof(ShownSchemeName), nameof(ShownSystemDescription), nameof(ShownSchemeDescription),
                     nameof(HasOwnSetup), nameof(RunsGames), nameof(TakeControlText), nameof(TakeControlTip), nameof(ShowAssistantBanner), nameof(CanTakeControl), nameof(AssistantBannerLine), nameof(AssistantBannerTip), nameof(LockedReason), nameof(PlanOpacity) })
            OnPropertyChanged(n);
    }
}
