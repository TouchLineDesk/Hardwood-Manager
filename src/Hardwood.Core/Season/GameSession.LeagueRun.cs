using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// K103 (run 562, critic #44): the best run of a career is news. Panathinaikos started 20-0 in Greece and no message, headline or
/// question said so, because every count mixed in the EuroLeague's defeats. Read from the games played: nothing is stored or drawn, and no
/// message is added (a row on Home, the press's words, the weekly title).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Wins in a row, or unbeaten, from which a run is news; how long its end stays news.</summary>
    public const int UnbeatenNews = 8, RunNews = 10, RunOverDays = 7;

    /// <summary>Your league's own run: its length, whether it is the whole season so far, and the defeat that ended it.</summary>
    public sealed record LeagueRun(int Wins, bool Unbeaten, IReadOnlyList<MyGame> Games, MyGame? EndedBy);

    /// <summary>Your league games so far, in order (every game in college, as its record counts).</summary>
    private List<MyGame> MyLeagueGames() =>
        MyGames().Where(g => g.Played && (InCollege || g.Group == ScheduleFilter.Regular)).OrderBy(g => g.Date).ToList();

    /// <summary>The run your league side is on (or that ended in the last week), when it is long enough to be news; else null.</summary>
    public LeagueRun? MyLeagueRun()
    {
        if (!Employed || MyGamesDone) return null;
        var games = MyLeagueGames();
        if (games.Count == 0 || Today.DayNumber - games[^1].Date.DayNumber > 2 * RunOverDays) return null;   // the regular season is over
        LeagueRun? Of(List<MyGame> upTo, MyGame? ended)
        {
            var run = upTo.AsEnumerable().Reverse().TakeWhile(g => g.Won).Reverse().ToList();
            bool all = run.Count == upTo.Count;
            return run.Count >= (all ? UnbeatenNews : RunNews) ? new(run.Count, all, run, ended) : null;
        }
        if (games[^1].Won && Of(games, null) is { } on) return on;
        int lost = games.FindLastIndex(g => !g.Won);
        return lost > 0 && Today.DayNumber - games[lost].Date.DayNumber < RunOverDays ? Of(games.Take(lost).ToList(), games[lost]) : null;
    }

    private string RunWhere => InCollege ? "this season" : InNabl ? $"in the {Hardwood.Core.Names.Brand.TopShort}" : $"in the {HumanLeagueName}";

    /// <summary>Home's row: one line, and what opens under it.</summary>
    public (string Text, string Body)? LeagueRunNews()
    {
        if (MyLeagueRun() is not { } run) return null;
        var best = run.Games.OrderByDescending(g => (g.Us ?? 0) - (g.Them ?? 0)).ThenBy(g => g.Date).First();
        string since = $"{run.Wins} wins from {run.Games[0].Date:MMM d} to {run.Games[^1].Date:MMM d}. The biggest: {best.Us}-{best.Them} {best.Versus(best.Opponent.FullName)}, {best.Date:MMM d}.";
        if (run.EndedBy is { } end)
            return ($"The run is over at {run.Wins}: lost {end.Them}-{end.Us} to {end.Opponent.FullName}.",
                $"{(run.Unbeaten ? $"The first defeat {RunWhere}" : $"The first defeat in {run.Wins + 1} games {RunWhere}")}, on {end.Date:MMM d}. {since}");
        var next = MyGames().Where(g => !g.Played && g.Date >= Today && (InCollege || g.Group == ScheduleFilter.Regular)).OrderBy(g => g.Date).FirstOrDefault();
        return (run.Unbeaten ? $"Still unbeaten: {run.Wins}-0 {RunWhere}." : $"{run.Wins} wins in a row {RunWhere}.",
            since + (next == null ? "" : $" Next to try: {next.Opponent.FullName}, {next.Date:ddd, MMM d}."));
    }

    /// <summary>The press's title and question when the league's own run says more than the last few games in every competition; else null.</summary>
    private (string Title, string Question)? LeagueRunPress(int streak)
    {
        if (MyLeagueRun() is not { EndedBy: null } run || run.Wins < streak) return null;
        return run.Unbeaten ? ($"Unbeaten at {run.Wins}-0", $"\"{run.Wins}-0 {RunWhere}. Can anybody beat you?\"")
            : run.Wins > streak ? ($"{run.Wins} league wins in a row", $"\"{run.Wins} straight wins {RunWhere}. How long can this run go?\"") : null;
    }

    /// <summary>K103: your club's continental season while it is still in it: the record, the place and what the place means.</summary>
    public sealed record ContinentalStand(string Key, string Name, string Short, int Wins, int Losses, int Place, int Of, string Group, string Means, bool Table);

    public ContinentalStand? MyContinental()
    {
        if (!Employed || InNabl || InCollege) return null;
        int us = HumanTeam.Id;
        if (World.Playing.FirstOrDefault(c => c.Profile.Kind == CompetitionKind.Continental && GameWorld.StillIn(c.Season, c.Profile, us)) is not { } comp) return null;
        var (s, p) = (comp.Season, comp.Profile);
        var (rows, group) = TableWith(s, us);
        int place = rows.FindIndex(r => r.TeamId == us) + 1;
        if (place == 0 || rows[place - 1].Games == 0) return null;
        bool table = s.Stage == CompetitionSeason.RegularSeason;
        int go = p.Playoffs.Length == 0 ? 1 : p.Playoffs[0].Teams;
        string first = p.Playoffs.Length == 0 ? "the title" : $"the {p.Playoffs[0].Name.ToLowerInvariant()}";
        // A club can be past the round being played (a direct seed during the play-in, a group winner during the eighth-finals).
        bool waiting = !table && !s.Series.Any(x => !x.Complete && (x.HighId == us || x.LowId == us));
        // The 7 v 8 loser waits too, but for one more play-in game.
        bool oneMore = waiting && s.Stage == GameWorld.PlayInStage && s.Series.Any(x => x.Round == GameWorld.PlayInHigh && x.LoserId == us);
        string means = oneMore ? $"one more game, for {Ordinal(go)} place" : waiting ? "through, and waiting for the next round" : !table ? $"still in it ({(IsPlayIn(s.Stage) ? "the play-in" : $"the {Single(s.Stage)}{(s.Stage.EndsWith("finals", StringComparison.OrdinalIgnoreCase) ? "s" : "")}")})"
            : s.Grouped ? LeagueBook.GroupZone(p, place) switch { LeagueBook.QuarterZone => "on course for the quarter-finals", LeagueBook.EighthZone => "in the eighth-finals places", "Playoffs" => $"in {first} places", _ => "outside the places that go on" }
            : p.PlayIn ? place <= go - 2 ? $"on course for {first}" : place <= go + 2 ? "in the play-in places" : "outside the play-in places"
            : place <= go ? $"in {first} places" : "outside the places that go on";
        return new(p.Key, p.Name, ProfileBrand(p, s.Stage).Text, rows[place - 1].Wins, rows[place - 1].Losses, place, rows.Count, group, means, table);
    }

    /// <summary>Home's row for it: "EuroLeague: 8-6, 11th of 20, outside the play-in places."</summary>
    public string? ContinentalNews() => MyContinental() is not { } c ? null
        : $"{c.Name}: {c.Wins}-{c.Losses}, {Ordinal(c.Place)}{(c.Group.Length > 0 ? $" in {c.Group}" : $" of {c.Of}")}, {c.Means}.";
}
