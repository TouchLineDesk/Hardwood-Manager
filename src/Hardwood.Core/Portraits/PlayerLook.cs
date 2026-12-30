using Hardwood.Core.Model;

namespace Hardwood.Core.Portraits;

/// <summary>A drawn haircut. Each has a front, a side and a back.</summary>
public enum HairCut { Bald, Buzz, Fade, Waves, Afro, HighTop, Twists, Cornrows, Locs, Crop, SideSweep, Curls, Long, Bun, Messy, Mohawk, Puff, SlickBack, Curtains }
public enum BeardCut { None, Stubble, Goatee, Full, Moustache }

/// <summary>
/// Visual run V1 (`claude/danny-pixel-match-view-dec25.md`): what a player looks like in pixels, in the match and on his card alike. It is worked out from
/// who he is and his age, so nothing is stored: the same man always looks the same, and he goes gray as he gets older. For a real player it is a general
/// player with plausible features, never a likeness.
/// </summary>
/// <param name="Tone">His skin, an index into <see cref="Skins"/>, light to dark.</param>
/// <param name="Hair">The hair's colour, an index into <see cref="Hairs"/>.</param>
/// <param name="Gray">0 (none) to 1 (gray).</param>
/// <param name="Build">0 (lean) to 1 (heavy), from his height and weight.</param>
/// <param name="Extras">Stable small choices (his face, a wristband, the socks), one bit pattern.</param>
/// <param name="Gear">What he wears (sleeves, pads, goggles, ink, the shoes), another.</param>
public sealed record PlayerLook(int Tone, int Hair, HairCut Cut, BeardCut Beard, double Gray, double Build, double Inches, uint Extras, uint Gear = 0)
{
    public static readonly string[] Skins = { "#F7D3B2", "#EDBE97", "#DBA376", "#C28655", "#A0693F", "#7F4F30", "#623B26", "#4A2B1D" };
    public static readonly string[] Hairs = { "#17131A", "#2A1C18", "#4A2D1B", "#7A4A25", "#A9702F", "#D8A748", "#B4502A" };

    /// <summary>The colours a few younger players dye it: platinum, red, blue, green, pink, violet.</summary>
    public static readonly string[] Dyes = { "#EFE6CE", "#C8262F", "#2E7BD0", "#37A35A", "#E26AA6", "#7D4BC2" };

    /// <summary>0 none, 1 the club's trim, 2 white, 3 black.</summary>
    public int Headband => Share(Worn(0, 100), (3, 6), (2, 7), (1, 8));
    /// <summary>His shooting sleeves: 0 none, 1 one arm, 2 both; and in which colour (0 black, 1 white, 2 the trim).</summary>
    public int Sleeves => Share(Worn(1, 100), (2, 6), (1, 24));
    public int SleeveInk => Worn(2, 3);
    /// <summary>Tights under the shorts: 0 none, 1 one leg, 2 both; the same colours.</summary>
    public int Tights => Share(Worn(3, 100), (2, 15), (1, 13));
    public int TightsInk => Worn(4, 3);
    /// <summary>Knee pads: 0 none, 1 one, 2 both.</summary>
    public int Pads => Share(Worn(5, 100), (2, 7), (1, 8));
    /// <summary>A shirt under the jersey.</summary>
    public bool Undershirt => Worn(6, 100) < 8;
    public bool Goggles => Worn(7, 100) < 4;
    /// <summary>Tattoos: 0 none, 1 one arm, 2 both.</summary>
    public int Ink => Share(Worn(8, 100), (2, 20), (1, 20));
    public bool Wristband => Bits(9, 3) == 0;
    /// <summary>The shoes' colour way and their second colour.</summary>
    public int Shoe => Worn(9, 16);
    public int ShoeAccent => Worn(10, 8);
    /// <summary>Visual run V2: a short sleeve on one elbow; sleeves on both calves.</summary>
    public bool Elbow => Worn(12, 100) < 10;
    public bool Calves => Worn(13, 100) < 11;
    /// <summary>Visual run V17: tape round two fingers, a wrap on one wrist (0 none, 1 his left on the picture, 2 his right), a brace on one ankle.</summary>
    public bool TapedFingers => Worn(14, 100) < 12;
    public int WristWrap => Share(Worn(15, 100), (1, 5), (2, 5));
    public bool AnkleBrace => Worn(16, 100) < 11;
    /// <summary>Visual run V23: his build beyond height and weight. How much longer than his height his arms are, tip to tip (cm; the game's own measure, about 12 for most), in steps: −1 short, 0, 1 long, 2 very long. His shoulders: −1 sloping, 0, 1 wide. Big calves.</summary>
    public int Span { get; init; } = 12;
    public int Arms => Span >= 19 ? 2 : Span >= 15 ? 1 : Span <= 6 ? -1 : 0;
    public int Shoulders => Gear == 0 ? 0 : Worn(17, 100) is var lot && lot < 12 + 22 * Build ? 1 : lot >= 78 + 18 * Build ? -1 : 0;
    public bool BigCalves => Gear != 0 && Worn(18, 100) < 12 + 14 * Build;
    /// <summary>How high the socks come: 1 to 3.</summary>
    public int SockHigh => 1 + Worn(11, 3);
    /// <summary>−1: his own colour; else one of <see cref="Dyes"/>, all of it or (<see cref="DyedTips"/>) only the ends.</summary>
    public int Dye { get; init; } = -1;
    public bool DyedTips { get; init; }
    /// <summary>Visual run V7: spectacles (your coach's choice; players wear <see cref="Goggles"/>).</summary>
    public bool Glasses { get; init; }
    private int Worn(int what, int n) { unchecked { uint h = (Gear + (uint)what * 0x9E3779B9u) * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (int)(h % (uint)n); } }
    /// <summary>The first choice whose share (in 100) holds the roll; 0 past them all.</summary>
    private static int Share(int roll, params (int What, int Share)[] all) { foreach (var (what, share) in all) { if (roll < share) return what; roll -= share; } return 0; }
    public int Sock => Bits(21, 3);
    private int Bits(int from, int n) => (int)((Extras >> from) % (uint)n);

    /// <summary>Visual run V4: changes when his picture would, in steps a person could see (his gray by tenths), so his card is not drawn again on every birthday.</summary>
    public string Key => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Tone}.{Hair}.{(int)Cut}.{(int)Beard}.{Gray:0.0}.{Build:0.0}.{Dye}{(DyedTips ? "t" : "")}");

    private static uint Hash(int id, int salt)
    {
        unchecked
        {
            uint h = 2166136261;
            foreach (int v in new[] { id, salt })
                for (int i = 0; i < 4; i++) { h ^= (uint)(v >> (8 * i)) & 255; h *= 16777619; }
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return h;
        }
    }
    private static double Unit(int id, int salt) => (Hash(id, salt) % 100000) / 100000.0;

    private static T Pick<T>(double u, params (T What, double Weight)[] all)
    {
        double r = u * all.Sum(a => a.Weight);
        foreach (var (what, w) in all) { r -= w; if (r < 0) return what; }
        return all[^1].What;
    }

    /// <summary>The tones an appearance group is drawn in.</summary>
    private static (int, double)[] TonesOf(Ethnicity e) => e switch
    {
        Ethnicity.African => new[] { (4, 0.22), (5, 0.34), (6, 0.30), (7, 0.14) },
        Ethnicity.Scandinavian => new[] { (0, 0.8), (1, 0.2) },
        Ethnicity.Caucasian or Ethnicity.CentralEuropean or Ethnicity.EECA => new[] { (0, 0.55), (1, 0.45) },
        Ethnicity.Italmed or Ethnicity.SpanMed or Ethnicity.YugoGreek or Ethnicity.SAMed => new[] { (0, 0.15), (1, 0.55), (2, 0.30) },
        Ethnicity.Asian => new[] { (0, 0.35), (1, 0.45), (2, 0.20) },
        Ethnicity.MENA => new[] { (1, 0.3), (2, 0.45), (3, 0.25) },
        Ethnicity.Seasian => new[] { (2, 0.5), (3, 0.5) },
        Ethnicity.SouthAmerican => new[] { (2, 0.35), (3, 0.4), (4, 0.25) },
        Ethnicity.MESA => new[] { (3, 0.45), (4, 0.40), (5, 0.15) },
        _ => new[] { (2, 1.0) },
    };

    /// <summary>The nearest of the drawn tones to a colour (read from a face or a photo on the player's own PC).</summary>
    public static int ToneNear(byte r, byte g, byte b)
    {
        // By brightness alone: the light in a photo turns its hue, and the drawn tones are in order of brightness.
        double Luma(int R, int G, int B) => 0.299 * R + 0.587 * G + 0.114 * B;
        double at = Luma(r, g, b);
        return Enumerable.Range(0, Skins.Length).MinBy(i => { int c = Convert.ToInt32(Skins[i][1..], 16); return Math.Abs(Luma(c >> 16, c >> 8 & 255, c & 255) - at); });
    }

    /// <param name="tone">His tone where it is known (read from his face or photo); null: one of his appearance group's.</param>
    public static PlayerLook Of(Player p, DateOnly on, int? tone = null) => Of(p.Id, p.Ethnicity, p.Age(on), p.HeightCm, p.WeightKg, tone) with { Span = p.WingspanCm > 0 ? p.WingspanCm - p.HeightCm : 12 };

    public static PlayerLook Of(int id, Ethnicity group, int age, int heightCm, int weightKg, int? tone = null)
    {
        int skin = tone ?? Pick(Unit(id, 1), TonesOf(group));
        // The hair goes with the skin that is drawn, so a tone read from a photo can't sit under another group's hair.
        bool dark = tone is { } known ? known >= 4 : group == Ethnicity.African;
        double u = Unit(id, 2);
        var cut = dark
            ? Pick(u, (HairCut.Fade, 0.17), (HairCut.Waves, 0.11), (HairCut.Buzz, 0.09), (HairCut.Afro, 0.11), (HairCut.HighTop, 0.045), (HairCut.Twists, 0.14), (HairCut.Cornrows, 0.10), (HairCut.Locs, 0.11), (HairCut.Bald, 0.05), (HairCut.Curls, 0.05), (HairCut.Mohawk, 0.05), (HairCut.Puff, 0.05))
            : Pick(u, (HairCut.Crop, 0.22), (HairCut.SideSweep, 0.20), (HairCut.Messy, 0.16), (HairCut.Curls, 0.12), (HairCut.Buzz, 0.12), (HairCut.Long, 0.07), (HairCut.Bun, 0.06), (HairCut.Bald, 0.05), (HairCut.SlickBack, 0.10), (HairCut.Curtains, 0.10), (HairCut.Mohawk, 0.02));
        // It thins: some men past 32 shave it.
        if (age >= 32 && Unit(id, 3) < (age - 31) * 0.055) cut = Unit(id, 4) < 0.5 ? HairCut.Bald : HairCut.Buzz;
        double c = Unit(id, 5);
        int hair = dark ? Pick(c, (0, 0.74), (1, 0.24), (4, 0.01), (5, 0.01)) : group switch
        {
            Ethnicity.Scandinavian => Pick(c, (5, 0.5), (4, 0.25), (3, 0.17), (6, 0.08)),
            Ethnicity.Caucasian or Ethnicity.CentralEuropean or Ethnicity.EECA => Pick(c, (5, 0.17), (4, 0.18), (3, 0.24), (2, 0.24), (1, 0.09), (6, 0.08)),
            Ethnicity.Asian or Ethnicity.Seasian or Ethnicity.MESA => Pick(c, (0, 0.75), (1, 0.25)),
            _ => Pick(c, (0, 0.3), (1, 0.4), (2, 0.3)),
        };
        // A beard comes with age: hardly any at 18, about half the men by 28.
        double grows = Math.Clamp((age - 18) / 11.0, 0.06, 1) * 0.62;
        var beard = Unit(id, 6) >= grows ? BeardCut.None : Pick(Unit(id, 7), (BeardCut.Stubble, 0.28), (BeardCut.Goatee, 0.26), (BeardCut.Full, 0.38), (BeardCut.Moustache, 0.08));
        double gray = Math.Clamp((age - 31 - 4 * Unit(id, 8)) / 14, 0, 1);
        double inches = heightCm / 2.54, bmi = weightKg / Math.Pow(Math.Max(1.5, heightCm / 100.0), 2);
        bool dyed = age < 31 && cut is not (HairCut.Bald or HairCut.Buzz) && Unit(id, 10) < 0.085;
        return new PlayerLook(skin, hair, cut, beard, gray, Math.Clamp((bmi - 21.5) / 7, 0, 1), inches, Hash(id, 9), Hash(id, 11))
        {
            Dye = dyed ? Pick(Unit(id, 12), (0, 0.42), (1, 0.18), (2, 0.14), (3, 0.08), (4, 0.10), (5, 0.08)) : -1,
            DyedTips = dyed && (Unit(id, 13) < 0.5 || cut == HairCut.Puff),   // (V4: a whole platinum puff looked like a cook's hat)
        };
    }
}
