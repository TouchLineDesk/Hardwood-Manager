using Hardwood.Core.Graphics;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>Visual run V5 (PV3): the costumes added for the clubs the first 22 left without one of their own. All original drawings.</summary>
public sealed partial class PixelMascot
{
    private bool Human => Kind is MascotKind.Pirate or MascotKind.Cowboy or MascotKind.Viking or MascotKind.King or MascotKind.Sailor or MascotKind.Farmer or MascotKind.Patriot;
    private bool Winged => Kind is MascotKind.Duck or MascotKind.Penguin or MascotKind.Songbird or MascotKind.Rooster or MascotKind.Phoenix;
    private bool Beaked => Winged;
    private uint Trousers => Hex(Kind switch { MascotKind.Sailor => "#ECE9E2", MascotKind.Patriot => "#E6E0D0", MascotKind.Pirate => "#3A2A3E", MascotKind.King => "#5A2A6E", MascotKind.Viking => "#6A4A30", _ => "#33507A" });

    /// <summary>Birds and storms whose nature isn't one colour wear the club's: a songbird of a blue club is blue.</summary>
    private uint ClubTone => Luma(_shirt) is > 0.72 or < 0.09 ? Luma(_trim) is > 0.72 or < 0.09 ? Hex("#C23B44") : _trim : _shirt;

    private static string NewFur(MascotKind k) => k switch
    {
        MascotKind.Pirate or MascotKind.Viking or MascotKind.Farmer => "#E3B08A", MascotKind.Cowboy => "#C98F62", MascotKind.King => "#8A5A3C", MascotKind.Sailor => "#D9A070", MascotKind.Patriot => "#EBC3A0",
        MascotKind.Devil => "#D43A32", MascotKind.Bee => "#F4C430", MascotKind.Duck => "#F2D04A", MascotKind.Penguin => "#2B3348", MascotKind.Songbird => "#C23B44", MascotKind.Rooster => "#F0E8DA", MascotKind.Phoenix => "#EE7A24", MascotKind.Snake => "#8BAA3C",
        MascotKind.Rabbit => "#C9B79C", MascotKind.Badger => "#6E7180", MascotKind.Moose => "#7A5638", MascotKind.Kangaroo => "#C08A5A", MascotKind.Storm => "#8FA6C8", MascotKind.Sun => "#FFC52E", _ => "#4FA58C",
    };

    /// <summary>Where a winter hat's band goes on this head; null for one that wears something already, or has horns.</summary>
    private int? HatTop => Kind switch
    {
        MascotKind.Bear or MascotKind.Dog or MascotKind.Otter or MascotKind.Fish or MascotKind.Penguin or MascotKind.Duck or MascotKind.Badger or MascotKind.Snake or MascotKind.Bee => 15,
        MascotKind.Cat or MascotKind.Wolf or MascotKind.Fox or MascotKind.Owl or MascotKind.Horse or MascotKind.Rabbit or MascotKind.Kangaroo => 14, MascotKind.Eagle or MascotKind.Songbird => 14, MascotKind.Turtle or MascotKind.Robot => 13, _ => null,
    };

    /// <summary>Tails and wings, behind the body.</summary>
    private void Behind(PixelCanvas c)
    {
        const int mid = W / 2;
        switch (Kind)
        {
            case MascotKind.Phoenix: for (int k = 0; k < 4; k++) for (int i = 0; i < 11; i++) c.Oval(mid + 5 + i * (1.2 - k * 0.2), 50 - i * (0.5 + k * 0.45), 2.2 - i * 0.12, 1.8, Hex(k % 2 == 0 ? "#E2422A" : "#FFC933")); break;
            case MascotKind.Rooster: for (int k = 0; k < 3; k++) for (int i = 0; i < 10; i++) c.Oval(mid + 6 + i * 0.9, 48 - i * (0.7 + k * 0.4), 2.2, 1.8, Hex(new[] { "#1F5F4A", "#2F7A8A", "#8A2A32" }[k])); break;
            case MascotKind.Songbird: for (int i = 0; i < 9; i++) c.Oval(mid + 6 + i, 49 + i * 0.4, 2.4, 1.8, Shade(ClubTone)); break;
            case MascotKind.Bee: foreach (int s in new[] { -1, 1 }) { c.Oval(mid + s * 12, 32, 6, 4.4, Hex("#DDEBFF")); c.Oval(mid + s * 12, 32, 4, 2.6, Hex("#B8D0EE")); } for (int j = 0; j < 4; j++) c.Rect(mid + 8 + j * 2, 50 + j, 3, 3 - j / 2, Hex("#2A2430")); break;
            case MascotKind.Devil: for (int i = 0; i < 9; i++) c.Rect(mid + 8 + i, 51 - i, 2, 2, Hex("#A02420")); for (int j = 0; j < 4; j++) c.Rect(mid + 15 + j, 38 + j, 5 - j, 1, Hex("#A02420")); break;
            case MascotKind.Kangaroo: for (int i = 0; i < 13; i++) c.Oval(mid + 6 + i * 1.1, 54 - Math.Sin(i / 12.0 * 1.6) * 3, 3 - i * 0.14, 2.2, Hex("#A8764A")); break;
            case MascotKind.King: for (int j = 0; j < 24; j++) { int w = 9 + j / 4; c.Rect(mid - w, 30 + j, w * 2 + 1, 1, Hex(j > 20 ? "#F4F1EA" : "#A3203A")); } break;
            case MascotKind.Badger: for (int i = 0; i < 7; i++) c.Oval(mid + 9 + i * 0.9, 50 - i, 2.8, 2.4, Hex("#4B4E5C")); break;
            case MascotKind.Snake: for (int i = 0; i < 16; i++) c.Oval(mid + 7 + Math.Sin(i * 0.55) * 5 + i * 0.4, 54 - i * 0.9, 2.6 - i * 0.08, 2, Hex(i % 4 < 2 ? "#6F8A2E" : "#A86A34")); break;
            case MascotKind.Rabbit: c.Oval(mid + 11, 48, 3.4, 3.2, PixelHead.White); break;
        }
    }

    private void NewHead(PixelCanvas c, uint fur, uint fd, uint fl)
    {
        const int mid = W / 2, head = 23; uint ink = PixelHead.Ink, white = PixelHead.White, cream = Hex("#F6E6CC"), gold = Hex("#F2C230"), goldD = Hex("#C98414");
        void E(double x, double y, double a, double b, uint k) => c.Oval(mid + x, y, a, b, k);
        void B(int x, int y, int w, int h, uint k) => c.Rect(mid + x, y, w, h, k);
        void Both(Action<int> at) { at(-1); at(1); }
        // The same round eyes as the rest of the costumes.
        void Eyes(int d, int y, int ew = 3, int eh = 4) => Both(s => { int x = s < 0 ? -d - ew + 1 : d; B(x, y, ew, eh, white); B(x + (s < 0 ? 1 : 0), y + 1, 2, eh - 1, ink); c.Set(mid + x + (s < 0 ? 1 : 0), y + 1, white); });
        void Half(int y0, int y1) { for (int y = y0; y <= y1; y++) for (int x = 5; x < 12; x++) if (c.Get(mid + x, y) == fur) c.Set(mid + x, y, Shade(fur, 0.86)); }
        void Face() { E(0, head, 8.6, 9, fur); Half(head - 9, head + 9); Both(s => E(s * 9, head + 1, 1.8, 2.2, fd)); B(-1, head + 1, 3, 2, fd); Eyes(2, head - 4); }
        void Beak(int y, int w, uint k, uint dark) { for (int j = 0; j < w; j++) B(-w / 2 + j / 2 - 1, y + j, Math.Max(1, w + 2 - j), 1, j > w / 2 ? dark : k); }
        switch (Kind)
        {
            case MascotKind.Pirate:
                Face(); E(0, head + 6, 7, 4.4, Hex("#4A2A20")); B(-3, head + 5, 7, 2, white); B(2, head - 5, 5, 5, ink); c.Line(mid - 8, head - 7, mid + 8, head - 3, ink);
                for (int j = 0; j < 8; j++) { int w = 5 + j + (j > 5 ? 2 : 0); B(-w, head - 15 + j, w * 2 + 1, 1, j == 7 ? _trim : Hex("#28202E")); }
                E(0, head - 11, 2, 1.8, white); B(-3, head - 9, 7, 1, white); break;
            case MascotKind.Cowboy:
                Face(); B(-5, head + 3, 11, 2, Hex("#5A3620")); B(-6, head + 4, 2, 3, Hex("#5A3620")); B(5, head + 4, 2, 3, Hex("#5A3620")); B(-2, head + 6, 5, 1, ink);
                for (int j = 0; j < 9; j++) { int w = j == 0 ? 3 : 6; B(-w, head - 17 + j, w * 2 + 1, 1, Hex("#A8713E")); } B(0, head - 17, 1, 3, Hex("#7A4E28")); B(-6, head - 10, 13, 2, _trim);
                for (int j = 0; j < 3; j++) { int w = 13 - (j == 2 ? 4 : 0); B(-w, head - 8 + j, w * 2 + 1, 1, Hex(j == 2 ? "#7A4E28" : "#A8713E")); } Both(s => B(s < 0 ? -14 : 12, head - 10, 3, 3, Hex("#A8713E")));
                Both(s => E(s * 3, 32, 3, 2, _trim)); break;
            case MascotKind.Viking:
                Face(); E(0, head + 7, 7.4, 6, Hex("#D9812C")); B(-3, head + 5, 7, 2, white); Both(s => { for (int j = 0; j < 7; j++) B(s < 0 ? -6 : 5, head + 8 + j, 2, 1, Hex(j % 2 == 0 ? "#D9812C" : "#A85C1C")); });
                for (int j = 0; j < 7; j++) { int w = 4 + j; B(-Math.Min(9, w), head - 14 + j, Math.Min(9, w) * 2 + 1, 1, Hex(j < 2 ? "#D5DAE6" : "#AEB6C8")); } B(-9, head - 7, 19, 2, gold); B(-1, head - 14, 3, 8, gold);
                Both(s => { for (int i = 0; i < 8; i++) E(s * (10 + i * 0.7), head - 8 - i, 2.2 - i * 0.2, 1.7, cream); }); break;
            case MascotKind.King:
                Face(); E(0, head + 6, 6.8, 4.6, Hex("#E9E4DA")); B(-3, head + 4, 7, 2, ink); B(-2, head + 4, 5, 1, white);
                B(-8, head - 11, 17, 4, gold); for (int k = -2; k <= 2; k++) { for (int j = 0; j < 5; j++) B(k * 4 - j / 2, head - 16 + j, 1 + j / 2 * 2, 1, gold); E(k * 4 + 0.5, head - 16, 1.2, 1.2, _trim); } B(-8, head - 8, 17, 1, goldD); B(-1, head - 10, 3, 2, Hex("#D8323E")); break;
            case MascotKind.Sailor:
                Face(); B(-4, head + 5, 9, 1, ink); B(-3, head + 6, 7, 1, white); E(-7, head + 3, 1.6, 1.2, Hex("#E2807A")); E(7, head + 3, 1.6, 1.2, Hex("#E2807A"));
                E(0, head - 11, 9.4, 3.4, white); B(-8, head - 9, 17, 3, white); B(-8, head - 7, 17, 2, _shirt); B(-8, head - 9, 17, 1, Hex("#C9CEDA"));
                Both(s => { for (int j = 0; j < 4; j++) B(s < 0 ? -7 + j : 3 , 32 + j, 5 - j, 1, white); }); B(-1, 35, 3, 2, _trim); break;
            case MascotKind.Farmer:
                Face(); B(-2, head + 5, 6, 1, ink); c.Line(mid + 3, head + 5, mid + 10, head + 3, Hex("#D9B24A")); E(-6, head + 3, 1.6, 1.2, Hex("#E2807A"));
                for (int j = 0; j < 8; j++) { int w = 4 + Math.Min(2, j); B(-w, head - 16 + j, w * 2 + 1, 1, Hex(j % 2 == 0 ? "#E9C766" : "#D2AA44")); } B(-6, head - 10, 13, 2, _trim); for (int j = 0; j < 2; j++) B(-13, head - 8 + j, 27, 1, Hex(j == 0 ? "#E9C766" : "#B98E30"));
                Both(s => B(s < 0 ? -5 : 4, 32, 2, 6, Hex("#33507A"))); break;
            case MascotKind.Patriot:
                Face(); B(-3, head + 5, 7, 1, ink); Both(s => { B(s < 0 ? -10 : 8, head - 3, 3, 9, white); B(s < 0 ? -10 : 8, head + 1, 3, 1, Hex("#C9CEDA")); });
                for (int j = 0; j < 8; j++) { int w = 4 + j + (j > 4 ? 2 : 0); B(-w, head - 15 + j, w * 2 + 1, 1, j >= 6 ? gold : Hex("#25305A")); } Both(s => B(s < 0 ? -14 : 12, head - 11, 3, 4, Hex("#25305A"))); E(-5, head - 11, 1.8, 1.8, Hex("#D8323E")); c.Set(mid - 5, head - 11, white);
                Both(s => { for (int j = 0; j < 3; j++) B(s < 0 ? -3 + j : 1, 32 + j * 2, 3 - j, 2, white); }); break;
            case MascotKind.Devil:
                Both(s => { for (int i = 0; i < 7; i++) E(s * (6 + i * 0.5), head - 7 - i, 2.2 - i * 0.22, 1.6, cream); }); E(0, head, 9.6, 9, fur); Half(head - 9, head + 9); Both(s => { for (int j = 0; j < 4; j++) B(s < 0 ? -13 + j : 9, head - 3 + j, 4 - j + 1, 1, fd); });
                Eyes(2, head - 4); c.Line(mid - 7, head - 7, mid - 2, head - 5, ink); c.Line(mid + 7, head - 7, mid + 2, head - 5, ink); B(-5, head + 3, 11, 1, ink); B(-4, head + 4, 9, 2, white); B(-3, head + 6, 7, 1, ink); for (int j = 0; j < 4; j++) B(-1 - (j == 0 ? 1 : 0), head + 7 + j, j == 0 ? 5 : 3 - j / 2, 1, ink); break;
            case MascotKind.Bee:
                Both(s => { c.Line(mid + s * 3, head - 8, mid + s * 7, head - 15, ink); E(s * 7, head - 15, 1.8, 1.8, _trim); }); E(0, head, 10, 9, fur); Half(head - 9, head + 9); B(-8, head + 5, 17, 2, Hex("#2A2430")); B(-6, head + 8, 13, 1, Hex("#2A2430")); Eyes(2, head - 5, 5, 6); B(-2, head + 3, 5, 1, ink); break;
            case MascotKind.Duck:
                for (int i = 0; i < 3; i++) B(-1 + i * 2, head - 12 + i, 2, 5, fl); E(0, head, 9, 9, fur); Half(head - 9, head + 9); Eyes(2, head - 5); E(0, head + 4, 7.4, 2.8, Hex("#EE8A24")); B(-7, head + 4, 15, 1, Hex("#B0560F")); B(-2, head + 2, 1, 1, ink); B(2, head + 2, 1, 1, ink); break;
            case MascotKind.Penguin:
                E(0, head, 9.6, 9.6, fur); E(-4, head + 1, 4.4, 6.4, white); E(4, head + 1, 4.4, 6.4, white); E(0, head + 5, 6, 4, white); Eyes(2, head - 4); Beak(head + 1, 4, Hex("#F2A02C"), goldD); B(-7, 31, 15, 2, _trim); B(4, 32, 3, 5, _trim); break;
            case MascotKind.Songbird:
            {
                uint t = ClubTone, td = Shade(t); for (int j = 0; j < 9; j++) B(-j / 2 + 1, head - 17 + j, 1 + j, 1, j % 3 == 2 ? td : t); E(0, head, 9.4, 9, t); for (int y = head - 9; y <= head + 9; y++) for (int x = 5; x < 11; x++) if (c.Get(mid + x, y) == t) c.Set(mid + x, y, Shade(t, 0.86));
                E(0, head + 3, 6, 4.6, Hex("#2A2430")); Eyes(3, head - 5); Beak(head + 1, 5, gold, goldD); break;
            }
            case MascotKind.Rooster:
                for (int i = 0; i < 3; i++) E(-4 + i * 4, head - 10 - (i == 1 ? 2 : 0), 2.8, 3.4, Hex("#D8323E")); E(0, head, 8.8, 9, fur); Half(head - 9, head + 9); Eyes(2, head - 5); Beak(head, 5, gold, goldD); Both(s => E(s * 2, head + 7, 1.8, 3, Hex("#D8323E"))); break;
            case MascotKind.Phoenix:
                for (int i = 0; i < 5; i++) for (int j = 0; j < 9 - Math.Abs(i - 2) * 2; j++) B(-6 + i * 3, head - 9 - j, j > 5 ? 1 : 2, 1, Hex(j > 4 ? "#FFE58A" : i % 2 == 0 ? "#E2422A" : "#FFC933")); E(0, head, 9, 9, fur); Half(head - 9, head + 9); Both(s => { for (int j = 0; j < 5; j++) B(s < 0 ? -11 + j / 2 : 8, head + j, 3 - j / 2, 1, Hex("#E2422A")); });
                Eyes(3, head - 4); c.Line(mid - 7, head - 7, mid - 3, head - 5, ink); c.Line(mid + 7, head - 7, mid + 3, head - 5, ink); Beak(head + 1, 5, Hex("#FFE07A"), goldD); break;
            case MascotKind.Snake:
                E(0, head + 4, 11, 7.6, fd); E(0, head - 1, 8.6, 8.4, fur); Half(head - 9, head + 8); for (int i = 0; i < 3; i++) { B(-3 + (i % 2) * 2, head - 9 + i * 2, 5 - i % 2 * 2, 1, Hex("#A86A34")); } Eyes(3, head - 5); B(-6, head + 3, 13, 1, ink); Both(s => { B(s < 0 ? -4 : 4, head + 4, 1, 3, white); }); B(0, head + 4, 1, 5, Hex("#E2374F")); B(-1, head + 8, 1, 2, Hex("#E2374F")); B(1, head + 8, 1, 2, Hex("#E2374F")); break;
            case MascotKind.Rabbit:
                Both(s => { E(s * 4.5, head - 12, 2.8, 7.4, fur); E(s * 4.5, head - 12, 1.2, 5.4, Hex("#E8A8A0")); }); E(0, head, 9.2, 8.4, fur); Half(head - 9, head + 9); E(-3, head + 4, 3.8, 3.2, white); E(3, head + 4, 3.8, 3.2, white); B(-1, head + 1, 3, 2, Hex("#D8707A")); B(-1, head + 6, 3, 3, white); B(0, head + 6, 1, 3, Hex("#C9CEDA")); Eyes(3, head - 4); break;
            case MascotKind.Badger:
                Both(s => { E(s * 7.4, head - 7, 2.8, 2.8, fd); E(s * 7.4, head - 7, 1.2, 1.2, cream); }); E(0, head, 10, 9, white); Both(s => { for (int j = -8; j <= 6; j++) B(s < 0 ? -7 - (j > 0 ? 1 : 0) : 3 + (j > 0 ? 1 : 0), head + j, 5, 1, Hex("#33343F")); }); Eyes(3, head - 4); E(0, head + 5, 4.4, 3.2, Hex("#D9D4CA")); B(-2, head + 2, 5, 3, ink); B(-2, head + 7, 5, 1, ink); break;
            case MascotKind.Moose:
                Both(s => { E(s * 13, head - 11, 6.4, 4, Hex("#C9A062")); for (int i = 0; i < 4; i++) B(s * (9 + i * 3) - 1, head - 18 + (i == 3 ? 2 : 0), 2, 5, Hex("#C9A062")); c.Line(mid + s * 5, head - 6, mid + s * 9, head - 9, Hex("#A67E44"), 2); E(s * 10, head - 3, 3, 1.8, fd); });
                E(0, head - 2, 7.6, 7.4, fur); E(0, head + 5, 7.6, 5.4, fl); Both(s => B(s < 0 ? -4 : 3, head + 4, 2, 2, ink)); B(-4, head + 8, 9, 1, ink); Eyes(2, head - 5); break;
            case MascotKind.Kangaroo:
                Both(s => { E(s * 6.5, head - 10, 2.8, 5.4, fur); E(s * 6.5, head - 10, 1.2, 3.6, cream); }); E(0, head - 1, 8, 8, fur); Half(head - 9, head + 8); E(0, head + 5, 5.4, 4.4, cream); B(-2, head + 2, 5, 3, ink); B(-3, head + 7, 7, 1, ink); Eyes(2, head - 5); break;
            case MascotKind.Storm:
                E(-7, head, 6, 5.6, fur); E(7, head, 6, 5.6, fd); E(0, head - 5, 7.6, 6.4, fl); E(0, head + 2, 9, 5.6, fur); Eyes(2, head - 4); c.Line(mid - 7, head - 7, mid - 2, head - 5, ink); c.Line(mid + 7, head - 7, mid + 2, head - 5, ink); B(-4, head + 3, 9, 2, ink); B(-3, head + 3, 7, 1, white);
                Both(s => { int x = s < 0 ? -12 : 9; B(x + 1, head + 6, 3, 2, gold); B(x, head + 8, 3, 1, gold); B(x + 1, head + 9, 2, 2, gold); B(x, head + 11, 1, 2, gold); }); break;
            case MascotKind.Sun:
                for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6; c.Line(mid + Math.Sin(a) * 9, head - Math.Cos(a) * 9, mid + Math.Sin(a) * 13.4, head - Math.Cos(a) * 13.4, i % 2 == 0 ? Hex("#F28C28") : fur, 2); }
                E(0, head, 9.4, 9.4, fur); Half(head - 9, head + 9); B(-8, head - 4, 17, 2, ink); Both(s => B(s < 0 ? -7 : 2, head - 3, 6, 3, ink)); c.Set(mid - 6, head - 3, white); c.Set(mid + 3, head - 3, white); B(-4, head + 4, 9, 1, ink); B(-3, head + 5, 7, 1, white); break;
        }
    }
}
