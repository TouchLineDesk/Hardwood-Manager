using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.World;

/// <summary>
/// H522 (D85 A): made-up players outside the NBA get a spread of potentials, not one number. The old hard cap put 233-264 of
/// about 610 under-22s abroad at exactly 124, so an 18-year-old at 122 / 124 had nowhere to grow.
/// </summary>
public class OutsidePotentialTests
{
    [Fact]
    public void The_soft_top_follows_his_headroom_and_never_reaches_the_top()
    {
        int top = GameWorld.OutsidePotentialTop;
        Assert.Equal(100, GameWorld.OutsidePotential(100, 0, null));      // no headroom, no growth
        Assert.Equal(top + 3, GameWorld.OutsidePotential(top + 3, 20, null)); // never below his ability
        int last = 0;
        for (int h = 1; h <= 90; h++)
        {
            int pa = GameWorld.OutsidePotential(100, h, null);
            Assert.InRange(pa, 100, top - 1);
            Assert.True(pa >= last, $"headroom {h}: {pa} < {last}");
            last = pa;
        }
        // A typical 19-year-old abroad (CA 100, headroom 45) ends up well below the top league's line, and more headroom is
        // always worth something until the line (run 338: prime players of top-league calibre play in the top league).
        Assert.InRange(GameWorld.OutsidePotential(100, 45, null), 115, 122);
        Assert.Equal(ContractMarket.PrimeLine, top);
        Assert.True(GameWorld.OutsidePotential(110, 30, null) < GameWorld.OutsidePotential(110, 60, null));
        // Review (run 411): a compression only: never more headroom than the generator drew, however far below the line.
        for (int ca = 40; ca <= 124; ca += 7)
            for (int h = 0; h <= 80; h += 3)
                Assert.True(GameWorld.OutsidePotential(ca, h, null) <= ca + h, $"CA {ca}, headroom {h}");
        Assert.Equal(88, GameWorld.OutsidePotential(60, 28, null));
        // H123: a weak league's reach still binds (a ceiling of 110: reach 110 + 8 + 4).
        Assert.True(GameWorld.OutsidePotential(110, 80, 110) <= 110 + GameWorld.PotentialReach + 4);
    }

    [Theory]
    [InlineData(9UL)]
    [InlineData(31UL)]
    public void Young_players_abroad_have_spread_potentials(ulong seed)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026);
        var day = new DateOnly(2026, 10, 1);
        var young = world.Competitions.SelectMany(c => c.Clubs).SelectMany(t => t.Roster).DistinctBy(p => p.Id)
            .Where(p => !RealNames.IsReal(p.FirstName, p.LastName) && p.Age(day) < 22).ToList();
        Assert.True(young.Count > 400, $"{young.Count} young players");
        var biggest = young.GroupBy(p => p.PotentialAbility).MaxBy(g => g.Count())!;
        // Before: 235-264 of about 620 (about 40%) at exactly 124.
        Assert.True(biggest.Count() < young.Count * 0.09, $"{biggest.Count()} of {young.Count} at potential {biggest.Key}");
        Assert.True(young.Select(p => p.PotentialAbility).Where(pa => pa >= 116).Distinct().Count() >= 8);
        Assert.All(young, p => Assert.InRange(p.PotentialAbility, p.CurrentAbility, ContractMarket.PrimeLine - 1));
        // Most of the mean headroom is kept (about 31 before, 28-29 after: the loss is near the line).
        Assert.InRange(young.Average(p => p.PotentialAbility - p.CurrentAbility), 26, 35);
        // Ability abroad stays below the top league's line (run 338).
        Assert.All(young, p => Assert.True(p.CurrentAbility < ContractMarket.PrimeLine));
    }
}
