using Avalonia;
using Avalonia.Media;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V14: a pro club's block on screen: <see cref="BlockPainter"/>'s picture (<see cref="PictureMap"/> keeps it).</summary>
public sealed class BlockMap : PictureMap
{
    public static readonly StyledProperty<BlockRead?> ReadProperty = AvaloniaProperty.Register<BlockMap, BlockRead?>(nameof(Read));
    public static readonly StyledProperty<BlockSpot?> PickedProperty = AvaloniaProperty.Register<BlockMap, BlockSpot?>(nameof(Picked), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public BlockRead? Read { get => GetValue(ReadProperty); set => SetValue(ReadProperty, value); }
    public BlockSpot? Picked { get => GetValue(PickedProperty); set => SetValue(PickedProperty, value); }
    static BlockMap() => AffectsRender<BlockMap>(ReadProperty, PickedProperty);

    /// <summary>The last error (tests).</summary>
    public static string? LastRenderError { get; private set; }
    public static void ForgetError() => LastRenderError = null;

    protected override object? Shown => Read;
    protected override int? PickedSpot { get => (int?)Picked; set => Picked = (BlockSpot?)value; }
    protected override void Draw(DrawingContext g) => BlockPainter.Paint(g, Read!, Night);
    protected override Point TopOf(int spot) { var p = BlockPainter.BlockOf(Read!, (BlockSpot)spot).Top; return new(p.X, Math.Max(44, p.Y)); }
    protected override int? SpotAt(Point p) => (int?)BlockPainter.At(Read!, p);
    protected override string LogoStamp => CourtLogos.For(Read!.Club).Stamp;
    protected override void Failed(Exception e) { LastRenderError = e.ToString(); Hardwood.Core.Diagnostics.Log.Caught("BlockMap", e); }
}
