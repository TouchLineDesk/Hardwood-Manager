using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V13 (`danny-campus-dec24`, slice 2): the timeline tells what happened and says what it doesn't know, the log reaches no result, and another program's campus can be looked at but not built on.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun13Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun13Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession College(string school, ulong seed = 31, string? path = null)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return GameSession.NewGame(seed, probe.World.College!.Programs.First(t => t.City == school).Id, path);
    }
    private static Team Named(GameSession s, string school) => s.World.College!.Programs.First(t => t.City == school);
    private static void Step(GameSession s) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
    private static string Scores(GameSession s) => string.Join(";", s.World.College!.Season.Games.Where(g => g.Played).Select(g => $"{g.HomeId}-{g.AwayId} {g.HomePts}-{g.AwayPts}"));
    private static string TempDir() { var d = Path.Combine(Path.GetTempPath(), $"hw-v13-{Guid.NewGuid():N}"); Directory.CreateDirectory(d); return d; }
    private static void Clean(string dir) { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch (IOException) { } }

    /// <summary>A season and its summer: the day of the order, the season's own numbers and the day the building opened are kept once each, come back from a save, and make the stops of the timeline. A twin that keeps no log plays the same season to its final.</summary>
    [Fact]
    public void A_season_is_written_down_as_it_happened_and_moves_no_result()
    {
        var dir = TempDir();
        try
        {
            var s = College("Drake", path: Path.Combine(dir, "a.hwsave")); var twin = College("Drake", path: Path.Combine(dir, "b.hwsave")); twin.KeepsNoCampusLog = true; twin.HumanTeam.Money.Program.Campus = null; var c = s.World.College!;
            var log = CampusLog.Of(s, s.HumanTeam)!; Assert.True(log.FromHire); Assert.Equal(s.Job.HiredOn, log.Since); Assert.Empty(log.Opened); int arena = CampusRead.Of(s, s.HumanTeam).Arena;
            var before = CampusTimeline.Of(s); Assert.Equal(2, before.Frames.Count); Assert.Equal("", before.Note); Assert.True(before.Frames[^1].Now);
            var ordered = new DateOnly(2026, 12, 5); (int W, int L) record = default; string books = "";
            for (int i = 0; i < 500 && s.Today < new DateOnly(2027, 11, 20); i++)
            {
                // Beside the arena's works, a building that opens at once: its stop has the crane.
                if (s.Today == new DateOnly(2027, 1, 10)) foreach (var x in new[] { s, twin }) x.BuildAcademicCenter();
                if (s.Today == ordered) { foreach (var x in new[] { s, twin }) { x.MyProgramBooks.Fund = 9_000_000; Assert.Contains("being built", x.BuildProgramFacility(FacilityKind.Arena)); } Assert.Equal(ordered, CampusLog.Of(s, s.HumanTeam)!.OrderedOn); Assert.Equal(.15, CampusRead.Of(s, s.HumanTeam).Progress, 3); }
                Step(s); if (books == "") Step(twin);
                if (c.Season.Year == 2026) { record = c.Record(s.HumanTeam.Id); if (books == "" && c.Season.ChampionId != null) { books = Scores(s) == Scores(twin) && s.Today == twin.Today ? "same" : "different"; LateLog(s); } }
            }
            Assert.Equal("same", books); Assert.Null(twin.HumanTeam.Money.Program.Campus); Assert.NotEqual("", Scores(twin));
            log = CampusLog.Of(s, s.HumanTeam)!; var x26 = Assert.Single(log.Seasons); Assert.Equal((2026, record.W, record.L), (x26.Year, x26.Wins, x26.Losses)); Assert.InRange(x26.Fill, .1, 1); Assert.InRange(x26.Crowd, 1, s.HumanTeam.ArenaCapacity); Assert.Equal(FacilityKind.Arena, x26.Pending); Assert.InRange(x26.Progress, .5, .9);
            var o = log.Opened[^1]; Assert.Equal(2, log.Opened.Count); Assert.Equal((CampusPart.Center, 1, FacilityKind.Arena), (log.Opened[0].Part, log.Opened[0].Level, log.Opened[0].Pending!.Value)); Assert.Equal((CampusPart.Arena, arena + 1), (o.Part, o.Level)); Assert.True(o.Day > x26.Day); Assert.Null(log.Pending); Assert.Null(log.OrderedOn);
            var line = CampusTimeline.Of(s); foreach (var f in line.Frames) _out.WriteLine($"{f.Day:yyyy-MM-dd} | {f.Title} | {f.Line} | arena {f.Read.Arena} gym {f.Read.Gym} pending {f.Read.Pending} {f.Read.Progress:0.00} fill {f.Read.Fill:0.00} {f.Read.Time}");
            Assert.Equal(new[] { "The day you were hired", "Academic center level 1", "2026-27", $"Arena level {arena + 1}", "Today" }, line.Frames.Select(f => f.Title)); Assert.Equal(new[] { arena, arena, arena, arena + 1, arena + 1 }, line.Frames.Select(f => f.Read.Arena));
            Assert.Equal(line.Frames.OrderBy(f => f.Day).Select(f => f.Title), line.Frames.Select(f => f.Title)); Assert.Equal(FacilityKind.Arena, line.Frames[1].Read.Pending); Assert.InRange(line.Frames[1].Read.Progress, .2, .5); Assert.Equal(FacilityKind.Arena, line.Frames[2].Read.Pending); Assert.Null(line.Frames[3].Read.Pending);
            s.SaveNow(); var again = GameSession.Load(Path.Combine(dir, "a.hwsave")); var kept = CampusLog.Of(again, again.HumanTeam)!;
            Assert.Equal(log.Since, kept.Since); Assert.True(kept.FromHire); Assert.Equal(log.Seasons, kept.Seasons); Assert.Equal(log.Opened, kept.Opened); Assert.Equal(line.Frames.Select(f => (f.Title, f.Line)), CampusTimeline.Of(again).Frames.Select(f => (f.Title, f.Line)));
        }
        finally { Clean(dir); }
    }

    /// <summary>The review's case, on the days after a real final: a save with no log, loaded then. With nothing built its season is drawn on the day of the final; once something has opened since, it isn't drawn at all. The career is put back as it was.</summary>
    private static void LateLog(GameSession s)
    {
        var b = s.MyProgramBooks; var (kept, arena, @base, hired) = (b.Campus!, s.HumanTeam.Money.Facilities.Arena.Level, b.ArenaBase, s.Job.HiredOn); int center = b.AcademicCenter; var pending = b.Pending; var final = kept.Seasons[^1].Day; Assert.True(final < s.Today);
        b.AcademicCenter = 0; b.Campus = null; CampusLog.Note(s); var late = b.Campus!; Assert.False(late.FromHire); Assert.Equal(final, Assert.Single(late.Seasons).Day); var line = CampusTimeline.Of(s);
        Assert.Equal(new[] { "The day you were hired", "2026-27", "Today" }, line.Frames.Select(f => f.Title)); Assert.Equal(final, line.Frames[1].Day); Assert.NotEqual("", line.Note);
        b.Pending = null; s.HumanTeam.Money.Facilities.Arena.Level = arena + 1; b.Campus = null; CampusLog.Note(s); line = CampusTimeline.Of(s); Assert.DoesNotContain(line.Frames, f => f.Title == "2026-27"); Assert.Contains("isn't shown", line.Note);
        // Hired in January: the season is the program's, and the line says when he came.
        s.HumanTeam.Money.Facilities.Arena.Level = arena; s.Job.HiredOn = new DateOnly(2027, 1, 15); b.Campus = new CampusLog { Since = s.Job.HiredOn, FromHire = true, Arena = arena, Gym = kept.Gym, Seats = s.HumanTeam.ArenaCapacity, Settled = true }; CampusLog.Note(s); Assert.True(b.Campus.Seasons[0].Joined); Assert.Contains("you came on January 15, 2027", CampusTimeline.Of(s).Frames[1].Line);
        s.Job.HiredOn = hired; b.Campus = kept; b.Pending = pending; b.AcademicCenter = center; Assert.Equal(@base, b.ArenaBase);
    }

    /// <summary>Two college careers made long before the log: they load, start one that day, show the seasons they really hold and say the rest isn't there. The log is only ever at the program you coach.</summary>
    [Theory]
    [InlineData("college-v0165.hwsave.gz")]
    [InlineData("college-v0194.hwsave.gz")]
    public void An_older_save_starts_its_log_today_and_says_so(string fixture)
    {
        var dir = TempDir(); var path = Path.Combine(dir, "career.hwsave");
        try
        {
            using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress)) using (var dst = File.Create(path)) src.CopyTo(dst);
            var s = GameSession.Load(path); var log = CampusLog.Of(s, s.HumanTeam)!; Assert.Equal(s.Today, log.Since); Assert.False(log.FromHire); Assert.Empty(log.Seasons); Assert.Empty(log.Opened);
            Assert.All(s.World.College!.Programs.Where(t => t != s.HumanTeam), t => Assert.Null(t.Money.Program.Campus));
            var line = CampusTimeline.Of(s); foreach (var f in line.Frames) _out.WriteLine($"{f.Day:yyyy-MM-dd} | {f.Title} | {f.Line}"); _out.WriteLine(line.Note);
            Assert.NotEqual("", line.Note); Assert.True(line.Frames[^1].Now); Assert.Equal(s.Job.HiredOn, line.Frames[0].Day); Assert.All(line.Frames.Where(f => !f.Now), f => Assert.Equal(0, f.Read.Fill));
            // The seasons it does hold (none in these first-season saves: two are put in) are drawn when nothing had been built.
            var c0 = s.World.College!; var (on, year) = (s.Job.HiredOn, s.Job.HiredSeason); s.Job.HiredOn = on.AddYears(-2); s.Job.HiredSeason -= 2; foreach (int y in new[] { 2024, 2025 }) c0.Awards.Add(new CollegeAwards { Year = y, Records = new() { [s.HumanTeam.Id] = new[] { y - 2004, 9, 3 } } });
            var older = CampusTimeline.Of(s); Assert.Equal(new[] { "The day you were hired", "2024-25", "2025-26", "Today" }, older.Frames.Select(f => f.Title)); Assert.Equal("21-9, Sweet 16", older.Frames[2].Line); c0.Awards.Clear(); (s.Job.HiredOn, s.Job.HiredSeason) = (on, year);
            // Something had been built by then: the time between isn't drawn, and the note says why.
            var b = s.MyProgramBooks; b.Campus = null; b.ArenaBase = Math.Max(1, s.HumanTeam.Money.Facilities.Arena.Level - 1); s.HumanTeam.Money.Facilities.Arena.Level = b.ArenaBase + 1; line = CampusTimeline.Of(s);
            Assert.Contains("didn't keep the days buildings opened", line.Note); Assert.Equal(2, line.Frames.Count); Assert.Equal(b.ArenaBase, line.Frames[0].Read.Arena); Assert.Equal(b.ArenaBase + 1, line.Frames[1].Read.Arena);
        }
        finally { Clean(dir); }
    }

    /// <summary>A second spell at a program starts a new log, and doesn't pass the old books off as its first day.</summary>
    [Fact]
    public void A_second_spell_starts_again()
    {
        var s = College("Drake"); s.AdvanceDay(); var first = CampusLog.Of(s, s.HumanTeam)!; while (s.Today < new DateOnly(2026, 11, 20)) s.AdvanceDay();
        s.Job.HiredOn = s.Today; Assert.Null(CampusLog.Of(s, s.HumanTeam)); s.Coach.History.Add(new JobRecord(s.HumanTeam.Id, s.HumanTeam.FullName, 2020, 2022, 1, 1, "Sacked")); s.AdvanceDay();
        var now = CampusLog.Of(s, s.HumanTeam)!; Assert.NotSame(first, now); Assert.True(now.FromHire); now.FromHire = false; now.Since = s.Today; var line = CampusTimeline.Of(s); Assert.DoesNotContain(line.Frames, f => f.Title.Contains("hired")); Assert.NotEqual("", line.Note);
    }

    /// <summary>Only what hung then: a title won in 2030 isn't in the rafters of 2028.</summary>
    [Fact]
    public void Past_banners_are_the_ones_that_hung_then()
    {
        var s = College("Drake"); var c = s.World.College!; int me = s.HumanTeam.Id; c.History.Add(new CollegeChampion(2029, me, "Drake", Named(s, "Duke").Id, "Duke"));
        Assert.DoesNotContain(CampusRead.BannersOf(c, s.HumanTeam, 2029), b => b.What.StartsWith("NATIONAL")); Assert.Contains(CampusRead.BannersOf(c, s.HumanTeam, 2030), b => b.What.StartsWith("NATIONAL")); Assert.Equal(CampusRead.BannersOf(c, s.HumanTeam), CampusRead.BannersOf(c, s.HumanTeam, 2040));
        Assert.Equal(2029, CampusTimeline.LastMarch(new(2030, 4, 1))); Assert.Equal(2030, CampusTimeline.LastMarch(new(2030, 4, 12))); Assert.Equal(2027, CampusTimeline.LastMarch(new(2028, 4, 3))); Assert.Equal(2028, CampusTimeline.LastMarch(new(2028, 4, 4)));
    }

    /// <summary>A few invented seasons in the log, so the page has a timeline to show without playing them. Returns what puts the career back as it was.</summary>
    internal static Action Fill(GameSession s)
    {
        var books = s.MyProgramBooks; var (on, season, kept) = (s.Job.HiredOn, s.Job.HiredSeason, books.Campus); var log = books.Campus = new CampusLog { Seats = s.HumanTeam.ArenaCapacity, FromHire = true, Pending = books.Pending }; log.Settled = true; var hired = s.Job.HiredOn; s.Job.HiredOn = log.Since = hired.AddYears(-5); s.Job.HiredSeason -= 5; log.Arena = 1; log.Gym = 1;
        int top = s.HumanTeam.Money.Facilities.Arena.Level, gym = s.HumanTeam.Money.Facilities.Practice.Level;
        for (int i = 0; i < 5; i++) { int y = hired.Year - 5 + i; log.Seasons.Add(new(y, new(y + 1, 4, 8), 9 + 5 * i, 22 - 4 * i, i < 3 ? null : 28 - 5 * i, 120 - 20 * i, .35 + .13 * i, (int)(s.HumanTeam.ArenaCapacity * (.35 + .13 * i)), i < 2 ? -1 : i, s.HumanTeam.ArenaCapacity, i == 1 ? FacilityKind.Arena : null, i == 1 ? .7 : 0)); }
        for (int l = 2; l <= top; l++) log.Opened.Add(new(new(hired.Year - 5 + l, 7, 1), CampusPart.Arena, l)); for (int l = 2; l <= gym; l++) log.Opened.Add(new(new(hired.Year - 4 + l, 7, 1), CampusPart.Gym, l));
        return () => { (s.Job.HiredOn, s.Job.HiredSeason) = (on, season); books.Campus = kept; };
    }

    private static void Ui(GameSession s, Action<MainViewModel, MainWindow, Action> run)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; CampusMap.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } w!.CaptureRenderedFrame()?.Dispose(); }
        try { var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 960 }; w.Show(); vm.AttachSession(s); run(vm, w, Settle); Assert.Null(CampusMap.LastRenderError); }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static void Shoot(MainWindow w, string name) { if (Dir is not { } dir) return; Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name + ".png")); }

    /// <summary>The slider, Play and Today: each stop paints its own picture, nothing can be built on a past day, Play ends at today, and a page that is left stops playing.</summary>
    [AvaloniaFact]
    public void The_timeline_plays_and_comes_back_to_today()
    {
        var s = College("Drake"); Fill(s);
        Ui(s, (vm, w, settle) =>
        {
            vm.Navigate(MainViewModel.CampusPage); settle(); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); var view = w.GetVisualDescendants().OfType<CampusView>().Last(v => ReferenceEquals(v.DataContext, page)); var map = view.GetVisualDescendants().OfType<CampusMap>().Single(); var slider = view.GetVisualDescendants().OfType<Slider>().Single();
            bool Says(string text) => view.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && b.Text?.Contains(text, StringComparison.Ordinal) == true);
            var frames = CampusTimeline.Of(s).Frames; Assert.True(page.HasTimeline); Assert.False(page.Past); Assert.Equal(frames.Count - 1, slider.Value); Assert.Equal(frames.Count - 1, slider.Maximum); Assert.True(Says("Today")); var today = page.Read; string head = page.NextLine;
            int painted = map.Painted; slider.Value = 0; settle(); Assert.True(page.Past); Assert.True(Says("The day you were hired")); Assert.Equal(1, page.Read!.Arena); Assert.True(map.Painted > painted);
            page.Places[0].Go.Execute(null); settle(); Assert.True(Says("Level 1 of 5")); Assert.False(page.HasBuild); Assert.False(page.BuildCommand.CanExecute(null)); Assert.DoesNotContain(page.Numbers, n => n.Label == "Record");
            slider.Value = 1; settle(); Assert.True(Says("9-22")); Assert.Contains(page.Numbers, n => n.Value == "9-22");
            page.ToTodayCommand.Execute(null); settle(); Assert.False(page.Past); Assert.Same(today, page.Read); Assert.Equal(head, page.NextLine); Assert.True(page.HasBuild); page.Picked = null;
            page.PlayCommand.Execute(null); settle(); Assert.True(page.Playing); Assert.True(Says("Pause")); Assert.Equal(0, slider.Value); var seen = new List<string> { page.FrameTitle };
            for (int i = 0; i < 60 && page.Playing; i++) { page.Tick(); settle(); seen.Add(page.FrameTitle); } Assert.Equal(frames.Select(f => f.Title), seen); Assert.False(page.Playing); Assert.False(page.Past);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) }) { w.ApplyScale(scale); w.Width = width; page.FrameAt = 7; settle(); Shoot(w, $"v13-page-{width:0}-{scale * 100:0}"); }
            page.ToTodayCommand.Execute(null); page.Night = true; slider.Value = 2; settle(); Assert.False(page.Night); page.ToTodayCommand.Execute(null); Assert.True(page.Night);
            page.PlayCommand.Execute(null); Assert.True(page.Playing); Assert.False(page.Night); vm.Navigate("Home"); settle(); Assert.False(page.Playing); page.Tick(); Assert.False(page.Playing);
        });
    }

    /// <summary>Another program's campus: from its team page and from Pre-game before an away game, by its own name, with nothing to build, no timeline, and Back. Looking sets up nobody's books.</summary>
    [AvaloniaFact]
    public void Another_programs_campus_can_be_visited()
    {
        var s = College("Drake"); var c = s.World.College!; var far = c.Programs.MaxBy(t => t.FullName.Length)!;
        while (!(s.NextClubGame is { } n && n.Date == s.Today && !n.Home && !n.Neutral)) s.AdvanceDay();
        Ui(s, (vm, w, settle) =>
        {
            foreach (var t in new[] { Named(s, "Duke"), far })
            {
                vm.ShowTeam(t); settle(); var team = Assert.IsType<TeamViewModel>(vm.CurrentPage); Assert.True(team.HasCampus); Assert.Contains(w.GetVisualDescendants().OfType<Button>(), b => b.Name == "SeeCampus" && b.IsEffectivelyVisible); team.SeeCampusCommand.Execute(null); settle();
                var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); Assert.True(page.Visiting); Assert.False(page.HasTimeline); Assert.Equal(t, page.Read!.Program); Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), b => b.Name == "CampusName" && b.IsEffectivelyVisible && b.Text == t.FullName);
                page.Places[1].Go.Execute(null); settle(); Assert.True(page.HasCard); Assert.False(page.HasBuild); Shoot(w, $"v13-visit-{t.City}"); page.BackCommand.Execute(null); Assert.Same(team, vm.CurrentPage); Assert.Null(t.Money.Program.Campus); Assert.False(t.Money.Program.Ready);
            }
            vm.ShowTeam(s.HumanTeam); ((TeamViewModel)vm.CurrentPage!).SeeCampusCommand.Execute(null); Assert.False(Assert.IsType<CampusViewModel>(vm.CurrentPage).Visiting); Assert.True(vm.Nav.First(x => x.Name == "Program").IsActive);
            vm.ShowTeam(s.League.Teams[0]); Assert.False(((TeamViewModel)vm.CurrentPage!).HasCampus);
        });
        // Before an away game: Pre-game has the way in, and Back is Pre-game again.
        Ui(s, (vm, w, settle) =>
        {
            var pre = new PreGameViewModel(vm); pre.Refresh(); Assert.True(pre.AwayCampus); vm.CurrentPage = pre; settle(); Assert.Contains(w.GetVisualDescendants().OfType<Button>(), b => b.Name == "SeeCampus" && b.IsEffectivelyVisible); Shoot(w, "v13-pregame");
            pre.SeeCampusCommand.Execute(null); settle(); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); Assert.True(page.Read!.Tonight); Assert.True(page.Night); Assert.Contains("Tonight: Drake", page.NextLine); Shoot(w, "v13-away-night"); page.BackCommand.Execute(null); Assert.Same(pre, vm.CurrentPage);
        });
    }

    /// <summary>Opt-in: <c>HW_CAMPUS_YEARS=Drake:6</c> with HW_SCREENSHOT_DIR plays the seasons, spending what the boosters give, and pictures every stop of the timeline and the page.</summary>
    [AvaloniaFact]
    public void Years_on_campus()
    {
        if (Dir is not { } dir || Environment.GetEnvironmentVariable("HW_CAMPUS_YEARS") is not { Length: > 0 } ask) return; Directory.CreateDirectory(dir); string school = ask.Split(':')[0]; int years = int.Parse(ask.Split(':')[1]);
        var save = TempDir(); var s = College(school, path: Path.Combine(save, "years.hwsave")); var me = s.HumanTeam;
        for (int i = 0; i < 520 * years && s.Today < new DateOnly(2026 + years, 11, 25) && s.HumanTeam == me && s.Employed; i++)
        {
            if (s.Today.Day == 1 && s.Phase != SessionPhase.Offseason) { if (ProgramBuilding.Affordable(me, 50) is { } a) s.BuildProgramFacility(a.Kind); else if (Academics.CenterBlocked(s.MyProgramBooks) == null && s.MyProgramBooks.AcademicCenter < 3) s.BuildAcademicCenter(); }
            Step(s);
        }
        _out.WriteLine($"{s.Today:yyyy-MM-dd} employed {s.Employed}, {s.HumanTeam.FullName}"); if (!s.HasProgramBuilding) return; int n = 0; var line = CampusTimeline.Of(s);
        foreach (var f in line.Frames)
        {
            _out.WriteLine($"{f.Day:yyyy-MM-dd} | {f.Title} | {f.Line} | arena {f.Read.Arena} gym {f.Read.Gym} center {f.Read.Center} pending {f.Read.Pending} {f.Read.Progress:0.00} fading {f.Read.Fading} fill {f.Read.Fill:0.00}; {string.Join(", ", f.Read.Banners.Select(b => $"{b.Count} {b.What}"))}");
            using var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, f.Read, false); bmp.Save(Path.Combine(dir, $"years-{school}-{n++:00}.png"));
        }
        Ui(s, (vm, w, settle) => { vm.Navigate(MainViewModel.CampusPage); settle(); var page = (CampusViewModel)vm.CurrentPage!; for (int i = 0; i < line.Frames.Count; i++) { page.FrameAt = i; settle(); Shoot(w, $"years-page-{school}-{i:00}"); } });
        Clean(save);
    }
}
