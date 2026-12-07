using Avalonia.Controls;
using Avalonia.Interactivity;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class OffseasonView : UserControl
{
    public OffseasonView()
    {
        InitializeComponent();
        // H93 (run 106): a college roster has no contracts, so its Salary and Yrs columns were all "-". Hide them then.
        if (SummerRosterGrid.ItemsSource is System.Collections.Specialized.INotifyCollectionChanged live)
            live.CollectionChanged += (_, _) => ShowContractColumns(SummerRosterGrid);
        SummerRosterGrid.PropertyChanged += (_, e) =>
        {
            if (e.Property != DataGrid.ItemsSourceProperty) return;
            if (SummerRosterGrid.ItemsSource is System.Collections.Specialized.INotifyCollectionChanged l) l.CollectionChanged += (_, _) => ShowContractColumns(SummerRosterGrid);
            ShowContractColumns(SummerRosterGrid);
        };
        // Run 365: on a narrow page the deal sits under the list, so opening one brings it into view.
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.DealOpened -= ShowDeal;
            _vm = DataContext as OffseasonViewModel;
            if (_vm != null) _vm.DealOpened += ShowDeal;
        };
    }

    private OffseasonViewModel? _vm;
    private void ShowDeal() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (DealSplit.Bounds.Width < DealSplit.StackBelow) TalkPanel.BringIntoView(); });

    /// <summary>Salary and Yrs show only when some player on the list has a contract (public for the tests).</summary>
    public static void ShowContractColumns(DataGrid grid)
    {
        bool any = grid.ItemsSource is IEnumerable<PlayerRow> rows && rows.Any(r => r.Player.Contract != null);
        foreach (var col in grid.Columns.Where(c => c.Header as string is "Salary" or "Yrs")) col.IsVisible = any;
    }

    // H323 (run 341): the summer stop's three choices for one open deal.
    private void OnStopReSign(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: SummerStopRow row }) vm.StopReSignCommand.Execute(row);
    }

    private void OnStopNegotiate(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: SummerStopRow row }) vm.StopNegotiateCommand.Execute(row);
    }

    private void OnStopLetGo(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: SummerStopRow row }) vm.StopLetGoCommand.Execute(row);
    }

    /// <summary>A press on the board opens his scouting report.</summary>
    private void OnProspectClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: ProspectRow row }) vm.PickProspect(row);
    }
}
