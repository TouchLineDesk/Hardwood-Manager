using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class PreGameView : UserControl
{
    /// <summary>Run 353: below this width the plans go under the starting fives.</summary>
    public const double TwoColumnWidth = 940;
    private bool? _two;

    public PreGameView()
    {
        InitializeComponent();
        Panels.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Arrange(Panels.Bounds.Width); };
    }

    private void Arrange(double width)
    {
        bool two = width >= TwoColumnWidth;
        if (_two == two) return;
        _two = two;
        Panels.ColumnDefinitions = new ColumnDefinitions(two ? "3*,2*" : "*");
        FivesPanel.Margin = two ? new Thickness(0, 0, 14, 0) : new Thickness(0, 0, 0, 14);
        if (TileList.ItemsPanelRoot is Avalonia.Controls.Primitives.UniformGrid g) g.Columns = two ? 4 : 2;
        Grid.SetRow(PlansColumn, two ? 0 : 1); Grid.SetColumn(PlansColumn, two ? 1 : 0);
    }
}
