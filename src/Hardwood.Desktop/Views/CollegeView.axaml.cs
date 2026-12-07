using Avalonia.Controls;
using Avalonia.Interactivity;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class CollegeView : UserControl
{
    /// <summary>Run 282: the recruit screen's school list needs this much before his profile column drops underneath.</summary>
    public const double RecruitLeftNeed = 520;
    /// <summary>Run 282: the avatar and his profile lines before the header's summary drops underneath.</summary>
    public const double RecruitProfileNeed = 400;

    /// <summary>Run 360: the region bracket's four columns, and the scenario rows, before their side column drops underneath.</summary>
    public const double RegionNeed = 620, MarchMovesNeed = 420, LadderNeed = 900;

    public CollegeView()
    {
        InitializeComponent();
        // Run 360: the March page's side columns drop under when the page is narrow (1280 px at 130%).
        var moves = Controls.Reflow.Watch(MarchMovesGrid, MarchMoves, MarchBubble, gap: 12, leftNeed: () => MarchMovesNeed);
        moves.Stacking += stacked => { Grid.SetColumnSpan(MarchMoves, stacked ? 2 : 1); MarchBubble.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch; };
        SeedLadder.SizeChanged += (_, e) => { if (SeedLadder.ItemsPanelRoot is Avalonia.Controls.Primitives.UniformGrid g) { g.Rows = 0; g.Columns = e.NewSize.Width < LadderNeed ? 8 : 16; } };
        RegionBracket.SizeChanged += (_, e) => RegionBracket.Classes.Set("narrow", e.NewSize.Width < RegionNeed - 20);
        var region = Controls.Reflow.Watch(RegionGrid, RegionBracket, RegionSide, gap: 12, leftNeed: () => RegionNeed);
        region.Stacking += stacked => { RegionSide.Width = stacked ? double.NaN : 290; RegionSide.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch; };
        // The recruiting panel drops under the board when the board needs the width (nothing scrolled out of view).
        Controls.Reflow.Watch(RecruitRowGrid, RecruitBoard, RecruitPanel, gap: 10, leftNeed: () => Controls.Reflow.TableWidth(RecruitGrid));
        // Run 282: the prospect panel became his own recruiting screen; its right column drops under the schools when narrow.
        // The header's interest and place drop under his profile when the page is narrow (130% at 1280).
        Controls.Reflow.Watch(RecruitHeaderGrid, RecruitProfile, RecruitSummary, gap: 12, leftNeed: () => RecruitProfileNeed);
        // Stacked, the actions come first (under the header's interest and place), then his schools.
        var recruit = Controls.Reflow.Watch(RecruitScreenGrid, RecruitLeft, RecruitRight, gap: 10, leftNeed: () => RecruitLeftNeed);
        recruit.Stacking += stacked =>
        {
            Grid.SetRow(RecruitRight, 0);
            Grid.SetRow(RecruitLeft, stacked ? 1 : 0);
            RecruitRight.Margin = stacked ? new Avalonia.Thickness(0) : new Avalonia.Thickness(10, 0, 0, 0);
            RecruitRight.Width = stacked ? double.NaN : 360;
            RecruitRight.HorizontalAlignment = stacked ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Left;
            RecruitLeft.Margin = stacked ? new Avalonia.Thickness(0, 8, 0, 0) : new Avalonia.Thickness(0);
        };
        // Run 282: a row in the full table opens his screen, as a card does.
        TrailGrid.CellPointerPressed += (_, e) =>
        {
            if (DataContext is CollegeViewModel vm && e.Row.DataContext is TrailRow row
                && e.PointerPressedEventArgs.GetCurrentPoint(null).Properties.IsLeftButtonPressed) vm.PickTrail(row);
        };
    }

    // Run 68: a star card press picks the prospect, as a row click in the table does.
    private void OnHighSchoolClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is CollegeViewModel vm && sender is Button { DataContext: HighSchoolRow row }) vm.PickHighSchool(row);
    }

    private void OnTrailClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is CollegeViewModel vm && sender is Button { DataContext: TrailRow row }) vm.PickTrail(row);
    }
}
