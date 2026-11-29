using Avalonia.Headless;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 254 (H124): out of work after a sacking, the Board's open-jobs note and each application say when clubs will
/// decide, and Home's open-jobs card says so too, with nothing cut at 1480 and 1280 px.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run254SackedCoachUiTests
{
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_Board_and_Home_say_when_clubs_will_decide()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run254-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(31, 3, path);
            s.Coach.Reputation = 40;
            int guard = 0;
            while ((s.Phase != SessionPhase.RegularSeason || s.MyRecord.Games < 6) && guard++ < 200) s.AdvanceDay();
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

            s.Fire();
            foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam).OrderBy(t => s.JobPrestige(t)).Take(2)) s.CoachLeaves(t, "fired");
            var applied = s.Job.Vacancies.First(v => v.Status == "open");
            Assert.Null(s.Apply(applied.TeamId));
            vm.AfterTick(); Settle();

            vm.Navigate("Board"); Settle();
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            board.Refresh(); Settle();
            Assert.Contains($"none will decide on an application before {s.Job.ClubsWaitUntil:MMM d}", board.JobsNote);
            Assert.Contains(board.Vacancies, r => r.Status == $"Applied · decision by {s.Job.ClubsWaitUntil:MMM d}");
            foreach (var width in new[] { 1480, 1280 })
            {
                window.Width = width; Settle();
                Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
                if (Dir is { } dir) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run254-board-{width}.png")); }
            }

            vm.Navigate("Home"); Settle();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.StartsWith("Clubs take their time over a coach just sacked", home.NextDetail);
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
            if (Dir is { } d2) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(d2, "run254-home-1280.png")); }
        }
        finally
        {
            window?.Close();
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
