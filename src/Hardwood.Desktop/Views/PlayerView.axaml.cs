using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class PlayerView : UserControl
{
    /// <summary>Run 367: below this width the tabs go under the card instead of beside it.</summary>
    public const double NarrowPage = 700;

    public PlayerView()
    {
        InitializeComponent();
        PlayerBody.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < NarrowPage;
            Grid.SetRowSpan(Card, narrow ? 1 : 2);
            Grid.SetColumn(PlayerPanes, narrow ? 0 : 1);
            Grid.SetColumnSpan(PlayerPanes, narrow ? 2 : 1);
            PlayerPanes.Margin = new(0, narrow ? 12 : 0, 0, 0);
        };
    }
}
