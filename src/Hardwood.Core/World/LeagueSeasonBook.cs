using Hardwood.Core.Model;

namespace Hardwood.Core.World;

/// <summary>Run 473: one player's season mark in a league's book ("Points per game: Wesley Gibbs (AUB) 24.1").</summary>
public sealed record LeagueMark(string Stat, int PlayerId, string Name, int TeamId, string Club, double Value, int Games);

/// <summary>Run 473: a club named in a league's book (the name it had that season).</summary>
public sealed record LeagueClubRef(int Id, string Name);

/// <summary>
/// Run 473 (USA depth plan L1, part 2; critic K80): what a domestic league keeps of one season for its History tab, its records
/// book and the Almanac: the best regular-season record, the MVP and the leaders (from the league's own box scores, written when
/// its champion is crowned), and in the pyramid the clubs that went up and down (written at the end of the summer, when they
/// move). Saved inside <see cref="ChampionRecord"/>; every field is optional, so an older save reads as "not kept".
/// </summary>
public sealed class LeagueSeasonBook
{
    public int BestId { get; set; }
    public string BestName { get; set; } = "";
    public int BestWins { get; set; }
    public int BestLosses { get; set; }
    public LeagueMark? Mvp { get; set; }
    /// <summary>The MVP's line ("24.1 pts, 4.0 reb, 6.0 ast").</summary>
    public string MvpLine { get; set; } = "";
    /// <summary>One leader for each of <see cref="LeagueHonours.Stats"/>.</summary>
    public List<LeagueMark> Leaders { get; set; } = new();
    /// <summary>Clubs that went up from this league at the end of the summer (none until then).</summary>
    public List<LeagueClubRef> Up { get; set; } = new();
    /// <summary>Clubs that went down from this league at the end of the summer.</summary>
    public List<LeagueClubRef> Down { get; set; } = new();
    /// <summary>The summer's moves have been written (a league with nobody up or down still reads as decided).</summary>
    public bool Moved { get; set; }

    public bool HasBest => BestName.Length > 0;
    public LeagueMark? Leader(string stat) => Leaders.FirstOrDefault(l => l.Stat == stat);
}

/// <summary>
/// Run 473: a league's honours from its own box scores, shared by the season's awards message (run 472) and the book kept at
/// the crowning. Nothing here draws a random number.
/// </summary>
public static class LeagueHonours
{
    /// <summary>One player's season in a world league, with his name, club and MVP score.</summary>
    public sealed record Line(int PlayerId, string Name, Team Team, StatLine Stats, double Score);

    /// <summary>The leaders a league's book keeps: key, label and the per-game value.</summary>
    public static readonly (string Key, string Label, string Short, Func<StatLine, double> Of)[] Stats =
    {
        ("pts", "Points per game", "points", x => x.Ppg),
        ("reb", "Rebounds per game", "rebounds", x => x.Rpg),
        ("ast", "Assists per game", "assists", x => x.Apg),
        ("stl", "Steals per game", "steals", x => x.G == 0 ? 0 : (double)x.Stl / x.G),
        ("blk", "Blocks per game", "blocks", x => x.G == 0 ? 0 : (double)x.Blk / x.G),
    };

    /// <summary>The players who qualify (60% of the most games played, 10+ games in the league), best MVP score first, with
    /// that games bar. Null when too few games or players were kept to vote.</summary>
    public static (List<Line> Lines, int Need)? Ranked(WorldCompetition c)
    {
        var s = c.Season;
        if (s.Stats.Count == 0) return null;
        var clubs = c.Clubs.GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First());
        var names = c.Clubs.SelectMany(t => t.Roster).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Name);
        var pct = s.Table().ToDictionary(x => x.TeamId, x => x.Pct);
        int most = s.Stats.Values.Max(x => x.G);
        if (most < 10) return null;
        int need = (int)Math.Ceiling(most * 0.6);
        var lines = s.Stats.Where(kv => kv.Value.G >= need && clubs.ContainsKey(kv.Value.TeamId) && names.ContainsKey(kv.Key))
            .Select(kv => new Line(kv.Key, names[kv.Key], clubs[kv.Value.TeamId], kv.Value, MvpScore(kv.Value, pct.GetValueOrDefault(kv.Value.TeamId))))
            .OrderByDescending(l => l.Score).ThenBy(l => l.PlayerId).ToList();
        return lines.Count < 10 ? null : (lines, need);
    }

    /// <summary>An MVP score from a season line: production a game, plus the club's winning share (the NBA vote's shape).</summary>
    public static double MvpScore(StatLine x, double teamPct) => x.G == 0 ? 0
        : (x.Pts + 0.9 * x.Reb + 1.3 * x.Ast + 1.6 * x.Stl + 1.4 * x.Blk - 0.5 * (x.Fga - x.Fgm)) / (double)x.G + teamPct * 12;

    /// <summary>"24.1 pts, 4.0 reb, 6.0 ast".</summary>
    public static string LineOf(StatLine x) => $"{x.Ppg:F1} pts, {x.Rpg:F1} reb, {x.Apg:F1} ast";

    /// <summary>The season's book as the champion is crowned: the best record (regular season), the MVP and the leaders.</summary>
    public static LeagueSeasonBook Book(WorldCompetition c)
    {
        var book = new LeagueSeasonBook();
        var table = c.Season.Table();
        if (table.FirstOrDefault() is { Games: > 0 } top && c.Clubs.FirstOrDefault(t => t.Id == top.TeamId) is { } best)
        {
            book.BestId = best.Id; book.BestName = best.FullName; book.BestWins = top.Wins; book.BestLosses = top.Losses;
        }
        if (Ranked(c) is { } r)
        {
            LeagueMark Mark(string stat, Line l, double v) => new(stat, l.PlayerId, l.Name, l.Team.Id, l.Team.Abbreviation, Math.Round(v, 1), l.Stats.G);
            var mvp = r.Lines[0];
            book.Mvp = Mark("mvp", mvp, mvp.Stats.Ppg);
            book.MvpLine = LineOf(mvp.Stats);
            foreach (var (key, _, _, of) in Stats)
                if (r.Lines.OrderByDescending(l => of(l.Stats)).ThenBy(l => l.PlayerId).First() is var lead)
                    book.Leaders.Add(Mark(key, lead, of(lead.Stats)));
        }
        return book;
    }
}
