using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V12: the campus on screen: <see cref="CampusPainter"/>'s picture, kept as a bitmap and painted again only when the campus, the hour, the size or a logo changes, with a gold marker over the building picked and a white one over the
/// one under the mouse. As wide as it is given, in the picture's own shape.</summary>
public sealed class CampusMap : Control
{
    public static readonly StyledProperty<CampusRead?> ReadProperty = AvaloniaProperty.Register<CampusMap, CampusRead?>(nameof(Read));
    public static readonly StyledProperty<bool> NightProperty = AvaloniaProperty.Register<CampusMap, bool>(nameof(Night));
    public static readonly StyledProperty<CampusSpot?> PickedProperty = AvaloniaProperty.Register<CampusMap, CampusSpot?>(nameof(Picked), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public CampusRead? Read { get => GetValue(ReadProperty); set => SetValue(ReadProperty, value); }
    public bool Night { get => GetValue(NightProperty); set => SetValue(NightProperty, value); }
    public CampusSpot? Picked { get => GetValue(PickedProperty); set => SetValue(PickedProperty, value); }
    static CampusMap() { AffectsRender<CampusMap>(ReadProperty, NightProperty, PickedProperty); ClipToBoundsProperty.OverrideDefaultValue<CampusMap>(true); }

    private static readonly Lazy<Cursor> Hand = new(() => new Cursor(StandardCursorType.Hand));
    private CampusSpot? _over; private RenderTargetBitmap? _bmp; private (CampusRead?, bool, PixelSize, string) _key;
    /// <summary>How often the picture has been painted (tests: picking a building paints nothing new), and the last error.</summary>
    public int Painted { get; private set; }
    public static string? LastRenderError { get; private set; }
    public static void ForgetError() => LastRenderError = null;

    protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? CampusPainter.W : s.Width; return new(w, w * CampusPainter.H / CampusPainter.W); }

    public override void Render(DrawingContext ctx)
    {
        if (Read is not { } r || Bounds.Width < 40) return;
        try
        {
            double dpi = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1, k = Bounds.Width / CampusPainter.W;
            if (this.TransformToVisual((Visual?)TopLevel.GetTopLevel(this) ?? this) is { } m) dpi *= Math.Max(.5, Math.Abs(m.M11));   // the text-size setting scales the whole window
            var px = new PixelSize(Math.Max(1, (int)Math.Round(Bounds.Width * dpi)), Math.Max(1, (int)Math.Round(Bounds.Width * dpi * CampusPainter.H / CampusPainter.W)));
            var key = (r, Night, px, r.Arena >= 4 ? CourtLogos.For(r.Program).Stamp : "");
            if (_bmp == null || !ReferenceEquals(_key.Item1, r) || (_key.Item2, _key.Item3, _key.Item4) != (key.Night, key.px, key.Item4))
            {
                _key = key;   // before the paint: one that fails isn't tried again until something changes
                _bmp?.Dispose(); _bmp = new RenderTargetBitmap(px, new Vector(96, 96)); double s = px.Width / CampusPainter.W;
                using (var g = _bmp.CreateDrawingContext()) using (g.PushTransform(Matrix.CreateScale(s, s))) CampusPainter.Paint(g, r, Night);
                Painted++;
            }
            ctx.DrawImage(_bmp, new Rect(0, 0, px.Width, px.Height), new Rect(0, 0, Bounds.Width, Bounds.Width * CampusPainter.H / CampusPainter.W));
            using (ctx.PushTransform(Matrix.CreateScale(k, k)))
            {
                if (_over is { } o && o != Picked) Marker(ctx, CampusPainter.BlockOf(r, o).Top, "#FFFFFF", .75);
                if (Picked is { } p) Marker(ctx, CampusPainter.BlockOf(r, p).Top, "#F2B632", 1);
            }
        }
        catch (Exception e) { LastRenderError = e.ToString(); Hardwood.Core.Diagnostics.Log.Caught("CampusMap", e); }
    }

    private static void Marker(DrawingContext ctx, Point p, string c, double a)
    {
        void Tri(string ink, double half, double up, double down) { var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(p.X - half, p.Y - up), true); x.LineTo(new Point(p.X + half, p.Y - up)); x.LineTo(new Point(p.X, p.Y - down)); x.EndFigure(true); } ctx.DrawGeometry(new SolidColorBrush(Color.Parse(ink), a), null, g); }
        Tri("#0B0F14", 17, 42, 14); Tri(c, 11, 38.5, 20);
    }

    private CampusSpot? Under(PointerEventArgs e) => Read is { } r && Bounds.Width > 0 ? CampusPainter.At(r, e.GetPosition(this) * (CampusPainter.W / Bounds.Width)) : null;
    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); Over(Under(e)); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); Over(null); }
    private void Over(CampusSpot? s) { if (s == _over) return; _over = s; Cursor = s == null ? null : Hand.Value; InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { Picked = Under(e); e.Handled = true; } }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Graphics.LogoPackService.Changed += Repaint; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Graphics.LogoPackService.Changed -= Repaint; _bmp?.Dispose(); _bmp = null; }
    private void Repaint() => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);
}
