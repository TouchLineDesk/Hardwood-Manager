using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 318, H332 (seen 11×) with H278: at 1280 px and 130% the top bar wrapped onto two rows on every career (left about 310 +
/// right about 718 of 957, with 24 between). At big text the right half now uses short forms: the board's mood word alone,
/// the date without its weekday, "Week", "Next" and "Continue" (the long forms are tooltips). The subtitles under the club
/// and the record aren't cut.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run318TopBarTests
{
    private readonly ITestOutputHelper _out;
    public Run318TopBarTests(ITestOutputHelper output) => _out = output;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H332_H278_the_top_bar_keeps_one_row_at_1280_and_130()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            foreach (var (label, seed, pick) in new (string, ulong, Func<Hardwood.Core.Model.League, Hardwood.Core.World.GameWorld, int>)[]
            {
                ("SAS", 2026, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id),
                ("Cedevita", 77, (l, w) => w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Cedevita")).Id),
                ("Miami (FL)", 2026, (l, w) => w.College!.Programs.First(t => t.Name == "Hurricanes").Id),
            })
            {
                var (probe, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
                var s = GameSession.NewGame(seed, pick(probe, world), null);
                var vm = new MainViewModel();
                var window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
                window.Show();
                vm.AttachSession(s);
                void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
                foreach (var scale in new[] { 1.0, 1.3 })
                {
                    window.ApplyScale(scale);
                    for (int day = 0; day < 2; day++)
                    {
                        vm.AfterTick(); Settle();
                        var trimmed = LayoutCheck.Scan(window).Where(p => p.Kind == "trimmed").Select(p => p.ToString()).ToList();
                        var (l, r, bar) = window.TopBarWidths;
                        _out.WriteLine($"{label} {scale:P0} {s.Today:MMM d}: \"{vm.PhaseText}\" / \"{vm.NextGameText}\" / {(scale > 1 ? vm.JobShort : vm.JobText)}; left {l:0} + right {r:0} of {bar:0}; stacked {window.TopBarStacked}");
                        Assert.False(window.TopBarStacked, $"{label} at {scale:P0}: left {l:0} + right {r:0} of {bar:0}");
                        Assert.True(window.TopBarOverlap() <= 1);
                        Assert.Empty(trimmed.Where(t => t.Contains(vm.PhaseText) || t.Contains(vm.NextGameText) && vm.NextGameText != ""));
                        s.AdvanceDay();
                    }
                }
                // The long forms are still there at 100%, and in the tooltips at 130%.
                window.ApplyScale(1.0); Settle();
                Assert.True(window.FindControl<TextBlock>("JobLong")!.IsVisible);
                Assert.False(window.FindControl<TextBlock>("JobShortText")!.IsVisible);
                Assert.Equal("Sim week", window.FindControl<Button>("SimWeekButton")!.Content);
                window.ApplyScale(1.3); Settle();
                Assert.Equal("Week", window.FindControl<Button>("SimWeekButton")!.Content);
                Assert.Equal(vm.SimWeekTip, ToolTip.GetTip(window.FindControl<Button>("SimWeekButton")!));
                Assert.Equal(vm.ContinueText, ToolTip.GetTip(window.FindControl<Button>("ContinueButton")!));
                if (vm.ContinueText == "Continue (1 day)") Assert.Equal("Continue", vm.ContinueShort);
                window.Close();
            }
        }
        finally { AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
