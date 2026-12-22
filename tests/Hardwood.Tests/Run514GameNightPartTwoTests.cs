using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 514, broadcast package item (3), game night part 2 (notebook note <c>danny-broadcast-graphics-dec22</c>): the score
/// bug's pop-ups (a player's line at 20, a run, a made three, a milestone), the scores ticker on the disc court (the day's other
/// games at your game's point), the team-colour replay wipe and the halftime comparison with both shot charts. All read from
/// the plays and box scores the engine kept; none of it holds the game.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run514GameNightPartTwoTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_watched_half_pops_under_the_bug_ticks_the_other_scores_and_opens_on_the_halftime_comparison()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run514-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = GameNightBoard.Motion;
        GameNightBoard.Motion = false;
        MainWindow? window = null;
        var problems = new List<string>();
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Snap(string name) { if (dir != null) { Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            void Scan(string where) { foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{where}: {p}"); }

            int guard = 0;
            while ((s.MyGames().Count(g => g.Played) < 2 || !s.HumanPlaysToday) && guard++ < 120) s.AdvanceDay();
            vm.AfterTick();
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played);
            vm.CurrentPage = live;
            Settle();

            // Before the tip the ticker names the day's other NBA games.
            Assert.True(live.HasCourtTicker, "no other games on the ticker");
            Assert.Equal("AROUND THE LEAGUE", live.CourtTickerLabel);
            Assert.Matches(@"^[A-Z]{2,4} at [A-Z]{2,4}", live.CourtTickerText);
            Assert.DoesNotContain(game!.Result.Home.Team.Abbreviation, live.CourtTickerText);

            live.SkipBoardsCommand.Execute(null);
            Assert.True(live.PauseAtBreaks);
            // Play the first half a possession at a time (each pop-up shows when its possession has played out).
            guard = 0;
            while (!live.ShowBreak && guard++ < 400) { live.StepOne(); Settle(); }
            Assert.True(live.ShowBreak, "no break");
            // The first quarter's break: the ticker now has the others at the end of Q1.
            Assert.Contains("END Q1:", live.CourtTickerText);
            guard = 0;
            while (!live.HalfUp && guard++ < 400) { live.StepOne(); Settle(); }

            // Pop-ups came, each about one side, and a run or a milestone asked for the wipe.
            Assert.NotEmpty(live.PopsForTest);
            Assert.Contains(live.PopsForTest, p => p.Kind == BugPopKind.Three);
            Assert.All(live.PopsForTest, p => Assert.False(string.IsNullOrWhiteSpace(p.Head)));
            Assert.All(live.PopsForTest.Where(p => p.Kind == BugPopKind.Three), p => Assert.Matches(@"^\d+ of \d+ from deep tonight · \d+ points?$", p.Sub));
            Assert.All(live.PopsForTest.Where(p => p.Kind == BugPopKind.Run), p => Assert.Matches(@"^\d+-0 RUN$", p.Kicker));
            Assert.Equal(live.PopsForTest.Count(p => p.Kind is BugPopKind.Run or BugPopKind.Milestone), live.WipeTick);
            Assert.False(live.PopUp);   // a board clears it

            // Halftime: the comparison over the desk, which waits quietly behind it.
            Assert.True(live.HalfUp);
            Assert.True(live.BoardUp);
            Assert.False(live.BreakVisible);
            Assert.True(live.DeskUp);
            Assert.True(live.HalftimeReel!.Left);
            var half = live.GameNight!;
            Assert.True(half.OnHalf);
            Assert.True(half.Wipes);
            Assert.False(half.CanNext); Assert.False(half.CanBack);
            Assert.Equal("", half.Step);
            var r = game.Result;
            Assert.Equal(r.Home.PointsByPeriod.Take(2).Sum(), half.HomeScore);
            Assert.Equal(r.Away.PointsByPeriod.Take(2).Sum(), half.AwayScore);
            Assert.Equal(r.Home.Points, half.HomeScore);
            Assert.Equal(new[] { "FIELD GOALS", "THREE-POINTERS", "FREE THROWS", "REBOUNDS", "ASSISTS", "TURNOVERS" }, half.Compare.Select(c => c.Label));
            Assert.Equal($"{r.Home.ThreePM}-{r.Home.ThreePA}", half.Compare[1].Home);
            Assert.Equal(r.Home.FGA, half.HomeZoneAttempts.Sum());
            Assert.Equal(r.Away.FGM, half.AwayZoneMakes.Sum());
            Assert.StartsWith("At the rim ", half.HomeShots);
            Assert.True(half.Home.HasKey && half.Away.HasKey);
            var board = window.GetVisualDescendants().OfType<GameNightBoard>().Single();
            Assert.True(board.IsEffectivelyVisible);
            Assert.Equal(2, board.GetVisualDescendants().OfType<Hardwood.Desktop.Controls.ShotChart>().Count(c => c.IsEffectivelyVisible));
            Assert.Contains("HALF:", live.CourtTickerText);
            Scan("halftime board");
            Snap("run514-halftime.png");
            window.Width = 1280; window.ApplyScale(1.3); Settle();
            Scan("halftime board 1280/130%");
            window.Width = 1480; window.ApplyScale(1.0); Settle();

            // To the halftime show, which now speaks; then the second half from the desk.
            live.ToHalftimeShowCommand.Execute(null); Settle();
            Assert.False(live.HalfUp);
            Assert.False(live.BoardUp);
            Assert.True(live.BreakVisible);
            Assert.False(live.HalftimeReel!.Left);
            live.PlayPause();
            Assert.True(live.Running);
            live.PlayPause();

            // A pop-up on screen, then the final: the final board clears it.
            live.ShowPop(new BugPop(BugPopKind.Stat, true, "PLAYER STAT", "TATUM", "20 PTS · 6 REB · 3 AST · 8-14 FG"));
            Settle();
            Assert.True(live.PopUp);
            Assert.Equal(1, live.PopOpacity);
            Assert.Equal(GameNightViewModel.Colours(r.Home.Team).Fill.ToString(), live.PopFill.ToString());
            Snap("run514-pop.png");
            Scan("pop-up");
            live.SimToEnd(); Settle();
            Assert.False(live.PopUp);
            Assert.True(live.FinalUp);
            Assert.True(live.GameNight!.Wipes);
            Assert.StartsWith("FINAL", live.CourtTickerText);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT") is { Length: > 0 } rep) File.WriteAllLines(rep, problems);
            Assert.Empty(problems);
        }
        finally
        {
            GameNightBoard.Motion = oldMotion;
            window?.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Second_half_from_the_board_plays_on_and_a_quieter_pop_waits_its_turn()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run514b-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        try
        {
            AppSettings.Use(new AppSettings { AutoPortraits = false });
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
            var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "OKC").Id, path);
            var vm = new MainViewModel();
            vm.AttachSession(s);
            var game = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam), s.League.Rules, 9, s.Today);
            var live = new LiveGameViewModel(vm, game, new());
            Assert.False(live.HasCourtTicker);   // no other game played today: no ticker
            live.SkipBoardsCommand.Execute(null);
            int guard = 0;
            while (!live.HalfUp && guard++ < 800) live.StepOne();
            Assert.True(live.HalfUp);
            live.SecondHalfCommand.Execute(null);
            Assert.False(live.HalfUp);
            Assert.False(live.BoardUp);
            Assert.False(live.ShowBreak);
            Assert.True(live.Running);
            live.PlayPause();

            // A milestone isn't replaced by a three straight away; after the fresh spell it is; a bigger one always is.
            var t0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            var milestone = new BugPop(BugPopKind.Milestone, true, "30-POINT NIGHT", "A", "x");
            var three = new BugPop(BugPopKind.Three, false, "THREE", "B", "y");
            live.ShowPop(milestone, t0);
            live.ShowPop(three, t0.AddSeconds(1));
            Assert.Same(milestone, live.Pop);
            live.ShowPop(three, t0.AddSeconds(2));
            Assert.Same(three, live.Pop);
            var run = new BugPop(BugPopKind.Run, true, "8-0 RUN", "C", "z");
            int wipes = live.WipeTick;
            live.ShowPop(run, t0.AddSeconds(2.2));
            Assert.Same(run, live.Pop);
            Assert.Equal(wipes + 1, live.WipeTick);
        }
        finally
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }

    private static Team T(int id, string abbr) => new() { Id = id, City = "C" + id, Name = "N" + id, Abbreviation = abbr, Division = "D", PrimaryColor = "#0E6B45", SecondaryColor = "#F2C94C" };
    private static Player P(int id, string first, string last) => new() { Id = id, FirstName = first, LastName = last };

    [Fact]
    public void The_pops_read_the_plays_and_the_box_score()
    {
        var home = new TeamBox { Team = T(1, "BOS") };
        var away = new TeamBox { Team = T(2, "NYK") };
        var tatum = P(1, "Jayson", "Tatum"); var brunson = P(2, "Jalen", "Brunson");
        var lt = new PlayerLine { Player = tatum, Points = 17, FGM = 6, FGA = 11, ThreePM = 2, ThreePA = 5, DReb = 6, Assists = 3 };
        var lb = new PlayerLine { Player = brunson, Points = 12 };
        home.Lines.Add(lt); away.Lines.Add(lb);
        var pops = new BugPops();

        // A made three that takes Tatum to 20: the player's line beats the three.
        lt.Points = 20; lt.FGM = 7; lt.FGA = 12; lt.ThreePM = 3; lt.ThreePA = 6;
        var e1 = new PlayEvent(1, 500, PlayKind.Shot, true, tatum, null, ShotZone.AboveBreakThree, true, 3, 0);
        var p1 = pops.For(new[] { e1 }, home, away, 0, 0)!;
        Assert.Equal(BugPopKind.Stat, p1.Kind);
        Assert.Equal("TATUM", p1.Head);
        Assert.Equal("20 PTS · 6 REB · 3 AST · 7-12 FG", p1.Sub);
        Assert.True(p1.Home);

        // The next three is a three (he has had his 20 pop).
        lt.Points = 23; lt.FGM = 8; lt.FGA = 13; lt.ThreePM = 4; lt.ThreePA = 7;
        var e2 = new PlayEvent(1, 480, PlayKind.Shot, true, tatum, null, ShotZone.CornerThree, true, 6, 0);
        var p2 = pops.For(new[] { e2 }, home, away, 3, 0)!;
        Assert.Equal(BugPopKind.Three, p2.Kind);
        Assert.Equal("4 of 7 from deep tonight · 23 points", p2.Sub);

        // Two more: 8-0 is a run (it beats the three on the same trip).
        lt.Points = 25; lt.FGM = 9; lt.FGA = 14;
        var e3 = new PlayEvent(1, 460, PlayKind.Shot, true, tatum, null, ShotZone.Rim, true, 8, 0);
        var p3 = pops.For(new[] { e3 }, home, away, 6, 0)!;
        Assert.Equal(BugPopKind.Run, p3.Kind);
        Assert.Equal("8-0 RUN", p3.Kicker);
        Assert.Equal("8 unanswered · BOS 8, NYK 0", p3.Sub);
        // 10-0 isn't called again (next at 12).
        var e4 = new PlayEvent(1, 440, PlayKind.Shot, true, tatum, null, ShotZone.Rim, true, 10, 0);
        lt.Points = 27;
        Assert.Null(pops.For(new[] { e4 }, home, away, 8, 0));

        // 30 is a milestone; it covers the 20 for a man who jumps past both.
        lt.Points = 30;
        var e5 = new PlayEvent(1, 420, PlayKind.FreeThrow, true, tatum, null, ShotZone.Rim, true, 13, 0);
        var p5 = pops.For(new[] { e5 }, home, away, 10, 0)!;
        Assert.Equal(BugPopKind.Milestone, p5.Kind);
        Assert.Equal("30-POINT NIGHT", p5.Kicker);

        // The away side answers: a run resets, and a career mark in reach tonight is a milestone.
        lb.Points = 14;
        pops.Watch = new[] { new CareerMark(2, "Jalen Brunson", "points", 10_000, 9_987) };
        var e6 = new PlayEvent(1, 400, PlayKind.Shot, false, brunson, null, ShotZone.ShortMid, true, 13, 2);
        var p6 = pops.For(new[] { e6 }, home, away, 13, 0)!;
        Assert.Equal(BugPopKind.Milestone, p6.Kind);
        Assert.False(p6.Home);
        Assert.Equal("10,000 CAREER POINTS", p6.Head);
        Assert.Equal("Jalen Brunson", p6.Sub);
        Assert.Null(pops.For(Array.Empty<PlayEvent>(), home, away, 13, 2));

        // Review: a 20-point line that loses to a run on the same trip isn't used up; it shows the next time he scores.
        var h2 = new TeamBox { Team = T(3, "MIA") }; var a2 = new TeamBox { Team = T(4, "ORL") };
        var butler = P(3, "Jimmy", "Butler");
        var lj = new PlayerLine { Player = butler, Points = 20, FGM = 8, FGA = 12 };
        h2.Lines.Add(lj); a2.Lines.Add(new PlayerLine { Player = P(4, "P", "Banchero") });
        var fresh = new BugPops();
        var run8 = fresh.For(new[] { new PlayEvent(1, 300, PlayKind.Shot, true, butler, null, ShotZone.Rim, true, 8, 0) }, h2, a2, 0, 0)!;
        Assert.Equal(BugPopKind.Run, run8.Kind);
        lj.Points = 22;
        var later = fresh.For(new[] { new PlayEvent(1, 280, PlayKind.Shot, true, butler, null, ShotZone.Rim, true, 10, 0) }, h2, a2, 8, 0)!;
        Assert.Equal(BugPopKind.Stat, later.Kind);
        Assert.Equal("BUTLER", later.Head);
    }

    [Fact]
    public void The_ticker_shows_the_other_games_at_your_point()
    {
        var r = new GameResult { Home = new TeamBox { Team = T(1, "SAS") }, Away = new TeamBox { Team = T(2, "NOP") }, Periods = 4 };
        r.Home.Lines.Add(new PlayerLine { Player = P(1, "A", "B"), Points = 101 });
        r.Away.Lines.Add(new PlayerLine { Player = P(2, "C", "D"), Points = 95 });
        r.Home.PointsByPeriod = new[] { 25, 20, 31, 25 };
        r.Away.PointsByPeriod = new[] { 27, 22, 18, 28 };
        Assert.Equal("NOP at SAS", GameSession.TickerItem(r, 0, false));
        Assert.Equal("END Q1: NOP 27, SAS 25", GameSession.TickerItem(r, 1, false));
        Assert.Equal("HALF: NOP 49, SAS 45", GameSession.TickerItem(r, 2, false));
        Assert.Equal("END Q3: NOP 67, SAS 76", GameSession.TickerItem(r, 3, false));
        Assert.Equal("FINAL: NOP 95, SAS 101", GameSession.TickerItem(r, 3, true));
        r.Periods = 2; r.Home.PointsByPeriod = new[] { 45, 56 }; r.Away.PointsByPeriod = new[] { 49, 46 };
        Assert.Equal("HALF: NOP 49, SAS 45", GameSession.TickerItem(r, 1, false));

        // The halftime rows: the better side in gold; fewer turnovers is better.
        var rows = GameNightViewModel.CompareRows(r.Home, r.Away);
        var to = GameNightViewModel.Row("TURNOVERS", "6", "9", 6, 9, true);
        Assert.Equal(GameNightViewModel.Gold, to.HomeInk);
        Assert.Equal(1, to.HomeBar);
        var level = GameNightViewModel.Row("ASSISTS", "10", "10", 10, 10, false);
        Assert.NotEqual(GameNightViewModel.Gold, level.HomeInk);
        Assert.NotEqual(GameNightViewModel.Gold, level.AwayInk);
        Assert.Equal(6, rows.Count);
    }
}
