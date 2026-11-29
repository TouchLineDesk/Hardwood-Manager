using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 247, H61's last part (#932): "US leagues carry reputation, even the lowest tier. An ageing player in America prefers
/// the US lower tiers to going abroad, though going abroad still happens." Kyrie Irving (35) had signed in Lithuania for
/// $0.73M, tier 3's wage. Now an American aged 30+ asks a club abroad 1.25 × what the best US tier he's good enough for pays
/// him, unless he's one of the ~30% each summer who go abroad anyway.
/// </summary>
public class Run247HomeReputationTests
{
    private readonly ITestOutputHelper _out;
    public Run247HomeReputationTests(ITestOutputHelper o) => _out = o;

    private static readonly DateOnly On = new(2027, 7, 1);

    private static Player Make(int id, int ca, int age, string nat = "USA") =>
        new() { Id = id, FirstName = "A", LastName = $"B{id}", CurrentAbility = ca, PotentialAbility = ca, Nationality = nat, BirthDate = On.AddYears(-age).AddDays(-30) };

    [Fact]
    public void About_seven_in_ten_ageing_Americans_prefer_home_by_a_stable_draw()
    {
        int home = Enumerable.Range(1, 2000).Count(i => ContractMarket.PrefersHome(Make(i, 120, 31), On));
        _out.WriteLine($"{home} of 2000 prefer home");
        Assert.InRange(home, 1300, 1500);
        Assert.Equal(ContractMarket.PrefersHome(Make(77, 120, 31), On), ContractMarket.PrefersHome(Make(77, 120, 31), On));
        // The draw is per summer: over five summers most players have at least one summer abroad open to them.
        int everAbroad = Enumerable.Range(1, 500).Count(i => Enumerable.Range(0, 5).Any(y => !ContractMarket.PrefersHome(Make(i, 120, 33), On.AddYears(y))));
        Assert.True(everAbroad > 350, $"{everAbroad} of 500");
        Assert.DoesNotContain(Enumerable.Range(1, 300), i => ContractMarket.PrefersHome(Make(i, 120, 29), On));        // under 30
        Assert.DoesNotContain(Enumerable.Range(1, 300), i => ContractMarket.PrefersHome(Make(i, 120, 33, "Lithuania"), On)); // not American
    }

    [Fact]
    public void In_a_Lithuanian_career_an_ageing_American_asks_more_than_the_G_League_would_pay_him()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var teamId = world[WorldLeagues.Lithuania].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(31, teamId, null);
        var g = s.World[UsaPyramid.Tier2];
        double gLevel = s.World.Levels[UsaPyramid.Tier2];
        double top = s.World.Options(s.League.Teams[0].Roster[0])[0].Level;
        // An American just below the top league's bar (not a top-league free agent, so the run-226 floor isn't what binds).
        var pool = s.League.Teams.SelectMany(t => t.Roster)
            .Where(p => p.Nationality == "USA" && p.Age(s.Today) >= 30 && p.CurrentAbility >= gLevel + 5 && p.CurrentAbility < top + 10)
            .OrderByDescending(p => p.CurrentAbility).ToList();
        var player = pool.First(p => ContractMarket.PrefersHome(p, s.Today));
        var away = pool.FirstOrDefault(p => !ContractMarket.PrefersHome(p, s.Today));
        foreach (var p in new[] { player, away })
        {
            if (p == null) continue;
            s.League.Teams.First(t => t.Roster.Contains(p)).Roster.Remove(p);
            p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
        }
        long gWage = GameWorld.Salary(player, g.Profile, s.Today);
        long floor = s.MyAskingFloor(player);
        _out.WriteLine($"{player.Name} CA {player.CurrentAbility}, {player.Age(s.Today)}: G League wage {Budgets.Money(gWage)}, LKL wage "
            + $"{Budgets.Money(GameWorld.Salary(player, s.HumanLeague!.Profile, s.Today))}, floor {Budgets.Money(floor)} (usual {Budgets.Money(s.World.AskingFloor(player, s.Today))}); {s.AskingFloorNote(player)}");
        Assert.True(floor >= gWage * 1.2, $"{Budgets.Money(floor)} against the G League's {Budgets.Money(gWage)}");
        Assert.True(s.World.PricedOut(player, s.HumanLeague!, s.Today), "the LKL's scale doesn't take him away from home");
        Assert.False(s.World.PricedOut(player, g, s.Today), "he'd sign in the G League");
        // Renewing with a club abroad he already plays for, he asks only the usual floor (review): he chose to be there.
        Assert.False(s.World.PricedOut(player, s.HumanLeague!, s.Today, renewal: true));
        Assert.Contains("at home in the USA", s.AskingFloorNote(player));
        Assert.True(s.DemandOf(player).Wage >= floor);
        if (away != null)
        {
            _out.WriteLine($"{away.Name} goes abroad this summer: floor {Budgets.Money(s.MyAskingFloor(away))}");
            Assert.Equal(0, s.World.HomeFloor(away, s.Today));
        }
        // Your own American renews on the usual floor: he chose to be there.
        var mine = s.HumanTeam.Roster.FirstOrDefault(p => p.Nationality == "USA" && p.Age(s.Today) >= 30 && ContractMarket.PrefersHome(p, s.Today));
        if (mine != null) Assert.Equal(s.World.AskingFloor(mine, s.Today), s.MyAskingFloor(mine));
    }

    [Fact]
    public void In_a_US_lower_tier_career_there_is_no_home_floor()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var teamId = world[UsaPyramid.Tier3].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(31, teamId, null);
        var player = s.League.Teams.SelectMany(t => t.Roster).First(p => p.Nationality == "USA" && p.Age(s.Today) >= 30 && ContractMarket.PrefersHome(p, s.Today));
        s.League.Teams.First(t => t.Roster.Contains(player)).Roster.Remove(player);
        player.TeamId = null; player.Contract = null; s.League.FreeAgents.Add(player);
        Assert.Equal(0, s.MyHomeFloor(player));
        Assert.Equal(s.World.AskingFloor(player, s.Today), s.MyAskingFloor(player));
    }

    [Fact]
    public void Over_two_summers_ageing_Americans_mostly_stay_in_the_US_pyramid()
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var sim = new GameSimulator();
        int abroad = 0, home = 0, belowHomeFloor = 0;
        for (int y = 2027; y <= 2028; y++)
        {
            world.SignedAbroad.Clear();
            world.Rollover(y, sim);
            var on = new DateOnly(y, 8, 15);
            foreach (var (p, club) in world.SignedAbroad.Where(x => x.player.Nationality == "USA" && x.player.Age(on) >= 30))
            {
                var comp = world.HomeOf(club);
                if (UsaPyramid.IsPyramid(comp.Key)) home++;
                else
                {
                    abroad++;
                    if (p.Contract!.Salary < world.HomeFloor(p, on)) belowHomeFloor++;
                }
            }
        }
        _out.WriteLine($"Americans 30+ signed from the pool over two summers: {home} in the US pyramid, {abroad} abroad ({belowHomeFloor} below their home floor)");
        Assert.Equal(0, belowHomeFloor);
        Assert.True(home > abroad, $"{home} at home, {abroad} abroad");
    }
}
