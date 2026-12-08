using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Model;

namespace Hardwood.Desktop.Controls;

/// <summary>A club's crest: its logo file, or the emblem the game draws for it (<see cref="ClubCrest"/>).</summary>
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
        // Run 376: smooth (with mipmaps): a 300 px logo at 24 px was jagged.
        using var smooth = ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Avalonia.Media.Imaging.BitmapInterpolationMode.MediumQuality });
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

    /// <summary>Run 376: the club's own emblem on a badge, for a club with no logo file.</summary>
    private void DrawCrest(DrawingContext ctx, Team team, double size) =>
        ClubCrest.Draw(ctx, team, new Rect((Bounds.Width - size) / 2, (Bounds.Height - size) / 2, size, size), ShowText);
}
