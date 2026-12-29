using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>Visual run V14: as on the campus, the picked building's card lies over an empty top corner of the picture on a wide page, the one away from that building, and under the picture on a narrow one.</summary>
public partial class BlockView : UserControl
{
    public BlockView() { InitializeComponent(); BlockStage.SizeChanged += (_, e) => Place(e.NewSize.Width); BlockPicture.PropertyChanged += (_, e) => { if (e.Property == BlockMap.PickedProperty) Place(BlockStage.Bounds.Width); }; }

    private void Place(double width)
    {
        bool over = width >= CampusView.CardOverMin;
        Grid.SetRow(BlockCard, over ? 0 : 1); BlockCard.Width = over ? 290 : double.NaN; BlockCard.Margin = over ? new Thickness(12, 12, 12, 0) : new Thickness(0, 10, 0, 0);
        BlockCard.HorizontalAlignment = !over ? HorizontalAlignment.Stretch : BlockPicture.Picked is BlockSpot.Practice or BlockSpot.Medical ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }
}
