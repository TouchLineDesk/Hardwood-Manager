using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.Persistence;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.RealWorld;

/// <summary>
/// D100 (run 565, H822): a role player given a starter's minutes keeps his own shot rate. Luke Kornet (7 real shots per 36) took 11, because
/// the engine shared the shots by how good a man is.
/// </summary>
[Collection(NamePackCollection.Name)]
public class Run565ShotHabitTests
{
    private readonly ITestOutputHelper _out;
    public Run565ShotHabitTests(ITestOutputHelper output) => _out = output;

    private static Dictionary<string, RealRating> Rated() => RealPlayers.Rate().GroupBy(r => r.Line.Name).ToDictionary(g => g.Key, g => g.First());

    [Theory]
    [InlineData(31UL)]
    [InlineData(2026UL)]
    public void Real_players_have_their_own_habit_and_made_up_ones_the_usual(ulong seed)
    {
        try
        {
            var league = RealCheck.Build(seed);
            var rated = Rated();
            var all = league.Teams.SelectMany(t => t.Roster).ToList();
            var real = all.Where(p => rated.ContainsKey(p.Name)).ToList();
            Assert.All(all.Except(real), p => Assert.Equal(Tendencies.NormalShotHabit, p.Tendencies.ShotHabit));
            // About the usual on average, so real men and the made-up ones who join them later share the ball fairly.
            Assert.InRange(real.Average(p => (double)p.Tendencies.ShotHabit), 85, 115);
            Player Man(string n) => real.First(p => p.Name == n);
            Assert.True(Man("Luke Kornet").Tendencies.ShotHabit < 85, $"Kornet {Man("Luke Kornet").Tendencies.ShotHabit}");
            Assert.True(Man("Luke Kennard").Tendencies.ShotHabit < 90, $"Kennard {Man("Luke Kennard").Tendencies.ShotHabit}");
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void The_habit_scales_his_shots_and_leaves_the_coach_his_levers()
    {
        try
        {
            var p = RealCheck.Build(31).Teams[0].Roster[0];
            var cfg = EngineConfig.Default;
            p.Tendencies.ShotHabit = 100;
            double usual = GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1), glue = GameSimulator.ShotWeightOf(cfg, Role.GlueGuy, p, false, 1);
            p.Tendencies.ShotHabit = 50;
            Assert.Equal(usual / 2, GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1), 6);
            Assert.Equal(usual / glue, GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1) / GameSimulator.ShotWeightOf(cfg, Role.GlueGuy, p, false, 1), 6);
            // Better ratings still bring more shots.
            double before = GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1);
            p.Attributes[Attr.ShotCreation] = 20; p.CurrentAbility = 175;
            Assert.True(GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1) > before);
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void A_fading_star_doesnt_lose_his_shots_twice()
    {
        // Review of PR #666: his habit was set beside the star bonus, which goes when he drops below the star line.
        try
        {
            var p = RealCheck.Build(31).Teams.SelectMany(t => t.Roster).First(x => x.Name == "Jamal Murray");
            var cfg = EngineConfig.Default;
            int was = p.CurrentAbility, habit = p.Tendencies.ShotHabit;
            Assert.True(habit < 80 && GameSimulator.StarTermOf(cfg, p) > 0.1, $"CA {was}, habit {habit}");
            double before = GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1);
            p.CurrentAbility = 141;
            DevelopmentEngine.KeepShots(p, was);
            Assert.InRange(GameSimulator.ShotWeightOf(cfg, Role.ScoringGuard, p, false, 1) / before, 0.97, 1.03);   // (his ratings, which fall too, are left alone here)
            // From there on his ratings do it; growing never moves it; a role player's stays.
            int now = p.Tendencies.ShotHabit;
            p.CurrentAbility = 130; DevelopmentEngine.KeepShots(p, 141); Assert.Equal(now, p.Tendencies.ShotHabit);
            p.CurrentAbility = 170; DevelopmentEngine.KeepShots(p, 130); Assert.Equal(now, p.Tendencies.ShotHabit);
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void A_shooting_role_leans_less_on_a_mans_threes_in_the_pros_only()
    {
        int corner = (int)ShotZone.CornerThree;
        double full = Roles.Info(Role.SpotUpShooter).ZoneMix[corner];
        Assert.InRange(GameSimulator.StretchZone(EngineConfig.Default, Role.SpotUpShooter, full, corner, 57), 1.05, full - 0.2);
        foreach (var rules in new[] { Rules.Fiba, Rules.College })
            Assert.Equal(full, GameSimulator.StretchZone(EngineConfig.Default.For(rules), Role.SpotUpShooter, full, corner, 57), 9);
    }

    [Fact]
    public void Over_a_season_each_man_shoots_at_his_own_rate()
    {
        try
        {
            const ulong seed = 31;
            var (league, _) = RealWorldData.NewWorld(seed, 2026);
            var rng = new Rng(seed ^ 0xABCDEF);
            var games = new SeasonSimulator(rng, EngineConfig.Default).Run(league, ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng)).RegularSeason;
            var rated = Rated();
            var men = games.SelectMany(g => new[] { g.Home, g.Away }).SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Where(g => g.Count() >= 40)
                .Select(g => (p: g.Key, n: g.Count(), mpg: g.Average(l => l.Minutes), per36: g.Sum(l => l.FGA) / g.Sum(l => l.Minutes) * 36, threes: g.Average(l => (double)l.ThreePA))).ToList();
            var both = men.Where(x => rated.TryGetValue(x.p.Name, out var r) && r.Rates["Min"] >= 800).Select(x => (x.mpg, x.per36, real: rated[x.p.Name])).ToList();
            double r = RealCheck.Correlation(both.Select(x => x.per36).ToList(), both.Select(x => x.real.Rates["FGA"]).ToList());
            // The men this is about: few shots in real life, more minutes here than there.
            var raised = both.Where(x => x.real.Rates["FGA"] < 11 && x.mpg >= x.real.Minutes + 4).ToList();
            double over = raised.Average(x => x.per36 - x.real.Rates["FGA"]);
            // 50 games, as `hardwood playerlines` counts and the 19 to 23 the target was set against was counted. From 40 games it is 19 to 23 (24 before). Really 12 from 50 games, 13 from 40.
            int eight = men.Count(x => x.n >= 50 && x.threes >= 8);
            _out.WriteLine($"r {r:F3}; {raised.Count} role players with more minutes, {over:+0.0;-0.0} shots per 36 against their own; {eight} men at eight threes");
            Assert.True(r >= 0.88, $"shots per 36 against real: r {r:F2}");       // was 0.71
            Assert.True(raised.Count >= 8, $"{raised.Count} men");
            Assert.InRange(over, -1.0, 1.0);                                      // see the A/B in run 565's file
            Assert.InRange(eight, 8, 18);                                         // was 20; 12 in the real 2025-26
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void The_habit_is_saved_and_an_older_save_reads_as_the_usual()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-habit-{Guid.NewGuid():N}.save");
        try
        {
            var league = RealCheck.Build(31);
            new SaveFile(path).Save(league);
            Dictionary<int, int> Habits(League l) => l.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id, p => p.Tendencies.ShotHabit);
            Assert.Equal(Habits(league), Habits(new SaveFile(path).Load()));
            using (var conn = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "ALTER TABLE player DROP COLUMN shot_habit";
                cmd.ExecuteNonQuery();
            }
            var old = new SaveFile(path).Load();
            Assert.All(Habits(old).Values, h => Assert.Equal(Tendencies.NormalShotHabit, h));
            // Saved again, it has the column.
            old.Teams[0].Roster[0].Tendencies.ShotHabit = 61;
            new SaveFile(path).Save(old);
            Assert.Equal(61, Habits(new SaveFile(path).Load())[old.Teams[0].Roster[0].Id]);
        }
        finally { Brand.Real = false; SqliteConnection.ClearAllPools(); File.Delete(path); }
    }
}
