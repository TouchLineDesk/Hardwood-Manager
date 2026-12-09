using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TacticsView : UserControl
{
    /// <summary>Run 377: under this width "what the plan adds up to" sits below the step instead of beside it.</summary>
    public const double SideBySide = 1000;

    public TacticsView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Arrange(e.NewSize.Width >= SideBySide);
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnStep;
            _vm = DataContext as TacticsViewModel;
            if (_vm != null) _vm.PropertyChanged += OnStep;
        };
        // The page outlives its view: a closed view lets go of it (and takes it up again if it is shown again).
        DetachedFromVisualTree += (_, _) => { if (_vm != null) _vm.PropertyChanged -= OnStep; };
        AttachedToVisualTree += (_, _) => { if (_vm != null) { _vm.PropertyChanged -= OnStep; _vm.PropertyChanged += OnStep; } };
    }

    private TacticsViewModel? _vm;

    /// <summary>Next is at the bottom of a step; the next one opens at its top, whichever scroller was moved.</summary>
    private void OnStep(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TacticsViewModel.SelectedTab)) return;
        foreach (var sv in PageScroller.GetSelfAndVisualAncestors().OfType<ScrollViewer>()) sv.Offset = default;
    }

    private bool _wide = true;
    private void Arrange(bool wide)
    {
        if (wide == _wide) return;
        _wide = wide;
        Body.ColumnDefinitions = new ColumnDefinitions(wide ? "*,300" : "*,0");
        Grid.SetColumn(LooksPanel, wide ? 1 : 0);
        Grid.SetRow(LooksPanel, wide ? 0 : 1);
        LooksPanel.Margin = wide ? new Avalonia.Thickness(10, 0, 0, 0) : new Avalonia.Thickness(0, 10, 0, 0);
    }
}
