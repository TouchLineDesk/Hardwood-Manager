using Avalonia;
using Avalonia.Media;
using Hardwood.Core.College;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V12: the campus on screen: <see cref="CampusPainter"/>'s picture (<see cref="PictureMap"/> keeps it).</summary>
public sealed class CampusMap : PictureMap
{
    public static readonly StyledProperty<CampusRead?> ReadProperty = AvaloniaProperty.Register<CampusMap, CampusRead?>(nameof(Read));
    public static readonly StyledProperty<CampusSpot?> PickedProperty = AvaloniaProperty.Register<CampusMap, CampusSpot?>(nameof(Picked), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public CampusRead? Read { get => GetValue(ReadProperty); set => SetValue(ReadProperty, value); }
    public CampusSpot? Picked { get => GetValue(PickedProperty); set => SetValue(PickedProperty, value); }
    static CampusMap() => AffectsRender<CampusMap>(ReadProperty, PickedProperty);

    /// <summary>The last error (tests).</summary>
    public static string? LastRenderError { get; private set; }
    public static void ForgetError() => LastRenderError = null;

    protected override object? Shown => Read;
    protected override int? PickedSpot { get => (int?)Picked; set => Picked = (CampusSpot?)value; }
    protected override void Draw(DrawingContext g) => CampusPainter.Paint(g, Read!, Night);
    protected override Point TopOf(int spot) => CampusPainter.BlockOf(Read!, (CampusSpot)spot).Top;
    protected override int? SpotAt(Point p) => (int?)CampusPainter.At(Read!, p);
    protected override string LogoStamp => Read!.Arena >= 4 ? CourtLogos.For(Read.Program).Stamp : "";
    protected override void Failed(Exception e) { LastRenderError = e.ToString(); Hardwood.Core.Diagnostics.Log.Caught("CampusMap", e); }
}
