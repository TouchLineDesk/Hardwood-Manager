using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class RecruitingView : UserControl
{
    /// <summary>Run 599: the list's height under which it isn't worth scrolling, and its height when the man you picked is under it (about four names).</summary>
    private const double ListLeast = 360, ListStacked = 290;

    private RecruitingViewModel? _vm;

    public RecruitingView()
    {
        InitializeComponent();
        RecruitScroll.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitList(); };
        RecruitColumns.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitList(); };
        RecruitList.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) FitList(); };
        DataContextChanged += (_, _) => { if (this.IsAttachedToVisualTree()) Follow(DataContext as RecruitingViewModel); };
    }

    /// <summary>The man you picked is under the list, not beside it.</summary>
    public bool Stacked => RecruitColumns.Bounds.Width < RecruitColumns.StackBelow;

    /// <summary>Beside the picked man the list fills the window (with its filters over it); over him it is short.</summary>
    private void FitList()
    {
        double over = RecruitList.TranslatePoint(default, RecruitBoard)?.Y ?? 0;
        double height = Stacked ? ListStacked : Math.Max(ListLeast, Math.Floor(RecruitScroll.Bounds.Height - over - 24));
        if (RecruitList.MaxHeight != height) RecruitList.MaxHeight = height;
    }

    private void Follow(RecruitingViewModel? vm)
    {
        if (ReferenceEquals(vm, _vm)) return;
        if (_vm != null) { _vm.PropertyChanged -= OnChanged; _vm.PickOpened -= OnPicked; }
        _vm = vm;
        if (vm != null) { vm.PropertyChanged += OnChanged; vm.PickOpened += OnPicked; }
    }

    // The page's view model outlives its views: one that has left the window lets go of it.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Follow(DataContext as RecruitingViewModel); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Follow(null); }

    /// <summary>The man just picked comes into sight: his page from its top when it is under the list; beside it, as little as shows his name
    /// and the first row of buttons together.</summary>
    private void OnPicked() => Dispatcher.UIThread.Post(() =>
    {
        if (!IsEffectivelyVisible) return;   // the window holds each page twice, one of them hidden
        if (Stacked || RecruitButtons.ContainerFromIndex(0) is not { } first || first.TranslatePoint(new Point(0, first.Bounds.Height), RecruitDetail) is not { } row) RecruitDetail.BringIntoView();
        else RecruitDetail.BringIntoView(new Rect(0, 0, RecruitDetail.Bounds.Width, row.Y));
    }, DispatcherPriority.Loaded);

    /// <summary>Another list starts at its top.</summary>
    private void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RecruitingViewModel.View)) RecruitList.Offset = default;
    }
}
