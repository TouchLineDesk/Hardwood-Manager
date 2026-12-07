using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N4 (run 335): the International page lists your nation's next window games, marks the ones on a club game day and lets
/// you choose Club or Nation for each; Home's next game says who you're with. The text fits at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run335ClashUiTests
{
    private readonly ITestOutputHelper _out;
    public Run335ClashUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void The_international_page_chooses_club_or_nation_on_a_clash_day()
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
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "SAS");
            start.NewGame();
            var s = vm.Session!;
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            var job = s.NationalJobState;
            job.Offers.Clear();
            job.Offers.Add(new NationalOffer("FRA", "France", 1, s.Today, s.Today.AddDays(14)));
            Assert.True(s.AcceptNationalOffer("FRA"));
            while (s.MyCallUp == null) s.AdvanceDay();
            vm.AfterTick(); Settle(window);

            vm.Navigate("International");
            Settle(window);
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            _out.WriteLine(page.WindowTitle);
            foreach (var r in page.WindowGames) _out.WriteLine($"{r.Day} {r.Opponent} | {r.Club} | nation {r.NationPicked}");
            Assert.Contains("same day as San Antonio", page.WindowTitle);
            var clash = page.WindowGames.First(r => r.Clash);
            Assert.False(clash.ClubPicked);   // run 366: undecided until you choose (the club is yours meanwhile)
            Assert.False(clash.NationPicked);
            Assert.StartsWith("San Antonio ", clash.Club);
            Assert.All(page.WindowGames.Where(r => !r.Clash), r => Assert.Null(r.PickNation));
            Shots(window, "club");
            Scan(window, problems, "club");

            clash.PickNation!.Execute(null); Settle(window);
            page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            var picked = page.WindowGames.First(r => r.Day == clash.Day);
            Assert.True(picked.NationPicked);
            Assert.Contains("you coach France", page.JobStatus);
            Assert.Contains("you coach France", picked.Tip, StringComparison.OrdinalIgnoreCase);
            Shots(window, "nation");
            Scan(window, problems, "nation");

            // Home's next game, on the clash day, says who you're with.
            var day = s.MyNationalClashes.First(g => g.CoachNation).Fixture.Day;
            while (s.Today < day.AddDays(-1)) s.AdvanceDay();
            while (s.NextMyGame?.Date != day) s.AdvanceDay();
            vm.AfterTick(); vm.Navigate("Home"); Settle(window);
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            _out.WriteLine(home.GameTag);
            Assert.StartsWith("Same day: France ", home.GameTag);
            Assert.Contains("you're with the nation", home.GameTag);
            Scan(window, problems, "home");
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Shots(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        foreach (var (width, scale) in new[] { (1280, 1.3), (1480, 1.0) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            using var frame = window.CaptureRenderedFrame();
            frame?.Save(Path.Combine(dir, $"run335-{name}-{width}-{scale * 100:0}.png"));
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
    }

    private static void Scan(MainWindow window, List<string> problems, string when)
    {
        foreach (var (width, scale) in new[] { (1280, 1.3), (1480, 1.0), (1280, 1.0) })
        {
            window.Width = width; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{when} {width}px {scale:P0} | {p}");
        }
        window.ApplyScale(1.0); window.Width = 1480;
        Settle(window);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
