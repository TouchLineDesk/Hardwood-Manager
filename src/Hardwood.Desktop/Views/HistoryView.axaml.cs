using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class HistoryView : UserControl
{
    /// <summary>The champions table fills its card, and scrolls sideways below this width (a fixed width, so every row's columns line up).</summary>
    public const double TableMin = 590;

    public HistoryView()
    {
        InitializeComponent();
        ChampionsScroll.SizeChanged += (_, e) => ChampionsTable.Width = System.Math.Max(TableMin, e.NewSize.Width);
    }
}
