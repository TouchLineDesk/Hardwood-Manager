using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

public enum Seat { Facing, Away, Side }
public enum FanMood { Sit, Clap, Cheer, Groan }

/// <summary>
/// Visual run V1: somebody in the stands, in a chair: seen from the front along the far side, from the side behind the baskets, from the back along the near side. Each one is
/// drawn once for each mood and copied after that.
/// </summary>
public sealed class PixelFan
{
    public const int W = 26, H = 40, Foot = 38;
    private readonly PixelCanvas?[] _moods = new PixelCanvas?[8];
    private readonly PlayerLook _look; private readonly uint _shirt, _trim, _seat; private readonly Seat _from; private readonly int _seed; private readonly bool _jersey, _cap; private bool _camera; private string? _number; private uint? _shorts;
    public int X { get; } public int Y { get; } public double Light { get; } public bool Home { get; } public int Row { get; }
    /// <summary>Which way he looks along the picture (a side seat): 1 right, −1 left.</summary>
    public int Dir { get; }
    private readonly double _own;

    /// <summary>A man of the squad on the bench, in his own look, kit and number; or a photographer on the baseline.</summary>
    public PixelFan(int x, int y, PlayerLook look, PixelKit kit, int number, uint seat, int seed) : this(x, y, 0, Seat.Facing, 1, 0.97, true, kit.Shirt, kit.Trim, seat, seed)
    { _look = look; _jersey = !kit.Suit; _cap = false; _number = number < 0 ? "" : number.ToString(System.Globalization.CultureInfo.InvariantCulture); _shorts = kit.Suit ? Hex("#24202E") : kit.Legs; }
    public PixelFan(int x, int y, int dir, uint seat, int seed) : this(x, y, 0, Seat.Side, dir, 0.92, true, Hex(seed % 2 == 0 ? "#3E4660" : "#7A3040"), Hex("#24202E"), seat, seed) { _camera = true; _cap = false; }

    public PixelFan(int x, int y, int row, Seat from, int dir, double light, bool home, uint shirt, uint trim, uint seat, int seed)
    {
        (X, Y, Row, _from, Dir, Light, Home, _shirt, _trim, _seat, _seed) = (x, y, row, from, dir, light, home, shirt, trim, seat, seed);
        var groups = new[] { Ethnicity.African, Ethnicity.Caucasian, Ethnicity.African, Ethnicity.Caucasian, Ethnicity.SouthAmerican, Ethnicity.CentralEuropean, Ethnicity.SpanMed, Ethnicity.Asian, Ethnicity.MESA };
        int id = 7_000_000 + seed;
        _look = PlayerLook.Of(id, groups[seed % groups.Length], 18 + seed / 7 % 45, 178, 80);
        // Women are in the stands too: long hair or a bun, and no beard.
        if (seed % 5 is 0 or 3) _look = _look with { Beard = BeardCut.None, Cut = (seed / 5 % 4) switch { 0 => HairCut.Bun, 1 => HairCut.Curls, 2 when _look.Tone > 4 => HairCut.Locs, _ => HairCut.Long } };
        _jersey = seed % 11 is 1 or 4 or 7; _cap = seed % 9 == 2;
        _own = seed % 628 / 100.0;
    }

    /// <summary>What he does as his side is up (<paramref name="joy"/>) or down (<paramref name="gloom"/>), each fading from 1 to 0. Nobody moves in step.</summary>
    public FanMood MoodAt(double joy, double gloom, double clock)
    {
        double late = _seed % 10 * 0.02;
        if (joy > 0.45 + late) return FanMood.Cheer;
        if (joy > 0.1 + late) return FanMood.Clap;
        return gloom > 0.5 + late ? FanMood.Groan : FanMood.Sit;
    }

    public void Draw(PixelCanvas to, int ox, int oy, double joy, double gloom, double clock)
    {
        var m = MoodAt(joy, gloom, clock);
        bool beat = Math.Sin(clock * (m == FanMood.Cheer ? 13 : 15) + _own) > 0;
        int k = (int)m * 2 + (beat ? 1 : 0);
        var s = _moods[k] ??= Make(m, beat);
        int up = m == FanMood.Cheer ? 2 + (beat ? 2 : 0) : Math.Sin(clock * 0.9 + _own * 3) > 0.96 ? 1 : 0;
        to.Blit(s, X + ox - W / 2, Y + oy - Foot - up, flip: _from == Seat.Side && Dir < 0, dim: 1);
    }

    private PixelCanvas Make(FanMood m, bool beat)
    {
        var c = new PixelCanvas(W, H);
        uint skin = PixelHead.SkinOf(_look), skinD = Shade(skin), sh = _shirt, shD = Shade(sh), jean = _shorts ?? (_seed % 3 == 0 ? Hex("#3A4256") : _seed % 3 == 1 ? Hex("#2B3F6E") : Hex("#4A4552")), pale = Hex("#8E93AE");
        bool cheer = m == FanMood.Cheer;
        var head = PixelHead.Draw(_look, _from == Seat.Facing ? HeadView.Front : _from == Seat.Side ? HeadView.Side : HeadView.Back, _from == Seat.Facing ? (_number != null ? 0 : _seed % 7 == 0 ? 1 : _seed % 7 == 1 ? -1 : 0) : 0, false, cheer);
        const int mid = W / 2;
        void Cap(int hx, int hy)
        {
            if (!_cap) return;
            c.Rect(hx + 4, hy + 6, 10, 1, _trim); c.Rect(hx + 3, hy + 7, 12, 3, _trim);
            if (_from != Seat.Away) c.Rect(hx + (_from == Seat.Side ? 10 : 3), hy + 10, _from == Seat.Side ? 7 : 12, 1, Shade(_trim));
        }
        if (_from == Seat.Facing)
        {
            int top = 21;
            c.Rect(mid - 7, top + 1, 14, 10, _seat); c.Frame(mid - 7, top + 1, 14, 10, Lit(_seat, 0.18));       // the chair's back
            c.Rect(mid - 5, top + 9, 10, 4, jean); c.Rect(mid - 5, top + 13, 3, 3, Shade(jean)); c.Rect(mid + 2, top + 13, 3, 3, Shade(jean)); c.Rect(mid - 5, top + 16, 4, 1, pale); c.Rect(mid + 1, top + 16, 4, 1, pale);
            c.Rect(mid - 5, top, 10, 9, sh); c.Rect(mid - 6, top + 1, 1, 5, sh); c.Rect(mid + 5, top + 1, 1, 5, shD); c.Rect(mid + 4, top + 1, 1, 8, shD);
            if (_jersey) { c.Rect(mid - 1, top, 3, 1, skinD); string n = _number ?? (_seed % 55).ToString(System.Globalization.CultureInfo.InvariantCulture); PixelFont.Draw(c, n, mid - PixelFont.Width(n) / 2, top + 2, Luma(sh) > 0.55 ? PixelHead.Ink : PixelHead.White); }
            else if (_seed % 4 == 1) c.Rect(mid - 5, top + 4, 10, 1, _trim);
            uint sleeve = _jersey ? skin : sh;
            if (cheer) { int a = beat ? 0 : 2; c.Rect(mid - 9, 8 + a, 2, 15 - a, sleeve); c.Rect(mid + 7, 10 - a, 2, 13 + a, sleeve); c.Rect(mid - 9, 6 + a, 2, 3, skin); c.Rect(mid + 7, 8 - a, 2, 3, skin); }
            else if (m == FanMood.Clap) { c.Rect(mid - 7, top + 2, 2, 4, sleeve); c.Rect(mid + 5, top + 2, 2, 4, sleeve); int g = beat ? 0 : 2; c.Rect(mid - 4 - g, top + 5, 4, 2, skin); c.Rect(mid + g, top + 5, 4, 2, skinD); }
            else { c.Rect(mid - 7, top + 2, 2, 6, sleeve); c.Rect(mid + 5, top + 2, 2, 6, shD); c.Rect(mid - 6, top + 8, 4, 2, skin); c.Rect(mid + 2, top + 8, 4, 2, skinD); }
            c.Blit(head, mid - 9, top - 18); Cap(mid - 9, top - 18);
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
            int top = 22;
            c.Rect(mid - 7, top - 1, 2, 11, _seat); c.Rect(mid - 7, top + 10, 11, 2, Lit(_seat, 0.15)); c.Rect(mid - 6, top + 12, 1, 4, pale); c.Rect(mid + 2, top + 12, 1, 4, pale);
            c.Rect(mid - 4, top, 7, 9, sh); c.Rect(mid - 4, top + 1, 1, 8, shD);
            c.Rect(mid - 3, top + 7, 9, 3, jean); c.Rect(mid + 4, top + 10, 3, 5, Shade(jean)); c.Rect(mid + 4, top + 15, 5, 1, pale);
            uint sleeve = _jersey ? skin : Lit(sh, 0.08);
            if (cheer) { int a = beat ? 0 : 2; c.Rect(mid + 4, 9 + a, 2, 15 - a, sleeve); c.Rect(mid + 4, 7 + a, 2, 3, skin); }
            else { c.Rect(mid - 1, top + 2, 2, 4, sleeve); c.Rect(mid, top + 5, 5 + (m == FanMood.Clap && beat ? 1 : 0), 2, skin); }
            c.Blit(head, mid - 9, top - 18); Cap(mid - 9, top - 18);
        }
        if (_camera) { c.Rect(mid + 5, 15, 7, 5, Hex("#4B5170")); c.Rect(mid + 12, 16, 2, 3, Hex("#9FD8FF")); c.Rect(mid + 6, 13, 4, 2, Hex("#363B58")); c.Rect(mid + 3, 19, 5, 2, skin); }
        c.Outline(Hex("#120F1A"));
        for (int i = 0; i < c.Px.Length; i++) if (c.Px[i] != 0) c.Px[i] = Mix(Mul(c.Px[i], Light), Hex("#141030"), 0.18);
        return c;
    }
}
