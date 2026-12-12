using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests.Engine;

/// <summary>D92 A (Danny's note `danny-elite-growth-dec12`): a pro with good minutes, average staff and professionalism reaches
/// about 90% of his potential by 26-27; a bench player falls short, so busts stay possible.</summary>
public class ProGrowthTests
{
    private static double ClosedBy27(double mpg, int prof, int pa = 188, int from = 135)
    {
        var league = new WorldGenerator(new Rng(413)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var p = league.Teams.SelectMany(t => t.Roster).First(x => !Hardwood.Core.People.Personalities.IsLateBloomer(x));
        p.Hidden.Professionalism = prof;
        p.CurrentAbility = from; p.PotentialAbility = pa;
        double ca = from;
        for (int age = 22; age <= 26; age++)
        {
            p.CurrentAbility = (int)Math.Round(ca);
            var (g, d) = DevelopmentEngine.Expected(p, age, mpg, 10);
            ca += g - d;
        }
        return (ca - from) / (pa - from);
    }

    [Fact]
    public void A_starter_closes_about_ninety_percent_of_the_gap_by_27()
    {
        double starter = ClosedBy27(32, 10);
        Assert.InRange(starter, 0.88, 0.97);
        // Talent counts: a potential-168 starter closes less of his gap than a potential-188 one.
        Assert.InRange(ClosedBy27(32, 10, 168, 125), 0.74, 0.86);
    }

    [Fact]
    public void Bench_minutes_and_low_professionalism_still_fall_short()
    {
        Assert.True(ClosedBy27(10, 10) < 0.85, $"bench {ClosedBy27(10, 10):0.00}");
        Assert.True(ClosedBy27(0, 4) < 0.70, $"unused, unprofessional {ClosedBy27(0, 4):0.00}");
        Assert.True(ClosedBy27(32, 10) - ClosedBy27(10, 10) >= 0.10);
    }

    [Fact]
    public void Growth_stops_at_29()
    {
        Assert.Equal(0.0, new DevelopmentConfig().GapShare(29));
        Assert.True(new DevelopmentConfig().GapShare(22) > new DevelopmentConfig().GapShare(26));
        var cfg = new DevelopmentConfig();
        Assert.Equal(0.85, cfg.TalentFactor(120));
        Assert.Equal(1.4, cfg.TalentFactor(200));
        Assert.True(cfg.TalentFactor(180) > 1.15 && cfg.TalentFactor(180) < 1.3);
    }

    [Fact]
    public void No_summer_closes_more_than_the_cap()
    {
        var league = new WorldGenerator(new Rng(413)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var p = league.Teams.SelectMany(t => t.Roster).First();
        p.Hidden.Professionalism = 20; p.CurrentAbility = 130; p.PotentialAbility = 195;
        var (g, _) = DevelopmentEngine.Expected(p, 24, 40, 25);
        Assert.True(g <= 65 * new DevelopmentConfig().MaxGapClosed + 1e-9, $"{g:0.0}");
    }
}
