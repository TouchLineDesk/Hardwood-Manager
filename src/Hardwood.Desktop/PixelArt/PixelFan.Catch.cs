using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V28: somebody at an end of the building with the ball: he gets up and takes a step down to the rail, so that all of him is seen, and both his arms are drawn to the ball he has or is up for (<see cref="FanMood.Hold"/> draws him without them).</summary>
public sealed partial class PixelFan
{
    private PixelFan? _risen;
    /// <summary>The same person off his chair.</summary>
    private PixelFan Risen() => _risen ??= new(X, Y, Row, _from, Dir, 0.97, Home, _shirt, _trim, _seat, _seed) { _look = _look, _jersey = _jersey, Wears = Wears, Colours = Colours, Old = Old, Standing = true, Hat = Hat, Paint = Paint, Costume = Costume };

    /// <param name="step">How far he is out of his place (art pixels).</param>
    /// <param name="on">Where the middle of the ball is, from his feet: towards the floor and up (art pixels).</param>
    public void Hold(PixelCanvas to, double step, double on, double up)
    {
        if (!Standing && !Bench) { int l = X - (Dir > 0 ? 7 : -6); uint seat = Mul(_seat, Light); to.Rect(l, Y - 17, 2, 11, seat); to.Rect(Dir > 0 ? l : l - 9, Y - 6, 11, 2, Lit(seat, 0.2)); }
        double x = X + Dir * step; Arm(false); Risen().DrawAt(to, R(x), Y, FanMood.Hold, false, 0, Dir < 0); Arm(true);
        // (One hand under it and one behind it.)
        void Arm(bool near)
        {
            uint skin = near ? Skin : Shade(Skin), sleeve = _jersey ? skin : near ? Lit(_shirt, 0.08) : Shade(_shirt), ink = Hex("#120F1A"); int x0 = R(x + Dir * (near ? -1 : 2)) - (Dir < 0 ? 1 : 0), y0 = Y - 18, x1 = R(x + Dir * (on - (near ? 4 : 1))) - (Dir < 0 ? 1 : 0), y1 = R(Y - up + (near ? 1 : 4)), mx = R(x0 + (x1 - x0) * 0.4), my = R(y0 + (y1 - y0) * 0.4);
            to.Line(x0 - 1, y0 - 1, x1 - 1, y1 - 1, ink, 4); to.Line(x0 - 1, y0 + 2, x1 - 1, y1 + 1, ink, 4); to.Line(x0, y0, x1, y1, skin, 2); to.Line(x0, y0 + 1, x1, y1 + 1, skin, 2); to.Line(x0, y0, mx, my, sleeve, 2); to.Line(x0, y0 + 1, mx, my + 1, sleeve, 2);
        }
    }
}

/// <summary>Visual run V28: who has the ball in the stands, and those beside him.</summary>
public sealed partial class PixelCrowd
{
    /// <summary>He who is up for the ball or has it; whether it has gone back; whether he has just caught it.</summary>
    public (PixelFan Who, bool Done, bool Just)? Catch { get; set; }
    /// <summary>The students' banner is over the left end in this trip, or may be.</summary>
    public bool Covers(int trip) => Hangs > 0 || _banner != null && trip <= BannerTrips;
    /// <summary>He is off his chair with it: he is drawn by himself.</summary>
    private bool Away(PixelFan f) => Catch is { Done: false } k && ReferenceEquals(f, k.Who);
    private FanMood? Catches(PixelFan f) => Catch is not { } k ? null : ReferenceEquals(f, k.Who) ? FanMood.Clap : k.Just && !f.Works && f.From == Seat.Side && f.Dir == k.Who.Dir && Math.Abs(f.X - k.Who.X) < 30 && Math.Abs(f.Y - k.Who.Y) < 34 && !Band(f) ? FanMood.Cheer : null;
}
