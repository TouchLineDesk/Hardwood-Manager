using Hardwood.Core.College;
using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V8 (`claude/danny-pixel-match-view-dec25.md`, PV6): what the stands do together, on top of what each one does for a basket (<see cref="PixelFan"/>): everybody up for the last minute of a one-score game, the wave
/// in a rout, the end behind the basket waving at a free-throw shooter, phone lights, the away end singing, the students' banner, and the floor stormed after an upset. Each follows from the score, the clock and the fixture,
/// lasts a moment and moves no player. In ordinary play none of it is on.
/// </summary>
public sealed partial class PixelCrowd
{
    /// <summary>The clock (seconds left of the last period or overtime) and the margin at which both sides' people get up and stay up.</summary>
    public const double LastMinute = 60; public const int OneScore = 3;
    /// <summary>How far ahead the home side is for a wave, how long one lap takes, how many laps, and the least time between two waves (the watcher's seconds).</summary>
    public const int WaveLead = 18; public const double Lap = 6.5, Laps = 2, WaveEvery = 100, WaveWide = 0.13;
    /// <summary>The banner over the students' end: it unrolls, hangs and is taken up again within this long, in the first few trips only.</summary>
    public const double BannerUp = 1.6, BannerFor = 24, BannerDown = 1.2; public const int BannerTrips = 5;
    /// <summary>How long the visitors' people sing at the start.</summary>
    public const double SingFor = 8;
    /// <summary>The students on the floor: how fast they run (feet a second) and how many come at most.</summary>
    public const double StormSpeed = 22; public const int StormMost = 64;

    private readonly PixelArena _a; private readonly ArenaNight? _n; private readonly bool _split; private readonly double[] _round;
    private readonly double[] _stand = new double[2]; private double _sing, _lamps, _sway, _waveFrom = -999, _clock; private int _swayEnd; private bool _close;
    private readonly PixelCanvas? _banner; private double _bannerFrom = -1, _bannerTo; private double _stormed = -1;
    private readonly List<(PixelFan Seat, PixelFan Runs, PixelFan Stands, double X, double Y, double Wait)> _storm = new();
    private readonly List<PixelFan> _students;

    public PixelCrowd(PixelArena arena)
    {
        _a = arena; _n = arena.House.Night; _split = _n is { Split: true }; double cx = PixelArena.W / 2.0, cy = PixelArena.Y0 + PixelArena.CourtH / 2.0;
        // Where each sits on the way round the building, 0 to 1.
        _round = arena.Fans.Select(f => (Math.Atan2((f.Y - cy) * 1.8, f.X - cx) / (2 * Math.PI) + 1) % 1).ToArray();
        _students = arena.Fans.Where(f => f.Home && f.Standing && f.Dir > 0).ToList(); foreach (var f in _students) f.Gone = false;
        if (_n is { Students: true, Split: false, Banner.Length: > 0 }) _banner = MakeBanner(_n);
    }

    // ---- what the last frame showed (tests read it)
    /// <summary>The share of each side's people on their feet for the finish, 0 to 1.</summary>
    public IReadOnlyList<double> Up => _stand;
    public bool Waving => _clock - _waveFrom < Lap * Laps;
    /// <summary>The end waving at a shooter: −1 the left, 1 the right, 0 neither.</summary>
    public int SwayEnd => _sway > 0.5 ? _swayEnd : 0;
    public double Lamps => _lamps;
    public bool Singing => _sing > 0.5;
    /// <summary>How much of the banner hangs, 0 to 1.</summary>
    public double Hangs { get; private set; }
    /// <summary>Students on the floor.</summary>
    public int OnTheFloor => _stormed > 0 ? _storm.Count(s => _stormed > s.Wait) : 0;
    public int Lit { get; private set; }
    public int Swaying { get; private set; }
    /// <summary>People up for the wave.</summary>
    public int Risen { get; private set; }

    private static void Step(ref double v, bool on, double dt, double takes) => v = Math.Clamp(v + (on ? dt : -dt) / takes, 0, 1);

    /// <param name="real">The watcher's seconds since the last frame; <paramref name="clock"/> all of them so far.</param>
    /// <param name="since">Seconds of play since the game was decided in the picture; null before that.</param>
    /// <param name="skipped">The picture jumped over some play, or has just been opened: whatever is so now is so at once.</param>
    public void Follow(ChoreoFrame f, PixelBeats? beats, double? since, double[] joy, double real, double clock, bool skipped)
    {
        bool over = since != null; double took = skipped ? 9 : real; _clock = clock; int lead = f.HomeScore - f.AwayScore, index = f.Script?.Input.Index ?? 0;
        // The last minute. (A picture with no play in it, at a timeout, keeps what was so before it.)
        if (f.Script is { Input: { Events.Count: > 0 } input }) _close = !over && input.Events[0].Period >= input.Periods && f.Clock <= LastMinute && Math.Abs(lead) <= OneScore;
        bool stopped = beats?.Huddled(f.Time) == true, late = f.Script is { Input: { Events.Count: > 0 } i2 } && i2.Events[0].Period >= i2.Periods && f.Clock <= 120 && Math.Abs(lead) <= 2 * OneScore;
        // After the horn the winners' people stay up and the others sit down.
        for (int s = 0; s < 2; s++) Step(ref _stand[s], over ? s == 0 == lead > 0 && lead != 0 : _close, took, 0.9);
        if (over && lead != 0) joy[lead > 0 ? 0 : 1] = Math.Max(joy[lead > 0 ? 0 : 1], 0.5);

        // A wave starts from a home basket in a rout, so it never comes out of nothing.
        if (!_split && !over && !_close && lead >= WaveLead && joy[0] > 0.55 && clock - _waveFrom > WaveEvery) _waveFrom = clock;
        if (_close || over || lead < WaveLead / 2) _waveFrom = Math.Min(_waveFrom, clock - Lap * Laps);

        int who = over ? -1 : beats?.Shooter(f.Time) ?? -1; if (who >= 0) _swayEnd = who < 5 ? 1 : -1; Step(ref _sway, who >= 0, took, 0.35);

        bool away = _a.AwaySeats >= 12; Step(ref _sing, away && !over && (index <= 1 && clock < SingFor || stopped && lead <= -8), took, 0.6);
        // Phone lights: a stoppage with a close game on the line, a big night won, and the start of a black-out.
        var kind = _n?.Theme.Kind ?? NightKind.Regular; bool special = _n != null && (kind is not (NightKind.Regular or NightKind.Opener) || _n.Upset);
        Step(ref _lamps, over ? special && (lead > 0 || _split) : late && stopped || kind == NightKind.BlackOut && index <= 1 && clock < 7, took, 0.8);

        Unroll(index, clock, over, skipped);
        Keep(f, index, clock, lead, stopped, over, took); Sing(clock, stopped, over, took);
        Storm(lead > 0 && _n is { Upset: true, Students: true, Split: false } ? since : null);
    }

    /// <summary>The people of the far side and the ends, or of the near side.</summary>
    public void Draw(PixelCanvas to, bool near, double[] joy, double[] gloom, double clock)
    {
        if (!near) Lit = Swaying = Risen = Keeping = Singers = 0; var fans = _a.Fans; bool waving = Waving; double front = (clock - _waveFrom) / Lap;
        for (int i = 0; i < fans.Count; i++)
        {
            var fan = fans[i]; if (fan.Row >= PixelArena.NearRow != near) continue; if (fan.Works) { fan.Draw(to, 0, 0, 0, 0, clock); continue; } int side = fan.Home ? 0 : 1, lot = fan.Lot; FanMood? act = null; bool up = _stand[side] > 0.05 + lot * 0.009;
            // Up and down again as it goes by: an eighth of the building at a time. The visitors sit it out.
            if (waving && fan.Home) { double by = front - _round[i]; if (by >= 0 && by < Laps - 1 + 0.999 && by % 1 < WaveWide) { (act, up) = (by % 1 is > 0.02 and < WaveWide - 0.02 ? FanMood.Cheer : FanMood.Clap, true); Risen++; } }
            if (_sing > 0.1 + lot * 0.008 && !fan.Home && joy[1] < 0.4) (act, up) = (fan.Gear == FanGear.Scarf ? FanMood.Cheer : FanMood.Clap, true);
            if (_song > 0.1 + lot * 0.008 && Singer(fan)) { (act, up) = (Band(fan) || !OnBeat(clock) ? FanMood.Clap : FanMood.Cheer, true); Singers++; }   // (visual run V20)
            // The people behind his basket who want him to miss.
            if (_sway > 0.1 + lot * 0.008 && fan.Dir == -_swayEnd && fan.Row < 8 && fan.Home == _swayEnd < 0 && IsEnd(fan) && !Band(fan)) { (act, up) = (FanMood.Sway, true); Swaying++; }
            if (_kept > 0.1 + lot * 0.008 && Ours(fan)) { (act, up) = (_keeps == StudentTradition.Bounce && (clock * 2.2 + lot * 0.004) % 1 > 0.5 ? FanMood.Clap : FanMood.Cheer, true); Keeping++; }
            if (Away(fan)) continue; if (Catches(fan) is { } has) (act, up) = (has, true);   // (visual run V28)
            fan.Draw(to, 0, 0, joy[side], gloom[side], clock, up, act);
            if (_keeps == StudentTradition.Keys && _kept > 0.5 && lot < 70 && Ours(fan)) Jingle(to, fan, clock);
        }
        if (_lamps <= 0) return;
        // The house goes down a little for them; the floor doesn't.
        int far = PixelArena.FarFirst + 3, l = PixelArena.X0 - PixelArena.ApronX - 2, r = PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 2, end = PixelArena.Y0 + PixelArena.CourtH + PixelArena.ApronY + 28; bool deep = _lamps > 0.66;
        if (_lamps > 0.33) { if (near) Dusk(to, 0, end, PixelArena.W, PixelArena.H, deep); else { Dusk(to, 0, 0, PixelArena.W, far, deep); Dusk(to, 0, far + 12, l, end, deep); Dusk(to, r, far + 12, PixelArena.W, end, deep); } }
        for (int i = 0; i < fans.Count; i++)
        {
            var fan = fans[i]; if (fan.Row >= PixelArena.NearRow != near || fan.Gone || fan.Works || fan.Lot >= 45 || !fan.Home && !_split) continue; if (_lamps < 0.2 + fan.Lot * 0.015) continue;
            bool up = _stand[fan.Home ? 0 : 1] > 0.05 + fan.Lot * 0.009; int x = fan.X + (fan.Lot % 2 == 0 ? 7 : -8) + R(Math.Sin(clock * 1.3 + fan.Lot) * 2), y = fan.Y - PixelFan.Foot + 3 - (up ? 7 : 0); Lit++;
            to.Rect(x - 1, y, 4, 2, Glow); to.Rect(x, y - 1, 2, 4, Glow); to.Rect(x, y, 2, 2, 0xFFFFFFFF); to.Rect(x, y + 3, 2, 4, Sleeve);
        }
    }
    private static readonly uint Glow = Hex("#A9D4FF"), Sleeve = Hex("#3A3550");
    private static bool IsEnd(PixelFan f) => f.Row < PixelArena.NearRow && (f.X < PixelArena.X0 - PixelArena.ApronX || f.X > PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX) && f.Y > PixelArena.FarFirst + 20;
    private static bool Band(PixelFan f) => f.Gear is FanGear.Trumpet or FanGear.Trombone or FanGear.Tuba or FanGear.Drum or FanGear.BigDrum;

    /// <summary>A part of the picture at three quarters of its light, or under two thirds.</summary>
    private static void Dusk(PixelCanvas c, int x0, int y0, int x1, int y1, bool deep)
    {
        var px = c.Px; for (int y = y0; y < Math.Min(y1, c.H); y++) for (int i = y * c.W + x0, z = y * c.W + x1; i < z; i++) { uint p = px[i], half = p >> 1 & 0x7F7F7F; px[i] = 0xFF000000 | half + (deep ? p >> 3 & 0x1F1F1F : p >> 2 & 0x3F3F3F); }
    }

    // ---- the banner
    private const int BannerX = 117, BannerY = 118, BannerW = 42, BannerH = 218;
    private static PixelCanvas MakeBanner(ArenaNight n)
    {
        uint cloth = Hex(n.HomeColour), trim = Hex(n.HomeTrim), ink = PixelKit.InkOn(cloth); var c = new PixelCanvas(BannerW, BannerH); c.Rect(0, 0, BannerW, BannerH, cloth);
        for (int y = 0; y < BannerH; y++) for (int x = 0; x < BannerW; x++) if ((x + y) % 34 < 2) c.Set(x, y, Mix(cloth, ink, 0.1));
        c.Frame(2, 2, BannerW - 4, BannerH - 4, trim); c.Frame(3, 3, BannerW - 6, BannerH - 6, trim);
        if (n.HomeArt.Length > 0) { var (a, b) = PixelIcon.Inks(cloth, trim); PixelIcon.Draw(c, n.HomeArt, BannerW / 2 - 14, 8, 29, a, b); }
        // Lettered from the bottom up, as the baseline beside it is, from the foot: the page's own tab for the shouts lies across the middle.
        var lines = n.Banner.Split('|').Select(PixelFont.Plain).ToArray(); int room = BannerH - 50, k = lines.Length == 1 ? 3 : 2; while (k > 1 && lines.Max(l => PixelFont.Width(l, true, k)) > room) k--;
        int deep = PixelFont.Height(true, k), all = lines.Length * deep + (lines.Length - 1) * 5, x0 = (BannerW - all) / 2;
        for (int i = 0; i < lines.Length; i++) PixelFont.Draw(c, lines[i], x0 + i * (deep + 5), BannerH - 10, ink, true, k, -1);
        for (int y = 0; y < BannerH; y++) for (int x = 0; x < BannerW; x++) { double fold = Math.Sin(y * 0.11 + x * 0.05); if (fold < -0.6) c.Dim(x, y, 0.9); }
        return c;
    }
    private void Unroll(int index, double clock, bool over, bool skipped)
    {
        Hangs = 0; if (_banner == null || over || _bannerFrom < 0 && index > BannerTrips) return;
        // (At a high speed of play the trips are through first: then it is taken up from there.)
        if (_bannerFrom < 0) (_bannerFrom, _bannerTo) = (clock, clock + BannerFor); if (index > BannerTrips) _bannerTo = Math.Min(_bannerTo, clock + (skipped ? 0 : BannerDown)); double t = clock - _bannerFrom, left = _bannerTo - clock;
        Hangs = left <= 0 ? 0 : Math.Clamp(Math.Min(t / BannerUp, left / BannerDown), 0, 1);
    }
    /// <summary>Over the students' heads, let down from the top row with its roll at the foot, and their hands along its edges.</summary>
    public void Banner(PixelCanvas to, double clock)
    {
        if (_banner == null || Hangs <= 0.01) return;
        int h = R(BannerH * Hangs), sway = R(Math.Sin(clock * 1.7)); uint edge = Shade(Hex(_n!.HomeColour), 0.7);
        to.Rect(BannerX - 1, BannerY - 1, BannerW + 2, h + 2, PixelHead.Ink);
        for (int y = 0; y < h; y++) { int off = R(Math.Sin(clock * 2.2 + y * 0.07) * 0.8); for (int x = 0; x < BannerW; x++) to.Set(BannerX + x + off, BannerY + y, _banner.Get(x, y)); }
        if (Hangs < 1) { to.Rect(BannerX - 3, BannerY + h - 3, BannerW + 6, 7, PixelHead.Ink); to.Rect(BannerX - 2, BannerY + h - 2, BannerW + 4, 5, edge); to.Rect(BannerX - 2, BannerY + h - 2, BannerW + 4, 1, Lit2(edge)); }
        for (int y = 8, i = 0; y < h - 6; y += 15, i++) foreach (int x in new[] { BannerX - 2, BannerX + BannerW - 1 }) { uint hand = PixelTonesOf(i + x); int up = (i + sway) % 2 == 0 ? 0 : 1; to.Rect(x - 1, BannerY + y - 1 + up, 5, 6, PixelHead.Ink); to.Rect(x, BannerY + y + up, 3, 4, hand); }
    }
    private static uint Lit2(uint c) => PixelCanvas.Lit(c, 0.3);
    private static readonly uint[] Hands = { Hex("#F0C09A"), Hex("#8A5A3C"), Hex("#C28655"), Hex("#5E3C2A") }; private static uint PixelTonesOf(int i) => Hands[(i % 4 + 4) % 4];

    /// <summary>A beach ball goes about over their heads on a beach night, while play is stopped or hasn't got going.</summary>
    public void Ball(PixelCanvas to, bool stopped, double clock)
    {
        if (_n is not { Costume: StudentNight.Beach } || _students.Count < 12 || OnTheFloor > 0 || !(stopped || clock < 14)) return;
        double u = clock / 1.3; int k = (int)Math.Floor(u); u -= k; PixelFan At(int i) => _students[(int)((uint)(i * 7919 + 13) % (uint)_students.Count)];
        var (a, b) = (At(k), At(k + 1)); int x = R(a.X + (b.X - a.X) * u), y = R(a.Y + (b.Y - a.Y) * u - 42 - Math.Sin(Math.PI * u) * 26);
        to.Oval(x, y, 6.6, 6.6, PixelHead.Ink); uint[] wedge = { PixelHead.White, Hex("#FF5A48"), PixelHead.White, Hex("#3FA0F0"), PixelHead.White, Hex("#FFD35C") };
        for (int j = -5; j <= 5; j++) for (int i = -5; i <= 5; i++) if (i * i + j * j <= 30) to.Set(x + i, y + j, wedge[(int)((Math.Atan2(j, i) / Math.PI + 1 + clock * 0.7) * 3) % 6]);
    }

    // ---- the floor
    /// <summary>
    /// After the last horn of an upset the students run to the middle of the floor and jump about there. Where each one is follows from the seconds of play since the game was decided alone, so a game stepped to its end shows them there
    /// already. The ten walk off as they always do.
    /// </summary>
    private void Storm(double? since)
    {
        if (since is not { } now) { if (_stormed >= 0) foreach (var s in _storm) s.Seat.Gone = false; _stormed = -1; return; }
        _stormed = now;
        if (_storm.Count == 0)
        {
            var go = _students.OrderBy(s => s.Row).ThenBy(s => s.Lot).ThenBy(s => s.Y).Take(Math.Min(StormMost, 26 + R(40 * _n!.StudentSize))).ToList();
            for (int i = 0; i < go.Count; i++)
            {
                // Outwards from the club's mark; those from the back rows arrive last and stay nearest their own end.
                double r = 3.4 * Math.Sqrt(i * 0.8 + 0.6), at = i * 2.399963; double x = 46 + Math.Cos(at) * r * 1.15 - go[i].Row * 0.6, y = Math.Clamp(27 + Math.Sin(at) * r, 6, 48.5);
                _storm.Add((go[i], go[i].OnHisFeet(Seat.Side), go[i].OnHisFeet(i % 3 == 0 ? Seat.Away : Seat.Facing), PixelArena.Sx(x), PixelArena.Sy(y), 0.1 + go[i].Row * 0.1 + go[i].Lot * 0.004));
            }
        }
        foreach (var s in _storm) s.Seat.Gone = _stormed > s.Wait;
    }

    /// <summary>Everybody on the floor now, for the picture's order from far to near.</summary>
    public IEnumerable<(double Y, int What)> Runners()
    {
        for (int i = 0; i < _storm.Count && _stormed > 0; i++) if (_stormed > _storm[i].Wait) yield return (Place(i).Y, i);
    }
    /// <summary>Where one of them is (art pixels), how far he has run (feet) and whether he has got there.</summary>
    public (double X, double Y, double Run, bool There) Place(int i)
    {
        var s = _storm[i]; double dx = (s.X - s.Seat.X) / PixelArena.FootX, dy = (s.Y - s.Seat.Y) / PixelArena.FootY, far = Math.Sqrt(dx * dx + dy * dy), run = Math.Min(far, Math.Max(0, _stormed - s.Wait) * (StormSpeed + s.Seat.Lot * 0.03)), u = far < 1e-6 ? 1 : run / far;
        return (s.Seat.X + (s.X - s.Seat.X) * u, s.Seat.Y + (s.Y - s.Seat.Y) * u, run, u >= 1);
    }
    public void Runner(PixelCanvas to, int i, double clock)
    {
        var s = _storm[i]; var (x, y, run, there) = Place(i); int X = R(x), Y = R(y);
        for (int j = -1; j <= 1; j++) for (int k = -6; k <= 6; k++) to.Dim(X + k, Y + j, 0.7);
        if (!there) { s.Runs.DrawAt(to, X, Y, FanMood.Cheer, (int)(run / 2.6) % 2 == 0, (int)(run / 1.3) % 2 * 2, false); return; }
        double jump = Math.Abs(Math.Sin(clock * 6 + s.Seat.Lot)); s.Stands.DrawAt(to, X, Y, FanMood.Cheer, jump > 0.5, R(jump * 6), false);
    }
}
