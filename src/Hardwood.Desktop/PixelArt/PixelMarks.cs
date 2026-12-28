using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Controls;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V6 (`claude/danny-pixel-match-view-dec25.md`, PV4): what the disc view draws over the play, in pixels: names, tiredness, trails, matchups, passing lanes, shots, flashes and the play call. The rules (when a man
/// is tired, a lane shut, a run a sprint) are <see cref="MatchCourt"/>'s own, so the two pictures agree on what is so. (A name has two places here, not four, and with little room more of them wait.) The lines and dots lie on the floor, under everybody.
/// </summary>
public sealed class PixelMarks
{
    public const int BarWide = 17;
    private static readonly uint Tired = Hex("#FF9430"), Worn = Hex("#FF4B3E"), Fresh = Hex("#5FD08A"), Shut = Hex("#FF7B72"), Track = Hex("#3A3850"), Gold = Hex("#F3D892"), Quiet = Hex("#AAB3C2");

    private readonly PixelKit _home, _away; private readonly uint _homeInk, _awayInk, _homeShot, _awayShot;
    public PixelMarks(PixelHouse h, PixelKit home, PixelKit away)
    {
        (_home, _away) = (home, away);
        // On the floor a side's lines take whichever of its colours shows on the wood; a shot's mark lies in a white edge.
        uint On(params uint[] c) { double S(uint x) => Math.Min(PixelKit.Contrast(x, h.Wood), h.Inner is { } i ? PixelKit.Contrast(x, i) : 99); foreach (uint x in c) if (S(x) >= 1.5) return x; return c.MaxBy(S); }
        uint InWhite(params uint[] c) { foreach (uint x in c) if (PixelKit.Contrast(x, PixelHead.White) >= 1.8) return x; return PixelHead.Ink; }
        (_homeInk, _awayInk) = (On(home.Shirt, home.Trim, PixelHead.White), On(away.Trim, away.Shirt, PixelHead.Ink));
        (_homeShot, _awayShot) = (InWhite(home.Shirt, home.Trim), InWhite(away.Trim, away.Shirt));
        if (Near(_homeShot, _awayShot)) _awayShot = Near(_homeShot, PixelHead.Ink) ? Hex("#8A8F9C") : PixelHead.Ink;   // two reds: theirs are dark
    }
    private static bool Near(uint a, uint b) => Math.Abs((int)(a >> 16 & 255) - (int)(b >> 16 & 255)) + Math.Abs((int)(a >> 8 & 255) - (int)(b >> 8 & 255)) + Math.Abs((int)(a & 255) - (int)(b & 255)) < 90;

    // ---- what the page asks for
    public CourtMarks Show { get; set; } = CourtMarks.Usual;
    public IReadOnlyDictionary<Player, double>? Energy { get; set; }
    public IReadOnlyList<CourtShot>? Shots { get; set; }
    /// <summary>The lettering for names and the call: the small or the tall alphabet, and how many pixels to each of its own.</summary>
    public (bool Big, int K) Letters { get; set; } = (false, 1);
    /// <summary>With the picture this small only the man with the ball is named, as on a small disc court.</summary>
    public bool HolderOnly { get; set; }
    private bool Has(CourtMarks m) => (Show & m) != 0;

    /// <summary>The smallest lettering that reads at a scale: capitals at least 7.6 of the page's own pixels tall.</summary>
    /// <param name="scale">Screen pixels to one of the picture's.</param><param name="unit">Screen pixels to one of the page's (the screen's scaling and the game's text size).</param>
    public static (bool Big, int K) LettersFor(double scale, double unit)
    {
        foreach (var x in new[] { (false, 1), (true, 1), (false, 2), (true, 2) }) if (PixelFont.Height(x.Item1, x.Item2) * scale >= 7.6 * unit) return x;
        return (true, 2);
    }

    // ---- what the last frame drew (tests read these)
    public int ShotsDrawn { get; private set; } public int MatchupsDrawn { get; private set; } public int LanesDrawn { get; private set; } public int LanesShut { get; private set; } public int TrailsDrawn { get; private set; }
    public string CallDrawn { get; private set; } = "";
    public List<(int Slot, double Energy)> Bars { get; } = new();
    public List<(int Slot, string Name, int X, int Y, int W, int H)> Names { get; } = new();

    // ---- on the floor, under everybody
    public void Floor(PixelCanvas c, ChoreoFrame f)
    {
        ShotsDrawn = MatchupsDrawn = LanesDrawn = LanesShut = TrailsDrawn = 0; CallDrawn = ""; Bars.Clear();
        if (Has(CourtMarks.Shots) && Shots is { } all) foreach (var x in all) { Shot(c, x); ShotsDrawn++; }
        Call(c, f);
        if (Has(CourtMarks.Matchups) && f.Script?.GuardsAt(f.Time) is { } g)
        {
            int off = f.HomeOffense ? 0 : 5, def = 5 - off;
            for (int i = 0; i < 5; i++) { Band(c, f.Players[def + i], f.Players[off + g[i]], 0, false, false); MatchupsDrawn++; }
        }
        if (Has(CourtMarks.Lanes)) Lanes(c, f);
        if (Has(CourtMarks.Trails)) for (int i = 0; i < Math.Min(10, f.Speeds.Length); i++) Trail(c, f, i);
        if (Has(CourtMarks.Flashes)) Flashes(c, f);
    }

    private void Shot(PixelCanvas c, CourtShot s)
    {
        int x = R(PixelArena.Sx(s.At.X)), y = R(PixelArena.Sy(s.At.Y)); uint col = s.Home ? _homeShot : _awayShot;
        if (s.Made) { c.Rect(x - 2, y - 3, 5, 7, PixelHead.White); c.Rect(x - 4, y - 1, 9, 3, PixelHead.White); c.Rect(x - 3, y - 2, 7, 5, PixelHead.White); c.Rect(x - 2, y - 2, 5, 5, col); c.Rect(x - 3, y - 1, 7, 3, col); return; }
        for (int pass = 0; pass < 2; pass++) for (int i = -3; i <= 3; i++) for (int m = -1; m <= 1; m += 2)
        {
            int X = x + i, Y = y + i * m * 2 / 3; if (pass == 0) c.Rect(X - 1, Y - 1, 4, 3, PixelHead.White); else c.Rect(X, Y, 2, 1, col);
        }
    }

    /// <summary>The line a pass would take to each teammate, by the disc view's own rule: white is open, red and broken has a man in it.</summary>
    private void Lanes(PixelCanvas c, ChoreoFrame f)
    {
        int off = f.HomeOffense ? 0 : 5;
        if (f.Holder < off || f.Holder >= off + 5 || f.Script is { } s && f.Time >= s.DefenceUntil) return;
        var theirs = new Spot[5]; Array.Copy(f.Players, 5 - off, theirs, 0, 5);
        for (int i = off; i < off + 5; i++)
        {
            if (i == f.Holder) continue;
            bool open = MatchCourt.LaneIsOpen(f.Players[f.Holder], f.Players[i], theirs);
            Band(c, f.Players[f.Holder], f.Players[i], open ? PixelHead.White : Shut, true, !open);
            LanesDrawn++; if (!open) LanesShut++;
        }
    }

    private readonly int[] _stamp = new int[PixelArena.W * PixelArena.H]; private int _mark;
    /// <summary>Darkens a pixel once for each line, and lightens it instead where the paint is already dark.</summary>
    private void Tint(PixelCanvas c, int x, int y, double k)
    {
        if ((uint)x >= (uint)c.W || (uint)y >= (uint)c.H || _stamp[y * c.W + x] == _mark) return;
        _stamp[y * c.W + x] = _mark; uint was = c.Px[y * c.W + x];
        c.Px[y * c.W + x] = Luma(was) < 0.2 ? Mix(was, PixelHead.White, 0.45) : Mix(was, PixelHead.Ink, k);
    }
    /// <summary>A line on the floor from one man to another: in a colour with dark edges, or only a tint.</summary>
    private void Band(PixelCanvas c, Spot from, Spot to, uint colour, bool edged, bool broken)
    {
        double x0 = PixelArena.Sx(from.X), y0 = PixelArena.Sy(from.Y), x1 = PixelArena.Sx(to.X), y1 = PixelArena.Sy(to.Y);
        int n = (int)Math.Ceiling(Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)))); _mark++;
        bool On(int i) => !broken || i % 11 < 6;
        for (int pass = edged ? 0 : 1; pass < 2; pass++)
            for (int i = 0; i <= n; i++)
            {
                if (!On(i)) continue;
                int x = R(x0 + (x1 - x0) * i / n), y = R(y0 + (y1 - y0) * i / n);
                if (pass == 0) { for (int j = -1; j <= 2; j++) for (int k = -1; k <= 2; k++) if (c.Get(x + k, y + j) is var was && Luma(was) >= 0.2) Tint(c, x + k, y + j, 0.55); }
                else if (edged) c.Rect(x, y, 2, 2, colour);
                else for (int j = 0; j < 2; j++) for (int k = 0; k < 2; k++) Tint(c, x + k, y + j, 0.5);
            }
    }

    /// <summary>Three streaks behind a man at a full run, along the way he came, thinning out to nothing.</summary>
    private void Trail(PixelCanvas c, ChoreoFrame f, int i)
    {
        int level = MatchCourt.TrailLevel(f.Speeds[i]); if (level == 0) return;
        var back = f.Before(i, MatchCourt.TrailTime); double x0 = PixelArena.Sx(f.Players[i].X), y0 = PixelArena.Sy(f.Players[i].Y), dx = PixelArena.Sx(back.X) - x0, dy = PixelArena.Sy(back.Y) - y0, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 7) return;
        double ux = dx / len, uy = dy / len; uint col = i < 5 ? _homeInk : _awayInk; int reach = (int)(12 + len * level / 8.0);
        foreach (int side in new[] { -4, 0, 4 })
            for (int d = 6; d < reach - Math.Abs(side); d++)
            {
                int x = R(x0 + ux * d - uy * side), y = R(y0 + uy * d + ux * side * 0.75); double u = d / (double)reach;
                if (u > 0.45 && (x + y & 1) != 0 || u > 0.75 && (x & 1) != 0) continue;
                c.Set(x, y, col); if (u < 0.45) c.Set(x, y + 1, col);
            }
        TrailsDrawn++;
    }

    /// <summary>A ring in his side's colour as a shot leaves his hands; a white burst at a block or a steal.</summary>
    private void Flashes(PixelCanvas c, ChoreoFrame f)
    {
        if (f.Shot is { } shot && f.ShotAge < Choreography.ShotFlash) { double u = f.ShotAge / Choreography.ShotFlash; Oval(c, f.ShotAt, 12 + u * 15, u, shot.Home ? _homeInk : _awayInk); }
        if (f.Stop == null || f.StopAge >= Choreography.ShotFlash) return;
        double v = f.StopAge / Choreography.ShotFlash, x = PixelArena.Sx(f.StopAt.X), y = PixelArena.Sy(f.StopAt.Y); Oval(c, f.StopAt, 13 + v * 16, v, PixelHead.White);
        for (int i = 0; i < 10; i++)
        {
            double a = i * Math.PI / 5 + 0.2, p = 18 + v * 17, q = p + 8 * (1 - v * 0.5);
            for (int pass = 0; pass < 2; pass++) for (double d = p; d <= q; d += 0.5) { int X = R(x + Math.Cos(a) * d), Y = R(y + Math.Sin(a) * d * 0.6); if (pass == 0) c.Rect(X - 1, Y - 1, 4, 4, PixelHead.Ink); else c.Rect(X, Y, 2, 2, PixelHead.White); }
        }
    }
    private static void Oval(PixelCanvas c, Spot at, double r, double age, uint col)
    {
        double x = PixelArena.Sx(at.X), y = PixelArena.Sy(at.Y);
        for (int pass = 0; pass < 2; pass++) for (double a = 0; a < Math.PI * 2; a += 0.5 / r)
        {
            int X = R(x + Math.Cos(a) * r), Y = R(y + Math.Sin(a) * r * 0.55); if (age > 0.5 && (X + Y & 1) != 0) continue;   // it thins out as it goes
            if (pass == 0) c.Set(X, Y + 2, PixelHead.Ink); else c.Rect(X, Y, 1, 2, col);
        }
    }

    /// <summary>A side's first colour that shows on the dark tag.</summary>
    private static uint Stripe(uint a, uint b) => PixelKit.Contrast(a, PixelHead.Ink) >= 1.5 ? a : PixelKit.Contrast(b, PixelHead.Ink) >= 1.5 ? b : PixelHead.White;

    /// <summary>The play the offence called, on the floor where the disc view has it: in the attacking half by the far sideline.</summary>
    private void Call(PixelCanvas c, ChoreoFrame f)
    {
        if (string.IsNullOrEmpty(f.Call)) return;
        var at = MatchCourt.CallAt(f.HomeOffense); string call = PixelFont.Plain(f.Call); var (tall, small) = Letters; int k = tall || small == 1 ? small : 2, high = PixelFont.Height(true, k) + 6 * k;
        int label = PixelFont.Width("PLAY", tall, small), w = 3 * k + 4 * k + label + 5 * k + PixelFont.Width(call, true, k) + 4 * k, x = R(PixelArena.Sx(at.X)) - w / 2, y = R(PixelArena.Sy(at.Y)) - high / 2;
        c.Rect(x, y, w, high, PixelHead.Ink); c.Rect(x, y, 3 * k, high, f.HomeOffense ? Stripe(_home.Shirt, _home.Trim) : Stripe(_away.Trim, _away.Shirt));
        PixelFont.Draw(c, "PLAY", x + 7 * k, y + (high - PixelFont.Height(tall, small)) / 2, Quiet, tall, small);
        PixelFont.Draw(c, call, x + 12 * k + label, y + 3 * k, PixelHead.White, true, k); CallDrawn = f.Call;
    }

    // ---- with each man
    /// <summary>How tired one of yours is, at his feet: a bar that empties, green, then amber, then red, at the same marks as the discs' rims and the players' panel. Nothing while he is fresh.</summary>
    public void Bar(PixelCanvas c, ChoreoFrame f, int i, double x, double y)
    {
        if (!Has(CourtMarks.Tired) || Energy == null || !Energy.TryGetValue(f.Who[i], out double e) || e >= MatchCourt.FullRim) return;
        int X = R(x) - BarWide / 2, Y = R(y) + BarDown, full = Math.Clamp(R((BarWide - 2) * e), 1, BarWide - 2); uint col = e < MatchCourt.WornBelow ? Worn : e < MatchCourt.TiredBelow ? Tired : Fresh;
        c.Rect(X, Y, BarWide, 5, PixelHead.Ink); c.Rect(X + 1, Y + 1, BarWide - 2, 3, Track); c.Rect(X + 1, Y + 1, full, 3, col); c.Rect(X + 1, Y + 1, full, 1, Lit(col, 0.4)); Bars.Add((i, e));
    }
    private const int BarDown = 7;

    // ---- the names, over everything
    private sealed class Place { public int Slot; public bool Shown = true; public double Since = double.NaN; }
    private readonly Dictionary<Player, Place> _places = new(); private readonly Dictionary<Player, string> _said = new(); private Player[] _five = Array.Empty<Player>();
    private readonly int[] _order = new int[10]; private ((bool, int), bool, bool) _asked;

    /// <summary>A surname by each man: the one with the ball on a plate and always, then the attack, then the defence. A name is under his feet or over his head and keeps its place while it is free (beside him, it read as another man's); none covers another
    /// name or another man's head and shirt, so one with no room waits, and comes back when its place has been free a moment.</summary>
    /// <param name="men">Each man's feet, how far he is off the floor and how tall he is drawn (art pixels).</param>
    /// <param name="now">Seconds as they pass for the one watching.</param><param name="skipped">The play was stepped, skipped, or is a new trip's: every name with room shows at once.</param>
    public void Label(PixelCanvas c, ChoreoFrame f, (double X, double Y, double Air, int Tall)[] men, double now, bool skipped)
    {
        Names.Clear(); var asked = (Letters, HolderOnly, Has(CourtMarks.Names)); if (asked != _asked) { _asked = asked; _places.Clear(); }   // (another camera: every name finds its place afresh, at once, as a paused game's clock stands still)
        if (!Has(CourtMarks.Names)) return;
        if (!_five.AsSpan().SequenceEqual(f.Who)) { _five = f.Who.ToArray(); _said.Clear(); foreach (var p in _five) _said[p] = PixelFont.Plain(Lineups.Label(p, _five)); }
        var (big, k) = Letters; int high = PixelFont.Height(big, k) + 4, n = 0;
        if (f.Holder is >= 0 and < 10) _order[n++] = f.Holder;
        foreach (bool attack in new[] { true, false }) for (int i = 0; i < 10; i++) if (i != f.Holder && i < 5 == f.HomeOffense == attack) _order[n++] = i;
        for (int at = 0; at < n; at++)
        {
            int i = _order[at]; bool holder = i == f.Holder; if (HolderOnly && !holder) continue;
            var who = f.Who[i]; string s = _said[who]; var m = men[i]; int w = PixelFont.Width(s, big, k) + 6; bool bar = false; foreach (var b in Bars) bar |= b.Slot == i;
            (int X, int Y) At(int slot) => (R(m.X) - w / 2, slot == 0 ? R(m.Y) + 7 + (bar ? 5 : 0) : R(m.Y - m.Air) - m.Tall - high - 1);
            if (!_places.TryGetValue(who, out var p)) _places[who] = p = new Place();
            bool Free(int slot)
            {
                var (x, y) = At(slot); int side = slot == p!.Slot && p.Shown ? 5 : 8, low = side == 5 ? 16 : 7;   // (the place it has is kept until it would cover a face)
                foreach (var o in Names) if (x < o.X + o.W && o.X < x + w && y < o.Y + o.H && o.Y < y + high) return false;
                for (int j = 0; j < 10; j++) if (j != i && x < men[j].X + side && men[j].X - side < x + w && y < men[j].Y - men[j].Air - low && men[j].Y - men[j].Air - men[j].Tall < y + high) return false;
                return true;
            }
            int slot = Free(p.Slot) ? p.Slot : Free(1 - p.Slot) ? 1 - p.Slot : -1;
            if (slot < 0)
            {
                (p.Shown, p.Since) = (false, double.NaN); if (!holder) continue;
                slot = 0;   // the man with the ball is always named
            }
            else if (!p.Shown && !holder && !skipped) { if (double.IsNaN(p.Since)) p.Since = now; if (now - p.Since < MatchCourt.NameReturn) continue; }
            (p.Slot, p.Shown, p.Since) = (slot, true, double.NaN);
            var (X, Y) = At(slot); Names.Add((i, s, X, Y, w, high));
            if (holder) { c.Rect(X, Y, w, high, PixelHead.Ink); c.Rect(X, Y + high - 1, w, 1, i < 5 ? Stripe(_home.Shirt, _home.Trim) : Stripe(_away.Trim, _away.Shirt)); PixelFont.Draw(c, s, X + 3, Y + 2, Gold, big, k); continue; }
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (dx != 0 || dy != 0) PixelFont.Draw(c, s, X + 3 + dx, Y + 2 + dy, PixelHead.Ink, big, k);
            PixelFont.Draw(c, s, X + 3, Y + 2, PixelHead.White, big, k);
        }
    }
    /// <summary>Whose name is at a point of the picture, or −1.</summary>
    public int NameAt(double x, double y) { foreach (var n in Names) if (x >= n.X && x < n.X + n.W && y >= n.Y && y < n.Y + n.H) return n.Slot; return -1; }
}
