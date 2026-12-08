using Hardwood.Core.Model;

namespace Hardwood.Core.World;

/// <summary>One G League team: its name, code, colours and where it plays (its real town, for the map and its home area).</summary>
public sealed record GLeagueClub(string City, string Name, string Abbr, string Primary, string Secondary, double Lat, double Lon, string Area)
{
    public string FullName => $"{City} {Name}";
}

/// <summary>
/// Run 376 (Danny, Dec 8: "that team, logo, name, etc should all take precedence over whatever Tier 2 USA team is pointed at
/// Detroit"): tier 2 of the USA is the NBA G League, so its 32 clubs are the 32 teams of Danny's graphics folder. Each takes
/// the place of a made-up club, the closest ones on the map: the roster, staff, record and division stay; the name, code and
/// colours change. Names are the folder's (the South Bay Lakers and the Birmingham Squadron have since moved; the Spokane
/// Sailors aren't a real team, but fit under the SuperSonics). Logos are never shipped: they come from the player's own files.
/// </summary>
public static class GLeagueClubs
{
    public static readonly IReadOnlyList<GLeagueClub> All = new GLeagueClub[]
    {
        new("Austin", "Spurs", "AUS", "#0C0C0C", "#C4CED4", 30.27, -97.74, "gul"),
        new("Birmingham", "Squadron", "BHM", "#0C2340", "#C8102E", 33.52, -86.80, "dix"),
        new("Capital City", "Go-Go", "CCG", "#0C2340", "#C8102E", 38.85, -76.99, "mid"),
        new("Cleveland", "Charge", "CLC", "#6F263D", "#B9975B", 41.50, -81.69, "gle"),
        new("College Park", "Skyhawks", "CPS", "#C8102E", "#0C0C0C", 33.65, -84.45, "dix"),
        new("Delaware", "Blue Coats", "DEL", "#006BB6", "#ED174C", 39.74, -75.55, "mid"),
        new("Grand Rapids", "Gold", "GRG", "#0D1B2A", "#FDB927", 42.96, -85.67, "gle"),
        new("Greensboro", "Swarm", "GBO", "#1D1160", "#00788C", 36.07, -79.79, "car"),
        new("Iowa", "Wolves", "IWA", "#0C2340", "#236192", 41.59, -93.62, "pln"),
        new("Long Island", "Nets", "LIN", "#0C4C93", "#E31B3F", 40.79, -73.13, "nyl"),
        new("Maine", "Celtics", "MNE", "#007A33", "#0B2026", 43.66, -70.26, "nen"),
        new("Memphis", "Hustle", "MHU", "#E1261C", "#F4F4F4", 34.99, -90.00, "dix"),
        new("Mexico City", "Capitanes", "MXC", "#1F3D86", "#FFE11A", 19.43, -99.13, "gul"),
        new("Motor City", "Cruise", "MCC", "#1D4E9E", "#E11837", 42.33, -83.05, "gle"),
        new("Noblesville", "Boom", "NOB", "#0B2240", "#00AEEF", 40.05, -86.01, "prl"),
        new("Oklahoma City", "Blue", "OKB", "#0A2A66", "#EF5B33", 35.47, -97.52, "okr"),
        new("Osceola", "Magic", "OSC", "#0B77BD", "#0B1A22", 28.29, -81.41, "fla"),
        new("Raptors", "905", "RAP", "#2A2A2A", "#B4163C", 43.59, -79.64, "nyl"),
        new("Rio Grande Valley", "Vipers", "RGV", "#C8102E", "#242424", 26.30, -98.16, "gul"),
        new("Rip City", "Remix", "RCR", "#0E2229", "#E03A3E", 45.52, -122.68, "pnw"),
        new("Salt Lake City", "Stars", "SLS", "#0C2340", "#F9A01B", 40.76, -111.89, "rky"),
        new("San Diego", "Clippers", "SDC", "#0C1445", "#C8102E", 33.20, -117.35, "cal"),
        new("Santa Cruz", "Warriors", "SCW", "#1155B5", "#FFC72C", 36.97, -122.03, "cal"),
        new("Sioux Falls", "Skyforce", "SXF", "#98002E", "#F9A01B", 43.54, -96.73, "pln"),
        new("South Bay", "Lakers", "SBL", "#552583", "#FDB927", 33.92, -118.39, "cal"),
        new("Spokane", "Sailors", "SPS", "#0A5434", "#FFE21F", 47.66, -117.43, "pnw"),
        new("Stockton", "Kings", "STO", "#5A2D81", "#63727A", 37.96, -121.29, "cal"),
        new("Texas", "Legends", "TXL", "#0C2B57", "#1464B4", 33.15, -96.82, "txn"),
        new("Valley", "Suns", "VAL", "#3B2169", "#F2551C", 33.42, -111.93, "dsw"),
        new("Westchester", "Knicks", "WES", "#1D428A", "#F58426", 41.03, -73.76, "nyl"),
        new("Windy City", "Bulls", "WCB", "#BA0C2F", "#0C0C0C", 42.08, -88.15, "prl"),
        new("Wisconsin", "Herd", "WIS", "#0B4A2A", "#EEE1C6", 44.02, -88.54, "prl"),
    };

    private static readonly Dictionary<string, GLeagueClub> ByName = All.ToDictionary(c => Key(c.City, c.Name), StringComparer.OrdinalIgnoreCase);
    private static string Key(string city, string name) => city + "|" + name;

    /// <summary>The G League team a club is, or null.</summary>
    public static GLeagueClub? Of(Team t) => ByName.GetValueOrDefault(Key(t.City, t.Name));

    /// <summary>Every name the pyramid's generated clubs have carried, so a club renamed by a name pack is left alone.</summary>
    private static readonly Lazy<HashSet<string>> MadeUp = new(() => UsaPyramid.Profiles.SelectMany(p => p.Clubs).Select(c => $"{c.City} {c.Name}")
        .Concat(UsaPyramid.FormerNames.Values).ToHashSet(StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Give the 32 teams their clubs: the made-up clubs of tier 2, a team's own area first, then so the total distance is smallest. In an older career
    /// some of tier 2 may be relegated NBA teams, which keep their names; the teams left over then take the nearest made-up
    /// clubs of tier 3, and so on down. Draws no random number. Does nothing once any of the teams is in the world,
    /// or when a name pack has renamed a tier 2 club.
    /// </summary>
    /// <returns>Each renamed club with the name it had.</returns>
    public static List<(Team Club, string Was)> Place(GameWorld world, League top)
    {
        var done = new List<(Team, string)>();
        var everyone = top.Teams.Concat(world.Clubs).DistinctBy(t => t.Id).ToList();
        if (everyone.Any(t => Of(t) != null)) return done;
        // A name pack's tier 2 is the player's own choice: nobody is renamed, and the teams don't spill into tier 3 instead.
        var nba = RealWorld.RealWorldData.Teams.Concat(RealWorld.RealWorldData.Expansion).Select(t => t.FullName).ToHashSet();
        if (world.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.Tier2) is not { } second
            || second.Clubs.Any(t => !nba.Contains(t.FullName) && !MadeUp.Value.Contains($"{t.City} {t.Name}"))) return done;
        var left = All.ToList();
        foreach (var key in UsaPyramid.LowerTiers)
        {
            if (world.Competitions.FirstOrDefault(c => c.Key == key) is not { } comp) continue;
            var open = comp.Clubs.Where(t => MadeUp.Value.Contains($"{t.City} {t.Name}")).OrderBy(t => t.Id).ToList();
            if (left.Count == 0 || open.Count == 0) continue;
            foreach (var (club, team) in Match(left, open))
            {
                done.Add((team, team.FullName));
                left.Remove(club);
                team.City = club.City; team.Name = club.Name;
                team.PrimaryColor = club.Primary; team.SecondaryColor = club.Secondary;
            }
        }
        // Codes last: a club elsewhere that already uses one takes another readable code.
        foreach (var (team, _) in done)
        {
            string code = Of(team)!.Abbr;
            foreach (var other in everyone.Where(t => t != team && t.Abbreviation == code))
            {
                // A real club abroad or an NBA team keeps its code; the G League team finds its own.
                bool keeps = RealClubs.Of(other) != null || top.Teams.Contains(other);
                if (keeps) { code = UsaPyramid.ReadableCode(team.City, team.Name, Free); break; }
                other.Abbreviation = UsaPyramid.ReadableCode(other.City, other.Name, Free);
            }
            team.Abbreviation = code;
        }
        return done;
        bool Free(string a) => everyone.All(t => t.Abbreviation != a) && All.All(c => c.Abbr != a);
    }

    /// <summary>Two places this close (in degrees of latitude, about 60 miles) are one area.</summary>
    private const double Local = 0.9;

    /// <summary>The pairs with the smallest total squared distance (the Hungarian method; the smaller side is used up).</summary>
    private static List<(GLeagueClub, Team)> Match(List<GLeagueClub> clubs, List<Team> teams)
    {
        bool swap = clubs.Count > teams.Count;
        int n = Math.Min(clubs.Count, teams.Count), m = Math.Max(clubs.Count, teams.Count);
        double Cost(int i, int j)
        {
            var (c, t) = swap ? (clubs[j], teams[i]) : (clubs[i], teams[j]);
            // The same town is a perfect match, whatever else is near.
            double d = string.Equals(c.City, t.City, StringComparison.OrdinalIgnoreCase) ? 0 : UsaPyramid.Distance((c.Lat, c.Lon), UsaPyramid.Location(t));
            // Danny's rule: a team takes over its own area's club (the Cruise are Detroit's), however the rest of the map falls.
            return d < Local ? d * 1e5 - 1e7 : d * d;   // the nearest of two local clubs wins (Oklahoma City, not Norman)
        }
        var u = new double[n + 1]; var v = new double[m + 1]; var p = new int[m + 1]; var way = new int[m + 1];
        for (int i = 1; i <= n; i++)
        {
            p[0] = i;
            int j0 = 0;
            var min = Enumerable.Repeat(double.MaxValue, m + 1).ToArray();
            var used = new bool[m + 1];
            do
            {
                used[j0] = true;
                int i0 = p[j0], j1 = 0;
                double delta = double.MaxValue;
                for (int j = 1; j <= m; j++)
                {
                    if (used[j]) continue;
                    double cur = Cost(i0 - 1, j - 1) - u[i0] - v[j];
                    if (cur < min[j]) { min[j] = cur; way[j] = j0; }
                    if (min[j] < delta) { delta = min[j]; j1 = j; }
                }
                for (int j = 0; j <= m; j++)
                    if (used[j]) { u[p[j]] += delta; v[j] -= delta; } else min[j] -= delta;
                j0 = j1;
            } while (p[j0] != 0);
            do { int j1 = way[j0]; p[j0] = p[j1]; j0 = j1; } while (j0 != 0);
        }
        return Enumerable.Range(1, m).Where(j => p[j] != 0).Select(j => swap ? (clubs[j - 1], teams[p[j] - 1]) : (clubs[p[j] - 1], teams[j - 1])).ToList();
    }
}
