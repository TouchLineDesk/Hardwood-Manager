using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Views;

/// <summary>Run 359: a studio show, as drawn. The picture is as big as the width and <see cref="Room"/> (the height the host page can
/// give) allow; the rail sits beside it when there's width for both, else under it (or away, in the live game).</summary>
public partial class StudioDeskView : UserControl
{
    /// <summary>The rail's width, the gap to it, and the smallest picture that still leaves the rail beside it.</summary>
    public const double RailWidth = 320, Gap = 12, BesideFrom = 420;
    /// <summary>The camera row, the controls and the package strip under the picture.</summary>
    public const double UnderPicture = 124;
    private const double Zoom = 2.2;

    public static readonly StyledProperty<double> RoomProperty = AvaloniaProperty.Register<StudioDeskView, double>(nameof(Room), double.PositiveInfinity);
    /// <summary>The height this view may take with the rail beside the picture.</summary>
    public double Room { get => GetValue(RoomProperty); set => SetValue(RoomProperty, value); }
    /// <summary>In the live game there's no page to scroll: a narrow desk has no rail and no package strip.</summary>
    public static readonly StyledProperty<bool> InGameProperty = AvaloniaProperty.Register<StudioDeskView, bool>(nameof(InGame));
    public bool InGame { get => GetValue(InGameProperty); set => SetValue(InGameProperty, value); }
    /// <summary>The page's own way on (Tip off), at the end of the controls.</summary>
    public static readonly StyledProperty<object?> GoProperty = AvaloniaProperty.Register<StudioDeskView, object?>(nameof(Go));
    public object? Go { get => GetValue(GoProperty); set => SetValue(GoProperty, value); }

    private DeskReelViewModel? _vm;

    public StudioDeskView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        Frame.SizeChanged += (_, _) => Direct();
        LowerThird.SizeChanged += (_, _) => Place();
        DetachedFromVisualTree += (_, _) => _vm?.StopAutorun();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GoProperty && GoSlot != null) GoSlot.Content = change.NewValue;
        if (change.Property == RoomProperty || change.Property == InGameProperty) InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size available)
    {
        if (Root != null && !double.IsInfinity(available.Width) && available.Width > 0) Fit(available.Width);
        return base.MeasureOverride(available);
    }

    /// <summary>The picture's width for a room: 16:9 over the rows under it.</summary>
    public static double PictureFor(double height, bool strip) => Math.Max(240, (height - UnderPicture + (strip ? 0 : 36)) * 16 / 9);

    private void Fit(double w)
    {
        bool beside = w >= BesideFrom + Gap + RailWidth;
        double pic = Math.Floor(Math.Min(beside ? w - Gap - RailWidth : w, PictureFor(Room, !InGame)));
        if (Frame.Width != pic) { Frame.Width = pic; Frame.Height = Math.Round(pic * 9 / 16); }
        double left = Math.Max(pic, beside ? BesideFrom : Math.Min(w, 420));
        if (Left.Width != left) Left.Width = left;
        Grid.SetRow(Rail, beside ? 0 : 1); Grid.SetColumn(Rail, beside ? 1 : 0); Grid.SetColumnSpan(Rail, beside ? 1 : 2);
        Rail.Margin = beside ? new Thickness(Gap, 0, 0, 0) : new Thickness(0, 10, 0, 0);
        Rail.IsVisible = beside || !InGame;
        Rail.MaxHeight = beside ? Math.Max(260, double.IsInfinity(Room) ? Frame.Height + UnderPicture : Room) : double.PositiveInfinity;
        Rail.MaxWidth = beside ? Math.Max(RailWidth, Math.Min(400, w - left - Gap)) : double.PositiveInfinity;
        WhyRow.IsVisible = !InGame;
    }

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    private void Hook()
    {
        if (_vm != null) _vm.PropertyChanged -= OnVm;
        _vm = DataContext as DeskReelViewModel;
        if (_vm == null) return;
        _vm.PropertyChanged += OnVm;
        var k = _vm.Look;
        Back.Away = Color.Parse(SafeColour(_vm.Away.PrimaryColor)); Back.Home = Color.Parse(SafeColour(_vm.Home.PrimaryColor));
        var wall = StudioScene.Wall(k.Stage);
        double side = wall.Width * 0.34, size = k.Stage == StudioStage.Regional ? 150 : 200;
        foreach (var (logo, x) in new[] { (AwayLogo, wall.X + side / 2), (HomeLogo, wall.Right - side / 2) })
        {
            logo.Width = logo.Height = size;
            Canvas.SetLeft(logo, x - size / 2); Canvas.SetTop(logo, wall.Center.Y - size / 2);
        }
        Graphic.Background = new RadialGradientBrush { Center = new RelativePoint(0.5, 0, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative), RadiusX = new RelativeScalar(1.1, RelativeUnit.Relative), RadiusY = new RelativeScalar(1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse(k.Graphic0), 0), new GradientStop(Color.Parse(k.Graphic1), 0.75) } };
        ShowTag.Background = B(k.Tag); ShowText.Foreground = B(k.TagInk); NameBar.Background = B(k.Bar); RoleText.Foreground = B(k.BarSub);
        Direct();
    }

    private static string SafeColour(string c) => Color.TryParse(c, out _) ? c : "#1D3FA3";

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DeskReelViewModel.Index) or nameof(DeskReelViewModel.Shot)) Direct();
    }

    /// <summary>Point the camera: the whole desk, the speaker close up with the set behind softened, or the graphic.</summary>
    private void Direct()
    {
        if (_vm == null) return;
        bool close = _vm.Shot == StudioCamera.Close;
        var (tx, ty) = CloseUp();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        Stage.RenderTransform = TransformOperations.Parse(close ? string.Format(ci, "scale({2}) translate({0:0.#}px,{1:0.#}px)", tx, ty, Zoom) : "scale(1) translate(0px,0px)");
        BackLayer.Effect = close ? new BlurEffect { Radius = 5 } : null;
        Graphic.IsVisible = _vm.Shot == StudioCamera.Graphic;
        Place();
    }

    private double SpeakerX => StudioScene.SeatX(_vm!.Look.Stage, Math.Max(0, _vm.SpeakerAt), _vm.Program.Cast.Count);
    /// <summary>The stage's shift in a close-up: the speaker's eyes at 44% of the height, never past the set's edge.</summary>
    private (double X, double Y) CloseUp() => (Math.Clamp(800 - SpeakerX * Zoom, 1600 - 1600 * Zoom, 0), Math.Clamp(396 - StudioScene.EyeY(_vm!.Look.Stage) * Zoom, 900 - 900 * Zoom, 0));

    /// <summary>Lay out what's over the picture, in the page's own pixels so it stays readable on a small one.</summary>
    private void Place()
    {
        double w = Frame.Width - 2, h = Frame.Height - 2;
        if (_vm == null || !(w > 0) || !(h > 0)) return;
        // Set here, not bound: the bubble is measured for this line, not the last one.
        BubbleText.Text = _vm.Text; NameText.Text = _vm.Speaker; RoleText.Text = _vm.SpeakerRole;
        double tick = Math.Max(18, h * 0.04), top = Math.Max(6, h * 0.035), edge = w * 0.025;
        Ticker.Width = w; Ticker.Height = tick; Canvas.SetLeft(Ticker, 0); Canvas.SetTop(Ticker, h - tick);
        foreach (var tag in new Control[] { LiveTag, SeriesBox }) { Canvas.SetLeft(tag, edge); Canvas.SetTop(tag, top); }
        NetBug.Measure(Size.Infinity);
        Canvas.SetLeft(NetBug, w - edge - NetBug.DesiredSize.Width); Canvas.SetTop(NetBug, top);
        // A long name takes the bar's room from the show's tag.
        ShowTag.IsVisible = true; LowerThird.Measure(Size.Infinity);
        if (LowerThird.DesiredSize.Width > w - 2 * edge) { ShowTag.IsVisible = false; LowerThird.Measure(Size.Infinity); }
        double lower = h - tick - 6 - LowerThird.DesiredSize.Height;
        Canvas.SetLeft(LowerThird, edge); Canvas.SetTop(LowerThird, lower);

        var shot = _vm.Shot;
        double tags = top + (_vm.HasSeries ? 44 : 26);
        BubbleText.FontSize = Math.Clamp(14 * w / 1000, 11.5, 17);
        double wide = (shot switch { StudioCamera.Close => 0.38, StudioCamera.Graphic => 0.94, _ => 0.46 }) * w;
        double High(double width) { Bubble.Width = double.NaN; Bubble.MaxWidth = width; BubbleText.InvalidateMeasure(); Bubble.InvalidateMeasure(); Bubble.Measure(new Size(width, double.PositiveInfinity)); return Bubble.DesiredSize.Height; }
        double bottom = shot switch
        {
            StudioCamera.Close => lower,
            StudioCamera.Graphic => lower - 8,
            _ => StudioScene.CrownY(_vm.Look.Stage) / 900 * h - 4,
        };
        double tall = _vm.HasLine ? High(Math.Max(170, wide)) : 0;
        if (shot != StudioCamera.Graphic && tall > bottom - tags) tall = High(Math.Min(w - 2 * edge, Math.Max(wide * 1.7, 260)));   // a long line on a small picture: a wider bubble
        double bw = Bubble.DesiredSize.Width, y = Math.Max(tags, bottom - tall);
        double sx = SpeakerX / 1600 * w;
        // Close up it sits at chest height beside the speaker, so it covers nobody's face.
        bool right = sx * Zoom + CloseUp().X / 1600 * w <= w * 0.6;
        double centre = shot switch { StudioCamera.Graphic => w / 2, StudioCamera.Close => Side(sx, w, bw, right), _ => sx };
        double x = Math.Clamp(centre - bw / 2, edge, Math.Max(edge, w - edge - bw));
        bool clear = x > edge + LowerThird.DesiredSize.Width + 8;   // beside the name bar, not over it
        y = shot == StudioCamera.Close ? Math.Min(0.59 * h, (clear ? h - tick : lower) - 6 - tall) : Math.Min(y, lower - 6 - tall);
        y = Math.Max(4, y);
        if (shot is not (StudioCamera.Close or StudioCamera.Graphic)) x = ClearOfLogos(x, y, bw, tall, w, h, edge);
        Canvas.SetLeft(Bubble, x); Canvas.SetTop(Bubble, y);
        // The graphic fills what the tags and the line leave.
        double room = (shot == StudioCamera.Graphic && _vm.HasLine ? y : lower) - 8;
        GraphicBox.Margin = new Thickness(w * 0.08, tags + 2, w * 0.08, Math.Max(0, h - room));
    }

    /// <summary>H487 (run 384): on the wide shot the bubble moves sideways off a club's crest on the wall, toward the middle,
    /// when there is room for it there; otherwise it stays where it was.</summary>
    private double ClearOfLogos(double x, double y, double bw, double tall, double w, double h, double edge)
    {
        var boxes = new[] { AwayLogo, HomeLogo }.Select(logo => (L: Canvas.GetLeft(logo) / 1600 * w, R: (Canvas.GetLeft(logo) + logo.Width) / 1600 * w,
            T: Canvas.GetTop(logo) / 900 * h, B: (Canvas.GetTop(logo) + logo.Height) / 900 * h)).Where(c => !double.IsNaN(c.L) && !double.IsNaN(c.T)).ToList();
        bool Over(double at) => boxes.Any(c => at < c.R && at + bw > c.L && y < c.B && y + tall > c.T);
        if (boxes.Count < 2 || !Over(x)) return x;
        // Right of the away crest or left of the home crest: a move is taken only if it clears both.
        foreach (var moved in new[] { boxes[0].R + 6, boxes[1].L - 6 - bw })
            if (moved >= edge && moved + bw <= w - edge && !Over(moved)) return moved;
        return x;
    }

    /// <summary>The bubble's centre in a close-up: just clear of the head, left or right of it.</summary>
    private double Side(double sx, double w, double bw, bool right)
    {
        double head = sx * Zoom + CloseUp().X / 1600 * w, half = 34 * StudioScene.Size(_vm!.Look.Stage) * 1.25 * Zoom / 1600 * w;
        return right ? head + half + bw / 2 + 8 : head - half - bw / 2 - 8;
    }
}
