using Hardwood.Core.Audit;
using Hardwood.Core.College;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// K64 part 2 (run 419, Danny's dynasty item 3): tradition remembers, so a program that keeps winning raises its own floor
/// and a long climb is possible; and the March audit measures the 12 line (strength and rank by seed line, who holds the
/// 12 seeds, whether one-bid conferences send their best).
/// </summary>
public class TraditionAndTwelveLineTests
{
    private readonly ITestOutputHelper _out;
    public TraditionAndTwelveLineTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Tradition_is_a_ladder_that_winners_climb()
    {
        Assert.InRange(CollegeWorld.TraditionPull, 0.01, 0.1); // a decade of winning, not one season, moves the floor
        var (t, _, cw) = MadnessAudit.RunWorld(31, 3);
        Assert.Equal(3, t.Tournaments);
        // The rungs are the starting traditions: three summers later the same values, held by (partly) different programs.
        var start = cw.Programs.ToDictionary(p => p.Id, p => Hardwood.Core.RealWorld.RealColleges.Prestige(
            Hardwood.Core.RealWorld.RealColleges.Programs.First(r => r.School == p.City)));
        Assert.Equal(start.Values.OrderBy(x => x), cw.Programs.Select(p => cw.Tradition[p.Id]).OrderBy(x => x));
        int moved = cw.Programs.Count(p => Math.Abs(cw.Tradition[p.Id] - start[p.Id]) > 0.01);
        _out.WriteLine($"traditions held by another program after three summers: {moved} of {cw.Programs.Count}");
        Assert.True(moved > 0);

        // A mid-major that keeps winning climbs the ladder; the program it passes slides one rung; nothing is invented.
        var climber = cw.Programs.OrderBy(p => cw.Tradition[p.Id]).ElementAt(cw.Programs.Count / 2);
        double before = cw.Tradition[climber.Id];
        var ladder = cw.Programs.Select(p => cw.Tradition[p.Id]).OrderBy(x => x).ToList();
        var above = cw.Programs.Where(p => cw.Tradition[p.Id] > before).OrderBy(p => cw.Tradition[p.Id]).First();
        double aboveWas = cw.Tradition[above.Id];
        cw.Prestige[above.Id] = aboveWas; // a neighbour standing still
        for (int summer = 0; summer < 15; summer++)
        {
            cw.Prestige[climber.Id] = 90;
            cw.MoveTraditions();
        }
        Assert.True(cw.Tradition[climber.Id] > before + 10, $"tradition {before:0.0} → {cw.Tradition[climber.Id]:0.0}");
        Assert.Equal(ladder, cw.Programs.Select(p => cw.Tradition[p.Id]).OrderBy(x => x));
        Assert.True(cw.Tradition[above.Id] <= aboveWas, $"the neighbour it passed slides: {aboveWas:0.0} → {cw.Tradition[above.Id]:0.0}");
    }

    [Fact]
    public void The_march_audit_reads_the_twelve_line()
    {
        var (t, _) = MadnessAudit.Run(31, 3);
        var md = MadnessAudit.Report(t, 31, TimeSpan.Zero);
        _out.WriteLine(md);
        Assert.Contains("Strength by seed line: 1:", md);
        Assert.Contains("Strength rank by seed line", md);
        Assert.Contains("12-seeds that won their conference's automatic bid", md);
        Assert.Contains("One-bid conferences won by their strongest program", md);
        // The 1 line is stronger than the 12 line, and ranks above it.
        Assert.True(t.LineStrength[1] / t.LineCount[1] > t.LineStrength[12] / t.LineCount[12]);
        Assert.True(t.LineRank[1] / t.LineCount[1] < t.LineRank[12] / t.LineCount[12]);
        Assert.Equal(3, t.TwelveAutoShare.Count);
        Assert.All(t.TwelveAutoShare, x => Assert.InRange(x, 0, 1));
    }
}
