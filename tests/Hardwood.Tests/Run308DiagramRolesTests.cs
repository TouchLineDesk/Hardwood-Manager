using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 308 (T2 of `claude/tactics-overhaul-design.md`; Danny's note D: "the tactics page is still a terror to navigate"):
/// FM's role chips on the pitch. Each starter's role sits under his name on the diagram in his fit's colour; a click on
/// him opens his role picker; the bench is a row of chips with the same picker. H352: the labels never run together.
/// </summary>
[Collection("SharedUiState")]
public class Run308DiagramRolesTests
{
    private readonly ITestOutputHelper _out;
    public Run308DiagramRolesTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Labels_are_placed_clear_of_each_other_and_of_the_dots()
    {
        // Two men a step apart (Champagnie and Wembanyama in hunt 54) and three in a cluster.
        var dots = new[] { new Point(100, 100), new Point(130, 102), new Point(160, 100), new Point(115, 140), new Point(300, 300) };
        var sizes = Enumerable.Repeat(new Size(70, 26), 5).ToArray();
        var at = PlayDiagram.PlaceLabels(dots, 9, sizes, new Rect(0, 0, 400, 400));
        for (int i = 0; i < 5; i++)
            for (int j = i + 1; j < 5; j++)
                Assert.False(at[i].Intersects(at[j]), $"{i} and {j}: {at[i]} {at[j]}");
        Assert.All(at, r => Assert.True(new Rect(0, 0, 400, 400).Contains(r), r.ToString()));
    }

    [AvaloniaFact]
    public void Roles_sit_on_the_diagram_and_a_click_changes_them()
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
                vm.AttachSession(s);
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();
                vm.Navigate("Tactics"); ((TacticsViewModel)vm.CurrentPage!).SelectedTab = TacticsViewModel.RolesTab; Settle();   // TX1: run 306's page is the Roles & plans tab
                var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var tac = s.HumanTeam.Tactic;
                var view = w.GetVisualDescendants().OfType<TacticsView>().Single(v => v.IsEffectivelyVisible);
                var d = view.GetVisualDescendants().OfType<PlayDiagram>().Single();
                d.Animate = false; d.Phase = 0; Settle();

                // Five starters, drawn PG to C, each with his role and his fit's colour.
                Assert.Equal(5, t.StarterRows.Count);
                Assert.Equal(5, t.DiagramChips.Count);
                for (int i = 0; i < 5; i++)
                {
                    var row = t.StarterRows[i];
                    Assert.Equal(row.Player.LastName, t.DiagramChips[i].Name);
                    Assert.Equal(TacticsViewModel.RoleShort(tac.RoleOf(row.Player)), t.DiagramChips[i].Role);
                    Assert.Equal(row.FitColor, t.DiagramChips[i].Ink);
                    var dot = d.DotOf(i);
                    Assert.Equal(i, d.HitPlayer(dot));
                    Assert.True(d.LabelOf(i).Width > 0);
                }
                Assert.Equal(-1, d.HitPlayer(new Point(1, 1)));
                Assert.InRange(t.BenchRows.Count, 1, TacticsViewModel.BenchShown);
                Assert.DoesNotContain(t.BenchRows, r => t.StarterRows.Contains(r));
                Assert.True(w.GetVisualDescendants().OfType<Control>().First(c => c.Name == "Bench").IsEffectivelyVisible);

                // H352: over every system's whole play, how often two starters' labels touch: before (name under the dot,
                // as v0.294.0 drew it) and now.
                int frames = 0, before = 0, now = 0, flips = 0, onDot = 0;
                var lastSide = new Rect[5];
                foreach (var sys in Enum.GetValues<OffensiveSystem>())
                {
                    d.System = sys;
                    int beats = Hardwood.Core.Engine.PlayBook.For(sys).Count;
                    for (double ph = 0; ph < beats; ph += 0.1)
                    {
                        d.Phase = ph; Settle();
                        using (w.CaptureRenderedFrame()) { }
                        frames++;
                        var rects = Enumerable.Range(0, 5).Select(d.LabelOf).ToList();
                        var olds = Enumerable.Range(0, 5).Select(i => new Rect(d.DotOf(i).X - rects[i].Width / 2, d.DotOf(i).Y + 9, rects[i].Width, 14)).ToList();
                        bool Touch(List<Rect> rs) { for (int a = 0; a < 5; a++) for (int b = a + 1; b < 5; b++) if (rs[a].Intersects(rs[b])) return true; return false; }
                        if (Touch(olds)) before++;
                        if (Touch(rects)) now++;
                        // The review: a label keeps its side from one frame to the next unless it must move; and none
                        // covers another man's dot.
                        for (int i = 0; i < 5; i++)
                        {
                            var rel = rects[i].Translate(-(Vector)d.DotOf(i));
                            if (lastSide[i].Width > 0 && Math.Sign(Math.Round(rel.Center.Y)) != Math.Sign(Math.Round(lastSide[i].Center.Y))) flips++;
                            lastSide[i] = rel;
                            for (int j = 0; j < 5; j++)
                                if (j != i && rects[i].Contains(d.DotOf(j))) onDot++;
                        }
                    }
                }
                _out.WriteLine($"{label}: label side changes {flips}, labels over another dot's centre {onDot}");
                Assert.True(flips <= frames / 10, $"{label}: {flips} side changes in {frames} frames");
                Assert.Equal(0, onDot);
                _out.WriteLine($"{label}: frames with labels touching: before {before}/{frames} ({100.0 * before / frames:0.0}%), now {now}/{frames} ({100.0 * now / frames:0.0}%)");
                Assert.True(now <= frames / 50, $"{label}: {now}/{frames} frames with touching labels");
                d.System = tac.System; d.Phase = 0; Settle();

                Check(w, $"{label} 1480", problems); Snap(w, $"run308-tactics-{label}-1480");
                w.Width = 1280; w.Height = 800; Settle();
                Check(w, $"{label} 1280", problems); Snap(w, $"run308-tactics-{label}-1280");
                w.ApplyScale(1.3); Settle();
                Check(w, $"{label} 1280 at 130%", problems); Snap(w, $"run308-tactics-{label}-1280-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

                // A click on starter 1 opens his role picker; a pick writes the tactic and the chip follows.
                var first = t.StarterRows[0];
                // The real click: a mouse press on his dot, where it is drawn.
                using (w.CaptureRenderedFrame()) { }   // the dots as drawn at this size
                var dot0 = d.TranslatePoint(d.DotOf(0), w)!.Value;
                Assert.Equal(0, d.HitPlayer(d.DotOf(0)));
                w.MouseDown(dot0, Avalonia.Input.MouseButton.Left); w.MouseUp(dot0, Avalonia.Input.MouseButton.Left); Settle();
                var fly = Assert.IsType<Flyout>(view.RoleFlyout);
                var list = ((StackPanel)fly.Content!).Children.OfType<ListBox>().Single();
                Assert.Equal(first.Choices.Count, list.ItemCount);
                Snap(w, $"run308-tactics-{label}-picker");
                var worst = first.Choices.Where(c => c.Role != first.Selected!.Role).OrderBy(c => c.Stars).First();
                list.SelectedItem = worst; Settle();
                Assert.Equal(worst.Role, tac.RoleOf(first.Player));
                Assert.Equal(TacticsViewModel.RoleShort(worst.Role), t.DiagramChips[0].Role);
                Assert.Equal(first.FitColor, t.DiagramChips[0].Ink);
                Assert.Same(first, t.StarterRows[0]);   // the same row: the squad table shows the same pick
                Assert.Same(worst, t.RoleRows.First(r => r.Player.Id == first.Player.Id).Selected);

                // A bench chip opens the same picker; a pick writes his role.
                var chip = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "BenchChip" && b.IsEffectivelyVisible);
                var benchRow = Assert.IsType<RoleRow>(chip.DataContext);
                var bf = Assert.IsType<Flyout>(chip.Flyout);
                bf.ShowAt(chip); Settle();
                var bl = Assert.IsType<ListBox>(bf.Content);
                var pick = benchRow.Choices.First(c => c.Role != benchRow.Selected!.Role);
                bl.SelectedItem = pick; Settle();
                Assert.False(bf.IsOpen);   // the review: closes on a pick, as the diagram's picker does
                Assert.Equal(pick.Role, tac.RoleOf(benchRow.Player));
                Assert.Equal(TacticsViewModel.RoleShort(pick.Role), benchRow.RoleShort);
                bf.Hide(); Settle();
                // The bench strip kept the same chips (nothing torn down under the open picker).
                Assert.Contains(benchRow, t.BenchRows);
                // Move the mouse off the diagram so its tooltip doesn't stay up for the next career's layout scan.
                w.MouseMove(new Point(1, 1)); ToolTip.SetIsOpen(d, false); Settle();
            }
            foreach (var e in sink.Errors) _out.WriteLine("binding: " + e);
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
