using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 265, H61 (seen 31×; hunt 41): stars for pennies. Run 226's top-league floor began at a cliff, 10 CA above the top
/// league's average player, and every case the hunt saw sat just under it: CJ McCollum (CA 119, top level 109.4) at Lietkabelis
/// for $0.71M, Anthony Davis (123 / 113) for $1.44M, Duncan Robinson (124 / 115) for $0.88M, Aaron Gordon (123 / 116) at
/// tier-4 Worcester for $0.37M. The floor now ramps with no step from the top league's bench players (5 under its average):
/// a free agent good enough for an NBA deal waits for its offers while its free agency is open.
/// </summary>
public class Run265StarsForPenniesTests
{
    private readonly ITestOutputHelper _out;
    public Run265StarsForPenniesTests(ITestOutputHelper o) => _out = o;

    private static readonly DateOnly On = new(2027, 7, 1);

    private static Player Make(int id, int ca, int age, string nat = "USA") =>
        new() { Id = id, FirstName = "A", LastName = $"B{id}", CurrentAbility = ca, PotentialAbility = ca, Nationality = nat, BirthDate = On.AddYears(-age).AddDays(-30) };

    [Fact]
    public void The_floor_ramps_from_the_top_leagues_bench_to_most_of_his_market()
    {
        const double top = 110;
        Assert.Equal(0, ContractMarket.TopLeagueShare(100, top));
        Assert.Equal(0, ContractMarket.TopLeagueShare(105, top));
        Assert.Equal(0.15, ContractMarket.TopLeagueShare(106, top), 6);   // no step at the ramp's foot (review)
        // Run 271 (H282): the ramp now reaches most of his market at the top league's average player, not 10 above it.
        Assert.Equal(0.6, ContractMarket.TopLeagueShare(109, top), 6);
        Assert.Equal(0.75, ContractMarket.TopLeagueShare(110, top), 6);
        Assert.Equal(0.75, ContractMarket.TopLeagueShare(115, top), 6);
        Assert.Equal(0.75, ContractMarket.TopLeagueShare(150, top), 6);   // run 226's star share, unchanged above the margin
        long prev = 0;
        for (int ca = 95; ca <= 135; ca++)
        {
            long f = ContractMarket.TopLeagueFloor(Make(ca, ca, 33), On, top);
            Assert.True(f >= prev, $"the floor never falls as ability rises (CA {ca})");
            Assert.True(f - prev <= 2_500_000, $"no step in the floor (CA {ca}: {Budgets.Money(prev)} to {Budgets.Money(f)})");   // run 271: a 5-CA ramp
            prev = f;
        }
        // The hunt's cases, at their own ability and the top league's level that summer.
        // Jrue Holiday and Luguentz Dort sat just under the level in the first try's re-check (tier 5 at $0.12M, the LKL at $0.82M).
        foreach (var (name, ca, age, level, paid) in new[] { ("McCollum", 119, 35, 109.4, 710_000L), ("Davis", 123, 35, 113.4, 1_440_000L),
                     ("Robinson", 124, 35, 115.4, 880_000L), ("Gordon", 123, 33, 116.4, 370_000L), ("Holiday", 113, 37, 113.4, 120_000L), ("Dort", 115, 30, 115.4, 820_000L) })
        {
            long floor = ContractMarket.TopLeagueFloor(Make(ca, ca, age), On, level);
            _out.WriteLine($"{name} CA {ca} at top level {level}: floor {Budgets.Money(floor)} (signed for {Budgets.Money(paid)})");
            Assert.True(floor >= 1_500_000, $"{name} asks NBA money while its free agency is open: {Budgets.Money(floor)}");
        }
    }

    [Fact]
    public void In_a_Lithuanian_career_an_NBA_calibre_free_agent_is_beyond_a_small_clubs_budget_until_the_NBA_market_closes()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var teamId = world[WorldLeagues.Lithuania].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;   // CriticBot `lithuania` 31: Lietkabelis
        var s = GameSession.NewGame(31, teamId, null);
        double top = s.World.Options(s.League.Teams[0].Roster[0])[0].Level;
        // A real American above the top league's average player, as McCollum (119 at 109.4) was.
        var player = s.League.Teams.SelectMany(t => t.Roster)
            .Where(p => p.Nationality == "USA" && p.CurrentAbility >= top && p.CurrentAbility < top + 10 && p.Age(s.Today) >= 33)
            .OrderByDescending(p => p.Age(s.Today)).ThenBy(p => p.Id).First();
        s.League.Teams.First(t => t.Roster.Contains(player)).Roster.Remove(player);
        player.TeamId = null; player.Contract = null; s.League.FreeAgents.Add(player);
        long usual = s.MyAskingFloor(player);

        int y = s.World.SummerEnded + 1;
        s.World.SummerStarted = y;
        Assert.True(s.World.TopMarketOpen);
        var ask = s.DemandOf(player);
        _out.WriteLine($"top level {top:0.0}: {player.Name} CA {player.CurrentAbility}, {player.Age(s.Today)}: usual floor {Budgets.Money(usual)}, " +
                       $"summer ask {Budgets.Money(ask.Wage)} of {s.HumanTeam.FullName} (budget {Budgets.Money(s.HumanTeam.Money.WageBudget)}); {s.AskingFloorNote(player)}");
        Assert.True(ask.Wage >= 1_500_000, $"no NBA-calibre player joins the LKL for its scale while the NBA's market is open: {Budgets.Money(ask.Wage)}");
        Assert.True(ask.Wage > usual * 2);
        Assert.Contains("waiting for its offers", s.AskingFloorNote(player));
        Assert.Contains("is good enough for", s.AskingFloorNote(player));
        Assert.Contains("waiting for its offers", s.CannotTalkWithRoom(player));   // run 271 (H282): he won't talk until it closes

        // One of its bench players (a few under its average) asks less, and the talks say he could still get a deal there.
        var bench = s.League.Teams.SelectMany(t => t.Roster)
            .Where(p => p.Nationality == "USA" && p.CurrentAbility >= top - 4 && p.CurrentAbility < top - 1 && p.Age(s.Today) < 30).OrderBy(p => p.Id).First();
        s.League.Teams.First(t => t.Roster.Contains(bench)).Roster.Remove(bench);
        bench.TeamId = null; bench.Contract = null; s.League.FreeAgents.Add(bench);
        _out.WriteLine($"bench: {bench.Name} CA {bench.CurrentAbility}: floor {Budgets.Money(s.MyAskingFloor(bench))}; {s.AskingFloorNote(bench)}");
        Assert.True(s.MyAskingFloor(bench) > s.World.AskingFloor(bench, s.Today));
        Assert.True(s.MyAskingFloor(bench) < ask.Wage);
        Assert.Contains("could still get a deal in the", s.AskingFloorNote(bench));

        // A fringe player below the top league's average still comes for the usual price.
        var fringe = s.League.Teams.SelectMany(t => t.Roster)
            .Where(p => p.Nationality == "USA" && p.CurrentAbility < top - 6 && p.CurrentAbility > top - 16 && p.Age(s.Today) < 30).OrderBy(p => p.Id).First();
        s.League.Teams.First(t => t.Roster.Contains(fringe)).Roster.Remove(fringe);
        fringe.TeamId = null; fringe.Contract = null; s.League.FreeAgents.Add(fringe);
        Assert.Equal(s.World.AskingFloor(fringe, s.Today), s.MyAskingFloor(fringe));

        // Free agency over and no NBA club signed him: he takes what's there (#932 "unless no better offer comes").
        s.World.SummerEnded = y;
        Assert.Equal(usual, s.MyAskingFloor(player));
        Assert.Null(s.WaitsForTopOffers(player));
    }
}
