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
/// Run 377 (Danny, Dec 8: "far to many options and they all have different UIs … flows sequentially"): the Tactics page is
/// five steps in order, and every decision on it is the same row of buttons.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run377TacticsStepsTests
{
    private readonly ITestOutputHelper _out;
    public Run377TacticsStepsTests(ITestOutputHelper o) => _out = o;

    /// <summary>Visible text blocks on the Tactics page that read as a sentence (eight words or more).</summary>
    public static List<string> Sentences(Control root) => root.GetVisualDescendants().OfType<TextBlock>()
        .Where(b => b.IsEffectivelyVisible && b.FindAncestorOfType<TacticsView>() != null)
        .Select(b => b.Text ?? "").Where(t => t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 8).ToList();

    [AvaloniaFact]
    public async Task The_page_is_five_steps_with_one_kind_of_control()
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
            TacticsView View() => w.GetVisualDescendants().OfType<TacticsView>().First(v => v.IsEffectivelyVisible);
            Button Named(string name) => View().GetVisualDescendants().OfType<Button>().First(b => b.Name == name);
            // Presses the button the player sees in the row that asks this.
            void Press(string ask, string label)
            {
                var line = View().GetVisualDescendants().OfType<Grid>().First(g => g.Name == "ChoiceLine" && g.IsEffectivelyVisible && ((ChoiceRow)g.DataContext!).Ask == ask);
                var b = line.GetVisualDescendants().OfType<Button>().First(x => x.Name == "ChoiceButton" && ((Choice)x.DataContext!).Label == label);
                Assert.True(b.IsEffectivelyEnabled, $"{ask} {label}");
                b.Command!.Execute(null); Settle();
                Assert.Equal(label, vm.CurrentPage is TacticsViewModel t ? t.StepRows.Concat(t.FineRows).First(r => r.Ask == ask).Chosen?.Label : "");
            }

            foreach (var (label, college) in new[] { ("pro", false), ("college", true) })
            {
                int id = 5;
                if (college)
                {
                    var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                    id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
                }
                var s = GameSession.NewGame(2026, id, null);
                vm.AttachSession(s);
                w.Width = 1480; w.Height = 900; Settle();
                vm.Navigate("Tactics"); Settle();
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var tac = s.HumanTeam.Tactic;
                await t.ProjectionTask; Settle();
                Assert.Matches("^(Win by about|Lose by about|Too close)", t.Expected);

                // In order, with Next and Back; no slider, drop-down, switch or expander anywhere.
                Assert.Equal(new[] { "Offence", "Defence", "Matchups", "Roles", "Game day" }, t.Steps.Select(x => x.Name));
                for (int step = 0; step < 5; step++)
                {
                    Assert.Equal(step, t.SelectedTab);
                    Assert.True(t.Steps[step].On);
                    Assert.NotEmpty(t.StepRows);
                    if (step < 4) Assert.InRange(t.StepRows.Count, 3, 14);
                    if (step < 3) Assert.True(t.StepRows.Count <= 5);
                    Assert.All(t.StepRows, r => Assert.Single(r.Choices, c => c.On));
                    var view = View();
                    Assert.DoesNotContain(view.GetVisualDescendants().OfType<Control>(), c => c.IsEffectivelyVisible && c is Slider or ComboBox or ToggleSwitch or CheckBox or Expander or TabControl);
                    Assert.True(Sentences(w).Count <= 3, string.Join(" / ", Sentences(w)));
                    foreach (var (wd, h, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
                    {
                        w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                        Check(w, $"{label} step {step + 1} {wd} {scale:0.0}", problems); Snap(w, $"run377-{label}-{step + 1}-{wd}-{scale * 100:0}");
                    }
                    w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                    if (step < 4)
                    {
                        // At 1280/130% Next is below the fold; the next step opens at its top.
                        w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle();
                        Named("NextButton").BringIntoView(); Settle();
                        Named("NextButton").Command!.Execute(null); Settle();
                        Assert.All(View().GetVisualAncestors().Concat(View().GetVisualDescendants()).OfType<ScrollViewer>().Where(x => x.Name is "PageScroller" or "PageScroll"), x => Assert.Equal(0, x.Offset.Y));
                        w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                    }
                }
                Assert.False(Named("NextButton").IsEffectivelyVisible);
                Named("BackButton").Command!.Execute(null); Settle();
                Assert.Equal(TacticsViewModel.RolesTab, t.SelectedTab);

                // 4 Roles: a role pressed is written; More shows them all; one button puts everyone back.
                var who = t.StepRows[0];
                string role = who.Choices.First(c => !c.On && c.HasStars).Label;
                Press(who.Ask, role);
                Assert.Equal(role, Roles.Info(tac.RoleOf(who.Player!)).Name);
                t.StepRows[0].Choices[^1].PickCommand.Execute(null); Settle();
                Assert.Equal(Roles.All.Count() + 1, t.StepRows[0].Choices.Count);
                Named("StepActionButton").Command!.Execute(null); Settle();
                Assert.Empty(tac.Roles);

                // 1 Offence: every row writes the setting it names; the plays are behind Fine-tune.
                t.SelectedTab = TacticsViewModel.OffenceTab; Settle();
                bool same = tac.System == OffensiveSystem.Motion;
                Press("What do you run?", "Motion"); Assert.Equal(OffensiveSystem.Motion, tac.System); Assert.Equal("Motion", t.Steps[0].Now);
                if (!same) Assert.Equal(college ? "" : TacticsViewModel.KeepNowOn, t.Status);   // N1 (run 577): told once, on the page
                w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle();
                Check(w, $"{label} own pick", problems); Snap(w, $"run377-{label}-pick");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                Press("How fast?", "Slow"); Assert.Equal(t.PaceNormal - 5, tac.Pace);
                Press("How many threes?", "Let it fly"); Assert.Equal(70, tac.ThreePointEmphasis);
                Press("Who shoots?", "Share the ball"); Assert.Equal(30, tac.StarUsage);
                Press("After you miss?", "Crash the glass"); Assert.Equal(70, tac.CrashGlass);
                Assert.False(t.ShowFine);
                Named("FineButton").Command!.Execute(null); Settle();
                Press("Post-ups", "Less"); Assert.Equal(-2, tac.Lever(PossessionLever.PostUp));
                Press("Pick & roll", "More"); Assert.Equal(2, tac.PickAndRollStep);
                Check(w, $"{label} fine-tune", problems); Snap(w, $"run377-{label}-fine");
                Named("FineButton").Command!.Execute(null); Settle();
                Assert.Contains("2 changed", t.FineText);
                // A shot dial from the old page shows while it plays, and goes with the rest.
                tac.SetLever(LocationLever.Corner3, 1); t.Refresh(); Settle();
                Assert.Contains(t.FineRows, r => r.Ask.StartsWith("Shots: "));
                Named("FineReset").Command!.Execute(null); Settle();
                Assert.False(t.HasFineChanges); Assert.Equal(0, tac.Lever(LocationLever.Corner3)); Assert.Equal(0, tac.PickAndRollStep);
                // A pace past Slow or Fast (set in the live game) shows as itself.
                tac.Pace = t.PaceNormal + 10; t.Refresh(); Settle();
                Assert.Equal(new[] { "Slow", "Normal", "Fast", "Run" }, t.StepRows[1].Choices.Select(c => c.Label));
                Assert.Equal("Run", t.StepRows[1].Chosen!.Label);

                // 2 Defence
                t.SelectedTab = TacticsViewModel.DefenceTab; Settle();
                Press("How do you defend?", "2-3 zone"); Assert.Equal(DefensiveScheme.Zone23, tac.Scheme);
                Press("How aggressive?", "Gamble"); Assert.Equal(70, tac.DefensiveAggression);
                Press("Double their star?", "Yes"); Assert.True(tac.DoubleStar);
                Assert.Equal(!college, tac.OwnMatchups);   // N1 (run 577): his call, so the assistant leaves it
                Assert.Equal(college, t.StepRows.Any(r => r.Ask == "Full-court press?"));
                if (college) { Press("Full-court press?", "Yes"); Assert.True(tac.FullCourtPress); }

                // 3 Matchups: pressing a man puts him on that player and swaps the other; nobody has two men.
                t.SelectedTab = TacticsViewModel.MatchupsTab; Settle();
                Assert.Equal(5, t.StepRows.Count);
                var first = t.StepRows[0];
                Press(first.Ask, first.Choices.First(c => !c.On).Label);
                Assert.Equal(5, t.Pairs.Select(p => p.You.Id).Distinct().Count());
                Assert.Equal(t.Pairs[0].You.Id, tac.Matchups![t.Pairs[0].Them.Id]);
                tac.SetAssignment(t.Pairs[0].You.Id, DefAssignment.BallHandler); t.Refresh(); Settle();
                Assert.Equal(6, t.StepRows.Count);
                t.StepRows[5].Choices[1].PickCommand.Execute(null); Settle();
                Assert.Equal(5, t.StepRows.Count);
                Assert.Equal(DefAssignment.HeadCoach, tac.AssignmentOf(t.Pairs[0].You.Id));

                // 5 Game day: save a plan, use it late, change the plan, load it back, delete it.
                t.SelectedTab = TacticsViewModel.GameDayTab; Settle();
                Press("Adjust at halftime?", "No"); Assert.False(tac.HalftimeAdjust);
                // K52 (run 463): keep my system, adjust per opponent.
                // N1 (run 577): his own picks above turned it on, except in college, where a plan isn't learned.
                Assert.Equal(!college, tac.KeepSystem); Assert.Equal(!college, t.PlanWords.Any(x => x.Label == "Familiar"));
                if (!college) Assert.Contains("your matchups stay too", t.StepRows.Single(r => r.Ask == "Keep my system?").Line);
                if (!college) Press("Keep my system?", "No");
                Press("Keep my system?", "Yes"); Assert.True(tac.KeepSystem); Assert.False(tac.OwnMatchups);   // hands the matchups back
                w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle();
                Check(w, $"{label} keep my system", problems); Snap(w, $"run377-{label}-keep");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                Assert.Contains("Off while you keep your system.", t.StepRows.Single(r => r.Ask == "Adjust at halftime?").Line);
                Press("Keep my system?", "No"); Assert.False(tac.KeepSystem);
                t.PickSystem(t.Systems.First(o => o.System == OffensiveSystem.Isolation)); Assert.False(tac.KeepSystem);   // he said no
                t.PickSystem(t.Systems.First(o => o.System == OffensiveSystem.Motion)); Settle();
                t.NewPresetName = "Small ball"; t.SavePresetCommand.Execute(null); Settle();
                Press("Close game, late?", "Small ball"); Assert.Equal("Small ball", tac.LateGamePreset);
                tac.System = OffensiveSystem.Isolation; t.Refresh(); Settle();
                Press("Use a saved plan?", "Small ball"); Assert.Equal(OffensiveSystem.Motion, tac.System);
                Check(w, $"{label} saved plan", problems); Snap(w, $"run377-{label}-saved");
                Named("DeletePlan").Command!.Execute(null); Settle();
                Assert.Single(tac.Presets);   // the first press only asks which
                t.StepRows.Single(r => r.Ask == "Delete which plan?").Choices[0].PickCommand.Execute(null); Settle();
                Assert.Empty(tac.Presets); Assert.Null(tac.LateGamePreset);

                // One button fills it in; a second press changes nothing and says so.
                Named("FillButton").Command!.Execute(null); Settle();
                Assert.Equal(70, tac.CrashGlass);   // your other picks stay
                Named("FillButton").Command!.Execute(null); Settle();
                Assert.Contains("Nothing changed", t.Status);

                // My assistant: his choices lock and say why; the rest stay yours.
                t.WhoRow.Choices[1].PickCommand.Execute(null); Settle();
                Assert.True(tac.AssistantPlans);
                // What he never touches stays yours.
                var yours = new[] { "How many threes?", "Who shoots?", "After you miss?", "Full-court press?" };
                foreach (var tab in new[] { 0, 1, 2 })
                {
                    t.SelectedTab = tab;
                    Assert.All(t.StepRows, r => Assert.All(r.Choices, c => { Assert.Equal(yours.Contains(r.Ask), c.Enabled); Assert.NotEqual("", c.Locked); }));
                    if (tab == 0) Assert.Equal(t.ShownSystem, t.DiagramSystem);
                }
                Settle(); Check(w, $"{label} assistant", problems); Snap(w, $"run377-{label}-assistant");
                foreach (var tab in new[] { 3, 4 }) { t.SelectedTab = tab; Assert.All(t.StepRows.Where(r => r.Ask != "Use a saved plan?").SelectMany(r => r.Choices), c => Assert.True(c.Enabled)); }
                t.WhoRow.Choices[0].PickCommand.Execute(null); Settle();
                Assert.False(tac.AssistantPlans);

                // Me starts from his plan, and your own is still one press away.
                tac.Pace = t.PaceNormal + 5; tac.Matchups = new() { [-1] = -1 }; bool his = tac.OwnMatchups = true; t.Refresh(); Settle();
                t.WhoRow.Choices[1].PickCommand.Execute(null); t.WhoRow.Choices[0].PickCommand.Execute(null); Settle();
                Assert.Equal(t.PaceNormal, tac.Pace); Assert.True(t.HasUndo);
                Check(w, $"{label} undo", problems);
                Named("UndoButton").Command!.Execute(null); Settle();
                Assert.Equal(t.PaceNormal + 5, tac.Pace); Assert.False(t.HasUndo); Assert.Equal((his, false), (tac.OwnMatchups, tac.AssistantsMatchups));   // run 578
                // Filling in keeps other opponents' matchups.
                Named("FillButton").Command!.Execute(null); Settle();
                Assert.True(tac.Matchups!.ContainsKey(-1));

                // A role clearly below a man's best is counted, with automatic minutes too.
                t.SelectedTab = TacticsViewModel.RolesTab; Settle();
                Assert.Equal("All fine", t.Steps[3].Now);
                t.StarterRows[0].Selected = t.StarterRows[0].Choices.MinBy(c => c.Stars); Settle();
                Assert.Equal("1 to fix", t.Steps[3].Now);

                // Delegated to the staff: roles and halftime aren't yours either (the staff reset them).
                tac.Auto = true; t.Refresh(); Settle();
                Assert.False(t.CanStepAction);
                Assert.All(t.StepRows.SelectMany(r => r.Choices).Where(c => c.HasStars), c => Assert.False(c.Enabled));
                tac.Auto = false; t.Refresh(); Settle();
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
