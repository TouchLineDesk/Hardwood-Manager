using System.Text.Json;
using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N1 (run 577, `claude/usa-depth-plan.md`): a side learns the plan it runs in 40-minute pro games too, your nation
/// keeps what it learned from game to game, no other nation does, and a coach who picks his own plan keeps it.</summary>
public class Run577KeepSystemTests
{
    private readonly ITestOutputHelper _out;
    public Run577KeepSystemTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_learned_plan_counts_in_every_pro_game_and_never_in_college()
    {
        var cfg = EngineConfig.Default;
        Assert.True(cfg.FamiliarityLogit > 0);
        foreach (var pro in new[] { Rules.Nba, Rules.Fiba, Rules.FibaNational, GameSession.WindowRules })
            Assert.Equal(cfg.FamiliarityLogit, cfg.For(pro).FamiliarityLogit);
        foreach (var college in new[] { Rules.College, Rules.CollegeNeutral, Rules.CollegeMadness })
            Assert.Equal(0, cfg.For(college).FamiliarityLogit);
    }

    [Fact]
    public void Picking_your_own_plan_keeps_it_until_you_say_no()
    {
        Assert.False(new Tactic().ChoseOwnPlan());   // a computer coach's
        Assert.False(new Tactic { Auto = false, AssistantPlans = true }.ChoseOwnPlan());

        var t = new Tactic { Auto = false };
        Assert.True(t.ChoseOwnPlan());
        Assert.True(t.KeepSystem);
        Assert.False(t.ChoseOwnPlan());   // told once
        t.KeepSystem = false; t.KeepSystemAnswered = true;   // he said no
        Assert.False(t.ChoseOwnPlan());
        Assert.False(t.KeepSystem);

        // Review: a star matchup he set himself stays his; with none set, the assistant sets it for each opponent.
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var (a, b) = (lg.Teams[0], lg.Teams[1]);
        var his = a.Roster[^1].Id;
        a.Tactic = new Tactic { Auto = false, StarStopperId = his, DoubleStar = true };
        Assert.True(a.Tactic.ChoseOwnPlan());
        CoachAi.Prepare(a, b, null);
        Assert.Equal((his, true), (a.Tactic.StarStopperId, a.Tactic.DoubleStar));
        a.Tactic = new Tactic { Auto = false };
        Assert.True(a.Tactic.ChoseOwnPlan());
        CoachAi.Prepare(a, b, null);
        Assert.Equal(CoachAi.HisCall(a, b, null).Item3, a.Tactic.StarStopperId);

        // Saved, and an older save (neither field) reads as nobody having answered.
        var back = JsonSerializer.Deserialize<Tactic>(JsonSerializer.Serialize(t))!;
        Assert.True(back.KeepSystemAnswered);
        string plain = JsonSerializer.Serialize(new Tactic { OneEventOnly = true });
        Assert.DoesNotContain("KeepSystem", plain);
        Assert.DoesNotContain("OneEventOnly", plain);
        Assert.False(JsonSerializer.Deserialize<Tactic>(plain)!.KeepSystemAnswered);
    }

    [Fact]
    public void Your_nation_learns_its_plan_game_by_game_and_no_other_nation_does()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run577-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
            var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
            var s = GameSession.NewGame(31, me.Id, path);
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            string code = s.NationalJobState.Code!;

            var tac = s.NationalSide!.Tactic;
            tac.System = OffensiveSystem.Motion; tac.Scheme = DefensiveScheme.Zone23;
            Assert.True(tac.ChoseOwnPlan());
            Assert.All(NationalTeams.For(s, s.Today).Where(t => t.Rank > 0).Take(40),
                t => Assert.Equal(t.Nation.Code != code, t.Side(-1).Tactic.OneEventOnly));

            double before = Familiarity.Of(tac, OffensiveSystem.Motion);
            int guard = 0;
            while (s.NationalJobState.Games.Count < 2 && guard++ < 120) s.AdvanceDay();
            int played = s.NationalJobState.Games.Count;
            Assert.True(played >= 2);
            var now = s.NationalSetupNow!.Tactic;
            double expected = before; for (int i = 0; i < played; i++) expected += Familiarity.Learn * (1 - expected);
            _out.WriteLine($"{code}: {played} games, motion {before:F2} -> {Familiarity.Of(now, OffensiveSystem.Motion):F3}");
            Assert.Equal(expected, Familiarity.Of(now, OffensiveSystem.Motion), 3);
            Assert.True(Familiarity.Of(now, DefensiveScheme.Zone23) > Familiarity.DefCentre);
            Assert.Equal((OffensiveSystem.Motion, DefensiveScheme.Zone23, true), (now.System, now.Scheme, now.KeepSystem));
            Assert.Same(now, s.NationalSide!.Tactic);   // the pages read the same plan

            // Playing another nation's game teaches that side nothing.
            var two = NationalTeams.For(s, s.Today).Where(t => t.Rank > 0 && t.Nation.Code != code).Take(2).Select((t, i) => t.Side(-10 - i)).ToList();
            new GameSimulator().Simulate(two[0], two[1], Rules.FibaNational, 5);
            Assert.All(two, t => Assert.Null(t.Tactic.SystemFamiliarity));

            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(now.SystemFamiliarity, again.NationalSetupNow!.Tactic.SystemFamiliarity);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }
}
