using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Visual run V5 (PV3): the businesses on a club's board. None of them exists; which ones a club has follows from where it plays (the coast, the hills, the desert, farm country, a campus, and abroad its part of the world), and
/// two carry the town's name. Stable for a club: from its name, no random number.
/// </summary>
public static class TownBoard
{
    private static readonly string[] Any = { "TWO OTTERS COFFEE", "GRUBB & DALE TIRES", "PIPWICK'S PIES", "OAFSTEAD MATTRESS", "BRINDLEBY PLUMBING", "THE LEFT SHOE CO.", "MOP & MARLOW CLEANERS", "WIMBLECOTT HARDWARE", "DR. PEBBLEY DENTIST", "NOODLE & SONS NOODLES", "SQUEAKY PETE'S CAR WASH", "HUMDINGER HEATING", "ODD SOCK LAUNDRY", "THE PATIENT BARBER" };
    /// <summary>Before the town's name: "PIPWICK PIES · DAYTON".</summary>
    private static readonly string[] Named = { "PIPWICK PIES", "GRUBB TIRES", "OAFSTEAD BEDS", "WIMBLECOTT", "MARLOW MOPS", "BRINDLEBY", "HUMDINGER", "PEBBLEY" };
    /// <summary>By the kind of place.</summary>
    private static readonly Dictionary<string, string[]> Local = new()
    {
        ["sea"] = new[] { "BARNACLE BO'S CHOWDER", "SALTY PIPWICK BOATS", "THE SOGGY GULL GRILL", "KNOT & ANCHOR ROPE", "LOW TIDE SURF SHOP" },
        ["high"] = new[] { "TUMBLEDOWN CAMP GEAR", "GOATS ON SKIS LODGE", "THE LOST MITTEN CO.", "BIG BOULDER BIKES" },
        ["dry"] = new[] { "CACTUS NED'S CHILI", "DUSTY BOOT STORE", "THE COOL LIZARD CAFE", "SHADY PORCH FANS" },
        ["farm"] = new[] { "HOBBLEY TRACTORS", "BUTTERWICK DAIRY", "THE BIG GOURD MARKET", "MUDDY GATE FEED" },
        ["wood"] = new[] { "MOSSY LOG CABINS", "RAINY DAY UMBRELLAS", "THE TALL PINE SAWMILL", "BEARLY AWAKE COFFEE" },
        ["south"] = new[] { "PEACHY PIPWICK JAM", "AUNT DOTTIE'S BISCUITS", "THE LAZY CATFISH", "SWEET PORCH TEA CO." },
        ["campus"] = new[] { "MIDNIGHT WAFFLE HUT", "USED BOOK BURROW", "PAGE & PIPWICK COPIES", "SOCK & BUNDLE LAUNDRY", "THE 3 AM BURRITO" },
        ["warm"] = new[] { "TIRED DONKEY OLIVES", "TWO GOATS CHEESE", "SLOW BOAT FERRIES", "THE NAPPING CAT CAFE", "SUNNY STEP TILES" },
        ["cold"] = new[] { "WARM SOCK WOOL", "THE POLITE MOOSE", "BEETROOT BARON SOUPS", "AMBER OTTER JEWELS", "SNOWY OWL SKATES" },
        ["west"] = new[] { "LEAPING LOAF BAKERY", "WOBBLY WHEEL BIKES", "THE HUMBLE WAFFLE", "MOSS & MUSTARD DELI", "RAINY TUESDAY COATS" },
        ["latin"] = new[] { "THE HAPPY MANGO", "BIG PARROT PAINTS", "TUMBLE DRUM RECORDS", "HAMMOCK & HAT CO.", "THE DANCING CHILI" },
        ["east"] = new[] { "MIDNIGHT NOODLE CART", "PAPER CRANE PRINTING", "THE QUIET TEAPOT", "TINY ROBOT REPAIRS", "LUCKY CARP UMBRELLAS" },
        ["africa"] = new[] { "TALL BAOBAB JUICE", "THE SINGING DRUM SHOP", "RED EARTH POTTERY", "BRIGHT KITE FABRICS" },
        ["down under"] = new[] { "THE LOUD COCKATOO", "DUSTY BOOT STORE", "WONKY SURFBOARD CO.", "THE SLEEPY WOMBAT" },
    };
    private static bool In(string? state, string all) => state != null && $" {all} ".Contains($" {state} ");

    /// <summary>The kind of place a club plays in: a US state's, or its country's part of the world; null where the game doesn't know.</summary>
    public static string? Place(string? state, string country) =>
        In(state, "AZ NM NV TX OK") ? "dry" : In(state, "WA OR ID") ? "wood" : In(state, "CO UT MT WY WV VT AK") ? "high" : In(state, "AL GA MS LA AR TN KY SC") ? "south"
        : In(state, "IA KS NE ND SD MO IN IL WI MN OH MI PA") ? "farm" : In(state, "MA RI CT NJ DE MD VA NC FL ME NH HI CA NY DC") ? "sea" : country switch
        {
            "Spain" or "Italy" or "Greece" or "Turkey" or "Israel" or "Croatia" or "Montenegro" or "Serbia" or "Slovenia" or "Bosnia and Herzegovina" or "North Macedonia" or "Monaco" or "United Arab Emirates" => "warm",
            "Lithuania" or "Latvia" or "Estonia" or "Poland" or "Czechia" or "Russia" or "Belarus" or "Kazakhstan" or "Canada" or "Romania" => "cold",
            "Germany" or "France" or "Belgium" or "Netherlands" or "Austria" => "west",
            "Argentina" or "Brazil" or "Puerto Rico" or "Mexico" or "Uruguay" => "latin",
            "Japan" or "China" or "Korea" or "Philippines" => "east",
            "Australia" or "New Zealand" => "down under",
            "Nigeria" or "Senegal" or "Egypt" or "Tunisia" or "Angola" or "Morocco" or "Mali" or "Rwanda" or "Cameroon" or "Libya" => "africa",
            _ => null,
        };

    private static readonly Lazy<Dictionary<string, string>> Countries = new(() => World.Competitions.All.SelectMany(p => p.Clubs.Concat(World.RealClubs.MoreOf(p.Key)).Select(c => (Key: $"{c.City}|{c.Name}", Country: c.Country is { Length: > 0 } own ? own : p.Country))).Where(x => x.Country.Length > 0).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().Country));
    /// <summary>The country of a club abroad, its own or its league's; "" for an American one or one the game doesn't know.</summary>
    public static string CountryOf(Team t) => t.City == "Toronto" || t.Name == "905" ? "Canada" : t.City == "Mexico City" ? "Mexico" : Countries.Value.GetValueOrDefault($"{t.City}|{t.Name}", "");

    /// <summary>Six businesses for a club: its own part of the world's first, two with the town's name.</summary>
    public static IReadOnlyList<string> Shops(Team t, string? state, string country, bool college)
    {
        uint k = 2166136261; foreach (char c in Hardwood.Core.World.RealClubs.PlainName($"{t.City}|{t.Name}|board")) k = unchecked((k ^ c) * 16777619);
        IEnumerable<string> Mixed(IEnumerable<string> all) => all.OrderBy(z => { uint q = k; foreach (char c in z) q = unchecked((q ^ c) * 16777619); return q ^ q >> 13; }).ThenBy(z => z, StringComparer.Ordinal);
        string town = t.City.Split(" (")[0].ToUpperInvariant();
        var place = Place(state, country) is { } p ? Local[p] : Array.Empty<string>();
        var here = Mixed(Named).Select(n => $"{n} · {town}").Where(n => n.Length <= ArenaNight.PanelChars).Take(2).ToList();
        var own = Mixed(college ? place.Concat(Local["campus"]) : place).Take(2).ToList(); 
        // (Nobody is on the board twice: "PIPWICK'S PIES" leaves room for "PIPWICK PIES · DAYTON".)
        string Owner(string n) => n.Split(' ', '\'').First(w => w is not "THE"); var taken = here.Concat(own).Select(Owner).ToHashSet(); var rest = Mixed(Any).Where(n => !taken.Contains(Owner(n))).ToList();
        // One of each in turn: the place's, the town's, anybody's.
        var x = new List<string>(); for (int i = 0; i < 4; i++) { if (i < own.Count) x.Add(own[i]); if (i < here.Count) x.Add(here[i]); x.Add(rest[i]); }
        return x.Concat(rest.Skip(4)).Distinct().Take(6).ToList();
    }
}
