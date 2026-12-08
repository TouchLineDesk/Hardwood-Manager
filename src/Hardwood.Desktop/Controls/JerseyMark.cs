using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.Graphics;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// O1 (run 328): a basketball kit drawn in code from a club's colours: a tank top with the name and a number, and (run 376)
/// the shorts and eight cuts (<see cref="KitCut"/>), so clubs in the same colours don't wear the same kit. With a
/// <see cref="Photo"/> (the player's own kit file) it shows that instead. The ink for the text is picked for contrast
/// against the body (run 301's rule).
/// </summary>
public sealed class JerseyMark : Control
{
    public static readonly StyledProperty<Color> BodyProperty = AvaloniaProperty.Register<JerseyMark, Color>(nameof(Body), Colors.White);
    public static readonly StyledProperty<Color> TrimProperty = AvaloniaProperty.Register<JerseyMark, Color>(nameof(Trim), Colors.Navy);
    public static readonly StyledProperty<string> WordProperty = AvaloniaProperty.Register<JerseyMark, string>(nameof(Word), "");
    public static readonly StyledProperty<string> NumberProperty = AvaloniaProperty.Register<JerseyMark, string>(nameof(Number), "1");
    public static readonly StyledProperty<KitCut> CutProperty = AvaloniaProperty.Register<JerseyMark, KitCut>(nameof(Cut));
    public static readonly StyledProperty<bool> ShortsProperty = AvaloniaProperty.Register<JerseyMark, bool>(nameof(Shorts));
    public static readonly StyledProperty<Bitmap?> PhotoProperty = AvaloniaProperty.Register<JerseyMark, Bitmap?>(nameof(Photo));

    public Color Body { get => GetValue(BodyProperty); set => SetValue(BodyProperty, value); }
    public Color Trim { get => GetValue(TrimProperty); set => SetValue(TrimProperty, value); }
    public string Word { get => GetValue(WordProperty); set => SetValue(WordProperty, value); }
    public string Number { get => GetValue(NumberProperty); set => SetValue(NumberProperty, value); }
    public KitCut Cut { get => GetValue(CutProperty); set => SetValue(CutProperty, value); }
    public bool Shorts { get => GetValue(ShortsProperty); set => SetValue(ShortsProperty, value); }
    public Bitmap? Photo { get => GetValue(PhotoProperty); set => SetValue(PhotoProperty, value); }

    static JerseyMark() => AffectsRender<JerseyMark>(BodyProperty, TrimProperty, WordProperty, NumberProperty, CutProperty, ShortsProperty, PhotoProperty);

    // Pens and brushes are made per render, not in a static field: a Pen is thread-bound, and a static one made off the UI
    // thread (a test reading InkOn first) poisons the type.
    private static readonly Color EdgeColour = Color.FromArgb(150, 0, 0, 0);

    /// <summary>Relative brightness (0–1) of a colour, for picking an ink that reads on it.</summary>
    public static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    /// <summary>The ink for text on a body: the trim if it stands apart from the body, else black or white.</summary>
    public static Color InkOn(Color body, Color trim) =>
        Math.Abs(Luma(body) - Luma(trim)) >= 0.35 ? trim : Luma(body) > 0.55 ? Color.Parse("#111418") : Colors.White;

    private static double Width0(Bitmap b) { try { return b.Size.Width; } catch (Exception) { return 0; } }

    private const string Bottoms = "M11 124Q50 131 89 124L97 214Q76 220 55 215L50 174L45 215Q24 220 3 214Z";
    private static string Top(bool vee) => $"M30 4L38 2{(vee ? "L50 26L62 2" : "Q50 34 62 2")}L70 4Q70 32 90 42L92 116Q50 123 8 116L10 42Q30 32 30 4Z";

    public override void Render(DrawingContext ctx)
    {
        var b = Bounds.Size;
        if (b.Width < 8 || b.Height < 8) return;
        // A pack reload disposes its images while a page may still hold one: the drawn kit shows until the page is rebuilt.
        if (Photo is { } photo && Width0(photo) > 0)
        {
            // The kit icons (190 x 433) have wide empty margins: show the kit itself, at the drawn kits' size.
            var src = photo.PixelSize is { Width: 190, Height: 433 } ? new Rect(20, 94, 150, 294) : new Rect(photo.Size);
            double k = Math.Min(b.Width / src.Width, b.Height / src.Height);
            double w = src.Width * k, h = src.Height * k;
            using var smooth = ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Avalonia.Media.Imaging.BitmapInterpolationMode.MediumQuality });
            ctx.DrawImage(photo, src, new Rect((b.Width - w) / 2, (b.Height - h) / 2, w, h));
            return;
        }
        // The design box is 100 × 120 (the top), or 100 × 220 with the shorts, scaled uniformly and centred.
        double tall = Shorts ? 220 : 120, s = Math.Min(b.Width / 100, b.Height / tall);
        using var _ = ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation((b.Width - 100 * s) / 2, (b.Height - tall * s) / 2));

        var body = new SolidColorBrush(Body);
        // A trim that vanishes into the body (white on white) falls back to the ink.
        var ink = InkOn(Body, Trim);
        var trim = new SolidColorBrush(Math.Abs(Luma(Body) - Luma(Trim)) < 0.06 ? ink : Trim);
        var edge = new Pen(new SolidColorBrush(EdgeColour), 1.4);
        var fold = new Pen(new SolidColorBrush(Color.FromArgb(22, 0, 0, 0)), 5);
        bool vee = Cut is KitCut.SidePanel or KitCut.Yoke or KitCut.Slash;
        void Piece(string shape, string pattern, double line, string folds)
        {
            var g = Geometry.Parse(shape);
            ctx.DrawGeometry(body, null, g);
            using (ctx.PushGeometryClip(g))
            {
                if (pattern.Length > 0) ctx.DrawGeometry(line > 0 ? null : trim, line > 0 ? new Pen(trim, line) : null, Geometry.Parse(pattern));
                ctx.DrawGeometry(null, fold, Geometry.Parse(folds));
            }
            ctx.DrawGeometry(null, edge, g);
        }
        const string pins = "M14 0V220M22 0V220M30 0V220M38 0V220M46 0V220M54 0V220M62 0V220M70 0V220M78 0V220M86 0V220";
        if (Shorts)
        {
            var (pattern, line) = Cut switch
            {
                KitCut.Hem => ("M0 202Q25 208 50 203Q75 208 100 202M0 209Q25 215 50 210Q75 215 100 209", 2.8),
                KitCut.Pinstripe => (pins, 0.8),
                KitCut.SidePanel => ("M0 120H20L15 220H0ZM100 120H80L85 220H100Z", 0.0),
                KitCut.Yoke => ("M0 208L26 200L50 208L74 200L100 208V222H0Z", 0),
                KitCut.Strata => ("M0 196H26L30 200H44V205H29L25 201H0ZM100 196H74L70 200H56V205H71L75 201H100Z", 0),
                KitCut.Slash => ("M0 184L22 222H0ZM100 184L78 222H100Z", 0),
                KitCut.Hoops => ("M0 196Q50 204 100 196V206Q50 214 0 206Z", 0),
                _ => ("M6 124H13L8 218H0ZM94 124H87L92 218H100Z", 0),
            };
            Piece(Bottoms, pattern, line, "M22 134Q32 170 26 216M78 134Q68 170 74 216");
            using (ctx.PushGeometryClip(Geometry.Parse(Bottoms))) ctx.DrawGeometry(null, new Pen(trim, 9), Geometry.Parse("M8 126Q50 134 92 126"));
        }
        var (shirt, width) = Cut switch
        {
            KitCut.Hem => ("M4 104Q50 111 96 104M4 111Q50 118 96 111", 2.8),
            KitCut.Pinstripe => (pins, 0.8),
            KitCut.SidePanel => ("M0 36L19 60V124H0ZM100 36L81 60V124H100Z", 0.0),
            KitCut.Yoke => ("M0 0H100V35L50 45L0 35Z", 0),
            KitCut.Strata => ("M0 96H36L42 100H58L64 96H100V100H64L58 104H42L36 100H0ZM0 106H36L42 110H58L64 106H100V124H0Z", 0),
            KitCut.Slash => ("M0 112L100 92V99L0 119ZM0 124L100 104V110L30 124Z", 0),
            KitCut.Hoops => ("M0 98Q50 105 100 98V103Q50 110 0 103ZM0 108Q50 115 100 108V124H0Z", 0),
            _ => ("M8 46H14V118H6ZM92 46H86V118H94Z", 0),
        };
        Piece(Top(vee), shirt, width, "M24 62Q32 90 26 118M76 62Q68 90 74 118");
        // The neck and the arm holes (the body's colour on a yoke, which is already the trim's).
        using (ctx.PushGeometryClip(Geometry.Parse(Top(vee))))
            ctx.DrawGeometry(null, new Pen(Cut == KitCut.Yoke ? body : trim, 5), Geometry.Parse($"M38 2{(vee ? "L50 26L62 2" : "Q50 34 62 2")}M30 4Q30 32 10 42M70 4Q70 32 90 42"));

        var inkBrush = new SolidColorBrush(ink);
        var halo = Cut == KitCut.Pinstripe ? new Pen(body, 3.5, lineJoin: PenLineJoin.Round) : null;
        void Line(string text, double size, double room, double y)
        {
            if (text.Length == 0) return;
            var t = new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), size, inkBrush);
            if (t.Width > room) t.SetFontSize(size * room / t.Width);
            var at = new Point(50 - t.Width / 2, y - t.Height / 2);
            if (halo != null && t.BuildGeometry(at) is { } g) ctx.DrawGeometry(null, halo, g);
            ctx.DrawText(t, at);
        }
        Line(Word.ToUpperInvariant(), 14, 58, 55);
        Line(Number, 32, 60, 79);
    }
}
