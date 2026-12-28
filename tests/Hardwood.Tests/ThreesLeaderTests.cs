using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 19 (#255): the season threes leader averaged 424-514 (seasons up to 618; NBA 240-402). The engine now bends the
/// three-point tendency above 45, counts shooting skill on threes at 0.75 and runs a shooter off the line after eight
/// attempts in a game. Run 20 (#259, Danny's D15 B) loosened it a little (0.7 above the knee, skill share 0.85, nine
/// attempts before the run-off), so the leader makes about 350-395 and the record falls now and then.
/// </summary>
public class ThreesLeaderTests
{
    private static EngineConfig Before()
    {
        var c = new EngineConfig
        {
            ThreeSkillShare = 1.0, ThreeRateKnee = 80, ThreeRateAboveKnee = 1.0, ThreeGameKnee = 0, ThreeGameDecay = 0,
        };
        c.ZoneBaseLogit[3] -= 0.05; c.ZoneBaseLogit[4] -= 0.05;
        // Run 565 (D100): at today's three rate (the pros' has risen twice, 0.30 → 0.3795), so the comparison is the cap alone.
        c.ZoneBaseWeight = new[] { 0.285, 0.19, 0.12, EngineConfig.Default.ZoneBaseWeight[3], EngineConfig.Default.ZoneBaseWeight[4] };
        return c;
    }

    private static (double tpa, double pct, int bigNights) Shooter(EngineConfig cfg)
    {
        cfg.FamiliarityLogit = 0;   // run 463 (K52): measure the cap alone (familiarity moves this 60-game seed's big nights)
        // Run 482 (H666): and without the stretch rule or the shooter's own long-rebound share: the gunner is his club's best
        // player, here in a big role, so those move both sides of the comparison and only blur the cap's effect.
        cfg.StretchRateFrom = 100; cfg.ThreeShooterCrashShare = 1.0;
        var league = new WorldGenerator(new Rng(19)).Generate("Test League", 2026, new DateOnly(2026, 10, 1));
        var home = league.Teams[0];
        var gunner = home.Roster.OrderByDescending(p => p.CurrentAbility).First();
        gunner.Tendencies.ThreePointRate = 80;
        gunner.Attributes[Attr.ThreePoint] = 19; gunner.Attributes[Attr.CatchAndShoot] = 19; gunner.Attributes[Attr.ShotCreation] = 18;
        var sim = new GameSimulator(cfg);
        int att = 0, made = 0, games = 0, big = 0;
        for (int g = 0; g < 60; g++)
        {
            var r = sim.Simulate(home, league.Teams[1 + g % 29], Rules.Nba, 1000UL + (ulong)g);
            var line = r.Home.Lines.First(l => l.Player == gunner);
            if (line.Seconds <= 0) continue;
            games++; att += line.ThreePA; made += line.ThreePM;
            if (line.ThreePM >= 10) big++;
        }
        return (att / (double)games, made / (double)Math.Max(1, att), big);
    }

    [Fact]
    public void An_elite_volume_shooter_takes_and_makes_fewer_threes()
    {
        var before = Shooter(Before());
        var now = Shooter(EngineConfig.Default);
        Assert.True(now.tpa < before.tpa - 1.0, $"3PA a game {before.tpa:0.0} -> {now.tpa:0.0}");
        // Makes a game, as the name says (run 48): his 3P% under the cap is level with before over 480 games (0.399 / 0.401),
        // so comparing percentages over 60 games was a coin flip; the threes he makes is the cap's effect.
        Assert.True(now.tpa * now.pct < before.tpa * before.pct, $"3PM a game {before.tpa * before.pct:0.00} -> {now.tpa * now.pct:0.00}");
        Assert.InRange(now.tpa, 7, 13.5);
        Assert.True(now.bigNights <= before.bigNights);
    }

    [Fact]
    public void The_tendency_knee_leaves_ordinary_shooters_alone()
    {
        var c = EngineConfig.Default;
        Assert.True(c.ThreeRateKnee >= 40);
        Assert.InRange(c.ThreeSkillShare, 0.5, 1.0);
        Assert.True(c.ThreeGameKnee >= 6);
    }
}
