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
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V20 (`claude/danny-pixel-100-ideas-dec28.md`, group 4: 67, 72, 74, 76, 77, 78): the people a building is known by.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun20Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun20Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); return _trips = all; }

    private static void Save(PixelCanvas c, string name, int k = 1, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v20-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static (PixelMatch Match, ArenaNight Night) Floor(GameSession s, Team home, Team away, Func<ArenaNight, ArenaNight>? change = null, CourtMarkings? lines = null)
    {
        var dress = LiveGameViewModel.DressFor(s, home, away, null); var night = ArenaNight.For(s, home, away, null, dress); if (change != null) night = change(night);
        var (kit, trim) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor); uint U(Avalonia.Media.Color c) => PixelCanvas.Rgb(c.R, c.G, c.B); uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(away.PrimaryColor);
        return (new PixelMatch(new PixelArena(PixelCourt.House(dress, lines ?? (s.IsCollegeProgram(home) ? CourtMarkings.College : CourtMarkings.Nba), U(kit), white, night)), PixelKit.Of(U(kit), U(trim)), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55), night);
    }

    private static GameSession? _boston;
    /// <summary>Boston's career on the morning of its first home game (shared: nobody plays it on).</summary>
    private static GameSession Boston()
    {
        if (_boston != null) return _boston; var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); return _boston = s;
    }
    private static List<Team> Europe(GameSession s) => s.World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && Competitions.RegionOf(c.Profile) == "Europe").SelectMany(c => c.Clubs).ToList();

    /// <summary>The same people have the same seats whoever plays (a big away end aside); the rest are others every night; a full house is as full as before; two clubs' regulars aren't the same; a neutral floor has none.</summary>
    [AvaloniaFact]
    public void The_regulars_have_their_own_seats()
    {
        var s = Boston(); var cw = s.World.College!; var nba = s.League.Teams.OrderBy(t => t.Id).ToList(); var other = new List<HashSet<(int, int, uint)>>();
        foreach (var home in new[] { s.HumanTeam, nba[3], cw.Programs.First(t => t.City == "Duke"), Europe(s)[4] })
        {
            var field = s.IsCollegeProgram(home) ? cw.Programs.ToList() : Europe(s).Contains(home) ? s.World.LeagueOf(home)!.Clubs.ToList() : nba; var nights = field.Where(t => t != home).Take(4).Select(a => Floor(s, home, a, n => n with { Theme = NightTheme.Plain, Costume = StudentNight.None })).ToList();
            var first = nights[0].Match.Arena; HashSet<(int, int, uint)> Of(PixelArena a, bool own) => a.Fans.Where(f => f.Home && f.Regular == own && !f.Super && !f.Works && !f.Kid && !f.Carries).Select(f => (f.X, f.Y, f.Skin)).ToHashSet(); var mine = Of(first, true); var rest = Of(first, false); other.Add(mine);
            double fill = first.Fans.Count / (double)first.SeatCount; _out.WriteLine($"{home.FullName}: {mine.Count} regulars of {first.Fans.Count}, share {nights[0].Night.RegularShare}, full {first.House.Full}, filled {fill:0.00}");
            foreach (var (m, n) in nights.Skip(1))
            {
                var a = m.Arena; var again = Of(a, true); int same = mine.Count(again.Contains), casual = rest.Count(Of(a, false).Contains); var away = a.Fans.Where(f => !f.Home).Select(f => (f.X, f.Y)).Concat(first.Fans.Where(f => !f.Home).Select(f => (f.X, f.Y))).ToHashSet();
                Assert.All(mine.Where(x => !again.Contains(x)), x => Assert.Contains((x.Item1, x.Item2), away)); Assert.True(same > mine.Count * 0.85, $"{same} of {mine.Count}"); Assert.True(casual < rest.Count * 0.35, $"{casual} of {rest.Count}");
                Assert.InRange(a.Fans.Count / (double)a.SeatCount, fill - 0.06, fill + 0.06); Assert.Equal(a.Fans.Count, a.Fans.Select(f => (f.X, f.Y)).Distinct().Count());
            }
            Assert.InRange(mine.Count / (double)first.SeatCount, nights[0].Night.RegularShare * 0.55, nights[0].Night.RegularShare * 1.15); if (s.IsCollegeProgram(home))
            {
                // (Seven columns of twelve behind the far basket, fifteen of them the band's.)
                double quiet = nights.Average(x => x.Match.Arena.Fans.Count(f => f.From == Seat.Side && f.Dir < 0 && !f.Standing) / 69.0); _out.WriteLine($"  the end round the band {quiet:0.00}"); Assert.InRange(quiet, first.House.Full - 0.08, first.House.Full + 0.08);
            }
            else Assert.InRange(fill, first.House.Full - 0.05, first.House.Full + 0.09);
        }
        Assert.True(other[0].Intersect(other[1]).Count() < other[0].Count * 0.3); Assert.DoesNotContain(Floor(s, nba[0], nba[1], n => n with { Split = true, Regulars = 0, OwnerName = "" }).Match.Arena.Fans, f => f.Regular);
    }

    /// <summary>Every number in the stands is one a man of that side has on the floor, and the most loved man's is worn most.</summary>
    [AvaloniaFact]
    public void Shirts_in_the_stands_are_the_mens_own()
    {
        var s = Boston(); int all = 0; var by = new int[6]; var clubs = s.League.Teams.Take(8).Concat(s.World.College!.Programs.Take(3)).Concat(Europe(s).Take(4)).ToList();
        foreach (var home in clubs)
        {
            var away = s.IsCollegeProgram(home) ? s.World.College.Programs[^1] : s.League.Teams[^1]; var (m, n) = Floor(s, home, away, x => x with { Costume = StudentNight.None, OldNumbers = Array.Empty<int>() }); Assert.Equal(1, n.HomeShirts.Sum(x => x.Share), 6); Assert.Equal(home.Roster.Count, n.HomeShirts.Count); if (s.FanFavourite(home) is { } star) Assert.Equal(star, n.HomeShirts[0].Who);
            var numbers = ShirtNumbers.For(home, s.RetiredShirtsOf(home)); Assert.All(n.HomeShirts, x => Assert.Equal(numbers[x.Who], x.Number)); Assert.DoesNotContain(m.Arena.Fans, f => f.Wears == null); foreach (var f in m.Arena.Fans.Take(40)) Assert.Equal(f.Wears, f.OnHisFeet(Seat.Facing).Wears); var worn = m.Arena.Fans.Where(f => f.Wears >= 0 && f.Home).Select(f => f.Wears!.Value).ToList(); Assert.All(worn, w => Assert.Contains(w, numbers.Values)); Assert.All(m.Arena.Fans.Where(f => f.Wears >= 0 && !f.Home), f => Assert.Contains(n.AwayShirts, x => x.Number == f.Wears));
            all += worn.Count; for (int i = 0; i < 6; i++) by[i] += worn.Count(w => w == n.HomeShirts[i].Number); Assert.InRange(worn.Count / (double)m.Arena.Fans.Count(f => f.Home), 0.1, 0.35);
        }
        _out.WriteLine($"{all} shirts: {string.Join(", ", by.Select(x => $"{x / (double)all:P0}"))}"); Assert.True(by[0] > by[1] && by[1] > by[3] && by[0] > all / 6);
    }

    /// <summary>Scouts come to a college game with a senior the draft would take today, more for the first few; there are none at any other; they sit together and write.</summary>
    [AvaloniaFact]
    public void Scouts_come_for_the_seniors_the_draft_would_take()
    {
        var s = Boston(); var cw = s.World.College!; var draft = ArenaNight.DraftClassNow(s); Assert.Equal(3 * s.League.Teams.Select(t => (t.Conference, t.Division)).Distinct().Count() + UsaPyramid.Divisions(UsaPyramid.Tier2, s.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs).Count(), draft.Count); Assert.All(draft, p => Assert.Contains(p, cw.FinalYear(cw.Programs.First(t => t.Roster.Contains(p)))));
        var with = cw.Programs.First(t => t.Available(s.Today).Contains(draft[0])); var without = cw.Programs.Where(t => !t.Roster.Any(draft.Contains)).Take(2).ToList(); var sw = System.Diagnostics.Stopwatch.StartNew(); ArenaNight.DraftClassNow(s); _out.WriteLine($"{draft.Count} men, {draft[0].Name} of {with.City} first ({draft[0].CurrentAbility}/{draft[0].PotentialAbility}); {sw.ElapsedMilliseconds} ms");
        int here = with.Roster.Count(p => draft.Contains(p)); var (m, n) = Floor(s, with, without[0]); Assert.InRange(n.Scouts, 2, ArenaNight.ScoutsMost); var men = m.Arena.Fans.Where(f => f.Gear == FanGear.Notebook).OrderBy(f => f.X).ToList(); Assert.Equal(n.Scouts, men.Count);
        Assert.Single(men.Select(f => f.Y).Distinct()); for (int i = 1; i < men.Count; i++) Assert.Equal(16, men[i].X - men[i - 1].X); Assert.All(men, f => { Assert.True(f.Works); foreach (double joy in new[] { 0, 1.2 }) Assert.Equal(FanMood.Sit, f.MoodAt(joy, 0, 3)); });
        foreach (var (split, level) in new[] { (false, 3), (false, 5), (true, 3) }) { var x = Floor(s, with, without[0], q => q with { Scouts = ArenaNight.ScoutsMost, Split = split, Regulars = split ? 0 : q.Regulars, Hall = new(HallSize.Arena, level) }).Match.Arena.Fans.Where(f => f.Works).Select(f => f.X).Order().ToList(); Assert.Equal(ArenaNight.ScoutsMost, x.Count); Assert.Equal(16 * (x.Count - 1), x[^1] - x[0]); }
        Assert.Equal(0, Floor(s, without[0], without[1]).Night.Scouts); Assert.Equal(0, Floor(s, s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam)).Night.Scouts); int games = 0, watched = 0; foreach (var t in cw.Programs.Take(120)) { games++; if (t.Roster.Any(draft.Contains)) watched++; } _out.WriteLine($"{watched} of {games} programs have one");
    }

    /// <summary>The owner is up for a win and for a big basket, folds his arms in a run his patience doesn't stand and in a rout; he has a suite where there is an owner and room, and nobody sits in front of it.</summary>
    [AvaloniaFact]
    public void The_owner_is_in_his_suite()
    {
        Assert.Equal((Act.Cheer, true), PixelFolk.OwnerDoes(false, 5, true, 0)); Assert.Equal((Act.Cheer, true), PixelFolk.OwnerDoes(true, 1, true, 0)); Assert.Equal((Act.Screen, true), PixelFolk.OwnerDoes(false, -1, true, 0)); Assert.Equal((Act.Idle, false), PixelFolk.OwnerDoes(false, 3, false, 0)); Assert.Equal((Act.Cheer, true), PixelFolk.OwnerDoes(false, 3, false, 1.1));
        Assert.Equal((Act.Screen, true), PixelFolk.OwnerDoes(true, 3, false, 1.1)); Assert.Equal((Act.Cheer, true), PixelFolk.OwnerDoes(true, 12, false, 1.1)); Assert.Equal((Act.Screen, true), PixelFolk.OwnerDoes(false, -15, false, 0));
        Assert.Equal(new[] { 2, 3, 5 }, new[] { 4, 10, 17 }.Select(p => ArenaNight.SulksAfter(new Hardwood.Core.Jobs.Owner { Patience = p })));
        var s = Boston(); var cw = s.World.College!; var clubs = s.League.Teams.Take(4).Concat(s.World.Clubs.Where((_, i) => i % 40 == 0)).Append(cw.Programs[0]).ToList(); int rooms = 0;
        foreach (var home in clubs)
        {
            var (m, n) = Floor(s, home, s.League.Teams[^1]); m.Draw(Trips()[1].Sample(1)); bool room = !s.IsCollegeProgram(home) && !m.Arena.Hall.Gym; Assert.Equal(room, m.Folk.Owner != null); if (!room) continue; rooms++; Assert.Equal(home.Owner.Name, n.OwnerName);
            Assert.DoesNotContain(m.Arena.Fans, f => f.From == Seat.Facing && f.Row < 2 && f.X > PixelFolk.SuiteX && f.X < PixelFolk.SuiteX + PixelFolk.SuiteW);
        }
        Assert.True(rooms > 4); Assert.Null(Floor(s, clubs[0], clubs[1], n => n with { OwnerName = "", Split = true }).Match.Folk.Owner);
        Assert.True(new ArenaNight { OwnerName = "Gloria Mortimer" }.OwnerIsWoman); Assert.False(new ArenaNight { OwnerName = "Lazaros Raptis" }.OwnerIsWoman);
        // A run of defeats: read from the results.
        var x = GameSession.NewGame(2026, 5, null); bool sulks = false; for (int d = 0; d < 60 && !sulks; d++) { x.AdvanceDay(); foreach (var t in x.League.Teams) { var played = x.Schedule.Where(g => g.Date < x.Today && (g.Home == t || g.Away == t) && x.Results.ContainsKey(g.Index)).OrderByDescending(g => g.Date).Select(g => x.Results[g.Index]).Select(r => r.Home.Team == t == r.Home.Points > r.Away.Points).ToList(); if (played.Count < 6 || x.League.Cup.Current != null && d > 20) continue; int lost = played.TakeWhile(w => !w).Count(); var a = x.League.Teams.First(o => o != t); Assert.Equal(lost >= ArenaNight.SulksAfter(t.Owner), ArenaNight.For(x, t, a, null, LiveGameViewModel.DressFor(x, t, a, null)).OwnerSulks); sulks |= lost >= ArenaNight.SulksAfter(t.Owner); } } Assert.True(sulks);
    }

    /// <summary>The end of a European hall stands, with drums and a man on a box; it sings on the beat at a stoppage and now and then; no other club's does.</summary>
    [AvaloniaFact]
    public void A_European_end_sings()
    {
        var s = Boston(); foreach (var t in s.League.Teams.Take(3).Concat(s.World.College!.Programs.Take(2)).Concat(s.World.Clubs.Where(t => s.PyramidLevelOf(t) > 0).Take(3))) { var (q, k) = Floor(s, t, s.League.Teams[^1]); Assert.False(k.Ultras || q.Folk.HasLeader); }
        foreach (var home in Europe(s).Where((_, i) => i % 25 == 3).Take(6))
        {
            var (m, n) = Floor(s, home, s.World.LeagueOf(home)!.Clubs.First(t => t != home)); Assert.True(n.Ultras && m.Folk.HasLeader); var end = m.Arena.Fans.Where(f => f.From == Seat.Side && f.Dir > 0 && f.Home).ToList(); Assert.Equal(3, end.Count(f => f.Gear == FanGear.BigDrum && f.Standing)); int most = 0, quiet = 0, frames = 0;
            foreach (var c in Trips().Skip(2).Take(9)) for (double t = 0; t < c.Length; t += 1 / 10.0) { m.Draw(c.Sample(t)); frames++; most = Math.Max(most, m.Crowd.Singers); if (m.Crowd.Singers == 0) quiet++; }
            _out.WriteLine($"{home.FullName} ({s.World.LeagueOf(home)!.Profile.Country}, {m.Arena.Hall.Size}): {end.Count(f => f.Standing)} standing, {most} sing, quiet {quiet / (double)frames:P0}"); Assert.True(most >= end.Count(f => f.Standing) * 0.8 && most > 2); Assert.True(quiet > frames * 0.35);
        }
    }

    /// <summary>A country's night: painted faces on both sides and great flags; a club's has neither.</summary>
    [AvaloniaFact]
    public void A_country_has_painted_faces_and_great_flags()
    {
        var s = Boston(); var (a, b) = (s.League.Teams[0], s.League.Teams[1]); foreach (bool split in new[] { false, true })
        {
            var (m, _) = Floor(s, a, b, n => n with { Nation = true, Split = split, Regulars = 0, OwnerName = "", Superfan = 0, AwayShare = split ? 0.45 : 0.06 }); var fans = m.Arena.Fans; Assert.InRange(fans.Count(f => f.Colours != null) / (double)fans.Count, 0.15, 0.35); Assert.Contains(fans, f => f.Colours != null && !f.Home); Assert.Contains(m.Folk.Flags, f => f.Home); Assert.Contains(m.Folk.Flags, f => !f.Home);
            m.Draw(Trips()[1].Sample(1)); Save(m.Frame, split ? "nation-split" : "nation-made", 2);
        }
        var (club, _) = Floor(s, a, b); Assert.Empty(club.Folk.Flags); Assert.DoesNotContain(club.Arena.Fans, f => f.Colours != null);
    }

    /// <summary>For looking at: buildings of every kind.</summary>
    [AvaloniaFact]
    public void Look()
    {
        if (Dir == null) return; var s = Boston(); var c = Trips()[6]; var cw = s.World.College!; var draft = ArenaNight.DraftClassNow(s); var pro = cw.Programs.First(t => t.Roster.Contains(draft[0])); var eu = Europe(s); Team E(string x) => eu.First(t => t.FullName.Contains(x)); Team P(string x) => s.League.Teams.First(t => t.Abbreviation == x);
        foreach (var (name, h, a, change) in new (string, Team, Team, Func<ArenaNight, ArenaNight>?)[] { ("bos", s.HumanTeam, s.MyGames().First(g => g.Date == s.Today).Opponent, null), ("sulks", P("LAL"), P("MIA"), n => n with { OwnerSulks = true }), ("scouts", pro, cw.Programs.First(t => t != pro), null), ("eu", eu.OrderByDescending(t => t.ArenaCapacity).First(), eu[1], null), ("eu-hall", eu.First(t => ArenaHall.SizeOf(t.ArenaCapacity) == HallSize.Hall), eu[1], null), ("eu-gym", eu.OrderBy(t => t.ArenaCapacity).First(), eu[1], null) })
        {
            var (m, n) = Floor(s, h, a, change, eu.Contains(h) ? CourtMarkings.Fiba : null); for (double t = 0; t < 5; t += 1 / 30.0) m.Draw(c.Sample(Math.Min(c.Length, t))); _out.WriteLine($"{name}: {h.FullName}, {h.ArenaCapacity}, scouts {n.Scouts}, owner {n.OwnerName}, star {n.HomeShirts[0].Who.Name} {n.HomeShirts[0].Number}"); Save(m.Frame, name, 2);
        }
    }

    /// <summary>For looking at, only when asked: a real home game on the page. HW_FOLK: a club's abbreviation or name and a month and day to play to (BOS:12-20), or NATION for a qualifier of your country.</summary>
    [AvaloniaFact]
    public void A_real_night()
    {
        if (Environment.GetEnvironmentVariable("HW_FOLK") is not { Length: > 0 } ask || Dir == null) return; bool nation = ask == "NATION"; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); int seed = nation ? 31 : 2026; var teams = RealWorldData.NewWorld((ulong)seed, 2026);
            var me = nation ? teams.World.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")) : teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame((ulong)seed, me.Id, null);
            if (nation) { while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay(); Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code)); while (!(s.MyNationalGameToday is { } f && f.Home == s.NationalJobState.Code && !s.ClubPlaysToday)) { Assert.True(s.Today < new DateOnly(2027, 4, 1)); s.AdvanceDay(); } }
            else while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>(); string tag = nation ? "nation" : club.ToLowerInvariant();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v20-page-{tag}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); var n = page.PixelNight!; _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}; owner {n.OwnerName} sulks {n.OwnerSulks}; scouts {n.Scouts}; ultras {n.Ultras}; shirts {string.Join(", ", n.HomeShirts.Take(3).Select(x => $"{x.Who.Name} {x.Number} {x.Share:P0}"))}");
            using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0; var acts = new Dictionary<Act, int>();
            for (; steps < 60_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; b.Render(court); if (court.Match is not { } m) continue; if (m.Folk.Owner is { } does) acts[does] = acts.GetValueOrDefault(does) + 1; if (steps == 200) { Shot("play"); page.SpeedIndex = 3; } if (steps < 200) continue;
                if (m.Folk.Owner == Act.Cheer) Shot("owner-up"); if (m.Folk.Owner == Act.Screen) Shot("owner-folds"); if (m.Crowd.Song > 0.95 && PixelCrowd.OnBeat(m.RealClock) && m.BallAt.X < 330) Shot("song");
            }
            Shot("end"); var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps, {string.Join(", ", got)}; owner {string.Join(", ", acts)}; {page.HomeScore}-{page.AwayScore}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
