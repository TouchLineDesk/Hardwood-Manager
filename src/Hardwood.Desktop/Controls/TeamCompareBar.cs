using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 301 (Danny's `danny-staff-replicate-fm-dec2`): one bar of FM's Team Comparison chart. Your rating fills the bar
/// (out of <see cref="Maximum"/>); a yellow tick marks the league's highest and a purple tick its lowest. A negative
/// <see cref="High"/> or <see cref="Low"/> draws no tick (a league with no staff to compare against).
/// </summary>
public sealed class TeamCompareBar : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<TeamCompareBar, double>(nameof(Value));
    public static readonly StyledProperty<double> HighProperty = AvaloniaProperty.Register<TeamCompareBar, double>(nameof(High), -1);
    public static readonly StyledProperty<double> LowProperty = AvaloniaProperty.Register<TeamCompareBar, double>(nameof(Low), -1);
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<TeamCompareBar, double>(nameof(Maximum), 20);
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<TeamCompareBar, IBrush?>(nameof(Fill));

    /// <summary>FM's colours: yellow for the league's highest, purple for its lowest.</summary>
    public static readonly IBrush HighBrush = new SolidColorBrush(Color.Parse("#F2C94C"));
    public static readonly IBrush LowBrush = new SolidColorBrush(Color.Parse("#A371F7"));
    private static readonly IBrush Track = new SolidColorBrush(Color.Parse("#2A3340"));

    static TeamCompareBar() => AffectsRender<TeamCompareBar>(ValueProperty, HighProperty, LowProperty, MaximumProperty, FillProperty);

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double High { get => GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public double Low { get => GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    /// <summary>Where a tick for <paramref name="v"/> sits on a bar <paramref name="w"/> wide (public for the tests).</summary>
    public static double TickX(double v, double max, double w) => w * RatingBar.Share(v, max);

    protected override Size MeasureOverride(Size availableSize) => new(double.IsInfinity(availableSize.Width) ? 120 : availableSize.Width, 16);

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 4 || h <= 0) return;   // review: Math.Clamp below needs room for a tick
        double barH = Math.Min(10, h - 4), y = (h - barH) / 2;
        context.DrawRectangle(Track, null, new Rect(0, y, w, barH), 2, 2);
        double fill = TickX(Value, Maximum, w);
        if (fill > 0) context.DrawRectangle(Fill ?? Brushes.SteelBlue, null, new Rect(0, y, Math.Max(fill, 2), barH), 2, 2);
        void Tick(double v, IBrush b)
        {
            if (v < 0) return;
            double x = Math.Clamp(TickX(v, Maximum, w), 1.5, w - 1.5);
            context.DrawRectangle(b, null, new Rect(x - 1.5, 0, 3, h));
        }
        Tick(Low, LowBrush);
        Tick(High, HighBrush);
    }
}
