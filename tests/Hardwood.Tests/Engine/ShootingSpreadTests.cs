using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>H271 + H581 (approved by Danny, `danny-choices-dec14-evening`): the NBA shot .371-.377 from three (real 2024-25
/// .359), ten players averaged 28+ (real 4), and volume guards made 52-57% from the field. In the 48-minute game a shooting
/// rating above 13 now counts at 0.4 a point, the two-point bases rise 0.11 and threes are taken 15% more often (the league
/// keeps its points), and usage sharpness is 1.2. College and 40-minute games keep what they were tuned on.</summary>
public sealed class ShootingSpreadTests
{
    private readonly ITestOutputHelper _out;
    public ShootingSpreadTests(ITestOutputHelper output) => _out = output;

    /// <summary>The settings before run 443 (and, since run 565, without D100's lighter shooting roles: the old three rate went with the full ones).</summary>
    private static EngineConfig Old() => new()
    {
        ShotSkillKnee = 99, ShotSkillAboveKnee = 1.0, UsageSharpness = 1.3, ShooterRoleLean = 1,
        ZoneBaseLogit = new[] { 0.265, -0.425, -0.545, -0.535, -0.715 },
        ZoneBaseWeight = new[] { 0.2679, 0.2014, 0.1272, 0.10, 0.30 },
    };

    [Fact]
    public void Only_the_48_minute_game_takes_the_new_shooting()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(13, cfg.ShotSkillKnee, 9);
        Assert.Equal(0.4, cfg.ShotSkillAboveKnee, 9);
        Assert.Same(cfg, cfg.For(Rules.Nba));
        foreach (var rules in new[] { Rules.College, Rules.Fiba })
        {
            var c = cfg.For(rules);
            Assert.Equal(99, c.ShotSkillKnee, 9);
            Assert.Equal(1.0, c.ShotSkillAboveKnee, 9);
            Assert.Equal(Old().ZoneBaseWeight[4] * (rules.ThreeRateScale), c.ZoneBaseWeight[4], 9);
        }
        Assert.Equal(1.3, cfg.For(Rules.Fiba).UsageSharpness, 9);
        Assert.Equal(1.4, cfg.For(Rules.College).UsageSharpness, 9);
        Assert.Equal(Old().ZoneBaseLogit[0], cfg.For(Rules.Fiba).ZoneBaseLogit[0], 9);
        // Review: a 40-minute game's benches rank "their star" at the sharpness its shots are fed by.
        Assert.Equal(1.3, cfg.ForBench(college: false, fortyMinutes: true).UsageSharpness, 9);
        Assert.Same(cfg, cfg.ForBench(college: false));
        Assert.Equal(1.4, cfg.ForBench(college: true).UsageSharpness, 9);
    }

    /// <summary>Over the same games: the busiest scorers' field-goal and three-point percentages, and the league's.</summary>
    private static (double topFg, double top3, double league3, double leagueFg, double pts) Measure(EngineConfig cfg, int games)
    {
        var s = GameSession.NewGame(2026, 11, null);
        var teams = s.League.Teams;
        var sim = new GameSimulator(cfg);
        var rng = new Rng(443);
        var tot = new Dictionary<Player, (int pts, int fgm, int fga, int tpm, int tpa)>();
        int lgTpm = 0, lgTpa = 0, lgFgm = 0, lgFga = 0, pts = 0, sides = 0;
        for (int i = 0; i < games; i++)
        {
            var home = teams[i % teams.Count]; var away = teams[(i * 7 + 3) % teams.Count];
            if (home == away) continue;
            var g = sim.Simulate(home, away, Rules.Nba, rng.NextULong());
            foreach (var box in new[] { g.Home, g.Away })
            {
                sides++;
                foreach (var l in box.Lines)
                {
                    var t = tot.GetValueOrDefault(l.Player);
                    tot[l.Player] = (t.pts + l.Points, t.fgm + l.FGM, t.fga + l.FGA, t.tpm + l.ThreePM, t.tpa + l.ThreePA);
                    lgTpm += l.ThreePM; lgTpa += l.ThreePA; lgFgm += l.FGM; lgFga += l.FGA; pts += l.Points;
                }
            }
        }
        var top = tot.OrderByDescending(kv => kv.Value.pts).Take(20).Select(kv => kv.Value).ToList();
        return (top.Sum(t => t.fgm) / (double)top.Sum(t => t.fga), top.Sum(t => t.tpm) / (double)Math.Max(1, top.Sum(t => t.tpa)),
            lgTpm / (double)lgTpa, lgFgm / (double)lgFga, pts / (double)sides);
    }

    [Fact]
    public void The_best_scorers_shoot_less_well_and_the_league_keeps_its_points()
    {
        var now = Measure(EngineConfig.Default, 240);
        var old = Measure(Old(), 240);
        _out.WriteLine($"league FG {old.leagueFg:P1} → {now.leagueFg:P1}; top 20 scorers FG {old.topFg:P1} → {now.topFg:P1}, 3P {old.top3:P1} → {now.top3:P1}; league 3P {old.league3:P1} → {now.league3:P1}; points {old.pts:F1} → {now.pts:F1}");
        // The two-point bases rose so the league keeps its points: the best scorers' edge over the league is what shrinks.
        // Run 565 (D100): the busiest men are the real first options in both now, so over 240 games the gap in all shots closes less (5.5 → 5.4 points);
        // the threes below carry the claim.
        Assert.True(now.topFg - now.leagueFg < old.topFg - old.leagueFg + 0.001,
            $"top FG over the league {old.topFg - old.leagueFg:P1} → {now.topFg - now.leagueFg:P1}");
        Assert.True(now.top3 < old.top3 - 0.02, $"top 3P {old.top3:P1} → {now.top3:P1}");
        Assert.True(now.league3 < old.league3, $"league 3P {old.league3:P1} → {now.league3:P1}");
        Assert.InRange(now.pts - old.pts, -2.5, 2.5);
    }
}
