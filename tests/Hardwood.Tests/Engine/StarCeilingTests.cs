using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>H615 + H616 (run 464). H615: from season two, big men who grew to CA 180+ scored 34–38 a game on 23–25 shots
/// (Duren 36.3, Jokić 36.6), because a league star's shot weight doubled at CA 175 (<see cref="EngineConfig.StarAbilityCap"/>
/// 1.0) and a big turns those shots into .600 at the rim. The star term now tops out at 0.7. H616: computer clubs won 70+
/// in 5 of 12 real-world seasons; a club with the top seed all but won now rests its three best some nights to the end of
/// the regular season (<see cref="Lineups.Coasts"/>), as real top seeds do.</summary>
public sealed class StarCeilingTests
{
    private readonly ITestOutputHelper _out;
    public StarCeilingTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_league_star_s_shot_weight_tops_out_lower()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(0.7, cfg.StarAbilityCap);
        var p = new Player { FirstName = "A", LastName = "B", CurrentAbility = 190 };
        Assert.Equal(0.7, GameSimulator.StarTermOf(cfg, p), 6);
        p.CurrentAbility = 165;
        Assert.Equal(0.5, GameSimulator.StarTermOf(cfg, p), 6);   // below the ceiling, as before
        p.CurrentAbility = 150;
        Assert.Equal(0.0, GameSimulator.StarTermOf(cfg, p), 6);
    }

    [Fact]
    public void A_club_coasts_only_late_and_far_ahead()
    {
        var cfg = EngineConfig.Default;
        Assert.True(Lineups.Coasts(40, 10, cfg));    // 50 games, .800
        Assert.True(Lineups.Coasts(38, 12, cfg));    // .760
        Assert.False(Lineups.Coasts(37, 13, cfg));   // .740
        Assert.False(Lineups.Coasts(45, 4, cfg));    // 49 games: too early
        Assert.False(Lineups.Coasts(30, 0, cfg));
    }

    [Fact]
    public void A_coasting_club_rests_its_best_men_on_its_marked_nights_only()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var cfg = EngineConfig.Default;
        var team = league.Teams.OrderBy(t => t.Id).First(t => t.Roster.Count >= 12);
        foreach (var p in team.Roster) p.Injury = null;
        var healthy = team.Roster.OrderByDescending(p => p.Overall).ToList();
        var top3 = healthy.Take(3).ToHashSet();

        int nights = 0, rested = 0;
        for (var day = new DateOnly(2027, 3, 10); day <= new DateOnly(2027, 4, 13); day = day.AddDays(1))
        {
            team.CoastOn = null;
            var plain = Lineups.Sits(team, healthy, day, cfg);
            Lineups.MarkCoasting(team, 52, 12, day, cfg);
            Assert.Equal(day, team.CoastOn);
            var coast = Lineups.Sits(team, healthy, day, cfg);
            Assert.True(plain.IsSubsetOf(coast));
            Assert.All(coast.Except(plain), p => Assert.Contains(p, top3));
            Assert.True(healthy.Count - coast.Count >= 9);
            if (day.Month == 4) Assert.Empty(plain);                     // April: only a coasting club rests anyone
            nights++; rested += top3.Count(coast.Contains);
            // Another night (a playoff game, the next day) never inherits the mark.
            Assert.Empty(Lineups.Sits(team, healthy, new DateOnly(2027, 4, 20), cfg));
        }
        double share = rested / (3.0 * nights);
        _out.WriteLine($"{team.Abbreviation}: top three rested {rested} of {3 * nights} man-nights ({share:P0})");
        Assert.InRange(share, 0.35, 0.65);

        // A record off the pace clears the night. H571 (run 508): your club coasts too while the rotation is your assistant's,
        // never with minutes of your own.
        var april = new DateOnly(2027, 4, 2);
        Lineups.MarkCoasting(team, 52, 12, april, cfg);
        Lineups.MarkCoasting(team, 45, 19, april, cfg);   // .703
        Assert.Null(team.CoastOn);
        Lineups.MarkCoasting(team, 52, 12, april, cfg);
        var coasting = Lineups.Sits(team, healthy, april, cfg);
        team.Coach = new Coach();
        Assert.Equal(coasting, Lineups.Sits(team, healthy, april, cfg));
        team.DepthChart = new DepthChart { Starters = healthy.Take(5).Select(p => p.Id).ToList(), MinutesTargets = healthy.Take(9).ToDictionary(p => p.Id, _ => 26.0) };
        Assert.Empty(Lineups.Sits(team, healthy, april, cfg));
        team.DepthChart = null;
        team.Coach = null;
        Assert.Empty(Lineups.Sits(team, healthy, april, new EngineConfig { CoastRestChance = 0 }));
    }
}
