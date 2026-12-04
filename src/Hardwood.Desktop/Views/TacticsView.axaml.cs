using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TacticsView : UserControl
{
    public TacticsView() => InitializeComponent();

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
