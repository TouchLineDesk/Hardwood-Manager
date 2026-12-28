using Hardwood.Core;
using Hardwood.Core.Audit;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>H453 (approved by Danny, #1613): the wrong men were the first option. A player's default role is his best
/// attribute fit, and its usage multiplier decided his shots outright: Embiid, Adebayo and Vučević fit Rim Protector best
/// (usage 0.5) and took 7-10 shots per 36 against a real 16-20, while guards who fit Scoring Guard (1.25) outshot the
/// clubs' real first options. Shot creation, the one rating that tracks real volume, now leads a player's own usage and
/// the role leans rather than dictates. Measured against Basketball-Reference's shots per 36.</summary>
public sealed class FirstOptionTests
{
    private readonly ITestOutputHelper _out;
    public FirstOptionTests(ITestOutputHelper output) => _out = output;

    private static FirstOptionCheck.Result Season(ulong seed, EngineConfig cfg)
    {
        var (league, _) = RealWorldData.NewWorld(seed, 2026);
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        var games = new SeasonSimulator(rng, cfg).Run(league, schedule).RegularSeason;
        var tot = new Dictionary<Player, (int g, int fga, double min, Team team)>();
        foreach (var g in games)
        foreach (var box in new[] { g.Home, g.Away })
        foreach (var l in box.Lines.Where(l => l.Seconds > 0))
        {
            var t = tot.GetValueOrDefault(l.Player);
            tot[l.Player] = (t.g + 1, t.fga + l.FGA, t.min + l.Minutes, box.Team);
        }
        var real = RealPlayers.Rate().ToDictionary(r => r.Line.Name, r => r);
        return FirstOptionCheck.Measure(tot.Select(kv => (kv.Key, kv.Value.g, kv.Value.fga, kv.Value.min, kv.Value.team)).ToList(), real);
    }

    [Fact]
    public void A_real_season_gives_the_shots_to_the_men_who_take_them_in_real_life()
    {
        // D84 B (run 409): both at the pace this was tuned on (the stretch on; D91 C, run 412: no live-ball clock), so only
        // who shoots differs. D90 (run 427): and at the injury days it was tuned on, since longer absences reshuffle rotations.
        // H615 (run 464): and at the star ceiling it was tuned on (1.0) with no coasting nights, so the comparison is still only about who shoots.
        var now = Season(31, new EngineConfig { StarAbilityCap = 1.0, CoastRestChance = 0, HalfCourtStretch = 1.0, LiveBallClock = 0, InjuryDaysScale = 1.0, SevereInjuryDaysScale = 1.0 });
        var old = Season(31, new EngineConfig { StarAbilityCap = 1.0, CoastRestChance = 0, ShotCreationUsageWeight = 1.2, RoleUsagePower = 1.0, HalfCourtStretch = 1.0, LiveBallClock = 0, InjuryDaysScale = 1.0, SevereInjuryDaysScale = 1.0 });
        _out.WriteLine($"old: same {old.Same}/{old.Clubs}, top two {old.InRealTopTwo}, r {old.Correlation:F2}, club order {old.RankCorrelation:F2}");
        _out.WriteLine($"now: same {now.Same}/{now.Clubs}, top two {now.InRealTopTwo}, r {now.Correlation:F2}, club order {now.RankCorrelation:F2}");
        foreach (var m in now.Misses) _out.WriteLine("miss " + m);
        // D100 (run 565): each real player has his own shot habit now, which lifts the old rule too (0.89 on this seed, 0.93 now), so ask for the level and a smaller margin.
        Assert.True(now.Correlation >= 0.88 && now.Correlation > old.Correlation + 0.02, $"shots per 36 r {old.Correlation:F2} → {now.Correlation:F2}");
        // Run 551: the margin over the old rule was 0.04. With real players' other ratings set from their own rates the old rule
        // orders a club better too (0.71 on this seed), so ask for the level itself and that the rule still doesn't lose to it.
        Assert.True(now.RankCorrelation >= 0.70 && now.RankCorrelation > old.RankCorrelation, $"club order r {old.RankCorrelation:F2} → {now.RankCorrelation:F2}");
        Assert.True(now.InRealTopTwo >= now.Clubs - 5, $"first option in the real top two at {now.InRealTopTwo} of {now.Clubs}");
    }

    [Fact]
    public void A_role_leans_the_shots_and_still_moves_them()
    {
        var cfg = EngineConfig.Default;
        var big = new Player { FirstName = "Test", LastName = "Big", PrimaryPosition = Position.C, CurrentAbility = 140 };
        foreach (var a in AttrInfo.All) big.Attributes[a] = 14;
        double post = GameSimulator.ShotWeightOf(cfg, Role.PostScorer, big, false, 1.0);
        double rim = GameSimulator.ShotWeightOf(cfg, Role.RimProtector, big, false, 1.0);
        Assert.InRange(post / rim, 1.4, 1.6);   // was 2.2: a coach's role is a lean, not a whole game
        // The shot creator takes more shots than the same player without it, whatever role he holds.
        var creator = new Player { FirstName = "Test", LastName = "Creator", PrimaryPosition = Position.C, CurrentAbility = 140 };
        foreach (var a in AttrInfo.All) creator.Attributes[a] = 14;
        creator.Attributes[Attr.ShotCreation] = 19;
        Assert.True(GameSimulator.ShotWeightOf(cfg, Role.RimProtector, creator, false, 1.0) > rim * 1.2);
    }
}
