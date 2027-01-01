using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// The Tactics page's live play diagram (Danny, #475, D60 A): a half court where your five run the selected system as a
/// looping play (dots move along their cuts, a bar marks a screen, the ball travels with its passes, a trail shows the
/// next move) and the selected scheme's five defend it as X's. A picture of what the system asks of the players.
/// </summary>
/// <summary>Run 308 (T2): one starter's label on the diagram: his surname and his role as a short chip in his fit's colour.</summary>
public sealed record DiagramChip(string Name, string Role, Color Ink)
{
    /// <summary>H344 (bug run B13): a role he doesn't suit has a dashed outline too, not only red (no wider: a wider chip makes the labels jump).</summary>
    public bool Poor { get; init; }
}

public sealed class PlayDiagram : Control
{
    /// <summary>Run 308 (T2, FM's role-duty chips): each starter's name and role. When set, it replaces <see cref="Labels"/>.</summary>
    public static readonly StyledProperty<IReadOnlyList<DiagramChip>?> ChipsProperty = AvaloniaProperty.Register<PlayDiagram, IReadOnlyList<DiagramChip>?>(nameof(Chips));
    public IReadOnlyList<DiagramChip>? Chips { get => GetValue(ChipsProperty); set => SetValue(ChipsProperty, value); }
    /// <summary>Run 308 (T2): a starter's dot or label was pressed (0..4, PG to C): the page opens his role picker.</summary>
    public event EventHandler<int>? PlayerPressed;
    // Where each starter's dot and label were last drawn, for the press.
    private readonly Rect[] _hit = new Rect[5];

    public static readonly StyledProperty<OffensiveSystem> SystemProperty = AvaloniaProperty.Register<PlayDiagram, OffensiveSystem>(nameof(System));
    public static readonly StyledProperty<DefensiveScheme> SchemeProperty = AvaloniaProperty.Register<PlayDiagram, DefensiveScheme>(nameof(Scheme));
    public static readonly StyledProperty<IReadOnlyList<string>?> LabelsProperty = AvaloniaProperty.Register<PlayDiagram, IReadOnlyList<string>?>(nameof(Labels));
    public static readonly StyledProperty<Color> AccentProperty = AvaloniaProperty.Register<PlayDiagram, Color>(nameof(Accent), Color.Parse("#F0A33A"));
    /// <summary>Where the play is: 0..beats (fractional between beats). Driven by a timer while the control is shown.</summary>
    public static readonly StyledProperty<double> PhaseProperty = AvaloniaProperty.Register<PlayDiagram, double>(nameof(Phase));
    public static readonly StyledProperty<bool> AnimateProperty = AvaloniaProperty.Register<PlayDiagram, bool>(nameof(Animate), true);

    public OffensiveSystem System { get => GetValue(SystemProperty); set => SetValue(SystemProperty, value); }
    public DefensiveScheme Scheme { get => GetValue(SchemeProperty); set => SetValue(SchemeProperty, value); }
    public IReadOnlyList<string>? Labels { get => GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }
    public Color Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public double Phase { get => GetValue(PhaseProperty); set => SetValue(PhaseProperty, value); }
    public bool Animate { get => GetValue(AnimateProperty); set => SetValue(AnimateProperty, value); }

    static PlayDiagram()
    {
        AffectsRender<PlayDiagram>(SystemProperty, SchemeProperty, LabelsProperty, ChipsProperty, AccentProperty, PhaseProperty);
        AffectsMeasure<PlayDiagram>(SystemProperty);
    }

    /// <summary>Half court, 50 wide by 47 deep.</summary>
    public const double Aspect = 50.0 / 47.0;
    private const double BeatSeconds = 1.6;
    private DispatcherTimer? _timer;
    private DateTime _start;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!Animate) return;
        _start = DateTime.UtcNow;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Background, (_, _) =>
        {
            if (!Animate) return; // held still (a screenshot, or a test)
            int beats = PlayBook.For(System).Count;
            Phase = (DateTime.UtcNow - _start).TotalSeconds / BeatSeconds % beats;
        });
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop(); _timer = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SystemProperty) _start = DateTime.UtcNow; // a new play starts from its first beat
    }

    /// <summary>Run 308 (T2): which starter (0..4) is drawn at <paramref name="p"/>, or -1. Labels count as the man.</summary>
    public int HitPlayer(Point p)
    {
        for (int i = 0; i < 5; i++) if (_hit[i].Width > 0 && _hit[i].Contains(p)) return i;
        return -1;
    }

    /// <summary>Run 308 (T2): the centre of starter <paramref name="i"/>'s dot as last drawn (for tests and the flyout).</summary>
    public Point DotOf(int i) => _hit[i].Width > 0 ? _dot[i] : default;
    private readonly Point[] _dot = new Point[5];
    /// <summary>Run 308 (T2, H352): where starter <paramref name="i"/>'s name and role were last drawn (empty if none).</summary>
    public Rect LabelOf(int i) => _label[i];
    private readonly Rect[] _label = new Rect[5];
    private readonly int[] _sides = new int[5];
    private static Cursor? _hand;
    private static Cursor Hand => _hand ??= new Cursor(StandardCursorType.Hand);
    private bool _hover;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        int i = HitPlayer(e.GetPosition(this));
        if (i >= 0) { PlayerPressed?.Invoke(this, i); e.Handled = true; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        bool hover = PlayerPressed != null && HitPlayer(e.GetPosition(this)) >= 0;
        if (hover == _hover) return;
        _hover = hover;
        Cursor = hover ? Hand : Cursor.Default;
    }

    /// <summary>Run 308 (T2, H352): place each label where it overlaps no earlier label and no other dot: below the dot,
    /// then above, right, left; if every side is taken, below, pushed down past what it hits.</summary>
    public static Rect[] PlaceLabels(IReadOnlyList<Point> dots, double r, IReadOnlyList<Size> sizes, Rect bounds) =>
        PlaceLabels(dots, r, sizes, bounds, null);

    /// <summary>Run 308 review: as above, but each label first tries the side it had last frame (<paramref name="sides"/>,
    /// 0 below, 1 above, 2 right, 3 left), so a label doesn't flip from frame to frame while the play animates. The chosen
    /// sides are written back.</summary>
    public static Rect[] PlaceLabels(IReadOnlyList<Point> dots, double r, IReadOnlyList<Size> sizes, Rect bounds, int[]? sides)
    {
        var placed = new Rect[dots.Count];
        Rect Clamp(Rect q) => new(Math.Clamp(q.X, bounds.X + 2, Math.Max(bounds.X + 2, bounds.Right - q.Width - 2)),
                                  Math.Clamp(q.Y, bounds.Y + 2, Math.Max(bounds.Y + 2, bounds.Bottom - q.Height - 2)), q.Width, q.Height);
        bool Clear(Rect q, int i)
        {
            for (int j = 0; j < i; j++) if (placed[j].Intersects(q)) return false;
            for (int j = 0; j < dots.Count; j++)
                if (j != i && new Rect(dots[j].X - r, dots[j].Y - r, 2 * r, 2 * r).Intersects(q)) return false;
            return true;
        }
        for (int i = 0; i < dots.Count; i++)
        {
            var c = dots[i]; var z = sizes[i];
            var options = new[]
            {
                new Rect(c.X - z.Width / 2, c.Y + r + 1, z.Width, z.Height),
                new Rect(c.X - z.Width / 2, c.Y - r - 1 - z.Height, z.Width, z.Height),
                new Rect(c.X + r + 2, c.Y - z.Height / 2, z.Width, z.Height),
                new Rect(c.X - r - 2 - z.Width, c.Y - z.Height / 2, z.Width, z.Height),
            }.Select(Clamp).ToList();
            int prefer = sides != null && i < sides.Length ? sides[i] : 0;
            int side = Clear(options[prefer], i) ? prefer : -1;
            for (int o = 0; side < 0 && o < options.Count; o++) if (Clear(options[o], i)) side = o;
            var pick = side >= 0 ? options[side] : default;
            if (sides != null && i < sides.Length) sides[i] = Math.Max(0, side);
            if (pick.Width <= 0)
            {
                pick = options[0];
                for (int guard = 0; guard < 10 && !Clear(pick, i); guard++) pick = Clamp(pick.Translate(new Vector(0, z.Height * 0.6)));
            }
            placed[i] = pick;
        }
        return placed;
    }

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? 360 : available.Width;
        double h = w / Aspect + Bar(w);
        if (!double.IsInfinity(available.Height) && h > available.Height)
        {
            h = available.Height; w = Math.Max(0, h - Bar(w)) * Aspect;
            w = Math.Max(0, h - Bar(w)) * Aspect;   // a narrower floor can need a deeper bar
        }
        return new Size(w, h);
    }

    /// <summary>H1073 (bug run B13): the caption's bar stands above the floor (it covered the man at the top). As deep as the play's longest
    /// caption needs, so the floor doesn't jump from step to step.</summary>
    public double Bar(double width) => PlayBook.For(System).Select((b, i) => CaptionText(i, PlayBook.For(System).Count, b.Caption, width).Height).Max() + 8;
    private static FormattedText CaptionText(int i, int of, string caption, double width)
    {
        var t = Text($"{i + 1} / {of}   {caption}", 12, FontWeight.SemiBold, Brushes.White);
        t.MaxTextWidth = Math.Max(20, width - 16);
        return t;
    }
    /// <summary>Where the floor starts, under the bar, as last drawn.</summary>
    public double FloorTop { get; private set; }

    /// <summary>The play's caption at the current phase.</summary>
    public static string Caption(OffensiveSystem s, double phase)
    {
        var beats = PlayBook.For(s);
        return beats[(int)Math.Floor(phase) % beats.Count].Caption;
    }

    /// <summary>Run 73: the half court alone (the floor, the paint in <paramref name="accent"/>, the lines and the rim),
    /// shared with the Rotation page's depth chart. Returns where the 50 × 47 ft court sits and its scale.</summary>
    public static (double ox, double oy, double w, double h, double k) DrawCourt(DrawingContext ctx, Size size, Color accent)
    {
        double w = Math.Min(size.Width, size.Height * Aspect), h = w / Aspect;
        double ox = (size.Width - w) / 2, oy = (size.Height - h) / 2;
        double k = w / 50.0;
        // Court coordinates: the basket at the bottom of the panel.
        Point P(double x, double y) => new(ox + x * k, oy + h - y * k);

        var floor = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#3B2A1C"), 0), new GradientStop(Color.Parse("#5A3E26"), 1) },
        };
        ctx.FillRectangle(floor, new Rect(ox, oy, w, h), 8);
        var line = new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 1.4);
        // The paint, in the team's colour.
        ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(70, accent.R, accent.G, accent.B)), new Rect(P(17, 19), P(33, 0)));
        ctx.DrawRectangle(line, new Rect(P(17, 19), P(33, 0)));
        ctx.DrawEllipse(null, line, P(25, 19), 6 * k, 6 * k);
        // The three-point line: corners, then the arc.
        double r3 = 23.75, cornerY = PlayBook.BasketY + Math.Sqrt(r3 * r3 - 22 * 22);
        ctx.DrawLine(line, P(3, 0), P(3, cornerY));
        ctx.DrawLine(line, P(47, 0), P(47, cornerY));
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            double a0 = Math.Acos(-22 / r3), a1 = Math.Acos(22 / r3);
            bool first = true;
            for (double ang = a0; ang >= a1 - 1e-9; ang -= (a0 - a1) / 48)
            {
                var pt = P(PlayBook.BasketX + Math.Cos(ang) * r3, PlayBook.BasketY + Math.Sin(ang) * r3);
                if (first) { g.BeginFigure(pt, false); first = false; } else g.LineTo(pt);
            }
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, line, arc);
        // Half-court line, backboard and rim.
        ctx.DrawLine(line, P(0, 47), P(50, 47));
        ctx.DrawLine(new Pen(Brushes.White, 2), P(22, 4), P(28, 4));
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Color.Parse("#FF7A1A")), 2), P(PlayBook.BasketX, PlayBook.BasketY), 0.9 * k, 0.9 * k);

        return (ox, oy, w, h, k);
    }

    public override void Render(DrawingContext ctx)
    {
        // The floor fills what the caption's bar leaves; the bar is as wide as the floor, so its depth is found from that width.
        double bar = Bar(Bounds.Width), wide = Math.Min(Bounds.Width, Math.Max(0, Bounds.Height - bar) * Aspect);
        bar = Bar(wide);
        var size = new Size(Bounds.Width, Math.Max(0, Bounds.Height - bar));
        double ox, oy, w, h, k;
        using (ctx.PushTransform(Matrix.CreateTranslation(0, bar))) (ox, oy, w, h, k) = DrawCourt(ctx, size, Accent);
        oy += bar; FloorTop = oy;
        Point P(double x, double y) => new(ox + x * k, oy + h - y * k);
        var accent = new SolidColorBrush(Accent);

        var beats = PlayBook.For(System);
        int n = beats.Count;
        double phase = ((Phase % n) + n) % n;
        int i0 = (int)Math.Floor(phase), i1 = (i0 + 1) % n;
        double f = phase - i0;
        double t = Math.Clamp((f - 0.15) / 0.7, 0, 1); // hold, then move
        t = t * t * (3 - 2 * t);
        if (i1 == 0) t = f > 0.85 ? (f - 0.85) / 0.15 : 0; // snap back to the start quickly
        var a = beats[i0]; var b = beats[i1];
        double[] xs = new double[5], ys = new double[5];
        for (int i = 0; i < 5; i++) { xs[i] = a.X[i] + (b.X[i] - a.X[i]) * t; ys[i] = a.Y[i] + (b.Y[i] - a.Y[i]) * t; }

        // Trails: where each player goes next (dashed), the screener's bar.
        var trail = new Pen(new SolidColorBrush(Color.FromArgb(200, Accent.R, Accent.G, Accent.B)), 1.6, new DashStyle(new double[] { 3, 3 }, 0));
        if (i1 != 0)
            for (int i = 0; i < 5; i++)
                if (Math.Abs(b.X[i] - a.X[i]) + Math.Abs(b.Y[i] - a.Y[i]) > 1.5)
                {
                    ctx.DrawLine(trail, P(xs[i], ys[i]), P(b.X[i], b.Y[i]));
                    Arrow(ctx, trail.Brush!, P(a.X[i], a.Y[i]), P(b.X[i], b.Y[i]));
                }
        if (a.Screener >= 0)
        {
            int s = a.Screener;
            var dir = new Vector(a.X[a.Ball] - a.X[s], a.Y[a.Ball] - a.Y[s]);
            double len = Math.Max(0.01, Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y));
            var perp = new Vector(-dir.Y / len, dir.X / len) * 2.2;
            ctx.DrawLine(new Pen(Brushes.White, 3), P(xs[s] + perp.X, ys[s] + perp.Y), P(xs[s] - perp.X, ys[s] - perp.Y));
        }

        // The ball moves with its passes.
        double bx = xs[a.Ball], by = ys[a.Ball];
        if (a.Ball != b.Ball) { bx = xs[a.Ball] + (xs[b.Ball] - xs[a.Ball]) * t; by = ys[a.Ball] + (ys[b.Ball] - ys[a.Ball]) * t; }

        // Defence as X's.
        var d = PlayBook.Defence(Scheme, xs, ys, bx, by);
        var xPen = new Pen(new SolidColorBrush(Color.Parse("#9FB3C8")), 2.2);
        foreach (var (dx, dy) in d)
        {
            var c = P(dx, dy); double r = 1.1 * k;
            ctx.DrawLine(xPen, c + new Vector(-r, -r), c + new Vector(r, r));
            ctx.DrawLine(xPen, c + new Vector(-r, r), c + new Vector(r, -r));
        }

        // Offence: numbered dots in the team's colour; under each, his name and (run 308, T2) his role as a chip.
        var labels = Labels; var chips = Chips;
        var dots = new Point[5]; double rr = 1.7 * k;
        for (int i = 0; i < 5; i++)
        {
            var c = P(xs[i], ys[i]); dots[i] = c;
            ctx.DrawEllipse(accent, new Pen(Brushes.White, 1.5), c, rr, rr);
            var num = Text((i + 1).ToString(CultureInfo.InvariantCulture), 11, FontWeight.Bold, Brushes.White);
            ctx.DrawText(num, c - new Point(num.Width / 2, num.Height / 2));
        }
        var names = new FormattedText?[5]; var roles = new FormattedText?[5]; var sizes = new Size[5];
        for (int i = 0; i < 5; i++)
        {
            string nm = chips != null && i < chips.Count ? chips[i].Name : labels != null && i < labels.Count ? labels[i] : "";
            if (nm.Length > 0) names[i] = Text(nm, 10.5, FontWeight.SemiBold, Brushes.White);
            if (chips != null && i < chips.Count && chips[i].Role.Length > 0)
                roles[i] = Text(chips[i].Role.ToUpperInvariant(), 9, FontWeight.Bold, new SolidColorBrush(chips[i].Ink));
            double wdt = Math.Max(names[i]?.Width ?? 0, (roles[i]?.Width ?? 0) + 8) + 4;
            double hgt = (names[i]?.Height ?? 0) + (roles[i] != null ? roles[i]!.Height + 2 : 0);
            sizes[i] = new Size(wdt, hgt);
        }
        var spots = PlaceLabels(dots, rr, sizes, new Rect(ox, oy, w, h), _sides);
        for (int i = 0; i < 5; i++)
        {
            var dotRect = new Rect(dots[i].X - rr, dots[i].Y - rr, 2 * rr, 2 * rr);
            _dot[i] = dots[i];
            _hit[i] = sizes[i].Height > 0 ? dotRect.Union(spots[i]) : dotRect;
            _label[i] = sizes[i].Height > 0 ? spots[i] : default;
            if (sizes[i].Height <= 0) continue;
            var at = spots[i];
            ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), at, 3);
            double y = at.Y;
            if (names[i] is { } nmt) { ctx.DrawText(nmt, new Point(at.X + (at.Width - nmt.Width) / 2, y)); y += nmt.Height; }
            if (roles[i] is { } rl)
            {
                var chip = new Rect(at.X + (at.Width - rl.Width - 8) / 2, y + 1, rl.Width + 8, rl.Height);
                var ink = chips![i].Ink;
                ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(60, ink.R, ink.G, ink.B)), chip, 3);
                ctx.DrawRectangle(new Pen(new SolidColorBrush(ink), 1, chips[i].Poor ? new DashStyle(new double[] { 2, 2 }, 0) : null), chip, 3);
                ctx.DrawText(rl, new Point(chip.X + 4, chip.Y));
            }
        }
        var ball = P(bx, by) + new Vector(1.2 * k, -1.2 * k);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#FF8A1F")), new Pen(Brushes.Black, 1), ball, 0.75 * k, 0.75 * k);

        // The beat's caption, above the floor: "2 / 4  The big comes up to set the ball screen".
        var cap = CaptionText(i0, n, a.Caption, w);
        ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(170, 10, 14, 20)), new Rect(ox, oy - bar, w, bar), 8);
        ctx.DrawText(cap, new Point(ox + 8, oy - bar + (bar - cap.Height) / 2));
    }

    private static void Arrow(DrawingContext ctx, IBrush brush, Point from, Point to)
    {
        var v = to - from; double len = Math.Sqrt(v.X * v.X + v.Y * v.Y);
        if (len < 1) return;
        var u = v / len; var p = new Vector(-u.Y, u.X);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(to, true);
            c.LineTo(to - u * 8 + p * 4);
            c.LineTo(to - u * 8 - p * 4);
            c.EndFigure(true);
        }
        ctx.DrawGeometry(brush, null, g);
    }

    private static FormattedText Text(string s, double size, FontWeight weight, IBrush brush) =>
        new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Inter, Segoe UI", FontStyle.Normal, weight), size, brush);
}
