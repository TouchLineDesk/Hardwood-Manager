using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>K54 (run 501): the first playoff morning tells your series as a story of its own, not one line under
/// "Regular season complete": who, the format, who has home court, Game 1's date and how this season's meetings went.</summary>
public sealed partial class GameSession
{
    /// <summary>"Western Conference First Round: you v Houston Rockets", posted the day the regular season ends, for an NBA club
    /// whose series is drawn (the third-place tournament included). Nothing when your season is over.</summary>
    internal void PostPlayoffEve()
    {
        if (Postseason == null || HumanSeries is not { Complete: false } hs) return;
        var opp = hs.Higher == HumanTeam ? hs.Lower : hs.Higher;
        Post(PlayoffEveTitle(hs, opp), PlayoffEveBody(hs, opp), "League");
    }

    internal static string PlayoffEveTitle(Series hs, Team opp) =>
        Postseason.IsThirdPlace(hs.Round) || IsPlayIn(hs.Round) ? $"{hs.Round}: you play the {opp.FullName}" : $"The playoffs begin: the {opp.FullName} in the {hs.Round}";

    /// <summary>Review (run 501): a play-in game, where "win or go home" isn't true for the 7/8 game.</summary>
    internal static bool IsPlayIn(string round) => round.Contains("Play-In", StringComparison.Ordinal);

    /// <summary>A one-game round's words: the 7/8 play-in's loser gets one more chance.</summary>
    public static string OneGameWords(string round) =>
        round.EndsWith("7/8", StringComparison.Ordinal) ? "win and you're the 7th seed; lose and you get one more chance" : "win or go home";

    internal string PlayoffEveBody(Series hs, Team opp)
    {
        bool ours = hs.Higher == HumanTeam;
        int games = hs.WinsNeeded * 2 - 1;
        string format = hs.WinsNeeded == 1 ? $"One game: {OneGameWords(hs.Round)}." : $"Best of {games}: first to {hs.WinsNeeded} wins.";
        string venues = hs.WinsNeeded switch { 1 => "", 2 => "Games 1 and 3", _ => "Games 1, 2, 5 and 7" };
        string court = hs.WinsNeeded == 1
            ? (ours ? "It's at your place." : "It's at their place.")   // run 503: was "at the Denver Nuggets's" (review: not the City, "Golden State")
            : ours ? $"You have home court: {venues} at your place." : $"They have home court: {venues} at theirs.";
        var mine = Standings[HumanTeam]; var theirs = Standings[opp];
        var met = HumanResults.Where(x => x.result.Home.Team == opp || x.result.Away.Team == opp).ToList();
        int won = met.Count(x => x.result.Winner.Team == HumanTeam);
        string meetings = met.Count == 0 ? "You didn't meet them in the regular season."
            : won * 2 == met.Count ? $"The regular season's meetings were split {won}-{met.Count - won}."
            : won * 2 > met.Count ? $"You won the regular season's meetings {won}-{met.Count - won}." : $"They won the regular season's meetings {met.Count - won}-{won}.";
        string when = hs.NextOn is { } d ? $" {(hs.WinsNeeded == 1 ? "Tip-off" : "Game 1")}: {d:ddd, MMM d}." : "";
        return $"You finished {mine.Wins}-{mine.Losses}; the {opp.FullName} went {theirs.Wins}-{theirs.Losses}. {format} {court}{when}\n\n{meetings}"
            + "\n\nThe bracket is on the Leagues page, under Playoffs & history.";
    }
}
