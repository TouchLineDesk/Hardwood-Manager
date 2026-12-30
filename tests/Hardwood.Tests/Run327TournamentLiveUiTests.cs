using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.International;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>N3b (run 327): with Watch games on, a Continue in your nation's summer tournament opens the game live on the 2D
/// court (the tournament's floor); the live page's Continue keeps it and shows the box score; the International page's card
/// shows the group, your result and the next game; the top bar keeps the Watch box and one row; it all fits at 1480, 1280 and
/// 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run327TournamentLiveUiTests
{
    private readonly ITestOutputHelper _out;
    public Run327TournamentLiveUiTests(ITestOutputHelper output) => _out = output;

    [AvaloniaFact]
    public void Your_world_cup_game_plays_live_and_the_card_follows()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        string savePath = Path.Combine(Path.GetTempPath(), $"hw-run327-ui-{Guid.NewGuid():N}.hwsave");
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = savePath;
            start.SeedText = "31";
            start.PlayLeague = StartViewModel.CollegeChoice;
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!;
            while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay();
            Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 400) s.AdvanceDay();
            while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 1200) s.AdvanceOffseason();
            var nation = WorldCup.Play(s, 2027)!.Teams[3];
            var job = s.NationalJobState;
            job.Code = nation.Code; job.Name = nation.Name; job.Picks.Clear(); job.Setup = null; job.Games.Clear();
            (job.EventTwelves ??= new())["U192027"] = new(); // run 430: the U19 World Cup's call-up counts as named (this test is the World Cup's)
            foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption);   // run 380: a question would hold the game (run 343)
            vm.AfterTick(); Settle(window);
            Assert.False(vm.ShowWatch); // free agency: no game of yours to watch

            Press(vm); // the opener
            Settle(window);
            Assert.IsType<InboxViewModel>(vm.CurrentPage);
            Assert.True(vm.ShowWatch);
            Assert.True(vm.LiveGames);
            var day = s.SummerNextGameDay!.Value;

            // Run 366: the tournament's call-up comes first: Continue opens it until the twelve is confirmed.
            Assert.Equal("Pick twelve first", vm.ContinueText);
            Press(vm);
            var calls = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(calls.Picking);
            Check(window, "summer call-up", problems);
            calls.AssistantTwelveCommand.Execute(null); calls.ConfirmTwelveCommand.Execute(null);
            Assert.Equal($"Play {day:MMM d}", vm.ContinueText);

            Press(vm); // the first game: its Pre-game page (run 587), then live
            Assert.True(Assert.IsType<PreGameViewModel>(vm.CurrentPage).ForNation);
            Press(vm);
            Settle(window);
            var live = Assert.IsType<LiveGameViewModel>(vm.CurrentPage);
            Assert.True(live.IsNationalGame);
            Assert.Equal(nation.Code, live.Us.Abbreviation);
            Assert.Equal(day, s.Today);
            Assert.True(vm.InLiveGame);
            Assert.Equal(day.ToString("ddd, MMM d yyyy"), vm.DateText);
            Assert.StartsWith("Welcome to the World Cup 2027: ", live.Commentary);
            Check(window, "live", problems);
            vm.RefreshHeader();
            Assert.True(vm.InLiveGame); // a header refresh mid-game doesn't end it

            live.Continue(); // the result: kept, saved, the box score
            Settle(window);
            // H440 (run 374): your nation's box score is told from your side, with the tournament, the round and its tiles.
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Assert.Equal(nation.Code, box.Mine?.Team.Abbreviation);
            _out.WriteLine($"{box.SlotLine} | {box.StageLine} | {string.Join(" | ", box.AfterTiles.Select(t => $"{t.Label}: {t.Value}, {t.Sub}"))}");
            Assert.StartsWith("WORLD CUP 2027", box.SlotLine);
            Assert.StartsWith("Group ", box.StageLine);
            Assert.Equal(new[] { "TOURNAMENT", "INJURIES", "NEXT" }, box.AfterTiles.Select(t => t.Label));
            Assert.Equal(box.Mine == box.Result.Winner ? "1-0" : "0-1", box.AfterTiles[0].Value);
            Assert.StartsWith("v ", box.AfterTiles[2].Value);
            Check(window, "box score", problems);
            Assert.False(vm.InLiveGame);
            var g = Assert.Single(job.Games);
            Assert.True(g.Live);
            Assert.True(s.InSummerTournament);
            _out.WriteLine($"{vm.PhaseText} | {vm.ContinueText} | {s.Inbox[0].Title}");
            Assert.Equal($"Play {s.SummerNextGameDay:MMM d}", vm.ContinueText);

            vm.Navigate("International");
            Settle(window);
            var intl = Assert.IsType<InternationalViewModel>(vm.CurrentPage);
            Assert.True(intl.HasSummer);
            Assert.Equal(4, intl.SummerTable.Count);
            var res = Assert.Single(intl.SummerResults);
            Assert.True(res.Live);
            Assert.StartsWith("Next: ", intl.SummerNext);
            _out.WriteLine($"{intl.SummerTitle} | {intl.SummerGroup} | {intl.SummerNext} | {res.Letter} {res.Score} {res.Opponent}");
            Check(window, "international", problems);

            // Watch games off: the assistant plays the next game (the result in the Inbox, as in N3a).
            vm.LiveGames = false;
            Press(vm);
            Settle(window);
            Assert.IsType<InboxViewModel>(vm.CurrentPage);
            Assert.Equal(2, job.Games.Count);
            Assert.False(job.Games[^1].Live);
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(savePath); } catch { }
        }
    }

    private static void Press(MainViewModel vm)
    {
        var task = vm.ContinueCommand.ExecuteAsync(null);
        for (int i = 0; i < 100_000 && !task.IsCompleted; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); Thread.Sleep(1); }
        Assert.True(task.IsCompleted);
    }

    private static void Check(MainWindow window, string label, List<string> problems)
    {
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale);
            Settle(window);
            foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} {label} | {p}");
            if (window.TopBarStacked) problems.Add($"{width}px {scale:P0} {label} | the top bar wrapped to two rows {window.TopBarWidths}");
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
            {
                Directory.CreateDirectory(shots);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(shots, $"run327-{label}-{width}-{scale * 100:0}.png"));
            }
        }
        window.ApplyScale(1.0); window.Width = 1480;
        Settle(window);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
