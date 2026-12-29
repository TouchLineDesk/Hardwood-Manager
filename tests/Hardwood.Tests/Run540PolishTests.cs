using Hardwood.Core.Guide;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 540 (polish): a mid-season hire's goal (H784), the first morning without a team (H785), the goal after a great season
/// (H741) and for one of the best squads (H770), made-up career averages (H782), opening night's race (H709), cup and league records (H748).
/// The signing-day stop (H766, H772) is in Run107BugSweepTests, the preview's words (H769, H771) in Run534SeasonPreviewTests.</summary>
[Collection(SharedUiState.Name)]
public class Run540PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run540PolishTests(ITestOutputHelper o) => _out = o;

    private static GameSession OutOfWork(ulong seed)
    {
        var (probe, _) = RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == "PHX").Id, savePath: null, outOfWork: true);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_first_morning_without_a_team_speaks_to_a_man_who_never_had_one()
    {
        var s = OutOfWork(31);
        Assert.True(s.NeverCoached);
        string Job() => Assistant.Tasks(s, GuideStage.Experienced, new GuideProgress()).First(t => t.Key == "job").Detail;
        Assert.StartsWith("You're looking for your first job.", Job());
        var vm = new MainViewModel();
        vm.AttachSession(s);
        vm.Navigate("Schedule & Results");
        var page = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
        Assert.Empty(page.Games);
        Assert.StartsWith("You don't have a team yet", page.SeasonOver);
        // Later in a career the words are for the way the last job ended.
        s.Coach.History.Add(new JobRecord(1, "Phoenix Suns", 2026, 2026, 5, 9, "Resigned"));
        Assert.StartsWith("We're between jobs.", Job());
        s.Coach.History.Add(new JobRecord(1, "Phoenix Suns", 2026, 2026, 5, 9, "Sacked"));
        Assert.StartsWith("The board let us go.", Job());
        page.Refresh();
        Assert.Empty(page.Games);   // run 548 (H829): the club he left has played nothing yet, and its games to come aren't his
        Assert.Equal("You're between jobs. The open jobs are on the Board page.", page.SeasonOver);
    }

    [Fact]
    public void A_mid_season_hire_is_asked_for_what_the_table_allows()
    {
        var (league, world) = RealWorldData.NewWorld(31);
        var nba = LeagueContext.Nabl(league);
        Expectations E(SeasonGoal g, int wins) { var x = new Expectations { Goal = g, TargetWins = wins }; if (g == SeasonGoal.Playoffs) x.Demands.Add(Demand.MakePlayoffs); return x; }

        var last = E(SeasonGoal.Playoffs, 43);
        Board.FitToTable(last, nba, 8, 40);
        Assert.Equal((SeasonGoal.Develop, 34), (last.Goal, last.TargetWins));   // a season's number: he is judged at its rate
        Assert.Empty(last.Demands);
        Assert.Equal("about 14-20 over the 34 games left, the pace of a 34-win season; you're judged on your own games", Board.OwnGamesClause(last, nba, 8, 40));

        // On pace, or with a real chance left: the owner's goal stands.
        foreach (var (goal, target, w, l) in new[] { (SeasonGoal.Playoffs, 43, 20, 22), (SeasonGoal.Title, 60, 30, 11), (SeasonGoal.Title, 60, 1, 0), (SeasonGoal.Develop, 30, 3, 40) })
        {
            var x = E(goal, target);
            Board.FitToTable(x, nba, w, l);
            Assert.Equal((goal, target), (x.Goal, x.TargetWins));
        }

        var contender = E(SeasonGoal.Title, 58);
        Board.FitToTable(contender, nba, 20, 22);
        Assert.Equal((SeasonGoal.Playoffs, 58), (contender.Goal, contender.TargetWins));

        var stay = E(SeasonGoal.Develop, 33); stay.Survive = true;
        Board.FitToTable(stay, nba, 4, 50);
        Assert.True(stay.Survive);
        Assert.Equal(33, stay.TargetWins);

        var fresh = E(SeasonGoal.Title, 60);
        Board.FitToTable(fresh, nba, 0, 0);
        Assert.Equal(60, fresh.TargetWins);
    }

    /// <summary>H784 in a real career: hired by a club at the bottom of its table, and by one whose last game is played.</summary>
    [Theory]
    [InlineData(31ul)]
    [InlineData(2026ul)]
    public void A_bottom_club_that_hires_mid_season(ulong seed)
    {
        var s = OutOfWork(seed);
        int guard = 0;
        while (s.Today < new DateOnly(2027, 1, 10) && guard++ < 200) s.AdvanceDay();
        Hardwood.Core.World.TableRow? Rec(Team t) => s.World.LeagueOf(t)?.Season.Table().FirstOrDefault(r => r.TeamId == t.Id);
        var poor = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs)
            .Select(t => (Team: t, R: Rec(t))).Where(x => x.R is { } r && r.Wins + r.Losses >= 8)
            .OrderBy(x => (double)x.R!.Wins / (x.R.Wins + x.R.Losses)).ThenBy(x => x.Team.Id).First();
        Hire(s, poor.Team);
        var e = s.Job.Current!; var ctx = s.ContextOf(s.HumanTeam);
        _out.WriteLine($"{poor.Team.FullName} {s.Job.HiredWins}-{s.Job.HiredLosses} of {ctx.SeasonGames}: {Board.GoalText(e, ctx)}, {e.TargetWins}");
        // Bottom of the table: progress (or staying up) is all that is left, and the message says what it asks from here.
        Assert.Equal(SeasonGoal.Develop, e.Goal);
        Assert.DoesNotContain(Demand.MakePlayoffs, e.Demands);
        Assert.True(e.TargetWins <= Math.Round(Board.LateProgressShare * ctx.SeasonGames));
        var told = s.Inbox.First(m => m.Title.StartsWith("Expectations for"));
        _out.WriteLine(told.Body);
        Assert.Contains("you're judged on your own games", told.Body);
    }

    [Fact]
    public void A_club_whose_last_game_is_played_hires_for_next_season()
    {
        var s = OutOfWork(31);
        int guard = 0;
        Team? done = null;
        while (done == null && guard++ < 230)
        {
            s.AdvanceDay();
            done = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs).OrderBy(t => t.Id)
                .FirstOrDefault(t => s.World.FixturesOf(t.Id).ToList() is { Count: > 0 } f && f.All(x => x.fixture.Played) && !s.World.StillInAny(t.Id)
                    && !s.World.Playing.Any(c => c.Season.Series.Any(x => !x.Complete && (x.HighId == t.Id || x.LowId == t.Id))));
        }
        Assert.NotNull(done);
        Assert.Equal(SessionPhase.RegularSeason, s.Phase);   // the NBA is still playing
        Hire(s, done!);
        _out.WriteLine($"{s.Today}: {done!.FullName}, season {s.Job.HiredSeason}");
        Assert.True(s.MySeasonDone);
        Assert.Equal(s.League.Season + 1, s.Job.HiredSeason);
        Assert.Equal(s.League.Season + 1, s.Job.Current!.Season);
        double before = s.Job.Confidence;
        for (int i = 0; i < 15; i++) s.AdvanceDay();
        Assert.True(s.Employed);
        Assert.Equal(before, s.Job.Confidence);   // nobody judges him on it
        Assert.DoesNotContain(s.Inbox, m => m.Title == "Season review");
    }

    private static void Hire(GameSession s, Team t)
    {
        s.Job.Vacancies.RemoveAll(v => v.TeamId == t.Id);
        s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = s.Today, Status = "offered", DecideOn = s.Today.AddDays(5) });
        s.AcceptOffer(t.Id);
        Assert.True(s.Employed);
        Assert.Equal(t, s.HumanTeam);
    }

    [Fact]
    public void The_goal_after_a_season_far_past_its_target_starts_from_it()
    {
        var (league, _) = RealWorldData.NewWorld(9);
        Board.EnsureOwnersAndCoaches(league, 9);
        var ctx = LeagueContext.Nabl(league);
        var team = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).ElementAt(14);
        team.Owner.Ambition = 10; team.Owner.Patience = 10;
        Expectations After(int wins, SeasonGoal goal, int target, SeasonGoal got) => Board.NextExpectations(ctx, team, 2027,
            new Expectations { Season = 2026, TeamId = team.Id, League = "nabl", Goal = goal, TargetWins = target, Achieved = got, Wins = wins }, "nabl", 1, 1, topLeagueDrops: false);
        var phoenix = After(62, SeasonGoal.Develop, 38, SeasonGoal.Playoffs);
        Assert.True(phoenix.Goal >= SeasonGoal.SecondRound, $"{phoenix.Goal}");
        Assert.True(phoenix.TargetWins >= 50, $"{phoenix.TargetWins}");
        Assert.True(After(48, SeasonGoal.Develop, 34, SeasonGoal.Playoffs).Goal >= SeasonGoal.Playoffs);
        // A missed goal is never raised by it (critic review #4).
        Assert.True(After(62, SeasonGoal.ConferenceFinals, 48, SeasonGoal.Playoffs).Goal <= SeasonGoal.ConferenceFinals);
        // H770: the best squad on paper after a poor year is asked for the playoffs, not for progress.
        var best = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).First();
        best.Owner.Ambition = 10; best.Owner.Patience = 10;
        var spurs = Board.NextExpectations(ctx, best, 2027, new Expectations { Season = 2026, TeamId = best.Id, League = "nabl", Goal = SeasonGoal.Title, TargetWins = 60, Achieved = SeasonGoal.Playoffs, Wins = 42 },
            "nabl", 1, 1, topLeagueDrops: false);
        Assert.Equal((SeasonGoal.Playoffs, 48), (spurs.Goal, spurs.TargetWins));
    }

    [Fact]
    public void An_average_that_is_not_on_record_is_not_printed()
    {
        var (league, _) = RealWorldData.NewWorld(31);
        var all = league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Where(p => league.Careers.ContainsKey(p.Id) && RealCareers.Players.ContainsKey(p.Name)).ToList();
        CareerTotals Of(string name) => league.Careers[all.First(p => p.Name == name).Id];
        Assert.False(RealCareers.PointsKnown("Tyus Jones", Of("Tyus Jones")));
        Assert.False(RealCareers.PpgKnown("Kevon Looney", Of("Kevon Looney")));
        Assert.True(RealCareers.PpgKnown("LeBron James", Of("LeBron James")));
        Assert.True(RealCareers.PpgKnown("A Made Up Man", new CareerTotals { Games = 3 }));
        // His points are on record and his games aren't: the total stays, the average goes.
        var sga = all.First(p => p.Name == "Shai Gilgeous-Alexander");   // (Dončić until run 578 found his real games)
        Assert.Equal($"{league.Careers[sga.Id].Points:N0} pts", RealCareers.AveragesLine(sga.Name, league.Careers[sga.Id]));
        // Ten seasons in the game later the guess hardly shows.
        var later = Of("Tyus Jones"); int real = later.Games; later.Games = real * 3;
        Assert.True(RealCareers.PpgKnown("Tyus Jones", later));
        later.Games = real;
        foreach (var p in all)
            Assert.Equal(RealCareers.PpgKnown(p.Name, league.Careers[p.Id]), SecondCareers.CareerOf(p, league.Careers[p.Id], _ => null).Contains("ppg"));
        _out.WriteLine($"{all.Count(p => !RealCareers.PpgKnown(p.Name, league.Careers[p.Id]))} of {all.Count} without an average");
        var lebron = all.First(p => p.Name == "LeBron James");
        Assert.StartsWith("43,440 pts · 26.8/", RealCareers.AveragesLine(lebron.Name, league.Careers[lebron.Id]));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Opening_night_has_no_zones_and_a_cup_game_is_not_in_the_league_record()
    {
        var (probe, _) = RealWorldData.NewWorld(77);
        var s = GameSession.NewGame(77, probe.Teams.First(t => t.Abbreviation == "SAS").Id, savePath: null);
        int guard = 0;
        var vm = new MainViewModel();
        vm.AttachSession(s);
        vm.Navigate(MainViewModel.PlayoffRacePage);
        var race = Assert.IsType<PlayoffRaceViewModel>(vm.CurrentPage);
        Assert.Equal(0, race.Rows.Sum(r => r.Row.W + r.Row.L));
        Assert.NotEmpty(race.Rows);
        Assert.All(race.Rows, r => Assert.Equal(PlayoffRace.Zone.Out, r.Row.Zone));
        while (!(s.MyGames().Any(g => g.Played && g.Group != ScheduleFilter.Regular)) && guard++ < 260) s.AdvanceDay();
        vm.Navigate(MainViewModel.PlayoffRacePage);
        Assert.Contains(race.Rows, r => r.Row.Zone != PlayoffRace.Zone.Out);
        vm.Navigate("Schedule & Results");
        var page = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
        page.Filter = ScheduleFilter.All;
        page.Refresh();
        var lastLeague = page.Games.Last(g => g.Game!.Played && g.Game.Group == ScheduleFilter.Regular);
        Assert.Equal($"{s.MyRecord.Wins}-{s.MyRecord.Losses}", lastLeague.Record);
    }
}
