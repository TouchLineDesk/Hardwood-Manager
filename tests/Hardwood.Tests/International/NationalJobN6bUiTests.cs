using System.Globalization;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.International;

/// <summary>N6b (run 433): the International page lists the open national jobs with Apply (greyed with the reason once used);
/// the Schedule page's chip for your nation lists its games and leaves the club's record alone. No cut text at 1480, 1280 and
/// 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class NationalJobN6bUiTests
{
    [AvaloniaFact]
    public void Open_jobs_and_the_nations_schedule_show_without_cut_text()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run433-ui-{Guid.NewGuid():N}.hwsave");
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = savePath;
            start.SeedText = "31";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;

            vm.Navigate("International");
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.Equal(NationalJob.OpenJobs, intl.Vacancies.Count);
            Assert.StartsWith("Open jobs · 0 of 3", intl.VacancyTitle);
            intl.Vacancies[^1].Apply.Execute(null);
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.StartsWith("You applied to coach ", intl.JobStatus);
            Assert.StartsWith("Open jobs · 1 of 3", intl.VacancyTitle);
            var applied = intl.Vacancies[^1];
            Assert.False(applied.CanApply);
            Assert.False(applied.Apply.CanExecute(null));
            Assert.StartsWith("Applied ", applied.Status);
            Scan(window, problems, "open-jobs");

            // Coach a nation with a played window: the Schedule page gets its chip.
            string code = FederationTests.Hire(s);
            var others = NationalTeams.Ranked(s).Where(t => t.Nation.Code != code && t.Rank > 0).Take(2).Select(t => t.Nation.Code).ToList();
            var inv = CultureInfo.InvariantCulture;
            var w = new WindowRecord { Key = s.Today.ToString("yyyy-MM", inv), Target = $"{s.Today.Year + 1} World Cup", Dates = "test" };
            w.Games.Add(new CupGame("Americas B", code, others[0], 81, 74, s.Today.ToString("MMM d", inv)));
            w.Games.Add(new CupGame("Americas B", others[1], code, 77, 70, s.Today.AddDays(3).ToString("MMM d", inv)));
            s.World.International.Windows.Add(w);
            vm.AfterTick();
            vm.Navigate("Schedule & Results");
            var sched = Assert.IsType<ScheduleViewModel>(vm.CurrentPage);
            string nation = s.NationalJobState.Name;
            Assert.Equal(nation, sched.NationFilter);
            var chip = Assert.Single(sched.Filters, f => f.Name == nation);
            Assert.Equal("1-1", chip.Record);
            int clubRows = sched.Games.Count;
            sched.SetFilter(nation);
            Assert.Equal(2 + s.MyNationalWindowGames.Count, sched.Games.Count);
            Assert.Contains(sched.Games, g => g.TileOpponent.StartsWith("at ") && g.Outcome == "L");
            Assert.All(sched.Games, g => Assert.Null(g.OpponentTeam));
            Assert.StartsWith($"{nation}: 1-1", sched.FilterSummary);
            Scan(window, problems, "schedule-nation");
            sched.SetFilter(ScheduleFilter.All);
            Assert.Equal(clubRows, sched.Games.Count); // the club's games, as before
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(savePath) + "*")) File.Delete(f);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
    }

    private static void Scan(MainWindow window, List<string> problems, string label)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} {label} | {p}");
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
            {
                Directory.CreateDirectory(shots);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(shots, $"run433-{label}-{width}-{scale * 100:0}.png"));
            }
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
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
