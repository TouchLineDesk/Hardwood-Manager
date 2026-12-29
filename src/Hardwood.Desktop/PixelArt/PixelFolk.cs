using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V20 (`claude/danny-pixel-100-ideas-dec28.md`, group 4: 67, 72, 74, 76, 77, 78): the people a building is known by, as <see cref="ArenaNight"/> has them: whose seat is whose, whose shirt somebody wears, the scouts, the owner in
/// his suite over the front rows, the man on a box who leads the songs, and the great flags of a country's people. All of it is of the picture alone.
/// </summary>
public sealed class PixelFolk
{
    // ---------------------------------------------------------------- who has which seat
    /// <summary>A number for a seat of a club's, 0 up to <paramref name="of"/>: the same every night.</summary>
    public static int Lot(int club, int x, int y, int salt, int of)
    {
        uint h = 2166136261; foreach (int v in new[] { club, x, y, salt }) for (int b = 0; b < 32; b += 8) h = unchecked((h ^ (uint)(v >> b & 255)) * 16777619); h ^= h >> 15; h = unchecked(h * 2246822519); h ^= h >> 13; return (int)(h % (uint)of);
    }

    /// <summary>The number on somebody's shirt, or null: about a quarter wear one, the more loved the man the more of them his.</summary>
    public static int? ShirtFor(IReadOnlyList<FanShirt> backs, int seed, bool plain)
    {
        if (plain || backs.Count == 0 || seed % 11 is not (1 or 4 or 7)) return null;
        double at = Lot(seed, 0, 0, 9, 10_000) / 10_000.0; foreach (var b in backs) { at -= b.Share; if (at < 0) return b.Number; } return backs[0].Number;
    }

    /// <summary>A man at work for a club: a dark jacket, a pass round his neck, a notebook on his knees. He neither cheers nor stands. (Whose he is the game doesn't say, so he wears nobody's colours.)</summary>
    public static PixelFan Scout(int x, int y, double light, uint chair, int seed) => new(x, y, 0, Seat.Facing, 1, Math.Min(0.97, light + 0.14), true, Coats[seed / 11 % Coats.Length], Hex("#24202E"), chair, seed) { Gear = FanGear.Notebook, Works = true, Wears = -1 };
    private static readonly uint[] Coats = { Hex("#39415C"), Hex("#4A4552"), Hex("#2F4A4A"), Hex("#5A4636") };

    /// <summary>The drummers' places, in the first line of the standing end, by the man who leads the songs.</summary>
    public static bool Drums(int x, int y, Seat from) => from == Seat.Side && x == PixelArena.SideX(false, 0) && DrumsAt.Contains(y);
    private static readonly int[] DrumsAt = { 162, 282, 312 };

    // ---------------------------------------------------------------- the suite
    /// <summary>The owner's suite: between the second stairs and half court, in place of two rows (a gym has no room for one).</summary>
    public const int SuiteX = 386, SuiteW = 60, SuiteTop = 28, SuiteFoot = PixelArena.FarFirst + 2;
    private static bool HasSuite(ArenaNight? n, PixelHall h) => n is { OwnerName.Length: > 0 } && !h.Gym;
    public static bool Hides(ArenaNight? n, PixelHall h, int x, int row) => HasSuite(n, h) && row < 2 && x > SuiteX - 7 && x < SuiteX + SuiteW + 7;

    /// <summary>How far behind his side is when he has had enough of a game, whatever came before it; how far in front it is when he unfolds his arms in a bad run.</summary>
    public const int Behind = 15, Ahead = 10;
    private readonly ArenaNight? _n; private readonly PixelHall _hall; private readonly PixelMan? _owner, _leader; private readonly PixelCanvas? _room, _front; private readonly List<PixelBigFlag> _flags = new();
    /// <summary>What the owner did in the last frame, and whether he was on his feet (tests read them).</summary>
    public Act? Owner { get; private set; } public bool OwnerUp { get; private set; }
    public bool HasLeader => _leader != null; public IReadOnlyList<PixelBigFlag> Flags => _flags;
    /// <summary>Where the leader of the songs stands.</summary>
    public const int LeadX = PixelArena.X0 - PixelArena.ApronX - 10, LeadY = 298;

    public PixelFolk(PixelArena arena)
    {
        _n = arena.House.Night; _hall = arena.Hall; if (_n is not { } n) return; uint black = Hex("#24202E"), club = Hex(n.HomeColour), trim = Hex(n.HomeTrim);
        if (HasSuite(n, _hall))
        {
            int id = Lot(n.OwnerName.Aggregate(17, (h, c) => unchecked(h * 31 + c)), 0, 0, 3, 400_000); uint suit = new[] { Hex("#2A2E3E"), Hex("#3C3F4A"), Hex("#1F2A44"), Hex("#4A3B36") }[id / 7 % 4];
            var look = PlayerLook.Of(9_600_000 + id, Groups[id % Groups.Length], 52 + id % 22, 174 + id % 14, 80 + id % 24) with { Dye = -1, DyedTips = false, Gear = 0 }; if (n.OwnerIsWoman) look = look with { Beard = BeardCut.None, Cut = id % 3 == 0 ? HairCut.Bun : HairCut.Long };
            _owner = new PixelMan(look, new PixelKit(suit, PixelKit.Contrast(club, PixelHead.White) >= 1.8 ? club : trim, black, Suit: true, Shorts: Shade(suit)), -1);
            (_room, _front) = Suite(n, club, trim);
        }
        if (n.Ultras) { int id = Lot(n.Regulars, 1, 1, 5, 400_000); _leader = new PixelMan(PlayerLook.Of(9_700_000 + id, Groups[id % Groups.Length], 25 + id % 16, 178, 84) with { Gear = 0 }, new PixelKit(club, trim, black, Suit: true, Shorts: black) { Wear = Hardwood.Core.Jobs.CoachWear.Polo }, -1); }
        if (n.Nation)
        {
            uint away = Hex(n.AwayColour), awayTrim = Hex(n.AwayTrim); string h = PixelFont.Plain(n.HomeCode), a = PixelFont.Plain(n.AwayCode);
            if (n.Split) { _flags.Add(new(272, PixelArena.FarFirst - 20, away, awayTrim, false, a)); _flags.Add(new(119, 214, away, awayTrim, false, a)); _flags.Add(new(640, PixelArena.FarFirst - 20, club, trim, true, h)); _flags.Add(new(832, 214, club, trim, true, h)); }
            else { _flags.Add(new(119, 214, club, trim, true, h)); _flags.Add(new(640, PixelArena.FarFirst - 20, club, trim, true, h)); if (arena.AwaySeats >= 16) _flags.Add(new(256, PixelArena.FarFirst - 20, away, awayTrim, false, a)); }
        }
    }
    private static readonly Ethnicity[] Groups = { Ethnicity.Caucasian, Ethnicity.SpanMed, Ethnicity.African, Ethnicity.CentralEuropean, Ethnicity.Caucasian };

    /// <summary>The room behind the glass, warmly lit, with the club's emblem on its wall; and its front, in the club's paint.</summary>
    private static (PixelCanvas Room, PixelCanvas Front) Suite(ArenaNight n, uint club, uint trim)
    {
        const int deep = SuiteFoot - SuiteTop; uint ink = PixelHead.Ink, wall = Hex("#7A5B3E"), lit = Hex("#A98055"); var room = new PixelCanvas(SuiteW, deep); room.Rect(0, 0, SuiteW, deep, ink); room.Rect(2, 5, SuiteW - 4, deep - 7, wall);
        for (int x = 2; x < SuiteW - 2; x++) for (int y = 5; y < deep - 2; y++) { double glow = 1 - Math.Min(1, Math.Sqrt(Math.Pow((x - SuiteW / 2.0) / 30, 2) + Math.Pow((y - 5) / 26.0, 2))); room.Set(x, y, Mix(x % 9 == 0 ? Shade(wall) : wall, lit, glow)); }
        foreach (int x in new[] { 14, 30, 45 }) room.Rect(x - 2, 5, 4, 1, Hex("#FFE9A8"));
        if (n.HomeArt.Length > 0) { room.Rect(5, 11, 13, 13, ink); room.Rect(6, 12, 11, 11, club); var (a, b) = PixelIcon.Inks(club, trim); PixelIcon.Draw(room, n.HomeArt, 7, 13, 9, a, b); }
        room.Rect(43, 12, 12, 9, ink); room.Rect(44, 13, 10, 7, Hex("#9A7A4A")); room.Rect(45, 16, 8, 1, PixelHead.White); room.Rect(48, 13, 1, 7, PixelHead.White);   // (a picture of a court)
        var front = new PixelCanvas(SuiteW, 14); front.Rect(0, 0, SuiteW, 14, ink); front.Rect(1, 1, SuiteW - 2, 12, club); front.Rect(1, 1, SuiteW - 2, 2, Lit(club, 0.35)); front.Rect(1, 11, SuiteW - 2, 1, trim); PixelFont.Draw(front, "OWNER", (SuiteW - PixelFont.Width("OWNER")) / 2, 5, PixelKit.InkOn(club));
        return (room, front);
    }

    /// <summary>What he does: arms up for a win, on his feet with his arms folded in a bad run or a bad night, up for a big basket, in his chair otherwise.</summary>
    /// <param name="lead">How far the home side is in front; <paramref name="joy"/>: how loudly its people cheer.</param>
    public static (Act Act, bool Up) OwnerDoes(bool sulks, int lead, bool over, double joy)
    {
        if (over) return lead > 0 ? (Act.Cheer, true) : (Act.Screen, true);
        if (sulks ? lead < Ahead : lead <= -Behind) return (Act.Screen, true);
        return joy > 0.7 ? (Act.Cheer, true) : (Act.Idle, false);
    }

    public void Draw(PixelCanvas to, int lead, bool over, double[] joy, double song, double clock)
    {
        if (_owner != null)
        {
            (var act, OwnerUp) = OwnerDoes(_n!.OwnerSulks, lead, over, joy[0]); Owner = act; to.Blit(_room!, SuiteX, SuiteTop);
            // (His chair's back behind him; the front hides him from the waist down.)
            int mid = SuiteX + SuiteW / 2, foot = PixelArena.FarFirst + (OwnerUp ? -5 : 0); if (!OwnerUp) { to.Rect(mid - 10, SuiteFoot - 25, 20, 16, PixelHead.Ink); to.Rect(mid - 9, SuiteFoot - 24, 18, 14, Hex("#5A2F2A")); }
            _owner.Draw(to, mid, foot, new Pose(act, 0, 0, 0, 0, act == Act.Idle ? Math.Sin(clock * 0.4) * 0.5 : 0, 1), clock, 0.95);
            // The glass, and the roof over his raised hands.
            for (int k = 0; k < 2; k++) for (int j = 0; j < 30; j++) { int x = SuiteX + 40 + k * 7 - j / 2, y = SuiteTop + 5 + j; to.Set(x, y, Mix(to.Get(x, y), PixelHead.White, 0.16)); }
            to.Rect(SuiteX, SuiteTop, SuiteW, 5, PixelHead.Ink); to.Rect(SuiteX + 1, SuiteTop + 1, SuiteW - 2, 3, Hex(_n.HomeColour)); to.Rect(SuiteX, SuiteTop, 2, SuiteFoot - SuiteTop, PixelHead.Ink); to.Rect(SuiteX + SuiteW - 2, SuiteTop, 2, SuiteFoot - SuiteTop, PixelHead.Ink); to.Blit(_front!, SuiteX, SuiteFoot - 12);
        }
        foreach (var flag in _flags) flag.Draw(to, joy[flag.Home ? 0 : 1], clock);
        if (_leader != null)
        {
            // The drums in front of their men, over the rail: the skin gives a little with each beat.
            uint club = Hex(_n!.HomeColour), trim = Hex(_n.HomeTrim); foreach (int at in DrumsAt) { int x = PixelArena.SideX(false, 0) + 13, y = at - 9, hit = song > 0.4 && PixelCrowd.OnBeat(clock) ? 1 : 0; to.Oval(x, y, 7.4, 7.4, PixelHead.Ink); to.Oval(x, y, 6.4, 6.4, club); to.Oval(x + hit, y, 4.6, 4.6, PixelHead.White); PixelFont.Draw(to, _n.HomeCode.Length > 0 ? PixelFont.Plain(_n.HomeCode)[..1] : "", x + hit - 1, y - 2, Luma(club) < 0.6 ? club : trim); }
            // His back to the game: both arms with the beat while they sing, one hand out to them otherwise, a megaphone at his mouth between two beats.
            bool sings = song > 0.4, beat = PixelCrowd.OnBeat(clock); to.Rect(LeadX - 8, LeadY - 1, 16, 7, PixelHead.Ink); to.Rect(LeadX - 7, LeadY, 14, 2, Hex("#B98A58")); to.Rect(LeadX - 7, LeadY + 2, 14, 3, Hex("#8A6238"));
            _leader.Draw(to, LeadX, LeadY, new Pose(sings && beat ? Act.Cheer : sings || Math.Sin(clock * 0.5) > 0.3 ? Act.Signal : Act.Idle, 0, 0, 0, 0, -1, 0), clock, 0.97);
            if (sings && !beat) { int x = LeadX - 7, y = LeadY - 18; to.Rect(x - 6, y - 2, 2, 7, PixelHead.Ink); to.Rect(x - 5, y - 1, 2, 5, PixelHead.White); to.Rect(x - 3, y, 4, 3, Hex("#E2374F")); }
        }
    }
}

/// <summary>Visual run V20: a flag twice as large as <see cref="PixelFlag"/>'s, swung slowly from side to side on its pole.</summary>
public sealed class PixelBigFlag
{
    public const int W = 50, H = 32, Tall = 50; private readonly PixelCanvas _face = new(W, H); private static readonly uint Pole = Hex("#C9B48A");
    public int X { get; } public int Y { get; } public bool Home { get; }
    public PixelBigFlag(int x, int y, uint colour, uint trim, bool home, string code)
    {
        (X, Y, Home) = (x, y, home); int k = PixelFont.Width(code, true, 2) <= W - 6 ? 2 : 1; _face.Rect(0, 0, W, H, colour); _face.Rect(0, 0, W, 5, trim); _face.Rect(0, H - 5, W, 5, trim); PixelFont.Draw(_face, code, (W - PixelFont.Width(code, true, k)) / 2, (H - PixelFont.Height(true, k)) / 2, PixelKit.InkOn(colour), true, k);
    }
    public void Draw(PixelCanvas to, double joy, double clock)
    {
        double swing = Math.Sin(clock * (joy > 0.3 ? 2.6 : 1.1) + X), beat = clock * (joy > 0.3 ? 9 : 4); int top = Y - Tall;
        for (int j = 0; j < Tall; j++) { int x = X + R(swing * 5 * (Tall - j) / Tall); to.Rect(x - 1, top + j, 4, 1, PixelHead.Ink); to.Rect(x, top + j, 2, 1, Pole); }
        // (From the picture back to the cloth, so that no two folds leave a hole between them.)
        for (int v = -4; v <= H + 6; v++) for (int u = 0; u < W; u++)
        {
            int j = v - R(Math.Sin(u * 0.2 - beat) * u * 0.06 + u * 0.05); if (j < -1 || j > H) continue; bool edge = j < 0 || j == H || u == W - 1; uint cloth = edge ? PixelHead.Ink : _face.Get(u, j);
            to.Set(X + 2 + R(swing * 5 * (Tall - 2.0 - v) / Tall) + u, top + 2 + v, !edge && Math.Cos(u * 0.2 - beat) < -0.35 ? Shade(cloth, 0.84) : cloth);
        }
    }
}
