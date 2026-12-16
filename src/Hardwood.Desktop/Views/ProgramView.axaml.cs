using Avalonia.Controls;

namespace Hardwood.Desktop.Views;

public partial class ProgramView : UserControl
{
    /// <summary>H600 (run 456): below this width beside the approval card the tiles would stack one to a row, leaving a tall
    /// empty column under the gauge at big text; they move under it instead, full width.</summary>
    public const double TilesBesideMin = 2 * 150 + 20;

    public ProgramView()
    {
        InitializeComponent();
        ProgramTiles.SizeChanged += (_, e) => Place(e.NewSize.Width);
    }

    private void Place(double width)
    {
        double beside = width - 280;   // the approval card is 270 wide plus its margin
        bool under = beside < TilesBesideMin;
        Grid.SetRow(ProgramTileList, under ? 1 : 0);
        Grid.SetColumn(ProgramTileList, under ? 0 : 1);
        Grid.SetColumnSpan(ProgramTileList, under ? 2 : 1);
    }
}
