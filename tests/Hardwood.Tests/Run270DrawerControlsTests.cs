using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 270, H289 (hunt 43, panel: Ana): at 1280x800 and 130% (985 px of page), opening any live-game drawer stepped
/// the controls' column aside, so Play, Step, Sim to end, the shouts and the timeouts were gone, and after the final there
/// was no Continue until Close. Now the open drawer carries the game's controls while the column is aside.</summary>
[Collection(SharedUiState.Name)]
public class Run270DrawerControlsTests
{
    private readonly ITestOutputHelper _out;
    public Run270DrawerControlsTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_drawer_carries_the_controls_only_while_the_column_is_aside()
    {
        Assert.True(LiveGameView.DrawerCarriesControls(stepAside: true, deskUp: false));
        Assert.False(LiveGameView.DrawerCarriesControls(stepAside: false, deskUp: false));
        // The HSN desk carries Play on and Continue itself.
        Assert.False(LiveGameView.DrawerCarriesControls(stepAside: true, deskUp: true));
        // The hunter's page: 1280 px at 130% steps aside; 1480 at 100% doesn't.
        Assert.True(LiveGameView.StepAside(1280 / 1.3));
        Assert.False(LiveGameView.StepAside(1480));
    }

    [AvaloniaFact]
    public void At_130_percent_every_drawer_keeps_play_sim_and_continue_in_reach()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run270-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            var s = vm.Session!;
            for (int i = 0; i < 30; i++) s.AdvanceDay();
            vm.AfterTick();
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { if (dir == null) return; Directory.CreateDirectory(dir); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run270-{name}.png")); }

            var home = s.HumanTeam; var away = s.League.Teams.First(t => t != home);
            var game = new GameSimulator().StartLive(home, away, s.League.Rules, 270, s.Today);
            var page = new LiveGameViewModel(vm, game, new());
            vm.InLiveGame = true;
            vm.CurrentPage = page; Settle();
            var view = w.GetVisualDescendants().OfType<LiveGameView>().First(v => v.IsEffectivelyVisible);
            var left = view.FindControl<Control>("LeftStack")!;
            var strip = view.FindControl<Control>("DrawerControls")!;

            // The button is on the page and is the topmost thing where it's drawn, so a press there lands on it.
            void InReach(string name, string label)
            {
                var b = view.FindControl<Button>(name)!;
                Assert.True(b.IsEffectivelyVisible, $"{label}: {name} is shown");
                Assert.True(b.IsEffectivelyEnabled, $"{label}: {name} can be pressed");
                var r = b.TransformToVisual(w) is { } m ? new Rect(b.Bounds.Size).TransformToAABB(m) : default;
                Assert.True(r.Left >= 0 && r.Top >= 0 && r.Right <= w.Bounds.Width + 0.5 && r.Bottom <= w.Bounds.Height + 0.5, $"{label}: {name} at {r} is on the page");
                _out.WriteLine($"{label}: {name} at {r}, page {w.Bounds.Size}");
                // Nothing drawn after the drawer in the page's panel covers it (a Panel's later children are on top; the
                // renderer's hit test lags a layout change in headless runs, so the order is checked from the tree).
                var drawer = view.FindControl<Control>("Drawer")!;
                var dr = drawer.TransformToVisual(w) is { } dm ? new Rect(drawer.Bounds.Size).TransformToAABB(dm) : default;
                Assert.True(dr.Contains(r), $"{label}: {name} {r} inside the drawer {dr}");
                var root = (Panel)drawer.Parent!;
                foreach (var later in root.Children.Skip(root.Children.IndexOf(drawer) + 1).Where(c => c.IsEffectivelyVisible))
                {
                    var lr = later.TransformToVisual(w) is { } lm ? new Rect(later.Bounds.Size).TransformToAABB(lm) : default;
                    Assert.False(lr.Intersects(r), $"{label}: {later.Name} {lr} covers {name} {r}");
                }
            }

            // 1480 at 100%: the controls stay beside the drawer, which needs no copy of them.
            page.OpenDrawerCommand.Execute("1"); Settle(); Settle();
            Assert.True(left.IsEffectivelyVisible);
            Assert.False(strip.IsVisible);
            page.CloseDrawerCommand.Execute(null); Settle();

            // The hunter's page: 1280x800 at 130%.
            w.Width = 1280 / 1.3; w.Height = 800 / 1.3; Settle(); Settle();
            Assert.True(left.IsEffectivelyVisible, "with no drawer the controls' column is up");
            Assert.False(strip.IsVisible);
            for (int d = 0; d < 8; d++)
            {
                page.OpenDrawerCommand.Execute(d.ToString()); Settle(); Settle();
                Assert.False(left.IsEffectivelyVisible, $"drawer {d}: the column steps aside at 130%");
                Assert.True(strip.IsEffectivelyVisible, $"drawer {d}: the drawer carries the controls");
                InReach("DrawerPlay", $"drawer {d}");
                InReach("DrawerSim", $"drawer {d}");
                Assert.True(view.FindControl<Button>("DrawerTimeout")!.IsEffectivelyVisible);
                // The bug finder's mid-game check: the break setting is in reach too, and it is the same setting.
                var breaks = view.FindControl<CheckBox>("DrawerBreaks")!;
                Assert.True(breaks.IsEffectivelyVisible);
                Assert.Equal(page.PauseAtBreaks, breaks.IsChecked);
                if (d is 1 or 3) Shot($"130pct-drawer-{d}");
            }
            Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString()));

            // Play from the drawer, then pause.
            page.OpenDrawerCommand.Execute("1"); Settle();
            Assert.False(page.Running);
            view.FindControl<Button>("DrawerPlay")!.Command!.Execute(null); Settle();
            Assert.True(page.Running);
            for (int i = 0; i < 60; i++) page.Play(1.0 / 60);   // one game second: no period end can pause it first (review)
            Assert.True(page.Running && page.DrawerOpen);
            view.FindControl<Button>("DrawerPlay")!.Command!.Execute(null); Settle();
            Assert.False(page.Running);

            // Sim to end from the drawer: Continue is there at the final, with no Close first.
            view.FindControl<Button>("DrawerSim")!.Command!.Execute(null); Settle(); Settle();
            Assert.True(page.Complete);
            if (page.DeskUp || page.ShowBreak) { page.HideBreakCommand.Execute(null); Settle(); }
            if (!page.DrawerOpen) { page.OpenDrawerCommand.Execute("0"); Settle(); Settle(); }
            Assert.True(page.DrawerOpen);
            Assert.True(strip.IsEffectivelyVisible);
            InReach("DrawerContinue", "the final");
            Assert.False(view.FindControl<Button>("DrawerSim")!.IsVisible);
            Shot("130pct-final-drawer");
            Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString()));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
