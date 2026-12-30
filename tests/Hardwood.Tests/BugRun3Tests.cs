using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Bug run B3: what a played season still showed of bugs marked fixed. (H1000's test is in Run586AssistantHuntTests.)</summary>
public class BugRun3Tests
{
    private readonly ITestOutputHelper _out;
    public BugRun3Tests(ITestOutputHelper output) => _out = output;

    /// <summary>H995: "Buzz Paxton, the The Citadel Bulldogs' head coach", after every game between Furman and The Citadel.</summary>
    [Fact]
    public void The_Citadels_coach_has_one_article()
    {
        var world = RealWorldData.NewWorld(127).Item2;
        var s = GameSession.NewGame(127, world.College!.Programs.First(t => t.FullName == "Furman Paladins").Id, savePath: null);
        InboxMessage? told = null;
        for (int i = 0; i < 140 && told == null; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            s.AdvanceDay();
            told = s.Inbox.FirstOrDefault(m => m.Title.Contains("The Citadel") && m.Body.Contains(" head coach "));
        }
        Assert.NotNull(told);
        _out.WriteLine(told!.Body);
        Assert.Contains(", The Citadel Bulldogs' head coach in", told.Body);
        // Any other school keeps its "the", whoever he is.
        foreach (var m in s.Inbox.Where(m => m.Title.Contains("Wofford") && m.Body.Contains(" head coach "))) Assert.Contains(", the Wofford Terriers' head coach in", m.Body);
        Assert.DoesNotContain(s.Inbox, m => m.Body.Contains("the The ") || m.Title.Contains("the The "));
    }
}
