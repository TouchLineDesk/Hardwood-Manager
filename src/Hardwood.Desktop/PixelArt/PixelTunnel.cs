using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, 83 and 84): the players' way out under the far stand, right of the last stairs, with people over it who hang their hands down; and the smoke and light the home side comes
/// out through on a night the fives are introduced. All of it is of the picture alone.
/// </summary>
public sealed class PixelTunnel
{
    /// <summary>The opening along the picture, the ledge over it and its foot.</summary>
    public const int X = 832, W = 58, Ledge = 36, LedgeDeep = 8, Foot = PixelArena.FarFirst + 3;
    /// <summary>Where the men wait, and the corner they come round, in feet on the court (both off it).</summary>
    public static readonly Core.Presentation.Spot Inside = At(X + W / 2, Foot - 2), Corner = At(X + 6, Foot + 27);
    private static Core.Presentation.Spot At(int x, int y) => new((x - PixelArena.X0) / (double)PixelArena.FootX, (y - PixelArena.Y0) / (double)PixelArena.FootY);
    public static bool Hides(ArenaNight? n, int x, int row) => n != null && row < 3 && x > X - 7 && x < X + W + 7;

    private readonly ArenaNight? _n; private readonly PixelHall _hall; private readonly List<PixelFan> _over = new(); private readonly PixelCanvas? _front; private readonly uint _glow, _beam;
    /// <summary>There is one (a plain house has none).</summary>
    public bool Open => _n != null;
    public IReadOnlyList<PixelFan> Over => _over;
    /// <summary>How far down their hands were in the last frame (art pixels under the ledge; tests read it), and how many puffs of smoke there were.</summary>
    public int Reach { get; private set; } public int Puffs { get; private set; }

    public PixelTunnel(PixelArena arena)
    {
        _n = arena.House.Night; _hall = arena.Hall; if (_n is not { } n) return; var h = arena.House; uint club = Hex(n.HomeColour), trim = Hex(n.HomeTrim), away = Hex(n.AwayColour), white = PixelHead.White; var worn = PixelNight.Shirts(n.Theme, club);
        // (The same people every home game: whoever has these places wants them.)
        for (int i = 0; i < 4; i++) { bool theirs = n.Split && i < 2; int seed = PixelFolk.Lot(n.Regulars > 0 ? n.Regulars : 1 + n.Turn, i, 7, 22, 100_000); _over.Add(new PixelFan(X + 8 + i * 14, Ledge + 6, 0, Seat.Facing, 1, 0.86, !theirs, theirs ? away : worn?.Shirt ?? (i % 3 == 2 ? white : club), theirs ? Hex(n.AwayTrim) : trim, _hall.Chair, seed) { Standing = true, Wears = PixelFolk.ShirtFor(theirs ? n.AwayShirts : n.HomeShirts, seed, false) ?? -1, Kid = i == 1 }); }
        uint paint = n.Split ? h.Paint : club; _glow = Luma(paint) > 0.16 ? Lit(paint, 0.3) : Lit(trim, 0.1); _beam = Mix(_glow, white, 0.55); _front = Front(n, paint, n.Split ? h.Trim : trim);
    }

    /// <summary>The ledge, padded in the club's paint, with its name on it.</summary>
    private static PixelCanvas Front(ArenaNight n, uint paint, uint trim)
    {
        var c = new PixelCanvas(W + 4, LedgeDeep + 2); c.Rect(0, 0, c.W, c.H, PixelHead.Ink); c.Rect(1, 1, c.W - 2, LedgeDeep, paint); c.Rect(1, 1, c.W - 2, 1, Lit(paint, 0.35)); c.Rect(1, LedgeDeep, c.W - 2, 1, PixelKit.Contrast(trim, paint) >= 1.4 ? trim : Shade(paint, 0.6));
        string s = n.Shared || n.Split ? "PLAYERS" : new[] { n.HomeName, n.HomeCode, "HOME" }.Select(PixelFont.Plain).First(x => x.Length > 0 && PixelFont.Width(x) <= W - 4); PixelFont.Draw(c, s, (c.W - PixelFont.Width(s)) / 2, 2, PixelKit.InkOn(paint)); return c;
    }

    /// <summary>What stays the same all night: the dark way in with a lamp down each side, and the carpet to the corner of the floor.</summary>
    public static void Floor(PixelCanvas c, PixelHouse h, PixelHall hall)
    {
        if (h.Night is not { } n) return; uint paint = n.Split ? h.Paint : Hex(n.HomeColour), carpet = Mix(Mul(paint, 0.62), Hex("#14121F"), 0.25), edge = Mix(carpet, Lit(paint, 0.3), 0.5); const int top = Ledge + LedgeDeep, l = X + 1, w = W - 2;
        c.Rect(X - 1, Ledge, W + 2, Foot - Ledge, PixelHead.Ink);
        for (int y = top; y < Foot; y++) { double u = (y - top) / (double)(Foot - top); int side = (int)(7 * (1 - u)); for (int x = l; x < l + w; x++) { int in1 = Math.Min(x - l, l + w - 1 - x); c.Set(x, y, in1 < side ? Mix(Hex("#08070F"), hall.Gym ? Hex("#6F6A60") : Hex("#34305A"), 0.25 + 0.5 * u) : Mix(Hex("#050409"), carpet, u * u)); } }
        foreach (int x in new[] { l + 2, l + w - 4 }) for (int y = top + 3; y < Foot - 3; y += 7) c.Rect(x, y, 2, 3, Hex("#FFD98A"));
        // The rail stops for it, and the carpet goes on to the walk behind the floor.
        c.Rect(X + 3, Foot, W - 6, 21, carpet); c.Rect(X + 3, Foot, 1, 21, edge); c.Rect(X + W - 4, Foot, 1, 21, edge); for (int y = Foot; y < Foot + 21; y += 3) for (int x = X + 4; x < X + W - 4; x++) c.Dim(x, y, 0.92);
        foreach (int x in new[] { X, X + W - 3 }) { c.Rect(x - 1, Foot - 1, 5, 14, PixelHead.Ink); c.Rect(x, Foot, 3, 12, Hex("#54597F")); c.Rect(x, Foot, 3, 2, Hex("#9AA0C4")); }
    }

    /// <summary>The people over it, the ledge in front of them and their arms over that.</summary>
    /// <param name="joy">How loudly the home side's people cheer; <paramref name="reach"/>: 1 when the men are coming by, whatever the score; <paramref name="smoke"/>: how much smoke hangs in it.</param>
    public void Draw(PixelCanvas to, double joy, double reach, double smoke, double clock)
    {
        if (_front == null) return; double want = Math.Max(reach, Math.Clamp(joy * 1.4 - 0.2, 0, 1)); Reach = 0; Puffs = 0;
        foreach (var f in _over) f.Draw(to, 0, 0, 0, 0, clock);
        to.Blit(_front, X - 2, Ledge - 1);
        for (int i = 0; i < _over.Count; i++)
        {
            var f = _over[i]; uint skin = f.Skin, dark = Shade(skin); double own = Math.Clamp(want * 1.3 - i * 0.08, 0, 1);
            for (int arm = 0; arm < 2; arm++) { int x = f.X + (arm == 0 ? -6 : 4) + (own > 0.3 ? R(Math.Sin(clock * 7 + i * 2 + arm) * 1.4) : 0), down = 3 + R(own * (LedgeDeep + 5 + 2 * Math.Sin(clock * 9 + i * 1.7 + arm * 2))), y = Ledge - 4; Reach = Math.Max(Reach, down - 2 - LedgeDeep); to.Rect(x - 1, y, 5, down + 1, PixelHead.Ink); to.Rect(x, y, 3, down, arm == 0 ? skin : dark); }
        }
        if (smoke > 0.02 && !_hall.Gym) for (int i = 0; i < 7; i++) Puff(to, i, clock * 0.35 + i / 7.0, smoke * 0.55, 0.6);
    }

    /// <summary>One puff on its way out of the tunnel: it rises, spreads and thins.</summary>
    private void Puff(PixelCanvas to, int i, double life, double thick, double far)
    {
        double u = life - Math.Floor(life), h = Math.Abs(Math.Sin(i * 12.9898) * 43758.5453 % 1), side = h * 2 - 1; double x = X + W / 2.0 + side * (12 + 34 * u) - 26 * u * far, y = Foot - 4 + u * 34 * far - 10 * u * (1 - h), r = 5 + 11 * u, a = thick * (1 - u) * Math.Min(1, u * 8); if (a < 0.03) return; Puffs++;
        for (int j = -(int)r; j <= r; j++) for (int k = -(int)(r * 1.5); k <= r * 1.5; k++) { double d = k * k / (r * r * 2.25) + j * j / (r * r); if (d > 1) continue; int px = R(x) + k, py = R(y) + j; if ((uint)px < (uint)to.W && (uint)py < (uint)to.H) to.Set(px, py, Mix(to.Get(px, py), d > 0.55 ? Hex("#B9BCD2") : PixelHead.White, a * (d > 0.55 ? 0.6 : 1))); }
    }

    /// <summary>Visual run V22 (84): while the home side comes out: a burst of smoke for each man, and two beams that cross the way in front of him.</summary>
    /// <param name="jets">When each of them starts; <paramref name="down"/>: how far down the house lights are.</param>
    public void Show(PixelCanvas to, IReadOnlyList<double> jets, double t, double down)
    {
        if (_front == null) return; double burst = 0; foreach (double j in jets) if (t >= j - 0.35 && t < j + 1.5) burst = Math.Max(burst, t < j ? (t - j + 0.35) / 0.35 : 1 - (t - j) / 1.5); double on = Math.Clamp(Math.Min(t - jets[0] + 0.9, jets[^1] + 2.4 - t) / 0.6, 0, 1); if (on <= 0) return;
        // The light first: from two lamps on the ledge, down the carpet and round to the floor, turning as they go.
        if (down > 0.2) for (int side = 0; side < 2; side++)
        {
            double sx = side == 0 ? X + 4 : X + W - 5, sy = Ledge + 3, a = Math.PI * (side == 0 ? 0.62 : 0.7) + Math.Sin(t * 2.3 + side * 2) * 0.24, dx = Math.Cos(a), dy = Math.Sin(a); const int far = 150;
            for (int y = Ledge; y < Ledge + far; y++) for (int x = X - far; x < X + W + 40 && x < to.W; x++) { double px = x - sx, py = y - sy, s = px * dx + py * dy; if (s < 6 || s > far) continue; double q = Math.Abs(px * dy - py * dx) / (1.5 + s * 0.1); if (q < 1) to.Set(x, y, Mix(to.Get(x, y), _beam, 0.26 * on * down * (1 - s / far) * (q < 0.6 ? 1 : 0.55))); }
        }
        if (_hall.Gym) return;
        Puffs = 0; for (int i = 0; i < 12; i++) Puff(to, i, t * 0.7 + i / 12.0, on * (0.4 + 0.5 * burst), 1);
        // The way in glows behind it.
        for (int y = Ledge + LedgeDeep; y < Foot; y++) for (int x = X + 4; x < X + W - 4; x++) { double k = 0.45 * burst * (1 - Math.Abs(x - X - W / 2.0) / (W / 2.0)); if (k > 0.02) to.Set(x, y, Mix(to.Get(x, y), _beam, k)); }
    }
}
