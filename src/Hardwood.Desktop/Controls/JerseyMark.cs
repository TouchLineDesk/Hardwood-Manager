using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// O1 (run 328): a basketball jersey drawn in code from a club's colours (no player art, no pack files): a tank top with
/// trim at the neck and arm holes, a side stripe, the abbreviation across the chest and a number. The ink for the text is
/// picked for contrast against the body (run 301's rule).
/// </summary>
public sealed class JerseyMark : Control
{
    public static readonly StyledProperty<Color> BodyProperty = AvaloniaProperty.Register<JerseyMark, Color>(nameof(Body), Colors.White);
    public static readonly StyledProperty<Color> TrimProperty = AvaloniaProperty.Register<JerseyMark, Color>(nameof(Trim), Colors.Navy);
    public static readonly StyledProperty<string> WordProperty = AvaloniaProperty.Register<JerseyMark, string>(nameof(Word), "");
    public static readonly StyledProperty<string> NumberProperty = AvaloniaProperty.Register<JerseyMark, string>(nameof(Number), "1");

    public Color Body { get => GetValue(BodyProperty); set => SetValue(BodyProperty, value); }
    public Color Trim { get => GetValue(TrimProperty); set => SetValue(TrimProperty, value); }
    public string Word { get => GetValue(WordProperty); set => SetValue(WordProperty, value); }
    public string Number { get => GetValue(NumberProperty); set => SetValue(NumberProperty, value); }

    static JerseyMark() => AffectsRender<JerseyMark>(BodyProperty, TrimProperty, WordProperty, NumberProperty);

    // Pens and brushes are made per render, not in a static field: a Pen is thread-bound, and a static one made off the UI
    // thread (a test reading InkOn first) poisons the type.
    private static readonly Color EdgeColour = Color.FromArgb(110, 0, 0, 0);

    /// <summary>Relative brightness (0–1) of a colour, for picking an ink that reads on it.</summary>
    public static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    /// <summary>The ink for text on a body: the trim if it stands apart from the body, else black or white.</summary>
    public static Color InkOn(Color body, Color trim) =>
        Math.Abs(Luma(body) - Luma(trim)) >= 0.35 ? trim : Luma(body) > 0.55 ? Color.Parse("#111418") : Colors.White;

    public override void Render(DrawingContext ctx)
    {
        var b = Bounds.Size;
        if (b.Width < 8 || b.Height < 8) return;
        // The design box is 100 × 120, scaled uniformly and centred.
        double s = Math.Min(b.Width / 100, b.Height / 120);
        double ox = (b.Width - 100 * s) / 2, oy = (b.Height - 120 * s) / 2;
        Point P(double x, double y) => new(ox + x * s, oy + y * s);

        var shirt = new StreamGeometry();
        using (var g = shirt.Open())
        {
            g.BeginFigure(P(30, 4), true);
            g.LineTo(P(38, 4));
            g.QuadraticBezierTo(P(50, 26), P(62, 4));          // the neck
            g.LineTo(P(70, 4));
            g.QuadraticBezierTo(P(72, 30), P(90, 38));         // the right arm hole
            g.LineTo(P(92, 116));
            g.LineTo(P(8, 116));
            g.LineTo(P(10, 38));
            g.QuadraticBezierTo(P(28, 30), P(30, 4));          // the left arm hole
            g.EndFigure(true);
        }
        var body = new SolidColorBrush(Body);
        var trim = new SolidColorBrush(Trim);
        ctx.DrawGeometry(body, new Pen(new SolidColorBrush(EdgeColour), 1), shirt);

        // Trim: the neck and the arm holes, and a stripe down each side.
        var trimPen = new Pen(trim, 4.5 * s, lineCap: PenLineCap.Round);
        var neck = new StreamGeometry();
        using (var g = neck.Open())
        {
            g.BeginFigure(P(38, 5), false); g.QuadraticBezierTo(P(50, 26), P(62, 5)); g.EndFigure(false);
            g.BeginFigure(P(31, 6), false); g.QuadraticBezierTo(P(29, 30), P(11, 38)); g.EndFigure(false);
            g.BeginFigure(P(69, 6), false); g.QuadraticBezierTo(P(71, 30), P(89, 38)); g.EndFigure(false);
        }
        ctx.DrawGeometry(null, trimPen, neck);
        ctx.FillRectangle(trim, new Rect(P(11, 44), P(15, 115)));
        ctx.FillRectangle(trim, new Rect(P(85, 44), P(89, 115)));

        var ink = new SolidColorBrush(InkOn(Body, Trim));
        if (Word.Length > 0)
        {
            var w = new FormattedText(Word.ToUpperInvariant(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), 15 * s, ink);
            if (w.Width > 62 * s) w.SetFontSize(15 * s * 62 * s / w.Width);
            ctx.DrawText(w, new Point(ox + 50 * s - w.Width / 2, oy + 40 * s));
        }
        var n = new FormattedText(Number, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), 34 * s, ink);
        ctx.DrawText(n, new Point(ox + 50 * s - n.Width / 2, oy + 60 * s));
    }
}
