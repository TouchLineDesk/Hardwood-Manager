using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V12 (`danny-campus-dec24`, slice 1): the campus shows what the save says, changes nothing, and builds by the Program page's own rules.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun12Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun12Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession College(string school, ulong seed = 31)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return GameSession.NewGame(seed, probe.World.College!.Programs.First(t => t.City == school).Id, null);
    }
    private static Team Named(GameSession s, string school) => s.World.College!.Programs.First(t => t.City == school);

    /// <summary>Reading any program's campus sets up nobody's books and moves no result: two careers, one looked at every day, stay the same.</summary>
    [Fact]
    public void Looking_at_a_campus_changes_nothing()
    {
        var a = College("Drake"); var b = College("Drake"); var other = Named(a, "Duke");
        Assert.False(other.Money.Program.Ready); var r = CampusRead.Of(a, other); Assert.False(other.Money.Program.Ready);
        Assert.Equal(ProgramBuilding.SeedLevel(a.World.College!.Prestige[other.Id]), r.Arena); Assert.Equal(r.Arena, r.Gym); Assert.Equal(0, r.Center);
        bool ready = a.HumanTeam.Money.Program.Ready; CampusRead.Of(a, a.HumanTeam); Assert.Equal(ready, a.HumanTeam.Money.Program.Ready);
        while (a.Today < new DateOnly(2026, 12, 1)) { foreach (var t in new[] { a.HumanTeam, other }) CampusRead.Of(a, t); a.AdvanceDay(); b.AdvanceDay(); }
        static string All(GameSession s) => string.Join(";", s.World.College!.Season.Games.Where(g => g.Played).Select(g => $"{g.HomeId}-{g.AwayId} {g.HomePts}-{g.AwayPts}"));
        Assert.Equal(All(b), All(a)); Assert.NotEqual("", All(a));
    }

    [Fact]
    public void The_seasons_follow_the_date_and_the_state()
    {
        Assert.Equal(CampusTime.Winter, CampusRead.TimeOf(new(2027, 1, 10), "IA")); Assert.Equal(CampusTime.Fall, CampusRead.TimeOf(new(2026, 11, 3), "IA")); Assert.Equal(CampusTime.Green, CampusRead.TimeOf(new(2027, 4, 3), "IA"));
        foreach (var st in new[] { "FL", "TX", "CA", "HI", null }) Assert.Equal(CampusTime.Green, CampusRead.TimeOf(new(2027, 1, 10), st));
        Assert.True(CampusRead.ProgressOn(new(2026, 11, 20)) < CampusRead.ProgressOn(new(2027, 3, 1))); Assert.InRange(CampusRead.ProgressOn(new(2027, 6, 30)), .8, .9); Assert.InRange(CampusRead.ProgressOn(new(2026, 8, 1)), .1, .2);
    }

    /// <summary>The paint fades after two seasons that cost prestige, not after one, nor for a 28-5 side that went out early, nor while this season is a good one.</summary>
    [Fact]
    public void Only_a_sliding_program_fades()
    {
        Assert.True(CampusRead.Sliding(new[] { -1.4, -1.6 }, 0, 0, null)); Assert.True(CampusRead.Sliding(new[] { .5, -1.4, -1.6 }, 4, 9, null));
        Assert.False(CampusRead.Sliding(new[] { -1.9 }, 0, 0, null)); Assert.False(CampusRead.Sliding(new[] { 1.8, -1.36 }, 0, 0, null)); Assert.False(CampusRead.Sliding(new[] { -.2, -.4 }, 0, 0, null));
        Assert.False(CampusRead.Sliding(new[] { -1.4, -1.6 }, 12, 3, null)); Assert.False(CampusRead.Sliding(new[] { -1.4, -1.6 }, 0, 0, 20)); Assert.False(CampusRead.Sliding(Array.Empty<double>(), 0, 0, null));
        var s = College("Drake"); var c = s.World.College!; int me = s.HumanTeam.Id; c.Form[me] = new() { -1.5, -1.7 }; Assert.True(CampusRead.Of(s, s.HumanTeam).Fading); c.Form[me] = new() { 1, -1.7 }; Assert.False(CampusRead.Of(s, s.HumanTeam).Fading);
    }

    /// <summary>The next home game's crowd is the visit's own number, tents go up two days before it at the soonest, and the page still has words when no home game is left. A coach out of work, or at a pro club, has no campus.</summary>
    [AvaloniaFact]
    public void The_next_home_game_and_the_coaches_without_a_campus()
    {
        var s = College("Duke"); var c = s.World.College!; int camped = 0;
        while (s.Today < new DateOnly(2027, 1, 31))
        {
            var r = CampusRead.Of(s, s.HumanTeam); Assert.Equal(c.CrowdAt(r.Next!).Count, r.NextCrowd); Assert.True(!r.Camping || r.Tents && r.Next!.Date.DayNumber - s.Today.DayNumber <= CampusRead.TentDays); if (r.Camping) camped++; s.AdvanceDay();
        }
        Assert.True(camped > 0);
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        try
        {
            var vm = new MainViewModel(); vm.AttachSession(s); vm.Navigate(MainViewModel.CampusPage); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); Assert.Contains("expected", page.NextLine);
            c.Season.Games.RemoveAll(g => !g.Played); page.Refresh(); Assert.Equal("No more home games this season.", page.NextLine);
            var pro = new MainViewModel(); pro.AttachSession(GameSession.NewGame(31, 1, null)); pro.Navigate(MainViewModel.CampusPage); page = Assert.IsType<CampusViewModel>(pro.CurrentPage); Assert.False(page.IsOpen); Assert.False(page.HasCard); Assert.Null(page.Read);
            Assert.Contains(MainViewModel.CampusPage, MainViewModel.ClosedOutOfWork);
        }
        finally { try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>One cloth for each kind of thing won, however much is won.</summary>
    [Fact]
    public void The_banners_are_the_programs_own_and_never_more_than_four()
    {
        var s = College("Drake"); var c = s.World.College!;
        foreach (var t in c.Programs)
        {
            var b = CampusRead.BannersOf(c, t); var p = c.PastOf(t); Assert.True(b.Count <= 4); Assert.Equal(p.Titles > 0, b.Any(x => x.What.StartsWith("NATIONAL"))); Assert.Equal(p.Appearances == 0, b.Count == 0);
        }
        var duke = CampusRead.BannersOf(c, Named(s, "Duke")); Assert.Equal($"{c.PastOf(Named(s, "Duke")).Titles}", duke[0].Count); Assert.Contains("2015", duke[0].Years);
    }

    [Fact]
    public void A_building_grows_with_its_level_and_can_be_clicked_at_every_level()
    {
        var s = College("Drake"); var read = CampusRead.Of(s, s.HumanTeam);
        foreach (int seats in new[] { 2500, 6000, 18000 }) for (int l = 1; l <= 5; l++)
        {
            var r = read with { Arena = l, Gym = l, Center = Math.Min(3, l - 1), Seats = seats };
            foreach (var spot in Enum.GetValues<CampusSpot>().Where(x => x != CampusSpot.Site))
            {
                var b = CampusPainter.BlockOf(r, spot); Assert.Equal(spot, CampusPainter.At(r, CampusPainter.Ip(b.X + b.W / 2, b.Y + b.D, .3)));
                foreach (var p in b.Outline) { Assert.InRange(p.X, 0, CampusPainter.W); Assert.InRange(p.Y, 0, CampusPainter.H); }
                if (l > 1 && spot is (CampusSpot.Arena or CampusSpot.Practice)) { var was = CampusPainter.BlockOf(r with { Arena = l - 1, Gym = l - 1 }, spot); Assert.True(b.W * b.D > was.W * was.D, $"{spot} {l}"); }
            }
        }
        Assert.Null(CampusPainter.At(read, new Point(5, 5)));
    }

    /// <summary>Every level, by day and by night, with a project up, in decline, in snow, and in the hardest colours, draws without a fault.</summary>
    [AvaloniaFact]
    public void Every_campus_draws()
    {
        var s = College("Drake"); var c = s.World.College!; int n = 0;
        void Draw(string name, CampusRead r, bool night)
        {
            using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, r, night); n++;
            if (Dir is { } dir) { Directory.CreateDirectory(dir); bmp.Save(Path.Combine(dir, $"campus-{name}.png")); }
        }
        var d = CampusRead.Of(s, s.HumanTeam) with { Time = CampusTime.Green, Trucks = 0, Tents = false };
        for (int l = 1; l <= 5; l++) Draw($"level{l}", d with { Arena = l, Gym = l, Center = Math.Min(3, l - 1), Seats = new[] { 0, 2500, 5000, 7200, 11000, 18000 }[l], Fill = .4 + l * .1, NextFill = .5 + l * .1 }, false);
        Draw("night5", d with { Arena = 5, Gym = 4, Center = 3, Seats = 18000, NextFill = 1, Tents = true, Trucks = 3 }, true); Draw("night2", d with { Arena = 2, Gym = 1, Seats = 5000, NextFill = .6 }, true);
        Draw("works-arena", d with { Arena = 2, Gym = 3, Pending = FacilityKind.Arena, Progress = .6, Time = CampusTime.Fall }, false); Draw("works-gym", d with { Arena = 4, Gym = 2, Pending = FacilityKind.Practice, Progress = .7, Time = CampusTime.Winter }, false);
        Draw("fading", d with { Arena = 3, Gym = 2, Fading = true, Fill = .35 }, false);
        foreach (var school in new[] { "Duke", "Kansas", "Texas A&M-Corpus Christi", "Mississippi Valley State", "Tennessee", "Penn State", "Iowa" }) Draw(school, CampusRead.Of(s, Named(s, school)), false);
        foreach (var t in c.Programs) { using var bmp = new RenderTargetBitmap(new PixelSize(148, 69)); using var g = bmp.CreateDrawingContext(); CampusPainter.Paint(g, CampusRead.Of(s, t), t.Id % 2 == 0); }
        _out.WriteLine($"{n} pictures and {c.Programs.Count} programs");
    }

    /// <summary>The card never lies over the building it is about, at every level, on the narrowest page that has it over the picture.</summary>
    [Fact]
    public void The_card_stays_off_the_building_it_is_about()
    {
        var s = College("Drake"); var d = CampusRead.Of(s, s.HumanTeam); double k = CampusView.CardOverMin / CampusPainter.W, w = 302 / k, h = 270 / k;
        for (int l = 1; l <= 5; l++) foreach (var spot in Enum.GetValues<CampusSpot>().Where(x => x != CampusSpot.Site))
        {
            var b = CampusPainter.BlockOf(d with { Arena = l, Gym = l, Center = Math.Min(3, l - 1), Seats = 18000 }, spot); double left = b.Outline.Min(p => p.X), right = b.Outline.Max(p => p.X), top = b.Outline.Min(p => p.Y) - 42;
            Assert.True(spot == CampusSpot.Practice ? left > w || top > h : right < CampusPainter.W - w || top > h, $"{spot} {l}: {left:0}-{right:0}, top {top:0}, card {w:0} x {h:0}");
        }
    }

    /// <summary>The page: the picture's click and the buttons pick the same buildings, Build spends what the Program page would, and the card never covers the picture on a narrow page.</summary>
    [AvaloniaFact]
    public void The_campus_page_shows_the_save_and_builds()
    {
        var s = College("Drake"); var twin = College("Drake"); var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; CampusMap.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } w!.CaptureRenderedFrame()?.Dispose(); }
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 960 }; w.Show(); vm.AttachSession(s);
            vm.Navigate("Program"); Settle(); var program = Assert.IsType<ProgramViewModel>(vm.CurrentPage); program.ViewTabs[1].Go.Execute(null); Settle();
            var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); Assert.True(vm.Nav.First(n => n.Name == "Program").IsActive); Assert.False(vm.Nav.First(n => n.Name == MainViewModel.CampusPage).IsVisible);
            var view = w.GetVisualDescendants().OfType<CampusView>().Last(v => ReferenceEquals(v.DataContext, page)); var map = view.GetVisualDescendants().OfType<CampusMap>().Single(); var card = view.GetVisualDescendants().OfType<Border>().First(b => b.Name == "CampusCard");
            bool Says(string text) => view.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && b.Text?.Contains(text, StringComparison.Ordinal) == true);
            Assert.Null(CampusMap.LastRenderError); Assert.True(map.Painted > 0); Assert.False(card.IsVisible);
            // A click on the arena opens its card; picking paints nothing new.
            int painted = map.Painted; var at = CampusPainter.BlockOf(page.Read!, CampusSpot.Arena).Top; double k = map.Bounds.Width / CampusPainter.W; var p = map.TranslatePoint(new Point(at.X * k, (at.Y + 30) * k), w)!.Value;
            w.MouseMove(p); w.MouseDown(p, MouseButton.Left); w.MouseUp(p, MouseButton.Left); Settle(); Assert.Equal(CampusSpot.Arena, page.Picked); Assert.True(card.IsVisible); Assert.Equal(painted, map.Painted);
            Assert.True(Says("Knapp Center"), page.CardName); Assert.Equal(Avalonia.Layout.HorizontalAlignment.Right, card.HorizontalAlignment); Assert.True(Says($"Level {page.Read!.Arena} of 5"));
            // Practice gym: the same price and the same outcome as the Program page's own Build.
            page.Places[1].Go.Execute(null); Settle(); Assert.Equal(CampusSpot.Practice, page.Picked); Assert.Equal(Avalonia.Layout.HorizontalAlignment.Left, card.HorizontalAlignment); var books = s.MyProgramBooks; long fund = books.Fund; int level = s.HumanTeam.Money.Facilities.Practice.Level; Assert.True(page.CanBuild, page.CardReason);
            string said = twin.BuildProgramFacility(FacilityKind.Practice); page.BuildCommand.Execute(null); Settle();
            Assert.Equal(said, page.Reply); Assert.True(Says(said)); Assert.Equal(fund - ProgramBuilding.Cost(FacilityKind.Practice, level), books.Fund); Assert.Equal(twin.MyProgramBooks.Fund, books.Fund); Assert.True(map.Painted > painted);
            Assert.Equal(level + 1, page.Read!.Gym);   // before the first game it opens at once
            // Too dear: greyed, with the reason on the card.
            books.Fund = 100_000; page.Refresh(); Settle(); Assert.False(page.CanBuild); Assert.True(Says("The booster fund has $0.1M"));
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) })
            {
                w.ApplyScale(scale); w.Width = width; Settle(); var pic = map.Bounds; double stage = map.FindAncestorOfType<Grid>()!.Bounds.Width; bool under = Grid.GetRow(card) == 1;
                Assert.Equal(stage < CampusView.CardOverMin, under); if (under) Assert.True(card.Bounds.Top >= pic.Height); Assert.Null(CampusMap.LastRenderError);
                if (Dir is not { } dir) continue; Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"v12-page-{width:0}-{scale * 100:0}.png"));
            }
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>The page as it opens on a game day, by night and by day, twice the size for a picture people see.</summary>
    private static void Page(GameSession s, string school, string dir)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s); vm.Navigate(MainViewModel.CampusPage); var page = (CampusViewModel)vm.CurrentPage!;
            foreach (bool night in new[] { true, false })
            {
                page.Night = night; page.Picked = night ? null : CampusSpot.Arena; for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } w.CaptureRenderedFrame()?.Dispose();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"v12-{school}-{(night ? "night" : "day")}.png"));
            }
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>Opt-in: <c>HW_CAMPUS=Duke,Drake</c> with HW_SCREENSHOT_DIR plays a season from each school and pictures its campus as the months go by, with an arena level ordered in December.</summary>
    [AvaloniaFact]
    public void A_season_on_campus()
    {
        if (Dir is not { } dir || Environment.GetEnvironmentVariable("HW_CAMPUS") is not { Length: > 0 } schools) return; Directory.CreateDirectory(dir);
        foreach (var school in schools.Split(','))
        {
            var s = College(school); var seen = new HashSet<string>();
            void Shot(string name, bool night)
            {
                var r = CampusRead.Of(s, s.HumanTeam); using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, r, night); bmp.Save(Path.Combine(dir, $"season-{school}-{name}.png"));
                _out.WriteLine($"{school} {s.Today:yyyy-MM-dd} {name}: {r.Record.W}-{r.Record.L}, rank {r.Rank}, arena {r.Arena}, gym {r.Gym}, center {r.Center}, {r.Seats} seats, usual {r.Fill:0.00}, next {r.NextFill:0.00} big {r.BigNight} tents {r.Tents} trucks {r.Trucks}, pending {r.Pending} {r.Progress:0.00}, fading {r.Fading}, {r.Time}; {string.Join(", ", r.Banners.Select(b => $"{b.Count} {b.What}"))}");
            }
            for (int guard = 0; s.Today < new DateOnly(2027, 7, 10) && guard < 400; guard++)
            {
                var r = CampusRead.Of(s, s.HumanTeam);
                if (s.Today >= new DateOnly(2026, 12, 5) && seen.Add("order")) { _out.WriteLine(s.BuildProgramFacility(FacilityKind.Arena)); }
                if (r.Tonight && r.Tents && seen.Add("tents")) { Shot("full-house", true); Page(s, school, dir); } if (r.Tonight && !r.Tents && s.Today.Month == 1 && seen.Add("usual")) Shot("usual-night", true);
                foreach (var (m, d) in new[] { (11, 10), (1, 15), (4, 20), (7, 5) }) if (s.Today.Month == m && s.Today.Day >= d && seen.Add($"{m}")) Shot($"{s.Today:MM-dd}", false);
                s.AdvanceDay();
            }
        }
    }
}
