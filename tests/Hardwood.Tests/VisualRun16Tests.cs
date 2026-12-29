using System.IO.Compression;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V16 (`danny-campus-extras-dec24`, 3 and 5): the campus remembers who the save says it should and nobody else, a court or a gym is named only after them, and the student section's name and tradition are heard and seen and reach no result.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun16Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun16Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession College(string school, ulong seed = 31, string? path = null)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return GameSession.NewGame(seed, probe.World.College!.Programs.First(t => t.City == school).Id, path);
    }
    private static Team Named(GameSession s, string school) => s.World.College!.Programs.First(t => t.City == school);
    private static string TempDir() { var d = Path.Combine(Path.GetTempPath(), $"hw-v16-{Guid.NewGuid():N}"); Directory.CreateDirectory(d); return d; }
    private static void Clean(string dir) { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch (IOException) { } }

    /// <summary>A past put into a new career: seasons in his book, members of the Hall, and graduates of his (and one from before him) at clubs. Men of the lower leagues stand in for the graduates.</summary>
    internal static List<Player> Remember(GameSession s, int members = 9, int graduates = 9, int seasons = 6)
    {
        var c = s.World.College!; var me = s.HumanTeam; var hall = c.LegacyOf(me.Id); if (!c.Legacy.Contains(hall)) c.Legacy.Add(hall); string[] names = { "Marcus Whitfield-Oyelaran", "Dee Carter", "Shai Gilgeous-Alexanderson", "Tom Birch", "Andre Lott", "Wes Okafor", "Jalen Price", "Cole Hanley", "Ray Dunn", "Ty Moss", "Eli Voss", "Sam Reed" };
        for (int y = 0; y < seasons; y++) c.MyCareer.Seasons.Add(new CoachSeason { Year = 2025 - y, ProgramId = me.Id, Program = me.FullName, Wins = 24, Losses = 9, Seed = 5, Reached = 2 });
        for (int i = 0; i < members; i++) hall.Hall.Add(new LegacyInductee { PlayerId = 900000 + i, Name = names[i % names.Length], Pos = "SG", Class = 2022 + i % 5, First = 2018 + i % 5, Last = 2021 + i % 5, G = 120, Pts = 1900, Score = 20 - i, Jersey = i < 3 ? 20 + i : null });
        if (members > 1) hall.Hall.Add(new LegacyInductee { Name = "Walt Pruitt", Pos = "head coach", IsCoach = true, Class = 2020, First = 2005, Last = 2019, CoachRecord = "300-150 in 15 seasons", Score = 19.5 });
        var men = s.League.Teams[3].Roster.Take(graduates / 3).Concat(s.World.Clubs.SelectMany(t => t.Roster).Where(p => p.Age(s.Today) is > 22 and < 30).Take(graduates - graduates / 3)).ToList();
        for (int i = 0; i < men.Count; i++) { c.Ties.Remove(men[i].Id); c.Alumni[men[i].Id] = new Alumnus(me.Id, 2022 + i % 5); }
        return men;
    }

    [AvaloniaFact]
    public void The_hall_and_the_walk_draw_at_every_length()
    {
        var s = College("Drake"); var men = Remember(s); var c = s.World.College!; int n = 0;
        void Draw(string name, CampusRead r, bool night = false)
        {
            using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, r, night); n++;
            if (Dir is { } dir) { Directory.CreateDirectory(dir); bmp.Save(Path.Combine(dir, $"memory-{name}.png")); }
        }
        s.HumanTeam.Money.Program.Look = CampusLook.Plain with { Gym = "Marcus Whitfield-Oyelaran" }; var d = CampusRead.Of(s, s.HumanTeam) with { Time = CampusTime.Green, Tents = false, Trucks = 0 }; var m = d.Memory; Assert.Equal((10, 9), (m.Hall.Count, m.Walk.Count));
        Draw("some", d); Draw("none", d with { Memory = CampusMemory.None }); Draw("night", d with { Arena = 5, Gym = 5, Center = 3, Seats = 18000 }, true); Draw("winter", d with { Time = CampusTime.Winter, Arena = 4, Gym = 3 });
        var many = Enumerable.Range(0, 60).Select(i => m.Walk[i % m.Walk.Count] with { Top = i % 3 == 0 }).ToList(); Draw("many", d with { Memory = m with { Walk = many, Hall = Enumerable.Repeat(m.Hall[0], 40).ToList() }, Look = new(CampusStyle.Stone), Arena = 5, Gym = 1, Seats = 15000 }); Draw("fading", d with { Fading = true });
        // The new places can be clicked, and take no click from the old ones.
        Point Mid(CampusSpot x, double z) { var b = CampusPainter.BlockOf(d, x); return CampusPainter.Ip(b.X + b.W / 2, b.Y + b.D, z); }
        foreach (int arena in new[] { 1, 3, 5 }) { var r = d with { Arena = arena, Gym = arena, Seats = 4000 * arena }; Assert.Equal(CampusSpot.Hall, CampusPainter.At(r, Mid(CampusSpot.Hall, 2.6))); var w = CampusPainter.BlockOf(r, CampusSpot.Walk); Assert.Equal(CampusSpot.Walk, CampusPainter.At(r, CampusPainter.Ip(w.X + 1, w.Y + w.D / 2))); foreach (var spot in new[] { CampusSpot.Arena, CampusSpot.Practice, CampusSpot.Center }) { var b = CampusPainter.BlockOf(r, spot); Assert.Equal(spot, CampusPainter.At(r, CampusPainter.Ip(b.X + b.W / 2, b.Y + b.D, b.H * .4))); } }
        foreach (var t in c.Programs) { using var bmp = new RenderTargetBitmap(new PixelSize(148, 69)); using var g = bmp.CreateDrawingContext(); CampusPainter.Paint(g, CampusRead.Of(s, t) with { Memory = m }, t.Id % 2 == 0); }
        _out.WriteLine($"{n} pictures, {c.Programs.Count} programs; {men.Count} graduates");
    }

    /// <summary>Who is remembered: his own graduates who had a club, on the walk; those from before him apart; a visit shows every graduate of the career; a past day only those of its time.</summary>
    [Fact]
    public void Only_the_right_men_are_remembered()
    {
        var s = College("Duke"); var c = s.World.College!; var me = s.HumanTeam; var first = CampusMemory.Of(s, me); Assert.Empty(first.Hall); Assert.Empty(first.Walk); Assert.NotEmpty(first.Before); Assert.All(first.Before, p => Assert.True(p.Top)); _out.WriteLine($"Duke's before him: {string.Join(", ", first.Before.Select(p => p.Player.Name))}");
        var men = Remember(s, seasons: 3); var m = CampusMemory.Of(s, me);   // his seasons: 2023 to 2025, so classes 2024 to 2026
        Assert.Equal(men.Where(p => c.Alumni[p.Id].Year >= 2024).Select(p => p.Id).OrderBy(x => x), m.Walk.Select(p => p.Player.Id).OrderBy(x => x)); Assert.Equal(m.Walk.OrderBy(p => p.Class).Select(p => p.Class), m.Walk.Select(p => p.Class)); Assert.All(m.Before, p => Assert.True(p.Top && p.Class < 2024)); Assert.Equal(m.Hall.OrderByDescending(h => h.Score).Select(h => h.Name), m.Hall.Select(h => h.Name));
        var then = m.On(new(2025, 4, 9), 2025); Assert.All(then.Walk, p => Assert.True(p.Class <= 2024)); Assert.NotEmpty(then.Walk); Assert.Contains(m.Walk, p => p.Top); Assert.All(then.Walk, p => Assert.Equal((false, ""), (p.Top, p.Now))); Assert.All(then.Hall, h => Assert.True(h.Class <= 2025)); Assert.True(then.Hall.Count < m.Hall.Count);
        // A graduate no club wanted has no stone; a drafted one keeps his.
        AlumnusLine Line(Player p, bool retired) => new(p, 2026, "", "", false, retired, 0, 0, p.Draft); var young = c.Programs[0].Roster[0]; Assert.Null(young.Draft); int? was = young.TeamId; young.TeamId = null;
        Assert.False(CampusMemory.TurnedPro(Line(young, true), null, false)); Assert.False(CampusMemory.TurnedPro(Line(young, false), null, false)); Assert.True(CampusMemory.TurnedPro(Line(young, false), new CareerTotals { Games = 3 }, false)); Assert.True(CampusMemory.TurnedPro(Line(young, true), null, true)); young.TeamId = was;
        // Years on he still has none: a man of 28 and more nobody signed, retired in the save.
        var never = s.World.Clubs.SelectMany(t => t.Roster).First(p => p.Age(s.Today) >= 28 && p.Draft == null && !s.League.Careers.ContainsKey(p.Id) && !s.PlayedBelow().Contains(p.Id)); c.Ties.Remove(never.Id); c.Alumni[never.Id] = new Alumnus(me.Id, 2025); Assert.Contains(CampusMemory.Of(s, me).Walk, p => p.Player == never);
        s.FindTeam(never.TeamId!.Value)!.Roster.Remove(never); never.TeamId = null; s.League.Retired.Add(never); Assert.DoesNotContain(CampusMemory.Of(s, me).Walk, p => p.Player == never);
        // Another program: all its graduates of this career, whoever coached them.
        var unc = Named(s, "North Carolina"); c.Alumni[men[0].Id] = new Alumnus(unc.Id, 2024); Assert.Contains(CampusMemory.Of(s, unc).Walk, p => p.Player == men[0]);
        // The names: the Hall's, and his own only after ten seasons here.
        Assert.DoesNotContain(s.Coach.Name, CampusMemory.Honourable(s, me)); for (int y = 0; y < 7; y++) c.MyCareer.Seasons.Add(new CoachSeason { Year = 2015 + y, ProgramId = me.Id }); Assert.Contains(s.Coach.Name, CampusMemory.Honourable(s, me)); Assert.DoesNotContain(s.Coach.Name, CampusMemory.Honourable(s, unc));
    }

    /// <summary>A twin with nothing named plays the same games; the names come back from the save and are on the floor; a name nobody has earned is refused; a look saved by V15 has none of them.</summary>
    [Fact]
    public void The_names_are_kept_and_change_no_result()
    {
        var dir = TempDir();
        try
        {
            var s = College("Drake", path: Path.Combine(dir, "a.hwsave")); var twin = College("Drake", path: Path.Combine(dir, "b.hwsave")); foreach (var x in new[] { s, twin }) Remember(x); var me = s.HumanTeam;
            s.SetCampusLook(CampusLook.Plain with { Court = "Nobody Atall", Gym = "Dee Carter" }); Assert.Equal(("", "Dee Carter"), (me.Money.Program.Look!.Court, me.Money.Program.Look.Gym)); var look = CampusLook.Plain with { Court = "Dee Carter", Gym = "Walt Pruitt", Section = "  the <Dog>   Pound ", Tradition = StudentTradition.Bounce }; s.SetCampusLook(look); look = look with { Section = "the Dog Pound" }; Assert.Equal(look, me.Money.Program.Look);
            s.SetCampusLook(look with { Section = "" }); Assert.Equal(StudentTradition.None, me.Money.Program.Look!.Tradition); s.SetCampusLook(look); Assert.Equal("DEE CARTER COURT", CourtRecords.For(me).CourtName);
            string Scores(GameSession x) => string.Join(";", x.World.College!.Season.Games.Where(g => g.Played).Select(g => $"{g.HomeId}-{g.AwayId} {g.HomePts}-{g.AwayPts}"));
            while (s.Today < new DateOnly(2026, 12, 12)) { s.AdvanceDay(); twin.AdvanceDay(); }
            Assert.NotEqual("", Scores(s)); Assert.Equal(Scores(twin), Scores(s)); Assert.Equal(twin.MyProgramBooks.Fund, s.MyProgramBooks.Fund); Assert.Equal(twin.World.College!.Prestige.OrderBy(x => x.Key), s.World.College!.Prestige.OrderBy(x => x.Key)); Assert.Equal(twin.Inbox.Select(x => x.Title), s.Inbox.Select(x => x.Title));
            // The first practice names them, and only at the program that has named them.
            string Night(GameSession x) => x.Inbox.First(i => i.Title.StartsWith("Midnight Madness")).Body; Assert.Contains("the Dog Pound", Night(s)); Assert.Contains("bouncing", Night(s)); Assert.DoesNotContain("Dog Pound", Night(twin)); _out.WriteLine(Night(s));
            s.SaveNow(); var again = GameSession.Load(Path.Combine(dir, "a.hwsave")); Assert.Equal(look, again.HumanTeam.Money.Program.Look); Assert.Equal("Walt Pruitt Center", CollegeWorld.GivenGym(again.HumanTeam)); Assert.Equal(10, CampusRead.Of(again, again.HumanTeam).Memory.Hall.Count);
            Assert.Null(StudentSection.Of(Named(s, "Duke"))); again.SetCampusLook(CampusLook.Plain); Assert.Null(again.HumanTeam.Money.Program.Look);
            var old = JsonSerializer.Deserialize<CampusLook>("{\"Style\":2,\"Green\":1,\"Time\":null,\"Arena\":\"The Nest\"}")!; Assert.Equal(new CampusLook(CampusStyle.Modern, CampusGreen.Statue, null, "The Nest"), old); Assert.Equal(("", "", "", StudentTradition.None), (old.Court, old.Gym, old.Section, old.Tradition));
        }
        finally { Clean(dir); }
    }

    /// <summary>College careers saved long before: nothing named, and what they do hold is remembered.</summary>
    [Theory]
    [InlineData("college-v0165.hwsave.gz")]
    [InlineData("college-v0194.hwsave.gz")]
    public void An_older_save_loads_with_nothing_named(string fixture)
    {
        var dir = TempDir(); var path = Path.Combine(dir, "career.hwsave");
        try
        {
            using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress)) using (var dst = File.Create(path)) src.CopyTo(dst);
            var s = GameSession.Load(path); var r = CampusRead.Of(s, s.HumanTeam); Assert.Equal(CampusLook.Plain, r.Look); Assert.Null(StudentSection.Of(s.HumanTeam)); Assert.Equal(s.World.College!.LegacyOf(s.HumanTeam.Id).Hall.Count, r.Memory.Hall.Count); foreach (var f in CampusTimeline.Of(s).Frames) Assert.True(f.Read.Memory.Hall.Count <= r.Memory.Hall.Count);
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void The_words_fit_the_name()
    {
        var pound = new StudentSection("The Dog Pound", StudentTradition.Keys); Assert.Equal("the Dog Pound", pound.Said); Assert.Equal("Go Big", StudentSection.CleanName(" Go Big!! ")); Assert.Equal("", StudentSection.CleanName("!?")); Assert.Equal("Blue Crew", new StudentSection("Blue Crew", 0).Said);
        Assert.Equal("DOG POUND", ArenaNight.SignOf(pound)); Assert.Equal("THE DEN", ArenaNight.SignOf(new("The Den", 0))); Assert.Equal("NORTH SHORE|NOISEMAKERS", ArenaNight.SignOf(new("North Shore Noisemakers", 0))); Assert.Null(ArenaNight.SignOf(new("Wwwwwwwwwwwwwwwwwwwwwwww", 0))); Assert.Null(ArenaNight.SignOf(null));
        Assert.NotNull(pound.Late(true, 55, 9)); Assert.Null(pound.Late(true, 55, 8)); Assert.Null(pound.Late(false, 55, 20)); Assert.Null(pound.Late(true, 61, 20)); Assert.Null(pound.AtTimeout(1)); Assert.Null((pound with { Tradition = StudentTradition.RollCall }).Late(true, 5, 30));
        // Without a name every line is the one it was; with one, some of the cheers and boos are theirs, never at a neutral floor or in a rout.
        int own = 0; foreach (var read in Enum.GetValues<CrowdRead>()) for (int i = 0; i < 60; i++) foreach (bool beaten in new[] { false, true })
        {
            string plain = CrowdCalls.Line(read, i, "Drake", beaten, false), with = CrowdCalls.Line(read, i, "Drake", beaten, false, section: pound); if (with != plain) { own++; Assert.Contains("the Dog Pound", with); Assert.False(beaten); }
            Assert.Equal(CrowdCalls.Line(read, i, "Drake", beaten, false, true, "Duke"), CrowdCalls.Line(read, i, "Drake", beaten, false, true, "Duke", pound));
        }
        Assert.Equal(40, own); var s = College("Drake"); Assert.All(s.World.College!.Programs, t => Assert.InRange(CampusLook.Clean(StudentSection.Suggest(t), StudentSection.NameMax).Length, 3, StudentSection.NameMax));
    }

    private static ArenaNight Night(StudentTradition t, bool split = false) => new()
    {
        AwayShare = 0.06, HomeColour = "#0033A0", HomeTrim = "#F4F1EA", AwayColour = "#C8102E", AwayTrim = "#F4F1EA", HomeCode = "DRA", AwayCode = "UNI", HomeArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(2), AwayArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(5), AwayName = "Panthers", Students = true, OwnSection = new("The Dog Pound", t), Split = split,
        StudentSize = .9, StudentSpirit = .9, Theme = new(NightKind.Regular), Signs = new[] { "DOG POUND", "GET LOUD", "DEFENSE" }, AwaySigns = new[] { "GO UNI" },
    };
    private static PixelMatch Match(ArenaNight night) => new(new PixelArena(PixelCourt.House(new ArenaDress("#0033A0", "#F4F1EA", "#F4F1EA", "DRAKE", "BULLDOGS", "", null, "DU", false), CourtMarkings.College, 0xFFF2F4F8, 0xFFC8102E, night)), PixelKit.Of(0xFFF2F4F8, 0xFF0033A0), PixelKit.Of(0xFFC8102E, 0xFFF2F4F8), p => PlayerLook.Of(p, new(2026, 11, 5)), p => p.Id % 55);
    private static void Run(PixelMatch m, Choreography c, double from, double to, Func<ChoreoFrame, ChoreoFrame> as_) { for (double t = from; t < to; t += .05) m.Draw(as_(c.Sample(Math.Min(t, c.Length)))); }
    private static void Save(PixelCanvas c, string name)
    {
        if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var b = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(c.W * 2, c.H * 2, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Opaque)); var px = new int[c.W * 2 * c.H * 2]; for (int y = 0; y < c.H * 2; y++) for (int x = 0; x < c.W * 2; x++) px[y * c.W * 2 + x] = (int)c.Px[y / 2 * c.W + x / 2];
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v16-{name}.png")); b.Encode(f, SkiaSharp.SKEncodedImageFormat.Png, 100);
    }

    /// <summary>The pixel students keep the tradition at the moments the commentary names, and only then.</summary>
    [Fact]
    public void The_pixel_students_keep_it()
    {
        var game = new List<Choreography>(); MovementProbe.Play(3, game.Add, stoppages: true, farBenches: true); var stop = game.First(c => c.HuddleAt != null); double at = stop.HuddleAt!.Value; var late = game.Last(c => c.Input.Events.Count > 0 && c.Input.Events[0].Period >= c.Input.Periods && c.HornAt == null); var mid = game[20];
        var roll = Match(Night(StudentTradition.RollCall)); Run(roll, game[0], 0, 2, f => f); Assert.True(roll.Crowd.Keeping > 30, $"{roll.Crowd.Keeping}"); Save(roll.Frame, "roll-call"); Run(roll, mid, 0, 4, f => f); Assert.Equal(0, roll.Crowd.Keeping);
        var bounce = Match(Night(StudentTradition.Bounce)); Run(bounce, mid, 0, 3, f => f); Assert.Equal(0, bounce.Crowd.Keeping); Run(bounce, stop, at, at + 2, f => f); Assert.True(bounce.Crowd.Keeping > 30); Save(bounce.Frame, "bounce");
        var keys = Match(Night(StudentTradition.Keys)); ChoreoFrame End(ChoreoFrame f, int home) => f with { Clock = 40, HomeScore = home, AwayScore = 60 }; Run(keys, late, 0, 3, f => End(f, 68)); Assert.Equal(0, keys.Crowd.Keeping); Run(keys, late, 0, 3, f => End(f, 74)); Assert.True(keys.Crowd.Keeping > 30); Save(keys.Frame, "keys"); Run(keys, mid, 0, 3, f => f); Assert.Equal(0, keys.Crowd.Keeping);
        var none = Match(Night(StudentTradition.None)); Run(none, game[0], 0, 2, f => f); Run(none, stop, at, at + 2, f => f); Assert.Equal(0, none.Crowd.Keeping);
    }

    private static void Ui(GameSession s, Action<MainViewModel, MainWindow, Action> run)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; CampusMap.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } w!.CaptureRenderedFrame()?.Dispose(); }
        try { var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 960 }; w.Show(); vm.AttachSession(s); run(vm, w, Settle); Assert.Null(CampusMap.LastRenderError); }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static void Shoot(MainWindow w, string name) { if (Dir is not { } dir) return; Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name + ".png")); }

    /// <summary>A home game of each tradition, played to its end: the students are named in the commentary, the tradition is told when it happens and no more, and the box is the one of a game with nobody named.</summary>
    [AvaloniaFact]
    public void The_commentary_knows_them()
    {
        string? box = null; bool keysSeen = false;
        foreach (var tradition in Enum.GetValues<StudentTradition>())
        {
            var s = College("Duke"); if (tradition != StudentTradition.None) s.SetCampusLook(CampusLook.Plain with { Section = "The Dog Pound", Tradition = tradition });
            while (!(s.NextClubGame is { } n && n.Date == s.Today && n.Home && !n.Neutral)) s.AdvanceDay();
            Ui(s, (vm, w, settle) =>
            {
                var (game, played) = s.BeginLiveDay(); var live = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false }; var led = new List<bool>(); while (!live.Complete) live.StepOne();
                var said = live.SaidForTest.Select(l => l.Text).ToList(); string now = string.Join("|", game!.Result.Plays.Select(p => $"{p.Period} {p.Clock:0.0} {p.Kind} {p.HomeScore}-{p.AwayScore}")); box ??= now; Assert.Equal(box, now);
                var own = said.Where(l => l.Contains("the Dog Pound")).ToList(); _out.WriteLine($"{tradition}: {live.HomeTeam.City} {live.HomeScoreForTest()}: {string.Join(" / ", own)}"); if (tradition == StudentTradition.None) { Assert.Empty(own); return; }
                Assert.Contains(own, l => !l.Contains("Roll call") && !l.Contains("bounc") && !l.Contains("keys"));
                Assert.Equal(tradition == StudentTradition.RollCall ? 1 : 0, own.Count(l => l.StartsWith("Roll call from the Dog Pound: "))); int b = own.Count(l => l.Contains("bounc")); Assert.True(tradition == StudentTradition.Bounce ? b is 1 or 2 : b == 0); int k = own.Count(l => l.Contains("keys")); Assert.True(k <= (tradition == StudentTradition.Keys ? 1 : 0)); keysSeen |= k > 0;
                s.FinishLiveDay(game!, played);
            });
        }
        Assert.True(keysSeen, "this game is a safe home win: pick another day if it no longer is");
    }

    /// <summary>The page: the two cards with their names, the court and the gym named from the lists, the section named and given a tradition, and none of it on a past day or a visit.</summary>
    [AvaloniaFact]
    public void The_page_remembers_and_names()
    {
        var s = College("Drake");
        Ui(s, (vm, w, settle) =>
        {
            vm.Navigate(MainViewModel.CampusPage); settle(); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); var view = w.GetVisualDescendants().OfType<CampusView>().Last(v => ReferenceEquals(v.DataContext, page));
            T Find<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().First(b => b.Name == name); bool Says(string text) => view.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && b.Text?.Contains(text, StringComparison.Ordinal) == true);
            page.Picked = CampusSpot.Hall; settle(); Assert.True(Says("Nobody yet")); Assert.False(page.HasPips); Assert.False(page.ShowAll); page.Picked = CampusSpot.Walk; settle(); Assert.True(Says("No plaques yet")); page.Customizing = true; page.Naming = true; settle(); Assert.True(Says("Nobody to honour yet")); Assert.False(Find<ComboBox>("CampusCourtFor").IsEffectivelyVisible); page.Customizing = false;
            var men = Remember(s); var undo = VisualRun13Tests.Fill(s); undo(); page.Refresh(); page.Picked = CampusSpot.Hall; settle(); Assert.True(Says("10 members")); Assert.True(Says("Marcus Whitfield-Oyelaran")); Assert.True(Says("Coach, class of 2020")); Assert.True(Says("And 4 more.")); Assert.Equal(CampusViewModel.MembersMost, page.Members.Count); Shoot(w, "v16-hall");
            page.Picked = CampusSpot.Walk; settle(); Assert.True(Says("9 plaques")); Assert.True(Says("9 of your graduates turned pro, 3 in the")); var link = view.GetVisualDescendants().OfType<PlayerLink>().First(l => l.IsEffectivelyVisible); Assert.Contains(link.Player, men); Shoot(w, "v16-walk");
            // A past day: only who was there, nobody's club of today, and nothing to name.
            var back = VisualRun13Tests.Fill(s); page.Refresh(); page.Picked = CampusSpot.Walk; page.FrameAt = 2; settle(); Assert.True(page.Past); Assert.InRange(page.Members.Count, 0, 8); Assert.All(page.Members, m => Assert.DoesNotContain(",", m.Line)); Assert.True(page.Read!.Memory.Walk.Count < 9); Assert.DoesNotContain("now", page.CardText); page.Customizing = true; Assert.False(page.ShowCustomize); page.ToTodayCommand.Execute(null); back(); page.Refresh();
            page.Picked = CampusSpot.Practice; settle(); Assert.Equal("Practice gym", page.CardName); page.Customizing = false; page.ToggleCustomizeCommand.Execute(null); settle(); Assert.True(page.Styling); Assert.True(Says("Building style")); page.CustomTabs[1].Go.Execute(null); settle(); Assert.False(Says("Building style"));
            var court = Find<ComboBox>("CampusCourtFor"); Assert.True(court.IsEffectivelyVisible); Assert.Equal("As it was", court.SelectedItem); court.SelectedItem = "Dee Carter"; Find<ComboBox>("CampusGymFor").SelectedItem = "Walt Pruitt"; settle(); Assert.Equal(("Dee Carter", "Walt Pruitt"), (page.Read!.Look.Court, page.Read.Look.Gym)); Assert.Equal("Dee Carter", court.SelectedItem);
            var box = Find<TextBox>("CampusSectionName"); Assert.Equal("The Dog Pound", box.Text); Assert.False(Find<ItemsControl>("CampusTraditions").IsEffectivelyVisible); page.NameSectionCommand.Execute(null); settle(); Assert.True(Says("The Dog Pound it is")); page.Traditions[3].Go.Execute(null); settle(); Assert.Equal(StudentTradition.Keys, page.Read!.Look.Tradition); Assert.True(Says("They jingle their keys")); Assert.Equal("Dee Carter", page.Read.Look.Court);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) }) { w.ApplyScale(scale); w.Width = width; settle(); Shoot(w, $"v16-names-{width:0}-{scale * 100:0}"); } w.ApplyScale(1); w.Width = 1480; settle();
            page.Picked = CampusSpot.Practice; settle(); Assert.Equal("Walt Pruitt Center", page.CardName); page.Picked = CampusSpot.Arena; settle(); Assert.True(Says("They play on Dee Carter Court.")); page.ToggleCustomizeCommand.Execute(null); page.Naming = true; settle(); Find<ComboBox>("CampusCourtFor").SelectedItem = "As it was"; page.ForgetSectionCommand.Execute(null); settle(); Assert.Equal(("", "", StudentTradition.None, "Walt Pruitt"), (page.Read!.Look.Court, page.Read.Look.Section, page.Read.Look.Tradition, page.Read.Look.Gym));
            page.Picked = CampusSpot.Hall; settle(); page.AllMembersCommand.Execute(null); settle(); var team = Assert.IsType<TeamViewModel>(vm.CurrentPage); Assert.Equal((s.HumanTeam, TeamViewModel.LegacyTab), (team.Team, team.SelectedTab));
            vm.ShowCampus(Named(s, "Duke")); settle(); var visit = (CampusViewModel)vm.CurrentPage!; visit.Picked = CampusSpot.Walk; settle(); Assert.Equal("No plaques yet", visit.CardLevel); Assert.Contains("others from here are in the", visit.CardText); Assert.Equal(CampusViewModel.MembersMost, visit.Members.Count); Assert.All(visit.Members, m => Assert.True(m.HasLink && m.Line.StartsWith("Before this career, "))); Shoot(w, "v16-visit"); visit.Picked = CampusSpot.Hall; Assert.Equal("Nobody yet", visit.CardLevel); Assert.False(visit.CanCustomize); visit.Customizing = true; Assert.False(visit.ShowCustomize);
        });
    }

    /// <summary>Opt-in: <c>HW_MEMORY=Duke:4</c> with HW_SCREENSHOT_DIR plays that many seasons and pictures the hall, the walk and a named floor from what the career itself did.</summary>
    [AvaloniaFact]
    public void Years_of_memory()
    {
        if (Dir == null || Environment.GetEnvironmentVariable("HW_MEMORY") is not { Length: > 0 } ask) return; var (school, years) = (ask.Split(':')[0], int.Parse(ask.Split(':')[1]));
        var s = College(school); s.SetCampusLook(CampusLook.Plain with { Section = StudentSection.Suggest(s.HumanTeam), Tradition = StudentTradition.Bounce });
        while (s.Today < new DateOnly(2026 + years, 12, 1)) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); if (!s.Employed || !s.InCollege) { _out.WriteLine($"out of the job on {s.Today}"); return; } }
        Ui(s, (vm, w, settle) =>
        {
            var m = CampusMemory.Of(s, s.HumanTeam); _out.WriteLine($"{s.Today}: hall {string.Join("; ", m.Hall.Select(h => $"{h.Name} {h.Class} {h.Jersey}"))}\nwalk {string.Join("; ", m.Walk.Select(p => $"{p.Player.Name} {p.Class} {p.Now}"))}\nbefore {string.Join("; ", m.Before.Select(p => p.Player.Name))}");
            if (m.Hall.Count > 0) s.SetCampusLook(s.HumanTeam.Money.Program.Look! with { Court = m.Hall[0].Name, Gym = m.Hall[^1].Name });
            vm.Navigate(MainViewModel.CampusPage); settle(); var page = (CampusViewModel)vm.CurrentPage!; page.Night = false; page.Picked = CampusSpot.Hall; settle(); Shoot(w, "memory-years-hall"); page.Picked = CampusSpot.Walk; settle(); Shoot(w, "memory-years-walk");
            while (!(s.NextClubGame is { } n && n.Date == s.Today && n.Home && !n.Neutral)) s.AdvanceDay();
            AppSettings.Current.PixelMatch = true; w.Height = 900; var (game, played) = s.BeginLiveDay(); var live = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = live; if (live.MomentUp) live.SkipMomentCommand.Execute(null);
            bool shot = false; for (int k = 0; k < 9000 && !shot; k++) { live.Play(0.05); if (live.MatchFrame?.Script is { HuddleAt: { } h } c && live.MatchFrame.Time > h + 1.5 && live.MatchFrame.Time < (c.InboundCaught ?? h + 3)) { shot = true; } } _out.WriteLine($"a timeout pictured: {shot}; {live.Commentary}");
            settle(); Shoot(w, "memory-years-close-up"); live.PixelWhole = true; settle(); Shoot(w, "memory-years-whole-court"); vm.InLiveGame = false;
        });
    }
}

internal static class LiveScore { public static string HomeScoreForTest(this LiveGameViewModel live) => $"{live.BarHomeScore}-{live.BarAwayScore}"; }
