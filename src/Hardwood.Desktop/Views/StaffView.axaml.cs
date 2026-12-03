using Avalonia.Controls;
using Avalonia.Interactivity;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class StaffView : UserControl
{
    public StaffView() => InitializeComponent();

    /// <summary>Run 66: a card on Your staff picks him (for Extend or Release).</summary>
    private void OnOursClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StaffViewModel vm && sender is Button { DataContext: StaffRow row }) vm.PickOurs(row);
    }

    /// <summary>Staff F2 (run 310): the star in a Staff search row adds him to the shortlist or takes him off.</summary>
    private void OnStarClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StaffViewModel vm && sender is Button { DataContext: StaffRow row }) { vm.ToggleShortlist(row); e.Handled = true; }
    }

    /// <summary>Run 66: a role chip on the staff market.</summary>
    private void OnRoleClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StaffViewModel vm && sender is Button { Tag: string role }) vm.SetRole(role);
    }

    /// <summary>Run 66: a vacant role's "Find one" shows the market for that role.</summary>
    private void OnFindClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is StaffViewModel vm && sender is Button { DataContext: VacantRole v }) vm.FindFor(v.Role);
    }
}
