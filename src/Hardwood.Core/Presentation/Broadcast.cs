using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>What sort of broadcast a game gets: the club's own channel, a national one, or a special night's package.</summary>
public enum BroadcastKind { Regional, National, Holiday, Playoffs, Cup, Event }

/// <summary>Who shows a game and why: read by the live court, the pre-game page and the box score, so all three agree.</summary>
/// <param name="Slot">The line over the score: "HSN SATURDAY NIGHT BASKETBALL".</param>
/// <param name="Tag">The strip's label: the channel's code, or the night's ("GAME 7").</param>
/// <param name="Line">The special night's second apron line ("EAST SEMIFINALS · GAME 7"), or "".</param>
/// <param name="Small">L10 (run 494): a lower US league's own stream (tiers 3–5): a smaller, plainer look.</param>
public sealed record BroadcastNight(BroadcastKind Kind, BroadcastOutlet Outlet, string Slot, string Tag, string Line = "", HolidayLook? Holiday = null, string Title = "", bool Local = false, bool Small = false)
{
    public string Code => Outlet.Code.ToUpperInvariant();
    /// <summary>Run 358: a holiday game on the home club's own channel is still regional (<see cref="Local"/>).</summary>
    public bool OnNationalTv => Kind != BroadcastKind.Regional && !Local;
    /// <summary>The same channel, dressed for the holiday.</summary>
    public BroadcastNight For(HolidayLook h) => this with { Kind = BroadcastKind.Holiday, Holiday = h, Tag = h.Name, Local = !OnNationalTv,
        Slot = OnNationalTv ? $"{Code} {h.Name}" : $"{Outlet.Name.ToUpperInvariant()} · {h.Name}" };
}

/// <summary>
/// Run 356 (queue item 8, part 2; the five looks of Danny's "Live court" artboard): how a broadcast looks. The colours are hex
/// strings, so two packages for the same game compare equal. Presentation only.
/// </summary>
public sealed record BroadcastPackage(BroadcastKind Kind, string Name, string Code, string NetBack, string NetInk, bool Rounded,
    string Slot, string BugEdge, string BugTop, string BugTopInk, string ClockBack, string Accent, string TickBack, string TickLabel)
{
    /// <summary>The floor's part, or "" where the floor keeps its own look (a campus floor, an event's floor).</summary>
    public string Apron { get; init; } = "";
    public string ApronEdge { get; init; } = "";
    public string ApronInk { get; init; } = "";
    public string SideTop { get; init; } = "";
    public string SideBottom { get; init; } = "";
    public string LeftBaseline { get; init; } = "";
    public string RightBaseline { get; init; } = "";
    /// <summary>Lettered faintly on the wood at each end ("PLAYOFFS"), or "".</summary>
    public string FloorMark { get; init; } = "";
    /// <summary>The wood's paint on a cup floor, or "".</summary>
    public string Wood { get; init; } = "";
    public string Centre { get; init; } = "";
    public string Motif { get; init; } = "";
    public bool DressesFloor => Apron.Length > 0;
    /// <summary>L10 (run 494): a lower league's own stream (<see cref="BroadcastNight.Small"/>).</summary>
    public bool Small { get; init; }

    /// <summary>L10 (run 494): the stream's bug greys.</summary>
    public const string SmallBug = "#262626", SmallNet = "#3A3A3A";

    public const string CupPaint = "#0E2A5C", CupWood = "#1F4F9E", CupInk = "#CFE0FF";

    // ---------------------------------------------------------------- colours
    private static (int R, int G, int B) Rgb(string hex) => (Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16));
    /// <summary>A club's colour as #RRGGBB, or a neutral blue when it isn't one.</summary>
    internal static string Clean(string c) => c.Length == 9 && c[0] == '#' ? "#" + c[3..] : c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : "#1D3FA3";
    public static string Mix(string a, string b, double t)
    {
        var (x, y) = (Rgb(a), Rgb(b));
        int M(int p, int q) => (int)Math.Round(p + (q - p) * t);
        return $"#{M(x.R, y.R):X2}{M(x.G, y.G):X2}{M(x.B, y.B):X2}";
    }
    private static double Light(string hex)
    {
        static double L(int v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        var (r, g, b) = Rgb(hex);
        return 0.2126 * L(r) + 0.7152 * L(g) + 0.0722 * L(b);
    }
    /// <summary>WCAG contrast between two colours, 1–21.</summary>
    public static double Contrast(string a, string b) { double x = Light(a), y = Light(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    /// <summary>The ink, moved toward white or near-black (whichever reads) until it reads on the background (4.5:1).</summary>
    public static string Readable(string ink, string back)
    {
        string end = Contrast("#FFFFFF", back) >= Contrast("#0B0D12", back) ? "#FFFFFF" : "#0B0D12";
        for (double t = 0; t < 1; t += 0.1) if (Mix(ink, end, t) is var c && Contrast(c, back) >= 4.5) return c;
        return end;
    }
    /// <summary>The colour darkened until white reads well on it.</summary>
    internal static string Deep(string c, double least) { for (double t = 0; t <= 1; t += 0.05) if (Mix(c, "#0B0D12", t) is var d && Contrast("#FFFFFF", d) >= least) return d; return "#0B0D12"; }

    // ---------------------------------------------------------------- the looks
    /// <param name="dress">The floor as it would be without a broadcast.</param>
    /// <param name="arena">The arena's name, or "".</param>
    /// <param name="titles">The home club's championships.</param>
    public static BroadcastPackage For(BroadcastNight n, ArenaDress dress, Team home, string arena = "", int titles = 0)
    {
        string code = n.Code, city = home.City.ToUpperInvariant(), nick = (home.Name.Length > 0 ? home.Name : home.City).ToUpperInvariant();
        string club = Clean(home.PrimaryColor), second = Clean(home.SecondaryColor);
        bool ownFloor = dress.Court != null || dress.Neutral;   // a campus floor or an event's floor keeps its own apron
        string venue = arena.Length > 0 ? arena.ToUpperInvariant() : city;
        // The channel's own colours; a regional channel with none wears the home club's.
        string back = n.Outlet.Back.Length == 7 ? n.Outlet.Back : Deep(club, 4.5), ink = Readable(n.Outlet.Ink.Length == 7 ? n.Outlet.Ink : "#FFFFFF", back);
        BroadcastPackage Pk(string edge, string top, string topInk, string clock, string accent, string tick) =>
            new(n.Kind, n.Outlet.Name, code, back, ink, n.Outlet.Rounded, n.Slot, edge, top, Readable(topInk, top), clock, Readable(accent, clock), tick, n.Tag);
        BroadcastPackage Floor(BroadcastPackage p, string apron, string edge, string fg, string sideTop, string sideBottom, string left, string right) =>
            p with { Apron = apron, ApronEdge = edge, ApronInk = Readable(fg, apron), SideTop = sideTop, SideBottom = sideBottom, LeftBaseline = left, RightBaseline = right };

        switch (n.Kind)
        {
            case BroadcastKind.Regional when n.Small:
            {
                // L10 (run 494): a lower league's stream: flat greys, square corners, the club's colour only as a thin edge and
                // the clock's figures. No banners on the boards; the apron reads the stream's name and the gym.
                string edge = Contrast(club, "#12151C") < 1.6 ? Readable(second, "#12151C") : club;
                var p = Pk(edge, SmallBug, "#E4E4E4", "#000000", Mix(club, "#FFFFFF", 0.45), "#101010") with { NetBack = SmallNet, NetInk = "#F0F0F0", Rounded = false, Small = true };
                string gym = Mix(Deep(club, 10), "#2A2A2A", 0.6);
                return ownFloor ? p : Floor(p, gym, Mix(club, "#2A2A2A", 0.5), "#D8D8D8", $"LIVE ON {n.Outlet.Name.ToUpperInvariant()}",
                    venue == city ? city : $"{venue} · {city}", dress.LeftBaseline, dress.RightBaseline);
            }
            case BroadcastKind.Regional:
            {
                string deep = Deep(club, 10), tint = Mix(club, "#FFFFFF", 0.55);
                var p = Pk(Contrast(club, "#12151C") < 1.6 ? Readable(second, "#12151C") : club, back, "#E8EBF0", "#101418", tint, Deep(club, 15)) with { Rounded = true };
                return ownFloor ? p : Floor(p, deep, club, tint, venue == city ? city : $"{venue} · {city}",
                    titles > 0 ? $"{nick} · {titles} {(titles == 1 ? "BANNER" : "BANNERS")}" : nick, dress.LeftBaseline, dress.RightBaseline);
            }
            case BroadcastKind.National:
            {
                // The clock and the strip carry white text, so a light channel colour is darkened there (review).
                string dark = Deep(back, 7), edge = Contrast(ink, "#12151C") >= 2 ? ink : back;
                var p = Pk(edge, back, ink, dark, ink, dark);
                return ownFloor ? p : Floor(p, back, ink, ink, n.Slot, $"{dress.Marks.Split('|')[0].ToUpperInvariant()} · NATIONAL TV", code, code);
            }
            case BroadcastKind.Holiday:
            {
                var h = n.Holiday!;
                var p = Pk(Contrast(h.Top, "#12151C") >= 2 ? h.Top : h.Edge, h.Top, "#FFFFFF", h.Clock, h.Ink, h.Clock) with { NetBack = h.Apron, NetInk = Readable(h.Ink, h.Apron), Rounded = true, Motif = h.Motif };
                return ownFloor ? p : Floor(p, h.Apron, h.Edge, h.Ink, $"{h.Name} · {code}", $"{h.Greeting} FROM {venue}", dress.LeftBaseline, dress.RightBaseline) with { Centre = h.Centre };
            }
            case BroadcastKind.Playoffs:
            {
                var p = Pk("#C9A24A", "#000000", "#E2C172", "#000000", "#E2C172", "#000000") with { NetBack = "#000000", NetInk = "#E2C172", Rounded = false };
                return ownFloor ? p : Floor(p, "#0B0B0B", "#C9A24A", "#E2C172", n.Title, n.Line, n.Title.EndsWith("FINALS", StringComparison.Ordinal) ? "THE FINALS" : "PLAYOFFS",
                    n.Title.EndsWith("FINALS", StringComparison.Ordinal) ? "THE FINALS" : "PLAYOFFS") with { FloorMark = n.Title.EndsWith("FINALS", StringComparison.Ordinal) ? "FINALS" : "PLAYOFFS" };
            }
            case BroadcastKind.Cup:
            {
                var p = Pk("#4A8BD9", "#14306A", "#FFFFFF", "#14306A", "#9CC4FF", "#0E1F45") with { NetBack = "#14306A", NetInk = "#FFFFFF", Rounded = false };
                return Floor(p, "#14306A", "#4A8BD9", CupInk, n.Title, n.Line, n.Title, n.Title) with { FloorMark = n.Title, Wood = CupWood, Centre = CupPaint };
            }
            default:
            {
                // An event (March Madness, a conference tournament, a continental cup, FIBA): the bug wears the event's floor colours.
                string paint = Deep(Clean(dress.Paint), 7), trim = Readable(Clean(dress.Trim), paint);
                return Pk(trim, paint, trim, paint, trim, paint) with { NetBack = paint, NetInk = trim };
            }
        }
    }

    /// <summary>The floor with its broadcast: the boards and the scorer's table carry the channel showing the game, and a cup
    /// game is played on the cup's own painted floor.</summary>
    public static ArenaDress Dress(ArenaDress d, BroadcastPackage p)
    {
        // "HSN LIVE", "HSN COLLEGE HOOPS" and "· HSN" were written when every game was on HSN.
        string Swap(string s) => string.Join(" ", s.Split(' ').Select(w => w == Hardwood.Core.Season.StudioShow.Network ? p.Code : w));
        d = d with { Broadcast = p, BoardLine = Swap(d.BoardLine), TableText = Swap(d.TableText.Replace(" COLLEGE HOOPS", "", StringComparison.Ordinal)) };
        if (p.Kind == BroadcastKind.Cup)
            d = d with { Paint = CupPaint, Trim = CupInk, CrestTeam = null, CentreText = p.SideTop, EventLogo = d.Marks.Split('|')[0], Crowd = Math.Max(d.Crowd, 0.9) };
        else if (p is { Kind: BroadcastKind.Holiday, DressesFloor: true, Motif: "snow" }) d = d with { Paint = "#1F5F3C", Trim = "#F3D892" };
        return d;
    }
}
