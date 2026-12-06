using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 355 (queue item 8, part 1): the live game as drawn in Danny's match-night mock-up: one right panel, the court
/// filling the rest, the momentum strip. Carries over K23 (run 158: nothing covers the floor) and H289 (run 270: the game's
/// controls are in reach whatever is open, at 1280/130% too).</summary>
[Collection(SharedUiState.Name)]
public class Run355LiveCourtTests
{
    private readonly ITestOutputHelper _out;
    public Run355LiveCourtTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_bonus_says_who_shoots()
    {
        Assert.Equal("", LiveGameViewModel.BonusWords("", ""));
        Assert.Equal("YOU'RE IN THE BONUS", LiveGameViewModel.BonusWords("BONUS", ""));
        Assert.Equal("THEY'RE IN THE DOUBLE BONUS", LiveGameViewModel.BonusWords("", "DBL BONUS"));
        Assert.Equal("BOTH IN THE BONUS", LiveGameViewModel.BonusWords("BONUS", "BONUS"));
        Assert.Equal("YOU: DOUBLE BONUS · THEM: BONUS", LiveGameViewModel.BonusWords("DBL BONUS", "BONUS"));
        Assert.Equal(3, LiveGameViewModel.PeriodOf("Q3", 4));
        Assert.Equal(5, LiveGameViewModel.PeriodOf("OT1", 4));
        Assert.Equal(4, LiveGameViewModel.PeriodOf("OT2", 2));
    }

    [AvaloniaFact]
    public void The_court_fits_inside_the_room_its_reserve_leaves()
    {
        foreach (var size in new[] { new Size(1160, 720), new Size(665, 400), new Size(700, 500) })
        {
            var r = LiveGameView.Stands;
            var (s, o) = MatchCourt.Fit(size, r);
            var room = new Rect(r.Left, r.Top, size.Width - r.Left - r.Right, size.Height - r.Top - r.Bottom);
            Assert.True(room.Inflate(0.5).Contains(MatchCourt.Extent(s, o)));
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_panel_a_big_court_and_the_controls_always_in_reach(bool college)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        string label = college ? "college" : "pro";
        MainWindow? window = null;
        try
        {
            int id = 5;
            if (college)
            {
                var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
                id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
            }
            var s = GameSession.NewGame(2026, id, null);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { if (dir == null) return; Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run355-{label}-{name}.png")); }
            var us = s.HumanTeam;
            var them = college ? s.World.College!.Programs.First(p => p.FullName.StartsWith("Mississippi Valley")) : s.League.Teams.First(t => t.Abbreviation == "GSW");
            var game = new GameSimulator().StartLive(us, them, college ? Rules.College : s.League.Rules, 355, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page; Settle();
            var view = w.GetVisualDescendants().OfType<LiveGameView>().First(v => v.IsEffectivelyVisible);
            var court = view.GetVisualDescendants().OfType<MatchCourt>().Single();
            var strip = view.FindControl<Border>("CommentaryBar")!;

            // Play into the third quarter (second half); the court never changes size, and no two names overlap.
            int builds = court.StaticBuilds, named = 0, frames = 0;
            page.SpeedIndex = 3;
            var sizes = new HashSet<Size>();
            while (game.Period <= (college ? 1 : 2) || game.Clock > 430)
            {
                page.Play(1.0 / 30);
                if (++frames % 60 != 0) continue;
                Settle(); w.CaptureRenderedFrame()?.Dispose();
                sizes.Add(court.Bounds.Size);
                var n = court.NamesDrawn;
                named += n.Count;
                for (int i = 0; i < n.Count; i++) for (int j = 0; j < i; j++) Assert.False(n[i].Box.Intersects(n[j].Box), $"{n[i].Who.LastName} over {n[j].Who.LastName}");
                var text = view.FindControl<TextBlock>("CommentaryText")!;
                Assert.True(text.Bounds.Height <= strip.Bounds.Height, $"the strip holds \"{text.Text}\" ({text.Bounds.Height:0} px)");
            }
            Assert.Single(sizes);
            _out.WriteLine($"{label}: {frames} frames, {named / (frames / 60.0):0.0} names a frame, static builds {builds} → {court.StaticBuilds}");
            Assert.True(named / (frames / 60.0) >= 6, "most players are named");
            Assert.Null(MatchCourt.LastRenderError);

            Rect Of(Control c) => c.TransformToVisual(w) is { } m ? new Rect(c.Bounds.Size).TransformToAABB(m) : default;
            void Check(string tag, double least)
            {
                var (sc, o) = MatchCourt.Fit(court.Bounds.Size, court.Reserve);
                var floor = MatchCourt.Extent(sc, o).TransformToAABB(court.TransformToVisual(w)!.Value);
                double share = floor.Width * floor.Height / (w.Bounds.Width * w.Bounds.Height);
                _out.WriteLine($"{label} {tag}: the floor is {floor.Width:0} x {floor.Height:0}, {share:P0} of the window ({sc:0.0} px a foot)");
                Assert.True(share >= least, $"{tag}: {share:P0}");
                foreach (var name in new[] { "ScoreBar", "CommentaryBar", "BenchPanel" })
                    Assert.False(Of(view.FindControl<Control>(name)!).Intersects(floor.Deflate(1)), $"{tag}: {name} covers the floor");
                foreach (var tab in new[] { "calls", "subs", "stats", "plays" })
                {
                    page.Open(tab); Settle();
                    foreach (var name in new[] { "PlayButton", "SimButton", "BreaksBox", "SoundButton", "CallsTab", "SubsTab", "StatsTab", "PlaysTab" })
                    {
                        var c = view.FindControl<Control>(name)!;
                        Assert.True(c.IsEffectivelyVisible && new Rect(w.Bounds.Size).Inflate(0.5).Contains(Of(c)), $"{tag} {tab}: {name} at {Of(c)}");
                    }
                    { var bad = LayoutCheck.Scan(w).Select(x => $"{tag} {tab}: {x}").ToList(); Shot($"{tag}-{tab}"); Assert.True(bad.Count == 0, string.Join("\n", bad)); }
                }
                foreach (var sheet in new[] { "box", "shots", "flow" })
                {
                    page.Open(sheet); Settle();
                    Assert.True(view.FindControl<Control>("PlayButton")!.IsEffectivelyVisible && page.SheetOpen);
                    { var bad = LayoutCheck.Scan(w).Select(x => $"{tag} {sheet}: {x}").ToList(); Shot($"{tag}-{sheet}"); Assert.True(bad.Count == 0, string.Join("\n", bad)); }
                    page.Open(sheet); Assert.False(page.SheetOpen);
                }
            }
            Check("1480", 0.40);
            w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle(); Settle();
            Check("130pct", 0.28);
            // The assistant opened by hand (it folds for a live game): a small court, but nothing cut.
            vm.Guide.On = true; vm.Guide.ExpandCommand.Execute(null); Settle(); Settle();
            Assert.True(vm.Guide.Expanded);
            Check("130pct-assistant", 0.08);
            w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle(); Settle();
            Check("1480-assistant", 0.25);
            vm.Guide.CollapseCommand.Execute(null);
            w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle();

            // Sub in: the man goes in for the most tired of the five at the next dead ball; a second one takes the next.
            page.Open("subs"); Settle();
            var floorNow = (game.Result.Home.Team == us ? game.HomeOnCourt : game.AwayOnCourt).ToList();
            var tired = page.MostTired()!;
            Assert.Equal(floorNow.Min(game.EnergyOf), game.EnergyOf(tired));
            var bench = page.BenchRows.Where(b => b.Enabled).Take(2).ToList();
            bench[0].Pick.Execute(null);
            Assert.True(game.LineupPending(us));
            Assert.NotEqual(tired, page.MostTired());
            Assert.Equal("Going in", page.BenchRows.Single(b => b.Player == bench[0].Player).Action);
            page.BenchRows.Single(b => b.Player == bench[1].Player).Pick.Execute(null);
            for (int i = 0; i < 40 && game.LineupPending(us); i++) page.StepOne();
            Assert.False(game.LineupPending(us));

            // Two pickers changed by hand stay changed when a third man is sent in.
            page.Open("subs");
            if (page.Running) page.PlayPause();
            var spare = page.BenchRows.Where(b => b.Enabled).Select(b => b.Player).Take(3).ToList();
            page.Lineup[0].Selected = spare[0]; page.Lineup[1].Selected = spare[1];
            page.SubIn(spare[2]);
            Assert.All(spare, p => Assert.Contains(page.Lineup, l => l.Selected == p));

            // Review (High): a name opens the card and pauses the game; the full profile waits, so the game is never lost.
            page.PlayPause(); Assert.True(page.Running);
            vm.ShowPlayerCard(spare[0]); Settle();
            Assert.False(page.Running);
            Assert.False(vm.PlayerCard!.CanOpenFull);
            vm.PlayerCard.OpenFullCommand.Execute(null); vm.ShowPlayer(spare[0]); vm.ShowTeam(them); Settle();
            Assert.Same(page, vm.CurrentPage);
            vm.ClosePlayerCard(); Settle();

            // The momentum minutes add up to the score when they cover the whole game so far.
            var early = new GameSimulator().StartLive(us, them, college ? Rules.College : s.League.Rules, 7, s.Today);
            while (early.Result.Elapsed < 700) early.Step();
            Assert.Equal(early.HomeScore - early.AwayScore, LiveGameViewModel.MinuteSwings(early.Result, home: true).Sum());

            // The Plays tab: baskets carry the side and the score; the last one is the scoreboard's.
            page.Open("plays");
            Assert.Contains(page.PlayRows, x => x.Score.Length > 0);

            // At the final Continue is up and the calls are closed.
            page.SimToEnd(); Settle();
            Assert.True(view.FindControl<Button>("ContinueButton")!.IsEffectivelyVisible);
            Assert.False(view.FindControl<Button>("TimeoutButton")!.IsEffectivelyEnabled);
            page.Open("subs"); Settle();
            Assert.All(page.BenchRows, b => Assert.False(b.Enabled));
            w.ApplyScale(1.3); w.Width = 1280; w.Height = 800; Settle(); Settle();
            Assert.True(view.FindControl<Button>("ContinueButton")!.IsEffectivelyVisible && new Rect(w.Bounds.Size).Contains(Of(view.FindControl<Button>("ContinueButton")!)));
            Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString()));
            w.ApplyScale(1.0); w.Width = 1480; w.Height = 900; Settle(); Settle();
            Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString()));
            Shot("final");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
