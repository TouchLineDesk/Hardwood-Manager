using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Derbies;

/// <summary>
/// Run 475 (USA depth plan L2; K81's verify): a derby watched live is named on the score bug and in 3+ lines of the voice,
/// the house is louder, and the Schedule's card, Home's next game and the Team page name it, with every line fitting at
/// 1480x900 and at 1280x800 with 130% text.
/// </summary>
[Collection(SharedUiState.Name)]
public class DerbyUiTests
{
    private readonly ITestOutputHelper _out;
    public DerbyUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_derby_watched_live_is_named_on_the_bug_in_the_voice_and_on_the_pages()
    {
        // A same-metro pair in one US league on seed 31.
        var probe = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        (string League, int Us, int Them)? pick = null;
        foreach (var key in new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5, UsaPyramid.Tier2 })
        {
            var comp = probe.World.Competitions.First(c => c.Key == key);
            var clubs = comp.Clubs.OrderBy(t => t.Id).ToList();
            pick = clubs.SelectMany(a => clubs.Where(b => a.Id < b.Id && probe.DerbyOf(a, b) is { SameMetro: true }).Select(b => (comp.Profile.Name, a.Id, b.Id)))
                .Cast<(string, int, int)?>().FirstOrDefault();
            if (pick != null) break;
        }
        Assert.NotNull(pick);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run475-{Guid.NewGuid():N}.save");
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
            start.SavePath = path; start.SeedText = "31";
            start.PlayLeague = start.PlayLeagues.First(l => l.Contains(pick!.Value.League));
            start.SelectedTeam = start.Teams.First(t => t.Team.Id == pick!.Value.Us);
            start.NewGame();
            var s = vm.Session!;
            var rival = s.FindTeam(pick!.Value.Them)!;
            var d = s.DerbyOf(s.HumanTeam, rival)!;
            _out.WriteLine($"{pick.Value.League}: {s.HumanTeam.FullName} v {rival.FullName}, {d.Name}");

            // The pages before the game: Home's next game, the Schedule's tag and card, the Team page.
            var game = s.MyGames().Where(g => g.Opponent == rival).OrderBy(g => g.Date).First();
            while (s.Today < game.Date && s.MyGames().First(g => !g.Played) != game) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("Home");
            var home = (HomeViewModel)vm.CurrentPage!;
            _out.WriteLine($"Home: {home.NextGame} · {home.GameTag}");
            Assert.Contains(d.Title, home.GameTag);
            Check("home");
            vm.Navigate("Schedule & Results");
            var sched = (ScheduleViewModel)vm.CurrentPage!;
            var row = sched.Games.First(r => r.Game.Opponent == rival);
            Assert.Equal(Derby.Tag, row.Tag);
            sched.Selected = row;
            Assert.StartsWith(d.Title, sched.RivalryLine);
            _out.WriteLine($"Schedule: {row.Tag} · {row.TagTip} · {sched.RivalryLine.Replace('\n', '|')}");
            Check("schedule");
            vm.ShowTeam(rival);
            var team = (TeamViewModel)vm.CurrentPage!;
            team.SelectedTab = 3;
            Assert.Contains(team.OverviewInfo, l => l.Label == "Derby" && l.Value.Contains(s.HumanTeam.FullName));
            Check("team-club");

            // The night, watched whole.
            while (s.Today < game.Date) s.AdvanceDay();
            Assert.True(s.HumanPlaysToday);
            var (live0, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, live0!, played) { PauseAtBreaks = false };
            Assert.EndsWith(d.Title.ToUpperInvariant(), live.SlotLine);
            // The visitors only came across the metro: their fans are in the house, and it's a step fuller than a league night.
            Assert.Equal(live.AwayTeam.PrimaryColor, live.FloorDress.AwayCrowdColour);
            var plain = Hardwood.Core.College.ArenaDress.ForPro(live.HomeTeam, live.AwayTeam, Hardwood.Core.Names.Brand.TopShort);
            _out.WriteLine($"crowd {live.FloorDress.Crowd:F2} (a league night {plain.Crowd:F2})");
            Assert.True(live.FloorDress.Crowd > plain.Crowd || live.FloorDress.Crowd >= 1.0, $"crowd {live.FloorDress.Crowd} v {plain.Crowd}");
            while (!live.Complete) live.StepOne();
            var said = live.SaidForTest.Select(l => l.Text).Where(t => t.Contains(d.Name, StringComparison.OrdinalIgnoreCase) || t.Contains(d.Title)).ToList();
            foreach (var l in said) _out.WriteLine($"  voice: {l}");
            Assert.True(said.Count >= 3, $"{said.Count} derby lines");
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
                    frame?.Save(Path.Combine(shots, $"run475-{name}-{w}.png"));
                }
            }
            UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            foreach (var p in problems) _out.WriteLine(p);
        }
    }
}
