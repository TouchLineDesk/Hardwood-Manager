using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.International;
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

/// <summary>Visual run V21 (`claude/danny-pixel-100-ideas-dec28.md`, I1 to I3): real flags, the host country's building, the Olympic look and its medals.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun21Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun21Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly On = new(2028, 7, 30);

    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); return _trips = all; }

    private static void Save(PixelCanvas c, string name, int k = 1, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v21-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static Team Side(string code, int id) { var n = NationalTeams.ByCode(code)!; var (p, q) = NationColours.Of(code); return new Team { Id = id, City = n.Name, Name = "", Abbreviation = code, Division = "FIBA", PrimaryColor = p, SecondaryColor = q }; }

    /// <summary>A national game's night as the game makes it, but for the squads: a qualifier at the home side's, or a tournament's game (its host as the calendar writes it).</summary>
    private static (PixelMatch Match, ArenaNight Night) Floor(string home, string away, string? tour = null, string where = "", int games = 0, bool final = false, IReadOnlyList<string>? nations = null, ThirdPlace? third = null)
    {
        var (h, a) = (Side(home, -1), Side(away, -2)); var dress = ArenaDress.ForPro(h, a, "FIBA", cup: tour ?? "FIBA Qualifiers") with { Sideline = $"{(tour ?? h.City).ToUpperInvariant()} · {(final ? "FINAL" : "GROUP A")}" }; string prize = final ? $"{tour} CHAMPIONS".ToUpperInvariant() : "";
        var night = new ArenaNight
        {
            Nation = true, Split = tour != null, Shared = tour != null, AwayShare = tour != null ? 0.45 : 0.05, HomeColour = h.PrimaryColor, HomeTrim = h.SecondaryColor, AwayColour = a.PrimaryColor, AwayTrim = a.SecondaryColor, HomeCode = home, AwayCode = away, HomeName = h.City, AwayName = a.City,
            Signs = new[] { $"GO {home}", "DEFENSE", "LOUDER" }, AwaySigns = new[] { $"GO {away}" }, Board = new[] { "FIBA" }, HomePrize = prize, AwayPrize = prize, Theme = new(final ? NightKind.Final : NightKind.Cup) { Title = tour ?? "FIBA QUALIFIERS", Floor = final ? "FINAL" : tour == null ? "QUALIFIERS" : "" },
            Host = tour != null ? HostLook.OfHost(where) : HostLook.Of(home), Nations = nations ?? Array.Empty<string>(), Games = games, Third = third,
        };
        var (kit, trim) = LiveGameViewModel.HomeKits(h.PrimaryColor, h.SecondaryColor); uint U(Avalonia.Media.Color c) => PixelCanvas.Rgb(c.R, c.G, c.B); uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(a.PrimaryColor);
        return (new PixelMatch(new PixelArena(PixelCourt.House(dress, CourtMarkings.Fiba, U(kit), white, night)), PixelKit.Of(U(kit), U(trim)), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, On), p => p.Id % 55), night);
    }
    private static IReadOnlyList<Player> Bench() => Trips().SelectMany(c => c.Players).Distinct().ToList();

    /// <summary>Every nation the game has a flag image for has one in code; no two look alike at any size used; a nation without one keeps its letters.</summary>
    [Fact]
    public void Every_nation_has_its_flag()
    {
        var codes = NationalTeams.All.Where(n => Flags.Iso(n.Code) != null).Select(n => n.Code).ToList(); Assert.Equal(codes.Order(StringComparer.Ordinal), PixelNation.Codes.Order(StringComparer.Ordinal)); Assert.False(PixelNation.Has("TPE")); Assert.Null(PixelNation.Draw("TPE", 50, 32));
        foreach (var (w, h) in new[] { (PixelBigFlag.W, PixelBigFlag.H), (42, 28), (39, 26), (24, 16), (15, 10), (PixelHost.SmallW, PixelHost.SmallH) })
        {
            var all = codes.Select(c => (Code: c, Art: PixelNation.Draw(c, w, h)!)).ToList(); foreach (var (c, art) in all) { Assert.Equal((w, h), (art.W, art.H)); Assert.DoesNotContain(0u, art.Px); }
            double Near(PixelCanvas a, PixelCanvas b) { double d = 0; for (int i = 0; i < a.Px.Length; i++) { uint p = a.Px[i], q = b.Px[i]; double D(int s) => (int)(p >> s & 255) - (int)(q >> s & 255); d += Math.Sqrt(D(16) * D(16) + D(8) * D(8) + D(0) * D(0)); } return d / a.Px.Length; }
            var pairs = (from i in Enumerable.Range(0, all.Count) from j in Enumerable.Range(0, i) select (all[i].Code, Other: all[j].Code, D: Near(all[i].Art, all[j].Art))).OrderBy(p => p.D).Take(6).ToList(); _out.WriteLine($"{w}x{h}: {string.Join(", ", pairs.Select(p => $"{p.Code}-{p.Other} {p.D:0.0}"))}"); Assert.All(pairs, p => Assert.True(p.D > 4, $"{w}x{h} {p.Code} {p.Other} {p.D}"));
        }
        // Its colours are the real image's: over the whole flag the two are close.
        double worst = 0; foreach (string c in codes)
        {
            using var st = typeof(FlagMark).Assembly.GetManifestResourceStream($"Flags.{Flags.Iso(c)}.png")!; using var real = SKBitmap.Decode(st); var mine = PixelNation.Draw(c, 48, 32)!; double off = 0;
            for (int j = 0; j < 4; j++) for (int i = 0; i < 6; i++) { double[] a = new double[3], b = new double[3]; for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) { uint q = mine.Get(i * 8 + x, j * 8 + y); a[0] += q >> 16 & 255; a[1] += q >> 8 & 255; a[2] += q & 255; var r = real.GetPixel(Math.Min(63, (int)((i * 8 + x + 0.5) / 48 * 64)), Math.Min(47, (int)((j * 8 + y + 0.5) / 32 * 48))); b[0] += r.Red; b[1] += r.Green; b[2] += r.Blue; } off += Math.Sqrt(Enumerable.Range(0, 3).Sum(k => Math.Pow((a[k] - b[k]) / 64, 2))); }
            off /= 24; if (off > worst) worst = off; Assert.True(off < 80, $"{c} {off:0}");
        }
        _out.WriteLine($"{codes.Count} flags; the furthest from its image {worst:0} of 441"); if (Dir == null) return;
        const int cols = 10; var sheet = new PixelCanvas(cols * 100, (codes.Count + cols) / cols * 46); sheet.Rect(0, 0, sheet.W, sheet.H, PixelCanvas.Hex("#3A3D4A")); int at = 0;
        foreach (string c in codes.OrderBy(c => Flags.Iso(c), StringComparer.Ordinal)) { int x = at % cols * 100 + 4, y = at++ / cols * 46 + 2; sheet.Blit(PixelNation.Draw(c, 50, 32)!, x, y); sheet.Blit(PixelNation.Draw(c, 24, 16)!, x + 53, y); sheet.Blit(PixelNation.Draw(c, 12, 8)!, x + 53, y + 20); PixelFont.Draw(sheet, c, x, y + 35, PixelHead.White, true); } Save(sheet, "flags", 2);
    }

    /// <summary>Every nation has a building of its own, no two with the same edge, pattern and wood; the calendar's hosts are known and the rest are not.</summary>
    [Fact]
    public void Every_host_has_a_building_of_its_own()
    {
        var all = NationalTeams.All.Select(n => HostLook.Of(n.Code)!).ToList(); Assert.DoesNotContain(null, all); Assert.Equal(all.Count, all.Select(h => (h.Edge, h.Pattern, h.Wood)).Distinct().Count()); Assert.All(all.Where(h => h.Nation.Code is "JPN" or "KOR" or "CHN" or "PHI" or "TPE"), h => Assert.NotEqual(FloorPattern.Sunburst, h.Pattern));
        for (int y = 2027; y < 2045; y++) foreach (var e in FibaCalendar.InYear(y).Where(e => e.Kind is FibaEventKind.WorldCup or FibaEventKind.Olympics or FibaEventKind.Continental)) { var h = HostLook.OfHost(e.Where); if (e.Where == FibaCalendar.NoHost) Assert.Null(h); else { Assert.NotNull(h); Assert.NotEqual(HostScene.None, h!.Scene); _out.WriteLine($"{e.Name}: {h.Place}"); } }
        Assert.Equal(("QAT", "QATAR"), (HostLook.OfHost("Qatar")!.Nation.Code, HostLook.OfHost("Qatar")!.Place)); Assert.Equal("BRISBANE · AUSTRALIA", HostLook.OfHost("Brisbane")!.Place); Assert.Null(HostLook.OfHost("")); Assert.Null(HostLook.OfHost("Four host cities"));
        foreach (HostEdge e in Enum.GetValues<HostEdge>()) { int n = 0; for (int i = 0; i < 840; i++) for (int j = 0; j < 5; j++) if (PixelHost.Painted(e, i - 400, j)) n++; Assert.InRange(n / 4200.0, 0.12, 0.7); }
    }

    /// <summary>The floor is the host's paint and wood, its words read on it, and a hall whose host nobody knows is as it was.</summary>
    [AvaloniaFact]
    public void The_floor_is_the_hosts()
    {
        foreach (var n in NationalTeams.All) { var (m, _) = Floor(n.Code, n.Code == "USA" ? "FRA" : "USA"); var h = m.Arena.House; Assert.Equal(PixelCanvas.Hex(NationColours.Of(n.Code).Primary), h.Paint); Assert.True(PixelKit.Contrast(h.Lettering, h.Paint) >= 4, n.Code); Assert.Empty(m.Folk.Flags.Where(f => f.Home && f.X < 100)); Assert.True(m.Arena.Hall.HasScreen); }
        var plain = Floor("FRA", "GER", "EuroBasket 2029", FibaCalendar.NoHost).Match.Arena; Assert.Null(plain.House.Night!.Host); Assert.Equal(PixelCanvas.Hex(ArenaDress.EventPaint), plain.House.Paint); Assert.Equal(PixelCanvas.Hex("#343A63"), plain.Hall.Chair); Assert.False(plain.House.Floor!.Ribbons);
        var qatar = Floor("FRA", "GER", "World Cup 2027", "Qatar").Match.Arena; Assert.Equal(HostScene.Dunes, qatar.House.Floor!.Scene); Assert.Equal(PixelCanvas.Hex(NationColours.Of("QAT").Primary), qatar.House.Paint);
        // The Games have their own colours, whoever is the host, and another set each time.
        var games = new[] { (2028, "Los Angeles"), (2032, "Brisbane"), (2036, FibaCalendar.NoHost), (2040, FibaCalendar.NoHost) }.Select(g => Floor("FRA", "GER", $"Olympics {g.Item1}", g.Item2, g.Item1).Match.Arena.House).ToList(); Assert.Equal(4, games.Select(g => g.Paint).Distinct().Count()); Assert.All(games, g => { Assert.True(g.Floor!.Ribbons); Assert.True(PixelKit.Contrast(g.Lettering, g.Paint) >= 4); });
    }

    /// <summary>Flags in the hands of both sides' people, and on every third page of the board those of every nation at the tournament.</summary>
    [AvaloniaFact]
    public void Flags_are_in_the_crowd_and_on_the_board()
    {
        var field = NationalTeams.All.Take(32).Select(n => n.Code).ToList(); var (m, night) = Floor("ESP", "JPN", "World Cup 2027", "Qatar", nations: field); var fans = m.Arena.Fans; foreach (bool home in new[] { true, false }) Assert.InRange(fans.Count(f => f.Home == home && f.Flag != null) / (double)fans.Count(f => f.Home == home), 0.14, 0.34);
        // (The board's ten seconds go by the watcher's clock, which a trip played over and over moves on.)
        int pages = 0, others = 0; var c = Trips()[1]; for (int i = 0; m.RealClock < 6 * PixelSideline.BoardHold && i < 20_000; i++) { m.Draw((i / 60 % 2 == 0 ? c : Trips()[2]).Sample(i % 60 / 10.0)); if (m.Sideline.NationsUp.Count > 0) { pages++; Assert.Equal(field, m.Sideline.NationsUp); } else others++; }
        _out.WriteLine($"{pages} frames with the flags, {others} without"); Assert.InRange(pages / (double)(pages + others), 0.2, 0.45); var qual = Floor("SEN", "COD").Match; qual.Draw(c.Sample(1)); Assert.Empty(qual.Sideline.NationsUp);
    }

    /// <summary>The three fives go up in turn, bronze first, each on its own step with its medal and nobody on another man's feet; no cup is lifted; without a game for third place there are two steps.</summary>
    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void The_medals_are_given(bool home, bool bronze)
    {
        var end = Trips().Last(c => c.HornAt != null); var f = end.Sample(end.Length); var five = Bench().Where(p => Array.IndexOf(f.Who, p) < 0).Take(5).Select((p, i) => (p, 4 + i * 7)).ToList();
        var third = bronze ? new ThirdPlace("FRA", "France", "#12275C", "#C8102E", five) : null; var (m, n) = Floor("USA", "SRB", "Olympics 2028", "Los Angeles", 2028, true, new[] { "USA", "SRB", "FRA" }, third); m.Draw(f); int N(Player p) => p.Id % 55; var p = PixelProgram.Closing(n, home, f.Who, N, null)!; Assert.Equal(MomentKind.Podium, p.Parts.Single().Kind); Assert.InRange(p.Length, 10, 15.01); Assert.Equal(MomentKind.Podium, PixelProgram.After(n, home, f.Who, N)!.First); Assert.Equal(MomentKind.Trophy, PixelProgram.After(n with { Games = 0 }, home, f.Who, N)!.First);
        double fastest = 0; int shot = 0; var shots = new[] { 2.0, 3.6, 5.6, 7.6, 9.6, 11.4, 14.6 }; for (double t = 0; t <= p.Length; t += 1 / 30.0) { m.Draw(f, p, t); foreach (var a in m.Stage!.Cast.Where(a => a.On(t))) { var v = a.Speed(t); fastest = Math.Max(fastest, Math.Sqrt(v.X * v.X + v.Y * v.Y)); } if (shot < shots.Length && t >= shots[shot]) Save(m.Frame, $"podium-{(home ? "home" : "away")}{(bronze ? "" : "-two")}-{shot++}", 2); }
        var s = m.Stage!; Assert.Equal(bronze ? 3 : 2, m.Podiums.Count); Assert.Empty(s.Prize); var up = s.Cast.Where(a => a.Medal != null).ToList(); Assert.Equal(bronze ? 15 : 10, up.Count); Assert.Equal(home ? "USA" : "SRB", m.Podiums[0].Code); _out.WriteLine($"{fastest:0} ft/s at most"); Assert.True(fastest < 40);
        foreach (var step in m.Podiums) { var men = up.Where(a => a.Medal!.Value.Metal == step.Metal).ToList(); Assert.Equal(5, men.Count); Assert.All(men, a => { var at = a.Place(p.Length); Assert.InRange(at.X, step.X - PixelMatch.StepWide / 12.0, step.X + PixelMatch.StepWide / 12.0); Assert.Equal(step.High, a.Up!(p.Length), 3); Assert.Equal(0, a.Up!(step.At - 0.1)); Assert.True(a.Medal!.Value.From > step.At); }); if (step.Place < 3) Assert.All(men, a => Assert.Equal(step.Place == 1 == home, a.Home)); }
        var spots = up.Select(a => a.Place(p.Length)).ToList(); for (int i = 0; i < spots.Count; i++) for (int j = 0; j < i; j++) Assert.True(spots[i].DistanceTo(spots[j]) > 2.5); Assert.True(PixelProgram.MedalAt[2] < PixelProgram.MedalAt[1] && PixelProgram.MedalAt[1] < PixelProgram.MedalAt[0]);
        Assert.Contains(home ? "USA" : "Serbia", p.Says(p.Length - 1)); Assert.Equal(bronze, p.Says(PixelProgram.MedalAt[2] + 0.2).Contains("France")); m.Draw(f); Assert.Null(m.Stage);
    }

    /// <summary>A nation's floor has its own mark whatever is in his logo folder: "DEN" there is Denver.</summary>
    [AvaloniaFact]
    public void A_clubs_logo_is_never_a_nations()
    {
        var a = Floor("DEN", "POR").Match.Arena.House.Mark!; Assert.Equal(PixelHost.Badge("DEN", PixelCanvas.Hex(NationColours.Of("DEN").Primary), PixelCanvas.Hex(NationColours.Of("DEN").Secondary)).Px, a.Px); Assert.NotEqual(a.Px, Floor("POR", "DEN").Match.Arena.House.Mark!.Px);
    }

    /// <summary>The bronze medal is the winner's of the game for third place, and nobody's when there was none; five of its men are there, two guards among them, a hurt one too.</summary>
    [Fact]
    public void Third_place_is_read_from_its_game()
    {
        var s = GameSession.NewGame(2026, 5, null); var fra = NationalTeams.For(s, s.Today).First(t => t.Nation.Code == "FRA"); var ids = fra.Squad.Select(x => x.Player.Id).ToList();
        WorldCupRecord Rec(int home, int away, List<int> men, string round = WorldCup.BronzeRound) => new() { Kind = "Olympics", Year = 2028, Teams = { new("FRA", "France", "Europe", 1, 2, men), new("GER", "Germany", "Europe", 1, 3, new()) }, Games = { new(WorldCup.SemiRound, "FRA", "USA", 70, 90, "Jul 28"), new(round, "GER", "FRA", home, away, "Jul 29") } };
        var third = ArenaNight.ThirdOf(s, Rec(80, 84, ids))!; Assert.Equal(("FRA", "France", 5), (third.Code, third.Name, third.Men.Count)); Assert.All(third.Men, m => Assert.Contains(m.Who.Id, ids)); Assert.Equal(5, third.Men.Select(m => m.Number).Distinct().Count()); Assert.True(third.Men.Count(m => m.Who.PrimaryPosition is Position.PG or Position.SG) >= 2);
        var german = ArenaNight.ThirdOf(s, Rec(84, 80, ids))!; Assert.Equal("GER", german.Code); Assert.Empty(german.Men); Assert.Null(ArenaNight.ThirdOf(s, Rec(80, 84, ids, WorldCup.QuarterRound))); Assert.Equal(3, ArenaNight.ThirdOf(s, Rec(80, 84, ids.Take(3).ToList()))!.Men.Count); var gone = Rec(80, 84, ids); gone.Teams.Clear(); Assert.Null(ArenaNight.ThirdOf(s, gone));
        var hurt = third.Men[0].Who; hurt.Injury = new Injury { Name = "Sprained ankle", Occurred = s.Today, ReturnDate = s.Today.AddDays(40) }; Assert.Contains(ArenaNight.ThirdOf(s, Rec(80, 84, ids))!.Men, m => m.Who == hurt);
        // A club's night has none of it.
        var (h, a) = (s.League.Teams[0], s.League.Teams[1]); var club = ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null)); Assert.Null(club.Host); Assert.Null(club.Third); Assert.Equal(0, club.Games); Assert.Empty(club.Nations);
    }

    /// <summary>A career's World Cup: the opener is in Qatar with all 32 nations; its final wins a cup, not medals.</summary>
    [Fact]
    public void A_careers_World_Cup_is_in_Qatar()
    {
        var (s, nation) = Run327TournamentLiveTests.HeldAtTheOpener(null); var live = s.BeginTournamentGame()!; var (h, a) = (live.Result.Home.Team, live.Result.Away.Team); var n = ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null));
        Assert.Equal("QAT", n.Host!.Nation.Code); Assert.Equal(HostScene.Dunes, n.Host.Scene); Assert.Equal(32, n.Nations.Count); Assert.Contains(nation.Code, n.Nations); Assert.Contains("QATAR", n.Board); Assert.Equal(0, n.Games); Assert.Null(n.Third); Assert.Equal("", n.HomePrize);
        var job = s.NationalJobState; int guard = 0; while (guard++ < 12 && s.MyTournamentNext is { Next: { } f } && f.Group != WorldCup.FinalRound) { bool home = f.Home == job.Code; job.Games.Add(new CoachedGame(f.Key, f.Group, f.Home, f.Away, home ? 90 : 81, home ? 81 : 90, f.Day, false) { Lines = new() }); }
        live = s.BeginTournamentGame()!; (h, a) = (live.Result.Home.Team, live.Result.Away.Team); n = ArenaNight.For(s, h, a, null, LiveGameViewModel.DressFor(s, h, a, null)); Assert.Equal("WORLD CUP 2027 CHAMPIONS", n.HomePrize); Assert.True(n.Theme.Trophy); Assert.Null(n.Third); Assert.Equal("QAT", n.Host!.Nation.Code);
    }

    /// <summary>For looking at, only when asked: a real national game on the page. HW_NATIONS: QUAL (a home qualifier), WC (the World Cup's opener in Qatar), WCF (its final), OLY (the Olympic final of 2028; two seasons, a long wait).</summary>
    [AvaloniaFact]
    public void A_real_national_game()
    {
        if (Environment.GetEnvironmentVariable("HW_NATIONS") is not { Length: > 0 } ask || Dir == null) return;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            GameSession s; Hardwood.Core.Engine.GameSimulator.LiveGame live; var played = new List<Hardwood.Core.Engine.GameResult>();
            if (ask == "QUAL")
            {
                s = GameSession.NewGame(31, RealWorldData.NewWorld(31, 2026).World.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, null); while (s.Today < new DateOnly(2026, 10, 16)) s.AdvanceDay(); Assert.True(s.AcceptNationalOffer(s.NationalJobState.Offers[0].Code));
                while (!(s.MyNationalGameToday is { } f && f.Home == s.NationalJobState.Code && !s.ClubPlaysToday)) { Assert.True(s.Today < new DateOnly(2027, 4, 1)); s.AdvanceDay(); } var day = s.BeginLiveDay(); (live, played) = (day.live!, day.played);
            }
            else
            {
                (s, _) = Run327TournamentLiveTests.HeldAtTheOpener(null); var job = s.NationalJobState; int guard = 0;
                if (ask == "OLY")
                {
                    while (s.Phase == SessionPhase.Offseason && guard++ < 3000) s.AdvanceOffseason(); while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay(); while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 4000) s.AdvanceOffseason(); _out.WriteLine($"{s.Today}, {s.HumanTeam.FullName}");
                    var games = Olympics.Play(s, 2028)!.Olympics; job.Code = games.Gold; job.Name = games.NameOf(games.Gold); job.Picks.Clear(); job.Games.Clear(); s.AdvanceOffseason(); while (!s.InSummerTournament && guard++ < 4100) s.AdvanceOffseason();
                }
                Assert.True(s.InSummerTournament);
                // (To the final: the games before it are put down as won.)
                if (ask != "WC") while (s.MyTournamentNext is { Next: { } f } && f.Group != WorldCup.FinalRound) { bool h = f.Home == job.Code; job.Games.Add(new CoachedGame(f.Key, f.Group, f.Home, f.Away, h ? 90 : 81, h ? 81 : 90, f.Day, false) { Lines = new() }); }
                live = s.BeginTournamentGame()!;
            }
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; string tag = ask.ToLowerInvariant(); var got = new HashSet<string>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v21-page-{tag}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var n = page.PixelNight!; _out.WriteLine($"{s.Today}: {n.AwayName} v {n.HomeName}, {s.LiveTournamentTitle} {s.LiveNational!.Group}; host {n.Host?.Place ?? "unknown"}; {n.Nations.Count} nations; games {n.Games}; bronze {n.Third?.Name}: {string.Join(", ", n.Third?.Men.Select(m => $"{m.Who.Name} {m.Number}") ?? Array.Empty<string>())}; board {string.Join(" / ", n.Board)}");
            var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0; page.Play(0.05); if (page.MomentUp) { for (int i = 0; i < 110; i++) { page.Play(0.05); if (i % 4 == 0) b.Render(court); } Shot("intro"); page.SkipMomentCommand.Execute(null); }
            for (; steps < 60_000 && !(page.Moment is { Pregame: false }) && !(page.Complete && !page.MomentUp); steps++) { page.Play(0.05); b.Render(court); if (steps == 200) { Shot("play"); page.SpeedIndex = 3; } }
            if (page.Moment is { } show) { _out.WriteLine($"{string.Join(", ", show.Parts.Select(p => p.Kind))}, {show.Length:0.0} s"); int k = 0; var at = show.First == MomentKind.Podium ? new[] { 3.0, 5.6, 7.4, 9.6, 13.6 } : new[] { 3.0, 7, 12 }; while (page.Moment != null && steps++ < 61_000)
                {
                    page.Play(0.05); if (page.Moment == null) break; b.Render(court); if (k >= at.Length || page.MomentAt < at[k]) continue; _out.WriteLine($"  {page.MomentAt:0.0}: {page.Commentary}");
                    // (The court alone: the page's own clock runs on while a whole page is laid out.)
                    foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize((int)court.Bounds.Width, (int)court.Bounds.Height)); f.Render(court); f.Render(court); f.Save(Path.Combine(Dir!, $"v21-court-{tag}-end-{k}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; k++;
                } }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps; {page.AwayScore}-{page.HomeScore}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>For looking at: buildings of several hosts.</summary>
    [AvaloniaFact]
    public void Look()
    {
        if (Dir == null) return; var c = Trips()[6]; var field = NationalTeams.All.Take(32).Select(n => n.Code).ToList();
        foreach (var (name, m) in new (string, PixelMatch)[] { ("qatar", Floor("ESP", "JPN", "World Cup 2027", "Qatar", nations: field).Match), ("la", Floor("USA", "SRB", "Olympics 2028", "Los Angeles", 2028, true, field.Take(12).ToList()).Match), ("brisbane", Floor("CAN", "AUS", "Olympics 2032", "Brisbane", 2032, false, field.Take(12).ToList()).Match), ("nohost", Floor("FRA", "GER", "EuroBasket 2029", FibaCalendar.NoHost, nations: field.Take(24).ToList()).Match), ("games36", Floor("GRE", "LTU", "Olympics 2036", FibaCalendar.NoHost, 2036, nations: field.Take(12).ToList()).Match),
            ("sen", Floor("SEN", "COD").Match), ("ltu", Floor("LTU", "TPE").Match), ("bra", Floor("BRA", "ARG").Match), ("tpe", Floor("TPE", "PHI").Match), ("ger", Floor("GER", "SUI").Match) })
        { for (double t = 0; t < 5; t += 1 / 30.0) m.Draw(c.Sample(Math.Min(c.Length, t))); Save(m.Frame, "host-" + name, 2); if (name == "qatar") { for (int i = 0; m.Sideline.NationsUp.Count == 0 && i < 4000; i++) m.Draw(Trips()[i / 60 % 2 + 1].Sample(i % 60 / 10.0)); for (int i = 0; i < 6; i++) m.Draw(Trips()[1].Sample(i / 10.0)); Save(m.Frame, "board", 2); } }
    }
}
