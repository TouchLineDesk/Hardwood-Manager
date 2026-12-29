using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>K110 B (run 581): young players improve month by month during the season (<see cref="MonthlyGrowth"/>).</summary>
public sealed partial class GameSession
{
    /// <summary>The first of the month, November to June: a month's growth for every club in the world. It draws from no shared stream.</summary>
    private void GrowthDay()
    {
        if (Phase == SessionPhase.Offseason || !MonthlyGrowth.FallsOn(Today)) return;
        MonthlyGrowth.TopLeague(League, Stats, Today, Seed);
        World.GrowMonth(Today, Seed);
    }

    /// <summary>The July 1 a player's growth is heading for. In the summer this year's is already paid, so it is the next one.</summary>
    public DateOnly GrowthSummer => InCollege ? College.CollegeWorld.NextSummer(Today) : new(League.Season + (Phase == SessionPhase.Offseason ? 2 : 1), 7, 1);

    /// <summary>What he has gained since the season began (0 in the summer and for a man who isn't growing).</summary>
    public static int GrownThisSeason(Player p) => p.Growth?.Grown ?? 0;
}
