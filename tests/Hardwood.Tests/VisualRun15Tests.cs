using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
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

/// <summary>Visual run V15 (`danny-campus-extras-dec24`): a coach's own look for his campus is kept and reaches no result, the arena's new name shows where its name is shown, Main Street follows the program, and the small life comes a few days a season.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun15Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun15Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static GameSession College(string school, ulong seed = 31, string? path = null)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return GameSession.NewGame(seed, probe.World.College!.Programs.First(t => t.City == school).Id, path);
    }
    private static Team Named(GameSession s, string school) => s.World.College!.Programs.First(t => t.City == school);
    private static IReadOnlyList<CampusShop> All(ShopState x) => CampusShop.Street(1, 1, false).Select(s => s with { State = x }).ToList();

    [AvaloniaFact]
    public void Every_look_draws()
    {
        var s = College("Drake"); var c = s.World.College!; int n = 0;
        void Draw(string name, CampusRead r, bool night)
        {
            using var bmp = new RenderTargetBitmap(new PixelSize(1480, 690)); using (var g = bmp.CreateDrawingContext()) CampusPainter.Paint(g, r, night); n++;
            if (Dir is { } dir) { Directory.CreateDirectory(dir); bmp.Save(Path.Combine(dir, $"extras-{name}.png")); }
        }
        var d = CampusRead.Of(s, s.HumanTeam) with { Time = CampusTime.Green, Trucks = 0, Tents = false, Street = All(ShopState.Open) };
        foreach (var style in Enum.GetValues<CampusStyle>()) foreach (var green in Enum.GetValues<CampusGreen>())
            { int l = 1 + ((int)style + (int)green) % 5; Draw($"{style}-{green}", d with { Look = new(style, green), Arena = l, Gym = l, Center = 1, Seats = 3000 * l, Time = (CampusTime)((int)style % 3) }, false); }
        Draw("small-shops-l5", d with { Arena = 5, Gym = 5, Center = 3, Seats = 18000, Look = new(Arena: "The Nest") }, false); Draw("closed", d with { Arena = 2, Street = All(ShopState.Closed), Fading = true }, false); Draw("lots", d with { Street = All(ShopState.Lot) }, false);
        var duke = Named(s, "Duke"); foreach (var green in Enum.GetValues<CampusGreen>()) Draw($"rival-{green}", d with { Look = new(Green: green), Life = new(duke, s.Today) }, false);
        Draw("parade", d with { Arena = 4, Gym = 4, Seats = 12000, Life = new(Parade: CampusLife.NationalTitle) }, false); Draw("parade-night", d with { Arena = 3, Seats = 9000, Look = new(CampusStyle.Stone, CampusGreen.Statue), Life = new(Parade: CampusLife.NationalTitle) }, true);
        foreach (var t in c.Programs) { using var bmp = new RenderTargetBitmap(new PixelSize(148, 69)); using var g = bmp.CreateDrawingContext(); CampusPainter.Paint(g, CampusRead.Of(s, t) with { Look = new((CampusStyle)(t.Id % 3), CampusGreen.Statue), Life = new(duke, s.Today, "x") }, t.Id % 2 == 0); }
        if (Dir is { } sheet)
        {
            using var bmp = new RenderTargetBitmap(new PixelSize(1480, 1380));
            using (var g = bmp.CreateDrawingContext()) { int i = 0; foreach (var t in c.Programs.GroupBy(Mascots.Of).OrderBy(x => x.Key).Select(x => x.First()).Take(40)) { using (g.PushTransform(Avalonia.Matrix.CreateTranslation(-870 + i % 8 * 185, -215 + i / 8 * 270))) using (g.PushClip(new Rect(870, 215, 180, 265))) CampusPainter.Paint(g, d with { Program = t, Look = new(Green: CampusGreen.Statue) }, false); i++; } }
            bmp.Save(Path.Combine(sheet, "extras-statues.png"));
        }
        _out.WriteLine($"{n} pictures and {c.Programs.Count} programs");
    }

    private static string TempDir() { var d = Path.Combine(Path.GetTempPath(), $"hw-v15-{Guid.NewGuid():N}"); Directory.CreateDirectory(d); return d; }
    private static void Clean(string dir) { SqliteConnection.ClearAllPools(); try { Directory.Delete(dir, true); } catch (IOException) { } }
    private static string Scores(GameSession s) => string.Join(";", s.World.College!.Season.Games.Where(g => g.Played).Select(g => $"{g.HomeId}-{g.AwayId} {g.HomePts}-{g.AwayPts}"));

    /// <summary>A twin with nothing changed plays the same games, holds the same money and lands the same prospects; the look comes back from the save, and the name is on the floor, the schedule, Pre-game and the broadcast.</summary>
    [Fact]
    public void The_look_is_kept_and_changes_no_result()
    {
        var dir = TempDir();
        try
        {
            var s = College("Drake", path: Path.Combine(dir, "a.hwsave")); var twin = College("Drake", path: Path.Combine(dir, "b.hwsave")); var me = s.HumanTeam; var look = new CampusLook(CampusStyle.Modern, CampusGreen.Statue, CampusTime.Winter, "The Nest");
            Assert.Null(me.Money.Program.Look); Assert.Equal("Knapp Center", CollegeWorld.ArenaInWords(me)); string floor = CourtRecords.For(me).Arena; s.SetCampusLook(look with { Arena = "  the   Knapp <Center>?? " }); Assert.Equal("the Knapp Center", me.Money.Program.Look!.Arena); s.SetCampusLook(look with { Arena = "knapp center" }); Assert.Equal("", me.Money.Program.Look!.Arena); Assert.Equal(floor, CourtRecords.For(me).Arena); s.SetCampusLook(look);
            // A long name of its own, typed back in, is no new name.
            var gators = College("Florida"); gators.SetCampusLook(CampusLook.Plain with { Arena = CollegeWorld.ArenaInWords(gators.HumanTeam)! }); Assert.Null(gators.HumanTeam.Money.Program.Look); var dawgs = College("Washington"); Assert.True(CollegeWorld.ArenaInWords(dawgs.HumanTeam)!.Length > CampusLook.NameMax); dawgs.SetCampusLook(CampusLook.Plain with { Arena = CollegeWorld.ArenaInWords(dawgs.HumanTeam)! }); Assert.Null(dawgs.HumanTeam.Money.Program.Look);
            while (s.Today < new DateOnly(2026, 12, 20)) { s.AdvanceDay(); twin.AdvanceDay(); if (s.Today.Day == 15) _ = CampusRead.Of(s, me); }
            Assert.NotEqual("", Scores(s)); Assert.Equal(Scores(twin), Scores(s)); Assert.Equal(twin.MyProgramBooks.Fund, s.MyProgramBooks.Fund); Assert.Equal(twin.World.College!.Prestige.OrderBy(x => x.Key), s.World.College!.Prestige.OrderBy(x => x.Key));
            Assert.Equal(twin.World.College.Programs.SelectMany(t => t.Roster).Select(p => (p.Id, p.CurrentAbility)), s.World.College.Programs.SelectMany(t => t.Roster).Select(p => (p.Id, p.CurrentAbility)));
            string Prospects(GameSession x) => string.Join(";", x.World.College!.Recruits.OrderBy(r => r.Key).Select(r => $"{r.Key} {r.Value.CommittedTo} {r.Value.CommittedOn} {r.Value.Offered}")); Assert.NotEqual("", Prospects(s)); Assert.Equal(Prospects(twin), Prospects(s));
            s.SaveNow(); var again = GameSession.Load(Path.Combine(dir, "a.hwsave")); var t = again.HumanTeam; Assert.Equal(look, t.Money.Program.Look); var r = CampusRead.Of(again, t); Assert.Equal((look, "The Nest", CampusTime.Winter), (r.Look, r.ArenaName, r.Time)); Assert.Equal("THE NEST", CourtRecords.For(t).Arena); Assert.Equal("THE NEST", ArenaDress.For(t, null, again.World.College!.Programs[0], again.World.College).Court!.Arena);
            Assert.StartsWith("The Nest", again.World.College!.HomeCourtLine(t.Id)); Assert.All(again.World.College.Programs.Where(p => p != t), p => Assert.Null(p.Money.Program.Look)); var line = CampusTimeline.Of(again); Assert.All(line.Frames, f => Assert.Equal(CampusTime.Winter, f.Read.Time));
            again.SetCampusLook(CampusLook.Plain); Assert.Null(t.Money.Program.Look); Assert.Equal("Knapp Center", CollegeWorld.ArenaInWords(t));
        }
        finally { Clean(dir); }
    }

    /// <summary>College careers saved long before: no look, no name, Main Street by today's standing, and no street invented for the days before the log.</summary>
    [Theory]
    [InlineData("college-v0165.hwsave.gz")]
    [InlineData("college-v0194.hwsave.gz")]
    public void An_older_save_has_the_plain_campus(string fixture)
    {
        var dir = TempDir(); var path = Path.Combine(dir, "career.hwsave");
        try
        {
            using (var src = new GZipStream(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", fixture)), CompressionMode.Decompress)) using (var dst = File.Create(path)) src.CopyTo(dst);
            var s = GameSession.Load(path); Assert.All(s.World.College!.Programs, t => Assert.Null(t.Money.Program.Look)); var r = CampusRead.Of(s, s.HumanTeam); Assert.Equal(CampusLook.Plain, r.Look); Assert.Equal(5, r.Street.Count);
            var log = CampusLog.Of(s, s.HumanTeam)!; Assert.Equal(r.PrestigeRank, log.SinceRank); (log.SinceRank, log.BestRank) = (null, null); Assert.Empty(log.StreetOn(s.Today)); Assert.DoesNotContain("Rank\":null", System.Text.Json.JsonSerializer.Serialize(log)); Assert.DoesNotContain("Look", System.Text.Json.JsonSerializer.Serialize(new ProgramBooks()));
        }
        finally { Clean(dir); }
    }

    [Fact]
    public void A_name_is_cleaned()
    {
        foreach (var (typed, kept) in new[] { ("", ""), ("  ", ""), ("...", ""), ("  The   Nest ", "The Nest"), ("Danny’s Place", "Danny's Place"), ("A/B <b>", "AB b"), ("Pabellón Ñ", "Pabellón Ñ"), ("\u4F53\u80B2", ""), ("one\ntwo", "one two") }) Assert.Equal(kept, CampusLook.Clean(typed));
        Assert.Equal(CampusLook.NameMax, CampusLook.Clean(new string('W', 80)).Length); Assert.Equal("", CampusLook.Clean(null));
    }

    [Fact]
    public void Main_street_follows_the_program()
    {
        string Row(int now, int best, bool fading = false) => string.Concat(CampusShop.Street(now, best, fading).Select(x => x.State switch { ShopState.Open => 'o', ShopState.Closed => 'c', _ => '.' }));
        Assert.Equal("ooooo", Row(1, 1)); Assert.Equal(".....", Row(300, 300)); Assert.Equal("ooo..", Row(90, 90)); Assert.Equal("oooo.", Row(65, 55)); Assert.Equal("oooc.", Row(80, 55)); Assert.Equal("occcc", Row(260, 10)); Assert.Equal("ooooc", Row(20, 20, true)); Assert.Equal("o....", Row(200, 200, true)); Assert.Equal(Row(30, 30), Row(30, 200));
        var s = College("Drake"); var log = CampusLog.Of(s, s.HumanTeam)!; int now = CampusRead.Of(s, s.HumanTeam).PrestigeRank; Assert.Equal(now, log.SinceRank); Assert.True(log.BestRank <= now); Assert.Equal(CampusRead.Of(s, s.HumanTeam).Street, log.StreetOn(s.Today));
        // A better season on record keeps the building after the fall, and only from that season on.
        log.Seasons.Add(new(2027, new(2028, 4, 3), 30, 5, 3, 20, 1, 9000, 5, 9000)); log.Seasons.Add(new(2028, new(2029, 4, 3), 9, 20, null, 170, .4, 3000, -1, 9000)); Assert.Equal(ShopState.Lot, log.StreetOn(new(2027, 1, 1))[4].State); Assert.Equal(ShopState.Open, log.StreetOn(new(2028, 5, 1))[4].State); Assert.Equal(ShopState.Closed, log.StreetOn(new(2029, 5, 1))[4].State); Assert.Equal(ShopState.Closed, CampusRead.Of(s, s.HumanTeam).Street[4].State); Assert.Equal((36, 30), (log.StreetOn(new(2029, 5, 1))[4].OpensAt, log.StreetOn(new(2027, 1, 1))[4].OpensAt));
        // A log from before Main Street, at a great program that has fallen: its past seasons show the closed places today's street does.
        var d = College("Duke"); var old = CampusLog.Of(d, d.HumanTeam)!; (old.SinceRank, old.BestRank) = (null, null); old.Seasons.Add(new(2025, d.Today.AddDays(-1), 9, 20, null, 80, .4, 3000, -1, 9000)); d.AdvanceDay(); Assert.Null(old.SinceRank); Assert.Equal(ShopState.Closed, old.StreetOn(d.Today)[4].State); Assert.Empty(old.StreetOn(d.Today.AddDays(-30)));
    }

    /// <summary>A season at Duke and one at Drake: the rival's paint is there only within a week of a game with the first rival, a few times a year, and never for somebody else.</summary>
    [Fact]
    public void The_small_life_is_a_few_days_a_season()
    {
        var s = College("Duke"); var c = s.World.College!; var me = s.HumanTeam; var unc = Named(s, "North Carolina"); var painted = new SortedSet<DateOnly>(); var games = new SortedSet<DateOnly>(); var parades = new List<(DateOnly, string)>(); string? won = null;
        for (int i = 0; i < 330 && s.Today < new DateOnly(2027, 5, 1); i++)
        {
            var life = CampusRead.Of(s, me).Life; if (life.Rival is { } r) { Assert.Same(unc, r); painted.Add(s.Today); games.Add(life.RivalDay!.Value); Assert.InRange(life.RivalDay.Value.DayNumber - s.Today.DayNumber, 0, CampusLife.RivalDays); }
            foreach (var t in c.Programs) if (CampusLife.Of(c, t, s.Today).Parade is { Length: > 0 } p && t.Id % 9 == 0) parades.Add((s.Today, p));
            if (c.Season.Year == 2026 && c.Season.ChampionId is { } id && won == null) { won = CampusLife.Of(c, c.Program(id)!, s.Today).Parade; Assert.Equal(CampusLife.NationalTitle, won); Assert.Equal("", CampusLife.Of(c, c.Program(id)!, s.Today.AddDays(9)).Parade); }
            s.AdvanceDay();
        }
        _out.WriteLine($"painted {painted.Count} days for {string.Join(", ", games)}; parades (a ninth of the programs) {string.Join("; ", parades.Select(p => $"{p.Item1:MM-dd} {p.Item2}"))}"); Assert.InRange(games.Count, 1, 4); Assert.InRange(painted.Count, 5, 28); Assert.NotNull(won); Assert.Contains(parades, p => p.Item2 != CampusLife.NationalTitle && p.Item2.StartsWith("the ") && p.Item2.EndsWith(" title"));
    }

    private static void Ui(GameSession s, Action<MainViewModel, MainWindow, Action> run)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; CampusMap.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false }); MainWindow? w = null;
        void Settle() { for (int i = 0; i < 8; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } w!.CaptureRenderedFrame()?.Dispose(); }
        try { var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 960 }; w.Show(); vm.AttachSession(s); run(vm, w, Settle); Assert.Null(CampusMap.LastRenderError); }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static void Shoot(MainWindow w, string name) { if (Dir is not { } dir) return; Directory.CreateDirectory(dir); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name + ".png")); }

    /// <summary>The page: each choice paints a new picture and lights its button, the name is typed and taken back, Main Street has a card, and there is nothing to choose on a past day or on somebody else's campus.</summary>
    [AvaloniaFact]
    public void The_page_customizes()
    {
        var s = College("Drake"); VisualRun13Tests.Fill(s);
        Ui(s, (vm, w, settle) =>
        {
            vm.Navigate(MainViewModel.CampusPage); settle(); var page = Assert.IsType<CampusViewModel>(vm.CurrentPage); var view = w.GetVisualDescendants().OfType<CampusView>().Last(v => ReferenceEquals(v.DataContext, page)); var map = view.GetVisualDescendants().OfType<CampusMap>().Single();
            T Find<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().First(b => b.Name == name); bool Says(string text) => view.GetVisualDescendants().OfType<TextBlock>().Any(b => b.IsEffectivelyVisible && b.Text?.Contains(text, StringComparison.Ordinal) == true);
            var custom = Find<Border>("CampusCustom"); Assert.False(custom.IsVisible); Find<Button>("CampusCustomize").Command!.Execute(null); settle(); Assert.True(custom.IsVisible); Assert.True(Says("Building style")); Assert.Equal(new[] { "Brick", "Fountain", "By the date" }, page.Choices.Select(x => x.Items.Single(i => i.Active).Label));
            int painted = map.Painted; page.Choices[0].Items[2].Go.Execute(null); settle(); Assert.True(map.Painted > painted); page.Choices[1].Items[1].Go.Execute(null); page.Choices[2].Items[3].Go.Execute(null); settle(); Assert.Equal(new CampusLook(CampusStyle.Modern, CampusGreen.Statue, CampusTime.Winter), page.Read!.Look); Assert.Equal(new[] { "Modern", "Mascot statue", "Winter" }, page.Choices.Select(x => x.Items.Single(i => i.Active).Label)); Assert.True(page.ShowCustomize);
            page.Naming = true; settle(); var box = Find<TextBox>("CampusArenaName"); Assert.Equal("Knapp Center", box.Text); Assert.False(Find<Button>("CampusOwnName").IsVisible); box.Text = "The Nest"; page.NameArenaCommand.Execute(null); settle(); Assert.Equal("The Nest", page.Read!.ArenaName); Assert.True(Says("It is The Nest now")); Assert.True(Find<Button>("CampusOwnName").IsVisible); Assert.Equal(CampusStyle.Modern, page.Read.Look.Style);
            foreach (var (width, scale) in new[] { (1480.0, 1.0), (1280, 1), (1280, 1.3) }) { w.ApplyScale(scale); w.Width = width; settle(); Assert.Equal(map.FindAncestorOfType<Grid>()!.Bounds.Width < CampusView.CardOverMin, Grid.GetRow(custom) == 1); Shoot(w, $"v15-custom-{width:0}-{scale * 100:0}"); } w.ApplyScale(1); w.Width = 1480; settle();
            box.Text = "  "; page.NameArenaCommand.Execute(null); Assert.Equal("The Nest", page.Read.ArenaName); Assert.Contains("Type a name", page.ArenaNote); page.Choices[1].Items[2].Go.Execute(null); Assert.Equal("", page.ArenaNote); page.OwnArenaNameCommand.Execute(null); settle(); Assert.Equal("Knapp Center", page.Read!.ArenaName); Assert.Equal("Knapp Center", box.Text);
            // A click on a shop picks Main Street, and the choices make room for its card.
            var at = CampusPainter.LotOf(3); double k = map.Bounds.Width / CampusPainter.W; var p = map.TranslatePoint(CampusPainter.Ip(at.X + at.W / 2, at.Y + at.D, 1.5) * k, w)!.Value; w.MouseMove(p); w.MouseDown(p, Avalonia.Input.MouseButton.Left); w.MouseUp(p, Avalonia.Input.MouseButton.Left); settle();
            Assert.Equal(CampusSpot.Street, page.Picked); Assert.False(page.Customizing); Assert.True(Says("Main Street")); Assert.True(Says("The street follows")); Assert.Contains("today's look", page.FrameNote); Assert.False(page.HasBuild); Assert.False(page.BuildCommand.CanExecute(null)); Shoot(w, "v15-street");
            page.Customizing = true; page.FrameAt = 2; settle(); Assert.False(page.CanCustomize); Assert.False(custom.IsVisible); Assert.False(Find<Button>("CampusCustomize").IsVisible); page.ToTodayCommand.Execute(null); Assert.True(page.CanCustomize); Assert.False(page.ShowCustomize);
            vm.ShowCampus(Named(s, "Duke")); settle(); var visit = (CampusViewModel)vm.CurrentPage!; Assert.False(visit.CanCustomize); visit.ToggleCustomizeCommand.Execute(null); Assert.False(visit.ShowCustomize); visit.Picked = CampusSpot.Street; settle(); Assert.Contains("open", visit.CardLevel); Shoot(w, "v15-visit");
        });
    }

    /// <summary>The schedule and Pre-game call the home floor by its new name.</summary>
    [AvaloniaFact]
    public void The_new_name_is_on_the_schedule_and_before_the_game()
    {
        var s = College("Drake"); s.SetCampusLook(CampusLook.Plain with { Arena = "The Nest" }); while (!(s.NextClubGame is { } n && n.Date == s.Today && n.Home && !n.Neutral)) s.AdvanceDay();
        Ui(s, (vm, w, settle) =>
        {
            vm.Navigate("Schedule & Results"); settle(); var page = (ScheduleViewModel)vm.CurrentPage!; Assert.All(page.Games.Where(g => g.Game.Home && !g.Game.Neutral), g => Assert.Equal("The Nest", g.Arena)); Assert.All(page.Games.Where(g => g.Game.Neutral), g => Assert.Equal("", g.Arena)); Assert.DoesNotContain(page.Games.Where(g => !g.Game.Home), g => g.Arena == "The Nest"); Assert.StartsWith("The Nest\n", page.Games.First(g => g.Game.Home && !g.Game.Neutral).TileTip);
            Assert.Contains(page.RivalMeetings, m => m.Contains("home, The Nest")); var pre = new PreGameViewModel(vm); pre.Refresh(); Assert.Contains("The Nest", pre.Venue);
        });
    }

    /// <summary>Opt-in: <c>HW_EXTRAS=Duke</c> with HW_SCREENSHOT_DIR plays a season with the campus and the arena's name changed, and pictures the rival's week, a home game on the renamed floor (the close-up and the whole court) and the national champion's campus.</summary>
    [AvaloniaFact]
    public void A_season_of_extras()
    {
        if (Dir == null || Environment.GetEnvironmentVariable("HW_EXTRAS") is not { Length: > 0 } school) return;
        var s = College(school); var me = s.HumanTeam; s.SetCampusLook(new(CampusStyle.Stone, CampusGreen.Statue, null, "The Nest"));
        Ui(s, (vm, w, settle) =>
        {
            w.Height = 900; AppSettings.Current.PixelMatch = true; void Page(CampusViewModel p, bool night, string name) { p.Night = night; settle(); _out.WriteLine($"{s.Today:yyyy-MM-dd} {name}: {p.NextLine}"); Shoot(w, name); }
            bool rival = false, floor = false, title = false;
            for (int i = 0; i < 330 && s.Today < new DateOnly(2027, 4, 20) && !title; i++)
            {
                var c = s.World.College!;
                if (!rival && CampusLife.Of(c, me, s.Today).Rival != null) { rival = true; vm.Navigate("Home"); vm.Navigate(MainViewModel.CampusPage); Page((CampusViewModel)vm.CurrentPage!, false, "extras-season-rival"); }
                if (CampusLife.Of(c, me, s.Today).Parade is { Length: > 0 } own) { vm.Navigate("Home"); vm.Navigate(MainViewModel.CampusPage); Page((CampusViewModel)vm.CurrentPage!, false, $"extras-season-own-parade-{s.Today:MM-dd}"); }
                if (c.Season.ChampionId is { } id) { title = true; vm.ShowCampus(c.Program(id)!); Page((CampusViewModel)vm.CurrentPage!, false, "extras-season-champion"); Assert.Contains("There is a parade", ((CampusViewModel)vm.CurrentPage!).NextLine); break; }
                if (!floor && s.NextClubGame is { } n && n.Date == s.Today && n.Home && !n.Neutral && s.Today.Month == 1)
                {
                    floor = true; var (live, played) = s.BeginLiveDay(); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; if (page.MomentUp) page.SkipMomentCommand.Execute(null);
                    for (int k = 0; k < 700; k++) page.Play(0.05); settle(); Shoot(w, "extras-season-close-up"); page.PixelWhole = true; settle(); Shoot(w, "extras-season-whole-court"); page.SimToEnd(); vm.InLiveGame = false; s.FinishLiveDay(live!, played); vm.Navigate("Home"); continue;
                }
                s.AdvanceDay();
            }
        });
    }
}
