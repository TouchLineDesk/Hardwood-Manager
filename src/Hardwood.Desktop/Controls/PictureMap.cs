using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Visual run V14, out of V12's campus map: a drawn place on screen. The picture is kept as a bitmap and painted again only when what it shows, the hour, the size or a logo changes, with a gold marker over the building picked and a white one over
/// the one under the mouse. As wide as it is given, in the picture's own shape. Buildings are numbers here; the campus and the block give them names.
/// </summary>
public abstract class PictureMap : Control
{
    public static readonly StyledProperty<bool> NightProperty = AvaloniaProperty.Register<PictureMap, bool>(nameof(Night));
    public bool Night { get => GetValue(NightProperty); set => SetValue(NightProperty, value); }
    static PictureMap() { AffectsRender<PictureMap>(NightProperty); ClipToBoundsProperty.OverrideDefaultValue<PictureMap>(true); }

    /// <summary>What is drawn (the same object draws the same picture), or null for nothing.</summary>
    protected abstract object? Shown { get; }
    protected abstract int? PickedSpot { get; set; }
    protected abstract void Draw(DrawingContext g);
    protected abstract Point TopOf(int spot);
    protected abstract int? SpotAt(Point p);
    /// <summary>The club's logo file and its version, when the picture has its crest on a roof.</summary>
    protected abstract string LogoStamp { get; }
    protected abstract void Failed(Exception e);

    private static readonly Lazy<Cursor> Hand = new(() => new Cursor(StandardCursorType.Hand));
    private int? _over; private RenderTargetBitmap? _bmp; private (object?, bool, PixelSize, string) _key;
    /// <summary>How often the picture has been painted (tests: picking a building paints nothing new).</summary>
    public int Painted { get; private set; }

    protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? PlacePainter.W : s.Width; return new(w, w * PlacePainter.H / PlacePainter.W); }

    public override void Render(DrawingContext ctx)
    {
        if (Shown is not { } r || Bounds.Width < 40) return;
        try
        {
            double dpi = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1, k = Bounds.Width / PlacePainter.W;
            if (this.TransformToVisual((Visual?)TopLevel.GetTopLevel(this) ?? this) is { } m) dpi *= Math.Max(.5, Math.Abs(m.M11));   // the text-size setting scales the whole window
            var px = new PixelSize(Math.Max(1, (int)Math.Round(Bounds.Width * dpi)), Math.Max(1, (int)Math.Round(Bounds.Width * dpi * PlacePainter.H / PlacePainter.W)));
            string stamp = LogoStamp;
            if (_bmp == null || !ReferenceEquals(_key.Item1, r) || (_key.Item2, _key.Item3, _key.Item4) != (Night, px, stamp))
            {
                _key = (r, Night, px, stamp);   // before the paint: one that fails isn't tried again until something changes
                _bmp?.Dispose(); _bmp = new RenderTargetBitmap(px, new Vector(96, 96)); double s = px.Width / PlacePainter.W;
                using (var g = _bmp.CreateDrawingContext()) using (g.PushTransform(Matrix.CreateScale(s, s))) Draw(g);
                Painted++;
            }
            ctx.DrawImage(_bmp, new Rect(0, 0, px.Width, px.Height), new Rect(0, 0, Bounds.Width, Bounds.Width * PlacePainter.H / PlacePainter.W));
            using (ctx.PushTransform(Matrix.CreateScale(k, k)))
            {
                if (_over is { } o && o != PickedSpot) Marker(ctx, TopOf(o), "#FFFFFF", .75);
                if (PickedSpot is { } p) Marker(ctx, TopOf(p), "#F2B632", 1);
            }
        }
        catch (Exception e) { Failed(e); }
    }

    private static void Marker(DrawingContext ctx, Point p, string c, double a)
    {
        void Tri(string ink, double half, double up, double down) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(p.X - half, p.Y - up), true); x.LineTo(new Point(p.X + half, p.Y - up)); x.LineTo(new Point(p.X, p.Y - down)); x.EndFigure(true); } ctx.DrawGeometry(new SolidColorBrush(Color.Parse(ink), a), null, g); }
        Tri("#0B0F14", 17, 42, 14); Tri(c, 11, 38.5, 20);
    }

    private int? Under(PointerEventArgs e) => Shown != null && Bounds.Width > 0 ? SpotAt(e.GetPosition(this) * (PlacePainter.W / Bounds.Width)) : null;
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); Over(Under(e)); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); Over(null); }
    private void Over(int? s) { if (s == _over) return; _over = s; Cursor = s == null ? null : Hand.Value; InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { PickedSpot = Under(e); e.Handled = true; } }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Graphics.LogoPackService.Changed += Repaint; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Graphics.LogoPackService.Changed -= Repaint; _bmp?.Dispose(); _bmp = null; }
    private void Repaint() => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);
}
