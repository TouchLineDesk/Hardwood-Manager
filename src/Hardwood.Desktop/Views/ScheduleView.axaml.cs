using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class ScheduleView : UserControl
{
    /// <summary>H812 (run 544): the least width the title and its record keep beside the tabs.</summary>
    public const double HeadNeed = 420;
    /// <summary>The height the results keep above the side panel: the page's head and two rows of games.</summary>
    public const double ResultsNeed = 430;
    public const double TilesLeast = 130;
    /// <summary>The least of the side panel, stacked. In a short window (1280 px at 130%) the results give way to it, not the page's edge (bug run B11).</summary>
    public const double SideLeast = 120;

    public ScheduleView()
    {
        InitializeComponent();
        var games = GameTable;
        // The Event column is for college careers only (DataGrid columns can't bind IsVisible).
        // With it, the top performer column gives up a little room so the table still fits at 1480 px with the assistant.
        var eventColumn = games.Columns.First(c => c.Header as string == "Event");
        var topColumn = games.Columns.First(c => c.Header as string == "Top performer");
        void Apply(ScheduleViewModel vm) { eventColumn.IsVisible = vm.ShowEvent; topColumn.MinWidth = vm.ShowEvent ? 232 : 250; }
        // Run 72: the tiles open on your next game (or the last one played), not the season's first.
        void Reveal(ScheduleViewModel vm)
        {
            if (vm.Selected is { } row && vm.ShowCards)
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    // The row after it first, so the picked tile isn't left half under the page's edge.
                    int i = vm.Games.IndexOf(row);
                    if (i >= 0 && i + 3 < vm.Games.Count) GameTiles.ScrollIntoView(i + 3);
                    GameTiles.ScrollIntoView(row);
                }, Avalonia.Threading.DispatcherPriority.Background);
        }
        ScheduleViewModel? watched = null;
        void OnVmChanged(object? s, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (s is not ScheduleViewModel vm) return;
            if (e.PropertyName == nameof(ScheduleViewModel.ShowEvent)) Apply(vm);
            // Not on Selected (code review): a click or arrow key picks a tile already in view, and scrolling then would move
            // the list between the two presses of a double-click.
            if (e.PropertyName == nameof(ScheduleViewModel.GameView)) Reveal(vm);
        }
        void OnRefreshed() { if (watched != null) Reveal(watched); }
        DataContextChanged += (_, _) =>
        {
            if (watched != null) { watched.PropertyChanged -= OnVmChanged; watched.Refreshed -= OnRefreshed; }
            watched = DataContext as ScheduleViewModel;
            if (watched == null) return;
            Apply(watched);
            watched.PropertyChanged += OnVmChanged;
            watched.Refreshed += OnRefreshed;
            Reveal(watched);
        };
        // The tiles exist only once the list is laid out: reveal again then (the first visit, and back from a box score).
        GameTiles.Loaded += (_, _) => { if (DataContext is ScheduleViewModel vm) Reveal(vm); };
        // The season's line reads on one or two lines, or the tabs and the button go under it.
        Controls.Reflow.Watch(Head, HeadText, HeadTools, leftNeed: () => HeadNeed);
        // Tiles need room for two side by side; the table for every column.
        var reflow = Controls.Reflow.Watch(Page, Results, SideScroll,
            leftNeed: () => DataContext is ScheduleViewModel { ShowCards: true } ? 2 * (204 + 14) + 20 : Controls.Reflow.TableWidth(games));
        // Stacked: the side panel spans the page and its score list stays short so the results keep the room.
        void FitSide(bool stacked) =>
            SideScroll.MaxHeight = stacked && Page.Bounds.Height > 0 ? Math.Max(SideLeast, Page.Bounds.Height - ResultsNeed - 8) : double.PositiveInfinity;
        // H812 (run 550): under the results the two halves of the head-to-head share the page's width, however narrow.
        void FitRival(bool stacked) =>
            RivalLeft.Width = RivalRight.Width = stacked && Page.Bounds.Width > 0 ? Math.Clamp(Math.Floor((Page.Bounds.Width - 48) / 2), 150, 274) : 274;
        // B11: what stands over the games (it wraps on a narrow page), a row of tiles and the side panel.
        GamesPanel.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) PageFit.SetLeast(this, reflow.Stacked ? System.Math.Ceiling(GamesPanel.Bounds.Y) + TilesLeast + SideLeast + 16 : 0); };
        void FitResults(bool stacked) => Page.RowDefinitions[0].MinHeight = stacked ? Math.Clamp(Page.Bounds.Height - SideLeast - 8, 0, ResultsNeed) : 0;
        Page.SizeChanged += (_, _) => { FitResults(reflow.Stacked); FitSide(reflow.Stacked); FitRival(reflow.Stacked); };
        reflow.Stacking += stacked =>
        {
            Side.Width = stacked ? double.NaN : 300;
            Scores.MaxHeight = stacked ? 130 : 300; WatchScroll.MaxHeight = stacked ? 130 : 236;
            // Run 72: in the playoffs the series list stays short too, and the results keep their height
            // (the series cards had squeezed the table to nothing).
            SeriesList.MaxHeight = stacked ? 170 : 440;
            FitResults(stacked);
            // Run 387: stacked, the side panel keeps its own height but never runs past the page's bottom: it scrolls in
            // what the results leave (an unbounded Auto row cut the league's scores off at 120-130%).
            FitSide(stacked);
            FitRival(stacked);
        };
    }

    private void OnFilterClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is ScheduleViewModel vm && sender is Button { Tag: string name }) vm.SetFilter(name);
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is ScheduleViewModel vm && vm.Selected != null) vm.OpenBox(vm.Selected);
    }
}
