using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>H454 (run 372): a continental league night ("EuroLeague"): its own table (the group's in a grouped competition).</summary>
public sealed record ContinentalNight(string Name, Standings Table, IReadOnlyList<TableRow> Rows, string Group)
{
    public int PlaceOf(Team t) => Rows.ToList().FindIndex(r => r.TeamId == t.Id) + 1;
    public string TableName => Group.Length > 0 ? $"{Name} {Group}" : Name;
}

/// <summary>H482 (run 372): a club's continental season for the board's review. <paramref name="LastFour"/>: it reached the last
/// four, or finished in the top four of one big table.</summary>
/// <summary>H591 (run 450): <paramref name="Bottom"/> = out before the playoffs in the bottom quarter of the table.</summary>
public sealed record ContinentalRun(string Name, string Line, bool LastFour, bool Bottom = false);

public sealed partial class GameSession
{
    /// <summary>The continental competition your club plays <paramref name="opponent"/> in on a date (played or not), or null.</summary>
    public ContinentalNight? ContinentalOn(Team opponent, DateOnly date)
    {
        if (!Employed || InNabl || InCollege) return null;
        int us = HumanTeam.Id, them = opponent.Id;
        var comp = World.Playing.FirstOrDefault(c => c.Profile.Kind == CompetitionKind.Continental
            && c.Season.Fixtures.Any(f => f.Date == date && (f.HomeId == us && f.AwayId == them || f.HomeId == them && f.AwayId == us)));
        if (comp == null) return null;
        var s = comp.Season;
        var (rows, group) = TableWith(s, us);
        var table = new Standings(s.Participants.Select(World.TeamById).OfType<Team>());
        foreach (var f in s.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason))
            if (World.TeamById(f.HomeId) is { } h && World.TeamById(f.AwayId) is { } a) table.Record(h, a, f.HomePts!.Value, f.AwayPts!.Value);
        return new(comp.Profile.Name, table, rows, group);
    }

    private static (List<TableRow> Rows, string Group) TableWith(CompetitionSeason s, int teamId)
    {
        var tables = s.GroupTables();
        int i = tables.FindIndex(t => t.Any(r => r.TeamId == teamId));
        return i < 0 ? (s.Table(), "") : (tables[i], s.Grouped ? CompetitionSeason.GroupName(i) : "");
    }

    internal ContinentalRun? ContinentalSeason(int teamId)
    {
        if (World.Competitions.FirstOrDefault(c => c.Profile.Kind == CompetitionKind.Continental && c.Season.Participants.Contains(teamId)) is not { } comp) return null;
        var s = comp.Season; var p = comp.Profile;
        var (rows, group) = TableWith(s, teamId);
        int place = rows.FindIndex(r => r.TeamId == teamId) + 1;
        if (place == 0 || rows[place - 1].Games == 0) return null;
        var row = rows[place - 1];
        var mine = s.Series.Where(x => (x.HighId == teamId || x.LowId == teamId) && p.Playoffs.Any(r => r.Name == x.Round)).ToList();
        bool lastFour = mine.Any(x => p.Playoffs.First(r => r.Name == x.Round).Teams <= 4) || group.Length == 0 && rows.Count >= 12 && place <= 4;
        string end = s.ChampionId == teamId ? "won the title" : s.RunnerUpId == teamId ? "lost the final"
            : mine.Count > 0 ? $"out in the {mine[^1].Round.ToLowerInvariant()}"
            : s.Series.Any(x => x.HighId == teamId || x.LowId == teamId) ? "out in the play-in" : "missed the playoffs";
        return new(p.Name, $"{p.Name}: {row.Wins}-{row.Losses}, {AwardsEngine.Ordinal(place)} {(group.Length > 0 ? $"in {group}" : $"of {rows.Count}")}; {end}.", lastFour,
            Bottom: !lastFour && mine.Count == 0 && rows.Count >= 8 && place * 4 > rows.Count * 3);
    }

    /// <summary>H456 (run 372): one message when a playoff series of yours outside the NBA's bracket ends (a league's abroad or in the
    /// pyramid, the EuroLeague's, a promotion playoff), as the NBA's do. A final came as "This week: 0-1".</summary>
    internal void ReportWorldSeries(WorldCompetition comp, SeriesState x)
    {
        int us = HumanTeam.Id;
        if (!Employed || x.HighId != us && x.LowId != us || World.FixtureTeam(x.HighId == us ? x.LowId : x.HighId) is not { } opp) return;
        bool won = x.WinnerId == us, neutral = FinalFourHost.IsRound(comp.Profile, x.Round);   // H934
        var games = comp.Season.Fixtures.Where(f => f.SeriesId == x.Id && f.Played).OrderBy(f => f.Date).ThenBy(f => f.Index).ToList();
        var lines = games.Select((f, i) =>
        {
            bool home = f.HomeId == us;
            int ours = (home ? f.HomePts : f.AwayPts)!.Value, theirs = (home ? f.AwayPts : f.HomePts)!.Value;
            var box = AbroadResults.GetValueOrDefault(Key(comp, f));
            var best = box == null ? null : (box.Home.Team == HumanTeam ? box.Home : box.Away).Lines.OrderByDescending(l => l.Points).FirstOrDefault();
            return $"{(x.BestOf > 1 ? $"Game {i + 1}: " : "")}{(ours > theirs ? "W" : "L")} {ours}-{theirs} {(home || neutral ? "vs" : "at")} {opp.Abbreviation}" + (best == null ? "" : $" · {best.Player.Name} {best.Points}");
        });
        bool promotion = UsaPyramid.IsPromotion(x.Round), third = Season.Postseason.IsThirdPlace(x.Round);
        bool final = !promotion && !third && x.Round == comp.Profile.Playoffs.LastOrDefault()?.Name || comp.Profile.DivisionPlayoffs && x.Round is "Finals" or "Final";
        string after = promotion ? (won ? (InNabl ? "You stay up." : "You go up at the end of the summer.") : InNabl ? "You go down at the end of the summer." : $"No promotion this time{(x.Score.EndsWith("-1", StringComparison.Ordinal) ? $": one win short of the {Hardwood.Core.Names.Brand.Top}" : "")}.")
            : third ? (won ? (x.Round == Season.Postseason.ThirdFinal ? "You win the third-place tournament." : "You're through to the next round.") : "You're out of the third-place tournament.")
            : final ? (won ? $"You are the {comp.Profile.Name} champions." : $"You finish runners-up in the {comp.Profile.Name}.")
            : x.Round == GameWorld.PlayInHigh && !won ? "One more play-in game, for the last place in the quarter-finals."
            : x.Round == GameWorld.PlayInLow && won ? "One more play-in game, for the last place in the quarter-finals."
            : won ? "You're through to the next round." : $"You're out of the {comp.Profile.Name}{(x.RoundIndex < 0 ? "" : " playoffs")}.";
        // A paragraph of its own: a title is known by the first line (TitleWon).
        var decided = new List<string>();
        if (SeriesTurn(games.Select(f => f.WinnerId == us), x.WinsNeeded) is { Length: > 0 } turn) decided.Add(turn);   // K82 (run 554): a final lost from 3-0 up
        if (SeriesDecided(Nights(comp, x)) is { Length: > 0 } why) decided.Add(why);   // K114 (bug run B1)
        if (decided.Count > 0) after += "\n\n" + string.Join(" ", decided);
        // K98 (run 554): the night you reach the league above is a message of its own (Home's card reads it), not "Promotion playoff: won 2-1".
        if (promotion && won && !InNabl)
        {
            string up = $"the {Hardwood.Core.Names.Brand.Top}";
            Post($"{PromotedLead}{up}", $"You beat {opp.FullName} {x.Score} in the promotion playoff. Next season you play in {up}.\n\n"
                + $"Promotion night: the players, the staff and the town celebrate. The move comes at the end of the summer, with a new wage budget.\n\n{string.Join("\n", lines)}\n\nBox scores are on the Schedule & Results page.", "Game");
            return;
        }
        string score = x.BestOf > 1 ? x.Score : won ? Score(games[^1], true) : Score(games[^1], false);
        Post($"{(promotion ? "" : comp.Profile.Name + " · ")}{x.Round}: {(won ? "won" : "lost")} {(x.BestOf > 1 && !won ? Flip(x.Score) : score)} {(won ? "against" : "to")} {opp.FullName}",
            $"{after}\n\n{string.Join("\n", lines)}\n\nBox scores are on the Schedule & Results page.", "Game");

        string Score(Fixture f, bool high) => high == (f.HomePts > f.AwayPts) ? $"{f.HomePts}-{f.AwayPts}" : $"{f.AwayPts}-{f.HomePts}";
        static string Flip(string s) => string.Join("-", s.Split('-').Reverse());
    }
}
