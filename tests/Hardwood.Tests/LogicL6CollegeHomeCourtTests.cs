using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run L6 (H1080): a college arena is worth, in the games you play, the points its page says. The page and the quick results said 3.3
/// on average; the full engine, which plays every game of a program you coach, gave about 1.6.</summary>
public class LogicL6CollegeHomeCourtTests
{
    private readonly ITestOutputHelper _out;
    public LogicL6CollegeHomeCourtTests(ITestOutputHelper output) => _out = output;

    /// <summary>Every pair plays at both places, so how good the two sides are cancels and what is left is the floor.</summary>
    [Fact]
    public void The_full_engine_plays_the_points_the_arena_page_says()
    {
        var (_, world) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        var cw = world.College!; var all = cw.Programs.ToList();
        var sim = new GameSimulator(); var rng = new Rng(606);
        const int pairs = 4000;
        double edge = 0, page = 0;
        for (int i = 0; i < pairs; i++)
        {
            var a = all[rng.Next(all.Count)]; var b = all[rng.Next(all.Count)];
            if (a == b) { i--; continue; }
            foreach (var (home, away) in new[] { (a, b), (b, a) })
            {
                var g = new CollegeGame { Stage = "Non-conference", HomeId = home.Id, AwayId = away.Id };
                var r = sim.Simulate(home, away, cw.GameRules(g), rng.NextULong());
                edge += r.Home.Points - r.Away.Points; page += cw.HomeCourtPoints(home.Id);
            }
        }
        edge /= 2 * pairs; page /= 2 * pairs;
        _out.WriteLine($"home edge played {edge:0.00}, said {page:0.00}");
        Assert.InRange(edge, page - 0.5, page + 0.5); // the standard error is about 0.1; before, it was 1.7 short
    }

    [Fact]
    public void A_neutral_court_and_the_pros_are_as_they_were()
    {
        var cfg = new EngineConfig();
        foreach (var rules in new[] { Rules.CollegeNeutral, Rules.CollegeMadness, Rules.FibaNational })
            Assert.Equal((0.0, 0.0), (cfg.For(rules).HomeLogit, cfg.For(rules).AwayLogit));
        foreach (var rules in new[] { Rules.Nba, Rules.Fiba, GameSession.WindowRules })
            Assert.Equal((cfg.HomeLogit, 0.0), (cfg.For(rules).HomeLogit, cfg.For(rules).AwayLogit));
    }
}
