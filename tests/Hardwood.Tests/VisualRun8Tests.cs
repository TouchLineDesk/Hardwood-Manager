using Avalonia;
using Avalonia.Headless;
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

/// <summary>Visual run V8 (`claude/danny-pixel-match-view-dec25.md`, PV6): the fans. Who travels, the finish on their feet, the wave, waving at a shooter, phone lights, the students' size, costumes and banner, and the floor stormed.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun8Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun8Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[c.W * k * c.H * k];
        for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Px[y / k * c.W + x / k] is var p && p == 0 ? 0xFF39415A : p);
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v8-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    private static ArenaNight College(StudentNight costume = StudentNight.None, bool upset = false, string banner = "", double size = 0.9, NightKind kind = NightKind.Regular) => new()
    {
        AwayShare = 0.06, HomeColour = "#0033A0", HomeTrim = "#F4F1EA", AwayColour = "#C8102E", AwayTrim = "#F4F1EA", HomeCode = "UK", AwayCode = "LOU", HomeArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(2), AwayArt = Hardwood.Core.Graphics.ClubIdentity.AllArt.ElementAt(5), AwayName = "Cardinals", Students = true, Rivalry = banner.Length > 0, Costume = costume, Upset = upset, Banner = banner,
        StudentSize = size, StudentSpirit = size, Theme = new(kind), Signs = new[] { "BEAT|LOU", "GET LOUD", "DEFENSE", "BRICK" }, AwaySigns = new[] { "GO CARDS" },
    };
    private static PixelMatch Match(ArenaNight night) => new(
        new PixelArena(PixelCourt.House(new ArenaDress("#0033A0", "#F4F1EA", "#F4F1EA", "KENTUCKY", "WILDCATS", "", null, "UK", false), CourtMarkings.College, 0xFFF2F4F8, 0xFFC8102E, night)),
        PixelKit.Of(0xFFF2F4F8, 0xFF0033A0), PixelKit.Of(0xFFC8102E, 0xFFF2F4F8), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    private static List<Choreography>? _game;
    private static List<Choreography> Game() { if (_game == null) { var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true, farBenches: true); _game = all; } return _game; }

    // ---------------------------------------------------------------- the rules
    [Fact]
    public void More_follow_a_winning_side_on_the_road()
    {
        double S(int w, int l, int run) => ArenaNight.Travel(50, 50, 600, false, false, false, run, false, w, l).Share;
        Assert.True(S(5, 5, 0) < S(9, 3, 1) && S(9, 3, 1) < S(12, 2, 4) && S(12, 2, 4) < S(16, 1, 9)); Assert.Equal(S(2, 9, -4), S(5, 5, 1)); Assert.Equal("following a winning side", ArenaNight.Travel(50, 50, 600, false, false, false, 8, false, 16, 1).Why);
        Assert.InRange(S(16, 1, 9) / S(5, 5, 0), 1.8, 3); Assert.InRange(ArenaNight.Travel(100, 50, 0, true, true, true, 12, false, 30, 0).Share, 0.1, 0.18);
    }

    [Fact]
    public void The_students_end_follows_tradition_and_form()
    {
        var (grand, hot) = ArenaNight.Section(95, 14, 1, 9); var (small, cold) = ArenaNight.Section(20, 2, 11, -6); Assert.True(grand > 0.8 && hot > 0.8 && small < 0.3 && cold < 0.35, $"{grand} {hot} {small} {cold}");
        Assert.True(ArenaNight.Section(60, 10, 2, 3).Spirit > ArenaNight.Section(60, 2, 10, -3).Spirit + 0.3);
        var many = Match(College(size: grand)).Arena.Fans.Count(f => f.Home && f.Standing && f.Dir > 0); int few = Match(College(size: small)).Arena.Fans.Count(f => f.Home && f.Standing && f.Dir > 0); _out.WriteLine($"{many} students against {few}"); Assert.True(many > few * 2.2 && few >= 8);
    }

    [Fact]
    public void A_school_dresses_up_on_three_ordinary_home_nights_a_season()
    {
        var s = GameSession.NewGame(2026, 5, null); var cw = s.World.College!; var some = cw.Programs.OrderBy(p => p.Id).Where((_, i) => i % 23 == 0).ToList(); var got = some.ToDictionary(p => p.Id, _ => new List<StudentNight>()); int upsets = 0, stormed = 0, rivals = 0, games = 0; var sizes = new List<double>(); var shares = new List<double>();
        for (int day = 0; day < 170; day++, s.AdvanceDay())
        {
            foreach (var g in cw.Season.Games.Where(g => g.Date == s.Today && !g.IsNeutral()))
            {
                games++; var (home, away) = (cw.Program(g.HomeId)!, cw.Program(g.AwayId)!); if (cw.Rank(home.Id) == null && cw.Rank(away.Id) <= ArenaNight.UpsetRank) { upsets++; _watch.Add(g); }
                if (!got.TryGetValue(home.Id, out var list)) continue;
                var n = ArenaNight.For(s, home, away, g, LiveGameViewModel.DressFor(s, home, away, g)); sizes.Add(n.StudentSize); shares.Add(n.AwayShare);
                Assert.Equal(cw.Rank(home.Id) == null && cw.Rank(away.Id) <= ArenaNight.UpsetRank, n.Upset); Assert.Equal(n.Rivalry, n.Banner.Length > 0); if (n.Rivalry) rivals++; Assert.All(n.Banner.Split('|'), x => Assert.True(x.Length <= ArenaNight.SignLine, x));
                if (n.Costume == StudentNight.None) continue; list.Add(n.Costume); Assert.Equal((NightKind.Regular, 0.0, false), (n.Theme.Kind, n.Theme.Hats, n.Rivalry)); Assert.Contains("NIGHT", n.Theme.Title); Assert.Contains(n.Theme.Title, n.Board); Assert.Equal(n.Theme.Signs[0], n.Signs[0]);
            }
        }
        stormed = _watch.Count(g => g.WinnerId == g.HomeId); sizes.Sort(); shares.Sort();
        _out.WriteLine($"{games} home games; {upsets} by an unranked side against the top ten, {stormed} won; {rivals} rivalry nights; costumes {string.Join(" ", got.Values.Select(l => l.Count))}; students' size {sizes[sizes.Count / 20]:0.00} {sizes[sizes.Count / 2]:0.00} {sizes[sizes.Count * 19 / 20]:0.00}; visitors {shares[shares.Count / 2]:P1}, {shares[^1]:P1} at most");
        foreach (var l in got.Values.Where(l => l.Count > 0)) { Assert.Equal(3, l.Count); Assert.Equal(3, l.Distinct().Count()); }
        Assert.True(got.Values.Count(l => l.Count == 3) > got.Count * 0.8); Assert.True(stormed > 0 && upsets > stormed * 2);   // run 570: four worlds give 113 of 306, the old seed 24 of 85 was a low one
    }
    private readonly List<CollegeGame> _watch = new();

    // ---------------------------------------------------------------- what the stands do together
    /// <summary>Draws a stretch of a trip, with the score and the clock as the test says.</summary>
    private static void Run(PixelMatch m, Choreography c, double from, double to, Func<ChoreoFrame, ChoreoFrame> as_, Action<ChoreoFrame>? each = null, double dt = 0.05) { for (double t = from; t < to; t += dt) { var f = as_(c.Sample(Math.Min(t, c.Length))); m.Draw(f); each?.Invoke(f); } }

    [Fact]
    public void Everybody_stands_for_the_last_minute_of_a_one_score_game_only()
    {
        var m = Match(College()); var game = Game(); int last = game[0].Input.Periods; var late = game.First(c => c.Length > 8 && c.Input.Events.Count > 0 && c.Input.Events[0].Period == last && c.HornAt == null); var early = game.First(c => c.Length > 8 && c.Input.Events.Count > 0 && c.Input.Events[0].Period == 1 && c.Input.Index > 3);
        Run(m, early, 0, 4, f => f with { Clock = 30, HomeScore = 60, AwayScore = 60 }); Assert.Equal(0, m.Crowd.Up[0]);
        Run(m, late, 0, 4, f => f with { Clock = 90, HomeScore = 60, AwayScore = 60 }); Assert.Equal(0, m.Crowd.Up[0]);
        Run(m, late, 0, 4, f => f with { Clock = 40, HomeScore = 66, AwayScore = 60 }); Assert.Equal(0, m.Crowd.Up[1]); Save(m.Frame, "sitting");
        Run(m, late, 0, 4, f => f with { Clock = 40, HomeScore = 63, AwayScore = 60 }); Assert.Equal((1, 1), (m.Crowd.Up[0], m.Crowd.Up[1])); Save(m.Frame, "standing");
        Run(m, late, 4, 8, f => f with { Clock = 30, HomeScore = 65, AwayScore = 60 }); Assert.Equal(0, m.Crowd.Up[0]);
    }

    [Fact]
    public void A_wave_goes_round_in_a_rout_and_an_ordinary_game_is_calm()
    {
        var m = Match(College()); int waves = 0; bool was = false; double seconds = 0, busy = 0;
        foreach (var c in Game().Take(28)) Run(m, c, 0, c.Length, f => f with { HomeScore = 50, AwayScore = 44, Clock = 400 }, _ => { seconds += 0.2; if (m.Crowd.Waving || m.Crowd.Lamps > 0.1 || m.Crowd.Up[0] > 0) busy += 0.2; }, 0.2); Assert.Equal(0, busy);
        m = Match(College()); double lap = 0; var strip = new PixelCanvas(PixelArena.W, PixelArena.H * 3); int shot = 0;
        foreach (var c in Game().Take(28)) Run(m, c, 0, c.Length, f => f with { HomeScore = 70, AwayScore = 44, Clock = 400 }, _ => { bool on = m.Crowd.Waving; if (on && !was) (waves, lap) = (waves + 1, m.RealClock); was = on; if (waves == 1 && on && shot < 3 && m.RealClock - lap > 1.5 + shot * 2) strip.Blit(m.Frame, 0, PixelArena.H * shot++); if (on && m.RealClock - lap is > 1.5 and < 6) Assert.InRange(m.Crowd.Risen, 20, 220); }, 0.2);
        Save(strip, "wave"); _out.WriteLine($"{seconds:0} s of a close game with nothing on; {waves} waves in {m.RealClock:0} s of a rout"); Assert.InRange(waves, 1, (int)(m.RealClock / PixelCrowd.WaveEvery) + 1);
    }

    [Fact]
    public void The_end_behind_the_basket_waves_at_a_visiting_shooter()
    {
        var m = Match(College()); int theirs = 0, ours = 0; bool pic = false;
        foreach (var c in Game()) foreach (var s in c.Ball.Where(b => b.FreeThrow))
        {
            Run(m, c, Math.Max(0, s.T0 - 1.5), s.T0, f => f); bool away = s.Holder >= 5; Assert.Equal(away ? -1 : 1, m.Crowd.SwayEnd); if (away) { theirs++; Assert.True(m.Crowd.Swaying > 40, $"{m.Crowd.Swaying}"); if (!pic) { pic = true; Save(m.Frame, "freethrow", 2); } } else { ours++; Assert.Equal(0, m.Crowd.Swaying); }
            Run(m, c, s.T1 + 0.9, s.T1 + 1, f => f);
        }
        _out.WriteLine($"{theirs} free throws by the visitors, {ours} by the home side"); Assert.True(theirs > 5 && ours > 5);
        // On a neutral floor the end behind each basket is the shooters' own.
        m = Match(College() with { Split = true, AwayShare = 0.45 }); foreach (var c in Game().Where(c => c.Ball.Any(b => b.FreeThrow)).Take(10)) { var s = c.Ball.First(b => b.FreeThrow); Run(m, c, Math.Max(0, s.T0 - 1.5), s.T0, f => f); Assert.Equal(0, m.Crowd.Swaying); }
    }

    [Fact]
    public void Phone_lights_come_out_at_a_late_stoppage_and_the_banner_only_at_the_start()
    {
        var m = Match(College(banner: "BEAT|CARDINALS")); var game = Game(); int last = game[0].Input.Periods; var stop = game.First(c => c.HuddleAt is > 0 && c.Input.Events.Count > 0 && c.Input.Events[0].Period == last && c.HornAt == null); double at = stop.HuddleAt!.Value;
        Run(m, game[0], 0, 0.8, f => f); Assert.InRange(m.Crowd.Hangs, 0.2, 0.9); Assert.True(m.Crowd.Singing); Save(m.Frame, "banner-half");
        for (int i = 0; m.RealClock < 6; i++) Run(m, game[i], 0, game[i].Length, f => f); Assert.Equal(1, m.Crowd.Hangs); Save(m.Frame, "banner", 2);
        Run(m, stop, at, at + 3, f => f with { HomeScore = 60, AwayScore = 40, Clock = 100 }); Assert.Equal((0, 0), (m.Crowd.Lamps, m.Crowd.Hangs));
        Run(m, stop, at, at + 3, f => f with { HomeScore = 60, AwayScore = 58, Clock = 100 }); Assert.Equal(1, m.Crowd.Lamps); Assert.InRange(m.Crowd.Lit, 150, 500); Save(m.Frame, "lamps");
        // The trip after the timeout is in the same script: once the ball is in play they are put away.
        double live = stop.InboundCaught is { } got && got > at ? got : at + PossessionChoreographer.HuddleHold; Run(m, stop, at + 3, live + 1.2, f => f with { HomeScore = 60, AwayScore = 58, Clock = 100 }); Assert.Equal(0, m.Crowd.Lamps);
        // At a high speed the first trips are through in no time: the banner is taken up, not cut off; stepped past, it is gone.
        m = Match(College(banner: "BEAT|CARDINALS")); m.Pace = 16; var hung = new List<double>(); foreach (var c in game.Take(12)) Run(m, c, 0, c.Length, f => f, _ => hung.Add(m.Crowd.Hangs)); Assert.True(hung.Max() > 0.9 && hung[^1] == 0); Assert.All(hung.Zip(hung.Skip(1)), x => Assert.True(x.First - x.Second < 0.2, $"{x}"));
        m = Match(College(banner: "BEAT|CARDINALS")); Run(m, game[0], 0, 3, f => f); m.Draw(game[20].Sample(game[20].Length)); Assert.Equal(0, m.Crowd.Hangs);
        // (A view opened again in the second half doesn't unroll it.)
        m = Match(College(banner: "BEAT|CARDINALS")); Run(m, game[40], 0, 3, f => f); Assert.Equal(0, m.Crowd.Hangs);
    }

    [Fact]
    public void Students_storm_the_floor_after_an_upset_and_never_before_the_horn()
    {
        var end = Game().Last(c => c.HornAt != null); double horn = end.HornAt!.Value; var people = new CourtPeople { End = end.Input.Events[^1] }; ChoreoFrame Win(ChoreoFrame f) => f with { HomeScore = 71, AwayScore = 68 };
        var m = Match(College(upset: true)); m.People = people; Run(m, end, Math.Max(0, horn - 5), horn, f => Win(f), _ => Assert.Equal(0, m.Crowd.OnTheFloor)); int before = m.Arena.Fans.Count(f => f.Gone); Assert.Equal(0, before);
        for (int k = 0; k < 7; k++) { Run(m, end, horn + k * 0.7, horn + (k + 1) * 0.7, f => Win(f) with { Time = f.Time }); if (k is 1 or 3) Save(m.Frame, $"storm-{k}", 2); }
        // The probe's script ends a second and a half after the horn; the page's goes on for the calls.
        for (double t = end.Length; t < horn + 6; t += 0.05) m.Draw(Win(end.Sample(end.Length)) with { Time = t }); int on = m.Crowd.OnTheFloor; Save(m.Frame, "storm", 2);
        var spots = Enumerable.Range(0, on).Select(i => m.Crowd.Place(i)).ToList(); _out.WriteLine($"{on} on the floor, {spots.Count(p => p.There)} there 6 s after the horn"); Assert.InRange(on, 40, PixelCrowd.StormMost); Assert.All(spots, p => Assert.True(p.There && p.X > PixelArena.X0 && p.X < PixelArena.X0 + PixelArena.CourtW && p.Y > PixelArena.Y0 && p.Y < PixelArena.Y0 + PixelArena.CourtH));
        Assert.Equal(on, m.Arena.Fans.Count(f => f.Gone)); Assert.Equal(1, m.Crowd.Up[0]); Assert.Equal(0, m.Crowd.Up[1]);
        // Not when it is lost, not when it was no upset, not at another period's horn.
        foreach (var (night, who, score) in new[] { (College(upset: true), people, (60, 68)), (College(), people, (71, 68)), (College(upset: true), new CourtPeople { End = people.End! with { Period = 9 } }, (71, 68)) })
        { m = Match(night); m.People = who; Run(m, end, horn, end.Length, f => f with { HomeScore = score.Item1, AwayScore = score.Item2 }); Assert.Equal(0, m.Crowd.OnTheFloor); }
        // Stepped straight to the end, they are there already.
        m = Match(College(upset: true)); m.People = people; m.Draw(Win(end.Sample(end.Length)) with { Time = horn + 6 }); Assert.True(m.Crowd.OnTheFloor >= 40);
    }

    /// <summary>Review: the clock runs out with a shot in the air, or a foul to be paid for: nobody moves until it is down.</summary>
    [Fact]
    public void A_shot_in_the_air_or_free_throws_after_the_horn_come_first()
    {
        int shots = 0, lines = 0; double latest = 0;
        for (int seed = 1; seed <= 40 && (shots < 2 || lines < 1); seed++)
        {
            Choreography? end = null; MovementProbe.Play(seed, c => { if (c.HornAt != null) end = c; }, stoppages: true, rules: Rules.College, farBenches: true); double horn = end!.HornAt!.Value; var after = end.Moments.Where(x => x.T > horn + 0.1 && x.E.Kind is PlayKind.Shot or PlayKind.FreeThrow && x.T > horn + 0.1).ToList(); if (after.Count == 0) continue;
            if (after.Any(x => x.E.Kind == PlayKind.FreeThrow)) lines++; else shots++; double down = after.Max(x => x.T); latest = Math.Max(latest, down - horn);
            var m = Match(College(upset: true)); m.People = new CourtPeople { End = end.Input.Events[^1] }; Run(m, end, horn - 1, down, f => f with { HomeScore = 71, AwayScore = 70 }, _ => Assert.Equal(0, m.Crowd.OnTheFloor));
            Run(m, end, down + 0.05, end.Length + 0.05, f => f with { HomeScore = 71, AwayScore = 70 }); Assert.True(m.Crowd.OnTheFloor > 10, $"seed {seed}: {m.Crowd.OnTheFloor}");
        }
        _out.WriteLine($"{shots} endings with a shot in the air, {lines} with free throws, the last down {latest:0.0} s after the horn"); Assert.True(shots >= 2);
    }

    [Fact]
    public void Each_costume_is_its_own_and_stays_in_the_students_end()
    {
        var all = new PixelCanvas(3 * 330, 250); int i = 0; var c0 = Game().First(c => c.Length > 6);
        foreach (var n in new[] { StudentNight.Beach, StudentNight.Neon, StudentNight.OldSchool })
        {
            var m = Match(College(n)); Run(m, c0, 0, 3, f => f with { HomeScore = 30, AwayScore = 28, Clock = 500 }); var cut = new PixelCanvas(110, 240); cut.Blit(m.Frame, -80, -110); for (int y = 0; y < 240; y++) for (int x = 0; x < 330; x++) all.Set(i * 330 + x, y, x < 110 ? cut.Get(x, y) : 0);
            int k = 0; foreach (var f in m.Arena.Fans.Where(f => f.Costume == n).Take(30)) { var who = f.OnHisFeet(k % 3 == 0 ? Seat.Side : k % 3 == 1 ? Seat.Facing : Seat.Away); who.DrawAt(all, i * 330 + 130 + k % 7 * 28, 48 + k / 7 * 48, k % 5 == 0 ? FanMood.Cheer : k % 5 == 1 ? FanMood.Clap : k % 5 == 2 && k % 3 == 0 ? FanMood.Sway : FanMood.Sit, k % 2 == 0, 0, false); k++; }
            Assert.All(m.Arena.Fans.Where(f => f.Costume != StudentNight.None), f => Assert.True(f.Home && f.Standing && f.X < PixelArena.X0)); Assert.True(m.Arena.Fans.Count(f => f.Costume == n) > 50); i++;
        }
        Save(all, "costumes", 3);
        // Everybody in the house draws in each mood, seated, up and from each side.
        var h = Match(College()).Arena.Fans; foreach (var mood in Enum.GetValues<FanMood>()) foreach (bool up in new[] { false, true }) foreach (var seat in h.GroupBy(f => f.Row >= PixelArena.NearRow ? 0 : f.Y > 100 ? 1 : 2)) { var c = new PixelCanvas(60, 80); var f = seat.First(x => x.Gear == FanGear.None && !x.Standing || seat.All(y => y.Standing)); f.Draw(c, 30 - f.X, 70 - f.Y, 0, 0, 1, up, mood); Assert.True(c.Px.Count(p => p != 0) > 250); }
    }

    // ---------------------------------------------------------------- on the page, in a career
    /// <summary>Plays a career to the first home night <paramref name="wanted"/> likes and opens that game on its page.</summary>
    private void Night(string school, Func<GameSession, ArenaNight, bool> wanted, string name, Action<GameSession, LiveGameViewModel, PixelCourt, Action<string>> body, int width = 1480, double scale = 1)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true, UiScale = scale });
        try
        {
            // Logic run L5: with no school named, the next weakest when a side's own season has no such night (who is ranked when is the season's luck).
            var sides = school.Length > 0 ? new List<int> { RealWorldData.NewWorld(2026, 2026).World.College!.Programs.First(p => p.City == school).Id } : Weak(); int side = 0, days = 0;
            var s = GameSession.NewGame(2026, sides[0], null);
            bool Good() { if (s.World.College!.GameOn(s.HumanTeam.Id, s.Today) is not { Played: false } g || g.HomeId != s.HumanTeam.Id) return false; var away = s.World.College.Program(g.AwayId)!; return wanted(s, ArenaNight.For(s, s.HumanTeam, away, g, LiveGameViewModel.DressFor(s, s.HumanTeam, away, g))); }
            while (!Good())
            {
                s.AdvanceDay(); if (++days < 200) continue;
                Assert.True(++side < sides.Count, "no such night"); s = GameSession.NewGame(2026, sides[side], null); days = 0;
            }
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = width, Height = 900 }; w.Show(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string what) { Settle(); if (Dir is not { } dir) return; Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width * 2, 1800), new Vector(192, 192)); f.Render(w); f.Save(Path.Combine(dir, $"v8-{name}-{what}-{width}.png")); }
            Settle(); var n = page.PixelNight!; _out.WriteLine($"{name}: {s.Today:MMM d}, {n.AwayCode} at {n.HomeCode}; {n.AwayShare:P1} away ({n.AwayWhy}); students {n.StudentSize:0.00} full, {n.StudentSpirit:0.00} loud; {n.Costume}, banner \"{n.Banner}\", upset {n.Upset}; {string.Join(" / ", n.Signs.Take(4))}");
            var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); page.PixelWhole = true; body(s, page, court, Shot); Assert.Null(PixelCourt.LastRenderError);
            var ms = court.FrameMs.Skip(3).OrderBy(x => x).ToList(); if (ms.Count > 9) _out.WriteLine($"{ms.Count} frames on the page: median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms");
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
    /// <summary>The four weakest sides of Kentucky's conference, weakest first: unranked, with several of the best coming to it.</summary>
    private static List<int> Weak() { var cw = RealWorldData.NewWorld(2026, 2026).World.College!; string conf = cw.ConferenceOf[cw.Programs.First(p => p.City == "Kentucky").Id]; return cw.Programs.Where(p => cw.ConferenceOf[p.Id] == conf).OrderBy(p => p.Roster.Sum(x => x.CurrentAbility)).ThenBy(p => p.Id).Take(4).Select(p => p.Id).ToList(); }
    private static void Paint(PixelCourt court) { for (int i = 0; i < 3; i++) Avalonia.Threading.Dispatcher.UIThread.RunJobs(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)court.Bounds.Width, (int)court.Bounds.Height)); f.Render(court); }

    [AvaloniaTheory]
    [InlineData(1480, 1.0)]
    [InlineData(1280, 1.3)]
    public void A_rivalry_night_unrolls_its_banner_on_the_page(int width, double scale) => Night("Kentucky", (_, n) => n.Rivalry, "rivalry", (_, page, court, shot) =>
    {
        double most = 0; bool free = false; for (int i = 0; i < 200 && page.MatchFrame?.Script?.Input.Index is null or <= 3; i++) { page.Play(0.1); Paint(court); most = Math.Max(most, court.Match!.Crowd.Hangs); if (i == 45) { shot("whole"); page.PixelWhole = false; shot("close"); page.PixelWhole = true; } }
        Assert.Equal(1, most);
        for (int i = 0; i < 24000 && !free; i++) { page.Play(0.15); if (i % 4 != 0) continue; Paint(court); free = court.Match!.Crowd.Swaying > 0; } Assert.True(free); page.Play(0.3); page.PixelWhole = false; shot("freethrow-close"); page.PixelWhole = true; shot("freethrow");
    }, width, scale);

    [AvaloniaFact]
    public void A_costume_night_is_on_the_page() => Night("Gonzaga", (_, n) => n.Costume == StudentNight.Beach, "beach", (_, page, court, shot) => { for (int i = 0; i < 60; i++) { page.Play(0.2); Paint(court); } shot("whole"); Assert.Contains(court.Match!.Arena.Fans, f => f.Costume == StudentNight.Beach); });

    /// <summary>A real home night of an unranked side against one of the top ten, played to its end on the page.</summary>
    [AvaloniaFact]
    public void An_upset_on_the_page_ends_with_the_students_on_the_floor() => Night("", (_, n) => n.Upset, "upset", (s, page, court, shot) =>
    {
        // The home side is given a very good night: the rule is about how it ends, not how likely it was.
        foreach (var p in s.HumanTeam.Roster) foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = 20;
        for (int i = 0; i < 400 && !(page.MatchFrame is { Clock: < 50, Script.Input: { Events: { Count: > 0 } ev } x } && ev[0].Period >= x.Periods); i++) page.StepOne();
        int most = 0; bool before = false; for (int i = 0; i < 6000 && !page.Complete; i++) { page.Play(0.1); Paint(court); int on = court.Match!.Crowd.OnTheFloor; most = Math.Max(most, on); if (on > 0 && !(page.MatchFrame!.Script!.HornAt <= page.MatchFrame.Time)) before = true; }
        _out.WriteLine($"{page.HomeScore}-{page.AwayScore}, {most} students"); Assert.True(page.HomeScore > page.AwayScore); Assert.False(before); Assert.True(most >= 25, $"{most}"); page.HideBreakCommand.Execute(null); shot("whole"); page.PixelWhole = false; shot("close");
    });
}
