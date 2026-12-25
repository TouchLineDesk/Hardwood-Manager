using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 542 (Danny's note `danny-match-screen-dec24`, slice 1): the match screen's frame: panels that fold, four views,
/// the marks you choose on the court and a shot clock.</summary>
[Collection(SharedUiState.Name)]
public class Run542MatchFrameTests
{
    private readonly ITestOutputHelper _out;
    public Run542MatchFrameTests(ITestOutputHelper output) => _out = output;

    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    /// <summary>A Boston game against Dallas on the real page, with settings of its own.</summary>
    private void WithGame(Action<MainWindow, LiveGameViewModel, GameSimulator.LiveGame, Action, Action<string>> body, int seed = 314)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        MainWindow? window = null;
        try
        {
            var s = GameSession.NewGame(2026, 5, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);
            var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == (us.Abbreviation == "DAL" ? "BOS" : "DAL"));
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, (ulong)seed, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run542-{name}.png"));
            }
            Settle();
            body(w, page, game, Settle, Shot);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    [Theory]
    [InlineData(24, 14, 4)]
    [InlineData(30, 20, 2)]
    public void The_shot_clock_agrees_with_what_is_drawn(int full, int reset, int periods)
    {
        var rules = periods == 2 ? Rules.College : Rules.Nba;
        Assert.Equal(new ShotClockRules(full, reset), ShotClockRules.For(rules));
        int trips = 0, seconds = 0, zero = 0, boards = 0, off = 0, dark = 0;
        foreach (int seed in new[] { 3, 4, 5, 6, 7, 8, 24 })   // 24 in college: a foul with the clock dark, which used to light it
            MovementProbe.Play(seed, c0 =>
            {
                var c = PossessionChoreographer.Build(c0.Input with { ShotClock = ShotClockRules.For(rules) });
                trips++;
                double? last = null;
                for (double t = 0; t < c.Length; t += 0.1)
                {
                    var left = c.ShotClockAt(t);
                    if (left is not { } x) { last = null; off++; continue; }
                    Assert.InRange(x, 0, full);
                    Assert.True(x <= c.ClockAt(t) + 0.2, "it never shows more than the period has left");
                    if (last is { } was && x > was + 1e-6)   // it only goes up on a rebound, a foul, a make or a change of hands
                        Assert.Contains(c.Moments, m => m.T > t - 0.11 && m.T <= t + 1e-6);
                    if (x <= 0.001 && c.ClockAt(t) - c.ClockAt(t + 0.1) > 1e-6 && c.Sample(t).Holder >= 0) zero++;   // not with the shot in the air
                    last = x; seconds++;
                }
                foreach (var (t, e) in c.Moments)
                {
                    if (e.Kind == PlayKind.Shot && t > 0.01 && c.ClockAt(t) > full) Assert.True(c.ShotClockAt(t - 0.01) is >= 0, "a shot in time");
                    if (e.Kind == PlayKind.OffensiveRebound && c.ShotClockAt(t) is { } b)
                    {
                        boards++;
                        // Off the rim: the reset. After a block or an airball it may run on from where it was.
                        var shot = c.Moments.LastOrDefault(m => m.T <= t && m.E.Kind == PlayKind.Shot).E;
                        bool ranOn = shot is { Blocked: true } || shot != null && c.Airballs.Contains(shot);
                        if (!ranOn) Assert.Equal(reset, b, 6);
                        else Assert.True(Math.Abs(b - reset) < 1e-6 || Math.Abs(b - (c.ShotClockAt(t - 0.05) ?? -9)) < 0.1, $"{b}");
                    }
                    // Dark because the period had less left: a foul doesn't light it again.
                    if (e.Kind == PlayKind.Foul && t > 0.06 && c.ShotClockAt(t - 0.05) == null && !c.Moments.Any(m => m.T <= t && m.E.Kind == PlayKind.Shot)) { dark++; Assert.Null(c.ShotClockAt(t)); }
                    if (e.Kind is PlayKind.DefensiveRebound or PlayKind.Steal && c.ClockAt(t) > full) Assert.Equal(full, c.ShotClockAt(t));
                }
            }, rules: rules);
        _out.WriteLine($"{trips} trips, {seconds} readings, {off} off, {boards} second chances, {zero} readings at zero with the clock running, {dark} fouls with it off");
        Assert.True(boards > 40 && dark > 0);
        Assert.True(zero <= seconds / 1000);
    }

    [Fact]
    public void The_matchups_you_set_are_the_ones_drawn_and_nobody_moves_worse_for_it()
    {
        int swapped = 0, followed = 0, frames = 0; double far = 0, farBefore = 0;
        MovementProbe.Play(4, c0 =>
        {
            if (c0.Scheme is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone) return;
            var i = c0.Input;
            var (off, def) = c0.HomeOffense ? (c0.Players[..5], c0.Players[5..]) : (c0.Players[5..], c0.Players[..5]);
            // The two guards trade men.
            var pairs = Enumerable.Range(0, 5).ToDictionary(k => off[k], k => def[k switch { 0 => 1, 1 => 0, _ => k }]);
            var c = PossessionChoreographer.Build(c0.HomeOffense ? i with { AwayGuards = (_, _) => pairs } : i with { HomeGuards = (_, _) => pairs });
            Assert.Equal(new[] { 1, 0, 2, 3, 4 }, c.Guards[0].G);
            swapped++;
            for (double t = 0; t < c.Length; t += 0.25)
                foreach (var (x, sum) in new[] { (c, true), (c0, false) })
                {
                    if (x.GuardsAt(t) is not { } g) continue;
                    var f = x.Sample(Math.Min(t, x.Length)); int o = x.HomeOffense ? 0 : 5, d = 5 - o;
                    double gap = Enumerable.Range(0, 5).Average(k => f.Players[d + k].DistanceTo(f.Players[o + g[k]]));
                    if (sum) { far += gap; frames++; } else { farBefore += gap; followed++; }
                    Assert.All(f.Speeds, v => Assert.True(v < 40));
                }
            // A man the matchups leave out takes who is left; the rest keep theirs. A zone changes nothing.
            Assert.Equal(new[] { 1, 0, 2, 3, 4 }, PossessionChoreographer.PairUp(pairs.Take(3).ToDictionary(), c0.Players, c0.HomeOffense ? 0 : 5, c0.HomeOffense ? 5 : 0, DefensiveScheme.Man));
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, PossessionChoreographer.PairUp(pairs, c0.Players, c0.HomeOffense ? 0 : 5, c0.HomeOffense ? 5 : 0, DefensiveScheme.Zone23));
        });
        _out.WriteLine($"{swapped} trips; a defender is {far / frames:0.0} ft from his man, {farBefore / followed:0.0} by position");
        Assert.True(far / frames < farBefore / followed + 1.5);
    }

    [Fact]
    public void A_pass_is_shut_only_by_a_man_standing_in_it()
    {
        Spot a = new(30, 25), b = new(50, 25);
        Assert.True(MatchCourt.LaneIsOpen(a, b, Array.Empty<Spot>()));
        Assert.False(MatchCourt.LaneIsOpen(a, b, new[] { new Spot(40, 26) }));
        Assert.True(MatchCourt.LaneIsOpen(a, b, new[] { new Spot(40, 28) }));
        Assert.True(MatchCourt.LaneIsOpen(a, b, new[] { new Spot(31.5, 25) }));   // the man on the ball
        Assert.True(MatchCourt.LaneIsOpen(a, b, new[] { new Spot(51, 25) }));     // behind the receiver
    }

    [AvaloniaFact]
    public void The_panels_fold_the_court_grows_and_a_view_is_kept()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            var view = w.GetVisualDescendants().OfType<LiveGameView>().Single(v => v.IsEffectivelyVisible);
            T Get<T>(string n) where T : Control => view.FindControl<T>(n)!;
            var court = Get<MatchCourt>("Match");
            double Scale() { settle(); return MatchCourt.Fit(court.Bounds.Size, court.Reserve).Scale; }
            Rect Of(Control c) => c.TransformToVisual(w) is { } m ? new Rect(c.Bounds.Size).TransformToAABB(m) : default;
            void Clean(string tag) { settle(); var bad = LayoutCheck.Scan(w).Select(x => $"{tag}: {x}").ToList(); shot(tag); Assert.True(bad.Count == 0, string.Join("\n", bad)); }
            void Clear(string tag)   // nothing but the marks lies on the floor
            {
                var (s, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
                var floor = MatchCourt.Extent(s, o).TransformToAABB(court.TransformToVisual(w)!.Value).Deflate(1);
                foreach (var n in new[] { "ShoutRail", "BenchPanel", "ControlsDock", "CommentaryBar", "OpenRail", "OpenPanel", "OpenControls", "ScoreBar" })
                {
                    var c = Get<Control>(n); if (!c.IsEffectivelyVisible) continue;
                    Assert.False(Of(c).Intersects(floor), $"{tag}: {n} covers the floor");
                    Assert.True(new Rect(w.Bounds.Size).Inflate(1.5).Contains(Of(c)), $"{tag}: {n} is off the window at {Of(c)}");
                }
            }
            Assert.Equal(page.BoardUp, !Get<Control>("ControlsDock").IsEffectivelyVisible);   // the boards before the tip have their own
            page.SkipBoardsCommand.Execute(null);
            Assert.Equal("24", page.ShotClock);
            while (game.Result.Elapsed < 500) page.Play(0.1);
            // As a new player finds it: the panel and the controls open, the shouts a tab away.
            double usual = Scale();
            Assert.True(page.PanelShown && page.ControlsShown && page.RailFolded);
            Clean("start-1480"); Clear("start");
            page.SetView("court"); double full = Scale(); Clean("court-1480"); Clear("court");
            page.SetView("tv"); double tv = Scale(); Clean("tv-1480"); Clear("tv");
            page.SetView("coach"); double coach = Scale(); Clean("coach-1480"); Clear("coach");
            _out.WriteLine($"px a foot at 1480: start {usual:0.0}, full court {full:0.0}, broadcast {tv:0.0}, coach {coach:0.0}");
            Assert.True(full > usual * 1.05 && tv >= full && coach < usual);
            for (int i = 0; i < 2; i++) { court.InvalidateVisual(); w.CaptureRenderedFrame()?.Dispose(); }
            Assert.True(court.MatchupsDrawn == 5 || page.Script?.GuardsAt(page.ScriptTime) == null);

            // The tabs open what was folded, and so do the keys' tabs.
            page.SetView("tv"); settle();
            foreach (var (open, shown) in new[] { ("OpenRail", "ShoutRail"), ("OpenPanel", "BenchPanel"), ("OpenControls", "ControlsDock") })
            {
                Assert.True(Get<Button>(open).IsEffectivelyVisible);
                Get<Button>(open).Command!.Execute(Get<Button>(open).CommandParameter); settle();
                Assert.True(Get<Control>(shown).IsEffectivelyVisible && !Get<Button>(open).IsEffectivelyVisible, shown);
            }
            page.Fold("panel"); page.Open("box"); settle(); Assert.True(page.PanelFolded); page.Open("box");
            page.Open("matchups"); settle(); Assert.True(page.PanelShown && page.IsMatchups);
            Assert.Equal("open:matchups", LiveGameView.KeyAction(Avalonia.Input.Key.D));

            // The Filters list opens with its lines, and a tick there is the court's.
            var filters = Get<Button>("FiltersButton");
            filters.Flyout!.ShowAt(filters); settle();
            var list = (Control)((Flyout)filters.Flyout!).Content!;
            var boxes = list.GetVisualDescendants().OfType<CheckBox>().ToList();
            Assert.Equal(9, boxes.Count);   // run 545: the bench row
            Assert.All(page.Filters, f => Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == f.What && t.Bounds.Height > 0));
            boxes[0].IsChecked = false; Assert.False(page.Marks.HasFlag(CourtMarks.Names)); boxes[0].IsChecked = true; Assert.True(page.Marks.HasFlag(CourtMarks.Names));
            shot("filters-list"); filters.Flyout.Hide(); settle();

            // My view: saved with its filters, there again in the next game, and through the settings file.
            page.Filters.Single(f => f.Mark == CourtMarks.Shots).On = true;
            page.Filters.Single(f => f.Mark == CourtMarks.Trails).On = false;
            Assert.True(page.CanSaveView); page.SaveView(); Assert.True(page.IsMine && page.HasMine);
            page.SetView("court"); Assert.False(page.IsMine); Assert.False(page.Filters.Single(f => f.Mark == CourtMarks.Shots).On);
            page.SetView("mine");
            Assert.True(page.RailShown && page.PanelShown && page.Marks.HasFlag(CourtMarks.Shots) && !page.Marks.HasFlag(CourtMarks.Trails));
            var kept = AppSettings.Load();
            Assert.Equal(page.Layout, kept.MatchLayout); Assert.Equal(page.Layout, kept.MyMatchLayout);

            // Every tab, at every size, in the fullest view.
            foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
            {
                w.ApplyScale(scale); w.Width = width; w.Height = height; settle(); settle();
                foreach (var v in new[] { "court", "coach", "tv" })
                {
                    page.SetView(v); settle(); Clear($"{v} {width}/{scale}"); Clean($"{v}-{width}-{scale * 100:0}");
                    Assert.True(Get<Button>("PlayButton").IsEffectivelyVisible && Get<Button>("FiltersButton").IsEffectivelyVisible);
                }
                page.SetView("coach");
                foreach (var tab in new[] { "matchups", "theirs", "calls", "subs", "stats", "plays" }) { page.Open(tab); Clean($"tab-{tab}-{width}-{scale * 100:0}"); }
                if (page.Cramped)
                {
                    // One side panel at a time: opening the shouts puts the panel away, not out of the layout.
                    page.Fold("shouts"); settle(); Assert.True(page.RailShown && page.PanelFolded && page.IsCoach); Clean($"rail-{width}-{scale * 100:0}");
                    page.Fold("panel"); settle(); Assert.True(page.PanelShown && page.RailFolded);
                    page.Fold("panel"); settle(); Assert.True(page.PanelFolded && page.RailFolded, "folding one doesn't open the other");
                    page.Fold("shouts"); page.Fold("shouts"); settle(); Assert.True(page.PanelFolded && page.RailFolded);
                }
            }
            // The longest row of buttons: a break card to go back to, a saved view and one to save.
            page.SetView("coach"); page.Fold("controls"); page.ShowBreakCard(false); page.HideBreakCommand.Execute(null);
            Assert.True(page.CanReopenBreak && page.HasMine && page.CanSaveView);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280.0, 1.0), (1280.0, 1.3), (1200.0, 1.3), (1100.0, 1.2) }) { w.ApplyScale(scale); w.Width = width; settle(); settle(); Clean($"buttons-{width}-{scale * 100:0}"); }
            // V goes round, even with a My view that is one of the others.
            AppSettings.Current.MyMatchLayout = LiveGameViewModel.BroadcastView; page.SetView("tv"); page.NextView(); Assert.True(page.IsFullCourt);
            Assert.Null(MatchCourt.LastRenderError);
        });
    }

    [AvaloniaFact]
    public void The_filters_the_shouts_and_the_matchups_say_what_is_so()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            var us = page.Us;
            page.SkipBoardsCommand.Execute(null); page.SetView("coach"); page.Open("matchups"); settle();
            var court = w.GetVisualDescendants().OfType<MatchCourt>().Single(c => c.IsEffectivelyVisible);
            void Draw() { settle(); court.InvalidateVisual(); w.CaptureRenderedFrame()?.Dispose(); w.CaptureRenderedFrame()?.Dispose(); }
            int shots = 0, lanes = 0, checks = 0, agree = 0; Choreography? seen = null;
            while (game.Result.Elapsed < 1500)
            {
                page.Play(0.25);
                if (page.Script is not { } c || ReferenceEquals(c, seen)) continue;
                // The shots kept are the ones already played out, never one ahead of the picture.
                var done = game.Result.Plays.Where(e => e.Kind == PlayKind.Shot).ToList();
                int now = c.Moments.Count(m => m.E.Kind == PlayKind.Shot);
                Assert.Equal(done.Count - now, page.CourtShots.Count);
                Assert.Equal(done.Take(page.CourtShots.Count).Select(e => (e.Made, e.Home)), page.CourtShots.Select(x => (x.Made, x.Home)));
                seen = c; shots = page.CourtShots.Count;
                // The man "Feed the star" names is on the floor with us.
                Assert.Contains(c.Players.Take(5), p => page.ShoutRows.First(r => r.Info.Shout == Shout.FeedStar).Plus.Contains(p.LastName));
                // Theirs, opened now, has the points of the trips already drawn and the five in the picture.
                page.Open("theirs");
                int Points(Player p) => game.Result.Plays.Take(game.Result.Plays.Count - c.Input.Events.Count).Where(e => e.Actor == p && e.Made)
                    .Sum(e => e.Kind == PlayKind.FreeThrow ? 1 : e.Kind != PlayKind.Shot ? 0 : e.Zone.ToString().Contains("Three") ? 3 : 2);
                Assert.Equal(c.Players.Skip(5).OrderBy(p => p.Id), page.TheirFive.Select(r => r.Player).OrderBy(p => p.Id));
                foreach (var r in page.TheirFive) Assert.Equal(GameCalls.Pts(Points(r.Player)), r.Line);
                page.Open("box");
                Assert.Equal(page.CourtShots.Count(x => x.Home && x.Made), int.Parse(page.HomeBox[^1].Fg.Split('-')[0]));
                page.Open("box"); page.Open("matchups");
                // The panel's pairs are the ones drawn, when we defend.
                if (!c.HomeOffense && c.GuardsAt(0) is { } g)
                    for (int k = 0; k < 5; k++)
                    {
                        checks++;
                        if (page.MatchupRows.Single(r => r.Them == c.Players[5 + g[k]]).Us == c.Players[k]) agree++;
                    }
            }
            _out.WriteLine($"{agree} of {checks} pairs as drawn");
            Assert.Equal(checks, agree);
            Assert.True(shots > 40 && checks > 50);
            for (int i = 0; i < 400 && lanes == 0; i++) { page.Play(0.05); Draw(); lanes = court.LanesDrawn; }
            Assert.Equal(4, lanes);
            Assert.Equal(0, court.ShotsDrawn);
            page.Filters.Single(f => f.Mark == CourtMarks.Shots).On = true; Draw(); shot("filters-shots");
            Assert.Equal(page.CourtShots.Count, court.ShotsDrawn);
            foreach (var f in page.Filters) f.On = false;
            Draw();
            Assert.Equal((0, 0, 0, 0, 0), (court.ShotsDrawn, court.LanesDrawn, court.MatchupsDrawn, court.TrailsDrawn, court.NamesDrawn.Count));
            shot("filters-none");
            page.SetView("coach");

            // Each shout says what it gives and costs; a lever set on the Tactics tab takes its shout's place.
            Assert.All(page.ShoutRows, r => Assert.True(r.Plus.Length > 0 && r.Minus.Length > 0, r.Label));
            double pace = us.Tactic.Pace;
            var push = page.ShoutRows.First(r => r.Info.Shout == Shout.PushPace);
            push.Toggle.Execute(push.Key); Assert.True(push.IsOn); Assert.NotEqual(pace, us.Tactic.Pace); shot("shout-on");
            page.Open("calls"); page.PlanStep = TacticsViewModel.OffenceTab; settle();
            var paceRow = page.LiveRows.First(r => r.Ask.Contains("fast", StringComparison.OrdinalIgnoreCase) || r.Ask.Contains("pace", StringComparison.OrdinalIgnoreCase));
            paceRow.Choices.First(c => !c.On).Pick();
            Assert.False(push.IsOn); double set = us.Tactic.Pace;
            page.ShoutWaitOverForTest();
            push.Toggle.Execute(push.Key); push.Toggle.Execute(push.Key);
            Assert.Equal(set, us.Tactic.Pace);
            page.ClearShouts();
            Assert.Equal(pace, us.Tactic.Pace);

            // A man moved on the Matchups step moves on the court from the next possession.
            page.Open("matchups"); settle();
            var before = page.MatchupRows.ToDictionary(r => r.Them, r => r.Us);
            page.ChangeMatchupsCommand.Execute(null); settle();
            Assert.True(page.IsCalls && page.PlanMatchups);
            shot("change-matchups");
        });
    }

    /// <summary>Opt-in (HW_FRAME_TIMES=1): what a frame costs, for the run file.</summary>
    [AvaloniaFact]
    public void Frame_times()
    {
        if (Environment.GetEnvironmentVariable("HW_FRAME_TIMES") is not { Length: > 0 }) return;
        WithGame((w, page, game, settle, shot) =>
        {
            page.SkipBoardsCommand.Execute(null); settle();
            var court = w.GetVisualDescendants().OfType<MatchCourt>().Single(c => c.IsEffectivelyVisible);
            for (int i = 0; i < 100; i++) { page.Play(1 / 30.0); w.CaptureRenderedFrame()?.Dispose(); }
            court.FrameMs.Clear();
            var whole = new List<double>(); var sw = new System.Diagnostics.Stopwatch();
            long mem = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1500; i++) { sw.Restart(); page.Play(1 / 30.0); w.CaptureRenderedFrame()?.Dispose(); whole.Add(sw.Elapsed.TotalMilliseconds); }
            mem = GC.GetAllocatedBytesForCurrentThread() - mem;
            double Mid(List<double> x) => x.OrderBy(v => v).ElementAt(x.Count / 2);
            _out.WriteLine($"court {Mid(court.FrameMs):0.00} ms, whole {Mid(whole):0.00} ms, {mem / 1500.0 / 1024:0.0} KB a frame, court {court.Bounds.Size}");
            page.Open("subs"); shot("base-1480");
        });
    }
}
