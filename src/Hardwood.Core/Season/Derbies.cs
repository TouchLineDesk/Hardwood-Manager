using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// L2 (run 475, USA depth plan; the critic's K81): a named derby between two clubs. <see cref="SameCity"/>: one city ("the
/// Milwaukee derby"; Brooklyn counts as New York); <see cref="SameMetro"/>: one metro area ("the Bay Area derby": San Jose v San
/// Francisco); otherwise two clubs in one state at tiers 3–5 ("the Wisconsin derby"), or one of the great derbies abroad (H457). Derived from the clubs' cities every time it's asked: nothing
/// is saved, and nothing here draws a random number or changes a result.
/// </summary>
public sealed record Derby(int A, int B, string Name, bool SameCity, bool SameMetro = true, bool Abroad = false)
{
    /// <summary>"Milwaukee derby": a heading or a score-bug tag.</summary>
    public string Title => Name.StartsWith("the ", StringComparison.Ordinal) ? char.ToUpperInvariant(Name[4]) + Name[5..] : Name;
    /// <summary>The short tag on a schedule tile.</summary>
    public const string Tag = "DERBY";
}

/// <summary>L2 (run 475): which clubs are derby rivals, by city, metro and state.</summary>
public static class Derbies
{
    /// <summary>The floor a derby puts under the rivalry's heat: a same-city derby starts Heated, a state derby Simmering.</summary>
    public const double CityFloor = 35, StateFloor = 20;

    /// <summary>Cities that share one metro area, by the metro's name in the derby ("the Los Angeles derby").</summary>
    private static readonly (string Metro, string[] Cities)[] Metros =
    {
        ("New York", new[] { "New York", "Brooklyn", "Long Island", "Westchester", "Yonkers", "Newark", "Jersey City", "Paterson" }),
        ("Los Angeles", new[] { "Los Angeles", "LA", "South Bay", "Long Beach", "Anaheim", "Irvine", "Riverside" }),
        ("Bay Area", new[] { "Golden State", "San Francisco", "Oakland", "San Jose", "Santa Cruz" }),
        ("Dallas", new[] { "Dallas", "Fort Worth", "Arlington", "Plano", "Frisco", "Garland", "Irving", "Texas" }),
        ("Washington", new[] { "Washington", "Capital City" }),
        ("Chicago", new[] { "Chicago", "Windy City", "Joliet", "Gary" }),
        ("Twin Cities", new[] { "Minnesota", "Minneapolis", "St. Paul" }),
        ("Detroit", new[] { "Detroit", "Motor City" }),
        ("Phoenix", new[] { "Phoenix", "Valley", "Mesa", "Scottsdale", "Chandler", "Tempe", "Glendale" }),
        ("Indianapolis", new[] { "Indiana", "Indianapolis", "Noblesville" }),
        ("Atlanta", new[] { "Atlanta", "College Park" }),
        ("Orlando", new[] { "Orlando", "Osceola" }),
        ("Portland", new[] { "Portland", "Rip City", "Vancouver" }),
        ("Salt Lake", new[] { "Utah", "Salt Lake City" }),
        ("Denver", new[] { "Denver", "Aurora" }),
        ("Las Vegas", new[] { "Las Vegas", "Henderson" }),
        ("South Florida", new[] { "Miami", "Fort Lauderdale" }),
        ("Tampa Bay", new[] { "Tampa", "St. Petersburg" }),
        ("Toronto", new[] { "Toronto", "Raptors" }),
        ("Seattle", new[] { "Seattle", "Tacoma", "Everett" }),
    };

    private static readonly Dictionary<string, string> MetroOf =
        Metros.SelectMany(m => m.Cities.Select(c => (c, m.Metro))).ToDictionary(x => x.c, x => x.Metro, StringComparer.OrdinalIgnoreCase);

    /// <summary>The pyramid's smaller towns' states (the bigger ones are in <see cref="People.CareerTies.StateOfClub"/>).</summary>
    private static readonly Dictionary<string, string> TownState = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Springfield"] = "MA", ["New Haven"] = "CT", ["Bridgeport"] = "CT", ["Manchester"] = "NH", ["Lewiston"] = "ME", ["Burlington"] = "VT",
        ["Lowell"] = "MA", ["Stamford"] = "CT", ["Waterbury"] = "CT", ["Bangor"] = "ME", ["Concord"] = "NH", ["Pittsfield"] = "MA",
        ["Yonkers"] = "NY", ["Jersey City"] = "NJ", ["Binghamton"] = "NY", ["Utica"] = "NY", ["Paterson"] = "NJ", ["Trenton"] = "NJ",
        ["Ithaca"] = "NY", ["Poughkeepsie"] = "NY", ["Schenectady"] = "NY",
        ["Allentown"] = "PA", ["Harrisburg"] = "PA", ["Wilmington"] = "DE", ["Scranton"] = "PA", ["Erie"] = "PA", ["Reading"] = "PA",
        ["Lancaster"] = "PA", ["Atlantic City"] = "NJ", ["Camden"] = "NJ", ["Annapolis"] = "MD", ["Frederick"] = "MD", ["Altoona"] = "PA",
        ["Virginia Beach"] = "VA", ["Charleston"] = "SC", ["Columbia"] = "SC", ["Greenville"] = "SC", ["Winston-Salem"] = "NC",
        ["Asheville"] = "NC", ["Rocky Mount"] = "NC", ["Roanoke"] = "VA", ["Fayetteville"] = "NC", ["Myrtle Beach"] = "SC",
        ["Huntsville"] = "AL", ["Savannah"] = "GA", ["Montgomery"] = "AL", ["Augusta"] = "GA", ["Mobile"] = "AL", ["Jackson"] = "MS",
        ["Macon"] = "GA", ["Valdosta"] = "GA", ["Tuscaloosa"] = "AL", ["Athens"] = "GA",
        ["Tallahassee"] = "FL", ["West Palm Beach"] = "FL", ["Gainesville"] = "FL", ["Pensacola"] = "FL", ["Sarasota"] = "FL",
        ["Fort Myers"] = "FL", ["Daytona Beach"] = "FL", ["Lakeland"] = "FL", ["Naples"] = "FL", ["Ocala"] = "FL",
        ["Lansing"] = "MI", ["Flint"] = "MI", ["Ann Arbor"] = "MI", ["Kalamazoo"] = "MI", ["Youngstown"] = "OH", ["Canton"] = "OH",
        ["Saginaw"] = "MI", ["Traverse City"] = "MI",
        ["Green Bay"] = "WI", ["Rockford"] = "IL", ["Peoria"] = "IL", ["South Bend"] = "IN", ["Evansville"] = "IN", ["Joliet"] = "IL",
        ["Champaign"] = "IL", ["Gary"] = "IN", ["Bloomington"] = "IL", ["Kenosha"] = "WI", ["Oshkosh"] = "WI",
        ["Lincoln"] = "NE", ["Fargo"] = "ND", ["Cedar Rapids"] = "IA", ["Topeka"] = "KS", ["Joplin"] = "MO", ["Duluth"] = "MN",
        ["St. Cloud"] = "MN", ["Davenport"] = "IA",
        ["Frisco"] = "TX", ["Garland"] = "TX", ["Irving"] = "TX", ["Amarillo"] = "TX", ["Waco"] = "TX", ["Denton"] = "TX", ["Abilene"] = "TX",
        ["Midland"] = "TX", ["Odessa"] = "TX", ["Tyler"] = "TX", ["Wichita Falls"] = "TX",
        ["Shreveport"] = "LA", ["Laredo"] = "TX", ["Lafayette"] = "LA", ["Beaumont"] = "TX", ["Brownsville"] = "TX", ["McAllen"] = "TX",
        ["Killeen"] = "TX", ["Galveston"] = "TX", ["Lake Charles"] = "LA",
        ["Broken Arrow"] = "OK", ["Edmond"] = "OK", ["Fort Smith"] = "AR", ["Rogers"] = "AR", ["Lawton"] = "OK", ["Jonesboro"] = "AR",
        ["Stillwater"] = "OK", ["Conway"] = "AR", ["Enid"] = "OK", ["Muskogee"] = "OK", ["Hot Springs"] = "AR", ["Pine Bluff"] = "AR",
        ["Fort Collins"] = "CO", ["Provo"] = "UT", ["Boulder"] = "CO", ["Ogden"] = "UT", ["Pueblo"] = "CO", ["Billings"] = "MT",
        ["Cheyenne"] = "WY", ["Missoula"] = "MT", ["Grand Junction"] = "CO", ["Bozeman"] = "MT", ["Idaho Falls"] = "ID",
        ["Scottsdale"] = "AZ", ["Reno"] = "NV", ["Chandler"] = "AZ", ["Tempe"] = "AZ", ["Glendale"] = "AZ", ["Santa Fe"] = "NM",
        ["Las Cruces"] = "NM", ["Flagstaff"] = "AZ", ["Yuma"] = "AZ", ["Prescott"] = "AZ",
        ["Irvine"] = "CA", ["Bakersfield"] = "CA", ["Santa Barbara"] = "CA", ["Modesto"] = "CA",
        ["Everett"] = "WA", ["Bellingham"] = "WA", ["Olympia"] = "WA", ["Yakima"] = "WA", ["Kennewick"] = "WA", ["Eugene"] = "OR",
        ["Salem"] = "OR", ["Bend"] = "OR", ["Medford"] = "OR",
    };

    private static readonly Dictionary<string, string> StateNames = new()
    {
        ["AL"] = "Alabama", ["AK"] = "Alaska", ["AZ"] = "Arizona", ["AR"] = "Arkansas", ["CA"] = "California", ["CO"] = "Colorado",
        ["CT"] = "Connecticut", ["DE"] = "Delaware", ["DC"] = "Washington", ["FL"] = "Florida", ["GA"] = "Georgia", ["HI"] = "Hawaii",
        ["ID"] = "Idaho", ["IL"] = "Illinois", ["IN"] = "Indiana", ["IA"] = "Iowa", ["KS"] = "Kansas", ["KY"] = "Kentucky",
        ["LA"] = "Louisiana", ["ME"] = "Maine", ["MD"] = "Maryland", ["MA"] = "Massachusetts", ["MI"] = "Michigan", ["MN"] = "Minnesota",
        ["MS"] = "Mississippi", ["MO"] = "Missouri", ["MT"] = "Montana", ["NE"] = "Nebraska", ["NV"] = "Nevada", ["NH"] = "New Hampshire",
        ["NJ"] = "New Jersey", ["NM"] = "New Mexico", ["NY"] = "New York", ["NC"] = "North Carolina", ["ND"] = "North Dakota",
        ["OH"] = "Ohio", ["OK"] = "Oklahoma", ["OR"] = "Oregon", ["PA"] = "Pennsylvania", ["RI"] = "Rhode Island", ["SC"] = "South Carolina",
        ["SD"] = "South Dakota", ["TN"] = "Tennessee", ["TX"] = "Texas", ["UT"] = "Utah", ["VT"] = "Vermont", ["VA"] = "Virginia",
        ["WA"] = "Washington State", ["WV"] = "West Virginia", ["WI"] = "Wisconsin", ["WY"] = "Wyoming",
    };

    /// <summary>Names one city goes by (Brooklyn is New York; "LA" is Los Angeles), for "across town".</summary>
    private static string CityOf(Team t) => t.City switch { "Brooklyn" => "New York", "LA" => "Los Angeles", _ => t.City };

    /// <summary>The metro area a club plays in (its city when no wider metro is listed).</summary>
    public static string Metro(Team t) => MetroOf.TryGetValue(t.City, out var m) ? m : t.City;

    /// <summary>The US state a club plays in (two letters), or null when the game doesn't know it.</summary>
    public static string? State(Team t) => People.CareerTies.StateOfClub(t) ?? TownState.GetValueOrDefault(t.City);

    /// <summary>
    /// The derby between two US clubs, or null. <paramref name="levelA"/>/<paramref name="levelB"/>: each club's USA pyramid
    /// level (1 the NBA … 5; 0 outside the pyramid). Same metro at any level; the same state only when both are at tiers 3–5.
    /// </summary>
    public static Derby? Between(Team a, Team b, int levelA, int levelB)
    {
        if (a.Id == b.Id || levelA <= 0 || levelB <= 0) return null;
        var (lo, hi) = a.Id < b.Id ? (a, b) : (b, a);
        string ma = Metro(a);
        if (string.Equals(ma, Metro(b), StringComparison.OrdinalIgnoreCase))
            return new Derby(lo.Id, hi.Id, $"the {ma} derby", string.Equals(CityOf(a), CityOf(b), StringComparison.OrdinalIgnoreCase));
        if (levelA >= 3 && levelB >= 3 && State(a) is { } sa && sa == State(b) && StateNames.TryGetValue(sa, out var name))
            return new Derby(lo.Id, hi.Id, $"the {name} derby", false, false);
        return null;
    }

    /// <summary>One of the great derbies abroad (H457): "the Belgrade derby" in one city, else "the Madrid–Barcelona derby".</summary>
    public static Derby Abroad(Team a, Team b)
    {
        var (lo, hi) = a.Id < b.Id ? (a, b) : (b, a);
        bool same = string.Equals(a.City, b.City, StringComparison.OrdinalIgnoreCase);
        return new Derby(lo.Id, hi.Id, same ? $"the {a.City} derby" : $"the {lo.City}–{hi.City} derby", same, same, Abroad: true);
    }
}
