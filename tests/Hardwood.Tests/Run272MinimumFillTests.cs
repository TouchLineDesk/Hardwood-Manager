using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// H288 (run 272): NBA stars on minimum deals. A promoted club (and any club short at the summer's end) made up its roster
/// with the best free agents by ability at the minimum, for a normal deal's length: Cooper Flagg (CA 170, the world's 6th
/// best) signed for the Raleigh Outlaws at $1.2M × 3. The fills now take players who'd take the minimum, on one-year deals,
/// and a star is the last name on the list.
/// </summary>
public class Run272MinimumFillTests
{
    private static readonly DateOnly Summer = new(2027, 8, 15);

    private static (League nabl, GameWorld world) NewWorld(ulong seed)
    {
        var nabl = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        return (nabl, GameWorld.Generate(nabl, seed, Array.Empty<string>(), new DateOnly(2026, 10, 1)));
    }

    [Fact]
    public void The_fill_order_puts_minimum_takers_first_and_stars_last()
    {
        var (nabl, _) = NewWorld(5);
        var fin = nabl.Finance;
        var pool = nabl.Teams.SelectMany(t => t.Roster).Where(p => p.Age(Summer) is >= 23 and <= 32).Take(6).ToList();
        Assert.True(pool.Count >= 4);
        pool[0].CurrentAbility = 170; pool[0].PotentialAbility = 172;   // a star
        pool[1].CurrentAbility = 120; pool[1].PotentialAbility = 120;   // a starter
        pool[2].CurrentAbility = 75; pool[2].PotentialAbility = 76;     // takes the minimum
        pool[3].CurrentAbility = 72; pool[3].PotentialAbility = 73;     // takes the minimum

        Assert.False(ContractMarket.TakesMinimum(pool[0], Summer, fin));
        Assert.False(ContractMarket.TakesMinimum(pool[1], Summer, fin));
        Assert.True(ContractMarket.TakesMinimum(pool[2], Summer, fin));

        var order = ContractMarket.MinimumFillOrder(pool, Summer, fin);
        Assert.Equal(pool.Count, order.Count);
        // The takers come first, best first.
        int lastTaker = order.FindLastIndex(p => ContractMarket.TakesMinimum(p, Summer, fin));
        int firstOther = order.FindIndex(p => !ContractMarket.TakesMinimum(p, Summer, fin));
        Assert.True(lastTaker < firstOther, string.Join(", ", order.Select(p => p.CurrentAbility)));
        Assert.True(order.IndexOf(pool[2]) < order.IndexOf(pool[3]));
        // Then the cheapest ask up: the star is last.
        Assert.Same(pool[0], order[^1]);
        Assert.True(order.IndexOf(pool[1]) < order.IndexOf(pool[0]));
    }

    [Fact]
    public void Promoted_clubs_fill_with_players_who_take_the_minimum_not_stars()
    {
        var (nabl, world) = NewWorld(5);
        world.FinishSeasons(new GameSimulator());
        nabl.History.Add(new SeasonSummary { Season = 2026, Records = nabl.Teams.OrderBy(t => t.Id).Select((t, i) => (t.Id, 20 + i, 62 - i)).ToList() });
        var t2 = world[UsaPyramid.Tier2];
        var table = t2.Season.Table().Select(r => world.TeamById(r.TeamId)!).ToList();
        var up = UsaPyramid.Divisions(t2.Key, t2.Clubs).Select(d => table.First(d.Teams.Contains)).ToList();
        var mine = up[0];
        world.ManagedClubId = mine.Id;
        // Every promoted club comes up short, so each one makes up the numbers.
        foreach (var t in up)
            while (t.Roster.Count > 10) { var p = t.Roster.OrderBy(x => x.CurrentAbility).First(); t.Roster.Remove(p); p.TeamId = null; p.Contract = null; }
        // Stars nobody signed in the top league's free agency (Flagg at 170, as in Grant's 2033 summer), and a pool of
        // players who'd take the minimum: both moved into the top league's free agents from tier-5 rosters.
        var donors = world[UsaPyramid.Tier5].Clubs.SelectMany(t => t.Roster).Where(p => p.Age(Summer) is >= 24 and <= 30)
            .OrderBy(p => p.Id).Take(40).ToList();
        foreach (var p in donors)
        {
            world.TeamById(p.TeamId!.Value)!.Roster.Remove(p);
            p.TeamId = null; p.Contract = null; p.DraftRightsTeamId = null;
            nabl.FreeAgents.Add(p);
        }
        var stars = donors.Take(4).ToList();
        foreach (var s in stars) { s.CurrentAbility = 165; s.PotentialAbility = 168; }
        foreach (var p in donors.Skip(4)) { p.CurrentAbility = Math.Min(p.CurrentAbility, 78); p.PotentialAbility = Math.Max(p.PotentialAbility, p.CurrentAbility); }
        var before = up.ToDictionary(t => t.Id, t => t.Roster.Select(p => p.Id).ToHashSet());
        long min = nabl.Finance.MinSalary;

        UsaPyramid.Promote(world, nabl, new StaffGenerator(new Rng(1)), Summer);

        var minimumSignings = up.SelectMany(t => t.Roster.Where(p => !before[t.Id].Contains(p.Id) && p.Contract!.Salary == min)).ToList();
        Assert.NotEmpty(minimumSignings);
        // No star on a minimum deal anywhere in the promoted clubs.
        Assert.DoesNotContain(minimumSignings, p => stars.Contains(p));
        Assert.All(stars, s => Assert.True(s.Contract == null || s.Contract.Salary > 2 * min,
            $"{s.Name} (CA {s.CurrentAbility}) on {s.Contract?.Salary:N0}"));
        // The gap fills are one-year deals with players who'd take the minimum.
        Assert.All(minimumSignings, p =>
        {
            Assert.Equal(1, p.Contract!.Years);
            Assert.True(ContractMarket.TakesMinimum(p, Summer, nabl.Finance), $"{p.Name} CA {p.CurrentAbility} asks {ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Summer), nabl.Finance):N0}");
        });
        // Your club still reaches the top league's minimum.
        Assert.Equal(nabl.Finance.RosterMin, mine.Roster.Count);
    }
}
