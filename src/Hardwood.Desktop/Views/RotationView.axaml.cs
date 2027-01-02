using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class RotationView : UserControl
{
    /// <summary>Run 344: the drag's data format (a court spot or a bench player).</summary>
    public const string DragFormat = "hardwood-rotation";

    public RotationView()
    {
        InitializeComponent();
        // Run 613: a national side has no injury risk to show; a switch of side makes a new page.
        DataContextChanged += (_, _) => { if (DataContext is RotationViewModel vm) foreach (var c in RotationTable.Columns) if (Equals(c.Header, "Injury risk")) c.IsVisible = !vm.ForNation; };
        // Run 73: the court needs its full width beside the minutes; narrower, the minutes go underneath.
        var reflow = Controls.Reflow.Watch(DepthGrid, CourtColumn, MinutesPanel, gap: 14, leftNeed: () => RotationViewModel.CourtPanelWidth);
        // Side by side the court keeps its natural width; stacked it takes the page's width (and scrolls if that is narrower).
        // The second column closes when stacked, or the minutes panel spanning both would size it and squeeze the court.
        reflow.Stacking += stacked =>
        {
            DepthGrid.ColumnDefinitions[0].Width = stacked ? GridLength.Star : GridLength.Auto;
            DepthGrid.ColumnDefinitions[1].Width = stacked ? new GridLength(0) : GridLength.Auto;
        };
        // Run 344 (Danny: "i love that i can drag and drop"): press on a spot or a bench player and drag it onto another.
        // The buttons handle the press themselves, so the page listens to handled events too.
        AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnMove, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => _press = null, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, e) => Mark(null));
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private (Point at, object item)? _press;
    private bool _dragging;
    private Control? _marked;

    /// <summary>The drop target (a court spot's or a bench chip's button) under <paramref name="source"/>, and what it holds.</summary>
    private static (Control button, object item)? TargetOf(object? source)
    {
        for (var v = source as Visual; v != null; v = v.GetVisualParent())
            if (v is Button { Tag: "drop" } b && b.DataContext is { } dc && (dc is StarterSlot || dc is RotationRow)) return (b, dc);
        return null;
    }

    private void OnPress(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || TargetOf(e.Source) is not { } t) { _press = null; return; }
        _press = (e.GetPosition(this), t.item);
    }

    private async void OnMove(object? sender, PointerEventArgs e)
    {
        if (_press is not { } p || _dragging) return;
        var d = e.GetPosition(this) - p.at;
        if (Math.Abs(d.X) + Math.Abs(d.Y) < 6) return;
        _press = null;
        _dragging = true;
        try
        {
            var data = new DataObject();
            data.Set(DragFormat, p.item);
            await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);
        }
        finally { _dragging = false; Mark(null); }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var t = TargetOf(e.Source);
        e.DragEffects = t != null && e.Data.Contains(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;
        Mark(t?.button);
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        Mark(null);
        if (DataContext is RotationViewModel vm && e.Data.Get(DragFormat) is { } from && TargetOf(e.Source) is { } to) vm.Move(from, to.item);
    }

    /// <summary>The spot or chip a drag is over gets a gold edge.</summary>
    private void Mark(Control? c)
    {
        if (_marked == c) return;
        _marked?.Classes.Remove("dropTarget");
        _marked = c;
        _marked?.Classes.Add("dropTarget");
    }

    // Run 73: the depth chart. A starter's card picks his spot; a bench chip starts that player there.
    private void OnSlotClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RotationViewModel vm && (sender as Control)?.DataContext is StarterSlot slot) vm.PickSlot(slot);
    }

    private void OnBenchClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RotationViewModel vm || (sender as Control)?.DataContext is not RotationRow row) return;
        // Run 344: click one, then the other. With a spot picked the bench player goes there; with nothing picked he starts at his position.
        vm.SwapIn(row);
    }
}
