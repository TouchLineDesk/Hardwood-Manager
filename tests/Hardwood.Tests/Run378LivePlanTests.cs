using Hardwood.Core.Engine;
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

/// <summary>Run 378 (Danny, Dec 8): the live game's Tactics tab asks what the Tactics page asks, the same way, for this game only.</summary>
[Collection(SharedUiState.Name)]
public class Run378LivePlanTests
{
    private readonly ITestOutputHelper _out;
    public Run378LivePlanTests(ITestOutputHelper o) => _out = o;

    private static string Shape(ChoiceRow r, bool lines = true) => $"{r.Ask}: {string.Join(", ", r.Choices.Select(c => $"{c.Label}{(c.On ? "*" : "")} {Math.Round(Math.Max(0, c.Stars) * 2)}"))}{(lines ? " / " + r.Line : "")}";

    [AvaloniaFact]
    public void The_live_panel_matches_the_page_and_puts_your_plan_back()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;

            foreach (var (label, college) in new[] { ("pro", false), ("college", true) })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                var s = GameSession.NewGame(2026, id, null);
                vm.AttachSession(s); w.Width = 1480; w.Height = 900; Settle();
                var home = s.HumanTeam; var away = s.NextMyGame!.Opponent;
                var tac = home.Tactic; tac.Auto = false; tac.AssistantPlans = false;
                vm.Navigate("Tactics"); Settle();
                var tp = (TacticsViewModel)vm.CurrentPage!;
                tp.SelectedTab = 0; tp.FineOpen = true; var offence = tp.StepRows; var fine = tp.FineRows;
                tp.SelectedTab = 1; var defence = tp.StepRows;

                var game = new GameSimulator().StartLive(home, away, college ? Rules.College : s.League.Rules, 378, s.Today);
                int? stopper0 = tac.StarStopperId;
                string before = System.Text.Json.JsonSerializer.Serialize(tac);
                var page = new LiveGameViewModel(vm, game, new());
                vm.InLiveGame = true; vm.CurrentPage = page; page.SkipBoardsCommand.Execute(null); page.Open("calls"); Settle();   // run 513: past the pregame boards
                ChoiceRow Row(string ask) => page.LiveRows.Concat(page.LiveFineRows).First(r => r.Ask == ask);
                void Press(string ask, string choice)
                {
                    Row(ask).Choices.First(c => c.Label == choice).PickCommand.Execute(null); Settle();
                    Assert.Equal(choice, Row(ask).Chosen?.Label);
                    Assert.Contains("this game only", page.Status);
                }

                // The same questions, buttons, stars and lines. (The system and scheme lines add "Good against": a forecast on
                // the page, what they really run in the game.)
                Assert.Equal(offence.Select((r, i) => Shape(r, i > 0)), page.LiveRows.Select((r, i) => Shape(r, i > 0)));
                page.TogglePlanFineCommand.Execute(null); Settle();
                Assert.Equal(fine.Select(r => Shape(r)), page.LiveFineRows.Select(r => Shape(r)));
                page.PlanStep = TacticsViewModel.DefenceTab; Settle();
                Assert.Equal(defence.Select(r => r.Ask), page.LiveRows.Select(r => r.Ask));
                Assert.Equal(defence.Select((r, i) => Shape(r, i > 0)).Where((_, i) => i != 2), page.LiveRows.Select((r, i) => Shape(r, i > 0)).Where((_, i) => i != 2));
                for (int step = 0; step < 4; step++)
                {
                    page.PlanStep = step; Settle();
                    Assert.Equal(step == 0 ? 5 : step == 1 ? (college ? 4 : 3) : 5, page.LiveRows.Count);
                    Assert.All(page.LiveRows, r => Assert.Single(r.Choices, c => c.On));
                    var calls = w.GetVisualDescendants().OfType<ItemsControl>().First(x => x.Name == "LivePlanRows" && x.IsEffectivelyVisible).FindAncestorOfType<ScrollViewer>()!;
                    Assert.DoesNotContain(calls.GetVisualDescendants().OfType<Control>(), c => c.IsEffectivelyVisible && c is Slider or ComboBox or CheckBox);
                    foreach (var (wd, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.3) })
                    {
                        w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                        Check(w, $"{label} step {step + 1} {wd} {scale:0.0}", problems); Snap(w, $"run378-{label}-{step + 1}-{wd}-{scale * 100:0}");
                    }
                    w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                }

                // Every row plays.
                page.PlanStep = 0; Settle();
                string system = tac.System == OffensiveSystem.Motion ? "Isolation" : "Motion";
                Press("What do you run?", system); Assert.Equal(system, Systems.Name(tac.System));
                Press("How fast?", "Fast"); Assert.Equal(s.PaceNormalOf(home) + 5, tac.Pace);
                Press("How many threes?", "Let it fly"); Press("Who shoots?", "Feed the stars"); Press("After you miss?", "Crash the glass");
                Press("Post-ups", "More"); Press("Pick & roll", "Less");
                Assert.Equal((70, 70, 70, 2, -2), (tac.ThreePointEmphasis, tac.StarUsage, tac.CrashGlass, tac.Lever(PossessionLever.PostUp), tac.PickAndRollStep));
                page.PlanStep = 1; Settle();
                Press("How do you defend?", tac.Scheme == DefensiveScheme.Zone23 ? "Man-to-man" : "2-3 zone"); Press("How aggressive?", "Gamble"); Press("Double their star?", tac.DoubleStar ? "No" : "Yes");
                if (college) Press("Full-court press?", tac.FullCourtPress ? "No" : "Yes");
                page.PlanStep = 2; Settle();
                foreach (int i in new[] { 0, 3, 4 })
                {
                    var g = page.LiveRows[i]; Press(g.Ask, g.Choices.First(c => !c.On).Label);
                    Assert.Equal(5, page.LiveRows.Select(r => r.Chosen!.Label).Distinct().Count());   // nobody has two men
                }
                page.PlanStep = 3; Settle();
                var role = page.LiveRows[0]; Press(role.Ask, role.Choices.First(c => !c.On && c.HasStars).Label);
                Assert.NotEmpty(tac.Roles);

                // The rows stay put while nothing on them changes (a click is never lost to a rebuild), and follow a sub.
                var same = page.LiveRows.ToList(); page.Refresh(); Settle(); Assert.All(same.Zip(page.LiveRows), x => Assert.Same(x.First, x.Second));

                // Through the subs: a man you gave one of theirs has him whenever both are on, nobody has two, and a swap away
                // from their best scorer leaves a resting stopper alone.
                page.PlanStep = 2; Settle();
                var mine = game.HomeOnCourt.First(p => p.Id != tac.StarStopperId);
                var target = game.AwayOnCourt.First(p => tac.Matchups!.GetValueOrDefault(p.Id) == mine.Id);
                var bench = home.Roster.First(p => !game.HomeOnCourt.Contains(p)); var ids = game.HomeOnCourt.Select(p => p.Id).ToHashSet();
                int floors = 1; bool off = false, back = false;
                for (int i = 0; i < 220 && !page.Complete; i++)
                {
                    game.Step(); page.Refresh();
                    var five = game.HomeOnCourt.Select(p => p.Id).ToHashSet();
                    if (!five.SetEquals(ids)) { floors++; ids = five; }
                    var on = game.AwayOnCourt.Select(p => tac.Matchups!.GetValueOrDefault(p.Id)).ToList();
                    if (!page.Complete) { Assert.Equal(5, on.Distinct().Count()); Assert.All(on, x => Assert.Contains(x, five)); }
                    if (!game.AwayOnCourt.Contains(target)) off = true; else if (off) back = true;
                }
                _out.WriteLine($"{label}: {floors} different fives; {target.Name} off {off}, back {back}");
                Assert.True(floors > 3 && back);
                // A bench stopper survives a swap of two other men.
                if (!page.Complete)
                {
                    bench = home.Roster.First(p => !game.HomeOnCourt.Contains(p));
                    tac.StarStopperId = bench.Id; page.Refresh(); Settle();
                    var g = page.LiveRows.First(r => !r.Sub.Contains("best scorer")); Press(g.Ask, g.Choices.First(c => !c.On).Label);
                    Assert.Equal(bench.Id, tac.StarStopperId);
                    tac.StarStopperId = stopper0;
                }

                // At the end everything is as it was, the halftime read and the matchups included.
                page.SimToEnd(); Settle();
                Assert.All(page.LiveRows.SelectMany(r => r.Choices).Where(c => c.HasStars), c => Assert.False(c.Enabled));
                page.ClearShouts();
                var after = System.Text.Json.JsonSerializer.Serialize(tac);
                Assert.Equal(before, after);
                vm.InLiveGame = false;
            }
            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        foreach (var x in problems) _out.WriteLine(x);
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, List<string> problems)
    {
        foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} | {x}");
    }

    private static void Snap(MainWindow w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
