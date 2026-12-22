using Avalonia.Headless;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.SeasonOver;

/// <summary>
/// Run 474 (polish): what a club hears once its own season is over and the summer waits for the NBA Finals (run 469).
/// H662: no streak press conference after the last game; K73: an open "Next up" (or any question about games) lapses then;
/// H620: no hurt-starter card with no games left; H661 (its smaller half): Continue becomes "Skip to the summer" for any
/// club whose season is done, and Home, Schedule and Board say when the summer opens; H655: the Boosters tile says its move
/// was last season's.
/// </summary>
[Collection(SharedUiState.Name)]
public class SeasonOverTests
{
    private readonly ITestOutputHelper _out;
    public SeasonOverTests(ITestOutputHelper output) => _out = output;

    private static GameSession Career(ulong seed, string key)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).First();
        return GameSession.NewGame(seed, club.Id, null);
    }

    private static void AnswerAll(GameSession s) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); }

    private static PendingDecision Inject(GameSession s, string topic, string title)
    {
        var d = new PendingDecision
        {
            Kind = "press", Topic = topic, Title = $"Press conference: {title}", Text = "?", TeamId = s.HumanTeam.Id, Created = s.Today, Expires = s.Today.AddDays(7),
            Options = new() { new() { Label = "A" }, new() { Label = "B" }, new() { Label = "C" } }, SafeOption = 0, Id = s.Media.NextId++,
        };
        s.Media.Decisions.Add(d);
        return d;
    }

    [Fact]
    public void A_tier_five_club_past_its_last_game_hears_nothing_about_games_and_waits_for_the_summer()
    {
        var s = Career(77, UsaPyramid.Tier5);
        Assert.False(s.MySeasonDone);
        int guard = 0;
        while (!s.MySeasonDone && s.Phase != SessionPhase.Offseason && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
        var done = s.Today;
        var lastGame = s.MyGames().Where(g => g.Played).Max(g => g.Date);
        _out.WriteLine($"{s.HumanTeam.FullName}: last game {lastGame:MMM d yyyy}, season done {done:MMM d}, phase {s.Phase}");
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        Assert.True(done.Month <= 5, "a tier-5 season ends in the spring, before the NBA Finals");
        Assert.Null(s.NextMyGame);
        Assert.True(MainViewModel.WaitingForSummer(s));

        // H662: a streak question asked before the end lapses; none is asked after it.
        var stale = Inject(s, "losing-streak", "4 straight defeats");
        // K73: a "Next up" asked before the end lapses too.
        var nextUp = Inject(s, "big-game", "Next up: Somebody");
        // H620: a hurt starter gives no card once there's no game to start.
        var team = s.HumanTeam;
        team.DepthChart ??= new DepthChart { Starters = team.Roster.OrderByDescending(p => p.CurrentAbility).Take(5).Select(p => p.Id).ToList() };
        var starter = team.Roster.First(p => p.Id == team.DepthChart.Starters[0]);
        starter.Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.Today.AddDays(30) };
        for (int i = 0; i < 21 && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        Assert.False(stale.Open);
        Assert.Contains("lapsed", stale.Outcome);
        Assert.False(nextUp.Open);
        Assert.Equal("Your season is over, so the question lapsed. Nothing changed.", nextUp.Outcome);
        Assert.DoesNotContain(s.Media.Decisions, d => d.Kind is "press" or "locker" && d.Created > done && d.TeamId == team.Id);   // run 508: no locker-room moment either
        Assert.Empty(s.WaitingQuestions());
        var tasks = Assistant.Tasks(s, GuideStage.Beginner, new GuideProgress()).ToList();
        foreach (var t in tasks) _out.WriteLine($"   {t.Priority} {t.Title}");
        Assert.DoesNotContain(tasks, t => t.Key.StartsWith("hurt-"));
    }

    [Fact]
    public void The_boosters_move_names_last_season()
    {
        Assert.Equal("Moved 27 → 30 after last season (10-21, no tournament, 3-1 against rivals)",
            ProgramViewModel.BoostersMoveLine(new[] { "Prestige 60.1 → 60.5.", "Booster mood 27 → 30 (10-21, no tournament, 3-1 against rivals)." }));
        Assert.Equal("Moves each summer: the record, March and rivals", ProgramViewModel.BoostersMoveLine(Array.Empty<string>()));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Skip_to_the_summer_takes_a_finished_lower_tier_club_to_the_summer_in_one_press()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = Career(2026, UsaPyramid.Tier4);
            int guard = 0;
            while (!s.MySeasonDone && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
            AnswerAll(s);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            vm.AfterTick();
            vm.Navigate("Home");
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            void Check(string name)
            {
                Settle();
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run474-{name}.png")); }
                var problems = LayoutCheck.Scan(window);
                Assert.True(problems.Count == 0, name + ":\n" + string.Join("\n", problems));
            }
            Assert.True(vm.InCollegeSpring);
            Assert.Equal(MainViewModel.SkipToSummerText, vm.ContinueText);
            Assert.False(vm.ShowSimButtons);
            var home = (HomeViewModel)vm.CurrentPage!;
            // "Season over", "Your season is over" after a playoff exit, or (run 485: seed 2026's tier-4 club now plays the
            // third-place tournament) "Out in the third-place quarter-finals".
            Assert.True(home.NextGame.EndsWith("over") || home.NextGame.StartsWith("Out in the "), home.NextGame);
            Assert.Contains("mid-June: Skip to the summer takes you there", home.NextDetail);
            Check("home");
            vm.Navigate("Schedule & Results");
            Assert.Contains("The summer opens when the", ((ScheduleViewModel)vm.CurrentPage!).SeasonOver);
            Check("schedule");
            vm.Navigate("Board");
            Check("board");

            for (int press = 0; press < 12 && s.Phase != SessionPhase.Offseason; press++)
            {
                BugFinderTests.AnswerQuestions(vm);
                var task = vm.ContinueCommand.ExecuteAsync(null);
                for (int i = 0; i < 100_000 && !task.IsCompleted; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(1); }
                Assert.True(task.IsCompleted);
            }
            _out.WriteLine($"Summer: {s.Today:MMM d yyyy}");
            Assert.Equal(SessionPhase.Offseason, s.Phase);
            Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    // U2 (run 478, H661's larger half): the board reviews your season the day your club plays its last game, and the college
    // carousel turns the night of the national final. (In this class so the CI shards keep their split by class count.)
    private static bool IsReview(InboxMessage m) => m.Title is "Season review" or "You have been sacked" && m.Category == "Board";

    [Theory]
    [InlineData(77ul)]
    [InlineData(31ul)]
    public void A_tier_five_club_is_reviewed_the_day_its_season_ends_and_once(ulong seed)
    {
        var world = GameSession.NewGame(seed, humanTeamId: 1, savePath: null).World;
        var club = world.Competitions.First(c => c.Key == UsaPyramid.Tier5).Clubs.OrderBy(t => t.Id).First();
        var s = GameSession.NewGame(seed, club.Id, null);
        int season = s.League.Season;
        int guard = 0;
        while (!s.ReviewedThisSeason && s.Phase != SessionPhase.Offseason && s.Employed && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
        var review = s.Inbox.LastOrDefault(IsReview);
        Assert.NotNull(review);
        var lastGame = s.MyGames().Where(g => g.Played).Max(g => g.Date);
        _out.WriteLine($"{club.FullName}: last game {lastGame:MMM d yyyy}, review {review!.Date:MMM d yyyy} ({review.Title}), phase {s.Phase}");
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        Assert.InRange(review.Date.DayNumber - lastGame.DayNumber, 0, 10);
        Assert.True(review.Date.Month <= 5, "the review comes in the spring, not with the NBA Finals");

        // The summer opens with the Finals and doesn't review the season again.
        for (int i = 0; i < 200 && s.Phase != SessionPhase.Offseason; i++) { AnswerAll(s); s.AdvanceDay(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        Assert.Equal(1, s.Inbox.Count(m => IsReview(m) && m.Date >= new DateOnly(season + 1, 3, 1)));
        _out.WriteLine($"Summer opened {s.Today:MMM d yyyy}");
    }

    [Fact]
    public void The_college_carousel_turns_the_night_of_the_national_final_and_once()
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "UCLA").Id, null);
        int guard = 0;
        while (s.World.College!.Season.ChampionId == null && s.Phase != SessionPhase.Offseason && guard++ < 400) { AnswerAll(s); s.AdvanceDay(); }
        Assert.NotEqual(SessionPhase.Offseason, s.Phase);
        var carousel = s.Inbox.LastOrDefault(m => m.Title.StartsWith("The coaching carousel"));
        Assert.NotNull(carousel);
        _out.WriteLine($"Final {s.Today:MMM d yyyy}; {carousel!.Title} on {carousel.Date:MMM d}; review: {s.Inbox.LastOrDefault(IsReview)?.Date:MMM d}");
        Assert.Equal(4, carousel.Date.Month);
        Assert.True(s.ReviewedThisSeason || !s.Employed, "the AD's review comes with it");
        int springs = s.Carousel.Select(m => m.Year).Distinct().Count();
        for (int i = 0; i < 200 && s.Phase != SessionPhase.Offseason; i++) { AnswerAll(s); s.AdvanceDay(); }
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        Assert.Equal(1, s.Inbox.Count(m => m.Title.StartsWith("The coaching carousel") && m.Date.Year == carousel.Date.Year));
        Assert.Equal(springs, s.Carousel.Select(m => m.Year).Distinct().Count());
        Assert.True(s.Inbox.Count(m => IsReview(m) && m.Date.Year == carousel.Date.Year) <= 1);
    }

    // U2 part 2 (run 479, H661): each league's computer-run clubs change coach the day that league's season is complete, once,
    // on the league's own stream; a reload doesn't turn it again, and the summer doesn't either.
    [Fact]
    public void A_lower_league_changes_coaches_the_day_its_season_ends_and_once()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-u2b-{Guid.NewGuid():N}.db");
        try
        {
            var world = GameSession.NewGame(77, humanTeamId: 1, savePath: null).World;
            var club = world.Competitions.First(c => c.Key == UsaPyramid.Tier5).Clubs.OrderBy(t => t.Id).First();
            var s = GameSession.NewGame(77, club.Id, path);
            int season = s.League.Season;
            var tier5 = s.World.Competitions.First(c => c.Key == UsaPyramid.Tier5);
            var leagues = s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).ToList();
            int guard = 0;
            var eve = tier5.Clubs.ToDictionary(t => t.Id, t => t.CoachName);
            while (!tier5.Season.IsComplete && s.Phase != SessionPhase.Offseason && guard++ < 400)
            {
                AnswerAll(s);
                Assert.DoesNotContain($"{UsaPyramid.Tier5}:{season}", s.LeagueChangesDone);
                eve = tier5.Clubs.ToDictionary(t => t.Id, t => t.CoachName);
                s.AdvanceDay();
            }
            Assert.NotEqual(SessionPhase.Offseason, s.Phase);
            var ended = s.Today.AddDays(-1);   // the day its final was played (AdvanceDay has moved on)
            Assert.Contains($"{UsaPyramid.Tier5}:{season}", s.LeagueChangesDone);
            var before = tier5.Clubs.ToDictionary(t => t.Id, t => t.CoachName);
            int turned = tier5.Clubs.Count(t => t.Id != club.Id && eve.TryGetValue(t.Id, out var n) && n != t.CoachName);
            _out.WriteLine($"Tier-5 coaches changed the day its season ended: {turned}");
            Assert.True(turned > 0, "a 32-club league's season end changes some coaches");
            _out.WriteLine($"Tier 5 complete {ended:MMM d yyyy}; leagues turned: {string.Join(", ", s.LeagueChangesDone)}");
            // Run 497: its playoffs run to late May or the first days of June (Jun 2 on this seed once the NBA schedule moved).
            Assert.True(ended < new DateOnly(season + 1, 6, 21), "a tier-5 season ends in the spring");

            // A reload keeps what's turned; nothing in tier 5 changes coach again before or at the summer.
            s.SaveNow();
            // An older save (no league_changes) loads with none turned.
            string older = path + ".old.db";
            File.Copy(path, older, overwrite: true);
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={older};Pooling=False"))
            {
                conn.Open(); using var cmd = conn.CreateCommand(); cmd.CommandText = "DELETE FROM career_meta WHERE key = 'league_changes'"; cmd.ExecuteNonQuery();
            }
            Assert.Empty(GameSession.Load(older).LeagueChangesDone);
            var l = GameSession.Load(path);
            Assert.Contains($"{UsaPyramid.Tier5}:{season}", l.LeagueChangesDone);
            for (int i = 0; i < 200 && l.Phase != SessionPhase.Offseason; i++) { AnswerAll(l); l.AdvanceDay(); }
            Assert.Equal(SessionPhase.Offseason, l.Phase);
            var t5 = l.World.Competitions.First(c => c.Key == UsaPyramid.Tier5);
            int changed = t5.Clubs.Count(t => t.Id != club.Id && !l.Job.Vacancies.Any(v => v.TeamId == t.Id) && before.TryGetValue(t.Id, out var n) && n != t.CoachName);
            _out.WriteLine($"Summer {l.Today:MMM d yyyy}: tier-5 coaches changed since its season ended: {changed}");
            Assert.Equal(0, changed);
            // Every domestic league has turned this season by the summer, each once.
            foreach (var c in leagues) Assert.Contains($"{c.Key}:{season}", l.LeagueChangesDone);
            Assert.Equal(l.LeagueChangesDone.Count, l.LeagueChangesDone.Distinct().Count());
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void A_league_stream_is_the_same_every_time_and_differs_by_league_and_season()
    {
        var s = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        Assert.Equal(s.LeagueStream(UsaPyramid.Tier5, 2026).NextULong(), s.LeagueStream(UsaPyramid.Tier5, 2026).NextULong());
        Assert.NotEqual(s.LeagueStream(UsaPyramid.Tier5, 2026).NextULong(), s.LeagueStream(UsaPyramid.Tier4, 2026).NextULong());
        Assert.NotEqual(s.LeagueStream(UsaPyramid.Tier5, 2026).NextULong(), s.LeagueStream(UsaPyramid.Tier5, 2027).NextULong());
    }
}
