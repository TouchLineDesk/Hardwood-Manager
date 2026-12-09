using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Run 309 (Tactics overhaul T5, `claude/tactics-overhaul-design.md`): the live game speaks the Tactics rail's words. The
/// Tactics drawer is the rail's OFFENCE and DEFENCE boxes (club-colour header, the system or scheme, short words, one
/// "› Change" for that box's controls); the shouts sit under the same two headers; the active-shouts chip and the status
/// say what moved in the rail's words; the halftime read is two box lines. Presentation only.
/// </summary>
public sealed partial class LiveGameViewModel
{
    public Avalonia.Media.IBrush RailHeaderBrush => new Avalonia.Media.SolidColorBrush(ThemeService.AccentFor(Us));
    public Avalonia.Media.IBrush RailHeaderInk =>
        new Avalonia.Media.SolidColorBrush(ThemeService.ReadableOn(ThemeService.AccentFor(Us), Avalonia.Media.Colors.White));

    private static Avalonia.Media.IBrush RailText =>
        Avalonia.Application.Current is { } app && Avalonia.Controls.ResourceNodeExtensions.TryFindResource(app, "HwTextBrush", out var b) && b is Avalonia.Media.IBrush br
            ? br : new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#E6EAF0"));

    private static IReadOnlyList<TacticWord> Words(IEnumerable<RailWord> w)
    {
        var text = RailText;
        return w.Select(x => new TacticWord(x.Label, x.Value, x.Tip, text)).ToList();
    }

    /// <summary>The OFFENCE box: the system's name and the four words, as the Tactics page's rail shows them.</summary>
    public string LiveOffenceName => RailWords.Name(Us.Tactic.System);
    public string LiveDefenceName => RailWords.Name(Us.Tactic.Scheme);
    public IReadOnlyList<TacticWord> LiveOffenceWords => Words(RailWords.Offence(Us.Tactic, CollegeGameNow, PaceNormal));
    public IReadOnlyList<TacticWord> LiveDefenceWords => Words(RailWords.Defence(Us.Tactic, Us.Roster, CollegeGameNow));

    /// <summary>Which box's controls are open under it ("› Change"): one at a time, as on the Tactics page.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(LiveOffenceOpen), nameof(LiveDefenceOpen))]
    private string _liveEditor = "";
    public bool LiveOffenceOpen => LiveEditor == "Offence";
    public bool LiveDefenceOpen => LiveEditor == "Defence";
    [RelayCommand] private void EditLiveOffence() => LiveEditor = LiveEditor == "Offence" ? "" : "Offence";
    [RelayCommand] private void EditLiveDefence() => LiveEditor = LiveEditor == "Defence" ? "" : "Defence";

    /// <summary>The shouts under the rail's two headers (the same rows as <see cref="ShoutRows"/>).</summary>
    public IReadOnlyList<ShoutRow> OffenceShoutRows => ShoutRows.Where(r => RailWords.IsOffence(r.Info.Shout)).ToList();
    public IReadOnlyList<ShoutRow> DefenceShoutRows => ShoutRows.Where(r => !RailWords.IsOffence(r.Info.Shout)).ToList();

    /// <summary>Every lever, the system, the scheme or a shout moved: the boxes read again.</summary>
    private void NotifyRail()
    {
        // Run 309 review: the chip reads the levers as they are now, and the halftime read names your current plan.
        foreach (var n in new[] { nameof(LiveOffenceName), nameof(LiveDefenceName), nameof(LiveOffenceWords), nameof(LiveDefenceWords), nameof(ActiveShoutsLine) })
            OnPropertyChanged(n);
        BuildPlan();
        if (ReadSuggestion != null || ReadApplied) UpdateRead();
    }
}
