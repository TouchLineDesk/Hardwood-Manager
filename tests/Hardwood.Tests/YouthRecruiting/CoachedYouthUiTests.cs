using System.IO.Compression;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.College;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.YouthRecruiting;

/// <summary>N4 (run 495): a prospect you coached on a youth twelve shows it on Recruiting ("played for you (+4 appeal)") and in what
/// he weighs ("Coached him"); the text is checked for cuts at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class CoachedYouthUiTests
{
    private readonly ITestOutputHelper _out;
    public CoachedYouthUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_prospect_you_coached_shows_it_on_recruiting_and_in_what_he_weighs()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var s = GameSession.Load(Fixture());
            vm.AttachSession(s);
            Settle(window);

            vm.Nav.First(n => n.Name == "Recruiting").Command!.Execute(null); Settle(window);
            var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(window);
            var c = s.World.College!;
            // A best fit another school also wants (so what he weighs has a rival to show).
            var row = rp.Board.First(r => c.RecruitOf(r.Player)!.CommittedTo == null);
            var p = row.Player;

            // You've coached the USA since last year, and its U18 twelve, with him on it, won gold this summer.
            var job = s.NationalJobState;
            job.Code = "USA"; job.Name = "USA"; job.Since = s.Today.AddYears(-1);
            var squad = new List<int> { p.Id };
            for (int i = 1; i < 12; i++) squad.Add(-30_000_000 - i);
            int y = s.Today.AddMonths(-3).Year;
            s.World.International.YouthCups.Add(new WorldCupRecord
            {
                Year = y, Name = $"FIBA U18 AmeriCup {y}", Kind = YouthCups.U18Kind, Zone = "Americas",
                Teams = { new CupTeam("USA", "USA", "Americas", 100, 1, squad), new CupTeam("CAN", "Canada", "Americas", 90, 2, new List<int>()) },
                Games = { new CupGame(Hardwood.Core.International.WorldCup.FinalRound, "USA", "CAN", 80, 70, s.Today.AddMonths(-3).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)) },
                Gold = "USA", Silver = "CAN",
            });
            s.RefreshProPitch();
            Assert.Equal(4, c.CoachedEdge(p.Id)); // 3 for the event, 1 for the medal

            row.Pick.Execute(null); Settle(window);
            Assert.Same(p, rp.Picked);
            _out.WriteLine(rp.CurYouth + " | " + rp.CurYouthTip.Replace("\n", " / "));
            Assert.EndsWith(" · played for you (+4 appeal)", rp.CurYouth);
            Assert.Contains($"He played for you on the USA's U18 AmeriCup {y} twelve (gold).", rp.CurYouthTip);
            if (rp.Weighs.Count > 0)
            {
                var line = Assert.Single(rp.Weighs, w => w.Factor.StartsWith("Coached him"));
                _out.WriteLine($"{line.Factor}: {line.Line} · {line.Tag}");
                Assert.Equal("You lead", line.Tag);
            }
            foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            {
                window.Width = width; window.ApplyScale(scale); Settle(window);
                var problems = LayoutCheck.Scan(window);
                Assert.True(problems.Count == 0, $"recruiting {width}/{scale}:\n" + string.Join("\n", problems));
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                {
                    Directory.CreateDirectory(shots);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(shots, $"run495-recruiting-{width}-{scale:0.0}.png"));
                }
            }
            window.Width = 1480; window.ApplyScale(1.0); Settle(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run495-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        return path;
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
