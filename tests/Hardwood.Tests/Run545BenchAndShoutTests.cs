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

/// <summary>Run 545 (Danny's `danny-match-screen-dec24`, slice 2's rest and slice 3): the bench row, the assistant's line, and
/// shouts that come two at a time and wear off.</summary>
[Collection(SharedUiState.Name)]
public class Run545BenchAndShoutTests
{
    private readonly ITestOutputHelper _out;
    public Run545BenchAndShoutTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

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
            us.Tactic.LateGamePreset = null;
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, (ulong)seed, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run545-{name}.png"));
            }
            Settle(); page.SkipBoardsCommand.Execute(null); Settle();
            body(w, page, game, Settle, Shot);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }

    private static void NextTrip(LiveGameViewModel page) { var was = page.Script; while (page.Script == null || ReferenceEquals(page.Script, was)) page.Play(0.25); }
    private static ShoutRow Row(LiveGameViewModel page, Shout s) => page.ShoutRows.Single(r => r.Info.Shout == s);
    private static void Call(LiveGameViewModel page, Shout s) => page.ToggleShout(((int)s).ToString());

    [Fact]
    public void Two_shouts_at_a_time_forty_five_seconds_apart_for_three_minutes()
    {
        var t = new Tactic(); var plan = TacticSnapshot.Of(t);
        var on = new List<ActiveShout>();
        Assert.Equal(ShoutBlock.None, Shouts.Blocked(on, Shout.PushPace, null, 0));
        Shouts.Toggle(t, on, Shout.PushPace, now: 100);
        Assert.Equal(ShoutBlock.TooSoon, Shouts.Blocked(on, Shout.CrashGlass, 100, 144));
        Assert.Equal(ShoutBlock.None, Shouts.Blocked(on, Shout.PushPace, 100, 101));   // calling it off is always open
        Assert.Equal(ShoutBlock.None, Shouts.Blocked(on, Shout.CrashGlass, 100, 145));
        Shouts.Toggle(t, on, Shout.CrashGlass, now: 145);
        Assert.Equal(ShoutBlock.Full, Shouts.Blocked(on, Shout.Pressure, 145, 200));
        Assert.Equal(ShoutBlock.None, Shouts.Blocked(on, Shout.GetBack, 145, 200));    // it takes its opposite's place
        Assert.Empty(Shouts.WearOff(t, on, 279));
        Assert.Equal(Shout.PushPace, Assert.Single(Shouts.WearOff(t, on, 280)).Shout);
        Assert.Equal(plan.Pace, t.Pace); Assert.NotEqual(plan.Glass, t.CrashGlass);
        Assert.Single(Shouts.WearOff(t, on, 400));
        Assert.Equal(plan, TacticSnapshot.Of(t));
    }

    [AvaloniaFact]
    public void A_shout_wears_off_and_the_rail_says_when_the_next_can_come()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            page.SetView("coach"); settle();
            while (game.Result.Elapsed < 200) page.Play(0.25);
            NextTrip(page);
            var plan = TacticSnapshot.Of(page.Us.Tactic);
            double at = game.Result.Elapsed;
            Call(page, Shout.CrashGlass); settle();
            Assert.True(Row(page, Shout.CrashGlass).IsOn && page.SlotOne && !page.SlotTwo);
            Assert.Equal("3:00", Row(page, Shout.CrashGlass).Left);
            Assert.StartsWith("Next shout in 0:45", page.ShoutReady);
            Assert.False(Row(page, Shout.Pressure).Can);
            Call(page, Shout.Pressure);
            Assert.False(Row(page, Shout.Pressure).IsOn);
            Assert.Contains("0:45", page.Status);
            Assert.Contains(page.SinceRows, r => r.Name == "Crash the glass");
            shot("shouts-wait");
            while (!page.ShoutReady.StartsWith("Ready")) page.Play(0.25);
            Call(page, Shout.Pressure); settle();
            Assert.True(page.SlotTwo);
            while (page.ShoutReady.StartsWith("Next")) page.Play(0.25);
            Assert.StartsWith("Two on, the most", page.ShoutReady);
            Assert.False(Row(page, Shout.HuntThrees).Can);
            Assert.True(Row(page, Shout.GetBack).Can && Row(page, Shout.CrashGlass).Can);
            settle(); shot("shouts-two");
            Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString()));
            while (page.Us.Tactic.CrashGlass != plan.Glass) { double before = game.Result.Elapsed; page.Play(0.25); Assert.True(before < at + Shouts.Lasts + 30); }
            // It came off before the first trip to start three minutes after the last one without it, never sooner.
            Assert.True(game.Result.Elapsed >= at + Shouts.Lasts);
            Assert.Contains("Crash the glass has worn off:", page.Status);
            Assert.False(Row(page, Shout.CrashGlass).IsOn);
            for (int i = 0; i < 40; i++) { page.Play(0.25); Assert.DoesNotContain("get back", page.Commentary); }
            while (page.Us.Tactic.DefensiveAggression != plan.Aggression) page.Play(0.25);
            Assert.Equal(plan, TacticSnapshot.Of(page.Us.Tactic));
            // Simmed from here, one still on comes off too.
            Call(page, Shout.FeedStar); page.SimToEnd();
            Assert.Equal(plan, TacticSnapshot.Of(page.Us.Tactic));
        });
    }

    [AvaloniaFact]
    public void A_man_on_the_bench_row_goes_in_for_the_one_clicked_on_the_court()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            while (game.Result.Elapsed < 420) page.Play(0.25);
            NextTrip(page); settle();
            Assert.True(page.BenchChips.Count >= 4);
            Assert.True(page.HasMoreBench == page.BenchChips.Count + page.MoreBench > page.BenchChips.Count);
            Assert.DoesNotContain(page.BenchChips, c => game.HomeOnCourt.Concat(game.AwayOnCourt).Contains(c.Player) && page.Script!.Players.Contains(c.Player));
            while (!page.Script!.Players.Where(page.Us.Roster.Contains).All(p => game.HomeOnCourt.Contains(p) || game.AwayOnCourt.Contains(p))) NextTrip(page);
            var chip = page.BenchChips.First(c => c.Enabled); chip.Pick.Execute(null); settle();
            Assert.Equal(chip.Player, page.BenchMan);
            Assert.Contains("Click the man he replaces", page.BenchTip.Text);
            Assert.StartsWith("For ", page.BenchTip.Button);
            shot("bench-picked");
            var theirs = page.Script.Players.First(page.Them.Roster.Contains);
            page.PickOnCourt(theirs);
            Assert.False(game.LineupPending(page.Us)); Assert.Equal(chip.Player, page.BenchMan); Assert.False(page.QuickOpen);
            var ours = page.Script.Players.First(page.Us.Roster.Contains);
            page.PickOnCourt(ours); settle();
            Assert.True(game.LineupPending(page.Us)); Assert.Null(page.BenchMan); Assert.False(page.QuickOpen);
            Assert.Equal("WAITING", page.BenchTip.Who); Assert.Equal("Cancel sub", page.BenchTip.Button);
            Assert.Equal("Going in", page.BenchChips.Single(c => c.Player == chip.Player).Note);
            shot("bench-waiting");
            page.BenchTip.Go.Execute(null);
            Assert.False(game.LineupPending(page.Us));
            // Esc puts a picked man back; the button takes the best of the five.
            page.BenchChips.First(c => c.Enabled).Pick.Execute(null); page.CloseSheetCommand.Execute(null); Assert.Null(page.BenchMan);
            page.BenchChips.First(c => c.Enabled).Pick.Execute(null); page.BenchTip.Go.Execute(null);
            Assert.True(game.LineupPending(page.Us));
        });
    }

    /// <summary>The engine is a trip ahead: on the last trip the row looks as it did, and nothing says the game is won.</summary>
    [AvaloniaFact]
    public void The_row_never_gives_away_the_end_and_says_only_what_he_looked_at()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            Assert.Equal("", page.BenchTip.Text);   // before the tip he has looked at nothing
            NextTrip(page);
            page.CallTimeoutCommand.Execute(null); Assert.Equal(("WAITING", "Cancel timeout"), (page.BenchTip.Who, page.BenchTip.Button));
            page.BenchTip.Go.Execute(null); Assert.NotEqual("WAITING", page.BenchTip.Who);
            page.SetView("coach");
            page.Us.Tactic.CrashGlass = 100; page.ShoutWaitOverForTest();
            Assert.False(Row(page, Shout.CrashGlass).Can); Assert.True(Row(page, Shout.GetBack).Can);   // a shout that would do nothing isn't sold
            page.PlanStep = TacticsViewModel.OffenceTab; page.Open("calls");
            page.LiveRows.First(r => r.Choices.Any(c => c.Label == "Get back")).Choices.First(c => c.Label != "Get back" && !c.On).Pick();
            Assert.True(Row(page, Shout.CrashGlass).Can);   // a lever set by hand counts at once, clock or no clock
            page.Us.Tactic.CrashGlass = 50;
            // A changed plan gets its rest: he doesn't say nothing is better when he hasn't looked.
            page.OpenQuick("defence"); page.QuickRows.First(r => !r.On).Pick.Execute(null);
            Assert.Equal("Giving your last change time to work.", page.BenchTip.Text); NextTrip(page);
            if (!page.BenchTip.HasButton) Assert.DoesNotContain("defence is clearly", page.BenchTip.Text);
            while (!game.Complete) page.Play(0.25);
            Assert.False(page.Complete);
            Assert.Contains(page.BenchChips, c => c.Enabled);
            Assert.All(page.BenchChips, c => Assert.DoesNotContain("over", c.Tip));
            page.BenchChips.First(c => c.Enabled).Pick.Execute(null);
            Assert.Null(page.BenchMan);
            while (!page.Complete) page.Play(0.25);
            Assert.Equal("The game is over", page.ShoutReady);
        });
    }

    /// <summary>A layout saved before the row is still Full court, and shows it only when asked.</summary>
    [Fact]
    public void Full_court_goes_without_the_row_until_asked()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<MatchLayout>($"{{\"Shouts\":false,\"Panel\":false,\"Controls\":true,\"Marks\":{(int)CourtMarks.Usual}}}");
        Assert.Equal(LiveGameViewModel.FullCourtView, old);
        Assert.False(old!.BenchOn(false)); Assert.True(old.WithBench(true, false).BenchOn(false)); Assert.Equal(old, old.WithBench(true, false).WithBench(false, false));
        Assert.True(new MatchLayout().BenchOn(false)); Assert.False(new MatchLayout().BenchOn(true)); Assert.True(new MatchLayout().WithBench(true, true).BenchOn(true));
    }

    /// <summary>His line is the rating's own best Good, with its reason, and the button does what it says.</summary>
    [AvaloniaFact]
    public void The_assistants_line_offers_only_a_good_change_and_makes_it()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            page.Us.Tactic.System = OffensiveSystem.Isolation; page.Us.Tactic.Scheme = DefensiveScheme.Zone23;
            int offered = 0, quiet = 0, taken = 0;
            for (int trip = 0; trip < 110 && !page.Complete; trip++)
            {
                NextTrip(page); if (page.Script == null) break;
                var tip = page.BenchTip;
                if (tip.Who != "YOUR ASSISTANT") continue;
                if (!tip.HasButton) { quiet++; continue; }
                offered++;
                var plan = TacticSnapshot.Of(page.Us.Tactic); bool pending = game.LineupPending(page.Us);
                Assert.True(tip.Text.Length is > 30 and < 170, tip.Text);
                if (taken == 0) { settle(); shot("tip"); Assert.Empty(LayoutCheck.Scan(w).Select(x => x.ToString())); }
                _out.WriteLine($"{page.BarPeriod} {page.BarClock} {tip.Text} [{tip.Button}]");
                bool made = true;
                if (tip.Button == "Make the sub") { tip.Go.Execute(null); made = game.LineupPending(page.Us); Assert.True(made || page.Status.EndsWith("is already on his way in."), page.Status); }   // (run 565: his own rotation can beat you to it, and the page says so)
                else { tip.Go.Execute(null); Assert.NotEqual(plan, TacticSnapshot.Of(page.Us.Tactic)); }
                taken++;
                NextTrip(page);
                if (made && page.BenchTip.Who == "YOUR ASSISTANT" && tip.Button == "Make the sub") Assert.NotEqual("Make the sub", page.BenchTip.Button);
            }
            _out.WriteLine($"{offered} offered, {taken} taken, {quiet} quiet trips");
            Assert.True(offered > 0 && quiet > 0);
        });
    }

    /// <summary>The row at every size: nothing cut, the line keeps its room, and the Filters list folds it for a bigger court.</summary>
    [AvaloniaFact]
    public void The_row_fits_every_page_and_folds_away()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            while (game.Result.Elapsed < 300) page.Play(0.25);
            NextTrip(page);
            // The longest names there are.
            foreach (var p in page.Us.Roster.Where(p => !page.Script!.Players.Contains(p)).Take(2)) p.LastName = "Gilgeous-Alexander";
            var problems = new List<string>();
            foreach (var (width, height, scale) in new[] { (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
            {
                w.Width = width; w.Height = height; w.ApplyScale(scale); settle();
                foreach (var v in new[] { "start", "court", "coach" })
                {
                    if (v == "start") page.Layout = new MatchLayout(); else page.SetView(v);
                    var row = page.Filters.Single(f => f.Label == "Bench row");
                    Assert.Equal(v != "court" && scale == 1.0, row.On);   // Full court, and big text, keep the court
                    row.On = true;
                    settle(); NextTrip(page); settle();
                    var view = w.GetVisualDescendants().OfType<LiveGameView>().First(v => v.DataContext == page && v.IsEffectivelyVisible);
                    var court = view.FindControl<MatchCourt>("Match")!;
                    double With() => MatchCourt.Fit(court.Bounds.Size, court.Reserve).Scale;
                    double on = With();
                    // The longest he can say.
                    foreach (var words in new[] { "Defend with switching everything. Suits the five out there better, but works worse against what they run.",
                        "Gilgeous-Alexander for Alexander-Walker. He is a better fit for what you run, but a worse fit for the boards.", page.BenchTip.Text })
                    {
                        page.BenchTip = new BenchTip("YOUR ASSISTANT", words, words.StartsWith("Defend") ? "Do it" : "Make the sub", null); settle();
                        foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} {v}: {x}");
                        var line = view.FindControl<TextBlock>("TipText")!;
                        if (line.TextLayout.TextLines.Count > 2) problems.Add($"{width}/{scale} {v}: {line.TextLayout.TextLines.Count} lines of \"{words}\"");
                    }
                    shot($"{width}-{scale * 100:0}-{v}");
                    row.On = false; settle(); settle();
                    Assert.False(view.FindControl<Control>("BenchRow")!.IsEffectivelyVisible);
                    double off = With();
                    foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} {v}, folded: {x}");
                    row.On = true; settle();
                    _out.WriteLine($"{width}/{scale} {v}: {on:0.00} px a foot with the row, {off:0.00} without; {page.BenchChips.Count} men and +{page.MoreBench}");
                    Assert.True(page.BenchChips.Count >= 3);
                }
            }
            w.ApplyScale(1.0);
            foreach (var p in problems) _out.WriteLine(p);
            Assert.Empty(problems);
        });
    }
}
