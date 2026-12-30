using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Visual run V1 (`claude/danny-pixel-match-view-dec25.md`): the match in pixels, beside <see cref="MatchCourt"/> and fed the same things. <see cref="PixelMatch"/> paints the moment; this
/// chooses the part of it to show (the camera follows the ball, or the whole court) and puts it on screen with hard edges at any size. Presentation only.
/// </summary>
public sealed class PixelCourt : Control
{
    public static readonly StyledProperty<ChoreoFrame?> FrameProperty = MatchCourt.FrameProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<ArenaDress?> DressProperty = MatchCourt.DressProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<CourtMarkings> MarkingsProperty = MatchCourt.MarkingsProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<Color> HomeKitProperty = MatchCourt.HomeKitProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<Color> HomeTrimProperty = MatchCourt.HomeTrimProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<Color> AwayKitProperty = MatchCourt.AwayKitProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<Color> AwayTrimProperty = MatchCourt.AwayTrimProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<IReadOnlyDictionary<Player, int>?> NumbersProperty = MatchCourt.NumbersProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<CourtMarks> MarksProperty = MatchCourt.MarksProperty.AddOwner<PixelCourt>();
    /// <summary>The whole court, rather than the camera that follows the ball.</summary>
    public static readonly StyledProperty<bool> WholeProperty = AvaloniaProperty.Register<PixelCourt, bool>(nameof(Whole));
    /// <summary>The day of the game, for the players' ages.</summary>
    public static readonly StyledProperty<DateOnly> OnProperty = AvaloniaProperty.Register<PixelCourt, DateOnly>(nameof(On), new DateOnly(2026, 11, 1));

    /// <summary>Visual run V2: who is in the building and what they hold up.</summary>
    public static readonly StyledProperty<ArenaNight?> NightProperty = AvaloniaProperty.Register<PixelCourt, ArenaNight?>(nameof(Night));
    public ArenaNight? Night { get => GetValue(NightProperty); set => SetValue(NightProperty, value); }

    /// <summary>Visual run V6: your players' energy, the shots so far, and how many seconds of play go by in one real one.</summary>
    public static readonly StyledProperty<IReadOnlyDictionary<Player, double>?> EnergyProperty = MatchCourt.EnergyProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<IReadOnlyList<CourtShot>?> ShotsProperty = MatchCourt.ShotsProperty.AddOwner<PixelCourt>();
    public static readonly StyledProperty<double> PaceProperty = AvaloniaProperty.Register<PixelCourt, double>(nameof(Pace), 1);
    public IReadOnlyDictionary<Player, double>? Energy { get => GetValue(EnergyProperty); set => SetValue(EnergyProperty, value); }
    public IReadOnlyList<CourtShot>? Shots { get => GetValue(ShotsProperty); set => SetValue(ShotsProperty, value); }
    public double Pace { get => GetValue(PaceProperty); set => SetValue(PaceProperty, value); }

    /// <summary>Visual run V7: who is captain, hot, hurt, and has been on.</summary>
    public static readonly StyledProperty<CourtPeople?> PeopleProperty = AvaloniaProperty.Register<PixelCourt, CourtPeople?>(nameof(People));
    public CourtPeople? People { get => GetValue(PeopleProperty); set => SetValue(PeopleProperty, value); }

    /// <summary>Visual run V10: a big moment on the floor (the fives introduced, a trophy) and how far into it the picture is (seconds); null: the game.</summary>
    public static readonly StyledProperty<PixelProgram?> MomentProperty = AvaloniaProperty.Register<PixelCourt, PixelProgram?>(nameof(Moment));
    public static readonly StyledProperty<double> MomentAtProperty = AvaloniaProperty.Register<PixelCourt, double>(nameof(MomentAt));
    public PixelProgram? Moment { get => GetValue(MomentProperty); set => SetValue(MomentProperty, value); }
    public double MomentAt { get => GetValue(MomentAtProperty); set => SetValue(MomentAtProperty, value); }

    /// <summary>Visual run V18: the career mark just passed, or null.</summary>
    public static readonly StyledProperty<PixelHonour?> HonourProperty = AvaloniaProperty.Register<PixelCourt, PixelHonour?>(nameof(Honour));
    public PixelHonour? Honour { get => GetValue(HonourProperty); set => SetValue(HonourProperty, value); }

    /// <summary>Visual run V19: the night's other games, for the board; null: none.</summary>
    public static readonly StyledProperty<NightScores?> ScoresProperty = AvaloniaProperty.Register<PixelCourt, NightScores?>(nameof(Scores));
    public NightScores? Scores { get => GetValue(ScoresProperty); set => SetValue(ScoresProperty, value); }

    public ChoreoFrame? Frame { get => GetValue(FrameProperty); set => SetValue(FrameProperty, value); }
    public ArenaDress? Dress { get => GetValue(DressProperty); set => SetValue(DressProperty, value); }
    public CourtMarkings Markings { get => GetValue(MarkingsProperty); set => SetValue(MarkingsProperty, value); }
    public Color HomeKit { get => GetValue(HomeKitProperty); set => SetValue(HomeKitProperty, value); }
    public Color HomeTrim { get => GetValue(HomeTrimProperty); set => SetValue(HomeTrimProperty, value); }
    public Color AwayKit { get => GetValue(AwayKitProperty); set => SetValue(AwayKitProperty, value); }
    public Color AwayTrim { get => GetValue(AwayTrimProperty); set => SetValue(AwayTrimProperty, value); }
    public IReadOnlyDictionary<Player, int>? Numbers { get => GetValue(NumbersProperty); set => SetValue(NumbersProperty, value); }
    public CourtMarks Marks { get => GetValue(MarksProperty); set => SetValue(MarksProperty, value); }
    public bool Whole { get => GetValue(WholeProperty); set => SetValue(WholeProperty, value); }
    public DateOnly On { get => GetValue(OnProperty); set => SetValue(OnProperty, value); }

    static PixelCourt()
    {
        AffectsRender<PixelCourt>(FrameProperty, DressProperty, MarkingsProperty, HomeKitProperty, HomeTrimProperty, AwayKitProperty, AwayTrimProperty, NumbersProperty, MarksProperty, WholeProperty, OnProperty, NightProperty, EnergyProperty, ShotsProperty, PeopleProperty, MomentProperty, MomentAtProperty, HonourProperty);
        ClipToBoundsProperty.OverrideDefaultValue<PixelCourt>(true);
    }

    /// <summary>The last drawing error (tests read it; a frame that fails is skipped, never the game).</summary>
    public static string? LastRenderError { get; private set; }
    public static void ForgetError() => LastRenderError = null;
    public PixelMatch? Match { get; private set; }
    public int FramesDrawn { get; private set; }
    public List<double> FrameMs { get; } = new();
    /// <summary>The part of the picture on screen (art pixels), and how many device pixels each of its pixels takes.</summary>
    public Rect Shown { get; private set; }
    public double Scale { get; private set; } = 1;

    private ArenaDress? _dress; private ArenaNight? _night; private string _key = ""; private int _tones = -1;
    private WriteableBitmap? _bmp;
    private double _camX = double.NaN, _camY; private double _camAt; private Choreography? _camTrip; private double _camTime;

    public override void Render(DrawingContext ctx)
    {
        if (Bounds.Width < 20 || Bounds.Height < 20 || Frame is not { } f || f.Who.Length < 10) return;
        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var match = Ready();
            double dpi = Dpi();
            var size = new PixelSize(Math.Max(1, (int)Math.Round(Bounds.Width * dpi)), Math.Max(1, (int)Math.Round(Bounds.Height * dpi)));
            var marks = match.Marks; double scale = ScaleFor(size, Whole); match.Pace = Pace; match.People = People ?? CourtPeople.None; match.Honour = Honour; match.Sideline.Scores = Scores;
            (marks.Show, marks.Energy, marks.Shots, marks.Letters, marks.HolderOnly) = (Marks, Energy, Shots, PixelMarks.LettersFor(scale, dpi), scale / dpi < NamesFrom);
            var pic = Moment is { } show ? match.Draw(f, show, MomentAt) : match.Draw(f);
            if (_bmp == null || _bmp.PixelSize != size) { _bmp?.Dispose(); _bmp = new WriteableBitmap(size, new Vector(96 * dpi, 96 * dpi), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque); }
            Aim(size, match, f);
            using (var to = _bmp.Lock()) Show(pic, to);
            ctx.DrawImage(_bmp, new Rect(0, 0, size.Width, size.Height), new Rect(Bounds.Size));
            FramesDrawn++;
            if (FrameMs.Count < 20000) FrameMs.Add(sw.Elapsed.TotalMilliseconds);
        }
        catch (Exception e) { LastRenderError = e.ToString(); Hardwood.Core.Diagnostics.Log.Caught("PixelCourt", e); }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Graphics.LogoPackService.Changed -= Forget; PixelTones.Changed -= Repaint;
        _bmp?.Dispose(); _bmp = null; Match = null; _key = "";
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Graphics.LogoPackService.Changed += Forget; PixelTones.Changed += Repaint; }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e) { base.OnPropertyChanged(e); if (e.Property == IsVisibleProperty || e.Property == WholeProperty) _camX = double.NaN; }   // it opens on the ball
    private void Repaint() => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);
    private void Forget() { _key = ""; Repaint(); }

    /// <summary>Real screen pixels to one of this control's units: the screen's own scaling and the game's text size, which enlarges the whole page.</summary>
    private double Dpi()
    {
        if (VisualRoot is not TopLevel top) return 1;
        double grown = this.TransformToVisual(top) is { } m ? Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12) : 1;
        return Math.Clamp(top.RenderScaling * grown, 0.25, 8);
    }

    /// <summary>The player drawn at a point of this control, or null on the empty floor.</summary>
    public Player? PlayerAt(Point at)
    {
        if (Match is not { } m || Frame is not { } f || Scale <= 0 || Moment != null) return null;
        double dpi = Dpi();
        int i = m.ManAt(Shown.X + at.X * dpi / Scale, Shown.Y + at.Y * dpi / Scale);
        return i < 0 || i >= f.Who.Length ? null : f.Who[i];
    }

    // ---- the building and the men, made once a game (and again when a tone or a logo has been read)
    private PixelMatch Ready()
    {
        string key = $"{Markings}|{HomeKit}|{HomeTrim}|{AwayKit}|{AwayTrim}|{On}|{Numbers?.Count}";
        bool same = Match != null && key == _key && ReferenceEquals(_dress, Dress) && ReferenceEquals(_night, Night);
        if (Match != null && same && _tones == PixelTones.Version) return Match;
        var d = Dress ?? new ArenaDress("#1D3FA3", "#F0A33A", "#F4F1EA", "HOME", "HOME", "", null, "", false);
        var arena = same ? Match!.Arena : new PixelArena(House(d, Markings, U(HomeKit), U(AwayKit), Night));
        var before = Night != null && ReferenceEquals(_night, Night) ? Match : null;
        (_key, _dress, _night, _tones) = (key, Dress, Night, PixelTones.Version);
        var on = On; var numbers = Numbers;
        Match = new PixelMatch(arena, PixelKit.Of(U(HomeKit), U(HomeTrim)), PixelKit.Of(U(AwayKit), U(AwayTrim)),
            p => PlayerLook.Of(p, on, PixelTones.For(p)), p => numbers != null && numbers.TryGetValue(p, out int n) ? n : 0);
        if (before != null) Match.TakeOver(before); return Match;
    }

    private static uint U(Color c) => PixelCanvas.Rgb(c.R, c.G, c.B);

    /// <summary>The same floor the disc view paints (its wood, lanes, names and mark), as the pixel building needs it.</summary>
    public static PixelHouse House(ArenaDress d, CourtMarkings lines, uint homeKit, uint awayKit, ArenaNight? night = null)
    {
        uint paint = PixelCanvas.Hex(d.Paint), trim = PixelCanvas.Hex(d.Trim), letters = PixelCanvas.Hex(d.Lettering);
        var cs = d.Court; var show = d.Broadcast is { DressesFloor: true } pk ? pk : null;
        uint apron = show != null ? PixelCanvas.Hex(show.Apron) : cs is { Border.Length: 7 } ? PixelCanvas.Hex(cs.Border) : paint;
        if (show != null) letters = PixelCanvas.Hex(show.ApronInk); else if (cs is { Lettering.Length: 7 }) letters = PixelCanvas.Hex(cs.Lettering);
        // Lettering that would sink into the apron is white or near-black instead.
        if (Math.Abs(PixelCanvas.Luma(letters) - PixelCanvas.Luma(apron)) < 0.4) letters = PixelCanvas.Luma(apron) > 0.5 ? PixelHead.Ink : PixelHead.White;
        var look = cs == null && show is not { Wood.Length: > 0 } ? d.Look : null;
        uint? lane = look is { PaintedLanes: false } ? null : look is { SecondLanes: true } && PixelCanvas.Luma(trim) < 0.75 ? trim : cs == null ? paint : cs.LaneFill.Length == 7 ? PixelCanvas.Hex(cs.LaneFill) : null;
        // The wood is a shade lighter and warmer than the disc view's, as the sample pictures have it.
        uint wood = PixelCanvas.Mix(U(MatchCourt.FloorTone(d)), 0xFFF2C68A, 0.3);
        uint? inner = MatchCourt.InnerTone(d) is { } i ? PixelCanvas.Mix(U(i), 0xFFF2C68A, 0.3) : null;
        PixelCanvas? mark = null; string centre = d.CentreText; uint ink = paint;
        // Visual run V21: a tournament's middle is the tournament's, not one side's: its logo when he has one, else its name.
        if (night is { Nation: true, Split: true }) { mark = Logo(d.Marks, 128, 96); centre = d.LeftBaseline; }
        else if (night is { Nation: true } && d.CrestTeam is { } nation)   // (never a logo file: "DEN" would find Denver's)
            mark = PixelHost.Badge(nation.Abbreviation, PixelCanvas.Hex(nation.PrimaryColor), PixelCanvas.Hex(nation.SecondaryColor));
        else if (d.CrestTeam is { } club)
        {
            mark = PixelMark.File(Graphics.LogoPackService.FileFor(club));
            if (mark == null && cs is { CentreText.Length: > 0 } && cs.Centre != CentreMark.Circle) { centre = cs.CentreText; ink = cs.CentreColour.Length == 7 ? PixelCanvas.Hex(cs.CentreColour) : paint; }
            else mark ??= PixelMark.Badge(club);
        }
        else if (d.CentreText.Length > 0) mark = Logo(d.EventLogo, 128, 96);   // visual run V9: an event's own logo, when he has it
        int seed = 17; foreach (char c in d.LeftBaseline + d.RightBaseline + d.TableText) seed = unchecked(seed * 31 + c) & 0xFFFFF;
        return PixelGround.Dress(PixelHost.Dress(new PixelHouse(apron, trim, letters, wood, inner, lane, PixelCanvas.Hex(d.CrowdColour), d.AwayCrowdColour is { } a ? PixelCanvas.Hex(a) : null, d.Crowd,
            show?.LeftBaseline ?? d.LeftBaseline, show?.RightBaseline ?? d.RightBaseline, show?.SideBottom ?? d.Sideline, d.TableText, d.CrestTeam?.Abbreviation ?? "HSN",
            centre, ink, mark, lines switch { CourtMarkings.College => PixelLines.College, CourtMarkings.Fiba => PixelLines.Fiba, _ => PixelLines.Nba }, homeKit, awayKit, seed, night, Floor(d, look, paint))));
    }

    /// <summary>The first of the names with a logo file that can be read, made small.</summary>
    private static PixelCanvas? Logo(string names, int w, int h) => CourtLogos.FilesOf(names).Select(f => PixelMark.File(f, w, h)).FirstOrDefault(m => m != null);

    /// <summary>Visual run V9: the details on the wood that only the disc view had.</summary>
    private static PixelFloor Floor(ArenaDress d, FloorLook? look, uint paint)
    {
        var cs = d.Court; var net = d.Broadcast; uint campus = cs is { CentreColour.Length: 7 } ? PixelCanvas.Hex(cs.CentreColour) : paint;
        return new PixelFloor(look?.Pattern ?? FloorPattern.Plain, look?.Wood == WoodTone.Dark, cs?.Arena ?? look?.Arena ?? "", cs?.CourtName ?? "", cs != null, cs != null ? campus : look?.Wood == WoodTone.Dark ? PixelHead.White : paint,
            Logo(d.Marks, cs != null ? 32 : 48, 22), net?.Code ?? "", net != null ? PixelCanvas.Hex(net.NetBack) : 0, net != null ? PixelCanvas.Hex(net.NetInk) : 0, net != null && Logo(NetworkMark.Names(net), 26, 5) is { W: >= 18 } sign ? sign : null);   // (a square one would be a blot: its letters say more)
    }

    // ---- the camera
    /// <summary>How much of the picture each view needs, at least (art pixels): the ball's end of the floor with the front row round it, or the floor and both hoops.</summary>
    public static readonly Size FollowRoom = new(430, 280), WholeRoom = new(764, 310);
    /// <summary>The top of what both show when there is just room: the front row of fans, the benches, the floor and the first heads this side of it.</summary>
    private const double Middle = 208;

    /// <summary>Below this many of the page's pixels to one of the picture's, only the man with the ball is named.</summary>
    public const double NamesFrom = 0.7;
    /// <summary>Art-to-screen scale for a view of this size.</summary>
    public static double ScaleFor(PixelSize size, bool whole)
    {
        var room = whole ? WholeRoom : FollowRoom;
        double s = Math.Max(0.5, Math.Min(size.Width / room.Width, size.Height / room.Height));
        // A whole number of screen pixels to each of the picture's is the crispest: taken when it costs little.
        double near = Math.Round(s); return near >= 1 && near <= s && s - near < 0.12 * s ? near : s;
    }

    private void Aim(PixelSize size, PixelMatch match, ChoreoFrame f)
    {
        Scale = ScaleFor(size, Whole);
        double w = size.Width / Scale, h = size.Height / Scale;
        double centre = PixelArena.X0 + PixelArena.CourtW / 2.0, wantX = centre, wantY = Middle;
        if (!Whole)
        {
            // It looks a little ahead of the ball, towards the basket under attack, and never past the stands behind it.
            double reach = Math.Max(0, PixelArena.CourtW / 2.0 + PixelArena.ApronX + 74 - w / 2);
            wantX = Math.Clamp(match.Focus ?? match.BallAt.X + (f.HomeOffense ? 40 : -40), centre - reach, centre + reach);
        }
        double now = match.Clock, dt = Math.Clamp(now - _camAt, 0, 0.25); _camAt = now;
        // Play that was skipped (a step, a trip finished at once) moves it straight to the ball: a paused game draws no more frames to follow it with.
        bool skipped = ReferenceEquals(_camTrip, f.Script) ? Math.Abs(f.Time - _camTime) > 1 : f.Time > 1;
        (_camTrip, _camTime) = (f.Script, f.Time);
        if (double.IsNaN(_camX) || skipped) (_camX, _camY) = (wantX, wantY);
        else { double k = 1 - Math.Exp(-dt * 2.6); _camX += (wantX - _camX) * (Whole ? 1 : k); _camY = wantY; }
        double x = Math.Clamp(_camX - w / 2, Math.Min(0, (PixelArena.W - w) / 2), Math.Max(PixelArena.W - w, (PixelArena.W - w) / 2));
        double y = Math.Clamp(_camY - h / 2, Math.Min(0, (PixelArena.H - h) / 2), Math.Max(PixelArena.H - h, (PixelArena.H - h) / 2));
        Shown = new Rect(Math.Round(x * Scale) / Scale, Math.Round(y * Scale) / Scale, w, h);
    }

    // ---- to the screen
    private int[] _ix = Array.Empty<int>(), _tx = Array.Empty<int>(); private int[] _lineA = Array.Empty<int>(), _lineB = Array.Empty<int>(), _out = Array.Empty<int>();
    private const int Dusk = unchecked((int)0xFF0B0914);

    /// <summary>Copies the part shown to the screen's pixels. Each of the picture's pixels stays a hard-edged square; at a scale that isn't whole, only the screen pixel on the seam between two is mixed, so every square looks
    /// the same size.</summary>
    private void Show(PixelCanvas pic, Avalonia.Platform.ILockedFramebuffer to)
    {
        int W = to.Size.Width, H = to.Size.Height;
        if (_ix.Length != W) { _ix = new int[W]; _tx = new int[W]; _lineA = new int[W]; _lineB = new int[W]; _out = new int[W]; }
        for (int x = 0; x < W; x++) (_ix[x], _tx[x]) = Seam(x, Shown.X);
        int atA = int.MinValue, atB = int.MinValue;
        for (int y = 0; y < H; y++)
        {
            var (iy, ty) = Seam(y, Shown.Y);
            if (atA != iy) { if (atB == iy) { (_lineA, _lineB) = (_lineB, _lineA); (atA, atB) = (atB, atA); } else { Across(pic, iy, _lineA); atA = iy; } }
            int[] line = _lineA;
            if (ty > 0)
            {
                if (atB != iy + 1) { Across(pic, iy + 1, _lineB); atB = iy + 1; }
                if (ty >= 256) line = _lineB; else { for (int x = 0; x < W; x++) _out[x] = Blend(_lineA[x], _lineB[x], ty); line = _out; }
            }
            System.Runtime.InteropServices.Marshal.Copy(line, 0, to.Address + y * to.RowBytes, W);
        }
    }
    private (int, int) Seam(int at, double from)
    {
        double p = (at + 0.5) / Scale + from - 0.5; int i = (int)Math.Floor(p);
        return (i, (int)(Math.Clamp((p - i - 0.5) * Scale + 0.5, 0, 1) * 256));
    }
    private void Across(PixelCanvas pic, int y, int[] line)
    {
        if (y < 0 || y >= pic.H) { Array.Fill(line, Dusk); return; }
        var px = pic.Px; int row = y * pic.W;
        for (int x = 0; x < line.Length; x++)
        {
            int i = _ix[x], t = _tx[x];
            int a = (uint)i < (uint)pic.W ? (int)px[row + i] : Dusk;
            line[x] = t == 0 ? a : Blend(a, (uint)(i + 1) < (uint)pic.W ? (int)px[row + i + 1] : Dusk, t);
        }
    }
    private static int Blend(int a, int b, int t)
    {
        if (a == b) return a;
        unchecked
        {
            uint rb = (((uint)a & 0xFF00FF) * (uint)(256 - t) + ((uint)b & 0xFF00FF) * (uint)t) >> 8 & 0xFF00FF, g = (((uint)a & 0xFF00) * (uint)(256 - t) + ((uint)b & 0xFF00) * (uint)t) >> 8 & 0xFF00;
            return (int)(0xFF000000u | rb | g);
        }
    }
}
