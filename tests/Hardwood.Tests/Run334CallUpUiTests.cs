using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N2 (run 334): with a window's call-up open, the International page lists the sixteen first with "12" and "16" tags,
/// Drop / Pick / Call up and a release button for standby players; the twelve are fixed at the deadline and the buttons lock.
/// The text fits at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run334CallUpUiTests
{
    private readonly ITestOutputHelper _out;
    public Run334CallUpUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void The_international_page_runs_the_call_up()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run334-ui-{Guid.NewGuid():N}.hwsave");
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
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            var window11 = FibaCalendar.InYear(2026).First(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
            while (s.MyCallUp == null && s.Today < window11.Start) s.AdvanceDay();
            var c = Assert.IsType<NationalCallUp>(s.MyCallUp);
            vm.AfterTick(); Settle(window);

            vm.Navigate("International");
            Settle(window);
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.Equal("Call-up: The November window", page.PoolTitle);
            _out.WriteLine(page.PoolNote);
            Assert.StartsWith("12/12 picked · 16/16 called up · deadline ", page.PoolNote);
            var rows = page.Pool.ToList();
            Assert.Equal(c.Provisional, rows.Take(c.Provisional.Count).Select(r => r.Player.Id));
            Assert.Equal(12, rows.Count(r => r.Tag == "12"));
            Assert.Equal(4, rows.Count(r => r.Tag == "16"));
            Assert.All(rows.Where(r => r.Tag == "12"), r => Assert.Equal("Drop", r.ButtonText));
            Assert.All(rows.Where(r => r.Tag == "16"), r => { Assert.Equal("Pick", r.ButtonText); Assert.False(r.ButtonEnabled); Assert.True(r.CanRelease); });
            Assert.All(rows.Where(r => r.Tag == ""), r => { Assert.Equal("Call up", r.ButtonText); Assert.False(r.ButtonEnabled); });
            Scan(window, problems, "open");

            // Drop one, pick a standby player, release another: through the page's own commands.
            rows.First(r => r.Tag == "12").Toggle.Execute(null); Settle(window);
            Assert.Equal(11, page.Pool.Count(r => r.Tag == "12"));
            page.Pool.First(r => r.Tag == "16" && r.Player.Id != rows.First(x => x.Tag == "12").Player.Id).Toggle.Execute(null); Settle(window);
            Assert.Equal(12, page.Pool.Count(r => r.Tag == "12"));
            page.Pool.First(r => r.Tag == "16").Release!.Execute(null); Settle(window);
            Assert.Equal(15, c.Provisional.Count);
            Assert.Contains(page.Pool, r => r.Tag == "" && r.ButtonText == "Call up" && r.ButtonEnabled);

            // The deadline: fixed, the buttons lock.
            while (!c.Final && s.Today < window11.Start) s.AdvanceDay();
            Assert.True(c.Final);
            vm.AfterTick(); vm.Navigate("Inbox"); vm.Navigate("International"); Settle(window);
            page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            _out.WriteLine(page.PoolNote);
            Assert.StartsWith("Twelve named ", page.PoolNote);
            Assert.All(page.Pool, r => Assert.False(r.ButtonEnabled));
            Assert.All(page.Pool, r => Assert.False(r.CanRelease));
            Assert.Equal(12, page.Pool.Count(r => r.ButtonText == "In"));
            Scan(window, problems, "fixed");
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(savePath); } catch { }
        }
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
