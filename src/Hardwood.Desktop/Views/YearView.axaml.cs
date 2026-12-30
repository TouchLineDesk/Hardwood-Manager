using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class YearView : UserControl
{
    public YearView() => InitializeComponent();

    /// <summary>Run 346: the timeline fills its panel (less the lane labels and the padding). When the window is too narrow
    /// for the whole year, the panel scrolls sideways and opens with today in view.</summary>
    private void OnTimelineSize(object? sender, SizeChangedEventArgs e)
    {
        if (DataContext is not YearViewModel vm || e.NewSize.Width <= 0) return;
        vm.FitTo(e.NewSize.Width - 24 - 110 - 4);
        Dispatcher.UIThread.Post(() =>
        {
            if (this.FindControl<ScrollViewer>("YearTimelineScroll") is not { } sv) return;
            double room = sv.Viewport.Width, extent = sv.Extent.Width;
            if (extent <= room + 1) { sv.Offset = new Vector(0, sv.Offset.Y); return; }
            double x = vm.OpensAt(vm.TodayX - room / 2, vm.TodayX - room + 40, extent - room);
            sv.Offset = new Vector(Math.Clamp(x, 0, extent - room), sv.Offset.Y);
        }, DispatcherPriority.Background);
    }
}
