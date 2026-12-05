using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class RosterView : UserControl
{
    public RosterView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
            _vm = DataContext as RosterViewModel;
            if (_vm == null) return;
            _vm.PropertyChanged += OnVmChanged;
            ApplyColumns();
        };
    }

    private RosterViewModel? _vm;
    private void OnVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RosterViewModel.Columns) or nameof(RosterViewModel.ShowClassYear)) ApplyColumns();
    }

    /// <summary>Run 344: the view's columns, in the catalogue's order (columns aren't in the visual tree, so it's set here).
    /// The player's name always shows; the class year only for a college program.</summary>
    private void ApplyColumns()
    {
        if (_vm == null) return;
        var on = _vm.Columns.Append("name").ToHashSet();
        int i = 0;
        foreach (var c in RosterViewModel.Catalogue)
        {
            if (RosterGrid.Columns.FirstOrDefault(x => x.Header as string == c.Header) is not { } col) continue;
            col.IsVisible = on.Contains(c.Key) && (c.Key != "yr" || _vm.ShowClassYear);
            col.DisplayIndex = i++;
        }
    }

    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is RosterViewModel vm && vm.Selected != null) vm.Open(vm.Selected);
    }

    private void OnCloseSummary(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RosterViewModel vm) vm.CloseSummaryCommand.Execute(null);
    }

    // The collector card flips on a click (D58 B); a double-click opens his page.
    private void OnCardDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: PlayerRow row }) row.Open?.Execute(null);
    }
}
