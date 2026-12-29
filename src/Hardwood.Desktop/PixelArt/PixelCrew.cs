using Hardwood.Core.Graphics;
using Hardwood.Core.Portraits;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V2: a cheerleader in the club's colours: on one knee while the ball is in play, up and dancing for a basket or a stoppage.</summary>
public sealed class PixelCheer
{
    public const int W = 34, H = 46, Foot = 43;
    private readonly PixelCanvas?[] _art = new PixelCanvas?[6];
    private readonly PlayerLook _look; private readonly uint _top, _trim, _pom; private readonly bool _man; private readonly int _seed;
    public double X { get; } public double Y { get; }

    public PixelCheer(double x, double y, uint colour, uint trim, int seed)
    {
        (X, Y, _top, _trim, _seed) = (x, y, colour, trim, seed); _man = seed % 7 == 3; _pom = Luma(trim) > 0.3 ? trim : PixelHead.White;
        var groups = new[] { Core.Model.Ethnicity.African, Core.Model.Ethnicity.Caucasian, Core.Model.Ethnicity.SouthAmerican, Core.Model.Ethnicity.African, Core.Model.Ethnicity.SpanMed, Core.Model.Ethnicity.Asian, Core.Model.Ethnicity.CentralEuropean };
        _look = PlayerLook.Of(7_600_000 + seed, groups[seed % groups.Length], 24, _man ? 183 : 168, _man ? 80 : 60) with { Beard = BeardCut.None, Dye = -1, DyedTips = false, Gear = 0 };
        if (!_man) _look = _look with { Cut = (seed / 3 % 3) switch { 0 => HairCut.Bun, 1 when _look.Tone > 3 => HairCut.Curls, _ => HairCut.Long } };
    }

    /// <summary>0 kneeling, 1 standing, 2 arms up, 3 and 4 the two halves of a dance step, 5 in the air.</summary>
    public int PoseAt(double joy, bool dance, double clock)
    {
        int beat = (int)Math.Floor(clock * 2.6);
        if (joy > 0.8) return (beat + _seed) % 2 == 0 ? 5 : 2;
        if (joy > 0.12) return beat % 2 == 0 ? 2 : 3 + beat / 2 % 2;
        return dance ? (beat % 8) switch { 0 or 2 => 3, 1 or 3 => 4, 4 or 6 => 2, _ => 1 } : 0;
    }

    public void Draw(PixelCanvas to, double joy, bool dance, double clock)
    {
        int p = PoseAt(joy, dance, clock); var a = _art[p] ??= Make(p);
        for (int j = -1; j <= 1; j++) for (int i = -6; i <= 6; i++) to.Dim(R(X) + i, R(Y) + j, 0.7);
        to.Blit(a, R(X) - W / 2, R(Y) - Foot - (p == 5 ? 4 : 0), dim: 0.95);
    }

    private PixelCanvas Make(int p)
    {
        var c = new PixelCanvas(W, H); const int mid = W / 2; uint skin = PixelHead.SkinOf(_look), skinD = Shade(skin), shoe = PixelHead.White;
        bool kneel = p == 0; int top = kneel ? 27 : 23, hip = top + 8, sway = p == 3 ? -1 : p == 4 ? 1 : 0;
        // Legs, then the skirt (or trousers), then the top with a chevron.
        if (kneel) { c.Rect(mid - 4, hip + 3, 3, 4, skin); c.Rect(mid - 4, hip + 6, 4, 2, shoe); c.Rect(mid + 1, hip + 4, 4, 3, skinD); c.Rect(mid + 4, hip + 5, 4, 2, shoe); }
        else foreach (int s in new[] { -1, 1 })
        {
            int x = mid + (s < 0 ? -4 : 1) + sway, foot = p == 5 ? s * 3 : p is 3 or 4 && s == sway ? s * 2 : 0;
            for (int j = 0; j < 10; j++) c.Rect(x + foot * j / 9, hip + 2 + j, 3, 1, _man ? _top : s < 0 ? skin : skinD);
            c.Rect(x + foot, hip + 10, 3, 1, _trim); c.Rect(x + foot, hip + 11, 4, 2, shoe);
        }
        if (!_man) { for (int j = 0; j < 4; j++) for (int i = -4 - j / 2; i <= 4 + j / 2; i++) c.Set(mid + i + sway, hip + j, (i + 20) % 3 == 0 ? _trim : j == 3 ? Shade(_top) : _top); }
        c.Rect(mid - 4 + sway, top, 8, 8, _top); c.Rect(mid + 3 + sway, top + 1, 1, 7, Shade(_top)); for (int i = 0; i < 4; i++) { c.Set(mid - 4 + i + sway, top + 2 + i, _trim); c.Set(mid + 3 - i + sway, top + 2 + i, _trim); }
        c.Blit(PixelHead.Draw(_look, HeadView.Front, sway, false, p is 2 or 5), mid - 9 + sway, top - 18);
        if (!_man) { c.Rect(mid + 3 + sway, top - 13, 4, 2, _pom); c.Set(mid + 4 + sway, top - 12, _trim); }
        // Arms and pom-poms.
        (int X, int Y) l = p switch { 0 => (-7, top + 6), 1 => (-8, top + 5), 3 => (-13, top - 9), 4 => (-12, top + 2), _ => (-11, top - 10) }, r = p switch { 0 => (6, top + 6), 1 => (7, top + 5), 3 => (11, top + 2), 4 => (12, top - 9), _ => (10, top - 10) };
        foreach (var (s, h) in new[] { (-1, l), (1, r) })
        {
            int x0 = mid + (s < 0 ? -5 : 4) + sway; c.Line(x0, top + 1, mid + h.X, h.Y, s < 0 ? skin : skinD, 2); c.Rect(x0, top, 2, 2, _top);
            c.Oval(mid + h.X + 0.5, h.Y, 3.6, 3.2, _pom); for (int i = 0; i < 9; i++) c.Set(mid + h.X - 2 + i * 5 % 6, h.Y - 2 + i * 7 % 5, i % 2 == 0 ? _top : Lit(_pom, 0.4));
        }
        c.Outline(PixelHead.Ink); return c;
    }
}

/// <summary>Visual run V2: the club's mascot: one costume body in the club's shirt under a head of its kind. All original drawings.</summary>
public sealed partial class PixelMascot
{
    public const int W = 52, H = 60, Foot = 56;
    private readonly PixelCanvas?[] _art = new PixelCanvas?[4];
    private readonly uint _shirt, _trim; private readonly string _code, _emblem; private readonly bool _hat;
    public MascotKind Kind { get; } public double X { get; } public double Y { get; }
    /// <param name="art">Visual run V5: the club's emblem for the shirt ("": its letters). <paramref name="hat"/>: in a winter hat.</param>
    public PixelMascot(MascotKind kind, double x, double y, uint shirt, uint trim, string code, string art = "", bool hat = false) { (Kind, X, Y, _shirt, _trim, _code, _emblem, _hat) = (kind, x, y, shirt, trim, PixelFont.Plain(code), art, hat); }

    public void Draw(PixelCanvas to, double joy, bool dance, double clock)
    {
        bool beat = Math.Sin(clock * (joy > 0.2 ? 12 : 6)) > 0, up = joy > 0.12 || dance; int p = up ? beat ? 2 : 3 : Math.Sin(clock * 0.7) > 0.55 ? beat ? 1 : 0 : 0;
        double x = X + Math.Sin(clock * 0.5) * 7, hop = joy > 0.4 && beat ? 4 : 0; var a = _art[p] ??= Make(p);
        for (int j = -2; j <= 2; j++) for (int i = -10 + Math.Abs(j) * 2; i <= 10 - Math.Abs(j) * 2; i++) to.Dim(R(x) + i, R(Y) + j, 0.68);
        to.Blit(a, R(x) - W / 2, R(Y - hop) - Foot);
    }

    /// <summary>Visual run V15: him standing still in one of his four poses (3: both arms up), with nothing under his feet: the campus statue is cast from it.</summary>
    public PixelCanvas Still(int pose) => Make(pose);

    private static string FurOf(MascotKind k) => k switch
    {
        MascotKind.Cat => "#E59A3C", MascotKind.Bear => "#7A5236", MascotKind.Dog => "#C9A67C", MascotKind.Wolf => "#8C93A3", MascotKind.Fox => "#D9642C", MascotKind.Eagle => "#6B4630", MascotKind.Owl => "#A07B52", MascotKind.Bull => "#6A3F2C", MascotKind.Ram => "#E6E0D6", MascotKind.Horse => "#9A6238",
        MascotKind.Deer => "#B57C46", MascotKind.Gator => "#5E9A45", MascotKind.Fish => "#6FA3C4", MascotKind.Knight => "#B9C0CF", MascotKind.Miner => "#E3B08A", MascotKind.Tree => "#2F7A48", MascotKind.Otter => "#7A5236", MascotKind.Crab => "#D8432F", MascotKind.Star => "#FFC933", MascotKind.Robot => "#9FA9BC", MascotKind.Turtle => "#7FB04A", MascotKind.Dragon => "#4FA58C", _ => NewFur(k),
    };

    private PixelCanvas Make(int p)
    {
        var c = new PixelCanvas(W, H); const int mid = W / 2; uint fur = Kind == MascotKind.Songbird ? ClubTone : Hex(FurOf(Kind)), fd = Shade(fur), fl = Lit(fur, 0.3), ink = PixelHead.Ink, white = PixelHead.White, cream = Hex("#F6E6CC"), gold = Hex("#F2C230");
        void E(double x, double y, double a, double b, uint k, bool lit = true) { c.Oval(mid + x, y, a, b, k); if (lit) for (int j = (int)(y - b); j <= y + b; j++) for (int i = (int)(a * 0.45); i <= a; i++) if (c.Get(R(mid + x) + i, j) == k && i * i / (a * a) + (j - y) * (j - y) / (b * b) <= 1) c.Set(R(mid + x) + i, j, Shade(k, 0.86)); }
        void B(int x, int y, int w, int h, uint k) => c.Rect(mid + x, y, w, h, k);
        const int foot = Foot, body = 41, head = 23;
        // The tail behind, the legs and big feet.
        if (Kind is MascotKind.Cat or MascotKind.Fox or MascotKind.Wolf or MascotKind.Otter or MascotKind.Dog or MascotKind.Horse) { for (int i = 0; i < 9; i++) E(9 + i * 0.9, 50 - i * 1.6, Kind is MascotKind.Fox or MascotKind.Wolf ? 3 : 1.6, 2, fd, false); if (Kind == MascotKind.Fox) E(17, 36, 2.4, 2.6, white, false); }
        if (Kind is MascotKind.Gator or MascotKind.Dragon) for (int i = 0; i < 9; i++) E(8 + i, 52 - i * 0.7, 3.4 - i * 0.3, 2.4, fd, false);
        if (Kind == MascotKind.Turtle) E(0, body, 12.5, 11, Hex("#8A6A3A"));
        Behind(c);
        foreach (int s in new[] { -1, 1 }) { B(s < 0 ? -7 : 2, 49, 5, 6, Human ? Trousers : Kind is MascotKind.Miner or MascotKind.Knight or MascotKind.Star ? Hex("#33507A") : fd); B(s < 0 ? -9 : 2, foot - 3, 8, 4, Kind is MascotKind.Star ? white : Beaked || Kind is MascotKind.Eagle or MascotKind.Owl ? gold : Human || Kind is MascotKind.Miner or MascotKind.Tree ? Hex("#4A3222") : fur); }
        // The arms: down, one waving, both up.
        void Arm(int s, int lift)
        {
            for (int i = 0; i <= 9; i++) E(s * (8 + i * 0.75), 37 + (lift == 0 ? i * 0.8 : -i * lift / 9.0), 2.2, 2.2, Human || Kind == MascotKind.Miner ? _shirt : fur, false);
            double X = s * 15.5, Y = 37 + (lift == 0 ? 8 : -lift);
            if (Kind == MascotKind.Crab) { E(X, Y - 2, 5, 5, fur); B(R(X) - 1, R(Y) - 8, 2, 6, 0); }
            else if (Winged || Kind is MascotKind.Eagle or MascotKind.Owl) for (int i = 0; i < 3; i++) B(R(X) - 2 + i * s, R(Y) - 2 + i * 2, 5, 2, i % 2 == 0 ? fd : fl);
            else E(X, Y, 3.2, 3.2, Kind is MascotKind.Star or MascotKind.Miner or MascotKind.Robot ? white : fur, false);
        }
        Arm(-1, p == 2 ? 13 : p == 3 ? 9 : 0); Arm(1, p == 1 ? 13 : p == 2 ? 9 : p == 3 ? 13 : 0);
        // The club's shirt.
        E(0, body, 9.6, 9.4, _shirt); B(-9, 47, 19, 2, _trim); B(-6, 32, 3, 5, _trim); B(4, 32, 3, 5, _trim);
        if (_emblem.Length > 0) { var (ei, ea) = PixelIcon.Inks(_shirt, _trim); PixelIcon.Draw(c, _emblem, mid - 5, 35, 11, ei, ea); } else { int w = PixelFont.Width(_code); PixelFont.Draw(c, _code, mid - w / 2, 40, PixelKit.InkOn(_shirt)); }
        void Eyes(int d, int y, int ew = 3, int eh = 4) { foreach (int s in new[] { -1, 1 }) { int x = s < 0 ? -d - ew + 1 : d; B(x, y, ew, eh, white); B(x + (s < 0 ? 1 : 0), y + 1, 2, eh - 1, ink); c.Set(mid + x + (s < 0 ? 1 : 0), y + 1, white); } }
        void Ears(double x, double y, double a, uint inner) { foreach (int s in new[] { -1, 1 }) { E(s * x, y, a, a, fur, false); E(s * x, y, a - 1.6, a - 1.6, inner, false); } }
        void Points(int x, int tall, uint inner) { foreach (int s in new[] { -1, 1 }) for (int j = 0; j < tall; j++) { B(s * x - j / 2, head - 8 - tall + j + 3, j + 1, 1, fur); if (j > 3) B(s * x - j / 4, head - 8 - tall + j + 3, j / 2, 1, inner); } }
        void Snout(uint k, double a = 5.5, double b = 4) { E(0, head + 4, a, b, k); B(-2, head + 1, 5, 3, ink); B(0, head + 4, 1, 3, ink); B(-3, head + 6, 7, 1, ink); }
        switch (Kind)
        {
            case MascotKind.Cat: Points(7, 7, cream); E(0, head, 10, 9, fur); for (int i = 0; i < 3; i++) { B(-10, head - 3 + i * 3, 4, 1, Hex("#5A3218")); B(7, head - 3 + i * 3, 4, 1, Hex("#5A3218")); B(-1, head - 9 + i * 2, 3 - i % 2, 1, Hex("#5A3218")); } Snout(cream, 5, 3.4); Eyes(3, head - 4); break;
            case MascotKind.Bear: Ears(8, head - 7, 3.6, cream); E(0, head, 10, 9, fur); Snout(cream); Eyes(3, head - 4); break;
            case MascotKind.Dog: E(0, head, 9.4, 9, fur); foreach (int s in new[] { -1, 1 }) E(s * 10, head + 1, 3, 7, Hex("#7A5236"), false); B(-9, head - 5, 7, 7, Hex("#7A5236")); Snout(cream, 6, 4.6); Eyes(3, head - 4); B(1, head + 7, 3, 3, Hex("#E2606E")); break;
            case MascotKind.Wolf: case MascotKind.Fox: Points(7, 9, Kind == MascotKind.Fox ? ink : Hex("#4B5060")); E(0, head, 10, 8, fur); E(-6, head + 4, 4, 4, white, false); E(6, head + 4, 4, 4, white, false); Snout(white, 4, 3.6); Eyes(3, head - 4); break;
            case MascotKind.Eagle: E(0, head, 9, 9, white); for (int i = 0; i < 4; i++) B(-6 + i * 4, head - 12 + i % 2, 2, 5, white); for (int j = 0; j < 7; j++) B(-3 + j / 2, head + j, 7 - j, 1, j > 4 ? Hex("#C98414") : gold); Eyes(3, head - 4); B(-7, head - 6, 5, 1, ink); B(3, head - 6, 5, 1, ink); break;
            case MascotKind.Owl: Points(7, 6, fd); E(0, head, 10, 9.4, fur); foreach (int s in new[] { -1, 1 }) { E(s * 4.5, head - 1, 4.4, 4.4, cream, false); E(s * 4.5, head - 1, 2.2, 2.2, ink, false); c.Set(mid + s * 4 + (s < 0 ? -1 : 0), head - 2, white); } B(-1, head + 2, 3, 4, gold); break;
            case MascotKind.Bull: foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 7; i++) E(s * (9 + i * 0.8), head - 5 - i, 2.2 - i * 0.2, 1.8, cream, false); E(s * 10, head - 1, 3, 1.8, fd, false); } E(0, head, 9, 9, fur); E(0, head - 7, 5, 3, fd, false); E(0, head + 5, 6.4, 4, cream); B(-3, head + 4, 2, 2, ink); B(2, head + 4, 2, 2, ink); Eyes(3, head - 4); break;
            case MascotKind.Ram: foreach (int s in new[] { -1, 1 }) { E(s * 11, head, 5.4, 6, Hex("#D9A250")); E(s * 11, head + 1, 2.4, 2.8, Hex("#8A6230"), false); } E(0, head, 7.6, 9, Hex("#6E5A50")); E(0, head - 8, 7, 3.4, fur, false); E(0, head + 5, 4.6, 3.4, Hex("#8C766A"), false); B(-2, head + 4, 2, 1, ink); B(1, head + 4, 2, 1, ink); B(-1, head + 7, 3, 1, ink); Eyes(1, head - 4); break;
            case MascotKind.Horse: Points(5, 6, cream); E(0, head - 2, 8, 8, fur); E(0, head + 5, 6, 5, fl); B(-2, head - 12, 5, 9, Hex("#33201A")); B(-3, head + 5, 2, 2, ink); B(2, head + 5, 2, 2, ink); B(-3, head + 8, 7, 1, ink); Eyes(3, head - 4); break;
            case MascotKind.Deer: foreach (int s in new[] { -1, 1 }) { c.Line(mid + s * 4, head - 7, mid + s * 9, head - 18, Hex("#7A5A34"), 2); c.Line(mid + s * 7, head - 12, mid + s * 12, head - 14, Hex("#7A5A34"), 2); E(s * 10, head - 4, 3.4, 2, fur, false); } E(0, head, 8, 9, fur); Snout(cream, 5, 4); Eyes(2, head - 4); break;
            case MascotKind.Gator: case MascotKind.Dragon: foreach (int s in new[] { -1, 1 }) E(s * 5, head - 7, 3.4, 3.4, fur, false); E(0, head, 9, 8, fur); E(0, head + 5, 9.6, 4.6, fl); B(-8, head + 6, 17, 2, ink); for (int i = 0; i < 6; i++) B(-7 + i * 3, head + 6, 1, 2, white); B(-4, head + 2, 2, 1, ink); B(3, head + 2, 2, 1, ink); Eyes(3, head - 8); if (Kind == MascotKind.Dragon) for (int i = 0; i < 5; i++) B(-1, head - 16 + i, 1 + i / 2, 1, gold); break;
            case MascotKind.Fish: for (int j = 0; j < 9; j++) B(-j / 3, head - 17 + j, 1 + j / 2, 1, fd); E(0, head, 10, 9, fur); E(0, head + 4, 8, 5, white, false); B(-6, head + 4, 13, 3, ink); for (int i = 0; i < 6; i++) B(-6 + i * 2 + i / 3, head + 4, 1, 2, white); Eyes(4, head - 4); break;
            case MascotKind.Knight: B(-8, head - 9, 17, 18, fur); B(-7, head - 10, 15, 1, fl); B(5, head - 9, 4, 18, fd); B(-7, head - 3, 15, 5, ink); B(-4, head - 2, 3, 3, white); B(2, head - 2, 3, 3, white); B(-3, head - 2, 1, 2, ink); B(3, head - 2, 1, 2, ink); for (int i = 0; i < 3; i++) B(-4 + i * 4, head + 4, 2, 4, ink); for (int i = 0; i < 5; i++) E(0, head - 13 - i, 1.8 + i * 0.4, 2, _trim, false); break;
            case MascotKind.Miner: E(0, head, 8.6, 8, fur); E(0, head + 5, 8.4, 5, Hex("#8A4A22")); B(-5, head + 3, 11, 2, Hex("#A35C2C")); B(-2, head + 5, 5, 1, Hex("#5B1F1A")); Eyes(2, head - 3); for (int j = 0; j < 6; j++) B(-7 - j / 2, head - 10 + j, 15 + j / 2 * 2, 1, gold); B(-11, head - 4, 23, 2, Hex("#D9A31C")); E(0, head - 7, 2.2, 2.2, white, false); break;
            case MascotKind.Tree: for (int k = 0; k < 3; k++) for (int j = 0; j < 10; j++) { int q = 3 + k * 3 + j; B(-q, head - 19 + k * 9 + j, q * 2 + 1, 1, j > 8 ? fd : (j + k) % 5 == 4 ? fl : fur); } Eyes(2, head - 1); B(-3, head + 6, 7, 2, ink); B(-2, head + 6, 5, 1, white); break;
            case MascotKind.Otter: Ears(8.4, head - 5, 2.6, fd); E(0, head, 9.6, 8.4, fur); E(0, head + 4, 6.4, 4, cream); B(-1, head + 1, 4, 2, ink); B(-2, head + 6, 5, 1, ink); Eyes(3, head - 4); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 2; i++) B(s > 0 ? 7 : -11, head + 3 + i * 2, 5, 1, white); break;
            case MascotKind.Crab: foreach (int s in new[] { -1, 1 }) { B(s * 5 - 1, head - 9, 2, 8, fur); E(s * 5, head - 10, 3.4, 3.4, white, false); B(s * 5 - 1, head - 11, 2, 3, ink); } E(0, head + 2, 11.5, 7.4, fur); B(-4, head + 4, 9, 2, ink); B(-3, head + 4, 7, 1, white); E(-7, head + 3, 1.6, 1.4, fl, false); E(7, head + 3, 1.6, 1.4, fl, false); break;
            case MascotKind.Star: for (int y = -13; y <= 11; y++) for (int x = -14; x <= 14; x++) { double a = Math.Atan2(x, -y), r = Math.Sqrt(x * x + y * y), k = Math.Abs((a / (Math.PI * 2 / 5) + 10.5) % 1 - 0.5) * 2; if (r <= 6.6 + 7 * Math.Pow(1 - k, 1.1)) c.Set(mid + x, head + y, x > 4 ? Shade(fur, 0.88) : fur); } Eyes(1, head - 4, 3, 5); B(-3, head + 3, 7, 2, ink); B(-2, head + 3, 5, 1, white); break;
            case MascotKind.Robot: B(-1, head - 14, 2, 5, fd); E(0, head - 14, 2, 2, Hex("#E2374F"), false); B(-9, head - 9, 19, 17, fur); B(6, head - 9, 4, 17, fd); B(-12, head - 3, 3, 6, fd); B(10, head - 3, 3, 6, fd); B(-7, head - 5, 15, 6, ink); B(-5, head - 4, 4, 4, Hex("#7FF0E0")); B(2, head - 4, 4, 4, Hex("#7FF0E0")); B(-5, head + 3, 11, 3, ink); for (int i = 0; i < 4; i++) B(-4 + i * 3, head + 3, 1, 3, white); break;
            default: NewHead(c, fur, fd, fl); break;
            case MascotKind.Turtle: E(0, head, 9, 8.4, fur); E(0, head + 4, 6.4, 3.6, fl, false); B(-4, head + 5, 9, 1, ink); c.Set(mid - 1, head + 2, ink); c.Set(mid + 2, head + 2, ink); Eyes(2, head - 5, 4, 5); B(-9, head - 6, 19, 2, _trim); break;
        }
        if (_hat && HatTop is { } brim) PixelNight.Hat(c, mid, brim, 7, false);
        c.Outline(ink); return c;
    }
}

/// <summary>Visual run V2: a sign somebody holds up: one line or two, on white card or the club's colour.</summary>
public sealed class PixelSign
{
    public PixelCanvas Art { get; } public string Text { get; } public int X { get; } public int Y { get; } public bool Home { get; } private readonly int _turn; private readonly uint _skin;
    /// <param name="x">The sign's middle; <paramref name="y"/> its foot, just over the holder's head.</param>
    public PixelSign(string text, int x, int y, bool home, uint card, uint ink, uint skin, int turn, int left = 0, int right = PixelArena.W)
    {
        (Text, Home, _turn, _skin) = (text, home, turn, skin); Art = Make(text, card, ink);
        X = Math.Clamp(x - Art.W / 2, left, Math.Max(left, right - Art.W)); Y = y;
    }
    public static PixelCanvas Make(string text, uint card, uint ink)
    {
        var lines = text.Split('|').Select(PixelFont.Plain).ToArray(); bool big = lines.All(l => PixelFont.Width(l, true) <= 42); int w = lines.Max(l => PixelFont.Width(l, big)) + 7, step = PixelFont.Height(big) + 2;
        var c = new PixelCanvas(w, lines.Length * step + 5); c.Rect(0, 0, c.W, c.H, PixelHead.Ink); c.Rect(1, 1, c.W - 2, c.H - 2, card); c.Rect(1, c.H - 2, c.W - 2, 1, Shade(card));
        for (int i = 0; i < lines.Length; i++) PixelFont.Draw(c, lines[i], (w - PixelFont.Width(lines[i], big)) / 2, 3 + i * step, ink, big);
        return c;
    }
    /// <summary>Two or three are up at any time in ordinary play; every one when something happens.</summary>
    public bool Up(double joy, double clock, int of) => joy > 0.3 || ((int)(clock / 7) + _turn) % Math.Max(3, of) < 2;
    public void Draw(PixelCanvas to, double joy, double clock)
    {
        int y = Y - Art.H - (joy > 0.3 && Math.Sin(clock * 11 + _turn) > 0 ? 2 : 0);
        to.Rect(X + 2, y + Art.H, 2, 4, _skin); to.Rect(X + Art.W - 4, y + Art.H, 2, 4, _skin); to.Blit(Art, X, y);
    }
}

/// <summary>Visual run V2: a flag on a pole, waving gently, harder when its side is up.</summary>
public sealed class PixelFlag
{
    private const int W = 26, H = 17;
    private static readonly uint Pole = Hex("#C9B48A"); private readonly PixelCanvas _face = new(W, H), _fold = new(W, H);
    public int X { get; } public int Y { get; } public bool Home { get; }
    public PixelFlag(int x, int y, uint colour, uint trim, bool home, string code, string art = "")
    {
        (X, Y, Home) = (x, y, home); _face.Rect(0, 0, W, H, colour); _face.Rect(0, 0, W, 2, trim); _face.Rect(0, H - 2, W, 2, trim); if (art.Length > 0) { var (ink, accent) = PixelIcon.Inks(colour, trim); PixelIcon.Draw(_face, art, W / 2 - 6, 3, 11, ink, accent); } else PixelFont.Draw(_face, code, (W - PixelFont.Width(code)) / 2, 5, PixelKit.InkOn(colour));
        for (int i = 0; i < _face.Px.Length; i++) _fold.Px[i] = Shade(_face.Px[i], 0.86);
    }
    public void Draw(PixelCanvas to, double joy, double clock)
    {
        double go = 2.2 + (joy > 0.2 ? 3 : 0); to.Rect(X, Y - 34, 1, 34, Pole);
        for (int i = 0; i < W; i++) { int dy = R(Math.Sin(clock * go + i * 0.32) * i / 11.0); var from = Math.Cos(clock * go + i * 0.32) > 0.4 ? _fold : _face; for (int j = -1; j <= H; j++) to.Set(X + 1 + i, Y - 34 + j + dy, j < 0 || j == H || i == W - 1 ? PixelHead.Ink : from.Get(i, j)); }
    }
}
