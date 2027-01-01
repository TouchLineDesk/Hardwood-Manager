using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 490 (USA depth plan L7): one season of a lower US club as its book keeps it.</summary>
public sealed class ClubYear
{
    public int Season { get; set; }
    /// <summary>The league's short name that season ("PBL").</summary>
    public string League { get; set; } = "";
    public int Wins { get; set; }
    public int Losses { get; set; }
    /// <summary>Place in the league's table (1 = best record), 0 when not known.</summary>
    public int Place { get; set; }
    /// <summary>"Champions", "Lost the final" or "" (promotions and relegations are read from the league's own book).</summary>
    public string Result { get; set; } = "";
}

/// <summary>Run 490: a man's games for one lower club, as the club's book keeps them.</summary>
public sealed class ClubMan
{
    public string Name { get; set; } = "";
    public int Seasons { get; set; }
    public int Games { get; set; }
    public int Points { get; set; }
    public int Rebounds { get; set; }
    public int Assists { get; set; }
    public int LastSeason { get; set; }
}

/// <summary>
/// Run 490 (USA depth plan L7, Danny's `danny-usa-depth-dec17`): a lower US club's identity. Its founding year (made up for a
/// made-up club, never for a real G League club, whose history the game doesn't hold), its seasons in the pyramid (record,
/// league, place), the men who played for it and the numbers it retired. Written each summer from the season's own tables and
/// box scores (<see cref="GameSession"/>'s <c>KeepClubBooks</c>); saved inside the optional <c>honour_nights</c> meta, so an
/// older save starts its clubs' books at its next summer. Nothing here draws a random number.
/// </summary>
public sealed class ClubLegacy
{
    public int Founded { get; set; }
    public List<ClubYear> Years { get; set; } = new();
    /// <summary>Men who played for the club, by player id (pruned to <see cref="ClubLegacy.KeepMen"/> by games each summer).</summary>
    public Dictionary<int, ClubMan> Men { get; set; } = new();
    /// <summary>Numbers this club has retired (player ids), newest last.</summary>
    public List<int> Retired { get; set; } = new();
    /// <summary>Men the club has already judged for a retired number after they retired (judged once).</summary>
    public List<int> Judged { get; set; } = new();
    /// <summary>The summer (calendar year) the club last retired a number, 0 for never.</summary>
    public int LastRetired { get; set; }

    public int Wins => Years.Sum(y => y.Wins);
    public int Losses => Years.Sum(y => y.Losses);

    /// <summary>How many men a club's book keeps (the most games first; anyone on the roster that summer stays).</summary>
    public const int KeepMen = 40;

    /// <summary>A club legend's line: this many seasons and games for the club, this many points, and a scorer's average
    /// (<see cref="LegendPpg"/>). Run 490's probes: 4 seasons / 150 games / 1,500 points retired 229 numbers in seven seasons of
    /// the pyramid (seed 31), mostly role players; 6 / 250 / 3,500 at 12 a game with an 8-season gap still about 24 a summer
    /// (95 and 98 in four summers, seeds 31 and 77). Seven seasons at 15 a game keeps about one in five of those.</summary>
    public const int LegendSeasons = 7, LegendGames = 300, LegendPoints = 5000;
    public const double LegendPpg = 15;

    /// <summary>At most one number a club retires in a summer (its greatest retiree), and then none for <see cref="RetireGap"/> seasons.</summary>
    public const int RetiresPerSummer = 1, RetireGap = 12;

    /// <summary>A made-up club's founding year, from its name (stable however often the page is opened; no random draw).
    /// 1946–2016: the oldest lower clubs date from the NBA's first season, the youngest are ten years old.</summary>
    public static int FoundedFor(Team t)
    {
        uint h = 2166136261;
        foreach (char ch in Hardwood.Core.World.RealClubs.PlainName($"{t.City}|{t.Name}|founded")) { h ^= ch; h *= 16777619; }
        return 1946 + (int)(h % 71);
    }

    /// <summary>A man the club retires the number of when he retires: <see cref="LegendSeasons"/>+ seasons, <see cref="LegendGames"/>+
    /// games, <see cref="LegendPoints"/>+ points and <see cref="LegendPpg"/>+ a game for the club.</summary>
    public static bool IsLegend(ClubMan m) =>
        m.Seasons >= LegendSeasons && m.Games >= LegendGames && m.Points >= LegendPoints && m.Points >= LegendPpg * m.Games;

    /// <summary>"He played 212 games for them over 5 seasons."</summary>
    public static string SeasonsLine(ClubMan m) =>
        $"He played {m.Games:N0} games for them over {m.Seasons} season{(m.Seasons == 1 ? "" : "s")}, with {m.Points:N0} points.";
}
