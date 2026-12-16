using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests.ClubMoney;

/// <summary>
/// H629: a pro or overseas owner's confidence rises at most <see cref="Board.YearRiseCap"/> over a season, and a losing season
/// never lifts it into "Secure" (Koshigaya's owner went 44 → 95 on 29-31). H621: a promoted club's goal reads "stay up as a
/// newly promoted club: …".
/// </summary>
public class BoardRiseCapTests
{
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (League league, Team team) Setup()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).Last();
        team.Owner.Patience = 10; team.Owner.Ambition = 10;
        return (league, team);
    }

    private static JobState Job(double now, double start, int target) => new()
    {
        Current = new Expectations { Season = 2027, Goal = SeasonGoal.Develop, TargetWins = target },
        Confidence = now, SeasonStartConfidence = start, SeasonStartSeason = 2027, HiredSeason = 2025,
    };

    [Fact]
    public void A_losing_season_that_met_a_show_progress_goal_is_never_secure_and_rises_at_most_the_cap()
    {
        var (league, team) = Setup();
        // The weekly drift already had him at 80 from a 44 start (the old way).
        var job = Job(80, 44, 24);
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), team, SeasonGoal.Develop, 39, 43, None, new DateOnly(2028, 5, 8), 2027);
        Assert.False(sacked);
        Assert.True(job.Confidence <= 44 + Board.YearRiseCap + 0.01, $"confidence {job.Confidence}");
        Assert.True(job.Confidence < 70, $"a losing season read Secure: {job.Confidence}");
        Assert.True(job.Confidence >= 44, $"a met goal fell: {job.Confidence}");
        Assert.DoesNotContain("delighted", body);
    }

    [Fact]
    public void A_losing_season_never_knocks_a_trusted_coach_down_to_the_losing_cap()
    {
        var (league, team) = Setup();
        var job = Job(88, 90, 24);
        Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), team, SeasonGoal.Develop, 40, 42, None, new DateOnly(2028, 5, 8), 2027);
        Assert.True(job.Confidence > Board.LosingCap, $"confidence {job.Confidence}");
    }

    [Fact]
    public void A_winning_goal_met_from_a_low_start_may_still_reach_content()
    {
        var (league, team) = Setup();
        var job = Job(70, 15, 30);
        Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), team, SeasonGoal.Develop, 50, 32, None, new DateOnly(2028, 5, 8), 2027);
        Assert.InRange(job.Confidence, Board.ContentLine + 5 - 0.01, Board.RiseCeiling(15, 20, college: false) + 0.01);
        // A smaller overshoot from the same start still reaches "content".
        var job2 = Job(70, 15, 30);
        Board.SeasonReview(job2, new Coach(), LeagueContext.Nabl(league), team, SeasonGoal.Develop, 42, 40, None, new DateOnly(2028, 5, 8), 2027);
        Assert.True(job2.Confidence >= Board.ContentLine + 5 - 0.01, $"confidence {job2.Confidence}");
    }

    [Fact]
    public void A_season_far_past_its_target_may_rise_further()
    {
        var (league, team) = Setup();
        var job = Job(98, 27, 35);
        Board.SeasonReview(job, new Coach(), LeagueContext.Nabl(league), team, SeasonGoal.Develop, 66, 16, None, new DateOnly(2028, 5, 8), 2027);
        Assert.InRange(job.Confidence, 70, Board.RiseCeiling(27, 31, college: false) + 0.01);
    }

    [Fact]
    public void The_weekly_drift_rises_at_most_the_cap_for_a_pro_club()
    {
        var (league, team) = Setup();
        var job = Job(44, 44, 30);
        var ctx = LeagueContext.Nabl(league);
        var outlook = Board.Outlook(job, ctx, team, 26, 24, None, new DateOnly(2027, 2, 1));
        Assert.NotNull(outlook);
        double over = 26 / 50.0 * ctx.SeasonGames - 30;
        Assert.True(outlook!.Level <= Board.RiseCeiling(44, over * 82 / ctx.SeasonGames, college: false) + 0.01, $"level {outlook.Level}");
        // The Board page says why: the drivers still add up to the level.
        Assert.Equal(Math.Clamp(Board.BaseLevel + outlook.Drivers.Sum(d => d.Points), 0, 100), outlook.Level, 6);
        // A losing record earns no extra room.
        var losing = Board.Outlook(Job(44, 44, 10), ctx, team, 20, 30, None, new DateOnly(2027, 2, 1));
        Assert.True(losing!.Level <= 44 + Board.YearRiseCap + 0.01, $"level {losing.Level}");
        // ...and never drifts into "Secure", so the review never takes a met goal's drift back (the review of #533).
        var fromSixty = Board.Outlook(Job(60, 60, 10), ctx, team, 20, 30, None, new DateOnly(2027, 2, 1));
        Assert.True(fromSixty!.Level <= Board.LosingCap + 0.01, $"level {fromSixty.Level}");
        // A winning club on target from a low start may drift up to "content", as the review allows.
        var low = Board.Outlook(Job(15, 15, 30), ctx, team, 30, 20, None, new DateOnly(2027, 2, 1));
        Assert.True(low!.Level >= Board.ContentLine + 5 - 0.01, $"level {low.Level}");
    }

    [Fact]
    public void A_promoted_clubs_goal_reads_as_one_phrase()
    {
        var ctx = LeagueContext.Nabl(Setup().league);
        Assert.Equal("stay up as a newly promoted club: finish above last in the Mojave division",
            Board.GoalText(new Expectations { Survive = true, SurviveNote = "newly promoted: finish above last in the Mojave division" }, ctx));
        Assert.Equal("stay up as a newly promoted club: avoid the relegation places", Board.GoalText(new Expectations { Survive = true }, ctx));
        Assert.Equal("stay up: finish above last in the Mojave division",
            Board.GoalText(new Expectations { Survive = true, SurviveNote = "finish above last in the Mojave division" }, ctx));
    }
}
