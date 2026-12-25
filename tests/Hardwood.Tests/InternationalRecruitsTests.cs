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

    /// <summary>Independent review: a nation with 24 prospects of its own used to lose its academy, so more talent made its youth
    /// team worse (Canada 86 → 58 on seed 2026).</summary>
    [Fact]
    public void A_nation_with_prospects_keeps_its_academy()
    {
        var (probe, _) = RealWorldData.NewWorld(2026);
        var s = Hardwood.Core.Season.GameSession.NewGame(2026, probe.Teams[0].Id, null);
        var ev = YouthCups.EventsIn(2027).First(e => YouthCups.LimitOf(e) == 19);
        var teams = YouthCups.Teams(s, ev);
        _out.WriteLine(string.Join(", ", teams.Select(t => $"{t.Nation.Code} {t.Strength:F0} ({t.Pool.Count(x => !YouthCups.IsAcademy(x.Player.Id))} real)")));
        Assert.All(teams.Where(t => t.Nation.Code != "USA"), t => Assert.Equal(12, t.Pool.Count(x => YouthCups.IsAcademy(x.Player.Id))));
        Assert.DoesNotContain(teams.First(t => t.Nation.Code == "USA").Pool, x => YouthCups.IsAcademy(x.Player.Id));
        Assert.Contains(teams, t => t.Nation.Code != "USA" && t.Pool.Count > YouthCups.AcademyBelow + 12);
        Assert.True(teams.First(t => t.Nation.Code == "CAN").Strength > 70);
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

        var origin = new PlayerOrigin { State = "OH", Stars = 5, ClassOf = 2027, Seeded = true };
        Assert.StartsWith("From " + InternationalRecruits.From(abroad, "OH") + " · ", PlayerStories.OriginLine(abroad, origin, false));
        Assert.DoesNotContain("Ohio", PlayerStories.OriginLine(abroad, origin, false));

        // The same seed gives the same class.
        var (_, again) = RealWorldData.NewWorld(seed);
        Assert.Equal(prospects.Select(p => (p.Id, p.Name, p.Nationality)), again.College!.Prospects.Where(p => again.College!.Recruits.ContainsKey(p.Id)).Select(p => (p.Id, p.Name, p.Nationality)));
    }
}
