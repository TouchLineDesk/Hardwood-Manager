using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Engine;

namespace Hardwood.Desktop.ViewModels;

/// <summary>SA1 (run 579): the assistant is running this game, and the bench row's one button takes it back.</summary>
public sealed partial class LiveGameViewModel
{
    /// <summary>Your assistant runs this side's games: the row says so, and he offers you no changes to press.</summary>
    public bool AssistantRuns => !Watching && Us.AssistantRunsGames;

    /// <summary>The bench row has no room on a narrow screen (or is hidden): then the panel carries the button, over every tab.</summary>
    public bool TakeOverInPanel => AssistantRuns && !BenchShown && !Complete;

    /// <summary>You run it from the next possession, with your own plan and rotation, and the games after it too. What was put on for
    /// tonight only (a shout, a switch, a halftime read) goes first, so nothing of it is left on your own plan.</summary>
    [RelayCommand]
    public void TakeOver()
    {
        if (!AssistantRuns || LastTrip()) return;
        RestoreRead();
        ClearShouts();
        CoachAi.TakeBackGames(Us, Session.Today);
        // A national game is played on a copy of your nation's side: the one its next games are dressed from is taken back too.
        if (IsNationalGame && Session.NationalSide is { } nation) CoachAi.TakeBackGames(nation, Session.Today);
        _live.PlanTakenBack(Us);
        _live.RefreshTargets(Us);
        KeepPlan();
        EndPlanCounts(); DropTip(); _planAt = _possIndex;
        foreach (var n in new[] { nameof(AssistantRuns), nameof(TakeOverInPanel), nameof(Pace), nameof(PaceOffset), nameof(ThreeEmphasis), nameof(CrashGlass), nameof(Aggression), nameof(StarUsage), nameof(DoubleStar), nameof(FullCourtPress), nameof(OffenseChoice), nameof(DefenseChoice) }) OnPropertyChanged(n);
        BuildPlan(); NotifyRail(); UpdateRead(); UpdateBenchRow();
        Status = "You run it now, and the games after it. " + (Us.Tactic.AssistantPlans ? "He still sets the plan before each one."
            : $"Your own plan{(Us.DepthChart != null ? " and rotation are" : " is")} back.");
    }
}
