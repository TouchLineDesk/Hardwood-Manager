using Avalonia.Headless;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 354 (K65, danny-match-night-and-flow-dec5 item 1): watching never costs you. A watched game plays the
/// assistant's halftime read as Continue does, unless the coach changed his system or scheme himself; a save made mid-game
/// keeps the coach's own plan; and the Pre-game page can say so.</summary>
[Collection(SharedUiState.Name)]
public class Run354WatchingNeutralTests
{
    private static int BenchClub(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);
        return probe.Teams.OrderBy(t => QuickSim.Strength(t)).ElementAt(14).Id;
    }

    private static (OffensiveSystem, DefensiveScheme) Plan(Team t) => (t.Tactic.System, t.Tactic.Scheme);
    private static bool AtHalf(GameSimulator.LiveGame g) => g.Log.Any(l => l.Contains($"End of period {g.Result.Periods / 2}:"));

    /// <summary>A career on its next match day with a plan the assistant will want to change at the half.</summary>
    private static (GameSession s, GameSimulator.LiveGame live, List<GameResult> played) ReadDue(ulong seed, string? path = null)
    {
        var s = GameSession.NewGame(seed, BenchClub(seed), path);
        s.HumanTeam.Tactic.Auto = false;
        for (int tries = 0; tries < 60; tries++)
        {
            while (!s.HumanPlaysToday) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay();
            if (live!.HalftimeRead(s.HumanTeam) is { } c && c != Plan(s.HumanTeam)) return (s, live, played);
            s.FinishLiveDay(live, played);
        }
        throw new Xunit.Sdk.XunitException("no game where the read changes the plan");
    }

    [Theory]
    [InlineData(2026UL)]
    [InlineData(77UL)]
    public void A_watched_game_left_alone_is_Continues_game_play_by_play(ulong seed)
    {
        var id = BenchClub(seed);
        var quick = GameSession.NewGame(seed, id, savePath: null);
        var watched = GameSession.NewGame(seed, id, savePath: null);
        foreach (var s in new[] { quick, watched }) s.HumanTeam.Tactic.Auto = false;
        var own = Plan(quick.HumanTeam);
        int games = 0, reads = 0;
        for (int d = 0; d < 40; d++)
        {
            if (!watched.HumanPlaysToday) { quick.AdvanceDay(); watched.AdvanceDay(); continue; }
            var mine = quick.AdvanceDay().FirstOrDefault(r => r.Home.Team == quick.HumanTeam || r.Away.Team == quick.HumanTeam);
            var (live, played) = watched.BeginLiveDay();
            while (live!.Step()) { }
            if (live.ReadInForce(watched.HumanTeam) != null) reads++;
            watched.FinishLiveDay(live, played);
            Assert.Equal(own, Plan(watched.HumanTeam));
            if (mine == null) continue;
            Assert.Equal(mine.PlayLog, live.Result.PlayLog);
            games++;
        }
        Assert.True(games >= 8 && reads >= 1, $"{games} games, {reads} reads");
    }

    [Fact]
    public void A_plan_you_changed_yourself_stands_and_an_undone_read_stays_off()
    {
        var (s, live, played) = ReadDue(2026);
        var t = s.HumanTeam.Tactic;
        live.Step();
        // The coach goes to something else in the first half (not the counter).
        var counter = live.HalftimeRead(s.HumanTeam)!.Value;
        t.System = Enum.GetValues<OffensiveSystem>().First(x => x != t.System && x != counter.system);
        var his = Plan(s.HumanTeam);
        while (live.Step()) { }
        Assert.Null(live.ReadInForce(s.HumanTeam));
        Assert.Equal(his, Plan(s.HumanTeam));
        Assert.DoesNotContain(live.Log, l => l.Contains("Halftime adjustment"));
        s.FinishLiveDay(live, played);

        // Review: a change on the live screen before the tip is his call too.
        (s, live, played) = ReadDue(31);
        counter = live.HalftimeRead(s.HumanTeam)!.Value;
        s.HumanTeam.Tactic.System = Enum.GetValues<OffensiveSystem>().First(x => x != s.HumanTeam.Tactic.System && x != counter.system);
        his = Plan(s.HumanTeam);
        while (live.Step()) { }
        Assert.Null(live.ReadInForce(s.HumanTeam));
        Assert.Equal(his, Plan(s.HumanTeam));
        s.FinishLiveDay(live, played);

        (s, live, played) = ReadDue(77);
        var own = Plan(s.HumanTeam);
        Assert.False(live.TakeHalftimeRead(s.HumanTeam));   // not halftime yet
        while (!AtHalf(live) && live.Step()) { }
        Assert.True(live.TakeHalftimeRead(s.HumanTeam));
        Assert.Equal(live.ReadInForce(s.HumanTeam)!.Value.Read, Plan(s.HumanTeam));
        live.EndRead(s.HumanTeam);
        Assert.Equal(own, Plan(s.HumanTeam));
        live.Step();
        Assert.Null(live.ReadInForce(s.HumanTeam));
        Assert.Equal(own, Plan(s.HumanTeam));
        Assert.DoesNotContain(live.Log, l => l.Contains("Halftime adjustment"));
        s.FinishLiveDay(live, played);
    }

    [Fact]
    public void A_shout_keeps_the_read_and_counts_after_it()
    {
        var (s, live, played) = ReadDue(2026);
        var t = s.HumanTeam.Tactic;
        live.Step();
        t.Pace += 6;   // what the "Push the pace" shout moves
        while (!AtHalf(live) && live.Step()) { }
        live.Step();
        Assert.NotNull(live.ReadInForce(s.HumanTeam));
        Assert.Same(t, s.HumanTeam.Tactic);   // the read is in the club's own tactic, so a second-half change still plays
        s.FinishLiveDay(live, played);
    }

    [Fact]
    public void A_save_made_mid_game_keeps_your_own_plan_and_a_game_left_behind_gives_it_back()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run354-{Guid.NewGuid():N}.hwsave");
        try
        {
            var (s, live, _) = ReadDue(2026, path);
            var own = Plan(s.HumanTeam);
            while (live.ReadInForce(s.HumanTeam) == null && live.Step()) { }
            var read = Plan(s.HumanTeam);
            Assert.NotEqual(own, read);
            s.SaveNow();
            Assert.Equal(read, Plan(s.HumanTeam));   // the game on screen plays on with the read
            Assert.NotNull(live.ReadInForce(s.HumanTeam));
            Assert.Equal(own, Plan(GameSession.Load(path).HumanTeam));
            s.AdvanceDay();   // the watched game is abandoned
            Assert.Equal(own, Plan(s.HumanTeam));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*").Concat(Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")).Distinct()) File.Delete(f); }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task Every_way_through_the_live_screen_gives_Continues_games()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        var paths = new List<string>();
        MainWindow? window = null;
        (MainViewModel, MainWindow) Career()
        {
            var path = Path.Combine(Path.GetTempPath(), $"hw-run354-{Guid.NewGuid():N}.hwsave"); paths.Add(path);
            var vm = new MainViewModel();
            var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams[3];
            start.NewGame();
            vm.Session!.HumanTeam.Tactic.Auto = false;
            return (vm, w);
        }
        try
        {
            var (vm, w) = Career(); window = w;
            var s = vm.Session!;
            // Run 598: the start screen shares out a new coach's points, so the other career gets the same man (his ratings reach the games).
            var quick = GameSession.NewGame(2026, s.HumanTeam.Id, null, coach: new StartViewModel(new MainViewModel()).BuildCoach());
            Assert.Equal(s.Coach.Attributes, quick.Coach.Attributes);
            quick.HumanTeam.Tactic.Auto = false;
            void Settle() { for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Snap(string name) { if (dir != null) { Settle(); using var f = window!.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            var own = Plan(s.HumanTeam);
            bool card = false, noCard = false, simmed = false;
            // The same seeds for both: each game is played by the engine from one seed, on clubs in the same state.
            for (int game = 0; game < 60 && !(card && noCard && simmed); game++)
            {
                var opp = s.League.Teams.Where(t => t != s.HumanTeam).ElementAt(game % 31);
                var qopp = quick.League.Teams.First(t => t.Id == opp.Id);
                var q = new GameSimulator().Simulate(quick.HumanTeam, qopp, quick.League.Rules, (ulong)(354 + game), keepLog: true);
                var live = new GameSimulator().StartLive(s.HumanTeam, opp, s.League.Rules, (ulong)(354 + game));
                var page = new LiveGameViewModel(vm, live, new List<GameResult>());
                vm.CurrentPage = page;
                int way = game % 3;
                page.PauseAtBreaks = way == 0;
                if (way != 2)
                {
                    while (!AtHalf(live)) page.StepOne();
                    if (way == 0 && page.ReadApplied)
                    {
                        Assert.Equal("Halftime", page.BreakTitle);
                        Assert.Equal("Assistant's read: applied", page.ReadTitle);
                        Assert.False(page.CanApplyRead);
                        Assert.All(page.ReadWords, x => Assert.StartsWith("Your assistant switched", x.Tip));
                        Assert.Equal(s.HumanTeam.Tactic.System, page.OffenseChoice!.System);
                        if (page.DeskUp) page.ToCardCommand.Execute(null);
                        if (!card) Snap("run354-halftime-applied.png");
                        card = true;
                    }
                    // Nothing has switched while the first half is still the one on screen.
                    if (way == 1) Assert.Equal(own, Plan(s.HumanTeam));
                    while (!page.Complete) page.StepOne();
                    if (way == 1 && live.Log.Any(l => l.Contains("Halftime adjustment"))) noCard = true;
                }
                else { page.SimToEnd(); simmed |= live.Log.Any(l => l.Contains("Halftime adjustment")); }
                Assert.Equal(q.PlayLog, live.Result.PlayLog);
                Assert.Equal(own, Plan(s.HumanTeam));
                Assert.False(page.ReadApplied);
                page.ReleaseAudio();
            }
            Assert.True(card && noCard && simmed, $"card {card}, no card {noCard}, simmed {simmed}");

            // The Pre-game page says it.
            while (!s.HumanPlaysToday) s.AdvanceDay();
            vm.AfterTick(); vm.LiveGames = true;
            var pre = new PreGameViewModel(vm); pre.Refresh();
            vm.CurrentPage = pre; Settle();
            var line = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.TextBlock>().Single(x => x.Name == "NeverCosts");
            Assert.True(line.IsEffectivelyVisible);
            Assert.Equal("Watching never costs you", line.Text);
            Snap("run354-pregame.png");
            await Task.CompletedTask;
        }
        finally
        {
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            foreach (var p in paths) if (File.Exists(p)) File.Delete(p);
        }
    }
}
