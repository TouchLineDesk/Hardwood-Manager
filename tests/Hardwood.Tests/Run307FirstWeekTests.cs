using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Guide;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 307 (T4 of `claude/tactics-overhaul-design.md`; Danny, note D: "the game feels like it has a large steep learning
/// curve"): the first hour. A new job opens with a FIRST WEEK strip on Home: tactics, rotation and practice week, each one
/// press to open its page or one press to hand it to the staff, and a "?" beside Home's strip, Rotation and Staff &amp;
/// Training instead of paragraphs. The design's target: a new career's first week set in ≤ 6 presses.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run307FirstWeekTests
{
    private readonly ITestOutputHelper _out;
    public Run307FirstWeekTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void A_new_careers_first_week_is_set_from_Home_in_three_presses()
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
            Control Part(string name) => w.GetVisualDescendants().OfType<Control>().First(b => b.Name == name);
            List<Button> CardButtons(string content) => Part("FirstWeekCards").GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible && (b.Content as string) == content).ToList();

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
                vm.Navigate("Home"); Settle();
                var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);

                // First sight: the strip, three cards to do, no sentence on screen in it (they're tooltips and the "?").
                Assert.True(home.ShowFirstWeek, label);
                Assert.True(Part("FirstWeekPanel").IsEffectivelyVisible, label);
                Assert.Equal(new[] { "Tactics", "Rotation", "Practice week" }, home.FirstWeekCards.Select(c => c.Title));
                Assert.All(home.FirstWeekCards, c => Assert.Equal("To do", c.State));
                Assert.Equal("0 of 3 set", home.FirstWeekCount);
                var sentences = Part("FirstWeekPanel").GetVisualDescendants().OfType<TextBlock>().Where(b => b.IsEffectivelyVisible)
                    .Select(b => b.Text ?? "").Where(t => t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 8).ToList();
                Assert.Empty(sentences);
                Assert.All(home.FirstWeekCards, c => Assert.True(c.Tip.Length > 40));
                var help = (HelpButton)Part("FirstWeekHelp");
                Assert.Equal(HomeViewModel.FirstWeekHelp.Length + 1, help.Build().Children.Count);

                foreach (var (wd, ht, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
                {
                    w.ApplyScale(scale); w.Width = wd; w.Height = ht; Settle();
                    foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} {wd} at {scale:P0} | {x}");
                    Snap(w, $"run307-home-{label}-{wd}-{(int)(scale * 100)}");
                }
                w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

                // Three presses, each the card's hand-off button where it is drawn.
                int presses = 0;
                foreach (var hand in new[] { "Assistant's set-up", "Keep automatic", "Staff runs it" })
                {
                    var b = Assert.Single(CardButtons(hand));
                    b.Command!.Execute(b.CommandParameter); presses++;
                    Settle();
                }
                Assert.Equal(3, presses);
                Assert.False(home.ShowFirstWeek, label);   // all three set: the strip goes
                Assert.Null(s.HumanTeam.DepthChart);
                Assert.True(s.Delegated.Training);
                var marks = FirstWeek.Marks(s, AppSettings.Current.GuideProgress);
                Assert.All(FirstWeek.Items(s, marks), i => Assert.True(i.Done, i.Title));
                Assert.Equal(new[] { "Assistant's", "Automatic", "Staff's" }, FirstWeek.Items(s, marks).Select(i => i.State));
                // The assistant's set-up is what the Tactics page's own button would pick.
                var t = s.HumanTeam.Tactic;
                var (sys, sch) = (t.System, t.Scheme);
                CoachAi.AssistantSetup(s.HumanTeam, college);
                Assert.Equal((sys, sch), (t.System, t.Scheme));
                _out.WriteLine($"{label}: first week set in {presses} presses from Home");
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

    [AvaloniaFact]
    public void Open_takes_you_to_the_page_and_looking_counts_as_reviewed()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var s = GameSession.NewGame(2026, 5, null);
            vm.AttachSession(s);
            vm.Navigate("Home"); Settle();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);

            home.FirstWeekCards[0].Open.Execute(null); Settle();
            Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            vm.Navigate("Home"); Settle();
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal("Reviewed", home.FirstWeekCards[0].State);

            home.FirstWeekCards[2].Open.Execute(null); Settle();
            var staff = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            Assert.Equal(StaffViewModel.TrainingTab, staff.Tab);
            Assert.True(((HelpButton)w.GetVisualDescendants().OfType<Control>().First(c => c.Name == "StaffHelp")).Build().Children.Count > 1);
            vm.Navigate("Home"); Settle();
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal("Reviewed", home.FirstWeekCards[2].State);
            Assert.Equal("2 of 3 set", home.FirstWeekCount);

            // Opening Staff & Training on its Overview isn't looking at the practice week.
            var fresh = GameSession.NewGame(31, 7, null);
            vm.AttachSession(fresh);
            vm.Navigate("Staff & Training"); Settle();
            Assert.False(FirstWeek.Items(fresh, FirstWeek.Marks(fresh, AppSettings.Current.GuideProgress))[2].Done);

            // Rotation: the "?" replaced the paragraph.
            home.FirstWeekCards[1].Open.Execute(null); Settle();
            Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.DoesNotContain(w.GetVisualDescendants().OfType<TextBlock>(), b => (b.Text ?? "").StartsWith("Starters by position, then minutes for everyone"));
            Assert.True(((HelpButton)w.GetVisualDescendants().OfType<Control>().First(c => c.Name == "RotationHelp")).Build().Children.Count > 1);

            // Hide: gone for this job.
            vm.AttachSession(s);
            vm.Navigate("Home"); Settle();
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.True(home.ShowFirstWeek);
            home.HideFirstWeekCommand.Execute(null); Settle();
            Assert.False(home.ShowFirstWeek);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    /// <summary>Run 307 review: "Keep automatic" survives a look at Rotation; no hand-off over something already set;
    /// tactics delegated on the Staff page are the staff's.</summary>
    [AvaloniaFact]
    public void Hand_offs_hold_and_never_replace_what_is_already_set()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var s = GameSession.NewGame(2026, 5, null);
            vm.AttachSession(s);
            vm.Navigate("Home"); Settle();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            var presets = s.HumanTeam.Tactic.Presets; var late = s.HumanTeam.Tactic.LateGamePreset;

            home.FirstWeekCards[1].Hand.Execute(null); Settle();
            Assert.Null(s.HumanTeam.DepthChart);
            home.FirstWeekCards[1].Open.Execute(null); Settle();
            var rot = Assert.IsType<RotationViewModel>(vm.CurrentPage);
            Assert.Null(s.HumanTeam.DepthChart);                 // looking doesn't fix the assistant's suggestion
            Assert.Equal(5, rot.Starters.Count(x => x.Selected != null));
            rot.Rows[0].Minutes = rot.Rows[0].Minutes - 1; Settle();
            Assert.NotNull(s.HumanTeam.DepthChart);              // your first change makes it yours
            vm.Navigate("Home"); Settle();
            home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Equal("Set", home.FirstWeekCards[1].State);
            Assert.False(home.FirstWeekCards[1].CanHand);        // no "Keep automatic" over your rotation

            s.HumanTeam.Training.Set(3, Hardwood.Core.Model.PracticeSession.Film);
            home.Refresh(); Settle();
            Assert.Equal("Your week", home.FirstWeekCards[2].State);
            Assert.False(home.FirstWeekCards[2].CanHand);       // no "Staff runs it" over your painted week
            Assert.True(home.FirstWeekCards[0].CanHand);
            s.HumanTeam.Tactic.Auto = true;                      // Staff page: tactics delegated
            var items = FirstWeek.Items(s, FirstWeek.Peek(s, AppSettings.Current.GuideProgress));
            Assert.Equal("Staff's", items[0].State);
            Assert.False(FirstWeek.Offers(items[0]));
            home.Refresh(); Settle();
            Assert.False(home.ShowFirstWeek);                    // all three set: the strip goes
            Assert.Same(presets, s.HumanTeam.Tactic.Presets); Assert.Equal(late, s.HumanTeam.Tactic.LateGamePreset);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    [Fact]
    public void The_strip_belongs_to_the_job_survives_a_reload_and_goes_after_three_games()
    {
        var progress = new GuideProgress();
        var path = Path.Combine(Path.GetTempPath(), $"hw-run307-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, 5, path);
            Assert.True(FirstWeek.Shows(s, progress));
            FirstWeek.Marks(s, progress).Add(FirstWeek.TacticsSeen);
            s.HumanTeam.DepthChart = new Hardwood.Core.Model.DepthChart();
            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(FirstWeek.Key(s), FirstWeek.Key(again));
            var items = FirstWeek.Items(again, FirstWeek.Marks(again, progress));
            Assert.Equal("Reviewed", items[0].State);
            Assert.Equal("Set", items[1].State);
            Assert.Equal("To do", items[2].State);

            // Painting one practice slot makes it your week.
            again.HumanTeam.Training.Set(0, Hardwood.Core.Model.PracticeSession.Film);
            Assert.Equal("Your week", FirstWeek.Items(again, FirstWeek.Marks(again, progress))[2].State);
            again.HumanTeam.Training.Week = null;

            for (int d = 0; d < 200 && FirstWeek.GamesCoached(again) < FirstWeek.GamesShown; d++) again.AdvanceDay();
            Assert.Equal(FirstWeek.GamesShown, FirstWeek.GamesCoached(again));
            Assert.False(FirstWeek.Shows(again, progress));
            // All three set and the first week over: the assistant panel's own tasks come back.
            again.Delegated.Training = true; FirstWeek.Marks(again, progress).Add(FirstWeek.TacticsAssistant);
            Assert.False(FirstWeek.Owns(again, progress));
        }
        finally
        {
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f);
        }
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
