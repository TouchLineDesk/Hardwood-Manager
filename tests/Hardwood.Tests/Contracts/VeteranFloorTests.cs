using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H315 (run 449): a starter-level veteran who settles with no club's room isn't paid the minimum.</summary>
public class VeteranFloorTests
{
    [Fact]
    public void No_starter_level_player_signs_a_new_minimum_deal_in_the_summer()
    {
        // Seed 77's first summer: Duncan Robinson (CA 130, 33) signed with the Knicks for $1.2M x1 before this run, and Fred
        // VanVleet (123) and Domantas Sabonis (122) with the Spurs. Run 465: steals moved the season, and seed 77's summer may
        // settle no CA 120+ man at all (2026 neither), so seed 31 shows the floor paying one (Robinson 129, $5.57M).
        bool floorSeen = false;
        foreach (ulong seed in new ulong[] { 77, 2026, 31 })
        {
            var s = GameSession.NewGame(seed, 1, null);
            int season = s.League.Season, guard = 0;
            OffseasonReport? report = null;
            var old = new Dictionary<int, long>();   // run 581: a man sold from a club going down keeps his deal (`RelegationSales`); it isn't a new one
            while (s.League.Season == season && guard++ < 3000)
            {
                if (s.Phase == SessionPhase.Offseason)
                {
                    if (report == null) foreach (var p in s.League.AllActivePlayers.Where(p => p.Contract is { Years: >= 1 })) old[p.Id] = p.Contract!.Salary;
                    report = s.Offseason!.Report; s.AdvanceOffseason();
                }
                else s.AdvanceDay();
            }
            Assert.NotNull(report);
            var fin = s.League.Finance;
            var cheap = s.League.Teams.SelectMany(t => t.Roster)
                .Where(p => p.Contract is { } c && c.StartSeason == s.League.Season && p.CurrentAbility >= Offseason.VeteranFloorLine && c.Salary <= fin.MinSalary * 2 && old.GetValueOrDefault(p.Id) != c.Salary)
                .ToList();
            Assert.True(cheap.Count == 0, string.Join(", ", cheap.Select(p => $"{p.Name} CA {p.CurrentAbility} {p.Contract!.Salary}")));
            foreach (var (p, _, salary) in report!.Settled.Where(x => x.player.CurrentAbility >= Offseason.VeteranFloorLine))
                Assert.True(salary > fin.MinSalary * 2, $"{p.Name} settled at {salary}");
            Console.WriteLine($"seed {seed} settled: " + string.Join(", ", report.Settled.OrderByDescending(x => x.player.CurrentAbility).Take(4).Select(x => $"{x.player.Name} {x.player.CurrentAbility} {x.Item3}")));
            floorSeen |= report.Settled.Any(x => x.player.CurrentAbility >= Offseason.VeteranFloorLine);
            if (floorSeen) break;
        }
        Assert.True(floorSeen, "no CA 120+ man settled on any seed");
    }
}
