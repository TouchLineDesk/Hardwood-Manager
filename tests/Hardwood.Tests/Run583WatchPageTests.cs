using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>W1 (run 583): the pages you watch from, and the match page with nobody's side yours. HW_SCREENSHOT_DIR keeps the pictures.</summary>
[Collection(SharedUiState.Name)]
public class Run583WatchPageTests
{
    private readonly ITestOutputHelper _out;
    public Run583WatchPageTests(ITestOutputHelper o) => _out = o;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
    private static readonly (int W, double Scale)[] Sizes = { (1480, 1), (1280, 1), (1280, 1.3) };

    private void With(GameSession s, Action<MainWindow, MainViewModel, Action, Action<string>> body, bool shows = true)
    {
        var (old, oldPath) = (AppSettings.Current, AppSettings.FilePath);
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = shows });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s); vm.LiveGames = true;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            // Every size: no text cut, hidden or overlapping.
            void Look(string name)
            {
                foreach (var (width, scale) in Sizes)
                {
                    w.Width = width; w.ApplyScale(scale); Settle(); Settle();
                    if (Dir is { } dir)
                    {
                        Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                        using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run583-{name}-{width}-{scale * 100:0}.png"));
                    }
                    var bad = LayoutCheck.Scan(w);
                    Assert.True(bad.Count == 0, $"{name} {width}/{scale}: " + string.Join("; ", bad.Take(5)));
                }
                w.Width = 1480; w.ApplyScale(1); Settle();
            }
            Settle(); body(w, vm, Settle, Look);
        }
        finally
        {
            window?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(old); AppSettings.FilePath = oldPath;
        }
    }

    /// <summary>Nothing on the match page talks to a coach.</summary>
    private void NobodysSide(MainWindow w, string where)
    {
        var page = w.GetVisualDescendants().OfType<LiveGameView>().Last(x => x.IsEffectivelyVisible);
        var said = page.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "")
            .Where(t => Regex.IsMatch(t, @"\b(you|your|yours|you're|them|assistant|timeout)\b", RegexOptions.IgnoreCase) && !t.StartsWith("Timeout, ") && !t.StartsWith("TIMEOUT")).ToList();
        Assert.True(said.Count == 0, $"{where}: {string.Join(" | ", said)}");
        foreach (var name in new[] { "DockCoach", "BenchRow", "ShoutRail", "CallsTab", "MatchupsTab", "CoachViewButton", "PickersToggle", "OpenRail", "Whiteboard", "QuickCard", "CallCard" })
            Assert.False(page.GetVisualDescendants().OfType<Control>().First(x => x.Name == name).IsEffectivelyVisible, $"{where}: {name}");
    }

    private static GameSession Night(bool mine, ulong seed = 583)
    {
        var s = GameSession.NewGame(seed, 5, null);
        for (int i = 0; i < 90; i++)
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            if (s.Today >= s.OpeningNight.AddDays(12) && s.GamesToWatch.Count > 2 && s.HumanPlaysToday == mine) return s;
            s.AdvanceDay();
        }
        throw new InvalidOperationException();
    }

    [AvaloniaFact]
    public async Task An_nba_game_on_your_night_off()
    {
        var s = Night(false);
        ScheduleViewModel page = null!; MainWindow win = null!; MainViewModel shell = null!; Action settle = null!; Action<string> look = null!;
        var done = new TaskCompletionSource();
        With(s, (w, vm, st, lk) =>
        {
            (win, shell, settle, look) = (w, vm, st, lk);
            vm.Navigate("Schedule & Results"); page = (ScheduleViewModel)vm.CurrentPage!;
            Assert.True(page.HasWatch); Assert.Equal(s.GamesToWatch.Count, page.WatchRows.Count);
            look("schedule");
            var today = s.Today; int inbox = s.Inbox.Count;
            var row = page.WatchRows[0];
            var go = vm.WatchTonight(s.GamesToWatch[0]);
            for (int i = 0; i < 400 && !go.IsCompleted; i++) { Thread.Sleep(10); settle(); }
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(live.Watching); Assert.Same(row.Home, live.HomeTeam); Assert.True(live.PregameUp);
            Assert.False(vm.ShowContinue);
            settle(); NobodysSide(w, "tape"); look("tape");
            live.SkipBoardsCommand.Execute(null);
            for (int i = 0; i < 40; i++) live.StepOne();
            var before = Hardwood.Core.Persistence.SaveFile.ToJson(live.HomeTeam.Tactic);
            // Whatever he presses, the engine is asked for nothing.
            live.OpenQuick("sub"); live.ToggleShout("0"); live.CallTimeoutCommand.Execute(null); live.ApplyLineup(); live.Open("calls"); live.Open("matchups"); live.TakeOver();
            live.PickOnCourt(live.HomeTeam.Roster[0]); live.Fold("shouts");
            Assert.True(!live.QuickOpen && !live.TimeoutWaiting && !live.SubWaiting && !live.RailShown && !live.IsCalls && !live.IsMatchups);
            Assert.Equal(before, Hardwood.Core.Persistence.SaveFile.ToJson(live.HomeTeam.Tactic));
            foreach (var tab in new[] { "subs", "theirs", "stats", "plays" }) { live.Open(tab); settle(); NobodysSide(w, tab); look("nba-" + tab); }
            live.SetView("court"); settle(); NobodysSide(w, "full court"); look("nba-court");
            live.PixelView = true; look("nba-pixel"); live.PixelView = false;
            live.Open("subs");
            live.PauseAtBreaks = true;
            for (int i = 0; i < 400 && !live.HalfUp; i++) live.StepOne();
            Assert.True(live.HalfUp); settle(); NobodysSide(w, "half");
            live.HalfUp = false; settle(); NobodysSide(w, "half card"); look("nba-halfcard");
            live.SimToEnd(); settle();
            Assert.True(live.FinalUp); NobodysSide(w, "final"); look("nba-final");
            var score = (live.HomeScore, live.AwayScore);
            live.Continue(); settle();
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Assert.Equal(score, (box.Result.Home.Points, box.Result.Away.Points));
            Assert.Equal(today.AddDays(1), s.Today);
            Assert.False(vm.InLiveGame || s.Watching);
            Assert.Contains(s.Results.Values, r => ReferenceEquals(r, box.Result));
            look("nba-box");
            done.SetResult();
        });
        await done.Task;
    }

    [AvaloniaFact]
    public void On_your_own_night_it_comes_after_yours()
    {
        var s = Night(true);
        With(s, (w, vm, settle, look) =>
        {
            void Wait(Task t) { for (int i = 0; i < 600 && !t.IsCompleted; i++) { Thread.Sleep(10); settle(); } Assert.True(t.IsCompleted); }
            vm.Navigate("Schedule & Results"); var page = (ScheduleViewModel)vm.CurrentPage!;
            var pick = s.GamesToWatch[1];
            Wait(vm.WatchTonight(pick));
            Assert.Same(page, vm.CurrentPage); Assert.Equal("Picked", page.WatchRows[1].Button);   // marked, nothing played
            look("schedule-mine");
            Wait(vm.WatchTonight(pick)); Assert.Null(s.WatchAsked); Assert.Equal("Watch", page.WatchRows[1].Button);
            Wait(vm.WatchTonight(pick));
            Wait(vm.StartMatch(false));
            var mine = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.False(mine.Watching);
            var day = s.Today;
            mine.SimToEnd(); mine.Continue(); settle();
            var other = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(other.Watching); Assert.Same(pick.Home, other.HomeTeam); Assert.Equal(day, s.Today);
            NobodysSide(w, "after mine");
            other.Continue(); settle();   // left before the tip: it is still played
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Assert.True(box.Result.Home.Team == s.HumanTeam || box.Result.Away.Team == s.HumanTeam);
            Assert.Equal(day.AddDays(1), s.Today);
            Assert.Contains(s.Results.Values, r => r.Home.Team == pick.Home && r.Date == day);
        }, shows: false);
    }

    [AvaloniaFact]
    public void The_world_cup_stops_the_summer_and_opens_to_watch()
    {
        var s = GameSession.NewGame(583, 5, null);
        while (s.Phase != SessionPhase.Offseason) s.AdvanceDay();
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency) s.AdvanceOffseason();
        With(s, (w, vm, settle, look) =>
        {
            void Press() { var t = vm.Continue(); for (int i = 0; i < 2000 && !t.IsCompleted; i++) { Thread.Sleep(10); settle(); } Assert.True(t.IsCompleted); settle(); }
            vm.RefreshHeader();
            for (int i = 0; i < 6 && !s.StoppedToWatch; i++)
            {
                foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
                s.Delegated.Signings = true; vm.RefreshHeader(); _out.WriteLine(vm.ContinueText);
                Press();
            }
            Assert.True(s.StoppedToWatch);
            var page = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(page.HasWatch); Assert.StartsWith("World Cup 2027", page.WatchTitle); Assert.Equal("Start new season", vm.ContinueText);
            Assert.Equal(16, page.WatchGames.Count); Assert.All(page.WatchGames, g => Assert.Equal("v", g.Score));
            look("worldcup");
            page.ShowScores = true; Assert.All(page.WatchGames, g => Assert.Matches(@"^\d+-\d+$", g.Score)); page.ShowScores = false;
            while (page.CanWatchNext) page.WatchNextCommand.Execute(null);
            var final = Assert.Single(page.WatchGames);
            final.Go.Execute(null); settle();
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(live.Watching && live.IsNationalGame);
            NobodysSide(w, "final, tip"); look("wc-tip");
            for (int i = 0; i < 60; i++) live.StepOne();
            live.Open("theirs"); settle(); NobodysSide(w, "world cup"); look("wc-play");
            live.PixelView = true; look("wc-pixel"); live.PixelView = false;
            live.SimToEnd(); settle(); NobodysSide(w, "world cup, final"); look("wc-final");
            live.Continue(); settle();
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage); look("wc-box");
            Assert.Equal(SessionPhase.Offseason, s.Phase); Assert.False(s.Watching || vm.InLiveGame);
            vm.GoBack(); settle();
            Assert.Same(page, vm.CurrentPage);
            Assert.Equal(($"{box.Result.Home.Points}-{box.Result.Away.Points}", "Watch again"), (page.WatchGames[0].Score, page.WatchGames[0].Button));
            Press();
            Assert.NotEqual(SessionPhase.Offseason, s.Phase);
            var f = s.World.International.WorldCups[^1].Final!;
            Assert.Equal((box.Result.Home.Points, box.Result.Away.Points), (f.HomePts, f.AwayPts));
        });
    }

    [AvaloniaFact]
    public void The_finals_page_opens_tonights_game()
    {
        var s = GameSession.NewGame(583, 5, null);
        while (s.Phase != SessionPhase.Offseason && !(s.Postseason is { Stage: "Finals" } && s.GamesToWatch.Count > 0)) s.AdvanceDay();
        Assert.Equal(SessionPhase.Postseason, s.Phase);   // (this club isn't in them)
        With(s, (w, vm, settle, look) =>
        {
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            vm.Navigate(LeagueTabs.Finals); settle();
            var page = Assert.IsType<FinalsViewModel>(vm.CurrentPage);
            var tile = Assert.Single(page.Games, g => g.Note == "WATCH");
            look("finals");
            tile.Open.Execute(null);
            for (int i = 0; i < 400 && vm.CurrentPage is not LiveGameViewModel; i++) { Thread.Sleep(10); settle(); }
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(live.Watching); NobodysSide(w, "finals"); look("finals-tape");
            live.SkipBoardsCommand.Execute(null); live.StepOne();
            Assert.Contains(live.SaidForTest, l => l.Text.Contains("Finals, Game 1"));
            live.SimToEnd(); live.Continue();
            Assert.Single(s.Postseason!.Series.Single(x => x.Round == "Finals").Games);
        });
    }

    [AvaloniaFact]
    public void Leaving_the_career_in_the_middle_keeps_the_whole_day()
    {
        string path = Path.Combine(Path.GetTempPath(), $"hw-run583-{Guid.NewGuid():N}.hwsave");
        var s = GameSession.NewGame(583, 5, path);
        while (!(s.Today >= s.OpeningNight.AddDays(5) && s.GamesToWatch.Count > 2 && s.HumanPlaysToday)) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
        var day = s.Today; int scheduled = s.GamesOn(day).Count();
        With(s, (w, vm, settle, look) =>
        {
            var t = vm.WatchTonight(s.GamesToWatch[0]); Assert.True(t.IsCompleted);
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);
            t = vm.StartMatch(false); for (int i = 0; i < 600 && !t.IsCompleted; i++) { Thread.Sleep(10); settle(); }
            var mine = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            mine.SimToEnd(); var (us, them) = (mine.HomeScore, mine.AwayScore); mine.Continue(); settle();
            var other = Assert.IsType<LiveGameViewModel>(vm.CurrentPage); Assert.True(other.Watching);
            other.StepOne();
            Assert.True(vm.SaveOnLeave());
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            var back = GameSession.Load(path);
            Assert.Equal(day.AddDays(1), back.Today);
            Assert.Equal(scheduled, back.GamesOn(day).Count(g => back.Results.ContainsKey(g.Index)));
            Assert.Contains(back.MyGames(), g => g.Date == day && g.Played && new[] { us, them }.Order().SequenceEqual(new[] { g.Us!.Value, g.Them!.Value }.Order()));
            Assert.Equal(s.Standings.All().Select(r => (r.Team.Id, r.Wins, r.Losses)), back.Standings.All().Select(r => (r.Team.Id, r.Wins, r.Losses)));
        }, shows: false);
    }
}
