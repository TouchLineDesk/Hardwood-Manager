using Hardwood.Core.Presentation;
using static Hardwood.Desktop.PixelArt.PixelCanvas;

namespace Hardwood.Desktop.PixelArt;

/// <summary>
/// Visual run V17 (`claude/danny-pixel-100-ideas-dec28.md`, 33, 58): what a special night puts on the people who work it: some of the players' shoes in the day's colours or, in the playoffs, in the club's with gold; a small pin on
/// both coaches' chests on a holiday and at a cup or a final. No brand and no real shoe: only colours.
/// </summary>
public static class PixelWear
{
    private static readonly uint Gold = Hex("#F2C230"), Red = Hex("#D42A36"), Green = Hex("#1F8A4C"), White = Hex("#F4F1EA");
    /// <summary>The share of the men (in 100) in a day's shoes: on a holiday itself, in the days round Christmas, in the playoffs and in a final.</summary>
    public const int OnTheDay = 60, RoundChristmas = 35, InThePlayoffs = 45, InAFinal = 65;

    private static int Lot(int id, int salt) { unchecked { uint h = 2166136261; foreach (int v in new[] { id, salt }) for (int i = 0; i < 4; i++) { h ^= (uint)(v >> 8 * i) & 255; h *= 16777619; } h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h % 100); } }

    /// <summary>The shoes a man wears for the night (the upper and the sole), or null: his own.</summary>
    public static (uint Upper, uint Sole)? Shoes(NightTheme? t, int id, PixelKit kit)
    {
        if (t == null) return null; int lot = Lot(id, 33), way = Lot(id, 34) % 3;
        if (t.Kind is NightKind.Playoffs or NightKind.Final)
        {
            if (lot >= (t.Kind == NightKind.Final ? InAFinal : InThePlayoffs)) return null;
            uint club = PixelKit.Contrast(kit.Shirt, White) >= PixelKit.Contrast(kit.Trim, White) ? kit.Shirt : kit.Trim;   // (the darker of the two, so the gold shows)
            return way == 0 || t.Kind == NightKind.Final && way == 1 ? (Gold, club) : (club, Gold);
        }
        if (t.Day is { Motif: not "snow" } day) return lot >= OnTheDay ? null : way == 0 ? (Hex(day.Top), Hex(day.Edge)) : (Hex(day.Edge), way == 1 ? Hex(day.Top) : White);
        if (t.Hats <= 0 && t.Day == null) return null;
        return lot >= (t.Day != null ? OnTheDay : RoundChristmas) ? null : way == 0 ? (Red, White) : way == 1 ? (Green, Red) : (Red, Green);
    }

    /// <summary>The coaches' pin, three pixels square, or null on a night without one.</summary>
    public static PixelCanvas? Pin(NightTheme? t, uint coat)
    {
        if (t == null) return null;
        if (t.Kind is NightKind.Cup or NightKind.Final) return Make(coat, Gold, Hex("#B07A16"), "aaa", ".a.", "aba");
        if (t.Day is { Motif: "snow" } || t.Day == null && t.Hats > 0) return Make(coat, Hex("#3FBF6F"), Hex("#FF4A55"), ".a.", "a.a", ".b.");   // a wreath and its bow
        return t.Day is not { } day ? null : day.Motif switch
        {
            "heart" => Make(coat, Hex("#FF6F9F"), Red, "a.a", "aaa", ".a."), "clover" => Make(coat, Hex("#4FCB74"), Green, ".a.", "aaa", ".b."), "pumpkin" => Make(coat, Hex("#F58A2E"), Green, ".b.", "aaa", "aaa"),
            "leaf" => Make(coat, Hex("#E8862A"), Red, ".a.", "aba", ".b."), "lantern" => Make(coat, Hex("#FF4A3C"), Gold, ".b.", "aaa", ".b."), "egg" => Make(coat, Hex("#C9A6FF"), Hex("#F2C94C"), ".a.", "bbb", "aaa"), "candle" => Make(coat, Hex("#8FB8F0"), Gold, ".b.", ".a.", "aaa"),
            _ => Make(coat, Hex(day.Edge), White, ".a.", "aba", ".a."),
        };
    }
    private static PixelCanvas Make(uint coat, uint a, uint b, params string[] rows)
    {
        // (One that would be lost on the cloth is white.)
        if (PixelKit.Contrast(a, coat) < 1.5) a = PixelKit.Contrast(White, coat) >= 1.5 ? White : PixelHead.Ink;
        var c = new PixelCanvas(3, 3); for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) if (rows[y][x] != '.') c.Set(x, y, rows[y][x] == 'a' ? a : b); return c;
    }
}
