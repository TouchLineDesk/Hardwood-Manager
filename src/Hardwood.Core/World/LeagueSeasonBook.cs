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
        var people = c.Clubs.SelectMany(t => t.Roster).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var pct = s.Table().ToDictionary(x => x.TeamId, x => x.Pct);
        int most = s.Stats.Values.Max(x => x.G);
        if (most < 10) return null;
        int need = (int)Math.Ceiling(most * 0.6);
        var field = s.Stats.Where(kv => kv.Value.G >= need && clubs.ContainsKey(kv.Value.TeamId) && people.ContainsKey(kv.Key))
            .Select(kv => (Id: kv.Key, St: kv.Value, Group: GroupOf(people[kv.Key].PrimaryPosition), Raw: MvpScore(kv.Value, pct.GetValueOrDefault(kv.Value.TeamId))))
            .ToList();
        if (field.Count < 10) return null;
        // U3 (run 481, H664): the vote weighs each man against the starters at his position. A guard's and a centre's lines
        // are made of different things (points and assists, rebounds and blocks), and a points-led score put a guard first in
        // 26 of 28 leagues with one line between them. The bar for a group is the mean score of its starters;
        // half of the gap between a group's bar and the league's is taken off, so a big who dominates the bigs rises.
        // Review (PR #562): a club starts two guards, one wing and two bigs, so each group's bar is its best (slots × clubs).
        int clubsN = Math.Max(1, clubs.Count);
        double Bar(IEnumerable<double> raws, int slots) => raws.OrderByDescending(x => x).Take(slots * clubsN).DefaultIfEmpty(0).Average();
        double league = Bar(field.Select(x => x.Raw), 5);
        var bars = field.GroupBy(x => x.Group).ToDictionary(g => g.Key, g => Bar(g.Select(x => x.Raw), g.Key == 1 ? 1 : 2));
        // H671 (run 503): the position weight alone overshot: in low-scoring leagues abroad a centre's rebounds beat a guard's points,
        // and 17 of 28 leagues (seed 31) crowned a big, 13 of them under 14 points. A scorer's points count once more on top
        // (ScoringWeight), so the MVP is usually a top scorer or playmaker and a big wins with real production.
        var lines = field.Select(x => new Line(x.Id, people[x.Id].Name, clubs[x.St.TeamId], x.St,
                x.Raw - PositionWeight * (bars[x.Group] - league) + ScoringWeight * x.St.Ppg))
            .OrderByDescending(l => l.Score).ThenBy(l => l.PlayerId).ToList();
        return (lines, need);
    }

    /// <summary>U3 (run 481): the share of the gap between a position group's bar and the league's that the vote takes off.</summary>
    public const double PositionWeight = 0.5;

    /// <summary>H671 (run 503): what each point a game adds to the vote on top of the production score (the MVP vote leans on
    /// scoring). Measured on seeds 31 and 2026 over 28 leagues: big MVPs 17 and 14 → about 5 each, MVPs at 18–19 points.</summary>
    public const double ScoringWeight = 0.4;

    /// <summary>U3 (run 481): the vote's position groups: guards, wings and bigs.</summary>
    public static int GroupOf(Position p) => p switch { Position.PG or Position.SG => 0, Position.SF => 1, _ => 2 };

    /// <summary>An MVP score from a season line: production a game, plus the club's winning share (the NBA vote's shape). U3 (run
    /// 481): rebounds, assists and blocks count as the NBA vote's production does (1.2, 1.5, 1.8; were 0.9, 1.3, 1.4).</summary>
    public static double MvpScore(StatLine x, double teamPct) => x.G == 0 ? 0
        : (x.Pts + 1.2 * x.Reb + 1.5 * x.Ast + 1.6 * x.Stl + 1.8 * x.Blk - 0.5 * (x.Fga - x.Fgm)) / (double)x.G + teamPct * 12;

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
