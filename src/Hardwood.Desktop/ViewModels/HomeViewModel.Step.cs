using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Guide;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>Run 598: the first month's next step, large at the top of Home (<see cref="FirstMonth"/>).</summary>
public sealed partial class HomeViewModel
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStep), nameof(HasStepHand), nameof(StepCountText), nameof(StepTitleText), nameof(StepWhyText), nameof(StepButtonLabel), nameof(StepHandOffLabel))] private FirstMonthStep? _nextStep;
    public bool HasStep => NextStep != null;
    public bool HasStepHand => NextStep?.HandOff != null;
    public string StepCountText => NextStep?.Count ?? "";
    public string StepTitleText => NextStep?.Title ?? "";
    public string StepWhyText => NextStep?.Why ?? "";
    public string StepButtonLabel => NextStep?.Button ?? "";
    public string StepHandOffLabel => NextStep?.HandOff ?? "";

    /// <summary>Run 602: on a day without a step, the next dates to look forward to.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasComing))] private IReadOnlyList<AheadRow> _coming = Array.Empty<AheadRow>();
    public bool HasComing => Coming.Count > 0;

    private void RefreshStep(GameSession s)
    {
        var a = AppSettings.Current;
        NextStep = SquadRules.InjuredInRotation(s) != null ? null : FirstMonth.Current(s, a.GuideProgress, a.GuideLevel);
        Coming = NextStep != null ? Array.Empty<AheadRow>() : ComingUp.For(s, a.GuideProgress, a.GuideLevel)
            .Select(x => new AheadRow(x.When, x.Title, x.Why, new RelayCommand(() => { if (x.Page == "Roster") Shell.OpenGrowth(); else Shell.Navigate(x.Page); }))).ToList();
    }

    [RelayCommand] private void DoStep() { if (NextStep is { } step) Shell.DoStep(step); }
    [RelayCommand] private void HandStep() { if (NextStep is { } step) Shell.GiveStepToStaff(step); }
    [RelayCommand] private void SkipStep() { if (NextStep is { } step) Shell.SkipStep(step); }
    [RelayCommand] private void HideSteps() => Shell.HideSteps();
}

/// <summary>Run 602: one date of Home's "Coming up".</summary>
public sealed record AheadRow(string When, string Title, string Why, IRelayCommand Open);
