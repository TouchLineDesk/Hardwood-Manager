using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 344 (queue item 3 of Danny's `danny-build-the-mockups-first-dec5`; mock-up `danny-squad-mockup-dec5`): the Roster,
/// Rotation and Squad pages merged into one Squad page with three tabs (Players, Rotation, Morale), six tiles, an FM-style
/// Players table (views, a column picker that saves your own view, Table / Cards, a summary panel), drag and drop on the
/// Rotation court, and the rule "a hurt player left in your rotation holds the game" (Continue reads "Fix rotation first").
/// </summary>
[Collection(SharedUiState.Name)]
public class Run344SquadTests
{
    private readonly ITestOutputHelper _out;
    public Run344SquadTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void A_college_Squad_page_has_three_tabs_six_tiles_and_the_FM_table()
    {
        var path = Fixture();
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var s = GameSession.Load(path);
            vm.AttachSession(s);
            Settle(window);

            // One sidebar entry: Squad. Roster and Rotation are its tabs.
            Assert.False(vm.Nav.First(n => n.Name == "Roster").IsVisible);
            Assert.False(vm.Nav.First(n => n.Name == "Rotation").IsVisible);
            var squad = vm.Nav.First(n => n.Name == "Squad");
            Assert.True(squad.IsVisible);
            squad.Command!.Execute(null); Settle(window);
            var players = Assert.IsType<RosterViewModel>(vm.CurrentPage);
            Assert.True(squad.IsActive);
            Assert.Equal(new[] { "Players", "Rotation", "Morale" }, players.Header.Tabs.Select(t => t.Label.Split(" · ")[0]));
            Assert.Equal(new[] { "PLAYERS", "SCHOLARSHIPS", "INJURED", "FINAL SEASON", "TEAM CHEMISTRY", "UNHAPPY" }, players.Header.Tiles.Select(t => t.Key));
            Assert.Equal($"{s.HumanTeam.Roster.Count} / {s.MyRosterMax}", players.Header.Tiles[0].Value);

            // The table opens on Overview; every row has its slot, role, mood and ability ink, read from the live rotation.
            Assert.False(players.CardView);
            Assert.Equal("Overview", players.ViewName);
            Assert.All(players.Rows, r => Assert.NotNull(r.Squad));
            var chart = s.HumanTeam.DepthChart ?? RotationViewModel.Suggest(s.HumanTeam, RotationViewModel.SuggestDate(s, s.HumanTeam));
            Assert.Equal(new[] { "PG", "SG", "SF", "PF", "C" }, chart.Starters.Select(id => players.Rows.First(r => r.Player.Id == id).Squad!.Slot));
            Assert.Contains(players.Rows, r => r.Squad!.Slot == "B1");
            Assert.All(players.Rows.Where(r => r.Squad!.Slot is "PG" or "SG" or "SF" or "PF" or "C"), r => Assert.StartsWith("Starter", r.Squad!.Role));
            var grid = window.GetVisualDescendants().OfType<DataGrid>().First(g => g.Name == "RosterGrid" && g.IsEffectivelyVisible);
            Assert.Equal(new[] { "SLOT", "PLAYER", "POS", "YR", "AGE", "ABILITY", "MOOD", "STATUS", "MIN", "PTS" },
                grid.Columns.Where(c => c.IsVisible).OrderBy(c => c.DisplayIndex).Select(c => (string)c.Header!));
            _out.WriteLine(string.Join(" · ", players.Header.Tiles.Select(t => $"{t.Key} {t.Value} {t.Sub}")) + $" | {players.Header.Headline}");
            Shots(window, "college-players");

            // Contracts (college: the class year, the final season in amber); a column ticked makes it "(edited)", and it saves.
            players.PickView("Contracts"); Settle(window);
            Assert.Contains("YR", grid.Columns.Where(c => c.IsVisible).Select(c => (string)c.Header!));
            Assert.DoesNotContain("WAGE", grid.Columns.Where(c => c.IsVisible).Select(c => (string)c.Header!));
            players.ToggleColumn("pa");
            Assert.True(players.Edited);
            Assert.Equal("Contracts (edited)", players.ViewPills.First(p => p.On).Label);
            Assert.True(players.CanSave);
            players.SaveViewCommand.Execute(null); Settle(window);
            Assert.Equal("My view 1", players.ViewName);
            Assert.Contains(AppSettings.Current.SquadViews, v => v.Name == "My view 1" && v.Columns.Contains("pa"));
            Assert.Contains(players.ViewPills, p => p.Label == "My view 1" && p.On);
            Assert.Contains("POTENTIAL", grid.Columns.Where(c => c.IsVisible).Select(c => (string)c.Header!));

            // A click on a row opens the summary panel; ✕ closes it.
            players.PickView("Overview");
            players.Selected = players.Rows[0]; Settle(window);
            Assert.True(players.HasSummary);
            Assert.Equal(players.Rows[0].Player.Name, players.SummaryPanel!.Name);
            Assert.False(string.IsNullOrEmpty(players.SummaryPanel.Action));
            Shots(window, "college-players-summary");
            players.CloseSummaryCommand.Execute(null);
            Assert.False(players.HasSummary);

            // The tabs: Rotation and Morale.
            players.Header.Tabs[1].Go.Execute(null); Settle(window);
            var rot = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.True(squad.IsActive);
            Assert.True(rot.Header.Tabs[1].Active);
            Assert.StartsWith("Suggest rotation", rot.SuggestText);
            Assert.Contains(rot.HandOut, new[] { "Balanced" }.Concat(new[] { "to hand out", "too many" }).Where(w => rot.HandOut.Contains(w)));
            Shots(window, "college-rotation");
            rot.Header.Tabs[2].Go.Execute(null); Settle(window);
            var morale = Assert.IsType<SquadViewModel>(vm.CurrentPage);
            Assert.True(morale.Header.Tabs[2].Active);
            Assert.StartsWith("Talk to ", morale.TalkTitle);
            Shots(window, "college-morale");
        });
    }

    [AvaloniaFact]
    public void A_drag_onto_the_court_swaps_players_and_a_hurt_player_in_the_rotation_holds_the_game()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run344-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        Run(window =>
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = (MainViewModel)window.DataContext!;
            vm.AttachSession(s);
            vm.LiveGames = false;
            for (int d = 0; d < 20; d++) s.AdvanceDay();
            foreach (var open in s.OpenDecisions) open.Chosen = open.SafeOption;
            foreach (var p in s.HumanTeam.Roster) p.Injury = null;
            vm.AfterTick(); Settle(window);

            vm.Navigate("Rotation"); Settle(window);
            var rot = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            // K102 (run 562): a look leaves it automatic; "Set it myself" takes the assistant's five as your own.
            Assert.Null(s.HumanTeam.DepthChart);
            rot.SwitchMode(); rot.NewVisit(); rot.Refresh();
            var chart = s.HumanTeam.DepthChart!;
            Assert.Equal(new[] { "PLAYERS", "WAGES", "INJURED", "EXPIRING", "TEAM CHEMISTRY", "UNHAPPY" }, rot.Header.Tiles.Select(t => t.Key));

            // Review (run 344): the chart the page writes on a first look isn't yours, so a hurt starter in it holds nothing.
            var first = rot.Starters[0].Row!.Player;
            first.Injury = new Injury { Name = "Bruised knee", Occurred = s.Today, ReturnDate = s.Today.AddDays(9) };
            if (Hardwood.Desktop.ViewModels.RotationViewModel.ChartKey(chart) == Hardwood.Desktop.ViewModels.RotationViewModel.ChartKey(RotationViewModel.Suggest(s.HumanTeam)))
                Assert.Null(SquadRules.InjuredInRotation(s));
            first.Injury = null;

            // Drag a bench player onto the small forward's spot: he starts there and takes the starter's minutes.
            var sf = rot.Starters[2]; var outgoing = sf.Row!;
            var bench = rot.Bench.First(b => b.Healthy && b.Minutes > 0);
            double minOut = outgoing.Minutes, minIn = bench.Minutes;
            rot.Move(bench, sf);
            Assert.Equal(bench.Player.Id, chart.Starters[2]);
            Assert.Equal(minOut, bench.Minutes); Assert.Equal(minIn, outgoing.Minutes);
            // Drag one starter onto another: they swap spots.
            var pg = rot.Starters[0].Row!; var c = rot.Starters[4].Row!;
            rot.Move(rot.Starters[0], rot.Starters[4]);
            Assert.Equal(c.Player.Id, chart.Starters[0]); Assert.Equal(pg.Player.Id, chart.Starters[4]);
            // A starter dropped on a bench chip swaps with him.
            var sg = rot.Starters[1].Row!; var chip = rot.Bench.First(b => b.Healthy);
            rot.Move(rot.Starters[1], chip);
            Assert.Equal(chip.Player.Id, chart.Starters[1]);
            Assert.False(sg.IsStarter);
            Assert.DoesNotContain("Fix", vm.ContinueText);

            // A starter hurt for the next game: the tab reads "1 to fix", the header says so, Continue holds and opens Rotation.
            var hurt = rot.Starters[3].Row!.Player;
            hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.Today.AddDays(12) };
            vm.RefreshHeader(); vm.Navigate("Roster"); Settle(window);
            var players = Assert.IsType<RosterViewModel>(vm.CurrentPage);
            Assert.Equal("Rotation · 1 to fix", players.Header.Tabs[1].Label);
            Assert.Contains(hurt.LastName, players.Header.Headline);
            Assert.Contains("still in your rotation", players.Header.Tiles.First(t => t.Key == "INJURED").Sub);
            Assert.Equal("Fix rotation first", vm.ContinueText);
            Assert.StartsWith("Fix your rotation first", vm.SimWeekTip);
            var day = s.Today;
            vm.ContinueCommand.Execute(null); Settle(window);
            Assert.Equal(day, s.Today);
            rot = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.Contains(hurt.Name, rot.Status);
            var spot = rot.Starters.First(x => x.Row?.Player == hurt);
            Assert.Equal("INJURED · DRAG A SUB HERE", spot.Row!.Tag);
            Shots(window, "nba-rotation-hurt");

            // Drag a fit bench player onto his spot: the hurt man drops to 0 minutes and the hold lifts.
            var sub = rot.Bench.First(b => b.Healthy);
            double hurtMin = spot.Row.Minutes;
            var hurtRow = spot.Row;
            rot.Move(sub, spot);
            Assert.Equal(0, hurtRow.Minutes);
            Assert.Equal(hurtMin, sub.Minutes);
            vm.RefreshHeader();
            Assert.Null(SquadRules.InjuredInRotation(s));
            Assert.NotEqual("Fix rotation first", vm.ContinueText);

            // Review (run 344): a hurt bench player's minutes can still come down by hand (− stays on until 0).
            var benchHurt = rot.Bench.First(b => b.Healthy && b.Minutes > 0 && b != sub);
            benchHurt.Player.Injury = new Injury { Name = "Sore back", Occurred = s.Today, ReturnDate = s.Today.AddDays(12) };
            rot.Refresh();
            var bh = rot.Rows.First(r => r.Player == benchHurt.Player);
            Assert.True(bh.CanLess);
            while (bh.Minutes > 0) bh.LessCommand.Execute(null);
            Assert.False(bh.CanLess);
            benchHurt.Player.Injury = null;
            rot.Refresh();

            // Reset goes back to the rotation the tab opened with (the hurt man back in), and Suggest fixes it in one press.
            rot.Reset();
            Assert.NotNull(SquadRules.InjuredInRotation(s));
            rot.AutoRotation();
            Assert.Null(SquadRules.InjuredInRotation(s));
            Assert.DoesNotContain(hurt.Id, s.HumanTeam.DepthChart!.Starters);

            // Left to the assistant (no chart of yours), nothing holds: he picks around injuries on the day.
            s.HumanTeam.DepthChart = null;
            Assert.Null(SquadRules.InjuredInRotation(s));
            hurt.Injury = null;
        });
    }

    private static string Fixture()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run344-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        return path;
    }

    private void Shots(MainWindow window, string tag)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            var problems = LayoutCheck.Scan(window);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run344-{tag}-{width}-{scale * 100:0}.png"));
            }
            Assert.True(problems.Count == 0, $"{tag} {width}/{scale}:\n" + string.Join("\n", problems));
        }
        window.Width = 1480; window.ApplyScale(1.0); Settle(window);
    }

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
