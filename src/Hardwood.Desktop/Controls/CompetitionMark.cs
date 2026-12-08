using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 357: a competition's mark at a given height: its logo from the player's logo pack, or a drawn badge (its letters on
/// its colour, with a second line when there's room). With <see cref="LogoNames"/> instead of a brand (a round, a division) it
/// shows a logo or takes no room at all. Looked up as it draws, like <see cref="TeamLogo"/>.</summary>
public sealed class CompetitionMark : Control
{
    public static readonly StyledProperty<CompetitionBrand?> BrandProperty = AvaloniaProperty.Register<CompetitionMark, CompetitionBrand?>(nameof(Brand));
    public static readonly StyledProperty<string> LogoNamesProperty = AvaloniaProperty.Register<CompetitionMark, string>(nameof(LogoNames), "");
    public static readonly StyledProperty<double> SizeProperty = AvaloniaProperty.Register<CompetitionMark, double>(nameof(Size), 20);
    public CompetitionBrand? Brand { get => GetValue(BrandProperty); set => SetValue(BrandProperty, value); }
    public string LogoNames { get => GetValue(LogoNamesProperty); set => SetValue(LogoNamesProperty, value); }
    public double Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    static CompetitionMark()
    {
        AffectsRender<CompetitionMark>(BrandProperty, LogoNamesProperty, SizeProperty);
        AffectsMeasure<CompetitionMark>(BrandProperty, LogoNamesProperty, SizeProperty);
        BrandProperty.Changed.AddClassHandler<CompetitionMark>((m, _) => ToolTip.SetTip(m, m.Brand?.Title));
    }

    /// <summary>From this height the badge has its second line and the full letters.</summary>
    public const double BigFrom = 36;
    private bool Big => Size >= BigFrom;

    private void OnPack() { InvalidateMeasure(); InvalidateVisual(); }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Graphics.LogoPackService.Changed += OnPack; OnPack(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Graphics.LogoPackService.Changed -= OnPack; base.OnDetachedFromVisualTree(e); }

    private Avalonia.Media.Imaging.Bitmap? Logo => CourtLogos.Named(Brand?.Names ?? LogoNames ?? "").Image;
    private static FormattedText T(string s, double size, IBrush ink) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), size, ink);
    private (FormattedText Top, FormattedText? Line) Letters(CompetitionBrand b)
    {
        var ink = new SolidColorBrush(Color.Parse(b.Ink));
        return Big ? (T(b.Text, Size * 0.31, ink), b.Line.Length > 0 ? T(b.Line, Math.Max(9, Size * 0.18), ink) : null) : (T(b.Small, Math.Max(9, Size * 0.5), ink), null);
    }

    protected override Size MeasureOverride(Size available)
    {
        if (Logo is { } logo) return new Size(Math.Ceiling(Math.Clamp(Size * logo.Size.Width / Math.Max(1, logo.Size.Height), Size * 0.8, Size * 2)), Size);
        if (Brand is not { } b) return default;
        var (top, line) = Letters(b);
        return new Size(Math.Ceiling(Math.Max(Big ? Size : Size * 1.4, Math.Max(top.Width, line?.Width ?? 0) + (Big ? 12 : 8))), Size);
    }

    public override void Render(DrawingContext ctx)
    {
        var box = new Rect(Bounds.Size);
        if (box.Width < 4 || box.Height < 4) return;
        double r = Big ? 8 : 4;
        if (Logo is { } logo)
        {
            // A dark logo would vanish on the dark page, so it gets a light plate.
            bool plate = Graphics.LogoPackService.IsDark(logo);
            if (plate) ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#F2F4F8")), null, box, r, r);
            using var smooth = ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Avalonia.Media.Imaging.BitmapInterpolationMode.MediumQuality });
            ctx.DrawImage(logo, new Rect(logo.Size), CourtLogos.Fit(logo, plate ? box.Deflate(Big ? 4 : 2) : box));
            return;
        }
        if (Brand is not { } b) return;
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(b.Back)), new Pen(new SolidColorBrush(Color.Parse("#6B7383")), 1), box.Deflate(0.5), r, r);
        var (top, line) = Letters(b);
        double h = top.Height + (line?.Height ?? 0), y = (box.Height - h) / 2;
        ctx.DrawText(top, new Point((box.Width - top.Width) / 2, y));
        if (line != null) ctx.DrawText(line, new Point((box.Width - line.Width) / 2, y + top.Height));
    }
}
