using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TacticsView : UserControl
{
    public TacticsView() => InitializeComponent();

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
}
