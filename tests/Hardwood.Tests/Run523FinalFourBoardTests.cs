using Avalonia.VisualTree;
using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 523, broadcast package item (6), the Final Four, the title game and the champions (notebook note
/// <c>danny-broadcast-graphics-dec22</c>): three boards read from the season's games, each opening once it has happened.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run523FinalFourBoardTests
{
    private readonly ITestOutputHelper _out;
    public Run523FinalFourBoardTests(ITestOutputHelper o) => _out = o;

    private static (CollegeWorld World, GameSimulator Sim, Rng Rng) NewWorld(ulong seed)
    {
        var rng = new Rng(seed);
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        return (CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1)), new GameSimulator(), rng);
    }

    [Fact]
    public void The_weekend_builds_stage_by_stage_and_agrees_with_the_bracket()
    {
        var (c, sim, rng) = NewWorld(77);
        var s = c.Season;
        // Before the regional finals: nothing.
        c.PlayThrough(MarchCalendar.SelectionSunday(s.Year).AddDays(5), sim, rng);
        Assert.False(FinalFourShow.Build(c).HasFour);

        // Day by day until the champion: the stages open in order and never go back.
        var day = MarchCalendar.SelectionSunday(s.Year).AddDays(5);
        int latest = -1;
        bool sawFourOnly = false, sawTitleOnly = false;
        while (s.ChampionId == null)
        {
            day = day.AddDays(1);
            c.PlayThrough(day, sim, rng);
            var show = FinalFourShow.Build(c);
            if (!show.HasFour) continue;
            Assert.True(show.Latest >= latest);
            latest = show.Latest;
            if (show.Latest == 0) sawFourOnly = true;
            if (show.Latest == 1) { sawTitleOnly = true; Assert.Null(show.Champion); }
        }
        Assert.True(sawFourOnly);
        Assert.True(sawTitleOnly);

        var done = FinalFourShow.Build(c);
        Assert.Equal(2, done.Latest);
        var boxes = MadnessBracket.Boxes(s);
        // The four are the regional champions, region by region; each road ends with the Elite Eight win.
        for (int r = 0; r < 4; r++)
        {
            var card = done.Four[r];
            var e8 = boxes.First(b => b.Round == 4 && b.Slot == r);
            Assert.Equal(e8.Winner, card.Team);
            Assert.Equal(r, card.Region);
            Assert.Equal(4, card.Road.Count(l => l.Round >= 1));
            Assert.Equal(card.FirstFour ? 5 : 4, card.Road.Count);
            Assert.Equal(4, card.Road[^1].Round);
            Assert.All(card.Road, l => Assert.True(int.Parse(l.Score.Split('-')[0]) > int.Parse(l.Score.Split('-')[1])));
            Assert.NotEqual("", card.Semi);
            // The record taken to the Final Four plus the weekend's games is the season's record.
            var (w, l) = c.Record(card.Team);
            int weekend = s.Games.Count(g => g.Event == CollegeWorld.Madness && g.Round >= 5 && g.Played && (g.HomeId == card.Team || g.AwayId == card.Team));
            Assert.Equal(w + l, card.Wins + card.Losses + weekend);
            Assert.True(BroadcastWhiteReads(card.Back));
            _out.WriteLine($"{MadnessBracket.Regions[r]}: ({card.Seed}) {c.Program(card.Team)!.City} {card.Wins}-{card.Losses} {card.Semi}");
        }
        // Two semi-final losers fade; two winners meet in the final, as the bracket says.
        Assert.Equal(2, done.Four.Count(x => x.Out));
        var final = boxes.First(b => b.Round == 6);
        Assert.Equal(new[] { final.TeamA, final.TeamB }.OrderBy(x => x), new int?[] { done.Left!.Team, done.Right!.Team }.OrderBy(x => x));
        Assert.All(new[] { done.Left!, done.Right! }, side => Assert.True(side.Line.StartsWith("won ") || side.Line.StartsWith("from the First Four to ")));
        // The champion, the final's score, the title count and the same Most Outstanding Player as the Awards card.
        var k = done.Champion!;
        Assert.Equal(s.ChampionId, k.Team);
        Assert.Equal(s.RunnerUpId, k.RunnerUp);
        Assert.True(k.Pts > k.OppPts);
        Assert.Equal(c.PastOf(c.Program(k.Team)!).Titles, k.Titles);
        Assert.True(k.Titles >= 1);
        var mop = CollegeAwards.OutstandingOf(s);
        if (mop is { } o) Assert.StartsWith(o.Star.Name + ", ", k.Outstanding);
        string School(int id) => c.Program(id)!.City;
        _out.WriteLine($"{k.Score(School)} · {k.TitleLine} · MOP {k.Outstanding} · {done.Left!.Line} / {done.Right!.Line}");
    }

    private static bool BroadcastWhiteReads(string back) => Hardwood.Core.Presentation.BroadcastPackage.Contrast("#FFFFFF", back) >= 4.5;

    [Fact]
    public void Title_counts_read_as_words()
    {
        Assert.Equal("First", FinalFourShow.Nth(1));
        Assert.Equal("Sixth", FinalFourShow.Nth(6));
        Assert.Equal("Twelfth", FinalFourShow.Nth(12));
        Assert.Equal("13th", FinalFourShow.Nth(13));
        Assert.Equal("Isaiah Reed, 24 pts, 11 reb", FinalFourShow.StarLine(new GameStar(1, "Isaiah Reed", 24, 11, 3)));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_final_four_page_shows_the_board_at_each_stage_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run523-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = FinalFourBoardView.Motion;
        FinalFourBoardView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var sink = new BugFinder.BindingSink();   // CI run 1: no binding errors before the title game (halves never null)
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            Avalonia.Logging.Logger.Sink = sink;
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "523"; start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!; var cw = s.World.College!;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    Assert.Empty(SmallPrint.Under(9.5, window.GetVisualDescendants().OfType<FinalFourBoardView>().First(v => v.IsEffectivelyVisible), window));   // H1076 (run B14)
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run523-{name}-{w}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            CollegeViewModel Open()
            {
                vm.Navigate("Home"); vm.Navigate("College");
                var college = (CollegeViewModel)vm.CurrentPage!;
                college.Tab = 2;
                college.BracketView = CollegeViewModel.FinalFourView;
                Settle();
                return college;
            }
            int Played(int round) => cw.Season.Games.Count(g => g.Event == CollegeWorld.Madness && g.Round == round && g.Played);

            // The four set: the board opens on them; the later stages can't be pressed yet.
            while (Played(4) < 4) s.AdvanceDay();
            vm.AfterTick();
            var page = Open();
            var board = page.FourBoard;
            Assert.True(board.HasBoard);
            Assert.Equal(0, board.Stage);
            Assert.True(board.ShowFour);
            Assert.Equal(4, board.Four.Count);
            Assert.Equal("FOUR LEFT", board.Title);
            Assert.StartsWith("HSN · FINAL FOUR · ", board.Kicker);
            Assert.Equal(new[] { true, false, false }, board.Tabs.Select(t => t.Open));
            Assert.All(board.Four, f => Assert.True(f.Road.Count >= 4));
            Look("four");
            // Run 528: the board was filled before its view was on screen, so its entrance is still owed; opening it plays it once.
            Assert.True(board.EntranceDue);
            FinalFourBoardView.Motion = true;
            page = Open(); board = page.FourBoard;
            Assert.False(board.EntranceDue);
            FinalFourBoardView.Motion = false;
            page = Open(); board = page.FourBoard;

            // Both semis in: the same board, refreshed, moves to the title game (run 523 review: the stage advances on an open
            // page) and plays its entrance once; a refresh with nothing new keeps the stage and plays nothing.
            int stamp = board.Stamp;
            board.Refresh();
            Assert.Equal(stamp, board.Stamp);
            while (Played(5) < 2) s.AdvanceDay();
            board.Refresh();
            Assert.Equal(1, board.Stage);
            Assert.Equal(stamp + 1, board.Stamp);
            vm.AfterTick();
            page = Open(); board = page.FourBoard;
            Assert.Equal(1, board.Stage);
            Assert.Equal("FOR IT ALL", board.Title);
            Assert.NotEqual("", board.Left.Name); Assert.NotEqual("", board.Right.Name);
            _out.WriteLine($"{board.Kicker} | {board.Left.Name} {board.Left.Line} v {board.Right.Name} {board.Right.Line}");
            Look("title");
            board.Tabs[0].Go.Execute(null);
            Settle();
            Assert.True(board.ShowFour);
            Assert.Equal("TWO LEFT", board.Title);
            Assert.Equal(2, board.Four.Count(f => f.HasSemi && f.Fade < 1));
            Look("four-after-semis");

            // The champions.
            while (cw.Season.ChampionId == null) s.AdvanceDay();
            vm.AfterTick();
            page = Open(); board = page.FourBoard;
            Assert.Equal(2, board.Stage);
            Assert.True(board.ShowChamp);
            Assert.Equal(cw.Program(cw.Season.ChampionId!.Value)!.City.ToUpperInvariant(), board.ChampName);
            Assert.Contains(" title", board.ChampLine);
            Assert.Equal(36, board.Confetti.Count);
            _out.WriteLine($"{board.ChampName} | {board.ChampScore} | {board.ChampLine}");
            Look("champion");
            // The board by itself at its own size, each stage (for the screenshot check against Danny's canvas).
            if (dir != null)
                for (int st = 0; st < 3; st++)
                {
                    board.Tabs[st].Go.Execute(null);
                    var solo = new Avalonia.Controls.Window { Width = 1280, Height = 720, Content = new FinalFourBoardView { DataContext = board } };
                    solo.Show();
                    for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); solo.UpdateLayout(); }
                    using (var f = solo.CaptureRenderedFrame()) f?.Save(Path.Combine(dir, $"run523-board-{st}.png"));
                    solo.Close();
                    var slim = new Avalonia.Controls.Window { Width = 760, Height = 1060, Content = new FinalFourBoardView { DataContext = board } };
                    slim.Show();
                    for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); slim.UpdateLayout(); }
                    using (var f = slim.CaptureRenderedFrame()) f?.Save(Path.Combine(dir, $"run523-slim-{st}.png"));
                    slim.Close();
                }
        }
        finally
        {
            UiScale.Set(1.0);
            FinalFourBoardView.Motion = oldMotion;
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine(p);
        Assert.Empty(problems);
        Assert.Empty(sink.Errors);
    }
}
