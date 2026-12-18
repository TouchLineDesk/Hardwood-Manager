using System.Reflection;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 269 (quality block #11), H281: after 20-42 in tier 5 (a 20-win target "met"), the Brooklyn Nets came for
/// Wichita's coach. In work after a losing season, a club one level up is less likely, an NBA club or a club two or more
/// levels up won't consider you, and meeting the target on a losing record isn't overachieving.</summary>
public class Run269StepUpOffersTests
{
    private readonly ITestOutputHelper _out;
    public Run269StepUpOffersTests(ITestOutputHelper output) => _out = output;

    private static GameSession TierFiveCareer()
    {
        var (_, world) = RealWorldData.NewWorld(77, 2026, GameSession.DefaultFullSim);
        var probe = GameSession.NewGame(77, world.Clubs.First().Id, null);
        // The weakest tier-5 club (Wichita's kind): its target is a losing record.
        var club = AtLevel(probe, 5);
        return GameSession.NewGame(77, club.Id, null);
    }

    private static Team AtLevel(GameSession s, int level) =>
        (level == 1 ? s.League.Teams : s.World.Clubs.Where(t => s.PyramidLevelOf(t) == level)).OrderBy(t => Board.Prestige(s.ContextOf(t), t)).First();

    [Fact]
    public void After_a_losing_season_the_nba_and_clubs_two_levels_up_wont_consider_you()
    {
        var s = TierFiveCareer();
        Assert.Equal(5, s.PyramidLevelOf(s.HumanTeam));
        s.Coach.Reputation = 40;
        var nba = AtLevel(s, 1); var three = AtLevel(s, 3); var four = AtLevel(s, 4);
        var same = s.World.Clubs.First(t => t != s.HumanTeam && s.PyramidLevelOf(t) == 5);
        double Base(Team t) => Board.HireChance(s.Coach, s.ContextOf(t), t);

        // A new job not yet judged: the clubs weigh only your name, as before.
        Assert.Null(s.Job.LastSeasonWinning);
        Assert.Equal(Base(nba) * s.StandingBarFactor(nba), s.HireChanceFor(nba), 9);   // U1 (run 477): below the NBA's bar
        Assert.Equal("", s.LosingSeasonJobsNote());

        s.Job.LastSeasonWinning = false; // 20-42
        _out.WriteLine($"{nba.FullName} {Base(nba):P1} → {s.HireChanceFor(nba):P1}; {three.FullName} {Base(three):P1} → {s.HireChanceFor(three):P1}; "
            + $"{four.FullName} {Base(four):P1} → {s.HireChanceFor(four):P1}");
        Assert.Equal(0, s.HireChanceFor(nba));
        Assert.Equal(0, s.HireChanceFor(three));
        Assert.Equal(Base(four) * GameSession.LosingSeasonOneUpFactor, s.HireChanceFor(four), 9);
        Assert.Equal(Base(same), s.HireChanceFor(same), 9);
        Assert.Contains("NBA clubs and clubs two or more levels above yours won't consider you", s.LosingSeasonJobsNote());

        // The opening isn't posted to you either: the club just hires.
        Assert.True(s.IsStepUp(nba)); // so the refusal below is H281's, not the step-up rule's
        var open = typeof(GameSession).GetMethod("OpenWhileEmployed", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Assert.False((bool)open.Invoke(s, new object[] { nba, "Pat Example" })!);
        Assert.DoesNotContain(s.LiveVacancies, v => v.TeamId == nba.Id);

        // A winning season puts them back.
        s.Job.LastSeasonWinning = true;
        Assert.Equal(Base(nba) * s.StandingBarFactor(nba), s.HireChanceFor(nba), 9);
        Assert.Equal(Base(three), s.HireChanceFor(three), 9);
        Assert.Equal("", s.LosingSeasonJobsNote());
    }

    [Fact]
    public void A_g_league_coach_after_a_losing_season_gets_no_nba_offer()
    {
        var (_, world) = RealWorldData.NewWorld(77, 2026, GameSession.DefaultFullSim);
        var probe = GameSession.NewGame(77, world.Clubs.First().Id, null);
        var club = probe.World.Clubs.First(t => probe.PyramidLevelOf(t) == 2);
        var s = GameSession.NewGame(77, club.Id, null);
        s.Job.LastSeasonWinning = false;
        Assert.Equal(0, s.HireChanceFor(AtLevel(s, 1)));
        // In the NBA nothing is above you: no line, and other NBA clubs weigh you as before.
        int nbaClub = probe.League.Teams.First().Id;
        var n = GameSession.NewGame(77, nbaClub, null);
        n.Job.LastSeasonWinning = false;
        Assert.Equal("", n.LosingSeasonJobsNote());
        var other = n.League.Teams.First(t => t != n.HumanTeam);
        Assert.Equal(Board.HireChance(n.Coach, n.ContextOf(other), other), n.HireChanceFor(other), 9);
    }

    [Fact]
    public void An_opening_posted_before_a_losing_season_is_filled_at_the_review()
    {
        var s = TierFiveCareer();
        var nba = AtLevel(s, 1); var four = AtLevel(s, 4);
        var open = typeof(GameSession).GetMethod("OpenWhileEmployed", BindingFlags.NonPublic | BindingFlags.Instance)!;
        // Posted in March, while last season still counted as a winning one.
        s.Job.LastSeasonWinning = true;
        Assert.True((bool)open.Invoke(s, new object[] { nba, "Pat Example" })!);
        Assert.True((bool)open.Invoke(s, new object[] { four, "Lee Example" })!);
        // The review judges a losing season; then the approaches run.
        s.Job.LastSeasonWinning = false;
        typeof(GameSession).GetMethod("CareerApproaches", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(s, new object[] { true });
        Assert.DoesNotContain(s.LiveVacancies, v => v.TeamId == nba.Id);
        Assert.Equal("Pat Example", nba.CoachName);
        Assert.Contains(s.LiveVacancies, v => v.TeamId == four.Id); // one level up stays, a longer shot
        // Run 318: "About this world" names the two expansion franchises (H268), which may be this NBA club.
        Assert.DoesNotContain(s.Inbox, m => m.Body.Contains(nba.FullName) && m.Category == "Board" && m.Title != "About this world");
    }

    [Fact]
    public void Meeting_the_target_on_a_losing_record_is_not_overachieving_in_the_pros()
    {
        var s = TierFiveCareer();
        var ctx = s.ContextOf(s.HumanTeam);
        var e = s.Job.Current!;
        int games = ctx.SeasonGames;
        int target = e.TargetWins;
        var over = typeof(GameSession).GetMethod("Overachieved", BindingFlags.NonPublic | BindingFlags.Instance)!;
        bool Over(int w, bool up = false) => (bool)over.Invoke(s, new object[] { e, SeasonGoal.Develop, w, games - w, ctx, false, up })!;
        _out.WriteLine($"{s.HumanTeam.FullName}: goal {e.Goal}, target {e.TargetWins} of {games}");
        Assume(target < games / 2 - 4, "the tier-5 club's target is a losing record");
        Assert.False(Over(target)); // 20-42 against 20: met, not beaten
        Assert.True(Over(target + 4)); // four clear of the target is still noticed
        Assert.True(Over(target, up: true)); // going up is noticed
    }

    private static void Assume(bool ok, string why) { if (!ok) throw new Xunit.Sdk.XunitException("Fixture moved: " + why); }
}
