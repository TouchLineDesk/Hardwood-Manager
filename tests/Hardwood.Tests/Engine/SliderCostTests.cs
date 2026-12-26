using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>#1350 (approved by Danny, #1612): the offensive glass and defensive aggression sliders cost nothing, so 100 was
/// simply better than 50 (about +2.1 and +1.5 net points per 100, `hardwood slidercost`). Now crashing the glass leaves fewer
/// men back (the other side runs out more often, and its first shot after a defensive rebound is more open; at 0 the
/// reverse), and aggression fouls more (at 0, fewer). Both ends of each slider now cost a little against the middle for an
/// average club, so where to set them depends on the roster and the opponent.</summary>
public sealed class SliderCostTests
{
    private readonly ITestOutputHelper _out;
    public SliderCostTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_prices_are_set_and_the_guide_states_them()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(0.18, cfg.RunOutShare, 9);
        Assert.Equal(0.15, cfg.GlassRunOut, 9);
        Assert.Equal(3.0, cfg.GlassBackEdge, 9);
        Assert.Equal(0.3, cfg.AggressionFouls, 9);

        string glass100 = TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, 100);
        Assert.Contains("about +5 offensive rebounds per 100", glass100);
        Assert.Contains("The price: they run out on about 33%", glass100);
        Assert.DoesNotContain("doesn't change", glass100);
        Assert.Contains("The gain: they run out on about 4%", TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, 0));
        Assert.Contains("They run out on about 18%", TacticsGuide.SliderLine(TacticsGuide.Slider.CrashGlass, 50));

        string agg100 = TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 100);
        Assert.Contains("about +1.7 turnovers forced per 100 possessions", agg100);
        Assert.Contains("about 30% more fouls", agg100);
        Assert.DoesNotContain("doesn't change", agg100);
        Assert.Contains("about 30% fewer fouls", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 0));
        Assert.Contains("Your usual fouls", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 50));
        // College sets its own prices (its pressure forces almost twice the turnovers).
        var college = cfg.For(Rules.College);
        Assert.Equal(0.45, college.AggressionFouls, 9);
        Assert.Equal(2.2, college.GlassBackEdge, 9);
        Assert.Contains("about 45% more fouls", TacticsGuide.SliderLine(TacticsGuide.Slider.Aggression, 100, college: true));
    }

    private sealed record Ends(double Low, double Mid, double High, double LowFouls, double HighFouls, double LowAllowed, double HighAllowed);

    /// <summary>Twenty-four pairings from a fresh world, each club playing its own tactic with one slider at 0, 50 and 100 (paired
    /// seeds, copies: no injuries carry).</summary>
    private static Ends Measure(bool glass, EngineConfig cfg, int games = 40)
    {
        var s = GameSession.NewGame(2026, 11, null);
        var teams = s.League.Teams;
        var net = new double[3]; var fouls = new double[3]; var allowed = new double[3];
        int[] values = { 0, 50, 100 };
        int n = 0;
        // D91 C (run 412): twelve pairings of 60 (was six of 120): one club's own way of crashing swung the six-pairing
        // mean by about a point (the CLI's 128 pairings: glass 100 v 50 +0.35 before the live-ball clock, +0.25 after).
        // Run 551: twenty-four of 40. Twelve still left a standard error of about 0.6 on each end, and the bounds below sit about one
        // from the true values (the CLI's 128 pairings: aggression 0 v 50 -0.59, 100 v 50 -0.47, standard error 0.2).
        for (int i = 0; i < 24; i++)
        {
            var us = teams[(i * 5 + i / 6) % teams.Count]; var opp = teams[(i * 5 + 7 + i / 6) % teams.Count];
            var lines = values.Select(v =>
            {
                var t = TacticProjection.Clone(us.Tactic);
                t.Auto = false; t.AssistantPlans = false; t.HalftimeAdjust = false;
                if (glass) t.CrashGlass = v; else t.DefensiveAggression = v;
                return TacticProjection.Project(us, t, opp, Rules.Nba, null, games, cfg);
            }).ToList();
            if (lines.Any(l => l == null)) continue;
            for (int k = 0; k < 3; k++) { net[k] += lines[k]!.Net; fouls[k] += lines[k]!.Fouls; allowed[k] += lines[k]!.AllowedPer100; }
            n++;
        }
        Assert.True(n >= 20, $"only {n} pairings played");
        return new Ends(net[0] / n, net[1] / n, net[2] / n, fouls[0] / n, fouls[2] / n, allowed[0] / n, allowed[2] / n);
    }

    [Fact]
    public void Crashing_the_glass_costs_run_outs_and_getting_back_pays()
    {
        var now = Measure(glass: true, EngineConfig.Default);
        var free = Measure(glass: true, new EngineConfig { GlassRunOut = 0, GlassBackEdge = 0, AggressionFouls = 0 });
        _out.WriteLine($"glass net v 50: free 0 {free.Low - free.Mid:+0.00;-0.00}, 100 {free.High - free.Mid:+0.00;-0.00} · now 0 {now.Low - now.Mid:+0.00;-0.00}, 100 {now.High - now.Mid:+0.00;-0.00} · allowed per 100 at 0/100 {now.LowAllowed:0.0}/{now.HighAllowed:0.0}");
        // The price is paid in points allowed: crashing at 100 gives up clearly more than at 0, and more than it used to.
        Assert.True(now.HighAllowed - now.LowAllowed > free.HighAllowed - free.LowAllowed + 2,
            $"allowed 0→100: now {now.HighAllowed - now.LowAllowed:0.0}, free {free.HighAllowed - free.LowAllowed:0.0}");
        // 100 is no longer a free lunch, and 0 no longer a plain loss.
        // Run 443 (H271 + H581): with the cooler stars a free press is worth less (+1.5 → +0.8), so the price takes less
        // off it (0.82 → 0.26); the margin was 1 point.
        Assert.True(now.High - now.Mid < free.High - free.Mid - 0.4, $"100 v 50: now {now.High - now.Mid:0.00}, free {free.High - free.Mid:0.00}");
        Assert.True(now.High - now.Mid < 1.0, $"100 v 50: {now.High - now.Mid:0.00}");
        Assert.True(now.Low - now.Mid > -1.2, $"0 v 50: {now.Low - now.Mid:0.00}");
    }

    [Fact]
    public void Pressure_costs_fouls_and_sitting_back_saves_them()
    {
        var now = Measure(glass: false, EngineConfig.Default);
        var free = Measure(glass: false, new EngineConfig { GlassRunOut = 0, GlassBackEdge = 0, AggressionFouls = 0 });
        _out.WriteLine($"aggression net v 50: free 0 {free.Low - free.Mid:+0.00;-0.00}, 100 {free.High - free.Mid:+0.00;-0.00} · now 0 {now.Low - now.Mid:+0.00;-0.00}, 100 {now.High - now.Mid:+0.00;-0.00} · fouls 0/100 {now.LowFouls:0.0}/{now.HighFouls:0.0}");
        Assert.True(now.HighFouls > now.LowFouls * 1.4, $"fouls 0/100: {now.LowFouls:0.0}/{now.HighFouls:0.0}");
        Assert.True(Math.Abs(free.HighFouls - free.LowFouls) < 1.5, $"free fouls 0/100: {free.LowFouls:0.0}/{free.HighFouls:0.0}");
        // Run 443 (H271 + H581): with the cooler stars a free press is worth less (+1.5 → +0.8), so the price takes less
        // off it (0.82 → 0.26); the margin was 1 point.
        Assert.True(now.High - now.Mid < free.High - free.Mid - 0.4, $"100 v 50: now {now.High - now.Mid:0.00}, free {free.High - free.Mid:0.00}");
        Assert.True(now.High - now.Mid < 1.0, $"100 v 50: {now.High - now.Mid:0.00}");
        Assert.True(now.Low - now.Mid > -1.2, $"0 v 50: {now.Low - now.Mid:0.00}");
    }
}
