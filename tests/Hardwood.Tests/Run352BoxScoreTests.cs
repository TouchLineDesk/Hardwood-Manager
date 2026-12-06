using System.IO.Compression;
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

/// <summary>
/// Run 352 (queue item 7, Danny's match-night mock-up, "Box score" artboard approved Dec 5): the box score as drawn. The
/// final in a broadcast banner, the player of the game and what the game changed, a fixed-width player table per team with
/// a match rating, what decided it, team stats and your calls; it fits at 1480, 1280 and 1280/130%.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run352BoxScoreTests
{
    private readonly ITestOutputHelper _out;
    public Run352BoxScoreTests(ITestOutputHelper output) => _out = output;

    private static PlayerLine Line(int pts, int fgm, int fga, int reb, int ast, int tov, double min, int pm) =>
        new() { Player = new Player { FirstName = "Test", LastName = "Player" }, Seconds = min * 60, Points = pts, FGM = fgm, FGA = fga, DReb = reb, Assists = ast, Turnovers = tov, PlusMinus = pm };

    [Fact]
    public void The_match_rating_reads_an_ordinary_night_as_about_six()
    {
        double ordinary = BoxScoreViewModel.MatchRating(Line(12, 5, 11, 4, 2, 1, 30, 0));
        double big = BoxScoreViewModel.MatchRating(Line(31, 12, 20, 9, 5, 2, 36, 12));
        double poor = BoxScoreViewModel.MatchRating(Line(2, 1, 9, 2, 0, 4, 28, -15));
        _out.WriteLine($"ordinary {ordinary}, big {big}, poor {poor}");
        Assert.InRange(ordinary, 5.5, 7.0);
        Assert.InRange(big, 8.0, 10.0);
        Assert.InRange(poor, 1.0, 5.0);
        Assert.Equal(0, BoxScoreViewModel.MatchRating(Line(0, 0, 0, 0, 0, 0, 0, 0)));
        Assert.Equal(10.0, BoxScoreViewModel.MatchRating(Line(70, 25, 30, 20, 10, 0, 40, 30)));
    }

    [AvaloniaFact]
    public void A_pro_box_score_is_drawn_as_the_mock_up()
    {
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS");
            start.NewGame();
            Assert.True(vm.Session != null, start.Status);
            var s = vm.Session!;
            vm.LiveGames = false;
            while (!s.MyGames().Any(g => g.Played && g.Result != null) && s.Today < new DateOnly(2026, 12, 1)) s.AdvanceDay();
            vm.AfterTick();
            var game = s.MyGames().Last(g => g.Played && g.Result != null);
            vm.ShowBoxScore(game.Result!); Settle(window);
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Check(box, s, game, window, "pro");
        });
    }

    [AvaloniaFact]
    public void A_college_box_score_is_drawn_as_the_mock_up()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run352-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", CollegeSaveCompatibilityTests.LaunchFixtureName)), CompressionMode.Decompress))
        using (var dst = File.Create(path)) src.CopyTo(dst);
        Run(window =>
        {
            var vm = (MainViewModel)window.DataContext!;
            vm.AttachSession(GameSession.Load(path));
            var s = vm.Session!;
            vm.LiveGames = false;
            int played = s.MyGames().Count(g => g.Played);
            for (int i = 0; i < 120 && s.MyGames().Count(g => g.Played && g.Result != null && g.Result.Home.Lines.Count > 0) <= played; i++) s.AdvanceDay();
            vm.AfterTick();
            var game = s.MyGames().Last(g => g.Played && g.Result != null);
            vm.ShowBoxScore(game.Result!); Settle(window);
            var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
            Check(box, s, game, window, "college");
        });
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    private void Check(BoxScoreViewModel box, GameSession s, MyGame game, MainWindow window, string tag)
    {
        var r = game.Result!;
        // Your side, told from your side; your latest game, so the "after" tiles are there.
        Assert.NotNull(box.Mine);
        Assert.Same(s.HumanTeam, box.Us.Team);
        Assert.True(box.IsLatestMine);
        Assert.Equal(new[] { "STANDINGS", s.InCollege ? "AD APPROVAL" : "BOARD APPROVAL", "INJURIES", "NEXT" }, box.AfterTiles.Select(t => t.Label));
        Assert.EndsWith("· FINAL", box.SlotLine);
        Assert.Equal((s.InCollege ? "COLLEGE BASKETBALL" : game.Competition.ToUpperInvariant()) + " · FINAL", box.SlotLine);
        Assert.Matches(@" · game \d+ of \d+$", box.StageLine);
        Assert.True(box.HasQuarters);
        Assert.StartsWith(game.Stage, box.StageLine);
        Assert.Matches(@"^[WL] · now \d+-\d+$", box.AwayResult);
        // The quarter grid adds up to the score.
        Assert.Equal(r.Home.Points, box.HomeQuarters.Sum(c => int.TryParse(c.V, out int v) ? v : -1000));
        Assert.Equal(r.Away.Points, box.AwayQuarters.Sum(c => int.TryParse(c.V, out int v) ? v : -1000));
        // The table: your players first, starters before the bench, then the team row; the game-high in gold.
        Assert.Equal(box.Us.Team.FullName, box.TeamTabs[0].Label);
        Assert.True(box.TeamTabs[0].Selected);
        var played = box.Us.Lines.Where(l => l.Seconds > 0).ToList();
        Assert.Equal(played.Count + 1, box.TableRows.Count);
        Assert.True(box.TableRows[^1].IsTotals);
        Assert.Equal(box.Us.Points.ToString(), box.TableRows[^1].Cells[1].V);
        var rows = box.TableRows.Take(played.Count).ToList();
        Assert.All(rows.TakeWhile(x => x.Sub.Contains("starter")), x => Assert.Contains("starter", x.Sub));
        int best = r.Home.Lines.Concat(r.Away.Lines).Max(l => l.Points);   // the game-high, either side
        Assert.Equal(played.Max(l => l.Points) == best, rows.Any(x => x.Cells[1].V == best.ToString() && x.Cells[1].Fg == BoxScoreViewModel.Gold));
        Assert.All(rows.Where(x => x.Cells[1].V != best.ToString()), x => Assert.NotSame(BoxScoreViewModel.Gold, x.Cells[1].Fg));
        Assert.Equal(BoxScoreViewModel.Columns.Count, rows[0].Cells.Count);
        // The other side's tab.
        box.TeamTabs[1].Pick.Execute(null);
        Assert.True(box.TeamTabs[1].Selected);
        Assert.Equal(box.Them.Points.ToString(), box.TableRows[^1].Cells[1].V);
        box.TeamTabs[0].Pick.Execute(null);
        // The right column.
        Assert.InRange(box.Story.Count, 1, 3);
        Assert.Equal(8, box.StatRows.Count);
        Assert.True(box.HasPotg);
        // Another club's game: told from the winner, no "after" tiles, plain W/L.
        var other = s.Results.Values.FirstOrDefault(x => x.Home.Team != s.HumanTeam && x.Away.Team != s.HumanTeam && x.Home.Lines.Count > 0);
        if (other != null)
        {
            var ob = new BoxScoreViewModel((MainViewModel)window.DataContext!, other);
            Assert.Null(ob.Mine);
            Assert.False(ob.IsLatestMine);
            Assert.Empty(ob.AfterTiles);
            Assert.Same(other.Winner, ob.Us);
            Assert.Matches("^[WL]$", ob.HomeResult);
            Assert.Empty(ob.Calls);
        }
        // A game kept only as a score (rebuilt from a save): no quarter grid, no table, stats or story; a note says why.
        var bare = new GameResult
        {
            Home = new TeamBox { Team = r.Home.Team, FixedPoints = 104 }, Away = new TeamBox { Team = r.Away.Team, FixedPoints = 99 }, Date = r.Date,
        };
        var bb = new BoxScoreViewModel((MainViewModel)window.DataContext!, bare);
        Assert.False(bb.HasQuarters); Assert.False(bb.HasLines); Assert.True(bb.NoLines);
        Assert.Empty(bb.Story); Assert.Empty(bb.StatRows); Assert.False(bb.HasPotg);
        Assert.Equal("104", bb.HomeScore);

        _out.WriteLine($"{tag}: {r.Summary()} · {box.StageLine} · {string.Join(" | ", box.AfterTiles.Select(t => $"{t.Label} {t.Value} ({t.Sub})"))}");
        _out.WriteLine($"{tag}: decided: {string.Join(" | ", box.Story.Select(x => x.Icon + x.Text))}; calls: {string.Join(" | ", box.Calls.Select(x => x.Text))}");
        _out.WriteLine($"{tag}: groups " + string.Join(", ", s.MyGames().GroupBy(g => (g.Competition, g.Stage, g.Group)).Select(g => $"{g.Key}={g.Count()}")));
        _out.WriteLine($"{tag}: POTG {box.PotgName} {box.PotgLine} {box.PotgRating}");

        // It fits at three sizes: no cut text inside the page.
        var problems = new List<string>();
        foreach (var (width, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
        {
            window.Width = width; window.ApplyScale(scale); Settle(window);
            var view = window.GetVisualDescendants().OfType<BoxScoreView>().First(v => v.DataContext == box && v.IsEffectivelyVisible);
            var cont = view.FindControl<Button>("ContinueButton")!;
            Assert.True(cont.IsEffectivelyVisible);
            if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
                using var frame = window.CaptureRenderedFrame();
                frame?.Save(Path.Combine(dir, $"run352-box-{tag}-{width}-{scale * 100:0}.png"));
            }
            var mine = view.GetVisualDescendants().OfType<TextBlock>().Where(t => !string.IsNullOrEmpty(t.Text)).Select(t => t.Text).ToHashSet();
            foreach (var pr in LayoutCheck.Scan(window).Where(x => x.Kind is not ("overlaps" or "on a chart") && mine.Contains(x.Text))) problems.Add($"{width}px {scale:P0} | {pr}");
        }
        window.ApplyScale(1.0); window.Width = 1480; Settle(window);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    private static void Run(Action<MainWindow> body)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            body(window);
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
        for (int i = 0; i < 4; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
