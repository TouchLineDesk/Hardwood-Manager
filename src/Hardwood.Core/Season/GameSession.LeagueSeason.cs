using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 472 (USA depth plan L1, part 1; critic K80 and the US half of K71/K56): a coach outside the NBA hears his own league's
/// season, not the NBA's.
/// <list type="bullet">
/// <item>The NBA's All-Star Game, awards night, draft lottery, third-place tournament and champions go to his world digest
/// instead of arriving as his own messages (<see cref="OutsideTopLeague"/>, read by <see cref="PostPro"/> and the All-Star post).</item>
/// <item>When his league's season is over (its champion crowned), one message names the champion, where he finished and, in the
/// pyramid, who goes up and who goes down; another holds his league's awards: an MVP vote, a Coach of the Year, two All-league
/// fives and the leaders, from the league's own box scores (<see cref="TellLeagueSeason"/>).</item>
/// </list>
/// Nothing new is saved: the messages are found in the inbox by title, so a reload doesn't send them twice.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A coach in work at a club outside the NBA and outside college (the pyramid or a league abroad).</summary>
    public bool OutsideTopLeague => Employed && !InNabl && !InCollege;

    /// <summary>The season label of a world league's current season ("2026-27").</summary>
    private static string SeasonLabel(int year) => $"{year}-{(year + 1) % 100:00}";

    /// <summary>The title of the champion message for your league's season.</summary>
    internal static string LeagueChampionTitle(string champion, string league) => $"{champion} win the {league}";

    /// <summary>The title of your league's awards message.</summary>
    internal static string LeagueAwardsTitle(string league, int year, string mvp) => $"{league} awards {SeasonLabel(year)}: {mvp} is MVP";

    private int _leagueToldYear = -1;

    /// <summary>
    /// Once your league's champion is crowned: its own champion message (the world's headline for it is taken out of the
    /// digest) and its awards. Called before each day's world headlines are posted.
    /// </summary>
    private void TellLeagueSeason()
    {
        if (!OutsideTopLeague || HumanLeague is not { } c || !c.Season.IsComplete || c.Season.ChampionId is not { } champId) return;
        int year = c.Season.Year;
        if (_leagueToldYear == year) return;
        _leagueToldYear = year;
        string league = c.Profile.Name;
        var champ = World.TeamById(champId);
        if (champ == null) return;
        // Review (run 472): a coach hired after this league's regular season ended didn't coach it: no story of "his" season.
        var lastRegular = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason).Select(f => f.Date).DefaultIfEmpty(DateOnly.MinValue).Max();
        if (Job.HiredOn > lastRegular) return;
        string champTitle = LeagueChampionTitle(champ.FullName, league);
        // The world's own headline for it ("X win the ABA") would be a digest bullet (or, for your own title, a World line).
        World.News.RemoveAll(n => n.Title == champTitle);
        bool told = Inbox.Any(m => m.Title == champTitle && m.Date >= Today.AddDays(-150));
        if (!told) Post(champTitle, LeagueChampionBody(c, champ), "League");
        // Review (run 472): found by the league and season, not the MVP's name (a recount after the summer's moves may differ).
        string awardsPrefix = $"{league} awards {SeasonLabel(year)}: ";
        if (!Inbox.Any(m => m.Title.StartsWith(awardsPrefix)) && LeagueAwards(c) is { } awards) Post(awards.Title, awards.Body, "Awards");
    }

    /// <summary>The champion message: the final, where you finished, and in the pyramid who goes up and down.</summary>
    private string LeagueChampionBody(WorldCompetition c, Team champ)
    {
        var s = c.Season;
        var parts = new List<string>();
        string label = SeasonLabel(s.Year);
        var runner = s.RunnerUpId is { } r ? World.TeamById(r) : null;
        var final = s.Series.Where(x => x.Complete && x.WinnerId == champ.Id && runner != null && x.LoserId == runner.Id).OrderByDescending(x => x.RoundIndex).FirstOrDefault();
        bool ours = champ == HumanTeam;
        string lead = ours ? $"You are the {label} {c.Profile.Name} champions" : $"{champ.FullName} are the {label} {c.Profile.Name} champions";
        string score = final != null && final.BestOf > 1 ? $" {final.Score}" : "";
        parts.Add(runner == null ? lead + "." : $"{lead}: {(ours ? "you" : "they")} beat {runner.FullName}{score} in the final.");
        var table = s.Table();
        int place = table.FindIndex(x => x.TeamId == HumanTeam.Id) + 1;
        if (champ != HumanTeam && place > 0)
        {
            var mine = table[place - 1];
            bool inPlayoffs = s.Series.Any(x => x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id);
            var lost = s.Series.Where(x => x.Complete && x.LoserId == HumanTeam.Id && !UsaPyramid.IsPromotion(x.Round)).OrderByDescending(x => x.RoundIndex).FirstOrDefault();
            parts.Add($"Your season: {mine.Wins}-{mine.Losses}, {Ordinal(place)} of {table.Count} in the table"
                + (lost != null ? $", out in the {lost.Round.ToLowerInvariant()} (lost {Math.Min(lost.HighWins, lost.LowWins)}-{Math.Max(lost.HighWins, lost.LowWins)})." : inPlayoffs ? "." : ", no playoffs."));
        }
        if (UsaPyramid.IsPyramid(c.Key) && UsaPyramid.Level(c.Key) is int level and >= 2)
        {
            var divisions = UsaPyramid.Divisions(c.Key, c.Clubs).Where(d => d.Teams.Count > 1).ToList();
            var order = table.Select(x => x.TeamId).ToList();
            var winners = divisions.Select(d => order.FirstOrDefault(id => d.Teams.Any(t => t.Id == id))).Where(id => id != 0).Select(id => World.TeamById(id)).OfType<Team>().ToList();
            if (winners.Count > 0)
                parts.Add(level == 2
                    ? $"Division winners (they play the {Names.Brand.Top}'s last clubs for a place in it): {Names2(winners)}."
                    : $"Going up at the end of the summer (division winners): {Names2(winners)}.");
            if (level <= 4)
            {
                var down = divisions.Select(d => order.LastOrDefault(id => d.Teams.Any(t => t.Id == id))).Where(id => id != 0).Select(id => World.TeamById(id)).OfType<Team>().ToList();
                if (down.Count > 0) parts.Add($"Going down (last in their division): {Names2(down)}.");
            }
        }
        parts.Add($"The {c.Profile.Name}'s champions are on the History page; tables and leaders on the Leagues page.");
        return string.Join("\n\n", parts);

        string Names2(List<Team> teams) => string.Join(", ", teams.Select(t => t == HumanTeam ? $"{t.FullName} (you)" : t.FullName));
    }

    /// <summary>One player's season in a world league, with his name and club.</summary>
    internal sealed record LeagueLine(int PlayerId, string Name, Team Team, StatLine Stats, double Score);

    /// <summary>
    /// Your league's awards from its own box scores (regular season and playoffs): the MVP vote (top three), the Coach of the
    /// Year (the club that beat its squad's rank by most), two All-league fives and the leaders. Null when too few games were
    /// played to vote (a league whose box scores weren't kept).
    /// </summary>
    internal (string Title, string Body)? LeagueAwards(WorldCompetition c)
    {
        var s = c.Season;
        if (s.Stats.Count == 0) return null;
        var clubs = c.Clubs.ToDictionary(t => t.Id);
        var names = c.Clubs.SelectMany(t => t.Roster).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First().Name);
        var table = s.Table();
        var pct = table.ToDictionary(x => x.TeamId, x => x.Pct);
        int most = s.Stats.Values.Max(x => x.G);
        if (most < 10) return null;
        int need = (int)Math.Ceiling(most * 0.6);
        var lines = s.Stats.Where(kv => kv.Value.G >= need && clubs.ContainsKey(kv.Value.TeamId) && names.ContainsKey(kv.Key))
            .Select(kv => new LeagueLine(kv.Key, names[kv.Key], clubs[kv.Value.TeamId], kv.Value, MvpScore(kv.Value, pct.GetValueOrDefault(kv.Value.TeamId))))
            .OrderByDescending(l => l.Score).ThenBy(l => l.PlayerId).ToList();
        if (lines.Count < 10) return null;

        string league = c.Profile.Name;
        string Who(LeagueLine l) => $"{l.Name} ({l.Team.Abbreviation})";
        string Line(LeagueLine l) => $"{l.Stats.Ppg:F1} pts, {l.Stats.Rpg:F1} reb, {l.Stats.Apg:F1} ast";
        var mvp = lines[0];
        var parts = new List<string>
        {
            $"The {league}'s honours for {SeasonLabel(s.Year)}, voted on the whole season (players with {need}+ games).",
            "MVP: " + Who(mvp) + $", {Line(mvp)}"
                + (mvp.Team == HumanTeam ? ". Your player." : ".")
                + "\n" + string.Join("\n", lines.Skip(1).Take(2).Select((l, i) => $"{i + 2}. {Who(l)}, {Line(l)}")),
        };
        if (CoachOfTheYear(c, table) is { } coy)
            parts.Add($"Coach of the Year: {(coy.Team == HumanTeam ? $"you ({Coach.Name})" : coy.Team.CoachName is { Length: > 0 } n ? $"{n}, {coy.Team.FullName}" : coy.Team.FullName)}. "
                + $"Expected {Ordinal(coy.Expected)} on the squad, finished {Ordinal(coy.Actual)} at {coy.Wins}-{coy.Losses}.");
        var fives = new List<List<LeagueLine>>();
        var pool = lines.Take(10).ToList();
        fives.Add(pool.Take(5).ToList());
        fives.Add(pool.Skip(5).Take(5).ToList());
        parts.Add(string.Join("\n", fives.Select((f, i) => $"All-league {(i == 0 ? "first" : "second")} team: {string.Join(", ", f.Select(Who))}")));
        string Lead(string what, Func<StatLine, double> per, string unit) =>
            lines.OrderByDescending(l => per(l.Stats)).ThenBy(l => l.PlayerId).First() is var top ? $"{what}: {Who(top)} {per(top.Stats):F1} {unit}" : "";
        parts.Add("Leaders: " + string.Join("; ", new[]
        {
            Lead("points", x => x.Ppg, "a game"), Lead("rebounds", x => x.Rpg, "a game"), Lead("assists", x => x.Apg, "a game"),
            Lead("steals", x => x.G == 0 ? 0 : (double)x.Stl / x.G, "a game"), Lead("blocks", x => x.G == 0 ? 0 : (double)x.Blk / x.G, "a game"),
        }) + ".");
        var ours = fives.SelectMany(f => f).Where(l => l.Team == HumanTeam).Select(l => l.Name).ToList();
        if (ours.Count > 0) parts.Insert(1, $"Your All-league honourees: {string.Join(", ", ours)}.");
        return (LeagueAwardsTitle(league, s.Year, mvp.Name), string.Join("\n\n", parts));
    }

    /// <summary>An MVP score from a season line: production a game, plus the club's winning share (the NBA vote's shape).</summary>
    private static double MvpScore(StatLine x, double teamPct) => x.G == 0 ? 0
        : (x.Pts + 0.9 * x.Reb + 1.3 * x.Ast + 1.6 * x.Stl + 1.4 * x.Blk - 0.5 * (x.Fga - x.Fgm)) / (double)x.G + teamPct * 12;

    /// <summary>The Coach of the Year: the club whose finish beat its squad's rank by most (ties: the better record).</summary>
    private static (Team Team, int Expected, int Actual, int Wins, int Losses)? CoachOfTheYear(WorldCompetition c, List<TableRow> table)
    {
        if (table.Count < 4) return null;
        var expected = c.Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).Select((t, i) => (t.Id, rank: i + 1)).ToDictionary(x => x.Id, x => x.rank);
        var ranked = table.Select((row, i) => (row, actual: i + 1))
            .Where(x => expected.ContainsKey(x.row.TeamId))
            .Select(x => (x.row, x.actual, exp: expected[x.row.TeamId], score: expected[x.row.TeamId] - x.actual + (x.row.Pct - 0.5) * 10))
            .OrderByDescending(x => x.score).ThenByDescending(x => x.row.Pct).ThenBy(x => x.row.TeamId).ToList();
        if (ranked.Count == 0) return null;
        var best = ranked[0];
        var team = c.Clubs.First(t => t.Id == best.row.TeamId);
        return (team, best.exp, best.actual, best.row.Wins, best.row.Losses);
    }
}
