using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 516 (a polish run): hunt 96–97's findings.
/// H677: an NBA club lent a young player to a tier-5 club for $10K of his $4.8M wage ("0%").
/// H680: lower-tier milestones flooded the inbox (36 in three tier-5 seasons; a home ovation for a visitor).
/// H695: a college "show progress" season short of its target and no better than the last read "the goal was met".
/// H697: Squad named one hurt starter while the Rotation's red line named two (the naming helper).
/// </summary>
public class Run516PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run516PolishTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_loan_never_asks_the_borrower_for_less_than_a_tenth_of_his_wage()
    {
        const long wage = 4_800_000;
        // Four tiers down the share is 15% ($720K); with room for it, that's what's asked.
        Assert.Equal(720_000, Hardwood.Core.Season.Loans.PaysWithin(wage, 4, 5_000_000));
        // Tight room still pays what it can, down to 10% ($480K).
        Assert.Equal(500_000, Hardwood.Core.Season.Loans.PaysWithin(wage, 4, 500_000));
        Assert.Equal(480_000, Hardwood.Core.Season.Loans.PaysWithin(wage, 4, 480_000));
        // Below the floor there's no loan (Tucson's "$10K of his $4.8M wage, 0%").
        Assert.Null(Hardwood.Core.Season.Loans.PaysWithin(wage, 4, 470_000));
        Assert.Null(Hardwood.Core.Season.Loans.PaysWithin(wage, 4, 10_000));
        // One tier down the share is half; the floor never lifts a small wage above its share.
        Assert.Equal(1_500_000, Hardwood.Core.Season.Loans.PaysWithin(3_000_000, 1, 10_000_000));
        Assert.Equal(10_000, Hardwood.Core.Season.Loans.PaysWithin(20_000, 4, 1_000_000));
        Assert.Equal(480_000, Hardwood.Core.Season.Loans.FloorPays(wage));
    }

    [Fact]
    public void Lower_league_milestones_are_told_only_for_the_big_marks()
    {
        Assert.False(Hardwood.Core.Season.LowerCareers.Yours("games", 100));
        Assert.False(Hardwood.Core.Season.LowerCareers.Yours("games", 200));
        Assert.True(Hardwood.Core.Season.LowerCareers.Yours("games", 300));
        Assert.False(Hardwood.Core.Season.LowerCareers.Yours("rebounds", 500));
        Assert.False(Hardwood.Core.Season.LowerCareers.Yours("assists", 500));
        Assert.True(Hardwood.Core.Season.LowerCareers.Yours("points", 1_000));
        Assert.True(Hardwood.Core.Season.LowerCareers.Yours("rebounds", 1_000));
        // The watched mark skips the small steps.
        Assert.Equal(1_000, Hardwood.Core.Season.LowerCareers.Next("rebounds", 120));
        Assert.Equal(300, Hardwood.Core.Season.LowerCareers.Next("games", 90));
    }

    private static League NewLeague()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        return league;
    }

    [Fact]
    public void A_college_progress_season_short_of_its_number_and_no_better_than_last_is_not_a_goal_met()
    {
        var league = NewLeague();
        var ctx = new LeagueContext("College basketball", league.Teams, 31, 68, false, null, -10, 0, true);
        var team = league.Teams.First();
        // Portland: 9-21, then 10-20 against a 12-win target.
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Develop, TargetWins = 12 }, Confidence = 35, HiredSeason = 2025, LastSeasonPct = 9 / 30.0 };
        var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 10, 20, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2028, 4, 3), 2027);
        _out.WriteLine(body);
        Assert.DoesNotContain("goal was met", body);
        Assert.DoesNotContain("satisfied", body);

        // A clear rise on last season (6-24 → 10-20) still counts as progress.
        var rose = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Develop, TargetWins = 12 }, Confidence = 35, HiredSeason = 2025, LastSeasonPct = 6 / 30.0 };
        var (_, body2, _) = Board.SeasonReview(rose, new Coach(), ctx, team, SeasonGoal.Develop, 10, 20, new Dictionary<int, PlayerSeasonStats>(), new DateOnly(2028, 4, 3), 2027);
        _out.WriteLine(body2);
        Assert.DoesNotContain("wanted to see progress", body2);
    }

    [Fact]
    public void Hurt_names_read_as_one_list()
    {
        Assert.Equal("Pritchard", SquadRules.AndList(new[] { "Pritchard" }));
        Assert.Equal("Pritchard and Queta", SquadRules.AndList(new[] { "Pritchard", "Queta" }));
        Assert.Equal("Pritchard, Queta and Hauser", SquadRules.AndList(new[] { "Pritchard", "Queta", "Hauser" }));
    }
}
