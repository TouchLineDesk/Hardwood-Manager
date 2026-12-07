using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 364: your bid (the marker) against your scouts' fee range (shaded). All three are 0-1 along the bar.</summary>
public sealed class BidRangeBar : Control
{
    public static readonly StyledProperty<double> LowProperty = AvaloniaProperty.Register<BidRangeBar, double>(nameof(Low));
    public static readonly StyledProperty<double> HighProperty = AvaloniaProperty.Register<BidRangeBar, double>(nameof(High));
    public static readonly StyledProperty<double> MarkProperty = AvaloniaProperty.Register<BidRangeBar, double>(nameof(Mark));
    public static readonly StyledProperty<IBrush?> MarkBrushProperty = AvaloniaProperty.Register<BidRangeBar, IBrush?>(nameof(MarkBrush));
    public double Low { get => GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public double High { get => GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public double Mark { get => GetValue(MarkProperty); set => SetValue(MarkProperty, value); }
    public IBrush? MarkBrush { get => GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }
    static BidRangeBar() => AffectsRender<BidRangeBar>(LowProperty, HighProperty, MarkProperty, MarkBrushProperty);

    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.Parse("#262C38")), Range = new ImmutableSolidColorBrush(Color.Parse("#4A5670"));

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        ctx.DrawRectangle(Track, null, new Rect(0, 3, w, h - 6), 4, 4);
        double a = Math.Clamp(Low, 0, 1) * w, b = Math.Clamp(High, 0, 1) * w;
        ctx.DrawRectangle(Range, null, new Rect(a, 3, Math.Max(4, b - a), h - 6), 4, 4);
        ctx.DrawRectangle(MarkBrush, null, new Rect(Math.Clamp(Mark * w - 1.5, 0, Math.Max(0, w - 3)), 0, 3, h), 1.5, 1.5);
    }
}
