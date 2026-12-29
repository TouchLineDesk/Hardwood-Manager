using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.PixelArt;

namespace Hardwood.Desktop.Controls;

/// <summary>Visual run V15 (`danny-campus-extras-dec24`): what the campus is built of, what stands on the green, Main Street, a rival's colours before the game and a parade after a title.</summary>
public sealed partial class CampusPainter
{
    private string _hall = "#C98F63";
    private void Dress()
    {
        (_brick, _brickTop, _oldBrick, _hall) = _r.Look.Style switch
        {
            CampusStyle.Stone => ("#CDC1A8", "#8F8571", "#C2B59A", "#D8CDB6"), CampusStyle.Modern => ("#DBE3E8", "#93A3AF", "#CFD9DF", "#E6ECEF"), _ => (_brick, _brickTop, _oldBrick, _hall),
        };
    }

    // --- Main Street: a row on the campus side of the road, the hotel on the corner -------------------------------------------------------
    private static readonly Block[] Lots = { new(.6, 17.3, 2.9, 2.8, 2.6), new(4.1, 17.3, 3.6, 2.8, 2.9), new(12.2, 17.3, 3.2, 2.8, 2.7), new(16.1, 17.3, 3.6, 2.8, 2.6), new(28.2, 16.9, 3.7, 3.6, 5.4) };
    /// <summary>The ground of one of its places, built or not.</summary>
    public static Block LotOf(int shop) => Lots[shop];
    /// <summary>The outline of an arena with cut corners, so that a shop seen past a corner can be clicked.</summary>
    private static Point[] Bowled(Block b)
    {
        double k = 5 * b.W / 19, x1 = b.X + b.W, y1 = b.Y + b.D; return new[] { Ip(b.X, y1 - k), Ip(b.X + k, y1), Ip(x1 - k, y1), Ip(x1, y1 - k), Ip(x1, b.Y + k), Ip(x1, b.Y + k, b.H), Ip(x1 - k, b.Y, b.H), Ip(b.X + k, b.Y, b.H), Ip(b.X, b.Y + k, b.H), Ip(b.X, y1 - k, b.H) };
    }
    private static readonly string[] Awnings = { "#D9A441", "", "#3F7A86", "", "#8A6FA0" };

    /// <summary>A tree that stands where a shop has been built is gone.</summary>
    private bool Built(double x, double y) => _r.Street.Where((s, i) => s.State != ShopState.Lot && Lots[i] is var b && x > b.X - .8 && x < b.X + b.W + .8 && y > b.Y - .4 && y < b.Y + b.D + 1.2).Any();

    private void Shop(CampusShop s, Block b, int i)
    {
        var (x, y, w, d, h) = (b.X, b.Y, b.W, b.D, b.H); bool open = s.State == ShopState.Open; string awning = !open ? "#9A9486" : Awnings[i].Length > 0 ? Awnings[i] : i == 1 ? _a : ClubIdentity.Luma(_b) > .85 ? _a : _b;
        Shade(x, y, w, d, h); Box(x, y, w, d, 0, h, Mix(_hall, White, .15), _brickTop);
        // An empty shop is boarded and dark.
        if (open) Windows(true, x, y + d, w, .3, 1.0, 3, .75); else for (int k = 0; k < 3; k++) { double a = x + (k + .14) * w / 3, z = a + .72 * w / 3; Poly(C("#A08258"), Ip(a, y + d, .3), Ip(z, y + d, .3), Ip(z, y + d, 1.3), Ip(a, y + d, 1.3)); Line(Ip(a, y + d, .5), Ip(z, y + d, 1.1), C("#6E5638"), 1.5); }
        Poly(C(awning), Ip(x, y + d, 1.7), Ip(x + w, y + d, 1.7), Ip(x + w, y + d + .7, 1.3), Ip(x, y + d + .7, 1.3));
        if (h > 4) for (double z = 2.9; z < 4.6; z += 1.3) { if (open) { Windows(true, x, y + d, w, z, .8, 4, .5, true); Windows(false, x + w, y, d, z, .8, 3, .5, true); } else foreach (int k in new[] { 0, 1, 2, 3 }) Poly(C("#5C6470"), Ip(x + (k + .25) * w / 4, y + d, z), Ip(x + (k + .75) * w / 4, y + d, z), Ip(x + (k + .75) * w / 4, y + d, z + .8), Ip(x + (k + .25) * w / 4, y + d, z + .8)); }
        Words(open ? s.Sign : "CLOSED", x + w / 2, y + d, h > 4 ? 2.32 : 2.2, 9, w * .9, _night && open ? "#FFF1C4" : C("#2A2F38")); if (open) Glow(x + w / 2, y + d + .5, .6, 34, "#FFBE64", .4);
    }

    // --- the green --------------------------------------------------------------------------------------------------------------------------
    /// <summary>A rival's paint, the week they meet: the landmark is in its first colour, and the second is splashed on the stones.</summary>
    private string? Prank => _r.Life.Rival is { } t ? ClubIdentity.Luma(t.PrimaryColor) > .9 ? t.SecondaryColor : t.PrimaryColor : null;

    private void Green(double x, double y)
    {
        Flat(x - 2.1, y - 2.1, 4.2, 4.2, "#DCCFAE");
        switch (_r.Look.Green) { case CampusGreen.Statue: Statue(x, y); break; case CampusGreen.Gardens: Gardens(x, y); break; default: Fountain(x, y); break; }
        if (Prank is not { } paint) return;
        foreach (var (a, b, r) in new[] { (-1.7, 1.5, 6.0), (1.6, 1.7, 7.5), (1.75, -.9, 4.5), (-.4, 1.9, 4.0) }) { var p = Ip(x + a, y + b); _g.DrawEllipse(Fill(C(paint)), null, p, r, r * .5); _g.DrawEllipse(Fill(C(_r.Life.Rival!.SecondaryColor)), null, new Point(p.X + r * .8, p.Y + r * .3), r * .4, r * .22); }
        // And their flag, stuck in the grass beside it.
        var f = Ip(x + 2.6, y - 1.4); var t = Ip(x + 2.6, y - 1.4, 4.2); Line(f, t, C("#E4E7EA"), 2); Poly(C(paint), t, new Point(t.X + 27, t.Y + 3), new Point(t.X + 24, t.Y + 10), new Point(t.X + 27, t.Y + 18), new Point(t.X, t.Y + 16));
        Poly(C(_r.Life.Rival!.SecondaryColor), new Point(t.X, t.Y + 6.5), new Point(t.X + 25.5, t.Y + 9), new Point(t.X + 24.8, t.Y + 12.5), new Point(t.X, t.Y + 10.5));
    }

    /// <summary>The school's mascot (the arena's own drawing of it) cast in bronze.</summary>
    private void Statue(double x, double y)
    {
        Box(x - 1.15, y - 1.15, 2.3, 2.3, 0, .35, "#A5A9AE"); Box(x - .8, y - .8, 1.6, 1.6, .35, 1.25, "#8B8F94"); Box(x - .45, y + .8, .9, .06, .75, .5, "#C9A24A"); var p = Ip(x, y, 1.6); const double k = 1.02;
        using (_g.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) _g.DrawImage(Cast(Mascots.Of(_team), Prank ?? "#B07A36", _night, _fading), new Rect(p.X - PixelMascot.W / 2.0 * k, p.Y + 3 - (PixelMascot.Foot + 1) * k, PixelMascot.W * k, PixelMascot.H * k));
        Glow(x, y, 3, 46, "#FFCD82", .5);
    }

    private static readonly Dictionary<string, WriteableBitmap> Casts = new();
    private WriteableBitmap Cast(MascotKind kind, string metal, bool night, bool fading)
    {
        string key = $"{kind}|{metal}|{night}|{fading}"; if (Casts.TryGetValue(key, out var had)) return had; if (Casts.Count > 60) Casts.Clear();   // (not disposed: a picture may still be painting with one)
        var art = new PixelMascot(kind, 0, 0, PixelCanvas.Hex("#8C8C8C"), PixelCanvas.Hex("#D8D8D8"), "").Still(3); string dark = Mix(metal, "#14100A", .72), light = Mix(metal, "#FFF3D6", .6); var ramp = Enumerable.Range(0, 32).Select(i => PixelCanvas.Hex(C(i < 14 ? Mix(dark, metal, i / 14.0) : Mix(metal, light, (i - 14) / 17.0)))).ToArray();
        var w = new WriteableBitmap(new PixelSize(art.W, art.H), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); var row = new int[art.W];
        using (var f = w.Lock()) for (int j = 0; j < art.H; j++) { for (int i = 0; i < art.W; i++) row[i] = art.Px[j * art.W + i] is var c && c >> 24 == 0 ? 0 : (int)ramp[(int)Math.Round(PixelCanvas.Luma(c) * 31)]; System.Runtime.InteropServices.Marshal.Copy(row, 0, f.Address + j * f.RowBytes, art.W); }
        return Casts[key] = w;
    }

    /// <summary>Four beds round a small tree, in the school's colours; russet in the fall, clipped green under snow in the winter.</summary>
    private void Gardens(double x, double y)
    {
        string[] c = Prank is { } paint ? new[] { paint, _r.Life.Rival!.SecondaryColor } : _winter ? new[] { "#F4F7F9", "#5F7F66" } : _fall ? new[] { "#D8862F", "#A63D2F", "#E0B04A" } : _fading ? new[] { "#9A8F5A", "#8C7A4E" } : new[] { _a, _b, White };
        foreach (var (a, b) in new[] { (-1.9, -1.9), (.3, -1.9), (-1.9, .3), (.3, .3) })
        {
            Box(x + a, y + b, 1.6, 1.6, 0, .25, "#8A7A5C", _winter ? "#E4EBEF" : "#4F7A48");
            if (a + b > 0) { Tree(x, y, .8); }   // before the front bed, behind its flowers
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { var p = Ip(x + a + .3 + i * .5, y + b + .3 + j * .5, .5); _g.DrawEllipse(Fill(C(c[(i + j) % c.Length])), null, p, 3.8, 3.2); _g.DrawEllipse(Fill(C(Mix(c[(i + j) % c.Length], White, .45))), null, new Point(p.X - 1, p.Y - 1), 1.3, 1.1); }
        }
        Glow(x, y, 1, 40, "#FFECBE", .4);
    }

    // --- a parade: an open bus and two floats on the road, and paper in the air. No people ---------------------------------------------------
    private void Parade(Action<double, Action> add)
    {
        const double y = 22.75; string trim = ClubIdentity.Luma(_b) > .85 ? "#F2B632" : _b;
        add(26 + y + 2, () =>
        {
            Box(26, y, 5.2, 1.7, .3, 1.7, _a); Windows(true, 26, y + 1.7, 5.2, 1, .7, 6, .7); Windows(false, 31.2, y, 1.7, 1, .7, 2, .7); Box(26, y, 5.2, 1.7, 2, .35, trim, "#3A414D"); Words("CHAMPIONS", 28.6, y + 1.7, .68, 8, 4.8, C(_ink)); Balloons(30.7, y + .4, 2.3, 3);
        });
        add(20.5 + y + 2, () => { Float(20.5, y, trim); Cup(22.2, y + .8, 1.5); });
        add(15 + y + 2, () => { Float(15, y, _a); Balloons(15.7, y + .5, 1.2, 4); Balloons(17.8, y + .9, 1.2, 4); });
        add(60, () =>
        {
            string[] c = { _a, _b, "#F2B632", White };
            for (int i = 0; i < 130; i++) { var p = Ip(13 + StudioScene.Rnd(i + 301) * 19, 21.5 + StudioScene.Rnd(i + 511) * 3.4, .3 + StudioScene.Rnd(i + 733) * 6.5); double r = StudioScene.Rnd(i + 907); _g.FillRectangle(Fill(_night ? c[i % 4] : C(c[i % 4])), new Rect(p.X, p.Y, 2.2 + r * 2, 1.6 + (1 - r) * 2)); }
        });
        void Float(double x, double fy, string skirt) { Box(x, fy, 3.8, 1.7, .15, 1.05, skirt, "#F3EFE4"); for (int i = 0; i < 7; i++) { var p = Ip(x + .27 + i * .54, fy + 1.7, 1.2); _g.DrawEllipse(Fill(C(i % 2 == 0 ? White : "#F2B632")), null, p, 3.6, 4.6); } }
        void Balloons(double x, double by, double z, int n) { for (int i = 0; i < n; i++) { var o = Ip(x, by, z); var p = new Point(o.X + (i - (n - 1) / 2.0) * 7, o.Y - 24 - i % 2 * 7); Line(o, p, C("#E4E7EA"), 1); string k = i % 3 == 0 ? _a : i % 3 == 1 ? trim : "#F4F1EA"; _g.DrawEllipse(Fill(C(k)), null, p, 5.4, 6.6); _g.DrawEllipse(Fill(C(k, .4)), null, new Point(p.X - 1.6, p.Y - 2), 1.6, 2); } }
        void Cup(double x, double cy, double z)
        {
            Box(x - .4, cy - .4, .8, .8, 1.2, .5, "#3A3027"); var p = Ip(x, cy, z + .2); string gold = C("#F2B632"), lit = C("#FFE08A"); Line(p, new Point(p.X, p.Y - 10), gold, 4);
            _g.DrawEllipse(null, new Pen(Fill(gold), 2.5), new Point(p.X, p.Y - 18), 11, 6); Poly(gold, new Point(p.X - 8, p.Y - 25), new Point(p.X + 8, p.Y - 25), new Point(p.X + 5, p.Y - 11), new Point(p.X, p.Y - 8), new Point(p.X - 5, p.Y - 11)); _g.DrawEllipse(Fill(lit), null, new Point(p.X, p.Y - 25), 8, 2.6); Glow(x, cy, 3, 34, "#FFD98A", .6);
        }
    }
}
