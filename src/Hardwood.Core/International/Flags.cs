namespace Hardwood.Core.International;

/// <summary>
/// Danny's Dec 1 note <c>-flags</c> (run 280): which flag a nation flies. Every nation the game knows (<see cref="NationalTeams"/>)
/// maps its FIBA code to the ISO 3166-1 alpha-2 code of its flag image (flag-icons, MIT; rendered to PNG by
/// <c>tools/Assets/flags.py</c> and embedded in the desktop app as <c>Assets/Flags/&lt;iso&gt;.png</c>). Pure lookup: no RNG, nothing saved.
/// </summary>
public static class Flags
{
    /// <summary>FIBA code → ISO alpha-2 (lower case). Chinese Taipei has no entry: FIBA has it play under its own federation flag, not
    /// a national one, so the game shows its code instead (#1352).</summary>
    private static readonly Dictionary<string, string> IsoByFiba = new(StringComparer.OrdinalIgnoreCase)
    {
        // Americas
        ["USA"] = "us", ["CAN"] = "ca", ["ARG"] = "ar", ["BRA"] = "br", ["URU"] = "uy", ["DOM"] = "do", ["PUR"] = "pr", ["MEX"] = "mx",
        ["BAH"] = "bs", ["JAM"] = "jm", ["HAI"] = "ht", ["VEN"] = "ve", ["COL"] = "co", ["CHI"] = "cl", ["PAN"] = "pa", ["CUB"] = "cu",
        ["PAR"] = "py", ["PER"] = "pe", ["ECU"] = "ec", ["TTO"] = "tt", ["ISV"] = "vi", ["NCA"] = "ni", ["CRC"] = "cr", ["HON"] = "hn",
        // Europe
        ["SRB"] = "rs", ["CRO"] = "hr", ["SLO"] = "si", ["BIH"] = "ba", ["MNE"] = "me", ["MKD"] = "mk", ["FRA"] = "fr", ["GER"] = "de",
        ["AUT"] = "at", ["ESP"] = "es", ["ITA"] = "it", ["GRE"] = "gr", ["TUR"] = "tr", ["ISR"] = "il", ["FIN"] = "fi", ["SWE"] = "se",
        ["NOR"] = "no", ["DEN"] = "dk", ["LTU"] = "lt", ["LAT"] = "lv", ["EST"] = "ee", ["UKR"] = "ua", ["GEO"] = "ge", ["BEL"] = "be",
        ["NED"] = "nl", ["POL"] = "pl", ["CZE"] = "cz", ["POR"] = "pt", ["SUI"] = "ch", ["GBR"] = "gb", ["IRL"] = "ie", ["HUN"] = "hu",
        ["SVK"] = "sk", ["BUL"] = "bg", ["ROU"] = "ro", ["ISL"] = "is", ["CYP"] = "cy", ["RUS"] = "ru", ["BLR"] = "by",
        // Africa
        ["SEN"] = "sn", ["CMR"] = "cm", ["NGR"] = "ng", ["MLI"] = "ml", ["COD"] = "cd", ["EGY"] = "eg", ["TUN"] = "tn", ["MAR"] = "ma",
        ["ANG"] = "ao", ["RWA"] = "rw", ["RSA"] = "za", ["CIV"] = "ci", ["SSD"] = "ss", ["SUD"] = "sd", ["GUI"] = "gn", ["CPV"] = "cv",
        ["GAB"] = "ga", ["GHA"] = "gh", ["KEN"] = "ke", ["UGA"] = "ug", ["CGO"] = "cg", ["CAF"] = "cf",
        // Asia and Oceania
        ["AUS"] = "au", ["NZL"] = "nz", ["JPN"] = "jp", ["CHN"] = "cn", ["PHI"] = "ph", ["KOR"] = "kr", ["LBN"] = "lb", ["IND"] = "in",
        ["PAK"] = "pk", ["KAZ"] = "kz", ["IRI"] = "ir", ["JOR"] = "jo", ["QAT"] = "qa", ["KSA"] = "sa", ["INA"] = "id", ["SYR"] = "sy",
        ["BRN"] = "bh", ["GUM"] = "gu",
    };

    /// <summary>Every ISO code the game can ask for (the PNGs that must ship).</summary>
    public static IReadOnlyCollection<string> AllIso => IsoByFiba.Values;

    /// <summary>The nation for a FIBA code or a nationality ("ESP", "Spain", "South Korea"), or null.</summary>
    public static Nation? Resolve(string? codeOrNationality)
    {
        if (string.IsNullOrWhiteSpace(codeOrNationality)) return null;
        return NationalTeams.ByCode(codeOrNationality) ?? NationalTeams.NationOf(codeOrNationality);
    }

    /// <summary>The flag image's ISO code for a FIBA code or a nationality, or null when the game has no flag for it.</summary>
    public static string? Iso(string? codeOrNationality) =>
        Resolve(codeOrNationality) is { } n && IsoByFiba.TryGetValue(n.Code, out var iso) ? iso : null;
}
