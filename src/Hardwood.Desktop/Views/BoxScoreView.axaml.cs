using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class BoxScoreView : UserControl
{
    /// <summary>Run 352: below this width the player table and the right column stack (the table needs about 820).</summary>
    public const double TwoColumnWidth = 1180;
    private bool? _twoColumns;

    public BoxScoreView()
    {
        InitializeComponent();
        Panels.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) ArrangePanels(Panels.Bounds.Width); };
    }

    private void ArrangePanels(double width)
    {
        bool two = width >= TwoColumnWidth;
        if (_twoColumns == two) return;
        _twoColumns = two;
        Panels.ColumnDefinitions = two ? new ColumnDefinitions("*,360") : new ColumnDefinitions("*");
        TablePanel.Margin = two ? new Thickness(0, 0, 14, 0) : new Thickness(0, 0, 0, 14);
        Grid.SetRow(SideColumn, two ? 0 : 1); Grid.SetColumn(SideColumn, two ? 1 : 0);
    }
}
