using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 16 (hunts 81–82): a missed goal is never "pleased … hoped to go further" (H622); the
/// bottom of the EuroLeague is never "delighted" (H591); a goal follows a capped target (H624); the G League's mark is
/// "G LEAGUE" (H596).</summary>
public class PolishBatch450Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch450Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static readonly DateOnly June = new(2027, 6, 20);

    private static (LeagueContext, Team, League) Nba()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams[3]; team.Owner.Patience = 10; team.Owner.Ambition = 10;
        return (LeagueContext.Nabl(league), team, league);
    }

    private static JobState Job(Team t, SeasonGoal goal, int target, double confidence) => new()
    {
        Confidence = confidence, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = confidence,
        Current = new Expectations { Season = 2026, Goal = goal, TargetWins = target, TeamId = t.Id },
    };

    /// <summary>H622: Hiroshima missed the playoffs at 31-29 (target 27) and read "pleased … but hoped to go further".</summary>
    [Fact]
    public void A_missed_goal_beside_a_beaten_target_is_satisfied_at_most_and_names_the_goal()
    {
        var (ctx, team, _) = Nba();
        var job = Job(team, SeasonGoal.Playoffs, 40, 60);
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 45, 37, None, June, 2026).body;
        _out.WriteLine(body);
        Assert.DoesNotContain("is pleased", body);
        Assert.DoesNotContain("is delighted", body);
        Assert.DoesNotContain("hoped to go further", body);
        Assert.Contains("is satisfied with the regular season", body);
        Assert.Contains("the goal was to make the playoffs", body);
    }

    /// <summary>H591: Zalgiris, 20th of 20 in the EuroLeague, read "delighted" with a league goal met.</summary>
    [Fact]
    public void The_bottom_of_the_continental_table_is_never_delighted()
    {
        var (ctx, team, _) = Nba();
        var run = new ContinentalRun("EuroLeague", "EuroLeague: 6-32, 20th of 20; missed the playoffs.", false, true);
        var job = Job(team, SeasonGoal.Develop, 40, 60);
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Playoffs, 50, 32, None, June, 2026, continentalRun: run).body;
        _out.WriteLine(body);
        Assert.DoesNotContain("is delighted", body);
        Assert.Contains("but not with the EuroLeague season", body);   // H696 (run B6): its line above has the record; the verdict said it again
        // A mid-table EuroLeague season changes nothing.
        var mid = new ContinentalRun("EuroLeague", "EuroLeague: 18-20, 11th of 20; missed the playoffs.", false, false);
        body = Board.SeasonReview(Job(team, SeasonGoal.Develop, 40, 60), new Coach(), ctx, team, SeasonGoal.Playoffs, 50, 32, None, June, 2026, continentalRun: mid).body;
        Assert.DoesNotContain("not with the EuroLeague", body);
    }

    /// <summary>H624: Anchorage went 6-56 and was set "top three in the division (that takes about 11 wins)".</summary>
    [Fact]
    public void A_goal_follows_the_target_when_the_cap_cuts_it_far()
    {
        var (ctx, _, league) = Nba();
        var worst = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).Last();
        var best = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).First();
        foreach (var t in new[] { worst, best })
        {
            var prev = new Expectations { TeamId = t.Id, League = "nabl", Goal = SeasonGoal.SecondRound, TargetWins = 50, Wins = 12, Achieved = SeasonGoal.Develop };
            var next = Board.NextExpectations(ctx, t, 2027, prev, "nabl", 1, 1);
            _out.WriteLine($"{t.Abbreviation} after 12-70 v 50: {next.Goal}, {next.TargetWins} ({Board.GoalText(next, ctx)})");
            Assert.True(next.TargetWins <= 12 + Board.TargetRiseOverWins);
            // The cap took far more than a season's rise off: the goal is "show progress", not a place.
            Assert.Equal(SeasonGoal.Develop, next.Goal);
        }
        // A "show progress" goal met at 11-51 doesn't climb to a place the capped target can't reach (the finder's Anchorage).
        var progress = new Expectations { TeamId = worst.Id, League = "nabl", Goal = SeasonGoal.Develop, TargetWins = 11, Wins = 11, Achieved = SeasonGoal.Develop };
        var third = Board.NextExpectations(ctx, worst, 2028, progress, "nabl", 1, 1);
        _out.WriteLine($"after 11-71 v 11 (progress met): {third.Goal}, {third.TargetWins}");
        Assert.True(third.Goal == SeasonGoal.Develop || third.TargetWins >= 11 + Board.TargetRiseOverWins - 1);
        // A target the cap barely touches keeps its goal (41-41 v 49, the H376 case).
        var close = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.SecondRound, TargetWins = 49, Wins = 45, Achieved = SeasonGoal.ConferenceFinals };
        Assert.NotEqual(SeasonGoal.Develop, Board.NextExpectations(ctx, best, 2027, close, "nabl", 1, 1).Goal);
    }

    /// <summary>H596: the live badge and box score read "G LGE".</summary>
    [Fact]
    public void The_G_League_mark_is_spelled_out()
    {
        var brand = CompetitionBrand.League("NBA G League", "G League");
        Assert.Equal("G LEAGUE", brand.Text);
        Assert.Equal("G LEAGUE", brand.Small);
    }
}
