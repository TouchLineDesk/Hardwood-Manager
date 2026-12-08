namespace Hardwood.Core.International;

/// <summary>
/// H416 (run 375): the colours a national team plays in (its usual kit colour, and a second from its flag), by FIBA code. The
/// first is never light: it is the home kit on the court, against the visitors' white, and the score box under white text.
/// A nation without an entry keeps FIBA blue. Pure lookup: nothing saved.
/// </summary>
public static class NationColours
{
    public const string Blue = "#1D3FA3", White = "#FFFFFF";

    private static readonly Dictionary<string, (string Primary, string Secondary)> ByCode = new(StringComparer.OrdinalIgnoreCase);

    static NationColours()
    {
        void Add(string primary, string secondary, string codes)
        {
            foreach (var c in codes.Split(' ')) ByCode[c] = (primary, secondary);
        }
        const string red = "#C8102E", gold = "#F5C518", green = "#00713D", navy = "#12275C", sky = "#2F7FC1", orange = "#D9580D", black = "#1B1B1F", maroon = "#7A1531";
        Add(navy, red, "USA FRA GBR NOR CZE SVK ISL CRC CUB PAN DOM");
        Add(red, White, "CAN ESP DEN POL AUT SUI TUR TUN GEO CRO PUR PER CHI BRN INA SRB ENG LBN");
        Add(sky, White, "ARG URU GRE ISR HON NCA GUM SLO FIN KAZ");
        Add(green, gold, "BRA LTU CMR SEN MLI RSA AUS JAM GUI");
        Add(green, White, "NGR KSA PAK IRI IRL MEX HUN BUL ALG");
        Add(navy, gold, "BIH SWE UKR ROU CPV COL ECU GAB ISV RWA");
        Add(Blue, White, "ITA PHI KOR HAI PAR IND TPE EST CYP");
        Add(black, White, "NZL GER SUD SSD KEN UGA TTO GHA EGY");
        Add(black, gold, "BEL");
        Add(orange, White, "NED CIV");
        Add(maroon, White, "LAT QAT VEN");
        Add(red, gold, "CHN MNE MKD ANG MAR BLR");
        Add("#0076A8", gold, "BAH COD CGO CAF");
        Add("#B01030", navy, "JPN POR RUS JOR SYR");
    }

    public static (string Primary, string Secondary) Of(string code) => ByCode.TryGetValue(code, out var c) ? c : (Blue, White);
}
