using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TacticsView : UserControl
{
    /// <summary>Run 349: the matchups' drag format (a defender's slot).</summary>
    public const string DragFormat = "hardwood-matchup";

    public TacticsView()
    {
        InitializeComponent();
        // Run 349 (the mock-up's MATCHUPS, as run 344's Rotation): press a defender and drag him onto another to swap them.
        AddHandler(PointerPressedEvent, OnPress, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnMove, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => _press = null, Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(Avalonia.Input.DragDrop.DragOverEvent, OnDragOver);
        AddHandler(Avalonia.Input.DragDrop.DragLeaveEvent, (_, _) => Mark(null));
        AddHandler(Avalonia.Input.DragDrop.DropEvent, OnDrop);
    }

    private (Avalonia.Point at, MatchupPair pair)? _press;
    private bool _dragging;
    private Control? _marked;

    private static (Button slot, MatchupPair pair)? SlotOf(object? source)
    {
        for (var v = source as Avalonia.Visual; v != null; v = Avalonia.VisualTree.VisualExtensions.GetVisualParent(v))
            if (v is Button { Name: "DefenderSlot" } b && b.DataContext is MatchupPair p) return (b, p);
        return null;
    }

    private void OnPress(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || SlotOf(e.Source) is not { } t || !t.pair.Enabled) { _press = null; return; }
        _press = (e.GetPosition(this), t.pair);
    }

    private async void OnMove(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_press is not { } p || _dragging) return;
        var d = e.GetPosition(this) - p.at;
        if (Math.Abs(d.X) + Math.Abs(d.Y) < 6) return;
        _press = null;
        _dragging = true;
        try
        {
            var data = new Avalonia.Input.DataObject();
            data.Set(DragFormat, p.pair.You.Id);
            await Avalonia.Input.DragDrop.DoDragDrop(e, data, Avalonia.Input.DragDropEffects.Move);
        }
        finally { _dragging = false; Mark(null); }
    }

    private void OnDragOver(object? sender, Avalonia.Input.DragEventArgs e)
    {
        if (!e.Data.Contains(DragFormat)) return;
        var t = SlotOf(e.Source);
        e.DragEffects = t != null ? Avalonia.Input.DragDropEffects.Move : Avalonia.Input.DragDropEffects.None;
        Mark(t?.slot);
    }

    private void OnDrop(object? sender, Avalonia.Input.DragEventArgs e)
    {
        Mark(null);
        if (DataContext is TacticsViewModel vm && e.Data.Get(DragFormat) is int from && SlotOf(e.Source) is { } to) vm.SwapDefenders(from, to.pair.You.Id);
    }

    /// <summary>The slot a drag is over gets a gold edge (run 344's class).</summary>
    private void Mark(Control? c)
    {
        if (_marked == c) return;
        _marked?.Classes.Remove("dropTarget");
        _marked = c;
        _marked?.Classes.Add("dropTarget");
    }

    /// <summary>Run 308 review: a bench chip's picker closes on a pick, as the diagram's does.</summary>
    public void OnBenchRolePicked(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0 || e.RemovedItems.Count == 0) return;   // the first bind, not a pick
        foreach (var b in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this).OfType<Button>())
            if (b.Name == "BenchChip" && b.Flyout is { IsOpen: true } f) f.Hide();
    }

    /// <summary>Run 308 (T2): the role picker opened from the diagram, kept so tests can read it.</summary>
    public Flyout? RoleFlyout { get; private set; }

    /// <summary>Run 308 (T2, FM: click a player on the pitch to change his role): a starter's role picker beside his dot.
    /// The list is his squad-table row's choices, so a pick writes the tactic the same way.</summary>
    public void OnDiagramPlayerPressed(object? sender, int i)
    {
        if (DataContext is not TacticsViewModel vm || vm.StarterRow(i) is not { } row || sender is not PlayDiagram d) return;
        var list = new ListBox
        {
            ItemsSource = row.Choices, SelectedItem = row.Selected, MaxHeight = 320, MinWidth = 200,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RoleChoice>((c, _) => new TextBlock { Text = c?.Label ?? "", FontSize = 12 }),
        };
        var head = new TextBlock { Text = $"{row.Name} · {row.Pos}", FontWeight = Avalonia.Media.FontWeight.Bold, FontSize = 12, Margin = new Avalonia.Thickness(4, 0, 0, 4) };
        var flyout = new Flyout { Content = new StackPanel { Children = { head, list } }, Placement = PlacementMode.Pointer };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is RoleChoice c && c != row.Selected) { row.Selected = c; flyout.Hide(); }
        };
        RoleFlyout = flyout;
        flyout.ShowAt(d, true);
    }

    /// <summary>TX1 (run 329): pressing a lever's segment sets the lever to that step (only once its engine slice is live).</summary>
    public void OnSegmentPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is Border { DataContext: LeverSegment s }) s.Row.Pick(s.Step);
    }
}
