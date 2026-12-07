using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>The pre-game studio show (#446). The page gives the picture the height it has, so the controls are on screen too.</summary>
public partial class StudioShowView : UserControl
{
    public StudioShowView()
    {
        InitializeComponent();
        Scroller.SizeChanged += (_, _) => Set.Room = Math.Max(330, Scroller.Bounds.Height - 2);
        // The button sits inside the show's controls, whose data is the reel: it takes its words and its command from the page.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not ViewModels.StudioShowViewModel vm) return;
            if (vm.CanTipOff) Margin = new Avalonia.Thickness(14, 8, 14, 8);   // a live page has no margin of its own
            GoButton.Content = vm.GoText; GoButton.Command = vm.TipOffCommand;
        };
    }
}
