using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 289, Danny's chat note `danny-pa-no-ranges-dec2` (Dec 1, about 10:10 PM Eastern): "no ranges on pa --- i know that
/// kind of kills some of the fog of war stuff - but frankly i dont care." Potential is one exact number everywhere: the
/// college ranges (CP3, run 132) are gone. The UI pages are covered by Run132PayoffUiTests, Run142DraftNightTests and
/// Run275CardNumbersTests; this pins the session-level reads every page goes through.
/// </summary>
public class Run289PaExactTests
{
    [Fact]
    public void A_college_career_reads_every_potential_exactly()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith("Miami (FL)")).Id;
        var s = GameSession.NewGame(2026, id, Path.Combine(Path.GetTempPath(), $"hw-run289-{Guid.NewGuid():N}.hwsave"));
        int seen = 0;
        // Your roster, every other program's players and the high-school classes.
        var college = s.World.College!;
        foreach (var p in s.HumanTeam.Roster.Concat(college.Programs.SelectMany(t => t.Roster).Take(400)))
            if (s.CollegePotentialOf(p) is { } r)
            {
                Assert.True(r.Exact, $"{p.Name}: PA {r}");
                Assert.Equal(p.PotentialAbility.ToString(), r.ToString());
                seen++;
            }
        Assert.True(seen > 100, $"only {seen} college players read");
    }

    [Fact]
    public void A_potential_is_exact_at_any_knowledge()
    {
        var p = new Player { Id = 9, FirstName = "Ty", LastName = "Reed", CurrentAbility = 120, PotentialAbility = 158 };
        Assert.Equal("158", Scouting.CollegePotential(p, 0.3).ToString());
        Assert.Equal("158", Scouting.CollegePotential(p, 0.85).ToString());
        // The CA range a college coach still sees never reads above the exact potential.
        Assert.True(Scouting.CollegeAbility(p, 0.3).High <= 158);
    }
}
