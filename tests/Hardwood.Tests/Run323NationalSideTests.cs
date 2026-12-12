using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N1 (run 323, `claude/national-team-manager-plan.md`): the national team you manage is kept like a club's. Its tactic,
/// rotation and captains are saved with the job, are what the Tactics and Rotation pages edit when the top bar's switch is on
/// the nation, and dress every game your nation plays; every other nation, and a career without the job, plays as before.</summary>
public class Run323NationalSideTests
{
    private readonly ITestOutputHelper _out;
    public Run323NationalSideTests(ITestOutputHelper output) => _out = output;

    private static GameSession NewCareer(string? save = null)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, save);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        return s;
    }

    /// <summary>Your own plan, deliberately unlike the federation's: a non-default system and scheme, the five weakest of the
    /// twelve starting, minutes for all twelve, the weakest as captain.</summary>
    private static (OffensiveSystem System, List<int> Starters) MakeItYours(Team side)
    {
        side.Tactic.System = side.Tactic.System == OffensiveSystem.Balanced ? OffensiveSystem.PaceAndSpace : OffensiveSystem.Balanced;
        side.Tactic.Scheme = DefensiveScheme.Zone23;
        var weakest = side.Roster.OrderBy(p => p.CurrentAbility).ThenBy(p => p.Id).Take(5).Select(p => p.Id).ToList();
        side.DepthChart = new DepthChart { Starters = weakest, MinutesTargets = side.Roster.ToDictionary(p => p.Id, _ => 200.0 / 12) };
        side.CaptainIds.Clear(); side.CaptainIds.Add(weakest[0]);
        return (side.Tactic.System, weakest);
    }

    [Fact]
    public void The_national_side_is_your_twelve_with_your_saved_setup()
    {
        var s = NewCareer();
        var job = s.NationalJobState;
        Assert.Null(job.Setup); // nothing saved until the side is opened
        var side = s.NationalSide!;
        Assert.NotNull(side);
        Assert.Equal(job.Code, side.Abbreviation);
        Assert.Equal(NationalTeams.SquadSize, side.Roster.Count);
        // H383 (run 332): with the November window next, the side is the window's twelve (Senegal's NBA player stays home).
        Assert.Equal(s.MyNationNow!.Squad.Select(x => x.Player.Id).OrderBy(i => i), side.Roster.Select(p => p.Id).OrderBy(i => i));
        Assert.All(s.MyNation!.Squad.Where(x => side.Roster.All(p => p.Id != x.Player.Id)), x => Assert.Contains(s.MyNationHeld, h => h.Player == x.Player));
        Assert.False(side.Tactic.Auto); // the assistant's set-up, as a new club's: what the page shows is what's played
        Assert.DoesNotContain(s.League.Teams, t => ReferenceEquals(t, side));
        Assert.Same(side, s.NationalSide); // kept, not rebuilt on every read
        // Review (run 323): only looked at, nothing is kept, and the games stay the engine's own.
        Assert.Null(s.NationalSetupNow);
        Assert.Null(job.Setup);
        Assert.All(NationalTeams.For(s, s.Today), t => Assert.Null(t.Setup));

        var (system, starters) = MakeItYours(side);
        var saved = s.NationalSetupNow!;
        Assert.Same(saved.Tactic, side.Tactic);
        Assert.False(saved.Tactic.Auto);
        Assert.Equal(system, saved.Tactic.System);
        Assert.Equal(starters, saved.Depth!.Starters);
        Assert.Equal(new[] { starters[0] }, saved.Captains);

        // Every national game builds its sides from these teams: yours carries the setup (as copies), no one else's does.
        // H383 (run 332): the plan was made on the window's twelve (the window is next), so the window's teams play it.
        var teams = NationalTeams.For(s, s.Today, window: true);
        var mine = teams.Single(t => t.Nation.Code == job.Code);
        Assert.Same(saved, mine.Setup);
        var game = mine.Side(-1);
        Assert.Equal(system, game.Tactic.System);
        Assert.Equal(DefensiveScheme.Zone23, game.Tactic.Scheme);
        Assert.NotSame(saved.Tactic, game.Tactic);
        Assert.Equal(starters, game.DepthChart!.Starters);
        Assert.Contains(starters[0], game.CaptainIds);
        foreach (var other in teams.Where(t => t.Nation.Code != job.Code))
        {
            Assert.Null(other.Setup);
            var o = other.Side(-2);
            Assert.True(o.Tactic.Auto);
            Assert.Null(o.DepthChart);
        }
        // The window's released twelves keep it too (K42's rebuilt teams).
        Assert.Same(saved, NationalTeams.For(s, s.Today, window: true).Single(t => t.Nation.Code == job.Code).Setup);
        // And a one-game side (the window's live and assistant games) is dressed.
        Assert.Equal(system, NationalGames.TeamOf(mine, -3).Tactic.System);
    }

    [Fact]
    public void Dress_leaves_out_anyone_not_in_the_days_twelve()
    {
        var s = NewCareer();
        var side = s.NationalSide!;
        var (_, starters) = MakeItYours(side);
        var setup = s.NationalSetupNow!;
        var gone = side.Roster.First(p => p.Id == starters[1]);
        setup.Tactic.Roles[gone.Id] = Role.ScoringGuard;
        setup.Tactic.Roles[side.Roster[^1].Id] = Role.ScoringGuard;

        // A day's twelve without one of the starters: the depth chart no longer names five, so the engine picks.
        var day = new Team { Id = -5, City = "X", Name = "", Abbreviation = "X", Division = "FIBA" };
        foreach (var p in side.Roster.Where(p => p.Id != gone.Id)) day.Roster.Add(p);
        NationalSetup.Dress(day, setup);
        Assert.Null(day.DepthChart);
        Assert.False(day.Tactic.Roles.ContainsKey(gone.Id));
        Assert.True(day.Tactic.Roles.ContainsKey(side.Roster[^1].Id));
        Assert.Equal(setup.Tactic.System, day.Tactic.System);

        // No setup: exactly the federation's side as before (the default tactic, no chart).
        var plain = new Team { Id = -6, City = "Y", Name = "", Abbreviation = "Y", Division = "FIBA" };
        NationalSetup.Dress(plain, null);
        Assert.True(plain.Tactic.Auto);
        Assert.Null(plain.DepthChart);
    }

    [Fact]
    public void Your_window_game_is_played_with_your_setup()
    {
        var s = NewCareer();
        var (system, starters) = MakeItYours(s.NationalSide!);
        // Run 408: ask the game, not the seed. If every window game falls on a club game day (Virginia Tech's schedule moves
        // with the world's invitational bids), coach the nation on those days (N4's choice) and play the first.
        foreach (var c in s.MyNationalClashes) s.ChooseClash(c.Fixture, nation: true);
        while (!(s.MyNationalGameToday is { } g && (!s.ClubPlaysToday || s.CoachesNation(g))))
        {
            Assert.True(s.Today < new DateOnly(2026, 12, 15), "a national game you coach");
            s.AdvanceDay();
        }
        var f = s.MyNationalGameToday!;
        var (game, played) = s.BeginLiveDay();
        Assert.NotNull(game);
        var us = f.Home == s.NationalJobState.Code ? game!.Result.Home.Team : game!.Result.Away.Team;
        var them = f.Home == s.NationalJobState.Code ? game.Result.Away.Team : game.Result.Home.Team;
        Assert.Equal(system, us.Tactic.System);
        if (us.Roster.Count(p => starters.Contains(p.Id)) == 5) Assert.Equal(starters, us.DepthChart!.Starters);
        Assert.True(them.Tactic.Auto);
        Assert.Null(them.DepthChart);
        s.FinishLiveDay(game, played);
        // A change in the game itself never reaches the saved plan.
        Assert.Equal(system, s.NationalSetupNow!.Tactic.System);
    }

    [Fact]
    public void The_setup_is_saved_and_a_new_job_starts_from_the_defaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-run323-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = NewCareer(path);
            var (system, starters) = MakeItYours(s.NationalSide!);
            s.SaveNow();
            var back = GameSession.Load(path);
            var setup = back.NationalJobState.Setup!;
            Assert.Equal(system, setup.Tactic.System);
            Assert.Equal(DefensiveScheme.Zone23, setup.Tactic.Scheme);
            Assert.Equal(starters, setup.Depth!.Starters);
            Assert.Equal(new[] { starters[0] }, setup.Captains);
            Assert.Equal(system, back.NationalSide!.Tactic.System);

            Assert.True(back.ResignNationalJob());
            Assert.Null(back.NationalJobState.Setup);
            Assert.Null(back.NationalSide);
            Assert.Null(back.NationalSetupNow);
        }
        finally
        {
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }

    [Fact]
    public void A_career_without_the_job_has_no_national_side()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
        var s = GameSession.NewGame(31, me.Id, null);
        Assert.Null(s.NationalSide);
        Assert.Null(s.NationalSetupNow);
        Assert.All(NationalTeams.For(s, s.Today), t => Assert.Null(t.Setup));
    }
}
