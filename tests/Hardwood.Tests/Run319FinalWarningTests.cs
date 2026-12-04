using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 319: H305 (a final warning after relegation isn't kept: the Aces were warned at 21-61, kept at 24-38 against 31 in
/// the G League and kept again after a second relegation) and H302 (a low review says nothing about the coach's future).
/// </summary>
public class Run319FinalWarningTests
{
    private readonly ITestOutputHelper _out;
    public Run319FinalWarningTests(ITestOutputHelper output) => _out = output;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (LeagueContext top, LeagueContext gl, Team team) World(int patience)
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = patience;
        return (new LeagueContext("NABL", league.Teams, 82, 16, true, null, 0, 0),
                new LeagueContext("NBA G League", league.Teams, 62, 16, false, null, -10, 2), team);
    }

    [Fact]
    public void H305_the_warning_after_a_first_season_relegation_is_kept()
    {
        var (top, gl, team) = World(patience: 19);
        var job = new JobState
        {
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Playoffs, TargetWins = 30, Survive = true },
            Confidence = 30, HiredSeason = 2026,
        };
        var (_, body1, sacked1) = Board.SeasonReview(job, new Coach(), top, team, SeasonGoal.Develop, 21, 61, None, new DateOnly(2027, 5, 7), 2026, relegated: true);
        _out.WriteLine(body1);
        Assert.False(sacked1, body1);
        Assert.Contains("final warning", body1);
        Assert.Equal(2026, job.WarnedSeason);

        // The summer's relegation grants the rebuild year (GameSession), and a G League target of 31.
        job.ProtectedSeason = 2027; job.ProtectedReason = "rebuild"; job.RebuildUsed = true;
        job.Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 31 };
        var drivers = Board.Outlook(job, gl, team, 10, 20, None, new DateOnly(2028, 1, 10))!.Drivers;
        Assert.Contains(drivers, d => d.Label == "Final warning");
        job.Confidence = 40;
        var (title2, body2, sacked2) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 24, 38, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body2);
        Assert.True(sacked2, body2);
        Assert.Equal("You have been sacked", title2);
        Assert.Contains("gave you a final warning last season", body2);
        Assert.Contains("24-38", body2);
    }

    [Fact]
    public void H305_a_warned_coach_on_target_stays_and_the_warning_lapses()
    {
        var (_, gl, team) = World(patience: 19);
        // The review of PR #392: 34-28 reached the 31-win target but missed the playoffs. Short of the goal, not failed.
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 31 }, Confidence = 30, HiredSeason = 2025, WarnedSeason = 2026 };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 34, 28, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.DoesNotContain("final warning", body);
        Assert.DoesNotContain("Next season has to be better", body);
        Assert.Equal(2026, job.WarnedSeason);

        // A bad season two years after the warning is judged by the owner's patience again, not the old warning.
        job.Current = new Expectations { Season = 2028, Goal = SeasonGoal.Playoffs, TargetWins = 31 };
        job.Confidence = 60;
        var (_, body3, sacked3) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 27, 35, None, new DateOnly(2029, 5, 7), 2028);
        _out.WriteLine(body3);
        Assert.False(sacked3, body3);
        Assert.DoesNotContain("final warning last season", body3);
    }

    [Fact]
    public void H305_a_warned_coach_relegated_again_on_a_losing_record_goes()
    {
        var (_, gl, team) = World(patience: 19);
        var job = new JobState { Current = new Expectations { Season = 2028, Goal = SeasonGoal.Playoffs, TargetWins = 31 }, Confidence = 60, HiredSeason = 2026, WarnedSeason = 2027, RebuildUsed = true };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Develop, 28, 34, None, new DateOnly(2029, 5, 7), 2028, relegated: true);
        _out.WriteLine(body);
        Assert.True(sacked, body);
        Assert.Contains("gave you a final warning last season, and the club has gone down", body);
    }

    [Fact]
    public void H305_a_warned_coachs_winning_season_is_never_the_sack()
    {
        var (_, gl, team) = World(patience: 19);
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Title, TargetWins = 40 }, Confidence = 30, HiredSeason = 2025, WarnedSeason = 2026 };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Playoffs, 36, 26, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body);
        Assert.False(sacked, body);
    }

    [Fact]
    public void H302_a_kept_coach_after_a_failed_season_is_told_his_future()
    {
        var (top, _, team) = World(patience: 19);
        // The Kessler case: relegated with "stay up" set, kept by a patient owner.
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 30, Survive = true }, Confidence = 45, HiredSeason = 2025 };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), top, team, SeasonGoal.Develop, 20, 62, None, new DateOnly(2028, 5, 7), 2027, relegated: true);
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.Contains("going down", body);
        Assert.True(body.Contains("final warning") || body.Contains("Next season has to be better"), body);
        if (job.Confidence <= Board.FinalWarningLine) Assert.Equal(2027, job.WarnedSeason);

        // The words sit before the confidence line, once.
        Assert.Equal("A. Consider this a final warning. Board confidence: 20/100.", Board.WithFuture("A. Board confidence: 20/100.", true));
        Assert.Equal("A. Next season has to be better. AD confidence: 35/100.", Board.WithFuture("A. AD confidence: 35/100.", false));
        Assert.True(Board.SaysTheFuture("x. Consider this a final warning."));
    }

    [Fact]
    public void H302_a_good_season_at_low_confidence_gets_no_threat()
    {
        var (_, gl, team) = World(patience: 19);
        var job = new JobState { Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 31 }, Confidence = 15, HiredSeason = 2025 };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Playoffs, 35, 27, None, new DateOnly(2028, 5, 7), 2027);
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.DoesNotContain("final warning", body);
        Assert.DoesNotContain("Next season has to be better", body);
        Assert.Equal(0, job.WarnedSeason);
    }

    [Fact]
    public void H305_the_warning_survives_a_save_and_older_saves_have_none()
    {
        var job = new JobState { WarnedSeason = 2026 };
        var back = System.Text.Json.JsonSerializer.Deserialize<JobState>(System.Text.Json.JsonSerializer.Serialize(job))!;
        Assert.Equal(2026, back.WarnedSeason);
        var old = System.Text.Json.JsonSerializer.Deserialize<JobState>("{\"Employed\":true,\"Confidence\":30}")!;
        Assert.Equal(0, old.WarnedSeason);
    }
}
