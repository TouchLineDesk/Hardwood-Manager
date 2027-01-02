using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class TransactionsView : UserControl
{
    /// <summary>Below this the finder's last column ("Fits you?") goes under the row (H1050); below the narrow one the table scrolls sideways.</summary>
    public const double TableMinWidth = 780, NarrowMinWidth = 630;
    private TransactionsViewModel? _vm;

    public TransactionsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch(DataContext as TransactionsViewModel);
        DetachedFromVisualTree += (_, _) => Watch(null);
        // Star columns inside a sideways ScrollViewer are sized by their text: the table needs a width.
        FinderWide.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < TableMinWidth;
            FinderTable.Classes.Set("narrow", narrow);
            FinderTable.Width = Math.Max(narrow ? NarrowMinWidth : TableMinWidth, e.NewSize.Width);
        };
        AttachedToVisualTree += (_, _) =>
        {
            Watch(DataContext as TransactionsViewModel);
            _page = this.FindAncestorOfType<ScrollViewer>();   // the window's own scroller: the page itself is never lower than 760
            if (_page == null) return;
            _page.SizeChanged += OnPageSize; FoldForHeight();
        };
        DetachedFromVisualTree += (_, _) => { if (_page != null) _page.SizeChanged -= OnPageSize; _page = null; };
    }

    private void Watch(TransactionsViewModel? vm)
    {
        if (_vm != null) { _vm.PickedByYou -= ShowDesk; _vm.SaleOpened -= ShowSale; }
        _vm = vm;
        if (_vm != null) { _vm.PickedByYou += ShowDesk; _vm.SaleOpened += ShowSale; ShowSale(); }
    }

    /// <summary>K78 (run 612): sent here from a player's page: the "open to offers" card comes into view, below the bids on a narrow page.</summary>
    private void ShowSale()
    {
        if (_vm is not { SaleAsked: true } vm) return;
        vm.SaleAsked = false;
        Dispatcher.UIThread.Post(() => SaleCard.BringIntoView(), DispatcherPriority.Background);
    }

    /// <summary>H917 (run B2): below this height (in the page's own units: 1280x800 at 130% text is about 560) the conditions start folded.</summary>
    public const double FoldBelow = 640;
    private bool? _folded;
    private ScrollViewer? _page;

    private void OnPageSize(object? sender, SizeChangedEventArgs e) => FoldForHeight();
    private void FoldForHeight() { if (_folded == null && _page is { Bounds.Height: > 0 } p) Fold(p.Bounds.Height < FoldBelow); }

    /// <summary>The conditions' rows are folded away. They stay on: the count above the list says how many.</summary>
    public bool ConditionsFolded => !ConditionRows.IsVisible;

    private void Fold(bool folded)
    {
        ConditionRows.IsVisible = !folded;
        FoldButton.Content = folded ? "Show conditions" : "Hide conditions";
    }

    private void OnFold(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Fold((_folded = !ConditionsFolded) == true);

    /// <summary>The deal desk sits under the list on a narrow page.</summary>
    public bool DeskUnderList => Avalonia.VisualExtensions.TranslatePoint(DeskPanel, default, FindSplit) is { Y: > 1 };

    /// <summary>On a narrow page a pick brings the desk into sight (beside the list it already is).</summary>
    private void ShowDesk() => Dispatcher.UIThread.Post(() => { if (DeskPanel.IsEffectivelyVisible && DeskUnderList) DeskPanel.BringIntoView(); }, DispatcherPriority.Loaded);

    /// <summary>A choice in a menu closes it.</summary>
    private void OnMenuPicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        foreach (var b in this.GetVisualDescendants().OfType<Button>()) if (b.Flyout is { IsOpen: true } menu)
        {
            menu.Hide();
            if (b == AddButton) { _folded = false; Fold(false); }   // a condition he adds is one he wants to see
        }
    }
}
