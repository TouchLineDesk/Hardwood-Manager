using Avalonia.Headless.XUnit;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>K69 (run 332): after a watched game the assistant leaves its live mode: no "This game against …" read and the
/// idle empty text once you're back on Home, whichever way the live page was opened.</summary>
[Collection(SharedUiState.Name)]
public class Run332GuideAfterGameTests
{
    private readonly ITestOutputHelper _out;
    public Run332GuideAfterGameTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void The_assistant_leaves_the_live_game_after_Continue()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-332-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        try
        {
            var vm = new MainViewModel();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "9";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var session = vm.Session!;
            while (!session.HumanPlaysToday) session.AdvanceDay();

            // Opened as the critic's harness does: the page without the shell's live flag.
            var (game, played) = session.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played);
            live.SimToEnd();
            Assert.StartsWith("Final:", vm.Guide.Headline);
            live.Continue();
            vm.Navigate("Home");
            vm.Guide.Refresh();
            _out.WriteLine($"{vm.Guide.Headline} | {vm.Guide.LastGameTitle} | {vm.Guide.NoTasksText}");
            Assert.False(vm.InLiveGame);
            Assert.NotEqual(GuideViewModel.LiveNoTasks, vm.Guide.NoTasksText);
            Assert.EndsWith(vm.PlayOnLine.Length > 0 ? vm.PlayOnLine : vm.HeldLine, vm.Guide.NoTasksText);   // H654 (run B4)
            Assert.DoesNotContain("This game against", vm.Guide.LastGameTitle ?? "");
            Assert.DoesNotContain("This game against", vm.Guide.Headline ?? "");
        }
        finally
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
