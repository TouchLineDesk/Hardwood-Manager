using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>One coach in the Coach of the Year race.</summary>
public sealed record CoachRaceLine(Team Team, string Coach, double Score, int Expected, int Actual, int Wins, int Losses);

/// <summary>Run 363: the top league's awards if they were voted on now. <paramref name="AsOf"/> is the Monday it was drawn up (null
/// once the regular season is over); <paramref name="Final"/> is the season's real vote.</summary>
public sealed record AwardsRace(SeasonAwards Awards, IReadOnlyList<CoachRaceLine> Coaches, DateOnly? AsOf, bool Final, IReadOnlyDictionary<int, PlayerSeasonStats> Stats, IReadOnlyDictionary<int, int> ClubOf)
{
    /// <summary>The club a candidate plays for.</summary>
    public int? TeamOf(int player) => ClubOf.TryGetValue(player, out int club) ? club : null;
}

public sealed partial class GameSession
{
    /// <summary>Games a club needs, on average, before the race means anything.</summary>
    public const int RaceOpensAfter = 5;

    /// <summary>The club each top-league player last played for. A season line keeps the club of his first game (the vote reads
    /// that, so it stays); a page that says whose player he is asks this.</summary>
    public Dictionary<int, int> LastClubs()
    {
        var club = new Dictionary<int, int>();
        foreach (var r in Schedule.Where(g => Results.ContainsKey(g.Index)).OrderBy(g => g.Date).Select(g => Results[g.Index]))
            foreach (var box in new[] { r.Home, r.Away })
                foreach (var l in box.Lines)
                    if (l.Seconds > 0) club[l.Player.Id] = box.Team.Id;
        return club;
    }

    /// <summary>The summer's business is over but your nation's tournament holds the summer: the schedule and the table are last
    /// season's, while the league is already next season's (its clubs too).</summary>
    public bool ShowsLastSeason => Phase == SessionPhase.Offseason && Schedule.Count > 0 && Schedule[0].Date.Year < League.Season;

    private (DateOnly Day, int Played, SessionPhase Phase, AwardsRace? Race)? _race;

    /// <summary>
    /// Run 363 (`danny-pro-leaders-mockup-dec5`): the awards race, drawn up every Monday from the games before it, by the very
    /// vote that decides the awards (<see cref="AwardsEngine.Race"/>). It's rebuilt from the results, so a reload shows the same
    /// race; it has its own random stream and changes nothing. Null before <see cref="RaceOpensAfter"/> games a club.
    /// </summary>
    public AwardsRace? AwardsRaceNow()
    {
        var key = (Today, Results.Count, Phase);
        if (_race is { } c && (c.Day, c.Played, c.Phase) == key) return c.Race;
        var race = BuildAwardsRace();
        _race = (key.Today, key.Count, key.Phase, race);
        return race;
    }

    private AwardsRace? BuildAwardsRace()
    {
        var teamOf = Stats.Values.ToDictionary(x => x.PlayerId, x => x.TeamId);
        if (Phase == SessionPhase.Offseason && League.History.LastOrDefault()?.Awards is { } voted) return new(voted, Array.Empty<CoachRaceLine>(), null, true, Stats, LastClubs());
        bool regular = Schedule.Any(g => !Results.ContainsKey(g.Index));
        var monday = Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7));
        var games = Schedule.Where(g => Results.ContainsKey(g.Index) && (!regular || g.Date < monday)).Select(g => Results[g.Index]).ToList();
        var ids = League.Teams.Select(t => t.Id).ToHashSet();
        if (League.Teams.Count == 0 || games.Count * 2 < League.Teams.Count * RaceOpensAfter || games.Any(g => !ids.Contains(g.Home.Team.Id) || !ids.Contains(g.Away.Team.Id))) return null;
        var table = new Standings(League);
        foreach (var g in games) table.Record(g);
        var stats = PlayerSeasonStats.Aggregate(games, League.Season);
        foreach (var x in stats.Values) if (teamOf.TryGetValue(x.PlayerId, out int t) && ids.Contains(t)) x.TeamId = t;
        var engine = new AwardsEngine(League, table, stats, new Rng(Seed ^ 0x363A_AC3UL ^ (ulong)(regular ? monday : DateOnly.MaxValue).DayNumber));
        var awards = engine.Race(League.Season);
        var coaches = engine.CoachRanking().Take(10).Select(x => new CoachRaceLine(x.Team, x.Team.CoachName, x.Score, x.Expected, x.Actual, table[x.Team].Wins, table[x.Team].Losses)).ToList();
        return new(awards, coaches, regular ? monday : null, false, stats, LastClubs());
    }
}
