using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 387 (H432, approved by Danny #1613; panel: Priya): the fourth quarter squeezed every lead. The catch-up
/// (a shot edge for the side behind by 6+, the whole last quarter) worked on a 25-point lead as hard as on a 7-point one,
/// so the NBA's average margin fell from 10.2 after three quarters to 8.3 at the end and only 5.9% of games were won by
/// 20+ (real: about 12 and 15-20%). It now works only while the game is within reach (6-10) and at half the strength;
/// a bigger lead is left to garbage time. College keeps its own catch-up (K64 is its own slice).</summary>
public sealed class Run387LateLeadTests
{
    private readonly ITestOutputHelper _out;
    public Run387LateLeadTests(ITestOutputHelper output) => _out = output;

    private sealed record Spread(double AfterThree, double Final, double Blowouts, double Close, double Overtime);

    private static Spread Measure(int games, EngineConfig cfg, int seedBase = 4000)
    {
        var l = new WorldGenerator(new Rng(23)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var sim = new GameSimulator(cfg);
        var rng = new Rng(91);
        double three = 0, fin = 0; int blow = 0, close = 0, ot = 0;
        for (int g = 0; g < games; g++)
        {
            var h = l.Teams[rng.Next(l.Teams.Count)]; var a = l.Teams[rng.Next(l.Teams.Count)];
            if (a == h) a = l.Teams[(l.Teams.IndexOf(h) + 1) % l.Teams.Count];
            var r = sim.Simulate(h, a, Rules.Nba, (ulong)(seedBase + g));
            three += Math.Abs(r.Home.PointsByPeriod.Take(3).Sum() - r.Away.PointsByPeriod.Take(3).Sum());
            int m = Math.Abs(r.Home.Points - r.Away.Points);
            fin += m; if (m >= 20) blow++; if (m <= 3) close++; if (r.Overtimes > 0) ot++;
        }
        return new(three / games, fin / games, blow / (double)games, close / (double)games, ot / (double)games);
    }

    [Fact]
    public void The_catch_up_works_only_while_the_game_is_within_reach()
    {
        var c = EngineConfig.Default;
        Assert.Equal(0.20, c.CatchUpLogit, 3);
        Assert.Equal(6, c.CatchUpMinLead);
        Assert.Equal(10, c.CatchUpMaxLead);
        // College is unchanged (C4 step 0's last-ten-minutes catch-up on every lead of 6+).
        Assert.Equal(0.40, c.CollegeCatchUpLogit, 3);
        Assert.True(c.CollegeCatchUpMaxLead >= 100);
    }

    [Fact]
    public void Fourth_quarters_no_longer_squeeze_every_lead()
    {
        var now = Measure(300, EngineConfig.Default);
        var old = Measure(300, new EngineConfig { CatchUpLogit = 0.40, CatchUpMaxLead = 999 });
        _out.WriteLine($"old: after three {old.AfterThree:0.0} → final {old.Final:0.0}, 20+ {old.Blowouts:P1}, 3 or less {old.Close:P1}, OT {old.Overtime:P1}");
        _out.WriteLine($"now: after three {now.AfterThree:0.0} → final {now.Final:0.0}, 20+ {now.Blowouts:P1}, 3 or less {now.Close:P1}, OT {now.Overtime:P1}");
        // The old rule took about two points off the average lead in the last quarter; now leads hold or grow a little.
        Assert.True(old.Final < old.AfterThree - 1, $"old {old.AfterThree:0.0} → {old.Final:0.0}");
        Assert.True(now.Final >= now.AfterThree - 0.5, $"now {now.AfterThree:0.0} → {now.Final:0.0}");
        Assert.True(now.Final > old.Final + 1.5, $"final margin {old.Final:0.0} → {now.Final:0.0}");
        Assert.True(now.Blowouts > old.Blowouts + 0.04, $"won by 20+ {old.Blowouts:P1} → {now.Blowouts:P1}");
        // Close games stay common, and overtime doesn't vanish.
        Assert.True(now.Close >= 0.10, $"3 or less {now.Close:P1}");
        Assert.True(now.Overtime > 0, "no overtime at all");
    }

    [Fact]
    public void College_games_play_exactly_as_before()
    {
        var w = new WorldGenerator(new Rng(23)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var college = Rules.Nba with { Periods = 2, MinutesPerPeriod = 20 };
        var h = w.Teams[0]; var a = w.Teams[1];
        // The pro knobs don't reach a game of two halves.
        var r1 = new GameSimulator(EngineConfig.Default).Simulate(h, a, college, 77);
        var r2 = new GameSimulator(new EngineConfig { CatchUpLogit = 0.9, CatchUpMaxLead = 7 }).Simulate(h, a, college, 77);
        Assert.Equal(r1.Home.Points, r2.Home.Points);
        Assert.Equal(r1.Away.Points, r2.Away.Points);
        // While a pro game does feel them.
        int differs = 0;
        for (ulong s = 1; s <= 10; s++)
        {
            var p1 = new GameSimulator(EngineConfig.Default).Simulate(h, a, Rules.Nba, s);
            var p2 = new GameSimulator(new EngineConfig { CatchUpLogit = 0.9, CatchUpMaxLead = 30 }).Simulate(h, a, Rules.Nba, s);
            if (p1.Home.Points != p2.Home.Points || p1.Away.Points != p2.Away.Points) differs++;
        }
        Assert.True(differs >= 5, $"only {differs} of 10 pro games moved");
    }
}
