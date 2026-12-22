using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.LowerNights;

/// <summary>
/// Run 494 (USA depth plan L10): a tier-4 league night watched live: the club's own stream in its plainer look, your place in
/// the division on the bug, the table in the voice before the tip, and the live page fitting at 1480x900 and 1280x800/130%.
/// </summary>
[Collection(SharedUiState.Name)]
public class LowerNightUiTests
{
    private readonly ITestOutputHelper _out;
    public LowerNightUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_lower_league_night_is_streamed_with_the_table_on_the_bug_and_in_the_voice()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run494-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var probe = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
            var league = probe.World.Competitions.First(c => c.Key == UsaPyramid.Tier4);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "31";
            start.PlayLeague = start.PlayLeagues.First(l => l.Contains(league.Profile.Name));
            start.SelectedTeam = start.Teams.OrderBy(t => t.Team.Id).Skip(6).First();
            start.NewGame();
            var s = vm.Session!;
            // A home league night once ten games are played and the race is open.
            MyGame? game = null;
            for (int i = 0; i < 200 && game == null; i++)
            {
                s.AdvanceDay();
                var r = PromotionRace.Of(s.HumanLeague!, s.HumanTeam, s.Today);
                if (r != null && r.Me.W + r.Me.L >= 10 && r.Fate == UsaPyramid.Fate.Open)
                    game = s.MyGames().Where(g => !g.Played && g.Home && g.Stage == ScheduleFilter.Regular && !s.BroadcastFor(g).OnNationalTv).OrderBy(g => g.Date).First();
            }
            Assert.NotNull(game);
            while (s.Today < game!.Date) s.AdvanceDay();
            vm.AfterTick();
            Assert.True(s.HumanPlaysToday);
            var (live0, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, live0!, played) { PauseAtBreaks = false };
            vm.CurrentPage = live;
            _out.WriteLine($"{s.HumanTeam.FullName} v {live.AwayTeam.FullName}, {s.Today}: {live.SlotLine}");
            Assert.Contains("HOOPS STREAM", live.SlotLine);
            Assert.Matches(@"(1ST|TIED 1ST|\d+(ST|ND|RD|TH) IN .+ · [\d.]+ GB)", live.SlotLine);
            Assert.DoesNotContain("LEVEL", live.SlotLine);   // H694 (run 512)
            Assert.True(live.Look.Package.Small);
            Assert.EndsWith("the club's own stream", live.NetworkTip);
            var tip = s.TableTip(live.HomeTeam, live.AwayTeam);
            foreach (var l in tip) _out.WriteLine($"  tip: {l}");
            Check("live");
            while (!live.Complete) live.StepOne();
            var said = live.SaidForTest.Select(l => l.Text).ToList();
            Assert.All(tip, l => Assert.Contains(l, said));
            foreach (var l in said.Where(t => t.Contains(" Final: ") || t.Contains("top of") || t.Contains("bottom of"))) _out.WriteLine($"  voice: {l}");
            live.Continue();
            Assert.Empty(problems);
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }

        void Check(string name)
        {
            foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
            {
                window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                UiScale.Set(scale);
                for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
                foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} | {p}");
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                {
                    Directory.CreateDirectory(shots);
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(shots, $"run494-{name}-{w}.png"));
                }
            }
            UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            foreach (var p in problems) _out.WriteLine(p);
        }
    }
}
