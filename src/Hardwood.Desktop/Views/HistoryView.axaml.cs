using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class HistoryView : UserControl
{
    /// <summary>The champions table fills its card, and scrolls sideways below this width (a fixed width, so every row's columns line up).</summary>
    public const double TableMin = 592;

    public HistoryView()
    {
        InitializeComponent();
        ChampionsScroll.SizeChanged += (_, e) => // 187 is the fixed part of a row: the rest splits into three whole columns, so no text re-wraps on a fraction.
            ChampionsTable.Width = 187 + 3 * System.Math.Floor((System.Math.Max(TableMin, e.NewSize.Width) - 187) / 3);
    }
}
