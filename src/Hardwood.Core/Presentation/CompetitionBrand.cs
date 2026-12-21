using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Run 357 (Danny's competition-branding note, Dec 5): a competition's mark wherever a page is about one. Its logo comes from the
/// player's own logo pack, by the first of <see cref="Names"/> ("|"-separated) that has a file; with none, a badge is drawn:
/// the letters on the competition's colour. No real competition's art ships. Presentation only.
/// </summary>
/// <param name="Text">The badge's letters ("NBA", "BIG TEN").</param>
/// <param name="Line">A second line on a big badge ("PLAYOFFS"), or "".</param>
/// <param name="Small">The letters on a small badge: eight at most ("PO", "CUP", "BIG TEN", "G LEAGUE").</param>
/// <param name="Title">The competition in words, for the tooltip.</param>
public sealed record CompetitionBrand(string Names, string Text, string Line, string Small, string Back, string Ink, string Title)
{
    private const string Gold = "#E2C172", White = "#FFFFFF", Black = "#0B0B0B", TopBack = "#14306A", NcaaBack = "#123A7A", FibaBack = "#0B4A6F";
    /// <summary>Deep colours for the leagues' and conferences' badges: white reads on all of them.</summary>
    private static readonly string[] Deep = { "#1D4272", "#6B1F2A", "#1F5F3C", "#4A2C7A", "#7A3E12", "#0F5A5E", "#5A1E5E", "#3A4150" };
    private static string ColourOf(string name)
    {
        uint h = 2166136261;   // FNV-1a: the same colour in every process
        foreach (char c in name) h = (h ^ c) * 16777619;
        return Deep[h % (uint)Deep.Length];
    }
    private static string Join(params string[] names) => string.Join("|", names.Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>A league's short mark ("NBA", "ACC", "LKL"): a short name as it is, its own capitals, or its initials.</summary>
    public static string MarkOf(string name)
    {
        if (name == "National Basketball Association") return "NBA";
        if (name.Length <= 6) return name.ToUpperInvariant();
        var words = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.FirstOrDefault(w => w.Length is >= 3 and <= 5 && w.All(char.IsUpper)) is { } caps) return caps;
        var initials = string.Concat(words.Where(w => char.IsUpper(w[0])).Select(w => w[0]).Take(4));
        if (initials.Length > 1) return initials;
        var capitals = string.Concat(name.Where(char.IsUpper).Take(4));   // "EuroLeague" → "EL"
        return capitals.Length > 1 ? capitals : name[..4].ToUpperInvariant();
    }

    /// <summary>A league's code as a file name, or "" when the file could be something else's: another competition's (the ACC is a
    /// conference and the Americas' Champions League, the NBL Australia's and the Czechs'), a country's flag or a TV channel.</summary>
    private static string Alias(string name, string code)
    {
        if (code.Length == 0 || code is "ESP" or "TUR" or "AUS" or "NBC") return "";
        bool Same(string x) => string.Equals(x, code, StringComparison.OrdinalIgnoreCase);
        return Competitions.Current.Any(p => p.Name != name && (Same(p.Short) || Same(MarkOf(p.Name)))) || CollegeWorld.Conferences.Any(c => Same(c.Short)) ? "" : code;
    }
    private static string LeagueMark(string name) => name.EndsWith("G League", StringComparison.Ordinal) ? "G LEAGUE" : MarkOf(name);   // "NBA G League" isn't "NBA"

    // ---------------------------------------------------------------- the brands
    /// <summary>A league game: the top league, a lower tier, a league abroad.</summary>
    public static CompetitionBrand League(string name, string shortName, bool top = false)
    {
        string mark = LeagueMark(top ? shortName : name);
        return new(Join(name, top ? "National Basketball Association" : Alias(name, shortName)), mark, "", mark, top ? TopBack : ColourOf(name), White, top ? shortName : name);
    }

    /// <summary>A league's playoffs (black and gold, as the broadcast is), its finals, or the series that aren't the playoffs.</summary>
    public static CompetitionBrand Playoffs(string name, string shortName, string stage, bool top = false)
    {
        string said = top ? shortName : name, mark = LeagueMark(said), code = top ? "" : Alias(name, shortName);
        string Coded(string what) => code.Length == 0 ? "" : $"{code} {what}";
        if (Postseason.IsThirdPlace(stage)) return new(Join($"{said} {Postseason.ThirdPlaceName}", Postseason.ThirdPlaceName), mark, "3RD PLACE", "3RD", top ? TopBack : ColourOf(name), White, $"{said} · {Postseason.ThirdPlaceName}");
        if (UsaPyramid.IsPromotion(stage)) return new(Join($"{said} {UsaPyramid.PromotionRound}", UsaPyramid.PromotionRound), mark, "PROMOTION", "UP", top ? TopBack : ColourOf(name), White, $"{said} · {UsaPyramid.PromotionRound}");
        bool finals = stage is "Finals" or "Final" or "Grand Final";
        return finals ? new(Join($"{said} Finals", $"{said} Final", Coded("Finals"), $"{said} Playoffs", Coded("Playoffs")), mark, "FINALS", "FINAL", Black, Gold, $"{said} Finals")
            : new(Join($"{said} Playoffs", Coded("Playoffs")), mark, "PLAYOFFS", "PO", Black, Gold, $"{said} Playoffs");
    }

    public static CompetitionBrand Cup() => new(Join(NbaCup.Name), MarkOf(NbaCup.Name.Replace(" Cup", "")), "CUP", "CUP", BroadcastPackage.CupPaint, BroadcastPackage.CupInk, NbaCup.Name);

    /// <summary>Run 499: the National Cup (every US club's knockout cup): its own mark, in every round.</summary>
    public static CompetitionBrand NationalCup() => new(Join(Hardwood.Core.Season.NationalCup.Name, "US National Cup"), "NATIONAL", "CUP", "NAT CUP", NationalCupBack, White, Hardwood.Core.Season.NationalCup.Name);
    private const string NationalCupBack = "#7A1F2B";

    /// <summary>A continental cup: its own mark, in every round.</summary>
    public static CompetitionBrand Continental(string name, string shortName) => new(Join(name, Alias(name, shortName)), MarkOf(name), "", MarkOf(name), ColourOf(name), White, name);

    public static CompetitionBrand Conference(ConferenceInfo c) =>
        new(Join(c.Name, c.Short), c.Short.Length <= 9 ? c.Short.ToUpperInvariant() : MarkOf(c.Short), "", c.Short.Length <= 7 ? c.Short.ToUpperInvariant() : MarkOf(c.Short.Contains(' ') ? c.Short : c.Name), ColourOf(c.Name), White, c.Name);

    public static CompetitionBrand Ncaa() => new("NCAA|College basketball", "NCAA", "", "NCAA", NcaaBack, White, "College basketball");

    /// <summary>A college event: March Madness, a conference's tournament, the NIT, an invitational or a showcase.</summary>
    public static CompetitionBrand CollegeEvent(string ev, int year)
    {
        if (ev == CollegeWorld.Madness) return new(Join($"{ev} {year}", ev, "NCAA Tournament"), "MARCH", "MADNESS", "MM", NcaaBack, White, ev);
        if (ArenaDress.ConferenceOfEvent(ev) is { } c)
            return Conference(c) with { Names = Join($"{ev} {year}", ev, $"{c.Name} Tournament", $"{c.Short} Tournament", c.Name, c.Short), Line = "TOURNEY", Title = ev };
        return new(Join($"{ev} {year}", ev), MarkOf(ev), "", MarkOf(ev), ColourOf(ev), White, ev);
    }

    /// <summary>A national-team event ("FIBA Basketball World Cup 2027", "EuroBasket 2029", "FIBA Qualifiers").</summary>
    public static CompetitionBrand National(string title)
    {
        string bare = title.Length > 5 && title[^5] == ' ' && title[^4..].All(char.IsDigit) ? title[..^5] : title;
        // The live title is the short one ("World Cup 2027", "Olympics 2028"); both forms look for the same files.
        if (bare.StartsWith("U23", StringComparison.Ordinal)) return   // a game event, not FIBA's
            new(Join(title, bare), "U23", "NATIONS CUP", "U23", FibaBack, White, title);
        string line = bare.Contains("qualif", StringComparison.OrdinalIgnoreCase) ? "QUALIFIERS" : bare.Contains("World Cup", StringComparison.Ordinal) ? "WORLD CUP" : bare.Contains("Olympic", StringComparison.Ordinal) ? "OLYMPICS"
            : bare.Replace("FIBA ", "", StringComparison.Ordinal).ToUpperInvariant() is { Length: <= 11 } s && s != "FIBA" ? s : "";
        return new(line switch
        {
            "WORLD CUP" => Join(title, "FIBA World Cup", "FIBA Basketball World Cup", "FIBA"),
            "OLYMPICS" => Join(title, "Olympics", "Olympic basketball tournament"),
            _ => Join(title, bare, bare.StartsWith("FIBA", StringComparison.Ordinal) || line == "QUALIFIERS" ? "" : $"FIBA {bare}", "FIBA"),
        }, line == "OLYMPICS" ? "OLY" : "FIBA", line, line == "OLYMPICS" ? "OLY" : "FIBA", FibaBack, White, title);
    }

    // ---------------------------------------------------------------- the round's, conference's or division's own mark (a logo file only)
    /// <summary>The names a round's logo file may have: "NBA East Semifinals", "Eastern Conference Semifinals", "NBA Conference
    /// Semifinals"; "Sweet 16". Never a bare "Final": another file could own it.</summary>
    public static string RoundNames(string competition, string stage)
    {
        if (stage.Length == 0) return "";
        foreach (var (conf, full) in new[] { ("East ", "Eastern Conference "), ("West ", "Western Conference ") })
            if (stage.StartsWith(conf, StringComparison.Ordinal)) return Join($"{competition} {stage}", full + stage[conf.Length..], $"{competition} Conference {stage[conf.Length..]}");
        return competition == CollegeWorld.Madness ? Join($"{competition} {stage}", stage is "Championship" ? "National Championship" : stage) : $"{competition} {stage}";
    }
    public static string DivisionNames(string league, string division) => division.Length == 0 ? "" : Join($"{league} {division} Division", $"{division} Division");

    // ---------------------------------------------------------------- the list for pack makers
    /// <summary>Every competition, conference, division and round the game looks for a logo file for, as "|"-separated names.</summary>
    public static IEnumerable<(string Group, IReadOnlyList<string> Names)> Files()
    {
        string top = Core.Names.Brand.TopShort;
        static IEnumerable<string> Book(string name, string sh, bool t) => new[] { League(name, sh, t).Names, Playoffs(name, sh, "", t).Names, Playoffs(name, sh, "Finals", t).Names };
        yield return (top, Book(Core.Names.Brand.TopShort, top, true).Append(Cup().Names).Append(NationalCup().Names).Append(Postseason.ThirdPlaceName).Append(UsaPyramid.PromotionRound).ToList());
        yield return ($"{top} rounds and divisions", new[] { "East First Round", "West First Round", "East Semifinals", "West Semifinals", "East Finals", "West Finals" }.Select(r => RoundNames(top, r))
            .Concat(new[] { NbaCup.QuarterFinal, NbaCup.SemiFinal, NbaCup.Final }.Select(r => RoundNames(NbaCup.Name, r)))
            .Concat(UsaPyramid.EastDivisions.Concat(UsaPyramid.WestDivisions).Select(d => DivisionNames(top, d))).ToList());
        yield return ("Leagues", Competitions.Current.Where(p => p.Kind == CompetitionKind.Domestic).SelectMany(p => Book(p.Name, p.Short, false)).Distinct().ToList());
        yield return ("Continental cups", Competitions.Current.Where(p => p.Kind == CompetitionKind.Continental).Select(p => Continental(p.Name, p.Short).Names).ToList());
        yield return ("College", new[] { Ncaa().Names, Join(CollegeWorld.Madness, "NCAA Tournament"), CollegeWorld.Nit }
            .Concat(Enumerable.Range(0, 7).Select(r => RoundNames(CollegeWorld.Madness, CollegeWorld.RoundName(r)))).ToList());
        yield return ("College conferences (and their tournaments: \"ACC Tournament.png\")", CollegeWorld.Conferences.Where(c => c.Real || !Core.Names.Brand.Real).Select(c => Conference(c).Names).ToList());
        yield return ("National teams", new[] { "World Cup", "Olympics", "EuroBasket", "AmeriCup", "AfroBasket", "Asia Cup", "FIBA Qualifiers", "U23 Nations Cup" }.Select(t => National(t).Names).ToList());
    }
}
