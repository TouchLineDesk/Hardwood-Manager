using Avalonia.Controls;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Views;

public partial class InternationalView : UserControl
{
    public InternationalView()
    {
        InitializeComponent();
        // A table inside a sideways ScrollViewer needs a width.
        PickWide.SizeChanged += (_, e) => PickTable.Width = Math.Max(PickColumns.MinTable, e.NewSize.Width);
        // The list takes the height the tiles, filters and buttons leave, so Confirm stays in sight.
        PickScroll.SizeChanged += (_, _) => FitList();
        PickTop.SizeChanged += (_, _) => FitList();
        PickBar.SizeChanged += (_, _) => FitList();
    }

    private void FitList() => PickList.Height = Math.Max(260, Math.Floor(PickScroll.Bounds.Height - PickTop.Bounds.Height - PickBar.Bounds.Height - 104));
}
