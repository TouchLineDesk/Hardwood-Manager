using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N1b (run 325, `claude/national-team-manager-plan.md`): the national team's next qualifier is known to the pages (the
/// Tactics page's matchup reads it), and its captains are named on the Squad page and kept with the saved setup.</summary>
public class Run325NationalSquadTests
{
    private readonly ITestOutputHelper _out;
    public Run325NationalSquadTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(bool hire = true)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, null);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        if (hire) Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        return s;
    }

    [Fact]
    public void The_nations_next_qualifier_is_known_and_reading_it_changes_nothing()
    {
        var none = NewCareer(hire: false);
        Assert.Null(none.MyNationalNextGame);

        var s = NewCareer();
        string code = s.NationalJobState.Code!;
        int cycles = s.World.International.Cycles.Count;
        var next = s.MyNationalNextGame;
        Assert.NotNull(next);
        _out.WriteLine($"{code}: {next!.Versus(next.Opponent.FullName)} {next.Date} · {next.Competition} · {next.Stage}");
        Assert.True(next.Date >= s.Today);
        Assert.Contains("qualifiers", next.Competition);
        Assert.NotEqual(code, next.Opponent.Abbreviation);
        Assert.Equal(NationalTeams.SquadSize, next.Opponent.Roster.Count);
        Assert.Equal(next.Opponent.City, next.Opponent.FullName); // a national side reads "Serbia", not "Serbia "
        Assert.Equal(cycles, s.World.International.Cycles.Count); // the draw is kept only when the window is played
        Assert.Same(next, s.MyNationalNextGame); // once a day

        // On the day itself it's today's game; once the window's games are played the next one moves on.
        while (s.Today < next.Date) s.AdvanceDay();
        Assert.NotNull(s.MyNationalGameToday);
        var today = s.MyNationalNextGame!;
        Assert.Equal(next.Date, today.Date);
        Assert.Equal(next.Opponent.Abbreviation, today.Opponent.Abbreviation);
        var end = s.Today.AddDays(10);
        while (s.Today < end) s.AdvanceDay();
        var later = s.MyNationalNextGame;
        _out.WriteLine(later == null ? "then: none drawn" : $"then: {later.Versus(later.Opponent.FullName)} {later.Date} · {later.Competition}");
        Assert.True(later == null || later.Date > next.Date);
    }

    [Fact]
    public void Captains_are_named_from_the_twelve_two_at_most_and_kept()
    {
        var s = NewCareer();
        var side = s.NationalSide!;
        var three = side.Roster.OrderByDescending(p => p.Attributes[Attr.Leadership]).Take(3).ToList();
        Assert.Null(s.NationalCaptaincyBlocked(three[0]));
        Assert.Contains("will captain", s.ToggleNationalCaptain(three[0]));
        Assert.Contains("will captain", s.ToggleNationalCaptain(three[1]));
        Assert.True(s.IsNationalCaptain(three[0]));
        Assert.Contains("2 captains", s.NationalCaptaincyBlocked(three[2]));
        Assert.Contains("2 captains", s.ToggleNationalCaptain(three[2]));
        Assert.False(s.IsNationalCaptain(three[2]));
        Assert.Equal(new[] { three[0].Id, three[1].Id }.OrderBy(i => i), s.NationalSetupNow!.Captains);

        var outsider = s.League.Teams.SelectMany(t => t.Roster).First(p => side.Roster.All(x => x.Id != p.Id));
        Assert.Equal("Only the twelve can captain the side.", s.NationalCaptaincyBlocked(outsider));

        Assert.Contains("no longer", s.ToggleNationalCaptain(three[0]));
        Assert.Equal(new[] { three[1].Id }, s.NationalSetupNow!.Captains);
        // The saved captain goes on the side the nation's games are played with; the club's own captains are untouched.
        var dressed = NationalTeams.For(s, s.Today).First(t => t.Nation.Code == s.NationalJobState.Code).Side(-1);
        Assert.Equal(new[] { three[1].Id }, dressed.CaptainIds);
        Assert.DoesNotContain(three[1].Id, s.HumanTeam.CaptainIds);
    }
}
