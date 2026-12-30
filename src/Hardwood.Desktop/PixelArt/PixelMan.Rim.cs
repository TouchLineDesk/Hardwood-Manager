namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V26: how a man looks as he goes up for a lob, and as he swats a shot, tips it or pins it on the glass.</summary>
public sealed partial class PixelMan
{
    /// <summary>His legs in the air: stretched out in a stride as he runs a shot down; the legs of a man reaching as high as he can otherwise.</summary>
    private static bool Strides(in Pose p, bool side, int dir, int i, double hx, ref double fx, ref double fy, ref double kx)
    {
        if (p.Act != Act.Block || p.Block == BlockKind.None) return false;
        if (p.Chases) { if (side) (kx, fx, fy) = i == 1 ? (hx + dir * 4, hx + dir * 3, -4.5) : (hx - dir * 2, hx - dir * 6, -2.5); else (kx, fx, fy) = i == 1 ? (hx + 2, hx + 1.5, -5) : (hx - 1, hx - 2.5, -1); return true; }
        (kx, fx, fy) = i == 1 ? (hx + (side ? dir * 1.5 : 1), hx - (side ? dir * 1.5 : 0), -2.5) : (hx, hx - (side ? dir * 0.5 : 0), 0); return true;
    }

    /// <summary>His hands: one at the ball until it is gone, and what the arm does then.</summary>
    /// <param name="ball">Where the ball is from his feet, brought to within an arm's length.</param>
    private static void Blocks(in Pose p, bool side, int dir, int half, double top, double reach, double lean, ref (double X, double Y) L, ref (double X, double Y) Rt)
    {
        if (p.Block == BlockKind.None) return;
        double t = p.T, hold = p.Block == BlockKind.Pin ? PixelRim.Holds : 0.03, after = Math.Clamp((t - hold) / 0.14, 0, 1), on = p.Ball is { } b0 && Math.Abs(b0.X) > 2 ? Math.Sign(b0.X) : dir; (double X, double Y) at = (lean + on * 9, reach - 1);
        if (p.Ball is { } b && t <= hold)
        {
            // (Within an arm's length of his shoulder.)
            double dx = b.X - lean, dy = b.Y - (top + 1), far = Math.Sqrt(dx * dx + dy * dy), k = Math.Min(1, 17 / Math.Max(1, far)), near = Math.Clamp((t + 0.24) / 0.16, 0, 1); at = (at.X + (lean + dx * k - at.X) * near, at.Y + (Math.Min(top + 1 + dy * k, top - 6) - at.Y) * near);
        }
        else at = p.Block switch { BlockKind.Swat => (lean + on * (10 + 2 * Math.Sin(Math.PI * after)), reach + 1 + 13 * after), BlockKind.Tip => (lean + on * 8, reach - 1 + 3 * after), _ => (lean + on * 10, reach + 1 + 6 * after) };
        (double X, double Y) other = p.Chases ? (lean - on * (side ? 7 : half + 5), top + 3) : p.Block == BlockKind.Tip ? (lean + (side ? on * 3 : -on * (half + 3)), top - 3) : (lean - on * (side ? 5 : half + 5), top + 1);
        if (side || on > 0) (Rt, L) = (at, other); else (L, Rt) = (at, other);
    }
}
