using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, 29, 43, 60, 66): an official's signals, a towel whirled on the bench, a deep breath at the line, and arms as long as his own.</summary>
public sealed partial class PixelMan
{
    /// <summary>Where his hands go for one of these; the answer: his arms are over his head, so they are drawn behind it.</summary>
    private bool Signs(in Pose p, bool side, int half, double top, double reach, double lean, int dir, double clock, ref (double X, double Y) L, ref (double X, double Y) Rt)
    {
        (double X, double Y) High(double y) => side ? (lean + dir * 9, reach + y) : (half + 5, reach + y);
        switch (p.Act)
        {
            case Act.TryThree or Act.One: Rt = High(0); return true;
            case Act.Fist: Rt = High(-2); return true;
            case Act.Halt: Rt = High(1); return true;
            case Act.Good: { double up = 1.5 * Math.Clamp(1 - p.T / 0.12, 0, 1); Rt = High(up); L = side ? (lean - dir * 8, reach + up) : (-half - 6, reach + up); return true; }
            // The basket counts: the arm comes down hard from over his head.
            case Act.Count: { double u = Math.Clamp((p.T - 0.12) / 0.16, 0, 1); var h = High(0); Rt = (h.X + (side ? dir : 1) * Math.Sin(Math.PI * u) * 4, h.Y + u * 20); return u < 0.4; }
            // Which way it goes: a straight arm along the floor.
            case Act.Way when p.Points is { } way: { (double X, double Y) far = ((way.X < 0 ? -1 : 1) * (half + 11) + lean, top + 2); if (way.X < 0) L = far; else Rt = far; return false; }
            case Act.Whirl: Rt = (half + 3, reach - 5 + (Math.Sin(clock * 13 + Look.Extras % 63) > 0 ? 1 : 0)); return true;
        }
        return false;
    }

    /// <summary>What the hand itself shows: fingers, a fist, a palm, a towel.</summary>
    private void Shows((double X, double Y) h, Act a, bool far, bool left, (double X, double Y)? way, double clock)
    {
        uint palm = Mix(far ? _skinD : _skin, PixelHead.White, Look.Tone > 3 ? 0.34 : 0.16); double x = h.X, y = h.Y;
        switch (a)
        {
            case Act.Good: case Act.TryThree when !left: Box(x - 1, y, 5, 2, palm); for (int i = 0; i < 3; i++) Box(x - 1 + 2 * i, y - 3, 1, 3, palm); break;
            case Act.One when !left: Box(x - 1, y, 4, 3, palm); Box(x, y - 4, 1, 4, palm); break;
            case Act.Fist when !left: Box(x - 1, y - 1, 4, 4, palm); Box(x - 1, y + 1, 4, 1, Shade(palm)); break;
            case Act.Halt when !left: Box(x - 1, y - 3, 4, 5, palm); break;
            case Act.Way when way is { } w && left == w.X < 0: Box(x + (left ? -3 : 2), y, 3, 1, palm); Box(x, y, 2, 2, palm); break;
            case Act.Whirl when !left:
            {
                // The towel goes round over his fist, its end trailing.
                uint cloth = PixelHead.White, edge = Luma(Kit.Trim) < 0.75 ? Kit.Trim : Luma(Kit.Shirt) < 0.75 ? Kit.Shirt : Shade(cloth);   // (white, so it shows against a dark bench; its end in the club's colour) double q = clock * 13 + Look.Extras % 63;
                for (int i = 1; i <= 10; i++) { double b = q - i * 0.07; Box(x + Math.Cos(b) * i * 1.1, y - 4 + Math.Sin(b) * i * 0.35, 2, 4, i > 8 ? edge : i % 4 == 3 ? Shade(cloth, 0.84) : cloth); }
                break;
            }
        }
    }

    /// <summary>How far a deep breath has lifted his shoulders (art pixels): in, held, and out.</summary>
    private static double Lungs(double t) => t < 0.35 ? 3 * Math.Clamp(t / 0.3, 0, 1) : t < 0.55 ? 3 : 3 - 4 * Math.Clamp((t - 0.55) / 0.2, 0, 1);

    /// <summary>A hand held away from him is as far from the shoulder as his arms are long.</summary>
    private (double X, double Y) Longer((double X, double Y) h, double sx, double sy) { double x = h.X - sx, y = h.Y - sy, d = Math.Sqrt(x * x + y * y); return d < 3 ? h : (h.X + x / d * _arms, h.Y + y / d * _arms); }
}
