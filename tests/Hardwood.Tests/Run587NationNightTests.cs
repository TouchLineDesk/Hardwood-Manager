using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N2 part 2 (run 587): a national game's Pre-game page, its half-time and final boards and the event's strap. HW_SCREENSHOT_DIR keeps the pictures.</summary>
[Collection(SharedUiState.Name)]
public class Run587NationNightTests
{
    private readonly ITestOutputHelper _out;
    public Run587NationNightTests(ITestOutputHelper o) => _out = o;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static CoachedGame Won(NationalFixture f, string code) =>
        new(f.Key, f.Group, f.Home, f.Away, f.Home == code ? 90 : 81, f.Home == code ? 81 : 90, f.Day, false) { Lines = new() };

    /// <summary>The page's sides, chance and channel are the live game's, reading them changes nothing, and the final board's next game is the one the
    /// tournament then gives.</summary>
    [Fact]
    public void What_the_page_says_is_what_is_played()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        string code = s.NationalJobState.Code!;
        for (int i = 0; i < 6 && s.NationFixtureAhead is { } f; i++)
        {
            string Now() => $"{s.Today}|{s.Inbox.Count}|{s.NationalJobState.Games.Count}|{s.LiveNational}|{s.LiveTournamentTitle}|" + string.Join("|", s.World.International.Ranking.OrderBy(k => k.Key, StringComparer.Ordinal));
            string was = Now();
            var g = s.NationGameAhead()!;
            Assert.Equal(was, Now());
            Assert.Equal(f, g.Fixture);
            Assert.True(g.Game.Neutral && g.Tournament);
            Assert.StartsWith("Neutral court", g.Venue);
            Assert.True(g.OurRank > 0 && g.TheirRank > 0);
            Assert.DoesNotContain("World Cup 2027", g.Stakes);
            _out.WriteLine($"{g.Game.Date} {g.Game.Competition} {g.Game.Stage} v {g.Them.FullName} | {g.Stakes} | {g.Chip} | {g.OurRecord} v {g.TheirRecord} | {g.RecordLine} {g.LastMet} | {g.Venue} {g.Channel} {g.Chance:P0}");
            var live = s.BeginTournamentGame()!;
            Assert.Null(s.NationFixtureAhead);   // it's on: no page for it any more
            var r = live.Result;
            var mine = r.Home.Team.Abbreviation == code ? r.Home.Team : r.Away.Team; var theirs = mine == r.Home.Team ? r.Away.Team : r.Home.Team;
            Assert.Equal(g.Us.Roster.Select(p => p.Id), mine.Roster.Select(p => p.Id));
            Assert.Equal(g.Them.Roster.Select(p => p.Id), theirs.Roster.Select(p => p.Id));
            double tip = Hardwood.Core.Engine.GameFlow.WinProbability(r) is { Count: > 0 } wp ? wp[0].Percent / 100.0 : 0.5;
            Assert.InRange((mine == r.Home.Team ? tip : 1 - tip) - g.Chance, -0.03, 0.03);
            Assert.Equal(s.BroadcastTonight(r.Home.Team, r.Away.Team).Code, g.Channel);
            live.Finish();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var next = s.NationNext(r.Home.Points, r.Away.Points);
            long ms = clock.ElapsedMilliseconds;
            s.FinishLiveDay(live, new());
            var then = s.NationFixtureAhead;
            _out.WriteLine($"  {r.Away.Points}-{r.Home.Points}; next {next} ({ms} ms); then {then}");
            Assert.Equal(then == null, next == null);
            if (then != null)
            {
                Assert.EndsWith(then.Group, next!.Value.Sub);
                Assert.Contains(s.NationRecord(code, then.Home == code ? then.Away : then.Home).OpponentName, next.Value.Head);
                Assert.Contains(then.Day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture), next.Value.Sub);
            }
        }
        Assert.True(s.NationalJobState.Games.Count >= 3);
    }

    /// <summary>A qualifier has the page too, on a day the club is idle; on a clash day only when you chose the nation.</summary>
    [AvaloniaFact]
    public void A_qualifier_has_the_page_when_it_is_yours()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, null);
        while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
        Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
        int seen = 0;
        for (int i = 0; i < 200 && seen < 3; i++)
        {
            if (s.MyNationalGameToday is { } f)
            {
                seen++;
                if (s.ClubPlaysToday)
                {
                    Assert.Null(s.NationFixtureAhead);
                    s.ChooseClash(f, true);
                }
                Assert.Equal(f, s.NationFixtureAhead);
                var g = s.NationGameAhead()!;
                Assert.False(g.Tournament);
                Assert.Equal(f.Home == s.NationalJobState.Code, g.Game.Home);
                Assert.StartsWith("In ", g.Venue);
                Assert.Equal("", g.Chip);
                // The window's days are two apart, so both sides had a game two days ago from the second day on (a bye apart); theirs isn't in the books.
                if (seen > 1) { Assert.Equal(1, g.OurRest); Assert.Equal(seen - 1, g.TheirPending); Assert.Equal(1, g.TheirRest); }
                _out.WriteLine($"{f.Day} {g.Game.Competition} | {g.Stakes} | {g.Us.FullName} v {g.Them.FullName} | {g.OurRecord} v {g.TheirRecord} | {g.Venue} {g.Chance:P0}");
                if (seen == 3)
                {
                    LookAtTheQualifier(s);
                    _out.WriteLine($"club plays the same day: {s.ClubPlaysToday}");
                    // Simulated: the letter doesn't tell him to turn on what is on. (His club is idle that day on this seed: the clash wording isn't covered here.)
                    s.AdvanceDay();
                    var letter = s.Inbox.First(m => m.Body.Contains($"{f.Group} qualifier"));
                    _out.WriteLine(letter.Body);
                    Assert.StartsWith("Your assistant ran the bench", letter.Body);
                    Assert.DoesNotContain("while you were with the club", letter.Body);
                    Assert.NotNull(s.LastNationalResult);
                    break;
                }
                var (live, played) = s.BeginLiveDay();
                Assert.NotNull(s.LiveNational);
                foreach (var side in new[] { live!.Result.Home.Team, live.Result.Away.Team })
                    Assert.Equal((side.Abbreviation == g.Us.Abbreviation ? g.Us : g.Them).Roster.Select(p => p.Id), side.Roster.Select(p => p.Id));
                live.Finish();
                _out.WriteLine($"  next {s.NationNext(live.Result.Home.Points, live.Result.Away.Points)}");
                s.FinishLiveDay(live, played);
            }
            else s.AdvanceDay();
        }
        Assert.True(seen >= 2);
    }

    /// <summary>The window's third day: the longest words the page has for a qualifier (results to come beside the blocks).</summary>
    private static void LookAtTheQualifier(GameSession s)
    {
        var (old, oldPath) = (AppSettings.Current, AppSettings.FilePath);
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? w = null;
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s); vm.LiveGames = true;
            vm.OpenPreGame();
            Assert.True(Assert.IsType<PreGameViewModel>(vm.CurrentPage).ForNation);
            Assert.Contains("results to come", ((PreGameViewModel)vm.CurrentPage).Form[1].None);
            foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
            {
                w.Width = width; w.ApplyScale(scale);
                for (int i = 0; i < 12; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
                if (Dir is { } dir)
                {
                    Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                    using var shot = w.CaptureRenderedFrame(); shot?.Save(Path.Combine(dir, $"run587-qualifier-{width}-{scale * 100:0}.png"));
                }
                var bad = LayoutCheck.Scan(w);
                Assert.True(bad.Count == 0, $"qualifier {width}/{scale}: " + string.Join("; ", bad.Take(5)));
            }
        }
        finally
        {
            w?.Close();
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(old); AppSettings.FilePath = oldPath;
        }
    }

    [AvaloniaFact]
    public void The_match_day_opens_on_the_page_and_ends_on_the_board()
    {
        var (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null);
        var job = s.NationalJobState; string code = job.Code!;
        while (s.NationFixtureAhead is { } f && f.Group != WorldCup.SemiRound) job.Games.Add(Won(f, code));
        var (old, oldPath) = (AppSettings.Current, AppSettings.FilePath);
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = true });
        bool motion = GameNightBoard.Motion; GameNightBoard.Motion = false;
        MainWindow? w = null;
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s); vm.LiveGames = true;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Wait(Task t) { for (int i = 0; i < 100_000 && !t.IsCompleted; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(1); } Assert.True(t.IsCompletedSuccessfully); Settle(); }
            string[] Texts() => w!.GetVisualDescendants().OfType<Avalonia.Controls.TextBlock>().Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 }).Select(t => t.Text!).ToArray();
            void Look(string name)
            {
                foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    w!.Width = width; w.ApplyScale(scale); Settle(); Settle();
                    if (Dir is { } dir)
                    {
                        Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose();
                        using var shot = w.CaptureRenderedFrame(); shot?.Save(Path.Combine(dir, $"run587-{name}-{width}-{scale * 100:0}.png"));
                    }
                    var bad = LayoutCheck.Scan(w);
                    Assert.True(bad.Count == 0, $"{name} {width}/{scale}: " + string.Join("; ", bad.Take(5)));
                }
                w!.Width = 1480; w.ApplyScale(1); Settle();
            }

            // The call-up is settled first (run 366). Continue: the page first, nothing played.
            if (s.CallUpStopDue)
            {
                Wait(vm.ContinueCommand.ExecuteAsync(null));
                var calls = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
                calls.AssistantTwelveCommand.Execute(null); calls.ConfirmTwelveCommand.Execute(null);
            }
            Assert.False(s.CallUpStopDue);
            var day = s.Today;
            Wait(vm.ContinueCommand.ExecuteAsync(null));
            var pre = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            Assert.True(pre.ForNation && pre.Current && pre.Big);
            Assert.Equal(day, s.Today);
            Wait(pre.ProjectionTask);
            Assert.Equal("SEMI-FINAL", pre.BigTitle);
            Assert.Equal("WINNER PLAYS FOR GOLD", pre.BigTag);
            Assert.Equal(5, pre.Fives.Count);
            Assert.False(pre.ShowLink || pre.ShowFirst);
            Assert.Contains(pre.Tiles, t => t.Label == "TOP-8 STRENGTH");
            Assert.Contains(pre.BigTag, Texts());
            Assert.Contains(Texts(), t => t.StartsWith("Win and ") || t.StartsWith("Semi-final: win and "));
            Look("pregame");

            // Change tactics opens the nation's, and Continue comes back.
            pre.ChangeTacticsCommand.Execute(null); Settle();
            Assert.True(Assert.IsType<TacticsViewModel>(vm.CurrentPage).ForNation);
            Wait(vm.ContinueCommand.ExecuteAsync(null));
            pre = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            Assert.True(pre.ForNation);

            Wait(pre.WatchCommand.ExecuteAsync(null));
            var page = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(page.PregameUp);
            Assert.Contains("WINNER PLAYS FOR GOLD", page.GameNight!.Strap);
            Look("tape");
            page.NightNextCommand.Execute(null); Look("five");
            page.TipOffCommand.Execute(null); Settle();
            for (int i = 0; i < 40_000 && !page.HalfUp && !page.Complete; i++) page.Play(1.0);
            // (A break after the first quarter stops the game: play on.)
            for (int i = 0; i < 4 && !page.HalfUp && !page.Complete; i++) { page.PlayPauseCommand.Execute(null); for (int k = 0; k < 40_000 && page.Running && !page.HalfUp; k++) page.Play(1.0); }
            Assert.True(page.HalfUp);
            Assert.True(page.GameNight!.OnHalf && page.GameNight.HasStrap);
            Assert.Equal("SEMI-FINAL", page.GameNight.Home.Kicker);
            Assert.Equal("Halftime card", page.HalfShowText);
            Look("half");
            page.PauseAtBreaks = false;
            page.SecondHalfCommand.Execute(null);
            for (int i = 0; i < 80_000 && !page.Complete; i++) page.Play(1.0);
            Settle();
            Assert.True(page.FinalUp && page.GameNight!.OnFinal);
            Assert.Equal("Highlights", page.DeskButton);
            var notes = page.GameNight!.Notes;
            foreach (var n in notes) _out.WriteLine($"{n.Kicker} | {n.Head} | {n.Sub}");
            var means = notes.Single(n => n.Kicker == "WHAT IT MEANS");
            Assert.Contains("play for gold", means.Head);
            Assert.Contains(page.SaidForTest, l => l.Text.Contains(means.Head));   // the horn's own words
            var next = notes.Single(n => n.Kicker == "NEXT");
            Look("final");
            page.ToPostgameCommand.Execute(null); Settle();
            Assert.False(page.FinalUp);
            Assert.True(page.BreakVisible);

            page.ContinueCommand.Execute(null); Settle();
            Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            var last = s.NationFixtureAhead!;
            Assert.EndsWith(last.Group, next.Sub);

            // The next one simulated from its page: the box score of that game, by the assistant.
            Wait(vm.ContinueCommand.ExecuteAsync(null));
            pre = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            int played = job.Games.Count;
            Wait(pre.SimulateCommand.ExecuteAsync(null));
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Assert.Equal(played + 1, job.Games.Count);
            Assert.False(job.Games[^1].Live);
            Assert.Equal((job.Games[^1].HomePts, job.Games[^1].AwayPts), (box.Result.Home.Points, box.Result.Away.Points));
        }
        finally
        {
            w?.Close(); GameNightBoard.Motion = motion;
            try { File.Delete(AppSettings.FilePath); } catch { }
            AppSettings.Use(old); AppSettings.FilePath = oldPath;
        }
    }
}
