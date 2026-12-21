using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>
/// S3 (run 504; Danny, Dec 21: "Fatigue needs to be a mechanic throughout the game"): tiredness carries from game to game and
/// goes with days off. A back-to-back leaves a man tired at the next tip; a tired man starts below full energy, is a little
/// likelier to be hurt and is the one a computer coach rests; a tired side loses more; the state survives a reload.
/// </summary>
public class TirednessTests
{
    private readonly ITestOutputHelper _out;
    public TirednessTests(ITestOutputHelper output) => _out = output;

    private static readonly DateOnly Day = new(2026, 11, 10);
    private static readonly EngineConfig Cfg = EngineConfig.Default;

    private static Player Man(int stamina = 10, int fitness = 10, int born = 2000)
    {
        var p = new Player { Id = 900001, FirstName = "Test", LastName = "Player", BirthDate = new DateOnly(born, 1, 1) };
        p.Attributes[Attr.Stamina] = stamina;
        p.Attributes[Attr.NaturalFitness] = fitness;
        return p;
    }

    [Fact]
    public void A_heavy_night_tires_a_man_and_two_days_off_rest_him()
    {
        var p = Man();
        Tiredness.AfterGame(p, 36, 48, Day, Cfg);
        Assert.Equal(Cfg.TiredPerGame, p.Tired, 3);
        Assert.Equal(0, Tiredness.At(p, Day, Cfg));   // the same day again reads what he carried in (a replay plays the same)
        Tiredness.AfterGame(p, 36, 48, Day, Cfg);    // a replay of that night doesn't pile up
        Assert.Equal(Cfg.TiredPerGame, p.Tired, 3);
        double nextDay = Tiredness.At(p, Day.AddDays(1), Cfg), twoDays = Tiredness.At(p, Day.AddDays(2), Cfg);
        _out.WriteLine($"after 36 min: {Cfg.TiredPerGame:0.000}; next day {nextDay:0.000}; two days {twoDays:0.000}; three {Tiredness.At(p, Day.AddDays(3), Cfg):0.000}");
        Assert.True(nextDay > 0.05, "tired at a back-to-back's tip");
        Assert.True(twoDays < 0.02, "about rested after two days off");
        Assert.Equal(0, Tiredness.At(p, Day.AddDays(3), Cfg));
        Assert.Equal("Tired", Tiredness.Word(Cfg.TiredPerGame - 0.03));
        Assert.Equal("Fresh", Tiredness.Word(twoDays));
    }

    [Fact]
    public void A_back_to_back_piles_up_and_stamina_fitness_and_age_matter()
    {
        var p = Man();
        Tiredness.AfterGame(p, 36, 48, Day, Cfg);
        Tiredness.AfterGame(p, 36, 48, Day.AddDays(1), Cfg);
        double b2b = p.Tired;
        // Out of date order: an earlier night played later never piles up or moves the date back.
        Tiredness.AfterGame(p, 36, 48, Day, Cfg);
        Assert.Equal(b2b, p.Tired);
        Assert.Equal(Day.AddDays(1), p.TiredOn);
        Assert.True(b2b > Cfg.TiredPerGame * 1.4, $"two nights running pile up ({b2b:0.000})");

        var iron = Man(stamina: 20); var soft = Man(stamina: 2);
        Assert.True(Tiredness.Load(iron, 36, 48, Cfg) < Tiredness.Load(soft, 36, 48, Cfg));
        var fit = Man(fitness: 20); var veteran = Man(born: 1990);
        Assert.True(Tiredness.RecoveryPerDay(fit, Day, Cfg) > Tiredness.RecoveryPerDay(veteran, Day, Cfg), "a 36-year-old recovers slower");
        // A FIBA night: 30 of 40 minutes is the same load as 36 of 48.
        Assert.Equal(Tiredness.Load(p, 36, 48, Cfg), Tiredness.Load(p, 30, 40, Cfg), 6);
    }

    [Fact]
    public void A_tired_man_starts_below_full_energy_and_is_likelier_hurt_unless_tiredness_is_off()
    {
        var p = Man();
        Tiredness.AfterGame(p, 40, 48, Day, Cfg);
        Assert.True(Tiredness.EnergyCeiling(p, Day.AddDays(1), Cfg) < 0.95);
        Assert.Equal(1.0, Tiredness.EnergyCeiling(p, null, Cfg));
        Assert.True(Tiredness.InjuryFactor(p, Day.AddDays(1), Cfg) > 1.1);
        var off = EngineConfig.Default; off.TirednessCarries = false;
        Assert.Equal(1.0, Tiredness.EnergyCeiling(p, Day.AddDays(1), off));
        Assert.Equal(1.0, Tiredness.InjuryFactor(p, Day.AddDays(1), off));
    }

    [Fact]
    public void Every_dated_game_leaves_its_minutes_and_a_tired_side_loses_more()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var t = league.Teams.OrderBy(x => x.Id).ToList();
        var sim = new GameSimulator();
        var r = sim.Simulate(t[0], t[1], league.Rules, 4242, date: Day);
        var played = r.Home.Lines.Where(l => l.Seconds > 0).ToList();
        Assert.All(played, l => Assert.Equal(Day, l.Player.TiredOn));
        Assert.All(played, l => Assert.True(l.Player.Tired > 0));
        var undated = sim.Simulate(t[2], t[3], league.Rules, 4243);
        Assert.All(undated.Home.Lines, l => Assert.Null(l.Player.TiredOn));   // a projection or friendly leaves nothing

        // The same two clubs, 120 games: once fresh, once with the home side worn out (as after three heavy nights).
        double Margin(bool tired)
        {
            var (lg, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
            var c = lg.Teams.OrderBy(x => x.Id).ToList();
            var (home, away) = (c[4], c[5]);
            double sum = 0;
            for (int i = 0; i < 120; i++)
            {
                var day = new DateOnly(2026, 11, 1).AddDays(i * 3);
                foreach (var p in home.Roster.Concat(away.Roster)) { p.Tired = 0; p.TiredOn = null; p.Injury = null; }
                if (tired) foreach (var p in home.Roster) { p.Tired = 0.45; p.TiredOn = day.AddDays(-1); }
                var g = new GameSimulator().Simulate(home, away, lg.Rules, 9000 + (ulong)i, date: day);
                sum += g.Home.Points - g.Away.Points;
            }
            return sum / 120;
        }
        double fresh = Margin(false), worn = Margin(true);
        _out.WriteLine($"home margin fresh {fresh:+0.0;-0.0}, worn out {worn:+0.0;-0.0}");
        Assert.True(worn < fresh - 1.5, $"a worn-out side should lose ground ({fresh:0.0} → {worn:0.0})");
    }

    [Fact]
    public void A_quick_result_counts_tiredness_and_leaves_it()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77, 2026);
        var t = league.Teams.OrderBy(x => x.Id).ToList();
        Assert.Equal(0, QuickSim.TiredDrag(t[0], Day));
        QuickSim.Play(t[0], t[1], Day, new Rng(5), new Dictionary<int, StatLine>(), league.Rules);
        Assert.Contains(t[0].Roster, p => p.TiredOn == Day && p.Tired > 0);
        Assert.True(QuickSim.TiredDrag(t[0], Day.AddDays(1)) > 0, "the next night's result counts it");
        Assert.Equal(0, QuickSim.TiredDrag(t[0], Day.AddDays(5)));
    }

    [Fact]
    public void A_computer_coach_rests_his_tired_veterans_not_his_fresh_ones()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026);
        // A computer club with veterans in its top eight.
        var team = league.Teams.Where(x => x.Coach == null && x.Tactic.Auto).OrderByDescending(x => x.Roster.Count(p => p.Age(Day) >= 33)).First();
        var healthy = team.Roster.OrderByDescending(p => p.Overall).ToList();
        int Rests(bool tired)
        {
            int n = 0;
            for (int i = 0; i < 150; i++)
            {
                var on = new DateOnly(2026, 11, 1).AddDays(i);
                foreach (var p in healthy) { p.Tired = tired ? 0.20 : 0; p.TiredOn = tired ? on.AddDays(-1) : null; }
                n += Lineups.Sits(team, healthy, on, Cfg).Count(p => healthy.IndexOf(p) < 8);
            }
            return n;
        }
        int fresh = Rests(false), worn = Rests(true);
        _out.WriteLine($"{team.Name}: top-eight rest nights in 150, fresh {fresh}, tired {worn}");
        Assert.True(worn > fresh * 3, $"tired men rest far more ({fresh} → {worn})");
    }

    [Fact]
    public void Tiredness_survives_a_reload()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-s3-{Guid.NewGuid():N}.db");
        try
        {
            var s = GameSession.NewGame(2026, 1, path);
            int g = 0;
            while (g++ < 40 && !s.HumanTeam.Roster.Any(p => p.Tired > 0)) s.AdvanceDay();
            var tired = s.HumanTeam.Roster.Where(p => p.Tired > 0).ToList();
            Assert.NotEmpty(tired);
            s.SaveNow();
            SqliteConnection.ClearAllPools();
            var r = GameSession.Load(path);
            foreach (var p in tired)
            {
                var q = r.HumanTeam.Roster.First(x => x.Id == p.Id);
                Assert.Equal(p.Tired, q.Tired);
                Assert.Equal(p.TiredOn, q.TiredOn);
            }
            // Players elsewhere (a quick-result league abroad or the pyramid) keep theirs too.
            var away = s.World.Players.Where(p => p.Tired > 0).Take(20).ToList();
            Assert.NotEmpty(away);
            var byId = r.World.Players.ToDictionary(p => p.Id);
            Assert.All(away, p => Assert.Equal(p.Tired, byId[p.Id].Tired));
        }
        finally { SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch { } }
    }
}
