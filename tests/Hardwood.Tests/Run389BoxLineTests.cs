using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 389 (H394, approved by Danny #1613; panel: Priya, hunt 64): the NBA's possessions were too clean and its
/// scoring sat with too many first options. A team turned it over 12.9-13.1 times a game (real 2024-25 about 14.6) and
/// grabbed 9.4-9.7 offensive rebounds (about 11.3); 5-10 players a season averaged 28+ (real 3-7), several of them a thin
/// team's best scorer. The pros' turnover and offensive-rebound bases went up. A lower shot-share cap was tried and left
/// out (it cut first-season 28+ scorers but not over ten seasons, and loosened standings against real wins). College keeps
/// the numbers it was tuned on.</summary>
public sealed class Run389BoxLineTests
{
    private readonly ITestOutputHelper _out;
    public Run389BoxLineTests(ITestOutputHelper output) => _out = output;

    private sealed record Line(double Turnovers, double OReb, double DReb, double Points, double Steals);

    private static Line Measure(int games, EngineConfig cfg, Rules rules)
    {
        var l = new WorldGenerator(new Rng(23)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var sim = new GameSimulator(cfg);
        var rng = new Rng(91);
        double tov = 0, oreb = 0, dreb = 0, pts = 0, stl = 0;
        for (int g = 0; g < games; g++)
        {
            var h = l.Teams[rng.Next(l.Teams.Count)]; var a = l.Teams[rng.Next(l.Teams.Count)];
            if (a == h) a = l.Teams[(l.Teams.IndexOf(h) + 1) % l.Teams.Count];
            var r = sim.Simulate(h, a, rules, (ulong)(7000 + g));
            foreach (var b in new[] { r.Home, r.Away })
            { tov += b.Turnovers; oreb += b.OReb; dreb += b.Lines.Sum(x => x.DReb); pts += b.Points; stl += b.Lines.Sum(x => x.Steals); }
        }
        double n = games * 2.0;
        return new(tov / n, oreb / n, dreb / n, pts / n, stl / n);
    }

    private static EngineConfig Old() => new()
    {
        TurnoverBase = 0.118, OffensiveReboundBase = 0.205, HalfCourtStretch = 1.0, LiveBallClock = 0,
    };
    /// <summary>D84 B (run 409): the bases were tuned at the pace D83 kept (the stretch on); a per-game count rises with the
    /// 48-minute game's extra possessions, so this check reads the rates at that pace. D91 C (run 412): the clock through the
    /// live ball off too (it was not charged when the bases were tuned).</summary>
    private static EngineConfig Tuned() => new() { HalfCourtStretch = 1.0, LiveBallClock = 0 };

    [Fact]
    public void The_pros_turn_it_over_and_crash_the_glass_at_real_levels()
    {
        var now = Measure(200, Tuned(), Rules.Nba);
        var old = Measure(200, Old(), Rules.Nba);
        _out.WriteLine($"old: TOV {old.Turnovers:0.0} OREB {old.OReb:0.0} DREB {old.DReb:0.0} STL {old.Steals:0.0} PTS {old.Points:0.0}");
        _out.WriteLine($"now: TOV {now.Turnovers:0.0} OREB {now.OReb:0.0} DREB {now.DReb:0.0} STL {now.Steals:0.0} PTS {now.Points:0.0}");
        Assert.True(now.Turnovers > old.Turnovers + 1.0, $"turnovers {old.Turnovers:0.0} → {now.Turnovers:0.0}");
        Assert.True(now.OReb > old.OReb + 1.0, $"offensive rebounds {old.OReb:0.0} → {now.OReb:0.0}");
        Assert.InRange(now.Turnovers, 13.5, 16.0);
        Assert.InRange(now.OReb, 10.2, 12.8); // H271 + H581 (run 443): more threes, more long misses at this faster pace (12.6)
        Assert.InRange(now.Points, 105, 120); // scoring stays in the NBA's band at the tuned pace (D84 B adds about 8%)
        // D91 C (run 412, review): the engine as it ships (real trip timing, the clock through the live ball) is back at
        // the NBA's possessions, so its rates and scoring sit in the same bands.
        var shipped = Measure(200, new EngineConfig(), Rules.Nba);
        _out.WriteLine($"shipped: TOV {shipped.Turnovers:0.0} OREB {shipped.OReb:0.0} PTS {shipped.Points:0.0}");
        Assert.InRange(shipped.Turnovers, 13.5, 16.0);
        Assert.InRange(shipped.OReb, 10.2, 12.5);
        Assert.InRange(shipped.Points, 105, 120);
    }

    [Fact]
    public void College_keeps_the_numbers_it_was_tuned_on()
    {
        var d = EngineConfig.Default;
        Assert.Equal(0.134, d.TurnoverBase, 3);
        Assert.Equal(0.245, d.OffensiveReboundBase, 3);
        var col = d.For(Rules.College);
        Assert.Equal(0.118 + Rules.College.TurnoverShift, col.TurnoverBase, 6);
        Assert.Equal(0.205 + Rules.College.OffRebShift, col.OffensiveReboundBase, 6);
        foreach (var r in new[] { Rules.CollegeNeutral, Rules.CollegeMadness })
            Assert.Equal(col.TurnoverBase, d.For(r).TurnoverBase, 6);
        // A college game plays exactly as it did: the old settings give the same box score.
        var l = new WorldGenerator(new Rng(5)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var a = new GameSimulator().Simulate(l.Teams[0], l.Teams[1], Rules.College, 99);
        var b = new GameSimulator(Old()).Simulate(l.Teams[0], l.Teams[1], Rules.College, 99);
        Assert.Equal((a.Home.Points, a.Away.Points, a.Home.Turnovers, a.Away.OReb), (b.Home.Points, b.Away.Points, b.Home.Turnovers, b.Away.OReb));
        var m1 = new GameSimulator().Simulate(l.Teams[2], l.Teams[3], Rules.CollegeMadness, 7);
        var m2 = new GameSimulator(Old()).Simulate(l.Teams[2], l.Teams[3], Rules.CollegeMadness, 7);
        Assert.Equal((m1.Home.Points, m1.Away.Points, m1.Home.Turnovers), (m2.Home.Points, m2.Away.Points, m2.Home.Turnovers));
        // The pros and FIBA clubs take the new ones.
        Assert.Equal(0.134, d.For(Rules.Fiba).TurnoverBase, 6);
    }
}
