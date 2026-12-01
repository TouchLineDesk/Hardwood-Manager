using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>Run 278: the coach's Profile page. Two columns when wide; the side column drops below at big text sizes, as the
/// Board page does, so the attribute bars keep their length.</summary>
public partial class ProfileView : UserControl
{
    private bool? _sideBySide;

    public ProfileView()
    {
        InitializeComponent();
        Columns.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Arrange(Columns.Bounds.Width); };
    }

    private void Arrange(double width)
    {
        bool side = width >= BoardView.SideBySideWidth;
        if (_sideBySide == side) return;
        _sideBySide = side;
        Columns.ColumnDefinitions = side ? new ColumnDefinitions("3*,2*") : new ColumnDefinitions("*");
        RecordColumn.Margin = side ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 0, 12);
        Grid.SetRow(SideColumn, side ? 0 : 1);
        Grid.SetColumn(SideColumn, side ? 1 : 0);
    }
}
