using Hardwood.Core.Generation;

namespace Hardwood.Core.College;

/// <summary>
/// H813 (Danny, Dec 25, 2026: "the international game in basketball is getting better … it should be competitive enough,
/// especially as the game progresses"): where a college class comes from. Every recruit used to be American, and a made-up pro
/// abroad never rates above <see cref="World.GameWorld.OutsideCap"/>, so nobody could follow Jokić, Dončić or Wembanyama: by 2036
/// the USA beat Angola 104-43 in an Olympic final. Part of each class now comes from abroad, more of its best than of its depth,
/// and a little more every year. Only who he is changes (nationality, name, looks): his ability, potential and place in the class
/// are the ones the class drew, so the NBA's level doesn't move.
/// </summary>
public static class InternationalRecruits
{
    /// <summary>The class these shares start from; each later class adds the yearly step, up to the most.</summary>
    public const int FirstClass = 2027;
    /// <summary>The franchise and five-star prospects (<see cref="CollegeWorld.TopBand"/>).</summary>
    public const double TopStart = 0.45, TopStep = 0.02, TopMost = 0.65;
    /// <summary>Everyone else. Kept low: a lower US league takes only a few imports.</summary>
    public const double RestStart = 0.08, RestStep = 0.004, RestMost = 0.12;

    /// <summary>Scales both shares, for a tool's A/B (0: every recruit is American, as before). The game never changes it.</summary>
    public static double Scale { get; set; } = 1;

    /// <summary>How much of a class comes from abroad.</summary>
    public static double Share(int classOf, bool top)
    {
        int years = Math.Max(0, classOf - FirstClass);
        return Scale * (top ? Math.Min(TopMost, TopStart + TopStep * years) : Math.Min(RestMost, RestStart + RestStep * years));
    }

    /// <summary>Where they come from: the strongest basketball countries send the most, so a few of them can field a real rival.</summary>
    public static readonly (string Nation, double Weight)[] Nations =
    {
        ("France", 18), ("Canada", 16), ("Serbia", 13), ("Germany", 11), ("Spain", 11), ("Australia", 10), ("Greece", 6), ("Lithuania", 6),
        ("Slovenia", 5), ("Turkey", 5), ("Nigeria", 5), ("Italy", 4), ("Latvia", 3), ("Croatia", 2), ("Senegal", 2), ("Cameroon", 2),
        ("Congo DR", 2), ("Brazil", 2), ("Argentina", 2), ("Dominican Republic", 1.5), ("Puerto Rico", 1), ("Montenegro", 1),
        ("Bosnia and Herzegovina", 1), ("Finland", 1), ("Israel", 1), ("Georgia", 1), ("Japan", 1), ("China", 1), ("New Zealand", 1),
        ("Mali", 1), ("Poland", 0.5), ("Belgium", 0.5), ("Netherlands", 0.5), ("Sweden", 0.5), ("Philippines", 0.5), ("Egypt", 0.5),
    };

    /// <summary>Where a college player is from, in a sentence: his state ("Ohio"), or his country for one from abroad ("France"):
    /// the state on his record is only where he went to high school.</summary>
    public static string From(Model.Player p, string state) => p.Nationality == "USA" ? CollegeWorld.StateName(state)
        : p.Nationality is "Netherlands" or "Philippines" or "Dominican Republic" ? "the " + p.Nationality : p.Nationality;

    private const ulong Stream = 0x494E544C52454331UL; // "INTLREC1"

    /// <summary>The recruit's country and its names: "USA", or a country abroad for the class's share. Drawn from a stream of his
    /// own (the class's seed and his id), so no other draw in the summer moves.</summary>
    public static (Heritage Heritage, string Nation) Pick(ulong seed, int playerId, int classOf, bool top)
    {
        var rng = Heritages.StreamFor(seed ^ Stream, playerId);
        if (!rng.Chance(Share(classOf, top))) return (Heritages.All.First(h => h.Key == "us"), "USA");
        Span<double> w = stackalloc double[Nations.Length];
        for (int i = 0; i < w.Length; i++) w[i] = Nations[i].Weight;
        string nation = Nations[rng.WeightedIndex(w)].Nation;
        // The country's own home list first (weight 0), as the clubs abroad and the youth academies name their players.
        return (Heritages.All.Where(h => h.Nationalities.Contains(nation)).OrderBy(h => h.Weight > 0).First(), nation);
    }
}
