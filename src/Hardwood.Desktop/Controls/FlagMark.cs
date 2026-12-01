using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.International;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Danny's Dec 1 note <c>-flags</c> (run 280): a nation's flag, from a FIBA code ("ESP") or a nationality ("Spain"). 4:3, with a
/// hairline edge so white flags read on a white panel. A nation without a flag image (Chinese Taipei, #1352, or a nationality the game
/// doesn't know) draws its code on a plain chip instead, so a row never loses its mark. The tooltip names the nation.
/// </summary>
public sealed class FlagMark : Control
{
    public static readonly StyledProperty<string?> NationProperty = AvaloniaProperty.Register<FlagMark, string?>(nameof(Nation));

    /// <summary>A FIBA code or a nationality.</summary>
    public string? Nation { get => GetValue(NationProperty); set => SetValue(NationProperty, value); }

    static FlagMark()
    {
        AffectsRender<FlagMark>(NationProperty);
        WidthProperty.OverrideDefaultValue<FlagMark>(20);
        HeightProperty.OverrideDefaultValue<FlagMark>(15);
    }

    /// <summary>Hidden until a nation arrives: a binding that delivers null (the default) raises no change (review of PR #351).</summary>
    public FlagMark() => IsVisible = false;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NationProperty)
        {
            var n = Flags.Resolve(Nation);
            ToolTip.SetTip(this, n?.Name ?? (string.IsNullOrWhiteSpace(Nation) ? null : Nation));
            IsVisible = !string.IsNullOrWhiteSpace(Nation);
        }
    }

    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.Ordinal);

    /// <summary>The embedded PNG for an ISO code, loaded once; null when missing.</summary>
    public static Bitmap? Image(string iso)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(iso, out var b)) return b;
            try
            {
                using var st = typeof(FlagMark).Assembly.GetManifestResourceStream($"Flags.{iso}.png");
                b = st == null ? null : new Bitmap(st);
            }
            catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("FlagMark.Image", e); b = null; }
            Cache[iso] = b;
            return b;
        }
    }

    /// <summary>True when the nation's flag image is in the app (tests read it).</summary>
    public static bool HasImage(string? codeOrNationality) => Flags.Iso(codeOrNationality) is { } iso && Image(iso) != null;

    private static readonly IBrush Chip = new SolidColorBrush(Color.Parse("#3A4250"));
    private static readonly IPen Edge = new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 1);

    public override void Render(DrawingContext ctx)
    {
        if (string.IsNullOrWhiteSpace(Nation)) return;
        // Fit a 4:3 box in the bounds, centred.
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 4 || h < 3) return;
        double fw = Math.Min(w, h * 4 / 3), fh = fw * 3 / 4;
        var r = new Rect((w - fw) / 2, (h - fh) / 2, fw, fh);
        var bmp = Flags.Iso(Nation) is { } iso ? Image(iso) : null;
        if (bmp != null)
        {
            using (ctx.PushClip(new RoundedRect(r, 2)))
                ctx.DrawImage(bmp, new Rect(bmp.Size), r);
            ctx.DrawRectangle(null, Edge, new RoundedRect(r.Deflate(0.5), 2));
            return;
        }
        ctx.DrawRectangle(Chip, null, new RoundedRect(r, 2));
        string code = Flags.Resolve(Nation)?.Code ?? Nation!.Trim();
        if (code.Length > 3) code = code[..3].ToUpperInvariant();
        var ft = new FormattedText(code, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), Math.Max(6, fh * 0.5), Brushes.White);
        ctx.DrawText(ft, new Point(r.X + (fw - ft.Width) / 2, r.Y + (fh - ft.Height) / 2));
    }
}
