using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 390, H528: the Spurs' summer Team page said "PAYROLL $209M · $25.5M over the budget" while the summer page said
/// "WAGE ROOM $1.3M · $178M of $183M committed": the Team page counted the deals that had ended. Now both pages count the same
/// committed wages, and the Team page names the deals up for renewal beside them.</summary>
[Collection(SharedUiState.Name)]
public class Run390TeamPayrollTests
{
    private readonly ITestOutputHelper _out;
    public Run390TeamPayrollTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void H528_the_summer_payroll_tile_counts_what_the_summer_page_counts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run390-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77);
            var s = GameSession.NewGame(77, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
            Assert.Equal(OffseasonPhase.ReSigning, s.Offseason!.Phase);
            Assert.NotEmpty(s.MyExpiring);

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.ShowTeam(s.HumanTeam);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            page.SelectedTab = 0;
            Settle();

            var tile = Assert.Single(page.Tiles, t => t.Label == "PAYROLL");
            _out.WriteLine($"{tile.Value} · {tile.Note} | {tile.Tip}");
            Assert.Equal(Budgets.Money(s.MyCommittedWages), tile.Value);
            long room = s.MySummerBudget - s.MyCommittedWages;
            Assert.StartsWith(room >= 0 ? $"{Budgets.Money(room)} under" : $"{Budgets.Money(-room)} over", tile.Note);
            long up = s.MyExpiring.Sum(p => p.Contract?.Salary ?? 0);
            Assert.EndsWith($"{Budgets.Money(up)} up for renewal", tile.Note);
            Assert.Contains("count only once you re-sign them", tile.Tip);

            // Fits at both sizes, with the assistant open and closed.
            var problems = new List<string>();
            foreach (bool open in new[] { false, true })
            {
                if (open) vm.Guide.ExpandCommand.Execute(null); else vm.Guide.CollapseCommand.Execute(null);
                foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
                {
                    w.Width = width; w.Height = height; w.ApplyScale(scale); Settle();
                    foreach (var p in LayoutCheck.Scan(w).Where(p => p.Text.Contains("up for renewal") || p.Text == tile.Value)) problems.Add($"{(open ? "open" : "closed")} {width} | {p}");
                }
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct()));

            // Another club's page in the summer keeps its own payroll and budget.
            var other = s.League.Teams.First(t => t != s.HumanTeam && t.Money.Ready);
            vm.ShowTeam(other);
            var op = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            var ot = Assert.Single(op.Tiles, t => t.Label == "PAYROLL");
            Assert.Equal(Budgets.Money(other.Roster.Sum(p => p.Contract?.Salary ?? 0)), ot.Value);
            Assert.DoesNotContain("up for renewal", ot.Note);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
