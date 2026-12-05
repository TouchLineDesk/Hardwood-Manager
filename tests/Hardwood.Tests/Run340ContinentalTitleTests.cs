using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>H372 (run 340): a EuroLeague title counts in the season review. Real Madrid won the EuroLeague, lost in the ACB
/// playoffs and read "disappointed with the playoff exit", and the coach's reputation ignored the title.</summary>
public class Run340ContinentalTitleTests
{
    private readonly ITestOutputHelper _out;
    public Run340ContinentalTitleTests(ITestOutputHelper output) => _out = output;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (LeagueContext ctx, Team team) Acb()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = 10;
        return (new LeagueContext("Liga ACB", league.Teams, 34, 8, false, null, -5, 1), team);
    }

    private static JobState Job() => new()
    {
        Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 25 }, Confidence = 60, HiredSeason = 2025,
    };

    [Fact]
    public void A_euroleague_title_is_named_and_counted_when_the_league_goal_is_missed()
    {
        var (ctx, team) = Acb();
        var plain = Job(); var plainCoach = new Coach { Reputation = 28 };
        var (_, plainBody, _) = Board.SeasonReview(plain, plainCoach, ctx, team, SeasonGoal.Playoffs, 26, 8, None, new DateOnly(2027, 5, 24), 2026);
        var won = Job(); var wonCoach = new Coach { Reputation = 28 };
        var (title, body, sacked) = Board.SeasonReview(won, wonCoach, ctx, team, SeasonGoal.Playoffs, 26, 8, None, new DateOnly(2027, 5, 24), 2026,
            continentalTitle: "EuroLeague");
        _out.WriteLine(plainBody + $"\n  confidence {plain.Confidence:0}, reputation {plainCoach.Reputation:0.0}\n\n" + body
            + $"\n  confidence {won.Confidence:0}, reputation {wonCoach.Reputation:0.0}");

        Assert.False(sacked);
        Assert.Equal("Season review", title);
        Assert.Contains("won the EuroLeague", body);
        Assert.Contains("pleased with the EuroLeague title", body);
        Assert.DoesNotContain("disappointed", body);
        Assert.True(won.Confidence >= 60, "a continental title never comes with a fall");
        Assert.True(won.Confidence > plain.Confidence);
        Assert.True(wonCoach.Reputation > plainCoach.Reputation + 2, "the title counts in the coach's reputation");
        Assert.Equal(2027, won.ProtectedSeason); // next season is protected
    }

    [Fact]
    public void A_title_on_top_of_a_goal_met_keeps_the_usual_verdict_and_names_both()
    {
        var (ctx, team) = Acb();
        var job = Job();
        var (_, body, _) = Board.SeasonReview(job, new Coach(), ctx, team, SeasonGoal.Title, 28, 6, None, new DateOnly(2027, 5, 24), 2026,
            continentalTitle: "EuroLeague");
        _out.WriteLine(body);
        Assert.Contains("won the EuroLeague", body);
        Assert.DoesNotContain("though the league goal", body);
        Assert.Contains("is delighted: the EuroLeague title on top of the league goal", body);
    }

    [Fact]
    public void Home_names_the_seasons_titles_once_the_review_has_judged_them()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, players: false);
        var madrid = world.Competitions.First(c => c.Key == Competitions.Spain).Clubs.Single(t => t.Abbreviation == "RMA");
        var s = GameSession.NewGame(31, madrid.Id, null);
        Assert.Empty(s.SeasonHonours()); // before the review: nothing

        var euro = s.World.Competitions.First(c => c.Key == Competitions.Elite);
        euro.Season.ChampionId = s.HumanTeam.Id; euro.Season.Stage = CompetitionSeason.Complete;
        Assert.Equal("EuroLeague", s.ContinentalTitleWon(s.HumanTeam.Id));
        Assert.Empty(s.SeasonHonours()); // still not reviewed

        s.Job.Current!.Achieved = SeasonGoal.Title;
        Assert.Equal(new[] { "Liga ACB champions", "EuroLeague champions" }, s.SeasonHonours());
        s.Job.Current.Achieved = SeasonGoal.Playoffs;
        Assert.Equal(new[] { "EuroLeague champions" }, s.SeasonHonours());
        euro.Season.Stage = CompetitionSeason.RegularSeason; // a final not yet played counts for nothing
        Assert.Empty(s.SeasonHonours());
    }

    [Fact]
    public void A_continental_title_is_never_a_sacking_or_a_final_warning()
    {
        // Review (run 340): warned last season, a losing league record and the goal missed, but the EuroLeague won.
        var (ctx, team) = Acb();
        var warned = Job(); warned.Confidence = 22; warned.WarnedSeason = 2025;
        var (title, body, sacked) = Board.SeasonReview(warned, new Coach(), ctx, team, SeasonGoal.Develop, 15, 19, None, new DateOnly(2027, 5, 24), 2026,
            continentalTitle: "EuroLeague");
        _out.WriteLine(body);
        Assert.False(sacked, body);
        Assert.Equal("Season review", title);
        Assert.DoesNotContain("final warning", body);
        Assert.Contains("pleased with the EuroLeague title", body);

        // A first season at low confidence: no final warning either.
        var first = Job(); first.Confidence = 15; first.HiredSeason = 2026;
        var (_, body2, sacked2) = Board.SeasonReview(first, new Coach(), ctx, team, SeasonGoal.Develop, 15, 19, None, new DateOnly(2027, 5, 24), 2026,
            continentalTitle: "EuroLeague");
        _out.WriteLine(body2);
        Assert.False(sacked2);
        Assert.DoesNotContain("final warning", body2);
        Assert.Equal(0, first.WarnedSeason);
    }
}
