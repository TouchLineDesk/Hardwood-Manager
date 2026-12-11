using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Career ties, step 1: the player page shows his home and college beside the flag, with the details in a tooltip,
/// at every window size without cutting anything.</summary>
[Collection(SharedUiState.Name)]
public class CareerTiesPageTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesPageTests(ITestOutputHelper output) => _out = output;

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_player_page_names_his_home_and_college()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, league.Teams.First(t => t.Abbreviation == "BOS").Id, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

            var tatum = s.League.AllActivePlayers.Single(p => p.Name == "Jayson Tatum");
            var abroad = s.League.AllActivePlayers.First(p => p.Nationality != "USA" && Hardwood.Core.People.CareerTies.RealCollegeOf(p.Name) == null);
            var college = s.World.College!.Programs.SelectMany(t => t.Roster).First();
            foreach (var (p, name) in new[] { (tatum, "real"), (abroad, "abroad"), (college, "college") })
            {
                vm.ShowPlayer(p); Settle();
                var page = Assert.IsType<PlayerViewModel>(vm.CurrentPage);
                var roots = w.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PlayerRoots");
                _out.WriteLine($"{name} {p.Name}: '{page.Roots}' / {page.RootsTip.Replace("\n", " | ")}");
                Assert.Equal(page.RootsTip, ToolTip.GetTip(roots));
                switch (name)
                {
                    case "real":
                        Assert.Contains("Duke", page.Roots); Assert.True(roots.IsVisible);
                        Assert.StartsWith("Home: USA\nCollege: Duke", page.RootsTip); // the real data has no home state
                        break;
                    case "abroad":
                        Assert.Equal("", page.Roots); Assert.False(roots.IsVisible); // the flag already says it
                        Assert.Equal($"Home: {p.Nationality}", page.RootsTip);
                        break;
                    default:
                        var team = s.World.College!.Program(p.TeamId!.Value)!;
                        Assert.Equal(Hardwood.Core.College.CollegeWorld.StateName(s.World.College.OriginOf(p.Id)!.State), page.Roots); // his program is in the headline
                        Assert.Contains($"College: {team.FullName}, since ", page.RootsTip);
                        Assert.True(roots.IsVisible);
                        break;
                }
                foreach (var (wd, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{name} {wd}/{scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                    Directory.CreateDirectory(dir);
                    w.CaptureRenderedFrame(); Settle();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"ties-{name}-{wd}{(scale > 1 ? "-130" : "")}.png"));
                }
                w.ApplyScale(1); w.Width = 1480; w.Height = 900; Settle();
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>Career ties, step 2: after a George Mason season and graduation, a graduate's page says he played for you, and a
    /// homecoming is kept on the page of the player it was told about; nothing is cut at either window size.</summary>
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_graduate_s_page_says_he_played_for_you()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var problems = new List<string>();
        var dir = Path.Combine(Path.GetTempPath(), $"hw-ties2p-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
            var me = world.College!.Programs.First(t => t.FullName.StartsWith("George Mason"));
            var s = GameSession.NewGame(9, me.Id, Path.Combine(dir, "career.hwsave"));
            s.Job.Current!.TargetWins = 0;
            var cw = s.World.College!;
            var seniors = s.HumanTeam.Roster.Where(p => cw.ClassYearOf(p, s.Today)?.Final == true).ToList();
            while (s.Today < new DateOnly(2027, 7, 15) && s.Employed)
            {
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
            }
            var grad = seniors.First(p => !s.HumanTeam.Roster.Contains(p));
            var home = cw.Stories.Told.FirstOrDefault(t => t.Key == "homecoming");
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var all = s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.World.Players).Concat(cw.Players)
                .Concat(s.Offseason?.Prospects ?? new List<Hardwood.Core.Model.Player>()).Concat(s.League.Retired).DistinctBy(p => p.Id).ToList();
            var cases = new List<(Hardwood.Core.Model.Player, string)> { (grad, "grad") };
            if (home != null && all.FirstOrDefault(p => p.Id == home.PlayerId) is { } hp) cases.Add((hp, "home"));
            foreach (var (p, name) in cases)
            {
                vm.ShowPlayer(p); Settle();
                var page = Assert.IsType<PlayerViewModel>(vm.CurrentPage);
                _out.WriteLine($"{name} {p.Name}: {page.Story.Replace("\n", " | ")}");
                if (name == "grad") Assert.Contains($"Played for you at {me.FullName}, 2026-27", page.Story);
                else Assert.Contains("Homecoming", page.Story);
                foreach (var (wd, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                    problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{name} {wd}/{scale}: {x}"));
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) continue;
                    Directory.CreateDirectory(shots);
                    w.CaptureRenderedFrame(); Settle();
                    using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(shots, $"ties2-{name}-{wd}{(scale > 1 ? "-130" : "")}.png"));
                }
                w.ApplyScale(1); w.Width = 1480; w.Height = 900; Settle();
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch { }
        }
    }
}
