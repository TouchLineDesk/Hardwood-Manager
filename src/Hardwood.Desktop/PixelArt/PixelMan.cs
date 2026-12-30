using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>What a man is doing, as a pose. The simulation decides it; the picture only strikes it.</summary>
public enum Act { Idle, Dribble, Hold, Shoot, Dunk, Layup, Pass, Guard, Contest, Block, Rebound, Cheer, Screen, Signal, Catch, Reach, Ready, Rest, Seal, Hips, Nurse, Inbound, Post, Call, Chin, Scoop, Three, Thank, Plead, Five, Stare, Bump, Slap, Euro, Hop, Fall, Dive, Box, Crash, TryThree, Good, Fist, Count, One, Halt, Way, Whirl, Twirl, Breathe }

/// <summary>One man at one moment.</summary>
/// <param name="T">Seconds into the act (a shot leaves the hand at <see cref="PixelMan.Release"/>).</param>
/// <param name="Air">How high his feet are off the floor (art pixels).</param>
/// <param name="Stride">How far his legs have turned over: it follows the distance he covers, so his feet don't skate.</param>
/// <param name="Speed">0 (standing) to 1 (a full run).</param>
/// <param name="FaceX">Which way he faces on the picture, a unit vector (x right, y towards the camera).</param>
/// <param name="Ball">Where the ball is from his feet (art pixels), when his hands are on it; for a catch or a reach, where he puts them.</param>
/// <param name="Gait">Visual run V3: his feet, for a man on the move; without it his legs follow <paramref name="Stride"/>.</param>
/// <param name="Rock">How far a bump or a man leaning on him has moved his shoulders across the picture (art pixels).</param>
/// <param name="Eyes">Where he looks, a unit vector on the picture, when it isn't the way his body faces.</param>
public readonly record struct Pose(Act Act, double T, double Air, double Stride, double Speed, double FaceX, double FaceY, (double X, double Y)? Ball = null, PixelGait? Gait = null, double Rock = 0, (double X, double Y)? Eyes = null)
{
    // Visual run V7.
    public DunkStyle Style { get; init; }
    /// <summary>One leg hurts: he is off it as soon as he is on it.</summary>
    public bool Limps { get; init; }
    /// <summary>His arm over somebody on that side of the picture (−1 or 1); 0: nobody.</summary>
    public int Over { get; init; }
    /// <summary>How much of a warm-up top he still has on: 1 all of it, 0 none.</summary>
    public double Jacket { get; init; }
    // Visual run V11.
    /// <summary>His free hand is up, for the play.</summary>
    public bool Raise { get; init; }
    /// <summary>He points somebody out: which way, a unit vector on the picture.</summary>
    public (double X, double Y)? Points { get; init; }
    /// <summary>Visual run V23: how he lets a shot go.</summary>
    public Hardwood.Core.Presentation.ShotForm Form { get; init; }
    // Visual run V24: what sort of shot or pass it is, and which way a pass goes, a unit vector on the picture.
    public ShotKind Shot { get; init; }
    public PassKind Pass { get; init; }
    public (double X, double Y) Throws { get; init; }
    // Visual run V26.
    public BlockKind Block { get; init; }
    public bool Chases { get; init; }
    /// <summary>Visual run V27: the fall or the dive he is in.</summary>
    public PixelBeats.Beat? Low { get; init; }
    /// <summary>How far into a box-out he is (0 to 1).</summary>
    public double Into { get; init; }
    /// <summary>Visual run V25: how far his body is over to one side of his feet (art pixels): the feet that are down stay, and one he lifts goes with him.</summary>
    public (double X, double Y) Sway { get; init; }
}

/// <summary>A side's clothes.</summary>
public sealed record PixelKit(uint Shirt, uint Trim, uint Number, bool Suit = false, bool Stripes = false, uint Shorts = 0)
{
    /// <summary>Visual run V7: a coach's clothes, when <see cref="Suit"/> isn't one.</summary>
    public Hardwood.Core.Jobs.CoachWear Wear { get; init; }
    /// <summary>The top a sub sits in: the shirt's colour a shade away, so it is his side's and isn't the shirt.</summary>
    public uint WarmUp => Luma(Shirt) > 0.55 ? Mix(Shirt, Trim, 0.35) : Mix(Shirt, PixelHead.Ink, 0.4);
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
public sealed partial class PixelMan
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
    /// <summary>Visual run V7: he wears the armband.</summary>
    public bool Captain { get; init; }
    /// <summary>Visual run V17: shoes for the night (<see cref="PixelWear"/>), the pin on a coach's chest, and what a man plays hurt with, which is strapped up.</summary>
    public (uint Upper, uint Sole)? NightShoes { init { if (value is { } s && !_covered) (_shoe, _sole) = s; } }
    public PixelCanvas? Pin { get; set; }
    public Hardwood.Core.Presentation.Knock? Sore { get; init; }
    /// <summary>A light round him in this colour; 0: none.</summary>
    public uint Glow { get; set; }
    /// <summary>His height in art pixels, feet to hair.</summary>
    public int Tall => _leg + _torso + PixelHead.Chin - PixelHead.Top + 3;
    /// <summary>Where his hands are at his waist and over his head, above his feet.</summary>
    public int WaistAt => _leg + 3;
    public int ReachAt => _leg + _torso + 14 + _arms;

    private readonly PixelCanvas _b = new(W, H);
    private readonly Dictionary<int, PixelCanvas> _heads = new();
    private readonly int _leg, _torso, _wide, _limb, _arms, _broad; private readonly bool _calf;
    private readonly uint _skin, _skinD, _shoe, _sole, _sock, _band, _ink; private readonly bool _covered;

    public PixelMan(PlayerLook look, PixelKit kit, int number)
    {
        Look = look; Kit = kit; Number = number < 0 ? "" : number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        double t = Math.Clamp((look.Inches - 71) / 15, 0, 1);
        _leg = 7 + R(t * 3); _torso = 7 + R(t * 2);
        _wide = Math.Min(11, 8 + (look.Build > 0.42 ? 1 : 0) + (look.Build > 0.75 ? 1 : 0) + (t > 0.72 ? 1 : 0));
        _limb = look.Build > 0.55 || t > 0.85 ? 3 : 2;
        _skin = PixelHead.SkinOf(look); _skinD = Shade(_skin);
        _covered = kit.Suit || kit.Stripes; if (!_covered) (_arms, _broad, _calf) = (look.Arms, look.Shoulders, look.BigCalves);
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
        _b.Clear(); _sub = (x - R(x), y - R(y));
        Compose(p, clock);
        _b.Outline(PixelHead.Ink); if (Glow != 0) _b.Outline(Glow);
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

    // Visual run V3: his hands go to where a pose wants them quickly, not at once, so one pose runs into the next.
    private (double X, double Y) _left, _right; private double _handsAt = -9, _ballSide; private (double X, double Y) _sub;
    /// <summary>Where his hands were drawn last, from his feet (art pixels; tests read them).</summary>
    public ((double X, double Y) Left, (double X, double Y) Right) Hands => (_left, _right);

    private void Set(double x, double y, uint c) => _b.Set(R(x) + OX, R(y) + OY, c);
    private void Box(double x, double y, int w, int h, uint c) => _b.Rect(R(x) + OX, R(y) + OY, w, h, c);
    private void Limb(double x0, double y0, double x1, double y1, uint c, int w) => _b.Line(x0 + OX, y0 + OY, x1 + OX, y1 + OY, c, w);

    private static readonly uint[] Bands = { Hex("#FFD84A"), Hex("#E2374F"), PixelHead.White };
    private static double Contrast(uint a, uint b) => PixelKit.Contrast(a, b);

    /// <summary>Visual run V7: a coach's collar, tie or zip.</summary>
    private void Casual(bool side, bool back, double top, double x1, int tw, double lean)
    {
        if (back) return; double mid = side ? x1 + tw / 2.0 + lean : -1 + lean;
        switch (Kit.Wear)
        {
            case Hardwood.Core.Jobs.CoachWear.ShirtAndTie: if (side) Box(mid + 1, top + 1, 1, _torso - 2, Kit.Trim); else { Box(mid, top, 2, 1, PixelHead.White); Box(mid, top + 1, 2, _torso - 2, Kit.Trim); } break;
            case Hardwood.Core.Jobs.CoachWear.Pullover: Box(mid - (side ? 0 : 1), top, side ? 2 : 4, 1, Shade(Kit.Shirt)); if (!side) Box(mid, top + 1, 1, 3, Kit.Trim); break;
            default: Box(mid - (side ? 0 : 1), top, side ? 2 : 4, 1, Kit.Trim); if (!side) Box(mid, top + 1, 1, 2, Shade(Kit.Shirt)); break;
        }
    }

    /// <summary>What is left of a warm-up top as he pulls it over his head: from the collar down, then a bundle in his hands.</summary>
    private void WarmTop(double left, bool side, bool back, double top, double x1, int tw, double lean, bool gait)
    {
        uint c = Kit.WarmUp, d = Shade(c); int rows = R((left - 0.35) / 0.65 * (_torso + 1));
        for (int j = 0; j < rows; j++) { double off = lean * (1 - j / (double)_torso) * (gait ? 1 : 0.6); int n = j == 0 ? 1 : 0; Box(x1 + off + n, top + j, tw - 2 * n, 1, c); Box(x1 + off + tw - 1 - n, top + j, 1, 1, d); if (!back && !side) Box(-1 + off, top + j, 1, 1, Kit.Trim); }
        if (left < 0.5) { Box(-6, top - 13, 12, 4, c); Box(-5, top - 14, 10, 1, c); Box(-6, top - 10, 12, 1, d); }
    }

    /// <summary>Visual run V17: the tape and the wrap on a hand, and the open hand itself where a gesture shows it.</summary>
    private void Strap((double X, double Y) h, double sy, bool far, bool left, Act a, (double X, double Y)? towards, bool seenFromSide)
    {
        uint tape = Look.Tone < 3 ? Hex("#3B3550") : Hex("#F4F1EA"), palm = Mix(far ? _skinD : _skin, PixelHead.White, Look.Tone > 3 ? 0.34 : 0.16); int side = left ? 1 : 2; bool high = h.Y < sy;
        if (Look.WristWrap == side || Sore == Hardwood.Core.Presentation.Knock.Arm && !left) Box(h.X, h.Y + (high ? 2 : -2), 2, 2, tape);
        if (a == Act.Three && !left) { Box(h.X - 1, h.Y, 5, 2, palm); for (int i = 0; i < 3; i++) Box(h.X - 1 + 2 * i, h.Y - 3, 1, 3, palm); return; }
        if (a == Act.Plead) { Box(h.X - (left ? 2 : 0), h.Y, 4, 1, palm); return; }
        if (a is Act.Five or Act.Thank && towards is { } to && left == (!seenFromSide && to.X < 0)) { if (a == Act.Five) Box(h.X, h.Y - 2, 3, 4, palm); else { Box(h.X, h.Y, 2, 2, palm); Box(h.X + (to.X < 0 ? -3 : 2), h.Y, 3, 1, palm); } return; }
        if (Look.TapedFingers && !left) Box(h.X, h.Y + (high ? 0 : 1), 2, 1, tape);
    }

    /// <summary>How far apart his feet are set for what he is doing (art pixels from the middle).</summary>
    public static double StandWide(Act a) => a switch { Act.Guard or Act.Screen or Act.Seal or Act.Post or Act.Call or Act.Euro => 3.2, Act.Box => 3.8, Act.Crash => 2.4, Act.Ready or Act.Chin or Act.Scoop or Act.Catch or Act.Reach or Act.Contest => 2.4, Act.Shoot or Act.Hold or Act.Dribble => 2, _ => 1.4 };

    private void Compose(in Pose p, double clock)
    {
        if (p.Low is { } down) { Tumble(p, down, clock); return; }
        bool side = IsSide(p.FaceX, p.FaceY), back = !side && p.FaceY < 0, air = p.Air > 1.5;
        int dir = p.FaceX < 0 ? -1 : 1;
        double run = Math.Clamp(p.Speed, 0, 1), ph = p.Stride, id = Look.Extras % 63;
        var a = p.Act; double t = p.T; bool warm = p.Jacket > 0.35;
        bool stance = a is Act.Guard;
        var g = p.Gait;
        double crouch = g != null ? air ? 0 : Math.Max(g.Bend, a is Act.Shoot && t < Release - 0.2 ? 2.4 * Math.Clamp((t - 0.02) / 0.12, 0, 1) : a is Act.Screen or Act.Catch or Act.Dribble ? 1 : a is Act.Scoop ? 3.6 : a is Act.Ready or Act.Seal or Act.Reach or Act.Post or Act.Call ? 2 : a is Act.Chin ? 1 : a is Act.Box ? 2.8 * p.Into : a is Act.Euro ? 1.8 : p.Pass == PassKind.Bounce ? 1.6 : 0) : stance ? 2 : a is Act.Shoot && t < Release - 0.2 ? 2 * Math.Clamp((t - 0.05) / 0.12, 0, 1) : a == Act.Screen ? 1 : 0;
        if (p.Limps && g != null && !air) crouch += g.At(0).Down && !g.At(1).Down ? 1.8 : 0.6;
        double bob = air ? 0 : g != null ? -g.Bob : run > 0.25 ? -Math.Abs(Math.Sin(ph)) * 1.4 : 0;
        double breathe = a == Act.Breathe ? -Lungs(t) : run < 0.1 && !air && Math.Sin(clock * 2.6 + id) > 0.35 ? 1 : 0;
        double hip = -_leg + crouch + bob, top = hip - _torso + breathe;
        double lean = g != null ? (air ? 0 : g.Lean) * (side ? 1 : 0.6) + p.Rock : side && !stance ? dir * run * 1.8 : 0; lean += Tilt(p, dir);
        int half = _wide / 2;
        uint legs = Kit.Legs, legsD = Shade(legs);

        // ---- legs: hip, knee, foot
        int wide = stance || a == Act.Screen ? 2 : 0;
        for (int k = 0; k < 2; k++)
        {
            int i = side ? 1 - k : g != null && !air && g.At(0).Y > g.At(1).Y ? 1 - k : k;                      // from the side, the far leg first
            bool far = side && i == 1;
            double q = ph + i * Math.PI;
            double hx = side ? (i == 1 ? 0 : -1) - _limb / 2.0 + 0.5 : i == 1 ? 1 : -_limb;
            double fx, fy = 0, kx;
            if (air)
            {
                fx = side ? hx - dir * (i == 1 ? 4 : 0) : hx + (i == 1 ? 1 : -1); fy = i == 1 ? -3 : -0.5;
                kx = side ? hx + dir * (i == 1 ? 1.5 : 1) : hx + (i == 1 ? 1 : -1);
                // Off one foot with the other knee up for a layup, both heels tucked behind him for a dunk, legs straight under a jump shot.
                if (Kicks(p, side, dir, i, hx, ref fx, ref fy, ref kx) || Strides(p, side, dir, i, hx, ref fx, ref fy, ref kx)) { }
                else if (g != null && a == Act.Layup && i == 1) { kx = hx + (side ? dir * 4 : 1.5); fx = hx + (side ? dir * 2.5 : 1.5); fy = -4.5; }
                else if (g != null && a == Act.Layup) { fx = hx - (side ? dir * 1.5 : 0); fy = 0; }
                else if (g != null && a == Act.Dunk && p.Style == DunkStyle.Hang && t > Release) { double sway = Math.Sin(t * 9 + i) * 2.5; kx = hx + (side ? dir * 1.5 : i == 1 ? 1 : -1); fx = hx + (side ? sway + dir * 1.5 : i == 1 ? 2 : -2); fy = -1.5; }
                else if (g != null && a == Act.Dunk && p.Style is DunkStyle.OneHand or DunkStyle.Windmill) { kx = hx + (side ? dir * (i == 1 ? 4 : -0.5) : i == 1 ? 2.5 : -1); fx = hx + (side ? dir * (i == 1 ? 1.5 : -4) : i == 1 ? 1.5 : -1); fy = i == 1 ? -5 : -1.5; }
                else if (g != null && a == Act.Dunk) { kx = hx + (side ? dir * 2.5 : i == 1 ? 2 : -2); fx = hx - (side ? dir * (i == 1 ? 3.5 : 1.5) : 0); fy = i == 1 ? -4 : -2; }
                else if (g != null && a == Act.Shoot) { fx = side ? hx - dir * (i == 1 ? 1.5 : 0.5) : hx; fy = i == 1 ? -0.8 : 0; kx = (hx + fx) / 2; }
            }
            else if (g != null)
            {
                // A planted foot is where he put it; his knee bends to reach it.
                var ft = g.At(i); fx = ft.X + _sub.X - _limb / 2.0 + 0.5; fy = Math.Min(3, ft.Y + _sub.Y) - ft.Lift; double stays = ft.Down ? 1 : 1 - Math.Clamp(ft.Lift / 2.5, 0, 1); fy -= p.Sway.Y * stays;
                if (!side) { double hug = i == 1 ? 1 : -_limb; hx = hug; fx = ft.X + _sub.X + (i == 1 ? 1 : -_limb) - (i == 1 ? 1 : -1) * Math.Min(1, StandWide(a)); }
                fx -= p.Sway.X * stays;
                double gone = Math.Sqrt((fx - hx) * (fx - hx) + (hip - fy) * (hip - fy)), knee = Math.Sqrt(Math.Max(0, _leg * _leg - gone * gone)) / 2;
                kx = (hx + fx) / 2 + (side ? dir * Math.Min(3.2, 0.3 + knee) : (i == 1 ? 1 : -1) * Math.Min(1.2, knee * 0.5));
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
            if (_calf) { double cy = (ky + fy) / 2 - 1.5; Box((kx + fx) / 2 + (side ? dir > 0 ? -1 : _limb : i == 1 ? _limb : -1), cy, 1, 3, calf); }
            if (!covered) Box(fx, fy - 2 - Look.SockHigh, _limb, Look.SockHigh, far ? Shade(_sock) : _sock);
            if (!covered && Look.Pads > (i == 0 ? 0 : 1)) Box(kx - (dir < 0 && side ? 1 : 0), ky, _limb + (side ? 1 : 0), 2, Hex("#24202E"));
            // Visual run V17: a brace on one ankle, laced in white.
            if (!covered && i == 1 && (Look.AnkleBrace || Sore == Hardwood.Core.Presentation.Knock.Leg)) { uint lace = Hex("#D9D5E2"), hold = Hex("#2E2A3C"); Box(fx, fy - 5, _limb, 3, far ? Shade(hold) : hold); Box(fx, fy - 4, _limb, 1, far ? Shade(lace) : lace); }
            // The shoe: two rows and a pale sole.
            int toe = side ? 1 : 0; if (g != null && !air && !covered && fy > 0) fy = R(fy);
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
        double sy = top + 1, reach = top - 13, swing = g != null ? g.Swing * Math.Clamp(g.Speed / 13, 0, 1) : Math.Sin(ph) * run;
        double pump = g == null || air ? 0 : g.Kind switch { Gait.Jog => 0.6, Gait.Run => 0.9, Gait.Sprint => 1.2, _ => 0 };
        (double X, double Y) L, Rt;                        // his left and right on the picture
        double ex = half + 2;                              // elbows out from the body, as he runs
        double arm = g != null ? -swing : swing;            // (his arms go against his legs)
        if (side) { L = (-arm * 6 * dir + lean, top + 6 - Math.Abs(swing) * 2.5); Rt = (arm * 6 * dir + lean, top + 6 - Math.Abs(swing) * 2.5); }
        else { L = (-ex - 1, top + 6 - Math.Max(0, arm) * 4 + run); Rt = (ex, top + 6 - Math.Max(0, -arm) * 4 + run); }
        if (pump > 0)
        {
            // Running: elbows bent, the fists going from the hip to the chest against his legs.
            if (side) { Rt = (lean + dir * (1.5 - swing * 5.5), top + 4.5 + Math.Min(0, swing) * 3.5 + Math.Max(0, swing) * 0.5); L = (lean + dir * (1.5 + swing * 5.5), top + 4.5 - Math.Max(0, swing) * 3.5 - Math.Min(0, swing) * 0.5); }
            else { L = (-ex, top + 5 + swing * 3 * pump); Rt = (ex - 1, top + 5 - swing * 3 * pump); }
        }
        else if (g is { Kind: Gait.Back }) { L = side ? (lean + dir * 4, top + 5 + swing) : (-ex - 2, top + 4 - swing); Rt = side ? (lean + dir * 3, top + 4 - swing) : (ex + 1, top + 4 + swing); }
        var ball = p.Ball; bool up = Signs(p, side, half, top, reach, lean, dir, clock, ref L, ref Rt);
        switch (a)
        {
            case Act.Dribble when ball is { } b:
            {
                // (It never crosses his number.) The hand on the ball's side dribbles it, and goes with it to the top of the bounce; the other arm keeps his man off.
                if (g == null || _ballSide == 0) _ballSide = 1;
                if (g != null && !side && Math.Abs(b.X) > 1.5) _ballSide = Math.Sign(b.X);
                if (g != null && side) _ballSide = p.T < -1 ? -1 : p.T > 1 ? 1 : _ballSide;      // (which side of him it is on, across the floor)
                var on = (g != null && !side && !back ? _ballSide * Math.Max(half - 1, Math.Abs(b.X)) : b.X, Math.Clamp(b.Y - 4, top + 3, top + 8));   var off = side ? (dir * 4 + lean, top + 4) : _ballSide > 0 ? (-ex - 1, top + 4) : (ex, top + 4);
                if (_ballSide > 0) (Rt, L) = (on, off); else (L, Rt) = (on, off);
                break;
            }
            // Visual run V11: backing his man in, the ball low on the far side of him and the other arm keeping him off; asking for it, a hand up where he wants it.
            case Act.Post when ball is { } b:
            {
                int on = Math.Abs(b.X) > 1 ? Math.Sign(b.X) : 1; (double X, double Y) hand = (b.X, Math.Clamp(b.Y - 4, top + 3, top + 9)), off = side ? (lean - dir * 6, top + 4) : (on > 0 ? -ex - 3 : ex + 2, top + 3);
                if (on > 0) (Rt, L) = (hand, off); else (L, Rt) = (hand, off); break;
            }
            case Act.Call: { bool right = p.FaceX >= 0; up = true; (double X, double Y) high = (side ? lean + dir * 9 : right ? half + 5 : -half - 6, reach + 3 + (Math.Sin(clock * 9) > 0 ? 1 : 0)), low = side ? (lean - dir * 6, top + 5) : (right ? -ex - 3 : ex + 2, top + 5); if (right) (Rt, L) = (high, low); else (L, Rt) = (high, low); break; }
            case Act.Chin when ball is { } b: Rt = (b.X + 2.5, b.Y); L = (b.X - 3.5, b.Y); break;
            case Act.Scoop when ball is { } b: { double q = Math.Max(1, Math.Sqrt(b.X * b.X)), near = Math.Min(q, 8) * Math.Sign(b.X); Rt = (near + 2, Math.Clamp(b.Y, top + 4, -4)); L = (near - 3, Math.Clamp(b.Y, top + 4, -4)); break; }
            case Act.Inbound: up = t > -0.24; if (ball is { } ib) { Rt = (ib.X + 2.5, ib.Y + 1); L = (ib.X - 3.5, ib.Y + 1); } else if (side) { Rt = (lean + dir * 8, top - 5 + t * 14); L = (lean + dir * 7, top - 4 + t * 14); } else { Rt = (half + 2, top - (back ? 9 : 5) + t * 14); L = (-half - 3, top - (back ? 9 : 5) + t * 14); } break;
            case Act.Twirl when ball is { } b: Rt = (b.X + 2.5, 1 - WaistAt); L = (b.X - 3.5, 1 - WaistAt); break;
            case Act.Hold or Act.Breathe or Act.Euro or Act.Hop when ball is { } b:
                Rt = (b.X + 2.5, b.Y); L = (b.X - 3.5, b.Y); break;
            case Act.Shoot:
            {
                double u = Math.Clamp((t - 0.1) / (Release - 0.18), 0, 1), y0 = top + 5 - u * 17;
                if (side) { Rt = (dir * (5 + u * 3), y0); L = (dir * (4 + u * 2), y0 + 2); } else { Rt = (half + 1 + u * 2, y0); L = (-half - 2 - u, y0 + (t > Release ? 4 : 1)); }
                if (t <= Release && ball is { } sb && u > 0.4) { Rt = (sb.X + (side ? -dir : 2.5), sb.Y + 3); L = (sb.X - (side ? dir * 2 : 3.5), sb.Y + 4); }
                if (p.Form is Hardwood.Core.Presentation.ShotForm.High or Hardwood.Core.Presentation.ShotForm.Low && (t > Release || ball == null)) { double lift = PixelForms.Lift(p.Form) * u; Rt = (Rt.X + (side && lift < 0 ? dir * 2 : 0), Rt.Y - lift); L = (L.X, L.Y - lift); }
                if (t > Release) { Rt = (Rt.X + (side ? dir * 2 : 0), Rt.Y + 1); }   // the wrist follows through
                up = u > 0.5; break;
            }
            case Act.Dunk when g != null:
            {
                // Visual run V7: the hand goes with the ball until it is through, then the rim or the follow-through.
                bool two = p.Style is DunkStyle.TwoHand or DunkStyle.Hang; up = true;
                var h = ball ?? (dir * 7, top - 7 + Math.Min(8, (t - Release) * 14)); Rt = (h.X - dir * 2, h.Y + (ball != null && t < Release ? 3 : 1));
                L = two ? (Rt.X + (side ? dir * 3 : -5), Rt.Y + 1) : p.Style == DunkStyle.Reverse ? (dir * 6, top + 3) : (-dir * 7, top + 1);
                break;
            }
            case Act.Dunk or Act.Layup:
            {
                double u = Math.Clamp(t / Release, 0, 1);
                Rt = (dir * (4 + u * 5), top + 3 - u * 16); L = a == Act.Dunk ? (-dir * 6, top + 2) : (dir * 3, top + 4 - u * 5); up = true;
                if (ball is { } db) Rt = (db.X - dir * 2, db.Y + 3);
                break;
            }
            case Act.Pass when t < 0 && ball is { } pb: Rt = (pb.X + 2.5, pb.Y); L = (pb.X - 3.5, pb.Y); break;
            case Act.Pass:
            {
                double u = Math.Clamp(t / 0.07, 0, 1); if (g != null && side) { Rt = (lean + dir * (4 + u * 6), top + 2 + u); L = (lean + dir * (4 + u * 5), top + 3 + u); break; }
                if (side) { Rt = (dir * (4 + u * 5), top + 3); L = (dir * (4 + u * 5), top + 4.5); } else { Rt = (3, top + 4 - (back ? 3 : 0) * u); L = (-4, top + 4 - (back ? 3 : 0) * u); }
                break;
            }
            case Act.Guard: { double w = Math.Sin(clock * 6 + id) * 1.3; L = (-half - 6, top + 1 + w); Rt = (half + 5, top + 1 - w);
                // From the side: a hand at the ball, the other low behind it, his weight on his toes.
                if (g != null) { if (side) { Rt = (lean + dir * 8, top + 1 - w); L = (lean - dir * 5, top + 5 + w); } else { L = (lean - half - 6, top + 3 + w); Rt = (lean + half + 5, top + 2 - w); } }
                break; }
            case Act.Contest: up = true; Rt = side ? (dir * 9, reach + 1) : (dir > 0 ? 9 : 10, reach + 1); L = side ? (-dir * 4, top + 4) : (-half - 5, top + 3); break;
            case Act.Block: up = true; Rt = side ? (dir * 10, reach - 1) : (10, reach - 1); L = side ? (-dir * 5, top + 1) : (-half - 5, top); Blocks(p, side, dir, half, top, reach, lean, ref L, ref Rt); break;
            case Act.Rebound: up = true; Rt = (9, reach); L = (-11, reach); if (ball is { } r) { Rt = (r.X + 3, r.Y); L = (r.X - 5, r.Y); } break;
            case Act.Cheer: { up = true; double w = Math.Sin(clock * 11 + id) > 0 ? 2 : 0; Rt = (10, reach + 2 + w); L = (-12, reach + 4 - w); break; }
            case Act.Signal: up = true; Rt = (9, reach); break;
            case Act.Catch when ball is { } cb: { double q = Math.Max(1, Math.Sqrt(cb.X * cb.X + cb.Y * cb.Y)), l = 8; Rt = (lean + cb.X / q * l + 2, top + 4 + cb.Y / q * 5); L = (lean + cb.X / q * l - 3, top + 4 + cb.Y / q * 5); up = !side && back; break; }
            case Act.Reach when ball is { } rb: { double q = Math.Max(1, Math.Sqrt(rb.X * rb.X + rb.Y * rb.Y)), u = Math.Sin(Math.PI * Math.Clamp((t + 0.22) / 0.47, 0, 1)); Rt = (lean + rb.X / q * (3 + 8 * u), top + 5 + rb.Y / q * 4 * u); L = side ? (lean - dir * 4, top + 3) : (rb.X > 0 ? -ex - 3 : lean - 3, top + 3); if (!side && rb.X < 0) (L, Rt) = (Rt, (ex + 2, top + 3)); break; }
            // Visual run V17: a hand high with three fingers up; palms out to the referee; a hand held out to a man, the other on the ball if he has it.
            case Act.Three: { up = true; double w = Math.Sin(clock * 9) > 0 ? 1 : 0; Rt = side ? (lean + dir * 9, reach - 1 + w) : (half + 6, reach - 1 + w); break; }
            case Act.Plead: { double shrug = 1.5 * Math.Max(0, Math.Sin(t * 7)); L = side ? (lean + dir * 6, top + 5 - shrug) : (-half - 7, top + 4 - shrug); Rt = side ? (lean + dir * 8, top + 4 - shrug) : (half + 6, top + 4 - shrug); break; }
            case Act.Five or Act.Thank when p.Points is { } to5:
            {
                // (Held well out to that side of him, so it shows; the arm nearer the one watching, when he is seen from the side.)
                double out5 = (to5.X < 0 ? -1 : 1) * Math.Max(0.8, Math.Abs(to5.X)); up = a == Act.Five; (double X, double Y) far5 = a == Act.Five ? (lean + out5 * 12, top - 11 + to5.Y * 2) : (lean + out5 * 13, top + 1 + to5.Y * 5);
                if (!side && to5.X < 0) { L = far5; if (ball is { } b5) Rt = (b5.X + 2, b5.Y); } else { Rt = far5; if (ball is { } b6) L = (b6.X - 3, b6.Y); }
                break;
            }
            // Visual run V19: his arms loose at his sides and his chest out; the same with his fists back, as he jumps into a man; a hand held out to those coming the other way (low to a man nearer us, high to one further off).
            case Act.Stare: L = side ? (lean - dir * 1.5, top + 8) : (-half - 4, top + 7); Rt = side ? (lean + dir * 1.5, top + 8) : (half + 3, top + 7); break;
            case Act.Bump: L = side ? (lean - dir * 6, top + 3) : (-half - 5, top + 3); Rt = side ? (lean - dir * 5, top + 6) : (half + 4, top + 3); break;
            case Act.Slap: { bool low = p.Points is not { Y: < 0 }; up = !low; double beat = Math.Sin(clock * 9 + id) > 0 ? 1 : 0; Rt = (lean + dir * 8, low ? top + 7 - beat : top - 5 + beat); L = (lean - dir * 2, top + 7); break; }
            case Act.Ready: L = side ? (lean + dir * 4, hip + 2) : (-half - 1, hip + 2); Rt = side ? (lean + dir * 3, hip + 3) : (half, hip + 2); break;
            case Act.Rest: L = side ? (lean + dir * 1, hip - 0.5) : (-half - 1, hip - 0.5); Rt = side ? (lean - dir * 0.5, hip - 0.5) : (half, hip - 0.5); break;
            case Act.Hips: L = side ? (lean - dir * 1.5, hip - 1) : (-half - 1, hip - 1.5); Rt = side ? (lean + dir * 1, hip - 1) : (half, hip - 1.5); break;
            case Act.Nurse: L = side ? (lean + dir * 4, top + 6) : (0, top + 6); Rt = side ? (lean + dir * 5, top + 5) : (2, top + 5); break;
            case Act.Seal: L = (-half - 6, top + 5); Rt = (half + 5, top + 5); break;
            case Act.Screen: Rt = (-1.5, top + 5); L = (0.5, top + 5); break;
        }
        Lets(p, side, back, dir, half, top, reach, lean, ref L, ref Rt, ref up); Boxes(p, side, dir, half, top, reach, lean, ref L, ref Rt, ref up);
        // Visual run V7: pulling the warm-up top over his head; a hand on the leg that hurts; an arm over the man helping him.
        if (p.Jacket is > 0 and < 1) { double off = 1 - p.Jacket; up = true; L = (-3, top + _torso - off * (_torso + 14)); Rt = (2, top + _torso - off * (_torso + 14)); }
        if (p.Limps && ball == null && a is Act.Idle or Act.Rest or Act.Hips) { if (side) Rt = (lean + dir * 2, hip + 2.5); else L = (-half, hip + 2.5); }
        if (p.Raise && a is Act.Dribble or Act.Hold && !(p.Jacket is > 0 and < 1)) { up = true; if (a == Act.Hold || _ballSide > 0) L = (side ? lean - dir * 8 : -half - 5, reach + 2); else Rt = (side ? lean - dir * 8 : half + 4, reach + 2); }
        if (p.Points is { } show && ball == null && a is not (Act.Five or Act.Thank or Act.Slap or Act.Way)) { (double X, double Y) far = (lean + show.X * 11, top + 2 + show.Y * 5); if (show.X < 0) L = far; else Rt = far; }
        if (_arms != 0 && ball == null && pump == 0 && p.Jacket == 0 && a is Act.Idle or Act.Guard or Act.Contest or Act.Block or Act.Cheer or Act.Stare or Act.Three or Act.Call) (L, Rt) = (Longer(L, side ? lean : -half - 1, sy), Longer(Rt, side ? lean : half, sy));
        if (p.Over != 0) { if (p.Over > 0) Rt = (half + 6, top + 1); else L = (-half - 7, top + 1); }

        if (g != null)
        {
            double since = clock - _handsAt, tau = ball != null || a is Act.Shoot or Act.Dunk or Act.Layup ? 0.018 : 0.045, k = since is < 0 or > 0.3 ? 1 : 1 - Math.Exp(-since / tau); _handsAt = clock;
            _left = (_left.X + (L.X - _left.X) * k, _left.Y + (L.Y - _left.Y) * k); _right = (_right.X + (Rt.X - _right.X) * k, _right.Y + (Rt.Y - _right.Y) * k); (L, Rt) = (_left, _right);
        }
        double lx0 = side ? lean * (g != null ? 1 : 0.6) - 0.5 : -half - 1 + (g != null ? lean : 0), rx0 = side ? lean * (g != null ? 1 : 0.6) - 0.5 : -half + _wide - 1 + (g != null ? lean : 0); int broad = side || p.Jacket > 0 ? 0 : _broad; lx0 -= broad; rx0 += broad;
        (double X, double Y, uint On)? band = null; var said = p.Points;
        void Arm(double x0, (double X, double Y) h, bool far, bool left)
        {
            uint skin = far ? _skinD : _skin;
            uint coat = far ? Shade(Kit.WarmUp) : Kit.WarmUp; bool polo = Kit.Suit && Kit.Wear == Hardwood.Core.Jobs.CoachWear.Polo;
            uint sl = warm ? coat : polo ? skin : Kit.Suit || Kit.Stripes ? (far ? Shade(Kit.Shirt) : Kit.Shirt) : Look.Sleeves > (left ? 0 : 1) ? Cloth(Look.SleeveInk) : skin;
            double mx = (x0 + h.X) / 2 + (side ? -dir * 1.2 : left ? -1.2 : 1.2), my = (sy + h.Y) / 2 + (h.Y < sy - 4 ? 0 : 0.8);
            if (g != null && pump > 0 && a == Act.Idle && side) (mx, my) = (x0 - dir * 2.4 + (h.X - x0) * 0.35, sy + 3.6);      // the elbow stays behind him
            else if (a == Act.Chin && !side) (mx, my) = (x0 + (left ? -4.5 : 4.5), sy + 2);   // the elbows out
            else if (a == Act.Box) (mx, my) = Elbow(side, dir, left, x0, sy);
            else if (a == Act.Hips) (mx, my) = side ? (x0 - dir * 4, sy + 3.5) : (x0 + (left ? -4 : 4), sy + 3.5);
            else if (a == Act.Rest) (mx, my) = side ? (x0 - dir * 3, sy + 3) : (x0 + (left ? -3 : 3), sy + 3);
            Limb(x0, sy, mx, my, polo ? far ? Shade(Kit.Shirt) : Kit.Shirt : sl, 2); Limb(mx, my, h.X, h.Y, sl, 2);
            if (Captain && !left && !warm) band = ((x0 + mx) / 2, (sy + my) / 2 + 0.5, sl);
            if (warm) { Box(h.X, h.Y, 2, 2, Mix(skin, PixelHead.White, 0.06)); if (a == Act.Whirl) Shows(h, a, far, left, said, clock); return; }
            if (!_covered && sl == skin && Look.Ink > (left ? 1 : 0)) { Set(mx, my, _ink); Set(mx + 1, my - 1, _ink); Set((mx + h.X) / 2, (my + h.Y) / 2, _ink); Set((x0 + mx) / 2 + 1, (sy + my) / 2 + 1, _ink); }
            if (!_covered && sl == skin && !left && Look.Elbow) Box(mx, my - 1, 2, 3, far ? Shade(Cloth(Look.SleeveInk)) : Cloth(Look.SleeveInk));
            if (!_covered && Look.Undershirt) Limb(x0, sy, (x0 + mx) / 2, (sy + my) / 2, far ? Shade(Cloth(Look.SleeveInk)) : Cloth(Look.SleeveInk), 2);
            if (!Kit.Suit && !Kit.Stripes) { Box(x0, sy - 1, 2, 2, far ? Shade(Kit.Shirt) : Kit.Shirt); if (Look.Wristband) Box(h.X, h.Y + (h.Y < sy ? 2 : -1), 2, 1, Kit.Trim); }
            Box(h.X, h.Y, 2, 2, Mix(skin, PixelHead.White, 0.06)); if (!_covered) Strap(h, sy, far, left, a, said, side); if (a >= Act.TryThree) Shows(h, a, far, left, said, clock);
        }
        if (back && ball != null && a is Act.Euro or Act.Hop or Act.Hold or Act.Chin or Act.Post or Act.Scoop or Act.Twirl or Act.Breathe) { Arm(lx0, L, false, true); Arm(rx0, Rt, false, false); }   // in front of him, so behind his body
        else { Arm(lx0, L, side, true); if ((up || back) && a != Act.Slap) Arm(rx0, Rt, false, false); }

        // ---- the shirt
        int tw = side ? Math.Max(6, _wide - 2) : _wide; double x1 = side ? -tw / 2.0 : -half;
        uint sh = Kit.Shirt, shD = Shade(sh), shL = Lit(sh, 0.12);
        for (int j = 0; j <= _torso; j++)
        {
            double off = lean * (1 - j / (double)_torso) * (g != null ? 1 : 0.6); int n = j == 0 ? 1 : 0; if (broad > 0 && j < 3) n--; else if (broad < 0 && j == 0) n++;
            Box(x1 + off + n, top + j, tw - 2 * n, 1, sh);
            if (j > 0) Set(x1 + off + Math.Min(0, n), top + j, shL);
            Box(x1 + off + tw - 1 - n, top + j, 1, 1, shD);
        }
        if (Kit.Suit && Kit.Wear != Hardwood.Core.Jobs.CoachWear.Suit) Casual(side, back, top, x1, tw, side ? lean * (g != null ? 1 : 0.6) : lean);
        else if (Kit.Suit)
        {
            if (!side && !back) { Box(-1, top, 2, _torso - 1, PixelHead.White); Box(-1, top + 1, 1, _torso - 2, Kit.Trim); Box(0, top + 1, 1, _torso - 3, Kit.Trim); }
        }
        else if (Kit.Stripes) { for (int i = 1; i < tw; i += 2) Box(x1 + i, top + 1, 1, _torso, PixelHead.Ink); }
        else
        {
            Box(x1, top + _torso, tw, 1, Kit.Trim);
            if (!side)
            {
                if (!back) { double n = g != null ? lean : 0; Box(-1.0 + (_wide % 2) * 0.5 - 0.5 + n, top, 3, 1, _skinD); Set(-2 + n, top, Kit.Trim); Set(2 - (_wide % 2 == 0 ? 1 : 0) + n, top, Kit.Trim); }
                int nw = PixelFont.Width(Number);
                PixelFont.Draw(_b, Number, OX + R(x1 + (g != null ? lean * 0.6 : 0)) + (tw - nw + (tw % 2 == nw % 2 ? 0 : 1)) / 2, OY + R(top) + (_torso > 7 ? 2 : 1), Kit.Number);
            }
            else Box(x1 + tw / 2.0 - 1 + lean * 0.3, top + 2, 1, _torso - 2, Kit.Trim);
        }
        if (p.Jacket > 0) WarmTop(p.Jacket, side, back, top, x1, tw, lean, g != null);

        // ---- the head
        var (ex0, ey0) = p.Eyes ?? (p.FaceX, p.FaceY); bool sideHead = p.Eyes is { } ? IsSide(ex0, ey0) : side, backHead = !sideHead && ey0 < 0; int faces = p.Eyes is { } ? ex0 < 0 ? -1 : 1 : dir;
        int look = sideHead ? 0 : Math.Abs(ex0) > 0.3 ? faces : 0;
        bool blink = a == Act.Breathe && t is > 0.12 and < 0.75 || Math.Sin(clock * 1.1 + id * 2.3) > 0.985, shout = a is Act.Cheer or Act.Dunk or Act.Block or Act.Three or Act.Bump or Act.Whirl;
        var head = Head(sideHead ? HeadView.Side : backHead ? HeadView.Back : HeadView.Front, backHead ? 0 : look, blink, shout);
        double nod = g != null ? 0 : run > 0.4 && !air && Math.Sin(ph * 2) > 0.6 ? 1 : 0;
        int hy = OY + R(top + nod) - PixelHead.Chin, hx0 = OX + R(lean) - PixelHead.W / 2 + (side ? (dir > 0 ? 0 : 0) : back ? 0 : 0);
        _b.Blit(head, hx0, hy, flip: sideHead && faces < 0);

        if (!up && !back || a == Act.Slap) Arm(rx0, Rt, false, false);
        if (Pin is { } pin && Kit.Suit && !side && !back) _b.Blit(pin, OX + R(lean) + 2, OY + R(top) + 1);   // (over a folded arm)
        // Visual run V11: from the side, an arm held up in front of him is in front of his face, not behind his hair.
        if (side && up && a == Act.Inbound) { Arm(lx0 + dir * 1.5, L, true, true); Arm(rx0 + dir * 1.5, Rt, false, false); }
        else if (side && a == Act.Call) Arm(lx0 + dir * 1.5, dir > 0 ? Rt : L, false, dir < 0);
        else if (side && up && InFront(p)) Arm(rx0 + dir * 1.5, Rt, false, false);
        // The armband, over the shirt's edge: in the colour that shows best on his arm and beside the shirt.
        if (band is { } tape)
        {
            uint cloth = Bands.MaxBy(c => Math.Min(Contrast(c, tape.On), Contrast(c, sh))); double bx = side ? tape.X - 1 : tape.X + 1;   // (clear of his number)
            Box(bx, tape.Y - 0.5, 3, 3, cloth); Box(bx, tape.Y + 1.5, 3, 1, Shade(cloth, 0.8));
        }
    }
}
