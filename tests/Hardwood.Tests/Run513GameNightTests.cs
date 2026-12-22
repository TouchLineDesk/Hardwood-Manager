using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 513, broadcast package item (3), game night, first half (notebook note <c>danny-broadcast-graphics-dec22</c>): before
/// the tip a watched club game opens on the tale of the tape and the two starting fives (the shirt number as the hero, no
/// faces), and at the horn on the final with the player of the game, the stretch that decided it, the other side's best and
/// what's next. The boards never hold the game: Play, Step or Sim to end takes the pregame away, Continue works from the
/// final, and the postgame desk waits quietly behind it. National games and "skip the shows" get no boards.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run513GameNightTests
{
    private static readonly string[] RealNetworks = { "ESPN", "ABC", "TNT", "NBA TV", "NBC", "Peacock", "Amazon", "FOX", "CBS" };

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_watched_game_opens_on_the_tape_and_the_fives_and_closes_on_the_final()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run513-{Guid.NewGuid():N}.hwsave");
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

            // A few games in, so the tape has a season to read.
            int guard = 0;
            while ((s.MyGames().Count(g => g.Played) < 4 || !s.HumanPlaysToday) && guard++ < 120) s.AdvanceDay();
            vm.AfterTick();
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played);
            vm.CurrentPage = live;
            Settle();

            // Before the tip: the tale of the tape over the court.
            Assert.True(live.PregameUp);
            Assert.True(live.BoardUp);
            var night = live.GameNight!;
            Assert.True(night.OnTape);
            Assert.Equal("1 of 3", night.Step);
            var board = window.GetVisualDescendants().OfType<GameNightBoard>().Single();
            Assert.True(board.IsEffectivelyVisible);
            Assert.Equal(game!.Result.Home.Team, night.Home.Team);
            Assert.Equal(game.Result.Away.Team, night.Away.Team);
            Assert.StartsWith("HOME · ", night.Home.Kicker);   // with the record
            Assert.StartsWith("AWAY · ", night.Away.Kicker);
            Assert.True(night.Rows.Count >= 4, string.Join(", ", night.Rows.Select(r => r.Label)));
            Assert.Contains(night.Rows, r => r.Label == "POINTS SCORED" && r.HasBars);
            // No bar below zero (run 516: only when a side is below zero; the seed's world can put both above).
            Assert.DoesNotContain(night.Rows, r => r.Label == "POINT DIFFERENTIAL" && r.HasBars && (r.Home.StartsWith("-") || r.Away.StartsWith("-")));
            Assert.Contains("points a night", night.Home.Key);
            // Lower is better on points allowed: the side in gold gets the long bar.
            var allowed = night.Rows.Single(r => r.Label == "POINTS ALLOWED");
            if (allowed.HomeInk == GameNightViewModel.Gold) Assert.Equal(1, allowed.HomeBar);
            if (allowed.AwayInk == GameNightViewModel.Gold) Assert.Equal(1, allowed.AwayBar);
            Assert.Equal($"KEY FOR {night.Home.Name}", night.Home.KeyTitle);
            Scan("tape");
            Snap("run513-tape.png");

            // The fives: the engine's starters, shirt numbers as the hero, the season line, no faces.
            night.NextCommand.Execute(null); Settle();
            Assert.True(night.OnFive);
            Assert.Equal(night.Away, night.Side);
            Assert.Equal(game.AwayOnCourt.Select(p => p.Id), night.Away.Five.Select(c => c.Player.Id));
            Assert.All(night.Away.Five, c => Assert.Matches(@"^\d+$", c.Number));
            Assert.All(night.Away.Five, c => Assert.Contains(c.Position, new[] { "GUARD", "FORWARD", "CENTER" }));
            Assert.All(night.Away.Five, c => Assert.Contains(" pts · ", c.Line));
            Assert.All(night.Away.Five, c => Assert.Matches(@"^\d'\d+"" · age \d+$", c.Bio));
            Assert.Empty(board.GetVisualDescendants().OfType<Hardwood.Desktop.Controls.Avatar>());
            Scan("away five");
            Snap("run513-away-five.png");
            night.NextCommand.Execute(null); Settle();
            Assert.Equal(night.Home, night.Side);
            Assert.False(night.CanNext);
            Assert.Equal(game.HomeOnCourt.Select(p => p.Id), night.Home.Five.Select(c => c.Player.Id));
            Assert.Equal(night.Home.Team == s.HumanTeam ? "Coach: you" : night.Home.Coach, night.Home.Coach);
            Scan("home five");
            Snap("run513-home-five.png");
            night.BackCommand.Execute(null);
            Assert.Equal(night.Away, night.Side);

            // At the 130% text size and 1280 px the board scales with the room, so nothing is cut.
            window.Width = 1280; window.ApplyScale(1.3); Settle();
            Scan("away five 1280/130%");
            night.BackCommand.Execute(null); Settle();
            Scan("tape 1280/130%");
            window.Width = 1480; window.ApplyScale(1.0); Settle();

            // Tip off: the boards go and the game runs.
            live.TipOffCommand.Execute(null); Settle();
            Assert.False(live.PregameUp);
            Assert.False(live.BoardUp);
            Assert.True(live.Running);
            live.PlayPause();

            // The horn: the final over the desk, which waits behind it, quiet.
            live.SimToEnd(); Settle();
            Assert.True(live.FinalUp);
            Assert.True(live.BoardUp);
            Assert.True(live.ShowBreak);
            Assert.False(live.BreakVisible);
            Assert.True(live.DeskUp);
            Assert.True(live.HalftimeReel!.Left);
            var fin = live.GameNight!;
            Assert.True(fin.OnFinal);
            Assert.False(fin.CanNext); Assert.False(fin.CanBack);
            var r = game.Result;
            Assert.Equal(r.Home.Points, fin.HomeScore);
            Assert.Equal(r.Away.Points, fin.AwayScore);
            Assert.StartsWith("FINAL", fin.FinalWord);
            bool homeWon = r.Home.Points > r.Away.Points;
            Assert.Equal(homeWon ? "HOME · WIN" : "HOME", fin.Home.Kicker);
            Assert.Equal(homeWon ? "AWAY" : "AWAY · WIN", fin.Away.Kicker);
            Assert.Equal(homeWon ? 0.55 : 1, fin.AwayScoreOpacity);
            var potg = PostgameDesk.PlayerOfTheGame(r)!.Value;
            Assert.Equal(potg.Line.Player.Name.ToUpperInvariant(), fin.PotgName);
            Assert.Equal(potg.Line.Points.ToString(), fin.PotgStats[0].Value);
            Assert.Equal(4, fin.PotgStats.Count);
            Assert.Equal("THE DIFFERENCE", fin.Notes[0].Kicker);
            Assert.EndsWith($"won it by {Math.Abs(r.Home.Points - r.Away.Points)}", fin.Notes[0].Sub);
            Assert.Contains(fin.Notes, n => n.Kicker.StartsWith("BEST FOR "));
            Assert.Contains(fin.Notes, n => n.Kicker == "NEXT");
            var words = string.Join(" ", new[] { fin.PotgName, fin.PotgSub }.Concat(fin.Notes.SelectMany(n => new[] { n.Kicker, n.Head, n.Sub })));
            Assert.DoesNotContain(RealNetworks, n => words.Contains(n));
            Scan("final");
            Snap("run513-final.png");

            // On to the postgame desk, which now speaks; Continue from there records the game as before.
            live.ToPostgameCommand.Execute(null); Settle();
            Assert.False(live.FinalUp);
            Assert.False(live.BoardUp);
            Assert.True(live.BreakVisible);
            Assert.False(live.HalftimeReel!.Left);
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
    public void Skipping_the_shows_skips_the_boards_and_Step_takes_the_pregame_away()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run513b-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
            var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "OKC").Id, path);
            var vm = new MainViewModel();
            vm.AttachSession(s);
            while (!s.HumanPlaysToday) s.AdvanceDay();

            AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
            var (game, played) = s.BeginLiveDay();
            var live = new LiveGameViewModel(vm, game!, played);
            Assert.False(live.PregameUp);
            Assert.False(live.BoardUp);
            live.SimToEnd();
            Assert.False(live.FinalUp);
            Assert.True(live.BreakVisible);   // the final card as before

            // With the shows on, a Step tips off past the boards.
            AppSettings.Use(new AppSettings { AutoPortraits = false });
            var game2 = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam), s.League.Rules, 7, s.Today);
            var live2 = new LiveGameViewModel(vm, game2, new());
            Assert.True(live2.PregameUp);
            live2.StepOne();
            Assert.False(live2.PregameUp);
            Assert.Null(live2.GameNight);
            // "Lineup & tactics": the boards go and the game waits at the tip.
            var game3 = new GameSimulator().StartLive(s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam), s.League.Rules, 8, s.Today);
            var live3 = new LiveGameViewModel(vm, game3, new());
            Assert.True(live3.BoardUp);
            live3.SkipBoardsCommand.Execute(null);
            Assert.False(live3.BoardUp);
            Assert.False(live3.Running);
            Assert.Equal(0, game3.Period);
        }
        finally
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f);
        }
    }

    [Fact]
    public void The_tape_measures_numbers_and_records_and_the_difference_names_the_period()
    {
        Assert.Equal(0.75, GameNightViewModel.Measure("6-2"));
        Assert.Equal(116.4, GameNightViewModel.Measure("116.4"));
        Assert.Equal(3.2, GameNightViewModel.Measure("+3.2"));
        Assert.Null(GameNightViewModel.Measure("W3"));
        Assert.Equal("GUARD", GameNightViewModel.PositionWord(Position.SG));
        Assert.Equal("CENTER", GameNightViewModel.PositionWord(Position.C));

        Team T(int id, string abbr, string name) => new() { Id = id, City = "C", Name = name, Abbreviation = abbr, Division = "D", PrimaryColor = "#0E6B45", SecondaryColor = "#F2C94C" };
        var r = new GameResult { Home = new TeamBox { Team = T(1, "BOS", "Harbor") }, Away = new TeamBox { Team = T(2, "BKN", "Bridges") }, Periods = 4 };
        r.Home.Lines.Add(new PlayerLine { Player = new Player { Id = 1, FirstName = "A", LastName = "B" }, Points = 101 });
        r.Away.Lines.Add(new PlayerLine { Player = new Player { Id = 2, FirstName = "C", LastName = "D" }, Points = 95 });
        r.Home.PointsByPeriod = new[] { 25, 20, 31, 25 };
        r.Away.PointsByPeriod = new[] { 27, 22, 18, 28 };
        var diff = GameNightViewModel.Difference(r)!;
        Assert.Equal("A 31-18 third quarter for BOS", diff.Head);
        Assert.Equal("Harbor won it by 6", diff.Sub);
        r.Periods = 2;
        Assert.Equal("second half", GameNightViewModel.PeriodWords(r, 2));
        Assert.Equal("overtime", GameNightViewModel.PeriodWords(r, 3));
        // A light club's fill gets dark ink.
        var (_, ink, _, _) = GameNightViewModel.Colours(new Team { Id = 3, City = "W", Name = "White", Abbreviation = "WHT", Division = "D", PrimaryColor = "#F4F4F4", SecondaryColor = "#111111" });
        Assert.NotEqual(Avalonia.Media.Brushes.White, ink);
    }
}
