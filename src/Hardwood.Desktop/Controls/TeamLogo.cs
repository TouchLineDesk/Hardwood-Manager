using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>Procedural crest for a team: brand colours, a shape by style, a motif stripe and the abbreviation.</summary>
public sealed class TeamLogo : Control
{
    public static readonly StyledProperty<Team?> TeamProperty = AvaloniaProperty.Register<TeamLogo, Team?>(nameof(Team));
    public static readonly StyledProperty<bool> ShowTextProperty = AvaloniaProperty.Register<TeamLogo, bool>(nameof(ShowText), true);
    /// <summary>A ranked college program's Top 25 rank in the corner (#528), on logos of <see cref="RankMinSize"/> px and up.</summary>
    public static readonly StyledProperty<bool> ShowRankProperty = AvaloniaProperty.Register<TeamLogo, bool>(nameof(ShowRank), true);
    public const double RankMinSize = 36;
    public bool ShowRank { get => GetValue(ShowRankProperty); set => SetValue(ShowRankProperty, value); }

    public Team? Team { get => GetValue(TeamProperty); set => SetValue(TeamProperty, value); }
    public bool ShowText { get => GetValue(ShowTextProperty); set => SetValue(ShowTextProperty, value); }

    static TeamLogo()
    {
        AffectsRender<TeamLogo>(TeamProperty, ShowTextProperty, ShowRankProperty);
        WidthProperty.OverrideDefaultValue<TeamLogo>(48);
        HeightProperty.OverrideDefaultValue<TeamLogo>(48);
    }

    public static Color Parse(string hex) => Color.Parse(hex);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Graphics.LogoPackService.Changed += InvalidateVisual;
        CollegeRank.Changed += InvalidateVisual;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Graphics.LogoPackService.Changed -= InvalidateVisual;
        CollegeRank.Changed -= InvalidateVisual;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Logo pack image, fitted and centred, keeping its proportions.</summary>
    private bool DrawPackLogo(DrawingContext ctx, Team team)
    {
        if (Graphics.LogoPackService.BitmapFor(team) is not { } bmp) return false;
        var src = bmp.Size;
        if (src.Width <= 0 || src.Height <= 0) return false;
        double scale = Math.Min(Bounds.Width / src.Width, Bounds.Height / src.Height);
        double w = src.Width * scale, h = src.Height * scale;
        ctx.DrawImage(bmp, new Rect(0, 0, src.Width, src.Height), new Rect((Bounds.Width - w) / 2, (Bounds.Height - h) / 2, w, h));
        return true;
    }

    public override void Render(DrawingContext ctx)
    {
        var team = Team;
        if (team == null) return;
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size < 8) return;
        if (team.Division == "FIBA" && DrawFlag(ctx, team, size)) return;   // H416 (run 375): a nation's crest is its flag
        if (DrawPackLogo(ctx, team)) { DrawRank(ctx, team, size); return; }
        DrawCrest(ctx, team, size);
        DrawRank(ctx, team, size);
    }

    /// <summary>H416: a national team's flag (4:3); false without an image (Chinese Taipei), which keeps the crest.</summary>
    private bool DrawFlag(DrawingContext ctx, Team team, double size)
    {
        if (Hardwood.Core.International.Flags.Iso(team.Abbreviation) is not { } iso || FlagMark.Image(iso) is not { } bmp) return false;
        double fw = size, fh = fw * 3 / 4;
        var r = new Rect((Bounds.Width - fw) / 2, (Bounds.Height - fh) / 2, fw, fh);
        double round = size * 0.08;
        using (ctx.PushClip(new RoundedRect(r, round))) ctx.DrawImage(bmp, new Rect(bmp.Size), r);
        ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 1), new RoundedRect(r.Deflate(0.5), round));
        return true;
    }

    /// <summary>The Top 25 rank badge (#528): a dark rounded tag with the number, in the top-left corner.</summary>
    private void DrawRank(DrawingContext ctx, Team team, double size)
    {
        if (!ShowRank || size < RankMinSize || CollegeRank.For(team) is not { } rank) return;
        double h = Math.Round(size * 0.34), fs = h * 0.62;
        var text = new FormattedText(rank.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), fs, Brushes.White);
        double w = Math.Max(h, text.Width + h * 0.5);
        var r = new Rect(0, 0, w, h);
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 17, 24, 39)), new Pen(new SolidColorBrush(Color.FromRgb(250, 204, 21)), Math.Max(1, h * 0.07)), r, h * 0.3, h * 0.3);
        ctx.DrawText(text, new Point((w - text.Width) / 2, (h - text.Height) / 2));
    }

    private void DrawCrest(DrawingContext ctx, Team team, double size)
    {
        var cx = Bounds.Width / 2; var cy = Bounds.Height / 2;
        var primary = Parse(team.PrimaryColor);
        var secondary = Parse(team.SecondaryColor);
        var pb = new SolidColorBrush(primary);
        var sb = new SolidColorBrush(secondary);
        var outline = new Pen(new SolidColorBrush(Darken(primary, 0.45)), Math.Max(1, size * 0.045));

        Geometry shape = team.LogoStyle switch
        {
            1 => new EllipseGeometry(new Rect(cx - size / 2, cy - size / 2, size, size)),
            2 => Polygon(cx, cy, size / 2, 6, -Math.PI / 2),
            3 => Polygon(cx, cy, size / 2, 4, -Math.PI / 2),
            4 => Banner(cx, cy, size),
            _ => Shield(cx, cy, size),
        };

        ctx.DrawGeometry(pb, outline, shape);
        using (ctx.PushGeometryClip(shape))
        {
            // Motif: a diagonal sash in the secondary colour, plus a subtle highlight.
            var sash = new StreamGeometry();
            using (var g = sash.Open())
            {
                g.BeginFigure(new Point(cx - size * 0.6, cy + size * 0.05), true);
                g.LineTo(new Point(cx + size * 0.6, cy - size * 0.35));
                g.LineTo(new Point(cx + size * 0.6, cy - size * 0.15));
                g.LineTo(new Point(cx - size * 0.6, cy + size * 0.25));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(sb, null, sash);
            var hi = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(70, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.6) },
            };
            ctx.DrawGeometry(hi, null, shape);
        }

        if (ShowText && size >= 28)
        {
            // H149 (run 133): the letters shrink to fit inside the crest (four or five letters were clipped at the edges),
            // and an outline in the crest's dark shade keeps white text readable over a white stripe.
            var face = new Typeface("Inter", FontStyle.Normal, FontWeight.ExtraBold);
            double fs = size * 0.30;
            var probe = new FormattedText(team.Abbreviation, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, fs, Brushes.White);
            double room = size * 0.74;
            if (probe.Width > room) fs *= room / probe.Width;
            var text = new FormattedText(team.Abbreviation, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, fs, Brushes.White);
            var origin = new Point(cx - text.Width / 2, cy - text.Height / 2 + size * 0.02);
            var geo = text.BuildGeometry(origin);
            if (geo != null)
            {
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)), Math.Max(1.2, fs * 0.16), lineJoin: PenLineJoin.Round), geo);
                ctx.DrawGeometry(Brushes.White, null, geo);
            }
            else ctx.DrawText(text, origin);
        }
    }

    private static Color Darken(Color c, double f) => Color.FromRgb((byte)(c.R * (1 - f)), (byte)(c.G * (1 - f)), (byte)(c.B * (1 - f)));

    private static Geometry Polygon(double cx, double cy, double r, int n, double rot)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        for (int i = 0; i < n; i++)
        {
            var a = rot + i * 2 * Math.PI / n;
            var p = new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a));
            if (i == 0) c.BeginFigure(p, true); else c.LineTo(p);
        }
        c.EndFigure(true);
        return g;
    }

    private static Geometry Shield(double cx, double cy, double s)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        double w = s * 0.5, top = cy - s * 0.48, bottom = cy + s * 0.5;
        c.BeginFigure(new Point(cx - w, top), true);
        c.LineTo(new Point(cx + w, top));
        c.LineTo(new Point(cx + w, cy + s * 0.05));
        c.QuadraticBezierTo(new Point(cx + w, cy + s * 0.38), new Point(cx, bottom));
        c.QuadraticBezierTo(new Point(cx - w, cy + s * 0.38), new Point(cx - w, cy + s * 0.05));
        c.EndFigure(true);
        return g;
    }

    private static Geometry Banner(double cx, double cy, double s)
    {
        var g = new StreamGeometry();
        using var c = g.Open();
        double w = s * 0.5, top = cy - s * 0.46, bottom = cy + s * 0.5;
        c.BeginFigure(new Point(cx - w, top), true);
        c.LineTo(new Point(cx + w, top));
        c.LineTo(new Point(cx + w, bottom));
        c.LineTo(new Point(cx, bottom - s * 0.18));
        c.LineTo(new Point(cx - w, bottom));
        c.EndFigure(true);
        return g;
    }
}
