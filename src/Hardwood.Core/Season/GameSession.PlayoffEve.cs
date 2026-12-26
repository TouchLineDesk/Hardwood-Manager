using Hardwood.Core.Model;
using Hardwood.Core.World;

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

    // ---- H845 (run 552): every other league's playoffs

    /// <summary>Your own league's series now on, outside the NBA (its play-in and third-place tournament included, a promotion playoff
    /// not: that has its own story); null in the NBA, in college, and when you have none.</summary>
    public SeriesState? MyLeagueSeries => !Employed || InNabl || InCollege || HumanLeague is not { } c ? null
        : c.Season.Series.LastOrDefault(x => !x.Complete && (x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id) && !UsaPyramid.IsPromotion(x.Round));

    /// <summary>How far the club has got in its league's playoffs, once it is in them (the play-in and the third-place tournament aren't
    /// the playoffs); null before that, when it missed them, in college, for a man hired after the season, and in a league without any.</summary>
    public Jobs.SeasonGoal? PlayoffsReached
    {
        get
        {
            if (!Employed || InCollege || HiredAfterSeason()) return null;
            if (InNabl)
                return Postseason != null && HumanSeries != null && Jobs.Board.Achieved(HumanTeam, Postseason) is >= Jobs.SeasonGoal.Playoffs and var got ? got : null;
            if (HumanLeague is not { } c || c.Profile.Playoffs.Length == 0
                || !c.Season.Series.Any(x => (x.HighId == HumanTeam.Id || x.LowId == HumanTeam.Id) && x.RoundIndex >= 0
                    && !UsaPyramid.IsPromotion(x.Round) && !Postseason.IsThirdPlace(x.Round))) return null;
            return Jobs.Board.Achieved(HumanTeam.Id, c.Season, c.Profile) is >= Jobs.SeasonGoal.Playoffs and var far ? far : null;
        }
    }

    /// <summary>The playoffs you are in already meet the season's goal, whatever the wins say (the owner's review will: <see cref="Jobs.Board.Judge"/>).
    /// Not "stay up" or "go straight up", which the playoffs don't decide.</summary>
    public bool PlayoffsMeetGoal => PlayoffsReached is { } got && Job.Current is { Survive: false, PromotionGoal: false } e && got >= e.Goal && RelegatedTo() is null;

    /// <summary>The first morning of your league's playoffs outside the NBA: who, the format, home court and Game 1's date. Once a season.</summary>
    private void LeaguePlayoffEve()
    {
        if (MyLeagueSeries is not { HighWins: 0, LowWins: 0 } x || HumanLeague is not { } c || Postseason.IsThirdPlace(x.Round)) return;
        int us = HumanTeam.Id;
        // Only your first series: the later rounds are told by the series you win.
        if (c.Season.Series.Any(o => o.Id < x.Id && (o.HighId == us || o.LowId == us) && !UsaPyramid.IsPromotion(o.Round))) return;
        if (c.Season.Fixtures.FirstOrDefault(f => f.SeriesId == x.Id) is not { Played: false } g || World.FixtureTeam(x.HighId == us ? x.LowId : x.HighId) is not { } opp) return;
        string title = LeagueEveTitle(c.Profile.Name, x.Round, opp);
        if (Inbox.Any(m => m.Title == title && m.Date >= Today.AddDays(-60))) return;   // a series can wait days for its first game
        var table = c.Season.Table();
        string Rec(int id) => table.FirstOrDefault(r => r.TeamId == id) is { } r ? $"{r.Wins}-{r.Losses}" : "0-0";
        string format = x.BestOf == 1 ? "One game." : $"Best of {x.BestOf}: first to {x.WinsNeeded} wins.";
        string court = x.BestOf == 1 ? (x.HighId == us ? "It's at your place." : "It's at their place.") : x.HighId == us ? "You have home court." : "They have home court.";
        var met = c.Season.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == us && f.AwayId == opp.Id || f.HomeId == opp.Id && f.AwayId == us)).ToList();
        int won = met.Count(f => f.WinnerId == us), lost = met.Count - won;
        string meetings = met.Count == 0 ? "You didn't meet them in the regular season."
            : won == lost ? $"The regular season's meetings were split {won}-{lost}."
            : won > lost ? $"You won the regular season's meetings {won}-{lost}." : $"They won the regular season's meetings {lost}-{won}.";
        Post(title, $"You finished {Rec(us)}; {opp.TheFullName} went {Rec(opp.Id)}. {format} {court} {(x.BestOf == 1 ? "Tip-off" : "Game 1")}: {g.Date:ddd, MMM d}.\n\n{meetings}"
            + "\n\nThe bracket is on the Leagues page, under Playoffs & history.", "League");
    }

    internal static string LeagueEveTitle(string league, string round, Team opp) =>
        IsPlayIn(round) ? $"{league} · {round}: you play {opp.TheFullName}" : $"The playoffs begin: {opp.TheFullName} in the {league}'s {round}";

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
