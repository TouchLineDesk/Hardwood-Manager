using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 277 (Danny's Dec 1 note `-nonconference`): "need help in understanding the non conference schedule stuff. what do
/// the options mean, how do they work, what does it impact" and "ask for a december showcase game? what does that mean?".
/// The Board page's plan now says what each option is and what it changes in this program's own numbers (win chances, NET
/// places for a win and a loss, quadrants, the AD's target), what none of them change, and which to pick.
/// </summary>
public class Run277NonConferenceGuideTests
{
    private readonly ITestOutputHelper _out;
    public Run277NonConferenceGuideTests(ITestOutputHelper o) => _out = o;

    private static CollegeWorld World()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        return world.College!;
    }

    [Fact]
    public void The_guide_explains_every_option_in_the_programs_own_numbers_and_reads_nothing_into_the_world()
    {
        var c = World();
        int me = c.Programs.First(p => p.FullName.StartsWith("George Mason")).Id;
        c.ManagedProgramId = me;
        var elo = c.Season.Elo.ToDictionary(kv => kv.Key, kv => kv.Value);

        var g = c.ScheduleGuide(me)!;
        foreach (var o in g.Mixes.Append(g.Holiday).Append(g.Showcase)) _out.WriteLine($"{o.Title}\n  {o.What}\n  {o.Changes}");
        _out.WriteLine(g.Standing); _out.WriteLine(g.Unchanged); _out.WriteLine(g.Recommendation); _out.WriteLine(g.Why);

        Assert.Equal(3, g.Mixes.Count);
        Assert.Contains("NET", g.Standing);
        Assert.Contains("Quad 1", g.Standing);
        // Each option says what it changes, with numbers: a win chance, and NET places for the two power options.
        Assert.All(g.Mixes, o => Assert.Matches(@"about \d+%", o.Changes));
        Assert.Matches(@"[+]\d+ NET place", g.Mixes[1].Changes);
        Assert.Matches(@"[+]\d+ NET place", g.Mixes[2].Changes);
        Assert.Contains("one more win", g.Mixes[1].Changes);     // the AD's +1 (ScheduleTargetShift)
        Assert.Contains("allows one win", g.Mixes[2].Changes);   // the AD's -1
        Assert.Contains("Invitationals page", g.Showcase.What); // run 393: bid for on the Invitationals page
        Assert.Contains("allows one win for a season in a big event", g.Holiday.Changes);
        Assert.Contains("neutral floor", g.Showcase.What);
        Assert.Contains("only add wins to the AD's count", g.Showcase.Changes);
        Assert.Contains("no money changes hands", g.Mixes[1].What);
        Assert.Contains("boosters", g.Unchanged);
        Assert.Contains("don't tire", g.Unchanged);
        Assert.StartsWith("Recommended for George Mason", g.Recommendation);
        // Review fixes: the bracket can be one game; the series' return games bind next year's plan; money follows the record.
        Assert.Contains("one to three games", g.Holiday.What);
        Assert.Contains("whatever you pick then", g.Mixes[2].Changes);
        Assert.Contains("winning percentage", g.Unchanged);
        Assert.Contains("injury", g.Unchanged);

        // Read-only: no rating moved and no plan was made.
        Assert.Equal(elo, c.Season.Elo.ToDictionary(kv => kv.Key, kv => kv.Value));
        Assert.Null(c.PlanOf(me));
    }

    [Fact]
    public void The_pick_follows_the_programs_place_in_the_NET()
    {
        var c = World();
        var ranks = c.NetRanks();
        // A program from each band: in at-large range, on the bubble, a long shot.
        int top = ranks.First(kv => kv.Value == 5).Key;
        int bubble = ranks.First(kv => kv.Value == 60).Key;
        int low = ranks.First(kv => kv.Value == ranks.Count - 10).Key;

        var gt = c.ScheduleGuide(top)!; var gb = c.ScheduleGuide(bubble)!; var gl = c.ScheduleGuide(low)!;
        foreach (var x in new[] { gt, gb, gl }) _out.WriteLine(x.Recommendation + " " + x.Why);
        Assert.Equal(ScheduleMix.Tough, gt.RecommendedMix);
        Assert.Contains("at-large range", gt.Why);
        Assert.Contains("bubble", gb.Why);
        Assert.Contains("conference tournament", gl.Why);
        // Every pick shows its arithmetic against the AD's target; a long shot's pick is the one that adds the most wins.
        Assert.All(new[] { gt, gb, gl }, g => Assert.Contains("Against the AD's target, on average", g.Why));
        var gains = System.Text.RegularExpressions.Regex.Match(gl.Why, @"buy games ([+-][\d.]+) wins, home-and-homes ([+-][\d.]+), the draw 0");
        Assert.True(gains.Success, gl.Why);
        double buy = double.Parse(gains.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        double tough = double.Parse(gains.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        double bestGain = Math.Max(0, Math.Max(buy, tough));
        double picked = gl.RecommendedMix switch { ScheduleMix.BuyGames => buy, ScheduleMix.Tough => tough, _ => 0 };
        Assert.True(picked >= bestGain - 0.05, $"picked {gl.RecommendedMix} at {picked} with {bestGain} on offer");
        Assert.False(gl.RecommendShowcase);

        // The draw: the bigger name usually hosts, so a low-major gets mostly road games, and its line says so.
        var share = System.Text.RegularExpressions.Regex.Match(gl.Mixes[0].Changes, @"about (\d+)% of them at home");
        Assert.True(share.Success, gl.Mixes[0].Changes);
        Assert.True(int.Parse(share.Groups[1].Value) < 50, gl.Mixes[0].Changes);
        var topShare = System.Text.RegularExpressions.Regex.Match(gt.Mixes[0].Changes, @"about (\d+)% of them at home");
        Assert.True(int.Parse(topShare.Groups[1].Value) > 50, gt.Mixes[0].Changes);   // a 355th-ish program would lose the showcase almost every time

        // The numbers point the right way: a win over a power program is worth more than one over a low-major, and a loss to
        // a low-major costs more than one to a power program.
        static int Places(string s, int which) => int.Parse(System.Text.RegularExpressions.Regex.Matches(s, @"([+-]?\d+) NET place")[which].Groups[1].Value);
        int buyWin = Places(gb.Mixes[1].Changes, 0), buyLoss = Places(gb.Mixes[1].Changes, 1);
        int powWin = Places(gb.Mixes[2].Changes, 0), powLoss = Places(gb.Mixes[2].Changes, 1);
        Assert.True(powWin > buyWin, $"power win {powWin} vs buy win {buyWin}");
        Assert.True(buyLoss < powLoss, $"buy loss {buyLoss} vs power loss {powLoss}");
        Assert.True(gb.RecommendShowcase);
    }
}

[Collection(SharedUiState.Name)]
public class Run277NonConferencePageTests
{
    private readonly ITestOutputHelper _out;
    public Run277NonConferencePageTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_board_page_explains_the_plan_and_can_use_its_pick()
    {
        var oldSettings = Hardwood.Desktop.AppSettings.Current; var oldPath = Hardwood.Desktop.AppSettings.FilePath;
        Hardwood.Desktop.AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        Hardwood.Desktop.AppSettings.Use(new Hardwood.Desktop.AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = world.College!.Programs.First(p => p.FullName.StartsWith("Clemson")).Id;
            var s = GameSession.NewGame(2026, id, null);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;
            vm.Navigate("Board"); Settle();
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            Assert.True(board.HasPlan);
            _out.WriteLine(board.PlanRecommendation);
            Assert.StartsWith("Recommended for Clemson", board.PlanRecommendation);
            Assert.Equal(5, board.PlanGuideRows.Count);
            Assert.False(board.PlanGuideOpen);
            Assert.Contains(board.PlanGuideRows, r => r.Changes.Contains("NET place") && r.Title.Contains("showcase")); // run 393: the showcase is bid for on the Invitationals page
            Assert.Matches(@"about \d+%", board.PlanEffect);
            Assert.Contains("in the NET", board.PlanWhy);

            // The guide opens from its button, and its rows are drawn inside the window's width.
            var toggle = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PlanGuideToggle");
            toggle.Command!.Execute(null); Settle();
            Assert.True(board.PlanGuideOpen);
            Assert.Equal("Hide how these choices work", toggle.Content);
            var guide = w.GetVisualDescendants().OfType<StackPanel>().First(p => p.Name == "PlanGuide");
            Assert.True(guide.IsEffectivelyVisible);
            Assert.True(guide.Bounds.Width > 200);
            var right = guide.TranslatePoint(new Avalonia.Point(guide.Bounds.Width, 0), w)!.Value.X;
            Assert.True(right <= 1280, $"the guide's right edge at {right}");

            // "Use the recommendation" sets the plan to the pick, and it is saved with the program's books.
            board.UsePlanRecommendationCommand.Execute(null); Settle();
            var plan = s.HumanTeam.Money.Program.Schedule!;
            var g = s.World.College!.ScheduleGuide(id)!;
            Assert.Equal(g.RecommendedMix, plan.Mix);
            Assert.Equal(g.RecommendShowcase, plan.Showcase);
            Assert.Equal(g.Mixes[(int)g.RecommendedMix].Changes, board.PlanEffect);

            Assert.Empty(sink.Errors);
            var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                var plansPanel = w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "Plan");
                var sv = plansPanel.GetVisualAncestors().OfType<ScrollViewer>().First();
                var y = plansPanel.TranslatePoint(new Point(0, 0), (Visual)sv.Content!)!.Value.Y;
                sv.Offset = new Vector(0, y); Settle();
                using (w.CaptureRenderedFrame()) { }   // headless capture lags a scroll by a frame (run 158)
                Settle();
                using var frame = w.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, "run277-nonconference-guide.png"));
            }
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            Hardwood.Desktop.AppSettings.Use(oldSettings); Hardwood.Desktop.AppSettings.FilePath = oldPath;
        }
    }
}
