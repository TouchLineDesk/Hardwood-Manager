using Avalonia;
using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class WorldView : UserControl
{
    private bool? _side;

    public WorldView()
    {
        InitializeComponent();
        // The division cards sit East beside West when there's room, else stack (as on Standings).
        LeagueCards.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Arrange(LeagueCards.Bounds.Width); };
        DataContextChanged += (_, _) =>
        {
            if (_vm != null) _vm.PropertyChanged -= OnVmChanged;
            _vm = DataContext as ViewModels.WorldViewModel;
            if (_vm != null) _vm.PropertyChanged += OnVmChanged;
            ShowStage();
        };
    }

    private ViewModels.WorldViewModel? _vm;
    private void OnVmChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName == nameof(ViewModels.WorldViewModel.HasStages)) ShowStage(); }
    /// <summary>H663: a column isn't in the tree, so it can't bind its own visibility.</summary>
    private void ShowStage() => GamesGrid.Columns[^1].IsVisible = _vm?.HasStages != false;

    private void Arrange(double width)
    {
        bool side = width >= StandingsView.CardsSideBySideWidth;
        if (_side == side) return;
        _side = side;
        LeagueCards.ColumnDefinitions = side ? new ColumnDefinitions("*,*") : new ColumnDefinitions("*");
        LeagueCards.RowDefinitions = side ? new RowDefinitions("Auto") : new RowDefinitions("Auto,Auto");
        Grid.SetColumn(RightLeagueCards, side ? 1 : 0);
        Grid.SetRow(RightLeagueCards, side ? 0 : 1);
        LeftLeagueCards.Margin = side ? new Thickness(0, 0, 8, 0) : new Thickness(0);
    }
}
