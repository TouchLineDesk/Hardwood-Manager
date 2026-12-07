using Avalonia.Controls;
using Avalonia.Interactivity;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

public partial class StaffView : UserControl
{
    public StaffView()
    {
        InitializeComponent();
        // Review (run 310): where the table is narrow (1280 at 130% with the sidebar), Age and Style step aside so the
        // ratings, "vs yours" and the ask stay in view without a sideways scroll.
        StaffMarketGrid.SizeChanged += (_, e) => Narrow(e.NewSize.Width);
        // Run 367: folded rows need no column heads.
        StaffTable.SizeChanged += (_, e) => StaffHeads.IsVisible = e.NewSize.Width - 26 >= Hardwood.Desktop.Controls.StaffColumns.NarrowBelow;
        // Run 367: the profile panel opens under the table, so bring it into view.
        StaffPick.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && StaffPick.IsVisible) Avalonia.Threading.Dispatcher.UIThread.Post(() => StaffPick.BringIntoView()); };
    }

    /// <summary>Run 310: the width below which Staff search drops its Age and Style columns.</summary>
    public const double NarrowTable = 900;

    private void Narrow(double width)
    {
        bool narrow = width < NarrowTable;
        foreach (var c in StaffMarketGrid.Columns)
            if (c.Header is "Age" or "Style") c.IsVisible = !narrow;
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
}
