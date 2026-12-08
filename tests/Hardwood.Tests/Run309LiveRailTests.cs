using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 309 (T5 of `claude/tactics-overhaul-design.md`; Danny's note D): the live game speaks the Tactics rail's words. The
/// live Tactics drawer is the rail's OFFENCE and DEFENCE boxes with the same words as the Tactics page; the shouts sit under
/// the same two headers and say what they moved in the rail's words; the halftime read is two box lines.
/// </summary>
[Collection("SharedUiState")]
public class Run309LiveRailTests
{
    private readonly ITestOutputHelper _out;
    public Run309LiveRailTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Rail_words_say_what_moved()
    {
        var t = new Tactic { Pace = 100, ThreePointEmphasis = 40, CrashGlass = 50, DefensiveAggression = 50, StarUsage = 50 };
        var a = TacticSnapshot.Of(t);
        var active = new List<ActiveShout>();
        Shouts.Toggle(t, active, Shout.PushPace);
        Shouts.Toggle(t, active, Shout.HuntThrees);
        Shouts.Toggle(t, active, Shout.DoubleStar);
        var b = TacticSnapshot.Of(t);
        Assert.Equal(new[] { "Pace Normal → Fast (100 → 106)", "3PT Balanced (40 → 60)", "Double Off → On" }, RailWords.Changes(a, b));
        Assert.Equal("Pace Fast", RailWords.Now(Shout.PushPace, b));
        Assert.Equal("3PT Let it fly", RailWords.Now(Shout.HuntThrees, TacticSnapshot.Of(new Tactic { ThreePointEmphasis = 70 })));
        Assert.Empty(RailWords.Changes(a, a));
        // Every shout belongs to the box whose word it moves.
        foreach (var s in Enum.GetValues<Shout>())
        {
            var label = RailWords.LabelOf(s);
            Assert.Equal(label is "Pressure" or "Double" ? false : true, RailWords.IsOffence(s));
            Assert.StartsWith(label + " ", Shouts.Info(s).Tip);
        }
    }

    [AvaloniaFact]
    public void The_live_game_shows_the_rails_words()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 5; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { if (dir == null) return; Directory.CreateDirectory(dir); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run309-{name}.png")); }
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
                var home = s.HumanTeam;
                home.Tactic.Auto = false;
                var away = college ? s.World.College!.Programs.First(p => p != home) : s.League.Teams.First(t => t != home);

                // The Tactics page's rail words, for the same tactic.
                vm.Navigate("Tactics"); Settle();
                var tp = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
                var pageOffence = tp.OffenceWords.Select(x => $"{x.Label} {x.Value}").ToList();
                var pageDefence = tp.DefenceWords.Select(x => $"{x.Label} {x.Value}").ToList();
                string pageSystem = tp.OffenceName, pageScheme = tp.DefenceName;

                var game = new GameSimulator().StartLive(home, away, college ? Rules.College : s.League.Rules, 309, s.Today);
                var page = new LiveGameViewModel(vm, game, new());
                vm.InLiveGame = true;
                vm.CurrentPage = page; Settle();

                // The drawer's two boxes say exactly what the Tactics page's rail says.
                page.Open("calls"); Settle();
                Assert.Equal(pageSystem, page.LiveOffenceName);
                Assert.Equal(pageScheme, page.LiveDefenceName);
                Assert.Equal(pageOffence, page.LiveOffenceWords.Select(x => $"{x.Label} {x.Value}").ToList());
                Assert.Equal(pageDefence, page.LiveDefenceWords.Select(x => $"{x.Label} {x.Value}").ToList());
                Assert.Equal(college, page.LiveDefenceWords.Any(x => x.Label == "Press"));
                var box = w.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "LiveOffenceBox");
                Assert.True(box.IsEffectivelyVisible, $"{label}: the OFFENCE box shows in the Tactics drawer");
                Assert.False(w.GetVisualDescendants().OfType<StackPanel>().Single(x => x.Name == "LiveOffenceEditor").IsEffectivelyVisible);
                Shot($"{label}-drawer");

                // The shouts sit under the two headers: seven offence, three defence; a shout moves the box's word.
                var off = w.GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "OffenceShouts");
                var def = w.GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "DefenceShouts");
                Assert.Equal(7, off.GetVisualDescendants().OfType<Button>().Count());
                Assert.Equal(3, def.GetVisualDescendants().OfType<Button>().Count());
                double normal = s.PaceNormalOf(home); home.Tactic.Pace = normal + 1; home.Tactic.DefensiveAggression = 50; home.Tactic.DoubleStar = false;
                page.ToggleShout(((int)Shout.PushPace).ToString());
                Assert.Contains($"Pace Normal → Fast ({normal + 1} → {normal + 7})", page.Status);
                page.ToggleShout(((int)Shout.DoubleStar).ToString());
                Settle();
                Assert.Contains("Double Off → On", page.Status);
                Assert.Equal("Pace Fast · Double On", page.ActiveShoutsLine);
                Assert.Contains(page.LiveOffenceWords, x => x.Label == "Pace" && x.Value == "Fast");
                Assert.Contains(page.LiveDefenceWords, x => x.Label == "Double" && x.Value == "On");
                Shot($"{label}-shouts");

                // › Change opens that box's controls; a slider there moves the box's word.
                page.EditLiveOffenceCommand.Execute(null); Settle();
                Assert.True(w.GetVisualDescendants().OfType<StackPanel>().Single(x => x.Name == "LiveOffenceEditor").IsEffectivelyVisible);
                page.ThreeEmphasis = 90; Settle();
                page.Pace = normal - 9; Settle();
                Assert.Equal("Pace Crawl · Double On", page.ActiveShoutsLine);   // run 309 review: the chip follows a slider
                Assert.Contains(page.LiveOffenceWords, x => x.Label == "3PT" && x.Value == "Let it fly");
                page.EditLiveDefenceCommand.Execute(null); Settle();
                Assert.False(page.LiveOffenceOpen);
                Assert.True(w.GetVisualDescendants().OfType<StackPanel>().Single(x => x.Name == "LiveDefenceEditor").IsEffectivelyVisible);
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} 1480 | {x}");
                Shot($"{label}-change");

                w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} 1280/130% | {x}");
                Shot($"{label}-130");
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

                page.ClearShouts();
                Assert.Equal("", page.ActiveShoutsLine);
                vm.InLiveGame = false;
            }
            foreach (var m in sink.Errors) problems.Add("binding | " + m);
            foreach (var p in problems) _out.WriteLine(p);
            Assert.Empty(problems);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
