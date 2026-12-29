using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V2 (PV2): the people at work round the floor: the coaches on their feet, their staff on the bench, the commentators and the camera at the far corners, the writers, the cheerleaders and the mascot along the
/// near side, a popcorn seller on the stairs, and the one board behind the far sideline. They follow the game and never touch it; each is drawn once a pose and copied.
/// </summary>
public sealed partial class PixelSideline
{
    /// <summary>Where the bench's seats begin (art pixels from the scorer's table), a seat's width, and the line the benches, the desks and the near side's people stand on.</summary>
    public const int SeatFrom = 34, SeatWide = 17, BenchY = PixelArena.Y0 - PixelArena.ApronY - 1, NearY = PixelArena.Y0 + PixelArena.CourtH + PixelArena.ApronY + 26;
    public const int TableLeft = PixelArena.X0 + 75 * PixelArena.FootX / 2, TableWide = 19 * PixelArena.FootX, BoardY = 76, BoardDeep = 12, Panels = 4;
    /// <summary>The watcher's seconds a set of the board's panels stays up.</summary>
    public const double BoardHold = 10;

    private readonly PixelHouse _h; private readonly PixelHall _hall; private readonly PixelMan[] _coach = new PixelMan[2], _camera = new PixelMan[2]; private readonly PixelMan _seller; private readonly List<PixelFan> _staff = new(), _desk = new(), _press = new();
    public List<PixelCheer> Cheer { get; } = new(); private readonly List<bool> _cheerHome = new();
    public List<PixelMascot> Mascots { get; } = new();
    public IReadOnlyList<PixelFan> Staff => _staff; public IReadOnlyList<PixelFan> Writers => _press; public IReadOnlyList<PixelFan> Commentators => _desk;
    /// <summary>What the board said in the last frame.</summary>
    public string[] BoardSays { get; } = new string[Panels];
    public Act[] CoachActs { get; } = new Act[2];

    private static int Hash(string s) { uint h = 2166136261; foreach (char c in s) h = unchecked((h ^ c) * 16777619); h ^= h >> 15; return (int)(h % 900_000); }
    private static readonly Ethnicity[] Groups = { Ethnicity.African, Ethnicity.Caucasian, Ethnicity.African, Ethnicity.CentralEuropean, Ethnicity.SpanMed, Ethnicity.Caucasian, Ethnicity.SouthAmerican };
    private static PlayerLook Person(int id, int age, int cm = 180, int kg = 84, bool woman = false)
    {
        var l = PlayerLook.Of(9_300_000 + id, Groups[id % Groups.Length], age, cm, kg) with { Dye = -1, DyedTips = false, Gear = 0 };
        return woman ? l with { Beard = BeardCut.None, Cut = id % 2 == 0 ? HairCut.Long : HairCut.Bun } : l;
    }

    /// <summary>Visual run V7: a coach in the look he chose; the clothes are the club's colour or his own.</summary>
    public static (PlayerLook Look, PixelKit Kit) Chosen(Hardwood.Core.Jobs.CoachLook l, uint club, uint trim)
    {
        uint own = l.Colour == 0 ? club : Hex(Hardwood.Core.Jobs.CoachLook.Colours[l.Colour].Hex), black = Hex("#24202E"), white = Hex("#F4F1EA");
        bool shirt = l.Wear == Hardwood.Core.Jobs.CoachWear.ShirtAndTie; uint coat = shirt ? white : own;
        // The tie or the collar: the club's trim or its colour, whichever shows on what is behind it (a jacket's tie lies on a white shirt).
        uint behind = l.Wear == Hardwood.Core.Jobs.CoachWear.Suit ? PixelHead.White : coat, tie = shirt ? own : new[] { trim, club, black, PixelHead.White }.First(c => c is var x && PixelKit.Contrast(x, behind) >= 1.8);
        if (shirt && PixelKit.Contrast(tie, white) < 1.8) tie = black;
        uint legs = l.Wear == Hardwood.Core.Jobs.CoachWear.Suit ? Shade(coat, 0.86) : l.Wear == Hardwood.Core.Jobs.CoachWear.Polo ? Hex("#B8A488") : black;
        return (l.Person(), new PixelKit(coat, tie, black, Suit: true, Shorts: legs) { Wear = l.Wear });
    }
    /// <summary>The athletic trainers (home, away), when one is on his feet helping a man off; their chairs are empty then.</summary>
    public PixelMan[] Trainers { get; } = new PixelMan[2];
    public bool[] TrainerOut { get; } = new bool[2];
    /// <summary>Visual run V10: a coach out on the floor with his team, for the trophy.</summary>
    public bool[] CoachOut { get; } = new bool[2];
    public PixelMan CoachOf(int side) => _coach[side];
    public static int TrainerSeat(bool home) => SeatX(home, 10);

    private static readonly uint Metal = Hex("#8389AE"), Steel = Hex("#5B6184"), Red = Hex("#FF5A48"), CoolerO = Hex("#E8752A"), CoolerD = Hex("#A84A18"), Navy = Hex("#1F2A44"), Case = Hex("#4B5170"), CaseL = Hex("#6E7596"), Glass = Hex("#9FD8FF"), Screen = Hex("#CDEBFF"), Typing = Hex("#5B7C9A"), Tray = Hex("#C9A06A"), Pop = Hex("#D8323E"), Corn = Hex("#FFE9A8"), BoardDark = Hex("#0D0B16"), Amber = Hex("#FFD35C"), BoardRim = Hex("#54597F");
    private readonly PixelCanvas _board = new(PixelArena.CourtW, BoardDeep); private string _boardKey = ""; private readonly string[] _panels; private readonly Team?[] _about;

    public PixelSideline(PixelArena arena)
    {
        _hall = arena.Hall; var h = _h = arena.House; var n = h.Night; _panels = (n?.Board is { Count: > 0 } said ? said : new[] { h.Table }).Select(PixelFont.Plain).ToArray(); _about = (n?.Board is { Count: > 0 } board ? board : new[] { "" }).Select(b => n?.BoardClubs.GetValueOrDefault(b)).ToArray(); int seed = h.Seed; uint black = Hex("#24202E");
        uint home = n != null ? Hex(n.HomeColour) : h.Crowd, homeTrim = n != null ? Hex(n.HomeTrim) : h.Trim, away = n != null ? Hex(n.AwayColour) : h.AwayFans ?? PixelHead.White, awayTrim = n != null ? Hex(n.AwayTrim) : black;
        // The coaches: a dark suit, or a pullover in the club's colour. Real or not, the look is only a steady guess.
        uint[] suits = { Hex("#2A2E3E"), Hex("#1F2A44"), Hex("#3C3F4A"), Hex("#4A3B36") };
        for (int side = 0; side < 2; side++)
        {
            int id = Hash(side == 0 ? n?.HomeCoach is { Length: > 0 } a ? a : $"{seed}|home" : n?.AwayCoach is { Length: > 0 } b ? b : $"{seed}|away"); uint club = side == 0 ? home : away, trim = side == 0 ? homeTrim : awayTrim;
            bool pullover = id % 5 < 2 && Luma(club) < 0.6; uint coat = pullover ? club : suits[id / 5 % suits.Length];
            _coach[side] = new PixelMan(Person(id, 41 + id % 24, 183 + id % 9, 86 + id % 14), new PixelKit(coat, pullover ? PixelHead.White : trim == PixelHead.White ? club : trim, black, Suit: true, Shorts: black), -1);
            if ((side == 0 ? n?.HomeCoachLook : n?.AwayCoachLook) is { } mine) { var (look, kit) = Chosen(mine, club, trim); _coach[side] = new PixelMan(look, kit, -1); }
            _coach[side].Pin = PixelWear.Pin(n?.Theme, _coach[side].Kit.Shirt);
            // Two assistants by the table, the athletic trainer at the far end with a towel over his shoulders.
            for (int i = 0; i < 3; i++)
            {
                int who = Hash($"{id}|staff{i}"), seat = i < 2 ? i : 10; bool woman = who % 4 == 0;
                if (i == 2) Trainers[side] = new PixelMan(Person(who, 30 + who % 25, woman: woman), new PixelKit(PixelHead.White, club, black, Suit: true, Shorts: black) { Wear = Hardwood.Core.Jobs.CoachWear.Polo }, -1);
                _staff.Add(new PixelFan(SeatX(side == 0, seat), BenchY, Person(who, 30 + who % 25, woman: woman), new PixelKit(i == 2 ? PixelHead.White : i == 0 ? coat : club, i == 2 ? club : trim, black, Suit: true), -1, Shade(club), who) { Gear = i == 2 ? FanGear.Towel : who % 3 == 0 ? FanGear.Glasses : FanGear.None });
            }
        }
        // The television: two commentators at the far left corner, a camera on its stand at the far right, one on a shoulder this side.
        for (int i = 0; i < 2; i++) _desk.Add(new PixelFan(PixelArena.X0 - 44 + i * 24, BenchY - 2, Person(Hash($"{seed}|voice{i}"), 38 + i * 13), new PixelKit(suits[i], h.Paint, black, Suit: true), -1, black, i) { Gear = FanGear.Headset, Works = true });
        for (int i = 0; i < 2; i++) _camera[i] = new PixelMan(Person(Hash($"{seed}|camera{i}"), 34), new PixelKit(black, Hex("#5B6184"), black, Suit: true, Shorts: Hex("#3A4256")), -1);
        _seller = new PixelMan(Person(Hash($"{seed}|popcorn"), 27, 176, 74), new PixelKit(Hex("#D8323E"), PixelHead.White, black, Suit: true, Shorts: Hex("#ECE9E2")), -1);
        // The writers at their table, from behind.
        int writers = n?.Press ?? 6;
        for (int i = 0; i < writers; i++) { int who = Hash($"{seed}|press{i}"); _press.Add(new PixelFan(WriterX(i, writers), NearY + 6, 0, Seat.Away, 1, 0.9, true, new[] { Hex("#3E4660"), Hex("#ECE9E2"), Hex("#7A3040"), Hex("#4A6A58"), Hex("#C9B48A") }[who % 5], black, Hex("#343A63"), who % 99_000) { Works = true }); }
        // Eight cheerleaders, four each side of the table: both schools' on a neutral floor.
        for (int i = 0; i < 8; i++)
        {
            bool ours = i >= 4 || n is not { Split: true, Students: true };
            Cheer.Add(new PixelCheer(i < 4 ? 238 + i * 25 : PixelArena.W - 238 - (7 - i) * 25, NearY, ours ? home : away, ours ? homeTrim : awayTrim, (seed + i * 137) % 90_000)); _cheerHome.Add(ours);
        }
        if (n?.Mascot is { } kind) Mascots.Add(new PixelMascot(kind, PixelArena.W - 238 - 114, NearY + 1, home, homeTrim, n.HomeCode, n.HomeArt, n.Theme.Hats > 0));
        if (n?.AwayMascot is { } theirs) Mascots.Add(new PixelMascot(theirs, 238 + 114, NearY + 1, away, awayTrim, n.AwayCode, n.AwayArt, n.Theme.Hats > 0));
    }

    public static int SeatX(bool home, int seat) => home ? TableLeft + TableWide + SeatFrom + seat * SeatWide : TableLeft - SeatFrom - seat * SeatWide;
    private static int WriterX(int i, int of) => PixelArena.W / 2 + R((i - (of - 1) / 2.0) * 24);

    // ---- behind the floor
    /// <summary>The board, the desks and the staff on their seats: drawn before the players.</summary>
    public void Far(PixelCanvas c, ChoreoFrame f, double[] joy, double[] gloom, string shout, double clock)
    {
        Seller(c, clock); if (f.Script is { Input.Events: { Count: > 0 } on }) _periodsDone = on[0].Period - (f.Script.HornAt is { } horn && f.Time >= horn ? 0 : 1); Board(c, shout, clock);
        for (int i = 0; i < _staff.Count; i++) { int side = i < 3 ? 0 : 1; if (i % 3 == 2 && TrainerOut[side]) { PixelFan.Chair(c, _staff[i].X, _staff[i].Y, Navy); continue; } _staff[i].Draw(c, 0, 0, joy[side] * 0.8, gloom[side] * 0.6, clock); }
        // Water at the end of each bench.
        foreach (int x in new[] { PixelArena.X0 + 6, PixelArena.X0 + PixelArena.CourtW - 6 }) { int y = BenchY; c.Rect(x - 5, y - 14, 11, 15, PixelHead.Ink); c.Rect(x - 4, y - 12, 9, 12, CoolerO); c.Rect(x - 4, y - 13, 9, 2, PixelHead.White); c.Rect(x + 2, y - 10, 2, 10, CoolerD); c.Rect(x - 1, y - 4, 2, 2, PixelHead.White); }
        // The commentators' desk.
        foreach (var d in _desk) d.Draw(c, 0, 0, 0, 0, clock);
        int l = PixelArena.X0 - 60, w = 56, top = BenchY - 13; c.Rect(l, top, w, 15, PixelHead.Ink); c.Rect(l + 1, top + 1, w - 2, 3, Metal); c.Rect(l + 1, top + 4, w - 2, 10, Navy); PixelFont.Draw(c, "ON AIR", l + w / 2 - PixelFont.Width("ON AIR") / 2, top + 6, Red);
        foreach (int m in new[] { l + 14, l + 38 }) { c.Rect(m, top - 3, 1, 4, PixelHead.Ink); c.Set(m, top - 4, Steel); }
        // The camera at the far right looks along the floor.
        int cx = PixelArena.X0 + PixelArena.CourtW + 30; _camera[0].Draw(c, cx + 11, BenchY - 1, new Pose(Act.Idle, 0, 0, 0, 0, -1, 0), clock, 0.9); Lens(c, cx, BenchY - 22, -1); foreach (int k in new[] { -5, 0, 5 }) c.Line(cx, BenchY - 15, cx + k, BenchY, Steel);
    }

    private static void Lens(PixelCanvas c, int x, int y, int dir) { c.Rect(x - 7, y - 1, 14, 9, PixelHead.Ink); c.Rect(x - 6, y, 12, 7, Case); c.Rect(x - 6, y, 12, 2, CaseL); c.Rect(dir < 0 ? x - 11 : x + 7, y + 1, 4, 6, PixelHead.Ink); c.Rect(dir < 0 ? x - 11 : x + 9, y + 2, 2, 4, Glass); c.Set(x + 3 * -dir, y + 3, Red); }

    /// <summary>The two coaches, on their feet between their bench and the table: arms folded, waving a play in, or up for a basket.</summary>
    public void Coaches(PixelCanvas c, ChoreoFrame f, double[] joy, double[] gloom, double clock)
    {
        for (int side = 0; side < 2; side++)
        {
            if (CoachOut[side]) continue;
            bool attack = side == 0 == f.HomeOffense; double phase = clock * 0.35 + side * 2.1, pace = Math.Sin(phase); int x = side == 0 ? TableLeft + TableWide + 14 : TableLeft - 14;
            var act = joy[side] > 0.7 ? Act.Cheer : attack && f.Time is > 0.6 and < 2.4 && f.Script != null ? Act.Signal : gloom[side] > 0.3 || Math.Sin(clock * 0.23 + side) > -0.2 ? Act.Screen : Act.Idle;
            CoachActs[side] = act; bool walks = act == Act.Idle && Math.Abs(Math.Cos(phase)) > 0.5; double look = Math.Clamp((PixelArena.Sx(f.Ball.X) - x) / 160, -0.6, 0.6);
            _coach[side].Draw(c, x + pace * 5, BenchY + 5, new Pose(act, 0, 0, pace * 5 * 0.4, walks ? 0.3 : 0, look, 1), clock, 0.98);
        }
    }

    // ---- this side of the floor
    /// <summary>The cheerleaders, the mascot, the writers and the camera on a shoulder: drawn over the floor's near edge, before the near stands.</summary>
    public void Near(PixelCanvas c, ChoreoFrame f, double[] joy, bool stopped, double clock)
    {
        int n = _press.Count, l = WriterX(0, n) - 18, w = WriterX(n - 1, n) + 14 - l, y = NearY - 22;
        c.Rect(l, y, w, 13, PixelHead.Ink); c.Rect(l + 1, y + 1, w - 2, 4, Metal); c.Rect(l + 1, y + 5, w - 2, 7, Shade(_h.Paint, 0.7));
        for (int i = 0; i < n; i++) { int x = WriterX(i, n) - 15; c.Rect(x - 1, y - 4, 8, 7, PixelHead.Ink); c.Rect(x, y - 3, 6, 5, Screen); int typed = (int)(clock * 3 + i * 5) % 4; c.Rect(x + 1, y - 2, 1 + typed, 1, Typing); c.Rect(x + 1, y, 3, 1, Typing); }
        foreach (var p in _press) p.Draw(c, 0, 0, 0, 0, clock);
        for (int i = 0; i < Cheer.Count; i++) Cheer[i].Draw(c, joy[_cheerHome[i] ? 0 : 1], stopped, clock);
        for (int i = 0; i < Mascots.Count; i++) Mascots[i].Draw(c, joy[i], stopped, clock);
        int cam = Mascots.Count > 1 ? 203 : 238 + 112; double turn = Math.Clamp((PixelArena.Sx(f.Ball.X) - cam) / 200, -1, 1); int dir = turn < 0 ? -1 : 1;
        _camera[1].Draw(c, cam, NearY, new Pose(Act.Idle, 0, 0, 0, 0, dir, 0), clock, 0.95); Lens(c, cam + dir * 5, NearY - 23, dir);
    }

    // ---- the stands
    /// <summary>He climbs one stairway and comes down it again.</summary>
    private void Seller(PixelCanvas c, double clock)
    {
        double top = Math.Min(50, _hall.FarRows * 20 - 10), u = clock * 2.4 % (2 * top), y = PixelArena.FarFirst - (u < top ? u : 2 * top - u); int x = PixelArena.FarAisles[1] + 16; bool up = u < top;
        _seller.Draw(c, x, y, new Pose(Act.Idle, 0, 0, clock * 2, 0.35, 0, up ? -1 : 1), clock, 0.8);
        if (up) return; int t = R(y) - 13; c.Rect(x - 8, t, 16, 6, PixelHead.Ink); c.Rect(x - 7, t + 1, 14, 4, Tray); for (int i = 0; i < 4; i++) { c.Rect(x - 6 + i * 3, t - 3, 2, 4, i % 2 == 0 ? Pop : PixelHead.White); c.Rect(x - 6 + i * 3, t - 4, 2, 1, Corn); }
    }

    /// <summary>The one board, no wider than the floor: four panels that change together, or one word for a dunk or a three. A page is painted once and copied.</summary>
    private void Board(PixelCanvas c, string shout, double clock)
    {
        int l = PixelArena.X0, w = PixelArena.CourtW, y = BoardY, wide = w / Panels, page = (int)Math.Floor(clock / BoardHold); string key = shout.Length > 0 ? shout : $"{page}";
        if (key != _boardKey) { _boardKey = key; PaintBoard(shout, page); }
        c.Rect(l - 2, y - 2, w + 4, BoardDeep + 4, BoardRim); c.Rect(l - 1, y - 1, w + 2, BoardDeep + 2, PixelHead.Ink); c.Blit(_board, l, y);
        // New panels come on from the left in a quarter of a second.
        double fresh = clock - page * BoardHold;
        if (shout.Length == 0 && fresh < 0.25 && page > 0) { int from = R(fresh / 0.25 * wide); for (int p = 0; p < Panels; p++) c.Rect(l + p * wide + from, y, wide - from, BoardDeep, BoardDark); }
    }

    private void PaintBoard(string shout, int page)
    {
        var c = _board; int w = c.W, wide = w / Panels, all = page; if (Scores?.After(_periodsDone).Games.Count > 0) page -= page / ScoresEvery; page = Own(page); uint paint = _h.Paint, ink = PixelKit.InkOn(paint);
        if (shout.Length > 0)
        {
            c.Rect(0, 0, w, BoardDeep, paint); int step = PixelFont.Width(shout, true) + 26; for (int i = 0; i < Panels; i++) BoardSays[i] = shout;
            for (int x = w % step / 2 + 8; x + step - 26 < w; x += step) PixelFont.Draw(c, shout, x, 3, ink, true);
        }
        else if (PaintNations(all) || PaintScores(all)) { }
        else for (int p = 0; p < Panels; p++)
        {
            string s = _panels[(page * Panels + p) % _panels.Length]; BoardSays[p] = s; bool club = (p + page) % 2 == 0; int x = p * wide;
            // Visual run V5: a panel about a club begins with its emblem in its colours.
            var about = _about[(page * Panels + p) % _panels.Length]; int chip = about != null ? BoardDeep + 4 : 0; bool big = PixelFont.Width(s, true) <= wide - 8 - chip;
            c.Rect(x, 0, wide, BoardDeep, club ? paint : BoardDark); if (about != null) PixelIcon.Chip(c, about, x + 1, 0, BoardDeep); PixelFont.Draw(c, s, x + chip + (wide - chip - PixelFont.Width(s, big)) / 2, big ? 3 : 4, club ? ink : Amber, big); c.Rect(x, 0, 1, BoardDeep, PixelHead.Ink);
        }
        for (int j = 1; j < BoardDeep; j += 2) for (int x = 0; x < w; x++) c.Dim(x, j, 0.93);
    }
}
