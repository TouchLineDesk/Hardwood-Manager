using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>Run 414 (D91 C part 2; review High): the live page itself plays the dead balls out: each inbound starts from
/// where the last possession left the ball, a timeout draws its huddle, and the clock waits for the catch.</summary>
[Collection(SharedUiState.Name)]
public sealed class LiveStoppageTests
{
    private readonly ITestOutputHelper _out;
    public LiveStoppageTests(ITestOutputHelper output) => _out = output;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_live_page_inbounds_from_where_the_ball_went_dead()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run414-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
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
            vm.AfterTick();
            var w = window;
            void Settle() { for (int i = 0; i < 5; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { if (dir == null) return; Directory.CreateDirectory(dir); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run414-{name}.png")); }
            var home = s.HumanTeam; var away = s.League.Teams.First(t => t != home);
            var game = new GameSimulator().StartLive(home, away, s.League.Rules, 414, s.Today);
            var page = new LiveGameViewModel(vm, game, new());
            vm.InLiveGame = true;
            vm.CurrentPage = page; Settle();
            page.PauseAtBreaks = false;
            page.PlayPause();
            page.SpeedIndex = 2;
            Choreography? last = null;
            Spot lastBall = default;
            int dead = 0, inbounds = 0, huddles = 0;
            double worstJump = 0, clockRun = 0;
            bool shotHuddle = false, shotIn = false;
            for (int i = 0; i < 400_000 && !page.Complete && (dead < 8 || huddles < 1); i++)
            {
                page.Play(1.0 / 30);
                var c = page.Script;
                if (c == null) continue;
                if (c != last)
                {
                    bool deadStart = c.Input.How == PossessionStart.DeadBall && c.Input.Events.Count > 0;
                    if (last != null && (deadStart || c.Input.Timeout) && c.Input.How != PossessionStart.PeriodStart)
                    {
                        if (deadStart) dead++;
                        Assert.NotNull(c.Input.DeadBallAt);
                        Assert.NotNull(c.InboundCaught);
                        inbounds++;
                        worstJump = Math.Max(worstJump, lastBall.DistanceTo(c.Sample(0).Ball));
                        clockRun = Math.Max(clockRun, c.ClockAt(0) - c.ClockAt(c.InboundCaught!.Value));
                        if (c.HuddleAt != null) huddles++;
                    }
                    last = c;
                    lastBall = c.Sample(c.Length).Ball;
                }
                double t = page.ScriptTime;
                if (!shotHuddle && c.HuddleAt is { } h && t >= h + 0.5) { Settle(); Shot("huddle"); shotHuddle = true; }
                if (!shotIn && c.HuddleAt == null && c.Inbounder >= 0 && c.InboundCaught is { } k && t >= k - 0.9 && t < k - 0.6) { Settle(); Shot("side-in"); shotIn = true; }
            }
            _out.WriteLine($"dead-ball starts {dead}, inbounds {inbounds}, huddles {huddles}; worst ball jump {worstJump:0.0} ft; clock before a catch {clockRun:0.00} s");
            Assert.True(dead >= 8, $"only {dead} dead-ball starts seen");
            Assert.True(huddles >= 1, "no timeout huddle seen");
            Assert.True(worstJump < 1, $"the ball jumped {worstJump:0.0} ft at a dead-ball seam");
            Assert.True(clockRun < 0.01, $"the clock ran {clockRun:0.00} s before a catch");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
