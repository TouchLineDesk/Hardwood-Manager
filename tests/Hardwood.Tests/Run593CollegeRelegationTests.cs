using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H1033 (run 593): in a college career nobody left a relegated NBA club before the summer's market. The men with a release
/// clause were let go at its very end, when every NBA club was done, and opened the season in the G League or abroad
/// (Markkanen at Olympiacos, Randle in the G League).
/// </summary>
public class Run593CollegeRelegationTests
{
    private readonly ITestOutputHelper _out;
    public Run593CollegeRelegationTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_college_coachs_NBA_keeps_the_good_men_of_the_clubs_going_down()
    {
        const ulong seed = 31;
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).ElementAt(100).Id, null);
        Assert.True(s.InCollege);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        guard = 0;
        List<Player> squad = s.HumanTeam.Roster.ToList();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 40)
        {
            squad = s.HumanTeam.Roster.ToList();
            s.AdvanceOffseason();
        }
        var o = s.Offseason!;
        Assert.Equal(OffseasonPhase.FreeAgency, o.Phase);
        Assert.True(s.InCollege);

        var down = s.League.Teams.Where(o.IsGoingDown).ToList();
        Assert.NotEmpty(down);
        foreach (var x in s.RelegationSold) _out.WriteLine($"sold: {x.Player.Name} {x.Player.CurrentAbility}, {x.From.FullName} to {x.To.FullName}");
        foreach (var x in s.RelegationLeft) _out.WriteLine($"left: {x.Player.Name} {x.Player.CurrentAbility}, {x.From.FullName} to {x.To.FullName}");
        // The sales and the free leavers ran, and each of those men is at an NBA club that stays up.
        var moved = s.RelegationSold.Select(x => (x.Player, x.From, x.To)).Concat(s.RelegationLeft).ToList();
        Assert.NotEmpty(moved);
        Assert.All(moved, x =>
        {
            Assert.True(o.IsGoingDown(x.From));
            Assert.Contains(x.To, s.League.Teams);
            Assert.False(o.IsGoingDown(x.To));
        });
        // Every release clause at those clubs has been used or spent: nobody is let go after the market.
        Assert.DoesNotContain(down.SelectMany(t => t.Roster), p => p.Contract is { RelegationRelease: true });
        // Your program isn't part of it.
        Assert.Equal(squad.Select(p => p.Id).Order(), s.HumanTeam.Roster.Select(p => p.Id).Order());
        Assert.DoesNotContain(s.Inbox, m => m.Title.StartsWith("Relegation release"));
    }
}
