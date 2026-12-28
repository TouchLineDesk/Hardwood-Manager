using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>What a man is doing, as a pose. The simulation decides it; the picture only strikes it.</summary>
public enum Act { Idle, Dribble, Hold, Shoot, Dunk, Layup, Pass, Guard, Contest, Block, Rebound, Cheer, Screen, Signal }

/// <summary>One man at one moment.</summary>
/// <param name="T">Seconds into the act (a shot leaves the hand at <see cref="PixelMan.Release"/>).</param>
/// <param name="Air">How high his feet are off the floor (art pixels).</param>
/// <param name="Stride">How far his legs have turned over: it follows the distance he covers, so his feet don't skate.</param>
/// <param name="Speed">0 (standing) to 1 (a full run).</param>
/// <param name="FaceX">Which way he faces on the picture, a unit vector (x right, y towards the camera).</param>
/// <param name="Ball">Where the ball is from his feet (art pixels), when his hands are on it.</param>
public readonly record struct Pose(Act Act, double T, double Air, double Stride, double Speed, double FaceX, double FaceY, (double X, double Y)? Ball = null);

/// <summary>A side's clothes.</summary>
public sealed record PixelKit(uint Shirt, uint Trim, uint Number, bool Suit = false, bool Stripes = false, uint Shorts = 0)
{
    public uint Legs => Shorts == 0 ? Shirt : Shorts;
    /// <summary>How well one colour reads on another (WCAG, 1 to 21).</summary>
    public static double Contrast(uint a, uint b) { double x = Lin(a) + 0.05, y = Lin(b) + 0.05; return Math.Max(x, y) / Math.Min(x, y); }
    private static double Lin(uint c) { double F(uint v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); } return 0.2126 * F(c >> 16 & 255) + 0.7152 * F(c >> 8 & 255) + 0.0722 * F(c & 255); }
    /// <summary>Visual run V2: white or near-black, whichever reads better on a colour (always 4:1 or more).</summary>
    public static uint InkOn(uint colour) => Contrast(PixelHead.White, colour) >= Contrast(PixelHead.Ink, colour) ? PixelHead.White : PixelHead.Ink;

    /// <summary>The number shows on the shirt: the trim if it reads, else white or near-black.</summary>
    public static PixelKit Of(uint shirt, uint trim)
    {
        uint plain = Luma(shirt) > 0.55 ? Hex("#15111D") : PixelHead.White;
        return new PixelKit(shirt, Contrast(shirt, trim) >= 1.35 ? trim : plain, Contrast(shirt, trim) >= 3.2 ? trim : plain);
    }
}

/// <summary>
/// Visual run V1 (Danny's Dec 27 samples): a player in pixels: a big head with a real face, a short sturdy body in his club's kit, a dark line round him. His size comes
/// from his height and weight and the rest from his <see cref="PlayerLook"/>. No UI types; it draws at whole pixels.
/// </summary>
public sealed class PixelMan
{
    /// <summary>When a shot leaves the hand, seconds into <see cref="Act.Shoot"/>, <see cref="Act.Layup"/> and <see cref="Act.Dunk"/>.</summary>
    public const double Release = 0.5;
    private const int W = 64, H = 76, OX = 32, OY = 62;
    /// <summary>The shoes' colour ways; 0 stands for the club's shirt, 1 for its trim.</summary>
    private static readonly uint[] Shoes = { PixelHead.White, PixelHead.White, PixelHead.White, Hex("#24202E"), Hex("#24202E"), 0, 0, 1, Hex("#E2374F"), Hex("#3FB6E0"), Hex("#F0C53A"), Hex("#E26AA6"), Hex("#7BD65A"), Hex("#8A5BD6"), Hex("#F58A2E"), Hex("#BFC7D6") };
    private static readonly uint[] Accents = { 1, 1, 0, Hex("#24202E"), PixelHead.White, Hex("#E8752A"), Hex("#7BD65A"), Hex("#3FB6E0") };

    public PlayerLook Look { get; }
    public PixelKit Kit { get; }
    public string Number { get; }
    /// <summary>His height in art pixels, feet to hair.</summary>
    public int Tall => _leg + _torso + PixelHead.Chin - PixelHead.Top + 3;
    /// <summary>Where his hands are at his waist and over his head, above his feet.</summary>
    public int WaistAt => _leg + 3;
    public int ReachAt => _leg + _torso + 14;

    private readonly PixelCanvas _b = new(W, H);
    private readonly Dictionary<int, PixelCanvas> _heads = new();
    private readonly int _leg, _torso, _wide, _limb;
    private readonly uint _skin, _skinD, _shoe, _sole, _sock, _band, _ink; private readonly bool _covered;

    public PixelMan(PlayerLook look, PixelKit kit, int number)
    {
        Look = look; Kit = kit; Number = number < 0 ? "" : number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        double t = Math.Clamp((look.Inches - 71) / 15, 0, 1);
        _leg = 7 + R(t * 3); _torso = 7 + R(t * 2);
        _wide = Math.Min(11, 8 + (look.Build > 0.42 ? 1 : 0) + (look.Build > 0.75 ? 1 : 0) + (t > 0.72 ? 1 : 0));
        _limb = look.Build > 0.55 || t > 0.85 ? 3 : 2;
        _skin = PixelHead.SkinOf(look); _skinD = Shade(_skin);
        _covered = kit.Suit || kit.Stripes;
        uint Colour(uint c) => c == 0 ? kit.Shirt : c == 1 ? kit.Trim : c;
        _shoe = _covered ? Hex("#24202E") : Colour(Shoes[look.Shoe]); _sole = _covered ? Mix(_shoe, PixelHead.White, 0.4) : Colour(Accents[look.ShoeAccent]);
        if (_sole == _shoe) _sole = Mix(_shoe, Luma(_shoe) > 0.5 ? PixelHead.Ink : PixelHead.White, 0.55);
        _ink = Mix(_skin, Hex("#1C2438"), look.Tone > 5 ? 0.62 : 0.5); _sock = look.Sock == 0 ? kit.Trim : PixelHead.White;
        _band = _covered ? 0 : BandOf(look, kit);
    }

    public static uint BandOf(PlayerLook look, PixelKit kit) => look.Headband switch { 1 => kit.Trim, 2 => PixelHead.White, 3 => Hex("#24202E"), _ => 0 };
    private uint Cloth(int which) => which == 0 ? Hex("#24202E") : which == 1 ? Hex("#ECE9F0") : Kit.Trim;

    private PixelCanvas Head(HeadView v, int look, bool blink, bool shout)
    {
        int key = (int)v * 16 + (look + 1) * 4 + (blink ? 2 : 0) + (shout ? 1 : 0);
        return _heads.TryGetValue(key, out var c) ? c : _heads[key] = PixelHead.Draw(Look, v, look, blink, shout, _band);
    }

    public static bool IsSide(double fx, double fy) => Math.Abs(fx) > Math.Abs(fy) * 0.8;

    /// <summary>Draws him with his feet at (x, y).</summary>
    public void Draw(PixelCanvas to, double x, double y, in Pose p, double clock, double dim = 1)
    {
        _b.Clear();
        Compose(p, clock);
        _b.Outline(PixelHead.Ink);
        to.Blit(_b, R(x) - OX, R(y) - OY - R(p.Air), dim: dim);
    }

    /// <summary>His reflection in the polished floor, faint.</summary>
    public void Reflect(PixelCanvas to, double x, double y, double air, Func<int, int, bool> onFloor)
    {
        int X = R(x) - OX, Y = R(y) + R(air) + 1;
        for (int j = 0; j < 14; j++) for (int i = 0; i < W; i++)
        {
            uint c = _b.Get(i, OY - j); if (c == 0) continue;
            int u = X + i, v = Y + j;
            if (onFloor(u, v)) to.Set(u, v, Mix(to.Get(u, v), c, 0.17 - j * 0.009));
        }
    }

    private void Set(double x, double y, uint c) => _b.Set(R(x) + OX, R(y) + OY, c);
    private void Box(double x, double y, int w, int h, uint c) => _b.Rect(R(x) + OX, R(y) + OY, w, h, c);
    private void Limb(double x0, double y0, double x1, double y1, uint c, int w) => _b.Line(x0 + OX, y0 + OY, x1 + OX, y1 + OY, c, w);

    private void Compose(in Pose p, double clock)
    {
        bool side = IsSide(p.FaceX, p.FaceY), back = !side && p.FaceY < 0, air = p.Air > 1.5;
        int dir = p.FaceX < 0 ? -1 : 1;
        double run = Math.Clamp(p.Speed, 0, 1), ph = p.Stride, id = Look.Extras % 63;
        var a = p.Act; double t = p.T;
        bool stance = a is Act.Guard;
        double crouch = stance ? 2 : a is Act.Shoot && t < Release - 0.2 ? 2 * Math.Clamp((t - 0.05) / 0.12, 0, 1) : a == Act.Screen ? 1 : 0;
        double bob = !air && run > 0.25 ? -Math.Abs(Math.Sin(ph)) * 1.4 : 0;
        double breathe = run < 0.1 && !air && Math.Sin(clock * 2.6 + id) > 0.35 ? 1 : 0;
        double hip = -_leg + crouch + bob, top = hip - _torso + breathe;
        double lean = side && !stance ? dir * run * 1.8 : 0;
        int half = _wide / 2;
        uint legs = Kit.Legs, legsD = Shade(legs);

        // ---- legs: hip, knee, foot
        int wide = stance || a == Act.Screen ? 2 : 0;
        for (int k = 0; k < 2; k++)
        {
            int i = side ? 1 - k : k;                      // from the side, the far leg first
            bool far = side && i == 1;
            double q = ph + i * Math.PI;
            double hx = side ? (i == 1 ? 0 : -1) - _limb / 2.0 + 0.5 : i == 1 ? 1 : -_limb;
            double fx, fy = 0, kx;
            if (air)
            {
                fx = side ? hx - dir * (i == 1 ? 4 : 0) : hx + (i == 1 ? 1 : -1); fy = i == 1 ? -3 : -0.5;
                kx = side ? hx + dir * (i == 1 ? 1.5 : 1) : hx + (i == 1 ? 1 : -1);
            }
            else if (side && !stance) { fx = hx + Math.Sin(q) * 5.2 * run; fy = -Math.Max(0, Math.Cos(q)) * 3.6 * run; kx = (hx + fx) / 2 + dir * (0.4 + run * 1.4); }
            else { fx = hx + (i == 1 ? wide : -wide); fy = -Math.Max(0, Math.Sin(q)) * 3 * run; kx = (hx + fx) / 2 + (i == 1 ? 1 : -1) * (wide > 0 ? 1 : 0); }
            double ky = (hip + fy) / 2;
            uint skin = far ? _skinD : _skin, cloth = far ? legsD : legs, shoe = far ? Shade(_shoe) : _shoe;
            bool covered = Kit.Suit || Kit.Stripes;
            bool tights = Look.Tights > (i == 0 ? 0 : 1); uint calf = covered ? cloth : tights ? far ? Shade(Cloth(Look.TightsInk)) : Cloth(Look.TightsInk) : skin;
            Limb(hx, hip, kx, ky, covered ? cloth : tights ? calf : skin, _limb);
            Limb(kx, ky, fx, fy - 2, calf, _limb);
            if (!covered && !tights && Look.Calves) Limb((kx + fx) / 2, (ky + fy) / 2, fx, fy - 2, far ? Shade(Cloth(Look.TightsInk)) : Cloth(Look.TightsInk), _limb);
            if (!covered) Box(fx, fy - 2 - Look.SockHigh, _limb, Look.SockHigh, far ? Shade(_sock) : _sock);
            if (!covered && Look.Pads > (i == 0 ? 0 : 1)) Box(kx - (dir < 0 && side ? 1 : 0), ky, _limb + (side ? 1 : 0), 2, Hex("#24202E"));
            // The shoe: two rows and a pale sole.
            int toe = side ? 1 : 0;
            double sx = side && dir < 0 ? fx - toe - 0 : fx;
            Box(sx, fy - 2, _limb + (side ? 0 : 0), 1, shoe); Box(sx, fy - 1, _limb + toe, 1, shoe); Box(sx, fy, _limb + toe, 1, far ? Shade(_sole) : _sole);
            // Shorts to the knee, with the club's trim at the hem.
            int len = Math.Max(3, (int)Math.Ceiling(_leg * 0.5));
            if (!covered)
                for (int j = 0; j < len; j++)
                {
                    double u = j / (double)Math.Max(1, len) * 0.9, lx = hx + (kx - hx) * Math.Min(1, u * 1.4);
                    int w = _limb + 1; double left = side ? lx - 0.5 : i == 1 ? lx - (j < 2 ? 1 : 0) : lx - 1;
                    Box(left, hip + j, w, 1, j == len - 1 ? Kit.Trim : cloth);
                    if (!side && i == 1 && j < len - 1) Set(left + w - 1, hip + j, legsD);
                }
        }

        // ---- where the hands go
        double sy = top + 1, reach = top - 13, swing = Math.Sin(ph) * run;
        (double X, double Y) L, Rt;                        // his left and right on the picture
        double ex = half + 2;                              // elbows out from the body, as he runs
        if (side) { L = (-swing * 6 * dir + lean, top + 6 - Math.Abs(swing) * 2.5); Rt = (swing * 6 * dir + lean, top + 6 - Math.Abs(swing) * 2.5); }
        else { L = (-ex - 1, top + 6 - Math.Max(0, swing) * 4 + run); Rt = (ex, top + 6 - Math.Max(0, -swing) * 4 + run); }
        var ball = p.Ball; bool up = false;
        switch (a)
        {
            case Act.Dribble when ball is { } b:
                Rt = (b.X, Math.Min(b.Y - 4, top + 8)); if (side) L = (dir * 3 + lean, top + 5); break;
            case Act.Hold when ball is { } b:
                Rt = (b.X + 2.5, b.Y); L = (b.X - 3.5, b.Y); break;
            case Act.Shoot:
            {
                double u = Math.Clamp((t - 0.1) / (Release - 0.18), 0, 1), y0 = top + 5 - u * 17;
                if (side) { Rt = (dir * (5 + u * 3), y0); L = (dir * (4 + u * 2), y0 + 2); } else { Rt = (half + 1 + u * 2, y0); L = (-half - 2 - u, y0 + (t > Release ? 4 : 1)); }
                if (t <= Release && ball is { } sb && u > 0.4) { Rt = (sb.X + (side ? -dir : 2.5), sb.Y + 3); L = (sb.X - (side ? dir * 2 : 3.5), sb.Y + 4); }
                if (t > Release) { Rt = (Rt.X + (side ? dir * 2 : 0), Rt.Y + 1); }   // the wrist follows through
                up = u > 0.5; break;
            }
            case Act.Dunk or Act.Layup:
            {
                double u = Math.Clamp(t / Release, 0, 1);
                Rt = (dir * (4 + u * 5), top + 3 - u * 16); L = a == Act.Dunk ? (-dir * 6, top + 2) : (dir * 3, top + 4 - u * 5); up = true;
                if (ball is { } db) Rt = (db.X - dir * 2, db.Y + 3);
                break;
            }
            case Act.Pass:
            {
                double u = Math.Clamp(t / 0.1, 0, 1);
                if (side) { Rt = (dir * (4 + u * 5), top + 3); L = (dir * (4 + u * 5), top + 4.5); } else { Rt = (3, top + 4 - (back ? 3 : 0) * u); L = (-4, top + 4 - (back ? 3 : 0) * u); }
                break;
            }
            case Act.Guard: { double w = Math.Sin(clock * 6 + id) * 1.3; L = (-half - 6, top + 1 + w); Rt = (half + 5, top + 1 - w); break; }
            case Act.Contest: up = true; Rt = side ? (dir * 9, reach + 1) : (dir > 0 ? 9 : 10, reach + 1); L = side ? (-dir * 4, top + 4) : (-half - 5, top + 3); break;
            case Act.Block: up = true; Rt = side ? (dir * 10, reach - 1) : (10, reach - 1); L = side ? (-dir * 5, top + 1) : (-half - 5, top); break;
            case Act.Rebound: up = true; Rt = (9, reach); L = (-11, reach); if (ball is { } r) { Rt = (r.X + 3, r.Y); L = (r.X - 5, r.Y); } break;
            case Act.Cheer: { up = true; double w = Math.Sin(clock * 11 + id) > 0 ? 2 : 0; Rt = (10, reach + 2 + w); L = (-12, reach + 4 - w); break; }
            case Act.Signal: up = true; Rt = (9, reach); break;
            case Act.Screen: Rt = (-1.5, top + 5); L = (0.5, top + 5); break;
        }

        double lx0 = side ? lean * 0.6 - 0.5 : -half - 1, rx0 = side ? lean * 0.6 - 0.5 : -half + _wide - 1;
        void Arm(double x0, (double X, double Y) h, bool far, bool left)
        {
            uint skin = far ? _skinD : _skin;
            uint sl = Kit.Suit || Kit.Stripes ? (far ? Shade(Kit.Shirt) : Kit.Shirt) : Look.Sleeves > (left ? 0 : 1) ? Cloth(Look.SleeveInk) : skin;
            double mx = (x0 + h.X) / 2 + (side ? -dir * 1.2 : left ? -1.2 : 1.2), my = (sy + h.Y) / 2 + (h.Y < sy - 4 ? 0 : 0.8);
            Limb(x0, sy, mx, my, sl, 2); Limb(mx, my, h.X, h.Y, sl, 2);
            if (!_covered && sl == skin && Look.Ink > (left ? 1 : 0)) { Set(mx, my, _ink); Set(mx + 1, my - 1, _ink); Set((mx + h.X) / 2, (my + h.Y) / 2, _ink); Set((x0 + mx) / 2 + 1, (sy + my) / 2 + 1, _ink); }
            if (!_covered && sl == skin && !left && Look.Elbow) Box(mx, my - 1, 2, 3, far ? Shade(Cloth(Look.SleeveInk)) : Cloth(Look.SleeveInk));
            if (!_covered && Look.Undershirt) Limb(x0, sy, (x0 + mx) / 2, (sy + my) / 2, far ? Shade(Cloth(Look.SleeveInk)) : Cloth(Look.SleeveInk), 2);
            if (!Kit.Suit && !Kit.Stripes) { Box(x0, sy - 1, 2, 2, far ? Shade(Kit.Shirt) : Kit.Shirt); if (Look.Wristband) Box(h.X, h.Y + (h.Y < sy ? 2 : -1), 2, 1, Kit.Trim); }
            Box(h.X, h.Y, 2, 2, Mix(skin, PixelHead.White, 0.06));
        }
        if (back && ball != null && a is Act.Hold) { Arm(lx0, L, false, true); Arm(rx0, Rt, false, false); }   // in front of him, so behind his body
        else { Arm(lx0, L, side, true); if (up || back) Arm(rx0, Rt, false, false); }

        // ---- the shirt
        int tw = side ? Math.Max(6, _wide - 2) : _wide; double x1 = side ? -tw / 2.0 : -half;
        uint sh = Kit.Shirt, shD = Shade(sh), shL = Lit(sh, 0.12);
        for (int j = 0; j <= _torso; j++)
        {
            double off = lean * (1 - j / (double)_torso) * 0.6; int n = j == 0 ? 1 : 0;
            Box(x1 + off + n, top + j, tw - 2 * n, 1, sh);
            if (j > 0) Set(x1 + off, top + j, shL);
            Box(x1 + off + tw - 1 - n, top + j, 1, 1, shD);
        }
        if (Kit.Suit)
        {
            if (!side && !back) { Box(-1, top, 2, _torso - 1, PixelHead.White); Box(-1, top + 1, 1, _torso - 2, Kit.Trim); Box(0, top + 1, 1, _torso - 3, Kit.Trim); }
        }
        else if (Kit.Stripes) { for (int i = 1; i < tw; i += 2) Box(x1 + i, top + 1, 1, _torso, PixelHead.Ink); }
        else
        {
            Box(x1, top + _torso, tw, 1, Kit.Trim);
            if (!side)
            {
                if (!back) { Box(-1.0 + (_wide % 2) * 0.5 - 0.5, top, 3, 1, _skinD); Set(-2, top, Kit.Trim); Set(2 - (_wide % 2 == 0 ? 1 : 0) + 0, top, Kit.Trim); }
                int nw = PixelFont.Width(Number);
                PixelFont.Draw(_b, Number, OX + R(x1) + (tw - nw + (tw % 2 == nw % 2 ? 0 : 1)) / 2, OY + R(top) + (_torso > 7 ? 2 : 1), Kit.Number);
            }
            else Box(x1 + tw / 2.0 - 1 + lean * 0.3, top + 2, 1, _torso - 2, Kit.Trim);
        }

        // ---- the head
        int look = side ? 0 : Math.Abs(p.FaceX) > 0.3 ? dir : 0;
        bool blink = Math.Sin(clock * 1.1 + id * 2.3) > 0.985, shout = a is Act.Cheer or Act.Dunk or Act.Block;
        var head = Head(side ? HeadView.Side : back ? HeadView.Back : HeadView.Front, back ? 0 : look, blink, shout);
        double nod = run > 0.4 && !air && Math.Sin(ph * 2) > 0.6 ? 1 : 0;
        int hy = OY + R(top + nod) - PixelHead.Chin, hx0 = OX + R(lean) - PixelHead.W / 2 + (side ? (dir > 0 ? 0 : 0) : back ? 0 : 0);
        _b.Blit(head, hx0, hy, flip: side && dir < 0);

        if (!up && !back) Arm(rx0, Rt, false, false);
    }
}
