using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 360: a part of a <see cref="SplitBar"/>, by its share of the whole.</summary>
public sealed record BarPart(double Value, Color Color);

/// <summary>Run 360: a line across a <see cref="SplitBar"/> at a point of its scale (dashed for "heading to").</summary>
public sealed record BarLine(double At, Color Color, double Width = 3, bool Dashed = false);

/// <summary>Run 360 (the Board mock-up): one rounded bar in coloured parts on a 0–<see cref="Maximum"/> scale, with lines across it.
/// The legend beside it says what each part is.</summary>
public sealed class SplitBar : Control
{
    public static readonly StyledProperty<IReadOnlyList<BarPart>?> PartsProperty = AvaloniaProperty.Register<SplitBar, IReadOnlyList<BarPart>?>(nameof(Parts));
    public static readonly StyledProperty<IReadOnlyList<BarLine>?> LinesProperty = AvaloniaProperty.Register<SplitBar, IReadOnlyList<BarLine>?>(nameof(Lines));
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<SplitBar, double>(nameof(Maximum), 100);
    public static readonly StyledProperty<double> ThicknessProperty = AvaloniaProperty.Register<SplitBar, double>(nameof(Thickness), 14);
    public IReadOnlyList<BarPart>? Parts { get => GetValue(PartsProperty); set => SetValue(PartsProperty, value); }
    public IReadOnlyList<BarLine>? Lines { get => GetValue(LinesProperty); set => SetValue(LinesProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    static SplitBar() => AffectsRender<SplitBar>(PartsProperty, LinesProperty, MaximumProperty, ThicknessProperty);

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height, t = Math.Min(Thickness, h), max = Math.Max(1e-9, Maximum);
        if (w <= 0) return;
        var bar = new Rect(0, (h - t) / 2, w, t);
        using (ctx.PushClip(new RoundedRect(bar, Math.Min(7, t / 2))))
        {
            ctx.FillRectangle(new SolidColorBrush(Color.Parse("#262C38")), bar);
            double x = 0;
            foreach (var p in Parts ?? Array.Empty<BarPart>())
            {
                double pw = Math.Clamp(p.Value / max, 0, 1) * w;
                ctx.FillRectangle(new SolidColorBrush(p.Color), new Rect(x, bar.Y, Math.Max(0, Math.Min(pw, w - x)), t));
                x += pw;
            }
        }
        foreach (var l in Lines ?? Array.Empty<BarLine>())
        {
            double x = Math.Clamp(Math.Clamp(l.At / max, 0, 1) * w, l.Width / 2, w - l.Width / 2);
            ctx.DrawLine(new Pen(new SolidColorBrush(l.Color), l.Width, l.Dashed ? new DashStyle(new double[] { 2, 1.5 }, 0) : null), new Point(x, 0), new Point(x, h));
        }
    }
}
