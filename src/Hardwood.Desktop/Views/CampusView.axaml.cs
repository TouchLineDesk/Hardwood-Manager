using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Hardwood.Desktop.Controls;

namespace Hardwood.Desktop.Views;

/// <summary>Visual run V12: on a wide page the picked building's card lies over an empty top corner of the picture, the one away from that building; on a narrow one (a small window, big text) it goes under the picture.</summary>
public partial class CampusView : UserControl
{
    public const double CardOverMin = 1000;
    public CampusView() { InitializeComponent(); CampusStage.SizeChanged += (_, e) => Place(e.NewSize.Width); CampusPicture.PropertyChanged += (_, e) => { if (e.Property == CampusMap.PickedProperty) Place(CampusStage.Bounds.Width); }; }

    private void Place(double width)
    {
        bool over = width >= CardOverMin;
        Grid.SetRow(CampusCard, over ? 0 : 1); CampusCard.Width = over ? 290 : double.NaN; CampusCard.Margin = over ? new Thickness(12, 12, 12, 0) : new Thickness(0, 10, 0, 0);
        CampusCard.HorizontalAlignment = !over ? HorizontalAlignment.Stretch : CampusPicture.Picked == CampusSpot.Practice ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }
}
