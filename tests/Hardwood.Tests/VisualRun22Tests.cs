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

/// <summary>Visual run V22 (`claude/danny-pixel-100-ideas-dec28.md`, group 5: 81, 82, 83, 84, 88, 89, 90): the arena and the floors.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun22Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun22Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); return _trips = all; }

    private static void Save(PixelCanvas c, string name, int k = 1, int x0 = 0, int y0 = 0, int w = 0, int h = 0)
    {
        if (Dir == null) return; if (w == 0) (w, h) = (c.W, c.H); var px = new int[w * k * h * k]; for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) px[y * w * k + x] = (int)(c.Get(x0 + x / k, y0 + y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(w * k, h * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v22-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static PixelHouse House(GameSession s, Team home, Team away, Func<ArenaNight, ArenaNight>? change, out ArenaNight night)
    {
        var dress = LiveGameViewModel.DressFor(s, home, away, null); night = ArenaNight.For(s, home, away, null, dress); if (change != null) night = change(night); var (kit, _) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor);
        return PixelCourt.House(dress, s.IsCollegeProgram(home) ? CourtMarkings.College : CourtMarkings.Nba, PixelCanvas.Rgb(kit.R, kit.G, kit.B), 0xFFF2F4F8, night);
    }
    private static (PixelMatch Match, ArenaNight Night) Floor(GameSession s, Team home, Team away, Func<ArenaNight, ArenaNight>? change = null)
    {
        var h = House(s, home, away, change, out var night); uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(away.PrimaryColor);
        return (new PixelMatch(new PixelArena(h), PixelKit.Of(h.HomeKit, h.Trim), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55), night);
    }

    private static GameSession? _boston;
    /// <summary>Boston's career on the morning of its first home game (shared: nobody plays it on).</summary>
    private static GameSession Boston()
    {
        if (_boston != null) return _boston; var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay(); return _boston = s;
    }

    // ---------------------------------------------------------------- 81: the case
    /// <summary>The case holds what the club's own pages say it has won, is the same size whatever that is, has a star where you won one, and is in nobody else's building.</summary>
    [AvaloniaFact]
    public void The_case_holds_what_the_club_has_won()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); var cw = s.World.College!; var me = s.HumanTeam; IReadOnlyList<CaseCup> Of(Team t) => ArenaNight.CaseOf(s, t, s.IsCollegeProgram(t)) ?? Array.Empty<CaseCup>();
        foreach (var t in s.League.Teams) { int n = Eras.ProTitleYears(s, t).Count; Assert.Equal(n, Of(t).FirstOrDefault(c => c.Kind == CaseKind.League)?.Count ?? 0); Assert.DoesNotContain(Of(t), c => c.Yours); }
        foreach (var t in cw.Programs.Take(80)) { var past = cw.PastOf(t); Assert.Equal(past.Titles, Of(t).FirstOrDefault(c => c.Kind == CaseKind.National)?.Count ?? 0); Assert.Equal(past.FinalFours, Of(t).FirstOrDefault(c => c.Kind == CaseKind.FinalFour)?.Count ?? 0); }
        Assert.All(s.World.Clubs, t => Assert.InRange(Of(t).Count, 0, ArenaNight.CaseMost)); Assert.Equal(18, Of(me)[0].Count);
        // A cup is yours when your own book has it: with the club that night, not all season. (Won before you came: no star. Won, and you left in January: a star.)
        var other = s.League.Teams.First(t => t != me); CaseCup Cup(Team t) => Of(t).Single(c => c.Kind == CaseKind.Cup); int season = s.League.Season; s.Coach.CupsKeptFrom = season; s.League.Cup.Winners.Add(new CupWinner(season, me.Id, other.Id, "", null)); Assert.Equal((false, 1, (int?)NbaCup.KnockoutNights(season).final.Year), (Cup(me).Yours, Cup(me).Count, Cup(me).Last));
        s.Coach.CupsWon.Add(new Hardwood.Core.Jobs.CoachCup(season, NbaCup.Name, other.Id, other.FullName, "", "")); s.League.Cup.Winners.Add(new CupWinner(season, other.Id, me.Id, "", null)); Assert.True(Cup(other).Yours); Assert.False(Of(other)[0].Kind == CaseKind.League && Of(other)[0].Yours);
        // A title in a league below stays beside the top league's; a club whose past the game doesn't know has no case until it wins something.
        var comp = s.World.Competitions.First(c => c.Profile.Kind == CompetitionKind.Domestic); comp.History.Add(new ChampionRecord(season, me.Id, other.Id, "", "")); Assert.Equal(new[] { "NBA", "LEAGUE", "CUP" }, Of(me).Select(c => c.Label)); Assert.True(Of(me)[1].Yours); Assert.Equal(season + 1, Of(me)[1].Last);
        var abroad = s.World.Clubs.First(t => s.PyramidLevelOf(t) <= 0 && t != me); Assert.Null(ArenaNight.CaseOf(s, abroad, false)); s.World.LeagueOf(abroad)!.History.Add(new ChampionRecord(season, abroad.Id, me.Id, "", "")); Assert.Single(Of(abroad));
        // Any name a pack gives the league fits the plate.
        foreach (var (label, count, last, says) in new (string, int, int?, string)[] { ("NBA", 1, null, "NBA"), ("NBA", 18, null, "NBA X18"), ("My League of Champions", 1, null, "TITLE"), ("My League of Champions", 4, null, "X4"), ("XXL Basketball League", 3, null, "X3"), ("", 2, null, "X2"), ("LEAGUE", 3, 2031, "2031"), ("CUP", 1, 2026, "CUP 2026") }) { string got = PixelCase.Says(new(CaseKind.League, label, count, false, last)); Assert.True(PixelFont.Width(got) <= PixelCase.W - 5, got); if (label != "LEAGUE") Assert.Equal(says, got.Replace("  ", " ")); }
        var sheet = new PixelCanvas(7 * (PixelCase.W + 4), PixelCase.H + 4); int k = 0; foreach (var won in new[] { Array.Empty<CaseCup>(), new[] { new CaseCup(CaseKind.League, "NBA", 1, true) }, new[] { new CaseCup(CaseKind.League, "NBA", 118, false), new(CaseKind.Cup, "CUP", 12, true, 2038) }, new[] { new CaseCup(CaseKind.National, "NCAA", 8, false), new(CaseKind.Conference, "CONF", 3, true, 2029), new(CaseKind.FinalFour, "F4", 17, false) }, new[] { new CaseCup(CaseKind.League, "LEAGUE", 22, false, 2040), new(CaseKind.Continental, "INTL", 2, true, 2034), new(CaseKind.Cup, "CUP", 1, false, 2031) }, new[] { new CaseCup(CaseKind.FinalFour, "F4", 11, false) }, new[] { new CaseCup(CaseKind.Conference, "CONF", 14, true, 2041) } })
        { var c = PixelCase.Make(won, 0xFF1D3FA3, 0xFFF4F1EA); Assert.Equal((PixelCase.W, PixelCase.H), (c.W, c.H)); for (int y = 0; y < c.H; y++) foreach (int x in new[] { 0, c.W - 1 }) Assert.Equal(PixelHead.Ink, c.Get(x, y)); sheet.Blit(c, k++ * (PixelCase.W + 4) + 2, 2); }
        Save(sheet, "cases", 6);
        var (_, home) = Floor(s, me, other); Assert.NotNull(home.Case); var neutral = ArenaNight.For(s, me, other, null, LiveGameViewModel.DressFor(s, me, other, null) with { Neutral = true }); Assert.Null(neutral.Case); Assert.Null(neutral.Wood);
    }

    // ---------------------------------------------------------------- 83 and 84: the tunnel
    /// <summary>Nobody has a seat in the way out, the people over it reach down when there is something to reach for, and every building has one.</summary>
    [AvaloniaFact]
    public void People_over_the_tunnel_reach_down()
    {
        var s = Boston(); var cw = s.World.College!; var small = cw.Programs.Where(p => p.ArenaCapacity < 3000).OrderBy(p => p.Id).First();
        foreach (var home in new[] { s.HumanTeam, small, cw.Programs.First(t => t.City == "Duke") })
        {
            var (m, n) = Floor(s, home, s.IsCollegeProgram(home) ? cw.Programs[^1] : s.League.Teams[^1]); Assert.DoesNotContain(m.Arena.Fans, f => f.From == Seat.Facing && f.Row < 3 && f.X > PixelTunnel.X - 6 && f.X < PixelTunnel.X + PixelTunnel.W + 6); Assert.True(m.Tunnel.Open); Assert.Equal(4, m.Tunnel.Over.Count);
            var c = new PixelCanvas(PixelArena.W, PixelArena.H); int calm = 0, loud = 0; for (double t = 20; t < 22; t += 0.05) { m.Tunnel.Draw(c, 0, 0, 0, t); calm = Math.Max(calm, m.Tunnel.Reach); Assert.Equal(0, m.Tunnel.Puffs); m.Tunnel.Draw(c, 1.1, 0, 0, t); loud = Math.Max(loud, m.Tunnel.Reach); } Assert.True(calm <= 0 && loud >= 4, $"{calm} {loud}");
            // The same people at the next home game.
            var again = Floor(s, home, s.IsCollegeProgram(home) ? cw.Programs[^2] : s.League.Teams[^2]).Match.Tunnel.Over; Assert.Equal(m.Tunnel.Over.Select(f => f.Skin), again.Select(f => f.Skin));
        }
    }

    /// <summary>On a night the fives are introduced the home five come out of the tunnel, a man at a time as he is named, through smoke, and stand where the tip has them at the end; the visitors and a neutral floor's fives don't.</summary>
    [AvaloniaFact]
    public void The_home_side_comes_out_of_the_tunnel()
    {
        var s = Boston(); var f = Trips()[0].Sample(0);
        foreach (var (raise, shared) in new[] { (false, false), (true, false), (false, true) })
        {
            var (m, n) = Floor(s, s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam), q => q with { Lineups = true, Shared = shared, Split = shared, Seniors = Array.Empty<Player>(), Back = null, Raise = raise ? new[] { new TitleWon("NBA", "CHAMPIONS", "2025-26") } : Array.Empty<TitleWon>() }); var p = PixelProgram.Before(n, f.Who, x => x.Id % 55)!; int smoke = 0; bool out1 = false;
            for (double t = 0; t < p.Length; t += 1 / 20.0)
            {
                m.Draw(f, p, t); var st = m.Stage!; smoke = Math.Max(smoke, m.Tunnel.Puffs); if (shared) { Assert.Empty(st.Jets); continue; }
                var five = st.Cast.Where(a => a.Slot is >= 0 and < 5).OrderBy(a => a.Slot).ToList(); Assert.Equal(5, five.Count); Assert.Equal(Enumerable.Range(0, 5), five.Select(a => Array.IndexOf(st.Five, a.Who)));
                foreach (var a in five) { double v = Math.Sqrt(Math.Pow(a.Speed(t).X, 2) + Math.Pow(a.Speed(t).Y, 2)); Assert.True(v < 27, $"{v:0} feet a second"); out1 |= a.On(t) && a.Place(t).DistanceTo(PixelTunnel.Inside) < 1; }
                if (t > st.Jets[0] && t < st.Jets[^1] + 1) Assert.Equal(PixelStage.FromTunnel, st.Focus(t)); if (!raise && p.CardAt(t) is { Slot: < 5 } card) Assert.True(five[card.Slot].On(t), $"{card.Big} is named before he is out");
            }
            if (!shared) { Assert.True(out1); Assert.Equal(5, m.Stage!.Jets.Count); Assert.True(smoke > 4); Assert.Equal(m.Stage.Jets.Order(), m.Stage.Jets); }
            for (int i = 0; i < 10; i++) Assert.True(m.Stage!.Cast.First(a => a.Slot == i).Place(p.Length).DistanceTo(f.Players[i]) < 0.1, $"{i}");
        }
    }

    // ---------------------------------------------------------------- 82: the scoreboard
    [AvaloniaFact]
    public void A_scoreboard_hangs_in_a_kept_up_arena_and_its_shadow_is_on_the_floor()
    {
        var s = Boston(); var away = s.League.Teams.First(t => t != s.HumanTeam); PixelArena At(HallSize size, int level) => Floor(s, s.HumanTeam, away, n => n with { Hall = new(size, level) }).Match.Arena;
        foreach (var size in Enum.GetValues<HallSize>()) for (int level = 1; level <= 5; level++) Assert.Equal(size == HallSize.Arena && level >= 3, At(size, level).Hall.HasCube);
        // (The wood beside the club's mark, against the same boards of an arena without one.)
        var (with, without) = (At(HallSize.Arena, 3), At(HallSize.Arena, 2)); int x = PixelArena.X0 + PixelArena.CourtW / 2 + 50, y = PixelArena.Y0 + PixelArena.CourtH / 2 + 24; double a = 0, b = 0, c = 0, d = 0; for (int i = 0; i < 12; i++) for (int j = 0; j < 8; j++) { a += PixelCanvas.Luma(with.Still.Get(x + i, y + j)); b += PixelCanvas.Luma(without.Still.Get(x + i, y + j)); c += PixelCanvas.Luma(with.Still.Get(x + 90 + i, y + j)); d += PixelCanvas.Luma(without.Still.Get(x + 90 + i, y + j)); }
        Assert.InRange(a / c, b / d * 0.8, b / d * 0.97);
    }

    // ---------------------------------------------------------------- 88: the wood
    /// <summary>A state's outline is its own state's, and every map leaves most of the wood bare enough to play on; a school whose real floor is on record keeps it.</summary>
    [AvaloniaFact]
    public void A_clubs_wood_has_its_skyline_or_its_state()
    {
        Assert.Equal(50, StateShapes.Codes.Count); foreach (string code in StateShapes.Codes) { var pieces = StateShapes.Of(code); Assert.All(pieces, p => Assert.True(p.Length >= 3, code)); Assert.InRange(pieces.SelectMany(p => p).Max(q => Math.Max(q.X, q.Y)), 97, 99); }
        // Known shapes: Colorado and Wyoming are boxes, Tennessee is wide, Michigan is in two, Texas is about as wide as it is deep.
        double Wide(string c) => StateShapes.Of(c).SelectMany(p => p).Max(q => q.X) / (double)StateShapes.Of(c).SelectMany(p => p).Max(q => q.Y); Assert.Equal(4, StateShapes.Of("CO")[0].Length); Assert.InRange(Wide("CO"), 1.2, 1.5); Assert.True(Wide("TN") > 3); Assert.Equal(2, StateShapes.Of("MI").Count); Assert.InRange(Wide("TX"), 0.85, 1.15); Assert.Empty(StateShapes.Of("DC"));
        var s = Boston(); var cw = s.World.College!; var kinds = new Dictionary<WoodArt, int>(); var seen = new HashSet<FloorArt>(); int kept = 0;
        foreach (var t in s.League.Teams.Concat(s.World.Clubs).Concat(cw.Programs).DistinctBy(t => t.Id))
        {
            bool college = s.IsCollegeProgram(t); var art = ArenaNight.ArtOf(s, t, college); if (college && CourtRecords.HasRecord(t.City)) { Assert.Null(art); kept++; } if (art == null) continue; Assert.Equal(art, ArenaNight.ArtOf(s, t, college)); kinds[art.Kind] = kinds.GetValueOrDefault(art.Kind) + 1;
            if (art.Kind == WoodArt.State) Assert.Equal(college ? RealColleges.StateOf(t.City) : Hardwood.Core.Season.Derbies.State(t), art.State); if (college) Assert.Equal(WoodArt.State, art.Kind); if (!seen.Add(art) || seen.Count > 220 && art.Kind == WoodArt.State) continue;
            if (PixelGround.Map(art) is { } map) { int on = 0; for (int y = 0; y < WoodMap.H; y += 2) for (int x = 0; x < WoodMap.W; x += 2) if (map.Of(x, y) > 1) on++; Assert.InRange(on / (WoodMap.W * WoodMap.H / 4.0), art.State == "HI" ? 0.03 : 0.08, 0.66); }
        }
        _out.WriteLine($"{string.Join(", ", kinds)}; {kept} real floors kept"); Assert.True(kinds.Count == 3 && kinds.Values.All(v => v > 20) && kept > 50);
        var nba = s.League.Teams.Select(t => ArenaNight.ArtOf(s, t, false)?.Kind ?? WoodArt.None).ToList(); Assert.All(Enum.GetValues<WoodArt>(), k => Assert.Contains(k, nba));
        // It is in the wood of the building, under the lines.
        var one = s.League.Teams.First(t => ArenaNight.ArtOf(s, t, false)?.Kind == WoodArt.State); var h = House(s, one, s.League.Teams.First(t => t != one), null, out _); Assert.NotNull(h.Floor!.Picture); var bare = new PixelArena(h with { Floor = h.Floor with { Picture = null } }).Still.Px; Assert.InRange(new PixelArena(h).Still.Px.Zip(bare).Count(p => p.First != p.Second), 8000, 90_000);
        var states = new PixelCanvas(10 * 100, 5 * 56); int k = 0; foreach (string code in StateShapes.Codes) { var map = PixelGround.Map(new(WoodArt.State, code, "", 0))!; for (int y = 0; y < 50; y++) for (int x = 0; x < 94; x++) states.Set(k % 10 * 100 + x, k / 10 * 56 + y, map.Of(x * 6, y * 4) switch { 3 => 0xFFFFFFFF, 2 => 0xFFA87840, _ => 0xFF20243A }); k++; } Save(states, "states", 2);
    }

    // ---------------------------------------------------------------- 89: the cups
    /// <summary>White lines, white words and both sides' shirts show on every cup floor; no two NBA clubs' are the same; and only a cup night has one.</summary>
    [AvaloniaFact]
    public void Every_cup_floor_is_its_own_and_can_be_played_on()
    {
        var s = Boston(); var teams = s.League.Teams.ToList(); var all = new HashSet<CupPaint>(); foreach (int shape in Enumerable.Range(0, CupPaint.Shapes)) { int band = 0, line = 0; for (double x = 0.25; x < 94; x += 0.5) for (double y = 0.25; y < 50; y += 0.5) { int p = CupPaint.Part(shape, x, y); if (p == 1) band++; else if (p == 2) line++; } _out.WriteLine($"{shape}: band {band / 18800.0:P0}, line {line / 18800.0:P0}"); Assert.InRange(band / 18800.0, 0.12, 0.55); Assert.InRange(line / 18800.0, 0.01, 0.2); }
        foreach (var t in teams) foreach (var a in teams.Where(x => x != t))
        {
            var h = House(s, t, a, n => n with { CupNight = new("NBA Cup", true, Hardwood.Core.Graphics.ClubIdentity.Pick(t, "x", 1_000_000)) }, out _); foreach (uint away in new[] { h.AwayKit, PixelCanvas.Hex(a.PrimaryColor) })
            {
                var p = CupPaint.For(h.Night!.CupNight!, PixelCanvas.Hex(h.Night.HomeColour), PixelCanvas.Hex(h.Night.HomeTrim), h.HomeKit, away); all.Add(p with { Shape = 0 }); foreach (uint c in new[] { p.Base, p.Band }) { Assert.True(PixelKit.Contrast(PixelHead.White, c) >= 3.4, $"{t.Abbreviation} {c:X}"); Assert.True(CupPaint.Apart(c, h.HomeKit) > 50 && CupPaint.Apart(c, away) > 50, $"{t.Abbreviation} {a.Abbreviation} {c:X} {h.HomeKit:X} {away:X}"); }
                Assert.True(CupPaint.Apart(p.Base, p.Band) > 70); Assert.True(PixelKit.Contrast(p.Line, p.Base) >= 3);
            }
        }
        Assert.Null(Floor(s, teams[0], teams[1]).Night.CupNight); Assert.True(all.Count > 20);
        // A real career's first cup night: the home club's floor is painted, another club's differently.
        var x2 = GameSession.NewGame(2026, 5, null); var looks = new List<(CupLook Look, CupPaint Paint)>(); for (int d = 0; d < 70 && looks.Count < 6; d++) { x2.AdvanceDay(); foreach (var g in x2.Schedule.Where(g => g.Date == x2.Today && x2.CupGroupNight(g.Home, g.Away, x2.Today) != null)) { var h = House(x2, g.Home, g.Away, null, out var n); Assert.NotNull(n.CupNight); Assert.Null(n.Wood); Assert.Equal(h.Wood, h.Floor!.Cup!.Base); looks.Add((n.CupNight!, h.Floor.Cup)); } }
        Assert.True(looks.Count >= 4); Assert.Equal(looks.Count, looks.Select(l => l.Paint).Distinct().Count()); Assert.All(looks, l => Assert.True(l.Look.Own));
    }

    // ---------------------------------------------------------------- 90: the gyms
    [AvaloniaFact]
    public void An_old_gym_has_benches_and_a_stage()
    {
        var s = Boston(); var cw = s.World.College!; var small = cw.Programs.Where(p => p.ArenaCapacity < 3000).OrderBy(p => p.Id).First(); var sheet = new PixelCanvas(PixelArena.W, PixelArena.H * 3); int row = 0;
        foreach (var (level, full) in new[] { (1, 0.95), (3, 0.5), (5, 0.6) })
        {
            var h = House(s, small, cw.Programs[^1], n => n with { Hall = new(HallSize.Gym, level) }, out _) with { Full = full }; var a = new PixelArena(h); Assert.Equal(level <= 3, PixelGym.HasStage(a.Hall)); Assert.All(a.Fans, f => Assert.True(f.Bench));
            int upper = a.Fans.Count(f => f.From == Seat.Facing && f.Row == 1 && f.X > PixelGym.ShutFrom && f.X < PixelGym.ShutTo); if (full < PixelGym.ThinHouse) Assert.Equal(0, upper); else Assert.True(upper > 4);
            var m = new PixelMatch(a, PixelKit.Of(h.HomeKit, h.Trim), PixelKit.Of(0xFFF2F4F8, PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55); m.Draw(Trips()[1].Sample(1)); sheet.Blit(m.Frame, 0, PixelArena.H * row++);
        }
        Assert.All(Floor(s, s.HumanTeam, s.League.Teams.First(t => t != s.HumanTeam)).Match.Arena.Fans, f => Assert.False(f.Bench)); Save(sheet, "gyms");
    }

    /// <summary>For looking at, only when asked: a real home game on the page, from the tunnel to the horn. HW_ARENA: a club's abbreviation or name, then ":" and a month and day to play to, or ":CUP" for its first cup night at home (BOS:CUP).</summary>
    [AvaloniaFact]
    public void A_real_night_in_the_building()
    {
        if (Environment.GetEnvironmentVariable("HW_ARENA") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0], when = ask.Contains(':') ? ask.Split(':')[1] : ""; bool cup = when == "CUP"; DateOnly to = when.Length > 0 && !cup ? DateOnly.ParseExact("2026-" + when, "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral && (!cup || s.CupGroupNight(s.HumanTeam, g.Opponent, s.Today) != null))) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); var got = new HashSet<string>(); string tag = ask.ToLowerInvariant().Replace(':', '-').Replace(' ', '-');
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v22-page-{tag}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); var n = page.PixelNight!; _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}; {n.Hall}; {n.Wood}; {n.CupNight}; case {string.Join(", ", n.Case ?? Array.Empty<CaseCup>())}; {n.Theme.Kind}");
            using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 60_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; b.Render(court); if (court.Match is not { } m) continue; if (m.Stage is { } st) { if (st.Jets.Count > 0 && page.MomentAt is var at) for (int i = 0; i < 3; i++) if (at > st.Jets[i * 2] + 0.7 + i * 0.4) Shot($"out{i}"); continue; }
                if (got.Contains("play") || m.RealClock > 2 && m.BallAt.X > 640) { if (got.Add("fast")) { Shot("play"); page.SpeedIndex = 3; } } if (m.Tunnel.Reach > 5) Shot("reach"); if (got.Contains("reach") && got.Contains("play") && steps > 900) { page.SimToEndCommand.Execute(null); break; }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps, {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>For looking at: buildings, floors, and the home side coming out.</summary>
    [AvaloniaFact]
    public void Look()
    {
        if (Dir == null) return; var s = Boston(); var c = Trips()[6]; var cw = s.World.College!; Team P(string x) => s.League.Teams.First(t => t.Abbreviation == x); var small = cw.Programs.Where(p => p.ArenaCapacity < 3000).OrderBy(p => p.Id).ToList();
        foreach (var (name, h, a, change) in new (string, Team, Team, Func<ArenaNight, ArenaNight>?)[] { ("bos", P("BOS"), P("MIA"), null), ("lal", P("LAL"), P("MIA"), null), ("gym", small[0], small[1], null), ("gym2", small[7], small[1], n => n with { Hall = new(HallSize.Gym, 1) }), ("cup", P("BOS"), P("MIA"), n => n with { CupNight = new("NBA Cup", true, 12340) }) })
        {
            var (m, n) = Floor(s, h, a, change); for (double t = 0; t < 5; t += 1 / 30.0) m.Draw(c.Sample(Math.Min(c.Length, t))); _out.WriteLine($"{name}: {h.FullName}, {h.ArenaCapacity}, {n.Hall}, full {m.Arena.House.Full}; {n.Wood}; case {string.Join(", ", n.Case ?? Array.Empty<CaseCup>())}"); Save(m.Frame, name, 2);
        }
        // Every NBA floor, and the cups' eight.
        var teams = s.League.Teams.OrderBy(t => t.Abbreviation, StringComparer.Ordinal).ToList(); const int w = 340, d = 132; var sheet = new PixelCanvas(5 * w, (teams.Count + 4) / 5 * d); var cups = new PixelCanvas(5 * w, (teams.Count + 4) / 5 * d);
        void Small(PixelCanvas to, PixelHouse h, int i) { var still = new PixelArena(h).Still; for (int y = 0; y < d - 6; y++) for (int x = 0; x < w - 8; x++) { uint A(int dx, int dy) => still.Get(PixelArena.X0 - 48 + x * 2 + dx, PixelArena.Y0 - 16 + y * 2 + dy); to.Set(i % 5 * w + x, i / 5 * d + y, PixelCanvas.Mix(PixelCanvas.Mix(A(0, 0), A(1, 0), 0.5), PixelCanvas.Mix(A(0, 1), A(1, 1), 0.5), 0.5)); } }
        for (int i = 0; i < teams.Count; i++) { Small(sheet, House(s, teams[i], teams[(i + 1) % teams.Count], null, out var n), i); _out.WriteLine($"{teams[i].Abbreviation} {n.Wood} {string.Join(", ", n.Case!)}"); int k = i; Small(cups, House(s, teams[i], teams[(i + 1) % teams.Count], q => q with { CupNight = new("NBA Cup", true, k * 7919 % 100_000 / 8 * 8 + k % 8) }, out _), i); }
        Save(sheet, "nba-floors"); Save(cups, "cup-floors");
        // The home side comes out.
        var (show, night) = Floor(s, P("BOS"), P("MIA")); var f = Trips()[0].Sample(0); var prog = PixelProgram.Before(night with { Lineups = true, Raise = Array.Empty<TitleWon>() }, f.Who, p => p.Id % 55)!; var strip = new PixelCanvas(560, 260 * 6); int row = 0;
        for (double t = 0; t < prog.Length; t += 1 / 30.0) { show.Draw(f, prog, t); if (row < 6 && t >= 3 + new[] { 0.6, 2.4, 2.9, 3.5, 4.3, 6.2 }[row]) { var cut = new PixelCanvas(560, 256); for (int y = 0; y < 256; y++) for (int x = 0; x < 560; x++) cut.Set(x, y, show.Frame.Get(x + 400, y + 20)); strip.Blit(cut, 0, 260 * row++); } } Save(strip, "out", 2);
    }
}
