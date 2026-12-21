using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.RealWorld;
using Hardwood.Tests.RealWorld;
using Xunit;

namespace Hardwood.Tests.Engine;

/// <summary>H609 + H599 (run 465). H609: steals followed star power: 9-17 men averaged 2.0+ a game (real about 3), and
/// Brunson 2.1 (real under 1), because a real star's steal rating was dealt by his overall ability (17-20) and the thief was
/// drawn by that rating squared. A real player's steal rating now comes from his real steal rate with the ability tie taken
/// out (<see cref="RealPlayers.StealAbilityPull"/>), and the thief is drawn more by his gamble tendency (from his real steal
/// rate). H599: 11-12 steal games came every few seasons; each steal a man already has tonight lowers his share of the next
/// (<see cref="EngineConfig.StealRepeatDecay"/>).</summary>
[Collection(NamePackCollection.Name)]
public sealed class StealSpreadTests
{
    private static Player Man(int steal, int gamble)
    {
        var p = new Player { FirstName = "A", LastName = "B", CurrentAbility = 150 };
        p.Attributes[Attr.Steal] = steal;
        p.Tendencies.GambleSteals = gamble;
        return p;
    }

    [Fact]
    public void A_specialist_out_steals_a_scorer_with_quicker_hands_and_a_hot_night_cools()
    {
        var cfg = EngineConfig.Default;
        var stopper = Man(16, 55);   // a Daniels-type: real 2.4 steals per 36
        var scorer = Man(18, 28);    // a Brunson-type: real under 1
        Assert.True(GameSimulator.ThiefWeight(stopper, 0, cfg) > 1.5 * GameSimulator.ThiefWeight(scorer, 0, cfg));
        // The old pick (rating squared, gamble once) gave the scorer the edge.
        var old = EngineConfig.Default; old.StealRatingPower = 2; old.StealGamblePower = 1; old.StealRepeatDecay = 1;
        Assert.True(GameSimulator.ThiefWeight(scorer, 0, old) > GameSimulator.ThiefWeight(stopper, 0, old));
        // Four steals tonight: his next is a quarter as likely as his first.
        Assert.InRange(GameSimulator.ThiefWeight(stopper, 4, cfg) / GameSimulator.ThiefWeight(stopper, 0, cfg), 0.2, 0.3);
    }

    [Fact]
    public void College_and_forty_minute_games_keep_the_old_pick()
    {
        foreach (var rules in new[] { Rules.College, Rules.Fiba, Rules.FibaNational })
        {
            var c = EngineConfig.Default.For(rules);
            Assert.Equal(EngineConfig.OutsideNbaStealWeights, (c.StealRatingPower, c.StealGamblePower, c.StealRepeatDecay));
        }
        Assert.Equal(5.0, EngineConfig.Default.For(Rules.Nba).StealGamblePower);
        // A 48-minute game that takes For's clone path (a neutral floor) keeps the pros' pick.
        Assert.Equal(5.0, EngineConfig.Default.For(Rules.Nba with { NeutralSite = true }).StealGamblePower);
    }

    [Fact]
    public void Real_hands_belong_to_the_real_thieves_not_the_best_scorers()
    {
        try
        {
            var league = RealCheck.Build(2026);
            var all = league.Teams.SelectMany(t => t.Roster).GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
            int St(string n) => all[n].Attributes[Attr.Steal];
            Assert.True(St("Dyson Daniels") >= St("Jalen Brunson") + 3, $"Daniels {St("Dyson Daniels")} v Brunson {St("Jalen Brunson")}");
            Assert.True(St("Alex Caruso") > St("Luka Dončić"), $"Caruso {St("Alex Caruso")} v Dončić {St("Luka Dončić")}");
            // The ten best players no longer all sit at 17-20.
            var stars = league.Teams.Take(30).SelectMany(t => t.Roster).OrderByDescending(p => p.CurrentAbility).Take(10).ToList();
            Assert.True(stars.Count(p => p.Attributes[Attr.Steal] >= 17) <= 4,
                string.Join(", ", stars.Select(p => $"{p.LastName} {p.Attributes[Attr.Steal]}")));
        }
        finally { Brand.Real = false; }
    }

    /// <summary>H656 (run 507): over eight seasons on seed 77 the men at 2.0+ steals rose 2 → 14, all made-up: a made-up
    /// player's steal rating was dealt by his ability, and every summer's growth added to it, so the made-up stars who
    /// replaced the real ones became the thieves. Above CA 130 a made-up body's hands stay at CA 130's level.</summary>
    [Fact]
    public void A_made_up_star_is_dealt_the_hands_of_a_CA_130_man()
    {
        double Avg(int ca, bool real)
        {
            var gen = new Hardwood.Core.Generation.PlayerGenerator(new Rng(656), 1) { StealFollowsAbility = real };
            return Enumerable.Range(0, 400).Average(_ => (double)gen.Generate(Position.SG, ca, 24, new DateOnly(2026, 10, 1)).Attributes[Attr.Steal]);
        }
        double at130 = Avg(130, false), at180 = Avg(180, false);
        Assert.InRange(at180 - at130, -0.6, 0.6);
        Assert.True(Avg(180, true) > at130 + 2, "a real body keeps the ability-led rating that ShapeDefence then reshapes");
        Assert.True(Avg(100, false) < at130 - 1, "below CA 130 the hands still follow ability");
    }

    [Fact]
    public void A_summer_s_growth_above_CA_130_adds_nothing_to_the_hands()
    {
        int gained = 0, below = 0, others = 0;
        var dev = new Hardwood.Core.Season.DevelopmentEngine(new Rng(507));
        var gen = new Hardwood.Core.Generation.PlayerGenerator(new Rng(9), 1);
        for (int i = 0; i < 200; i++)
        {
            var high = gen.Generate(Position.PG, 140, 23, new DateOnly(2026, 10, 1));
            high.PotentialAbility = 200;
            int st = high.Attributes[Attr.Steal], pd = high.Attributes[Attr.PerimeterDefense];
            dev.Nudge(high, 20, 23);
            gained += high.Attributes[Attr.Steal] - st;
            others += high.Attributes[Attr.PerimeterDefense] - pd;

            var low = gen.Generate(Position.PG, 90, 20, new DateOnly(2026, 10, 1));
            low.PotentialAbility = 200;
            int st2 = low.Attributes[Attr.Steal];
            dev.Nudge(low, 20, 20);
            below += low.Attributes[Attr.Steal] - st2;
        }
        Assert.InRange(gained, -60, 0);   // the anchor may trim a little when mental growth runs ahead
        Assert.True(others > 200, $"perimeter defence still grows ({others})");
        Assert.True(below > 200, $"below the cap the hands grow ({below})");
    }
}
