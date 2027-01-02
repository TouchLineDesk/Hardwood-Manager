using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.World;

/// <summary>
/// The USA pyramid below the top league (decisions #73, #78-79, #91-94; Danny's D33 and D39 A, #344, #385): four tiers of 32
/// (The Championship, National League One, Two and Three), each in an East and a West conference of four regional divisions,
/// linked by promotion and relegation (division winners up, the last in each division down). Every club has a home area
/// (from its city), which places it in a division. Careers from before D39 A had six regional and sixteen local leagues
/// below tier 3; they convert at their next summer.
/// </summary>
public static class UsaPyramid
{
    public const string Tier2 = "usa2", Tier3 = "usa3", Tier4 = "usa4", Tier5 = "usa5";
    /// <summary>The four tiers below the top league, every one 32 clubs in Danny's division format (D33, and D39 A for tiers 4-5, #385).</summary>
    public static readonly string[] LowerTiers = { Tier2, Tier3, Tier4, Tier5 };
    /// <summary>A tier played in two conferences of four divisions of four (tiers 2-5). An older career's regional and local
    /// leagues are not, until its next summer turns them into tiers 4 and 5.</summary>
    public static bool IsNational(string key) => key is Tier2 or Tier3 or Tier4 or Tier5;
    /// <summary>The pro tiers (the top league, The Championship, National League One) have 32 clubs each since Danny's D33
    /// design (#344, D36 A): two conferences of four divisions of four (24 in tiers 2-3 before).</summary>
    public const int NationalSize = 32, ProSize = 32, RegionalSize = 18;
    /// <summary>A regional league doesn't refill from a local league this small (review #11).</summary>
    public const int LocalFloor = 8;
    /// <summary>Clubs moving between the pro tiers each summer: the 4th-placed team in each of the eight divisions down, the
    /// eight division winners below up (#344; six before, #319; three before that, #79, #91).</summary>
    public const int NationalSwaps = 8;

    /// <summary>The pro tiers' division names by conference, in quadrant order: north-east, south-east, north-west, south-west
    /// of the conference (#355). The NBA's six real names are kept where they fit; "South" and "Midwest" are the two new ones.</summary>
    // Each conference's four divisions, by quadrant: north-east, south-east, north-west, south-west (ConferenceDivisions).
    private static readonly string[] MadeUpEast = { "Atlantic", "Southeast", "Central", "South" };
    private static readonly string[] MadeUpWest = { "Midwest", "Southwest", "Northwest", "Pacific" };
    /// <summary>Danny's names in real careers (#432): East Revolution, Sunbelt, Great Lakes, National Road; West Frontier,
    /// Gulf, Cascade, Mojave, in the same quadrant order.</summary>
    private static readonly string[] RealEast = { "Revolution", "Sunbelt", "Great Lakes", "National Road" };
    private static readonly string[] RealWest = { "Frontier", "Gulf", "Cascade", "Mojave" };
    public static string[] EastDivisions => Names.Brand.Real ? RealEast : MadeUpEast;
    public static string[] WestDivisions => Names.Brand.Real ? RealWest : MadeUpWest;
    /// <summary>A conference's division names for a career's world, said explicitly (tests and careers can run side by side).</summary>
    public static string[] DivisionNames(Conference conf, bool real) => real ? (conf == Conference.East ? RealEast : RealWest) : (conf == Conference.East ? MadeUpEast : MadeUpWest);

    public sealed record Area(string Key, string Name, string Short, string Region, string[] Cities);

    public static readonly (string Key, string Name, string Short)[] Regions =
    {
        ("ne", "Northeast League", "NEL"), ("se", "Southeast League", "SEL"), ("mw", "Midwest League", "MWL"),
        ("sc", "South Central League", "SCL"), ("mt", "Mountain League", "MTL"), ("pa", "Pacific League", "PCL"),
    };

    /// <summary>The sixteen local areas (each a local league), biggest markets first.</summary>
    public static readonly Area[] Areas =
    {
        new("nen", "New England League", "NEN", "ne", new[] { "Boston", "Providence", "Hartford", "Worcester", "Springfield", "New Haven", "Bridgeport", "Manchester", "Lewiston", "Burlington", "Lowell", "Stamford", "Waterbury", "Bangor", "Concord", "Pittsfield" }),
        new("nyl", "Empire State League", "ESL", "ne", new[] { "New York", "Buffalo", "Rochester", "Syracuse", "Albany", "Yonkers", "Long Island", "Newark", "Jersey City", "Binghamton", "Utica", "Paterson", "Trenton", "Ithaca", "Poughkeepsie", "Schenectady" }),
        new("mid", "Mid-Atlantic League", "MAL", "ne", new[] { "Philadelphia", "Pittsburgh", "Baltimore", "Washington", "Allentown", "Harrisburg", "Wilmington", "Scranton", "Erie", "Reading", "Lancaster", "Atlantic City", "Camden", "Annapolis", "Frederick", "Altoona" }),
        new("car", "Carolinas League", "CAR", "se", new[] { "Charlotte", "Raleigh", "Richmond", "Norfolk", "Greensboro", "Durham", "Virginia Beach", "Charleston", "Columbia", "Greenville", "Winston-Salem", "Asheville", "Rocky Mount", "Roanoke", "Fayetteville", "Myrtle Beach" }),
        new("dix", "Dixie League", "DIX", "se", new[] { "Atlanta", "Nashville", "Memphis", "Birmingham", "Knoxville", "Chattanooga", "Huntsville", "Savannah", "Montgomery", "Augusta", "Mobile", "Jackson", "Macon", "Valdosta", "Tuscaloosa", "Athens" }),
        new("fla", "Sunshine League", "SUN", "se", new[] { "Miami", "Orlando", "Tampa", "Jacksonville", "Fort Lauderdale", "St. Petersburg", "Tallahassee", "West Palm Beach", "Gainesville", "Pensacola", "Sarasota", "Fort Myers", "Daytona Beach", "Lakeland", "Naples", "Ocala" }),
        new("gle", "Great Lakes League", "GLL", "mw", new[] { "Detroit", "Cleveland", "Columbus", "Cincinnati", "Toledo", "Akron", "Dayton", "Grand Rapids", "Lansing", "Flint", "Ann Arbor", "Kalamazoo", "Youngstown", "Canton", "Saginaw", "Traverse City" }),
        new("prl", "Prairie League", "PRA", "mw", new[] { "Chicago", "Milwaukee", "Indianapolis", "Fort Wayne", "Madison", "Green Bay", "Rockford", "Peoria", "South Bend", "Evansville", "Joliet", "Champaign", "Gary", "Bloomington", "Kenosha", "Oshkosh" }),
        new("pln", "Plains League", "PLN", "mw", new[] { "Minneapolis", "St. Louis", "Kansas City", "St. Paul", "Omaha", "Des Moines", "Wichita", "Lincoln", "Sioux Falls", "Fargo", "Cedar Rapids", "Topeka", "Joplin", "Duluth", "St. Cloud", "Davenport" }),
        new("txn", "North Texas League", "NTX", "sc", new[] { "Dallas", "Fort Worth", "Arlington", "Plano", "Lubbock", "Amarillo", "Frisco", "Garland", "Irving", "Waco", "Denton", "Abilene", "Midland", "Odessa", "Tyler", "Wichita Falls" }),
        new("gul", "Gulf Coast League", "GUL", "sc", new[] { "Houston", "San Antonio", "Austin", "New Orleans", "El Paso", "Baton Rouge", "Corpus Christi", "Shreveport", "Laredo", "Lafayette", "Beaumont", "Brownsville", "McAllen", "Killeen", "Galveston", "Lake Charles" }),
        new("okr", "Red River League", "RRL", "sc", new[] { "Oklahoma City", "Tulsa", "Little Rock", "Norman", "Broken Arrow", "Edmond", "Fort Smith", "Rogers", "Lawton", "Jonesboro", "Stillwater", "Conway", "Enid", "Muskogee", "Hot Springs", "Pine Bluff" }),
        new("rky", "Rockies League", "RKY", "mt", new[] { "Denver", "Salt Lake City", "Colorado Springs", "Boise", "Aurora", "Fort Collins", "Provo", "Boulder", "Ogden", "Pueblo", "Billings", "Cheyenne", "Missoula", "Grand Junction", "Bozeman", "Idaho Falls" }),
        new("dsw", "Desert League", "DES", "mt", new[] { "Phoenix", "Las Vegas", "Tucson", "Albuquerque", "Mesa", "Henderson", "Scottsdale", "Reno", "Chandler", "Tempe", "Glendale", "Santa Fe", "Las Cruces", "Flagstaff", "Yuma", "Prescott" }),
        new("cal", "Golden Coast League", "GCL", "pa", new[] { "Los Angeles", "San Francisco", "San Diego", "San Jose", "Sacramento", "Oakland", "Long Beach", "Fresno", "Anaheim", "Riverside", "Bakersfield", "Irvine", "Stockton", "Santa Barbara", "Modesto", "Santa Cruz" }),
        new("pnw", "Cascade League", "CAS", "pa", new[] { "Seattle", "Portland", "Spokane", "Tacoma", "Honolulu", "Anchorage", "Vancouver", "Eugene", "Salem", "Everett", "Bellingham", "Olympia", "Yakima", "Bend", "Medford", "Kennewick" }),
    };

    /// <summary>NABL divisions → the area a relegated club whose city isn't listed calls home.</summary>
    private static readonly Dictionary<string, string> DivisionHome = new()
    {
        ["Atlantic"] = "nyl", ["Central"] = "prl", ["Southeast"] = "dix", ["Northwest"] = "rky", ["Pacific"] = "cal", ["Southwest"] = "gul",
    };

    private static readonly Dictionary<string, string> CityArea =
        Areas.SelectMany(a => a.Cities.Select(c => (c, a.Key))).ToDictionary(x => x.c, x => x.Key, StringComparer.OrdinalIgnoreCase);

    public static string RegionalKey(string region) => $"usa-r-{region}";
    public static string LocalKey(string area) => $"usa-l-{area}";
    public static bool IsPyramid(string key) => IsNational(key) || key.StartsWith("usa-");

    /// <summary>U4 (run 483, H320): a pyramid league below the G League (tiers 3–5 and the regional and local leagues).</summary>
    public static bool BelowSecondTier(string key) => IsPyramid(key) && key != Tier2;
    /// <summary>L5 (run 485): the lower divisions where money is tight: tiers 3-5 (and an older career's regional and local
    /// leagues until they convert). The G League (tier 2) keeps its money.</summary>
    public static bool TightMoney(string key) => BelowSecondTier(key);

    /// <summary>A club's home area: from its city, else (an NABL club from a city we don't list) its division.</summary>
    public static string AreaOf(Team t) =>
        GLeagueClubs.Of(t) is { } g ? g.Area : CityArea.TryGetValue(t.City, out var a) ? a : TopCityArea.TryGetValue(t.City, out var c) ? c
        : DivisionHome.TryGetValue(t.Division, out var d) ? d : "prl";

    /// <summary>Top-league "cities" the area lists don't name (state or region names, and Toronto), so a relegated club still
    /// plays in its own region's division (#318).</summary>
    private static readonly Dictionary<string, string> TopCityArea = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Toronto"] = "nyl", ["Brooklyn"] = "nyl", ["Indiana"] = "prl", ["Minnesota"] = "pln", ["Utah"] = "rky", ["Golden State"] = "cal",
    };

    public static string RegionOf(Team t) => Areas.First(a => a.Key == AreaOf(t)).Region;

    /// <summary>Rough centre (latitude, longitude) of each local area, to group clubs that are close together (#318).</summary>
    private static readonly Dictionary<string, (double Lat, double Lon)> AreaCentre = new()
    {
        ["nen"] = (42.4, -71.5), ["nyl"] = (42.0, -75.5), ["mid"] = (40.0, -77.0), ["car"] = (35.5, -79.0), ["dix"] = (34.0, -86.0),
        ["fla"] = (28.0, -81.7), ["gle"] = (42.0, -83.5), ["prl"] = (42.0, -88.0), ["pln"] = (41.5, -95.0), ["txn"] = (32.8, -97.0),
        ["gul"] = (30.0, -95.5), ["okr"] = (35.5, -96.5), ["rky"] = (40.5, -108.0), ["dsw"] = (34.0, -112.0), ["cal"] = (36.0, -120.0),
        ["pnw"] = (46.0, -122.5),
    };

    /// <summary>Where the bigger cities are (latitude, longitude), so pro divisions group clubs that are really close (#355).
    /// Anything not listed uses its local area's centre.</summary>
    private static readonly Dictionary<string, (double Lat, double Lon)> CityAt = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Boston"] = (42.36, -71.06), ["New York"] = (40.71, -74.01), ["Brooklyn"] = (40.68, -73.94), ["Philadelphia"] = (39.95, -75.17),
        ["Toronto"] = (43.65, -79.38), ["Washington"] = (38.91, -77.04), ["Charlotte"] = (35.23, -80.84), ["Miami"] = (25.76, -80.19),
        ["Orlando"] = (28.54, -81.38), ["Atlanta"] = (33.75, -84.39), ["Cleveland"] = (41.50, -81.69), ["Detroit"] = (42.33, -83.05),
        ["Indiana"] = (39.77, -86.16), ["Indianapolis"] = (39.77, -86.16), ["Chicago"] = (41.88, -87.63), ["Milwaukee"] = (43.04, -87.91),
        ["Memphis"] = (35.15, -90.05), ["New Orleans"] = (29.95, -90.07), ["Minnesota"] = (44.98, -93.27), ["Minneapolis"] = (44.98, -93.27),
        ["Dallas"] = (32.78, -96.80), ["Houston"] = (29.76, -95.37), ["San Antonio"] = (29.42, -98.49), ["Oklahoma City"] = (35.47, -97.52),
        ["Denver"] = (39.74, -104.99), ["Utah"] = (40.76, -111.89), ["Salt Lake City"] = (40.76, -111.89), ["Phoenix"] = (33.45, -112.07),
        ["Los Angeles"] = (34.05, -118.24), ["Golden State"] = (37.80, -122.27), ["San Francisco"] = (37.77, -122.42), ["Oakland"] = (37.80, -122.27),
        ["Sacramento"] = (38.58, -121.49), ["Portland"] = (45.52, -122.68), ["Seattle"] = (47.61, -122.33),
        ["Providence"] = (41.82, -71.41), ["Hartford"] = (41.77, -72.67), ["Buffalo"] = (42.89, -78.88), ["Rochester"] = (43.16, -77.61),
        ["Pittsburgh"] = (40.44, -79.99), ["Baltimore"] = (39.29, -76.61), ["Newark"] = (40.74, -74.17), ["Long Island"] = (40.79, -73.13),
        ["Raleigh"] = (35.78, -78.64), ["Richmond"] = (37.54, -77.44), ["Norfolk"] = (36.85, -76.29), ["Nashville"] = (36.16, -86.78),
        ["Birmingham"] = (33.52, -86.80), ["Tampa"] = (27.95, -82.46), ["Jacksonville"] = (30.33, -81.66), ["Fort Lauderdale"] = (26.12, -80.14),
        ["Columbus"] = (39.96, -83.00), ["Cincinnati"] = (39.10, -84.51), ["St. Louis"] = (38.63, -90.20), ["Kansas City"] = (39.10, -94.58),
        ["Omaha"] = (41.26, -95.93), ["Fort Worth"] = (32.76, -97.33), ["Austin"] = (30.27, -97.74), ["El Paso"] = (31.76, -106.49),
        ["Tulsa"] = (36.15, -95.99), ["Little Rock"] = (34.75, -92.29), ["Colorado Springs"] = (38.83, -104.82), ["Boise"] = (43.62, -116.20),
        ["Las Vegas"] = (36.17, -115.14), ["Tucson"] = (32.22, -110.97), ["Albuquerque"] = (35.08, -106.65), ["San Diego"] = (32.72, -117.16),
        ["San Jose"] = (37.34, -121.89), ["Long Beach"] = (33.77, -118.19), ["Fresno"] = (36.74, -119.79), ["Spokane"] = (47.66, -117.43),
        ["Tacoma"] = (47.25, -122.44), ["Honolulu"] = (21.31, -157.86), ["Anchorage"] = (61.22, -149.90), ["Vancouver"] = (45.64, -122.66),
        ["Arlington"] = (32.74, -97.11), ["Plano"] = (33.02, -96.70), ["Lubbock"] = (33.58, -101.86), ["Baton Rouge"] = (30.45, -91.19),
        ["Grand Rapids"] = (42.96, -85.67), ["Toledo"] = (41.65, -83.54), ["Madison"] = (43.07, -89.40), ["Fort Wayne"] = (41.08, -85.14),
        ["Worcester"] = (42.26, -71.80), ["Syracuse"] = (43.05, -76.15), ["Albany"] = (42.65, -73.76), ["Greensboro"] = (36.07, -79.79),
        ["Durham"] = (35.99, -78.90), ["Knoxville"] = (35.96, -83.92), ["Chattanooga"] = (35.05, -85.31), ["St. Petersburg"] = (27.77, -82.64),
        ["Akron"] = (41.08, -81.52), ["Dayton"] = (39.76, -84.19), ["St. Paul"] = (44.95, -93.09), ["Des Moines"] = (41.59, -93.62),
        ["Wichita"] = (37.69, -97.34), ["Corpus Christi"] = (27.80, -97.40), ["Norman"] = (35.22, -97.44), ["Aurora"] = (39.73, -104.83),
        ["Mesa"] = (33.42, -111.83), ["Henderson"] = (36.04, -114.98), ["Anaheim"] = (33.84, -117.91), ["Riverside"] = (33.95, -117.40),
    };

    /// <summary>A club's location: its city if listed, else its local area's centre.</summary>
    public static (double Lat, double Lon) Location(Team t) =>
        GLeagueClubs.Of(t) is { } g ? (g.Lat, g.Lon) : CityAt.TryGetValue(t.City, out var c) ? c : AreaCentre.TryGetValue(AreaOf(t), out var a) ? a : (40, -90);

    /// <summary>
    /// One conference's four divisions (Danny's D33 design, #344, #355): the conference's eastern half split north and south,
    /// then its western half, named by quadrant (<see cref="EastDivisions"/>, <see cref="WestDivisions"/>). Eight clubs a half,
    /// four a division, when the conference has sixteen.
    /// </summary>
    public static List<(string Name, List<Team> Teams)> ConferenceDivisions(Conference conf, IEnumerable<Team> clubs)
    {
        var names = DivisionNames(conf, real: false); // the made-up world's geographic layout
        var byLon = clubs.OrderByDescending(t => Location(t).Lon).ThenBy(t => t.Id).ToList();
        int eastCount = (byLon.Count + 1) / 2;
        var result = new List<(string, List<Team>)>();
        int q = 0;
        foreach (var half in new[] { byLon.Take(eastCount).ToList(), byLon.Skip(eastCount).ToList() })
        {
            var ns = half.OrderByDescending(t => Location(t).Lat).ThenBy(t => t.Id).ToList();
            int north = (ns.Count + 1) / 2;
            result.Add((names[q++], ns.Take(north).OrderBy(t => t.Id).ToList()));
            result.Add((names[q++], ns.Skip(north).OrderBy(t => t.Id).ToList()));
        }
        return result.Where(d => d.Item2.Count > 0).ToList();
    }

    /// <summary>A national tier's two conferences: the eastern half of its clubs by longitude, then the western half.</summary>
    public static (List<Team> East, List<Team> West) ProConferences(IReadOnlyList<Team> clubs)
    {
        var byLon = clubs.OrderByDescending(t => Location(t).Lon).ThenBy(t => t.Id).ToList();
        int east = (byLon.Count + 1) / 2;
        return (byLon.Take(east).ToList(), byLon.Skip(east).ToList());
    }

    /// <summary>
    /// Lay out the top league in two conferences of four regional divisions (#344, #355), writing each club's conference and
    /// division. Clubs keep their conference; <paramref name="newcomers"/> join the conference nearer to them; then the
    /// conferences are evened out (the club nearest the other conference crosses, newcomers first). Only for a league with a
    /// pyramid below it at the pro size; anything else keeps its divisions.
    /// </summary>
    public static void RealignTop(League top, IEnumerable<Team> newcomers)
    {
        if (top.Teams.Count != ProSize) return;
        if (RealWorld.RealWorldData.IsReal(top)) { RealignReal(top, newcomers); return; }
        var fresh = newcomers.ToHashSet();
        var east = top.Teams.Where(t => !fresh.Contains(t) && t.Conference == Conference.East).ToList();
        var west = top.Teams.Where(t => !fresh.Contains(t) && t.Conference == Conference.West).ToList();
        double Mean(List<Team> l, double fallback) => l.Count == 0 ? fallback : l.Average(t => Location(t).Lon);
        foreach (var t in fresh.Where(top.Teams.Contains).OrderBy(t => t.Id))
        {
            double lon = Location(t).Lon;
            (Math.Abs(lon - Mean(east, -80)) <= Math.Abs(lon - Mean(west, -105)) ? east : west).Add(t);
        }
        int eastSize = ProSize / 2;
        while (east.Count > eastSize)
        {
            var t = east.OrderBy(x => fresh.Contains(x) ? 0 : 1).ThenBy(x => Location(x).Lon).ThenBy(x => x.Id).First();
            east.Remove(t); west.Add(t);
        }
        while (west.Count > ProSize - eastSize)
        {
            var t = west.OrderBy(x => fresh.Contains(x) ? 0 : 1).ThenByDescending(x => Location(x).Lon).ThenBy(x => x.Id).First();
            west.Remove(t); east.Add(t);
        }
        foreach (var (conf, list) in new[] { (Conference.East, east), (Conference.West, west) })
        foreach (var (name, teams) in ConferenceDivisions(conf, list))
        foreach (var t in teams) { t.Conference = conf; t.Division = name; }
    }

    /// <summary>The extra division in each conference of a real career's 32-team league (D37 C), and roughly where it sits.</summary>
    private static readonly (Conference Conf, string Name, double Lat, double Lon)[] ExtraDivisions =
        { (Conference.East, "National Road", 39.5, -80.0), (Conference.West, "Frontier", 37.5, -100.0) };

    /// <summary>A real NBA franchise's real conference and division (null for a club from the pyramid).</summary>
    public static (Conference Conf, string Division)? RealHome(Team t) =>
        RealWorld.RealWorldData.Teams.Concat(RealWorld.RealWorldData.Expansion).FirstOrDefault(r => r.City == t.City && r.Name == t.Name) is { } r
            ? (r.Conference == "East" ? Conference.East : Conference.West, r.Division) : null;

    internal static double Distance((double Lat, double Lon) a, (double Lat, double Lon) b)
    {
        double dLat = a.Lat - b.Lat, dLon = (a.Lon - b.Lon) * Math.Cos((a.Lat + b.Lat) / 2 * Math.PI / 180);
        return Math.Sqrt(dLat * dLat + dLon * dLon);
    }

    /// <summary>
    /// Danny's D37 C (#412) for real careers: the real teams keep their real divisions (Atlantic, Central, Southeast;
    /// Northwest, Pacific, Southwest), and only clubs that come up are placed. Each conference's fourth division (South in the
    /// East, Midwest in the West) holds the overflow: in a new career the real team in each real division nearest it moves
    /// there. After that nobody moves: each division loses its relegated club, and each promoted club takes the nearest
    /// opening (a real franchise coming back takes its own division's opening when it can).
    /// </summary>
    private static void RealignReal(League top, IEnumerable<Team> newcomers)
    {
        var fresh = newcomers.Where(top.Teams.Contains).ToHashSet();
        var all = RealEast.Select(d => (Conference.East, d)).Concat(RealWest.Select(d => (Conference.West, d))).ToList();
        const int size = 4;
        var stay = top.Teams.Where(t => !fresh.Contains(t)).ToList();
        // A layout to keep: every staying club in one of the eight divisions, none over four, and every real team in its real
        // division or its conference's extra one. Otherwise (a new career, or an older save drawn by geography) lay it out again.
        bool Valid(Team t) => all.Contains((t.Conference, t.Division))
            && (RealHome(t) is not { } h || (h.Conf == t.Conference && (h.Division == t.Division || ExtraDivisions.Any(x => x.Conf == h.Conf && x.Name == t.Division))));
        bool keep = stay.All(Valid) && stay.GroupBy(t => (t.Conference, t.Division)).All(g => g.Count() <= size);
        var slots = all.ToDictionary(x => x, _ => new List<Team>());
        var place = new List<Team>(fresh);
        if (keep)
            foreach (var t in stay) slots[(t.Conference, t.Division)].Add(t);
        else
        {
            foreach (var t in stay)
            {
                if (RealHome(t) is { } h) slots[(h.Conf, h.Division)].Add(t);
                else place.Add(t);
            }
            // Overflow: the real team nearest the extra division moves there, one at a time.
            foreach (var (conf, name, lat, lon) in ExtraDivisions)
                while (slots.Where(kv => kv.Key.Item1 == conf && kv.Key.Item2 != name).Any(kv => kv.Value.Count > size))
                {
                    var over = slots.Where(kv => kv.Key.Item1 == conf && kv.Key.Item2 != name && kv.Value.Count > size).ToList();
                    var (key, t) = over.SelectMany(kv => kv.Value.Select(t => (kv.Key, t)))
                        .OrderBy(x => Distance(Location(x.t), (lat, lon))).ThenBy(x => x.t.Id).First();
                    slots[key].Remove(t);
                    var extra = (conf, name);
                    if (slots[extra].Count < size) slots[extra].Add(t);
                    else slots.Where(kv => kv.Key.Item1 == conf && kv.Value.Count < size).OrderBy(kv => kv.Value.Count).First().Value.Add(t);
                }
        }
        // Openings go to the clubs still to place: a returning real team takes its own division's opening if there is one;
        // then, nearest first, each club takes the opening closest to it (by the division's other clubs, or where it sits).
        (double, double) Centre((Conference, string) key) => slots[key].Count > 0
            ? (slots[key].Average(t => Location(t).Lat), slots[key].Average(t => Location(t).Lon))
            : ExtraDivisions.FirstOrDefault(x => x.Conf == key.Item1 && x.Name == key.Item2) is { Name: not null } e ? (e.Lat, e.Lon) : (39.0, key.Item1 == Conference.East ? -80.0 : -105.0);
        foreach (var t in place.Where(t => RealHome(t) != null).OrderBy(t => t.Id).ToList())
        {
            var h = RealHome(t)!.Value;
            // Two coming back to one opening: the other takes his conference's extra division if it has room, else the nearest.
            var extraKey = (h.Conf, ExtraDivisions.First(x => x.Conf == h.Conf).Name);
            var key = slots[(h.Conf, h.Division)].Count < size ? (h.Conf, h.Division) : slots[extraKey].Count < size ? extraKey : default;
            if (key == default) continue;
            slots[key].Add(t);
            place.Remove(t);
        }
        while (place.Count > 0)
        {
            var open = slots.Where(kv => kv.Value.Count < size).Select(kv => kv.Key).ToList();
            if (open.Count == 0) break;
            var (t, key) = place.SelectMany(t => open.Select(k => (t, k))).OrderBy(x => Distance(Location(x.t), Centre(x.k))).ThenBy(x => x.t.Id).First();
            slots[key].Add(t);
            place.Remove(t);
        }
        foreach (var ((conf, name), teams) in slots)
            foreach (var t in teams) { t.Conference = conf; t.Division = name; }
    }

    /// <summary>A pyramid club's division in the paired layout (#424): one of its conference's four names.</summary>
    public static bool Labeled(Team t) => DivisionNames(t.Conference, true).Contains(t.Division) || DivisionNames(t.Conference, false).Contains(t.Division);

    private static bool RealLabels(IEnumerable<Team> clubs) => clubs.Any(t => DivisionNames(t.Conference, true).Contains(t.Division));

    /// <summary>Each of the eight divisions has an equal share of the clubs (four in a league of 32).</summary>
    public static bool Balanced(IReadOnlyCollection<Team> clubs) =>
        clubs.Count > 0 && clubs.Count % 8 == 0 && clubs.All(Labeled)
        && clubs.GroupBy(t => (t.Conference, t.Division)).Count() == 8 && clubs.GroupBy(t => (t.Conference, t.Division)).All(g => g.Count() == clubs.Count / 8);

    /// <summary>The geographic layout (#344, #355): the eastern half by longitude in the East, each half split in four.</summary>
    private static List<(string Name, List<Team> Teams)> Geographic(IReadOnlyList<Team> clubs, bool real)
    {
        if (real) return Regional(clubs);
        var (east, west) = ProConferences(clubs);
        return ConferenceDivisions(Conference.East, east).Select(d => ($"East · {d.Name}", d.Teams))
            .Concat(ConferenceDivisions(Conference.West, west).Select(d => ($"West · {d.Name}", d.Teams))).ToList();
    }

    /// <summary>
    /// Real careers (#432): a tier's clubs are laid out to match Danny's NBA divisions, each club in the division whose NBA
    /// teams sit nearest it (four a division, nearest pairs first), so a G League "Cascade" is the Pacific Northwest's too.
    /// </summary>
    private static List<(string Name, List<Team> Teams)> Regional(IReadOnlyList<Team> clubs)
    {
        (double, double) At(string city) => CityAt.TryGetValue(city, out var c) ? c : (40, -90);
        var anchors = RealWorld.RealWorldData.Teams.Concat(RealWorld.RealWorldData.Expansion)
            .GroupBy(r => (Conf: r.Conference == "East" ? Conference.East : Conference.West, r.Division))
            .Select(g => (g.Key.Conf, g.Key.Division, Lat: g.Average(r => At(r.City).Item1), Lon: g.Average(r => At(r.City).Item2))).ToList();
        var into = anchors.ToDictionary(a => (a.Conf, a.Division), _ => new List<Team>());
        // Every club takes its nearest division with room (nearest pairs first, four a division), then pairs of clubs swap
        // while that brings them nearer their divisions in total: the layout matches Danny's map across both conferences.
        int room = (clubs.Count + anchors.Count - 1) / Math.Max(1, anchors.Count);
        var placed = new HashSet<Team>();
        foreach (var (t, a) in clubs.SelectMany(t => anchors.Select(a => (t, a)))
                     .OrderBy(x => Distance(Location(x.t), (x.a.Lat, x.a.Lon))).ThenBy(x => x.t.Id))
        {
            if (placed.Contains(t) || into[(a.Conf, a.Division)].Count >= room) continue;
            into[(a.Conf, a.Division)].Add(t); placed.Add(t);
        }
        double D(Team t, (Conference, string) k) { var a = anchors.First(x => (x.Conf, x.Division) == k); return Distance(Location(t), (a.Lat, a.Lon)); }
        var keys = anchors.Select(x => (x.Conf, x.Division)).ToList();
        for (bool better = true; better; )
        {
            better = false;
            for (int i = 0; i < keys.Count; i++)
                for (int j = i + 1; j < keys.Count; j++)
                    foreach (var t1 in into[keys[i]].ToList())
                        foreach (var t2 in into[keys[j]].ToList())
                        {
                            if (!into[keys[i]].Contains(t1) || !into[keys[j]].Contains(t2)) continue;
                            if (D(t1, keys[j]) + D(t2, keys[i]) + 1e-9 < D(t1, keys[i]) + D(t2, keys[j]))
                            { into[keys[i]].Remove(t1); into[keys[j]].Remove(t2); into[keys[i]].Add(t2); into[keys[j]].Add(t1); better = true; }
                        }
        }
        return new[] { Conference.East, Conference.West }
            .SelectMany(conf => DivisionNames(conf, true)
                .Select(d => ($"{conf} · {d}", into.TryGetValue((conf, d), out var l) ? l.OrderBy(t => t.Id).ToList() : new List<Team>())))
            .Where(d => d.Item2.Count > 0).ToList();
    }

    /// <summary>
    /// Writes a national tier's divisions onto its clubs (Danny's paired divisions, #424). A tier already laid out keeps its
    /// divisions; one that isn't (a new world, an older save, a tier that just grew) is laid out by geography once. After
    /// that, clubs carry their division up and down: the 4th-placed club in a division drops into the same-named division
    /// of the tier below, and that division's winner takes its place.
    /// </summary>
    public static void LabelDivisions(WorldCompetition c, bool real, bool force = false)
    {
        // A tier still carrying the other world's names (a real career saved before #432) is laid out again too.
        if (!IsNational(c.Key) || (!force && Balanced(c.Clubs) && RealLabels(c.Clubs) == real)) return;
        foreach (var (name, teams) in Geographic(c.Clubs, real))
        {
            var parts = name.Split(" · ");
            var conf = parts[0] == "East" ? Conference.East : Conference.West;
            foreach (var t in teams) { t.Conference = conf; t.Division = parts[1]; }
        }
    }

    /// <summary>
    /// A pyramid league's divisions (Danny, #318), worked out from its clubs each time (no save change), East first:
    /// tiers 2 and 3 in six divisions of equal size, made of clubs close together (the eastern half split north to south in
    /// three, then the western half), each named after the local area most of its clubs come from; a regional league in one
    /// division per local area; a local league is one area, so one division. The six national divisions line up with the
    /// top league's (Atlantic, Central, Southeast; Northwest, Pacific, Southwest): a division winner takes the vacancy there.
    /// </summary>
    public static List<(string Name, List<Team> Teams)> Divisions(string key, IReadOnlyList<Team> clubs)
    {
        int level = Level(key);
        if (IsNational(key))
        {
            // Danny's paired divisions (#424): once laid out, a tier's clubs carry their division with them and keep it.
            if (clubs.Count > 0 && clubs.All(Labeled))
                return new[] { Conference.East, Conference.West }
                    .SelectMany(conf => DivisionNames(conf, RealLabels(clubs))
                        .Select(d => ($"{conf} · {d}", clubs.Where(t => t.Conference == conf && t.Division == d).OrderBy(t => t.Id).ToList())))
                    .Where(d => d.Item2.Count > 0).ToList();
            return Geographic(clubs, Names.Brand.Real);
        }
        if (level == 4)
        {
            var region = key["usa-r-".Length..];
            return Areas.Where(a => a.Region == region)
                .Select(a => (a.Name.Replace(" League", ""), clubs.Where(t => AreaOf(t) == a.Key).OrderBy(t => t.Id).ToList()))
                .Where(d => d.Item2.Count > 0).ToList();
        }
        var name1 = Profiles.FirstOrDefault(p => p.Key == key)?.Name ?? key;
        return new() { (name1, clubs.ToList()) };
    }

    /// <summary>Won its division in tiers 2-5 this season (so it goes up, #319).</summary>
    public static bool WonDivision(WorldCompetition c, Team t)
    {
        if (!IsNational(c.Key) || !c.Season.Fixtures.Any(f => f.Played)) return false;
        var table = c.Season.Table().Select(r => r.TeamId).ToList();
        var div = Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(t)).Teams;
        return div != null && table.FirstOrDefault(id => div.Any(x => x.Id == id)) == t.Id;
    }

    /// <summary>H639 (run 462): the division a tier 2–4 club (national or regional) is last in today (the place that goes
    /// down), or null: not in the relegation place, no game played yet, or tier 5 (nothing below it). Read by the board's weekly mood for a "stay up" goal.</summary>
    public static string? LastInDivision(WorldCompetition c, Team t)
    {
        if (Level(c.Key) is < 2 or > 4 || !c.Season.Fixtures.Any(f => f.Played && (f.HomeId == t.Id || f.AwayId == t.Id))) return null;
        var table = c.Season.Table().Select(r => r.TeamId).ToList();
        var (name, teams) = Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(t));
        if (teams == null || teams.Count < 2) return null;
        return table.LastOrDefault(id => teams.Any(x => x.Id == id)) == t.Id ? name.Split(" · ")[^1] : null;
    }

    /// <summary>The division a pyramid club plays in this season ("" outside the pyramid).</summary>
    public static string DivisionOf(string key, IReadOnlyList<Team> clubs, Team t) =>
        IsPyramid(key) ? Divisions(key, clubs).FirstOrDefault(d => d.Teams.Contains(t)).Name ?? "" : "";

    /// <summary>Pyramid level: 2 and 3 national, 4 regional, 5 local; 0 for anything else.</summary>
    public static int Level(string key) => key switch
    {
        Tier2 => 2, Tier3 => 3, Tier4 => 4, Tier5 => 5,
        _ => key.StartsWith("usa-r-") ? 4 : key.StartsWith("usa-l-") ? 5 : 0,
    };

    // ------------------------------------------------------------------------------------------
    // The clubs and leagues (fixed data, built the same way every time).

    /// <summary>The four lower tiers (tiers 2-5), plus the old regional and local leagues kept for older careers (built once,
    /// after the name lists below exist).</summary>
    public static CompetitionProfile[] Profiles => _built.Value.Profiles;
    // Lazy (run 108 review): Build also makes the renamed-clubs map, so it must run exactly once even if two threads ask.
    private static readonly Lazy<(CompetitionProfile[] Profiles, Dictionary<string, string> Former)> _built = new(Build);

    // H62 (run 108): no real or former NBA, ABA, WNBA or G League nickname, none of the fictional top league's, and no other
    // major-league club's. Swapped one for one, so the list keeps its 60 names and a seeded world draws the same numbers.
    private static readonly string[] Nicknames =
    {
        "Roughnecks", "Pines", "Foundry", "Mustangs", "Herons", "Rivermen", "Ospreys", "Kestrels", "Harriers", "Quarrymen", "Riveters", "Lumberjacks",
        "Stallions", "Express", "Anchors", "Marauders", "Bison", "Bandits", "Copperheads", "Admirals", "Blaze", "Ridgebacks", "Sentinels", "Outlaws",
        "Lancers", "Redwoods", "Cyclones", "Wardens", "Pathfinders", "Stingrays", "Wranglers", "Steelheads", "Owls", "Drifters", "Knights", "Ironclads",
        "Rattlers", "Miners", "Voyagers", "Sandpipers", "Gators", "Bulldogs", "Millers", "Tritons", "Skippers", "Prospectors", "Spartans", "Foxes",
        "Elks", "Hammers", "Navigators", "Highlanders", "Riggers", "Shoremen", "Shockers", "Keelers", "Stormbirds", "Canyoneers", "Archers", "Dragons",
    };

    /// <summary>The list before H62, index for index, so a club renamed by run 108 can be matched to its old name.</summary>
    private static readonly string[] FormerNicknames =
    {
        "Roughnecks", "Pines", "Foundry", "Mustangs", "Pioneers", "Rivermen", "Comets", "Thunder", "Mariners", "Ironmen", "Hawks", "Lumberjacks",
        "Stallions", "Express", "Monarchs", "Rapids", "Bison", "Coyotes", "Generals", "Admirals", "Blaze", "Vipers", "Sentinels", "Outlaws",
        "Grizzlies", "Redwoods", "Cyclones", "Hornets", "Marlins", "Stingrays", "Wranglers", "Steelheads", "Owls", "Falcons", "Knights", "Patriots",
        "Rattlers", "Miners", "Voyagers", "Barons", "Gators", "Bulldogs", "Raptors", "Tritons", "Condors", "Mavericks", "Spartans", "Colonels",
        "Rebels", "Clippers", "Navigators", "Highlanders", "Rangers", "Huskies", "Shockers", "Rockets", "Toros", "Bobcats", "Wolves", "Dragons",
    };

    /// <summary>Generated clubs renamed by H62/H87 (run 108): new full name → the name older versions generated. A name pack
    /// written for either name still finds the club (NamePack).</summary>
    public static IReadOnlyDictionary<string, string> FormerNames => _built.Value.Former;

    /// <summary>Names a pyramid club takes instead when its drawn nickname is already used in the four tiers (H87).</summary>
    private static readonly string[] SpareNicknames =
    {
        "Cormorants", "Lamplighters", "Ferrymen", "Stonecutters", "Signalmen", "Wayfarers", "Harvesters", "Sawyers", "Kingfishers", "Peregrines",
        "Ridgerunners", "Coasters", "Sunbirds", "Trailmen", "Iron Horses", "Mapmakers",
    };

    /// <summary>The nicknames generated clubs may carry (for tests).</summary>
    public static IReadOnlyList<string> AllNicknames => Nicknames.Concat(SpareNicknames).ToArray();

    private static readonly string[] Styles = { "United", "City", "BC", "Athletic", "Basketball Club", "FC" };
    /// <summary>The club-style names ("United", "FC"…), read-only so nobody can change what a seeded world draws.</summary>
    public static IReadOnlyList<string> ClubStyles => Styles;

    /// <summary>H62: club-style names that are real clubs in other sports (or read oddly, "Kansas City City"), never generated.</summary>
    public static IReadOnlySet<string> RealStyleNames => RealStyles;
    private static readonly HashSet<string> RealStyles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Charlotte FC", "Austin FC", "Miami FC", "San Antonio FC", "Dallas FC", "Cincinnati FC", "Tulsa FC", "Reading FC",
        "Orlando City", "New York City", "Detroit City", "St. Louis City", "Birmingham City", "Manchester City", "Lincoln City",
        "Atlanta United", "Minnesota United", "Manchester United", "Boston United", "New Mexico United",
        "Hartford Athletic", "Oakland Athletic", "Philadelphia Athletic", "Kansas City Athletic", "Sacramento Athletic",
    };

    private static bool StyleAllowed(string city, string style) =>
        !RealStyles.Contains($"{city} {style}") && !(style == "City" && city.EndsWith(" City", StringComparison.Ordinal));

    /// <summary>
    /// H62 (run 108): a readable code for a club. The city's own code first (initials, or its first three letters), then the
    /// city's first two letters (or initials) plus a letter of the club's name ("SEH" for Seattle Highlanders, never "SE2"),
    /// then other letters of the city. <paramref name="take"/> claims a code and says whether it was free.
    /// </summary>
    public static string ReadableCode(string city, string name, Func<string, bool> take)
    {
        var letters = new string(city.Where(char.IsLetter).ToArray()).ToUpperInvariant();
        var words = city.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
        string a = words.Length >= 2 ? $"{words[0][0]}{words[1][0]}{(words.Length > 2 ? words[2][0] : letters[^1])}".ToUpperInvariant() : letters[..Math.Min(3, letters.Length)];
        if (take(a)) return a;
        string two = words.Length >= 2 ? $"{words[0][0]}{words[1][0]}".ToUpperInvariant() : letters[..2];
        var nameLetters = new string(name.Where(char.IsLetter).ToArray()).ToUpperInvariant();
        // The name's initial, then its consonants, then its vowels: "RIT" for Richmond City reads better than "RII".
        foreach (var ch in nameLetters.Take(1).Concat(nameLetters.Skip(1).Where(c => !"AEIOU".Contains(c))).Concat(nameLetters.Skip(1)).Distinct())
            if (take(two + ch)) return two + ch;
        var l = letters;
        foreach (var b in new[] { $"{l[0]}{l[1]}{l[^1]}", $"{l[0]}{l[2 % l.Length]}{l[^1]}", $"{l[0]}{l[^2]}{l[^1]}", $"{l[0]}{l[1]}{l[3 % l.Length]}", $"{l[0]}{l[3 % l.Length]}{l[^1]}" })
            if (take(b)) return b;
        foreach (var ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZ")
            if (take(two + ch)) return two + ch;
        for (int i = 2; i < 10; i++) { var b = a[..2] + i; if (take(b)) return b; }
        return a;
    }

    private static (CompetitionProfile[], Dictionary<string, string>) Build()
    {
        var formerNames = new Dictionary<string, string>();
        var rng = new Rng(0x5059524D4944UL);
        // Every city gets a club; the biggest half of each area also gets a second ("United", "City"...). The draws are made
        // first and the names fixed afterwards (H62), so the random numbers are the same as before.
        var drawn = new List<(string city, string name, bool second, string area, double market)>();
        foreach (var area in Areas)
        {
            for (int i = 0; i < area.Cities.Length; i++)
            {
                var city = area.Cities[i];
                bool fcStyle = rng.Chance(0.3);
                string name = fcStyle ? rng.Pick(Styles) : rng.Pick(Nicknames);
                drawn.Add((city, name, false, area.Key, 16 - i + rng.NextDouble() * 4));
                if (i < 8)
                {
                    string second = rng.Pick(Styles.Where(s => s != name).ToArray());
                    drawn.Add((city, second, true, area.Key, 12 - i + rng.NextDouble() * 4));
                }
            }
        }
        var drawnAs = drawn.Select(d => ClubStyles.Contains(d.name) ? d.name : FormerNicknames[Array.IndexOf(Nicknames, d.name)]).ToList();
        // H62: a club-style name that is a real club elsewhere (Charlotte FC) takes the next style its city doesn't use.
        for (int k = 0; k < drawn.Count; k++)
        {
            var d = drawn[k];
            if (!ClubStyles.Contains(d.name) || StyleAllowed(d.city, d.name)) continue;
            var others = drawn.Where((x, j) => j != k && x.city == d.city).Select(x => x.name).ToHashSet();
            int at = Array.IndexOf(Styles, d.name);
            var pick = Enumerable.Range(1, Styles.Length - 1).Select(o => Styles[(at + o) % Styles.Length])
                .FirstOrDefault(s => !others.Contains(s) && StyleAllowed(d.city, s));
            if (pick != null) drawn[k] = d with { name = pick };
        }
        // H87: no two clubs in the four tiers share a nickname. The tiers are the biggest markets (below); the bigger club keeps
        // its name and the other takes the first nickname nobody in the tiers uses.
        var inTiers = drawn.Select((d, k) => (d, k)).OrderByDescending(x => x.d.market).Take(NationalSize * 4 + 2).ToList();
        var nickUsed = new HashSet<string>();
        var spare = Nicknames.Concat(SpareNicknames).ToList();
        foreach (var (d, k) in inTiers)
        {
            if (ClubStyles.Contains(d.name)) continue;
            if (nickUsed.Add(d.name)) continue;
            var fresh = spare.First(n => !nickUsed.Contains(n) && inTiers.All(x => x.d.name != n));
            nickUsed.Add(fresh);
            drawn[k] = d with { name = fresh };
        }
        for (int k = 0; k < drawn.Count; k++)
            if (drawn[k].name != drawnAs[k]) formerNames.TryAdd($"{drawn[k].city} {drawn[k].name}", $"{drawn[k].city} {drawnAs[k]}");
        // Codes must not clash with the fictional top league's, the real NBA's (and its two expansion clubs') or each other's.
        var used = new HashSet<string>(Generation.NamePool.Franchises.Select(f => f.Abbr)
            .Concat(RealWorld.RealWorldData.Teams.Select(t => t.Abbr)).Concat(RealWorld.RealWorldData.Expansion.Select(t => t.Abbr)));
        var clubs = drawn.Select(d => (seed: new ClubSeed(d.city, d.name, ReadableCode(d.city, d.name, used.Add), "USA"), area: d.area, market: d.market)).ToList();
        // Biggest markets start highest: tier 2, tier 3, then each region's next 18, the rest local.
        var byMarket = clubs.OrderByDescending(c => c.market).ToList();
        var tier2 = byMarket.Take(NationalSize).ToList();
        var tier3 = byMarket.Skip(NationalSize).Take(NationalSize).ToList();
        // Five tiers of 32 (Danny's D39 A, #385): the next 32 are tier 4 and the 34 after them tier 5 (two go up when a new
        // career's top league grows to 32). The other clubs of the old regional and local leagues aren't in new careers.
        var tier4 = byMarket.Skip(NationalSize * 2).Take(NationalSize).ToList();
        var tier5 = byMarket.Skip(NationalSize * 3).Take(NationalSize + 2).ToList();
        // The old regional and local leagues, kept only so an older career loads (it converts at its next summer).
        var rest = byMarket.Skip(NationalSize * 2).ToList();
        var regional = new Dictionary<string, List<(ClubSeed seed, string area, double market)>>();
        foreach (var (rk, _, _) in Regions)
            regional[rk] = rest.Where(c => Areas.First(a => a.Key == c.area).Region == rk).Take(RegionalSize).ToList();
        var inRegional = regional.Values.SelectMany(x => x).Select(x => x.seed).ToHashSet();
        var local = rest.Where(c => !inRegional.Contains(c.seed)).GroupBy(c => c.area).ToDictionary(g => g.Key, g => g.ToList());

        var profiles = new List<CompetitionProfile>
        {
            National(Tier2, "The Championship", "CHP", -2, 0.10, 4, -10, tier2.Select(x => x.seed), "NBA G League", "G League"),
            National(Tier3, "National League One", "NL1", -10, 0.06, 3, -16, tier3.Select(x => x.seed), "American Basketball Association", "ABA"),
            National(Tier4, "National League Two", "NL2", -18, 0.03, 2, -22, tier4.Select(x => x.seed), "Premier Basketball League", "PBL"),
            National(Tier5, "National League Three", "NL3", -26, 0.015, 2, -28, tier5.Select(x => x.seed), "National Basketball Conference", "NBC"),
        };
        foreach (var (rk, name, shortName) in Regions)
            profiles.Add(Lower(RegionalKey(rk), name, shortName, -22, 0.02, 2, -26, 2, regional[rk].Select(x => x.seed), legacy: true));
        foreach (var a in Areas)
            profiles.Add(Lower(LocalKey(a.Key), a.Name, a.Short, -34, 0.006, 1, -34, 1, local.TryGetValue(a.Key, out var l) ? l.Select(x => x.seed) : Enumerable.Empty<ClubSeed>(), legacy: true));
        return (profiles.ToArray(), formerNames);
    }

    // realName/realShort: the names in real-world careers (Danny's D44 pick, #411).
    private static CompetitionProfile National(string key, string name, string shortName, int strength, double wages, int imports, double prestige, IEnumerable<ClubSeed> clubs, string? realName = null, string? realShort = null) => new()
    {
        Key = key, Name = name, Short = shortName, RealName = realName, RealShort = realShort, Country = "USA", LocalNationalities = new[] { "USA" },
        StrengthOffset = strength, ForeignLimit = imports, SalaryScale = wages, JobPrestige = prestige, Rules = Rules.Nba, MinAge = 22,
        // S2 (run 470): 50 games, Tuesdays and Saturdays, in a 32-club tier (was #355's 62 on Mon/Wed/Sat), so a midweek night
        // stays free for a cup. Mid-October to early April, so tier 2 is done before the top league's last night and the
        // promotion playoffs start with the top league's playoffs.
        Start = (10, 14), RegularEnd = (4, 8), RoundDays = new[] { DayOfWeek.Tuesday, DayOfWeek.Saturday }, DivisionSchedule = true, Clubs = clubs.ToArray(),
        // The division format's playoffs (D36, #364): 16 teams by conference, then the final; third place plays its own tournament.
        DivisionPlayoffs = true,
        Playoffs = new[] { new PlayoffRound("First round", 5, 16), new PlayoffRound("Conference semi-finals", 5, 8), new PlayoffRound("Conference finals", 7, 4), new PlayoffRound("Final", 7, 2) },
    };

    /// <summary>
    /// The division format's playoff field for a tier-2/3 league (D36): each conference's eight seeds (the top two in each of its
    /// four divisions, best record first) and the eight third-placed teams (best record first). Null when the league isn't laid
    /// out in two conferences of four divisions of four (an older save's 24 before its summer).
    /// </summary>
    public static (List<int> East, List<int> West, List<int> Thirds)? DivisionField(string key, IReadOnlyList<Team> clubs, List<TableRow> table, bool winnersOut = false)
    {
        var divs = Divisions(key, clubs);
        if (divs.Count != 8 || divs.Any(d => d.Teams.Count != 4)) return null;
        var order = table.Select((r, i) => (r.TeamId, i)).ToDictionary(x => x.TeamId, x => x.i);
        int Rank(Team t) => order.TryGetValue(t.Id, out var i) ? i : int.MaxValue;
        var east = new List<int>(); var west = new List<int>(); var thirds = new List<int>();
        foreach (var (name, teams) in divs)
        {
            var ranked = teams.OrderBy(Rank).ThenBy(t => t.Id).ToList();
            // Run 102 (Danny, Nov 17): with the promotion playoffs, a tier-2 division winner plays the NBA's 4th instead, so
            // only the runners-up play for the title (four a conference).
            (name.StartsWith("East") ? east : west).AddRange((winnersOut ? ranked.Skip(1).Take(1) : ranked.Take(2)).Select(t => t.Id));
            thirds.Add(ranked[2].Id);
        }
        List<int> Sort(List<int> ids) => ids.OrderBy(id => order.GetValueOrDefault(id, int.MaxValue)).ToList();
        return (Sort(east), Sort(west), Sort(thirds));
    }

    /// <summary>S2 (run 470, Danny's USA depth plan): the games a club plays in a 32-club tier's season.</summary>
    public const int DivisionScheduleGames = 50;

    /// <summary>
    /// S2 (run 470, Danny's USA depth plan, `danny-usa-depth-dec17`): a 32-club tier (two conferences of four divisions of four)
    /// plays 50 league games, two a week, instead of #355's 62, leaving a midweek night free for a cup with no back-to-back:
    /// each division rival four times (12), the other twelve in the conference twice (24) and fourteen of the sixteen in the
    /// other conference once (14). Every round is a full round (all 32 play), each club hosts 25, and the three kinds of round
    /// are spread evenly through the season. The two cross-conference opponents left out turn over each <paramref name="year"/>.
    /// No random draw. Null when the tier isn't laid out in eight divisions of four (an older save's 24 before its summer).
    /// </summary>
    /// <summary>S2: whether a tier is laid out for <see cref="DivisionRounds"/> (eight divisions of four, four in each conference).</summary>
    public static bool HasDivisionLayout(string key, IReadOnlyList<Team> clubs)
    {
        var divs = Divisions(key, clubs);
        return divs.Count == 8 && divs.All(d => d.Teams.Count == 4) && divs.Count(d => d.Name.StartsWith("East")) == 4;
    }

    public static List<List<(int h, int a)>>? DivisionRounds(string key, IReadOnlyList<Team> clubs, int year)
    {
        var divs = Divisions(key, clubs);
        if (divs.Count != 8 || divs.Any(d => d.Teams.Count != 4)) return null;
        var east = divs.Where(d => d.Name.StartsWith("East")).Select(d => d.Teams.Select(t => t.Id).ToList()).ToList();
        var west = divs.Where(d => !d.Name.StartsWith("East")).Select(d => d.Teams.Select(t => t.Id).ToList()).ToList();
        if (east.Count != 4 || west.Count != 4) return null;
        var division = new List<List<(int, int)>>();
        var conference = new List<List<(int, int)>>();
        var cross = new List<List<(int, int)>>();
        // Division: a round robin of each division four times, the venues swapped on the second and fourth passes.
        for (int pass = 0; pass < 4; pass++)
            for (int r = 0; r < 3; r++)
            {
                var round = new List<(int, int)>();
                foreach (var d in east.Concat(west))
                    foreach (var (h, a) in GameWorld.Rounds(d, 1)[r]) round.Add(pass % 2 == 0 ? (h, a) : (a, h));
                division.Add(round);
            }
        // Conference: the four divisions paired three ways; in each pair, four matchings (team j against team j + o).
        var pairings = new[] { new[] { (0, 1), (2, 3) }, new[] { (0, 2), (1, 3) }, new[] { (0, 3), (1, 2) } };
        for (int pass = 0; pass < 2; pass++)
            foreach (var pairing in pairings)
                for (int o = 0; o < 4; o++)
                {
                    var round = new List<(int, int)>();
                    foreach (var conf in new[] { east, west })
                        foreach (var (x, y) in pairing)
                            for (int j = 0; j < 4; j++)
                            {
                                int a = conf[x][j], b = conf[y][(j + o) % 4];
                                bool aHome = ((j + o) % 2 == 0) == (pass == 0);
                                round.Add(aHome ? (a, b) : (b, a));
                            }
                    conference.Add(round);
                }
        // The other conference: fourteen of the sixteen matchings (east j against west j + offset), home on alternate offsets.
        var e = east.SelectMany(x => x).ToList(); var w = west.SelectMany(x => x).ToList();
        int skip = (int)(((uint)year * 7u) % 16u);
        for (int k = 0; k < 14; k++)
        {
            int off = (skip + 2 + k) % 16;
            var round = new List<(int, int)>();
            for (int j = 0; j < 16; j++) round.Add(k % 2 == 0 ? (e[j], w[(j + off) % 16]) : (w[(j + off) % 16], e[j]));
            cross.Add(round);
        }
        // Spread each kind evenly through the season.
        var ordered = new[] { division, conference, cross }
            .SelectMany((kind, ki) => kind.Select((round, i) => (key: (i + 0.5) / kind.Count, ki, round)))
            .OrderBy(x => x.key).ThenBy(x => x.ki).Select(x => x.round).ToList();
        BreakVenueRuns(ordered);
        return ordered;
    }

    /// <summary>S2 (run 470, H236's rule): no club plays more than three in a row at one end. Two meetings of the same pair with
    /// opposite venues swap venues (each club keeps its home count) while that shortens the runs; no random draw.</summary>
    private static void BreakVenueRuns(List<List<(int h, int a)>> rounds)
    {
        var clubs = rounds[0].SelectMany(g => new[] { g.h, g.a }).Distinct().ToList();
        // Run 610: who is at home in each round, a row a round (every club plays once in each), so that a club's run is read
        // straight down instead of looked for among the round's games. Same answer, same swaps.
        var place = new Dictionary<int, int>();
        foreach (int c in clubs) place[c] = place.Count;
        var homes = new List<bool[]>();
        foreach (var r in rounds)
        {
            var row = new bool[clubs.Count];
            foreach (var (h, _) in r) row[place[h]] = true;
            homes.Add(row);
        }
        int OverAt(int at)
        {
            int run = 0, over = 0; bool last = false;
            foreach (var row in homes)
            {
                bool home = row[at];
                run = run > 0 && home == last ? run + 1 : 1; last = home;
                if (run > 2) over += run > 3 ? 10 * (run - 2) : 1;   // a fourth in a row costs most; a third a little
            }
            return over;
        }
        int Over(int club) => OverAt(place[club]);
        void Seat(int r, (int h, int a) g) { homes[r][place[g.h]] = true; homes[r][place[g.a]] = false; }
        var meetings = new Dictionary<(int, int), List<(int r, int i)>>();
        for (int r = 0; r < rounds.Count; r++)
            for (int i = 0; i < rounds[r].Count; i++)
            {
                var (h, a) = rounds[r][i];
                var key = (Math.Min(h, a), Math.Max(h, a));
                if (!meetings.TryGetValue(key, out var l)) meetings[key] = l = new();
                l.Add((r, i));
            }
        for (int pass = 0; pass < 60; pass++)
        {
            bool improved = false;
            foreach (var l in meetings.Values.Where(l => l.Count > 1))
                for (int x = 0; x < l.Count; x++)
                    for (int y = x + 1; y < l.Count; y++)
                    {
                        var (r1, i1) = l[x]; var (r2, i2) = l[y];
                        var g1 = rounds[r1][i1]; var g2 = rounds[r2][i2];
                        if (g1.h == g2.h) continue;   // same venue: swapping changes nothing
                        int before = Over(g1.h) + Over(g1.a);
                        if (before == 0) continue;
                        rounds[r1][i1] = (g1.a, g1.h); rounds[r2][i2] = (g2.a, g2.h);
                        Seat(r1, rounds[r1][i1]); Seat(r2, rounds[r2][i2]);
                        if (Over(g1.h) + Over(g1.a) < before) improved = true;
                        else { rounds[r1][i1] = g1; rounds[r2][i2] = g2; Seat(r1, g1); Seat(r2, g2); }
                    }
            // Then neighbouring rounds trade places (the kinds stay spread through the season) while that shortens them.
            int Total() { int sum = 0; for (int c = 0; c < clubs.Count; c++) sum += OverAt(c); return sum; }
            void Trade(int r, int k) { (rounds[r], rounds[k]) = (rounds[k], rounds[r]); (homes[r], homes[k]) = (homes[k], homes[r]); }
            int total = Total();
            for (int r = 0; r + 1 < rounds.Count && total > 0; r++)
                for (int k = r + 1; k < rounds.Count && k <= r + 3; k++)
                {
                    Trade(r, k);
                    int t = Total();
                    if (t < total) { total = t; improved = true; }
                    else Trade(r, k);
                }
            if (!improved) break;
            // The meetings' round numbers moved with their rounds.
            meetings.Clear();
            for (int r = 0; r < rounds.Count; r++)
                for (int i = 0; i < rounds[r].Count; i++)
                {
                    var (h, a) = rounds[r][i];
                    var key = (Math.Min(h, a), Math.Max(h, a));
                    if (!meetings.TryGetValue(key, out var l)) meetings[key] = l = new();
                    l.Add((r, i));
                }
        }
    }

    private static CompetitionProfile Lower(string key, string name, string shortName, int strength, double wages, int imports, double prestige, int roundsPerWeek, IEnumerable<ClubSeed> clubs, bool legacy = false) => new()
    {
        Legacy = legacy,
        Key = key, Name = name, Short = shortName, Country = "USA", LocalNationalities = new[] { "USA" },
        StrengthOffset = strength, ForeignLimit = imports, SalaryScale = wages, JobPrestige = prestige, Rules = Rules.Nba, MinAge = 22,
        Start = (10, 24), RoundDays = roundsPerWeek == 2 ? new[] { DayOfWeek.Tuesday, DayOfWeek.Saturday } : new[] { DayOfWeek.Saturday },
        Clubs = clubs.ToArray(),
    };

    // ------------------------------------------------------------------------------------------
    // The promotion playoffs (Danny, Nov 17, 2026, run 102).

    /// <summary>The round name of the NBA ↔ tier-2 promotion playoff series (kept in tier 2's season).</summary>
    public const string PromotionRound = "Promotion playoff";
    /// <summary>Games a promotion playoff needs: best of three, the tier-2 club at home in Games 1 and 3.</summary>
    public const int PromotionBestOf = 3;
    public static bool IsPromotion(string round) => round == PromotionRound;

    /// <summary>
    /// Danny's promotion playoffs (Nov 17, 2026): instead of the NBA's 4th-placed club in each division going down and the
    /// paired tier-2 division winner coming up automatically, the two play a best-of-three alongside the NBA playoffs (the
    /// tier-2 club hosts Games 1 and 3). The winner plays in the NBA next season; the loser in tier 2. They apply when the
    /// top league plays the division format and tier 2 is laid out in the same eight divisions of four. Tier 2's division
    /// winners then skip tier 2's own playoffs; lower boundaries stay automatic.
    /// </summary>
    public static bool PlaysPromotion(GameWorld world, League nabl)
    {
        if (!Season.Postseason.UsesDivisions(nabl) || world.Competitions.FirstOrDefault(c => c.Key == Tier2) is not { } t2) return false;
        if (!Balanced(t2.Clubs) || t2.Clubs.Count != NationalSize) return false;
        var top = nabl.Teams.Select(t => (t.Conference, t.Division)).ToHashSet();
        var below = t2.Clubs.Select(t => (t.Conference, t.Division)).ToHashSet();
        return top.SetEquals(below);
    }

    /// <summary>The finished promotion playoff a top-league or tier-2 club played this season, if any.</summary>
    public static SeriesState? PromotionSeriesOf(GameWorld world, int teamId) =>
        world.Competitions.FirstOrDefault(c => c.Key == Tier2)?.Season.Series
            .FirstOrDefault(x => IsPromotion(x.Round) && (x.HighId == teamId || x.LowId == teamId));

    // ------------------------------------------------------------------------------------------
    // Promotion and relegation (each summer, before the next season's fixtures are made).

    /// <summary>
    /// The top league's clubs going down this summer: a finished promotion playoff decides its pairing, and the last in each
    /// other division goes down (level records by the table's order). Also the tier-2 clubs that won a playoff, and the
    /// playoffs. K1 (run 111): taken out of <see cref="Promote"/> so the release clauses can use it at the start of free
    /// agency, before anyone moves. Empty when the top league hasn't played a season.
    /// </summary>
    public static (List<Team> Down, List<Team> Winners, List<(Team Top, Team Challenger, bool ChallengerWon, string Score)> Playoffs) TopLeagueDown(League nabl, WorldCompetition t2)
    {
        var down = new List<Team>();
        var promotionPlayoffs = new List<(Team Top, Team Challenger, bool ChallengerWon, string Score)>();
        var winners = new List<Team>();
        var last = nabl.History.LastOrDefault();
        if (last == null || last.Records.Count == 0) return (down, winners, promotionPlayoffs);
        {
            var wins = last!.Records.ToDictionary(r => r.teamId, r => (r.wins, r.losses));
            int W(Team t) => wins.TryGetValue(t.Id, out var w) ? w.wins : 41;
            int L(Team t) => wins.TryGetValue(t.Id, out var w) ? w.losses : 41;
            // H33 (run 82): level records go by the table's order (point difference; seasons from v0.97.2 store it), as Standings shows.
            // A season stored before v0.97.2 is in team order: its ties keep the old rule (the lowest id goes down).
            static double RecPct((int teamId, int wins, int losses) r) => r.wins + r.losses == 0 ? 0 : (double)r.wins / (r.wins + r.losses);
            bool tableOrder = last.Records.Zip(last.Records.Skip(1)).All(x => RecPct(x.First) >= RecPct(x.Second));
            var place = tableOrder ? last.Records.Select((r, i) => (r.teamId, i)).ToDictionary(x => x.teamId, x => x.i) : new Dictionary<int, int>();
            int P(Team t) => place.TryGetValue(t.Id, out var i) ? i : -1;
            // The promotion playoffs (run 102): a finished series decides its pairing; a division without one (an older save, a
            // season before the playoffs existed) keeps the automatic swap.
            var series = t2.Season.Series.Where(x => IsPromotion(x.Round) && x.Complete).ToList();
            var stayUp = new HashSet<int>(); var stayDown = new HashSet<int>();
            foreach (var x in series)
            {
                var nbaClub = nabl.Teams.FirstOrDefault(t => t.Id == x.LowId);
                var challenger = t2.Clubs.FirstOrDefault(t => t.Id == x.HighId);
                if (nbaClub == null || challenger == null) continue;
                if (x.WinnerId == nbaClub.Id) { stayUp.Add(nbaClub.Id); stayDown.Add(challenger.Id); }
                else { down.Add(nbaClub); winners.Add(challenger); }
                promotionPlayoffs.Add((nbaClub, challenger, x.WinnerId == challenger.Id, x.Score));
            }
            var decided = promotionPlayoffs.Select(x => (x.Top.Conference, x.Top.Division)).ToHashSet();
            foreach (var div in nabl.Teams.GroupBy(t => (t.Conference, t.Division)).OrderBy(g => g.Key.Conference).ThenBy(g => g.Key.Division).ToList())
                if (!decided.Contains(div.Key))
                    down.Add(div.OrderBy(W).ThenByDescending(L).ThenByDescending(P).ThenBy(t => t.Id).First());
        }
        return (down, winners, promotionPlayoffs);
    }

    /// <summary>
    /// H804 (run 597): the tier-2 clubs going up into the top league at the end of this summer: each division's winner, unless it lost its
    /// promotion playoff (the rule of <see cref="Season.CollegeDraft.Eligible"/> and GameSession.GoingUp). Empty before the top league has played.
    /// </summary>
    public static List<Team> TopLeagueUp(GameWorld world, League nabl) =>
        world.Competitions.FirstOrDefault(c => c.Key == Tier2) is not { } t2 || nabl.History.LastOrDefault() is not { Records.Count: > 0 } ? new()
        : t2.Clubs.Where(t => WonDivision(t2, t) && (PromotionSeriesOf(world, t.Id) is not { Complete: true } ps || ps.WinnerId == t.Id)).OrderBy(t => t.Id).ToList();

    /// <summary>#357: what a computer club's wages are multiplied by when it goes up into the top league (tier-2 deals are a tenth of its scale).</summary>
    public const double PromotionRaise = 2.0;

    /// <summary>
    /// #357: what a deal of a computer club pays once it goes up into the top league from a league on <paramref name="scale"/>. H804 (run 597): a deal
    /// signed for that season on the top league's terms already pays its wage and isn't raised. It is told by its buyout: every deal below the
    /// top league has one (<see cref="GameWorld.BuyoutFor"/> is never 0), a top-league deal has none.
    /// </summary>
    public static long WageAfterPromotion(Contract c, double scale) =>
        c.Buyout == 0 ? c.Salary : (long)Math.Round(c.Salary * Math.Min(PromotionRaise, 1 / Math.Max(0.01, scale)) / 1000) * 1000;

    /// <summary>
    /// Move clubs between levels using the finished tables (Danny's D33 design, #344, #355, and D39 A, #385): the 4th-placed
    /// (last) team in each top-league division ↔ the eight tier-2 division winners, and the same between tiers 2 and 3, 3 and 4,
    /// 4 and 5 (tier 5 is the bottom). Then every tier is brought to 32 (an older save's 30-team top league grows at its first
    /// summer on this version). An older career still on the regional and local leagues moves clubs the old way once more and
    /// then converts them into tiers 4 and 5 (<see cref="ConvertToFiveTiers"/>).
    /// Returns headlines. Does nothing if the world has no pyramid (an older career).
    /// </summary>
    public static List<(string Title, string Body)> Promote(GameWorld world, League nabl, Generation.StaffGenerator staffGen, DateOnly on)
    {
        var news = new List<(string, string)>();
        var t2 = world.Competitions.FirstOrDefault(c => c.Key == Tier2);
        var t3 = world.Competitions.FirstOrDefault(c => c.Key == Tier3);
        if (t2 == null || t3 == null) return news;
        // Paired divisions (#424): a tier not yet laid out (an older save) is laid out as it played this season, by geography.
        bool realWorld = RealWorld.RealWorldData.IsReal(nabl);
        foreach (var c in world.Competitions.Where(c => IsNational(c.Key))) LabelDivisions(c, realWorld);
        // Final tables, all taken before anyone moves.
        List<Team> Table(WorldCompetition c) =>
            c.Season.Fixtures.Any(f => f.Played)
                ? c.Season.Table().Select(r => world.TeamById(r.TeamId)).Where(t => t != null && c.Clubs.Contains(t)).Cast<Team>()
                    .Concat(c.Clubs.Where(t => !c.Season.Participants.Contains(t.Id))).ToList()
                : c.Clubs.ToList();
        var regionals = Regions.Select(r => world.Competitions.FirstOrDefault(c => c.Key == RegionalKey(r.Key))).Where(c => c != null).Cast<WorldCompetition>().ToList();
        var locals = Areas.Select(a => world.Competitions.FirstOrDefault(c => c.Key == LocalKey(a.Key))).Where(c => c != null).Cast<WorldCompetition>().ToList();
        var tables = world.Competitions.Where(c => IsPyramid(c.Key)).ToDictionary(c => c.Key, Table);
        var pct = world.Competitions.Where(c => IsPyramid(c.Key) && c.Season.Fixtures.Any(f => f.Played))
            .SelectMany(c => c.Season.Table().Select(r => (r.TeamId, r.Pct))).GroupBy(x => x.TeamId).ToDictionary(g => g.Key, g => g.First().Pct);
        double Pct(Team t) => pct.TryGetValue(t.Id, out var v) ? v : 0;

        void Move(Team t, WorldCompetition from, WorldCompetition to) { from.Clubs.Remove(t); to.Clubs.Add(t); }
        string Names(IEnumerable<Team> ts) => string.Join(", ", ts.Select(t => t.FullName));

        // Divisions as they stood during the season (Danny, #318-#319, #344): the last team in each division goes down, each
        // division winner goes up (none up from the top league).
        List<Team> InTableOrder(string key, List<Team> div) => tables[key].Where(div.Contains).ToList();
        List<(string Name, List<Team> Teams)> DivisionsNow(WorldCompetition c) =>
            Divisions(c.Key, c.Clubs).Select(d => (d.Name, InTableOrder(c.Key, d.Teams))).Where(d => d.Item2.Count > 0).ToList();
        var t2Divs = DivisionsNow(t2);
        var t3Divs = DivisionsNow(t3);
        var t4 = world.Competitions.FirstOrDefault(c => c.Key == Tier4);
        var t5 = world.Competitions.FirstOrDefault(c => c.Key == Tier5);
        var t4Divs = t4 != null && t5 != null ? DivisionsNow(t4) : null;
        var t5Divs = t4 != null && t5 != null ? DivisionsNow(t5) : null;

        var up = new List<Team>(); var down = new List<Team>();
        var promotionPlayoffs = new List<(Team Top, Team Challenger, bool ChallengerWon, string Score)>();
        void JoinTop(Team p, WorldCompetition from)
        {
            from.Clubs.Remove(p); nabl.Teams.Add(p); up.Add(p);
            // H437 (run 374): your own club (it carries your assistant's eye) keeps its step: Fast stays Fast, up or down.
            if (p.Eye != null) Paces.Move(p.Tactic, Paces.Elsewhere, Paces.Nba);
            else p.Tactic.Pace = new Tactic().Pace;
            if (p.Staff.Count == 0)
                foreach (var role in Enum.GetValues<StaffRole>()) { var st = staffGen.Generate(nabl, role, on, 8); st.TeamId = p.Id; p.Staff.Add(st); }
        }
        // The top league ↔ tier 2: the last team in each division ↔ every tier-2 division winner; the newcomers are then laid
        // out with everyone else in the regional divisions (RealignTop).
        var last = nabl.History.LastOrDefault();
        bool topPlayed = last != null && last.Records.Count > 0;
        if (topPlayed)
        {
            var (topDown, winners, playoffs) = TopLeagueDown(nabl, t2);
            down.AddRange(topDown); promotionPlayoffs.AddRange(playoffs);
            var decided = promotionPlayoffs.Select(x => (x.Top.Conference, x.Top.Division)).ToHashSet();
            // Paired divisions (#424): a club keeps its division's name going down, and a tier-2 winner keeps its own going up.
            foreach (var r in down) { nabl.Teams.Remove(r); t2.Clubs.Add(r); if (r.Eye != null) Paces.Move(r.Tactic, Paces.Nba, Paces.Elsewhere); }
            foreach (var w in winners) JoinTop(w, t2);
            foreach (var d in t2Divs)
                if (!decided.Contains((d.Teams[0].Conference, d.Teams[0].Division)) && t2.Clubs.Contains(d.Teams[0])) JoinTop(d.Teams[0], t2);
        }
        // Tier 2 ↔ tier 3: the last in each tier-2 division ↔ the tier-3 division winners.
        var t2Down = t2Divs.Select(d => d.Teams.Last()).Where(t => t2.Clubs.Contains(t) && !up.Contains(t) && !down.Contains(t)).ToList();
        var t3Up = t3Divs.Select(d => d.Teams[0]).ToList();
        foreach (var t in t2Down) Move(t, t2, t3);
        foreach (var t in t3Up) Move(t, t3, t2);
        if (t4 != null && t5 != null)
        {
            // Five tiers of 32 (Danny's D39 A, #385): the same even swap at every boundary below the top league. The last in each
            // tier-3 division ↔ the tier-4 division winners; the last in each tier-4 division ↔ the tier-5 division winners. Tier 5
            // is the bottom: nobody goes down from it.
            var t3Down = t3Divs.Select(d => d.Teams.Last()).Where(t => t3.Clubs.Contains(t) && !t3Up.Contains(t) && !t2Down.Contains(t)).ToList();
            var t4Up = t4Divs!.Select(d => d.Teams[0]).Where(t => t4.Clubs.Contains(t)).ToList();
            foreach (var t in t3Down) Move(t, t3, t4);
            foreach (var t in t4Up) Move(t, t4, t3);
            var t4Down = t4Divs!.Select(d => d.Teams.Last()).Where(t => t4.Clubs.Contains(t) && !t4Up.Contains(t) && !t3Down.Contains(t)).ToList();
            var t5Up = t5Divs!.Select(d => d.Teams[0]).Where(t => t5.Clubs.Contains(t)).ToList();
            foreach (var t in t4Down) Move(t, t4, t5);
            foreach (var t in t5Up) Move(t, t5, t4);

            // Every tier at 32: an older world built around a 30-team top league grows at its first summer, each tier filling
            // from the best finishers of the one below (none of the clubs just relegated).
            var fillTop = new List<Team>(); var fill2 = new List<Team>(); var fill3 = new List<Team>(); var fill4 = new List<Team>();
            if (topPlayed)
                foreach (var t in tables[Tier2].Where(t => t2.Clubs.Contains(t) && !down.Contains(t)).ToList())
                {
                    if (nabl.Teams.Count >= ProSize) break;
                    JoinTop(t, t2); fillTop.Add(t);
                }
            void Fill(WorldCompetition to, WorldCompetition from, List<Team> justDown, List<Team> into)
            {
                foreach (var t in tables[from.Key].Where(t => from.Clubs.Contains(t) && !justDown.Contains(t))
                             .Concat(from.Clubs.Where(t => !tables[from.Key].Contains(t) && !justDown.Contains(t)).OrderByDescending(Pct).ThenBy(t => t.Id)).ToList())
                {
                    if (to.Clubs.Count >= NationalSize) break;
                    Move(t, from, to); into.Add(t);
                }
            }
            Fill(t2, t3, t2Down, fill2);
            Fill(t3, t4, t3Down, fill3);
            Fill(t4, t5, t4Down, fill4);
            // A tier that grew (an older save) is laid out again; otherwise every division is still four.
            foreach (var c in new[] { t2, t3, t4, t5 }) LabelDivisions(c, realWorld);
            if (topPlayed)
            {
                if (!Season.Postseason.UsesDivisions(nabl) || !nabl.Teams.All(Labeled) || RealLabels(nabl.Teams) != RealWorld.RealWorldData.IsReal(nabl)) RealignTop(nabl, up);
                news.AddRange(TopNews(t2, up, down, fillTop, promotionPlayoffs, Names));
            }
            void UpAndDown(WorldCompetition upper, WorldCompetition lower, List<Team> wentUp, List<Team> wentDown, List<Team> filled) =>
                news.Add(($"{upper.Profile.Name}: up and down", $"Division winners promoted from {Hardwood.Core.Names.Words.TheLeague(lower.Profile.Name)}: {Names(wentUp)}. Last in their divisions, relegated to {Hardwood.Core.Names.Words.TheLeague(lower.Profile.Name)}: {Names(wentDown)}." + LevelRecordsNote
                    + (filled.Count > 0 ? $" The league grows to {NationalSize} clubs: {Names(filled)} also come up." : "")));
            UpAndDown(t2, t3, t3Up, t2Down, fill2);
            UpAndDown(t3, t4, t4Up, t3Down, fill3);
            UpAndDown(t4, t5, t5Up, t4Down, fill4);
        }
        else
        {
            // Tier 3 ↔ regional leagues: the last in each tier-3 division goes home to its region; each regional champion goes up, and
            // the best other regional division winners fill the rest of the places (eight a year, #344).
            var t3Down = t3Divs.Select(d => d.Teams.Last()).Where(t => t3.Clubs.Contains(t) && !t3Up.Contains(t) && !t2Down.Contains(t)).ToList();
            var regionalChamps = regionals.Select(c => tables[c.Key].FirstOrDefault()).Where(t => t != null).Cast<Team>().ToList();
            var otherWinners = regionals.SelectMany(c => Divisions(c.Key, tables[c.Key]).Select(d => InTableOrder(c.Key, d.Teams).FirstOrDefault()))
                .Where(t => t != null && !regionalChamps.Contains(t)).Cast<Team>()
                .OrderByDescending(Pct).ThenBy(t => t.Id).Take(Math.Max(0, t3Divs.Count - regionalChamps.Count)).ToList();
            var regionalUp = regionalChamps.Concat(otherWinners).ToList();
            foreach (var t in t3Down) Move(t, t3, regionals.First(c => c.Key == RegionalKey(RegionOf(t))));
            foreach (var t in regionalUp) Move(t, regionals.First(c => c.Clubs.Contains(t)), t3);

            // Every pro tier at 32 (#344): an older save's top league of 30 and tiers of 24 grow here, at its first summer on this
            // version, with the next best finishers from the level below (none of the clubs just relegated).
            var fillTop = new List<Team>(); var fill2 = new List<Team>(); var fill3 = new List<Team>();
            if (topPlayed)
                foreach (var t in tables[Tier2].Where(t => t2.Clubs.Contains(t) && !down.Contains(t)).ToList())
                {
                    if (nabl.Teams.Count >= ProSize) break;
                    JoinTop(t, t2); fillTop.Add(t);
                }
            // (When tier 3 itself is short, as in the first conversion, the clubs just up from the regions are next.)
            foreach (var t in tables[Tier3].Where(t => t3.Clubs.Contains(t) && !t2Down.Contains(t))
                         .Concat(t3.Clubs.Where(t => !tables[Tier3].Contains(t) && !t2Down.Contains(t)).OrderByDescending(Pct).ThenBy(t => t.Id)).ToList())
            {
                if (t2.Clubs.Count >= NationalSize) break;
                Move(t, t3, t2); fill2.Add(t);
            }
            foreach (var t in regionals.SelectMany(c => tables[c.Key].Where(c.Clubs.Contains).Select((t, i) => (t, i, c)))
                         .Where(x => !t3Down.Contains(x.t)).OrderByDescending(x => Pct(x.t)).ThenBy(x => x.i).ThenBy(x => x.t.Id).ToList())
            {
                if (t3.Clubs.Count >= NationalSize) break;
                Move(t.t, t.c, t3); fill3.Add(t.t);
            }
            if (topPlayed)
            {
                if (!Season.Postseason.UsesDivisions(nabl) || !nabl.Teams.All(Labeled) || RealLabels(nabl.Teams) != RealWorld.RealWorldData.IsReal(nabl)) RealignTop(nabl, up);
                news.AddRange(TopNews(t2, up, down, fillTop, promotionPlayoffs, Names));
            }
            news.Add(($"{t2.Profile.Name}: up and down", $"Division winners promoted from {Hardwood.Core.Names.Words.TheLeague(t3.Profile.Name)}: {Names(t3Up)}. Last in their divisions, relegated to {Hardwood.Core.Names.Words.TheLeague(t3.Profile.Name)}: {Names(t2Down)}." + LevelRecordsNote
                + (fill2.Count > 0 ? $" The league grows to {NationalSize} clubs: {Names(fill2)} also come up." : "")));
            news.Add(($"{t3.Profile.Name}: up and down", $"Promoted: the regional champions {Names(regionalChamps)}" + (otherWinners.Count > 0 ? $", and the best other division winners, {Names(otherWinners)}" : "")
                + $". Last in their divisions, relegated to their regions: {Names(t3Down)}." + LevelRecordsNote
                + (fill3.Count > 0 ? $" The league grows to {NationalSize} clubs: {Names(fill3)} also come up." : "")));
            var t3Gone = regionalUp.Concat(fill3).ToHashSet();
            // Regional ↔ local leagues: a regional league's divisions are its local areas. The last in each goes down to its local
            // league; each local champion comes up.
            foreach (var reg in regionals)
            {
                var area = reg.Key["usa-r-".Length..];
                var myLocals = locals.Where(c => Areas.First(a => LocalKey(a.Key) == c.Key).Region == area).ToList();
                // A local league that didn't play (fewer than two clubs) has no champion to send up (review #11).
                var champs = myLocals.Where(c => c.Season.Fixtures.Any(f => f.Played)).Select(c => tables[c.Key].FirstOrDefault()).Where(t => t != null).Cast<Team>().ToList();
                var regDivs = Divisions(reg.Key, reg.Clubs.Where(t => tables[reg.Key].Contains(t)).ToList())
                    .Select(d => InTableOrder(reg.Key, d.Teams)).Where(d => d.Count > 0).ToList();
                var down4 = regDivs.Select(d => d.Last()).Where(t => reg.Clubs.Contains(t) && !t3Gone.Contains(t) && !t3Down.Contains(t)).ToList();
                foreach (var t in down4) Move(t, reg, myLocals.FirstOrDefault(c => c.Key == LocalKey(AreaOf(t))) ?? myLocals[0]);
                foreach (var t in champs) Move(t, myLocals.First(c => c.Clubs.Contains(t)), reg);
            // Back to 18: too many → the lowest finishers drop; too few → the best local runners-up come up.
                while (reg.Clubs.Count > RegionalSize)
                {
                    var t = reg.Clubs.Where(x => !champs.Contains(x) && !t3Down.Contains(x)).OrderBy(x => tables[reg.Key].IndexOf(x) < 0 ? -1 : tables[reg.Key].IndexOf(x)).Last();
                    Move(t, reg, myLocals.FirstOrDefault(c => c.Key == LocalKey(AreaOf(t))) ?? myLocals[0]);
                }
                // The refill comes from the biggest local leagues first, so no area's league is drained (review #11: the Rockies League
                // was down to one club by season 45 and the world crashed); a local league never goes below LocalFloor this way.
                while (reg.Clubs.Count < RegionalSize)
                {
                    var next = myLocals.Where(c => c.Clubs.Count > LocalFloor)
                        .SelectMany(c => tables[c.Key].Where(t => c.Clubs.Contains(t)).Select((t, i) => (t, c, i)))
                        .OrderByDescending(x => x.c.Clubs.Count).ThenBy(x => x.i).ThenBy(x => x.t.Id).FirstOrDefault();
                    if (next.t == null) break;
                    Move(next.t, next.c, reg);
                }
            }
            // An older career's regional and local leagues become tiers 4 and 5 of 32 now (Danny's D39 A, #385).
            news.AddRange(ConvertToFiveTiers(world, nabl, t3Down, on));
        }

        // Clubs that moved get budgets for their new league (decision #88).
        var before = tables.SelectMany(kv => kv.Value.Select(t => (t, kv.Key))).GroupBy(x => x.t).ToDictionary(g => g.Key, g => g.First().Key);
        double nablArena = nabl.Teams.Average(t => (double)t.ArenaCapacity);
        double ScaleOf(string key) => Competitions.Get(key).SalaryScale;
        foreach (var t in nabl.Teams.Where(t => before.ContainsKey(t)))
        {
            t.Money.Tight = false;
            Season.Budgets.Rescale(t, 1, nablArena, ScaleOf(before[t]));
            // Promotion clauses (#357), the mirror of the relegation ones: wages double on reaching the top league (tier-2 deals
            // are a tenth of its scale), so a promoted club's payroll is a top-league one, not a tier-2 one in a big budget.
            if (t.Id != world.ManagedClubId)
                foreach (var p in t.Roster)
                    if (p.Contract is { } c) c.Salary = WageAfterPromotion(c, ScaleOf(before[t]));
            // Run 358 (review): a drafted graduate (the only deals with a club option) has no clause at an NBA club. Since run 597 he signs
            // without one; a summer saved before it still holds his half wage with a clause, raised above.
            foreach (var p in t.Roster) if (p.Contract is { TeamOption: true } deal) deal.Buyout = 0;
        }
        // Run 473 (L1 part 2): each tier's book keeps who went up and who went down from it this summer.
        NoteMoves(world, nabl, before);
        // K1 (run 111): each league's rotation bar as it stood before the moves, for the release clauses' choice.
        var bars = tables.ToDictionary(kv => kv.Key, kv => RotationBar(kv.Value));
        double topBar = RotationBar(down.Concat(nabl.Teams.Except(up)));
        foreach (var c in world.Competitions.Where(c => IsPyramid(c.Key)))
        {
            double arena = c.Clubs.Average(t => (double)t.ArenaCapacity);
            foreach (var t in c.Clubs)
            {
                if (!IsNational(c.Key)) t.Division = c.Profile.Short;
                if (nabl.Teams.Any(x => x.Id == t.Id)) continue;
                t.Money.Tight = TightMoney(c.Key);   // L5 (run 485): before Rescale, which sets the new league's revenue
                bool fell = false;
                if (!before.TryGetValue(t, out var was)) { Season.Budgets.Rescale(t, c.Profile.SalaryScale, arena, 1); fell = true; } // down from the NABL
                else if (was != c.Key) { Season.Budgets.Rescale(t, c.Profile.SalaryScale, arena, ScaleOf(was)); fell = Level(c.Key) > Level(was); }
                if (fell) news.AddRange(RelegationReleases(world, nabl, t, bars.TryGetValue(was ?? "", out var b) ? b : topBar, on));
            }
        }
        news.AddRange(RebuildPromoted(world, nabl, up, on));
        world.Index();
        return news;
    }

    /// <summary>
    /// Run 473 (USA depth plan L1, part 2): after the summer's moves, each pyramid league's season book names the clubs that went
    /// up from it (to the top league or a higher tier) and down from it. <paramref name="before"/> is each club's league before
    /// the moves. A season with no book (an older save, a league whose box scores weren't kept) gets one for its moves.
    /// </summary>
    internal static void NoteMoves(GameWorld world, League nabl, IReadOnlyDictionary<Team, string> before)
    {
        var top = nabl.Teams.ToHashSet();
        foreach (var c in world.Competitions.Where(c => IsPyramid(c.Key)))
        {
            if (c.History.LastOrDefault() is not { } h || h.Season != c.Season.Year) continue;
            var book = h.Book ??= new LeagueSeasonBook();
            if (book.Moved) continue;
            int level = Level(c.Key);
            foreach (var (t, was) in before.Where(kv => kv.Value == c.Key).OrderBy(kv => kv.Key.Id))
            {
                int now = top.Contains(t) ? 1 : world.Competitions.FirstOrDefault(x => x.Clubs.Contains(t)) is { } to ? Level(to.Key) : level;
                if (now == 0 || now == level) continue;
                (now < level ? book.Up : book.Down).Add(new LeagueClubRef(t.Id, t.FullName));
            }
            book.Moved = true;
        }
    }

    /// <summary>H54 (run 106): the summer's up-and-down news says how level records were split, as Standings' legend does.</summary>
    public const string LevelRecordsNote = " Level records were split by point difference.";

    /// <summary>The summer's headlines for the top league's ups and downs, with the promotion playoffs' results (run 102).</summary>
    private static List<(string, string)> TopNews(WorldCompetition t2, List<Team> up, List<Team> down, List<Team> fillTop,
        List<(Team Top, Team Challenger, bool ChallengerWon, string Score)> playoffs, Func<IEnumerable<Team>, string> names)
    {
        var news = new List<(string, string)>();
        string top = Hardwood.Core.Names.Brand.Top;
        var viaPlayoff = playoffs.Where(x => x.ChallengerWon).Select(x => x.Challenger).ToList();
        var auto = up.Except(fillTop).Except(viaPlayoff).ToList();
        var parts = new List<string>();
        if (viaPlayoff.Count > 0) parts.Add($"{names(viaPlayoff)} won their divisions in {Names.Words.TheLeague(t2.Profile.Name)} and then the promotion playoff, and move up to the {top}.");
        if (auto.Count > 0) parts.Add($"{names(auto)} won their divisions in {Names.Words.TheLeague(t2.Profile.Name)} and move up to the {top}.");
        if (fillTop.Count > 0) parts.Add($"The league grows to {ProSize} teams: {names(fillTop)} also come up.");
        if (up.Count > 0) news.Add(($"Promoted to the {top}: {names(up)}", string.Join(" ", parts)));
        var lost = playoffs.Where(x => x.ChallengerWon).Select(x => x.Top).ToList();
        var autoDown = down.Except(lost).ToList();
        var downParts = new List<string>();
        if (lost.Count > 0) downParts.Add($"{names(lost)} finished last in their divisions, lost the promotion playoff and drop into {Names.Words.TheLeague(t2.Profile.Name)}.");
        if (autoDown.Count > 0) downParts.Add($"{names(autoDown)} finished last in their divisions and drop into {Names.Words.TheLeague(t2.Profile.Name)}." + LevelRecordsNote);
        if (down.Count > 0) news.Add(($"Relegated from the {top}: {names(down)}", string.Join(" ", downParts)));
        // H985 (run B2): nothing about the clubs that stayed up: their playoff was in April, and this is the end of August.
        return news;
    }

    /// <summary>
    /// An older career's regional and local leagues become tiers 4 and 5 of 32 (Danny's D39 A, #385), at its first summer on
    /// this version, after that summer's moves: the clubs just relegated from tier 3 and then the strongest regional clubs make
    /// tier 4, the next strongest tier 5 (the coach's own club always keeps a place). The other clubs leave the game world: their
    /// players good enough to play on (CA 80+, under 35) become free agents, the rest leave with them. Returns headlines.
    /// </summary>
    internal static List<(string, string)> ConvertToFiveTiers(GameWorld world, League nabl, IReadOnlyCollection<Team> justDown, DateOnly on)
    {
        var news = new List<(string, string)>();
        var old = world.Competitions.Where(c => IsPyramid(c.Key) && !IsNational(c.Key)).ToList();
        if (old.Count == 0 || world.Competitions.Any(c => c.Key is Tier4 or Tier5)) return news;
        double S(Team t) => GameWorld.Strength(t);
        var regional = old.Where(c => c.Key.StartsWith("usa-r-")).SelectMany(c => c.Clubs).ToList();
        var local = old.Where(c => c.Key.StartsWith("usa-l-")).SelectMany(c => c.Clubs).ToList();
        var ranked = regional.Where(justDown.Contains).OrderByDescending(S).ThenBy(t => t.Id)
            .Concat(regional.Where(t => !justDown.Contains(t)).OrderByDescending(S).ThenBy(t => t.Id))
            .Concat(local.OrderByDescending(S).ThenBy(t => t.Id)).ToList();
        var keep = ranked.Take(NationalSize * 2).ToList();
        if (world.ManagedClubId is { } mine && ranked.FirstOrDefault(t => t.Id == mine) is { } myClub && !keep.Contains(myClub))
            keep[^1] = myClub;
        var t4 = new WorldCompetition { Profile = Competitions.All.First(p => p.Key == Tier4) };
        var t5 = new WorldCompetition { Profile = Competitions.All.First(p => p.Key == Tier5) };
        t4.Clubs.AddRange(keep.Take(NationalSize));
        t5.Clubs.AddRange(keep.Skip(NationalSize));
        int at = world.Competitions.IndexOf(old[0]);
        foreach (var c in old) world.Competitions.Remove(c);
        world.Competitions.Insert(Math.Max(0, at), t5);
        world.Competitions.Insert(Math.Max(0, at), t4);
        int freed = 0, gone = 0;
        foreach (var t in ranked.Except(keep))
        {
            foreach (var p in t.Roster.ToList())
            {
                t.Roster.Remove(p); p.TeamId = null; p.Contract = null;
                if (p.CurrentAbility >= 80 && p.Age(on) < 35) { nabl.FreeAgents.Add(p); freed++; } else gone++;
            }
            foreach (var st in t.Staff) st.TeamId = null;
        }
        foreach (var c in new[] { t4, t5 })
        {
            LabelDivisions(c, RealWorld.RealWorldData.IsReal(nabl), force: true);
            world.Levels[c.Key] = Math.Round(c.Clubs.SelectMany(t => t.Roster).Select(p => (double)p.CurrentAbility).DefaultIfEmpty(70).Average(), 1);
        }
        int left = ranked.Count - keep.Count;
        news.Add(("The USA pyramid becomes five tiers of 32",
            $"The regional and local leagues are replaced by {t4.Profile.Name} and {t5.Profile.Name}, 32 clubs each in an East and a West conference of four divisions, "
            + $"like the tiers above: division winners go up, the last in each division goes down, the top two in each division play the playoffs. "
            + $"{left} smaller clubs leave the game; {freed} of their players are free agents."));
        return news;
    }

    /// <summary>
    /// Promoted clubs rebuild for the top league (#356). Promotion comes after the top league's free agency, so each club
    /// (not the coach's own) lets go of up to three players well below a typical top-league 10th man (keeping ten), then signs
    /// rotation-level free agents (about a typical 10th man) it can fit in its new wage budget at top-league wages up to the roster minimum, and fills
    /// any gap left with minimum deals. Eight tier-2 rosters a year otherwise left the worst records too low.
    /// </summary>
    private static List<(string, string)> RebuildPromoted(GameWorld world, League top, List<Team> up, DateOnly on)
    {
        var news = new List<(string, string)>();
        var stayed = top.Teams.Except(up).ToList();
        if (up.Count == 0 || stayed.Count == 0) return news;
        var fin = top.Finance;
        var tenth = stayed.Select(t => t.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).Skip(9).DefaultIfEmpty(0).First()).OrderBy(x => x).ToList();
        int bar = tenth[tenth.Count / 2] - 4;
        var rng = new Rng((ulong)(on.Year * 7919 + up.Count));
        foreach (var t in up.Where(t => t.Id != world.ManagedClubId))
        {
            // Run 48: never this summer's own draft pick (the draft runs before promotion; a promoted club cut its pick).
            var gone = t.Roster.Where(p => p.CurrentAbility < bar && !(p.Draft != null && p.RookieSeason >= on.Year)).OrderBy(p => p.CurrentAbility).Take(Math.Min(3, Math.Max(0, t.Roster.Count - 10))).ToList();
            foreach (var p in gone) { t.Roster.Remove(p); p.TeamId = null; p.Contract = null; top.FreeAgents.Add(p); }
            var signed = new List<Player>();
            void Sign(Player p, long salary, int? years = null)
            {
                top.FreeAgents.Remove(p);
                int length = Season.ContractMarket.ContractLength(p, on, rng); // drawn even for a one-year fill, so the stream is unchanged (run 272 review)
                p.Contract = new Contract { Years = years ?? length, Salary = salary, StartSeason = on.Year };
                p.TeamId = t.Id; p.DraftRightsTeamId = null;
                t.Roster.Add(p); signed.Add(p);
            }
            foreach (var p in top.FreeAgents.Where(p => !gone.Contains(p) && p.DraftRightsTeamId == null && p.CurrentAbility >= bar && p.Age(on) <= 33)
                         .OrderBy(p => Math.Abs(p.CurrentAbility - (bar + 6))).ThenBy(p => p.Id).ToList()) // rotation players, not the pool's stars
            {
                if (t.Roster.Count >= fin.RosterMin) break;
                long salary = Math.Max(fin.MinSalary, Season.ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), fin));
                if (Season.ContractMarket.Payroll(t) + salary <= t.Money.WageBudget) Sign(p, salary);
            }
            // H288 (run 272): the gap is made up by players who'd take the minimum (cheapest asks after them), on one-year
            // deals. It took the best free agents by ability for a normal deal's length: Cooper Flagg (CA 170) at $1.2M × 3.
            foreach (var p in Season.ContractMarket.MinimumFillOrder(top.FreeAgents.Where(p => !gone.Contains(p) && p.DraftRightsTeamId == null), on, fin))
            {
                if (t.Roster.Count >= fin.RosterMin) break;
                Sign(p, fin.MinSalary, years: 1);
            }
            if (gone.Count + signed.Count > 0)
                news.Add(($"{t.FullName} rebuild for the {Hardwood.Core.Names.Brand.Top}",
                    (gone.Count > 0 ? $"{t.FullName} let {string.Join(", ", gone.Select(p => p.Name))} go. " : "")
                    + (signed.Count > 0 ? $"In: {string.Join(", ", signed.Select(p => $"{p.Name} ({p.PrimaryPosition})"))}." : "")));
        }
        // H29/H12 (run 78): your own club skips the rebuild above (you pick your squad), but it still opens the top league's
        // season at that league's minimum: promotion comes after the top league's own opening-night fill, so a promoted
        // club came up with the lower tier's 11. Unsigned players who'd take the minimum (H288, run 272: not the best by ability) make up the numbers on one-year deals.
        if (up.FirstOrDefault(t => t.Id == world.ManagedClubId) is { } mine && mine.Roster.Count < fin.RosterMin)
        {
            var filled = new List<Player>();
            foreach (var p in Season.ContractMarket.MinimumFillOrder(top.FreeAgents.Where(p => p.DraftRightsTeamId == null || p.DraftRightsTeamId == mine.Id), on, fin))
            {
                if (mine.Roster.Count >= fin.RosterMin) break;
                top.FreeAgents.Remove(p);
                p.Contract = new Contract { Years = 1, Salary = fin.MinSalary, StartSeason = on.Year };
                p.TeamId = mine.Id; p.DraftRightsTeamId = null;
                mine.Roster.Add(p); filled.Add(p);
            }
            if (filled.Count > 0)
                news.Add(($"{mine.FullName} make up the numbers",
                    $"The {Hardwood.Core.Names.Brand.Top} needs {fin.RosterMin} players, so {(world.DelegateSignings ? "your sporting director signed" : "the league filled the squad with")} {string.Join(", ", filled.Select(p => $"{p.Name} ({p.PrimaryPosition})"))} on one-year minimum deals."));
        }
        return news;
    }

    /// <summary>
    /// A new world's top league grows to 32 (Danny's D33 design, D36a A, #355): the strongest tier-2 clubs join it, the strongest
    /// tier-3 clubs fill tier 2, the strongest regional clubs tier 3, and each regional league refills from its local leagues.
    /// Then the top league is laid out in its eight regional divisions. Nothing happens without a pyramid.
    /// </summary>
    public static void ExpandTop(GameWorld world, League top, Generation.StaffGenerator staffGen, DateOnly on)
    {
        var t2 = world.Competitions.FirstOrDefault(c => c.Key == Tier2);
        var t3 = world.Competitions.FirstOrDefault(c => c.Key == Tier3);
        if (t2 == null || t3 == null || top.Teams.Count >= ProSize) return;
        double S(Team t) => GameWorld.Strength(t);
        var newcomers = new List<Team>();
        foreach (var p in t2.Clubs.OrderByDescending(S).ThenBy(t => t.Id).Take(ProSize - top.Teams.Count).ToList())
        {
            t2.Clubs.Remove(p); top.Teams.Add(p); newcomers.Add(p);
            p.Tactic.Pace = new Tactic().Pace;
            // They start the career in the top league, so their deals are top-league ones (at least the minimum).
            foreach (var pl in p.Roster)
                if (pl.Contract is { } c) c.Salary = Math.Max(top.Finance.MinSalary, Season.ContractMarket.MarketSalary(pl.CurrentAbility, pl.Age(on), top.Finance));
            if (p.Staff.Count == 0)
                foreach (var role in Enum.GetValues<StaffRole>()) { var st = staffGen.Generate(top, role, on, 8); st.TeamId = p.Id; p.Staff.Add(st); }
        }
        void Fill(WorldCompetition to, IEnumerable<(Team t, WorldCompetition from)> pool)
        {
            foreach (var (t, from) in pool.OrderByDescending(x => S(x.t)).ThenBy(x => x.t.Id).ToList())
            {
                if (to.Clubs.Count >= NationalSize) break;
                from.Clubs.Remove(t); to.Clubs.Add(t);
            }
        }
        Fill(t2, t3.Clubs.Select(t => (t, t3)));
        if (world.Competitions.FirstOrDefault(c => c.Key == Tier4) is { } t4 && world.Competitions.FirstOrDefault(c => c.Key == Tier5) is { } t5)
        {
            // Five tiers (D39 A): each tier fills from the one below; tier 5 starts with two extra clubs for this.
            Fill(t3, t4.Clubs.Select(t => (t, t4)));
            Fill(t4, t5.Clubs.Select(t => (t, t5)));
            foreach (var c in world.Competitions.Where(c => IsPyramid(c.Key))) { if (IsNational(c.Key)) LabelDivisions(c, RealWorld.RealWorldData.IsReal(top), force: true); else foreach (var t in c.Clubs) t.Division = c.Profile.Short; }
            RealignTop(top, newcomers);
            return;
        }
        var regionals = world.Competitions.Where(c => Level(c.Key) == 4).ToList();
        Fill(t3, regionals.SelectMany(c => c.Clubs.Select(t => (t, c))));
        foreach (var reg in regionals)
        {
            var region = reg.Key["usa-r-".Length..];
            var myLocals = world.Competitions.Where(c => Level(c.Key) == 5 && Areas.First(a => LocalKey(a.Key) == c.Key).Region == region).ToList();
            foreach (var (t, from) in myLocals.SelectMany(c => c.Clubs.Select(t => (t, c))).OrderByDescending(x => S(x.t)).ThenBy(x => x.t.Id).ToList())
            {
                if (reg.Clubs.Count >= RegionalSize) break;
                from.Clubs.Remove(t); reg.Clubs.Add(t);
            }
        }
        foreach (var c in world.Competitions.Where(c => IsPyramid(c.Key))) { if (IsNational(c.Key)) LabelDivisions(c, RealWorld.RealWorldData.IsReal(top), force: true); else foreach (var t in c.Clubs) t.Division = c.Profile.Short; }
        RealignTop(top, newcomers);
    }

    /// <summary>
    /// K1 (run 111, Danny's Nov 17 decision): relegation release clauses. A player whose deal carries one
    /// (<see cref="Contract.RelegationRelease"/>) chooses when his club goes down. He leaves on a free if he is good enough for
    /// the league he's leaving (within <see cref="ReleaseMargin"/> CA of its rotation bar) and under <see cref="ReleaseMaxAge"/>,
    /// or if he is unhappy (morale under <see cref="ReleaseMorale"/>), and, either way, only if the money is near what he'd keep
    /// (H1042, below); otherwise he stays on his (cut) wage. The choice is
    /// rule-based, with no dice, so asking twice gives the same answer. (It replaced a hidden 60% roll for every young player
    /// 22+ CA above the new level, which wasn't a contract term.)
    /// </summary>
    /// <remarks>
    /// H1042 (run L1): <paramref name="kept"/> is his wage here after the relegation cut. He goes only if he can count on
    /// (<see cref="SureElsewhere"/>) at least <see cref="LeastToLeave"/> of it: Tyrese Haliburton (116, two years left at $48.9M)
    /// used his clause and signed for $1.2M. The other wage is always the top league's: only its deals carry the clause.
    /// </remarks>
    public static (bool Leaves, string Why) ReleaseChoice(Player p, double bar, DateOnly date, long kept)
    {
        int age = p.Age(date);
        bool unhappy = p.Morale < ReleaseMorale;
        if (!unhappy && age >= ReleaseMaxAge) return (false, $"at {age} he stays");
        if (!unhappy && p.CurrentAbility < bar - ReleaseMargin) return (false, "not sure of a place at this level, he stays");
        long sure = SureElsewhere(p, date);
        if (sure < LeastToLeave(p, kept))
            return (false, $"{(unhappy ? "unhappy, but he" : "he")} stays for the money: {Season.Budgets.Wage(kept)} a year here after the cut, and he can't count on more than {Season.Budgets.Wage(sure)} elsewhere");
        return (true, unhappy ? "unhappy, he won't go down with the club" : "good enough to stay at this level");
    }

    /// <summary>
    /// H1042 (run L1): the wage a man can count on if he walks out into the top league's free agency. A man its clubs always sign
    /// (<see cref="Season.ContractMarket.IsPrime"/>, <see cref="Season.ContractMarket.IsStarVeteran"/>) gets about his market wage.
    /// Anyone else may find nobody with room and settle for <see cref="Season.Offseason.SettleShare"/> of it, or, under
    /// <see cref="Season.Offseason.VeteranFloorLine"/>, for the minimum (<see cref="Season.Offseason.AiSettle"/>).
    /// </summary>
    public static long SureElsewhere(Player p, DateOnly date)
    {
        long market = Season.ContractMarket.MarketSalary(p.CurrentAbility, p.Age(date), Finance.HardCapDefault);
        if (Season.ContractMarket.IsPrime(p, date) || Season.ContractMarket.IsStarVeteran(p, date)) return market;
        long least = Finance.HardCapDefault.MinSalary;
        return p.CurrentAbility >= Season.Offseason.VeteranFloorLine ? Math.Max(least, (long)Math.Round(market * Season.Offseason.SettleShare / 10_000) * 10_000) : least;
    }

    /// <summary>H1042 (run L1): the least a year for which a man under contract at a club going down leaves it, as a share of what he'd
    /// keep there: <see cref="LeaveShare"/>, or <see cref="LeaveShareUnhappy"/> when he is unhappy.</summary>
    public static long LeastToLeave(Player p, long kept) => (long)(kept * (p.Morale < ReleaseMorale ? LeaveShareUnhappy : LeaveShare));

    /// <summary>What a wage in the top league comes to after its relegation clause's cut.</summary>
    public static long KeptFromTheTop(long wage) => Season.Budgets.AfterRelegation(wage, Season.Budgets.RelegationKeep(Competitions.Get(Tier2).SalaryScale, 1));

    public const double LeaveShare = 0.75, LeaveShareUnhappy = 0.5;
    public const double ReleaseMargin = 10;
    public const int ReleaseMaxAge = 33;
    public const double ReleaseMorale = 30;

    /// <summary>A league's rotation bar: the median of its clubs' 8th-best ability (K1, run 111).</summary>
    public static double RotationBar(IEnumerable<Team> clubs)
    {
        var eighth = clubs.Select(t => t.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).Skip(7).DefaultIfEmpty(0).First())
            .Where(x => x > 0).OrderBy(x => x).ToList();
        return eighth.Count == 0 ? 0 : eighth[eighth.Count / 2];
    }

    /// <summary>
    /// K1 (run 111): at the start of the top league's free agency, the players of the clubs going down from it decide on their
    /// release clauses, so a star who leaves is in the free-agent pool while the top league's clubs are signing (before, the
    /// releases came at the end of the summer, when only lower leagues were still signing). Returns the headlines and your
    /// club's players' choices (who, whether he left, why).
    /// </summary>
    public static (List<(string Title, string Body)> News, List<(Player Player, bool Left, string Why)> Mine) UseReleaseClauses(GameWorld world, League nabl, DateOnly date, int? managedId)
    {
        var news = new List<(string, string)>();
        var mine = new List<(Player, bool, string)>();
        var t2 = world.Competitions.FirstOrDefault(c => c.Key == Tier2);
        if (t2 == null) return (news, mine);
        double bar = RotationBar(nabl.Teams);
        foreach (var t in TopLeagueDown(nabl, t2).Down)
        {
            var gone = new List<Player>();
            foreach (var p in t.Roster.Where(p => p.Contract is { RelegationRelease: true }).ToList())
            {
                var (leaves, why) = ReleaseChoice(p, bar, date, KeptFromTheTop(p.Contract!.Salary));
                if (t.Id == managedId) mine.Add((p, leaves, why));
                // Review (run 111): he has made his choice. Staying spends the clause, so the end-of-summer step (a lower
                // rotation bar, a later date, a summer's morale) can't release him after the top league's free agency.
                if (!leaves) { p.Contract!.RelegationRelease = false; continue; }
                Release(nabl, t, p);
                gone.Add(p);
            }
            if (gone.Count > 0)
                news.Add(($"{t.FullName}: relegation release clauses", $"{Names.Words.And(gone.Select(p => p.Name))} used the relegation release in {(gone.Count == 1 ? "his contract" : "their contracts")} and {(gone.Count == 1 ? "is a free agent" : "are free agents")} for the {Names.Brand.Top}'s free agency. {(gone.Count == 1 ? "His wage is" : "Their wages are")} off the books."));
        }
        return (news, mine);
    }

    private static void Release(League nabl, Team t, Player p)
    {
        t.Roster.Remove(p); p.TeamId = null; p.Contract = null;
        Engine.Lineups.Departed(t, p); t.Tactic.Roles.Remove(p.Id);   // H328 (run 385)
        if (!nabl.FreeAgents.Contains(p)) nabl.FreeAgents.Add(p);
    }

    /// <summary>
    /// At the end of the summer, for every club that went down: its players with a release clause choose (K1, run 111; the
    /// same rule as <see cref="UseReleaseClauses"/>, against the rotation bar of the league the club left). Players of a club
    /// that dropped from the top league already chose at the start of free agency, and the rule gives the same answer.
    /// </summary>
    internal static IEnumerable<(string, string)> RelegationReleases(GameWorld world, League nabl, Team t, double bar, DateOnly date)
    {
        var gone = new List<Player>();
        foreach (var p in t.Roster.Where(p => p.Contract is { RelegationRelease: true }).ToList())
            if (ReleaseChoice(p, bar, date, p.Contract!.Salary).Leaves) { Release(nabl, t, p); gone.Add(p); }   // his wage is already cut (Budgets.Rescale)
        if (gone.Count > 0)
            yield return ($"{t.FullName}: relegation release clauses", $"{Names.Words.And(gone.Select(p => p.Name))} used the relegation release in {(gone.Count == 1 ? "his contract" : "their contracts")} and left on a free. {(gone.Count == 1 ? "His wage is" : "Their wages are")} off the books.");
    }

    // ------------------------------------------------------------------------------------------
    // Run 339 (H405, danny-world-rules-dec5 #7): the day a club's fate in its division is settled.

    public enum Fate { Open, Up, Down, Stays }

    /// <summary>
    /// Run 339 (H405): where a national-tier club stands in its division counting only the regular-season games played on or before
    /// <paramref name="asOf"/>: <see cref="Fate.Up"/> once nobody can catch it for first, <see cref="Fate.Down"/> once it can't
    /// climb off last (tiers 2-4; nobody goes down from tier 5), <see cref="Fate.Stays"/> once first is out of reach and last is
    /// behind it, <see cref="Fate.Open"/> otherwise. Ranks are by win share, as <see cref="CompetitionSeason.Table"/>; a share that
    /// could still be equalled is open, so a tie is settled only when every division game is played (then the table's point
    /// difference decides). Tier 2's winner still has the promotion playoff when the top league drops clubs (run 102).
    /// </summary>
    public static Fate DivisionFate(WorldCompetition c, Team t, DateOnly asOf)
    {
        if (!IsNational(c.Key)) return Fate.Open;
        var div = Divisions(c.Key, c.Clubs).FirstOrDefault(d => d.Teams.Contains(t)).Teams;
        if (div == null || div.Count < 2) return Fate.Open;
        var ids = div.Select(x => x.Id).ToHashSet();
        var rec = ids.ToDictionary(id => id, _ => (W: 0, L: 0, Left: 0));
        foreach (var f in c.Season.Fixtures)
        {
            if (f.Stage != CompetitionSeason.RegularSeason) continue;
            bool done = f.Played && f.Date <= asOf;
            foreach (var (id, won) in new[] { (f.HomeId, f.HomePts > f.AwayPts), (f.AwayId, f.AwayPts > f.HomePts) })
            {
                if (!rec.TryGetValue(id, out var r)) continue;
                rec[id] = done ? (r.W + (won ? 1 : 0), r.L + (won ? 0 : 1), r.Left) : (r.W, r.L, r.Left + 1);
            }
        }
        if (rec.Values.All(r => r.W + r.L == 0)) return Fate.Open;
        bool relegates = c.Key != Tier5;
        if (rec.Values.All(r => r.Left == 0))
        {
            // Every division game is played: the table (with its point difference) has the final word.
            var order = c.Season.Table().Select(r => r.TeamId).Where(ids.Contains).ToList();
            if (order.Count == 0) return Fate.Open;
            return order[0] == t.Id ? Fate.Up : relegates && order[^1] == t.Id ? Fate.Down : Fate.Stays;
        }
        static double Min((int W, int L, int Left) r) => r.W + r.L + r.Left == 0 ? 0 : (double)r.W / (r.W + r.L + r.Left);
        static double Max((int W, int L, int Left) r) => r.W + r.L + r.Left == 0 ? 1 : (double)(r.W + r.Left) / (r.W + r.L + r.Left);
        var me = rec[t.Id];
        var others = rec.Where(kv => kv.Key != t.Id).Select(kv => kv.Value).ToList();
        if (others.All(o => Min(me) > Max(o))) return Fate.Up;
        if (relegates && others.All(o => Max(me) < Min(o))) return Fate.Down;
        bool outOfFirst = others.Any(o => Min(o) > Max(me));
        bool offLast = !relegates || others.Any(o => Max(o) < Min(me));
        return outOfFirst && offLast ? Fate.Stays : Fate.Open;
    }
}
