using Avalonia.VisualTree;
using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 518, broadcast package item (5), college bubble watch (notebook note <c>danny-broadcast-graphics-dec22</c>): the last four
/// byes, the last four in, the first four out and the next four out on any night, before the games and with the results in,
/// read from the season's own results; a result moves teams, and Selection Sunday's results are the real selection.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run518BubbleWatchTests
{
    private readonly ITestOutputHelper _out;
    public Run518BubbleWatchTests(ITestOutputHelper o) => _out = o;

    private static (CollegeWorld World, GameSimulator Sim, Rng Rng) NewWorld(ulong seed)
    {
        var rng = new Rng(seed);
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        return (CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1)), new GameSimulator(), rng);
    }

    private void Dump(BubbleWatch b)
    {
        _out.WriteLine($"{b.Date} results={b.Results} days={b.DaysToSelection} selected={b.Selected}");
        foreach (var c in b.Columns) _out.WriteLine($"  {c.Title}: {string.Join(" | ", c.Teams.Select(t => $"{t.School} {t.Record} NET {t.Net} Q1 {t.Q1} {t.MarkText}"))}");
        foreach (var g in b.Games) _out.WriteLine($"  game: {g.Head} — {g.Line}");
        if (b.Banner != null) _out.WriteLine($"  {b.Banner.Title}: {b.Banner.Text}");
    }

    [Fact]
    public void Today_s_board_after_the_results_is_today_s_bracketology_and_the_marks_follow_the_two_fields()
    {
        var (c, sim, rng) = NewWorld(41);
        c.PlayThrough(new DateOnly(2027, 2, 20), sim, rng);
        var night = c.BubbleNight(new DateOnly(2027, 2, 20));
        Assert.NotNull(night);
        var (date, results) = night!.Value;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var after = c.Bubble(date, true);
        var before = c.Bubble(date, false);
        _out.WriteLine($"two boards in {sw.ElapsedMilliseconds} ms");
        Dump(before); Dump(after);
        var p = c.Bracketology();
        if (date == c.BubbleNights().Where(d => c.Season.Games.Any(g => g.Date == d && g.Played)).Max())
        {
            Assert.Equal(p.LastFourIn, after.Of(BubbleWatch.Band.LastIn).Teams.Select(t => t.Id));
            Assert.Equal(p.FirstFourOut, after.Of(BubbleWatch.Band.FirstOut).Teams.Select(t => t.Id));
            Assert.Equal(p.NextFourOut, after.Of(BubbleWatch.Band.NextOut).Teams.Select(t => t.Id));
        }
        Assert.All(after.Columns, col => Assert.Equal(4, col.Teams.Count));
        Assert.All(before.Columns.SelectMany(col => col.Teams), t => Assert.Equal(BubbleWatch.Mark.None, t.Move));
        // Byes sit just above the last four in: every bye is in the field, none of them is among the last four in.
        Assert.All(after.Of(BubbleWatch.Band.Bye).Teams, t => Assert.DoesNotContain(t.Id, after.Of(BubbleWatch.Band.LastIn).Teams.Select(x => x.Id)));
        // A team marked IN is in the after field and was out before; OUT the other way.
        var beforeIn = before.Columns.Where(x => x.Band is BubbleWatch.Band.Bye or BubbleWatch.Band.LastIn).SelectMany(x => x.Teams).Select(t => t.Id).ToHashSet();
        foreach (var t in after.Columns.SelectMany(x => x.Teams).Where(t => t.Move == BubbleWatch.Mark.In)) Assert.DoesNotContain(t.Id, beforeIn);
    }

    [Fact]
    public void Selection_Sunday_s_results_are_the_real_selection_and_a_bid_thief_bursts_the_bubble()
    {
        var (c, sim, rng) = NewWorld(77);
        var sunday = MarchCalendar.SelectionSunday(c.Season.Year);
        c.PlayThrough(sunday.AddDays(1), sim, rng);
        Assert.True(c.Season.Selected);
        var b = c.Bubble(sunday, true);
        Dump(b);
        Assert.True(b.Selected);
        Assert.Equal(c.Season.LastFourIn, b.Of(BubbleWatch.Band.LastIn).Teams.Select(t => t.Id));
        Assert.Equal(c.Season.FirstFourOut, b.Of(BubbleWatch.Band.FirstOut).Teams.Select(t => t.Id));
        Assert.Equal(c.Season.NextFourOut, b.Of(BubbleWatch.Band.NextOut).Teams.Select(t => t.Id));
        Assert.All(b.Of(BubbleWatch.Band.Bye).Teams, t => Assert.True(c.Season.Seeds.ContainsKey(t.Id)));
        Assert.Equal(c.BubbleNights().Max(), sunday);
        Assert.Equal((sunday, true), c.BubbleNight(sunday.AddDays(1)));
        // Review: a season on the old fixed days picks its field the day its conference tournaments end.
        c.Season.Weekdays = false;
        Assert.Equal(c.Season.Games.Where(g => g.Stage == "Conference tournament").Max(g => g.Date), c.SelectionDay());
        c.Season.Weekdays = true;
        Assert.Equal(sunday, c.SelectionDay());

        // Every night of championship week: the after-field of one night is the before-field of the next, a mark is always
        // backed by the two fields, and a BUBBLE BURST names a champion crowned that night.
        int bursts = 0, moves = 0;
        foreach (var night in c.BubbleNights().Where(d => d >= sunday.AddDays(-10)))
        {
            var pre = c.Bubble(night, false); var post = c.Bubble(night, true);
            var preIn = pre.Columns.Where(x => x.Band is BubbleWatch.Band.Bye or BubbleWatch.Band.LastIn).SelectMany(x => x.Teams).Select(t => t.Id).ToHashSet();
            foreach (var t in post.Moved)
            {
                moves++;
                if (t.Move == BubbleWatch.Mark.In) Assert.DoesNotContain(t.Id, preIn);
                if (t.Move == BubbleWatch.Mark.Out) Assert.Contains(post.Columns, x => x.Band is BubbleWatch.Band.FirstOut or BubbleWatch.Band.NextOut && x.Teams.Any(y => y.Id == t.Id));
            }
            if (post.Banner is { Title: "BUBBLE BURST" } burst) { bursts++; Assert.Contains("tournament", burst.Text); _out.WriteLine($"{night}: {burst.Text}"); }
            if (post.Banner == null) Assert.Empty(post.Moved.Where(t => t.Move is BubbleWatch.Mark.In or BubbleWatch.Mark.Out));
        }
        _out.WriteLine($"championship fortnight: {moves} moves, {bursts} bursts");
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_board_reads_the_night_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run518-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = BubbleWatchView.Motion;
        BubbleWatchView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "518"; start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == "Drake");
            start.NewGame();
            var s = vm.Session!; var cw = s.World.College!; int y = cw.Season.Year;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    Assert.Empty(SmallPrint.Under(9.5, window.GetVisualDescendants().OfType<BubbleWatchView>().First(v => v.IsEffectivelyVisible), window));   // H1076 (run B14)
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run518-{name}-{w}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }

            // Day one: the tab is there, the board opens on the first night still to play.
            vm.Navigate(MainViewModel.CollegeStandingsPage);
            var cs = Assert.IsType<CollegeStandingsViewModel>(vm.CurrentPage);
            cs.Views.First(v => v.Label == "Bubble watch").Go.Execute(null);
            var bw = Assert.IsType<BubbleWatchViewModel>(vm.CurrentPage);
            Assert.Equal("Standings", MainViewModel.NavGroup(MainViewModel.BubbleWatchPage));
            Assert.True(bw.HasBoard);
            Assert.False(bw.CanFlip);
            // Run 528: the board was filled before its view was on screen, so its entrance is still owed; opening it plays it once.
            Assert.True(bw.EntranceDue);
            BubbleWatchView.Motion = true;
            vm.Navigate("Home"); Settle(); vm.Navigate(MainViewModel.BubbleWatchPage); Settle();
            Assert.False(bw.EntranceDue);
            BubbleWatchView.Motion = false;
            vm.Navigate("Home"); Settle(); vm.Navigate(MainViewModel.BubbleWatchPage); Settle();
            Assert.False(bw.EntranceDue);
            Look("first-day");

            var feb20 = new DateOnly(y + 1, 2, 20);
            while (s.Today < feb20) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate(MainViewModel.BubbleWatchPage);
            bw = Assert.IsType<BubbleWatchViewModel>(vm.CurrentPage);
            Assert.Equal(4, bw.Columns.Count);
            Assert.All(bw.Columns, col => Assert.Equal(4, col.Cards.Count));
            Assert.Equal(new[] { "LAST FOUR BYES", "LAST FOUR IN", "FIRST FOUR OUT", "NEXT FOUR OUT" }, bw.Columns.Select(x => x.Title));
            _out.WriteLine($"{bw.Kicker} | {bw.DaysLabel} {bw.DaysValue} | {bw.Mine} | {bw.Note}");
            Look("feb");
            if (bw.CanFlip) { bw.FlipCommand.Execute(null); Settle(); _out.WriteLine($"flip: {bw.Kicker} | {bw.BannerTitle} {bw.BannerText}"); Look("feb-flip"); }
            Assert.True(bw.CanPrev);
            bw.PrevCommand.Execute(null);
            Assert.Contains("FEBRUARY", bw.Kicker);
            Assert.True(bw.CanFlip);
            Assert.Contains("FINAL", bw.Kicker);   // a night already played opens with its results in
            _out.WriteLine($"prev: {bw.Kicker} | {bw.BannerTitle} {bw.BannerText} | {string.Join(" / ", bw.Games.Select(g => $"{g.Head}: {g.Line}"))}");
            Look("feb-prev");

            // Selection Sunday's results: the real selection, the field set.
            while (!cw.Season.Selected) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("Home"); vm.Navigate(MainViewModel.BubbleWatchPage);
            bw = Assert.IsType<BubbleWatchViewModel>(vm.CurrentPage);
            Assert.Equal("FIELD SET", bw.DaysValue);
            Assert.Contains("SELECTION SUNDAY", bw.Kicker);
            Assert.Equal(cw.Season.LastFourIn.Select(id => cw.Program(id)!.City), bw.Columns[1].Cards.Select(x => x.School));
            Assert.False(bw.CanNext);
            _out.WriteLine($"{bw.Kicker} | {bw.BannerTitle} {bw.BannerText} | {bw.Mine} | {bw.Note}");
            Look("selection");
        }
        finally
        {
            UiScale.Set(1.0);
            BubbleWatchView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.Empty(problems);
    }
}
