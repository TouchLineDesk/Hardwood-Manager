using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V18: a career mark one of the home side's or the visitors' men has just passed: the number ("10,000"), what of ("CAREER POINTS") and who.</summary>
public sealed record PixelHonour(string Number, string Of, string Who, bool Home);

/// <summary>Visual run V18 (`claude/danny-pixel-100-ideas-dec28.md`, 92, 96, 97): the crowd's number on the boards, the wipe from one period to the next, and the cloth let down for a career mark.</summary>
public sealed partial class PixelMatch
{
    // ---- words on the boards
    private double _shoutFor = Shout; private bool _announced; private const double Shout = 2.2;
    /// <summary>How long the crowd's number and a man's mark stay on the boards, and how long the cloth hangs with the letting down and taking up (the watcher's seconds).</summary>
    public const double AnnounceFor = 5, HonourFor = 7, Unrolls = 0.7;
    private string _screen = "";
    /// <summary>A word over the whole board, and what the big screen shows of it (it has room for fewer letters).</summary>
    private void Say(string word, string? screen = null, double lasts = Shout) => (_shout, _screen, _shoutAt, _shoutFor) = (word, screen ?? word, RealClock, lasts);
    private string Shouted(bool screen) => RealClock - _shoutAt >= _shoutFor ? "" : screen ? _screen : _shout;
    /// <summary>The crowd's number or a man's mark is up: a three doesn't take its place.</summary>
    private bool Announcing => _shoutFor > Shout && RealClock - _shoutAt < _shoutFor;
    /// <summary>The crowd's number is given out once, at the first timeout of the second half, as in a real building.</summary>
    private void Announce(ChoreoFrame f)
    {
        if (_announced || Announcing || _arena.House.Night is not { Attendance: not null } n || _beats?.Huddled(f.Time) != true || f.Script is not { Input: { Events.Count: > 0 } i } || i.Events[0].Period <= i.Periods / 2) return;
        _announced = true; string line = PixelFont.Plain(n.CrowdLine); Say(line, n.SoldOut ? "SOLD OUT" : line[(line.LastIndexOf(' ') + 1)..], AnnounceFor);
    }

    // ---- a career mark
    private PixelHonour? _honour; private double _honourAt = -99; private PixelCanvas? _cloth;
    /// <summary>The mark to show; a new one begins at once and is over by itself.</summary>
    public PixelHonour? Honour
    {
        get => _honour;
        set
        {
            if (ReferenceEquals(_honour, value)) return; _honour = value; if (value == null) { if (TellsMark) _shoutAt = -99; _honourAt = -99; return; }
            _honourAt = RealClock; _cloth = MakeCloth(value); Say(PixelFont.Plain($"{value.Number} {value.Of}"), PixelFont.Plain(value.Number), HonourFor); _joy[0] = Math.Max(_joy[0], value.Home ? 1.15 : 0.4);
        }
    }
    /// <summary>The words on the boards now are the mark's.</summary>
    private bool TellsMark => _shoutAt == _honourAt;
    /// <summary>The same game drawn afresh (a skin tone or a logo has been read): what has been told isn't told again, and what is on goes on from where it was.</summary>
    public void TakeOver(PixelMatch old)
    {
        if (ReferenceEquals(_arena, old._arena)) (_toss, _tossed, _tossOf) = (old._toss, old._tossed, old._tossOf); _announced = old._announced; _honour = old._honour; _cloth = old._cloth; _honourAt = RealClock + old._honourAt - old.RealClock;
        (_shout, _screen, _shoutFor, _shoutAt) = (old._shout, old._screen, old._shoutFor, RealClock + old._shoutAt - old.RealClock);
    }
    /// <summary>How much of the cloth hangs, 0 to 1 (tests read it). For a man of the visitors' there is only the board: the house claps, but hangs nothing.</summary>
    public double ClothDown { get { double t = RealClock - _honourAt; return _honour is not { Home: true } || t >= HonourFor ? 0 : Math.Clamp(Math.Min(t, HonourFor - t) / Unrolls, 0, 1); } }
    private PixelCanvas MakeCloth(PixelHonour h)
    {
        uint cloth = Hex(_arena.House.Night?.HomeColour ?? "#1D3FA3"), trim = Hex(_arena.House.Night?.HomeTrim ?? "#F4F1EA"), ink = PixelKit.InkOn(cloth); string of = PixelFont.Plain(h.Of), who = PixelFont.Plain(h.Who), n = PixelFont.Plain(h.Number); bool big = PixelFont.Width(who, true) <= 150;
        int w = Math.Max(Math.Max(PixelFont.Width(n, true, 2), PixelFont.Width(of, true)), PixelFont.Width(who, big)) + 18; var c = new PixelCanvas(w, 48);
        c.Rect(0, 0, w, c.H, cloth); c.Frame(2, 2, w - 4, c.H - 4, trim); void Line(string s, int y, bool b, int k) => PixelFont.Draw(c, s, (w - PixelFont.Width(s, b, k)) / 2, y, ink, b, k);
        Line(n, 6, true, 2); Line(of, 23, true, 1); Line(who, big ? 34 : 35, big, 1); for (int y = 0; y < c.H; y++) for (int x = 0; x < w; x++) if (Math.Sin(x * 0.16 + y * 0.03) < -0.7) c.Dim(x, y, 0.9);
        return c;
    }
    /// <summary>It is let down over the far stand, right of the middle, held along the top by the people behind it.</summary>
    private void Cloth(PixelCanvas to)
    {
        double down = ClothDown; if (down <= 0 || _cloth is not { } c) return; int h = R(c.H * down), x0 = 690 - c.W / 2, y0 = PixelArena.FarFirst + 2 - c.H; to.Rect(x0 - 1, y0 - 1, c.W + 2, h + 2, PixelHead.Ink);
        for (int y = 0; y < h; y++) for (int x = 0; x < c.W; x++) to.Set(x0 + x, y0 + y + R(Math.Sin(RealClock * 2.4 + x * 0.06) * 0.6), c.Get(x, y));
        for (int x = 8, i = 0; x < c.W - 4; x += 18, i++) { to.Rect(x0 + x - 1, y0 - 3, 5, 5, PixelHead.Ink); to.Rect(x0 + x, y0 - 2, 3, 3, Hex(i % 3 == 0 ? "#8A5A3C" : i % 3 == 1 ? "#F0C09A" : "#C28655")); }
    }

    // ---- from one period to the next
    /// <summary>How long the wipe takes across the whole picture (the watcher's seconds), and the size of its blocks (art pixels).</summary>
    public const double WipeFor = 1.1; private const int Block = 12, Band = 9;
    private uint[]? _before; private double _wipeAt = -99; private int _period;
    /// <summary>The wipe is on now (tests read it).</summary>
    public bool Wiping => RealClock - _wipeAt < WipeFor && _before != null;
    /// <summary>A trip that opens a new period, straight after the last one's end was seen: the picture as it was is kept, to be wiped away. (A step, a skip or a view just opened has none.)</summary>
    private void Breaks(ChoreoFrame f)
    {
        if (f.Script is not { Input: { Events.Count: > 0 } now } s) return; int was = _period; _period = now.Events[0].Period;
        if (was == 0 || _period <= was || _beats?.Script is not { } last || now.Index != last.Input.Index + 1 || now.Seed != last.Input.Seed || _last < last.Length - 0.3 || f.Time > 0.5) return;
        _before ??= new uint[Frame.Px.Length]; Array.Copy(Frame.Px, _before, _before.Length); _wipeAt = RealClock;
    }
    /// <summary>A band in the home club's two colours goes across in blocks: behind it the new period, ahead of it the last picture of the old one.</summary>
    private void Wipe(PixelCanvas to)
    {
        if (!Wiping) return; const int across = PixelArena.W / Block + 1, down = PixelArena.H / Block + 1; double head = (RealClock - _wipeAt) / WipeFor * (across + Band + 6) - 2; uint one = Hex(_arena.House.Night?.HomeColour ?? "#1D3FA3"), two = Hex(_arena.House.Night?.HomeTrim ?? "#F4F1EA"), line = PixelKit.Contrast(two, PixelHead.White) >= 1.6 ? PixelHead.White : PixelHead.Ink;
        for (int by = 0; by < down; by++) for (int bx = 0; bx < across; bx++)
        {
            // How far behind the front this block is; the front is a stair with a ragged edge.
            double back = head - bx - (by % 8 < 4 ? by % 8 : 8 - by % 8) * 0.6 - (bx * 7 + by * 13) % 5 * 0.35; if (back >= Band) continue; int x0 = bx * Block, y0 = by * Block;
            if (back >= 0) to.Rect(x0, y0, Block, Block, back is >= 4 and < 5 ? line : back < 4 ? one : two);
            else for (int y = y0; y < Math.Min(to.H, y0 + Block); y++) { int n = Math.Min(Block, to.W - x0); if (n > 0) Array.Copy(_before!, y * to.W + x0, to.Px, y * to.W + x0, n); }
        }
    }
}
