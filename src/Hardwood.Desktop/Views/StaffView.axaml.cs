using Avalonia.Controls;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Views;

public partial class StaffView : UserControl
{
    public StaffView()
    {
        InitializeComponent();
        // Folded rows need no column heads (run 367's staff table; run 368's candidates and focus rows: the width inside their padding).
        StaffTable.SizeChanged += (_, e) => StaffHeads.IsVisible = e.NewSize.Width - 26 >= StaffColumns.NarrowBelow;
        Candidates.SizeChanged += (_, e) => CandidateHeads.IsVisible = e.NewSize.Width - 26 - 34 - 18 >= 518;
        FocusTable.SizeChanged += (_, e) => FocusHeads.IsVisible = e.NewSize.Width - 26 - 16 >= 820;
        // Run 367: the profile panel opens under the table, so bring it into view.
        StaffPick.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && StaffPick.IsVisible) Avalonia.Threading.Dispatcher.UIThread.Post(() => StaffPick.BringIntoView()); };
        // Run 368: a click on a name in Individual focus shows his panel, which sits under the whole roster.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not ViewModels.StaffViewModel vm) return;
            vm.FocusOpened = () => Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusPanel.BringIntoView());
            // H570: every pick, not only the first, scrolls the panel under the table into view (after layout).
            vm.PickOpened = () => Avalonia.Threading.Dispatcher.UIThread.Post(() => StaffPick.BringIntoView(), Avalonia.Threading.DispatcherPriority.Background);
        };
    }
}
