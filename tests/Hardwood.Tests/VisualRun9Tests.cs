using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V9 (`claude/danny-pixel-match-view-dec25.md`, PV7): the buildings. Gyms, small halls and arenas; how well each is kept; and the floor's own details.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun9Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun9Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[c.W * k * c.H * k];
        for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Px[y / k * c.W + x / k] is var p && p == 0 ? 0xFF39415A : p);
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v9-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static Choreography? _trip;
    private static Choreography Trip() { if (_trip == null) { var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); _trip = all.First(c => c.Length > 8 && c.Input.Index > 3); } return _trip; }

    private static PixelMatch Match(PixelHouse h) => new(new PixelArena(h), PixelKit.Of(h.HomeKit, h.Trim), PixelKit.Of(h.AwayKit, 0xFFF2F4F8), p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static PixelMatch At(GameSession s, Team home, Team away, ArenaHall? hall = null)
    {
        var g = s.World.College is { } cw && cw.Programs.Contains(home) ? cw.GameOn(home.Id, s.Today) : null; var d = LiveGameViewModel.DressFor(s, home, away, g); var n = ArenaNight.For(s, home, away, g, d); if (hall != null) n = n with { Hall = hall };
        return Match(PixelCourt.House(d, g != null || s.World.College!.Programs.Contains(home) ? CourtMarkings.College : CourtMarkings.Nba, 0xFFF2F4F8, PixelCanvas.Hex(away.PrimaryColor), n));
    }
    private static PixelCanvas Shot(PixelMatch m) { var c = Trip(); for (double t = 0; t < 5; t += 0.05) m.Draw(c.Sample(t) with { HomeScore = 48, AwayScore = 45, Clock = 312 }); return m.Frame; }

    private static PixelHouse House(ArenaHall hall, bool students = true, PixelFloor? floor = null) => PixelCourt.House(new ArenaDress("#0033A0", "#F4F1EA", "#F4F1EA", "KENTUCKY", "WILDCATS", "", null, "UK", false), CourtMarkings.College, 0xFFF2F4F8, 0xFFC8102E,
        new ArenaNight { AwayShare = 0.06, HomeColour = "#0033A0", HomeTrim = "#F4F1EA", AwayColour = "#C8102E", AwayTrim = "#F4F1EA", HomeCode = "UK", AwayCode = "LOU", HomeArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(2), AwayArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(5), AwayName = "Cardinals", Students = students, StudentSize = 0.8, Signs = new[] { "BEAT|LOU", "GET LOUD", "DEFENSE", "BRICK", "AIRBALL" }, AwaySigns = new[] { "GO CARDS" }, Hall = hall }) with { Floor = floor };

    // ---------------------------------------------------------------- the rules
    [Fact]
    public void The_building_follows_the_clubs_seats_and_books_and_reading_it_changes_neither()
    {
        Assert.Equal((HallSize.Gym, HallSize.Hall, HallSize.Hall, HallSize.Arena), (ArenaHall.SizeOf(3999), ArenaHall.SizeOf(4000), ArenaHall.SizeOf(7999), ArenaHall.SizeOf(8000)));
        var s = GameSession.NewGame(2026, 5, null); var cw = s.World.College!;
        foreach (var t in s.League.Teams.Concat(s.World.Clubs)) { var h = ArenaHall.Of(s, t); Assert.Equal((ArenaHall.SizeOf(t.ArenaCapacity), Math.Clamp(t.Money.Facilities.Arena.Level, 1, 5)), (h.Size, h.Level)); }
        Assert.All(s.League.Teams, t => Assert.Equal(HallSize.Arena, ArenaHall.Of(s, t).Size));
        foreach (var p in cw.Programs) { bool open = p.Money.Program.Ready; var h = ArenaHall.Of(s, p); Assert.Equal(open, p.Money.Program.Ready); if (!open) { ProgramBuilding.Ensure(p, cw.Prestige.GetValueOrDefault(p.Id, 50)); Assert.Equal(h, ArenaHall.Of(s, p)); } }
        // A level built is a level shown.
        var one = cw.Programs[0]; one.Money.Facilities.Arena.Level = 4; Assert.Equal(4, ArenaHall.Of(s, one).Level);
        // Nobody's own building on a neutral floor.
        var (a, b) = (cw.Programs[0], cw.Programs[1]); var dress = ArenaDress.For(a, null) with { Neutral = true }; Assert.Equal(ArenaHall.Plain, ArenaNight.For(s, a, b, null, dress).Hall); Assert.Equal(ArenaHall.Of(s, a), ArenaNight.For(s, a, b, null, dress with { Neutral = false }).Hall);
    }

    [Fact]
    public void Nobody_sits_in_a_wall_or_behind_the_screen_and_every_building_plays()
    {
        var sheet = new PixelCanvas(PixelArena.W, PixelArena.H * 3); int row = 0, last = 0;
        foreach (var size in Enum.GetValues<HallSize>())
        {
            for (int level = 1; level <= 5; level++) foreach (bool students in new[] { true, false })
            {
                var m = Match(House(new(size, level), students)); var a = m.Arena; var hall = a.Hall; Assert.Equal((size, level), (hall.Size, hall.Level));
                Assert.All(a.Fans, f => { Assert.False(hall.Hides(f.X, f.Row) && f.From == Seat.Facing); if (f.From == Seat.Facing) Assert.True(f.Row < hall.FarRows); if (f.From == Seat.Side) Assert.True(f.Row < hall.EndCols); if (f.From == Seat.Away) Assert.True(f.Row - PixelArena.NearRow < hall.NearRows); });
                Assert.Equal(size == HallSize.Gym || level == 5 || size == HallSize.Arena && level >= 3, hall.HasScreen);   // (the hanging scoreboard: visual run V22)
                // (By where they are drawn, not by the rule that seats them.)
                if (hall.HasScreen) Assert.All(a.Fans.Where(f => f.From == Seat.Facing), f => Assert.False(Math.Abs(f.X - PixelHall.ScreenX) < hall.ScreenHalf + 5 && f.Y - 36 < hall.ScreenTop + hall.ScreenDeep && f.Y > hall.ScreenTop, $"{size} {level}: {f.X},{f.Y}")); Assert.True(a.Fans.Count(f => !f.Home) >= 2); if (students) Assert.True(a.Fans.Count(f => f.Home && f.Standing && f.Dir > 0) >= 8);
                var pic = Shot(m); if (students && level == 3) { sheet.Blit(pic, 0, PixelArena.H * row++); Assert.True(a.SeatCount > last * 1.3, $"{a.SeatCount} after {last}"); last = a.SeatCount; }
                if (!hall.HasScreen) continue;
                // The score on it is the score: it changes when that does, and only there.
                var c = Trip(); double at = m.RealClock; var one = (uint[])Draw(48).Px.Clone(); var two = Draw(50); int diff = 0; for (int i = 0; i < one.Length; i++) if (one[i] != two.Px[i]) { diff++; Assert.InRange(i % two.W, PixelHall.ScreenX - hall.ScreenHalf, PixelHall.ScreenX + hall.ScreenHalf); Assert.InRange(i / two.W, hall.ScreenTop, hall.ScreenTop + hall.ScreenDeep); } Assert.True(diff > 4 || (int)(at / 7) % 3 == 1);
                PixelCanvas Draw(int home) { var to = new PixelCanvas(PixelArena.W, PixelArena.H); hall.Screen(to, home, 45, 312, "", 0.5); return to; }
            }
        }
        Save(sheet, "sizes");
    }

    [Fact]
    public void Each_level_looks_better_kept_than_the_one_below()
    {
        foreach (var size in Enum.GetValues<HallSize>())
        {
        var strip = new PixelCanvas(PixelArena.W, 200 * 5); uint[]? was = null;
        for (int level = 1; level <= 5; level++) { var m = Match(House(new(size, level)) with { Full = 0.55 }); var c = new PixelCanvas(PixelArena.W, 200); c.Blit(Shot(m), 0, 0); strip.Blit(c, 0, 200 * (level - 1)); var now = m.Arena.Still.Px; if (was != null) Assert.True(now.Zip(was).Count(x => x.First != x.Second) > 800, $"{size} level {level}"); was = (uint[])now.Clone(); }
        Save(strip, $"levels-{size}");
        }
    }

    // ---------------------------------------------------------------- the floor
    [Fact]
    public void Every_pattern_is_in_the_wood_and_names_read_on_it()
    {
        var sheet = new PixelCanvas(4 * 300, 2 * 120); int n = 0;
        foreach (var p in Enum.GetValues<FloorPattern>())
        {
            int on = 0; for (double x = 0.5; x < 94; x++) for (double y = 0.5; y < 50; y++) if (PixelFloor.Stained(p, x, y)) on++; double share = on / 4700.0; if (p == FloorPattern.Plain) Assert.Equal(0, on); else Assert.InRange(share, 0.12, 0.62);
            var h = House(new(HallSize.Arena, 3), floor: new PixelFloor(p, n % 2 == 1, "BASKETBALL ARENA", "", false, n % 2 == 1 ? PixelHead.White : 0xFF0033A0, null, "BBTV", 0xFF123A7A, 0xFFFFFFFF, null)); var still = new PixelArena(h).Still;
            for (int y = 0; y < 120; y++) for (int x = 0; x < 300; x++) sheet.Set(n % 4 * 300 + x, n / 4 * 120 + y, still.Get(PixelArena.X0 - 6 + x * 2, PixelArena.Y0 - 6 + y * 2)); n++;
        }
        Save(sheet, "patterns", 2);
    }

    [Fact]
    public void The_longest_arena_names_stay_inside_their_wing_or_over_the_mark()
    {
        var s = GameSession.NewGame(2026, 5, null); int pro = 0, campus = 0; var bare = House(ArenaHall.Plain);
        foreach (var t in s.League.Teams.Concat(s.World.Clubs).Concat(s.World.College!.Programs).DistinctBy(t => t.Id))
        {
            bool college = s.World.College!.Programs.Contains(t); var d = college ? ArenaDress.For(t, null) : ArenaDress.ForPro(t, t, "NBA"); var h = PixelCourt.House(d, college ? CourtMarkings.College : CourtMarkings.Nba, 0xFFF2F4F8, 0xFFC8102E); var f = h.Floor!; if (f.Arena.Length + f.Court.Length == 0) continue; if (college) campus++; else pro++;
            var c = new PixelCanvas(PixelArena.W, PixelArena.H); f.Paint(c, h, false); int l = PixelArena.X0 + (college ? 170 : 6 * 22), r = PixelArena.X0 + PixelArena.CourtW - (college ? 170 : 6 * 22); int half = PixelArena.Y0 + PixelArena.CourtH / 2, mark = (h.Mark?.H ?? 72) / 2;
            for (int i = 0; i < c.Px.Length; i++) if (c.Px[i] != 0) { int x = i % c.W, y = i / c.W; Assert.True(x > l && x < r && y > PixelArena.Y0 + 3 && y < PixelArena.Y0 + PixelArena.CourtH - 3, $"{t.FullName}: {f.Arena} / {f.Court} at {x},{y}"); if (college) Assert.True(Math.Abs(y - half) > mark, t.FullName); Assert.True(PixelKit.Contrast(c.Px[i], h.Wood) >= 2, $"{t.FullName} {c.Px[i]:X} on {h.Wood:X}"); }
        }
        _out.WriteLine($"{pro} pro floors and {campus} campus floors with a name"); Assert.True(pro > 100 && campus > 60);
    }

    [Fact]
    public void Logos_from_his_pack_never_cover_a_name_or_the_mark()
    {
        var s = GameSession.NewGame(2026, 5, null); uint blot = 0xFF12FE34; PixelCanvas Box(int w, int h) { var b = new PixelCanvas(w, h); b.Rect(0, 0, w, h, blot); return b; } int campus = 0;
        foreach (var t in s.League.Teams.Concat(s.World.College!.Programs)) foreach (int wide in new[] { 52, 26 }) foreach (bool word in new[] { true, false })
        {
            bool college = s.World.College!.Programs.Contains(t); var d = college ? ArenaDress.For(t, null) : ArenaDress.ForPro(t, t, "NBA"); var house = PixelCourt.House(d, college ? CourtMarkings.College : CourtMarkings.Nba, 0xFFF2F4F8, 0xFFC8102E); var f = house.Floor!; house = house with { Mark = Box(132, 100) }; var (w, h) = (college ? Math.Min(wide, 36) : wide, 26); double arc = college ? 22.146 : 23.75; if (college) campus++;
            var plain = new PixelCanvas(PixelArena.W, PixelArena.H); f.Paint(plain, house, word); var both = new PixelCanvas(PixelArena.W, PixelArena.H); (f with { Wings = Box(w, h) }).Paint(both, house, word); int logos = 0, l = PixelArena.X0 + PixelArena.CourtW / 2 - 66, r = l + 132, top = PixelArena.Y0 + PixelArena.CourtH / 2 - 50;
            for (int i = 0; i < both.Px.Length; i++) if (both.Px[i] == blot) { logos++; Assert.True(plain.Px[i] == 0, $"{t.FullName}: a logo over {f.Arena} / {f.Court}"); int x = i % both.W, y = i / both.W; Assert.False(x >= l && x < r && y >= top && y < top + 100, t.FullName); double fx = (x - PixelArena.X0) / 6.0, fy = (y - PixelArena.Y0) / 4.0 - 25, ex = Math.Min(fx, 94 - fx) - 5.25; Assert.True(ex * ex + fy * fy > arc * arc, $"{t.FullName}: a logo on the three-point line"); } Assert.Equal(w * h * (word ? 1 : 2), logos);
        }
        Assert.True(campus > 1000);
    }

    [Fact]
    public void The_wall_says_the_clubs_name_and_the_boards_clock_is_the_pages()
    {
        // The broadcast's name on the baselines, or a cup's, never gets on to the wall.
        var h = House(new(HallSize.Gym, 3)); uint[] Wall(PixelHouse x) => new PixelArena(x).Still.Px.Take(PixelArena.W * 20).ToArray(); var own = h with { Night = h.Night! with { HomeName = "Wildcats" } };
        Assert.Equal(Wall(own), Wall(own with { Right = "ISR TV" })); Assert.NotEqual(Wall(own), Wall(own with { Night = own.Night! with { HomeName = "Tigers" } }));
        var s = GameSession.NewGame(2026, 5, null); var (a, b) = (s.League.Teams[0], s.League.Teams[1]); Assert.Equal(a.Name, ArenaNight.For(s, a, b, null, ArenaDress.ForPro(a, b, "NBA", cup: "Some Cup")).HomeName);
        var hall = new PixelArena(own).Hall; uint[] At(double left) { var c = new PixelCanvas(PixelArena.W, PixelArena.H); hall.Screen(c, 48, 45, left, "", 0); return c.Px; } Assert.Equal(At(61.9), At(61.0)); Assert.NotEqual(At(12.4), At(12.0)); Assert.Equal("1:01", GameFlow.ClockText(61.9));
        // A Final Four is at one venue.
        var four = s.World.Competitions.Select(c => c.Profile).First(p => p.FinalFour); Assert.True(ArenaNight.OneVenue(four, four.Playoffs[^1].Name) && ArenaNight.OneVenue(four, four.Playoffs[^2].Name) && !ArenaNight.OneVenue(four, four.Playoffs[0].Name) && !ArenaNight.OneVenue(four, Hardwood.Core.World.CompetitionSeason.RegularSeason));
    }

    // ---------------------------------------------------------------- on the page, in a career
    private void Page(Func<GameSession, Team> club, string name, Action<GameSession, LiveGameViewModel, PixelCourt, Action<string>> body, int width = 1480, double scale = 1)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true, UiScale = scale });
        try
        {
            var s = GameSession.NewGame(2026, club(GameSession.NewGame(2026, 5, null)).Id, null); int days = 0, me = s.HumanTeam.Id;
            bool Home() => s.World.College!.GameOn(me, s.Today) is { Played: false } g ? g.HomeId == me && !g.IsNeutral() : s.Schedule.Any(x => x.Date == s.Today && x.Home.Id == me) || s.World.FixturesOf(me).Any(x => x.fixture.Date == s.Today && x.fixture.HomeId == me);
            while (!Home()) { s.AdvanceDay(); Assert.True(++days < 200, "no home game"); }
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); window = new MainWindow { DataContext = vm, Width = width, Height = 900 }; window.Show(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            var w = window!; void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Pic(string what) { Settle(); if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width * 2, 1800), new Vector(192, 192)); f.Render(w); f.Save(Path.Combine(dir, $"v9-{name}-{what}-{width}.png")); }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); page.PixelWhole = true; for (int i = 0; i < 60; i++) { page.Play(0.2); Paint(court); }
            _out.WriteLine($"{name}: {s.Today:MMM d}, {page.AwayTeam.FullName} at {page.HomeTeam.FullName}, {page.HomeTeam.ArenaCapacity} seats, {page.PixelNight!.Hall}, {court.Match!.Arena.House.Floor}"); body(s, page, court, Pic); Pic("whole"); page.PixelWhole = false; Paint(court); Pic("close"); Assert.Null(PixelCourt.LastRenderError);
            var ms = court.FrameMs.Skip(3).OrderBy(x => x).ToList(); _out.WriteLine($"{ms.Count} frames: median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms");
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    private static void Paint(PixelCourt court) { for (int i = 0; i < 3; i++) Avalonia.Threading.Dispatcher.UIThread.RunJobs(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)court.Bounds.Width, (int)court.Bounds.Height)); f.Render(court); }

    [AvaloniaTheory]
    [InlineData(1480, 1.0)]
    [InlineData(1280, 1.3)]
    public void A_small_college_plays_in_its_gym(int width, double scale) => Page(s => s.World.College!.Programs.Where(p => p.ArenaCapacity < 3000).OrderBy(p => p.Id).First(), "college-gym", (_, _, court, _) => Assert.Equal((HallSize.Gym, true), (court.Match!.Arena.Hall.Size, court.Match.Arena.House.Floor!.Campus)), width, scale);

    [AvaloniaFact]
    public void A_franchise_plays_on_its_own_floor_with_the_channels_tag() => Page(s => s.League.Teams.First(t => t.Abbreviation == "LAL"), "nba", (s, page, court, _) =>
    {
        var a = court.Match!.Arena; Assert.Equal(ArenaHall.Of(s, page.HomeTeam), page.PixelNight!.Hall); Assert.NotNull(page.PixelNight.Wood); Assert.Same(PixelGround.Map(page.PixelNight.Wood!), a.House.Floor!.Picture);   // (its skyline, in place of the pattern: visual run V22)
         Assert.Equal(page.FloorDress!.Broadcast!.Code, a.House.Floor.Net); Assert.True(a.House.Floor.Net.Length > 0);
    });

    [AvaloniaFact]
    public void A_club_abroad_plays_in_its_gym() => Page(s => s.World.Competitions.First(c => c.Profile.Name.StartsWith("Israeli")).Clubs.OrderBy(t => t.ArenaCapacity).First(), "abroad", (_, _, court, _) => Assert.Equal(HallSize.Gym, court.Match!.Arena.Hall.Size));
}
