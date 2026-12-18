using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 14 (hunt 75): a league champion that stays down keeps the job (H580); a first season that
/// reached the conference finals is no final warning (H582); the Board names a missed target after the season (H536); a hurt
/// starter is a heads-up naming his stand-in (H557); the live top bar carries the score (H555); the B.League plays 60 (H572);
/// a pro coach's digest of only recruiting isn't sent and "Signing day" goes last (H579, H584); and the Lows H576, H577.</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch432Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch432Tests(ITestOutputHelper o) => _out = o;
    private static readonly Dictionary<int, PlayerSeasonStats> None = new();

    private static (LeagueContext gl, LeagueContext nba, Team team) Contexts()
    {
        var league = new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        GameWorld.Generate(league, 3, Array.Empty<string>(), new DateOnly(2026, 10, 1));
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams.First();
        team.Owner.Patience = 8;
        return (new LeagueContext("NBA G League", league.Teams, 62, 16, false, null, -10, 2), LeagueContext.Nabl(league), team);
    }

    /// <summary>H580: the Aces, warned last season, won the G League at 29-33 against 38 but weren't a division winner, so
    /// they stayed down; the review sacked the coach.</summary>
    [Fact]
    public void A_league_champion_that_stays_down_keeps_the_job()
    {
        var (gl, _, team) = Contexts();
        var job = new JobState
        {
            Confidence = 18, HiredSeason = 2024, SeasonStartSeason = 2026, SeasonStartConfidence = 22, WarnedSeason = 2025,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.SecondRound, TargetWins = 38, TeamId = team.Id, PromoteNote = "win the Mojave division, then the promotion playoff, to go straight back up" },
        };
        Assert.True(job.Current.PromotionGoal);
        var (title, body, sacked) = Board.SeasonReview(job, new Coach(), gl, team, SeasonGoal.Title, 29, 33, None, new DateOnly(2027, 5, 8), 2026, goingUp: false);
        _out.WriteLine($"{title}\n{body}\n{job.Confidence}");
        Assert.False(sacked);
        Assert.Contains("delighted with the title, but the club stays down", body);
        Assert.DoesNotContain("warning", body);
        Assert.True(job.Confidence >= Board.TitleFloor);
        Assert.NotEqual(2026, job.WarnedSeason);
    }

    /// <summary>H582: Tyrell's OKC, 48-34 and a conference final in the coach's first season against a title goal of 59 wins,
    /// read "Consider this a final warning".</summary>
    [Fact]
    public void A_first_season_conference_final_is_no_final_warning()
    {
        var (_, nba, team) = Contexts();
        var job = new JobState
        {
            Confidence = 20, HiredSeason = 2026, SeasonStartSeason = 2026, SeasonStartConfidence = 60,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 59, TeamId = team.Id },
        };
        var (_, body, sacked) = Board.SeasonReview(job, new Coach(), nba, team, SeasonGoal.ConferenceFinals, 48, 34, None, new DateOnly(2027, 5, 8), 2026);
        _out.WriteLine($"{body}\n{job.Confidence}");
        Assert.False(sacked);
        Assert.DoesNotContain("final warning", body);
        Assert.True(job.Confidence >= Board.FirstSeasonRunFloor);
        // A first season that went out in the first round on a losing record still gets the warning, as before.
        var poor = new JobState
        {
            Confidence = 10, HiredSeason = 2026, SeasonStartSeason = 2026, SeasonStartConfidence = 40,
            Current = new Expectations { Season = 2026, Goal = SeasonGoal.Title, TargetWins = 59, TeamId = team.Id },
        };
        var weak = Board.SeasonReview(poor, new Coach(), nba, team, SeasonGoal.Develop, 30, 52, None, new DateOnly(2027, 5, 8), 2026).body;
        Assert.Contains("final warning", weak);
    }

    /// <summary>H557: a hurt starter is told once as a heads-up that names who starts instead, not NEEDS YOU every day.</summary>
    [Fact]
    public void A_hurt_starter_names_his_stand_in_and_is_not_needs_you()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026).Item1.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        var team = s.HumanTeam;
        var five = Hardwood.Core.Engine.Lineups.StartingFive(team, s.Today);
        team.DepthChart = new DepthChart { Starters = five.Select(p => p.Id).ToList(), MinutesTargets = five.ToDictionary(p => p.Id, _ => 30.0) };
        five[0].Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.Today.AddDays(12) };
        var task = Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, new Hardwood.Core.Guide.GuideProgress())
            .Single(t => t.Key.StartsWith("hurt-", StringComparison.Ordinal));
        _out.WriteLine($"{task.Priority} {task.Title} · {task.Detail}");
        Assert.False(task.NeedsYou);
        var standIn = Hardwood.Core.Engine.Lineups.StartingFive(team, s.Today).Single(p => !team.DepthChart.Starters.Contains(p.Id));
        Assert.Contains($"{standIn.Name} starts instead", task.Title);
    }

    /// <summary>H555: the live top bar carries the game's score, so the season record beside it isn't read as the score.</summary>
    [Fact]
    public void The_live_top_bar_carries_the_score()
    {
        Assert.Equal("Now: 33-47 vs DET · Q2", LiveGameViewModel.TopBarLine(true, "DET", "Q2", false, 33, 47));
        Assert.Equal("Final: L 91-117 at WAS", LiveGameViewModel.TopBarLine(false, "WAS", "Q4", true, 91, 117));
    }

    /// <summary>H572: the B.League's clubs play 60 games, the real B1 length (two passes and ten rounds of a third), and the
    /// season still ends before the summer.</summary>
    [Fact]
    public void The_B_League_plays_sixty()
    {
        var (league, world) = RealWorldData.NewWorld(31);
        var comp = world.Competitions.First(c => c.Profile.Short == "BLG");
        var games = comp.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason)
            .SelectMany(f => new[] { f.HomeId, f.AwayId }).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        _out.WriteLine($"{comp.Clubs.Count} clubs, {games.Values.Min()}-{games.Values.Max()} games, last {comp.Season.Fixtures.Max(f => f.Date)}");
        Assert.Equal(26, comp.Clubs.Count);
        Assert.All(comp.Clubs, t => Assert.Equal(60, games[t.Id]));
        Assert.Equal(60, LeagueContext.Of(comp).SeasonGames);
        Assert.True(comp.Season.Fixtures.Max(f => f.Date) <= new DateOnly(league.Season + 1, 5, 15));
        // Every pairing meets two or three times, never more.
        var pairs = comp.Season.Fixtures.GroupBy(f => (Math.Min(f.HomeId, f.AwayId), Math.Max(f.HomeId, f.AwayId))).Select(g => g.Count()).ToList();
        Assert.All(pairs, n => Assert.InRange(n, 2, 3));
        var rules = LeagueBook.WorldRules(comp, comp.Clubs.Count).First(r => r.Item1 == "Season").Item2;
        _out.WriteLine(rules);
        Assert.Contains("(60 games)", rules);
    }

    /// <summary>H584 and H579: "Signing day: the top recruiting classes of 2029: 1." read only "1."; it is a recruiting story.</summary>
    [Fact]
    public void The_signing_day_story_reads_whole_and_counts_as_recruiting()
    {
        string body = "1. Duke Blue Devils (5 signed, 2× five-star) · 2. Kentucky Wildcats (4 signed, 1× five-star) · 3. St. John's Red Storm (4 signed, 0× five-star).";
        string line = GameSession.FirstSentence(body);
        _out.WriteLine(line);
        Assert.StartsWith("1. Duke Blue Devils", line);
        Assert.Contains("2. Kentucky", line);
        Assert.Equal("The No. 3 player chose Duke.", GameSession.FirstSentence("The No. 3 player chose Duke. He visited twice."));
        Assert.Equal("They won by 3.", GameSession.FirstSentence("They won by 3. Next up: Kansas."));
        // Review: a long list is cut between entries, never inside a name.
        string five = body.TrimEnd('.') + " · 4. Gonzaga Bulldogs (3 signed, 1× five-star) · 5. North Carolina Tar Heels (3 signed, 0× five-star).";
        string cut = GameSession.FirstSentence(five);
        _out.WriteLine(cut);
        Assert.True(cut.Length <= 180);
        Assert.EndsWith(") ...", cut);
        Assert.True(GameSession.IsRecruitHeadline("Signing day: the top recruiting classes of 2029"));
        Assert.True(GameSession.IsRecruitHeadline("5-star Jonah Armstrong commits to UCLA Bruins"));
        Assert.False(GameSession.IsRecruitHeadline("Boston Celtics win the championship"));
    }

    /// <summary>H536: the regular season over and short of the target, the Board never says "the board needs nothing from you".</summary>
    [AvaloniaFact]
    public void The_board_names_a_missed_target_after_the_season()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        int id = world[UsaPyramid.Tier3].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(2026, id, null);
        s.Job.Current!.Demands.Clear();   // only the season's goal, as the Go-Go's board had
        s.Job.Confidence = 70;            // above the "needs wins" line
        var hl = s.HumanLeague!;
        int guard = 0;
        while (hl.Season.Stage == CompetitionSeason.RegularSeason && guard++ < 400) s.AdvanceDay();
        s.Job.Confidence = 70;
        s.Job.Current.Achieved = null;   // U2 (run 478): a club out of its playoffs is reviewed that day; this is the line before the review (a club still alive in them)
        s.Job.Current.TargetWins = Math.Max(s.Job.Current.TargetWins, s.MyRecord.Wins + 5);   // the review: always a missed target
        var vm = new MainViewModel(); vm.AttachSession(s);
        vm.Navigate("Board");
        var b = (BoardViewModel)vm.CurrentPage!;
        _out.WriteLine($"{s.MyRecord.Wins}-{s.MyRecord.Losses} target {s.Job.Current.TargetWins}: {b.BoardLine}");
        Assert.DoesNotContain("needs nothing", b.BoardLine);
        Assert.Contains("The target was missed", b.BoardLine);
    }

    /// <summary>H576: "an Arizona State … graduate", and "a UCLA", "a UConn", "a Utah" (the review's catch).</summary>
    [Fact]
    public void A_programs_article_reads_right()
    {
        Assert.Equal("an", GameSession.ProgramArticle("Arizona State Sun Devils"));
        Assert.Equal("a", GameSession.ProgramArticle("UCLA Bruins"));
        Assert.Equal("a", GameSession.ProgramArticle("UConn Huskies"));
        Assert.Equal("a", GameSession.ProgramArticle("Utah Utes"));
        Assert.Equal("a", GameSession.ProgramArticle("Duke Blue Devils"));
    }
}
