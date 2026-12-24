using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

public sealed class TeamRecord
{
    public required Team Team { get; init; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int PointsFor { get; set; }
    public int PointsAgainst { get; set; }
    public int HomeWins { get; set; }
    public int HomeLosses { get; set; }
    public Dictionary<int, (int w, int l)> HeadToHead { get; } = new();

    public int Games => Wins + Losses;
    public double WinPct => Games == 0 ? 0 : (double)Wins / Games;
    public double PointDiff => Games == 0 ? 0 : (double)(PointsFor - PointsAgainst) / Games;
}

public sealed class Standings
{
    private readonly Dictionary<int, TeamRecord> _records;

    public Standings(League league) : this(league.Teams) { }

    /// <summary>A table for any set of clubs (an overseas league built from its fixtures).</summary>
    public Standings(IEnumerable<Team> teams)
    {
        _records = teams.ToDictionary(t => t.Id, t => new TeamRecord { Team = t });
    }

    public bool Has(Team t) => _records.ContainsKey(t.Id);

    /// <summary>Record a score without a box score (overseas results).</summary>
    public void Record(Team home, Team away, int homePts, int awayPts)
    {
        var h = _records[home.Id]; var a = _records[away.Id];
        bool homeWon = homePts > awayPts;
        var (w, l) = homeWon ? (h, a) : (a, h);
        w.Wins++; l.Losses++;
        h.PointsFor += homePts; h.PointsAgainst += awayPts; a.PointsFor += awayPts; a.PointsAgainst += homePts;
        if (homeWon) h.HomeWins++; else h.HomeLosses++;
        var wh = w.HeadToHead.GetValueOrDefault(l.Team.Id); w.HeadToHead[l.Team.Id] = (wh.w + 1, wh.l);
        var lh = l.HeadToHead.GetValueOrDefault(w.Team.Id); l.HeadToHead[w.Team.Id] = (lh.w, lh.l + 1);
    }

    public TeamRecord this[Team t] => _records[t.Id];

    public void Record(GameResult r)
    {
        var w = _records[r.Winner.Team.Id];
        var l = _records[r.Loser.Team.Id];
        w.Wins++; l.Losses++;
        w.PointsFor += r.Winner.Points; w.PointsAgainst += r.Loser.Points;
        l.PointsFor += r.Loser.Points; l.PointsAgainst += r.Winner.Points;
        if (r.Winner == r.Home) { w.HomeWins++; } else { l.HomeLosses++; }

        var wh = w.HeadToHead.GetValueOrDefault(l.Team.Id); w.HeadToHead[l.Team.Id] = (wh.w + 1, wh.l);
        var lh = l.HeadToHead.GetValueOrDefault(w.Team.Id); l.HeadToHead[w.Team.Id] = (lh.w, lh.l + 1);
    }

    /// <summary>Ordered by win %, then head-to-head, then point differential.</summary>
    public List<TeamRecord> Conference(Conference conf) =>
        _records.Values.Where(r => r.Team.Conference == conf)
            .OrderByDescending(r => r.WinPct)
            .ThenByDescending(r => r.PointDiff).ThenBy(r => r.Team.Id)
            .ToList();

    // Level on record and point difference, the lower id stands first (run 536): the clubs' list order isn't the same after a reload
    // in a held summer, and two clubs at 24-58, -534 changed places.
    /// <summary>H614 (run 536): the places as something else settles them (a college conference's own table), best first; null: by record.</summary>
    public IReadOnlyList<int>? Order { get; set; }

    public List<TeamRecord> All() => Order is { } order ? order.Select(id => _records[id]).ToList() : _records.Values.OrderByDescending(r => r.WinPct).ThenByDescending(r => r.PointDiff).ThenBy(r => r.Team.Id).ToList();
}
