using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 549 (Danny's `danny-match-screen-dec24`, slice 4, part 2): in his timeout the coach picks the play and the shooter on a
/// whiteboard. The engine stops between the dead ball and the trip; stopping there changes nothing.</summary>
[Collection(SharedUiState.Name)]
public class Run549WhiteboardTests
{
    private readonly ITestOutputHelper _out;
    public Run549WhiteboardTests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static (GameSimulator.LiveGame Live, Team Us, Team Them) Game(ulong seed, Rules? rules = null)
    {
        var l = new WorldGenerator(new Rng(17)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        return (new GameSimulator().StartLive(l.Teams[1], l.Teams[2], rules ?? Rules.Nba, seed), l.Teams[1], l.Teams[2]);
    }
    private static string Print(GameResult r) => string.Join("|", r.Home.Lines.Concat(r.Away.Lines).Select(x => $"{x.Player.Id}:{x.Points},{x.FGA},{x.Assists},{x.OReb},{x.DReb},{x.Seconds:0.000}"))
        + $"|{r.Timeouts.Count}|{r.MediaTimeouts.Count}|{r.Plays.Count}|{r.Elapsed:0.000}";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_game_stopped_at_every_dead_ball_is_the_same_game(bool college)
    {
        var rules = college ? Rules.Nba with { Periods = 2, MinutesPerPeriod = 20, ShotClockSeconds = 30, TeamFoulBonusThreshold = 7, DoubleBonusFouls = 10 } : Rules.Nba;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            string Play(bool split)
            {
                var (live, us, _) = Game(seed, rules); int n = 0;
                do
                {
                    if (++n % 23 == 0) live.RequestTimeout(us);
                    if (split) { live.OpenTrip(); live.OpenTrip(); }
                } while (live.Step());
                Assert.Null(live.OpenBall);
                return Print(live.Result);
            }
            Assert.Equal(Play(false), Play(true));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_knows_when_only_a_three_will_do(bool college)
    {
        var rules = college ? Rules.Nba with { Periods = 2, MinutesPerPeriod = 20, ShotClockSeconds = 30, TeamFoulBonusThreshold = 7, DoubleBonusFouls = 10 } : Rules.Nba;
        int threes = 0, others = 0;
        for (ulong seed = 1; seed <= 250; seed++)
        {
            var (live, us, _) = Game(seed, rules);
            while (!live.Complete)
            {
                live.OpenTrip();
                if (live.OpenBall != true || live.Period < rules.Periods || live.Clock > 70 || live.BreakNext) { live.Step(); continue; }
                bool three = live.OpenNeedsThree;
                live.RequestPlay(us, CalledPlay.PostUp, live.HomeOnCourt[0]);
                live.Step();
                if (live.PlayPending(us) != null) { live.CancelPlay(us); continue; }   // fouled to stop the clock
                Assert.Equal(three ? PlayLoss.NeedThree : PlayLoss.None, live.PlayLost(us));
                if (three) threes++; else others++;
            }
        }
        _out.WriteLine($"{threes} trips that needed a three, {others} that didn't");
        Assert.True(threes > 5 && others > 50);
    }

    private void WithGame(Action<MainWindow, LiveGameViewModel, GameSimulator.LiveGame, Action, Action<string>> body, ulong seed = 314)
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
            var game = new GameSimulator().StartLive(us, them, s.League.Rules, seed, s.Today);
            var page = new LiveGameViewModel(vm, game, new()) { PauseAtBreaks = false };
            vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                if (Dir is not { } dir) return;
                Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run549-{name}.png"));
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
    /// <summary>Ask for a timeout and step until it has come.</summary>
    private static void ToTimeout(LiveGameViewModel page)
    {
        page.CallTimeoutCommand.Execute(null);
        for (int i = 0; i < 12 && !page.WhiteboardUp; i++) page.StepOne();
        Assert.True(page.WhiteboardUp && page.InTimeout && !page.Running, page.Status);
    }
    private static T Part<T>(MainWindow w, string name) where T : Control => w.GetVisualDescendants().OfType<T>().First(x => x.Name == name);

    [AvaloniaFact]
    public void Your_timeout_stops_at_the_board_and_the_play_on_it_is_run()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            for (int i = 0; i < 30; i++) page.StepOne();
            int plays = game.Result.Plays.Count, left = game.TimeoutsLeft(true);
            ToTimeout(page); settle();
            Assert.Equal(left - 1, game.TimeoutsLeft(true));
            Assert.StartsWith("Timeout, ", page.WhiteTitle); Assert.EndsWith("left after this one", page.WhiteLeft);
            Assert.True(Part<Border>(w, "Whiteboard").IsEffectivelyVisible);
            Assert.False(Part<Border>(w, "NightBoard").IsVisible);
            Assert.False(Part<Border>(w, "ControlsDock").IsEffectivelyVisible);
            Assert.Equal(PlayCalling.All, page.WhitePlays.Select(p => p.Play));
            Assert.All(page.WhitePlays, p => Assert.True(p.C.HasTag && p.C.HasWhat && p.C.HasWhy && p.Number.Length > 0));
            Assert.Contains(LiveGameViewModel.PlayPays, page.WhiteNote);
            // Nothing is picked for him.
            Assert.True(page.WhitePick == null && page.WhiteMen.Count == 0 && page.WhiteGo == "Back to the game");
            shot("board");

            var card = page.WhitePlays.First(p => !p.C.On); card.C.Pick.Execute(null);
            Assert.Equal(card.Play, page.WhitePick!.Play);
            Assert.Equal(5, page.WhiteMen.Count);
            Assert.Equal("Run it", page.WhiteGo);
            var man = page.WhiteMen.First(m => !m.On); man.Pick.Execute(null);
            Assert.True(page.WhiteMen.Single(m => m.On).Label == man.Label && page.WhitePick!.Play == card.Play);
            Assert.Equal($"For {man.Label}", page.WhitePlays.Single(p => p.C.On).C.Note);
            var asked = page.WhitePick!;

            page.WhiteboardGo();
            Assert.True(page.Running && !page.InTimeout && !page.WhiteboardUp && page.PlayWaiting, page.Status);
            Assert.EndsWith("on your next trip.", page.Status);
            page.PlayPause();
            for (int i = 0; i < 12 && page.PlayWaiting; i++) page.StepOne();
            Assert.Equal((asked.Play, asked.Man), (game.Result.CalledPlays[^1].Play, game.Result.CalledPlays[^1].Man));
        });
    }

    [AvaloniaFact]
    public void Going_back_without_a_play_is_the_game_it_would_have_been()
    {
        string Play(bool board)
        {
            string print = "";
            WithGame((w, page, game, settle, shot) =>
            {
                int stops = 0;
                for (int n = 1; !page.Complete && n < 2000; n++)
                {
                    if (n % 25 == 0 && page.CanCallTimeout) page.CallTimeoutCommand.Execute(null);
                    var was = page.Script;
                    if (!board) { do page.Play(5); while (page.Script != null); continue; }
                    page.StepOne();
                    if (page.WhiteboardUp) { stops++; page.WhiteboardNone(); Assert.True(page.Running); page.PlayPause(); page.StepOne(); }
                }
                Assert.Equal(board, stops > 0);
                print = Print(game.Result);
            });
            return print;
        }
        Assert.Equal(Play(false), Play(true));
    }

    [AvaloniaFact]
    public void A_sub_made_in_the_timeout_goes_in_and_the_board_is_about_him()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            for (int i = 0; i < 30; i++) page.StepOne();
            ToTimeout(page);
            page.SeeCourt(); settle();
            Assert.True(page.InTimeout && !page.WhiteboardUp);
            Assert.True(Part<Border>(w, "ControlsDock").IsEffectivelyVisible);
            shot("court");
            var five = game.HomeOnCourt.ToList();
            page.OpenQuick("sub"); page.QuickRows[0].Pick.Execute(null); page.QuickRows[0].Pick.Execute(null);
            Assert.True(page.SubWaiting, page.Status);
            page.OpenQuick("play");
            Assert.True(page.WhiteboardUp && !page.QuickOpen);
            page.WhitePlays.First(p => !p.C.On).C.Pick.Execute(null);
            // The best man for it may be the one who goes off: pick one who stays.
            page.WhiteMen.Last(m => !m.On).Pick.Execute(null);
            var on = page.WhiteMen.Select(m => m.Label).ToList();
            page.WhiteboardGo(); page.PlayPause(); page.Play(0.1);
            var now = page.Script!.Players.Take(5).ToList();
            Assert.Single(now.Except(five)); Assert.All(now, p => Assert.Contains(on, l => l.Contains(p.LastName)));
            Assert.False(page.SubWaiting);
            Assert.Equal(1, game.Result.CalledPlays.Count + (page.PlayWaiting ? 1 : 0));
        });
    }

    [AvaloniaFact]
    public void What_he_picked_stays_picked_while_he_sees_the_court()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            for (int i = 0; i < 30; i++) page.StepOne();
            ToTimeout(page); settle();
            var ten = game.HomeOnCourt.Concat(game.AwayOnCourt).ToHashSet();
            Assert.True(ten.SetEquals(page.MatchFrame!.Who));
            Assert.Equal(10, page.MatchFrame.Players.Select(p => (Math.Round(p.X, 2), Math.Round(p.Y, 2))).Distinct().Count());   // nobody piled up at the scorer's table
            Assert.Equal(game.OpenBall, page.MatchFrame.HomeOffense);
            page.WhitePlays[1].C.Pick.Execute(null);
            var pick = page.WhitePick!;
            page.CloseSheetCommand.Execute(null);   // Esc
            Assert.False(page.WhiteboardUp); Assert.Contains("Press Play to run it: Post up for", page.Status);
            page.Open("box"); settle();
            page.OpenQuick("play");
            Assert.True(page.WhiteboardUp && !page.SheetOpen); Assert.Equal(pick, page.WhitePick);
            page.SeeCourt();
            page.PlayPause(); page.PlayPause();
            Assert.False(page.InTimeout); Assert.True(page.PlayWaiting); Assert.Equal(pick, game.PlayPending(page.Us));
            for (int i = 0; i < 12 && page.PlayWaiting; i++) page.StepOne();

            // One called from the bar, then a timeout before it was run: it is on the board, and No play calls it off.
            for (int tries = 0; ; tries++)
            {
                Assert.True(tries < 40);
                // As they get the ball, so it still waits when the timeout comes.
                while (game.Result.HomeBall != false || game.BreakNext) page.StepOne();
                var call = new PlayRequest(CalledPlay.PostUp, game.HomeOnCourt[4]);
                game.RequestPlay(page.Us, call.Play, call.Man); page.CallTimeoutCommand.Execute(null);
                page.StepOne();
                if (!page.WhiteboardUp) { page.CancelTimeoutCommand.Execute(null); game.CancelPlay(page.Us); continue; }
                Assert.Equal(call, page.WhitePick); Assert.False(page.PlayWaiting);
                page.SeeCourt(); settle();
                Assert.True(Part<Button>(w, "DockCallPlay").IsEffectivelyVisible);
                page.OpenQuick("play"); page.WhiteboardNone();
                Assert.True(page.Running && !page.PlayWaiting);
                break;
            }
            page.PlayPause();

            // Sent off in the timeout: said, not run.
            ToTimeout(page);
            page.WhitePlays[0].C.Pick.Execute(null);
            var out_ = page.WhitePick!.Man;
            page.SeeCourt(); page.PickOnCourt(out_); page.QuickRows[0].Pick.Execute(null);
            Assert.True(page.SubWaiting, page.Status);
            page.OpenQuick("play"); Assert.Contains("isn't in the five", page.WhiteWho); page.SeeCourt();
            page.PlayPause(); Assert.False(page.PlayWaiting); page.PlayPause();
            // The same, straight on with Play, then with Step.
            foreach (bool step in new[] { false, true })
            {
                ToTimeout(page);
                page.WhitePlays[0].C.Pick.Execute(null); out_ = page.WhitePick!.Man;
                page.SeeCourt(); Assert.Equal("PICKED", page.BenchTip.Who);
                page.PickOnCourt(out_); page.QuickRows[0].Pick.Execute(null); Assert.True(page.SubWaiting, page.Status);
                if (step) { page.StepOne(); Assert.Contains("has come off. Stepped", page.Status); }
                else { page.PlayPause(); Assert.EndsWith("has come off.", page.Status); page.PlayPause(); }
                Assert.False(page.PlayWaiting);
            }
            // The controls hidden: no way back from the court, so the board stays.
            page.SetView("tv");
            ToTimeout(page);
            page.CloseSheetCommand.Execute(null); Assert.True(page.WhiteboardUp);
            page.SimToEnd(); Assert.True(page.Complete && !page.WhiteboardUp && !page.InTimeout);
        });
    }

    [AvaloniaFact]
    public void Your_assistants_late_timeouts_stop_only_with_stop_at_breaks_on()
    {
        int on = 0, off = 0, mine = 0; ulong from = 1;
        // The first game that has one, then the same game with the box unticked.
        foreach (bool stop in new[] { true, false })
            for (ulong seed = from; seed <= (stop ? on > 0 ? 0UL : 20 : from); from = seed++)
                WithGame((w, page, game, settle, shot) =>
                {
                    page.PauseAtBreaks = stop;
                    while (!page.Complete)
                    {
                        page.StepOne();
                        if (!page.WhiteboardUp) continue;
                        var t = game.Result.Timeouts[^1];
                        Assert.True(t.Home && t.Reason is TimeoutReason.LastPlay or TimeoutReason.LatePlay);
                        Assert.StartsWith("Your assistant called it to set up", page.WhiteLeft);
                        if (stop) on++; else off++;
                        if (on == 1) shot("late");
                    }
                    mine += game.Result.Timeouts.Count(t => t.Home && t.Reason is TimeoutReason.LastPlay or TimeoutReason.LatePlay);
                }, seed);
        _out.WriteLine($"{on} stops, {off} without; {mine} such timeouts");
        Assert.True(on > 0 && off == 0);
    }

    [AvaloniaFact]
    public void It_fits_at_every_size()
    {
        WithGame((w, page, game, settle, shot) =>
        {
            for (int i = 0; i < 30; i++) page.StepOne();
            foreach (var p in game.HomeOnCourt.Take(2)) p.LastName = "Gilgeous-Alexander";
            foreach (var p in game.AwayOnCourt) p.LastName = "Alexander-Walker";
            ToTimeout(page);
            var problems = new List<string>();
            foreach (var (width, height, scale) in new[] { (1920, 1080, 1.0), (1480, 900, 1.0), (1280, 800, 1.0), (1280, 800, 1.3) })
            {
                w.Width = width; w.Height = height; w.ApplyScale(scale); settle();
                if (page.WhitePlays.FirstOrDefault(p => !p.C.On && p.C.Enabled) is { } next) next.C.Pick.Execute(null);
                settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale}: {x}");
                foreach (var name in new[] { "WhiteGoButton", "WhiteNoneButton", "WhiteCourtButton" })
                {
                    var b = Part<Button>(w, name); var at = b.TranslatePoint(new Point(b.Bounds.Width, b.Bounds.Height), w);
                    if (at is not { } q || q.X > w.Bounds.Width + 0.5 || q.Y > w.Bounds.Height) problems.Add($"{width}/{scale}: {name} is off the window");
                }
                Assert.Equal(4, w.GetVisualDescendants().OfType<PlaySketch>().Count(s => s.IsEffectivelyVisible && s.Bounds.Width > 120));
                shot($"{width}-{scale * 100:0}");
                page.SeeCourt(); settle();
                foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{width}/{scale} court: {x}");
                page.OpenQuick("play"); settle();
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        });
    }
}
