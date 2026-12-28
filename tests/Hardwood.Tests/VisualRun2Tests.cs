using Avalonia.Controls;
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
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V2 (`claude/danny-pixel-match-view-dec25.md`, PV2): the people round the floor in the pixel view: press, staff, cheerleaders, a mascot, the visitors' section, the students and their signs, the one board.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun2Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun2Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Save(PixelCanvas c, string name, int k = 2)
    {
        if (Dir is not { } dir) return;
        using var b = new SkiaSharp.SKBitmap(c.W * k, c.H * k);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) b.SetPixel(x, y, c.Get(x / k, y / k) is var p && p == 0 ? new SkiaSharp.SKColor(0xFF39415A) : new SkiaSharp.SKColor(p));
        Directory.CreateDirectory(dir); using var d = b.Encode(SkiaSharp.SKEncodedImageFormat.Png, 95); using var f = File.Create(Path.Combine(dir, $"v2-{name}.png")); d.SaveTo(f);
    }

    /// <summary>A career's own night: plays on to the first day <paramref name="wanted"/> likes, then opens that game on its page with the pixels up.</summary>
    private void Night(GameSession s, Func<GameSession, bool> wanted, string name, Action<LiveGameViewModel, PixelCourt>? check = null, int trips = 14, bool quiet = false)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        MainWindow? window = null; PixelCourt.ForgetError();
        try
        {
            int days = 0; while (!wanted(s)) { s.AdvanceDay(); Assert.True(++days < 200, "no such night"); }
            var (live, played) = s.BeginLiveDay(); Assert.NotNull(live);
            var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s);
            var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string what) { Settle(); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); if (Dir is { } dir) { Directory.CreateDirectory(dir); f?.Save(Path.Combine(dir, $"v2-{name}-{what}.png")); } }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch");
            _out.WriteLine($"{name}: {s.Today:MMM d}, {page.PixelNight!.AwayShare:P1} away ({page.PixelNight.AwayWhy}); signs {string.Join(" / ", page.PixelNight.Signs)}; theirs {string.Join(" / ", page.PixelNight.AwaySigns)}; board {string.Join(" / ", page.PixelNight.Board)}; {page.PixelNight.Mascot}");
            for (int i = 0; i < trips * 20; i++) { page.Play(0.25); if (i % 2 == 0) { Settle(); w.CaptureRenderedFrame()?.Dispose(); } }
            page.PixelWhole = false; Shot("follow"); page.PixelWhole = true; Shot("whole");
            Assert.Null(PixelCourt.LastRenderError); Assert.NotNull(court.Match);
            Save(court.Match!.Frame, name + "-full");
            // On to a big basket for the home side: the whole house is up and the board says so.
            for (int i = 0; i < 4000 && !quiet && !(court.Match.Sideline.BoardSays[0] is "DUNK!" or "THREE!"); i++) { page.Play(0.1); court.Match.Draw(page.MatchFrame!); }
            bool big = court.Match.Sideline.BoardSays[0] is "DUNK!" or "THREE!"; Assert.True(big || quiet);
            Save(court.Match.Frame, name + "-bigfull"); page.PixelWhole = false; Shot("big");
            check?.Invoke(page, court);
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    private static bool HomeToday(GameSession s, Func<MyGame, bool>? and = null) => s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && (and == null || and(g)));

    [AvaloniaFact]
    public void An_nba_night_has_its_visitors_press_and_staff() => Night(GameSession.NewGame(2026, 5, null), s => s.Today >= new DateOnly(2026, 11, 14) && HomeToday(s), "nba");

    [AvaloniaFact]
    public void A_college_rivalry_night_has_students_and_true_signs()
    {
        var world = RealWorldData.NewWorld(2026, 2026).World; int id = world.College!.Programs.First(p => p.City == "Kentucky").Id;
        Night(GameSession.NewGame(2026, id, null), s => HomeToday(s, g => g.Rivalry != null && !g.Neutral), "college", (page, court) =>
        {
            var (a, n) = (court.Match!.Arena, page.PixelNight!);
            Assert.True(n.Students && n.Rivalry && !n.Split);
            // As many visitors as the rule says, together behind their own bench; young men and women on their feet behind the basket the visitors shoot at, the band behind the other.
            Assert.Equal((int)Math.Round(n.AwayShare * a.SeatCount), a.AwaySeats);
            Assert.All(a.Fans.Where(f => !f.Home), f => Assert.True(f.X < PixelArena.FarAisles[1] && f.Row < PixelArena.NearRow));
            Assert.True(a.Fans.Count(f => f.Standing && f.X < 200) > 30);
            Assert.True(a.Fans.Count(f => f.Gear is FanGear.Trumpet or FanGear.Trombone or FanGear.Tuba or FanGear.Drum && f.X > 800) > 6);
            var crew = court.Match.Sideline; Assert.Equal((6, 8, 1, 2), (crew.Staff.Count, crew.Cheer.Count, crew.Mascots.Count, crew.Commentators.Count)); Assert.Equal(n.Press, crew.Writers.Count);
            Assert.All(a.Signs, x => Assert.True(x.X >= 0 && x.X + x.Art.W <= PixelArena.W && (x.Y < PixelArena.Y0 - 40 || x.X + x.Art.W <= PixelArena.X0 - PixelArena.ApronX || x.X >= PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX), $"{x.Text} at {x.X},{x.Y}"));
            Assert.Contains(crew.BoardSays, x => x is { Length: > 0 });
            var ms = court.FrameMs.Skip(3).OrderBy(x => x).ToList(); _out.WriteLine($"{ms.Count} frames on the page: median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms; {a.SeatCount} seats, {a.AwaySeats} theirs");
            // With the discs up nothing of this is read.
            page.PixelView = false; Assert.NotNull(page.PixelNight);
        });
    }

    [Fact]
    public void Every_kind_of_mascot_and_cheerleader_is_drawn()
    {
        var kinds = Enum.GetValues<MascotKind>(); var sheet = new PixelCanvas(8 * 56, 3 * 64 + 4 * 50); int i = 0; var seen = new HashSet<string>();
        foreach (var k in kinds) { var c = new PixelCanvas(56, 64); new PixelMascot(k, 28, 58, PixelCanvas.Hex(i % 3 == 0 ? "#1D428A" : i % 3 == 1 ? "#8A1538" : "#00843D"), PixelCanvas.Hex("#FFC72C"), "HOME").Draw(c, i % 2 * 0.3, false, 0.3 + i); Assert.True(seen.Add(string.Join(",", c.Px))); sheet.Blit(c, i % 8 * 56, i / 8 * 64); i++; }
        for (int j = 0; j < 40; j++) { var c = new PixelCanvas(40, 50); new PixelCheer(20, 46, PixelCanvas.Hex("#1D428A"), PixelCanvas.Hex("#FFC72C"), j * 131).Draw(c, new[] { 0, 0, 0.5, 1, 0 }[j / 8], j / 8 == 1, 0.2 + j % 8 * 0.4); sheet.Blit(c, j % 11 * 40, 3 * 64 + j / 11 * 50); }
        Save(sheet, "mascots", 3);
    }

    [Fact]
    public void Every_haircut_is_drawn_in_the_match_and_on_a_card_and_the_straps_stay_off_long_hair()
    {
        var cuts = Enum.GetValues<HairCut>(); var sheet = new PixelCanvas(cuts.Length * 78, 2 * 96 + 26); int i = 0;
        var kit = PixelKit.Of(PixelCanvas.Hex("#E03A3E"), PixelCanvas.Hex("#C1D32F"));
        foreach (var cut in cuts)
        {
            var seen = new HashSet<string>(); int row = 0;
            foreach (int id in new[] { 40118, 40452 })
            {
                var look = PlayerLook.Of(id, id == 40118 ? Ethnicity.African : Ethnicity.Caucasian, 25, 200, 96) with { Cut = cut, Dye = -1, DyedTips = false };
                var card = PixelPortrait.Draw(look, kit, "3"); sheet.Blit(card, i * 78, row * 96);
                foreach (var v in Enum.GetValues<HeadView>()) { var head = PixelHead.Draw(look, v); if (row == 0) Assert.True(seen.Add(string.Join(",", head.Px))); sheet.Blit(head, i * 78 + (int)v * 20 + 4, 194); }
                row++;
                if (cut is not (HairCut.Long or HairCut.Locs)) continue;
                // Beside the neck, above the shoulders, there is hair and no shirt.
                var shirt = new[] { kit.Shirt, kit.Trim, PixelCanvas.Shade(kit.Trim), PixelCanvas.Shade(kit.Shirt, 0.8), PixelCanvas.Shade(kit.Shirt, 0.62), PixelCanvas.Lit(kit.Shirt, 0.1) }.ToHashSet();
                for (int y = 58; y < 62; y++) for (int x = 0; x < PixelPortrait.W; x++) if (Math.Abs(x - 37.5) > 14) Assert.False(shirt.Contains(card.Get(x, y)), $"{cut}: shirt on the hair at {x},{y}");
            }
            i++;
        }
        Save(sheet, "cuts", 1);
    }

    [AvaloniaFact]
    public void A_neutral_college_floor_is_split_between_the_two_schools()
    {
        var world = RealWorldData.NewWorld(2026, 2026).World; int id = world.College!.Programs.First(p => p.City == "Duke").Id;
        Night(GameSession.NewGame(2026, id, null), s => s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Neutral), "neutral", (page, court) =>
        {
            var a = court.Match!.Arena; Assert.True(page.PixelNight!.Split); Assert.Equal(2, court.Match.Sideline.Mascots.Count);
            double share = a.Fans.Count(f => !f.Home) / (double)a.Fans.Count; Assert.InRange(share, 0.42, 0.58);
        });
    }

    [AvaloniaFact]
    public void A_night_abroad_has_a_house_too()
    {
        var world = RealWorldData.NewWorld(2026, 2026).World; var club = world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Panathinaikos");
        Night(GameSession.NewGame(2026, club.Id, null), s => HomeToday(s), "abroad");
    }

    [AvaloniaFact]
    public void A_national_side_has_a_house_without_a_mascot()
    {
        var world = RealWorldData.NewWorld(31, 2026).World; int id = world.College!.Programs[1].Id;
        Night(GameSession.NewGame(31, id, null), s =>
        {
            if (s.Today < new DateOnly(2026, 10, 16)) return false;
            if (string.IsNullOrEmpty(s.NationalJobState.Code)) Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
            return s.MyNationalGameToday != null && !s.ClubPlaysToday;
        }, "nation", (page, court) => Assert.Null(page.PixelNight!.Mascot), quiet: true);
    }

    /// <summary>What the signs say is what the results say: every home night of a stretch of a season, for an NBA club and a college.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("Gonzaga")]
    public void The_signs_and_the_board_say_only_what_happened(string college)
    {
        int id = college == "" ? 5 : RealWorldData.NewWorld(2026, 2026).World.College!.Programs.First(p => p.City == college).Id; var s = GameSession.NewGame(2026, id, null); int nights = 0, runs = 0, met = 0; var all = new HashSet<string>();
        for (int day = 0; day < 130; day++, s.AdvanceDay())
        {
            if (s.MyGames().FirstOrDefault(g => g.Date == s.Today && !g.Played && g.Home) is not { } g) continue;
            var (home, away) = (s.HumanTeam, g.Opponent); var cg = s.InCollege ? s.World.College!.GameOn(home.Id, s.Today) : null;
            var n = ArenaNight.For(s, home, away, cg, LiveGameViewModel.DressFor(s, home, away, cg)); nights++;
            // Every game of theirs so far, the two cups' knockouts too; the record on a sign is the league's alone.
            var past = s.InCollege ? s.World.College!.GamesOf(away.Id).Where(x => x.Played && x.Date < s.Today).OrderBy(x => x.Date).Select(x => (x.Date, Won: x.WinnerId == away.Id, League: true)).ToList()
                : s.Schedule.Where(x => (x.Home == away || x.Away == away) && x.Date < s.Today && s.Results.ContainsKey(x.Index)).Select(x => (x.Date, Won: s.Results[x.Index] is var r && (r.Home.Team == away) == r.Home.Points > r.Away.Points, League: true))
                    .Concat(s.League.Cup.Current!.Ties.Where(x => x.Played && x.Date < s.Today && (x.HomeId == away.Id || x.AwayId == away.Id)).Select(x => (x.Date, Won: x.HomeId == away.Id == x.HomePoints > x.AwayPoints, League: false)))
                    .Concat(s.NationalCupNow!.Ties.Where(x => x.Played && x.Date < s.Today && x.Has(away.Id)).Select(x => (x.Date, Won: x.HomeId == away.Id == x.HomePoints > x.AwayPoints, League: false))).OrderBy(x => x.Date).ToList();
            int lost = 0; for (int i = past.Count - 1; i >= 0 && !past[i].Won; i--) lost++;
            var ours = s.MyGames().Where(x => x.Opponent == away && x.Played && x.Date < s.Today).OrderBy(x => x.Date).LastOrDefault();
            foreach (var sign in n.Signs.Concat(n.AwaySigns))
            {
                all.Add(sign); var lines = sign.Split('|'); Assert.True(lines.Length <= 2 && lines.All(l => l.Length <= ArenaNight.SignLine), sign);
                if (lines[0].EndsWith("LOSSES")) { Assert.Equal($"{lost} LOSSES", lines[0]); runs++; }
                if (lines[^1] == "REMEMBER?") { Assert.Equal($"{ours!.Us}-{ours.Them}", lines[0]); Assert.True(ours.Won); met++; }
                if (lines[0] == "WE OWE") Assert.False(ours!.Won);
                if (lines[^1] == "REALLY?") Assert.Equal($"{past.Count(w => w.League && w.Won)}-{past.Count(w => w.League && !w.Won)}", lines[0]);
                // Nobody on the other side is named.
                Assert.DoesNotContain(away.Roster.Concat<object>(new object[0]).Cast<Player>(), p => p.LastName.Length > 3 && !home.Roster.Any(q => q.LastName == p.LastName) && !away.City.Contains(p.LastName, StringComparison.OrdinalIgnoreCase) && !away.Name.Contains(p.LastName, StringComparison.OrdinalIgnoreCase) && lines.Any(l => l.Split(' ').Contains(p.LastName.ToUpperInvariant())));
            }
            Assert.InRange(n.AwayShare, 0.01, 0.46); Assert.True(n.Board.Count >= 4);
            Assert.All(n.Board, b => { Assert.True(b.Length <= ArenaNight.PanelChars); Assert.True(PixelFont.Width(PixelFont.Plain(b)) <= PixelArena.CourtW / PixelSideline.Panels - 4, b); });
        }
        _out.WriteLine($"{nights} home nights, {all.Count} different signs, {runs} losing runs, {met} reminders");
        Assert.True(nights >= 12 && all.Count > 15);
    }

    [Fact]
    public void Reading_the_night_changes_no_result()
    {
        string Play(bool look)
        {
            var s = GameSession.NewGame(2026, 5, null);
            for (int i = 0; i < 60; i++) { if (look && s.MyGames().FirstOrDefault(g => g.Date == s.Today && !g.Played) is { } g) { var (h, a) = g.Home ? (s.HumanTeam, g.Opponent) : (g.Opponent, s.HumanTeam); ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null)); } s.AdvanceDay(); }
            return string.Join(";", s.Results.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value.Home.Points}-{r.Value.Away.Points}"));
        }
        Assert.Equal(Play(false), Play(true));
    }

    [Fact]
    public void More_come_from_near_for_a_rival_and_from_a_big_club()
    {
        double S(double size = 50, double? miles = 600, bool town = false, bool rival = false, bool big = false, int run = 0) => ArenaNight.Travel(size, 50, miles, town, rival, big, run, false).Share;
        Assert.True(S(miles: 2000) < S() && S() < S(miles: 200) && S(miles: 200) < S(miles: 0) && S(miles: 0) < S(town: true));
        Assert.True(S(size: 20) < S(size: 90) && S() < S(rival: true) && S() < S(big: true) && S() < S(run: 6));
        Assert.Equal(S(miles: null), S());
        for (int size = 0; size <= 100; size += 20) { Assert.InRange(ArenaNight.Travel(size, 100 - size, null, false, false, true, 0, true).Share, 0.36, 0.46); Assert.InRange(S(size, 0, true, true, true, 9), 0.01, 0.18); }
        var s = GameSession.NewGame(2026, 5, null); Team T(string a) => s.League.Teams.First(t => t.Abbreviation == a); double? M(Team a, Team b) => ArenaNight.Miles(ArenaNight.StateOf(s, a), ArenaNight.StateOf(s, b));
        Assert.InRange(M(T("BOS"), T("LAL"))!.Value, 2300, 2900); Assert.Equal(0, M(T("DAL"), T("HOU")));
        // The NBA's Washington is the capital, the college the state; Athens is in Greece.
        Assert.InRange(M(T("WAS"), T("PHI"))!.Value, 50, 260); Assert.Equal("WA", ArenaNight.StateOf(s, s.World.College!.Programs.First(p => p.City == "Washington")));
        Assert.Null(ArenaNight.StateOf(s, s.World.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Panathinaikos")));
    }

    [Fact]
    public void Every_club_has_a_mascot_and_none_is_an_nba_clubs_own()
    {
        var (league, world) = RealWorldData.NewWorld(2026, 2026);
        foreach (var t in league.Teams.Where(t => GraphicsPack.ProKey(t) != null)) Assert.Contains(Mascots.Of(t), Mascots.General);
        // The real clubs' real ones, by kind.
        foreach (var k in new[] { MascotKind.Cat, MascotKind.Bear, MascotKind.Dog, MascotKind.Wolf, MascotKind.Eagle, MascotKind.Bull, MascotKind.Horse, MascotKind.Deer, MascotKind.Dragon }) Assert.DoesNotContain(k, Mascots.General);
        var college = world.College!.Programs.Select(p => (p, Kind: Mascots.Of(p))).ToList();
        Assert.Equal(MascotKind.Dog, college.First(x => x.p.City == "Gonzaga").Kind); Assert.Equal(MascotKind.Cat, college.First(x => x.p.City == "Kentucky").Kind); Assert.NotEqual(MascotKind.Tree, college.First(x => x.p.City == "Stanford").Kind);
        _out.WriteLine(string.Join(", ", league.Teams.Concat(college.Select(x => x.p)).Concat(world.Competitions.SelectMany(c => c.Clubs)).Distinct().GroupBy(Mascots.Of).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
        Assert.True(college.GroupBy(x => x.Kind).Max(g => g.Count()) < college.Count / 5);
    }

    /// <summary>In the playoffs the runs, the last meeting and the board follow the series, not the season before it.</summary>
    [Fact]
    public void In_the_playoffs_the_signs_know_last_night()
    {
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams; var s = GameSession.NewGame(2026, teams.OrderByDescending(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).Sum(p => p.CurrentAbility)).ThenBy(t => t.Id).First().Id, null);
        int nights = 0, said = 0, days = 0;
        while (nights < 6 && ++days < 290)
        {
            if (s.PlayoffSeries.FirstOrDefault(x => !x.Complete && x.Games.Count > 0 && (x.Higher == s.HumanTeam || x.Lower == s.HumanTeam)) is { } se)
            {
                var them = se.Higher == s.HumanTeam ? se.Lower : se.Higher; var last = se.Games.Where(r => r.Date < s.Today).OrderBy(r => r.Date).LastOrDefault();
                if (last != null)
                {
                    var n = ArenaNight.For(s, s.HumanTeam, them, null, LiveGameViewModel.DressFor(s, s.HumanTeam, them, null)); nights++;
                    var (us, they) = last.Home.Team == s.HumanTeam ? (last.Home.Points, last.Away.Points) : (last.Away.Points, last.Home.Points);
                    Assert.Contains($"LAST: {s.HumanTeam.Abbreviation} {us}, {them.Abbreviation} {they}", n.Board);
                    if (us > they) { Assert.Contains($"{us}-{they}|REMEMBER?", n.Signs); Assert.DoesNotContain("WE OWE|YOU ONE", n.Signs); } else Assert.Contains("WE OWE|YOU ONE", n.Signs);
                    int lost = se.Games.Where(r => r.Date < s.Today).OrderByDescending(r => r.Date).TakeWhile(r => (r.Home.Team == them) != r.Home.Points > r.Away.Points).Count();
                    foreach (var sign in n.Signs.Where(x => x.Contains("LOSSES"))) { said++; if (lost < se.Games.Count(r => r.Date < s.Today)) Assert.Equal($"{lost} LOSSES|IN A ROW", sign); }
                }
            }
            s.AdvanceDay();
        }
        _out.WriteLine($"{nights} playoff nights, {said} losing-run signs"); Assert.True(nights >= 3);
    }

    [Fact]
    public void Lettering_reads_on_every_clubs_colour()
    {
        var (league, world) = RealWorldData.NewWorld(2026, 2026); double worst = 99; string who = "";
        foreach (var t in league.Teams.Concat(world.College!.Programs).Concat(world.Competitions.SelectMany(c => c.Clubs)).Distinct())
            foreach (var hex in new[] { t.PrimaryColor, t.SecondaryColor }) { uint c = PixelCanvas.Hex(hex); double k = PixelKit.Contrast(PixelKit.InkOn(c), c); if (k < worst) (worst, who) = (k, $"{t.FullName} {hex}"); }
        _out.WriteLine($"weakest {worst:0.0}:1, {who}"); Assert.True(worst >= 4, who);
    }
}
