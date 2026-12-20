using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>Run 493 (L9): one season of your club on its way through the US tiers. <paramref name="Tier"/> 1 is the top league;
/// <paramref name="Now"/> is the season being played (its record so far).</summary>
public sealed record ClimbStep(int Season, string League, int Tier, int Wins, int Losses, string Result, bool Now);

/// <summary>Run 493: a player on your roster today who was with you at this club in a lower tier.</summary>
public sealed record ClimbMan(Player Player, int Since, string League, int Tier);

/// <summary>Run 493: your club's climb under you.</summary>
public sealed record Climb(Team Club, List<ClimbStep> Steps, List<ClimbMan> CameUp)
{
    /// <summary>Where the climb began (the lowest tier first coached) and where the club is now.</summary>
    public int FromTier => Steps.Count == 0 ? 0 : Steps[0].Tier;
    public int NowTier => Steps.Count == 0 ? 0 : Steps[^1].Tier;
    /// <summary>"Tier 5 to tier 3 in three seasons", "Tier 4 for two seasons", "Down from tier 3 to tier 4".</summary>
    public string Headline
    {
        get
        {
            if (Steps.Count == 0) return "";
            int seasons = Steps.Count;
            string[] words = { "", "one season", "two seasons", "three seasons", "four seasons", "five seasons", "six seasons", "seven seasons", "eight seasons", "nine seasons", "ten seasons" };
            string n = seasons < words.Length ? words[seasons] : $"{seasons} seasons";
            string Name(int t) => t == 1 ? $"the {Hardwood.Core.Names.Brand.TopShort}" : $"tier {t}";
            if (NowTier < FromTier) return $"Up from {Name(FromTier)} to {Name(NowTier)} in {n}";
            if (NowTier > FromTier) return $"Down from {Name(FromTier)} to {Name(NowTier)} in {n}";
            return $"{char.ToUpperInvariant(Name(NowTier)[0])}{Name(NowTier)[1..]} for {n}";
        }
    }
}

public sealed partial class GameSession
{
    /// <summary>A league's tier in the US pyramid by its name (as your season log keeps it): 1 for the top league, 2–5 for
    /// the four tiers below it, 0 for anything else (college, abroad, an older career's regional leagues).</summary>
    public int UsTierOf(string leagueName)
    {
        if (leagueName == League.Name) return 1;
        var c = World.Competitions.FirstOrDefault(x => x.Profile.Name == leagueName && UsaPyramid.IsNational(x.Key));
        return c == null ? 0 : Array.IndexOf(UsaPyramid.LowerTiers, c.Key) + 2;
    }

    /// <summary>A tier's short name now ("NBA", "G League", "PBL").</summary>
    public string UsTierShort(int tier) => tier == 1 ? Hardwood.Core.Names.Brand.TopShort
        : tier is >= 2 and <= 5 && World.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.LowerTiers[tier - 2]) is { } c ? c.Profile.Short : "";

    /// <summary>Your US club's seasons under you, tier by tier, and the men on today's roster who were with you lower down.
    /// Null out of work, in college or abroad. Read-only: built from your season log (and this season's record).</summary>
    public Climb? TheClimb()
    {
        if (!Employed || InCollege) return null;
        var club = HumanTeam;
        int tierNow = InNabl ? 1 : HumanLeague is { } hl && UsaPyramid.IsNational(hl.Key) ? Array.IndexOf(UsaPyramid.LowerTiers, hl.Key) + 2 : 0;
        if (tierNow == 0) return null;
        var logs = Coach.SeasonLog.Where(x => !x.College && x.TeamId == club.Id).OrderBy(x => x.Season).ToList();
        var steps = logs.Select(x => new ClimbStep(x.Season, x.League, UsTierOf(x.League), x.Wins, x.Losses, x.Result, false))
            .Where(x => x.Tier > 0).ToList();
        // The season being played (not yet in the log): the tier the club is in now.
        if (!logs.Any(x => x.Season >= League.Season))
        {
            var rec = MyRecord;
            steps.Add(new ClimbStep(League.Season, HumanLeagueName, tierNow, rec.Wins, rec.Losses, "", true));
        }
        // After the summer moves a promoted club, the season log's last season was played a tier lower: that's the climb.
        var cameUp = new List<ClimbMan>();
        foreach (var p in club.Roster.OrderBy(p => p.Id))
        {
            var first = logs.Where(x => x.Roster != null && x.Roster.Contains(p.Id)).Select(x => (x, tier: UsTierOf(x.League)))
                .Where(x => x.tier > tierNow).OrderBy(x => x.x.Season).FirstOrDefault();
            if (first.x != null) cameUp.Add(new ClimbMan(p, first.x.Season, first.x.League, first.tier));
        }
        return new Climb(club, steps, cameUp.OrderBy(m => m.Since).ThenByDescending(m => m.Player.CurrentAbility).ThenBy(m => m.Player.Id).ToList());
    }
}
