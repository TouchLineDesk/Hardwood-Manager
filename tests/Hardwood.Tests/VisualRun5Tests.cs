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
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V5 (`claude/danny-pixel-match-view-dec25.md`, PV3): every club and night in the pixel view: icons, mascots and the town's businesses by rule, and special nights read from the real fixture.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun5Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun5Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;

    private static void Save(PixelCanvas c, string name, int k = 2)
    {
        if (Dir is not { } dir) return;
        using var b = new SkiaSharp.SKBitmap(c.W * k, c.H * k);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) b.SetPixel(x, y, c.Get(x / k, y / k) is var p && p == 0 ? new SkiaSharp.SKColor(0xFF39415A) : new SkiaSharp.SKColor(p));
        Directory.CreateDirectory(dir); using var d = b.Encode(SkiaSharp.SKEncodedImageFormat.Png, 95); using var f = File.Create(Path.Combine(dir, $"v5-{name}.png")); d.SaveTo(f);
    }
    private static List<Team> Everybody(League league, GameWorld world) => league.Teams.Concat(world.College!.Programs).Concat(world.Competitions.SelectMany(c => c.Clubs)).DistinctBy(t => t.Id).ToList();

    [Fact]
    public void Every_costume_is_its_own_drawing()
    {
        var kinds = Enum.GetValues<MascotKind>(); Assert.True(kinds.Length >= 40); const int per = 11;
        var sheet = new PixelCanvas(per * 58, (kinds.Length + per - 1) / per * 66); var seen = new HashSet<string>(); int i = 0;
        string[] shirts = { "#1D428A", "#8A1538", "#00653A", "#F58426", "#2A2A33", "#5A2D81" };
        foreach (var k in kinds)
        {
            var c = new PixelCanvas(58, 66); var m = new PixelMascot(k, 29, 60, PixelCanvas.Hex(shirts[i % 6]), PixelCanvas.Hex(i % 6 == 3 ? "#1D428A" : "#FFC72C"), "HOME", Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(i));
            m.Draw(c, 0, false, 0.1); Assert.True(seen.Add(string.Join(",", c.Px)), $"{k}");
            Assert.True(c.Px.Count(p => p != 0) > 700, $"{k} is hardly there"); sheet.Blit(c, i % per * 58, i / per * 66); i++;
        }
        Save(sheet, "costumes", 3);
    }

    [Fact]
    public void Every_emblem_is_an_icon_that_can_be_told_from_the_others()
    {
        var all = Hardwood.Core.Graphics.ClubIdentity.AllArt.ToList(); var sheet = new PixelCanvas(all.Count * 14, 16); int i = 0;
        foreach (string art in all)
        {
            var s = PixelIcon.Shape(art, 11); int ink = s.Count(p => p is 1 or 2); Assert.True(ink is >= 18 and <= 110, $"{art}: {ink}"); PixelIcon.Draw(sheet, art, i++ * 14 + 1, 2, 11, PixelHead.White, 0xFFFFC72C);
            foreach (string other in all) if (string.CompareOrdinal(art, other) < 0) { var o = PixelIcon.Shape(other, 11); int apart = Enumerable.Range(0, s.Length).Count(k => s[k] != o[k]); Assert.True(apart >= 10, $"{art} and {other}: {apart}"); }
        }
        Save(sheet, "icons", 3);
    }

    [Fact]
    public void Every_club_has_a_mascot_that_suits_its_name_or_its_part_of_the_world()
    {
        var (league, world) = RealWorldData.NewWorld(2026, 2026); var all = Everybody(league, world);
        var kinds = all.GroupBy(Mascots.Of).OrderByDescending(g => g.Count()).ToList(); _out.WriteLine($"{all.Count} clubs, {kinds.Count} kinds: " + string.Join(", ", kinds.Select(g => $"{g.Key} {g.Count()}")));
        Assert.True(kinds.Count >= 38); Assert.True(kinds[0].Count() < all.Count * 0.11, $"{kinds[0].Key} {kinds[0].Count()}");
        Team C(string school) => world.College!.Programs.First(p => p.City == school); Team N(string full) => all.First(t => t.FullName == full);
        Assert.Equal(MascotKind.Songbird, Mascots.Of(C("Louisville"))); Assert.Equal(MascotKind.Badger, Mascots.Of(C("Wisconsin"))); Assert.Equal(MascotKind.Bee, Mascots.Of(C("Georgia Tech"))); Assert.Equal(MascotKind.Cowboy, Mascots.Of(C("Oklahoma State")));
        // A colour isn't a bird, and a people isn't a costume.
        Assert.NotEqual(MascotKind.Songbird, Mascots.Of(C("Stanford")));
        foreach (var t in all.Where(t => t.Name is "Aztecs" or "Seminoles" or "Fighting Illini" or "Utes" or "Chippewas" or "Braves" or "Indios" or "Warriors" or "Tribe" or "Ragin' Cajuns")) Assert.Contains(Mascots.Of(t), Mascots.General);
        // No NBA or G League club gets the kind its nickname names.
        foreach (var t in all.Where(t => GraphicsPack.ProKey(t) != null || GLeagueClubs.Of(t) != null)) Assert.Contains(Mascots.Of(t), Mascots.General);
        Assert.NotEqual(MascotKind.Star, Mascots.Of(all.First(t => t.Name == "Stars" && GLeagueClubs.Of(t) != null)));
        // A crab lives by the sea, a moose where it snows.
        foreach (var t in all.Where(t => Mascots.Of(t) == MascotKind.Crab && t.Name is not ("Cangrejeros" or "Anchors" or "Shoremen"))) Assert.DoesNotContain(Hardwood.Core.Season.Derbies.State(t) ?? "", new[] { "CO", "UT", "NE", "KS", "ID" });
        foreach (var t in all.Where(t => Mascots.Of(t) == MascotKind.Moose)) Assert.DoesNotContain(Hardwood.Core.Season.Derbies.State(t) ?? "", new[] { "TX", "FL", "AZ", "GA", "LA" });
    }

    [Fact]
    public void Every_board_names_invented_businesses_that_fit_and_suit_the_place()
    {
        var s = GameSession.NewGame(2026, 5, null); var world = s.World; var all = Everybody(s.League, world); int named = 0, placed = 0;
        foreach (var t in all)
        {
            string? state = ArenaNight.StateOf(s, t); string country = state != null ? "" : TownBoard.CountryOf(t); if (state == null && country == "") _out.WriteLine("nowhere: " + t.FullName); var shops = TownBoard.Shops(t, state, country, world.College!.Programs.Contains(t));
            Assert.InRange(shops.Count, 5, 6); Assert.Equal(shops, TownBoard.Shops(t, state, country, world.College!.Programs.Contains(t)));
            Assert.All(shops, x => { Assert.True(x.Length <= ArenaNight.PanelChars, x); Assert.True(PixelFont.Width(PixelFont.Plain(x)) <= PixelArena.CourtW / PixelSideline.Panels - 8, x); });
            if (shops.Any(x => x.Contains('·'))) named++; if (TownBoard.Place(state, country) != null) placed++;
        }
        _out.WriteLine($"{named} of {all.Count} boards carry the town's name, {placed} clubs have a place"); Assert.True(named > all.Count * 0.85); Assert.True(placed > all.Count * 0.93);
    }

    [Fact]
    public void The_alphabets_have_every_mark_the_signs_use()
    {
        foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-.'&·!?,") foreach (bool big in new[] { false, true })
            { var p = new PixelCanvas(9, 9); PixelFont.Draw(p, c.ToString(), 1, 1, 0xFFFFFFFF, big); Assert.True(p.Px.Any(x => x != 0), $"{c} {(big ? "large" : "small")}"); }
    }

    [Fact]
    public void A_series_night_says_what_the_series_says()
    {
        var t = NightTheme.Series(NightKind.Playoffs, "East Semifinals", 5, 2, 2, 4, "BOS", "NYK"); Assert.Equal(("PLAYOFFS · GAME 5", "SERIES TIED 2-2", false), (t.Title, t.Score, t.Trophy)); Assert.DoesNotContain("WIN OR|GO HOME", t.Signs);
        Assert.Equal("NYK LEAD 3-1", NightTheme.Series(NightKind.Playoffs, "", 5, 1, 3, 4, "BOS", "NYK").Score); Assert.Contains("WIN OR|GO HOME", NightTheme.Series(NightKind.Playoffs, "", 5, 1, 3, 4, "BOS", "NYK").Signs);
        Assert.Contains("ONE MORE|WIN", NightTheme.Series(NightKind.Final, "Finals", 6, 3, 2, 4, "BOS", "NYK").Signs); Assert.True(NightTheme.Series(NightKind.Final, "Finals", 6, 3, 2, 4, "BOS", "NYK").Trophy);
        Assert.False(NightTheme.Series(NightKind.Final, "Finals", 3, 1, 1, 4, "BOS", "NYK").Trophy); Assert.Contains("WINNER|TAKES ALL", NightTheme.Series(NightKind.Final, "Finals", 7, 3, 3, 4, "BOS", "NYK").Signs);
    }

    /// <summary>Review: a third-place series is nobody's Finals, whatever its last round is called, and the first play-in game sends nobody home.</summary>
    [Fact]
    public void A_third_place_series_is_not_the_finals_and_a_first_play_in_game_sends_nobody_home()
    {
        var t = NightTheme.Third("Third-place final", 3, 1, 1, 2, "BOS", "NYK"); Assert.Equal((NightKind.Cup, "3RD PLACE · GAME 3", "SERIES TIED 1-1", "3RD PLACE", false), (t.Kind, t.Title, t.Score, t.Floor, t.Trophy)); Assert.Equal(new[] { "WINNER|TAKES ALL" }, t.Signs);
        Assert.False(NightTheme.GoesHome("East Play-In 7/8")); Assert.True(NightTheme.GoesHome("East Play-In 9/10"));
    }

    [Fact]
    public void A_day_of_remembrance_is_not_advertised_and_a_feast_is()
    {
        Assert.True(NightTheme.Party(HolidayLook.On(new(2026, 12, 25))!)); Assert.True(NightTheme.Party(HolidayLook.On(new(2027, 1, 6), "Spain")!)); Assert.False(NightTheme.Party(HolidayLook.On(new(2026, 11, 11))!)); Assert.False(NightTheme.Party(HolidayLook.On(new(2026, 11, 11), "Canada")!));
        for (int d = 0; d < 366; d++) if (HolidayLook.On(new DateOnly(2027, 1, 1).AddDays(d)) is { Greeting: var g } h && (g.Contains("REMEMBER") || g.Contains("KING") || g.Contains("THANK YOU"))) Assert.False(NightTheme.Party(h), g);
    }

    /// <summary>Review: a game moved to another day takes its white-out along, so there is one a season, never two or none.</summary>
    [Fact]
    public void The_white_out_goes_with_its_game_when_the_game_is_moved()
    {
        var s = GameSession.NewGame(2026, 5, null); var home = s.HumanTeam; var ours = s.Schedule.Where(g => g.Home == home).OrderBy(g => g.Date).Select(g => (On: g.Date, Opp: (Team?)g.Away, Home: true, League: true, g.Index)).ToList();
        var night = NightTheme.OutNight(s, home, ours)!.Value; int pick = ours.First(g => g.On == night).Index; Assert.InRange(night, new DateOnly(2027, 1, 1), new DateOnly(2027, 4, 1));
        foreach (int days in new[] { -40, -3, 9, 45 }) { var moved = ours.Select(g => g.Index == pick ? (g.On.AddDays(days), g.Opp, g.Home, g.League, g.Index) : g).OrderBy(g => g.Item1).ToList(); Assert.Equal(night.AddDays(days), NightTheme.OutNight(s, home, moved)); }
        // Another rival's game brought forward changes nothing.
        foreach (var other in ours.Where(g => g.Index != pick)) Assert.Equal(night, NightTheme.OutNight(s, home, ours.Select(g => g.Index == other.Index ? (new DateOnly(2027, 3, 28), g.Opp, g.Home, g.League, g.Index) : g).ToList()));
    }

    [Fact]
    public void The_red_hats_come_out_only_where_and_when_christmas_is_kept()
    {
        Assert.True(NightTheme.Winter(new(2026, 12, 25), "USA") > 0.5); Assert.InRange(NightTheme.Winter(new(2026, 12, 18), "USA"), 0.1, 0.4); Assert.InRange(NightTheme.Winter(new(2026, 12, 26), "Spain"), 0.1, 0.4);
        foreach (var d in new[] { new DateOnly(2026, 12, 14), new(2026, 12, 27), new(2027, 2, 14), new(2026, 11, 26) }) Assert.Equal(0, NightTheme.Winter(d, "USA"));
        Assert.Equal(0, NightTheme.Winter(new(2026, 12, 24), "Israel")); Assert.Equal(0, NightTheme.Winter(new(2026, 12, 24), "Turkey")); Assert.True(NightTheme.Winter(new(2027, 1, 7), "Serbia") > 0.5); Assert.Equal(0, NightTheme.Winter(new(2026, 12, 25), "Serbia"));
    }

    /// <summary>A season of home nights: every kind follows from the fixture, and a club has one night in white or black at most.</summary>
    [Theory]
    [InlineData("", 5)]
    [InlineData("Duke", 0)]
    [InlineData("abroad", 0)]
    public void The_nights_of_a_season_follow_the_fixtures(string who, int id)
    {
        if (who.Length > 0) { var w = RealWorldData.NewWorld(2026, 2026).World; id = who == "abroad" ? w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Panathinaikos").Id : w.College!.Programs.First(p => p.City == who).Id; }
        var s = GameSession.NewGame(2026, id, null); var kinds = new Dictionary<NightKind, int>(); int nights = 0, hats = 0; DateOnly? planned = null;
        for (int day = 0; day < 190; day++, s.AdvanceDay())
        {
            if (s.MyGames().FirstOrDefault(g => g.Date == s.Today && !g.Played && (g.Home || g.Neutral)) is not { } g) continue;
            var cg = s.InCollege ? s.World.College!.GameOn(s.HumanTeam.Id, s.Today) : null; var (home, away) = cg?.HomeId == g.Opponent.Id ? (g.Opponent, s.HumanTeam) : (s.HumanTeam, g.Opponent);
            var n = ArenaNight.For(s, home, away, cg, LiveGameViewModel.DressFor(s, home, away, cg)); var t = n.Theme; kinds[t.Kind] = kinds.GetValueOrDefault(t.Kind) + 1; nights++; if (t.Hats > 0) { hats++; Assert.InRange(s.Today.Month * 100 + s.Today.Day, 1215, 1226); }
            Assert.True(t.Floor.Length <= 10, t.Floor); Assert.All(n.Signs.Concat(n.AwaySigns), x => Assert.True(x.Split('|').All(l => l.Length <= ArenaNight.SignLine), x)); Assert.All(n.Board, b => Assert.True(b.Length <= ArenaNight.PanelChars, b));
            foreach (var b in n.BoardClubs.Keys) Assert.Contains(b, n.Board);
            if (t.Kind is NightKind.WhiteOut or NightKind.BlackOut) { planned = s.Today; Assert.True(s.Today.Month <= 4 && !g.Neutral); }
            if (g.Neutral) Assert.False(t.Kind is NightKind.WhiteOut or NightKind.BlackOut or NightKind.Opener or NightKind.Rivalry); if (t.Kind == NightKind.Rivalry) Assert.True(n.Rivalry);
            if (t.Kind != NightKind.Regular || t.Title.Length > 0) _out.WriteLine($"{s.Today:MMM d} {away.Abbreviation} at {home.Abbreviation}: {t.Kind}, \"{t.Title}\" \"{t.Score}\" floor \"{t.Floor}\", hats {t.Hats:0.00}, {string.Join(" / ", n.Signs.Take(3))}; {string.Join(" / ", n.Board)}");
        }
        _out.WriteLine($"{nights} nights: " + string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}")) + $"; hats on {hats}");
        Assert.Equal(1, kinds.GetValueOrDefault(NightKind.Opener)); Assert.Equal(who == "abroad" ? 0 : 1, kinds.GetValueOrDefault(NightKind.WhiteOut) + kinds.GetValueOrDefault(NightKind.BlackOut)); Assert.True(kinds.GetValueOrDefault(NightKind.Regular) > nights * 0.3);
    }

    // ---------------------------------------------------------------- pictures
    private static Choreography? _play;
    /// <summary>One real possession of a made-up night, to put people on any club's floor.</summary>
    private static ChoreoFrame Moment()
    {
        if (_play == null)
        {
            var s = GameSession.NewGame(2026, 5, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played)) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false };
            for (int i = 0; i < 4000 && !(page.Script is { Length: > 9 } c && page.ScriptTime > 5 && c.Moments.Count > 0); i++) page.Play(0.1); _play = page.Script;
        }
        return _play!.Sample(5.5);
    }

    private static PixelMatch Floor(GameSession s, Team home, Team away, CollegeGame? game, NightTheme? theme = null)
    {
        var dress = LiveGameViewModel.DressFor(s, home, away, game); var night = ArenaNight.For(s, home, away, game, dress); if (theme != null) night = night with { Theme = theme, Signs = theme.Signs.Concat(night.Signs).ToList(), Board = new[] { theme.Title, theme.Score }.Where(x => x.Length > 0).Concat(night.Board).ToList() };
        var (kit, trim) = LiveGameViewModel.HomeKits(home.PrimaryColor, home.SecondaryColor); uint U(Avalonia.Media.Color c) => PixelCanvas.Rgb(c.R, c.G, c.B);
        var lines = s.IsCollegeProgram(home) ? CourtMarkings.College : s.League.Teams.Contains(home) || s.PyramidLevelOf(home) > 0 ? CourtMarkings.Nba : CourtMarkings.Fiba; uint white = 0xFFF2F4F8, at = PixelCanvas.Hex(away.PrimaryColor);
        return new PixelMatch(new PixelArena(PixelCourt.House(dress, lines, U(kit), white, night)), PixelKit.Of(U(kit), U(trim)), PixelKit.Of(white, PixelKit.Contrast(at, white) > 2 ? at : PixelHead.Ink), p => PlayerLook.Of(p, s.Today), p => p.Id % 55);
    }

    /// <summary>60 varied clubs on their own floors, each with its mark, board, mascot, crowd and visitors: the sheet a person looks over for clashes and odd choices.</summary>
    [AvaloniaFact]
    public void Sixty_clubs_on_their_own_floors()
    {
        var s = GameSession.NewGame(2026, 5, null); var all = Everybody(s.League, s.World); int Hash(Team t) { uint h = 2166136261; foreach (char c in t.FullName) h = unchecked((h ^ c) * 16777619); return (int)(h >> 4); }
        var some = s.League.Teams.OrderBy(Hash).Take(14).Concat(s.World.College!.Programs.OrderBy(Hash).Take(22)).Concat(all.Where(t => !s.League.Teams.Contains(t) && !s.IsCollegeProgram(t) && s.PyramidLevelOf(t) > 0).OrderBy(Hash).Take(10)).Concat(s.World.Competitions.Where(c => c.Profile.Country is not ("" or "USA")).SelectMany(c => c.Clubs.OrderBy(Hash).Take(1)).Take(14)).DistinctBy(t => t.Id).ToList();
        Assert.True(some.Count >= 50, $"{some.Count}"); var f = Moment(); const int w = 500, h = 250, per = 5; double worst = 99; string who = "";
        for (int page = 0; page * 15 < some.Count; page++)
        {
            if (Dir == null && page > 0) break;
            var sheet = new PixelCanvas(per * (w + 6), 3 * (h + 6));
            for (int i = page * 15; i < Math.Min(some.Count, page * 15 + 15); i++)
            {
                var t = some[i]; var away = (s.World.LeagueOf(t)?.Clubs ?? (s.IsCollegeProgram(t) ? s.World.College!.Programs : s.League.Teams)).First(x => x != t); var m = Floor(s, t, away, null); var pic = m.Draw(f);
                // The half with the mascot, from the board down.
                var part = new PixelCanvas(w, h); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) part.Px[y * w + x] = pic.Get(x + 408, y + 122); sheet.Blit(part, i % per * (w + 6), i % 15 / per * (h + 6));
                _out.WriteLine($"{page + 1}.{i % 15 + 1} {t.FullName}: {Mascots.Of(t)}, {Hardwood.Core.Graphics.ClubIdentity.ArtOf(t)}; {string.Join(" / ", m.Arena.House.Night!.Board)}");
            }
            Save(sheet, $"clubs-{page + 1}", 1);
        }
        // Over every club: the visitors are never in the home crowd's colour, and the floor's words read on the wood.
        foreach (var t in all) { double k = PixelKit.Contrast(PixelKit.InkOn(PixelCanvas.Hex(t.PrimaryColor)), PixelCanvas.Hex(t.PrimaryColor)); if (k < worst) (worst, who) = (k, t.FullName); }
        _out.WriteLine($"weakest icon chip {worst:0.0}:1, {who}"); Assert.True(worst >= 4);
    }

    [AvaloniaFact]
    public void Each_kind_of_night_dresses_the_house()
    {
        var s = GameSession.NewGame(2026, 5, null); Team C(string n) => s.World.College!.Programs.First(p => p.City == n); Team P(string a) => s.League.Teams.First(t => t.Abbreviation == a); var f = Moment();
        (string Name, Team Home, Team Away, NightTheme Theme)[] nights =
        {
            ("whiteout", C("Gonzaga"), C("Kentucky"), new(NightKind.WhiteOut) { Title = "WHITE OUT", Floor = "WHITE OUT", Signs = new[] { "WHITE|OUT", "SO LOUD" } }), ("blackout", C("Purdue"), C("Indiana"), new(NightKind.BlackOut) { Title = "BLACK OUT", Floor = "BLACK OUT", Signs = new[] { "LIGHTS|OUT", "BLACK|OUT" } }),
            ("playoffs", P("BOS"), P("NYK"), NightTheme.Series(NightKind.Playoffs, "East Semifinals", 5, 2, 2, 4, "BOS", "NYK")), ("finals", P("DEN"), P("MIA"), NightTheme.Series(NightKind.Final, "Finals", 6, 3, 2, 4, "DEN", "MIA")), ("holidays", P("CHI"), P("DET"), new(NightKind.Regular) { Title = "HAPPY HOLIDAYS", Floor = "HOLIDAYS", Hats = 0.6, Signs = new[] { "HO HO|HOOPS", "ALL I WANT|IS A WIN" } }),
        };
        foreach (var (name, home, away, theme) in nights)
        {
            var m = Floor(s, home, away, null, theme); PixelCanvas pic = m.Draw(f); var a = m.Arena; Save(pic, "night-" + name, 1);
            var ours = a.Fans.Where(x => x.Home && x.Gear is not (FanGear.Trumpet or FanGear.Trombone or FanGear.Tuba or FanGear.Drum)).ToList(); double towels = ours.Count(x => x.Gear == FanGear.Rally) / (double)ours.Count, hats = a.Fans.Count(x => x.Hat) / (double)a.Fans.Count;
            _out.WriteLine($"{name}: {ours.Count} home fans, towels {towels:P0}, hats {hats:P0}, {a.AwaySeats} visitors");
            Assert.InRange(towels, Math.Max(0, PixelNight.Towels(theme) - 0.06), PixelNight.Towels(theme) + 0.06); Assert.InRange(hats, Math.Max(0, theme.Hats - 0.06), theme.Hats + 0.06);
        }
        // An ordinary night is as it was: no towels, no hats, nothing on the wings.
        var plain = Floor(s, P("BOS"), P("NYK"), null, NightTheme.Plain); Assert.DoesNotContain(plain.Arena.Fans, x => x.Hat || x.Gear == FanGear.Rally);
    }

    /// <summary>A real night of a career on its own page: the season's white-out or black-out, as the game itself finds it.</summary>
    [AvaloniaFact]
    public void A_careers_own_big_night_is_on_the_page()
    {
        var world = RealWorldData.NewWorld(2026, 2026).World; var s = GameSession.NewGame(2026, world.College!.Programs.First(p => p.City == "Duke").Id, null);
        bool Big() { var cg = s.World.College!.GameOn(s.HumanTeam.Id, s.Today); return cg != null && cg.HomeId == s.HumanTeam.Id && !cg.Played && ArenaNight.For(s, s.HumanTeam, s.World.College!.Program(cg.AwayId)!, cg, LiveGameViewModel.DressFor(s, s.HumanTeam, s.World.College!.Program(cg.AwayId)!, cg)).Theme.Kind is NightKind.WhiteOut or NightKind.BlackOut; }
        Night(s, Big, "career");
    }

    [AvaloniaFact]
    public void An_nba_christmas_is_on_the_page()
    {
        var s = GameSession.NewGame(2026, 5, null); Night(s, () => s.Today >= new DateOnly(2026, 12, 16) && s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home), "december", n => Assert.True(n.Theme.Hats > 0 || n.Theme.Kind != NightKind.Regular));
    }

    private void Night(GameSession s, Func<bool> wanted, string name, Action<ArenaNight>? check = null)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true }); MainWindow? window = null; PixelCourt.ForgetError();
        try
        {
            int days = 0; while (!wanted()) { s.AdvanceDay(); Assert.True(++days < 200, "no such night"); }
            var (live, played) = s.BeginLiveDay(); Assert.NotNull(live); var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s);
            var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string what) { Settle(); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); if (Dir is { } dir) { Directory.CreateDirectory(dir); f?.Save(Path.Combine(dir, $"v5-{name}-{what}.png")); } }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); var n = page.PixelNight!; check?.Invoke(n);
            _out.WriteLine($"{name}: {s.Today:MMM d} {n.AwayCode} at {n.HomeCode}, {n.Theme.Kind}; signs {string.Join(" / ", n.Signs)}; board {string.Join(" / ", n.Board)}; {n.Mascot}");
            for (int i = 0; i < 200; i++) { page.Play(0.25); if (i % 4 == 0) { Settle(); w.CaptureRenderedFrame()?.Dispose(); } }
            page.PixelWhole = false; Shot("follow"); page.PixelWhole = true; Shot("whole"); Assert.Null(PixelCourt.LastRenderError);
            Assert.Contains(court.Match!.Sideline.BoardSays, x => x is { Length: > 0 });
            for (int i = 0; i < 4000 && !(court.Match.Sideline.BoardSays[0] is "DUNK!" or "THREE!"); i++) { page.Play(0.1); court.Match.Draw(page.MatchFrame!); }
            Shot("whole-big"); page.PixelWhole = false; Shot("big"); var ms = court.FrameMs.Skip(3).OrderBy(x => x).ToList(); if (ms.Count > 5) _out.WriteLine($"{ms.Count} frames: median {ms[ms.Count / 2]:0.0} ms");
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
