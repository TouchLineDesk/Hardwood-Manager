using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V18: who has which seat besides the crowd itself: the painted man (always the same place), children at their first game, fathers with a little one on their shoulders.</summary>
public enum Guest { None, Super, Kid, Father, Scout }

/// <summary>What the building's people sell.</summary>
public enum Stall { HotDogs, Drinks, IceCream, Shirts }

/// <summary>
/// Visual run V18 (`claude/danny-pixel-100-ideas-dec28.md`, group 2): the people and the stands round the crowd: ushers at the foot of the stairs, guards at the corners who watch the seats and not the game, hot dogs, drinks and ice
/// cream from a cart each, the stand with the star's shirt, and the cards the children hold. Small buildings have fewer. All of it is of the picture alone.
/// </summary>
public sealed class PixelGuests
{
    /// <summary>Where the carts and the shirt stand are (the middle of each, and its foot): at the foot of the stairs and in the ways out under the baskets.</summary>
    public static readonly (int X, int Y) LeftStairs = (PixelArena.FarAisles[0] + 16, PixelArena.FarFirst + 1), MiddleStairs = (PixelArena.FarAisles[2] + 16, PixelArena.FarFirst + 1), LeftWay = (128, 250), RightWay = (871, 250);
    /// <summary>An ushers' or a guard's place, and which way he looks along the picture (0: at us).</summary>
    public sealed record Watch(int X, int Y, int Looks, bool Guard, PixelMan Art);
    public sealed record Stand(Stall Kind, int X, int Y, PixelCanvas Art, PixelMan Seller);
    public sealed record Card(PixelFan Who, PixelCanvas Low, PixelCanvas High);

    public IReadOnlyList<Watch> Staff { get; } = Array.Empty<Watch>();
    public IReadOnlyList<Stand> Stands { get; } = Array.Empty<Stand>();
    public IReadOnlyList<Card> Cards { get; } = Array.Empty<Card>();

    // ---------------------------------------------------------------- who sits where
    /// <summary>The seats given to somebody before the rest of the crowd comes in. <paramref name="visitors"/>: the seats that are the other side's; <paramref name="own"/>: those that are always the same person's (visual run V20).</summary>
    public static Dictionary<int, Guest> Seat(ArenaNight? n, IReadOnlyList<(int X, int Y, int Row, Seat From)> seats, Func<int, bool> visitors, Func<int, bool>? own = null)
    {
        var who = new Dictionary<int, Guest>(); if (n == null) return who;
        void Give(Guest g, Seat from, int row, double x, double y, Func<(int X, int Y, int Row, Seat From), bool> fits)
        {
            int best = -1; double near = double.MaxValue;
            for (int i = 0; i < seats.Count; i++) { var s = seats[i]; if (s.From != from || s.Row != row || visitors(i) || g != Guest.Super && own?.Invoke(i) == true || who.ContainsKey(i) || !fits(s)) continue; double d = Math.Abs(s.X - x) + Math.Abs(s.Y - y); if (d < near) (best, near) = (i, d); }
            if (best >= 0) who[best] = g;
        }
        // (A child's card and a man on his feet need room: nobody of these sits within three places of another.)
        bool Free((int X, int Y, int Row, Seat From) s, int wide) => who.Keys.All(k => seats[k].From != s.From || Math.Abs(seats[k].X - s.X) + Math.Abs(seats[k].Y - s.Y) >= wide);
        const int half = PixelArena.W / 2;
        if (n.Superfan > 0) Give(Guest.Super, PixelArt.Seat.Facing, 0, 612 + n.Superfan % 9 * 16, PixelArena.FarFirst, s => s.X > half + 60);
        // Visual run V20: the scouts, side by side in the front row as near the middle as there are chairs (four in the smallest gap: beside a big screen, or on a neutral floor).
// (All on the one side of a scoreboard: the first takes a chair with room beside it for the rest, away from it.)
        bool Open(int x) { for (int i = 0; i < seats.Count; i++) if (seats[i].From == PixelArt.Seat.Facing && seats[i].Row == 0 && seats[i].X == x) return !visitors(i) && own?.Invoke(i) != true && !who.ContainsKey(i); return false; }
        bool Room(int x) => new[] { -16, 16 }.Any(d => Enumerable.Range(1, n.Scouts - 1).All(q => Open(x + d * q)));
        bool some = n.Scouts > 0 && seats.Any(q => q.From == PixelArt.Seat.Facing && q.Row == 0 && Open(q.X) && Room(q.X));
        for (int k = 0; k < n.Scouts; k++) Give(Guest.Scout, PixelArt.Seat.Facing, 0, half, PixelArena.FarFirst, s => !some || (k == 0 ? Room(s.X) : who.Any(w => w.Value == Guest.Scout && Math.Abs(seats[w.Key].X - s.X) == 16)));
        Give(Guest.Kid, PixelArt.Seat.Facing, 0, half + 100 + n.Turn % 160, PixelArena.FarFirst, s => s.X > half && Free(s, 48));
        if (n.Turn / 7 % 2 == 0) Give(Guest.Kid, PixelArt.Seat.Side, 0, PixelArena.W, 290 + n.Turn / 11 % 40, s => s.X > half && s.Y > 280);
        for (int k = 0; k < 2; k++) Give(Guest.Father, PixelArt.Seat.Facing, k, half - 60 + (n.Turn / (13 + 6 * k)) % 330, PixelArena.FarFirst - 20 * k, s => s.X > 380 && Free(s, 48));
        return who;
    }

    // ---------------------------------------------------------------- the rest of them
    private readonly ArenaNight? _n; private readonly PixelHouse _h; private readonly Func<Player, int> _number;

    public PixelGuests(PixelArena arena, PixelKit home, Func<Player, int> number)
    {
        _h = arena.House; _n = _h.Night; _number = number; if (_n is not { } n) return;
        var hall = arena.Hall; bool gym = hall.Gym, big = hall.Size == HallSize.Arena; uint black = Hex("#24202E"), club = Hex(n.HomeColour), trim = Hex(n.HomeTrim); int own = 1 + n.Superfan;
        PixelMan Worker(int k, PixelKit kit) { int id = own * 11 + k * 7919; return new(PlayerLook.Of(9_500_000 + id % 400_000, Groups[id % Groups.Length], 24 + id % 31, 170 + id % 18, 72 + id % 22) with { Dye = -1, DyedTips = false, Gear = 0 }, kit, -1); }
        // Guards in yellow at two corners of the floor, looking at the stands; ushers in the club's jacket on the stairs.
        var vest = new PixelKit(Hex("#F4D03A"), black, black, Suit: true, Shorts: black) { Wear = Hardwood.Core.Jobs.CoachWear.Polo }; var jacket = new PixelKit(club, PixelKit.Contrast(trim, club) >= 1.6 ? trim : PixelHead.White, black, Suit: true, Shorts: black);
        var staff = new List<Watch> { new(PixelArena.X0 - PixelArena.ApronX - 10, PixelArena.Y0 + PixelArena.CourtH + 12, -1, true, Worker(1, vest)) };
        if (!gym) { staff.Add(new(PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 10, PixelArena.Y0 + PixelArena.CourtH + 12, 1, true, Worker(2, vest))); staff.Add(new(PixelTunnel.X + PixelTunnel.W - 1, PixelArena.FarFirst + 24, 0, false, Worker(3, jacket))); }
        if (big) staff.Add(new(PixelArena.FarAisles[1] + 4, PixelArena.FarFirst, 0, false, Worker(4, jacket)));
        Staff = staff;

        var stands = new List<Stand>(); void Open(Stall what, (int X, int Y) at, int k, PixelKit kit, PixelCanvas art) => stands.Add(new(what, at.X, at.Y, art, Worker(k, kit)));
        Open(Stall.HotDogs, MiddleStairs, 5, new(Hex("#D8323E"), PixelHead.White, black, Suit: true, Shorts: black), Cart(Stall.HotDogs));
        if (!gym) Open(Stall.Drinks, LeftWay, 6, new(Hex("#2E78C8"), PixelHead.White, black, Suit: true, Shorts: black), Cart(Stall.Drinks));
        if (big) Open(Stall.IceCream, LeftStairs, 7, new(PixelHead.White, Hex("#F2719B"), black, Suit: true, Shorts: Hex("#F2719B")), Cart(Stall.IceCream));
        if (n.Star is { } star) Open(Stall.Shirts, RightWay, 8, jacket, Shop(star, home));
        Stands = stands;
        uint[] crayons = { Hex("#C02A48"), Hex("#2456B0"), Hex("#1F7A46") }; Cards = arena.Fans.Where(f => f.Kid).Select((f, i) => { uint crayon = crayons[(n.Turn + i) % 3]; var tall = f.From == PixelArt.Seat.Side ? PixelSign.Make("1ST|GAME!", PixelHead.White, crayon) : null; return new Card(f, tall ?? OneLine("1ST GAME!", crayon), tall ?? PixelSign.Make("MY FIRST|GAME", PixelHead.White, crayon)); }).ToList();
    }
    private static readonly Ethnicity[] Groups = { Ethnicity.African, Ethnicity.Caucasian, Ethnicity.SouthAmerican, Ethnicity.African, Ethnicity.SpanMed, Ethnicity.CentralEuropean, Ethnicity.Asian };

    /// <summary>A card low enough to be held in front of him over the rail.</summary>
    private static PixelCanvas OneLine(string s, uint ink) { var c = new PixelCanvas(PixelFont.Width(s, true) + 6, 12); c.Rect(0, 0, c.W, c.H, PixelHead.Ink); c.Rect(1, 1, c.W - 2, c.H - 2, PixelHead.White); PixelFont.Draw(c, s, 3, 3, ink, true); return c; }

    /// <summary>A cart on two wheels under its own striped roof (34 across, 44 high, the seller's place left clear in the middle).</summary>
    private static PixelCanvas Cart(Stall what)
    {
        var c = new PixelCanvas(36, 46); uint ink = PixelHead.Ink, white = PixelHead.White, steel = Hex("#8389AE");
        var (a, body, sign) = what switch { Stall.HotDogs => (Hex("#D8323E"), Hex("#F2C230"), "HOT DOGS"), Stall.Drinks => (Hex("#2E78C8"), Hex("#DDF2FB"), "DRINKS"), _ => (Hex("#F2719B"), Hex("#FFF1D6"), "ICES") };
        c.Rect(3, 5, 1, 24, steel); c.Rect(32, 5, 1, 24, steel); for (int i = 0; i < 34; i++) { uint s = i / 5 % 2 == 0 ? a : white; c.Rect(1 + i, 1, 1, 6, s); if (i % 5 is > 0 and < 4) c.Set(1 + i, 7, s); }
        c.Rect(1, 27, 34, 13, body); c.Rect(1, 27, 34, 2, steel); c.Rect(1, 38, 34, 2, Shade(body)); c.Rect(2, 30, 32, 7, a); PixelFont.Draw(c, sign, 18 - PixelFont.Width(sign) / 2, 31, white);
        foreach (int x in new[] { 8, 27 }) { c.Oval(x, 41, 3.4, 3.4, ink); c.Oval(x, 41, 1.4, 1.4, steel); }
        switch (what)
        {
            case Stall.HotDogs: for (int i = 0; i < 3; i++) { int x = 3 + (i == 2 ? 23 : i * 6); c.Rect(x, 25, 5, 2, Hex("#E0A458")); c.Rect(x, 24, 5, 1, Hex("#A83A24")); c.Set(x + 2, 24, Hex("#F2C230")); } break;
            case Stall.Drinks: for (int i = 0; i < 4; i++) { int x = i < 2 ? 4 + i * 4 : 18 + i * 4; c.Rect(x, 23, 3, 4, i % 2 == 0 ? Hex("#D8323E") : white); c.Set(x + 1, 22, white); } break;
            case Stall.IceCream: for (int i = 0; i < 3; i++) { int x = i < 2 ? 4 + i * 4 : 28; c.Rect(x, 24, 3, 2, Hex("#C98A48")); c.Set(x + 1, 26, Hex("#C98A48")); c.Rect(x, 22, 3, 2, i == 0 ? Hex("#F2719B") : i == 1 ? Hex("#FFF1D6") : Hex("#8A5A3C")); } break;
        }
        c.Outline(ink); return c;
    }

    /// <summary>The club's stand: its colours, the star's shirt on the rail with his number, his name along the front.</summary>
    private PixelCanvas Shop(Player star, PixelKit kit)
    {
        var c = new PixelCanvas(42, 46); uint ink = PixelHead.Ink, paint = Hex(_n!.HomeColour), trim = Hex(_n.HomeTrim), pole = Hex("#8389AE"), on = PixelKit.InkOn(paint);
        c.Rect(2, 2, 1, 26, pole); c.Rect(39, 2, 1, 26, pole); c.Rect(2, 2, 38, 1, pole);
        // The shirt itself, large enough for two figures, and two small ones folded beside a cap.
        const int l = 4; c.Rect(l + 2, 5, 13, 15, kit.Shirt); c.Rect(l, 5, 3, 5, kit.Shirt); c.Rect(l + 14, 5, 3, 5, kit.Shirt); c.Rect(l + 6, 5, 5, 2, 0); c.Rect(l + 2, 18, 13, 1, kit.Trim); c.Rect(l, 9, 3, 1, kit.Trim); c.Rect(l + 14, 9, 3, 1, kit.Trim); c.Rect(l + 8, 3, 1, 3, pole);
        string n = _number(star).ToString(System.Globalization.CultureInfo.InvariantCulture); PixelFont.Draw(c, n, l + 8 - PixelFont.Width(n, true) / 2 + (n.Length == 1 ? 1 : 0), 9, kit.Number, true);
        c.Rect(1, 27, 40, 14, paint); c.Rect(1, 27, 40, 2, Lit(paint, 0.35)); c.Rect(1, 40, 40, 2, Shade(paint));
        string name = PixelFont.Plain(star.LastName.Length > 0 ? star.LastName : star.FirstName); while (PixelFont.Width(name) > 36 && name.Contains(' ')) name = name[(name.IndexOf(' ') + 1)..]; if (PixelFont.Width(name) > 36) name = $"NO. {n}"; PixelFont.Draw(c, name, 21 - PixelFont.Width(name) / 2, 32, on);
        c.Rect(3, 24, 7, 3, kit.Shirt); c.Rect(3, 25, 7, 1, Shade(kit.Shirt)); c.Rect(33, 24, 6, 3, trim); c.Rect(31, 26, 3, 1, trim);
        c.Outline(ink); return c;
    }

    /// <summary>At the right end a card is held between the photographers and the edge of what the whole-court view shows at the usual window (visual run V19).</summary>
    private const int EndFrom = 842, EndTo = 880;
    /// <summary>Where a card begins along the picture.</summary>
    public static int CardLeft(Card k, PixelCanvas art) => k.Who.From == PixelArt.Seat.Side && k.Who.X > PixelArena.W / 2 ? Math.Clamp(k.Who.X - art.W / 2 + 14, EndFrom, EndTo - art.W) : Math.Clamp(k.Who.X - art.W / 2 + (k.Who.From == PixelArt.Seat.Side ? -k.Who.Dir * 14 : 0), 0, PixelArena.W - art.W);

    /// <summary>Everybody behind the floor's near edge: over the crowd of the far side and the ends, under the signs.</summary>
    public void Draw(PixelCanvas to, double[] joy, double clock)
    {
        foreach (var s in Stands)
        {
            // He hands something over now and then. The shirt hangs beside him.
            bool serves = Math.Sin(clock * 0.8 + (int)s.Kind * 2) > 0.75; int x = s.X + (s.Kind == Stall.Shirts ? 9 : 0); s.Seller.Draw(to, x, s.Y - 4, new Pose(serves ? Act.Signal : Act.Idle, 0, 0, 0, 0, serves ? 0.2 : 0, 1), clock, 0.9);
            to.Blit(s.Art, s.X - s.Art.W / 2, s.Y - s.Art.H + 1, dim: 0.95);
            if (s.Kind == Stall.HotDogs) for (int i = 0; i < 3; i++) { double u = (clock * 0.5 + i / 3.0) % 1; int sx = s.X - 11 + R(Math.Sin(clock * 2 + i * 2) * 1.5), sy = s.Y - 23 - R(u * 12); to.Set(sx, sy, Mix(to.Get(sx, sy), PixelHead.White, 0.5 * (1 - u))); to.Set(sx + 1, sy - 1, Mix(to.Get(sx + 1, sy - 1), PixelHead.White, 0.4 * (1 - u))); }
        }
        foreach (var w in Staff)
        {
            // An usher points somebody to his seat now and then; a guard stands with his arms folded.
            bool points = !w.Guard && Math.Sin(clock * 0.45 + w.X) > 0.86; w.Art.Draw(to, w.X, w.Y, new Pose(w.Guard ? Act.Screen : points ? Act.Signal : Act.Idle, 0, 0, 0, 0, w.Looks, w.Looks == 0 ? 1 : 0), clock, w.Guard ? 0.95 : 0.86);
        }
        foreach (var k in Cards)
        {
            // In front of him, or over his head when his side has scored; at an end, back from the photographers, who would hide a letter of it.
            bool up = joy[0] > 0.3; var art = up ? k.High : k.Low; int hop = up && Math.Sin(clock * 11 + k.Who.Lot) > 0 ? 2 : 0, x = CardLeft(k, art), y = up ? k.Who.Y - 34 - art.H - hop : k.Who.Y - 10; uint hand = k.Who.Skin;
            if (up) { to.Rect(x + 4, y + art.H, 2, 5, hand); to.Rect(x + art.W - 6, y + art.H, 2, 5, hand); }
            to.Blit(art, x, y); if (!up) foreach (int at in new[] { k.Who.X - 9, k.Who.X + 6 }) { to.Rect(at - 1, y - 2, 5, 4, PixelHead.Ink); to.Rect(at, y - 1, 3, 2, hand); }
        }
    }
}
