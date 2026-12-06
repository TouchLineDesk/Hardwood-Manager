using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 348 (`danny-tactics-mockup-dec5`, the game-wide star rule): a star rating drawn as five solid star glyphs, FM-style.
/// Earned stars are filled in the tier colour (green 4 and up, white 3–3.5, amber 2.5, red below); a half star is a star
/// filled halfway (left half coloured, right half dim); missing stars are solid dim grey (#3d4350). Never hollow outlines,
/// never "½" or "of 5" text. <see cref="Value"/> is 0–5, rounded to the nearest half.
/// </summary>
public sealed class StarRow : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<StarRow, double>(nameof(Value));
    public static readonly StyledProperty<double> StarSizeProperty = AvaloniaProperty.Register<StarRow, double>(nameof(StarSize), 12);

    /// <summary>The rating, 0–5 (halves).</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>One star's width and height.</summary>
    public double StarSize { get => GetValue(StarSizeProperty); set => SetValue(StarSizeProperty, value); }

    static StarRow() { AffectsRender<StarRow>(ValueProperty, StarSizeProperty); AffectsMeasure<StarRow>(StarSizeProperty); }

    public static readonly Color Missing = Color.Parse("#3D4350");
    public static readonly Color White3 = Color.Parse("#E6EAF0");

    /// <summary>The rating rounded to the nearest half, as drawn.</summary>
    public static double Rounded(double v) => Math.Clamp(Math.Round(v * 2, MidpointRounding.AwayFromZero) / 2, 0, 5);

    /// <summary>The tier colour of a (rounded) rating: green 4+, white 3–3.5, amber 2.5, red below.</summary>
    public static Color TierColor(double v)
    {
        v = Rounded(v);
        return v >= 4 ? StatChip.Good : v >= 3 ? White3 : v >= 2.5 ? StatChip.Warn : StatChip.Bad;
    }

    private const double Gap = 0.18;   // of a star's size

    protected override Size MeasureOverride(Size availableSize) => new(StarSize * (5 + 4 * Gap), StarSize);

    public override void Render(DrawingContext ctx)
    {
        double v = Rounded(Value), s = StarSize;
        var on = new SolidColorBrush(TierColor(v)); var off = new SolidColorBrush(Missing);
        for (int i = 0; i < 5; i++)
        {
            double x = i * s * (1 + Gap);
            var star = Star(x, 0, s);
            double fill = Math.Clamp(v - i, 0, 1);
            if (fill >= 1) ctx.DrawGeometry(on, null, star);
            else
            {
                ctx.DrawGeometry(off, null, star);
                if (fill > 0)
                    using (ctx.PushClip(new Rect(x, 0, s * fill, s)))
                        ctx.DrawGeometry(on, null, star);
            }
        }
    }

    /// <summary>A five-pointed star in the square at (x, y) of side s.</summary>
    private static Geometry Star(double x, double y, double s)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        double cx = x + s / 2, cy = y + s * 0.54, ro = s * 0.52, ri = ro * 0.45;
        for (int k = 0; k < 10; k++)
        {
            double r = k % 2 == 0 ? ro : ri, a = -Math.PI / 2 + k * Math.PI / 5;
            var p = new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
            if (k == 0) c.BeginFigure(p, true); else c.LineTo(p);
        }
        c.EndFigure(true);
        return g;
    }
}
