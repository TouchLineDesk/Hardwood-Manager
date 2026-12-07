using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 358: a holiday's drawn mark (a snowflake, a pumpkin, a flag), on a plate in the day's colours or bare. The name is its
/// tooltip. A day with no motif (MLK Day) gets its first letter. No holiday: it takes no room.</summary>
public sealed class HolidayMark : Control
{
    public static readonly StyledProperty<HolidayLook?> LookProperty = AvaloniaProperty.Register<HolidayMark, HolidayLook?>(nameof(Look));
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<HolidayMark, double>(nameof(Size), 20);
    public static readonly StyledProperty<bool> PlateProperty = AvaloniaProperty.Register<HolidayMark, bool>(nameof(Plate), true);
    public HolidayLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public bool Plate { get => GetValue(PlateProperty); set => SetValue(PlateProperty, value); }
    static HolidayMark()
    {
        AffectsRender<HolidayMark>(LookProperty, SizeProperty, PlateProperty);
        AffectsMeasure<HolidayMark>(LookProperty, SizeProperty, PlateProperty);
        LookProperty.Changed.AddClassHandler<HolidayMark>((m, _) => { ToolTip.SetTip(m, m.Look?.Name); m.IsVisible = m.Shows; });
        PlateProperty.Changed.AddClassHandler<HolidayMark>((m, _) => m.IsVisible = m.Shows);
    }
    public HolidayMark() => IsVisible = false;   // hidden until it has a day, so its margin takes no room
    /// <summary>A bare mark with nothing to draw stays away too.</summary>
    private bool Shows => Look is { } l && (Plate || l.Motif.Length > 0);

    protected override Size MeasureOverride(Size available) => Look == null ? default : new Size(Size, Size);

    public override void Render(DrawingContext ctx)
    {
        if (Look is not { } h) return;
        var box = new Rect(Bounds.Size);
        var ink = Color.Parse(BroadcastPackage.Readable(h.Ink, h.Apron));
        if (Plate) ctx.DrawRectangle(new SolidColorBrush(Color.Parse(h.Apron)), new Pen(new SolidColorBrush(Color.Parse(h.Edge)), 1), box.Deflate(0.5), 4, 4);
        if (h.Motif.Length > 0) { Draw(ctx, h.Motif, box.Center, box.Width * (Plate ? 0.32 : 0.42), ink); return; }
        var t = new FormattedText(h.Name[..1], System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), Math.Max(9, Size * 0.6), new SolidColorBrush(ink));
        ctx.DrawText(t, new Point(box.Center.X - t.Width / 2, box.Center.Y - t.Height / 2));
    }

    /// <summary>One motif (<see cref="Holidays.Motifs"/>) centred on a point, about r in radius, in one ink.</summary>
    public static void Draw(DrawingContext ctx, string kind, Point c, double r, Color ink)
    {
        var brush = new SolidColorBrush(ink);
        Pen Line(double w) => new(brush, Math.Max(1, r * w), lineCap: PenLineCap.Round);
        Point At(double a, double k) => new(c.X + Math.Cos(a) * r * k, c.Y + Math.Sin(a) * r * k);
        Point P(double x, double y) => new(c.X + x * r, c.Y + y * r);
        void Fill(Action<StreamGeometryContext> draw) { var geo = new StreamGeometry(); using (var g = geo.Open()) { draw(g); g.EndFigure(true); } ctx.DrawGeometry(brush, null, geo); }
        switch (kind)
        {
            case "snow":
                for (int i = 0; i < 6; i++)
                {
                    double a = Math.PI / 2 + i * Math.PI / 3;
                    ctx.DrawLine(Line(0.2), c, At(a, 1));
                    ctx.DrawLine(Line(0.2), At(a, 0.55), At(a + 0.45, 0.9));
                    ctx.DrawLine(Line(0.2), At(a, 0.55), At(a - 0.45, 0.9));
                }
                break;
            case "leaf":
                Fill(g => { g.BeginFigure(At(-Math.PI / 4, 1.2), true); g.QuadraticBezierTo(At(Math.PI / 4, 0.9), At(Math.PI * 3 / 4, 0.8)); g.QuadraticBezierTo(At(-Math.PI * 3 / 4, 0.9), At(-Math.PI / 4, 1.2)); });
                ctx.DrawLine(Line(0.2), At(Math.PI * 3 / 4, 0.7), At(Math.PI * 3 / 4, 1.3));
                break;
            case "star":
                Fill(g => { g.BeginFigure(At(-Math.PI / 2, 1.1), true); for (int i = 1; i < 10; i++) g.LineTo(At(-Math.PI / 2 + i * Math.PI / 5, i % 2 == 1 ? 0.45 : 1.1)); });
                break;
            case "pumpkin":
                // Three overlapping lobes as outlines, and a stem.
                ctx.DrawEllipse(null, Line(0.2), P(0, 0.2), r * 0.95, r * 0.75);
                ctx.DrawEllipse(null, Line(0.18), P(0, 0.2), r * 0.42, r * 0.75);
                ctx.DrawLine(Line(0.3), P(0, -0.6), P(0.2, -1.05));
                break;
            case "heart":
                Fill(g => { g.BeginFigure(P(0, 1), true); g.CubicBezierTo(P(-1.5, -0.1), P(-0.85, -1.25), P(0, -0.4)); g.CubicBezierTo(P(0.85, -1.25), P(1.5, -0.1), P(0, 1)); });
                break;
            case "clover":
                foreach (double a in new[] { -Math.PI / 2, Math.PI / 6, Math.PI * 5 / 6 }) ctx.DrawEllipse(brush, null, At(a, 0.5), r * 0.46, r * 0.46);
                ctx.DrawLine(Line(0.2), c, P(0.25, 1.1));
                break;
            case "egg":
                ctx.DrawEllipse(null, Line(0.2), P(0, 0), r * 0.72, r * 0.98);
                ctx.DrawLine(Line(0.18), P(-0.62, -0.28), P(0.62, -0.28));
                ctx.DrawLine(Line(0.18), P(-0.62, 0.28), P(0.62, 0.28));
                break;
            case "lantern":
                ctx.DrawEllipse(brush, null, P(0, -0.1), r * 0.85, r * 0.62);
                ctx.DrawLine(Line(0.2), P(0, -1.1), P(0, -0.7));
                ctx.DrawLine(Line(0.2), P(-0.4, -0.75), P(0.4, -0.75));
                ctx.DrawLine(Line(0.2), P(-0.4, 0.55), P(0.4, 0.55));
                ctx.DrawLine(Line(0.2), P(0, 0.55), P(0, 1.1));
                break;
            case "candle":
                ctx.DrawLine(new Pen(brush, Math.Max(2, r * 0.5)), P(0, -0.15), P(0, 1));
                Fill(g => { g.BeginFigure(P(0, -1.1), true); g.QuadraticBezierTo(P(0.55, -0.5), P(0, -0.3)); g.QuadraticBezierTo(P(-0.55, -0.5), P(0, -1.1)); });
                break;
            case "flag":
                ctx.DrawLine(Line(0.2), P(-0.75, -1), P(-0.75, 1.1));
                Fill(g => { g.BeginFigure(P(-0.6, -0.95), true); g.QuadraticBezierTo(P(0.1, -1.3), P(0.95, -0.8)); g.LineTo(P(0.95, 0.15)); g.QuadraticBezierTo(P(0.1, -0.35), P(-0.6, 0.05)); });
                break;
        }
    }
}
