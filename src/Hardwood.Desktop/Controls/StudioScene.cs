using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Hardwood.Core.People;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.Controls;

/// <summary>
/// Run 359 (Danny's "Studio shows" artboard): the drawn TV studio, in 1600 × 900 stage units. <see cref="StudioBack"/> is the wall, the
/// lights, the floor and the video wall; <see cref="StudioFront"/> the people and the desk. Two controls, so a close-up can blur the set
/// behind the speaker. Drawn in code; it redraws only when the show moves on.
/// </summary>
public static class StudioScene
{
    public const double W = 1600, H = 900;
    /// <summary>The video wall's box (the TV on the brick wall of a regional set is smaller).</summary>
    public static Rect Wall(StudioStage s) => s == StudioStage.Regional ? new(432, 117, 736, 261) : s == StudioStage.Playoffs ? new(224, 81, 1152, 333) : new(192, 81, 1216, 333);
    /// <summary>The desk's left end; the right end mirrors it.</summary>
    public static double DeskLeft(StudioStage s, int people) => s == StudioStage.Regional ? 352 : people >= 5 && s == StudioStage.Holiday ? 96 : 128;
    public static double Size(StudioStage s) => s == StudioStage.Regional ? 1.2 : 1;
    public static double SeatX(StudioStage s, int i, int people) { double x0 = DeskLeft(s, people); return x0 + (W - 2 * x0) * ((i + 0.5) / Math.Max(1, people)); }
    /// <summary>The height of a presenter's eyes and of the top of the head.</summary>
    public static double EyeY(StudioStage s) => 610 - 160 * Size(s);
    public static double CrownY(StudioStage s) => 610 - 222 * Size(s);

    internal static Color C(string hex, double a = 1) { var c = Color.Parse(hex); return a >= 1 ? c : Color.FromArgb((byte)Math.Round(255 * a), c.R, c.G, c.B); }
    internal static IBrush B(string hex, double a = 1) => new SolidColorBrush(C(hex, a));
    internal static IBrush Down(string top, string bottom, double a0 = 1, double a1 = 1) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(C(top, a0), 0), new GradientStop(C(bottom, a1), 1) },
    };
    internal static FormattedText T(string s, double size, string ink, double max = double.PositiveInfinity, int lines = 1, double alpha = 1)
    {
        var t = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Black), size, B(ink, alpha)) { TextAlignment = TextAlignment.Center };
        if (!double.IsInfinity(max)) { t.MaxTextWidth = max; t.MaxLineCount = lines; }
        return t;
    }
    /// <summary>Text centred on a point, as big as fits the width (down to 60% of the size asked for).</summary>
    internal static void Centred(DrawingContext ctx, string s, double size, string ink, Point at, double max)
    {
        var t = T(s, size, ink);
        if (t.Width > max) t = T(s, Math.Max(size * 0.6, size * max / t.Width), ink);
        ctx.DrawText(t, new Point(at.X - t.Width / 2, at.Y - t.Height / 2));
    }
    internal static double Rnd(int i) { double x = Math.Sin(i * 12.9898) * 43758.5453; return x - Math.Floor(x); }
    internal static Geometry G(FormattableString path) => Geometry.Parse(path.ToString(CultureInfo.InvariantCulture));
    internal static readonly string[] Bulbs = { "#F3D892", "#E5484D", "#58A6FF", "#7FDCA0" };
}

/// <summary>The set behind the desk.</summary>
public sealed class StudioBack : Control
{
    public static readonly StyledProperty<StudioLook?> LookProperty = AvaloniaProperty.Register<StudioBack, StudioLook?>(nameof(Look));
    public static readonly StyledProperty<string> KickerProperty = AvaloniaProperty.Register<StudioBack, string>(nameof(Kicker), "");
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<StudioBack, string>(nameof(Title), "");
    public static readonly StyledProperty<string> SubProperty = AvaloniaProperty.Register<StudioBack, string>(nameof(Sub), "");
    public static readonly StyledProperty<Color> AwayProperty = AvaloniaProperty.Register<StudioBack, Color>(nameof(Away));
    public static readonly StyledProperty<Color> HomeProperty = AvaloniaProperty.Register<StudioBack, Color>(nameof(Home));
    public StudioLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }
    public string Kicker { get => GetValue(KickerProperty); set => SetValue(KickerProperty, value); }
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Sub { get => GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public Color Away { get => GetValue(AwayProperty); set => SetValue(AwayProperty, value); }
    public Color Home { get => GetValue(HomeProperty); set => SetValue(HomeProperty, value); }
    static StudioBack() => AffectsRender<StudioBack>(LookProperty, KickerProperty, TitleProperty, SubProperty, AwayProperty, HomeProperty);

    public override void Render(DrawingContext ctx)
    {
        if (Look is not { } k) return;
        if (k.Stage == StudioStage.Regional) Brick(ctx, k); else Led(ctx, k);
        VideoWall(ctx, k);
    }

    private static IBrush Glow(string c, double a) => new RadialGradientBrush { GradientStops = { new GradientStop(StudioScene.C(c, a), 0), new GradientStop(StudioScene.C(c, 0.004), 1) } };

    private static void Brick(DrawingContext ctx, StudioLook k)
    {
        ctx.DrawRectangle(StudioScene.B("#4A2318"), null, new Rect(0, 0, 1600, 620));
        IBrush[] bricks = { StudioScene.B("#7C3E2A"), StudioScene.B("#713826"), StudioScene.B("#83442E") };
        using (ctx.PushClip(new Rect(0, 0, 1600, 612)))
            for (int row = 0; row < 31; row++)
                for (int x = row % 2 == 0 ? 2 : -38; x < 1600; x += 80)
                    ctx.DrawRectangle(bricks[(int)(StudioScene.Rnd(row * 37 + x) * 2.99)], null, new Rect(x, row * 20 + 2, 76, 17));
        ctx.DrawRectangle(StudioScene.Down(k.Wall0, k.Wall1, 0.45, 0.6), null, new Rect(0, 0, 1600, 620));
        // The club's banners.
        foreach (double x in new[] { 215.0, 1385 })
        {
            ctx.DrawLine(new Pen(StudioScene.B("#1A1A1A"), 3), new Point(x, 0), new Point(x, 70));
            ctx.DrawGeometry(StudioScene.B(k.Banner), new Pen(StudioScene.B("#FFFFFF"), 6), StudioScene.G($"M{x - 75},70 h150 v200 l-75,42 l-75,-42 z"));
            StudioScene.Centred(ctx, k.Package.Code, 38, "#FFFFFF", new Point(x, 150), 128);
            HolidayMark.Draw(ctx, "star", new Point(x, 222), 24, Colors.White);
        }
        // A holiday on the club's channel: a string of the day's marks between the banners.
        if (k.Motif.Length > 0)
        {
            ctx.DrawGeometry(null, new Pen(StudioScene.B("#1A1A1A"), 3), StudioScene.G($"M290,20 Q800,130 1310,20"));
            for (int i = 1; i < 14; i++) { double t = i / 14.0; HolidayMark.Draw(ctx, k.Motif, new Point(290 + 1020 * t, 20 + 220 * t * (1 - t) + 18), 14, StudioScene.C(k.MotifInk)); }
        }
        // Hanging lamps.
        foreach (double x in new[] { 340.0, 1260 }.Concat(k.Motif.Length > 0 ? Array.Empty<double>() : new[] { 520.0, 800, 1080 }))
        {
            ctx.DrawEllipse(Glow("#FFD89A", 0.5), null, new Point(x, 120), 150, 110);
            ctx.DrawLine(new Pen(StudioScene.B("#111111"), 3), new Point(x, 0), new Point(x, 52));
            ctx.DrawGeometry(StudioScene.B("#1C1C1C"), null, StudioScene.G($"M{x - 42},92 Q{x},36 {x + 42},92 Z"));
            ctx.DrawEllipse(StudioScene.B("#FFE1A8"), null, new Point(x, 92), 30, 6);
        }
        // The wooden floor.
        ctx.DrawRectangle(StudioScene.Down(k.Floor0, k.Floor1), null, new Rect(0, 610, 1600, 290));
        for (int i = 0; i < 9; i++) { double y = 615 + i * i * 4.2 + i * 6; ctx.DrawLine(new Pen(StudioScene.B("#000000", 0.22), 2), new Point(0, y), new Point(1600, y)); }
        ctx.DrawRectangle(StudioScene.B("#2A160C"), null, new Rect(0, 604, 1600, 8));
    }

    private static void Led(DrawingContext ctx, StudioLook k)
    {
        ctx.DrawRectangle(StudioScene.Down(k.Wall0, k.Wall1), null, new Rect(0, 0, 1600, 620));
        int n = k.Stage switch { StudioStage.Holiday => 500, StudioStage.Playoffs => 900, _ => 0 };
        for (int y = 46; y < 596; y += 56)
            for (int x = 2; x < 1600; x += 56) { double r = StudioScene.Rnd(++n); ctx.DrawRectangle(StudioScene.B(r > 0.84 ? k.Tile2 : k.Tile, 0.18 + 0.5 * r), null, new Rect(x, y, 52, 52), 3, 3); }
        ctx.DrawRectangle(new RadialGradientBrush { Center = new RelativePoint(0.5, 0.45, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.5, 0.45, RelativeUnit.Relative), RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative),
            GradientStops = { new GradientStop(StudioScene.C("#000000", 0.004), 0.55), new GradientStop(StudioScene.C("#000000", 0.65), 1) } }, null, new Rect(0, 0, 1600, 620));
        if (k.Stage == StudioStage.National)
            foreach (double x in new[] { 64.0, 1536 }) { ctx.DrawRectangle(StudioScene.B(k.Strip, 0.14), null, new Rect(x - 22, 46, 44, 552)); ctx.DrawRectangle(StudioScene.B(k.Strip), null, new Rect(x - 5, 46, 10, 552)); }
        if (k.Stage == StudioStage.Playoffs) foreach (double y in new[] { 130.0, 300, 470 }) ctx.DrawRectangle(StudioScene.B(k.Strip, 0.55), null, new Rect(0, y, 1600, 3));
        // The lighting rig and its beams.
        ctx.DrawRectangle(StudioScene.B("#25282E"), null, new Rect(0, 10, 1600, 26));
        var truss = new Pen(StudioScene.B("#4A4F58"), 2);
        for (int x = 0; x < 1600; x += 40) { ctx.DrawLine(truss, new Point(x, 10), new Point(x + 20, 36)); ctx.DrawLine(truss, new Point(x + 20, 36), new Point(x + 40, 10)); }
        var beam = StudioScene.Down(k.Beam, k.Beam, 0.3, 0.004);
        for (int x = 100; x < 1600; x += 200)
        {
            ctx.DrawGeometry(beam, null, StudioScene.G($"M{x - 10},62 L{x + 10},62 L{x + 170},620 L{x - 170},620 Z"));
            ctx.DrawRectangle(StudioScene.B("#121418"), null, new Rect(x - 14, 34, 28, 22), 3, 3);
            ctx.DrawEllipse(StudioScene.B(k.Beam), null, new Point(x, 60), 8, 8);
        }
        // The glossy floor.
        ctx.DrawRectangle(StudioScene.B(k.Strip, 0.9), null, new Rect(0, 598, 1600, 6));
        ctx.DrawRectangle(StudioScene.Down(k.Floor0, k.Floor1), null, new Rect(0, 604, 1600, 296));
        for (int i = -12; i <= 12; i++) ctx.DrawLine(new Pen(StudioScene.B("#FFFFFF", 0.045), 2), new Point(800 + i * 34, 604), new Point(800 + i * 190, 900));
        ctx.DrawEllipse(null, new Pen(StudioScene.B(k.Strip, 0.28), 3), new Point(800, 835), 600, 58);
        if (k.Motif == "snow") Christmas(ctx);
        else if (k.Motif.Length > 0)
            // Any other day: its marks hang from the rig.
            for (int x = 200; x < 1600; x += 200) { ctx.DrawLine(new Pen(StudioScene.B("#4A4F58"), 2), new Point(x, 36), new Point(x, 52)); HolidayMark.Draw(ctx, k.Motif, new Point(x, 70), 20, StudioScene.C(k.MotifInk)); }
        if (k.Stage == StudioStage.Playoffs) Cup(ctx);
    }

    private static void Christmas(DrawingContext ctx)
    {
        var green = new Pen(StudioScene.B("#1F6B3A"), 12, lineCap: PenLineCap.Round);
        for (int x = 0; x < 1600; x += 200)
        {
            ctx.DrawGeometry(null, green, StudioScene.G($"M{x},40 Q{x + 100},100 {x + 200},40"));
            for (int j = 1; j < 5; j++) { double t = j / 5.0; ctx.DrawEllipse(StudioScene.B(StudioScene.Bulbs[(j + x / 200) % 4]), null, new Point(x + 200 * t, 46 + 120 * t * (1 - t)), 6, 6); }
        }
        const double tx = 1525;
        ctx.DrawRectangle(StudioScene.B("#4A2A16"), null, new Rect(tx - 12, 650, 24, 40));
        foreach (var (y0, w, y1) in new[] { (330, 120, 470), (420, 150, 580), (520, 185, 680) }) ctx.DrawGeometry(StudioScene.B("#145A30"), null, StudioScene.G($"M{tx},{y0} L{tx + w},{y1} L{tx - w},{y1} Z"));
        for (int j = 0; j < 22; j++) { double y = 370 + StudioScene.Rnd(j + 40) * 300, spread = (y - 330) / 350 * 170; ctx.DrawEllipse(StudioScene.B(j % 4 == 3 ? "#FFFFFF" : StudioScene.Bulbs[j % 4]), null, new Point(tx + (StudioScene.Rnd(j + 80) - 0.5) * spread * 1.6, y), 6, 6); }
        HolidayMark.Draw(ctx, "star", new Point(tx, 322), 24, Color.Parse("#F7DC8A"));
    }

    /// <summary>A plain gold cup on a plinth: no real trophy's shape.</summary>
    private static void Cup(DrawingContext ctx)
    {
        var gold = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#8A6A22"), 0), new GradientStop(Color.Parse("#F7DC8A"), 0.45), new GradientStop(Color.Parse("#9A7628"), 1) } };
        ctx.DrawEllipse(Glow("#FFD89A", 0.55), null, new Point(105, 330), 120, 200);
        ctx.DrawRectangle(StudioScene.B("#0A0A0A"), new Pen(StudioScene.B("#E2C172"), 3), new Rect(45, 470, 120, 170));
        ctx.DrawRectangle(gold, null, new Rect(45, 470, 120, 12));
        ctx.DrawRectangle(gold, null, new Rect(78, 452, 54, 18), 3, 3);
        ctx.DrawRectangle(gold, null, new Rect(98, 408, 14, 46));
        ctx.DrawGeometry(gold, null, Geometry.Parse("M62,312 h86 q0,84 -43,100 q-43,-16 -43,-100 z"));
        ctx.DrawGeometry(null, new Pen(gold, 7), Geometry.Parse("M64,326 q-30,4 -22,38 q6,16 30,12"));
        ctx.DrawGeometry(null, new Pen(gold, 7), Geometry.Parse("M146,326 q30,4 22,38 q-6,16 -30,12"));
    }

    private void VideoWall(DrawingContext ctx, StudioLook k)
    {
        var r = StudioScene.Wall(k.Stage);
        bool tv = k.Stage == StudioStage.Regional;
        ctx.DrawRectangle(tv ? StudioScene.B("#111111") : StudioScene.B(k.Strip), null, r.Inflate(tv ? 12 : 4), 6, 6);
        double mid = r.Width * 0.32, side = (r.Width - mid) / 2;
        IBrush Panel(Color c, bool left) => new LinearGradientBrush { StartPoint = new RelativePoint(left ? 0 : 1, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(left ? 1 : 0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(c, 0), new GradientStop(Color.FromRgb((byte)(c.R * 0.45), (byte)(c.G * 0.45), (byte)(c.B * 0.45)), 1) } };
        ctx.DrawRectangle(Panel(Away, true), null, new Rect(r.X, r.Y, side, r.Height));
        ctx.DrawRectangle(Panel(Home, false), null, new Rect(r.Right - side, r.Y, side, r.Height));
        var m = new Rect(r.X + side, r.Y, mid, r.Height);
        ctx.DrawRectangle(StudioScene.B(k.Bar), null, m);
        double big = tv ? 30 : 36;
        string accent = BroadcastPackage.Readable(k.Accent, k.Bar);
        // A long slot line ("NBA PLAYOFFS · WEST FIRST ROUND · GAME 3 …") keeps as many of its parts as fit.
        string kicker = Kicker;
        while (kicker.LastIndexOf(" · ", StringComparison.Ordinal) is > 0 and var cut && StudioScene.T(kicker, tv ? 18 : 20, accent).Width * 0.6 > mid - 24) kicker = kicker[..cut];
        StudioScene.Centred(ctx, kicker, tv ? 18 : 20, accent, new Point(m.Center.X, m.Y + m.Height * 0.2), mid - 24);
        if (StudioScene.T(Title, big, "#FFFFFF").Width * 0.62 <= mid - 28) StudioScene.Centred(ctx, Title, big, "#FFFFFF", new Point(m.Center.X, m.Y + m.Height * 0.52), mid - 28);
        else
        {
            var t = StudioScene.T(Title, big, "#FFFFFF", mid - 28, 3);
            if (t.Height > m.Height * 0.46) t = StudioScene.T(Title, big * 0.72, "#FFFFFF", mid - 28, 4);
            ctx.DrawText(t, new Point(m.X + 14, m.Y + m.Height * 0.52 - t.Height / 2));
        }
        StudioScene.Centred(ctx, Sub, tv ? 15 : 17, "#D8DCE4", new Point(m.Center.X, m.Bottom - m.Height * 0.13), mid - 24);
        // The seams between the wall's screens.
        var seam = new Pen(StudioScene.B("#000000", 0.18), 2);
        for (int i = 1; i < 4; i++) ctx.DrawLine(seam, new Point(r.X + r.Width * i / 4, r.Y), new Point(r.X + r.Width * i / 4, r.Bottom));
        for (int i = 1; i < 3; i++) ctx.DrawLine(seam, new Point(r.X, r.Y + r.Height * i / 3), new Point(r.Right, r.Y + r.Height * i / 3));
    }
}

/// <summary>The people and the desk. The speaker has a key light and an open mouth.</summary>
public sealed class StudioFront : Control
{
    public static readonly StyledProperty<StudioLook?> LookProperty = AvaloniaProperty.Register<StudioFront, StudioLook?>(nameof(Look));
    public static readonly StyledProperty<IReadOnlyList<StudioAnalyst>?> CastProperty = AvaloniaProperty.Register<StudioFront, IReadOnlyList<StudioAnalyst>?>(nameof(Cast));
    public static readonly StyledProperty<int> SpeakerProperty = AvaloniaProperty.Register<StudioFront, int>(nameof(Speaker), -1);
    public StudioLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }
    public IReadOnlyList<StudioAnalyst>? Cast { get => GetValue(CastProperty); set => SetValue(CastProperty, value); }
    public int Speaker { get => GetValue(SpeakerProperty); set => SetValue(SpeakerProperty, value); }
    static StudioFront() => AffectsRender<StudioFront>(LookProperty, CastProperty, SpeakerProperty);

    private sealed record Face(string Skin, string Hair, string Style, string Suit, string Shirt, string? Tie, double Size = 1);
    private static Face Of(StudioAnalyst a, string club)
    {
        switch (a.Key)
        {
            case "host": return new("#C58C6A", "#2A1C14", "short", "#1B2540", "#E9EEF5", "#7A1D2B");
            case "big": return new("#5E3B29", "#141010", "bald", "#2B2D33", "#DFE6EE", "#C98A1C", 1.1);
            case "numbers": return new("#8D5A3C", "#1A1410", "long", "#4A1F33", "#E8D9CF", null);
            case "guard": return new("#E0B38F", "#6B4A2A", "short", "#14365A", "#F2F2F2", "#1E1E1E");
            case "coach": return new("#E3AB86", "#CFCFCF", "short", "#3A3328", "#EEEEEE", "#2A4A8A");
        }
        // Everyone else keeps one look for good, from the name.
        ulong h = MediaCast.Hash($"face:{Hardwood.Core.Names.Written.Plain(a.Name)}");
        string P(int shift, params string[] of) => of[(int)((h >> shift) % (ulong)of.Length)];
        string skin = P(0, "#E6B896", "#C58C6A", "#8D5A3C", "#5E3B29", "#B8805A"), hair = P(8, "#3A2A1E", "#141414", "#6B4A2A", "#9A9A9A");
        if (a.Key == LocalDesk.WomanKey) return new(skin, hair, "long", club, "#F0F0F0", null);
        if (a.Key == LocalDesk.HostKey) return new(skin, hair, "short", "#232A36", "#F0F0F0", club);
        return new(skin, hair, P(16, "short", "buzz", "bald"), P(24, "#2A2A2A", "#22304A", "#3A3328", "#2E3B34"), a.Key == LocalDesk.PalKey ? club : "#EEF1F5", a.Key == LocalDesk.PalKey ? null : P(32, "#7A1D2B", "#1E4A7A", "#2F5B3A"));
    }

    public override void Render(DrawingContext ctx)
    {
        if (Look is not { } k || Cast is not { Count: > 0 } cast) return;
        double x0 = StudioScene.DeskLeft(k.Stage, cast.Count), x1 = StudioScene.W - x0;
        for (int i = 0; i < cast.Count; i++) Person(ctx, Of(cast[i], k.Banner), StudioScene.SeatX(k.Stage, i, cast.Count), StudioScene.Size(k.Stage), i == Speaker);
        if (Speaker >= 0 && Speaker < cast.Count)
        {
            double s = StudioScene.SeatX(k.Stage, Speaker, cast.Count);
            ctx.DrawGeometry(StudioScene.Down("#FFFFFF", "#FFFFFF", 0.16, 0.03), null, StudioScene.G($"M{s - 30},0 L{s + 30},0 L{s + 150},610 L{s - 150},610 Z"));
        }
        // The curved desk, its reflection, its top and its trim.
        var front = StudioScene.G($"M{x0},600 Q800,640 {x1},600 L{x1 - 14},752 Q800,792 {x0 + 14},752 Z");
        var wood = StudioScene.Down(k.Desk0, k.Desk1);
        using (ctx.PushTransform(new Matrix(1, 0, 0, -1, 0, 1544))) using (ctx.PushOpacity(0.13)) ctx.DrawGeometry(wood, null, front);
        ctx.DrawGeometry(wood, null, front);
        ctx.DrawGeometry(StudioScene.Down(k.DeskTop, k.DeskTop, 0.55, 0.95), null, StudioScene.G($"M{x0},600 Q800,640 {x1},600 L{x1},584 Q800,622 {x0},584 Z"));
        ctx.DrawGeometry(null, new Pen(StudioScene.B(k.Trim), 4), StudioScene.G($"M{x0},600 Q800,640 {x1},600"));
        for (int i = 0; i < cast.Count; i++)
        {
            double s = StudioScene.SeatX(k.Stage, i, cast.Count), t = (s - x0) / (x1 - x0), y = 584 + 76 * t * (1 - t);
            ctx.DrawGeometry(StudioScene.B("#F4F4F4", 0.9), null, StudioScene.G($"M{s - 48},{y + 14} L{s + 22},{y + 14} L{s + 32},{y + 5} L{s - 38},{y + 5} Z"));
            if (i % 2 == 0) ctx.DrawRectangle(StudioScene.B(k.Plate), new Pen(StudioScene.B(k.Trim), 1.5), new Rect(s + 46, y - 14, 18, 24), 3, 3);
        }
        double w = k.Stage == StudioStage.Regional ? 440 : 320;
        ctx.DrawRectangle(StudioScene.B(k.Plate), new Pen(StudioScene.B(k.Trim), 3), new Rect(800 - w / 2, 664, w, 72), 8, 8);
        StudioScene.Centred(ctx, k.Word.Length <= 10 ? string.Join(" ", k.Word.ToCharArray()) : k.Word, k.Stage == StudioStage.Regional ? 32 : 36, k.Trim, new Point(800, 700), w - 28);
        if (k is { Stage: StudioStage.Holiday, Motif: "snow" })
        {
            ctx.DrawGeometry(null, new Pen(StudioScene.B("#1F6B3A"), 12), StudioScene.G($"M{x0},604 Q800,646 {x1},604"));
            for (int j = 1; j < 24; j++) { double t = j / 24.0; ctx.DrawEllipse(StudioScene.B(StudioScene.Bulbs[j % 4]), null, new Point(x0 + (x1 - x0) * t, 612 + 84 * t * (1 - t)), 6, 6); }
        }
    }

    private static void Person(DrawingContext ctx, Face f, double cx, double scale, bool talking)
    {
        double s = scale * f.Size;
        using var _ = ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(cx, 610));
        IBrush skin = StudioScene.B(f.Skin), hair = StudioScene.B(f.Hair);
        void Fill(IBrush b, string path) => ctx.DrawGeometry(b, null, Geometry.Parse(path));
        void Line(string c, double w, string path, double a = 1) => ctx.DrawGeometry(null, new Pen(StudioScene.B(c, a), w, lineCap: PenLineCap.Round), Geometry.Parse(path));
        if (f.Style == "long") Fill(hair, "M-44,-160 Q-52,-214 0,-218 Q52,-214 44,-160 L50,-100 L-50,-100 Z");
        Fill(StudioScene.B(f.Suit), "M-92,40 L-90,-65 Q-86,-102 -46,-112 L46,-112 Q86,-102 90,-65 L92,40 Z");
        Fill(StudioScene.B("#FFFFFF", 0.07), "M-90,-65 Q-86,-102 -46,-112 L-30,-112 Q-70,-96 -76,-40 L-80,40 L-92,40 Z");
        ctx.DrawRectangle(skin, null, new Rect(-15, -142, 30, 36));
        ctx.DrawRectangle(StudioScene.B("#000000", 0.18), null, new Rect(-15, -142, 30, 36));
        Fill(StudioScene.B(f.Shirt), "M-24,-112 L24,-112 L0,-46 Z");
        if (f.Tie != null) Fill(StudioScene.B(f.Tie), "M-7,-108 L7,-108 L10,-58 L0,-44 L-10,-58 Z");
        Fill(StudioScene.B("#000000", 0.28), "M-24,-112 L-3,-50 L-30,-78 L-42,-110 Z");
        Fill(StudioScene.B("#000000", 0.28), "M24,-112 L3,-50 L30,-78 L42,-110 Z");
        ctx.DrawEllipse(StudioScene.B("#0B0B0B"), null, new Point(-22, -92), 3, 3);
        ctx.DrawEllipse(skin, null, new Point(-33, -157), 6, 10);
        ctx.DrawEllipse(skin, null, new Point(33, -157), 6, 10);
        ctx.DrawEllipse(skin, null, new Point(0, -160), 34, 42);
        switch (f.Style)
        {
            case "short": Fill(hair, "M-35,-168 Q-38,-212 0,-208 Q38,-212 35,-168 Q31,-191 0,-193 Q-31,-191 -35,-168 Z"); break;
            case "buzz": Fill(hair, "M-34,-172 Q-34,-206 0,-204 Q34,-206 34,-172 Q30,-197 0,-198 Q-30,-197 -34,-172 Z"); break;
            case "long": Fill(hair, "M-36,-162 Q-34,-208 0,-207 Q32,-207 37,-168 Q20,-192 -6,-191 Q-25,-186 -36,-162 Z"); break;
            default: ctx.DrawEllipse(StudioScene.B("#FFFFFF", 0.16), null, new Point(-6, -192), 14, 6); break;
        }
        Line(f.Style == "bald" ? "#1A1010" : f.Hair, 3.5, "M-20,-175 Q-13,-178 -6,-174 M6,-174 Q13,-178 20,-175");
        ctx.DrawEllipse(StudioScene.B("#16110D"), null, new Point(-12, -163), 3.4, 3.4);
        ctx.DrawEllipse(StudioScene.B("#16110D"), null, new Point(12, -163), 3.4, 3.4);
        Line("#000000", 2, "M0,-158 L-4,-145 L3,-145", 0.28);
        if (talking)
        {
            Fill(StudioScene.B("#4A1F1A"), "M-11,-137 Q0,-134 11,-137 Q8,-125 0,-124 Q-8,-125 -11,-137 Z");
            Fill(StudioScene.B("#F2EFE9"), "M-9,-136.5 Q0,-134 9,-136.5 L8,-133 Q0,-131 -8,-133 Z");
        }
        else Line("#4A1F1A", 2.8, "M-9,-135 Q0,-129 9,-135");
    }
}

/// <summary>The ticker under the picture: its label, then as many whole items as fit (an item is never cut).</summary>
public sealed class StudioTicker : Control
{
    public static readonly StyledProperty<string> LabelProperty = AvaloniaProperty.Register<StudioTicker, string>(nameof(Label), "");
    public static readonly StyledProperty<IReadOnlyList<string>?> ItemsProperty = AvaloniaProperty.Register<StudioTicker, IReadOnlyList<string>?>(nameof(Items));
    public static readonly StyledProperty<StudioLook?> LookProperty = AvaloniaProperty.Register<StudioTicker, StudioLook?>(nameof(Look));
    public string Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public IReadOnlyList<string>? Items { get => GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public StudioLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }
    static StudioTicker() => AffectsRender<StudioTicker>(LabelProperty, ItemsProperty, LookProperty, BoundsProperty);

    public override void Render(DrawingContext ctx)
    {
        if (Look is not { } k) return;
        ctx.DrawRectangle(StudioScene.B(k.Tick), null, new Rect(Bounds.Size));
        double size = Math.Clamp(Bounds.Height * 0.56, 9, 14), x = 10;
        void Put(FormattedText t) { ctx.DrawText(t, new Point(x, (Bounds.Height - t.Height) / 2)); x += t.WidthIncludingTrailingWhitespace; }
        Put(StudioScene.T(Label, size, BroadcastPackage.Readable(k.Accent, k.Tick)));
        x += 12;
        bool first = true;
        foreach (var item in Items ?? Array.Empty<string>())
        {
            var t = new FormattedText(first ? item : $"  ·  {item}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, StudioScene.B("#E8EBF0"));
            if (x + t.Width > Bounds.Width - 10) break;
            Put(t); first = false;
        }
    }
}

/// <summary>Christmas on the picture: a still, light fall of snow.</summary>
public sealed class StudioSnow : Control
{
    static StudioSnow() => AffectsRender<StudioSnow>(BoundsProperty);
    public override void Render(DrawingContext ctx)
    {
        IBrush near = StudioScene.B("#FFFFFF", 0.3), far = StudioScene.B("#FFFFFF", 0.16);
        for (int i = 0; i < 260; i++) ctx.DrawEllipse(i % 3 == 0 ? near : far, null, new Point(StudioScene.Rnd(i + 11) * Bounds.Width, StudioScene.Rnd(i + 977) * Bounds.Height), i % 3 == 0 ? 1.8 : 1.2, i % 3 == 0 ? 1.8 : 1.2);
    }
}
