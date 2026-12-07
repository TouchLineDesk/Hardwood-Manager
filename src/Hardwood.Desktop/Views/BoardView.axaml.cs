using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class BoardView : UserControl
{
    /// <summary>Below this width the coach's attribute bars would shrink to slivers beside the club column.</summary>
    public const double SideBySideWidth = 860;
    private bool? _sideBySide;

    public BoardView()
    {
        InitializeComponent();
        Columns.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Arrange(Columns.Bounds.Width); };
        // Run 360: the drawn page's money column drops under the job column when narrow; its two buttons scroll to their panels.
        ToPrices.Click += (_, _) => ScrollTo(BusinessPanel);
        ToFacilities.Click += (_, _) => ScrollTo(FacilitiesPanel);
    }

    private void ScrollTo(Control panel)
    {
        if (Scroller.Content is Visual body && panel.TranslatePoint(new Point(0, 0), body) is { } p) Scroller.Offset = new Vector(0, p.Y);
    }

    private void Arrange(double width)
    {
        bool side = width >= SideBySideWidth;
        if (_sideBySide == side) return;
        _sideBySide = side;
        Columns.ColumnDefinitions = side ? new ColumnDefinitions("3*,2*") : new ColumnDefinitions("*");
        DrawnGrid.ColumnDefinitions = side ? new ColumnDefinitions("6*,5*") : new ColumnDefinitions("*");
        MoneySide.Margin = side ? new Thickness(14, 0, 0, 0) : new Thickness(0, 14, 0, 0);
        Grid.SetRow(MoneySide, side ? 0 : 1);
        Grid.SetColumn(MoneySide, side ? 1 : 0);
        ClubColumn.Margin = side ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 0, 12);
        Grid.SetRow(CoachColumn, side ? 0 : 1);
        Grid.SetColumn(CoachColumn, side ? 1 : 0);
    }
}
