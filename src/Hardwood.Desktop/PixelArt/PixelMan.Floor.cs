using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V27: a man going down, on the floor and getting up, always from the side; and the arms of two men at a box-out.</summary>
public sealed partial class PixelMan
{
    /// <summary>How long his legs and his back are (art pixels).</summary>
    public (int Leg, int Back) Built => (_leg, _torso);

    /// <summary>Draws a body from its joints instead of from the way he stands.</summary>
    private void Tumble(in Pose p, PixelBeats.Beat low, double clock)
    {
        var (b, way) = PixelContact.At(low, low.At + p.T, _leg, _torso); int dir = way < 0 ? -1 : 1; double turn = Math.Max(0.25, Math.Abs(way)) * dir, a = b.Back * Math.PI / 180, sin = Math.Sin(a), cos = Math.Cos(a);
        (double X, double Y) P(double x, double y) => (x * turn, -y); var hip = P(b.HipX, b.HipY); var neck = P(b.HipX + sin * _torso, b.HipY + cos * _torso);
        // His hands: at the ball while he has it; thrown out after it once it is gone.
        var (near, far) = (P(b.Hand1X, b.Hand1Y), P(b.Hand2X, b.Hand2Y));
        if (p.Ball is { } q) (near, far) = ((q.X - 1 + dir, q.Y + 3), (q.X - 1 + dir * 2, q.Y - 1)); else if (low.Act == Act.Dive && p.T > PixelContact.Kneels && p.T < low.End - low.At + 0.1) (near, far) = ((neck.X + dir * 9, neck.Y + 2), (neck.X + dir * 8, neck.Y + 3));
        double since = clock - _handsAt, k = since is < 0 or > 0.3 ? 1 : 1 - Math.Exp(-since / (p.Ball != null ? 0.018 : 0.03)); _handsAt = clock;
        // (The hand further from us is his left on the picture: the same two a man on his feet has.)
        _left = (_left.X + (far.X - _left.X) * k, _left.Y + (far.Y - _left.Y) * k); _right = (_right.X + (near.X - _right.X) * k, _right.Y + (near.Y - _right.Y) * k); (far, near) = (_left, _right);

        void Leg((double X, double Y) knee, (double X, double Y) foot, bool back)
        {
            int i = back ? 1 : 0; bool tights = Look.Tights > i; uint Far(uint c) => back ? Shade(c) : c; uint calf = tights ? Far(Cloth(Look.TightsInk)) : back ? _skinD : _skin, cloth = Far(Kit.Legs); double hx = hip.X - _limb / 2.0, kx = knee.X - _limb / 2.0, fx = foot.X - _limb / 2.0;
            Limb(hx, hip.Y, kx, knee.Y, calf, _limb); Limb(kx, knee.Y, fx, foot.Y - 2, calf, _limb);
            double dx = foot.X - knee.X, dy = foot.Y - knee.Y, far1 = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)); if (Look.SockHigh > 0) Limb(fx - dx / far1 * Look.SockHigh, foot.Y - 2 - dy / far1 * Look.SockHigh, fx, foot.Y - 2, Far(_sock), _limb);
            if (Look.Pads > i) Box(kx, knee.Y - 1, _limb + 1, 2, Hex("#24202E"));
            // (Shorts to the knee, the club's trim at the hem.)
            Limb(hx, hip.Y, hx + (kx - hx) * 0.7, hip.Y + (knee.Y - hip.Y) * 0.7, cloth, _limb + 1); Box(hx + (kx - hx) * 0.8, hip.Y + (knee.Y - hip.Y) * 0.8, _limb + 1, 1, Kit.Trim);
            double sx = dir < 0 ? fx - 1 : fx; Box(sx, foot.Y - 2, _limb + 1, 2, Far(_shoe)); Box(sx, foot.Y, _limb + 1, 1, Far(_sole));
        }
        void Arm((double X, double Y) h, bool back)
        {
            uint skin = back ? _skinD : _skin, sl = Look.Sleeves > (back ? 1 : 0) ? back ? Shade(Cloth(Look.SleeveInk)) : Cloth(Look.SleeveInk) : skin; double x0 = neck.X - sin * dir - 1, y0 = neck.Y + 1, mx = (x0 + h.X) / 2 - dir, my = (y0 + h.Y) / 2 + 1;
            Limb(x0, y0, mx, my, sl, 2); Limb(mx, my, h.X, h.Y, sl, 2); Box(x0, y0 - 1, 2, 2, back ? Shade(Kit.Shirt) : Kit.Shirt); Box(h.X, h.Y, 2, 2, Mix(skin, PixelHead.White, 0.06));
        }
        Leg(P(b.Knee2X, b.Knee2Y), P(b.Foot2X, b.Foot2Y), true); Arm(far, true); Leg(P(b.Knee1X, b.Knee1Y), P(b.Foot1X, b.Foot1Y), false);
        // The shirt, along his back: a light edge, a dark one, the stripe down his side and the hem.
        double half = Math.Max(6, _wide - 2) / 2.0; uint light = Lit(Kit.Shirt, 0.12), dark = Shade(Kit.Shirt);
        for (double j = 0; j <= _torso; j += 0.5) for (double i = -half; i < half; i += 0.5)
        {
            double cx = hip.X + (neck.X - hip.X) * j / _torso + cos * i * dir, cy = hip.Y + (neck.Y - hip.Y) * j / _torso + sin * i; if (j > _torso - 1 && Math.Abs(i) > half - 1) continue;
            Set(cx, cy, j < 1 ? Kit.Trim : i < -half + 1 ? dark : i >= half - 1 ? light : Math.Abs(i) < 0.6 && j < _torso - 1 ? Kit.Trim : Kit.Shirt);
        }
        var head = Head(HeadView.Side, 0, false, low.Act == Act.Fall && p.T is > -0.2 and < 0.2);
        _b.Blit(head, OX + R(neck.X + sin * dir * 4) - PixelHead.W / 2, OY + R(neck.Y + (1 - cos) * 4) - PixelHead.Chin, flip: dir < 0); Arm(near, false);
    }

    /// <summary>His arms with his man on his back, elbows out and hands up; or a hand on the back of the man who has him boxed out and the other up for the ball.</summary>
    private static void Boxes(in Pose p, bool side, int dir, int half, double top, double reach, double lean, ref (double X, double Y) L, ref (double X, double Y) Rt, ref bool up)
    {
        if (p.Act == Act.Box) { up = !side; if (side) { Rt = (lean + dir * 3, top); L = (lean + dir * 6, top + 1); } else { L = (-half - 3, top - 2); Rt = (half + 2, top - 2); } }
        else if (p.Act == Act.Crash)
        {
            up = true; (double X, double Y) on = side ? (lean + dir * 7, top + 3) : (dir * 3, top + 3), high = side ? (lean + dir * 3, reach + 5) : (-dir * (half + 4), reach + 4);
            if (side || dir > 0) (Rt, L) = side ? (on, high) : (on, high); else (L, Rt) = (on, high);
        }
    }
    /// <summary>Where the elbow is as he holds his man off: out and back.</summary>
    private static (double X, double Y) Elbow(bool side, int dir, bool left, double x0, double sy) => side ? (x0 + (left ? dir * 3 : -dir * 5), sy + 2) : (x0 + (left ? -5 : 5), sy + 1.5);
}
