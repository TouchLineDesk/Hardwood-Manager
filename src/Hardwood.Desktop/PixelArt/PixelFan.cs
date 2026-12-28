using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

public enum Seat { Facing, Away, Side }
public enum FanMood { Sit, Clap, Cheer, Groan, Slump }
/// <summary>Visual run V2: what somebody in the building holds or wears besides his shirt.</summary>
public enum FanGear { None, Foam, Scarf, Popcorn, Phone, Glasses, Towel, Headset, Trumpet, Trombone, Tuba, Drum, Rally, Ice }

/// <summary>
/// Visual run V1: somebody in the stands, in a chair: seen from the front along the far side, from the side behind the baskets, from the back along the near side. Each one is
/// drawn once for each mood and copied after that.
/// </summary>
public sealed class PixelFan
{
    public const int W = 26, H = 40, Foot = 38;
    private readonly PixelCanvas?[] _moods = new PixelCanvas?[10];
    private PlayerLook _look; private readonly uint _shirt, _trim, _seat; private readonly Seat _from; private readonly int _seed; private readonly bool _jersey, _cap; private bool _camera; private string? _number; private uint? _shorts;
    public int X { get; } public int Y { get; } public double Light { get; } public bool Home { get; } public int Row { get; }
    /// <summary>Which way he looks along the picture (a side seat): 1 right, −1 left.</summary>
    public int Dir { get; }
    private readonly double _own;
    // Visual run V2.
    public FanGear Gear { get; init; }
    /// <summary>On his feet, no chair (the students' end; a side view).</summary>
    public bool Standing { get; init; }
    /// <summary>Visual run V5: in a red winter hat.</summary>
    public bool Hat { get; init; }
    /// <summary>A stripe across his face in the club's colour; 0: none.</summary>
    public uint Paint { get; init; }
    /// <summary>Somebody at work (a writer, a commentator): no cheering, no cap.</summary>
    public bool Works { get; init; }

    /// <summary>A man of the squad on the bench, in his own look, kit and number; or a photographer on the baseline.</summary>
    public PixelFan(int x, int y, PlayerLook look, PixelKit kit, int number, uint seat, int seed) : this(x, y, 0, Seat.Facing, 1, 0.97, true, kit.Shirt, kit.Trim, seat, seed)
    { _look = look; _jersey = !kit.Suit; _cap = false; _number = number < 0 ? "" : number.ToString(System.Globalization.CultureInfo.InvariantCulture); _shorts = kit.Suit ? Hex("#24202E") : kit.Legs; }
    public PixelFan(int x, int y, int dir, uint seat, int seed) : this(x, y, 0, Seat.Side, dir, 0.92, true, Hex(seed % 2 == 0 ? "#3E4660" : "#7A3040"), Hex("#24202E"), seat, seed) { _camera = true; _cap = false; }

    public PixelFan(int x, int y, int row, Seat from, int dir, double light, bool home, uint shirt, uint trim, uint seat, int seed)
    {
        (X, Y, Row, _from, Dir, Light, Home, _shirt, _trim, _seat, _seed) = (x, y, row, from, dir, light, home, shirt, trim, seat, seed);
        _look = LookOf(seed, seed / 7 % 6 == 0 ? 44 + seed / 11 % 24 : 17 + seed / 7 % 26);
        _jersey = seed % 11 is 1 or 4 or 7; _cap = seed % 9 == 2;
        _own = seed % 628 / 100.0;
    }

    private static readonly Ethnicity[] Groups = { Ethnicity.African, Ethnicity.Caucasian, Ethnicity.African, Ethnicity.Caucasian, Ethnicity.SouthAmerican, Ethnicity.CentralEuropean, Ethnicity.SpanMed, Ethnicity.Asian, Ethnicity.MESA };
    private static PlayerLook LookOf(int seed, int age)
    {
        var l = PlayerLook.Of(7_000_000 + seed, Groups[seed % Groups.Length], age, 178, 80);
        // Women are in the stands too: long hair or a bun, and no beard.
        return seed % 5 is 0 or 3 ? l with { Beard = BeardCut.None, Cut = (seed / 5 % 4) switch { 0 => HairCut.Bun, 1 => HairCut.Curls, 2 when l.Tone > 4 => HairCut.Locs, _ => HairCut.Long } } : l;
    }
    /// <summary>Visual run V7: a sub's warm-up top in this colour, over his shirt; 0: none.</summary>
    public uint Jacket { get; init; }
    /// <summary>His side is well behind: he sits with his arms on his knees unless there is something to clap for.</summary>
    public bool Slump { get; set; }
    /// <summary>A student: 18 to 22.</summary>
    public bool Young { init { if (value) _look = LookOf(_seed, 18 + _seed / 7 % 5); } }

    /// <summary>What he does as his side is up (<paramref name="joy"/>) or down (<paramref name="gloom"/>), each fading from 1 to 0. Nobody moves in step.</summary>
    public FanMood MoodAt(double joy, double gloom, double clock)
    {
        if (Works) return FanMood.Sit;
        double late = _seed % 10 * 0.02;
        if (joy > 0.45 + late) return FanMood.Cheer;
        if (joy > 0.1 + late) return FanMood.Clap;
        return gloom > 0.5 + late ? FanMood.Groan : Slump ? FanMood.Slump : FanMood.Sit;
    }

    public void Draw(PixelCanvas to, int ox, int oy, double joy, double gloom, double clock)
    {
        var m = MoodAt(joy, gloom, clock);
        bool beat = Math.Sin(clock * (m == FanMood.Cheer ? 13 : 15) + _own) > 0;
        int k = (int)m * 2 + (beat ? 1 : 0);
        var s = _moods[k] ??= Make(m, beat);
        int up = m == FanMood.Cheer ? 2 + (beat ? 2 : 0) : Standing ? Math.Sin(clock * 5 + _own * 2) > 0.55 ? 1 : 0 : Math.Sin(clock * 0.9 + _own * 3) > 0.96 ? 1 : 0;
        to.Blit(s, X + ox - W / 2, Y + oy - Foot - up, flip: _from == Seat.Side && Dir < 0, dim: 1);
    }

    /// <summary>An empty chair on the bench, as a man leaves it.</summary>
    public static void Chair(PixelCanvas c, int x, int y, uint seat) { int top = y - Foot + 21, l = x - W / 2 + 6; c.Rect(l - 1, top, 16, 12, PixelHead.Ink); c.Rect(l, top + 1, 14, 10, seat); c.Frame(l, top + 1, 14, 10, Lit(seat, 0.18)); c.Rect(l + 1, top + 9, 12, 3, Shade(seat)); c.Rect(l + 1, top + 12, 1, 5, PixelHead.Ink); c.Rect(l + 12, top + 12, 1, 5, PixelHead.Ink); }

    private PixelCanvas Make(FanMood m, bool beat)
    {
        var c = new PixelCanvas(W, H);
        uint skin = PixelHead.SkinOf(_look), skinD = Shade(skin), sh = Jacket != 0 ? Jacket : _shirt, shD = Shade(sh), jean = _shorts ?? (_seed % 3 == 0 ? Hex("#3A4256") : _seed % 3 == 1 ? Hex("#2B3F6E") : Hex("#4A4552")), pale = Hex("#8E93AE");
        bool cheer = m == FanMood.Cheer;
        var head = PixelHead.Draw(_look, _from == Seat.Facing ? HeadView.Front : _from == Seat.Side ? HeadView.Side : HeadView.Back, _from == Seat.Facing ? (_number != null ? 0 : _seed % 7 == 0 ? 1 : _seed % 7 == 1 ? -1 : 0) : 0, false, cheer);
        const int mid = W / 2;
        if (Paint != 0) for (int y = PixelHead.Top + 6; y < PixelHead.Top + 8; y++) for (int x = _from == Seat.Side ? 9 : 3; x < (_from == Seat.Side ? 16 : 15); x++) if (head.Get(x, y) is var q && (q == skin || q == skinD || q == Lit(skin, 0.18))) head.Set(x, y, Paint);
        void Cap(int hx, int hy)
        {
            if (Hat) { PixelNight.Hat(c, hx + 9, hy + 6, 5, _from == Seat.Side); return; }
            if (!_cap || Works) return;
            c.Rect(hx + 4, hy + 6, 10, 1, _trim); c.Rect(hx + 3, hy + 7, 12, 3, _trim);
            if (_from != Seat.Away) c.Rect(hx + (_from == Seat.Side ? 10 : 3), hy + 10, _from == Seat.Side ? 7 : 12, 1, Shade(_trim));
        }
        if (_from == Seat.Facing)
        {
            int top = 21;
            c.Rect(mid - 7, top + 1, 14, 10, _seat); c.Frame(mid - 7, top + 1, 14, 10, Lit(_seat, 0.18));       // the chair's back
            c.Rect(mid - 5, top + 9, 10, 4, jean); c.Rect(mid - 5, top + 13, 3, 3, Shade(jean)); c.Rect(mid + 2, top + 13, 3, 3, Shade(jean)); c.Rect(mid - 5, top + 16, 4, 1, pale); c.Rect(mid + 1, top + 16, 4, 1, pale);
            c.Rect(mid - 5, top, 10, 9, sh); c.Rect(mid - 6, top + 1, 1, 5, sh); c.Rect(mid + 5, top + 1, 1, 5, shD); c.Rect(mid + 4, top + 1, 1, 8, shD);
            if (Jacket != 0) { c.Rect(mid, top, 1, 9, _trim); c.Rect(mid - 3, top, 7, 1, _trim); }
            else if (_jersey) { c.Rect(mid - 1, top, 3, 1, skinD); string n = _number ?? (_seed % 55).ToString(System.Globalization.CultureInfo.InvariantCulture); PixelFont.Draw(c, n, mid - PixelFont.Width(n) / 2, top + 2, Luma(sh) > 0.55 ? PixelHead.Ink : PixelHead.White); }
            else if (_seed % 4 == 1) c.Rect(mid - 5, top + 4, 10, 1, _trim);
            uint sleeve = _jersey && Jacket == 0 ? skin : sh; int low = m == FanMood.Slump ? 5 : 0;
            // Forward in his chair, his forearms on his knees and his head down.
            if (low > 0) { c.Rect(mid - 6, top + 1, 1, 3, 0); c.Rect(mid + 5, top + 1, 1, 3, 0); c.Rect(mid - 7, top + 4, 2, 5, sleeve); c.Rect(mid + 5, top + 4, 2, 5, sleeve); c.Rect(mid - 5, top + 8, 4, 2, skin); c.Rect(mid + 1, top + 8, 4, 2, skinD); c.Rect(mid - 1, top + 10, 2, 2, skinD); }
            else if (cheer) { int a = beat ? 0 : 2; c.Rect(mid - 9, 8 + a, 2, 15 - a, sleeve); c.Rect(mid + 7, 10 - a, 2, 13 + a, sleeve); c.Rect(mid - 9, 6 + a, 2, 3, skin); c.Rect(mid + 7, 8 - a, 2, 3, skin); }
            else if (m == FanMood.Clap) { c.Rect(mid - 7, top + 2, 2, 4, sleeve); c.Rect(mid + 5, top + 2, 2, 4, sleeve); int g = beat ? 0 : 2; c.Rect(mid - 4 - g, top + 5, 4, 2, skin); c.Rect(mid + g, top + 5, 4, 2, skinD); }
            else { c.Rect(mid - 7, top + 2, 2, 6, sleeve); c.Rect(mid + 5, top + 2, 2, 6, shD); c.Rect(mid - 6, top + 8, 4, 2, skin); c.Rect(mid + 2, top + 8, 4, 2, skinD); }
            c.Blit(head, mid - 9, top - 18 + low); Cap(mid - 9, top - 18 + low);
            if (m == FanMood.Groan) { c.Rect(mid - 8, top - 9, 3, 5, skin); c.Rect(mid + 5, top - 9, 3, 5, skin); }
        }
        else if (_from == Seat.Away)
        {
            int top = 23;
            if (cheer) { int a = beat ? 0 : 2; c.Rect(mid - 9, 10 + a, 2, 15 - a, sh); c.Rect(mid + 7, 12 - a, 2, 13 + a, shD); c.Rect(mid - 9, 8 + a, 2, 3, skin); c.Rect(mid + 7, 10 - a, 2, 3, skin); }
            c.Rect(mid - 6, top, 12, 6, sh); c.Rect(mid + 5, top + 1, 1, 5, shD); c.Rect(mid - 5, top, 10, 1, _seed % 4 == 1 ? _trim : sh);
            c.Blit(head, mid - 9, top - 18); Cap(mid - 9, top - 18);
            // The chair's back in front of him.
            c.Rect(mid - 7, top + 4, 14, 8, _seat); c.Frame(mid - 7, top + 4, 14, 8, Lit(_seat, 0.22)); c.Rect(mid - 5, top + 6, 10, 1, Lit(_seat, 0.08));
            c.Rect(mid - 6, top + 12, 1, 3, pale); c.Rect(mid + 5, top + 12, 1, 3, pale);
        }
        else
        {
            int top = Standing ? 18 : 22;
            if (Standing) { c.Rect(mid - 4, top + 9, 3, 9, Shade(jean)); c.Rect(mid, top + 9, 3, 9, jean); c.Rect(mid - 4, top + 18, 4, 1, pale); c.Rect(mid, top + 18, 5, 1, pale); }
            else { c.Rect(mid - 7, top - 1, 2, 11, _seat); c.Rect(mid - 7, top + 10, 11, 2, Lit(_seat, 0.15)); c.Rect(mid - 6, top + 12, 1, 4, pale); c.Rect(mid + 2, top + 12, 1, 4, pale); }
            c.Rect(mid - 4, top, 7, 9, sh); c.Rect(mid - 4, top + 1, 1, 8, shD);
            if (!Standing) { c.Rect(mid - 3, top + 7, 9, 3, jean); c.Rect(mid + 4, top + 10, 3, 5, Shade(jean)); c.Rect(mid + 4, top + 15, 5, 1, pale); }
            uint sleeve = _jersey ? skin : Lit(sh, 0.08);
            if (cheer) { int a = beat ? 0 : 2; c.Rect(mid + 4, 9 + a, 2, 15 - a, sleeve); c.Rect(mid + 4, 7 + a, 2, 3, skin); }
            else { c.Rect(mid - 1, top + 2, 2, 4, sleeve); c.Rect(mid, top + 5, 5 + (m == FanMood.Clap && beat ? 1 : 0), 2, skin); }
            c.Blit(head, mid - 9, top - 18); Cap(mid - 9, top - 18);
        }
        Hold(c, m, beat, mid, sh, skin);
        if (_camera) { c.Rect(mid + 5, 15, 7, 5, Hex("#4B5170")); c.Rect(mid + 12, 16, 2, 3, Hex("#9FD8FF")); c.Rect(mid + 6, 13, 4, 2, Hex("#363B58")); c.Rect(mid + 3, 19, 5, 2, skin); }
        c.Outline(Hex("#120F1A"));
        for (int i = 0; i < c.Px.Length; i++) if (c.Px[i] != 0) c.Px[i] = Mix(Mul(c.Px[i], Light), Hex("#141030"), 0.18);
        return c;
    }

    /// <summary>The scarf, the foam finger, the popcorn, the band's horns.</summary>
    private void Hold(PixelCanvas c, FanMood m, bool beat, int mid, uint sh, uint skin)
    {
        bool cheer = m == FanMood.Cheer, side = _from == Seat.Side, face = _from == Seat.Facing; int top = side ? Standing ? 18 : 22 : 21; uint ink = Hex("#24202E"), brass = Hex("#F0C044"), brassD = Hex("#B07A22");
        void Stripes(int x, int y, int w, int h, uint a, uint b) { for (int i = 0; i < w; i++) c.Rect(x + i, y, 1, h, i / 2 % 2 == 0 ? a : b); }
        switch (Gear)
        {
            case FanGear.Scarf when cheer && face: Stripes(mid - 9, beat ? 5 : 7, 18, 3, sh, _trim); break;
            case FanGear.Scarf: if (side) { Stripes(mid - 4, top - 1, 7, 2, _trim, sh); c.Rect(mid + 1, top + 1, 2, 5, _trim); } else { Stripes(mid - 5, top - (face ? 0 : 1), 10, 2, _trim, sh); if (face) { c.Rect(mid - 4, top + 2, 2, 6, _trim); c.Rect(mid - 4, top + 6, 2, 1, sh); } } break;
            // A towel, whirled over his head for a basket and in his lap otherwise.
            case FanGear.Rally:
            {
                uint cloth = Luma(sh) > 0.75 ? _trim : PixelHead.White; int x = side ? mid + 2 : mid + 5;
                if (cheer) { c.Rect(beat ? x - 5 : x, 2, 8, 3, cloth); c.Rect(beat ? x - 5 : x, 4, 8, 1, Shade(cloth, 0.85)); c.Rect(beat ? x - 6 : x + 7, 4, 2, 4, cloth); }
                else if (m == FanMood.Clap) { c.Rect(x, beat ? top - 6 : top - 4, 5, 6, cloth); c.Rect(x + 4, beat ? top - 6 : top - 4, 1, 6, Shade(cloth, 0.85)); }
                else if (face) c.Rect(mid - 3, top + 7, 6, 3, cloth); else if (side) c.Rect(mid + 1, top + 5, 4, 3, cloth);
                break;
            }
            case FanGear.Foam:
            {
                uint foam = Luma(_trim) > Luma(sh) ? _trim : sh; int x = side ? mid + 3 : mid + 5, y = cheer ? beat ? 1 : 3 : top + 1;
                c.Rect(x, y + 4, 6, 6, foam); c.Rect(x + 1, y, 2, 5, foam); c.Rect(x + 1, y + 7, 3, 1, Shade(foam)); c.Rect(x + 5, y + 5, 1, 4, Shade(foam)); break;
            }
            case FanGear.Popcorn when !cheer && face: Stripes(mid - 2, top + 6, 5, 5, Hex("#D8323E"), PixelHead.White); c.Rect(mid - 2, top + 4, 5, 2, Hex("#FFE9A8")); c.Set(mid, top + 3, Hex("#FFE9A8")); break;
            case FanGear.Phone when face && m != FanMood.Groan: c.Rect(mid + 3, cheer ? 9 : top + 3, 3, 5, ink); c.Rect(mid + 3, cheer ? 10 : top + 4, 2, 3, Hex("#9FD8FF")); break;
            case FanGear.Glasses when face: c.Frame(mid - 5, top - 7, 4, 4, ink); c.Frame(mid + 1, top - 7, 4, 4, ink); c.Rect(mid - 1, top - 6, 2, 1, ink); break;
            case FanGear.Towel when face: c.Rect(mid + 2, top, 3, 7, PixelHead.White); c.Rect(mid - 5, top, 3, 5, PixelHead.White); c.Rect(mid + 2, top + 5, 3, 1, _trim); break;
            case FanGear.Ice when face: c.Rect(mid + 1, top + 9, 5, 5, Hex("#DDF2FB")); c.Rect(mid + 1, top + 12, 5, 1, Hex("#8FC4E0")); c.Set(mid + 2, top + 10, Hex("#9FD8FF")); c.Set(mid + 4, top + 11, Hex("#9FD8FF")); c.Rect(mid + 2, top + 8, 3, 1, Hex("#3FA0D0")); break;
            case FanGear.Headset when face: c.Rect(mid - 7, top - 7, 2, 4, ink); c.Rect(mid + 5, top - 7, 2, 4, ink); c.Rect(mid - 5, top - 12, 10, 1, ink); c.Rect(mid - 6, top - 3, 4, 1, ink); c.Set(mid - 2, top - 3, Hex("#E2374F")); break;
            case FanGear.Trumpet when side: { int y = top - 3 - (m is FanMood.Clap or FanMood.Cheer ? 1 : -6); c.Rect(mid + 3, y, 7, 2, brass); c.Rect(mid + 10, y - 1, 2, 4, brass); c.Rect(mid + 5, y + 2, 3, 2, brassD); break; }
            case FanGear.Trombone when side: { int y = top - 3 - (m is FanMood.Clap or FanMood.Cheer ? 1 : -6), x = beat ? 2 : 0; c.Rect(mid + 3, y, 7 + x, 1, brass); c.Rect(mid + 3, y + 3, 7 + x, 1, brass); c.Rect(mid + 9 + x, y, 1, 4, brassD); break; }
            case FanGear.Tuba when side: c.Oval(mid + 4, top - 13, 5.4, 4.4, brass); c.Oval(mid + 4, top - 13, 3, 2.2, brassD); c.Rect(mid + 3, top - 9, 3, 12, brass); c.Oval(mid + 4, top + 5, 4, 4, brass); c.Oval(mid + 4, top + 5, 1.6, 1.6, brassD); break;
            case FanGear.Drum when side: c.Rect(mid + 2, top + 5, 9, 8, sh); c.Rect(mid + 2, top + 4, 9, 2, PixelHead.White); c.Rect(mid + 2, top + 12, 9, 1, _trim); c.Line(mid + 1, top + 2, mid + 6, top + (m != FanMood.Sit && beat ? 3 : 0), Hex("#C9A06A")); break;
        }
    }
}
