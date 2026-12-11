using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 392 (I1): an invitational's original crest, as in Danny's approved mock-up: a badge in the event's main colour, a ring and
/// the event's line drawing in its trim colour (<see cref="CollegeWorld.CrestPaths"/>, drawn on a 52 × 52 box, symbol at 24 × 24).
/// I3 (host your own): the badge can be a circle, shield, hexagon, diamond or square, and an uploaded logo replaces the drawing
/// (read from <see cref="LogoFolder"/>; a logo that's gone falls back to the crest).
/// </summary>
public sealed class InvitationalCrest : Control
{
    public static readonly StyledProperty<InvitationalEvent?> EventProperty = AvaloniaProperty.Register<InvitationalCrest, InvitationalEvent?>(nameof(Event));
    public InvitationalEvent? Event { get => GetValue(EventProperty); set => SetValue(EventProperty, value); }

    static InvitationalCrest() => AffectsRender<InvitationalCrest>(EventProperty);

    /// <summary>Where uploaded event logos live (the careers folder's "Event logos"; set by the shell, tests point it elsewhere).</summary>
    public static string? LogoFolder { get; set; }

    private static readonly Dictionary<string, Geometry> Shapes = new();
    private static readonly Dictionary<string, Bitmap?> Logos = new();

    /// <summary>The extra symbols the builder offers beyond the ten events' own (24 × 24 line drawings).</summary>
    private static readonly Dictionary<string, string> Extra = new()
    {
        ["star"] = "M12 3l2.6 5.8 6.4.6-4.8 4.3 1.4 6.3L12 16.8 6.4 20l1.4-6.3L3 9.4l6.4-.6z",
        ["flame"] = "M12 21c-4 0-6-2.7-6-6 0-4 4-6 4-10 3 2 4 4 4 6 1-1 1.5-2 1.5-3 2 2 2.5 4.5 2.5 7 0 3.3-2 6-6 6z",
    };

    /// <summary>A badge outline on a 52 × 52 box (centre 26, 26; radius 25).</summary>
    private static Geometry Badge(string shape) => shape switch
    {
        "shield" => Geometry.Parse("M4 4h44v22c0 12-10 20-22 24C14 46 4 38 4 26z"),
        "hexagon" => Geometry.Parse("M26 1l22 12.5v25L26 51 4 38.5v-25z"),
        "diamond" => Geometry.Parse("M26 1l25 25-25 25L1 26z"),
        "square" => Geometry.Parse("M4 1h44a3 3 0 0 1 3 3v44a3 3 0 0 1-3 3H4a3 3 0 0 1-3-3V4a3 3 0 0 1 3-3z"),
        _ => new EllipseGeometry(new Rect(1, 1, 50, 50)),
    };

    private static Geometry Inner(string shape) => shape switch
    {
        "shield" => Geometry.Parse("M8 8h36v18c0 9.5-8 16-18 19.5C16 42 8 35.5 8 26z"),
        "hexagon" => Geometry.Parse("M26 5.5l18 10.2v20.6L26 46.5 8 36.3V15.7z"),
        "diamond" => Geometry.Parse("M26 6l20 20-20 20L6 26z"),
        "square" => Geometry.Parse("M8 5h36a3 3 0 0 1 3 3v36a3 3 0 0 1-3 3H8a3 3 0 0 1-3-3V8a3 3 0 0 1 3-3z"),
        _ => new EllipseGeometry(new Rect(5, 5, 42, 42)),
    };

    public static Bitmap? LogoOf(string? file)
    {
        if (file == null || LogoFolder == null || Path.GetFileName(file) != file) return null; // a bare file name in the logo folder only
        if (Logos.TryGetValue(file, out var have)) return have;
        Bitmap? bmp = null;
        try { var path = Path.Combine(LogoFolder, file); if (File.Exists(path)) bmp = new Bitmap(path); } catch (Exception) { bmp = null; }
        Logos[file] = bmp;
        return bmp;
    }

    public override void Render(DrawingContext ctx)
    {
        if (Event is not { } e) return;
        double size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0) return;
        double k = size / 52.0;
        var main = new SolidColorBrush(Color.Parse(e.Main));
        var trim = Color.Parse(e.Trim);
        using (ctx.PushTransform(Matrix.CreateScale(k, k)))
        {
            ctx.DrawGeometry(main, null, Badge(e.Shape));
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(trim), 1.8), Inner(e.Shape));
        }
        if (LogoOf(e.Logo) is { } logo)
        {
            // The logo inside the ring, kept to its own proportions.
            double box = 30 * k, w = logo.Size.Width, h = logo.Size.Height, s = box / Math.Max(w, h);
            var dest = new Rect(size / 2 - w * s / 2, size / 2 - h * s / 2, w * s, h * s);
            ctx.DrawImage(logo, new Rect(0, 0, logo.PixelSize.Width, logo.PixelSize.Height), dest);
            return;
        }
        string? data = CollegeWorld.CrestPaths.TryGetValue(e.Symbol, out var d) ? d : Extra.GetValueOrDefault(e.Symbol);
        if (data == null) return;
        if (!Shapes.TryGetValue(e.Symbol, out var g)) Shapes[e.Symbol] = g = Geometry.Parse(data);
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(14 * k, 14 * k)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(trim), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
    }
}
