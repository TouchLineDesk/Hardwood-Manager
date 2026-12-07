using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>Which set is drawn: the club's brick-wall studio, the network's LED studio, that studio dressed for a holiday, or the playoffs' black and gold.</summary>
public enum StudioStage { Regional, National, Holiday, Playoffs }

/// <summary>
/// Run 359 (queue item 8, part 5; Danny's "Studio shows" artboard): the drawn set's colours. One rule builds them from the channel's
/// (or the event's, the holiday's, the club's) own colours, so every channel has its own studio. Hex strings; presentation only.
/// </summary>
public sealed record StudioLook(StudioStage Stage, string Word, BroadcastPackage Package)
{
    public string Wall0 { get; init; } = "#0B1A3C";
    public string Wall1 { get; init; } = "#03081A";
    public string Tile { get; init; } = "#1D3F8F";
    public string Tile2 { get; init; } = "#3A6FD8";
    public string Strip { get; init; } = "#E2C172";
    public string Floor0 { get; init; } = "#0D1736";
    public string Floor1 { get; init; } = "#02050D";
    public string Beam { get; init; } = "#CFE0FF";
    public string Desk0 { get; init; } = "#22407F";
    public string Desk1 { get; init; } = "#0A1736";
    public string DeskTop { get; init; } = "#D6E0F2";
    /// <summary>The plate on the desk's front, and its lettering and trim.</summary>
    public string Plate { get; init; } = "#081230";
    public string Trim { get; init; } = "#E2C172";
    /// <summary>The accent for small labels on the page's dark panels.</summary>
    public string Accent { get; init; } = "#E2C172";
    /// <summary>The lower third: its tag, the tag's ink, the bar and the bar's small print.</summary>
    public string Tag { get; init; } = "#E2C172";
    public string TagInk { get; init; } = "#0D1B3D";
    public string Bar { get; init; } = "#0D1B3D";
    public string BarSub { get; init; } = "#C8D2EA";
    public string Tick { get; init; } = "#050A16";
    /// <summary>The full-screen graphic's two colours, and the frame's border.</summary>
    public string Graphic0 { get; init; } = "#1A3470";
    public string Graphic1 { get; init; } = "#050A16";
    public string Frame { get; init; } = "#2B3F73";
    /// <summary>The holiday's motif on the set ("" for none), and its colour.</summary>
    public string Motif { get; init; } = "";
    public string MotifInk { get; init; } = "#F3D892";
    /// <summary>The club banners on the regional wall.</summary>
    public string Banner { get; init; } = "#1F7A4A";

    /// <summary>A colour at another brightness: its hue and saturation kept, its strongest channel set to <paramref name="max"/>.</summary>
    public static string Lit(string hex, int max)
    {
        int r = Convert.ToInt32(hex.Substring(1, 2), 16), g = Convert.ToInt32(hex.Substring(3, 2), 16), b = Convert.ToInt32(hex.Substring(5, 2), 16);
        double k = max / (double)Math.Max(1, Math.Max(r, Math.Max(g, b)));
        return $"#{(int)Math.Round(r * k):X2}{(int)Math.Round(g * k):X2}{(int)Math.Round(b * k):X2}";
    }

    /// <param name="p">The night's broadcast package.</param>
    /// <param name="holiday">The day's look, or null.</param>
    /// <param name="local">The show is the club's own channel's.</param>
    /// <param name="club">The club whose channel it is (the banners' colour).</param>
    public static StudioLook For(BroadcastPackage p, HolidayLook? holiday, bool local, Team club)
    {
        if (local)
        {
            string c = BroadcastPackage.Clean(club.PrimaryColor), deep = BroadcastPackage.Deep(c, 4.5), tint = BroadcastPackage.Readable(BroadcastPackage.Mix(c, "#FFFFFF", 0.55), "#171B23");
            return new(StudioStage.Regional, p.Name.ToUpperInvariant(), p)
            {
                Wall0 = "#5B2C20", Wall1 = "#2A130C", Strip = tint, Floor0 = "#5A3A22", Floor1 = "#1E130B", Beam = "#FFE1A8", Desk0 = "#8A5530", Desk1 = "#4A2A16", DeskTop = "#E2C29A",
                Plate = deep, Trim = "#FFFFFF", Accent = tint, Tag = "#FFFFFF", TagInk = deep, Bar = deep, BarSub = BroadcastPackage.Readable(BroadcastPackage.Mix(c, "#FFFFFF", 0.8), deep),
                Tick = BroadcastPackage.Deep(c, 13), Graphic0 = BroadcastPackage.Deep(c, 6), Graphic1 = BroadcastPackage.Deep(c, 14), Frame = BroadcastPackage.Mix(deep, "#262C38", 0.4), Banner = deep,
                Motif = holiday?.Motif ?? "", MotifInk = holiday?.Ink ?? "#F3D892",
            };
        }
        if (p.Kind == BroadcastKind.Playoffs)
            return new(StudioStage.Playoffs, "PLAYOFFS", p)
            {
                Wall0 = "#17130A", Wall1 = "#000000", Tile = "#2A2410", Tile2 = "#6A5520", Floor0 = "#141108", Floor1 = "#000000", Beam = "#FFEAB8", Desk0 = "#2C2611", Desk1 = "#050402", DeskTop = "#E2C172",
                Plate = "#000000", TagInk = "#000000", Bar = "#000000", BarSub = "#E8DCC0", Tick = "#000000", Graphic0 = "#2A2410", Graphic1 = "#000000", Frame = "#5A4520",
            };
        if (holiday != null)
        {
            // The desk wears the day's second colour, darkened so the plate and the trim read on it.
            string desk = BroadcastPackage.Deep(holiday.Edge, 6), ink = BroadcastPackage.Readable(holiday.Ink, holiday.Apron);
            return new(StudioStage.Holiday, p.Code, p)
            {
                Wall0 = Lit(holiday.Apron, 60), Wall1 = Lit(holiday.Apron, 20), Tile = Lit(holiday.Apron, 122), Tile2 = Lit(holiday.Top, 194), Strip = ink, Floor0 = Lit(holiday.Apron, 44), Floor1 = Lit(holiday.Apron, 9),
                Beam = "#FFE4B8", Desk0 = Lit(desk, 112), Desk1 = Lit(desk, 58), DeskTop = "#F3E6C8", Plate = Lit(desk, 50), Trim = BroadcastPackage.Readable(ink, Lit(desk, 50)), Accent = BroadcastPackage.Readable(ink, "#171B23"),
                Tag = ink, TagInk = BroadcastPackage.Readable(holiday.Apron, ink), Bar = holiday.Apron, BarSub = BroadcastPackage.Readable("#F0E6E6", holiday.Apron), Tick = Lit(holiday.Apron, 18),
                Graphic0 = Lit(holiday.Apron, 106), Graphic1 = Lit(holiday.Apron, 20), Frame = Lit(holiday.Apron, 122), Motif = holiday.Motif, MotifInk = ink,
            };
        }
        {
            // A national channel's own colours; a cup's or an event's are on its package.
            string b = p.NetBack, ink = p.NetInk, bar = BroadcastPackage.Deep(b, 7);
            string plate = Lit(bar, 48);
            return new(StudioStage.National, p.Code, p)
            {
                Wall0 = Lit(b, 60), Wall1 = Lit(b, 26), Tile = Lit(b, 143), Tile2 = BroadcastPackage.Mix(Lit(b, 216), "#FFFFFF", 0.06), Strip = ink, Floor0 = Lit(b, 54), Floor1 = Lit(b, 13), Beam = "#CFE0FF",
                Desk0 = Lit(b, 127), Desk1 = Lit(b, 54), DeskTop = "#D6E0F2", Plate = plate, Trim = BroadcastPackage.Readable(ink, plate), Accent = BroadcastPackage.Readable(ink, "#171B23"),
                Tag = ink, TagInk = BroadcastPackage.Readable(b, ink), Bar = bar, BarSub = BroadcastPackage.Readable("#C8D2EA", bar), Tick = Lit(b, 22), Graphic0 = BroadcastPackage.Deep(Lit(b, 112), 6), Graphic1 = Lit(b, 22), Frame = Lit(b, 115),
            };
        }
    }
}
