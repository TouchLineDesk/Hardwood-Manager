using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.College;
using Hardwood.Desktop.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Controls;

/// <summary>Run 542 (Danny's match screen): what the court draws over the play, each on or off in the Filters list.</summary>
[Flags]
public enum CourtMarks { None = 0, Names = 1, Ball = 2, Tired = 4, Flashes = 8, Trails = 16, Matchups = 32, Lanes = 64, Shots = 128, Usual = Names | Ball | Tired | Flashes | Trails }

/// <summary>Run 542: a shot from the field, where it was taken on screen.</summary>
public readonly record struct CourtShot(Spot At, bool Made, bool Home);

/// <summary>
/// The full-screen, top-down court of the 2D match view (M1, run 148; Danny's FM-style reference and the approved
/// mock-up, `claude/match-engine-mockup.md`): the stands and boards round the edge, the home floor (or the event's),
/// the lines for the league, and the ten players and the ball from the choreography's frame. The static layer (crowd,
/// planks) is built once per size as geometry; each frame only the players, the ball and any burst are new.
/// </summary>
public sealed class MatchCourt : Control
{
    public static readonly StyledProperty<ChoreoFrame?> FrameProperty = AvaloniaProperty.Register<MatchCourt, ChoreoFrame?>(nameof(Frame));
    public static readonly StyledProperty<ArenaDress?> DressProperty = AvaloniaProperty.Register<MatchCourt, ArenaDress?>(nameof(Dress));
    public static readonly StyledProperty<CourtMarkings> MarkingsProperty = AvaloniaProperty.Register<MatchCourt, CourtMarkings>(nameof(Markings));
    public static readonly StyledProperty<Color> HomeKitProperty = AvaloniaProperty.Register<MatchCourt, Color>(nameof(HomeKit), Colors.Maroon);
    public static readonly StyledProperty<Color> HomeTrimProperty = AvaloniaProperty.Register<MatchCourt, Color>(nameof(HomeTrim), Colors.Gold);
    public static readonly StyledProperty<Color> AwayKitProperty = AvaloniaProperty.Register<MatchCourt, Color>(nameof(AwayKit), Colors.White);
    public static readonly StyledProperty<Color> AwayTrimProperty = AvaloniaProperty.Register<MatchCourt, Color>(nameof(AwayTrim), Colors.Navy);
    public static readonly StyledProperty<IReadOnlyDictionary<Player, int>?> NumbersProperty = AvaloniaProperty.Register<MatchCourt, IReadOnlyDictionary<Player, int>?>(nameof(Numbers));
    /// <summary>Run 541: your players' energy, 0.3–1.0, for the rims that empty as they tire (null, or a man not in it: a
    /// plain rim).</summary>
    public static readonly StyledProperty<IReadOnlyDictionary<Player, double>?> EnergyProperty = AvaloniaProperty.Register<MatchCourt, IReadOnlyDictionary<Player, double>?>(nameof(Energy));
    public IReadOnlyDictionary<Player, double>? Energy { get => GetValue(EnergyProperty); set => SetValue(EnergyProperty, value); }
    /// <summary>Room kept clear at the top (the score bar) and bottom (the commentary bar), in pixels.</summary>
    public static readonly StyledProperty<Thickness> ReserveProperty = AvaloniaProperty.Register<MatchCourt, Thickness>(nameof(Reserve), new Thickness(44, 124, 44, 66));


    public static readonly StyledProperty<CourtMarks> MarksProperty = AvaloniaProperty.Register<MatchCourt, CourtMarks>(nameof(Marks), CourtMarks.Usual);
    public CourtMarks Marks { get => GetValue(MarksProperty); set => SetValue(MarksProperty, value); }
    /// <summary>The shots <see cref="CourtMarks.Shots"/> shows.</summary>
    public static readonly StyledProperty<IReadOnlyList<CourtShot>?> ShotsProperty = AvaloniaProperty.Register<MatchCourt, IReadOnlyList<CourtShot>?>(nameof(Shots));
    public IReadOnlyList<CourtShot>? Shots { get => GetValue(ShotsProperty); set => SetValue(ShotsProperty, value); }
    private bool Shows(CourtMarks m) => (Marks & m) != 0;

    public ChoreoFrame? Frame { get => GetValue(FrameProperty); set => SetValue(FrameProperty, value); }
    public ArenaDress? Dress { get => GetValue(DressProperty); set => SetValue(DressProperty, value); }
    public CourtMarkings Markings { get => GetValue(MarkingsProperty); set => SetValue(MarkingsProperty, value); }
    public Color HomeKit { get => GetValue(HomeKitProperty); set => SetValue(HomeKitProperty, value); }
    public Color HomeTrim { get => GetValue(HomeTrimProperty); set => SetValue(HomeTrimProperty, value); }
    public Color AwayKit { get => GetValue(AwayKitProperty); set => SetValue(AwayKitProperty, value); }
    public Color AwayTrim { get => GetValue(AwayTrimProperty); set => SetValue(AwayTrimProperty, value); }
    public IReadOnlyDictionary<Player, int>? Numbers { get => GetValue(NumbersProperty); set => SetValue(NumbersProperty, value); }
    public Thickness Reserve { get => GetValue(ReserveProperty); set => SetValue(ReserveProperty, value); }

    static MatchCourt()
    {
        AffectsRender<MatchCourt>(FrameProperty, DressProperty, MarkingsProperty, HomeKitProperty, HomeTrimProperty, AwayKitProperty, AwayTrimProperty, NumbersProperty, EnergyProperty, ReserveProperty, MarksProperty, ShotsProperty);
        ClipToBoundsProperty.OverrideDefaultValue<MatchCourt>(true);
    }

    /// <summary>Where the 94×50 ft court sits in a control of this size: pixels per foot and the court's top-left corner.
    /// K23 (run 158): the whole floor, the apron and both ribbon boards (−5.5 to 99.5 ft across, −5 to 56.5 ft down) fit
    /// inside the room the reserve leaves, centred in it, so the score bar, the controls and an open drawer sit beside the
    /// court rather than over it.</summary>
    public static (double Scale, Point Origin) Fit(Size size, Thickness reserve)
    {
        const double left = 5.5, top = 5, wFt = 105, hFt = 61.5;
        double w = Math.Max(10, size.Width - reserve.Left - reserve.Right), h = Math.Max(10, size.Height - reserve.Top - reserve.Bottom);
        double s = Math.Max(1, Math.Min(w / wFt, h / hFt));
        double x0 = reserve.Left + (w - wFt * s) / 2 + left * s;
        double y0 = reserve.Top + (h - hFt * s) / 2 + top * s;
        return (s, new Point(x0, y0));
    }
    /// <summary>Run 543: the player drawn at a point of this control, or the nearest within a disc and a half; null on the empty floor.</summary>
    public Player? PlayerAt(Point at)
    {
        if (Frame is not { } f || f.Who.Length != f.Players.Length) return null;
        var (s, o) = Fit(Bounds.Size, Reserve);
        double r = Math.Max(7, s * 1.05) * 2.5, best = r * r; Player? who = null;
        for (int i = 0; i < f.Players.Length; i++)
        {
            double dx = o.X + f.Players[i].X * s - at.X, dy = o.Y + f.Players[i].Y * s - at.Y, d = dx * dx + dy * dy;
            if (d < best) (best, who) = (d, f.Who[i]);
        }
        return who;
    }
    /// <summary>The floor's outer edge (apron and boards) for a fit, in the control's pixels.</summary>
    public static Rect Extent(double s, Point o) => new(o.X - 5.5 * s, o.Y - 5 * s, 105 * s, 61.5 * s);

    /// <summary>Frames drawn (for the frame-time log).</summary>
    public int FramesDrawn { get; private set; }
    public List<double> FrameMs { get; } = new();

    // Brushes that never change, made once (review, run 148: no per-frame allocations for the fixed parts).
    private static readonly IBrush Back = new SolidColorBrush(Color.Parse("#12161D"));
    private static readonly IBrush HouseLights = new SolidColorBrush(Color.FromArgb(120, 11, 13, 18));
    private static readonly IBrush Bench = new SolidColorBrush(Color.Parse("#2A2F38"));
    private static readonly IBrush Table = new SolidColorBrush(Color.Parse("#E6E6E6"));
    private static readonly IBrush Shadow = new SolidColorBrush(Color.FromArgb(72, 0, 0, 0));
    private static readonly IBrush BallShadow = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0));
    private static readonly IBrush BallFill = new SolidColorBrush(Color.Parse("#FF8A1E"));
    private static readonly IPen BallEdge = new Pen(new SolidColorBrush(Color.Parse("#6B2C00")), 1.2);
    private static readonly IPen PaintedRing = new Pen(new SolidColorBrush(Colors.White), 1.6);
    private static readonly IBrush WhiteFill = new SolidColorBrush(Colors.White);
    private static readonly IPen HandEdge = new Pen(new SolidColorBrush(Colors.White), 1.2);
    private static readonly IPen BallSeam = new Pen(new SolidColorBrush(Color.Parse("#6B2C00")), 1);
    private static readonly IBrush TagBack = new SolidColorBrush(Color.FromArgb(205, 10, 12, 16));
    private static readonly IPen PlankPen = new Pen(new SolidColorBrush(Color.FromArgb(40, 120, 80, 40)), 1);
    private static readonly IBrush Wood = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#C99A63"), 0), new GradientStop(Color.Parse("#DDB27A"), 0.5), new GradientStop(Color.Parse("#C99A63"), 1) },
    };
    private Size _staticSize;
    private string _staticKey = "";
    private (Geometry Geo, IBrush Brush)[] _crowd = Array.Empty<(Geometry, IBrush)>();
    private Geometry? _planks;
    private Geometry? _pulseHome, _pulseAway;
    private Avalonia.Media.Imaging.RenderTargetBitmap? _staticBitmap;
    private static readonly IBrush BoardDark = new SolidColorBrush(Color.Parse("#0E1116"));
    /// <summary>A soft light across the maple, brighter at centre court, as arena lights fall.</summary>
    private static readonly IBrush Sheen = new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.FromArgb(46, 255, 250, 235), 0), new GradientStop(Color.FromArgb(0, 255, 250, 235), 0.6), new GradientStop(Color.FromArgb(34, 40, 20, 0), 1) },
    };
    private readonly Dictionary<string, FormattedText> _text = new();

    /// <summary>The last drawing error (shown in tests; a frame that fails is skipped, never the game).</summary>
    public static string? LastRenderError { get; private set; }

    public override void Render(DrawingContext ctx)
    {
        try { RenderCourt(ctx); }
        catch (Exception e) { LastRenderError = e.ToString(); System.Diagnostics.Trace.WriteLine(e); }
    }

    private void RenderCourt(DrawingContext ctx)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var size = Bounds.Size;
        if (size.Width < 20 || size.Height < 20) return;
        var dress = Dress ?? new ArenaDress("#1D3FA3", "#F0A33A", "#F4F1EA", "HOME", "HOME", "", null, "", false);
        var (s, o) = Fit(size, Reserve);
        Point P(double x, double y) => new(o.X + x * s, o.Y + y * s);
        double scaling = (VisualRoot as TopLevel)?.RenderScaling ?? 1;
        // Run 298: the home side's logo file from the player's logo or graphics pack, if he has one (looked up once per
        // dress, and again when the pack changes; never per frame).
        if (!ReferenceEquals(dress, _logoDress))
        {
            _logoDress = dress;
            (_logo, _logoStamp) = dress.CrestTeam is { } home ? CourtLogos.For(home) : (null, "");
            string eventStamp, markStamp;
            (_eventLogo, eventStamp) = CourtLogos.Named(dress.EventLogo);
            (_markLogo, markStamp, _markName) = CourtLogos.NamedAs(dress.Marks);
            string floorStamp;   // run 376: a real NBA club's floor image
            (_floor, floorStamp) = dress is { Look: not null, CrestTeam: { } owner } ? GraphicsPackService.FloorFor(owner) : (null, "");
            string netStamp = "";
            (_netLogo, netStamp) = dress.Broadcast is { } net ? CourtLogos.Named(NetworkMark.Names(net)) : (null, "");
            _logoStamp = $"{_logoStamp}|{eventStamp}|{markStamp}|{netStamp}|{floorStamp}";
            _broadcastKey = dress.Broadcast?.ToString() ?? "";
        }
        string key = StaticKey(dress, scaling);
        if (_staticSize != size || _staticKey != key) BuildStatic(size, s, o, dress, scaling, key);

        // M4 (run 151, #1034): the arena, the floor (maple), the lines and the boards are one bitmap, drawn once per size
        // and dress; each frame blits it and draws only what moves. Without a bitmap (a renderer that can't make one) the
        // same layer is drawn directly.
        // The source rect is in the bitmap's pixels (review, run 151: Size is in DIPs, which showed only a corner above 100%).
        if (_staticBitmap != null) ctx.DrawImage(_staticBitmap, new Rect(0, 0, _staticBitmap.PixelSize.Width, _staticBitmap.PixelSize.Height), new Rect(size));
        else DrawStatic(ctx, size, s, o, dress);
        StaticFromCache = _staticBitmap != null;

        DrawCrowdReaction(ctx, dress);
        DrawStudents(ctx);
        DrawFrame(ctx, s, P);
        FramesDrawn++;
        sw.Stop();
        if (FrameMs.Count < 20000) FrameMs.Add(sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>The cached layer is a native surface: let it go when the court leaves the screen.</summary>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Hardwood.Desktop.Graphics.LogoPackService.Changed -= OnLogosChanged;
        _logoDress = null; _logo = null; _eventLogo = null; _markLogo = null; _netLogo = null; _floor = null; _logoStamp = "";   // a reload missed while detached can't leave a disposed logo
        _staticBitmap?.Dispose(); _staticBitmap = null;
        _staticSize = default; _staticKey = "";
    }

    /// <summary>True when the last frame came from the cached static bitmap (tests read it).</summary>
    public bool StaticFromCache { get; private set; }
    /// <summary>How many times the static layer was built (once per size or dress; tests read it).</summary>
    public int StaticBuilds { get; private set; }

    private ArenaDress? _logoDress;
    private Avalonia.Media.Imaging.Bitmap? _eventLogo, _markLogo, _netLogo, _floor;
    /// <summary>Run 376: true when the floor is the player's own image of a real club's court (tests read it).</summary>
    public bool HasFloorImage => _floor != null;
    private string _markName = "";
    /// <summary>True when the floor drew a competition's logo file (the event's at centre court, or the wing marks; tests read them).</summary>
    public bool HasEventLogo => _eventLogo != null;
    public bool HasMarkLogo => _markLogo != null;
    // Review (run 298): Reload disposes the pack's bitmaps before raising Changed, so drop ours at once (on the UI thread,
    // where Changed is raised) rather than in a posted callback a resize could beat.
    private void OnLogosChanged()
    {
        void Reset() { _logoDress = null; _logo = null; _eventLogo = null; _markLogo = null; _netLogo = null; _floor = null; _logoStamp = ""; _staticKey = ""; InvalidateVisual(); }
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) Reset(); else Avalonia.Threading.Dispatcher.UIThread.Post(Reset);
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Hardwood.Desktop.Graphics.LogoPackService.Changed += OnLogosChanged;
    }
    private Avalonia.Media.Imaging.Bitmap? _logo;
    private string _logoStamp = "", _broadcastKey = "";
    /// <summary>True when the floor drew the school's own logo file (tests read it).</summary>
    public bool HasLogo => _logo != null;

    private string StaticKey(ArenaDress d, double scaling) =>
        $"{_logoStamp}|{d.Paint}|{d.Trim}|{d.Lettering}|{d.CrowdColour}|{d.AwayCrowdColour}|{d.Crowd}|{d.LeftBaseline}|{d.RightBaseline}|{d.Sideline}|{d.CentreText}|{d.CrestTeam?.Id}|{d.Court}|{d.Look}|{d.CrestTeam?.FullName}|{d.Neutral}|{string.Join(",", d.Boards)}|{d.TableText}|{Markings}|{HomeKit}|{AwayKit}|{HomeTrim}|{AwayTrim}|{Reserve}|{_broadcastKey}|{scaling}";

    /// <summary>The maple floor (Poly Haven wood_floor recoloured, CC0; asset-library.md), loaded once; null if missing.</summary>
    private static readonly Lazy<Avalonia.Media.Imaging.Bitmap?> Maple = new(() =>
    {
        try
        {
            var asm = typeof(MatchCourt).Assembly;
            var n = asm.GetManifestResourceNames().FirstOrDefault(r => r.EndsWith("court-maple.jpg", StringComparison.Ordinal));
            if (n == null) return null;
            using var st = asm.GetManifestResourceStream(n)!;
            return new Avalonia.Media.Imaging.Bitmap(st);
        }
        catch (Exception e) { Hardwood.Core.Diagnostics.Log.Caught("MatchCourt.Maple", e); return null; }
    });
    /// <summary>True when the maple texture loaded (tests read it).</summary>
    public static bool HasMaple => Maple.Value != null;

    private void DrawStatic(DrawingContext ctx, Size size, double s, Point o, ArenaDress dress)
    {
        Point P(double x, double y) => new(o.X + x * s, o.Y + y * s);
        var paint = Color.Parse(dress.Paint); var trim = Color.Parse(dress.Trim);

        // The arena: dark, the empty seats, then the crowd in its colours.
        ctx.FillRectangle(Back, new Rect(size));
        foreach (var (geo, brush) in _crowd) ctx.DrawGeometry(brush, null, geo);
        // Run 355 (H359; the mock-up's "subtle dark stands"): the house lights are down, so the crowd sits behind the floor.
        ctx.FillRectangle(HouseLights, new Rect(size));
        // Ribbon boards above and below the floor, in panels.
        Boards(ctx, new Rect(P(-5, -4.6), P(99, -2.6)), dress, paint, trim, 0, Math.Clamp(s * 0.95, 9, 15));
        Boards(ctx, new Rect(P(-5, 54.2), P(99, 56.0)), dress, paint, trim, 1, Math.Clamp(s * 0.9, 9, 14));

        // The apron, the maple and its grain. C1 (run 297): a campus floor with no painted border runs its wood to the
        // apron's edge; one with a border paints the apron in the border's colour.
        var cs = dress.Court;
        var apron = new Rect(P(-3, -1.8), P(97, 51.8));
        var court = new Rect(P(0, 0), P(94, 50));
        bool woodApron = cs != null && cs.Border.Length == 0;
        // Run 356: a pro floor's apron is dressed by tonight's broadcast, with its edge line.
        var show = dress.Broadcast is { DressesFloor: true } pk ? pk : null;
        ctx.FillRectangle(new SolidColorBrush(show != null ? Color.Parse(show.Apron) : cs is { Border.Length: > 0 } ? Color.Parse(cs.Border) : paint), apron);
        if (show != null) ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse(show.ApronEdge)), Math.Max(1, s * 0.16)), apron);
        var wood = woodApron ? apron : court;
        if (Maple.Value is { } maple)
        {
            // The texture's boards run up the image; each tile is turned a quarter so they run the length of the floor, as a
            // court's do. Tiles overlap by a pixel so no seam lets the apron show through (the layer is cached, so the
            // tiles cost nothing per frame).
            double tile = Math.Max(8, Math.Round(9 * s));
            var src = new Rect(0, 0, maple.Size.Width, maple.Size.Height);
            using (ctx.PushClip(wood))
                for (double ty = wood.Y; ty < wood.Bottom; ty += tile)
                    for (double tx = wood.X; tx < wood.Right; tx += tile)
                    {
                        var c = new Point(tx + tile / 2, ty + tile / 2);
                        using (ctx.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateTranslation(c.X, c.Y)))
                            ctx.DrawImage(maple, src, new Rect(tx - 1, ty - 1, tile + 2, tile + 2));
                    }
            ctx.FillRectangle(Sheen, court);
        }
        else
        {
            ctx.FillRectangle(Wood, wood);
            if (_planks != null) ctx.DrawGeometry(null, PlankPen, _planks);
        }
        if (cs != null) Tone(ctx, cs, wood, P, s);
        // Run 356: a cup floor's wood is painted; the grain still shows through.
        if (show is { Wood.Length: > 0 } && Color.Parse(show.Wood) is var dye) ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(225, dye.R, dye.G, dye.B)), court);

        var look = cs == null && show is not { Wood.Length: > 0 } ? dress.Look : null;
        if (look != null && _floor is { } photo && dress.CrestTeam is { } floorOwner)
        {
            // Run 376: the player's own image of the club's court, from line to line, so its painted lines are the court's.
            var (l0, t0, r0, b0) = Hardwood.Core.Graphics.RwPack.LinesOf(floorOwner);
            double kx = photo.Size.Width / 1500, ky = photo.Size.Height / 675;
            ctx.DrawImage(photo, new Rect(l0 * kx, t0 * ky, (r0 - l0) * kx, (b0 - t0) * ky), court);
            ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(26, 255, 244, 220)), court);   // the images are a little dim
        }
        else Painted();
        void Painted()
        {
        if (look != null) ProFloor(ctx, look, court, paint, P, s);
        // The keys in the floor's paint (a campus floor's own lane paint, or bare wood); the lines by league.
        double lane = Markings == CourtMarkings.College ? 12 : 16;
        var laneColour = LaneTone(dress, look);
        if (laneColour is { } lc)
        {
            var keyBrush = new SolidColorBrush(Color.FromArgb(230, lc.R, lc.G, lc.B));
            ctx.FillRectangle(keyBrush, new Rect(P(0, 25 - lane / 2), P(19, 25 + lane / 2)));
            ctx.FillRectangle(keyBrush, new Rect(P(75, 25 - lane / 2), P(94, 25 + lane / 2)));
        }
        var line = new Pen(Brushes.White, Math.Max(1.5, s * 0.17));
        var laneLine = cs is { LaneLine.Length: > 0 } ? new Pen(new SolidColorBrush(Color.Parse(cs.LaneLine)), Math.Max(1.5, s * 0.17)) : line;
        ctx.DrawRectangle(null, line, court);
        ctx.DrawLine(line, P(47, 0), P(47, 50));
        IBrush? circleFill = cs == null ? new SolidColorBrush(show is { Centre.Length: > 0 } ? Color.Parse(show.Centre) : paint) : cs.CentreFill.Length > 0 ? new SolidColorBrush(Color.Parse(cs.CentreFill)) : null;
        ctx.DrawEllipse(circleFill, line, P(47, 25), 6 * s, 6 * s);
        if (Markings != CourtMarkings.Fiba && show is not { Wood.Length: > 0 }) ctx.DrawEllipse(null, line, P(47, 25), 2 * s, 2 * s);
        // The sideline hashes: the coaching box (28 ft from each baseline) in the NBA and college.
        if (Markings != CourtMarkings.Fiba)
            foreach (double hx in new[] { 28.0, 66.0 })
            {
                ctx.DrawLine(line, P(hx, 0), P(hx, 3));
                ctx.DrawLine(line, P(hx, 47), P(hx, 50));
            }
        foreach (bool right in new[] { false, true })
        {
            double bx = right ? 88.75 : 5.25, dir = right ? -1 : 1, baseX = right ? 94 : 0;
            ctx.DrawRectangle(null, laneLine, new Rect(P(right ? 75 : 0, 25 - lane / 2), P(right ? 94 : 19, 25 + lane / 2)));
            // The lane's blocks and spaces.
            foreach (double fx in new[] { 7.0, 11.0, 14.0, 17.0 })
            {
                double x = right ? 94 - fx : fx;
                ctx.DrawLine(line, P(x, 25 - lane / 2), P(x, 25 - lane / 2 - 0.6));
                ctx.DrawLine(line, P(x, 25 + lane / 2), P(x, 25 + lane / 2 + 0.6));
            }
            // The free-throw circle (the far half).
            var ft = P(right ? 75 : 19, 25);
            ctx.DrawGeometry(null, line, Arc(ft, 6 * s, right ? Math.PI / 2 : -Math.PI / 2, Math.PI));
            // The restricted area: 4 ft (NBA, college), 1.25 m (FIBA).
            double ra = Markings == CourtMarkings.Fiba ? 4.1 : 4;
            ctx.DrawGeometry(null, line, Arc(P(bx, 25), ra * s, right ? Math.PI / 2 : -Math.PI / 2, Math.PI));
            // The three-point line by league.
            double r = Markings switch { CourtMarkings.College => 22.146, CourtMarkings.Fiba => 22.15, _ => 23.75 };
            double corner = Markings switch { CourtMarkings.College => 21.65, CourtMarkings.Fiba => 21.65, _ => 22 };
            double cy = Math.Min(25, corner);           // the straight's distance from the centre line of the floor
            double ang = Math.Asin(Math.Min(1, cy / r));
            double straight = Math.Cos(ang) * r;         // feet out from the basket where the arc meets the straight
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(P(baseX, 25 - cy), false);
                g.LineTo(P(bx + dir * straight, 25 - cy));
                g.ArcTo(P(bx + dir * straight, 25 + cy), new Size(r * s, r * s), 0, false, right ? SweepDirection.CounterClockwise : SweepDirection.Clockwise);
                g.LineTo(P(baseX, 25 + cy));
                g.EndFigure(false);
            }
            ctx.DrawGeometry(null, line, geo);
            // Backboard and rim.
            ctx.DrawLine(new Pen(Brushes.White, Math.Max(2, s * 0.3)), P(baseX + dir * 4, 22), P(baseX + dir * 4, 28));
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Color.Parse("#FF6A1A")), Math.Max(1.5, s * 0.18)), P(bx, 25), 0.75 * s, 0.75 * s);
        }

        // Centre court: a campus floor's own mark and names (C1); else the home crest (a shield with its letter) or the
        // event's name.
        if (cs != null) CampusCentre(ctx, cs, P, s, _logo);
        else if (dress.CrestTeam is not null && _logo != null)
            DrawLogo(ctx, _logo, new Rect(P(47 - 8.5, 25 - 6), P(47 + 8.5, 25 + 6)));   // run 298: the club's logo file
        else if (dress.CrestTeam is { } crest)
        {
            var c0 = P(47, 25);
            if (dress.Look != null) ClubCrest.Draw(ctx, crest, new Rect(c0.X - 5.6 * s, c0.Y - 5.6 * s, 11.2 * s, 11.2 * s));   // run 376: the club's emblem
            else
            {
            double crestSize = 4.2 * s;
            var shield = new StreamGeometry();
            using (var g = shield.Open())
            {
                g.BeginFigure(new Point(c0.X, c0.Y - crestSize), true);
                g.LineTo(new Point(c0.X + crestSize * 0.85, c0.Y - crestSize * 0.62)); g.LineTo(new Point(c0.X + crestSize * 0.72, c0.Y + crestSize * 0.48));
                g.LineTo(new Point(c0.X, c0.Y + crestSize)); g.LineTo(new Point(c0.X - crestSize * 0.72, c0.Y + crestSize * 0.48)); g.LineTo(new Point(c0.X - crestSize * 0.85, c0.Y - crestSize * 0.62));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(new SolidColorBrush(trim), null, shield);
            var letter = Text(crest.Abbreviation.Length > 0 ? crest.Abbreviation[..1] : "?", crestSize * 1.1, paint, true, "Georgia");
            ctx.DrawText(letter, new Point(c0.X - letter.Width / 2, c0.Y - letter.Height / 2));
            }
        }
        else if (dress.CentreText.Length > 0 && _eventLogo != null)
            DrawLogo(ctx, _eventLogo, new Rect(P(47 - 9, 25 - 6.5), P(47 + 9, 25 + 6.5)));   // run 298: the event's logo file
        else if (dress.CentreText.Length > 0)
        {
            var t = Text(dress.CentreText, Math.Max(10, s * 1.5), trim, true);
            ctx.DrawText(t, new Point(P(47, 25).X - t.Width / 2, P(47, 25).Y - t.Height / 2));
        }
        }
        // Run 298: the competition's mark on the wings (the conference on a campus floor, the league or cup on a pro floor,
        // the NCAA at March Madness), between the three-point line and the sideline, when the logo pack has one.
        if (_markLogo != null && !(look != null && _floor != null))
        {
            DrawLogo(ctx, _markLogo, new Rect(P(26, 40), P(34, 45)));
            DrawLogo(ctx, _markLogo, new Rect(P(60, 5), P(68, 10)));
        }
        // Run 356: "PLAYOFFS" or "NBA CUP" lettered faintly on the wood at each end.
        if (show is { FloorMark.Length: > 0 })
        {
            var faint = show.Wood.Length > 0 ? Color.FromArgb(64, 255, 255, 255) : Color.FromArgb(92, 0, 0, 0);
            string mark = string.Join(" ", show.FloorMark.ToCharArray()).Replace("   ", "  ");
            Vertical(ctx, mark, P(22, 25), Math.Clamp(s * 1.5, 9, 26), faint, -Math.PI / 2, true);
            Vertical(ctx, mark, P(72, 25), Math.Clamp(s * 1.5, 9, 26), faint, Math.PI / 2, true);
        }
        // The baselines' lettering, in the apron.
        double letterSize = Math.Clamp(s * 1.3, 9, 26);
        var lettering = show != null ? Color.Parse(show.ApronInk) : Color.Parse(cs?.Lettering is { Length: 7 } l ? l : dress.Lettering);
        // On a wood apron the lettering sits on maple: keep it readable there.
        if (cs != null && woodApron && cs.Wood is not (WoodTone.Dark or WoodTone.Stained) && Luma(lettering) > 0.7) lettering = Color.Parse("#14171C");
        bool halo = cs != null && woodApron;   // lettering on wood (no painted border) gets a halo (review, run 297)
        Vertical(ctx, Spaced(show?.LeftBaseline ?? dress.LeftBaseline), P(-1.5, 25), letterSize, lettering, -Math.PI / 2, cs != null, halo);
        Vertical(ctx, Spaced(show?.RightBaseline ?? dress.RightBaseline), P(95.5, 25), letterSize, lettering, Math.PI / 2, cs != null, halo);
        if (show != null)
        {
            SideLine(ctx, show.SideTop, P(47, -0.9), s, lettering, show.Motif);
            SideLine(ctx, show.SideBottom, P(47, 50.9), s, lettering, show.Motif);
        }
        else if (dress.Sideline.Length > 0)
        {
            var side = Text(dress.Sideline, Math.Clamp(s, 9, 18), lettering, true);
            ctx.DrawText(side, new Point(P(47, 0).X - side.Width / 2, P(0, -1.75).Y));
        }
        // Run 355: the network's corner bug, inside the far right corner, in the channel's colours (run 356) or its logo file.
        if (dress.Broadcast is { } tv)
        {
            var net = Text(tv.Code, Math.Clamp(s * 1.05, 8, 14), Color.Parse(tv.NetInk), true, heavy: true);
            var tag = new Rect(P(93.2, 0).X - net.Width - s * 1.2, P(0, 0.8).Y, net.Width + s * 1.2, net.Height + s * 0.4);
            double round = tv.Rounded ? 4 : 2;
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse(tv.NetBack), 0.9), null, tag, round, round);
            if (_netLogo != null) DrawLogo(ctx, _netLogo, tag.Deflate(1.5));
            else ctx.DrawText(net, new Point(tag.Center.X - net.Width / 2, tag.Center.Y - net.Height / 2));
        }
        // The benches (the away bench at the left, the home bench at the right, chairs in kit colours) and the scorer's
        // table between them, along the near sideline.
        foreach (bool homeBench in new[] { false, true })
        {
            double x0 = homeBench ? 56 : 20;
            ctx.FillRectangle(Bench, new Rect(P(x0, 52.3), P(x0 + 18, 53.7)));
            var chair = new SolidColorBrush(homeBench ? HomeKit : AwayKit);
            var chairEdge = new Pen(new SolidColorBrush(homeBench ? HomeTrim : AwayTrim), 1);
            for (int i = 0; i < 9; i++)
                ctx.DrawRectangle(chair, chairEdge, new Rect(P(x0 + 0.5 + i * 1.95, 52.55), P(x0 + 1.9 + i * 1.95, 53.45)), 1.5, 1.5);
        }
        var table = new Rect(P(40, 52.1), P(54, 53.9));
        ctx.FillRectangle(Table, table);
        ctx.FillRectangle(new SolidColorBrush(paint), new Rect(table.X, table.Bottom - Math.Max(3, table.Height * 0.3), table.Width, Math.Max(3, table.Height * 0.3)));
        if (dress.TableText.Length > 0)
        {
            var tt = Text(dress.TableText, Math.Clamp(s * 0.62, 7, 12), Color.Parse("#14171C"), true);
            if (tt.Width < table.Width - 6) ctx.DrawText(tt, new Point(table.Center.X - tt.Width / 2, table.Y + (table.Height * 0.7 - tt.Height) / 2));
        }
    }

    /// <summary>Run 356: a line of lettering centred on the apron, shrunk to its depth, with a holiday's motifs either side.</summary>
    private void SideLine(DrawingContext ctx, string text, Point at, double s, Color ink, string motif)
    {
        if (text.Length == 0) return;
        double size = Math.Clamp(s * 1.25, 7, 18);
        var t = Text(text, size, ink, true, heavy: true);
        ctx.DrawText(t, new Point(at.X - t.Width / 2, at.Y - t.Height / 2));
        if (motif.Length == 0) return;
        double r = Math.Min(s * 0.72, size * 0.6), gap = t.Width / 2 + r * 3;
        for (int i = 0; i < 4; i++)
            foreach (int side in new[] { -1, 1 }) HolidayMark.Draw(ctx, motif, new Point(at.X + side * (gap + i * s * 4.5), at.Y), r, ink);
    }

    /// <summary>A ribbon board in panels: the dress's board texts in turn, on the floor's paint and a dark panel.</summary>
    private void Boards(DrawingContext ctx, Rect band, ArenaDress dress, Color paint, Color trim, int offset, double size)
    {
        var texts = dress.Boards.Count > 0 ? dress.Boards : new[] { dress.Neutral ? dress.CentreText : dress.RightBaseline, "HSN LIVE" };
        int panels = Math.Max(2, (int)Math.Round(band.Width / Math.Max(140, size * 16)));
        double w = band.Width / panels;
        for (int i = 0; i < panels; i++)
        {
            bool dark = (i + offset) % 2 == 1;
            var r = new Rect(band.X + i * w, band.Y, w - 1, band.Height);
            ctx.FillRectangle(dark ? BoardDark : new SolidColorBrush(paint), r);
            string label = texts[(i + offset) % texts.Count];
            // Run 298: the home side's abbreviation panel carries its logo file, when the player has one.
            var panelLogo = _logo != null && dress.CrestTeam is { } home && label == home.Abbreviation ? _logo
                : _eventLogo != null && dress.CentreText.Length > 0 && label == dress.CentreText ? _eventLogo
                : _markLogo != null && string.Equals(_markName, label, StringComparison.OrdinalIgnoreCase) ? _markLogo
                : null;
            if (panelLogo != null)
            {
                DrawLogo(ctx, panelLogo, r.Deflate(new Thickness(6, 2)));
                continue;
            }
            var t = Text(label, size, dark ? Colors.White : OnMark(paint), true); // H193 (run 184); H340 (run 355): white or near-black, never the trim on the paint
            if (t.Width > r.Width - 8) continue;
            ctx.DrawText(t, new Point(r.Center.X - t.Width / 2, r.Y + (r.Height - t.Height) / 2));
        }
    }

    /// <summary>The fans rise on a make: the scoring side's end (the home stands, or the away end when it has one) lights for
    /// the moment of the burst. Presentation only.</summary>
    private void DrawCrowdReaction(DrawingContext ctx, ArenaDress dress)
    {
        if (Frame is not { Burst: { Made: true } } f || f.BurstAge >= 1) return;
        bool homeScored = f.HomeOffense;
        var geo = homeScored ? _pulseHome : (dress.AwayCrowdColour != null ? _pulseAway : null);
        if (geo == null) return;
        byte a = (byte)(170 * (1 - f.BurstAge));
        ctx.DrawGeometry(new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), null, geo);
    }

    /// <summary>The paint of the keys, or null on bare wood.</summary>
    private static Color? LaneTone(ArenaDress d, Hardwood.Core.Graphics.FloorLook? look)
    {
        if (look is { PaintedLanes: false }) return null;
        var trim = Color.Parse(d.Trim);
        if (look is { SecondLanes: true } && Luma(trim) < 0.75) return trim;
        return d.Court is not { } cs ? Color.Parse(d.Paint) : cs.LaneFill.Length > 0 ? Color.Parse(cs.LaneFill) : null;
    }
    /// <summary>H855 (bug run B11): whether a home disc in <paramref name="kit"/> is lost on the floor's own painted lane or border, so it gets the
    /// thin white ring of the cup nights.</summary>
    public static bool LostOnLane(ArenaDress? d, Color kit)
    {
        if (d == null) return false;
        static double Apart(Color a, Color b) => Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));
        var look = d.Court == null && d.Broadcast is not { DressesFloor: true, Wood.Length: > 0 } ? d.Look : null;
        return LaneTone(d, look) is { } lane && Apart(lane, kit) < LaneNear;
    }
    public const double LaneNear = 90;

    private void DrawFrame(DrawingContext ctx, double s, Func<double, double, Point> P)
    {
        var f = Frame;
        if (f == null) return;
        double r = Math.Max(7, s * 1.05);
        var k = KitFor(r);
        ShotsDrawn = MatchupsDrawn = LanesDrawn = LanesShut = 0;
        if (Shows(CourtMarks.Shots)) DrawShots(ctx, k, r, P);
        if (Shows(CourtMarks.Matchups)) DrawMatchups(ctx, f, k, P);
        if (Shows(CourtMarks.Lanes)) DrawLanes(ctx, f, k, P);
        if (Shows(CourtMarks.Trails)) DrawTrails(ctx, f, k, r, P); else TrailsDrawn = 0;
        // A make's gold ring.
        if (f.Burst is { Made: true } b)
        {
            var col = Color.FromArgb((byte)(255 * (1 - f.BurstAge)), 242, 182, 50);
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(col), Math.Max(2, s * 0.3)), P(b.At.X, b.At.Y), (0.8 + f.BurstAge * 4) * s, (0.8 + f.BurstAge * 4) * s);
        }
        if (Shows(CourtMarks.Flashes)) DrawFlashes(ctx, f, k, s, r, P); else { LastWord = ""; _wordAt = null; }
        DrawCall(ctx, f, s, P);
        var shadow = Shadow;
        var ring = Dress?.Broadcast is { Wood.Length: > 0 } ? PaintedRing : null;
        var homeRing = ring ?? (k.HomeLost ? PaintedRing : null);
        Color homeNum = Luma(HomeKit) < 0.6 ? Colors.White : Color.Parse("#14171C");
        // H462 (run 382): a light away kit takes its trim for the number only if the trim reads on it (the Spurs' silver didn't).
        Color awayNum = Luma(AwayKit) < 0.6 ? Colors.White : AwayNumberOn(AwayKit, AwayTrim);
        // M2: players coming off at a substitution walk to the scorer's table, faded.
        foreach (var x in f.Exits)
        {
            var c = P(x.At.X, x.At.Y);
            var fill = new SolidColorBrush(x.Home ? HomeKit : AwayKit, 0.45);
            ctx.DrawEllipse(fill, new Pen(new SolidColorBrush(x.Home ? HomeTrim : AwayTrim, 0.5), Math.Max(1.5, r * 0.15)), c, r * 0.9, r * 0.9);
            int n = Numbers != null && Numbers.TryGetValue(x.Who, out var num) ? num : 0;
            var t = Text(n.ToString(CultureInfo.InvariantCulture), r * 0.85, Color.FromArgb(150, 255, 255, 255), true);
            ctx.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2));
        }
        // Run 541: the man with the ball: a soft gold glow and a white ring, under everyone.
        if (Shows(CourtMarks.Ball) && f.Holder is >= 0 and < 10)
        {
            var c = P(f.Players[f.Holder].X, f.Players[f.Holder].Y);
            ctx.DrawEllipse(HolderGlow, null, c, r * 2.3, r * 2.3);
            ctx.DrawEllipse(null, k.HolderRing, c, r * HolderRingAt, r * HolderRingAt);
        }
        for (int i = 0; i < 10; i++)
        {
            bool home = i < 5;
            var c = P(f.Players[i].X, f.Players[i].Y);
            ctx.DrawEllipse(shadow, null, new Point(c.X + r * 0.2, c.Y + r * 0.3), r, r * 0.78);
            double a = f.Headings[i];
            var trim = home ? k.HomeArrow : k.AwayArrow;
            // Run 541: a bolder point where he faces, and the man guarding the ball spreads his arms.
            using (ctx.PushTransform(Matrix.CreateScale(r, r) * Matrix.CreateRotation(a) * Matrix.CreateTranslation(c.X, c.Y)))
            {
                ctx.DrawGeometry(trim, null, Shapes.FacingPoint);
                if (f.Guard == i) ctx.DrawGeometry(null, home ? k.HomeArms : k.AwayArms, Shapes.Arms);
            }
            // Run 291 (B2): a closeout or a contest gets a hand up: a small glove off his leading side.
            if (f.HandsUp.Length > i && f.HandsUp[i])
            {
                var hand = new Point(c.X + Math.Cos(a - 0.75) * r * 1.45, c.Y + Math.Sin(a - 0.75) * r * 1.45);
                ctx.DrawEllipse(trim, HandEdge, hand, r * 0.34, r * 0.34);
            }
            // Run 356: on a painted cup floor a thin white ring keeps a blue kit off the blue wood.
            if ((home ? homeRing : ring) is { } around) ctx.DrawEllipse(null, around, c, r * 1.16, r * 1.16);
            var who = f.Who[i];
            // Run 541: his rim is his energy: it empties as he tires, amber and red where the panel's bars are (a more
            // orange amber than the panel's, so it isn't taken for a gold trim).
            if (Shows(CourtMarks.Tired) && Energy != null && Energy.TryGetValue(who, out double energy) && energy < FullRim)
            {
                ctx.DrawEllipse(home ? k.HomeFill : k.AwayFill, k.RimTrack, c, r, r);
                var pen = energy < WornBelow ? k.RimWorn : energy < TiredBelow ? k.RimTired : home ? k.HomeRim : k.AwayRim;
                using (ctx.PushTransform(Matrix.CreateScale(r, r) * Matrix.CreateTranslation(c.X, c.Y)))
                    ctx.DrawGeometry(null, pen, Shapes.Rims[Math.Clamp((int)Math.Round(energy * 100), 1, 99)]);
            }
            else ctx.DrawEllipse(home ? k.HomeFill : k.AwayFill, home ? k.HomeEdge : k.AwayEdge, c, r, r);
            int n = Numbers != null && Numbers.TryGetValue(who, out var num) ? num : i;
            var t = Text(n.ToString(CultureInfo.InvariantCulture), r * 0.95, home ? homeNum : awayNum, true);
            ctx.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2));
        }
        if (Shows(CourtMarks.Names)) DrawNames(ctx, f, s, r, P); else _names.Clear();
        // The ball, lifted by its height, over its shadow.
        var bp = P(f.Ball.X, f.Ball.Y);
        double br = Math.Max(4, s * 0.45) * (1 + f.BallZ * 0.08);
        ctx.DrawEllipse(BallShadow, null, new Point(bp.X, bp.Y + 2), br, br * 0.7);
        var lifted = new Point(bp.X, bp.Y - f.BallZ * s * 0.9);
        ctx.DrawEllipse(BallFill, BallEdge, lifted, br, br);
        ctx.DrawLine(BallSeam, new Point(lifted.X - br, lifted.Y), new Point(lifted.X + br, lifted.Y));
    }

    // ---------------------------------------------------------------- run 541: the updated discs (Danny, Dec 23)
    /// <summary>Energy from here up shows a full rim; below <see cref="TiredBelow"/> the rim is amber and below
    /// <see cref="WornBelow"/> red. The last two are the panel's bars' (green, amber, red), so the two always agree.</summary>
    public const double FullRim = 0.95, TiredBelow = 0.85, WornBelow = 0.70;
    /// <summary>A trail starts at <see cref="TrailFrom"/> ft/s and is at its strongest at <see cref="TrailFull"/>.</summary>
    public const double TrailFrom = 16, TrailFull = 17.5;
    /// <summary>How far back a trail reaches (seconds).</summary>
    public const double TrailTime = 0.28;
    /// <summary>The ball handler's ring, in disc radii.</summary>
    public const double HolderRingAt = 1.5;
    /// <summary>What the last frame drew of run 541's marks (tests read them).</summary>
    public int TrailsDrawn { get; private set; }
    public string LastWord { get; private set; } = "";
    public Rect LastWordBox { get; private set; }

    /// <summary>The pens and brushes that follow the kits and the disc's size: made once for each, not every frame.</summary>
    private sealed record KitPaints(Color Home, Color HomeT, Color Away, Color AwayT, Color Floor, double R)
    {
        /// <summary>H855: his own lane hides him.</summary>
        public bool HomeLost { get; init; }
        public required IBrush HomeFill, AwayFill, HomeArrow, AwayArrow, HomeDot, AwayDot;
        public required IBrush[] HomeTrail, AwayTrail;
        public required IPen HomeEdge, AwayEdge, HomeArms, AwayArms, HolderRing, RimTrack, HomeRim, AwayRim, RimTired, RimWorn, HomeShot, AwayShot, Burst, Rays, BurstEdge, RayEdge, Match, LaneEdge, LaneOpen, LaneShut, MissEdge, HomeMiss, AwayMiss, DotEdge;
    }
    private KitPaints? _kit;
    private KitPaints KitFor(double r)
    {
        if (!ReferenceEquals(_toneOf, Dress)) { _toneOf = Dress; _tone = FloorTone(Dress); _inner = InnerTone(Dress); _kit = null; }
        var floor = _tone;
        if (_kit is { } k && k.R == r && k.Home == HomeKit && k.HomeT == HomeTrim && k.Away == AwayKit && k.AwayT == AwayTrim && k.Floor == floor) return k;
        static IBrush B(Color c) => new SolidColorBrush(c).ToImmutable();
        static IPen Pn(Color c, double w, PenLineCap cap = PenLineCap.Flat) => new Pen(B(c), w, lineCap: cap).ToImmutable();
        double edge = Math.Max(2, r * 0.22);
        // Run 541: the point and the arms lie on the floor, so they take the side's colour that shows on it (the Celtics' tan didn't).
        Color homeArrow = OnFloor(floor, _inner, HomeTrim, HomeKit, Colors.White), awayArrow = OnFloor(floor, _inner, Lift(AwayTrim), AwayTrim, Colors.White);
        return _kit = new KitPaints(HomeKit, HomeTrim, AwayKit, AwayTrim, floor, r)
        {
            HomeLost = LostOnLane(Dress, HomeKit),
            HomeFill = B(HomeKit), AwayFill = B(AwayKit), HomeArrow = B(homeArrow), AwayArrow = B(awayArrow),
            HomeEdge = Pn(HomeTrim, edge), AwayEdge = Pn(AwayTrim, edge),
            HomeArms = Pn(homeArrow, 0.3, PenLineCap.Round), AwayArms = Pn(awayArrow, 0.3, PenLineCap.Round),   // drawn in disc radii
            HolderRing = Pn(Colors.White, Math.Max(1.5, r * 0.16)),
            RimTrack = Pn(Color.Parse("#15181E"), edge * 1.25),
            HomeRim = Pn(HomeTrim, edge * 1.25 / r), AwayRim = Pn(AwayTrim, edge * 1.25 / r),
            RimTired = Pn(Color.Parse("#FF9430"), edge * 1.25 / r), RimWorn = Pn(Color.Parse("#FF4B3E"), edge * 1.25 / r),
            HomeShot = Pn(homeArrow, r * 0.34), AwayShot = Pn(awayArrow, r * 0.34),
            Burst = Pn(Colors.White, r * 0.36), Rays = Pn(Colors.White, r * 0.3, PenLineCap.Round),
            BurstEdge = Pn(FlashEdge, r * 0.36 + 3), RayEdge = Pn(FlashEdge, r * 0.3 + 3, PenLineCap.Round),   // so white shows on white paint
            // Run 542: the lines and dots of the Filters list, dark-edged so they show on wood and on paint.
            Match = Pn(Color.FromArgb(150, 11, 15, 20), Math.Max(2, r * 0.32), PenLineCap.Round),
            LaneEdge = Pn(Color.FromArgb(120, 11, 15, 20), Math.Max(3, r * 0.42)), LaneOpen = Pn(Colors.White, Math.Max(1.5, r * 0.24)),
            LaneShut = new Pen(B(Color.Parse("#FF7B72")), Math.Max(1.5, r * 0.24), new DashStyle(new[] { 2.5, 2.5 }, 0)).ToImmutable(),
            MissEdge = Pn(Color.FromArgb(200, 255, 255, 255), r * 0.36, PenLineCap.Round), HomeMiss = Pn(ShotInk(HomeKit, HomeTrim), r * 0.18, PenLineCap.Round),
            AwayMiss = Pn(ShotInk(AwayTrim, AwayKit), r * 0.18, PenLineCap.Round), DotEdge = Pn(Colors.White, Math.Max(1, r * 0.14)),
            HomeDot = B(ShotInk(HomeKit, HomeTrim)), AwayDot = B(ShotInk(AwayTrim, AwayKit)),
            HomeTrail = Streaks(OnFloor(floor, _inner, HomeKit, HomeTrim, Colors.White)), AwayTrail = Streaks(OnFloor(floor, _inner, AwayTrim, AwayKit)),
        };
    }

    /// <summary>A shot's mark lies in a white edge, so it takes the side's colour that shows on white.</summary>
    private static Color ShotInk(params Color[] c) => OnFloor(Colors.White, c.Append(Color.Parse("#14171C")).ToArray());

    // ---------------------------------------------------------------- run 542: the Filters list's lines and dots
    /// <summary>What the last frame drew of them (tests read these).</summary>
    public int ShotsDrawn { get; private set; }
    public int MatchupsDrawn { get; private set; }
    public int LanesDrawn { get; private set; }
    public int LanesShut { get; private set; }

    /// <summary>A dot where a shot went in, a cross where one missed, in the shooter's side's colour.</summary>
    private void DrawShots(DrawingContext ctx, KitPaints k, double r, Func<double, double, Point> P)
    {
        if (Shots is not { } all) return;
        double d = r * 0.42;
        foreach (var x in all)
        {
            var c = P(x.At.X, x.At.Y);
            if (x.Made) ctx.DrawEllipse(x.Home ? k.HomeDot : k.AwayDot, k.DotEdge, c, d, d);
            else foreach (var pen in new[] { k.MissEdge, x.Home ? k.HomeMiss : k.AwayMiss })
            {
                ctx.DrawLine(pen, new Point(c.X - d, c.Y - d), new Point(c.X + d, c.Y + d));
                ctx.DrawLine(pen, new Point(c.X + d, c.Y - d), new Point(c.X - d, c.Y + d));
            }
            ShotsDrawn++;
        }
    }

    /// <summary>A line from each defender to the man he has (none in a zone: they guard areas).</summary>
    private void DrawMatchups(DrawingContext ctx, ChoreoFrame f, KitPaints k, Func<double, double, Point> P)
    {
        if (f.Script?.GuardsAt(f.Time) is not { } g) return;
        int off = f.HomeOffense ? 0 : 5, def = 5 - off;
        for (int i = 0; i < 5; i++)
        {
            var (a, b) = (f.Players[def + i], f.Players[off + g[i]]);
            ctx.DrawLine(k.Match, P(a.X, a.Y), P(b.X, b.Y));
            MatchupsDrawn++;
        }
    }

    /// <summary>How near the straight line of a pass a defender must be to shut it (feet), and how far from the passer: the
    /// man on the ball doesn't shut every one.</summary>
    public const double LaneReach = 1.7, LaneFrom = 2.5;
    /// <summary>True when no defender stands in the straight line from one man to another.</summary>
    public static bool LaneIsOpen(Spot from, Spot to, IEnumerable<Spot> defenders)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, len = Math.Max(1e-6, dx * dx + dy * dy);
        foreach (var d in defenders)
        {
            if (d.DistanceTo(from) <= LaneFrom) continue;
            double u = Math.Clamp(((d.X - from.X) * dx + (d.Y - from.Y) * dy) / len, 0, 1);
            // A man standing by the receiver is guarding him, not in the lane.
            if (u < 1 && d.DistanceTo(new Spot(from.X + dx * u, from.Y + dy * u)) < LaneReach) return false;
        }
        return true;
    }

    /// <summary>A line from the ball to each teammate: white when nobody stands in it, red and broken when a defender does.</summary>
    private void DrawLanes(DrawingContext ctx, ChoreoFrame f, KitPaints k, Func<double, double, Point> P)
    {
        int off = f.HomeOffense ? 0 : 5;
        if (f.Holder < off || f.Holder >= off + 5 || f.Script is { } c && f.Time >= c.DefenceUntil) return;
        var from = f.Players[f.Holder];
        for (int i = off; i < off + 5; i++)
        {
            if (i == f.Holder) continue;
            bool open = LaneIsOpen(from, f.Players[i], f.Players.Skip(5 - off).Take(5));
            var (a, b) = (P(from.X, from.Y), P(f.Players[i].X, f.Players[i].Y));
            ctx.DrawLine(k.LaneEdge, a, b);
            ctx.DrawLine(open ? k.LaneOpen : k.LaneShut, a, b);
            LanesDrawn++; if (!open) LanesShut++;
        }
    }

    private static readonly Color FlashEdge = Color.FromArgb(110, 10, 12, 16);
    /// <summary>The maple's middle tone, to choose a colour that shows on it.</summary>
    private static readonly Color MapleTone = Color.Parse("#D3A66E");
    private ArenaDress? _toneOf; private Color _tone = MapleTone; private Color? _inner;
    /// <summary>Run 542 (run 541's review): a two-tone campus floor's lighter wood, inside the arcs; null on the rest.</summary>
    public static Color? InnerTone(ArenaDress? d) =>
        d is { Court.Wood: WoodTone.TwoTone } && d.Broadcast is not { DressesFloor: true, Wood.Length: > 0 } ? MapleTone : null;
    /// <summary>What the open floor looks like tonight: the maple under the same tint <see cref="Tone"/>, <see cref="ProFloor"/>
    /// or a cup's paint lays over it.</summary>
    public static Color FloorTone(ArenaDress? d)
    {
        if (d == null) return MapleTone;
        if (d.Broadcast is { DressesFloor: true, Wood.Length: > 0 } show) return Mix(MapleTone, Color.Parse(show.Wood), 225 / 255.0);
        if (d.Court is { } cs)
            return cs.Wood switch
            {
                WoodTone.Light => Mix(MapleTone, Color.FromRgb(255, 246, 225), 60 / 255.0),
                WoodTone.Dark => Mix(MapleTone, Color.FromRgb(52, 30, 14), 150 / 255.0),
                WoodTone.Stained when cs.Stain.Length == 7 => Mix(MapleTone, Color.Parse(cs.Stain), 0.5),
                WoodTone.TwoTone => Mix(MapleTone, Color.FromRgb(92, 52, 20), 105 / 255.0),
                _ => MapleTone,
            };
        return d.Look?.Wood switch
        {
            WoodTone.Light => Mix(MapleTone, Color.FromRgb(255, 246, 225), 60 / 255.0),
            WoodTone.Dark => Mix(MapleTone, Color.FromRgb(52, 30, 14), 120 / 255.0),
            _ => MapleTone,
        };
    }
    /// <summary>The first of a side's colours that stands out from the floor, or the one that does so most.</summary>
    public static Color OnFloor(Color floor, params Color[] choices) => OnFloor(floor, null, choices);
    /// <summary>The same on a floor of two woods: it must stand out from both.</summary>
    public static Color OnFloor(Color floor, Color? inner, params Color[] choices)
    {
        double Shows(Color c) => Math.Min(ThemeService.Contrast(c, floor), inner is { } i ? ThemeService.Contrast(c, i) : double.MaxValue);
        foreach (var c in choices) if (Shows(c) >= 1.5) return c;
        return choices.OrderByDescending(Shows).First();
    }

    private const int TrailLevels = 8;
    /// <summary>A trail's fade from the man (full) to nothing, at eight strengths.</summary>
    private static IBrush[] Streaks(Color c) => Enumerable.Range(1, TrailLevels).Select(n =>
    {
        double k = n / (double)TrailLevels;
        Color A(double a) => Color.FromArgb((byte)(255 * a * k), c.R, c.G, c.B);
        return (IBrush)new LinearGradientBrush
        {
            StartPoint = new RelativePoint(1, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(A(0.8), 0), new GradientStop(A(0.45), 0.6), new GradientStop(A(0), 1) },
        }.ToImmutable();
    }).ToArray();

    private static Point Polar(double a, double d) => new(Math.Cos(a) * d, Math.Sin(a) * d);
    /// <summary>In a class of their own: a geometry needs the platform running, and a call such as <see cref="Fit"/> doesn't.</summary>
    private static class Shapes
    {
        private static Geometry Shape(Action<StreamGeometryContext> draw)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open()) draw(g);
            return geo;
        }
        // The shapes that turn or grow with a disc, drawn once at a radius of 1 and moved into place by a transform.
        public static readonly Geometry FacingPoint = Shape(g =>
        {
            g.BeginFigure(Polar(-1.05, 1.1), true);
            g.LineTo(new Point(1.5 + 0.24 * Math.Cos(-0.9), 0.24 * Math.Sin(-0.9)));
            g.ArcTo(new Point(1.5 + 0.24 * Math.Cos(0.9), 0.24 * Math.Sin(0.9)), new Size(0.24, 0.24), 0, false, SweepDirection.Clockwise);
            g.LineTo(Polar(1.05, 1.1));
            g.EndFigure(true);
        });
        public static readonly Geometry Arms = Shape(g =>
        {
            foreach (var (from, to) in new[] { (-1.45, -0.75), (0.75, 1.45) })
            {
                g.BeginFigure(Polar(from, 1.5), false);
                g.ArcTo(Polar(to, 1.5), new Size(1.5, 1.5), 0, false, SweepDirection.Clockwise);
                g.EndFigure(false);
            }
        });
        /// <summary>The rim at each per cent of energy, from the top, clockwise.</summary>
        public static readonly Geometry[] Rims = Enumerable.Range(0, 100).Select(n => Shape(g =>
        {
            double to = -Math.PI / 2 + 2 * Math.PI * Math.Max(1, n) / 100;
            g.BeginFigure(new Point(0, -1), false);
            g.ArcTo(Polar(to, 1), new Size(1, 1), 0, n > 50, SweepDirection.Clockwise);
            g.EndFigure(false);
        })).ToArray();
        /// <summary>A streak one unit long, from a man at (0, 0) back to a point at (−1, 0).</summary>
        public static readonly Geometry Streak = Shape(g =>
        {
            g.BeginFigure(new Point(0, -1), true); g.LineTo(new Point(-1, 0)); g.LineTo(new Point(0, 1)); g.EndFigure(true);
        });
    }
    private static readonly IBrush HolderGlow = new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.FromArgb(191, 255, 214, 90), 0), new GradientStop(Color.FromArgb(191, 255, 214, 90), 0.435), new GradientStop(Color.FromArgb(0, 255, 214, 90), 1) },
    }.ToImmutable();

    /// <summary>A short streak behind a man at a full run, along the way he came.</summary>
    private void DrawTrails(DrawingContext ctx, ChoreoFrame f, KitPaints k, double r, Func<double, double, Point> P)
    {
        TrailsDrawn = 0;
        if (f.Speeds.Length < 10) return;
        for (int i = 0; i < 10; i++)
        {
            int level = TrailLevel(f.Speeds[i]);
            if (level == 0) continue;
            var back = f.Before(i, TrailTime);
            var c = P(f.Players[i].X, f.Players[i].Y); var b = P(back.X, back.Y);
            double dx = c.X - b.X, dy = c.Y - b.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < r) continue;   // hidden under the disc
            using (ctx.PushTransform(Matrix.CreateScale(len, r * 0.85) * Matrix.CreateRotation(Math.Atan2(dy, dx)) * Matrix.CreateTranslation(c.X, c.Y)))
                ctx.DrawGeometry((i < 5 ? k.HomeTrail : k.AwayTrail)[level - 1], null, Shapes.Streak);
            TrailsDrawn++;
        }
    }
    /// <summary>How strong a trail is at a speed: 0 (none) to 8.</summary>
    public static int TrailLevel(double speed) => speed <= TrailFrom ? 0 : (int)Math.Ceiling(Math.Min(1, (speed - TrailFrom) / (TrailFull - TrailFrom)) * TrailLevels);

    private Spot? _wordAt; private bool _wordHome; private double _wordScale; private Point _wordSpot;
    /// <summary>A ring in his side's colour as a shot leaves a man's hands; a white burst and one word on a block or a
    /// steal. All of it lies under the players and their names, so it never covers one.</summary>
    private void DrawFlashes(DrawingContext ctx, ChoreoFrame f, KitPaints k, double s, double r, Func<double, double, Point> P)
    {
        LastWord = "";
        if (f.Shot is { } shot)
        {
            double u = Math.Clamp(f.ShotAge / Choreography.ShotFlash, 0, 1);
            using (ctx.PushOpacity(1 - u * u))
                ctx.DrawEllipse(null, shot.Home ? k.HomeShot : k.AwayShot, P(f.ShotAt.X, f.ShotAt.Y), r * (1.2 + u * 1.9), r * (1.2 + u * 1.9));
        }
        if (f.Stop is not { } stop) { _wordAt = null; return; }
        var c = P(f.StopAt.X, f.StopAt.Y);
        double v = f.StopAge / Choreography.ShotFlash;
        if (v < 1)
            using (ctx.PushOpacity(1 - v * v))
            {
                double q = r * 1.2;
                for (int pass = 0; pass < 2; pass++)   // a dark edge, then the white
                {
                    ctx.DrawEllipse(null, pass == 0 ? k.BurstEdge : k.Burst, c, q * (1.3 + v * 1.7), q * (1.3 + v * 1.7));
                    for (int i = 0; i < 10; i++)
                    {
                        double a = i * Math.PI / 5 + 0.2, p = q * (1.7 + v * 1.5), l = q * 0.75 * (1 - v * 0.4);
                        ctx.DrawLine(pass == 0 ? k.RayEdge : k.Rays, c + (Vector)Polar(a, p), c + (Vector)Polar(a, p + l));
                    }
                }
            }
        string word = stop.Kind == FlashKind.Block ? "BLOCK" : "STEAL";
        var side = stop.Home ? HomeKit : AwayTrim;
        var ink = ThemeService.Contrast(side, Colors.White) >= 4.5 ? side : Color.Parse("#14171C");
        var t = Text(word, Math.Clamp(s * 1.7, 12, 26), ink, true, heavy: true);
        double w = t.Width + t.Height * 0.7, h = t.Height * 1.1;
        if (_wordAt != f.StopAt || _wordHome != stop.Home || _wordScale != s) { _wordAt = f.StopAt; _wordScale = s; _wordHome = stop.Home; _wordSpot = WordSpot(f, w, h, r, s, P); }
        var at = P(_wordSpot.X, _wordSpot.Y);
        LastWord = word; LastWordBox = new Rect(at.X - w / 2, at.Y - h / 2, w, h);
        using (ctx.PushOpacity(Math.Clamp((Choreography.StopFlash - f.StopAge) * 3, 0, 1)))
        {
            ctx.DrawRectangle(WhiteFill, null, LastWordBox, h * 0.14, h * 0.14);
            ctx.DrawText(t, new Point(at.X - t.Width / 2, at.Y - t.Height / 2));
        }
    }

    /// <summary>Where the word goes, in feet, picked once as it appears: the first place around the play clear of all ten
    /// men and the names as last drawn (or the clearest), on the floor.</summary>
    private Point WordSpot(ChoreoFrame f, double w, double h, double r, double s, Func<double, double, Point> P)
    {
        var best = new Point(f.StopAt.X, f.StopAt.Y); int fewest = int.MaxValue;
        double hw = w / s / 2 + 0.5, hh = h / s / 2 + 0.5;
        foreach (var (dx, dy) in WordPlaces)
        {
            double x = Math.Clamp(f.StopAt.X + dx, hw, 94 - hw), y = Math.Clamp(f.StopAt.Y + dy, hh, 50 - hh);
            var at = P(x, y); var box = new Rect(at.X - w / 2, at.Y - h / 2, w, h);
            int over = 0;
            foreach (var m in f.Players) { var c = P(m.X, m.Y); if (box.Intersects(new Rect(c.X - r * 1.2, c.Y - r * 1.2, r * 2.4, r * 2.4))) over++; }
            foreach (var (_, name) in _names) if (box.Intersects(name)) over++;
            if (over < fewest) { fewest = over; best = new Point(x, y); }
            if (over == 0) break;
        }
        return best;
    }
    private static readonly (double X, double Y)[] WordPlaces = { (0, 6), (0, -6), (0, 9), (0, -9), (7, 5), (-7, 5), (7, -5), (-7, -5), (11, 0), (-11, 0), (0, 12), (0, -12) };

    // Run 355 (the mock-up's surname under every marker; H293): where each player's label sits, remembered so it doesn't
    // hop about as the play moves.
    private sealed class NameSlot { public int Slot; public bool Shown = true; public double FreeSince = double.NaN; }
    private readonly Dictionary<Player, NameSlot> _slots = new();
    /// <summary>Below this many px a foot only the ball handler is named.</summary>
    public const double MinNamesScale = 5;
    /// <summary>A label that had to hide comes back once its place has been free this long (seconds).</summary>
    public const double NameReturn = 0.35;
    /// <summary>The labels drawn in the last frame (tests read them).</summary>
    public IReadOnlyList<(Player Who, Rect Box)> NamesDrawn => _names;
    private readonly List<(Player Who, Rect Box)> _names = new();

    /// <summary>Surnames by the markers: the ball handler first (in gold), then the offence, then the defence. A label takes
    /// the first free place below, above, right or left of its man and keeps it while it stays free; no label is ever drawn
    /// over another label or another man, so one with no room waits.</summary>
    private void DrawNames(DrawingContext ctx, ChoreoFrame f, double s, double r, Func<double, double, Point> P)
    {
        _names.Clear();
        double now = Clock.Elapsed.TotalSeconds;
        var men = new Point[10];
        for (int i = 0; i < 10; i++) men[i] = P(f.Players[i].X, f.Players[i].Y);
        double font = Math.Max(9, r * 0.82);
        foreach (int i in Enumerable.Range(0, 10).OrderBy(i => i == f.Holder ? 0 : (i < 5) == f.HomeOffense ? 1 : 2))
        {
            bool holder = i == f.Holder;
            if (!holder && s < MinNamesScale) continue;
            var who = f.Who[i];
            var t = Text(Hardwood.Core.Engine.Lineups.Label(who, f.Who), font, holder ? Color.Parse("#F3D892") : Color.Parse("#E8EBF0"), true);
            double w = t.Width + 8, h = t.Height + 1;
            var c = men[i];
            double off = r * (holder ? HolderRingAt + 0.12 : 1.3);   // run 541: the ball handler's name sits clear of his ring
            Rect At(int slot) => slot switch
            {
                0 => new Rect(c.X - w / 2, c.Y + off, w, h),
                1 => new Rect(c.X - w / 2, c.Y - off - h, w, h),
                2 => new Rect(c.X + off + r * 0.05, c.Y - h / 2, w, h),
                _ => new Rect(c.X - off - r * 0.05 - w, c.Y - h / 2, w, h),
            };
            bool Free(Rect box)
            {
                foreach (var (_, o) in _names) if (o.Intersects(box)) return false;
                for (int k = 0; k < 10; k++)
                    if (k != i && box.Intersects(new Rect(men[k].X - r * 0.9, men[k].Y - r * 0.9, r * 1.8, r * 1.8))) return false;
                return true;
            }
            if (!_slots.TryGetValue(who, out var mem)) _slots[who] = mem = new NameSlot();
            int slot = -1;
            if (Free(At(mem.Slot))) slot = mem.Slot;
            else for (int k = 0; k < 4 && slot < 0; k++) if (Free(At(k))) slot = k;
            if (slot < 0)
            {
                mem.Shown = false; mem.FreeSince = double.NaN;
                if (!holder) continue;
                slot = 1;   // the man with the ball is always named
            }
            else if (!mem.Shown && !holder)
            {
                if (double.IsNaN(mem.FreeSince)) mem.FreeSince = now;
                if (now - mem.FreeSince < NameReturn) continue;
            }
            mem.Slot = slot; mem.Shown = true; mem.FreeSince = double.NaN;
            var at = At(slot);
            _names.Add((who, at));
            ctx.DrawRectangle(TagBack, null, at, 3, 3);
            ctx.DrawText(t, new Point(at.X + 4, at.Y + 0.5));
        }
    }

    private void BuildStatic(Size size, double s, Point o, ArenaDress dress, double scaling, string key)
    {
        _staticSize = size;
        _staticKey = key;
        StaticBuilds++;
        var floor = Extent(s, o);
        BuildCrowd(size, s, floor, dress);
        // The fallback planks (when the maple texture is missing): long lines along the floor, with short joints.
        var planks = new StreamGeometry();
        var pr = new Random(3);
        using (var g = planks.Open())
        {
            for (double y = 0.75; y < 50; y += 0.75)
            {
                g.BeginFigure(new Point(o.X, o.Y + y * s), false); g.LineTo(new Point(o.X + 94 * s, o.Y + y * s)); g.EndFigure(false);
                for (int k = 0; k < 4; k++)
                {
                    double x = o.X + pr.NextDouble() * 94 * s;
                    g.BeginFigure(new Point(x, o.Y + y * s), false); g.LineTo(new Point(x, o.Y + (y + 0.75) * s)); g.EndFigure(false);
                }
            }
        }
        _planks = planks;
        _text.Clear();
        // The cached layer, at the screen's pixel density so the lines stay crisp.
        _staticBitmap?.Dispose();
        _staticBitmap = null;
        try
        {
            var px = new PixelSize(Math.Max(1, (int)Math.Ceiling(size.Width * scaling)), Math.Max(1, (int)Math.Ceiling(size.Height * scaling)));
            var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(px, new Vector(96 * scaling, 96 * scaling));
            using (var dc = bmp.CreateDrawingContext())
                DrawStatic(dc, size, s, o, dress);
            _staticBitmap = bmp;
        }
        catch (Exception e) { _staticBitmap = null; LastRenderError = "static cache: " + e.Message; }
    }

    // D1 (run 300): the student section is drawn each frame (it bounces), from geometry built with the static layer.
    private (Geometry Geo, IBrush Brush)[] _students = Array.Empty<(Geometry, IBrush)>();
    private double _studentSize;
    private Rect _studentBlock;
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    /// <summary>Seats with a fan in them, and how many of those are students (tests read them).</summary>
    public int CrowdFans { get; private set; }
    public int StudentFans { get; private set; }
    /// <summary>The student section's offset in the last frame, in pixels (tests read it).</summary>
    public Vector StudentOffset { get; private set; }

    /// <summary>D1 (run 300; Danny: "the fans in the stands are just green and white dots"): people in the stands. Each fan
    /// is a pair of shoulders in his shirt and a head turned to the floor, smaller and darker tier by tier; empty seats show
    /// their backs; stairways and portals break the sections. The fans who jump on a make get raised hands in the pulse
    /// layer; the student section (a college home game) is kept out of the cached layer so it can bounce.</summary>
    private void BuildCrowd(Size size, double s, Rect floor, ArenaDress dress)
    {
        var crowd = Color.Parse(dress.CrowdColour);
        var away = dress.AwayCrowdColour is { } ac ? Color.Parse(ac) : (Color?)null;
        bool students = dress.Court != null && !dress.Neutral;
        var seats = CrowdLayout.Build(size, floor, s, dress.Crowd, away != null, students);
        var back = Color.Parse("#12161D");
        Color AtDepth(Color c, int depth) => Mix(c, back, depth * 0.13);
        // A shirt too dark to tell from the dark stands is lifted a little (still the team's colour).
        Color Readable(Color c) => Luma(c) < 0.3 ? Mix(c, Colors.White, 0.22) : c;
        var shirtCols = new[] { Readable(crowd), Readable(Color.Parse(dress.Trim)), Color.Parse("#E9ECF1"), Color.Parse("#454B57"), Readable(away ?? crowd) };
        var skins = CrowdLayout.SkinTones.Select(Color.Parse).ToArray();
        var groups = new Dictionary<(int Layer, int Index, int Depth), StreamGeometry>();
        var open = new Dictionary<(int, int, int), StreamGeometryContext>();
        StreamGeometryContext G(int layer, int index, int depth)
        {
            var key = (layer, index, depth);
            if (open.TryGetValue(key, out var c)) return c;
            var geo = new StreamGeometry(); groups[key] = geo;
            return open[key] = geo.Open();
        }
        // Layers: 0 shirts (by kind), 1 heads (by skin), 2 empty seats, 3 portals, 4 brass, 5 drums; 10+ the students.
        var pulseHome = new StreamGeometry(); var pulseAway = new StreamGeometry();
        var ph = pulseHome.Open(); var pa = pulseAway.Open();
        int fans = 0, studentsN = 0;
        Rect? block = null;
        double studentSize = 0;
        foreach (var seat in seats)
        {
            var c = seat.At; double sz = seat.Size; var f = seat.Facing;
            switch (seat.Kind)
            {
                case CrowdLayout.Kind.Portal:
                    Box(G(3, 0, 0), c, sz * 1.1, sz * 1.0);
                    continue;
                case CrowdLayout.Kind.Empty:
                    Shoulders(G(2, 0, seat.Depth), c, f, sz * 0.9, 0.55);
                    continue;
            }
            // Every fan sits in a seat: its back shows behind him, so the rows read as rows.
            Shoulders(G(2, 0, seat.Depth), c - f * (sz * 0.55), f, sz * 0.95, 0.4);
            fans++;
            bool student = seat.Kind is CrowdLayout.Kind.Student or CrowdLayout.Kind.Band;
            int shirt = seat.Kind switch
            {
                CrowdLayout.Kind.Student => 0,
                CrowdLayout.Kind.Band => 1,
                _ => (int)seat.Kind,
            };
            if (student)
            {
                if (seat.Kind == CrowdLayout.Kind.Student) { studentsN++; studentSize = sz; }
                var r = new Rect(c.X - sz * 1.4, c.Y - sz * 1.2, sz * 2.8, sz * 2.4);
                block = block is { } b0 ? b0.Union(r) : r;
            }
            int layer = student ? 10 : 0;
            Shoulders(G(layer, shirt, student ? 0 : seat.Depth), c, f, sz, 0.72);
            Circle(G(layer + 1, seat.Skin, student ? 0 : seat.Depth), c + f * (sz * 0.1), sz * 0.42);
            if (seat.Instrument == 1) Circle(G(layer + 4, 0, 0), c + new Vector(-f.Y, f.X) * (sz * 0.95) + f * (sz * 0.4), sz * 0.36);
            else if (seat.Instrument == 2) Circle(G(layer + 5, 0, 0), c + f * (sz * 0.95), sz * 0.5);
            if (seat.Rises && !student)
            {
                // Hands up on a make: one each side of the head, out past the shoulders.
                var pg = seat.Kind == CrowdLayout.Kind.Away ? pa : ph;
                var across = new Vector(-f.Y, f.X);
                Shoulders(pg, c, f, sz * 1.05, 0.62);
                Circle(pg, c + across * (sz * 1.15) - f * (sz * 0.35), sz * 0.32);
                Circle(pg, c - across * (sz * 1.15) - f * (sz * 0.35), sz * 0.32);
            }
        }
        foreach (var c in open.Values) c.Dispose();
        ph.Dispose(); pa.Dispose();
        IBrush Brush((int Layer, int Index, int Depth) k) => new SolidColorBrush(k.Layer switch
        {
            0 or 10 => AtDepth(shirtCols[k.Index], k.Depth),
            1 or 11 => AtDepth(skins[k.Index], k.Depth),
            2 => AtDepth(Color.Parse("#2A303B"), k.Depth),
            3 => Color.Parse("#07090C"),
            4 or 14 => Color.Parse("#D9B44A"),
            _ => Color.Parse("#EDEFF2"),
        });
        // Shirts under heads, the back tiers first.
        _crowd = groups.Where(g => g.Key.Layer < 10).OrderBy(g => g.Key.Layer is 3 or 2 ? 0 : 1).ThenByDescending(g => g.Key.Depth).ThenBy(g => g.Key.Layer)
            .Select(g => ((Geometry)g.Value, Brush(g.Key))).ToArray();
        _students = groups.Where(g => g.Key.Layer >= 10).OrderBy(g => g.Key.Layer).Select(g => ((Geometry)g.Value, Brush(g.Key))).ToArray();
        _studentSize = studentSize;
        _studentBlock = block ?? default;
        _pulseHome = pulseHome; _pulseAway = away != null ? pulseAway : null;
        CrowdFans = fans; StudentFans = studentsN;
    }

    /// <summary>The student section, standing and bouncing: a slow sway, and a jump when the home side scores.</summary>
    private void DrawStudents(DrawingContext ctx)
    {
        if (_students.Length == 0) { StudentOffset = default; return; }
        double t = Clock.Elapsed.TotalSeconds, sz = Math.Max(1, _studentSize);
        double dx = Math.Sin(t * 2.1) * sz * 0.22, dy = -Math.Abs(Math.Sin(t * 4.2)) * sz * 0.18;
        if (Frame is { Burst: { Made: true } } f && f.BurstAge < 1 && f.HomeOffense)
            dy -= Math.Abs(Math.Sin(f.BurstAge * Math.PI * 3)) * sz * 0.9 * (1 - f.BurstAge * 0.5);
        StudentOffset = new Vector(dx, dy);
        // Kept inside its own block, so a jump never spills over the seats round it.
        using (ctx.PushClip(_studentBlock))
        using (ctx.PushTransform(Matrix.CreateTranslation(dx, dy)))
            foreach (var (geo, brush) in _students) ctx.DrawGeometry(brush, null, geo);
    }

    private static Color Mix(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    /// <summary>A fan's shoulders from above: a rounded six-sided shape, wide across and shallow towards the floor.</summary>
    private static void Shoulders(StreamGeometryContext g, Point c, Vector facing, double half, double depth)
    {
        var across = new Vector(-facing.Y, facing.X);
        var f = facing * (half * depth);
        g.BeginFigure(c + across * half, true);
        g.LineTo(c + across * (half * 0.7) + f);
        g.LineTo(c - across * (half * 0.7) + f);
        g.LineTo(c - across * half);
        g.LineTo(c - across * (half * 0.7) - f);
        g.LineTo(c + across * (half * 0.7) - f);
        g.EndFigure(true);
    }

    private static void Circle(StreamGeometryContext g, Point c, double r)
    {
        g.BeginFigure(new Point(c.X + r, c.Y), true);
        g.ArcTo(new Point(c.X - r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise);
        g.ArcTo(new Point(c.X + r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise);
        g.EndFigure(true);
    }

    private static void Box(StreamGeometryContext g, Point c, double hw, double hh)
    {
        g.BeginFigure(new Point(c.X - hw, c.Y - hh), true);
        g.LineTo(new Point(c.X + hw, c.Y - hh)); g.LineTo(new Point(c.X + hw, c.Y + hh)); g.LineTo(new Point(c.X - hw, c.Y + hh));
        g.EndFigure(true);
    }

    private static Geometry Arc(Point centre, double radius, double from, double sweep)
    {
        var geo = new StreamGeometry();
        using var g = geo.Open();
        g.BeginFigure(new Point(centre.X + Math.Cos(from) * radius, centre.Y + Math.Sin(from) * radius), false);
        double to = from + sweep;
        g.ArcTo(new Point(centre.X + Math.Cos(to) * radius, centre.Y + Math.Sin(to) * radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        g.EndFigure(false);
        return geo;
    }

    /// <summary>Run 305 (Danny's note A): where the play call sits: in the attacking half, between midcourt and the arc,
    /// by the far sideline (away from the benches and the scorer's table), in feet.</summary>
    public static Point CallAt(bool homeOffense) => new(homeOffense ? 56 : 38, 4.5);

    /// <summary>The play call the offence ran this trip (<see cref="ChoreoFrame.Call"/>): a dark tag with the offence's
    /// colour down its left edge, a small "PLAY" and the call, drawn under the players.</summary>
    private void DrawCall(DrawingContext ctx, ChoreoFrame f, double s, Func<double, double, Point> P)
    {
        if (string.IsNullOrEmpty(f.Call)) return;
        // Review (run 305): on a small court the tag would cover half the floor; the score bug's tag carries the call there.
        if (s < MinCallScale) return;
        LastCallDrawn = f.Call;
        var at = CallAt(f.HomeOffense);
        var c = P(at.X, at.Y);
        double size = Math.Min(s * 1.25, 22);
        var call = Text(f.Call, size, Colors.White, true, heavy: true);
        var label = Text("PLAY", Math.Max(8, size * 0.62), Color.Parse("#AAB3C2"), true);
        double stripe = Math.Max(3, size * 0.3), pad = Math.Max(4, size * 0.4);
        double w = stripe + pad + label.Width + pad * 0.8 + call.Width + pad, h = call.Height + pad * 0.6;
        var box = new Rect(c.X - w / 2, c.Y - h / 2, w, h);
        ctx.DrawRectangle(TagBack, null, box, 4, 4);
        var team = f.HomeOffense ? HomeKit : Lift(AwayTrim);
        ctx.DrawRectangle(new SolidColorBrush(Luma(team) < 0.12 ? Lift(team) : team), null, new Rect(box.X, box.Y, stripe, h), 4, 4);
        ctx.DrawText(label, new Point(box.X + stripe + pad, c.Y - label.Height / 2));
        ctx.DrawText(call, new Point(box.X + stripe + pad + label.Width + pad * 0.8, c.Y - call.Height / 2));
    }

    /// <summary>Below this many px a foot the call isn't drawn on the floor (the score bug says it).</summary>
    public const double MinCallScale = 5;

    /// <summary>The last play call this court drew (for tests).</summary>
    public string LastCallDrawn { get; private set; } = "";

    private FormattedText Text(string s, double size, Color c, bool bold, string? family = null, bool heavy = false)
    {
        string key = $"{s}|{size:0.0}|{c}|{bold}|{family}|{heavy}";
        if (_text.TryGetValue(key, out var t)) return t;
        if (_text.Count > 400) _text.Clear();
        t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family ?? "Inter", FontStyle.Normal, heavy ? FontWeight.Black : bold ? FontWeight.Bold : FontWeight.Normal), size, new SolidColorBrush(c));
        _text[key] = t;
        return t;
    }

    private void Vertical(DrawingContext ctx, string text, Point centre, double size, Color c, double angle, bool heavy = false, bool halo = false)
    {
        var t = Text(text, size, c, true, heavy: heavy);
        using (ctx.PushTransform(Matrix.CreateTranslation(-t.Width / 2, -t.Height / 2) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(centre.X, centre.Y)))
        {
            if (halo) Halo(ctx, Text(text, size, OnMark(c), true, heavy: heavy), new Point(0, 0), Math.Max(1, size * 0.07));
            ctx.DrawText(t, new Point(0, 0));
        }
    }

    /// <summary>Run 298: a logo image scaled to fit <paramref name="box"/> (its shape kept, centred), smoothly filtered.</summary>
    private static void DrawLogo(DrawingContext ctx, Avalonia.Media.Imaging.Bitmap logo, Rect box)
    {
        var dest = CourtLogos.Fit(logo, box);
        using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality }))
            ctx.DrawImage(logo, new Rect(logo.Size), dest);
    }

    /// <summary>The text drawn at eight small offsets round <paramref name="at"/>: an outline under the real text.</summary>
    private static void Halo(DrawingContext ctx, FormattedText edge, Point at, double d)
    {
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            ctx.DrawText(edge, new Point(at.X + d * Math.Cos(a), at.Y + d * Math.Sin(a)));
        }
    }

    /// <summary>C1 (run 297): the wood's tone over the maple: lighter, darker, a stain, or two tones (the floor outside the
    /// three-point arcs darker than inside them).</summary>
    private static void Tone(DrawingContext ctx, CourtStyle cs, Rect wood, Func<double, double, Point> P, double s)
    {
        IBrush? tint = cs.Wood switch
        {
            WoodTone.Light => new SolidColorBrush(Color.FromArgb(60, 255, 246, 225)),
            WoodTone.Dark => new SolidColorBrush(Color.FromArgb(150, 52, 30, 14)),
            WoodTone.Stained when cs.Stain.Length == 7 => new SolidColorBrush(Color.Parse(cs.Stain), 0.5),
            WoodTone.TwoTone => new SolidColorBrush(Color.FromArgb(105, 92, 52, 20)),
            _ => null,
        };
        if (tint == null) return;
        if (cs.Wood != WoodTone.TwoTone) { ctx.FillRectangle(tint, wood); return; }
        var inside = new GeometryGroup { Children = { ThreeArea(P, s, false), ThreeArea(P, s, true) } };
        ctx.DrawGeometry(tint, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(wood), inside));
    }

    /// <summary>Run 376: a pro club's floor: the wood's tone, a pattern in it (tone on tone, under the lines) and the arena's name.</summary>
    private void ProFloor(DrawingContext ctx, Hardwood.Core.Graphics.FloorLook look, Rect court, Color paint, Func<double, double, Point> P, double s)
    {
        if (look.Wood == WoodTone.Light) ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(60, 255, 246, 225)), court);
        if (look.Wood == WoodTone.Dark) ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(120, 52, 30, 14)), court);
        var stain = new SolidColorBrush(Color.FromArgb(look.Wood == WoodTone.Dark ? (byte)46 : (byte)30, 92, 48, 14));
        Geometry G(string path) => Geometry.Parse(path);
        // In feet: the court is 94 x 50.
        using (ctx.PushClip(court))
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(P(0, 0).X, P(0, 0).Y)))
        {
            void Each(int n, Func<int, string> path) { for (int i = 0; i < n; i++) ctx.DrawGeometry(stain, null, G(path(i))); }
            switch (look.Pattern)
            {
                case Hardwood.Core.Graphics.FloorPattern.Rings: for (int r = 12; r < 60; r += 6) ctx.DrawEllipse(null, new Pen(stain, r % 12 == 0 ? 3 : 1.6), new Point(47, 25), r, r); break;
                case Hardwood.Core.Graphics.FloorPattern.Sash: ctx.DrawGeometry(stain, null, G("M20 50L52 0H74L42 50Z")); break;
                case Hardwood.Core.Graphics.FloorPattern.Strata: Each(5, i => $"M0 {i * 10 + 3}H30L38 {i * 10 + 7}H56L64 {i * 10 + 1}H94V{i * 10 + 5}H64L56 {i * 10 + 11}H38L30 {i * 10 + 7}H0Z"); break;
                case Hardwood.Core.Graphics.FloorPattern.Chevrons: Each(6, i => $"M{i * 16} 0H{i * 16 + 7}L{i * 16 + 15} 25L{i * 16 + 7} 50H{i * 16}L{i * 16 + 8} 25Z"); break;
                case Hardwood.Core.Graphics.FloorPattern.Diamonds: ctx.DrawGeometry(stain, null, G("M47 -8L94 25L47 58L0 25ZM47 6L74 25L47 44L20 25Z")); break;
                case Hardwood.Core.Graphics.FloorPattern.Checks: for (int x = 0; x < 19; x++) for (int y = x % 2; y < 10; y += 2) ctx.FillRectangle(stain, new Rect(x * 5, y * 5, 5, 5)); break;
                case Hardwood.Core.Graphics.FloorPattern.Sunburst:
                    for (int i = 0; i < 12; i++)
                    {
                        double a = i * Math.PI / 6, b = a + Math.PI / 12;
                        ctx.DrawGeometry(stain, null, G(FormattableString.Invariant($"M47 25L{47 + 70 * Math.Cos(a):0.##} {25 + 70 * Math.Sin(a):0.##}L{47 + 70 * Math.Cos(b):0.##} {25 + 70 * Math.Sin(b):0.##}Z")));
                    }
                    break;
            }
        }
        if (look.Arena.Length == 0) return;
        var ink = look.Wood == WoodTone.Dark ? Colors.White : Luma(paint) <= 0.45 ? paint : Color.Parse("#14171C");
        double size = Math.Clamp(s * 1.15, 8, 20);
        var t = Text(look.Arena, size, ink, true, heavy: true);
        if (t.Width > 16 * s) { size *= 16 * s / t.Width; t = Text(look.Arena, size, ink, true, heavy: true); }
        if (size < 5) return;
        foreach (var at in new[] { P(35, 7.5), P(59, 42.5) }) ctx.DrawText(t, new Point(at.X - t.Width / 2, at.Y - t.Height / 2));
    }

    /// <summary>The floor inside one college three-point line (the arc and its corner straights), closed.</summary>
    private static Geometry ThreeArea(Func<double, double, Point> P, double s, bool right)
    {
        const double r = 22.146, corner = 21.65;
        double bx = right ? 88.75 : 5.25, dir = right ? -1 : 1, baseX = right ? 94 : 0;
        double straight = Math.Cos(Math.Asin(corner / r)) * r;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(P(baseX, 25 - corner), true);
            g.LineTo(P(bx + dir * straight, 25 - corner));
            g.ArcTo(P(bx + dir * straight, 25 + corner), new Size(r * s, r * s), 0, false, right ? SweepDirection.CounterClockwise : SweepDirection.Clockwise);
            g.LineTo(P(baseX, 25 + corner));
            g.EndFigure(true);
        }
        return geo;
    }

    /// <summary>C1 (run 297): centre court on a campus floor: the school's big letter or word in a heavy face (an outline in
    /// white keeps it off the paint), the arena's name above the circle and the court's name below it.</summary>
    private void CampusCentre(DrawingContext ctx, CourtStyle cs, Func<double, double, Point> P, double s, Avalonia.Media.Imaging.Bitmap? logo)
    {
        var c0 = P(47, 25);
        var mark = Color.Parse(cs.CentreColour.Length == 7 ? cs.CentreColour : "#FFFFFF");
        if (logo != null)
        {
            // Run 298: the player's own logo file at centre court, scaled to fit a 17 x 12 ft box (wider than the circle,
            // as real centre logos are), keeping its shape.
            DrawLogo(ctx, logo, new Rect(P(47 - 8.5, 25 - 6), P(47 + 8.5, 25 + 6)));
        }
        else if (cs.Centre != CentreMark.Circle && cs.CentreText.Length > 0)
        {
            // A letter fills the circle; a word spans it (shrunk to fit 15 ft).
            double size = cs.Centre == CentreMark.Letter ? 9.5 * s : 5.5 * s;
            var t = Text(cs.CentreText, size, mark, true, heavy: true);
            if (t.Width > 15 * s) { size *= 15 * s / t.Width; t = Text(cs.CentreText, size, mark, true, heavy: true); }
            var at = new Point(c0.X - t.Width / 2, c0.Y - t.Height / 2);
            var edge = Text(cs.CentreText, size, OnMark(mark), true, heavy: true);
            double d = Math.Max(1, s * 0.12);
            foreach (var (dx, dy) in new[] { (-d, 0.0), (d, 0.0), (0.0, -d), (0.0, d) }) ctx.DrawText(edge, new Point(at.X + dx, at.Y + dy));
            ctx.DrawText(t, at);
        }
        // The names on the wood: in the school's colour, or the lettering's on a dark floor.
        var onWood = OnWood(cs, mark);
        double nameSize = Math.Clamp(s * 1.35, 9, 24);
        foreach (var (name, y) in new[] { (cs.Arena, 13.5), (cs.CourtName, 36.5) })
        {
            if (name.Length == 0) continue;
            double size = nameSize;
            var t = Text(name, size, onWood, true, heavy: true);
            if (t.Width > 36 * s) { size *= 36 * s / t.Width; t = Text(name, size, onWood, true, heavy: true); }
            // Review (run 297): a mid-tone colour (Carolina blue, an orange) on maple is close in brightness: a thin halo
            // in the opposite tone keeps every name readable.
            var at = new Point(c0.X - t.Width / 2, P(47, y).Y - t.Height / 2);
            Halo(ctx, Text(name, size, OnMark(onWood), true, heavy: true), at, Math.Max(1, s * 0.08));
            ctx.DrawText(t, at);
        }
    }

    /// <summary>Text painted on the wood: on a dark or stained floor the lettering's colour; on maple the darker of the
    /// centre mark's and the lettering's colours, or near-black when both are too light to read on maple (a gold
    /// secondary on light maple all but vanished).</summary>
    private static Color OnWood(CourtStyle cs, Color mark)
    {
        var lettering = Color.Parse(cs.Lettering.Length == 7 ? cs.Lettering : "#14171C");
        if (cs.Wood is WoodTone.Dark or WoodTone.Stained) return lettering;
        var darker = Luma(mark) <= Luma(lettering) ? mark : lettering;
        return Luma(darker) <= 0.7 ? darker : Color.Parse("#14171C");
    }

    private static Color OnMark(Color c) => Luma(c) > 0.6 ? Color.Parse("#14171C") : Colors.White;

    private static string Spaced(string s) => s.Length <= 12 ? string.Join(" ", s.ToCharArray()).Replace("   ", "  ") : s;
    /// <summary>The number on a light away shirt: the club's trim when it reads (3:1), else near-black.</summary>
    public static Color AwayNumberOn(Color kit, Color trim) => ThemeService.Contrast(kit, trim) >= 3 ? trim : Color.Parse("#14171C");
    private static double Luma(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
    private static Color Lift(Color c) => Luma(c) >= 0.35 ? c : Color.FromRgb((byte)(c.R + (255 - c.R) * 0.5), (byte)(c.G + (255 - c.G) * 0.5), (byte)(c.B + (255 - c.B) * 0.5));
}
