using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H320 (run 448, seen 12×): NBA players came to the lower tiers on tiny wages (Andrew Wiggins at tier 3 for $0.54M, Jusuf
/// Nurkić at tier 4 for $0.46M, Kyle Anderson at tier 5 for $0.13M). The ladder floor (K51, run 273: what a free agent good
/// enough for a higher US tier asks to drop below it) only priced your own club's talks; computer clubs in the pyramid now
/// meet it too. Renewals and players under contract keep the usual floor.
/// </summary>
public class LowerTierWagesTests
{
    private readonly ITestOutputHelper _out;
    public LowerTierWagesTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_free_agent_good_enough_for_the_G_League_wont_sign_below_it_for_its_scale()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, world[UsaPyramid.Tier5].Clubs.First().Id, null);
        var w = s.World;
        var t2 = w.Competitions.First(c => c.Key == UsaPyramid.Tier2);
        double g = w.Levels[UsaPyramid.Tier2];
        // An American NBA player at the G League's level or a little above: the hunt's Wiggins / Anderson / Nurkić.
        var p = s.League.Teams.SelectMany(t => t.Roster)
            .Where(x => x.Nationality == "USA" && x.CurrentAbility >= g + 4 && x.CurrentAbility <= g + 12 && x.Age(s.Today) is >= 26 and <= 32)
            .OrderBy(x => x.Id).First();
        var club = s.League.Teams.First(t => t.Roster.Contains(p));
        long underContract = w.AskingFloor(p, s.Today);
        foreach (var key in new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
            Assert.Equal(underContract, w.FloorIn(p, w.Competitions.First(c => c.Key == key).Profile, s.Today));   // under contract: as before

        club.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
        foreach (var key in new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var comp = w.Competitions.First(c => c.Key == key);
            long floor = w.FloorIn(p, comp.Profile, s.Today), pays = GameWorld.Salary(p, comp.Profile, s.Today);
            _out.WriteLine($"{p.Name} CA {p.CurrentAbility} (G League level {g:F1}) to {key}: floor {Budgets.Money(floor)}, pays {Budgets.Money(pays)}");
            Assert.Equal(w.LadderFloor(p, comp.Profile, s.Today).Floor, floor);
            Assert.True(w.PricedOut(p, comp, s.Today), $"{key} can't sign him at its scale");
            Assert.False(w.PricedOut(p, comp, s.Today, renewal: true));   // a renewal: he chose to be there (#1325)
        }
        Assert.False(w.PricedOut(p, t2, s.Today), "the G League itself still signs him");

        // A fringe player well under the G League's level still signs in tier 3 at its scale.
        var fringe = new Player { Id = 999_999, FirstName = "A", LastName = "B", Nationality = "USA", CurrentAbility = (int)Math.Floor(g) - 8, PotentialAbility = 100, BirthDate = s.Today.AddYears(-27) };
        Assert.False(w.PricedOut(fringe, w.Competitions.First(c => c.Key == UsaPyramid.Tier3), s.Today));
    }
}
