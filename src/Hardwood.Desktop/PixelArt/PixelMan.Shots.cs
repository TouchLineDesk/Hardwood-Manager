namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V24: how a man looks as he floats it, fades away, rolls it off his fingers, goes under the rim, or throws a pass that isn't from his chest.</summary>
public sealed partial class PixelMan
{
    /// <summary>How far his shoulders go back as he fades away (art pixels).</summary>
    public const double FadesBack = 5;
    private static double Tilt(in Pose p, int dir) => p is { Act: Act.Shoot, Shot: ShotKind.Fade } ? -dir * FadesBack * PixelShots.Back(p.T - Release) : p.Act == Act.Box ? dir * 2.4 * p.Into : p.Act == Act.Crash ? dir * 1.8 * p.Into : 0;

    /// <summary>His legs in the air for one of these shots, if it has its own.</summary>
    private static bool Kicks(in Pose p, bool side, int dir, int i, double hx, ref double fx, ref double fy, ref double kx)
    {
        if (p is { Act: Act.Shoot, Shot: ShotKind.Floater })   // off one foot, the other knee up
        {
            if (i == 1) (kx, fx, fy) = (hx + (side ? dir * 3.5 : 1.5), hx + (side ? dir * 1.5 : 1.5), -4); else (fx, fy, kx) = (hx - (side ? dir * 1.5 : 0), 0, hx);
            return true;
        }
        // Visual run V25: a hook goes up off one foot, the knee on the rim's side up; a hop back has a leg out in front of him, one to the side both legs wide.
        if (p is { Act: Act.Shoot, Shot: ShotKind.Hook }) { bool lifts = side ? i == 1 : i == 1 == p.Throws.X > 0; double out1 = side ? dir : p.Throws.X > 0 ? 1 : -1; if (lifts) (kx, fx, fy) = (hx + out1 * 3.5, hx + out1 * 2, -5); else (kx, fx, fy) = (hx, hx - out1, 0); return true; }
        if (p.Act == Act.Hop)
        {
            double to = p.Throws.X, o = Math.Sin(Math.PI * Math.Clamp(p.T / PixelSteps.Hops, 0, 1)); bool wide = !side || to * dir > -0.3;
            if (wide) { double w = i == 1 ? 1 : -1; fx = hx + w * 5.5 * o; kx = hx + w * 3.5 * o; fy = -1 * o; } else if (i == 0) (fx, kx, fy) = (hx + dir * 7.5 * o, hx + dir * 4 * o, -2.5 * o); else (fx, kx, fy) = (hx - dir * 1.5 * o, hx + dir * 1.5 * o, -1 * o);
            return true;
        }
        if (p is not { Act: Act.Shoot, Shot: ShotKind.Fade }) return false;
        double b = PixelShots.Back(p.T - Release); fx = hx + dir * (i == 1 ? 6 : 3) * b; fy = i == 1 ? -2.5 * b : -0.5; kx = hx + dir * (i == 1 ? 3.5 : 1.5) * b; return true;   // (his feet out in front of him)
    }

    /// <summary>From the side, an arm he puts up in front of his face, not behind his hair.</summary>
    private static bool InFront(in Pose p) => p.Act is Act.Shoot or Act.Layup && p.Shot is ShotKind.Floater or ShotKind.FingerRoll or ShotKind.Reverse or ShotKind.Hook or ShotKind.UpUnder || p is { Act: Act.Pass, Pass: PassKind.OneHand } or { Act: Act.Block, Block: not BlockKind.None };

    /// <summary>Where his hands go.</summary>
    private static void Lets(in Pose p, bool side, bool back, int dir, int half, double top, double reach, double lean, ref (double X, double Y) L, ref (double X, double Y) Rt, ref bool up)
    {
        double t = p.T;
        if (p.Act is Act.Shoot or Act.Layup)
        {
            double after = Math.Clamp((t - Release) / 0.12, 0, 1);
            switch (p.Shot)
            {
                case ShotKind.Floater:      // pushed up with one hand, the other arm keeping his man off
                    Rt = p.Ball is { } f ? (f.X - dir, f.Y + 4) : (dir * 10, reach + 1 + after); L = (dir * 5, top + 5); up = t > Release - 0.3; break;
                case ShotKind.Fade when p.Ball == null: Rt = (Rt.X + lean, Rt.Y); L = (L.X + lean, L.Y); break;
                case ShotKind.FingerRoll:   // his arm all the way out, the ball on the ends of his fingers
                    Rt = p.Ball is { } r ? (r.X - dir * 1.5, r.Y + 4) : (dir * (11 - after), reach - 1 + after); L = (-dir * 5, top + 4); up = true; break;
                case ShotKind.Hook:         // all the way round and over with one arm, the other holding his man off
                {
                    double on = side ? dir : p.Throws.X > 0 ? 1 : -1; (double X, double Y) hook = p.Ball is { } k ? (k.X - (side ? on : 0.5), k.Y + 3) : (on * (3 + 4 * after), reach - 5 + 5 * after), off = (on * (side ? 6 : half + 4), top + 3); up = t > Release - 0.32;
                    if (side || on < 0) (Rt, L) = (hook, off); else (L, Rt) = (hook, off); break;
                }
                case ShotKind.UpUnder when t < Release - 0.14 && p.Ball is { } q: Rt = (q.X + 2.5, q.Y + 1); L = (q.X - 3.5, q.Y + 1); up = q.Y < top - 2; break;   // (both hands on it as he shows it)
                case ShotKind.UpUnder: Rt = p.Ball is { } n ? (n.X - dir, n.Y + 4) : (dir * (10 - after), reach + 6 - after); L = (-dir * 4, top + 4); up = true; break;
                case ShotKind.Reverse when t > Release - 0.24:   // his back to the rim, and up over his head to it
                    Rt = p.Ball is { } v ? (v.X + dir, v.Y + 3) : (-dir * 10, reach + 2); L = (dir * 6, top + 3); up = true; break;
            }
            return;
        }
        if (p.Act != Act.Pass || p.Pass == PassKind.Chest) return;
        double u = Math.Clamp(t / 0.09, 0, 1), down = Math.Clamp((t - 0.05) / 0.2, 0, 1); var way = p.Throws;
        switch (p.Pass)
        {
            case PassKind.Overhead:
                up = true; if (p.Ball is { } o) { Rt = (o.X + 2.5, o.Y + 1); L = (o.X - 3.5, o.Y + 1); }
                else if (side) { Rt = (lean + dir * (7 + u * 2), reach + 3 + down * 9); L = (lean + dir * (6 + u * 2), reach + 4 + down * 9); }
                else { Rt = (half + 1, reach + 3 + down * 9); L = (-half - 2, reach + 3 + down * 9); }
                break;
            // Visual run V26: up and over them all, both hands going up after it.
            case PassKind.Lob when p.Ball == null: up = true; if (side) { Rt = (lean + dir * (6 + u * 2), top + 2 - 12 * u + down * 7); L = (lean + dir * (5 + u * 2), top + 3 - 12 * u + down * 7); } else { Rt = (half + 1, top + 2 - 12 * u + down * 7); L = (-half - 2, top + 2 - 12 * u + down * 7); } break;
            case PassKind.OneHand:
                up = true; if (p.Ball is { } h) Rt = (h.X - dir, h.Y + 3); else Rt = (lean + (side ? dir * (7 + u * 3) : 4), reach + 3 + down * 13);
                L = side ? (lean + dir * (7 - 9 * u), top + 1 + 4 * u) : (-half - 4, top + 2 + 3 * u); break;
            case PassKind.Bounce when p.Ball == null:
                if (side) { Rt = (lean + dir * (5 + u * 4), top + 5 + u * 3); L = (lean + dir * (4 + u * 4), top + 6 + u * 3); } else { Rt = (3 + u, top + 6 + u * 2); L = (-4 - u, top + 6 + u * 2); }
                break;
            // (Out to the side his man is on, wherever he looks.)
            case PassKind.NoLook when p.Ball == null: { double x = way.X * (5 + 6 * u); Rt = (lean + x + 1, top + 4 + way.Y * 3); L = (lean + x - 3, top + 5 + way.Y * 3); up = !side && back; break; }
            case PassKind.Behind:
            {
                (double X, double Y) on = p.Ball is { } b ? (b.X, Math.Clamp(b.Y, top + 4, -4)) : (lean - (side ? dir * 5 : 0) + way.X * 5 * u, top + 7), off = side ? (lean + dir * 6, top + 4) : on.X > 0 ? (-half - 4, top + 4) : (half + 3, top + 4);
                (L, Rt) = side || on.X <= 0 ? (on, off) : (off, on); break;   // (from the side, the arm further from us)
            }
        }
    }
}
