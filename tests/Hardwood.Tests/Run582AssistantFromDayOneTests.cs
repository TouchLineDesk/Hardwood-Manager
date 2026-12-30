using Avalonia.Headless.XUnit;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 582 (Danny, Dec 29: "yes on please tactics bore me"): a new career starts with "My assistant runs the games" on.</summary>
[Collection(SharedUiState.Name)]
public class Run582AssistantFromDayOneTests
{
    private static int Clemson() => RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim).World.College!.Programs.First(p => p.FullName.StartsWith("Clemson")).Id;
    private static string Welcome(GameSession s) => s.Inbox.Single(m => m.Title == "Welcome to the job").Body;

    [Theory, InlineData(false), InlineData(true)]
    public void He_runs_them_from_day_one_and_the_welcome_says_so(bool college)
    {
        int id = college ? Clemson() : 5;
        string path = Path.Combine(Path.GetTempPath(), $"hw-582-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, id, path, assistantRuns: true);
            Assert.True(s.AssistantRunsGames);
            Assert.Contains("Your assistant runs the games", Welcome(s)); Assert.Contains("Tactics page", Welcome(s));
            Assert.DoesNotContain("et your rotation", Welcome(s));
            var steps = FirstWeek.Items(s, new());
            Assert.Equal(new[] { true, true, false }, steps.Select(i => i.Done));   // only the practice week is left to him
            Assert.True(GameSession.Load(path).AssistantRunsGames);                 // the first save has it

            // Taken back, the side is the one a start without the switch has.
            var own = GameSession.NewGame(2026, id, null);
            Assert.False(own.AssistantRunsGames); Assert.Contains("set your rotation and tactics", Welcome(own)); Assert.DoesNotContain("runs the games", Welcome(own));
            s.TakeBackGames();
            Assert.False(s.AssistantRunsGames);
            Assert.Equal(Hardwood.Core.Persistence.SaveFile.ToJson(own.HumanTeam.Tactic), Hardwood.Core.Persistence.SaveFile.ToJson(s.HumanTeam.Tactic));
            Assert.Null(s.HumanTeam.DepthChart);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }

    /// <summary>The review: the longest pro Welcome (the G League's) stays inside K45's 120 words with the line about him.</summary>
    [Fact]
    public void The_pro_words_hold_below_the_NBA_and_in_later_seasons()
    {
        var (_, world) = RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        foreach (var c in world.Competitions.Where(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2 || c.Key == "esp"))
        {
            var s = GameSession.NewGame(2026, c.Clubs[0].Id, null, assistantRuns: true);
            Assert.True(s.AssistantRunsGames);
            Assert.InRange(Welcome(s).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length, 1, 119);
            var last = new SeasonSummary { Season = 2026, ChampionTeamId = 1, RunnerUpTeamId = 5 };
            Assert.Contains("Your assistant runs the games.", s.SeasonWelcomeBody(last)); Assert.DoesNotContain("Review your rotation", s.SeasonWelcomeBody(last));
            s.TakeBackGames(); Assert.Contains("Review your rotation", s.SeasonWelcomeBody(last));
        }
    }

    /// <summary>The review: changing one man's minutes takes the lineup only, so the Tactics card doesn't go back to "To do".</summary>
    [Fact]
    public void Your_own_rotation_leaves_the_plan_with_him()
    {
        var s = GameSession.NewGame(2026, 5, null, assistantRuns: true);
        Hardwood.Core.Engine.CoachAi.TakeBackGames(s.HumanTeam, s.Today, planToo: false);
        s.HumanTeam.DepthChart = RotationViewModel.Suggest(s.HumanTeam);
        Assert.Equal(new[] { "Assistant's", "Set", "To do" }, FirstWeek.Items(s, new()).Select(i => i.State));
    }

    [Fact]
    public void Out_of_work_he_takes_them_at_the_first_club()
    {
        foreach (bool on in new[] { true, false })
        {
            string path = Path.Combine(Path.GetTempPath(), $"hw-582-{Guid.NewGuid():N}.hwsave");
            try
            {
                GameSession.NewGame(2026, 5, path, outOfWork: true, assistantRuns: on);
                var s = GameSession.Load(path);                                      // it is kept while he looks for work
                Assert.False(s.Employed); Assert.False(s.AssistantRunsGames); Assert.Equal(on, s.Delegated.Games);
                var take = s.Job.Vacancies.First(v => v.Status == "open"); take.Status = "offered"; take.DecideOn = s.Today.AddDays(7);
                Assert.Null(s.AcceptOffer(take.TeamId));
                Assert.True(s.Employed); Assert.Equal(on, s.AssistantRunsGames);
                Assert.Equal(on, s.Inbox.First(m => m.Title.StartsWith("Welcome to")).Body.Contains("Your assistant runs the games here;"));
            }
            finally
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }

    [AvaloniaFact]
    public void The_start_screen_asks_for_it()
    {
        Assert.True(StartViewModel.AssistantRunsNewCareers);
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; bool atFirst = StartViewModel.AssistantRunsAtFirst;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string path = Path.Combine(Path.GetTempPath(), $"hw-582-{Guid.NewGuid():N}.hwsave");
        try
        {
            StartViewModel.AssistantRunsAtFirst = StartViewModel.AssistantRunsNewCareers;
            var vm = new MainViewModel(); var start = (StartViewModel)vm.CurrentPage!;
            Assert.True(start.AssistantRuns);
            start.SavePath = path; start.SeedText = "2026"; start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            Assert.True(vm.Session!.AssistantRunsGames);
        }
        finally
        {
            StartViewModel.AssistantRunsAtFirst = atFirst;
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
