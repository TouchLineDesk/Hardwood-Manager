using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.Presentation;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 356: a TV channel's bug: its logo from the player's logo pack (a file named after the channel or its code), or
/// its letters on its own colour. Looked up as it draws, like <see cref="TeamLogo"/>, so a rescan never leaves a stale image.</summary>
public sealed class NetworkMark : Control
{
    public static readonly StyledProperty<BroadcastPackage?> PackageProperty = AvaloniaProperty.Register<NetworkMark, BroadcastPackage?>(nameof(Package));
    public static readonly StyledProperty<double> FontSizeProperty = AvaloniaProperty.Register<NetworkMark, double>(nameof(FontSize), 13);
    public BroadcastPackage? Package { get => GetValue(PackageProperty); set => SetValue(PackageProperty, value); }
    public double FontSize { get => GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
    static NetworkMark() { AffectsRender<NetworkMark>(PackageProperty, FontSizeProperty); AffectsMeasure<NetworkMark>(PackageProperty, FontSizeProperty); }

    /// <summary>The names a channel's logo file may have.</summary>
    public static string Names(BroadcastPackage p) => $"{p.Name}|{p.Code}";

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Graphics.LogoPackService.Changed += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { Graphics.LogoPackService.Changed -= InvalidateVisual; base.OnDetachedFromVisualTree(e); }

    private FormattedText Letters(BroadcastPackage p) => new(p.Code, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), FontSize, new SolidColorBrush(Color.Parse(p.NetInk)));
    protected override Size MeasureOverride(Size available)
    {
        if (Package is not { } p) return default;
        var t = Letters(p);
        return new Size(Math.Ceiling(Math.Max(FontSize * 3.6, t.Width + FontSize * 1.2)), Math.Ceiling(t.Height + FontSize * 0.5));
    }
    public override void Render(DrawingContext ctx)
    {
        if (Package is not { } p) return;
        var box = new Rect(Bounds.Size);
        double r = p.Rounded ? 5 : 2;
        ctx.DrawRectangle(new SolidColorBrush(Color.Parse(p.NetBack)), new Pen(new SolidColorBrush(Color.Parse("#6B7383")), 1), box.Deflate(0.5), r, r);
        if (CourtLogos.Named(Names(p)).Image is { } logo) { ctx.DrawImage(logo, new Rect(logo.Size), CourtLogos.Fit(logo, box.Deflate(3))); return; }
        var t = Letters(p);
        ctx.DrawText(t, new Point((box.Width - t.Width) / 2, (box.Height - t.Height) / 2));
    }
}
