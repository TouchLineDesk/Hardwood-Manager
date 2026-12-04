using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 324, the polish run (hunt 58's findings). H374: the weekly title's record says what it counts ("22-7 in the Liga ACB",
/// not "overall" beside a week of every competition's games). H318: abroad, the Board page doesn't call a season "Finished
/// … missed by 3" while the league still has games to play (the session's phase follows the NBA's calendar). H375: no
/// "unhappy with how the season is going (5-0)". H378: no developer talk ("a later build"). H380: a mid-career hire into a
/// lower tier is told the league's format.
/// </summary>
public class Run324PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run324PolishTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, Func<League, GameWorld, int> pick)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, pick(league, world), null);
    }

    private static GameSession RealMadrid() =>
        Career(31, (l, w) => w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Real Madrid")).Id);

    [Fact]
    public void H374_the_weekly_record_names_what_it_counts()
    {
        var abroad = RealMadrid();
        Assert.Equal($"in the {abroad.HumanLeagueName}", abroad.WeekRecordWhere);
        Assert.DoesNotContain("overall", abroad.WeekRecordWhere);
        var nba = Career(2026, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id);
        Assert.Equal("in the league", nba.WeekRecordWhere);

        // Played: the title carries it.
        for (int i = 0; i < 40 && !abroad.Inbox.Any(m => m.Title.StartsWith("This week:")); i++) abroad.AdvanceDay();
        var title = abroad.Inbox.FirstOrDefault(m => m.Title.StartsWith("This week:"))?.Title;
        _out.WriteLine(title ?? "(no weekly results yet)");
        Assert.NotNull(title);
        Assert.Contains($" in the {abroad.HumanLeagueName})", title);
        Assert.DoesNotContain("overall", title);
    }

    [Fact]
    public void H318_a_league_with_games_left_is_not_finished()
    {
        var s = RealMadrid();
        Assert.True(s.MyLeagueGamesLeft);   // day one: the whole league season to play
        var mine = s.HumanLeague!.Season.Fixtures
            .Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == s.HumanTeam.Id || f.AwayId == s.HumanTeam.Id)).ToList();
        Assert.NotEmpty(mine);
        foreach (var f in mine.Take(mine.Count - 1)) { f.HomePts = 80; f.AwayPts = 70; }
        Assert.True(s.MyLeagueGamesLeft);   // one left
        mine[^1].HomePts = 80; mine[^1].AwayPts = 70;
        Assert.False(s.MyLeagueGamesLeft);  // all played: the record is the finished one

        // The NBA and college never ask (their phase is their own calendar).
        Assert.False(Career(2026, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id).MyLeagueGamesLeft);
    }

    [Fact]
    public void H375_a_team_on_track_is_not_told_the_owner_is_unhappy()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        Board.EnsureOwnersAndCoaches(league, 3);
        var team = league.Teams[0];
        var stats = new Dictionary<int, PlayerSeasonStats>();
        var day = new DateOnly(2027, 11, 1);
        // The Aces' case: a final warning's season starts at 21; 5-0 on Nov 1.
        var job = new JobState { Current = Board.SetExpectations(league, team, 2027), HiredOn = new DateOnly(2025, 10, 1), HiredSeason = 2025, Confidence = 21 };
        var (title, body, sacked) = Board.Weekly(job, league, team, 5, 0, stats, day);
        _out.WriteLine($"5-0: {title} {body} ({job.Confidence:0})");
        Assert.Null(title);
        Assert.False(sacked);
        Assert.Equal(0, job.WarningLevel);

        // Below 20 the "under threat" warning stands even on track: the sacking line can be reached (review).
        var low = new JobState { Current = Board.SetExpectations(league, team, 2027), HiredOn = new DateOnly(2025, 10, 1), HiredSeason = 2025, Confidence = 5 };
        var (t3, _, _) = Board.Weekly(low, league, team, 5, 0, stats, day);
        _out.WriteLine($"5-0 at {low.Confidence:0}: {t3}");
        Assert.Equal("Your job is under threat", t3);

        // A later slide still warns.
        var slid = new JobState { Current = Board.SetExpectations(league, team, 2027), HiredOn = new DateOnly(2025, 10, 1), HiredSeason = 2025, Confidence = 21 };
        var (t2, b2, _) = Board.Weekly(slid, league, team, 4, 16, stats, day.AddDays(42));
        _out.WriteLine($"4-16: {t2} {b2}");
        Assert.NotNull(t2);
    }

    [Fact]
    public void H378_no_developer_talk_in_the_international_lines()
    {
        foreach (var f in new[] { "src/Hardwood.Core/Season/GameSession.International.cs", "src/Hardwood.Core/Guide/Assistant.cs" })
            Assert.DoesNotContain("later build", File.ReadAllText(Path.Combine(RepoRoot(), f)));
    }

    [Fact]
    public void H380_a_mid_career_hire_into_a_lower_tier_is_told_its_format()
    {
        var s = Career(31, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id);
        var club = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs[0];
        s.Job.Vacancies.Add(new Vacancy { TeamId = club.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(7) });
        Assert.Null(s.AcceptOffer(club.Id));
        Assert.Equal(4, s.MyLevel);
        var hello = s.Inbox.First(m => m.Title == $"Welcome to {club.TheFullName}").Body;
        _out.WriteLine(hello);
        Assert.Contains($"The {s.HumanLeagueName} is tier 4 of 5", hello);
        Assert.Contains("About this world", hello);
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Hardwood.sln"))) d = d.Parent;
        return d!.FullName;
    }
}
