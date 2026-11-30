using Hardwood.Core;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Xunit;
using Hardwood.Core.World;

namespace Hardwood.Tests;

/// <summary>
/// H70 (run 268): a pro "develop the squad and show progress" owner judges the progress. Hunt 42's Wichita (tier 5, seed 77)
/// read "Franklin Abernathy is satisfied" after 20-42, 8-54, 16-46, 14-48, 13-49, 15-47 and 16-46 against targets of 17-18,
/// with no warning in eight seasons.
/// </summary>
public class Run268DevelopVerdictTests
{
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (LeagueContext ctx, Team team) Tier5()
    {
        var nabl = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(nabl, 77, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        var local = world.Competitions.First(c => UsaPyramid.Level(c.Key) == 5);
        var ctx = LeagueContext.Of(local);
        var team = local.Clubs.OrderBy(t => Board.ProjectedRank(ctx, t)).Last();
        return (ctx, team);
    }

    private static JobState DevelopJob(LeagueContext ctx, Team team, int target, double confidence = 60, double? lastPct = null)
    {
        var e = Board.SetExpectations(ctx, team, 2027);
        e.Goal = SeasonGoal.Develop; e.Survive = false; e.TargetWins = target; e.Demands.Clear();
        return new JobState { Current = e, Confidence = confidence, HiredSeason = 2025, LastSeasonPct = lastPct };
    }

    [Fact]
    public void A_losing_season_well_short_of_a_develop_target_is_no_progress()
    {
        var (ctx, team) = Tier5();
        Assert.True(ctx.Grassroots);
        int games = ctx.SeasonGames;
        // 13-49 against 17 (Wichita, 2032), after 14-48 the season before.
        int w = 13 * games / 62, l = games - w, target = 17 * games / 62;
        var job = DevelopJob(ctx, team, target, 60, lastPct: (w + 1) / (double)games);
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, w, l, None, new DateOnly(2028, 5, 3), 2027);
        Assert.False(sacked);
        Assert.DoesNotContain("is satisfied", body);
        Assert.Contains("wanted to see progress", body);
        Assert.Contains("no better than last season", body);
        Assert.True(job.Confidence < 60, $"confidence rose to {job.Confidence} on no progress");
    }

    [Fact]
    public void A_win_short_or_a_clear_gain_on_last_season_still_counts_as_progress()
    {
        var (ctx, team) = Tier5();
        int games = ctx.SeasonGames, target = 17 * games / 62;
        // One win short: progress, and the verdict names the target.
        var near = DevelopJob(ctx, team, target);
        var (_, body, _) = Board.SeasonReview(near, new Coach(), ctx, team, SeasonGoal.Develop, target - 1, games - target + 1, None, new DateOnly(2028, 5, 3), 2027);
        Assert.Contains("is satisfied with the progress, though", body);
        Assert.Contains($"{target}-win target", body);
        Assert.True(near.Confidence >= 60 && near.Confidence <= 60 + Board.ShortProgressRise);
        // ...but a losing season short of the target earns no protection for next season (Tucson, 16-46 against 17).
        Assert.NotEqual(2028, near.ProtectedSeason);

        // Well short, but four wins past last season: that is progress too.
        int w = target - 5;
        var gain = DevelopJob(ctx, team, target, 60, lastPct: (w - 4) / (double)games);
        var (_, gained, _) = Board.SeasonReview(gain, new Coach(), ctx, team, SeasonGoal.Develop, w, games - w, None, new DateOnly(2028, 5, 3), 2027);
        Assert.Contains("is satisfied with the progress (4 more wins than last season), though", gained);
        Assert.True(gain.Confidence >= 60);
    }

    [Fact]
    public void Seasons_of_no_progress_lead_to_a_warning_and_never_to_satisfied()
    {
        // Wichita's run after its first season: 8-54 (18), then 16-46, 14-48, 13-49, 15-47, 16-46 (17), scaled to this league.
        var (ctx, team) = Tier5();
        int games = ctx.SeasonGames;
        int Scale(int x) => (int)Math.Round(x * games / 62.0);
        var seasons = new[] { (8, 18), (16, 17), (14, 17), (13, 17), (15, 17), (16, 17) };
        var job = new JobState { Confidence = 60, HiredSeason = 2026, LastSeasonPct = 20 / 62.0 };
        var bodies = new List<string>();
        bool sacked = false;
        int year = 2027;
        foreach (var (w62, t62) in seasons)
        {
            var e = Board.SetExpectations(ctx, team, year);
            e.Goal = SeasonGoal.Develop; e.Survive = false; e.TargetWins = Scale(t62); e.Demands.Clear();
            job.Current = e;
            int w = Scale(w62);
            var (_, body, s) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, w, games - w, None, new DateOnly(year + 1, 5, 3), year);
            bodies.Add(body);
            if (s) { sacked = true; break; }
            year++;
        }
        // Not one season of these reads a bare "satisfied", and the reviews alone take the board from 60 to the owner's
        // "concerned" line (35) or close to it (60 → 36 here); the weekly drift on a losing pace comes on top in a real career.
        Assert.DoesNotContain(bodies, b => b.Contains(" is satisfied.", StringComparison.Ordinal));
        Assert.True(sacked || job.Confidence < 40, $"confidence {job.Confidence} after six losing seasons:\n{string.Join("\n---\n", bodies)}");
    }

    [Fact]
    public void A_coach_hired_mid_season_is_not_judged_on_progress_he_inherited()
    {
        // The review of #338: hired at 4-40, he went 10-8; the season ended 14-48 against 17.
        var (ctx, team) = Tier5();
        int games = ctx.SeasonGames, target = 17 * games / 62, w = 14 * games / 62;
        var job = DevelopJob(ctx, team, target);
        job.HiredSeason = 2027; job.HiredWins = 4; job.HiredLosses = 40;
        var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, w, games - w, None, new DateOnly(2028, 5, 3), 2027);
        Assert.DoesNotContain("wanted to see progress", body);
    }

    [Fact]
    public void College_and_survival_goals_are_unchanged_by_the_pro_rule()
    {
        var (ctx, team) = Tier5();
        var e = Board.SetExpectations(ctx, team, 2027);
        e.Goal = SeasonGoal.Develop; e.TargetWins = 20; e.Survive = true;
        Assert.False(Board.NoProProgress(e, ctx, SeasonGoal.Develop, 5, 30, null));
        e.Survive = false;
        Assert.True(Board.NoProProgress(e, ctx, SeasonGoal.Develop, 5, 30, null));
        Assert.False(Board.NoProProgress(e, ctx, SeasonGoal.Playoffs, 5, 30, null)); // a goal beaten
        Assert.False(Board.NoProProgress(e, ctx, SeasonGoal.Develop, 18, 17, null)); // a winning season
    }
}
