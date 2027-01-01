using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>H586 + H588 (run 436, Danny's `danny-choices-dec14-evening`): the continental championships are drawn, pots by rank and
/// random within a pot, from the championship's own stream (no longer a fixed serpentine with the group of death always Group A);
/// a career that lived the April draw plays the same groups as one that didn't; the digest says "group of death" once.</summary>
public class ContinentalDrawTests
{
    private readonly ITestOutputHelper _out;
    public ContinentalDrawTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        return GameSession.NewGame(seed, me.Id, null);
    }

    /// <summary>A world ranking on file, as every career has by 2029. These careers jump there from 2026: with none, each event seeds its
    /// nations by their strength on its own day, and two all but level (Belgium and Czechia on seed 31, logic run L5) can change places
    /// between April and the summer.</summary>
    private static void SaveRanking(GameSession s, DateOnly day)
    {
        var h = s.World.International;
        foreach (var (code, points) in FibaRanking.Current(h, NationalTeams.For(s, day))) h.Ranking[code] = points;
    }

    [Fact]
    public void The_draw_keeps_pots_and_group_sizes_and_is_the_same_from_the_same_stream()
    {
        var s = Career(31);
        var ev = FibaCalendar.InYear(2029).First(e => e.Name == "EuroBasket 2029");
        var (field, size) = Continentals.FieldFor(s, ev);
        var serpentine = Tournament.Groups(field, size);
        var a = Continentals.Draw(field, size, Continentals.StreamOf(s, 2029, field[0].Nation.Zone));
        var b = Continentals.Draw(field, size, Continentals.StreamOf(s, 2029, field[0].Nation.Zone));
        Assert.Equal(a, b); // the same stream, the same draw
        Assert.Equal(serpentine.Select(g => g.Count).OrderBy(x => x), a.Select(g => g.Count).OrderBy(x => x));
        Assert.Equal(field.Select(t => t.Nation.Code).OrderBy(x => x), a.SelectMany(g => g).OrderBy(x => x));
        int groups = a.Count;
        // One team a group from each pot of `groups` teams by rank.
        for (int start = 0; start < field.Count; start += groups)
        {
            var pot = field.Skip(start).Take(groups).Select(t => t.Nation.Code).ToHashSet();
            Assert.All(a, g => Assert.True(g.Count(pot.Contains) <= 1));
        }
    }

    [Fact]
    public void Three_seeds_put_the_group_of_death_in_different_groups_and_the_april_draw_is_the_groups_played()
    {
        var deaths = new List<int>();
        foreach (ulong seed in new ulong[] { 31, 77, 2026 })
        {
            var lived = Career(seed);
            var day = TournamentDraws.DayIn(2029)!.Value;
            SaveRanking(lived, day);
            DrawAndCeremonyTests.SetToday(lived, day);
            lived.MakeDraws(2029, post: false);
            var drawn = lived.UpcomingDraws().ToDictionary(d => d.Key, d => d.Groups.Select(g => g.ToList()).ToList());
            foreach (var d in lived.UpcomingDraws())
            {
                deaths.Add(d.DeathGroup);
                _out.WriteLine($"{seed} {d.Short}: death {WorldCup.GroupName(d.DeathGroup)}");
            }
            // A career that never lived the draw's day plays the same groups.
            var skipped = Career(seed);
            SaveRanking(skipped, day);
            lived.PlayInternationalOverSummer(new DateOnly(2029, 5, 8), new DateOnly(2029, 10, 14));
            skipped.PlayInternationalOverSummer(new DateOnly(2029, 5, 8), new DateOnly(2029, 10, 14));
            var a = lived.World.International.Continentals.Where(c => c.Year == 2029).ToList();
            var b = skipped.World.International.Continentals.Where(c => c.Year == 2029).ToList();
            Assert.Equal(4, a.Count);
            foreach (var c in a) Assert.Equal(drawn[c.Title], c.Groups);
            Assert.Equal(a.Select(c => c.Groups), b.Select(c => c.Groups));
            Assert.Equal(a.Select(c => c.Gold), b.Select(c => c.Gold)); // and the same results
        }
        Assert.True(deaths.Distinct().Count() > 1, "the group of death isn't always the same group");
        Assert.True(deaths.Count(x => x == 0) < deaths.Count, "not always Group A");
    }

    [Fact]
    public void The_digest_names_the_group_of_death_once()
    {
        var s = Career(31);
        var day = TournamentDraws.DayIn(2027)!.Value;
        DrawAndCeremonyTests.SetToday(s, day);
        s.MakeDraws(2027, post: false);
        var d = Assert.Single(s.UpcomingDraws());
        int g = d.DeathGroup;
        Assert.Equal($"{WorldCup.GroupName(g)}: {d.TeamsLine(g)}", d.GroupLine(g));
        Assert.DoesNotContain("Group", d.TeamsLine(g));
        _out.WriteLine($"The {d.Short} draw: {WorldCup.GroupName(g)} is the group of death: {d.TeamsLine(g)}. The draw is on the International page.");
    }
}
