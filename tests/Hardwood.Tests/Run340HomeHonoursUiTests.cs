using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>K70's Home half (run 340): once the season review is in, Home's header names the titles won, with a trophy, and
/// the line fits at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run340HomeHonoursUiTests
{
    private readonly ITestOutputHelper _out;
    public Run340HomeHonoursUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void Home_names_the_title_after_the_review()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            var s = vm.Session!;
            for (int d = 0; d < 12; d++) s.AdvanceDay();
            vm.AfterTick(); vm.Navigate("Home"); Settle(window);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.False(home.HasHonours);
            Assert.False(Line(window, home)!.IsEffectivelyVisible);

            s.Job.Current!.Achieved = SeasonGoal.Title; // as the season review leaves it for a champion
            vm.AfterTick(); vm.Navigate("Home"); Settle(window);
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            _out.WriteLine($"{home.Subline}\n{home.Honours}");
            Assert.Equal("NBA champions", home.Honours);
            var line = Line(window, home)!;
            Assert.True(line.IsEffectivelyVisible);
            foreach (var (width, scale) in new[] { (1280, 1.3), (1480, 1.0), (1280, 1.0) })
            {
                window.Width = width; window.ApplyScale(scale); Settle(window);
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
                {
                    Directory.CreateDirectory(dir);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(dir, $"run340-home-{width}-{scale * 100:0}.png"));
                }
                var at = line.TranslatePoint(new Avalonia.Point(line.Bounds.Width, line.Bounds.Height), window);
                Assert.True(at is { } p && p.X <= window.Bounds.Width && p.Y <= window.Bounds.Height, $"{width}/{scale}: the honours line ends at {at}");
                foreach (var pr in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} | {pr}");
            }
            window.ApplyScale(1.0); window.Width = 1480; Settle(window);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static Control? Line(MainWindow w, HomeViewModel h) =>
        w.GetVisualDescendants().OfType<HomeView>().Where(v => v.DataContext == h)
            .OrderByDescending(v => v.GetVisualDescendants().Count()).First().FindControl<Control>("HonoursLine");

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
