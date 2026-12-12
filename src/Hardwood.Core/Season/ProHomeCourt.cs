using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Danny's chat (Dec 12, 2026): the top league's home court varies game to game, as in the real NBA, instead of a flat
/// edge. Sources: the Sparkle Technologies study of 52,349 NBA games (1983-2026) and its EuroLeague control, read in chat.
/// Every effect is in points of real margin on top of the engine's measured flat edge (<see cref="StudioShow.ProHomeEdge"/>,
/// 1.75 points, about 55% home wins, run 387), and the engine plays it through <see cref="Rules.HomeScale"/>. Nothing
/// here draws a random number and nothing is saved: rest comes from the schedule's dates, the clock from the clubs' cities.
/// <list type="bullet">
/// <item><b>Rest:</b> a side on the second night of a back-to-back gives up <see cref="BackToBack"/> points. Real: home teams
/// won 63.6% against a visitor on a back-to-back and 58.6% against a rested one; a home team on a back-to-back now wins
/// under half its games. Regular season only (the playoffs have no back-to-backs).</item>
/// <item><b>Altitude:</b> Denver and Utah add <see cref="Altitude"/> (the league's two biggest home splits, +26-28 points of
/// win %).</item>
/// <item><b>The body clock:</b> a visitor from a time zone to the west (flying east) gives up <see cref="PerZone"/> a zone, a
/// visitor from the east gains it, capped at <see cref="ZoneCap"/>. Real: 62.8% home wins when the visitor flew east, 60.3%
/// in the same zone, 57.6% when it flew west, steady over forty years.</item>
/// <item><b>Playoff crowds:</b> the flat edge is <see cref="PlayoffScale"/> times as big in the playoffs. Real: crowds are worth
/// about 2 points of win % in the regular season and 8-9 in the playoffs (the 2020 bubble's "home" sides won 48.2%).</item>
/// </list>
/// Left out on purpose: travel distance, pace, the month and weekday-or-weekend (all ruled out by the same study), and any
/// link to a team's three-point rate (within a season it doesn't predict a team's home record, r = -0.03).
/// </summary>
public static class ProHomeCourt
{
    public const double BackToBack = 1.6, Altitude = 1.5, PerZone = 0.3, ZoneCap = 0.9, PlayoffScale = 1.4;

    /// <summary>Days off before a game for each side (0 = the second night of a back-to-back), or null for its first game.</summary>
    public readonly record struct Rest(int? Home, int? Away)
    {
        public static readonly Rest None = new(null, null);
    }

    /// <summary>The home side's edge in points: the flat edge, altitude, the playoffs' crowd, the body clock and rest.</summary>
    public static double Points(Team home, Team away, Rest rest, bool playoffs)
    {
        double crowd = (StudioShow.ProHomeEdge + AltitudeOf(home)) * (playoffs ? PlayoffScale : 1.0);
        double clock = Math.Clamp(PerZone * (UtcOffset(home) - UtcOffset(away)), -ZoneCap, ZoneCap);
        double legs = (rest.Away == 0 ? BackToBack : 0) - (rest.Home == 0 ? BackToBack : 0);
        return crowd + clock + legs;
    }

    /// <summary>The rules a top-league game plays under: the same rules with the home edge scaled to <see cref="Points"/>.</summary>
    public static Rules For(Rules rules, Team home, Team away, Rest rest, bool playoffs)
    {
        if (rules.NeutralSite) return rules;
        double scale = Points(home, away, rest, playoffs) / StudioShow.ProHomeEdge;
        return Math.Abs(scale - 1.0) < 1e-9 ? rules : rules with { HomeScale = rules.HomeScale * scale };
    }

    /// <summary>The extra edge a mile-high floor gives (Denver, Salt Lake City).</summary>
    public static double AltitudeOf(Team home) => IsHigh(home.City) ? Altitude : 0;

    private static bool IsHigh(string city) => city is "Denver" or "Utah" or "Salt Lake City";

    /// <summary>The club's standard-time UTC offset in hours, from its city (its local area where the city isn't listed).</summary>
    public static int UtcOffset(Team t)
    {
        if (CityOffset.TryGetValue(t.City, out var o)) return o;
        return UsaPyramid.AreaOf(t) switch
        {
            "nen" or "nyl" or "mid" or "car" or "fla" or "gle" => -5,
            "rky" or "dsw" => -7,
            "cal" or "pnw" => -8,
            _ => -6,   // dix, prl, pln, txn, gul, okr
        };
    }

    /// <summary>Cities whose own zone differs from their local area's (the area lists mix zones in the South and Midwest).</summary>
    private static readonly Dictionary<string, int> CityOffset = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Atlanta"] = -5, ["Indiana"] = -5, ["Indianapolis"] = -5, ["Fort Wayne"] = -5, ["South Bend"] = -5,
        ["Knoxville"] = -5, ["Chattanooga"] = -5, ["Savannah"] = -5, ["Augusta"] = -5, ["Macon"] = -5, ["Toronto"] = -5,
        ["Pensacola"] = -6, ["El Paso"] = -7,
    };

    /// <summary>Each scheduled game's days off for both sides, from the schedule's own dates (by the game's index).</summary>
    public static Dictionary<int, Rest> RestBook(IEnumerable<ScheduledGame> schedule)
    {
        var book = new Dictionary<int, Rest>();
        var last = new Dictionary<int, DateOnly>();
        foreach (var g in schedule.OrderBy(g => g.Date).ThenBy(g => g.Index))
        {
            int? Off(Team t) => last.TryGetValue(t.Id, out var d) ? g.Date.DayNumber - d.DayNumber - 1 : null;
            book[g.Index] = new Rest(Off(g.Home), Off(g.Away));
            last[g.Home.Id] = g.Date; last[g.Away.Id] = g.Date;
        }
        return book;
    }
}
