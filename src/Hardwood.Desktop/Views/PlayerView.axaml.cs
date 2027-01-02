using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class PlayerView : UserControl
{
    /// <summary>Run 367: below this width the tabs go under the card instead of beside it.</summary>
    public const double NarrowPage = 700;

    public PlayerView()
    {
        InitializeComponent();
        // Run 613: the Fitness tile opens the Injury risk tab, which is under the fold on a small window.
        RiskPane.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && RiskPane.IsVisible) Avalonia.Threading.Dispatcher.UIThread.Post(() => RiskPane.BringIntoView(), Avalonia.Threading.DispatcherPriority.Background); };
        PlayerBody.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < NarrowPage;
            Grid.SetRowSpan(Card, narrow ? 1 : 2);
            Grid.SetColumn(PlayerPanes, narrow ? 0 : 1);
            Grid.SetColumnSpan(PlayerPanes, narrow ? 2 : 1);
            PlayerPanes.Margin = new(0, narrow ? 12 : 0, 0, 0);
            // Run 612: three buttons beside his name left it about 70 px at 130% text: they go under it.
            Grid.SetRow(HeadButtons, narrow ? 1 : 0); Grid.SetColumn(HeadButtons, narrow ? 0 : 2); Grid.SetColumnSpan(HeadButtons, narrow ? 3 : 1);
            HeadButtons.Margin = narrow ? new(0, 10, 0, 0) : new(10, 0, 0, 0);
        };
    }
}
