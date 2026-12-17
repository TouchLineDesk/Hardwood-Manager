using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// #1902 (Danny's change, `danny-choices-dec16`): a top-league-level free agent nobody in the top league signed no longer
/// sits the season out. At the end of the summer he signs with the strongest club that will have him, on that league's own
/// (smaller) wage, for one or two seasons; run 448's ladder floor still keeps him out of tiers 3–5.
/// </summary>
public class NextBestClubTests
{
    private readonly ITestOutputHelper _out;
    public NextBestClubTests(ITestOutputHelper o) => _out = o;

    private static (GameSession s, GameWorld w, double top) World()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier5].Clubs.First().Id, null);
        double top = s.World.Nabl.Teams.SelectMany(t => t.Roster).Average(p => (double)p.CurrentAbility);
        return (s, s.World, top);
    }

    private static Player FreeAgent(GameSession s, int id, int ca, int age) => new()
    {
        Id = id, FirstName = "Stranded", LastName = $"Guard{id}", Nationality = "USA", CurrentAbility = ca, PotentialAbility = ca,
        PrimaryPosition = Position.SG, BirthDate = new DateOnly(s.League.Season + 1, 8, 15).AddYears(-age).AddDays(-30),
    };

    [Fact]
    public void A_stranded_top_league_free_agent_signs_with_the_best_club_that_will_have_him()
    {
        var (s, w, top) = World();
        int year = s.League.Season + 1;
        var young = FreeAgent(s, 990_001, (int)Math.Round(top), 26);
        var older = FreeAgent(s, 990_002, (int)Math.Round(top) - 3, 31);
        var pool = new List<Player>();
        w.BeginSummer(year, new GameSimulator(), pool);
        pool.Add(young); pool.Add(older);
        w.EndSummer(year, new GameSimulator(), pool);
        var date = new DateOnly(year, 8, 15);
        foreach (var (p, years) in new[] { (young, 2), (older, 1) })
        {
            Assert.DoesNotContain(p, pool);
            Assert.NotNull(p.TeamId);
            var team = w.TeamById(p.TeamId!.Value)!;
            var comp = w.Competitions.First(c => c.Clubs.Contains(team));
            _out.WriteLine($"{p.Name} CA {p.CurrentAbility} ({p.Age(date)}): {comp.Key} {team.FullName}, {Budgets.Money(p.Contract!.Salary)} x {p.Contract.Years}, roster {team.Roster.Count}");
            Assert.Equal(years, p.Contract.Years);
            Assert.Equal(GameWorld.Salary(p, comp.Profile, date), p.Contract.Salary);   // the league's own wage: a smaller deal
            Assert.True(p.Contract.Salary < ContractMarket.MarketSalary(p.CurrentAbility, p.Age(date), Finance.HardCapDefault));
            Assert.DoesNotContain(comp.Key, new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 });   // the ladder floor stands
            Assert.True(team.Roster.Count <= GameWorld.RosterMaximum);
            Assert.NotEqual(s.ControlledTeamId, team.Id);
            Assert.Contains(w.StrandedSigned, x => x.player == p);
        }
        Assert.NotEqual(young.TeamId, older.TeamId);   // one a club: they spread out
    }

    [Fact]
    public void With_no_place_in_the_G_League_or_abroad_the_ladder_floor_still_keeps_him_out_of_tiers_3_to_5()
    {
        var (s, w, top) = World();
        int year = s.League.Season + 1;
        var star = FreeAgent(s, 990_005, (int)Math.Round(top), 27);
        var pool = new List<Player>();
        w.BeginSummer(year, new GameSimulator(), pool);
        // Review (run 466): every club above tier 3 is full, so only the lower tiers have room for him.
        var low = new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 };
        int id = 991_000;
        foreach (var c in w.Competitions.Where(c => c.Clubs.Count > 0 && !low.Contains(c.Key)))
            foreach (var t in c.Clubs)
                while (t.Roster.Count < GameWorld.RosterMaximum)
                    t.Roster.Add(new Player { Id = id++, FirstName = "Pad", LastName = $"{id}", Nationality = "USA", CurrentAbility = 40, PotentialAbility = 40,
                        BirthDate = new DateOnly(year - 25, 1, 1), TeamId = t.Id, Contract = new Contract { Years = 2, Salary = 60_000, StartSeason = year } });
        pool.Add(star);
        w.EndSummer(year, new GameSimulator(), pool);
        Assert.Contains(star, pool);
        Assert.Null(star.TeamId);
        Assert.DoesNotContain(w.StrandedSigned, x => x.player == star);
    }

    [Fact]
    public void Off_he_sits_out_as_before_and_a_fringe_player_is_left_to_the_usual_market()
    {
        var (s, w, top) = World();
        int year = s.League.Season + 1;
        var fringe = FreeAgent(s, 990_003, (int)Math.Floor(top) - GameWorld.StrandedReach - 6, 27);
        var star = FreeAgent(s, 990_004, (int)Math.Round(top), 27);
        try
        {
            GameWorld.SignStrandedOn = false;
            var pool = new List<Player>();
            w.BeginSummer(year, new GameSimulator(), pool);
            pool.Add(star);
            w.EndSummer(year, new GameSimulator(), pool);
            Assert.Contains(star, pool);
            Assert.Null(star.TeamId);
            Assert.Empty(w.StrandedSigned);
        }
        finally { GameWorld.SignStrandedOn = true; }

        // The fringe player is below the reach: this step never picks him (the usual refill may or may not).
        var (s2, w2, _) = World();
        var pool2 = new List<Player>();
        w2.BeginSummer(year, new GameSimulator(), pool2);
        pool2.Add(fringe);
        w2.EndSummer(year, new GameSimulator(), pool2);
        Assert.DoesNotContain(w2.StrandedSigned, x => x.player == fringe);
    }
}
