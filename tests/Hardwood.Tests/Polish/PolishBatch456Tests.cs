using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of run 456 (hunt 84 and Danny's polish list): a capped target turns a place goal into "show
/// progress" and a missed place goal earns no per-win lift (H633); a losing record that only met its target is no delight
/// (H634); the weekly ceiling says when the losing record holds it (H635); no selling below the roster minimum in season
/// (H592); the home side's discs never look like the away side's white (H604).</summary>
public class PolishBatch456Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch456Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();
    private static readonly DateOnly June = new(2028, 5, 8);

    private static (LeagueContext, League) Nba()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        foreach (var t in league.Teams) { t.Owner.Patience = 10; t.Owner.Ambition = 10; }
        return (LeagueContext.Nabl(league), league);
    }

    private static JobState Job(Team t, SeasonGoal goal, int target, double now, double start) => new()
    {
        Confidence = now, HiredSeason = 2024, SeasonStartSeason = 2027, SeasonStartConfidence = start,
        Current = new Expectations { Season = 2027, Goal = goal, TargetWins = target, TeamId = t.Id },
    };

    /// <summary>H633: Altiri Chiba, after 17-43, was set "make the playoffs (that takes about 21 wins)".</summary>
    [Fact]
    public void A_place_goal_follows_any_cut_the_cap_makes()
    {
        var (ctx, league) = Nba();
        var best = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).First();
        // Missed the playoffs at 22-60 against 36: the place asks more than 22 + 6.
        var prev = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.Playoffs, TargetWins = 36, Wins = 22, Achieved = SeasonGoal.Develop };
        var next = Board.NextExpectations(ctx, best, 2028, prev, "nabl", 1, 1);
        _out.WriteLine($"{best.Abbreviation} after 22-60 v 36: {next.Goal}, {next.TargetWins} ({Board.GoalText(next, ctx)})");
        Assert.True(next.TargetWins <= 22 + Board.TargetRiseOverWins);
        Assert.Equal(SeasonGoal.Develop, next.Goal);
        Assert.DoesNotContain(Demand.MakePlayoffs, next.Demands);
        // A near miss trimmed by a win keeps its place goal (review): 38-44 against 45.
        var near = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.Playoffs, TargetWins = 45, Wins = 38, Achieved = SeasonGoal.Develop };
        var kept = Board.NextExpectations(ctx, best, 2028, near, "nabl", 1, 1);
        _out.WriteLine($"after 38-44 v 45: {kept.Goal}, {kept.TargetWins}");
        Assert.True(kept.TargetWins >= 43, $"target {kept.TargetWins}");
        Assert.NotEqual(SeasonGoal.Develop, kept.Goal);
    }

    /// <summary>H633: Altiri Chiba went 30-30, missed the playoffs, and the owner went 47 → 85.</summary>
    [Fact]
    public void A_missed_place_goal_earns_no_per_win_lift()
    {
        var (ctx, league) = Nba();
        var team = league.Teams[5];
        var job = Job(team, SeasonGoal.Playoffs, 30, 85, 47);
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Develop, 45, 37, None, June, 2027).body;
        _out.WriteLine($"{job.Confidence:0}: {body}");
        Assert.True(job.Confidence <= 47 + Board.YearRiseCap + 0.01, $"confidence {job.Confidence}");
        // The goal met, the same record may still rise past the cap.
        var met = Job(team, SeasonGoal.Playoffs, 30, 85, 47);
        Board.SeasonReview(met, new Coach(), ctx, team, SeasonGoal.Playoffs, 45, 37, None, June, 2027);
        Assert.True(met.Confidence > 47 + Board.YearRiseCap, $"met {met.Confidence}");
    }

    /// <summary>H635: Charlotte at 13-14: "rises at most 4 points over a season like this" didn't say the losing record was why.</summary>
    [Fact]
    public void The_weekly_ceiling_names_the_losing_record()
    {
        var (ctx, league) = Nba();
        var team = league.Teams[5];
        var outlook = Board.Outlook(Job(team, SeasonGoal.Develop, 10, 60, 60), ctx, team, 20, 30, None, new DateOnly(2027, 2, 1))!;
        var rise = outlook.Drivers.FirstOrDefault(d => d.Label == "A season's rise");
        _out.WriteLine(string.Join("\n", outlook.Drivers.Select(d => $"{d.Label}: {d.Text} {d.Points:0.0}")));
        Assert.NotNull(rise);
        Assert.Contains("under .500", rise!.Text);
        // From a low start the season's rise is the tighter limit, and the line says so (review).
        var low = Board.Outlook(Job(team, SeasonGoal.Develop, 10, 60, 30), ctx, team, 20, 30, None, new DateOnly(2027, 2, 1))!;
        var lowRise = low.Drivers.FirstOrDefault(d => d.Label == "A season's rise");
        if (lowRise != null) Assert.Contains("rises at most", lowRise.Text);
    }

    /// <summary>H634: Charlotte went 34-48 twice, met a "show progress" target of 34, and the owner was "delighted".</summary>
    [Fact]
    public void A_losing_record_that_only_met_its_target_is_no_delight()
    {
        var (ctx, league) = Nba();
        var team = league.Teams[5];
        var job = Job(team, SeasonGoal.Develop, 34, 60, 60);
        job.LastSeasonPct = 34 / 82.0;
        var body = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.PlayIn, 34, 48, None, June, 2027).body;
        _out.WriteLine(body);
        Assert.DoesNotContain("is delighted", body);
        Assert.Contains("is satisfied: the goal was met, but 34-48 is still a losing record, no better than last season", body);
        // A clear beat on a winning record is still a delight.
        var good = Board.SeasonReview(Job(team, SeasonGoal.Develop, 34, 60, 60), new Coach(), ctx, team, SeasonGoal.Playoffs, 48, 34, None, June, 2027).body;
        Assert.Contains("is delighted", good);
    }

    /// <summary>H592: Rook sold the Go-Go down to 11 of 13 in January and played the season out short.</summary>
    [Fact]
    public void A_sale_that_leaves_the_roster_short_in_season_is_refused()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-short-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            Assert.NotEqual(SessionPhase.Offseason, s.Phase);
            while (s.HumanTeam.Roster.Count > s.MyRosterMin + 1) s.HumanTeam.Roster.RemoveAt(s.HumanTeam.Roster.Count - 1);
            Assert.Null(s.SaleBlocked());
            s.HumanTeam.Roster.RemoveAt(s.HumanTeam.Roster.Count - 1);
            var p = s.HumanTeam.Roster.First();
            var buyer = s.League.Teams.First(t => t != s.HumanTeam);
            var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = 1_000_000, Expires = s.Today.AddDays(7) };
            s.IncomingBids.Add(bid);
            string reply = s.AcceptBid(bid);
            _out.WriteLine(reply);
            Assert.Contains($"you'd have {s.MyRosterMin - 1} of the {s.MyRosterMin}", reply);
            Assert.Contains(p, s.HumanTeam.Roster);
            Assert.Contains(bid, s.IncomingBids);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    /// <summary>H604: the Spurs' silver discs looked like the Pelicans' white ones in the paint.</summary>
    [Fact]
    public void A_light_home_kit_wears_a_dark_one()
    {
        static double L(Avalonia.Media.Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        var silver = LiveGameViewModel.HomeKits("#C4CED4", "#000000");
        Assert.True(L(silver.Kit) < LiveGameViewModel.HomeKitDark, $"kit {silver.Kit}");
        var pale = LiveGameViewModel.HomeKits("#E8E8E8", "#D0D0D0");
        Assert.True(L(pale.Kit) < LiveGameViewModel.HomeKitLight, $"kit {pale.Kit}");
        // A dark primary is worn as it is.
        var celtics = LiveGameViewModel.HomeKits("#007A33", "#BA9653");
        Assert.Equal(Avalonia.Media.Color.Parse("#007A33"), celtics.Kit);
    }
}
