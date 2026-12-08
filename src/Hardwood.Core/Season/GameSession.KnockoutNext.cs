using Hardwood.Core.College;
using Hardwood.Core.Engine;

namespace Hardwood.Core.Season;

/// <summary>What follows a knockout game whose next one isn't drawn yet: a tile's two lines and a sentence for the desk.</summary>
public sealed record KnockoutStep(string Short, string Detail, string Line);

public sealed partial class GameSession
{
    /// <summary>
    /// H478 (run 371): after a playoff or tournament game the schedule is empty until the day ends (or the round does), and the box
    /// score said "No game drawn" with Game 2 to come. Works before the result is recorded (the postgame desk) and after it (the
    /// box score). Null when the game wasn't a knockout game of yours, in the NBA's postseason or in college.
    /// </summary>
    public KnockoutStep? KnockoutNext(GameResult r)
    {
        var us = HumanTeam;
        if (r.Home.Team != us && r.Away.Team != us) return null;
        var them = r.Home.Team == us ? r.Away.Team : r.Home.Team;
        bool won = r.Winner.Team == us;
        if (InCollege && World.College is { } cw)
        {
            // The teams can have met before this season: the game itself, by its score once it's recorded, else the one being played.
            var g = cw.GamesOf(us.Id).LastOrDefault(x => (x.HomeId == them.Id || x.AwayId == them.Id)
                && (x.Played ? (x.HomeId == us.Id ? x.HomePts : x.AwayPts) == (r.Home.Team == us ? r.Home : r.Away).Points && (x.HomeId == us.Id ? x.AwayPts : x.HomePts) == (r.Home.Team == us ? r.Away : r.Home).Points
                    : x.Date <= Today));
            if (g == null || CollegeWorld.IsRegularSeason(g)) return null;
            if (g.Event == CollegeWorld.Madness)
            {
                if (!won) return new("Season over", $"Out in the {CollegeWorld.RoundName(g.Round)}", $"Their March ends in the {CollegeWorld.RoundName(g.Round)}.");
                if (g.Round >= 6) return new("Champions", "National champions", "They are the national champions.");
                string round = CollegeWorld.RoundName(g.Round + 1);
                string when = cw.Season.RoundDates.TryGetValue(CollegeWorld.Madness, out var d) && g.Round + 1 < d.Count ? $"From {d[g.Round + 1]:ddd MMM d}" : "Opponent to come";
                return new(round, when, $"Next up: the {round}.");
            }
            bool final = cw.Season.Games.Count(x => x.Event == g.Event && x.Round == g.Round) == 1;
            if (g.Event == CollegeWorld.Nit)
                return !won ? new("Season over", "Out of the NIT", "That ends their season.")
                    : final ? new("Champions", "NIT champions", "They are the NIT champions.") : new("NIT, next round", "Opponent to come", "They move on in the NIT.");
            // Review: the conference finals are played on Selection Sunday, so the field can already be out.
            if ((final || !won) && cw.Season.Selected)
            {
                string champs = won ? "They are the conference tournament champions. " : "";
                return cw.SeedOf(us.Id) is > 0 and var seed ? new("Round of 64", $"March Madness · {seed} seed", $"{champs}March Madness is next, as a {seed} seed.")
                    : cw.InNit(us.Id) ? new("NIT", "Opponent to come", $"{champs}The NIT is next.") : new("Season over", "Not in the field", $"{champs}That ends their season.");
            }
            return won && !final ? new("Next round", "Conference tournament", "They move on in the conference tournament.")
                : new("Selection Sunday", won ? "Conference champions" : "The bracket is next", won ? "They are the conference tournament champions. Selection Sunday is next." : "Now they wait for Selection Sunday.");
        }
        // Review: by both clubs, not `HumanSeries` (the next round's may already be made), and the Finals' last game starts the summer.
        if (!InNabl) return null;
        // A series of yours that's waiting to start: the next round's, or the first round after the last day of the season.
        KnockoutStep? Waiting(Series? after)
        {
            if (Phase != SessionPhase.Postseason || HumanSeries is not { Complete: false, Games.Count: 0 } on || on == after) return null;
            var opp = on.Higher == us ? on.Lower : on.Higher;
            string at = on.HigherHosts(1) == (on.Higher == us) ? "vs" : "at";
            return new($"{(on.WinsNeeded > 1 ? "Game 1 " : "")}{at} {opp.Abbreviation}", on.Round, $"Next up: {opp.FullName} in the {on.Round}.");
        }
        if (PlayoffSeries.LastOrDefault(x => x.Higher == us && x.Lower == them || x.Higher == them && x.Lower == us) is not { } se) return Waiting(null);
        bool counted = se.Games.Any(x => ReferenceEquals(x, r) || r.Date != null && x.Date == r.Date);
        // Review: only the game being played may be added to the series. Game 82 against your first-round opponent isn't Game 1.
        if (!counted && _liveSeries != se) return Waiting(null);
        int mine = (se.Higher == us ? se.HigherWins : se.LowerWins) + (!counted && won ? 1 : 0), theirs = (se.Higher == us ? se.LowerWins : se.HigherWins) + (!counted && !won ? 1 : 0);
        if ((mine >= se.WinsNeeded || theirs >= se.WinsNeeded) && Waiting(se) is { } next) return next;
        if (mine >= se.WinsNeeded)
            return se.Round == "Finals" ? new("Champions", $"Won the Finals {mine}-{theirs}", "They are the champions.")
                : se.Round == Season.Postseason.ThirdFinal ? new("Winners", Season.Postseason.ThirdPlaceName, "They win the third-place tournament.")
                : new("Next round", $"Beat {them.Abbreviation} {mine}-{theirs}", "They are through to the next round.");
        if (theirs >= se.WinsNeeded)
            return se.Round.Contains("Play-In 7/8") ? new("Play-in", "One more game for the 8th seed", "They have one more chance at the 8th seed.")
                : new("Season over", $"Lost to {them.Abbreviation} {mine}-{theirs}", "That ends their season.");
        int n = mine + theirs + 1;
        bool home = se.HigherHosts(n) == (se.Higher == us);
        string score = mine == theirs ? $"Series level {mine}-{theirs}" : mine > theirs ? $"Lead the series {mine}-{theirs}" : $"Trail the series {mine}-{theirs}";
        return new($"Game {n} {(home ? "vs" : "at")} {them.Abbreviation}", score, $"Next up: Game {n} {(home ? "at home" : $"at {them.FullName}")}.");
    }
}
