using Avalonia.Headless.XUnit;
using Hardwood.Core.College;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>K61 C (run 440): a college game on a neutral floor (an invitational) is welcomed as one and has no home crowd
/// or student section in the voice; the score bug's slot names a rivalry.</summary>
[Collection(SharedUiState.Name)]
public class BigNightsUiTests
{
    private readonly ITestOutputHelper _out;
    public BigNightsUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_neutral_floor_is_welcomed_as_one_and_the_crowd_is_each_schools_end()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var cw0 = world.College!;
        // A program whose first neutral game comes early (a November invitational).
        int id = cw0.Programs.Select(t => (t.Id, g: cw0.GamesOf(t.Id).Where(g => g.IsNeutral()).OrderBy(g => g.Date).FirstOrDefault()))
            .Where(x => x.g != null).OrderBy(x => x.g!.Date).ThenBy(x => x.Id).First().Id;
        var path = Path.Combine(Path.GetTempPath(), $"hw-k61ui-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        try
        {
            var vm = new MainViewModel();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "9";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams.First(t => t.Team.Id == id);
            start.NewGame();
            var s = vm.Session!;
            var cw = s.World.College!;
            var neutral = cw.GamesOf(id).Where(g => g.IsNeutral()).OrderBy(g => g.Date).First();
            int guard = 0;
            while (s.Today < neutral.Date && guard++ < 120) s.AdvanceDay();
            Assert.Equal(neutral.Date, s.Today);
            Assert.True(s.HumanPlaysToday);
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false };
            _out.WriteLine(live.Commentary);
            Assert.True(live.NeutralFloor);
            Assert.Contains($"Welcome to the {neutral.Event}", live.Commentary);
            Assert.Contains("on a neutral floor", live.Commentary);
            Assert.DoesNotContain($"Welcome to {live.HomeTeam.City}:", live.Commentary);
            while (!live.Complete) live.StepOne();
            var said = live.SaidForTest.Select(l => l.Text).ToList();
            var crowd = said.Where(t => t.Contains(" end ") || t.Contains(" fans") || t.Contains(" section")).ToList();
            foreach (var g in crowd.GroupBy(x => x).Take(10)) _out.WriteLine($"{g.Count()}× {g.Key}");
            Assert.DoesNotContain(said, t => t.Contains("silences the crowd") || t.Contains("quiets the building") || t.Contains("The building"));
            Assert.DoesNotContain(said, t => t.Contains("home crowd") || t.Contains("home fans"));
            Assert.NotEmpty(crowd);
        }
        finally
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
