using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class InboxView : UserControl
{
    /// <summary>H573 (run 438): below this width (1280 at 130% with the assistant open leaves about 580) the list and the
    /// reader stack: the list on top, full width, the reader under it. Side by side the list was about 230 px and cut words.</summary>
    public const double StackWidth = 760;
    /// <summary>The least height of the list and the reader, stacked: three messages, and a message's title with its first lines.</summary>
    public const double StackLeast = 290;
    private bool? _sideBySide;

    public InboxView()
    {
        InitializeComponent();
        InboxPanels.PropertyChanged += (_, e) =>
        {
            if (e.Property != BoundsProperty) return;
            ApplyStacking(InboxPanels.Bounds.Width);
            // B11: what stands over the two panels (it wraps on a narrow page) and the least of both.
            ListLeast();
        };
        InboxBody.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) ListLeast(); };
    }

    private void ListLeast() { if (InboxBody.IsVisible) PageFit.SetLeast(this, System.Math.Ceiling(InboxPanels.Bounds.Y) + (_sideBySide == false ? StackLeast : 0)); }
    /// <summary>Run 614: the choice takes the whole page, and has a least height of its own.</summary>
    internal void ChoiceLeast(double height) { if (!InboxBody.IsVisible) PageFit.SetLeast(this, height); }

    private void ApplyStacking(double width)
    {
        if (width <= 0) return;
        bool side = width >= StackWidth;
        if (_sideBySide == side) return;
        _sideBySide = side;
        InboxPanels.ColumnDefinitions = side ? new ColumnDefinitions("2*,3*") : new ColumnDefinitions("*");
        InboxPanels.RowDefinitions = side ? new RowDefinitions("*") : new RowDefinitions("2*,3*");
        ListPanel.Margin = side ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 0, 12);
        // H1068 (bug run B11): the headline goes under the title; between it and the buttons it was split into "hing / wait / ing" at 1100 px and 130%.
        Grid.SetRow(InboxHeadline, side ? 0 : 1); Grid.SetColumn(InboxHeadline, side ? 1 : 0); Grid.SetColumnSpan(InboxHeadline, side ? 1 : 3);
        InboxHeadline.Margin = side ? new Thickness(12, 0) : new Thickness(0, 4, 0, 0);
        Grid.SetColumn(ReaderPanel, side ? 1 : 0); Grid.SetRow(ReaderPanel, side ? 0 : 1);
    }
}
