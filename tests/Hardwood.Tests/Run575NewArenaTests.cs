using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Hardwood.Core.College;
using Hardwood.Core.Guide;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 575 (Danny, `danny-college-arena-dec24`): a college program's brand-new arena: saving, breaking ground, three summers of payments, a slipped year, opening night, and what each choice gives.</summary>
[Collection(SharedUiState.Name)]
public class Run575NewArenaTests
{
    private readonly ITestOutputHelper _out;
    public Run575NewArenaTests(ITestOutputHelper o) => _out = o;
    private static readonly DateOnly Day = new(2030, 1, 10);
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession Career(string school, ulong seed = 31, string? path = null)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.College!.Programs.First(p => p.City == school).Id, path);
    }

    private static Team Small(long fund = 0, double mood = 60)
    {
        var t = new Team { Id = 5, City = "Test", Name = "State", Abbreviation = "TST", Division = "X", ArenaCapacity = 8000 };
        var b = ProgramBuilding.Ensure(t, 50); b.Fund = fund; b.Boosters = mood; b.NewArena = new CollegeArena { Since = Day };
        return t;
    }

    /// <summary>The last seasons written into the record as the game writes them: won, lost and how far March went.</summary>
    private static void Past(CollegeWorld c, Team t, params (int W, int L, int Reached)[] seasons)
    {
        for (int i = 0; i < seasons.Length; i++)
            c.Awards.Add(new CollegeAwards { Year = c.Season.Year - seasons.Length + i, Records = { [t.Id] = new[] { seasons[i].W, seasons[i].L, seasons[i].Reached } } });
    }
    private static void Qualify(GameSession s) { Past(s.World.College!, s.HumanTeam, (20, 12, -1), (24, 9, 1), (19, 14, -1)); _ = s.MyProgramBooks; s.HumanTeam.Money.Facilities.Arena.Level = 5; }

    [Fact]
    public void Three_summers_pay_for_it_and_then_it_opens()
    {
        var t = Small(NewArena.GroundFund); var b = t.Money.Program; var a = b.NewArena!;
        Assert.Contains("Ground is broken", NewArena.BreakGround(t, Day)); Assert.Equal(NewArena.GroundFund, b.Fund); Assert.Equal(10_000, a.Seats);
        Assert.Contains("payment 1 of 3; it opens in 2032", Assert.Single(NewArena.Summer(t, 2029, true)));
        Assert.Contains("payment 2 of 3; it opens in 2032", Assert.Single(NewArena.Summer(t, 2030, true)));
        Assert.Equal(0, b.Fund); Assert.Equal(8000, t.ArenaCapacity); Assert.Equal(0, NewArena.AppealOf(t, 2031));
        b.Fund = NewArena.Payment;
        Assert.Contains("The new arena is finished: Test Arena, 10,000 seats", Assert.Single(NewArena.Summer(t, 2031, true)));
        Assert.True(NewArena.IsOpen(t)); Assert.Equal((10_000, 8000, 2032, 0L), (t.ArenaCapacity, a.OldSeats, a.FirstSeason, b.Fund));
        Assert.Equal(NewArena.Price, NewArena.Payments * NewArena.Payment);
        // Twice an arena level's appeal in its first season, one for good; a quieter floor for two seasons.
        Assert.Equal(new[] { 8.0, 4, 4 }, new[] { 2032, 2033, 2040 }.Select(y => NewArena.AppealOf(t, y))); Assert.Equal(new[] { .5, .2, 0 }, new[] { 2032, 2033, 2034 }.Select(y => NewArena.Hush(t, y)));
        Assert.Equal(NewArena.AppealOf(t, 2032), ProgramBuilding.Appeal(t, 2032));
        Assert.Empty(NewArena.Summer(t, 2032, true)); Assert.Equal(1, NewArena.ProgressOn(a, new DateOnly(2032, 7, 1)));
    }

    [Fact]
    public void Angry_boosters_or_an_empty_fund_cost_a_year_and_never_the_arena()
    {
        var t = Small(NewArena.GroundFund); var b = t.Money.Program; var a = b.NewArena!; NewArena.BreakGround(t, Day); NewArena.Summer(t, 2029, true);
        double before = NewArena.ProgressOn(a, new DateOnly(2031, 6, 20));
        b.Boosters = 29; Assert.Contains("angry, so work on the new arena stopped for the year. It opens in 2033", Assert.Single(NewArena.Summer(t, 2030, true))); Assert.Equal(NewArena.Payment, b.Fund);
        Assert.InRange(NewArena.ProgressOn(a, new DateOnly(2032, 1, 1)), before - .01, before + .05);   // it stands where it stood
        b.Boosters = 60; b.Fund = NewArena.Payment - 1; Assert.Contains("couldn't meet", Assert.Single(NewArena.Summer(t, 2031, true))); Assert.Equal((2, 1), (a.Slipped, a.Paid));
        b.Fund = 2 * NewArena.Payment; NewArena.Summer(t, 2032, true); NewArena.Summer(t, 2033, true); Assert.True(NewArena.IsOpen(t));
        double last = 0; for (var d = Day; d < new DateOnly(2034, 7, 2); d = d.AddDays(9)) { double p = NewArena.ProgressOn(a, d); Assert.True(p >= last); last = p; }
        // Angry boosters don't break ground either.
        var other = Small(NewArena.GroundFund, 20); Assert.Contains("angry", NewArena.BreakGround(other, Day)); Assert.Equal(ArenaStage.Saving, NewArena.Of(other)!.Stage);
    }

    [Theory]
    [InlineData(40, 50, 15_000_000)] [InlineData(50, 80, 15_000_000)] [InlineData(70, 65, 15_000_000)] [InlineData(90, 100, 2_000_000)] [InlineData(40, 50, 0)] [InlineData(60, 60, 30_000_000)]
    public void The_year_the_page_gives_is_the_year_it_opens_at_those_gifts(double prestige, double mood, long fund)
    {
        var s = _drake.Value; var c = s.World.College!; var t = s.HumanTeam; c.Prestige[t.Id] = prestige; var b = s.MyProgramBooks; b.Fund = fund; b.Boosters = mood; b.NewArena = null;
        var (opens, saving, slips) = NewArena.Forecast(c, t, 2030); _out.WriteLine($"{prestige}/{mood}/{fund}: gift {ProgramBuilding.Gift(prestige, mood)}, saves {saving}, slips {slips}, opens {opens}");
        t.Money.Facilities.Practice.Level = 5; if (slips > 0 && mood >= 45 && saving <= 5) Assert.Contains("slip", NewArena.Advise(c, t).Why);
        b.NewArena = new CollegeArena { Since = Day }; int seats = t.ArenaCapacity, year = 2030, waited = 0;
        for (; !NewArena.IsOpen(t); year++)
        {
            if (NewArena.GroundBlocked(t) == null) NewArena.BreakGround(t, new DateOnly(year, 5, 1));
            if (NewArena.Of(t)!.Stage == ArenaStage.Saving) waited++; else Assert.Equal(opens, NewArena.OpensBy(c, t, year));
            b.Fund += ProgramBuilding.Gift(prestige, mood); NewArena.Summer(t, year - 1, true);
        }
        Assert.Equal((opens, saving, slips), (year - 1, waited, NewArena.Of(t)!.Slipped)); t.ArenaCapacity = seats; b.NewArena = null;
    }
    private static readonly Lazy<GameSession> _drake = new(() => Career("Drake"));

    [Fact]
    public void The_old_gym_keeps_the_name_he_gave_it_and_every_floor_wears_the_new_one()
    {
        var t = new Team { Id = 5, City = "Drake", Name = "Bulldogs", Abbreviation = "DRKE", Division = "X", ArenaCapacity = 7000 }; var b = ProgramBuilding.Ensure(t, 50); b.Boosters = 60; b.Fund = NewArena.Price;
        string floor = CourtRecords.For(t).Arena; b.Look = new CampusLook(CampusStyle.Stone, Arena: "Smith Fieldhouse"); Assert.Equal("SMITH FIELDHOUSE", CourtRecords.For(t).Arena);
        b.NewArena = new CollegeArena { Since = Day }; NewArena.BreakGround(t, Day); for (int y = 2029; y < 2032; y++) NewArena.Summer(t, y, true);
        Assert.Equal(("Drake Arena", "Smith Fieldhouse", "DRAKE ARENA"), (CollegeWorld.ArenaInWords(t), CollegeWorld.OldGymName(t), CourtRecords.For(t).Arena)); Assert.Equal(CampusStyle.Stone, b.Look!.Style); Assert.NotEqual("DRAKE ARENA", floor);
        b.Look = b.Look with { Arena = "The Big House" }; Assert.Equal(("The Big House", "Smith Fieldhouse", "THE BIG HOUSE"), (CollegeWorld.ArenaInWords(t), CollegeWorld.OldGymName(t), CourtRecords.For(t).Arena));
    }

    [Fact]
    public void Pledged_money_buys_nothing_else_until_he_stops()
    {
        var t = Small(9_000_000); var b = t.Money.Program;
        Assert.Contains("pledged", ProgramBuilding.Blocked(t, FacilityKind.Practice)); Assert.Contains("pledged", Academics.CenterBlocked(b)); Assert.Null(ProgramBuilding.Affordable(t, 50));
        Assert.Contains("$9.0M", NewArena.StopSaving(t)); Assert.Null(b.NewArena); Assert.Equal(9_000_000, b.Fund); Assert.Null(ProgramBuilding.Blocked(t, FacilityKind.Practice)); Assert.Null(Academics.CenterBlocked(b));
        // While it is built only the payments still to come are held.
        b.NewArena = new CollegeArena { Since = Day }; b.Fund = NewArena.Price + 5_000_000; NewArena.BreakGround(t, Day); Assert.Null(ProgramBuilding.Blocked(t, FacilityKind.Practice)); Assert.Contains("no way back", NewArena.StopSaving(t));
        b.Fund = NewArena.Price; Assert.Contains("still needs $22.5M", ProgramBuilding.Blocked(t, FacilityKind.Practice));
        // Too little for the level itself is said as before.
        b.Fund = 100_000; Assert.Contains("the next practice gym level costs", ProgramBuilding.Blocked(t, FacilityKind.Practice));
    }

    [Fact]
    public void A_program_its_coach_has_left_finishes_it_and_drops_a_plan()
    {
        var t = Small(NewArena.GroundFund); NewArena.BreakGround(t, Day); t.Money.Program.Boosters = 0; for (int y = 2029; y < 2032; y++) NewArena.Summer(t, y, coached: false);
        Assert.True(NewArena.IsOpen(t)); Assert.Equal(NewArena.GroundFund, t.Money.Program.Fund);
        var plan = Small(5_000_000); NewArena.Summer(plan, 2029, coached: false); Assert.Null(plan.Money.Program.NewArena); Assert.Equal(5_000_000, plan.Money.Program.Fund);
    }

    [Fact]
    public void Nobody_who_never_asked_for_one_saves_a_word_of_it()
    {
        Assert.DoesNotContain("NewArena", JsonSerializer.Serialize(new ProgramBooks())); Assert.Null(JsonSerializer.Deserialize<ProgramBooks>("{\"Ready\":true,\"Fund\":5}")!.NewArena);
        Assert.Equal(new[] { 12_500, 24_000, 26_000 }, new[] { 10_000, 21_000, 26_000 }.Select(NewArena.SeatsFor));
    }

    [Fact]
    public void It_takes_the_best_arena_winning_seasons_and_a_bid()
    {
        var s = Career("Drake"); var c = s.World.College!; var t = s.HumanTeam; _ = s.MyProgramBooks;
        Assert.All(NewArena.Needs(c, t), n => Assert.False(n.Met)); Assert.Contains("arena level 5", s.SaveForNewArena(true)); Assert.Null(NewArena.Of(t));
        Past(c, t, (30, 5, 3), (20, 12, -1), (15, 15, -1), (15, 16, -1), (15, 16, -1), (15, 16, -1)); t.Money.Facilities.Arena.Level = 5;   // the great year is six seasons back
        Assert.Equal(new[] { true, false, false }, NewArena.Needs(c, t).Select(n => n.Met));
        c.Awards.Clear(); Qualify(s); Assert.All(NewArena.Needs(c, t), n => Assert.True(n.Met, n.What)); Assert.Null(NewArena.SaveBlocked(c, t));
        Assert.Equal("Poor", NewArena.Advise(c, t).Word); t.Money.Facilities.Practice.Level = 4; s.MyProgramBooks.Pending = FacilityKind.Practice; Assert.NotEqual("Poor", NewArena.Advise(c, t).Word); s.MyProgramBooks.Pending = null; t.Money.Facilities.Practice.Level = 5; s.MyProgramBooks.Boosters = 80; s.MyProgramBooks.Fund = NewArena.GroundFund; _out.WriteLine(NewArena.Advise(c, t).ToString()); Assert.NotEqual("Poor", NewArena.Advise(c, t).Word);
        // The assistant says so once, and again the day ground can be broken.
        var progress = new GuideProgress { SeasonsPlayed = 1, DaysPlayed = 400 }; for (int i = 0; i < 120 && FirstWeek.Owns(s, progress); i++) s.AdvanceDay();
        string? Card() => Assistant.Tasks(s, GuideStage.Strategy, progress).FirstOrDefault(x => x.Key.StartsWith("arena-", StringComparison.Ordinal))?.Title;
        Assert.Equal("The boosters would back a brand-new arena", Card()); s.SaveForNewArena(true); Assert.Equal("The fund can break ground on the new arena", Card()); s.MyProgramBooks.Fund -= 1; Assert.Null(Card());
    }

    [Fact]
    public void A_year_with_it_letter_opening_night_crowd_and_a_reload()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run575-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave"); var s = Career("Drake", 31, path); Qualify(s); var c = s.World.College!; var t = s.HumanTeam; var b = s.MyProgramBooks;
            Assert.Contains("saving for a new arena", s.SaveForNewArena(true)); b.Fund = NewArena.Price; Assert.Contains("Ground is broken", s.BreakGroundOnArena());
            Assert.Equal(2027, s.NextProgramSummer); Assert.Equal(2029, NewArena.OpensBy(c, t, s.NextProgramSummer));
            s = GameSession.Load(path); c = s.World.College!; t = s.HumanTeam; b = s.MyProgramBooks; var a = b.NewArena!; Assert.Equal((ArenaStage.Building, s.Today), (a.Stage, a.Ground!.Value));
            a.Paid = 2; b.Boosters = 70; b.Fund = NewArena.Payment; int was = t.ArenaCapacity; string old = CollegeWorld.OldGymName(t); double loud = c.HomeCourtPoints(t.Id);
            for (int i = 0; i < 400 && !s.Inbox.Any(m => m.Title.StartsWith("Boosters:", StringComparison.Ordinal)); i++) Step(s);
            var letter = Assert.Single(s.Inbox, m => m.Title.StartsWith("Boosters:", StringComparison.Ordinal)); _out.WriteLine(letter.Title + "\n" + letter.Body); Assert.EndsWith("the new arena is finished", letter.Title); Assert.Contains("Spend the booster fund", letter.Body);
            Assert.True(t.ArenaCapacity > was); Assert.Equal("Drake Arena", CollegeWorld.ArenaInWords(t)); Assert.Equal(2028, s.NextProgramSummer);
            for (int i = 0; i < 400 && !s.Inbox.Any(m => m.Title.StartsWith("Opening night at", StringComparison.Ordinal)); i++) Step(s);
            var night = Assert.Single(s.Inbox, m => m.Title.StartsWith("Opening night at", StringComparison.Ordinal)); _out.WriteLine(night.Title + "\n" + night.Body);
            var g = c.OpeningNight(t)!; Assert.Equal(night.Date, g.Date); Assert.Equal((1.0, t.ArenaCapacity), c.CrowdAt(g)); Assert.True(c.IsBigNight(g));
            Assert.Equal(1, c.GamesOf(t.Id).Count(c.IsOpeningNight)); Assert.InRange(c.HomeCourtPoints(t.Id), loud - .6, loud);
            // The timeline has both days, the old name before and the new one after.
            var line = CampusTimeline.Of(s); var ground = line.Frames.Single(f => f.Title == "Ground broken on a new arena"); var opened = line.Frames.Single(f => f.Title == "The new arena opened");
            Assert.InRange(ground.Read.NewArena, .01, .2); Assert.Equal((1.0, "Drake Arena", t.ArenaCapacity), (opened.Read.NewArena, opened.Read.ArenaName, opened.Read.Seats)); Assert.Equal((old, was), (ground.Read.ArenaName, ground.Read.Seats)); Assert.True(line.Frames[^1].Now && line.Frames[^1].Read.NewOpen);
            for (int i = 1; i < line.Frames.Count; i++) Assert.True(line.Frames[i].Day >= line.Frames[i - 1].Day);
            // A level opened after it, before a season there is written down, is drawn with the new building's seats.
            b.Campus!.Opened.Add(new(a.Opened!.Value.AddDays(20), CampusPart.Center, 1)); Assert.Equal(t.ArenaCapacity, CampusTimeline.Of(s).Frames.Single(f => f.Title.StartsWith("Academic center level 1", StringComparison.Ordinal)).Read.Seats); b.Campus.Opened.RemoveAt(b.Campus.Opened.Count - 1);
            s.SaveNow(); var back = GameSession.Load(path); Assert.Equal(JsonSerializer.Serialize(NewArena.Of(t)), JsonSerializer.Serialize(NewArena.Of(back.HumanTeam))); Assert.Equal(t.ArenaCapacity, back.HumanTeam.ArenaCapacity);
            for (int i = 0; i < 5; i++) Step(back); Assert.Single(back.Inbox, m => m.Title.StartsWith("Opening night at", StringComparison.Ordinal));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
    private static void Step(GameSession s) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }

    [AvaloniaFact]
    public void The_page_and_the_campus_show_every_stage()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false }); MainWindow? w = null;
        try
        {
            // The longest name on file, and a mid-major.
            var s = Career("Duke"); var t = s.HumanTeam; var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 1400 }; w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            bool Says(string text) => Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w!).OfType<Avalonia.Controls.TextBlock>().Any(x => x.IsEffectivelyVisible && (x.Text ?? "").Contains(text, StringComparison.Ordinal));
            ProgramViewModel Open() { vm.Navigate("Home"); vm.Navigate("Program"); Settle(); return Assert.IsType<ProgramViewModel>(vm.CurrentPage); }
            void Look(string name)
            {
                foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) })
                {
                    w!.ApplyScale(scale); w.Width = width; Settle(); var bad = LayoutCheck.Scan(w); Assert.True(bad.Count == 0, $"{name} {width} {scale}: {string.Join("; ", bad)}");
                    if (Dir is not { } dir) continue;
                    Directory.CreateDirectory(dir); if (vm.CurrentPage is ProgramViewModel) Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<Avalonia.Controls.Border>().First(x => x.Name == "ProgramArena").BringIntoView(); Settle(); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"r575-{name}-{width:0}-{scale * 100:0}.png"));
                }
                w!.ApplyScale(1); w.Width = 1480; Settle();
            }
            void Campus(string name)
            {
                CampusMap.ForgetError(); vm.Navigate(MainViewModel.CampusPage); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); Settle(); Assert.Null(CampusMap.LastRenderError); var r = page.Read!;
                // The new arena stands in front of the academic center and may cover it: its button still picks it.
                foreach (var spot in new[] { CampusSpot.Arena, CampusSpot.Practice, r.NewArena > 0 ? CampusSpot.Site : CampusSpot.Center }) Assert.Equal(spot, CampusPainter.At(r, CampusPainter.BlockOf(r, spot).Top));
                Assert.Equal(r.NewArena > 0 ? 7 : 6, page.Places.Count); if (r.NewArena > 0) { page.Picked = CampusSpot.Site; Settle(); Assert.True(Says(r.NewOpen ? r.OldName : "Being built")); Look("campus-" + name); }
                if (Dir is { } dir) foreach (bool night in new[] { false, true }) { using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, r with { Tents = night, Trucks = 2 }, night); bmp.Save(Path.Combine(dir, $"r575-map-{name}-{(night ? "night" : "day")}.png")); }
            }
            var p = Open(); Assert.False(p.ShowArena);
            _ = s.MyProgramBooks; t.Money.Facilities.Arena.Level = 5; p = Open(); Assert.True(p.ShowArena); Assert.Equal("NOT YET", p.ArenaTag); Assert.False(p.ArenaNextCommand.CanExecute(null)); Look("needs"); Campus("before");
            Qualify(s); t.Money.Facilities.Practice.Level = 5; s.MyProgramBooks.Boosters = 80; s.MyProgramBooks.Fund = 6_000_000; p = Open(); Assert.Equal("GOOD NOW", p.ArenaTag); Assert.True(Says("Stay where you are")); Look("choice");
            p.ArenaNextCommand.Execute(null); Settle(); Assert.Equal("SAVING", p.ArenaTag); Assert.False(p.ArenaNextCommand.CanExecute(null)); Assert.Equal(40, p.ArenaBar, 3); Look("saving"); vm.Navigate("Board"); Assert.Contains(Assert.IsType<BoardViewModel>(vm.CurrentPage).ProgramBuildChips, x => x.Sub.Contains("all pledged to the new arena")); vm.Navigate("Program"); Settle();
            p.ArenaStopCommand.Execute(null); Settle(); Assert.Equal("GOOD NOW", p.ArenaTag); Assert.Contains("free again", p.ArenaReply); p.ArenaNextCommand.Execute(null);
            s.MyProgramBooks.Fund = 16_000_000; p = Open(); p.ArenaNextCommand.Execute(null); Assert.Equal(ArenaStage.Saving, NewArena.Of(t)!.Stage); Assert.Equal("Yes, break ground: no way back", p.ArenaGo); Look("sure"); p.ArenaNextCommand.Execute(null); Settle();
            var a = NewArena.Of(t)!; Assert.Equal(ArenaStage.Building, a.Stage); Assert.Equal("BEING BUILT", p.ArenaTag); a.Ground = s.Today.AddDays(-200); Look("building"); Campus("ground");
            a.Paid = 2; Campus("rising"); a.Stage = ArenaStage.Open; a.Opened = s.Today; a.FirstSeason = s.World.College!.Season.Year; a.OldSeats = t.ArenaCapacity; t.ArenaCapacity = a.Seats; p = Open(); Assert.Equal("OPEN", p.ArenaTag); Assert.False(p.HasArenaGo); Look("open"); Campus("open");
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [Fact]
    public void Two_careers_play_alike_until_the_arena_is_open()
    {
        // Saving and building change money only: nobody plays or recruits differently for them.
        var s = Career("Drake"); var twin = Career("Drake"); foreach (var x in new[] { s, twin }) { Qualify(x); x.MyProgramBooks.Fund = NewArena.GroundFund; }
        NewArena.StartSaving(s.World.College!, s.HumanTeam, s.Today); NewArena.BreakGround(s.HumanTeam, s.Today);
        while (s.Today < new DateOnly(2026, 12, 20)) { s.AdvanceDay(); twin.AdvanceDay(); }
        string Scores(GameSession x) => string.Join(",", x.World.College!.Season.Games.Where(g => g.Played).Select(g => $"{g.HomePts}-{g.AwayPts}")); Assert.NotEqual("", Scores(s)); Assert.Equal(Scores(twin), Scores(s));
    }
}
