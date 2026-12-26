using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Engine;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 549: a called play drawn on a coach's whiteboard. The man it is for is filled, with his shirt number; a solid line is a run,
/// a dashed one a pass, a bar a screen. It shows the play the court then runs (<c>PossessionChoreographer</c>), not every variant of it.</summary>
public sealed class PlaySketch : Control
{
    public static readonly StyledProperty<CalledPlay> PlayProperty = AvaloniaProperty.Register<PlaySketch, CalledPlay>(nameof(Play));
    public static readonly StyledProperty<string> NumberProperty = AvaloniaProperty.Register<PlaySketch, string>(nameof(Number), "");
    public CalledPlay Play { get => GetValue(PlayProperty); set => SetValue(PlayProperty, value); }
    public string Number { get => GetValue(NumberProperty); set => SetValue(NumberProperty, value); }
    static PlaySketch() => AffectsRender<PlaySketch>(PlayProperty, NumberProperty);

    /// <summary>The floor drawn: 50 ft across, this deep from the baseline.</summary>
    public const double Deep = 33;

    /// <param name="Him">Where the man it is for starts, then the points he runs through.</param>
    /// <param name="Others">The other four.</param>
    /// <param name="Screener">Which of them sets a screen, and where he goes to set it (−1: none).</param>
    /// <param name="Bar">The way his screen faces: along this line.</param>
    /// <param name="Pass">The ball's flight to him, or null when he has it from the start.</param>
    public sealed record Sketch(Point[] Him, Point[] Others, int Screener, Point At, Vector Bar, (int From, Point To)? Pass);

    // Feet: x across from the left, y out from the baseline; the basket is at (25, 5.25).
    public static Sketch For(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => new(new Point[] { new(25, 28), new(33, 24), new(29, 9) }, new Point[] { new(36, 13), new(3.5, 5), new(46.5, 5), new(8, 22) }, 0, new(30.5, 21.5), new(1, 0.9), null),
        CalledPlay.PostUp => new(new Point[] { new(32, 19), new(33.5, 9), new(28, 7) }, new Point[] { new(41, 23), new(22, 28), new(3.5, 5), new(9, 21) }, -1, default, default, (0, new(34.5, 10.5))),
        CalledPlay.OffScreen => new(new Point[] { new(24, 9), new(15, 9.5), new(6.5, 18) }, new Point[] { new(18, 20), new(27, 28), new(46.5, 5), new(42, 21) }, 0, new(13.5, 13.5), new(1, 0.9), (1, new(8.5, 19.5))),
        _ => new(new Point[] { new(39, 21), new(35, 14), new(28.5, 8) }, new Point[] { new(3.5, 5), new(7, 20), new(17, 27), new(15, 11) }, -1, default, default, null),
    };

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? 240 : available.Width, h = w * Deep / 50;
        if (!double.IsInfinity(available.Height) && h > available.Height) h = available.Height;
        return new Size(w, h);
    }

    private static readonly IBrush Board = new SolidColorBrush(Color.Parse("#F4F1EA")).ToImmutable(), Run = new SolidColorBrush(Color.Parse("#7A1F2B")).ToImmutable(),
        Ball = new SolidColorBrush(Color.Parse("#1D3A6E")).ToImmutable(), Man = new SolidColorBrush(Color.Parse("#4A4338")).ToImmutable(), Line = new SolidColorBrush(Color.Parse("#A9A08E")).ToImmutable();

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        double k = Math.Min(w / 50, h / Deep), ox = (w - 50 * k) / 2;
        Point P(Point p) => new(ox + p.X * k, h - p.Y * k);
        ctx.FillRectangle(Board, new Rect(0, 0, w, h), 4);
        using var clip = ctx.PushClip(new RoundedRect(new Rect(0, 0, w, h), 4));
        var line = new Pen(Line, Math.Max(1, 0.25 * k));
        ctx.DrawRectangle(line, new Rect(P(new(17, 19)), P(new(33, 0))));
        ctx.DrawEllipse(null, line, P(new(25, 19)), 6 * k, 6 * k);
        double cornerY = 5.25 + Math.Sqrt(23.75 * 23.75 - 22 * 22), a0 = Math.Acos(-22 / 23.75), a1 = Math.Acos(22 / 23.75);
        ctx.DrawLine(line, P(new(3, 0)), P(new(3, cornerY))); ctx.DrawLine(line, P(new(47, 0)), P(new(47, cornerY)));
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            for (int i = 0; i <= 40; i++)
            {
                double a = a0 + (a1 - a0) * i / 40; var q = P(new(25 + Math.Cos(a) * 23.75, 5.25 + Math.Sin(a) * 23.75));
                if (i == 0) g.BeginFigure(q, false); else g.LineTo(q);
            }
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, line, arc);
        ctx.DrawLine(new Pen(Man, Math.Max(1.5, 0.4 * k)), P(new(22, 4)), P(new(28, 4)));
        ctx.DrawEllipse(null, new Pen(Man, Math.Max(1.2, 0.3 * k)), P(new(25, 5.25)), 0.9 * k, 0.9 * k);

        var s = For(Play);
        double r = Math.Max(5, 1.9 * k);
        var run = new Pen(Run, Math.Max(2, 0.6 * k), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        // The others, and the screen one of them sets.
        for (int i = 0; i < s.Others.Length; i++) ctx.DrawEllipse(Board, new Pen(Man, Math.Max(1.5, 0.45 * k)), P(s.Others[i]), r * 0.85, r * 0.85);
        if (s.Screener >= 0)
        {
            var (from, at) = (P(s.Others[s.Screener]), P(s.At));
            var u = Unit(at - from);
            ctx.DrawLine(new Pen(Man, run.Thickness), from + u * r, at);
            var bar = Unit(new Vector(s.Bar.X, -s.Bar.Y)) * (2.6 * k);
            ctx.DrawLine(new Pen(Man, run.Thickness * 1.6, lineCap: PenLineCap.Round), at - bar, at + bar);
        }
        // His run: a smooth line through its points, with a head.
        var pts = s.Him.Select(P).ToArray();
        var path = new StreamGeometry();
        using (var g = path.Open()) { g.BeginFigure(pts[0], false); g.QuadraticBezierTo(pts[1], pts[2]); g.EndFigure(false); }
        ctx.DrawGeometry(null, run, path);
        Head(ctx, Run, pts[2], Unit(pts[2] - pts[1]), run.Thickness);
        if (s.Pass is { } pass)
        {
            var (a, b) = (P(s.Others[pass.From]), P(pass.To)); var u = Unit(b - a);
            ctx.DrawLine(new Pen(Ball, run.Thickness * 0.85, new DashStyle(new double[] { 2.6, 2.2 }, 0)), a + u * r, b);
            Head(ctx, Ball, b, u, run.Thickness);
        }
        ctx.DrawEllipse(Run, null, pts[0], r * 1.15, r * 1.15);
        if (Number.Length > 0)
        {
            var t = new FormattedText(Number, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Inter, Segoe UI", FontStyle.Normal, FontWeight.Bold), Math.Max(8, r * 1.25), Brushes.White);
            ctx.DrawText(t, pts[0] - new Point(t.Width / 2, t.Height / 2));
        }
    }

    private static Vector Unit(Vector v) { double l = Math.Sqrt(v.X * v.X + v.Y * v.Y); return l < 1e-6 ? new Vector(0, -1) : v / l; }
    private static void Head(DrawingContext ctx, IBrush brush, Point tip, Vector u, double thick)
    {
        var n = new Vector(-u.Y, u.X); double l = thick * 3.2;
        var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(tip + u * (l * 0.5), true); c.LineTo(tip - u * (l * 0.5) + n * (l * 0.5)); c.LineTo(tip - u * (l * 0.5) - n * (l * 0.5)); c.EndFigure(true); }
        ctx.DrawGeometry(brush, null, g);
    }
}
