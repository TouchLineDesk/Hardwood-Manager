using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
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

/// <summary>Visual run V18 (`claude/danny-pixel-100-ideas-dec28.md`, group 2: 68, 69, 70, 71, 73, 79, 85, 86, 92, 96, 97): people and boards in the building.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun18Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun18Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); return _trips = all; }

    private static void Save(PixelCanvas c, string name, int x0 = 0, int y0 = 0, int w = 0, int h = 0, int k = 1)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v18-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static (PixelMatch Match, ArenaNight Night) Floor(GameSession s, Team home, Team away, CollegeGame? game = null, Func<ArenaNight, ArenaNight>? change = null)
    {
        var dress = LiveGameViewModel.DressFor(s, home, away, game); var night = ArenaNight.For(s, home, away, game, dress); if (change != null) night = change(night);
        var (kit, trim) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor); uint U(Avalonia.Media.Color c) => PixelCanvas.Rgb(c.R, c.G, c.B); uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(away.PrimaryColor);
        return (new PixelMatch(new PixelArena(PixelCourt.House(dress, s.IsCollegeProgram(home) ? CourtMarkings.College : CourtMarkings.Nba, U(kit), white, night)), PixelKit.Of(U(kit), U(trim)), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55), night);
    }

    private static GameSession? _boston;
    /// <summary>Boston's career on the morning of its first home game (shared: nobody plays it on).</summary>
    private static GameSession Boston()
    {
        if (_boston != null) return _boston; var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); return _boston = s;
    }
    private static Team Guest(GameSession s) => s.MyGames().First(g => g.Date == s.Today).Opponent;

    // ---------------------------------------------------------------- the people
    /// <summary>The painted man has one place and one face at every home game; children and fathers sit among the home side's people; a neutral floor has no painted man and no shirt stand; and a small gym has fewer of them all.</summary>
    [AvaloniaFact]
    public void The_same_man_sits_in_the_same_place_every_home_game()
    {
        var s = Boston(); var cw = s.World.College!; var programs = cw.Programs; var nba = s.League.Teams.OrderBy(t => t.Id).ToList(); int kids = 0, fathers = 0, houses = 0;
        var clubs = nba.Take(6).Append(programs.First(t => t.City == "Duke")).Append(programs.OrderBy(t => t.ArenaCapacity).First()).Append(s.World.Clubs.First(t => s.PyramidLevelOf(t) == 3)).ToList(); var skins = new HashSet<int>();
        foreach (var home in clubs)
        {
            var field = s.IsCollegeProgram(home) ? programs : nba; var places = new HashSet<(int, int, uint)>();
            foreach (var away in field.Where(t => t != home).Take(3))
            {
                var (m, n) = Floor(s, home, away); var a = m.Arena; houses++; var super = Assert.Single(a.Fans, f => f.Super); places.Add((super.X, super.Y, super.Skin)); Assert.True(super.Home && super.X > PixelArena.W / 2);
                var young = a.Fans.Where(f => f.Kid).ToList(); var dads = a.Fans.Where(f => f.Carries).ToList(); kids += young.Count; fathers += dads.Count; Assert.InRange(young.Count, 1, 2); Assert.InRange(dads.Count, 1, 2); Assert.All(young.Concat(dads), f => Assert.True(f.Home && !f.Standing)); Assert.Equal(young.Count, m.Guests.Cards.Count); foreach (var k in m.Guests.Cards.Where(k => k.Who.From == Seat.Side)) foreach (var art in new[] { k.Low, k.High }) Assert.True(PixelGuests.CardLeft(k, art) >= PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX + 24 && PixelGuests.CardLeft(k, art) + art.W <= PixelArena.W);
                Assert.Equal(a.Fans.Count, a.Fans.Select(f => (f.X, f.Y)).Distinct().Count());
                bool gym = a.Hall.Gym, big = a.Hall.Size == HallSize.Arena; Assert.Equal(gym ? 2 : big ? 4 : 3, m.Guests.Stands.Count); Assert.Equal(gym ? 1 : big ? 4 : 3, m.Guests.Staff.Count); Assert.Contains(m.Guests.Stands, x => x.Kind == Stall.Shirts); Assert.Contains(n.Star, home.Roster);
                Assert.Equal(n.Turn, ArenaNight.For(s, home, away, null, LiveGameViewModel.DressFor(s, home, away, null)).Turn);
            }
            Assert.Single(places); skins.Add(places.First().Item1);
        }
        _out.WriteLine($"{houses} houses: {kids} children, {fathers} fathers; the painted men sit at {string.Join(", ", skins.Order())}"); Assert.True(skins.Count > 2);
        var (even, _) = Floor(s, clubs[0], clubs[1], null, n => n with { Split = true, Superfan = 0, Star = null, AwayShare = 0.45 }); Assert.DoesNotContain(even.Arena.Fans, f => f.Super); Assert.DoesNotContain(even.Guests.Stands, x => x.Kind == Stall.Shirts);
        Assert.All(even.Arena.Fans.Where(f => f.Kid || f.Carries), f => Assert.True(f.Home));
    }

    /// <summary>Old shirts bear only numbers the club has retired, on a few of its people, none of them where it has retired none.</summary>
    [AvaloniaFact]
    public void Old_shirts_have_the_retired_numbers()
    {
        var s = Boston(); var (m, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { OldNumbers = new[] { 6, 33 } }); var old = m.Arena.Fans.Where(f => f.Old != null).ToList(); _out.WriteLine($"{old.Count} of {m.Arena.Fans.Count}");
        Assert.InRange(old.Count / (double)m.Arena.Fans.Count, 0.03, 0.12); Assert.All(old, f => Assert.True(f.Home && f.Old is 6 or 33)); Assert.Equal(2, old.Select(f => f.Old).Distinct().Count());
        var (none, _) = Floor(s, s.HumanTeam, Guest(s), null, n => n with { OldNumbers = Array.Empty<int>() }); Assert.DoesNotContain(none.Arena.Fans, f => f.Old != null);
        foreach (var t in s.League.Teams) Assert.Equal(s.RetiredShirtsOf(t).Order(), ArenaNight.For(s, t, s.League.Teams.First(x => x != t), null, LiveGameViewModel.DressFor(s, t, s.League.Teams.First(x => x != t), null)).OldNumbers);
    }

    /// <summary>A birthday sign on the day itself, for a man who can play, and on no other; a career mark within reach and a record within reach have theirs, for the home side's men alone.</summary>
    [AvaloniaFact]
    public void Signs_for_a_birthday_a_mark_and_a_record()
    {
        var s = GameSession.NewGame(2026, 5, null); int days = 0, said = 0;
        for (; days < 25; days++, s.AdvanceDay()) foreach (var t in s.League.Teams)
        {
            var signs = ArenaNight.PeopleSigns(s, t, s.League.Teams.First(x => x != t), false, false, false).Where(x => x.StartsWith("HAPPY")).ToList(); var born = t.Available(s.Today).Where(p => (p.BirthDate.Month, p.BirthDate.Day) == (s.Today.Month, s.Today.Day)).ToList();
            Assert.Equal(born.Count > 0 && ArenaNight.CardName(born.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First()) != null, signs.Count == 1); foreach (var x in signs) { said++; Assert.Contains(born, p => x.EndsWith("|" + p.LastName.ToUpperInvariant()) || x.EndsWith("|" + p.FirstName.ToUpperInvariant())); Assert.All(x.Split('|'), l => Assert.True(l.Length <= ArenaNight.SignLine)); }
        }
        _out.WriteLine($"{said} birthdays in {days} days"); Assert.True(said > 5);

        while (!s.Schedule.Any(g => g.Date == s.Today)) s.AdvanceDay(); var game = s.Schedule.First(g => g.Date == s.Today); var (home, away) = (game.Home, game.Away); var man = home.Available(s.Today).OrderByDescending(p => p.CurrentAbility).First(p => ArenaNight.CardName(p) != null); string name = ArenaNight.CardName(man)!;
        IReadOnlyList<string> Up(Team h, Team a) => ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null)).Signs;
        s.League.Records.Milestones.RemoveAll(x => x.PlayerId == man.Id); foreach (var p in home.Roster.Concat(away.Roster)) { var c = s.League.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Points = 200, Games = 20 }; if (p == man) { c.Points = 9_990 - (s.Stats.GetValueOrDefault(p.Id)?.Points ?? 0); c.Games = 500; } }
        Assert.Contains($"{name}|TO 10,000", Up(home, away)); Assert.DoesNotContain(Up(away, home), x => x.Contains("10,000"));
        s.League.Records.RealMarks["career-pts"] = new RealMark { Value = 10_005, Holder = "Nobody" }; Assert.Contains($"BREAK IT|{name}", Up(home, away)); s.League.Records.RealMarks["career-pts"].HolderId = man.Id; Assert.DoesNotContain($"BREAK IT|{name}", Up(home, away));
        s.League.Records.RealMarks["career-pts"] = new RealMark { Value = 12_000, Holder = "Nobody" }; Assert.DoesNotContain($"BREAK IT|{name}", Up(home, away));
        Assert.Empty(ArenaNight.PeopleSigns(s, home, away, false, false, true)); Assert.Empty(ArenaNight.PeopleSigns(s, home, away, false, true, false));
    }

    /// <summary>A college man on the heels of the program's record has a sign, and asking for it leaves the inbox, its list of told chases and the career's streams alone: two careers, one of them asked, go on alike.</summary>
    [AvaloniaFact]
    public void A_program_record_has_a_sign_and_asking_changes_nothing()
    {
        (GameSession S, Team Home, Team Away, string Name) Career()
        {
            var s = GameSession.NewGame(2026, 5, null); var cw = s.World.College!; var home = cw.Programs.First(t => t.City == "Duke"); var man = home.Available(s.Today).First(p => ArenaNight.CardName(p) != null); int year = cw.Season.Year;
            cw.Legacy.RemoveAll(l => l.TeamId == home.Id); cw.Legacy.Add(new ProgramLegacy { TeamId = home.Id, FirstYear = year - 6, LastYear = year - 1, Careers = { new LegacyCareer { PlayerId = 9_999_001, Name = "Old Great", First = year - 6, Last = year - 3, Pts = 1_500, G = 120, Done = true }, new LegacyCareer { PlayerId = man.Id, Name = man.Name, First = year - 3, Last = year - 1, Pts = 1_380, G = 90 } } });
            cw.Season.Stats[man.Id] = new Hardwood.Core.World.StatLine { TeamId = home.Id, Pts = 80, G = 4 }; return (s, home, cw.Programs.First(t => t.City == "Virginia"), ArenaNight.CardName(man)!);
        }
        var (a, home, away, name) = Career(); var (b, _, _, _) = Career(); int inbox = a.Inbox.Count, told = home.Money.Program.Chases.Count; bool ready = home.Money.Program.Ready;
        for (int i = 0; i < 3; i++) Assert.Contains($"CHASE IT|{name}", ArenaNight.For(a, home, away, null, LiveGameViewModel.DressFor(a, home, away, null)).Signs); Assert.Equal((inbox, told, ready), (a.Inbox.Count, home.Money.Program.Chases.Count, home.Money.Program.Ready));
        for (int d = 0; d < 12; d++) { foreach (var t in a.League.Teams.Take(4)) ArenaNight.For(a, t, a.League.Teams[^1], null, LiveGameViewModel.DressFor(a, t, a.League.Teams[^1], null)); a.AdvanceDay(); b.AdvanceDay(); }
        Assert.NotEmpty(a.Results); Assert.Equal(b.Results.OrderBy(r => r.Key).Select(r => (r.Key, r.Value.Home.Points, r.Value.Away.Points)), a.Results.OrderBy(r => r.Key).Select(r => (r.Key, r.Value.Home.Points, r.Value.Away.Points)));
    }

    /// <summary>On the page: a mark outlives the pop-up after it, and is gone with the discs, a step or a break; a picture made afresh goes on with it and doesn't begin again.</summary>
    [AvaloniaFact]
    public void A_mark_is_told_once_and_not_late()
    {
        var old = AppSettings.Current; var path = AppSettings.FilePath; AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var s = GameSession.NewGame(2026, 5, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played)) s.AdvanceDay(); var vm = new MainViewModel(); var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played);
            var mark = new BugPop(BugPopKind.Milestone, true, "MILESTONE", "10,000 CAREER POINTS", "A Man") { Mark = new CareerMark(7, "A Man", "points", 10_000, 9_990) }; var three = new BugPop(BugPopKind.Three, true, "THREE", "B", ""); var t0 = DateTime.UtcNow;
            void Tell() { t0 = t0.AddSeconds(30); page.ShowPop(three, t0); t0 = t0.AddSeconds(30); page.ShowPop(mark, t0); Assert.NotNull(page.PixelHonour); }
            Tell(); page.ShowPop(three, t0.AddSeconds(2)); Assert.Equal(three, page.Pop); Assert.NotNull(page.PixelHonour); page.PixelView = false; Assert.Null(page.PixelHonour); page.ShowPop(mark, t0.AddSeconds(60)); Assert.Null(page.PixelHonour); page.PixelView = true; Assert.Null(page.PixelHonour);
            t0 = t0.AddSeconds(90); Tell(); page.StepOne(); Assert.Null(page.PixelHonour); Tell(); page.ShowBreakCard(final: false); Assert.Null(page.PixelHonour);
        }
        finally { try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(old); AppSettings.FilePath = path; }
        var b = Boston(); var (m, _) = Floor(b, b.HumanTeam, Guest(b)); var c = Trips()[5]; var h = new PixelHonour("10,000", "CAREER POINTS", "A MAN", true); m.Draw(c.Sample(0)); m.Honour = h; for (double t = 0; t < 4; t += 1 / 30.0) m.Draw(c.Sample(t)); Assert.Equal(1, m.ClothDown);
        var (again, _) = Floor(b, b.HumanTeam, Guest(b)); again.TakeOver(m); again.Honour = h; Assert.Equal(1, again.ClothDown, 6); double left = 0; foreach (var x in Trips().Skip(5).Take(3)) for (double t = 0; t < x.Length; t += 1 / 30.0) { again.Draw(x.Sample(t)); if (again.ClothDown > 0) left += 1 / 30.0; } Assert.InRange(left, 2.5, 3.5);
        m.Honour = null; m.Draw(c.Sample(4)); Assert.Equal(0, m.ClothDown); Assert.NotEqual("10,000 CAREER POINTS", m.Sideline.BoardSays[0]);
    }

    // ---------------------------------------------------------------- the boards
    /// <summary>The crowd's number is the one the tip gives, at your own league home games only; it is given out once, in the second half.</summary>
    [AvaloniaFact]
    public void The_board_gives_the_crowd_the_game_counts()
    {
        var s = Boston(); var (m, n) = Floor(s, s.HumanTeam, Guest(s)); int crowd = FanCulture.Crowd(s.HumanTeam.ArenaCapacity, s.FanFillTonight(s.HumanTeam)!.Value, s.HumanTeam.Id, s.Today, Guest(s).Id); Assert.Equal((int?)crowd, n.Attendance); Assert.Equal(FanCulture.SoldOut(s.FanFillTonight(s.HumanTeam)!.Value), n.SoldOut); Assert.Contains(n.CrowdLine, n.Board); Assert.Contains(crowd.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), n.CrowdLine);
        var other = s.League.Teams.First(t => t != s.HumanTeam && t != Guest(s)); var quiet = ArenaNight.For(s, other, Guest(s), null, LiveGameViewModel.DressFor(s, other, Guest(s), null)); Assert.Null(quiet.Attendance); Assert.Equal("", quiet.CrowdLine); Assert.DoesNotContain(quiet.Board, b => b.Contains("ATTENDANCE") || b.Contains("SOLD OUT"));
        foreach (int seats in new[] { 900, 19_156, 23_500 }) foreach (bool full in new[] { false, true }) Assert.True(new ArenaNight { Attendance = seats, SoldOut = full }.CrowdLine.Length <= ArenaNight.PanelChars);
        int times = 0; bool on = false; var at = new List<int>(); string line = PixelFont.Plain(n.CrowdLine);
        foreach (var c in Trips().Where(c => c.HuddleAt != null)) for (double t = Math.Max(0, c.HuddleAt!.Value - 0.3); t < c.Length; t += 0.2) { m.Draw(c.Sample(t)); bool now = m.Sideline.BoardSays.All(b => b == line); if (now && !on) { times++; at.Add(c.Input.Events.Count > 0 ? c.Input.Events[0].Period : 0); if (times == 1) Save(m.Frame, "crowd", k: 2); } on = now; }
        _out.WriteLine($"{line}: {times} time(s), in period {string.Join(", ", at)}"); Assert.Equal(1, times); Assert.True(at[0] > 2);
    }

    /// <summary>Between two periods a band goes across once: at its start the old picture, at its end the new, the men where the frame has them all the while; none after a skip, and a paused one stands still.</summary>
    [AvaloniaFact]
    public void A_wipe_goes_from_one_period_to_the_next()
    {
        var s = Boston(); var (m, _) = Floor(s, s.HumanTeam, Guest(s)); int wipes = 0, frames = 0; bool on = false; int last = 0; var periods = Trips().Where(c => c.Input.Events.Count > 0).Select(c => c.Input.Events[0].Period).Distinct().Count(); uint[]? before = null;
        // (The trips either side of each break.)
        int PeriodOf(Choreography c) => c.Input.Events.Count > 0 ? c.Input.Events[0].Period : 0; var game = Trips(); var some = game.Where((c, i) => i > 0 && PeriodOf(game[i - 1]) != PeriodOf(c) || i + 1 < game.Count && PeriodOf(game[i + 1]) != PeriodOf(c));
        foreach (var c in some) for (double t = 0; t < c.Length; t += 1 / 30.0)
        {
            bool near = t < 1.5 || t > c.Length - 0.5; if (!near) continue; int p = c.Input.Events.Count > 0 ? c.Input.Events[0].Period : last; if (p != last && last > 0 && t == 0) before = m.Frame.Px.ToArray(); var f = c.Sample(t); m.Draw(f);
            if (m.Wiping)
            {
                frames++; if (!on) { wipes++; Assert.True(p > last && t < 0.05); int same = 0; for (int i = 0; i < before!.Length; i += 7) if (before[i] == m.Frame.Px[i]) same++; Assert.True(same > before.Length / 7 * 0.97, $"{same}"); }
                for (int i = 0; i < 10; i++) Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6); if (wipes == 1 && frames is 9 or 14 or 20) Save(m.Frame, $"wipe-{frames}", k: 2);
                if (frames % 5 == 0) { var px = m.Frame.Px.ToArray(); m.Draw(f); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px)); }
            }
            on = m.Wiping; last = p;
        }
        _out.WriteLine($"{wipes} wipes in {periods} periods, {frames} frames"); Assert.Equal(periods - 1, wipes); Assert.InRange(frames / (double)wipes, 28, 36);
        // Skipped: the first look at the second period is well into it, or the last trip's end was never seen.
        var trips = Trips(); int k = trips.FindIndex(c => c.Input.Events.Count > 0 && c.Input.Events[0].Period == 2); foreach (var (from, to) in new[] { (trips[k - 1].Length, 2.0), (0.5, 0.0) }) { var (x, _) = Floor(s, s.HumanTeam, Guest(s)); x.Draw(trips[k - 1].Sample(from)); x.Draw(trips[k].Sample(to)); Assert.False(x.Wiping); }
    }

    /// <summary>A career mark: the pop-up that tells it carries it, the cloth comes down and goes up again within its time, the board says it; for a visitor there is the board alone.</summary>
    [AvaloniaFact]
    public void A_cloth_comes_down_for_a_career_mark()
    {
        var mark = new CareerMark(7, "Shai Gilgeous-Alexander", "points", 10_000, 9_990); Assert.Null(LiveGameViewModel.HonourOf(null)); Assert.Null(LiveGameViewModel.HonourOf(new BugPop(BugPopKind.Milestone, true, "TRIPLE-DOUBLE", "TATUM", ""))); var h = LiveGameViewModel.HonourOf(new BugPop(BugPopKind.Milestone, true, "MILESTONE", "", "") { Mark = mark })!;
        Assert.Equal(new PixelHonour("10,000", "CAREER POINTS", "SHAI GILGEOUS-ALEXANDER", true), h); Assert.Equal("REBOUNDS BELOW THE NBA", LiveGameViewModel.HonourOf(new BugPop(BugPopKind.Milestone, false, "MILESTONE", "", "") { Mark = mark with { Stat = "rebounds", Lower = true } })!.Of);
        var s = Boston(); foreach (bool home in new[] { true, false })
        {
            var (m, _) = Floor(s, s.HumanTeam, Guest(s)); double all = 0, up = 0; int n = 0, said = 0; bool shot = false;
            foreach (var c in Trips().Skip(4).Take(4)) for (double t = 0; t < c.Length; t += 1 / 30.0) { m.Draw(c.Sample(t)); if (n++ == 20) m.Honour = h with { Home = home }; all = Math.Max(all, m.ClothDown); if (m.ClothDown > 0) up += 1 / 30.0; if (m.Sideline.BoardSays[0] == "10,000 CAREER POINTS") said++; if (home && m.ClothDown >= 1 && !shot) { shot = true; Save(m.Frame, "cloth", k: 2); } }
            Assert.Equal(home ? 1 : 0, all); Assert.InRange(up, home ? PixelMatch.HonourFor - 0.4 : 0, home ? PixelMatch.HonourFor + 0.2 : 0); Assert.InRange(said / 30.0, PixelMatch.HonourFor - 0.4, PixelMatch.HonourFor + 0.2); Assert.Equal(0, m.ClothDown);
        }
    }

    /// <summary>The block's sign (H970): "the" before a nickname, never before a club known by its own name.</summary>
    [Fact]
    public void The_blocks_sign_reads_as_it_is_said()
    {
        var w = RealWorldData.NewWorld(2026, 2026).League.Teams; Assert.Equal("Home of the Celtics", BlockPainter.HomeOf(w.First(t => t.Abbreviation == "BOS")));
        Team Named(string city, string name) => new() { Id = 1, City = city, Name = name, Abbreviation = "X", Division = "" }; Assert.Equal("Home of Providence City", BlockPainter.HomeOf(Named("Providence", "City"))); Assert.Equal("Home of Leeds", BlockPainter.HomeOf(Named("Leeds", "")));
        foreach (var c in Hardwood.Core.World.RealClubs.Seeds().Where(c => Hardwood.Core.World.RealClubs.FullOf(c.City, c.Name) != null)) Assert.DoesNotContain(" the ", BlockPainter.HomeOf(Named(c.City, c.Name))); Assert.Contains(Hardwood.Core.World.RealClubs.Seeds(), c => BlockPainter.HomeOf(Named(c.City, c.Name)) == "Home of Real Madrid");
    }

    // ---------------------------------------------------------------- pictures
    [AvaloniaFact]
    public void Look()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay();
        var c = Trips()[6]; var cw = s.World.College!; Team P(string a) => s.League.Teams.First(t => t.Abbreviation == a); Team C(string a) => cw.Programs.First(t => t.City == a);
        foreach (var (name, h, a) in new[] { ("bos", s.HumanTeam, s.MyGames().First(g => g.Date == s.Today).Opponent), ("duke", C("Duke"), C("Virginia")), ("drake", C("Drake"), C("Bradley")), ("small", cw.Programs.OrderBy(t => t.ArenaCapacity).First(), C("Duke")), ("lower", s.World.Clubs.First(t => s.PyramidLevelOf(t) == 3), s.World.Clubs.Last(t => s.PyramidLevelOf(t) == 3)) })
        {
            var (m, n) = Floor(s, h, a, null, x => x with { OldNumbers = new[] { 6, 33 } }); for (double t = 0; t < 5; t += 1 / 30.0) m.Draw(c.Sample(Math.Min(c.Length, t))); _out.WriteLine($"{name}: {h.FullName}, {h.ArenaCapacity}, {n.Hall}, full {m.Arena.House.Full}; {string.Join(" / ", n.Signs)}; {string.Join(" / ", n.Board)}");
            Save(m.Frame, name, k: 2);
        }
    }

    /// <summary>For looking at, and a check that the first minute draws: a real home game on the page. HW_GUESTS: a club's abbreviation and a month and day to play to (BOS:12-20), or MARK: the first club with a man about to reach 10,000 points or more at home.</summary>
    [AvaloniaFact]
    public void A_real_home_game()
    {
        var ask = Environment.GetEnvironmentVariable("HW_GUESTS"); bool look = Dir != null && ask is { Length: > 0 }, mark = look && ask == "MARK"; string club = look && !mark ? ask!.Split(':')[0] : "BOS"; DateOnly? to = look && ask!.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : null;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); GameSession s; bool AtHome() => s!.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home);
            bool Close() => s!.LiveCup == null && s.CareerMarksTonight(s.HumanTeam, s.MyGames().First(g => g.Date == s.Today).Opponent).Any(m => m.Stat == "points" && m.Need <= 14 && s.HumanTeam.Roster.Any(p => p.Id == m.PlayerId));
            if (mark)
            {
                // The man nearest a mark at the start; his club's career, until he can pass it at home.
                var seed = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams[0].Id, null); var near = seed.League.Teams.SelectMany(t => t.Roster.Select(p => (t, p, c: seed.League.Careers.GetValueOrDefault(p.Id)))).Where(x => x.c is { Games: > 0 } && CareerWatch.Next("points", x.c.Points) != null).Select(x => (x.t, x.p, need: CareerWatch.Next("points", x.c!.Points)!.Value - x.c.Points, per: x.c.Points / (double)x.c.Games)).Where(x => x.need > 60).OrderBy(x => x.need / x.per).Take(6).ToList();
                foreach (var x in near) _out.WriteLine($"{x.p.Name} ({x.t.Abbreviation}) {x.need} away"); s = seed; bool found = false;
                foreach (var x in near) { s = GameSession.NewGame(2026, x.t.Id, null); for (int d = 0; d < 110 && !found; d++) { found = AtHome() && Close(); if (!found) s.AdvanceDay(); } if (found) break; } Assert.True(found);
            }
            else { s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == club).Id, null); while (to is { } d && s.Today < d || !AtHome()) s.AdvanceDay(); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); if (look) { Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v18-page-{name}{(whole ? "-whole" : "")}.png")); } } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); var got = new HashSet<string>(); int steps = 0; string line = PixelFont.Plain(page.PixelNight!.CrowdLine); _out.WriteLine($"{s.Today}: {string.Join(" / ", page.PixelNight.Signs)}; {string.Join(" / ", page.PixelNight.Board)}; star {page.PixelNight.Star?.Name}");
            using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int most = look ? 60_000 : 900;
            for (; steps < most && !page.Complete && got.Count < (mark ? 4 : 3); steps++)
            {
                page.Play(0.05); if (steps % (look ? 1 : 10) != 0) continue; Avalonia.Threading.Dispatcher.UIThread.RunJobs(); if (!court.IsEffectivelyVisible) continue; b.Render(court); if (court.Match is not { } m) continue;
                if (steps == 100) { got.Add("play"); Shot("play"); if (look) page.SpeedIndex = 3; } if (!look) continue;
                if (m.Wiping) { if (got.Add("wipe")) { for (int k = 0; k < 9; k++) { page.Play(0.05); b.Render(court); } Shot("wipe"); } }
                if (line.Length > 0 && m.Sideline.BoardSays.All(x => x == line) && got.Add("crowd")) Shot("crowd");
                if (m.ClothDown >= 1 && got.Add("cloth")) { _out.WriteLine($"{page.PixelHonour}"); Shot("cloth"); }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps, {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError); Assert.Contains("play", got);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
