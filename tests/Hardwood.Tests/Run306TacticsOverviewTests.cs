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
/// Run 306 (T1 of `claude/tactics-overhaul-design.md`; Danny: "the tactics page is still a terror to navigate … text
/// everywhere. streamline, simplier"): FM's Tactics Overview. Three fit bars, a rail of three boxes whose instructions are
/// short words with one Change › each, the diagram with positives and negatives, the squad; Change › swaps the squad for
/// that box's editor. These tests pin the words to the tactic, count the sentences on first sight, and press every box.
/// </summary>
[Collection("SharedUiState")]
public class Run306TacticsOverviewTests
{
    private readonly ITestOutputHelper _out;
    public Run306TacticsOverviewTests(ITestOutputHelper o) => _out = o;

    /// <summary>Visible text blocks on the Tactics page that read as a sentence (eight words or more).</summary>
    public static List<string> Sentences(Control root) => root.GetVisualDescendants().OfType<TextBlock>()
        .Where(b => b.IsEffectivelyVisible && b.FindAncestorOfType<TacticsView>() != null)
        .Select(b => b.Text ?? "").Where(t => t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 8).ToList();

    [AvaloniaFact]
    public void The_tactics_overview_is_short_words_with_one_change_button_per_box()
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
            Button Named(string name) => w.GetVisualDescendants().OfType<Button>().First(b => b.Name == name);
            Control Part(string name) => w.GetVisualDescendants().OfType<Control>().First(b => b.Name == name);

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
                vm.Navigate("Tactics"); ((TacticsViewModel)vm.CurrentPage!).SelectedTab = TacticsViewModel.RolesTab; Settle();   // TX1: run 306's page is the Roles & plans tab
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var tac = s.HumanTeam.Tactic;

                // First sight: the guide closed, the squad showing, the rail's words read from the tactic.
                Assert.False(t.GuideOpen);
                Assert.True(t.ShowSquad);
                Assert.Equal(Systems.Name(tac.System), t.OffenceName);
                Assert.Equal(Systems.Name(tac.Scheme), t.DefenceName);
                Assert.Equal(new[] { "Pace", "3PT", "Glass", "Stars" }, t.OffenceWords.Select(x => x.Label));
                Assert.Equal("Pressure", t.DefenceWords[0].Label);
                Assert.Equal(college, t.DefenceWords.Any(x => x.Label == "Press"));
                Assert.Contains(t.PlanWords, x => x.Label == "Next");
                Assert.All(t.OffenceWords.Concat(t.DefenceWords).Concat(t.PlanWords), x => Assert.False(string.IsNullOrWhiteSpace(x.Tip)));
                Assert.All(t.OffenceWords.Concat(t.DefenceWords).Concat(t.PlanWords), x => Assert.True(x.Value.Split(' ').Length <= 5, x.Value));
                Assert.InRange(t.OffenceFit, 0, 100); Assert.InRange(t.DefenceFit, 0, 100); Assert.InRange(t.RolesFit, 1, 100);
                Assert.True(t.Notes.Count(n => n.Good) <= 3 && t.Notes.Count(n => !n.Good) <= 3);
                Assert.Equal(t.RoleRows.Count, s.HumanTeam.Roster.Count);
                var sentences = Sentences(w);
                foreach (var x in sentences) _out.WriteLine($"{label} sentence: {x}");
                _out.WriteLine($"{label}: {sentences.Count} sentences on first sight; notes {t.Notes.Count}; fits {t.OffenceFitText}/{t.DefenceFitText}/{t.RolesFitText}");
                Assert.True(sentences.Count <= 6, $"{label}: {sentences.Count} sentences on first sight");
                Assert.True(Part("Squad").IsEffectivelyVisible);
                Assert.True(Part("Rail").IsEffectivelyVisible);

                Check(w, $"{label} 1480", problems); Snap(w, $"run306-tactics-{label}-1480");
                w.Width = 1280; w.Height = 800; Settle();
                Check(w, $"{label} 1280", problems); Snap(w, $"run306-tactics-{label}-1280");
                w.ApplyScale(1.3); Settle();
                Check(w, $"{label} 1280 at 130%", problems); Snap(w, $"run306-tactics-{label}-1280-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

                // Offence › Change: the editor takes the squad's place; the rail follows the system and a slider.
                Named("ChangeOffence").Command!.Execute(null); Settle();
                Assert.True(t.EditingOffence);
                Assert.False(Part("Squad").IsEffectivelyVisible);
                Assert.True(Part("OffenceEditor").IsEffectivelyVisible);
                Check(w, $"{label} 1480 offence editor", problems); Snap(w, $"run306-tactics-{label}-offence");
                var motion = t.Systems.First(o => o.System == OffensiveSystem.Motion);
                t.SelectedSystem = motion; Settle();
                Assert.Equal(OffensiveSystem.Motion, tac.System);
                Assert.Equal("Motion", t.OffenceName);
                t.Pace = t.PaceNormal + 5; Settle();
                Assert.Equal("Fast", t.OffenceWords[0].Value);
                Assert.Equal(t.PaceTip, t.OffenceWords[0].Tip);
                t.ThreeEmphasis = 90; Settle();
                Assert.Equal("Let it fly", t.OffenceWords[1].Value);

                // Defence › Change: the same box swaps to the defence editor.
                Named("ChangeDefence").Command!.Execute(null); Settle();
                Assert.True(t.EditingDefence);
                Assert.False(Part("OffenceEditor").IsEffectivelyVisible);
                Assert.True(Part("DefenceEditor").IsEffectivelyVisible);
                Check(w, $"{label} 1480 defence editor", problems); Snap(w, $"run306-tactics-{label}-defence");
                t.Aggression = 90; Settle();
                Assert.Equal("Gamble", t.DefenceWords[0].Value);
                t.SelectedStopper = t.Stoppers[1]; Settle();
                Assert.Equal(t.Stoppers[1].Player!.LastName, t.DefenceWords.First(x => x.Label == "Stopper").Value);
                t.DoubleStar = true; Settle();
                Assert.Contains(t.DefenceWords, x => x.Label == "Double" && x.Value == "On");
                // The review: the Offence editor's reset leaves Pressure (the Defence editor's slider) alone.
                t.ResetOffenceSlidersCommand.Execute(null); Settle();
                Assert.Equal(90, tac.DefensiveAggression);
                Assert.Equal(t.PaceNormal, tac.Pace);
                Assert.Equal("Gamble", t.DefenceWords[0].Value);
                Assert.Equal($"{tac.Pace:0}", t.PaceValue);

                // Game plan › Change, then Done brings the squad back.
                Named("ChangePlan").Command!.Execute(null); Settle();
                Assert.True(t.EditingPlan);
                Assert.True(Part("PlanEditor").IsEffectivelyVisible);
                Check(w, $"{label} 1480 plan editor", problems); Snap(w, $"run306-tactics-{label}-plan");
                t.AssistantPlans = !tac.AssistantPlans; Settle();
                Assert.Equal(tac.AssistantPlans ? "Assistant" : "You", t.PlanWords.First(x => x.Label == "Plans").Value);
                Named("DoneButton").Command!.Execute(null); Settle();
                Assert.True(t.ShowSquad);
                Assert.True(Part("Squad").IsEffectivelyVisible);
                // A second press on the same box's Change › closes it too.
                Named("ChangeOffence").Command!.Execute(null); Settle();
                Named("ChangeOffence").Command!.Execute(null); Settle();
                Assert.True(t.ShowSquad);

                // A role picked in the squad table writes the tactic, and the row's stars and the roles bar follow.
                var row = t.RoleRows[0];   // the best player: in the rotation the sim plays
                double before = t.RolesFit;
                var worst = row.Choices.OrderBy(c => c.Stars).First();
                row.Selected = worst; Settle();
                Assert.Equal(worst.Role, tac.RoleOf(row.Player));
                Assert.Equal(TacticsViewModel.StarText(worst.Stars), row.FitStars);
                Assert.Contains(worst.Name, row.Tip);
                Assert.True(t.RolesFit <= before + 1e-9, $"{before} -> {t.RolesFit}");

                // The guide still opens on "How it works".
                Named("GuideButton").Command!.Execute(null); Settle();
                Assert.True(t.GuideOpen);
                t.GuideOpen = false; Settle();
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
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
