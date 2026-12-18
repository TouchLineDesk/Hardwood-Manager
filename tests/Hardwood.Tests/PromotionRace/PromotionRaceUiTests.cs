using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.PromotionRaces;

/// <summary>
/// Run 476 (USA depth plan L3; K8's verify): from 20 league games left, Home's standings panel carries the race in one line
/// (how far back or clear, the wins that settle it, games left, where it would end today), fitting at 1480x900 and at 1280x800
/// with 130% text.
/// </summary>
[Collection(SharedUiState.Name)]
public class PromotionRaceUiTests
{
    private readonly ITestOutputHelper _out;
    public PromotionRaceUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void Home_shows_the_race_card_late_in_a_close_season()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run476-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            var probe = GameSession.NewGame(2026, humanTeamId: 1, savePath: null);
            var tier = probe.World.Competitions.First(c => c.Key == UsaPyramid.Tier4);
            start.PlayLeague = start.PlayLeagues.First(l => l.Contains(tier.Profile.Name));
            start.SelectedTeam = start.Teams.First(t => t.Team.Id == tier.Clubs.OrderBy(x => x.Id).ElementAt(5).Id);
            start.NewGame();
            var s = vm.Session!;
            var c = s.HumanLeague!;
            var me = s.HumanTeam;
            // A close race: you and one rival win everything else and split the meetings; the rival is a game up late.
            var div = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams;
            var rival = div.First(t => t != me);
            var ids = div.Select(t => t.Id).ToHashSet();
            int Power(int id) => id == me.Id || id == rival.Id ? 2 : ids.Contains(id) ? 0 : 1;
            foreach (var f in c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (ids.Contains(f.HomeId) || ids.Contains(f.AwayId))))
            {
                bool homeWins = Power(f.HomeId) > Power(f.AwayId) || Power(f.HomeId) == Power(f.AwayId) && f.HomeId == rival.Id;
                (f.HomePts, f.AwayPts) = homeWins ? (90, 80) : (80, 90);
            }
            for (int i = 0; i < 300; i++)
            {
                if (PromotionRace.Of(c, me, s.Today) is { } r && r.Me.Left <= 12 || s.Today.Month == 5) break;
                s.AdvanceDay();
            }
            vm.AfterTick();
            vm.Navigate("Home");
            var home = (HomeViewModel)vm.CurrentPage!;
            _out.WriteLine($"{s.Today} {me.FullName} v {rival.FullName}: {home.RaceLine}");
            Assert.True(home.HasRace, "no race card");
            Assert.StartsWith("The race: ", home.RaceLine);
            Assert.Contains("games left", home.RaceLine);
            Assert.Contains("if it ended today", home.RaceLine);
            Check("home");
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
                    frame?.Save(Path.Combine(shots, $"run476-{name}-{w}.png"));
                }
            }
            UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            foreach (var p in problems) _out.WriteLine(p);
        }
    }
}
