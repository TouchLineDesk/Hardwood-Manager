using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 348 (queue item 6, Tactics part 2, the mock-up https://claude.ai/artifact/AUKog92zVxdiHdnSrvwyMu): the five tiles
/// and the Offence chain, as drawn: system cards with star glyphs, the plays you run (each on its engine lever) with −/+,
/// pace in five steps, where the shots come from and what it means, both projected by the engine against the next opponent.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run348TacticsOffenceUiTests
{
    private readonly ITestOutputHelper _out;
    public Run348TacticsOffenceUiTests(ITestOutputHelper output) => _out = output;

    private static string Key(Team team) => System.Text.Json.JsonSerializer.Serialize(team.Tactic);

    [AvaloniaFact]
    public void Offence_tab_shows_the_tiles_and_the_chain_and_its_controls_play()
    {
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            foreach (var college in new[] { false, true })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                var s = GameSession.NewGame(2026, id, null);
                vm.AttachSession(s);
                Settle(window);
                var team = s.HumanTeam; var tac = team.Tactic;
                tac.Auto = false; tac.AssistantPlans = false;
                string before = Key(team) + Key(s.NextMyGame!.Opponent);
                vm.Navigate("Tactics"); Settle(window);
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                Wait(window, t);
                Control? Part(string name) => window.GetVisualDescendants().OfType<Control>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);
                // Opening the page (and its projection) writes nothing: not your tactic, not the opponent's film.
                Assert.Equal(before, Key(team) + Key(s.NextMyGame!.Opponent));

                // The tiles: three fits with stars, the projected net rating, the next opponent.
                Assert.Equal(5, t.Tiles.Count);
                Assert.Equal(new[] { "OFFENCE FIT", "DEFENCE FIT", "ROLES FIT", "PROJECTED NET" }, t.Tiles.Take(4).Select(x => x.Label));
                Assert.StartsWith("VS ", t.Tiles[4].Label);
                Assert.Contains(t.Tiles[4].Value, new[] { "Ready", "Plan at risk" });
                Assert.Matches(@"^[+-]\d+$|^Even$", t.Tiles[3].Value);
                Assert.Matches(@"^scores \d+, allows \d+ \(±\d+\)$", t.Tiles[3].Sub);
                Assert.True(window.GetVisualDescendants().OfType<Hardwood.Desktop.Controls.StarRow>().Count(x => x.IsEffectivelyVisible) >= 3 + t.SystemCards.Count);

                // 1 · SYSTEM: a card per system, the one in use picked; pressing another picks it.
                Assert.Equal(Enum.GetValues<OffensiveSystem>().Length, t.SystemCards.Count);
                Assert.Single(t.SystemCards, c => c.Selected);
                var other = t.SystemCards.First(c => !c.Selected);
                other.PickCommand.Execute(null); Settle(window);
                Assert.Equal(other.Option.System, tac.System);
                Assert.Single(t.SystemCards, c => c.Selected && c.Option.System == tac.System);

                // 2 · PLAYS YOU RUN: seven rows on the engine's levers, a chip each; + and − step one and save.
                Assert.Equal(new[] { "Pick & roll", "Isolation", "Post-ups", "Spot-up threes", "Drives", "Drive & kick", "Cuts & movement" }, t.Plays.Select(p => p.Name));
                Assert.All(t.Plays, p => Assert.Contains(p.Chip, new[] { "Great", "Good", "Average", "Weak" }));
                _out.WriteLine($"{team.Name}: " + string.Join(", ", t.Plays.Select(p => $"{p.Name} {p.Chip}")));
                var spot = t.Plays.First(p => p.Name == "Spot-up threes");
                spot.PlusCommand.Execute(null); spot.PlusCommand.Execute(null); spot.PlusCommand.Execute(null);
                Assert.Equal(2, tac.Lever(PossessionLever.CatchAndShoot));   // ±2 at most
                Assert.False(spot.CanPlus);
                var pnr = t.Plays.First(p => p.Name == "Pick & roll");
                pnr.MinusCommand.Execute(null);
                Assert.Equal(-1, tac.PickAndRollStep);
                Wait(window, t);
                var tn = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                // The projection follows: more threes than the system's own mix.
                Assert.Equal(6, tn.MeansRows.Count);
                Assert.Equal(1.0, tn.ShotShares!.Sum(), 6);
                Assert.Contains(tn.MeansRows, r => r.Label == "Threes share" && r.Vs.StartsWith("+"));   // Spot-up threes Strong: clearly more threes
                Assert.Equal(6, window.GetVisualDescendants().OfType<TextBlock>().Count(b => b.Name == "MeansVs" && b.IsEffectivelyVisible));

                // Pace: five steps; Fast plays 104.
                Assert.Equal(new[] { "Crawl", "Slow", "Normal", "Fast", "Run" }, tn.PaceSteps.Select(p => p.Label));
                tn.PaceSteps[3].PickCommand.Execute(null); Settle(window);
                Assert.Equal(tn.PaceNormal + 5, tac.Pace);
                Assert.True(tn.PaceSteps[3].On);
                Wait(window, tn);
                _out.WriteLine($"  pace {tac.Pace}: " + string.Join(" | ", tn.MeansRows.Select(m => $"{m.Label} {m.Value} {m.Vs}")) + " / " + tn.PacePlus);
                Assert.Contains(tn.MeansRows, m => m.Label == "Possessions" && !m.Vs.StartsWith("-"));   // never fewer for a faster pace (noise reads "about the same")
                Assert.False(string.IsNullOrEmpty(tn.PacePlus)); Assert.False(string.IsNullOrEmpty(tn.PaceMinus));

                Shots(window, college ? "college-offence" : "pro-offence");

                // The assistant decides: the cards, plays and pace are locked, and the projection reads his plan.
                tn.LetAssistantDecide = true; Settle(window); Wait(window, tn);
                Assert.All(tn.Plays, p => { Assert.False(p.CanPlus); Assert.False(p.CanMinus); });
                Assert.All(tn.SystemCards, c => Assert.False(c.Enabled));
                Assert.Equal(tn.PlannedSystem, tn.SystemCards.Single(c => c.Selected).Option.System);
                tn.LetAssistantDecide = false; Settle(window);
            }
        });
    }

    /// <summary>Lets the projection finish and its result post back.</summary>
    private static void Wait(MainWindow window, TacticsViewModel t)
    {
        for (int i = 0; i < 40 && !t.ProjectionTask.IsCompleted; i++) t.ProjectionTask.Wait(250);
        Settle(window);
        for (int i = 0; i < 20 && t.Projecting; i++) { Thread.Sleep(50); Settle(window); }
        Assert.False(t.Projecting);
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
                frame?.Save(Path.Combine(dir, $"run348-{tag}-{width}-{scale * 100:0}.png"));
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
