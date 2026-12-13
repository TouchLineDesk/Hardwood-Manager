using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H362's measurement (env-gated: <c>HW_HOMELEAN=9,31,2026</c>): where the Class of 2027 signs, by what each recruit cares
/// about most: in his own state, in his region, or away. "Close to home" recruits should stay closer than the rest.
/// </summary>
public class HomeLeanProbe(ITestOutputHelper output)
{
    [Fact]
    public void Where_recruits_sign_by_what_they_care_about()
    {
        if (Environment.GetEnvironmentVariable("HW_HOMELEAN") is not { Length: > 0 } seeds) return;
        foreach (var s in seeds.Split(','))
        {
            ulong seed = ulong.Parse(s);
            var nabl = new WorldGenerator(new Rng(seed)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
            var world = GameWorld.Generate(nabl, seed, Array.Empty<string>(), new DateOnly(2026, 10, 1));
            var c = world.College!;
            c.RecruitingThrough(new DateOnly(2027, 4, 20), new Rng(1));
            foreach (var g in HomeLean.Of(c, 2027))
                output.WriteLine($"seed {seed} {g.Key,-12} n {g.N,4}  in-state {g.InState:P0}  region {g.Region:P0}  away {g.Away:P0}  top-100 in-state {g.TopInState:P0}");
        }
    }
}

/// <summary>H465's measurement (env-gated: <c>HW_PITCHTRUTH=Drake,Duke</c>): for a program's senior class, how often each
/// prospect's favourite pitch is true, half true or not true there.</summary>
public class PitchTruthProbe(ITestOutputHelper output)
{
    [Fact]
    public void How_often_the_favourite_pitch_is_true()
    {
        if (Environment.GetEnvironmentVariable("HW_PITCHTRUTH") is not { Length: > 0 } names) return;
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77, 2026, Hardwood.Core.Season.GameSession.DefaultFullSim);
        var c = world.College!;
        int cls = 2027;
        var board = c.BoardFor(cls);
        foreach (var name in names.Split(','))
        {
            var t = c.Programs.First(x => x.FullName.StartsWith(name));
            foreach (var g in c.ClassOf(cls).GroupBy(p => CollegeWorld.PriorityOf(p)).OrderBy(g => g.Key))
            {
                var tr = g.Select(p => c.PitchTruth(g.Key, t, p, c.Recruits[p.Id], board)).ToList();
                output.WriteLine($"{name} {g.Key,-12} n {tr.Count,4}  true {tr.Count(x => x >= 0.75) / (double)tr.Count:P0}  half {tr.Count(x => x > 0.25 && x < 0.75) / (double)tr.Count:P0}  not {tr.Count(x => x <= 0.25) / (double)tr.Count:P0}");
            }
        }
    }
}

/// <summary>Where a class signed, grouped by what each recruit cares about most.</summary>
public static class HomeLean
{
    public sealed record Row(string Key, int N, double InState, double Region, double Away, double TopInState);

    public static List<Row> Of(CollegeWorld c, int cls)
    {
        var signed = c.ClassOf(cls).Select(p => (p, r: c.Recruits[p.Id])).Where(x => x.r.CommittedTo != null).ToList();
        var rows = new List<Row>();
        foreach (var g in signed.GroupBy(x => CollegeWorld.PriorityOf(x.p)).OrderBy(g => g.Key))
        {
            int n = g.Count();
            string Home(Recruit r) => CollegeWorld.HomeState(c.Program(r.CommittedTo!.Value)!);
            int inState = g.Count(x => Home(x.r) == x.r.State);
            int region = g.Count(x => Home(x.r) != x.r.State && CollegeWorld.RegionOf(Home(x.r)) == CollegeWorld.RegionOf(x.r.State));
            var top = g.Where(x => x.r.Rank <= 100).ToList();
            rows.Add(new Row(g.Key.ToString(), n, inState / (double)n, region / (double)n, (n - inState - region) / (double)n,
                top.Count == 0 ? 0 : top.Count(x => Home(x.r) == x.r.State) / (double)top.Count));
        }
        return rows;
    }
}
