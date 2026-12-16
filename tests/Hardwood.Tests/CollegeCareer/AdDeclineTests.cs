using System.Text.Json;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>
/// H549 (Danny's dynasty item 2): a worse college record and a worse conference finish never raise the AD's confidence.
/// Virginia Tech (CriticBot college 31) went 18-11 (7th in the ACC) then 17-13 (14th) and its AD rose 66 → 79, "sees progress".
/// </summary>
public class AdDeclineTests
{
    private readonly ITestOutputHelper _out;
    public AdDeclineTests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static readonly DateOnly Spring = new(2027, 4, 8);

    private static (LeagueContext Ctx, Team Team) College(int games = 30)
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = new LeagueContext("College basketball", league.Teams, games, 68, false, null, -10, 0, true);
        var team = league.Teams[5];
        team.Owner.Patience = 10; team.Owner.Ambition = 10;
        return (ctx, team);
    }

    private static Expectations Develop(Team team, int season, int target) =>
        new() { Season = season, Goal = SeasonGoal.Develop, TargetWins = target, TeamId = team.Id, League = "college" };

    /// <summary>Two springs at one program: an 18-11 season, then a summer and a season whose weekly drift lifted the AD to
    /// <paramref name="drifted"/>, reviewed at <paramref name="w"/>-<paramref name="l"/> and conference place <paramref name="place"/>.</summary>
    private (JobState Job, double FirstEnd, string Verdict) TwoSeasons(int w, int l, int place, double drifted, int march = -1, int target2 = 21)
    {
        var (ctx, team) = College();
        var job = new JobState { Confidence = 55, HiredSeason = 2025, SeasonStartSeason = 2026, SeasonStartConfidence = 55, LastSeasonPct = 0.5, Current = Develop(team, 2026, 15) };
        Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 18, 11, None, new DateOnly(2027, 4, 8), 2026, conferencePlace: 7);
        double firstEnd = job.Confidence;
        job.Current = Develop(team, 2027, target2);
        job.SeasonStartSeason = 2027; job.SeasonStartConfidence = firstEnd;
        job.Confidence = drifted;
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, w, l, None, new DateOnly(2028, 4, 8), 2027, madnessRound: march, conferencePlace: place).body;
        string verdict = body.Split('\n').Last();
        _out.WriteLine($"18-11 7th → {firstEnd:0}; {w}-{l} {place} (drift {drifted}) → {job.Confidence:0} · {verdict}");
        return (job, firstEnd, verdict);
    }

    [Theory]
    [InlineData(79)]
    [InlineData(95)]
    [InlineData(40)]
    public void Virginia_Techs_step_back_never_raises_confidence_or_reads_as_progress(double drifted)
    {
        var (job, firstEnd, verdict) = TwoSeasons(17, 13, 14, drifted);
        Assert.True(job.Confidence <= firstEnd + 1e-9, $"{firstEnd} → {job.Confidence}");
        Assert.True(job.Current!.Declined);
        Assert.False(job.Current.Met);
        Assert.DoesNotContain("sees progress", verdict);
        Assert.DoesNotContain("satisfied", verdict);
        Assert.DoesNotContain("pleased", verdict);
        Assert.Contains("went backwards", verdict);
        Assert.Contains("14th in the conference after 7th", verdict);
    }

    [Fact]
    public void A_step_back_that_still_beats_a_low_target_holds_but_doesnt_rise()
    {
        var (job, firstEnd, verdict) = TwoSeasons(17, 13, 9, 88, target2: 14);
        Assert.True(job.Confidence <= firstEnd + 1e-9, $"{firstEnd} → {job.Confidence}");
        Assert.DoesNotContain("delighted", verdict);
        Assert.DoesNotContain("sees progress", verdict);
    }

    [Fact]
    public void A_better_record_or_a_better_finish_or_a_longer_March_is_not_a_decline()
    {
        var better = TwoSeasons(20, 10, 5, 75);
        Assert.False(better.Job.Current!.Declined);
        Assert.True(better.Job.Confidence > better.FirstEnd, $"{better.FirstEnd} → {better.Job.Confidence}");
        // One win fewer but up the table: not backwards.
        Assert.False(TwoSeasons(17, 13, 5, 75).Job.Current!.Declined);
        // One win fewer, but into March after missing it.
        Assert.False(TwoSeasons(17, 13, 14, 75, march: 1).Job.Current!.Declined);
    }

    [Fact]
    public void A_first_season_and_the_pros_are_never_judged_as_a_decline()
    {
        var (ctx, team) = College();
        var first = new JobState { Confidence = 70, HiredSeason = 2026, SeasonStartSeason = 2026, SeasonStartConfidence = 70, LastSeasonPct = 0.8, Current = Develop(team, 2026, 15) };
        Assert.False(Board.CollegeDecline(first, ctx, 2026, 15, 15, 9, -1));
        var pro = new LeagueContext("NBA", ctx.Teams, 82, 16, true, null, 0, 0, false);
        var proJob = new JobState { Confidence = 70, HiredSeason = 2024, LastSeasonPct = 0.8, Current = new Expectations { Season = 2026, Goal = SeasonGoal.Playoffs, TargetWins = 41, TeamId = team.Id, League = "nba" } };
        Assert.False(Board.CollegeDecline(proJob, pro, 2026, 40, 42, 9, -1));
        Board.SeasonReview(proJob, new Coach(), pro, team, SeasonGoal.Playoffs, 40, 42, None, Spring, 2026);
        Assert.Null(proJob.LastReviewConfidence);
        Assert.Null(proJob.Current!.Declined);
    }

    [Fact]
    public void An_older_saves_first_spring_isnt_judged_then_the_next_one_is()
    {
        var (ctx, team) = College();
        // Saved before this build: last season's share is kept, its place, March and closing confidence aren't.
        var job = new JobState { Confidence = 70, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = 64, LastSeasonPct = 18 / 29.0, Current = Develop(team, 2027, 21) };
        Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 17, 13, None, Spring, 2027, conferencePlace: 3);
        Assert.False(job.Current!.Declined);
        // The review keeps what the next one needs.
        Assert.Equal(job.Confidence, job.LastReviewConfidence);
        Assert.Equal(3, job.LastConferencePlace);
        Assert.Equal(-1, job.LastMadnessRound);
        double end = job.Confidence;
        job.Current = Develop(team, 2028, 20); job.SeasonStartSeason = 2028; job.SeasonStartConfidence = end - 4; job.Confidence = 90;
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 15, 15, None, Spring.AddYears(1), 2028, conferencePlace: 8).body;
        _out.WriteLine($"{end:0} → {job.Confidence:0} · {body.Split('\n').Last()}");
        Assert.True(job.Current!.Declined);
        Assert.True(job.Confidence <= end - 4 + 1e-9, $"{job.Confidence}");   // never above where the season began
        Assert.Contains("went backwards", body);
    }

    [Fact]
    public void A_step_back_that_still_made_March_says_so_and_a_title_never_does()
    {
        var (ctx, team) = College();
        var job = new JobState { Confidence = 60, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = 70, LastSeasonPct = 20 / 30.0,
            LastConferencePlace = 4, LastMadnessRound = 2, LastReviewConfidence = 70, Current = new Expectations { Season = 2027, Goal = SeasonGoal.Playoffs, TargetWins = 17, TeamId = team.Id, League = "college" } };
        job.Confidence = 82;
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Playoffs, 19, 11, None, Spring, 2027, madnessRound: 1, seed: 9, conferencePlace: 6).body;
        string verdict = body.Split('\n').Last();
        _out.WriteLine($"{job.Confidence:0} · {verdict}");
        Assert.True(job.Current!.Declined);
        Assert.True(job.Confidence <= 70 + 1e-9, $"{job.Confidence}");
        Assert.Contains("slipped from last season", verdict);
        var champ = new JobState { Confidence = 80, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = 80, LastSeasonPct = 0.9,
            LastConferencePlace = 1, LastMadnessRound = 7, LastReviewConfidence = 90, Current = new Expectations { Season = 2027, Goal = SeasonGoal.Title, TargetWins = 26, TeamId = team.Id, League = "college" } };
        Board.SeasonReview(champ, new Coach(), ctx, team, SeasonGoal.Title, 25, 5, None, Spring, 2027, madnessRound: 7, seed: 1, conferencePlace: 2);
        Assert.False(champ.Current!.Declined);
    }

    [Fact]
    public void K40_the_weekly_drift_lifts_a_college_AD_at_most_twenty_over_a_season()
    {
        var (ctx, team) = College();
        // Virginia Tech (seed 31): a 27 after a 10-20 season, then 18-12 against a 13-win target drifted to 76 before the review.
        var job = new JobState { Confidence = 27, HiredSeason = 2025, LastSeasonPct = 1 / 3.0, Current = Develop(team, 2029, 13) };
        int w = 0, l = 0;
        for (int g = 0; g < 30; g++)
        {
            if (g % 5 == 4) l++; else w++;
            Board.Weekly(job, ctx, team, w, l, None, new DateOnly(2029, 11, 10).AddDays(4 * g), 2029);
        }
        _out.WriteLine($"{w}-{l}: 27 → {job.Confidence:0} in the weekly drift");
        Assert.True(job.Confidence <= 27 + Board.YearRiseCap + 1e-9, $"{job.Confidence}");
        Assert.True(job.Confidence > 40, $"{job.Confidence}");
        Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, w, l, None, Spring, 2029, conferencePlace: 6);
        Assert.InRange(job.Confidence, 41, 27 + Board.YearRiseCap);
        // The pros keep more of their drift: H629 (run 452) lets a pro season past its target rise further than a college one.
        var pro = new LeagueContext("NBA", ctx.Teams, 82, 16, true, null, 0, 0, false);
        var proJob = new JobState { Confidence = 27, HiredSeason = 2025, Current = new Expectations { Season = 2029, Goal = SeasonGoal.Playoffs, TargetWins = 35, TeamId = team.Id, League = "nba" } };
        w = 0; l = 0;
        for (int g = 0; g < 82; g++)
        {
            if (g % 5 == 4) l++; else w++;
            if (g % 3 == 2) Board.Weekly(proJob, pro, team, w, l, None, new DateOnly(2029, 10, 25).AddDays(2 * g), 2029);
        }
        Assert.True(proJob.Confidence > 27 + Board.YearRiseCap, $"{proJob.Confidence}");
        Assert.True(proJob.Confidence <= Board.RiseCeiling(27, (w - 35) * 82.0 / (w + l), college: false) + 1e-9, $"{proJob.Confidence}");
    }

    [Fact]
    public void The_new_fields_survive_a_save_and_stay_out_of_older_jobs()
    {
        var job = new JobState { LastReviewConfidence = 66, LastConferencePlace = 7, LastMadnessRound = -1 };
        var back = JsonSerializer.Deserialize<JobState>(JsonSerializer.Serialize(job))!;
        Assert.Equal(66, back.LastReviewConfidence);
        Assert.Equal(7, back.LastConferencePlace);
        Assert.Equal(-1, back.LastMadnessRound);
        string plain = JsonSerializer.Serialize(new JobState { Current = new Expectations() });
        Assert.DoesNotContain("LastReviewConfidence", plain);
        Assert.DoesNotContain("LastConferencePlace", plain);
        Assert.DoesNotContain("LastMadnessRound", plain);
        Assert.DoesNotContain("Declined", plain);
        // An older save's job loads with none of them.
        var old = JsonSerializer.Deserialize<JobState>("{\"Confidence\":70,\"LastSeasonPct\":0.6}")!;
        Assert.Null(old.LastReviewConfidence);
    }
}
