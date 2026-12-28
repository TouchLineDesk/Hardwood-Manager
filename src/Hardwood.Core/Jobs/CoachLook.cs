using Hardwood.Core.Model;
using Hardwood.Core.Portraits;

namespace Hardwood.Core.Jobs;

/// <summary>What a coach wears on the sideline.</summary>
public enum CoachWear { Suit, Pullover, ShirtAndTie, Polo }

/// <summary>
/// Visual run V7 (`claude/danny-pixel-match-view-dec25.md`, PV5): how you look on the sideline in the pixel match, chosen on your Profile page. Kept on <see cref="Coach.Look"/>, which is null until something is
/// chosen (and in older saves): then it is <see cref="DefaultFor"/>, a steady guess from your name and age. A picture only: nothing in the game reads it.
/// </summary>
public sealed record CoachLook
{
    public int Skin { get; init; } = 1;
    public HairCut Cut { get; init; } = HairCut.Crop;
    public int Hair { get; init; } = 1;
    public BeardCut Beard { get; init; }
    /// <summary>0 none, 1 some, 2 gray.</summary>
    public int Gray { get; init; }
    /// <summary>0 slim, 1 medium, 2 heavy.</summary>
    public int Build { get; init; } = 1;
    public bool Glasses { get; init; }
    public CoachWear Wear { get; init; }
    /// <summary>An index into <see cref="Colours"/>: the suit's, the pullover's or the polo's; a shirt and tie has it on the tie.</summary>
    public int Colour { get; init; }

    /// <summary>The first is the club's own.</summary>
    public static readonly (string Name, string Hex)[] Colours =
        { ("Club colour", ""), ("Charcoal", "#2A2E3E"), ("Navy", "#1F2A44"), ("Black", "#24202E"), ("Gray", "#7C8296"), ("Brown", "#4A3B36"), ("White", "#ECE9E2"), ("Burgundy", "#6E2436"), ("Forest", "#28523C") };
    public static readonly string[] Grays = { "None", "Some", "Gray" }, Builds = { "Slim", "Medium", "Heavy" }, Wears = { "Suit", "Pullover", "Shirt and tie", "Polo" };
    public static readonly string[] SkinNames = { "Tone 1", "Tone 2", "Tone 3", "Tone 4", "Tone 5", "Tone 6", "Tone 7", "Tone 8" };
    public static readonly string[] HairNames = { "Black", "Dark brown", "Brown", "Chestnut", "Light brown", "Blond", "Red" };
    public static readonly string[] BeardNames = { "None", "Stubble", "Goatee", "Full beard", "Moustache" };
    public static readonly string[] CutNames = { "Bald", "Buzz cut", "Fade", "Waves", "Afro", "High top", "Twists", "Cornrows", "Locs", "Crop", "Side sweep", "Curls", "Long", "Bun", "Messy", "Mohawk", "Puff", "Slicked back", "Curtains" };

    /// <summary>Every choice inside its list, whatever a save holds.</summary>
    public CoachLook Safe() => this with
    {
        Skin = Math.Clamp(Skin, 0, PlayerLook.Skins.Length - 1), Hair = Math.Clamp(Hair, 0, PlayerLook.Hairs.Length - 1), Cut = Enum.IsDefined(Cut) ? Cut : HairCut.Crop, Beard = Enum.IsDefined(Beard) ? Beard : BeardCut.None,
        Gray = Math.Clamp(Gray, 0, 2), Build = Math.Clamp(Build, 0, 2), Wear = Enum.IsDefined(Wear) ? Wear : CoachWear.Suit, Colour = Math.Clamp(Colour, 0, Colours.Length - 1),
    };

    private static int Hash(string s) { uint h = 2166136261; foreach (char c in s) h = unchecked((h ^ c) * 16777619); h ^= h >> 15; return (int)(h % 900_000); }
    private static readonly Ethnicity[] Groups = { Ethnicity.African, Ethnicity.Caucasian, Ethnicity.African, Ethnicity.CentralEuropean, Ethnicity.SpanMed, Ethnicity.Caucasian, Ethnicity.SouthAmerican };

    /// <summary>The look before he has chosen one: the same for the same name, grayer with the years.</summary>
    public static CoachLook DefaultFor(Coach c, DateOnly on)
    {
        int id = Hash(c.Name); var l = PlayerLook.Of(9_300_000 + id, Groups[id % Groups.Length], Math.Clamp(c.Age(on), 25, 80), 185, 88);
        return new CoachLook { Skin = l.Tone, Cut = l.Cut, Hair = l.Hair, Beard = l.Beard, Gray = l.Gray > 0.6 ? 2 : l.Gray > 0.2 ? 1 : 0, Build = 1, Wear = CoachWear.Suit, Colour = 1 + id % 3 };
    }
    /// <summary>The look he chose, or the default.</summary>
    public static CoachLook Of(Coach c, DateOnly on) => (c.Look ?? DefaultFor(c, on)).Safe();

    /// <summary>The man himself, as the pixel art draws people.</summary>
    public PlayerLook Person() => new(Skin, Hair, Cut, Beard, Gray * 0.5, Build switch { 0 => 0.1, 1 => 0.5, _ => 0.95 }, 73, 1) { Glasses = Glasses };
}
