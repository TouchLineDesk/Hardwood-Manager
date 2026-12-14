using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.International;

/// <summary>Run 435: the International page's History view: any nation's medals, tournaments, caps and leaders, ‹ › through the
/// nations, from the World view's twelve, and your own record once you coach it. No cut text at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class NationHistoryUiTests
{
    [AvaloniaFact]
    public void The_history_view_shows_a_nations_story_without_cut_text()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run435-ui-{Guid.NewGuid():N}.hwsave");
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

            // Before any tournament: the view opens and says so.
            vm.Navigate("International");
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            intl.OpenHistoryCommand.Execute(null);
            Assert.True(intl.ShowHistory);
            Assert.False(intl.ShowMain);
            Assert.True(intl.HistoryEmpty);
            Scan(window, problems, "empty");
            intl.BackToMainCommand.Execute(null);
            Assert.True(intl.ShowMain);

            // After the 2027 World Cup: the champion's history.
            s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
            DrawAndCeremonyTests.SetToday(s, new DateOnly(2027, 10, 14));
            var rec = s.World.International.WorldCups.Single();
            s.World.International.CeremoniesSeen = new() { rec.Short }; // the ceremony is run 434's test
            vm.Navigate("Home");
            vm.Navigate("International");
            intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            intl.OpenHistoryOf(rec.Gold);
            Assert.False(intl.HistoryEmpty);
            Assert.Equal("1 · 0 · 0", intl.HistoryTiles[0].Value);
            Assert.Equal("GOLD", intl.HistoryTours[0].Medal);
            Assert.Equal(Hardwood.Core.Season.GameSession.HistoryLeaders, intl.HistoryCaps.Count);
            Assert.All(intl.HistoryCaps, r => Assert.True(r.HasPlayer));
            Assert.NotEmpty(intl.HistoryScorers);
            Assert.False(intl.HasHistorySpells);
            Scan(window, problems, "champion");

            // ‹ › step through the nations, and back again.
            intl.HistoryNextCommand.Execute(null);
            Assert.NotEqual(rec.Gold, intl.HistoryCode);
            intl.HistoryPrevCommand.Execute(null);
            Assert.Equal(rec.Gold, intl.HistoryCode);

            // From the World view: the shown twelve's history.
            intl.BackToMainCommand.Execute(null);
            intl.OpenWorldCommand.Execute(null);
            string? shown = intl.SquadCode;
            intl.OpenSquadHistoryCommand.Execute(null);
            Assert.True(intl.ShowHistory);
            Assert.Equal(shown, intl.HistoryCode);

            // Coaching a nation: History opens on it, with your record.
            intl.BackToMainCommand.Execute(null);
            string code = FederationTests.Hire(s);
            FederationTests.AddWindow(s, code, 2, 1);
            intl.Refresh();
            intl.OpenHistoryCommand.Execute(null);
            Assert.Equal(code, intl.HistoryCode);
            Assert.True(intl.HasHistorySpells);
            Assert.Equal("2-1", intl.HistorySpells.Single().Record);
            Scan(window, problems, "coach");
            intl.Refresh(); // a day played with the view open keeps it
            Assert.True(intl.ShowHistory);
            Assert.Equal(code, intl.HistoryCode);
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
                frame?.Save(Path.Combine(shots, $"run435-{label}-{width}-{scale * 100:0}.png"));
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
