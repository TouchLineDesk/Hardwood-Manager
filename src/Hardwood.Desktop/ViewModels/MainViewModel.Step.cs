using Hardwood.Core.Guide;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 598: what the first month's buttons do, from Home and from the assistant's panel.</summary>
public sealed partial class MainViewModel
{
    public void DoStep(FirstMonthStep step)
    {
        if (Session is not { } s || IsBusy || InLiveGame) return;
        switch (step.Key)
        {
            case FirstMonth.Play: _ = SimToGameDay(); return;
            case FirstMonth.GameDay:
                if (CurrentPage is not PreGameViewModel) ContinueCommand.Execute(null);
                return;
            case FirstMonth.Letter when s.Inbox.FirstOrDefault(m => m.Title == FirstMonth.WelcomeTitle) is { } letter: OpenQuestion(letter.Id); return;
            case FirstMonth.Grow:
                Navigate("Staff & Training");
                if (CurrentPage is StaffViewModel staff) { staff.Tab = StaffViewModel.TrainingTab; staff.TrainingSub = StaffViewModel.FocusView; }
                return;
            case FirstMonth.Grown:
                FirstMonth.Finish(s, step.Key, AppSettings.Current.GuideProgress); AppSettings.Current.Save();
                Navigate("Roster");
                if (CurrentPage is RosterViewModel roster) roster.PickView("Development");
                return;
        }
        if (step.Page != null) Navigate(step.Page);
    }

    public void GiveStepToStaff(FirstMonthStep step)
    {
        if (Session is not { } s || step.HandOff == null) return;
        FirstMonth.GiveToStaff(s, step.Key, AppSettings.Current.GuideProgress);
        s.SaveNow();
        StepsMoved();
    }

    public void SkipStep(FirstMonthStep step)
    {
        if (Session is not { } s) return;
        FirstMonth.Finish(s, step.Key, AppSettings.Current.GuideProgress);
        StepsMoved();
    }

    public void HideSteps()
    {
        if (Session is not { } s) return;
        FirstMonth.Hide(s, AppSettings.Current.GuideProgress);
        StepsMoved();
    }

    private void StepsMoved()
    {
        AppSettings.Current.Save();
        (CurrentPage as PageViewModel)?.Refresh();
        Guide.Refresh();
    }

    /// <summary>Plays the quiet days as Continue would, one by one, and stops on the morning of your next game: nothing of it is played. A
    /// question on the way stops it sooner.</summary>
    public async Task SimToGameDay()
    {
        if (Session is not { } s || IsBusy || InLiveGame || s.Phase == SessionPhase.Offseason) return;
        if (HoldForQuestions() || HoldForRotation() || HoldForCallUp()) return;
        IsBusy = true;
        try
        {
            await Task.Run(() =>
            {
                for (int i = 0; i < 40 && s.Phase != SessionPhase.Offseason && !s.HumanPlaysToday && InboxRules.Waiting(s) == 0 && !s.CallUpStopDue; i++) s.AdvanceDay();
            });
            AfterTick();
        }
        finally { IsBusy = false; RequestPortraits(); }
    }
}
