using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class HomeView : UserControl
{
    /// <summary>Run 343: below this width NEEDS YOU and the headlines stack (1280 px at 130% with the assistant open).</summary>
    public const double TwoColumnWidth = 820;
    /// <summary>Run B6: below this the standings leave out games behind and the two scoring averages (they are on Standings), so the names have room.</summary>
    public const double StandingsWidth = 660;
    private bool? _twoColumns;

    public HomeView()
    {
        InitializeComponent();
        Panels.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) ArrangePanels(Panels.Bounds.Width); };
        StandingsPanel.SizeChanged += (_, e) => StandingsPanel.Classes.Set("tight", e.NewSize.Width < StandingsWidth);
    }

    private void ArrangePanels(double width)
    {
        bool two = width >= TwoColumnWidth;
        if (_twoColumns == two) return;
        _twoColumns = two;
        Panels.ColumnDefinitions = two ? new ColumnDefinitions("3*,2*") : new ColumnDefinitions("*");
        LeftColumn.Margin = two ? new Thickness(0, 0, 14, 0) : new Thickness(0, 0, 0, 14);
        Grid.SetRow(LatestPanel, two ? 0 : 1); Grid.SetColumn(LatestPanel, two ? 1 : 0);
    }
}
