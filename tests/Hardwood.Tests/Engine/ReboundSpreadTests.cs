using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>H537 (D86 A, approved by Danny): in a real-world NBA season the boards went to the same few bigs (16-18 players
/// at 12+ rebounds a game, the leader 15+; real 2024-25 about 3-6 and near 14), and the first season had 6-9 players at
/// 28+ points (real 3-7). The man who gets a rebound is now drawn by (rebounding + size)^1.5, not squared, and the pros'
/// usage sharpness is 1.3 (was 1.4). College keeps both (2.0 and 1.4). Measured with `hardwood boxline`.</summary>
public sealed class ReboundSpreadTests
{
    private readonly ITestOutputHelper _out;
    public ReboundSpreadTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_pros_spread_the_boards_and_college_keeps_its_own()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(1.5, cfg.ReboundSharePower, 9);
        Assert.Equal(1.2, cfg.UsageSharpness, 9); // H581 (run 443): 1.3 → 1.2
        var college = cfg.For(Rules.College);
        Assert.Equal(2.0, college.ReboundSharePower, 9);
        Assert.Equal(1.4, college.UsageSharpness, 9);
        // FIBA games take the pros' values (as every pro setting does, #1758).
        Assert.Equal(1.5, cfg.For(Rules.Fiba).ReboundSharePower, 9);
        // Review: the benches rank "their star" at the sharpness the engine feeds shots by, in both worlds.
        Assert.Equal(1.4, cfg.ForBench(college: true).UsageSharpness, 9);
        Assert.Same(cfg, cfg.ForBench(college: false));
    }

    /// <summary>The top rebounder's share of his club's rebounds over the same games (same seeds), at the old power and now.</summary>
    private static double TopShare(EngineConfig cfg, int games)
    {
        var s = GameSession.NewGame(2026, 11, null);
        var teams = s.League.Teams;
        var sim = new GameSimulator(cfg);
        var rng = new Rng(406);
        double share = 0; int n = 0;
        for (int i = 0; i < games; i++)
        {
            var home = teams[i % teams.Count]; var away = teams[(i * 7 + 3) % teams.Count];
            if (home == away) continue;
            var g = sim.Simulate(home, away, Rules.Nba, rng.NextULong());
            foreach (var box in new[] { g.Home, g.Away })
            {
                int total = box.Lines.Sum(l => l.Rebounds);
                if (total == 0) continue;
                share += box.Lines.Max(l => l.Rebounds) / (double)total; n++;
            }
        }
        return share / n;
    }

    [Fact]
    public void The_top_rebounder_takes_a_smaller_share_than_before()
    {
        double now = TopShare(EngineConfig.Default, 120);
        double old = TopShare(new EngineConfig { ReboundSharePower = 2.0 }, 120);
        _out.WriteLine($"top rebounder's share of his club's boards: power 2.0 {old:P1}, now {now:P1}");
        Assert.True(now < old - 0.015, $"now {now:P1}, old {old:P1}");
        Assert.True(now > 0.18, $"now {now:P1}: the best rebounder must still lead");
    }
}
