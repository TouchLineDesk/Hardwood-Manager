using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>
/// H571 and H681 (run 508; Danny, Dec 21: "Trim your edge"): while your assistant runs the rotation (no minutes of your own on
/// the Rotation page) he rests your men by the computer coaches' rule (<see cref="Lineups.Sits"/>), so a coached club neither
/// wears its stars down nor plays them through a coast. The engine and the assistant's heads-up agree on who sits; with your
/// own minutes nobody is rested for you.
/// </summary>
public class AssistantRestTests
{
    private readonly ITestOutputHelper _out;
    public AssistantRestTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Your_assistant_rests_tired_starters_and_says_so_until_you_set_the_minutes()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026).Item1.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        var team = s.HumanTeam;
        int nights = 0, rested = 0;
        for (int day = 0; day < 140 && rested == 0; day++)
        {
            s.AdvanceDay();
            if (s.NextClubGame is not { } g || g.Date != s.Today || s.Today.Month is >= 4 and <= 9) continue;
            // The assistant's rotation (no chart: Home's "Keep automatic"); every starter of his five carrying a heavy night.
            team.DepthChart = null;
            var five = Lineups.StartingFive(team, s.Today);
            foreach (var p in team.Roster) { p.Tired = 0; p.TiredTip = 0; p.TiredOn = null; }
            foreach (var p in five) { p.Tired = 0.25; p.TiredTip = 0; p.TiredOn = s.Today.AddDays(-1); }
            Assert.True(Lineups.AssistantRests(team));
            var dressed = Lineups.Dressed(team, s.Today, EngineConfig.Default).ToHashSet();
            var resting = five.Where(p => !dressed.Contains(p)).ToList();
            var task = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).FirstOrDefault(x => x.Key.StartsWith("tired-", StringComparison.Ordinal) || x.Key.StartsWith("rest-", StringComparison.Ordinal));
            if (task == null) continue;
            nights++;
            if (resting.Count == 0) { Assert.DoesNotContain("I'm resting", task.Title + task.Detail); Assert.StartsWith("tired-", task.Key); continue; }
            Assert.StartsWith("rest-", task.Key);   // its own key: a dismissed "tired" line doesn't hide it
            rested++;
            _out.WriteLine($"{s.Today}: {task.Title} · {task.Detail}");
            Assert.All(resting, p => Assert.Contains(p.Name, task.Title + task.Detail));
            Assert.Contains("I'm resting", task.Title + task.Detail);
            Assert.Contains("Rotation", task.Detail);

            // With minutes of your own, nobody is rested for you and the call is yours.
            team.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = five.ToDictionary(p => p.Id, _ => 32.0) };
            Assert.False(Lineups.AssistantRests(team));
            Assert.True(five.All(Lineups.Dressed(team, s.Today, EngineConfig.Default).Contains));
            var own = Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(x => x.Key.StartsWith("tired-", StringComparison.Ordinal));
            Assert.DoesNotContain("I'm resting", own.Title + own.Detail);
            Assert.Contains("your call", own.Detail);
        }
        _out.WriteLine($"{nights} tired game days, the assistant rested a starter on {rested}");
        Assert.True(rested > 0, "the assistant rested a tired starter on some night");
    }
}
