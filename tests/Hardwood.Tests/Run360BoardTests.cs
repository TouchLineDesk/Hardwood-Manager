using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 360 (`danny-board-mockup-approved-dec5`): a pro club's Board as drawn, on the game's own numbers.</summary>
[Collection(SharedUiState.Name)]
public class Run360BoardTests
{
    private readonly ITestOutputHelper _out;
    public Run360BoardTests(ITestOutputHelper o) => _out = o;

    [AvaloniaTheory]
    [InlineData(null, "BOS")]
    [InlineData("Liga ACB", null)]
    public void The_board_adds_up_and_fits(string? league, string? abbr)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run360b-{Guid.NewGuid():N}.save");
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
            start.SavePath = path; start.SeedText = "360";
            if (league != null) start.PlayLeague = start.PlayLeagues.First(x => x.Contains("ACB") || x.Contains("Spain"));
            start.SelectedTeam = abbr == null ? start.Teams.First() : start.Teams.First(t => t.Team.Abbreviation == abbr);
            start.NewGame();
            var s = vm.Session!; string name = abbr ?? "abroad";
            Page("first-day");
            while (s.Today < new DateOnly(2026, 12, 20)) s.AdvanceDay();
            Page("december");
            while (s.Job.Current?.Achieved == null && s.Phase != SessionPhase.Offseason) s.AdvanceDay();
            Page("reviewed");

            void Page(string when)
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("Board");
                var b = (BoardViewModel)vm.CurrentPage!;
                Assert.True(b.AsDrawn);
                var m = s.HumanTeam.Money;
                // The bars are the books: the parts add up to the income (or to what's spent, when the bank pays), and to the budget.
                Assert.Equal(Math.Max(m.Income, b.MoneyParts.Take(4).Sum(p => p.Value)), b.MoneyParts.Sum(p => p.Value), 0);
                Assert.Equal(m.WageBudget, b.BudgetParts.Sum(p => p.Value), 0);
                Assert.Equal(100, b.ZoneParts.Sum(p => p.Value), 3);
                Assert.Equal(Board.SackLine(s.HumanTeam.Owner), b.ZoneParts[0].Value);
                if (b.Sum.Count > 0)
                {
                    double total = b.Sum.SkipLast(1).Where(x => x.Points.Length > 0).Sum(x => (x.Sign == "−" ? -1 : 1) * double.Parse(x.Points));
                    Assert.InRange(Math.Clamp(total, 0, 100) - double.Parse(b.Sum[^1].Points), -2, 2);   // each chip is rounded
                }
                _out.WriteLine($"{name} {when} {s.Today}: {b.BoardLine} | {string.Join(" | ", b.BoardTiles.Concat(b.MoneyTiles).Select(t => $"{t.Key} {t.Value} ({t.Sub})"))}");
                _out.WriteLine($"   {string.Join(" ", b.Sum.Select(x => $"{x.Sign} {x.Text} {x.Points}"))} | {b.GoalTitle}, {b.GoalTarget}: {string.Join(", ", b.GoalKeys.Select(k => k.Text))} | {b.RevenueText}: {string.Join(", ", b.MoneyKeys.Select(k => k.Text))} | {b.BudgetText}: {string.Join(", ", b.BudgetKeys.Select(k => k.Text))}");
                foreach (var (w, scale, how) in new[] { (1480, 1.0, false), (1280, 1.3, false), (1480, 1.0, true) })
                {
                    if (how && when != "december") continue;
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale); b.ShowHow = how;
                    Settle();
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {when} {w}{(how ? " how" : "")} | {p}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run360-board-{name}-{when}-{w}{(how ? "-how" : "")}.png"));
                    }
                }
                b.ShowHow = false; UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
                // The two buttons go to their panels.
                var view = window.GetVisualDescendants().OfType<BoardView>().Last(v => v.DataContext == b);
                var scroller = view.FindControl<ScrollViewer>("Scroller")!;
                view.FindControl<Button>("ToFacilities")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Settle();
                if (b.HasFacilities) Assert.True(scroller.Offset.Y > 100);
            }
            void Settle() { for (int i = 0; i < 5; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
