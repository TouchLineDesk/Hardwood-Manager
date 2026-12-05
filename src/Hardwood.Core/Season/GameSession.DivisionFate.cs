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
        string here = c.Profile.Name;
        string? Name(string key) => World.Competitions.FirstOrDefault(x => x.Key == key)?.Profile.Name;
        string above = c.Key switch { UsaPyramid.Tier2 => "the " + Hardwood.Core.Names.Brand.Top, UsaPyramid.Tier3 => Name(UsaPyramid.Tier2), UsaPyramid.Tier4 => Name(UsaPyramid.Tier3), _ => Name(UsaPyramid.Tier4) } ?? "the tier above";
        string below = c.Key switch { UsaPyramid.Tier2 => Name(UsaPyramid.Tier3), UsaPyramid.Tier3 => Name(UsaPyramid.Tier4), _ => Name(UsaPyramid.Tier5) } ?? "the tier below";
        bool playoff = c.Key == UsaPyramid.Tier2 && TopLeagueDropsToTier2();
        switch (fate)
        {
            case UsaPyramid.Fate.Up when playoff:
                return ("Division won: the promotion playoff is next",
                    $"{record}: {HumanTeam.FullName} win the {div} division. Next: a best-of-three promotion playoff against the {Hardwood.Core.Names.Brand.Top} club that finishes last in the {div} division; the winner plays in the {Hardwood.Core.Names.Brand.Top} next season.");
            case UsaPyramid.Fate.Up:
                return ($"Promoted: up to {above}",
                    $"{record}: {HumanTeam.FullName} win the {div} division and go up to {above} at the end of the summer.");
            case UsaPyramid.Fate.Down:
                return ($"Relegated: down to {below}",
                    $"{record}: last in the {div} division, so {HumanTeam.FullName} go down to {below} at the end of the summer. The relegation clauses cut the contracts to the new league's scale. The season review follows when the season ends.");
            default:
                bool safe = c.Key != UsaPyramid.Tier5;
                return ($"Season settled: staying in {here}",
                    $"{record}: first place in the {div} division is out of reach{(safe ? ", and the club is clear of last" : "")}. {HumanTeam.FullName} stay in {here} next season.");
        }
    }

    /// <summary>Run 339: the top league sends its last clubs to tier 2 through the promotion playoff (the world has a tier 2).</summary>
    private bool TopLeagueDropsToTier2() => UsaPyramid.PlaysPromotion(World, League);
}
