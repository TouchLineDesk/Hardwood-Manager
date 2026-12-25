using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.International;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>H813 (Danny, Dec 25, 2026): part of every college class comes from abroad, so other nations keep finding stars after
/// today's retire. The ten-season measurement is in the pull request.</summary>
public class InternationalRecruitsTests
{
    private readonly ITestOutputHelper _out;
    public InternationalRecruitsTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_share_grows_with_the_years_and_the_best_prospects_have_more_of_it()
    {
        double last = 0;
        for (int year = 2020; year < 2060; year++)
        {
            double top = InternationalRecruits.Share(year, top: true), rest = InternationalRecruits.Share(year, top: false);
            Assert.True(top >= last && top > rest && top <= InternationalRecruits.TopMost && rest <= InternationalRecruits.RestMost, $"{year}: {top}, {rest}");
            last = top;
        }
        Assert.True(InternationalRecruits.Share(2037, true) > InternationalRecruits.Share(2027, true) + 0.1);
    }

    [Fact]
    public void Every_country_has_a_national_team_and_names_of_its_own()
    {
        foreach (var (nation, weight) in InternationalRecruits.Nations)
        {
            Assert.True(weight > 0);
            Assert.False(NationalTeams.NationOf(nation)?.Suspended ?? true, nation);
            Assert.Contains(Heritages.All, h => h.Nationalities.Contains(nation));
        }
        Assert.Equal(InternationalRecruits.Nations.Length, InternationalRecruits.Nations.Select(n => n.Nation).Distinct().Count());
        Assert.DoesNotContain(InternationalRecruits.Nations, n => n.Nation == "USA");
    }

    [Theory]
    [InlineData(31ul)]
    [InlineData(2026ul)]
    public void A_new_world_has_prospects_from_abroad(ulong seed)
    {
        var (_, world) = RealWorldData.NewWorld(seed);
        var college = world.College!;
        var prospects = college.Prospects.Where(p => college.Recruits.ContainsKey(p.Id)).ToList();
        double all = prospects.Count(p => p.Nationality != "USA") / (double)prospects.Count;
        var best = prospects.Where(p => p.PotentialAbility >= 148).ToList();
        double top = best.Count(p => p.Nationality != "USA") / (double)best.Count;
        _out.WriteLine($"{prospects.Count} prospects, {all:P0} from abroad; {best.Count} of the best, {top:P0}: {string.Join(", ", best.Where(p => p.Nationality != "USA").GroupBy(p => p.Nationality).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}");
        Assert.InRange(all, 0.05, 0.13);
        Assert.InRange(top, 0.25, 0.65);

        // One from abroad played for an American school, but his home is his country.
        var abroad = best.First(p => p.Nationality != "USA");
        var roots = CareerTies.Of(abroad, college, isReal: false);
        Assert.Null(roots.State);
        Assert.True(CareerTies.IsHome(roots, null, abroad.Nationality));
        var american = CareerTies.Of(prospects.First(p => p.Nationality == "USA"), college, isReal: false);
        Assert.NotNull(american.State);

        // The same seed gives the same class.
        var (_, again) = RealWorldData.NewWorld(seed);
        Assert.Equal(prospects.Select(p => (p.Id, p.Name, p.Nationality)), again.College!.Prospects.Where(p => again.College!.Recruits.ContainsKey(p.Id)).Select(p => (p.Id, p.Name, p.Nationality)));
    }
}
