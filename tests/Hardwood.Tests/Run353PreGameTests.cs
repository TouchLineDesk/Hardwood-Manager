using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 353 (queue item 7, Danny's match-night mock-up, "Pre-game" artboard approved Dec 5): a match day opens on the Pre-game
/// page before anything is played; Watch live, the show and Simulate start the game from it; it fits at every size.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run353PreGameTests
{
    private readonly ITestOutputHelper _out;
    public Run353PreGameTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData("First round", 0, 0, 4, false, "GAME 1", "")]
    [InlineData("First round", 3, 3, 4, true, "GAME 7", "WIN OR GO HOME")]
    [InlineData("Conference finals", 1, 3, 4, true, "GAME 5", "WIN OR GO HOME")]
    [InlineData("Conference finals", 3, 1, 4, true, "GAME 5", "ONE WIN FROM THE SERIES")]
    [InlineData("Finals", 0, 1, 4, true, "GAME 2", "THE FINALS")]
    [InlineData("Finals", 3, 3, 4, true, "GAME 7", "WINNER TAKES THE TITLE")]
    [InlineData("Grand Final", 2, 2, 3, true, "GAME 5", "WINNER TAKES THE TITLE")]
    [InlineData("Semi-finals", 0, 0, 1, true, "SEMI-FINALS", "ONE GAME")]
    [InlineData("Final", 0, 0, 1, true, "FINAL", "FOR THE TITLE")]
    [InlineData(Postseason.ThirdFinal, 1, 1, 2, true, "GAME 3", "WINNER TAKES THE SERIES")]
    [InlineData(Postseason.ThirdFinal, 0, 1, 2, true, "GAME 2", "MUST WIN")]
    public void A_series_night_says_what_is_at_stake(string round, int ours, int theirs, int need, bool big, string title, string tag) =>
        Assert.Equal((big, title, tag), PreGameViewModel.SeriesNight(round, ours, theirs, need));

    [Theory]
    [InlineData("National Basketball Association", "NBA")]
    [InlineData("EuroLeague", "EL")]
    [InlineData("EuroCup", "EC")]
    [InlineData("ACC", "ACC")]
    public void A_competition_has_a_mark(string name, string mark) => Assert.Equal(mark, PreGameViewModel.MarkOf(name));

    [AvaloniaFact]
    public async Task A_pro_match_day_opens_on_the_page_and_every_way_into_the_game_works()
    {
        await Run(async window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            var s = vm.Session!;
            vm.LiveGames = true;
            ToMatchDay(vm);
            var day = s.Today; int played = s.MyGames().Count(g => g.Played);
            await vm.Continue(); Settle(window);
            var page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            // Nothing has been played: no result today, and Back leaves the page with the day still to come.
            Assert.Equal(day, s.Today); Assert.False(vm.InLiveGame);
            Assert.DoesNotContain(s.Schedule, g => g.Date == day && s.Results.ContainsKey(g.Index));
            Assert.False(vm.ShowContinue); Assert.False(vm.ShowSimButtons);
            Assert.False(window.FindControl<Border>("Sidebar")!.IsVisible);
            await Check(page, s, window, "pro");
            page.Back(); Settle(window);
            Assert.IsNotType<PreGameViewModel>(vm.CurrentPage);
            Assert.True(window.FindControl<Border>("Sidebar")!.IsVisible); Assert.True(vm.ShowContinue);

            // Change matchups opens Tactics on Defence; Continue comes back to the page.
            await vm.Continue(); ((PreGameViewModel)vm.CurrentPage!).ChangeMatchupsCommand.Execute(null); Settle(window);
            Assert.Equal(TacticsViewModel.MatchupsTab, Assert.IsType<TacticsViewModel>(vm.CurrentPage).SelectedTab);
            await vm.Continue();
            page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);

            // Simulate: the day is played and the box score opens; Back from it skips the finished match day.
            await page.Simulate(); Settle(window);
            Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Assert.Equal(played + 1, s.MyGames().Count(g => g.Played)); Assert.Equal(day.AddDays(1), s.Today);
            vm.GoBack(); Settle(window);
            Assert.IsNotType<PreGameViewModel>(vm.CurrentPage);

            // Watch live: straight to the court at the speed picked, with the panel's picks on the record.
            ToMatchDay(vm); await vm.Continue();
            page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
            Assert.False(page.ShowFirst);
            page.Speeds[2].Pick.Execute(null); page.ToggleStopsCommand.Execute(null);
            var picksDay = s.Today;
            await page.Watch(); Settle(window);
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(vm.InLiveGame); Assert.Equal(2, live.SpeedIndex); Assert.False(live.PauseAtBreaks);
            // Run 380: the picks go on the record on a national night only (a regional night is your own desk's show); which
            // nights are national follows the clubs' records (`Spotlit`), so the test asks the session rather than a seed.
            var pg = s.MyGames().First(g => g.Date == picksDay);
            var (ph, pa) = pg.Home ? (s.HumanTeam, pg.Opponent) : (pg.Opponent, s.HumanTeam);
            if (s.NationalDeskOn(ph, pa, picksDay)) Assert.Contains(s.Media.Studio.Picks, p => p.Date == picksDay);
            else Assert.DoesNotContain(s.Media.Studio.Picks, p => p.Date == picksDay);
            live.SimToEnd(); live.Continue(); Settle(window);
            Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);

            // The show, from its link.
            vm.Navigate("Home"); ToMatchDay(vm); await vm.Continue();
            await ((PreGameViewModel)vm.CurrentPage!).WatchShow(); Settle(window);
            Assert.IsType<StudioShowViewModel>(vm.CurrentPage).SimGame(); Settle(window);
            Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);

            // Watch games off: Continue plays the day, no page.
            vm.Navigate("Home"); ToMatchDay(vm); vm.LiveGames = false; day = s.Today;
            await vm.Continue();
            Assert.IsNotType<PreGameViewModel>(vm.CurrentPage); Assert.Equal(day.AddDays(1), s.Today);

            // A playoff day (or a promotion or third-place series): the series is on the page though MyGames doesn't hold the game yet.
            while (s.Phase == SessionPhase.RegularSeason) s.AdvanceDay();
            vm.LiveGames = true; vm.AfterTick(); BugFinderTests.AnswerQuestions(vm);
            if (s.Phase == SessionPhase.Postseason && s.HumanPlaysToday)
            {
                await vm.Continue(); Settle(window);
                page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
                Assert.Contains("best of", page.CompSub);
                Assert.Contains(page.Tiles, t => t.Label == "SERIES");
                await Check(page, s, window, "playoff");
                // Change matchups has their five to set against in the playoffs too (review).
                page.ChangeMatchupsCommand.Execute(null); Settle(window);
                Assert.Equal(5, Assert.IsType<TacticsViewModel>(vm.CurrentPage).Pairs.Count);
                await vm.Continue(); Settle(window);
                page = Assert.IsType<PreGameViewModel>(vm.CurrentPage);
                // The same page as a Game 7 (the series' wins set by hand, then put back): the title card, and the show first.
                if (s.InNabl && s.Postseason!.Active.FirstOrDefault(x => x.Higher == s.HumanTeam || x.Lower == s.HumanTeam) is { WinsNeeded: 4 } se)
                {
                    var was = (se.HigherWins, se.LowerWins);
                    (se.HigherWins, se.LowerWins) = (3, 3);
                    page.Refresh();
                    Assert.True(page.Big); Assert.True(page.ShowFirst); Assert.Equal(("GAME 7", "WIN OR GO HOME", "SERIES 3-3"), (page.BigTitle, page.BigTag, page.SeriesText));
                    await Check(page, s, window, "game7");
                    (se.HigherWins, se.LowerWins) = was;
                }
            }
            else _out.WriteLine($"no playoff day: {s.Phase}, {s.MyRecord.Wins}-{s.MyRecord.Losses}");
        });
    }

    [AvaloniaFact]
    public async Task A_college_match_day_opens_on_the_page()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run353-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        await Run(async window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            vm.AttachSession(GameSession.Load(path));
            vm.LiveGames = true;
            ToMatchDay(vm);
            await vm.Continue(); Settle(window);
            await Check(Assert.IsType<PreGameViewModel>(vm.CurrentPage), vm.Session!, window, "college");
        });
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    private static void ToMatchDay(MainViewModel vm)
    {
        var s = vm.Session!;
        for (int i = 0; i < 200 && !s.ClubPlaysToday; i++) s.AdvanceDay();
        vm.AfterTick(); BugFinderTests.AnswerQuestions(vm);
        Assert.True(PreGameViewModel.Ready(s), $"{s.Today}: no Pre-game page on a match day");
    }

    private async Task Check(PreGameViewModel page, GameSession s, MainWindow window, string tag)
    {
        var game = PreGameViewModel.TodaysGame(s)!;
        Assert.Same(s.HumanTeam, page.UsTeam); Assert.Same(game.Opponent, page.ThemTeam);
        Assert.Equal(HomeViewModel.WinChance(s, game), page.WinShare);
        Assert.Equal(5, page.Fives.Count);
        Assert.Equal(5, page.Fives.Select(f => f.Them).Distinct().Count());
        Assert.Equal(page.Fives.Count(f => f.Grade == "MISMATCH") == 0, page.MismatchLine == "No man of yours is outmatched");
        Assert.Equal(4, page.Plan.Count); Assert.InRange(page.Keys.Count, 1, 3);
        for (int i = 0; i < 300 && page.Tiles[^1].Value == "Projecting…"; i++) { await Task.Delay(50); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); }
        Assert.Matches(@"^([+-]\d+\.\d net|About even)$", page.Tiles[^1].Value);
        _out.WriteLine($"{tag}: {page.Brand!.Text} | {page.CompName} | {page.CompSub} | {page.RoundMark} | big {page.Big} {page.BigTitle} {page.BigTag} {page.Holiday}");
        _out.WriteLine($"{tag}: {page.UsName} ({page.UsRecord}) {page.UsChance} v {page.ThemChance} {page.ThemName} ({page.ThemRecord}) | {page.When} | {page.Venue}");
        _out.WriteLine($"{tag}: {string.Join(" | ", page.Tiles.Select(t => $"{t.Label} {t.Value} ({t.Sub})"))} | {page.MismatchLine} | {page.TheirTitle}: {string.Join(", ", page.TheirPlan)}");
        _out.WriteLine($"{tag}: {string.Join(" | ", page.Keys.Select(k => k.Icon + k.Text))}");

        var problems = new List<string>();
        foreach (var (width, scale, guide) in new[] { (1480, 1.0, true), (1480, 1.0, false), (1280, 1.0, true), (1280, 1.3, true) })
        {
            window.Width = width; window.ApplyScale(scale); ((MainViewModel)window.DataContext!).Guide.On = guide; Settle(window);
            var view = window.GetVisualDescendants().OfType<PreGameView>().First(v => v.IsEffectivelyVisible);
            Assert.True(view.FindControl<Button>("WatchButton")!.IsEffectivelyVisible);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run353-{tag}-{width}-{scale * 100:0}-{(guide ? "a" : "n")}.png"));
            }
            foreach (var pr in LayoutCheck.Scan(window).Where(x => x.Kind is not "on a chart")) problems.Add($"{tag} {width}px {scale:P0} | {pr}");
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    private static async Task Run(Func<MainWindow, Task> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            window = new MainWindow { DataContext = new MainViewModel(), Width = 1480, Height = 900 };
            window.Show();
            await body(window);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }
}
