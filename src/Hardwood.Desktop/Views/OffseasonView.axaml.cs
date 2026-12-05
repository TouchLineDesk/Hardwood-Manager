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
        // H290 (run 318): at 1280 px and 130% the summer's talks panel is about 300 wide. Its one-row terms (wage, Years and a
        // 112-wide Years box) left the wage box a sliver, with its buttons over the labels, and the 246-high card pushed the
        // terms below the fold. Narrower than TalksCompactBelow, the panel uses the compact talks (run 260's, #1316).
        TalkPanel.SizeChanged += (_, e) => FitTalks(e.NewSize.Width);
        DataContextChanged += (_, _) => FitTalks(TalkPanel.Bounds.Width);
    }

    /// <summary>H290 (run 318): below this width (DIPs) the summer's talks panel goes compact.</summary>
    public const double TalksCompactBelow = 400;

    private void FitTalks(double width)
    {
        if (DataContext is OffseasonViewModel vm && width > 0) vm.Talk.Compact = width < TalksCompactBelow;
    }

    /// <summary>Salary and Yrs show only when some player on the list has a contract (public for the tests).</summary>
    public static void ShowContractColumns(DataGrid grid)
    {
        bool any = grid.ItemsSource is IEnumerable<PlayerRow> rows && rows.Any(r => r.Player.Contract != null);
        foreach (var col in grid.Columns.Where(c => c.Header as string is "Salary" or "Yrs")) col.IsVisible = any;
    }

    /// <summary>Run 67: a card on Contracts up opens talks with him.</summary>
    private void OnExpiringClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: ExpiringRow row }) vm.PickExpiring(row);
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

    /// <summary>Run 67: a free agent's card opens talks with him.</summary>
    private void OnFreeAgentClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: FreeAgentRow row }) vm.PickFreeAgent(row);
    }

    /// <summary>Run 67: a graduate's card puts him top of your board.</summary>
    private void OnProspectClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is OffseasonViewModel vm && sender is Button { DataContext: ProspectRow row }) vm.PickProspect(row);
    }
}
