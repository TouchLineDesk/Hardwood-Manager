using Hardwood.Core.Jobs;

namespace Hardwood.Core.Season;

/// <summary>
/// K95 (run 546, critic #42): the cups a coach won are his. Brooklyn's coach beat the Lakers 108-107 for the National Cup and read
/// "Honours 0" on his Profile, a season review that never named the trophy and an Almanac without the cup's winner.
/// Told only: a cup moves no confidence, money, fans or reputation here (that is a balance choice for Danny).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The cup is won: kept in your book when you were the winner's coach that night.</summary>
    private void KeepCup(string cup, int winnerId, int loserId, string score)
    {
        if (Employed && !InCollege && winnerId == HumanTeam.Id)
            Coach.CupsWon.Add(new CoachCup(League.Season, cup, winnerId, HumanTeam.FullName, FindTeam(loserId)?.TheFullName ?? "", score));
    }

    /// <summary>Every NBA Cup and National Cup you won, oldest first. For the seasons before the book was kept (a career from
    /// before v0.533.0) the cups' own lists say which clubs won, and one counts when you had the club from before the final to the season's end.</summary>
    public List<CoachCup> CoachCups()
    {
        var list = new List<CoachCup>(Coach.CupsWon);
        var mine = CoachedSeasons(toTheEnd: true);
        void Older(string cup, int season, int winner, int loser, string score, DateOnly final)
        {
            if (Coach.CupsKeptFrom > 0 && season >= Coach.CupsKeptFrom) return;   // the book was kept: it says whose cups they were
            // By club and score, not by name: a name pack can rename the NBA Cup.
            if (!mine.Contains((winner, season)) || list.Any(c => c.Season == season && c.TeamId == winner && c.Score == score)) return;
            bool now = Employed && HumanTeam.Id == winner && Job.HiredSeason <= season;
            if (now ? Job.HiredOn >= final && Job.HiredSeason == season
                : Coach.History.Any(h => h.TeamId == winner && h.FromSeason == season && h.HiredWins + h.HiredLosses > 0)) return;
            list.Add(new CoachCup(season, cup, winner, FindTeam(winner)?.FullName ?? "your club", FindTeam(loser)?.TheFullName ?? "", score));
        }
        foreach (var w in League.Cup.Winners) Older(NbaCup.Name, w.Season, w.WinnerId, w.RunnerUpId, w.Score, NbaCup.KnockoutNights(w.Season).final);
        foreach (var w in League.NationalCup.Winners) Older(NationalCup.Name, w.Season, w.WinnerId, w.RunnerUpId, w.Score, NationalCup.Nominal(w.Season, NationalCup.Final));
        return list.OrderBy(c => c.Season).ToList();
    }

    /// <summary>The cups you won with today's club this season.</summary>
    public List<CoachCup> CupsThisSeason() => !Employed || HiredForNextSeason ? new()
        : CoachCups().Where(c => c.Season == League.Season && c.TeamId == HumanTeam.Id).ToList();

    /// <summary>The season review's line on them ("The National Cup is in the cabinet: …"), or "".</summary>
    private string CupReviewLine() => string.Concat(CupsThisSeason().Select(c => $"\nThe {Season.Postseason.InWords(c.Cup)} is in the cabinet: {c.Score}{(c.Beaten == "" ? "" : $" over {c.Beaten}")} in the final."));
}
