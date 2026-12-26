using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>Run 369: what the owner (or the AD) will ask of a new coach at <paramref name="team"/> in a fresh world: the start screen's
    /// preview. The same rule a new career reads; the world is given its owners first, as a new career does.</summary>
    public static (Expectations Goal, string Text) FirstGoal(League league, GameWorld world, Team team)
    {
        bool top = league.Teams.Contains(team);
        var comp = top ? null : world.LeagueOf(team);
        var ctx = top ? LeagueContext.Nabl(league) : comp != null ? LeagueContext.Of(comp) : LeagueContext.College(world.College!, team);
        var e = Board.NextExpectations(ctx, team, league.Season, null, top ? "nabl" : comp?.Key ?? "college", top ? 1 : comp != null ? UsaPyramid.Level(comp.Key) : 0, 0,
            top && UsaPyramid.PlaysPromotion(world, league), world.Competitions.Any(c => c.Key == UsaPyramid.Tier2),
            tier2Playoff: UsaPyramid.PlaysPromotion(world, league));
        return (e, Board.GoalText(e, ctx));
    }
}
