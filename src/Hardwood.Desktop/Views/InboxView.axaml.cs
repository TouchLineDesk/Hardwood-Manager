using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class InboxView : UserControl
{
    /// <summary>H573 (run 438): below this width (1280 at 130% with the assistant open leaves about 580) the list and the
    /// reader stack: the list on top, full width, the reader under it. Side by side the list was about 230 px and cut words.</summary>
    public const double StackWidth = 760;
    private bool? _sideBySide;

    public InboxView()
    {
        InitializeComponent();
        InboxPanels.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) ApplyStacking(InboxPanels.Bounds.Width); };
    }

    private void ApplyStacking(double width)
    {
        if (width <= 0) return;
        bool side = width >= StackWidth;
        if (_sideBySide == side) return;
        _sideBySide = side;
        InboxPanels.ColumnDefinitions = side ? new ColumnDefinitions("2*,3*") : new ColumnDefinitions("*");
        InboxPanels.RowDefinitions = side ? new RowDefinitions("*") : new RowDefinitions("2*,3*");
        ListPanel.Margin = side ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 0, 12);
        Grid.SetColumn(ReaderPanel, side ? 1 : 0); Grid.SetRow(ReaderPanel, side ? 0 : 1);
    }
}
