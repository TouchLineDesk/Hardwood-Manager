using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 388 (polish): H512 (a lone tile), H489 (let the staff's releases go together). H514 is in Run361's ACB case.</summary>
[Collection(SharedUiState.Name)]
public class Run388PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run388PolishTests(ITestOutputHelper o) => _out = o;

    [Theory]
    [InlineData(5, 6, 3)]   // the Team page's six tiles at five columns: three by two
    [InlineData(6, 6, 6)]   // all on one row
    [InlineData(4, 6, 3)]
    [InlineData(5, 7, 4)]   // four and three
    [InlineData(3, 4, 2)]
    [InlineData(2, 5, 2)]   // two columns can't do better
    [InlineData(5, 3, 5)]   // fewer cards than columns: one row as before
    public void H512_a_grid_leaves_no_card_alone(int cols, int count, int want) => Assert.Equal(want, CardGrid.Balanced(cols, count));

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H489_the_staffs_releases_go_together_after_asking()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run388-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            // Run 410: the bar needs two advised let-gos; which club's summer has them moves with the engine, so the test
            // asks the game (Sam's case was San Antonio's; H517 moved the world abroad and with it the summer's dice).
            GameSession s = null!; MainViewModel vm = null!; OffseasonViewModel off = null!; List<ExpiringRow> advised = new();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            foreach (var abbr in new[] { "SAS", "BOS", "PHX", "DEN", "MIA" })
            {
                window?.Close();
                path = Path.Combine(Path.GetTempPath(), $"hw-run388-{abbr}-{Guid.NewGuid():N}.hwsave");   // a fresh file each try
                s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == abbr).Id, path);
                int guard = 0;
                while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
                vm = new MainViewModel();
                window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
                window.Show();
                vm.AttachSession(s);
                vm.AfterTick(); vm.Navigate("Offseason"); Settle();
                off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
                off.Tab = OffseasonViewModel.ContractsTab; Settle();
                foreach (var r in off.Expiring) _out.WriteLine($"{abbr} {r.Name} {r.CA}: {r.Staff}");
                advised = off.AdvisedLetGo.ToList();
                if (advised.Count >= 2) break;
            }
            Assert.True(advised.Count >= 2, $"only {advised.Count} advised on five clubs");
            Assert.True(off.HasLetAllGo);
            Assert.Contains(advised.Count.ToString(), off.LetAllGoText);
            foreach (var r in advised) Assert.Contains(r.Name, off.LetAllGoAsk);
            Assert.Contains($"leaves {s.HumanTeam.Roster.Count - advised.Count} on the roster", off.LetAllGoAsk);
            // One row asking, then the bar: only one question at a time.
            off.AskLetGoCommand.Execute(off.Expiring[0]);
            off.AskLetAllGoCommand.Execute(null);
            Assert.True(off.LetAllGoAsking);
            Assert.All(off.Expiring, r => Assert.False(r.Asking));
            off.KeepAllCommand.Execute(null);
            Assert.False(off.LetAllGoAsking);
            Assert.All(advised, r => Assert.Contains(r.Player, s.MyExpiring));
            var keep = off.Expiring.Where(r => !advised.Contains(r)).Select(r => r.Player).ToList();
            Settle();
            var problems = LayoutCheck.Scan(window).Select(p => p.ToString()).ToList();
            off.AskLetAllGoCommand.Execute(null); Settle();
            problems.AddRange(LayoutCheck.Scan(window).Select(p => "asking: " + p));
            Assert.True(problems.Count == 0, string.Join("\n", problems));
            off.LetAllGoCommand.Execute(null); Settle();
            Assert.All(advised, r => Assert.DoesNotContain(r.Player, s.MyExpiring));
            Assert.All(advised, r => Assert.DoesNotContain(r.Player, s.HumanTeam.Roster));
            Assert.Equal(keep, s.MyExpiring.Where(p => keep.Contains(p)).ToList());
            Assert.Contains("leave as free agents", off.Status);
            Assert.False(off.HasLetAllGo && off.AdvisedLetGo.Count < 2);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { }
        }
    }
}
