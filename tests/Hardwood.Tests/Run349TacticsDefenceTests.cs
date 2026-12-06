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
/// Run 349 (queue item 6, Tactics part 2b, the mock-up https://claude.ai/artifact/AUKog92zVxdiHdnSrvwyMu): the Defence
/// chain, as drawn. Scheme cards with star glyphs and +/− lines, pressure in five steps, the double-team, MATCHUPS graded
/// Edge / Even / Mismatch (swap two, or Suggest), what they'll get and what it means, both from the engine's projection.
/// The matchups play: <see cref="Tactic.Matchups"/> is read by the engine's defender pick.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run349TacticsDefenceTests
{
    private readonly ITestOutputHelper _out;
    public Run349TacticsDefenceTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Matchups_are_not_written_when_unset_and_play_when_set()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var team = s.HumanTeam; var next = s.NextMyGame!;
        team.Tactic.Auto = false; team.Tactic.AssistantPlans = false;
        Assert.DoesNotContain("Matchups", System.Text.Json.JsonSerializer.Serialize(team.Tactic));

        // None set: the projection with an empty plan and with Matchups = null are the same games (no extra draw).
        var plain = TacticProjection.Project(team, team.Tactic, next.Opponent, s.League.Rules, next.Date)!;
        var theirs = TacticSetups.StartingFive(next.Opponent, next.Date); var ours = TacticSetups.StartingFive(team, next.Date);
        // The worst pairing (worst defender on their biggest threat) against Suggest's.
        var best = TacticsViewModel.Best(theirs, ours);
        var worstDef = ours.MinBy(p => p.Attributes[Attr.PerimeterDefense] + p.Attributes[Attr.InteriorDefense])!;
        var threat = theirs.MaxBy(p => TacticsViewModel.Threat(p).Value)!;
        var bad = TacticsViewModel.Pairing(new Tactic(), theirs, ours, null, null);
        var swapWith = bad.First(kv => kv.Value.Id == worstDef.Id).Key;
        (bad[threat.Id], bad[swapWith]) = (worstDef, bad[threat.Id]);
        Tactic With(Dictionary<int, Player> m) { var t = TacticProjection.Clone(team.Tactic); t.Matchups = m.ToDictionary(kv => kv.Key, kv => kv.Value.Id); return t; }
        var pb = TacticProjection.Project(team, With(best), next.Opponent, s.League.Rules, next.Date)!;
        var pw = TacticProjection.Project(team, With(bad), next.Opponent, s.League.Rules, next.Date)!;
        _out.WriteLine($"allowed per 100: none {plain.AllowedPer100:0.0}, suggested {pb.AllowedPer100:0.0}, worst-on-threat {pw.AllowedPer100:0.0}");
        Assert.NotEqual(pb.AllowedPer100, pw.AllowedPer100);   // the engine reads them
        Assert.Contains("Matchups", System.Text.Json.JsonSerializer.Serialize(With(best)));

        // Suggest's worst grade is the best any pairing gets.
        int Min(Dictionary<int, Player> m) => theirs.Min(t => TacticsViewModel.Grade(m[t.Id], t));
        Assert.True(Min(best) >= Min(bad));
        Assert.Equal(5, best.Values.Select(p => p.Id).Distinct().Count());

        // The hand-over and the assistant's set-up clear them; "go back to mine" brings them back.
        team.Tactic.Matchups = With(best).Matchups;
        CoachAi.HandOver(team, next.Opponent, next.Date);
        Assert.Null(team.Tactic.Matchups);
        CoachAi.TakeBack(team, next.Opponent, next.Date, keepHis: false);
        Assert.Equal(5, team.Tactic.Matchups!.Count);
        CoachAi.AssistantSetup(team);
        Assert.Null(team.Tactic.Matchups);
        // Review: a delegated (Auto) bench plays his matchups, not yours: Prepare clears them.
        team.Tactic.Matchups = With(best).Matchups; team.Tactic.Auto = true;
        CoachAi.Prepare(team, next.Opponent, next.Date);
        Assert.Null(team.Tactic.Matchups);
        team.Tactic.Auto = false;

        // The plain defence the chain compares with.
        var dd = TacticProjection.DefenceDefault(With(best));
        Assert.Null(dd.Matchups); Assert.Equal(DefensiveScheme.Man, dd.Scheme); Assert.Equal(50, dd.DefensiveAggression);
    }

    [AvaloniaFact]
    public void Defence_tab_shows_the_chain_and_its_controls_play()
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
                string before = System.Text.Json.JsonSerializer.Serialize(tac);
                vm.Navigate("Tactics"); Settle(window);
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                t.SelectedTab = TacticsViewModel.DefenceTab; Settle(window);
                Wait(window, t);
                Control? Part(string name) => window.GetVisualDescendants().OfType<Control>().FirstOrDefault(b => b.Name == name && b.IsEffectivelyVisible);
                Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(tac));   // opening writes nothing

                foreach (var part in new[] { "DefenceChainStrip", "SchemeCards", "PressureSteps", "DoubleButton", "PairRows", "SuggestButton", "TheyGetPanel", "DefMeansPanel", "AdvancedDefence" })
                    Assert.True(Part(part) != null, $"{part} should show on Defence");

                // 1 · SCHEME: a card per scheme (six in college), the one in use picked; + and − lines.
                Assert.Equal(Tactics.Schemes(college).Count(), t.SchemeCards.Count);
                Assert.Single(t.SchemeCards, c => c.Selected && c.Option.Scheme == tac.Scheme);
                var zone = t.SchemeCards.First(c => c.Option.Scheme == DefensiveScheme.Zone23);
                zone.PickCommand.Execute(null); Settle(window);
                Assert.Equal(DefensiveScheme.Zone23, tac.Scheme);
                Assert.NotEmpty(t.SchemeLines);

                // Pressure: five steps on the aggression scale.
                Assert.Equal(new[] { "Soft", "Steady", "Balanced", "Aggressive", "Gamble" }, t.PressureSteps.Select(p => p.Label));
                t.PressureSteps[3].PickCommand.Execute(null); Settle(window);
                Assert.Equal(70, tac.DefensiveAggression);
                Assert.Equal(2, t.PressureLines.Count);

                // MATCHUPS: their five, each with one defender; two presses swap; Suggest is never worse at its worst.
                Assert.Equal(5, t.Pairs.Count);
                Assert.Equal(5, t.Pairs.Select(p => p.You.Id).Distinct().Count());
                var a = t.Pairs[0]; var b = t.Pairs[1];
                t.PickDefender(a.You.Id); t.PickDefender(b.You.Id); Settle(window);
                Assert.Equal(b.You.Id, tac.Matchups![a.Them.Id]);
                Assert.Equal(a.You.Id, tac.Matchups![b.Them.Id]);
                Assert.Equal(b.You.Id, t.Pairs[0].You.Id);
                t.SuggestMatchupsCommand.Execute(null); Settle(window);
                int worst = t.Pairs.Min(p => p.Grade);
                Assert.Equal(5, tac.Matchups!.Count);
                if (t.Pairs.FirstOrDefault(p => p.Stopper) is { } st) Assert.Equal(st.You.Id, tac.StarStopperId);
                Assert.Equal(t.Pairs.Count(p => p.IsMismatch) is var n and > 0 ? $"Defence · {n} to fix" : "Defence", t.DefenceTabHeader);
                _out.WriteLine($"{team.Name}: " + string.Join(" | ", t.Pairs.Select(p => $"{p.YouName} on {p.ThemName} {p.Threat} {p.GradeWord}")) + $" (worst {worst})");

                // The double-team toggles the tactic.
                bool dbl = tac.DoubleStar;
                ((Avalonia.Controls.Primitives.ToggleButton)Part("DoubleButton")!).IsChecked = !dbl; Settle(window);
                Assert.Equal(!dbl, tac.DoubleStar);

                // 3 and 4 from the projection.
                Wait(window, t);
                var tn = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                Assert.Equal(5, tn.TheirZoneRows.Count);
                Assert.All(tn.TheirZoneRows, r => Assert.Contains(r.Vs, new[] { "Taken away", "Given up", "About normal" }));
                Assert.Equal(1.0, tn.TheirShotShares!.Sum(), 6);
                Assert.Equal(new[] { "Their points per 100", "Their points a game", "Turnovers you force", "Fouls a game", "Defensive rebounds", "Mismatches" }, tn.DefMeansRows.Select(r => r.Label));
                _out.WriteLine("  " + string.Join(" | ", tn.TheirZoneRows.Select(r => $"{r.Label} {r.Value} {r.Vs}")) + " / " + string.Join(" | ", tn.DefMeansRows.Select(r => $"{r.Label} {r.Value} {r.Vs}")));
                _out.WriteLine("  scheme: " + string.Join(" / ", tn.SchemeLines.Select(l => l.Sign + l.Text)) + " · pressure: " + string.Join(" / ", tn.PressureLines.Select(l => l.Sign + l.Text)));

                ((Expander)Part("AdvancedDefence")!).IsExpanded = true; Settle(window);
                Assert.NotNull(Part("DefenceMeters")); Assert.NotNull(Part("MatchupRows"));
                ((Expander)Part("AdvancedDefence")!).IsExpanded = false; Settle(window);

                Shots(window, college ? "college-defence" : "pro-defence");

                // The assistant decides: every control is locked, and the pairs show his (by position, his stopper).
                tn.LetAssistantDecide = true; Settle(window); Wait(window, tn);
                Assert.All(tn.SchemeCards, c => Assert.False(c.Enabled));
                Assert.All(tn.PressureSteps, p => Assert.False(p.Enabled));
                Assert.All(tn.Pairs, p => Assert.False(p.Enabled));
                Assert.Null(tac.Matchups);
                Assert.Equal(tn.PlannedScheme, tn.SchemeCards.Single(c => c.Selected).Option.Scheme);
                tn.LetAssistantDecide = false; Settle(window);
            }
        });
    }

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
                frame?.Save(Path.Combine(dir, $"run349-{tag}-{width}-{scale * 100:0}.png"));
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
