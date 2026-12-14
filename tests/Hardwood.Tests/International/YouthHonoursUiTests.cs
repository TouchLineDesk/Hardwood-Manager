using System.IO.Compression;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>Run 431 (youth pipeline part 2): a recruit's youth medal on the Recruiting page ("USA U18 gold"), his profile card and his
/// page; the text is checked for cuts at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class YouthHonoursUiTests
{
    private readonly ITestOutputHelper _out;
    public YouthHonoursUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_recruits_youth_gold_shows_on_the_recruiting_page_his_card_and_his_page()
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

            // A U18 AmeriCup won by a twelve that took the best uncommitted prospect on the board.
            vm.Nav.First(n => n.Name == "Recruiting").Command!.Execute(null); Settle(window);
            var rp = Assert.IsType<RecruitingViewModel>(vm.CurrentPage);
            rp.Filters.First(f => f.Label == "Best fits").Go.Execute(null); Settle(window);
            var row = rp.Board.First(r => s.TrailWorld!.RecruitOf(r.Player)!.CommittedTo == null);
            var p = row.Player;
            var squad = new List<int> { p.Id };
            for (int i = 1; i < 12; i++) squad.Add(-30_000_000 - i);
            s.World.International.YouthCups.Add(new WorldCupRecord
            {
                Year = s.Today.Year, Name = $"FIBA U18 AmeriCup {s.Today.Year}", Kind = YouthCups.U18Kind, Zone = "Americas",
                Teams = { new CupTeam("USA", "USA", "Americas", 100, 1, squad), new CupTeam("CAN", "Canada", "Americas", 90, 2, new List<int>()) },
                Games = { new CupGame(Hardwood.Core.International.WorldCup.FinalRound, "USA", "CAN", 80, 70, "Jun 20") },
                Gold = "USA", Silver = "CAN",
                Mvp = new CupPlayer(p.Id, p.Name, "USA", 5, 100, 30, 20),
            });
            Assert.Equal(YouthHonours.MaxBuzz, YouthHonours.Buzz(YouthHonours.Of(s.World.International, p.Id))); // 1 + gold 3 + MVP 2, capped
            s.YouthBuzz();
            Assert.Equal(YouthHonours.MaxBuzz, s.World.College!.Recruits[p.Id].Buzz);

            row.Pick.Execute(null); Settle(window);
            Assert.Same(p, rp.Picked);
            _out.WriteLine(rp.CurYouth + " | " + rp.CurYouthTip.Replace("\n", " / "));
            Assert.Equal($"USA U18 gold · the services' rating +{YouthHonours.MaxBuzz}", rp.CurYouth);
            Assert.Contains($"USA U18 AmeriCup {s.Today.Year}: gold, MVP", rp.CurYouthTip);
            foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            {
                window.Width = width; window.ApplyScale(scale); Settle(window);
                var problems = LayoutCheck.Scan(window);
                Assert.True(problems.Count == 0, $"recruiting {width}/{scale}:\n" + string.Join("\n", problems));
            }
            window.Width = 1480; window.ApplyScale(1.0); Settle(window);

            // His card: no club yet, so the youth medal takes the morale slot.
            vm.ShowPlayerCard(p); Settle(window);
            var fact = Assert.Single(vm.PlayerCard!.Facts, f => f.Key == "YOUTH");
            Assert.Equal("USA U18 gold", fact.Value);
            foreach (var (width, scale) in new[] { (1280, 1.0), (1280, 1.3) })
            {
                window.Width = width; window.ApplyScale(scale); Settle(window);
                // The card floats over the page: its overlaps with the page behind are by design; cuts inside it are not.
                var problems = LayoutCheck.Scan(window).Where(x => !x.ToString().Contains("[PlayerCardView and")).ToList();
                Assert.True(problems.Count == 0, $"card {width}/{scale}:\n" + string.Join("\n", problems));
            }
            window.Width = 1480; window.ApplyScale(1.0); Settle(window);
            vm.ClosePlayerCard(); Settle(window);

            // His page lists the event among his honours.
            vm.ShowPlayer(p); Settle(window);
            var page = Assert.IsType<PlayerViewModel>(vm.CurrentPage);
            Assert.Contains($"USA U18 AmeriCup {s.Today.Year}: gold, MVP", page.Honours);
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
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run431-{Guid.NewGuid():N}");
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
