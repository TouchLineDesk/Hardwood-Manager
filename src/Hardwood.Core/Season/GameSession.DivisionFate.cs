using Hardwood.Core.World;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>
    /// Run 339 (H405, danny-world-rules-dec5 #7): the day your lower-tier club's fate in its division is settled (up, down, or
    /// staying put), one Board message says so. Yonkers (tier 4) played its last game on Mar 13 and heard it was relegated only at
    /// the season review on May 10. Stateless: it fires on the day the fate turns from open to settled, counting the division's
    /// games by their dates (<see cref="UsaPyramid.DivisionFate"/>), so a cleared inbox doesn't bring it back. A coach hired on or
    /// after the settle day isn't told (the season review tells him); a tie's tiebreak is told at the review.
    /// </summary>
    private void DivisionFateDay()
    {
        if (!Employed || InCollege || InNabl || HumanLeague is not { } c || !UsaPyramid.IsNational(c.Key)) return;
        var now = UsaPyramid.DivisionFate(c, HumanTeam, Today);
        if (now == UsaPyramid.Fate.Open || UsaPyramid.DivisionFate(c, HumanTeam, Today.AddDays(-1)) != UsaPyramid.Fate.Open) return;
        if (DivisionFateMessage(c, now) is { } m) Post(m.Title, m.Body, "Board");
    }

    /// <summary>Run 339 (H405): the settled-fate message's words (title and body), or null when the fate is still open.</summary>
    internal (string Title, string Body)? DivisionFateMessage(WorldCompetition c, UsaPyramid.Fate fate)
    {
        if (fate == UsaPyramid.Fate.Open) return null;
        // The record as of today (the same games DivisionFate counts).
        int id = HumanTeam.Id, wins = 0, losses = 0, left = 0;
        foreach (var f in c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == id || f.AwayId == id)))
        {
            if (!(f.Played && f.Date <= Today)) { left++; continue; }
            if (f.WinnerId == id) wins++; else losses++;
        }
        string div = UsaPyramid.DivisionOf(c.Key, c.Clubs, HumanTeam) is { Length: > 0 } d ? d.Split(" · ")[^1] : HumanTeam.Division;
        string record = $"{wins}-{losses}" + (left > 0 ? $" with {left} game{(left == 1 ? "" : "s")} left" : "");
        string here = The(c.Profile.Name)!;
        string above = TierNameAbove(c), below = TierNameBelow(c);
        bool playoff = c.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2();
        // Run 476 (L3): promotion night and the great escape. Yesterday's table says whether it went to the wire.
        var was = PromotionRace.Of(c, HumanTeam, Today.AddDays(-1));
        bool offBottom = PromotionRace.Of(c, HumanTeam, Today) is { Bottom: false }, offTop = PromotionRace.Of(c, HumanTeam, Today) is { First: false };
        string when = left == 0 ? "on the final night" : left <= 5 ? $"with {PromotionRace.Games(left)} to spare" : "";
        switch (fate)
        {
            case UsaPyramid.Fate.Up when playoff:
                return ("Division won: the promotion playoff is next",
                    $"{record}: {HumanTeam.FullName} win the {div} division. Next: a best-of-three promotion playoff against the {Hardwood.Core.Names.Brand.Top} club that finishes last in the {div} division; the winner plays in the {Hardwood.Core.Names.Brand.Top} next season.");
            case UsaPyramid.Fate.Up:
                return ($"{PromotedLead}{above}",
                    $"{record}: {HumanTeam.FullName} win the {div} division{(when.Length > 0 ? " " + when : "")} and go up to {above} at the end of the summer."
                    + (was is { First: false, Back: > 0 } w ? $"\n\nThey were {PromotionRace.Games(w.Back)} back the day before." : "")
                    + $"\n\nPromotion night: the players, the staff and the town celebrate. Next season it's {above}, and stronger opponents every night.");
            case UsaPyramid.Fate.Down:
                return ($"Relegated: down to {below}",
                    $"{record}: last in the {div} division, so {HumanTeam.FullName} go down to {below} at the end of the summer. The relegation clauses cut the contracts to the new league's scale. The season review follows when the season ends.");
            case UsaPyramid.Fate.Stays when offBottom && (was is { Bottom: true } || was is { DownAlive: true } && left == 0):
                return ($"The great escape: staying in {here}",
                    $"{record}: {HumanTeam.FullName} {(was is { Bottom: true } ? "climb off the bottom" : "stay clear of the bottom")} of the {div} division {(left == 0 ? "on the final night" : $"with {PromotionRace.Games(left)} left")}"
                    + (was is { Bottom: true } ? ", from last place the day before" : "") + $". They stay in {here} next season.");
            case UsaPyramid.Fate.Stays when offTop && was is { First: true } && left <= 5:
                return ($"Season settled: staying in {here}",
                    $"{record}: caught at the top of the {div} division {(left == 0 ? "on the final night" : $"with {PromotionRace.Games(left)} left")}. First place, and {(playoff ? "the promotion playoff" : "promotion")}, are out of reach now. {HumanTeam.FullName} stay in {here} next season.");
            default:
                bool safe = c.Key != UsaPyramid.Tier5;
                // H679 (run B6): nobody goes down from the lowest league, so "staying in" read as an escape.
                return (safe ? $"Season settled: staying in {here}" : "Season settled: no promotion this year",
                    $"{record}: first place in the {div} division is out of reach{(safe ? ", and the club is clear of last" : "")}. {HumanTeam.FullName} stay in {here} next season.");
        }
    }

    /// <summary>
    /// H653/H654 (run 486): the league your club is certain to go down to ("the Premier Basketball League"), from the day it is
    /// settled to the summer's moves; null while it can still stay up (or in college, out of work, or after the moves). The pyramid
    /// uses the division's settled fate (the same day as the "Relegated" message); the top league its lost promotion playoff, or
    /// last place once its regular season is over when there is no playoff.
    /// </summary>
    public string? RelegatedTo()
    {
        if (!Employed || InCollege || ShowsLastSeason) return null;
        if (!InNabl)
            return HumanLeague is { } c && UsaPyramid.IsNational(c.Key) && c.Key != UsaPyramid.Tier5
                && UsaPyramid.DivisionFate(c, HumanTeam, Today) == UsaPyramid.Fate.Down ? TierNameBelow(c) : null;
        if (!GoingDown()) return null;
        bool settled = UsaPyramid.PromotionSeriesOf(World, HumanTeam.Id) is { Complete: true }
            || !TopLeagueDropsToTier2() && Phase is SessionPhase.Postseason or SessionPhase.Offseason;
        return settled ? The(World.Competitions.FirstOrDefault(x => x.Key == UsaPyramid.Tier2)?.Profile.Name) ?? "the tier below" : null;
    }

    /// <summary>Run 339: the top league sends its last clubs to tier 2 through the promotion playoff (the world has a tier 2).</summary>
    private bool TopLeagueDropsToTier2() => UsaPyramid.PlaysPromotion(World, League);
}
