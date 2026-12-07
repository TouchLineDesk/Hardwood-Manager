using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TransactionsView : UserControl
{
    /// <summary>The finder's table scrolls sideways below this.</summary>
    public const double TableMinWidth = 780;
    private TransactionsViewModel? _vm;

    public TransactionsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch(DataContext as TransactionsViewModel);
        DetachedFromVisualTree += (_, _) => Watch(null);
        // Star columns inside a sideways ScrollViewer are sized by their text: the table needs a width.
        FinderWide.SizeChanged += (_, e) => FinderTable.Width = Math.Max(TableMinWidth, e.NewSize.Width);
        AttachedToVisualTree += (_, _) => Watch(DataContext as TransactionsViewModel);
    }

    private void Watch(TransactionsViewModel? vm)
    {
        if (_vm != null) _vm.PickedByYou -= ShowDesk;
        _vm = vm;
        if (_vm != null) _vm.PickedByYou += ShowDesk;
    }

    /// <summary>The deal desk sits under the list on a narrow page.</summary>
    public bool DeskUnderList => Avalonia.VisualExtensions.TranslatePoint(DeskPanel, default, FindSplit) is { Y: > 1 };

    /// <summary>On a narrow page a pick brings the desk into sight (beside the list it already is).</summary>
    private void ShowDesk() => Dispatcher.UIThread.Post(() => { if (DeskPanel.IsEffectivelyVisible && DeskUnderList) DeskPanel.BringIntoView(); }, DispatcherPriority.Loaded);

    /// <summary>A choice in a menu closes it.</summary>
    private void OnMenuPicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        foreach (var b in this.GetVisualDescendants().OfType<Button>()) if (b.Flyout is { IsOpen: true } menu) menu.Hide();
    }
}
