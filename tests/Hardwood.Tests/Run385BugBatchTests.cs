using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 385 (bug fixing, batch 9): H328 (a roster move keeps your rotation), H135 (the Rotation page and the national
/// squad show CA, not the attribute average) and H248 (the season goal reads as one goal with its yardstick).</summary>
public class Run385BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run385BugBatchTests(ITestOutputHelper o) => _out = o;

    private static Player P(int id, Position pos, int ca, Position? second = null) =>
        new() { Id = id, FirstName = "P", LastName = $"N{id}", PrimaryPosition = pos, SecondaryPosition = second, CurrentAbility = ca, PotentialAbility = ca };

    private static (Team team, DepthChart chart) Club()
    {
        var t = new Team { Id = 1, City = "A", Name = "A", Abbreviation = "AAA", Division = "D" };
        t.Roster.AddRange(new[] { P(1, Position.PG, 120), P(2, Position.SG, 118), P(3, Position.SF, 116), P(4, Position.PF, 114), P(5, Position.C, 112),
                                  P(6, Position.PG, 100), P(7, Position.SF, 98, Position.SG), P(8, Position.C, 96), P(9, Position.PF, 90) });
        var chart = new DepthChart { Starters = new() { 1, 2, 3, 4, 5 } };
        foreach (var (id, m) in new[] { (1, 34.0), (2, 32.0), (3, 30.0), (4, 30.0), (5, 28.0), (6, 22.0), (7, 26.0), (8, 20.0), (9, 18.0) }) chart.MinutesTargets[id] = m;
        t.DepthChart = chart;
        return (t, chart);
    }

    /// <summary>H328: a bench player leaving takes only his own line with him.</summary>
    [Fact]
    public void A_bench_player_leaving_keeps_the_rotation()
    {
        var (t, chart) = Club();
        var gone = t.Roster.First(p => p.Id == 9);
        t.Roster.Remove(gone);
        Lineups.Departed(t, gone);
        Assert.Same(chart, t.DepthChart);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, chart.Starters);
        Assert.False(chart.MinutesTargets.ContainsKey(9));
        Assert.Equal(26.0, chart.MinutesTargets[7]);
    }

    /// <summary>H328: a starter leaving hands his slot to the best fit on the roster, who takes his minutes.</summary>
    [Fact]
    public void A_starter_leaving_hands_his_slot_to_the_best_fit()
    {
        var (t, chart) = Club();
        var gone = t.Roster.First(p => p.Id == 2);   // the SG
        t.Roster.Remove(gone);
        Lineups.Departed(t, gone);
        Assert.Equal(5, chart.Starters.Count);
        Assert.Equal(7, chart.Starters[1]);           // the SF/SG off the bench
        Assert.Equal(32.0, chart.MinutesTargets[7]);  // he takes the starter's 32 minutes
        Assert.DoesNotContain(2, chart.Starters);
        Assert.Equal(5, Lineups.StartingFive(t, null).Count);
        Assert.Contains(t.Roster.First(p => p.Id == 7), Lineups.StartingFive(t, null));
    }

    /// <summary>H328 (review): a starter's slot never goes to a hurt man while a fit one is left.</summary>
    [Fact]
    public void A_starter_leaving_skips_the_injured()
    {
        var (t, chart) = Club();
        var today = new DateOnly(2026, 11, 1);
        var hurt = t.Roster.First(p => p.Id == 7);
        hurt.Injury = new Injury { Name = "Ankle sprain", Occurred = today, ReturnDate = today.AddDays(10) };
        var gone = t.Roster.First(p => p.Id == 2);
        t.Roster.Remove(gone);
        Lineups.Departed(t, gone, today);
        Assert.NotEqual(7, chart.Starters[1]);
        Assert.True(t.Roster.First(p => p.Id == chart.Starters[1]).IsAvailable(today));
    }

    /// <summary>H328: a newcomer leaves the starters alone and plays if he's good enough; an automatic rotation stays automatic.</summary>
    [Fact]
    public void A_newcomer_waits_on_the_bench_and_auto_stays_auto()
    {
        var (t, chart) = Club();
        var star = P(20, Position.SF, 150);
        t.Roster.Add(star);
        Lineups.Joined(t, star);
        Assert.Same(chart, t.DepthChart);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, chart.Starters);
        // A star plays at once: he takes the weakest rotation man's 18 minutes (CA 90), who drops to the bench.
        Assert.Equal(18.0, chart.MinutesTargets[20]);
        Assert.False(chart.MinutesTargets.ContainsKey(9));
        // A fringe signing (outside the top nine by ability) waits on the bench.
        var fringe = P(21, Position.PG, 60);
        t.Roster.Add(fringe);
        Lineups.Joined(t, fringe);
        Assert.Equal(0, chart.MinutesTargets.GetValueOrDefault(21));

        var auto = new Team { Id = 2, City = "B", Name = "B", Abbreviation = "BBB", Division = "D" };
        auto.Roster.Add(star);
        Lineups.Joined(auto, star);
        Lineups.Departed(auto, star);
        Assert.Null(auto.DepthChart);
    }

    /// <summary>H328 in a career: releasing a bench player from your roster no longer throws away the rotation you set.</summary>
    [Fact]
    public void Releasing_a_player_keeps_your_rotation_in_a_career()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run385-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
            var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var team = s.HumanTeam;
            var chart = RotationViewModel.Suggest(team);
            team.DepthChart = chart;
            var starters = chart.Starters.ToList();
            var bench = team.Roster.Where(p => !starters.Contains(p.Id)).OrderBy(p => p.CurrentAbility).First();
            var why = s.Waive(bench);
            _out.WriteLine($"Waive {bench.Name}: {why ?? "done"}; roster {team.Roster.Count}");
            if (why != null) return;   // a roster at its minimum can't release (the rule is tested elsewhere)
            Assert.Same(chart, team.DepthChart);
            Assert.Equal(starters, chart.Starters);
            Assert.False(chart.MinutesTargets.ContainsKey(bench.Id));
        }
        finally { try { File.Delete(path); } catch { } }
    }

    /// <summary>H135: the Rotation rows show CA, the number every other page uses.</summary>
    [Fact]
    public void Rotation_rows_show_ability()
    {
        var p = P(1, Position.PG, 131);
        var row = new RotationRow { Player = p, Healthy = true };
        Assert.Equal(131, row.Ca);
        Assert.StartsWith("CA 131", row.CardLine);
        Assert.Contains("· 131 ·", row.ChipLine);
        Assert.DoesNotContain("OVR", row.CardLine);
    }

    /// <summary>H248: the welcome names the goal once and calls the win count what it takes, not a second goal.</summary>
    [Fact]
    public void The_goal_and_its_yardstick_read_as_one_goal()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run385b-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
            var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var welcome = s.Inbox.First(m => m.Body.Contains("wins")).Body;
            _out.WriteLine(welcome);
            Assert.Contains($"takes about {s.Job.Current!.TargetWins} wins", welcome);
            Assert.DoesNotContain("(around", welcome);
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
