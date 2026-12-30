using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 15 (hunts 77–80): the owner's word follows the win target as well as the goal (H607);
/// a conference champion who stays first hasn't "gone backwards" (H603); a playoff run well short of the target says by how
/// much (H612); a rival coach's line is possessive-correct and varies by game (H610).</summary>
public class PolishBatch444Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch444Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static readonly DateOnly June = new(2027, 6, 20);

    private static (LeagueContext, Team) Nba()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var team = league.Teams[3]; team.Owner.Patience = 10; team.Owner.Ambition = 10;
        return (LeagueContext.Nabl(league), team);
    }

    private static JobState Job(Team t, SeasonGoal goal, int target, double confidence) => new()
    {
        Confidence = confidence, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = confidence,
        Current = new Expectations { Season = 2026, Goal = goal, TargetWins = target, TeamId = t.Id },
    };

    /// <summary>H607: Phoenix read "delighted" at 37-45 below a 39-win target (a goal step beaten) and only "satisfied" at
    /// 52-30 against 46.</summary>
    [Fact]
    public void The_owners_word_follows_the_win_target_too()
    {
        var (ctx, team) = Nba();
        var below = Job(team, SeasonGoal.Develop, 39, 60);
        var body = Board.SeasonReview(below, new Coach(), ctx, team, SeasonGoal.Playoffs, 37, 45, None, June, 2026).body;
        _out.WriteLine(body);
        Assert.DoesNotContain("is delighted", body);

        var past = Job(team, SeasonGoal.Playoffs, 46, 60);
        body = Board.SeasonReview(past, new Coach(), ctx, team, SeasonGoal.Playoffs, 52, 30, None, June, 2026).body;
        _out.WriteLine(body);
        Assert.DoesNotContain("is satisfied", body);
        Assert.Contains("is pleased", body);
    }

    /// <summary>H603: Duke went 40-0, then 30-1, first in the conference both years, and read "the program went backwards".</summary>
    [Fact]
    public void First_in_the_conference_again_is_not_a_decline()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var ctx = new LeagueContext("College basketball", league.Teams, 31, 68, false, null, -10, 0, true);
        var job = new JobState { Confidence = 85, HiredSeason = 2025, LastSeasonPct = 1.0, LastConferencePlace = 1, LastMadnessRound = 6 };
        Assert.False(Board.CollegeDecline(job, ctx, 2027, 30, 1, 1, 2));
        // A fall down the table is still judged.
        Assert.True(Board.CollegeDecline(job, ctx, 2027, 24, 7, 3, 2));
    }

    /// <summary>H610: "Bradley Braves's head coach"; one quote three times in a season.</summary>
    [Fact]
    public void A_rival_coachs_quote_varies_by_game()
    {
        var c = new BenchCoach { Name = "Steve Nesbitt", Wins = 200 };
        var lines = Enumerable.Range(0, 8).Select(d => RivalCoaches.RivalryQuote(c, true, "Chicago", "the I-55 rivalry", 739000 + 14 * d)).Distinct().ToList();
        Assert.InRange(lines.Count, 3, 6);   // bug run B1 (H996): six lines a style, was two
    }
}
