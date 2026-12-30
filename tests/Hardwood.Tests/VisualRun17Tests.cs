using Avalonia;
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

/// <summary>Visual run V17 (`claude/danny-pixel-100-ideas-dec28.md`, group 1: 8, 10, 33, 35, 45, 46, 48, 50, 58): small touches on the players and the court.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun17Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun17Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly Act[] Said = { Act.Three, Act.Thank, Act.Plead, Act.Five };

    private static PixelArena Arena()
    {
        var h = PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8); return new(h);
    }
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match(PixelArena? arena = null) => new(arena ?? Arena(), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static double FromRim(Choreography c, int slot, double t) => c.PositionOf(slot, t).DistanceTo(new Spot(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25));

    private static List<List<Choreography>>? _games;
    private static List<List<Choreography>> Games() { if (_games != null) return _games; var all = new List<List<Choreography>>(); foreach (int seed in new[] { 3, 5, 8 }) { var g = new List<Choreography>(); MovementProbe.Play(seed, g.Add, stoppages: true, farBenches: true); all.Add(g); } return _games = all; }

    private static void Save(int[] px, int w, int h, string name) { using var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir!); using var f = File.Create(Path.Combine(Dir!, $"v17-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100); }
    /// <summary>For looking at: <paramref name="n"/> moments of a man's gesture side by side, 3 to 1.</summary>
    private static void Strip(PixelMatch m, Choreography c, int slot, double from, double to, string name, int n = 5)
    {
        if (Dir == null) return; const int W = 170, H = 110, K = 3; var px = new int[W * K * n * H * K];
        for (int i = 0; i < n; i++)
        {
            double end = Math.Min(c.Length, from + (to - from) * i / (n - 1)); for (double t = Math.Max(0, end - 0.4); t <= end + 1e-9; t += 1 / 30.0) m.Draw(c.Sample(t)); var pic = m.Draw(c.Sample(end)); int x0 = (int)m.Feet[slot].X - W / 2, y0 = (int)m.Feet[slot].Y - H + 40;
            for (int y = 0; y < H * K; y++) for (int x = 0; x < W * K; x++) px[y * W * K * n + i * W * K + x] = (int)pic.Get(x0 + x / K, y0 + y / K);
        }
        Save(px, W * K * n, H * K, name);
    }

    /// <summary>Each gesture is about what really happened, by the man it happened to, and there are only a few of each a game.</summary>
    [Fact]
    public void Every_gesture_says_what_happened()
    {
        var m = Match(); var seen = Said.ToDictionary(a => a, _ => 0); int assisted = 0, fouls = 0, threes = 0;
        foreach (var c in Games().SelectMany(g => g))
        {
            assisted += c.Moments.Count(x => x.E is { Kind: PlayKind.Shot, Made: true, Other: not null }); fouls += c.Moments.Count(x => x.E.Kind == PlayKind.Foul); threes += c.Moments.Count(x => x.E.Made && x.E.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree);
            foreach (var b in new PixelBeats(c).All.Where(b => Said.Contains(b.Act)).ToList())
            {
                if (seen[b.Act]++ < 3) Strip(m, c, b.Slot, b.From + 0.15, b.To, $"{b.Act}-{seen[b.Act]}");
                var who = c.Players[b.Slot]; var said = c.Moments.Where(x => Math.Abs(x.T - b.At) < 0.06).Select(x => x.E).ToList();
                switch (b.Act)
                {
                    case Act.Three: Assert.Contains(said, e => e.Made && e.Actor == who && e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree); Assert.True(c.Ball.Any(s => s.Mode == BallMode.Shot && s.T1 == b.At && FromRim(c, b.Slot, s.T0) >= PixelGestures.Deep)); break;
                    case Act.Thank: Assert.Contains(said, e => e.Made && e.Actor == who && e.Other == c.Players[b.With]); Assert.Equal(b.Slot / 5, b.With / 5); break;
                    case Act.Plead: Assert.Contains(said, e => e.Kind == PlayKind.Foul && e.Actor == who); break;
                    case Act.Five: Assert.Equal(b.Slot / 5, b.With / 5); Assert.Contains(said, e => e.Kind == PlayKind.FreeThrow); Assert.Contains(c.Ball, s => s.FreeThrow && s.T0 > b.To && (s.Holder == b.Slot || s.Holder == b.With)); break;
                }
                Assert.DoesNotContain(new PixelBeats(c).All, x => x.Act == Act.Cheer && x.Slot == b.Slot && x.At == b.At);
            }
        }
        // (Run 588: 90 → 120. A slap of hands follows the free throws, and these three games have 96.)
        _out.WriteLine($"three games: {string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}"))}; {threes} threes, {assisted} assisted baskets, {fouls} fouls");
        Assert.All(seen.Values, n => Assert.InRange(n, 6, 120)); Assert.InRange(seen[Act.Three] / (double)threes, 0.05, 0.5); Assert.InRange(seen[Act.Thank] / (double)assisted, 0.12, 0.45); Assert.InRange(seen[Act.Plead] / (double)fouls, 0.12, 0.5);
    }

    /// <summary>A trip is over 0.8 s after its basket: the hand stays up into the next one, and doesn't after a skip. Nobody's feet are moved for it.</summary>
    [Fact]
    public void A_gesture_runs_on_into_the_next_trip()
    {
        int over = 0, frames = 0; var arena = Arena();
        foreach (var g in Games()) for (int k = 0; k + 1 < g.Count; k++)
        {
            var (c, next) = (g[k], g[k + 1]); var left = PixelGestures.Next(new PixelBeats(c)); if (left.Count == 0 || next.Input.Index != c.Input.Index + 1) continue;
            var l = left[0]; int slot = Array.IndexOf(next.Players, l.Who); if (slot < 0 || l.At != null && Array.IndexOf(next.Players, l.At) < 0) continue;
            if (over >= 24) break; var m = Match(arena); for (double t = Math.Max(0, c.Length - 0.6); t < c.Length; t += 1 / 30.0) m.Draw(c.Sample(t)); Assert.Equal(l.Beat.Act, m.Acts[l.Beat.Slot]);
            int on = 0; for (double t = 0; t < 1.2; t += 1 / 30.0) { var f = next.Sample(t); m.Draw(f); frames++; if (m.Acts[slot] == l.Beat.Act) { on++; Assert.True(t <= l.Beat.To + 1e-9); } for (int i = 0; i < 10; i++) Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6); }
            if (on > 0) over++;
            var late = Match(arena); late.Draw(c.Sample(0)); late.Draw(next.Sample(0.02)); Assert.NotEqual(l.Beat.Act, late.Acts[slot]);
        }
        _out.WriteLine($"{over} ran on, {frames} frames"); Assert.True(over >= 10, $"{over}");
    }

    /// <summary>A paused picture drawn again is the same picture, in every gesture.</summary>
    [Fact]
    public void A_gesture_drawn_twice_is_the_same_picture()
    {
        var m = Match(); var counts = new Dictionary<Act, int>();
        foreach (var c in Games().SelectMany(g => g)) foreach (var b in new PixelBeats(c).All.Where(b => Said.Contains(b.Act)))
        {
            if (counts.GetValueOrDefault(b.Act) >= 4) continue; counts[b.Act] = counts.GetValueOrDefault(b.Act) + 1;
            for (double t = Math.Max(0, b.From - 0.1); t < Math.Min(c.Length, b.To + 0.1); t += 1 / 15.0) { var f = c.Sample(t); m.Draw(f); var px = m.Frame.Px.ToArray(); m.Draw(f); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{b.Act} at {t - b.At:0.00}"); }
        }
        Assert.Equal(4, counts.Count);
    }

    /// <summary>Nobody pleads after a foul his side needed: behind in the last two minutes, close enough to catch up.</summary>
    [Theory]
    [InlineData(4, 30, 95, 100, true)] [InlineData(4, 100, 90, 100, true)] [InlineData(5, 20, 99, 100, true)] [InlineData(4, 30, 100, 95, false)] [InlineData(4, 30, 100, 100, false)] [InlineData(4, 300, 95, 100, false)] [InlineData(3, 30, 95, 100, false)] [InlineData(4, 30, 70, 100, false)]
    public void A_foul_on_purpose_is_known(int period, double clock, int his, int theirs, bool meant)
    {
        Assert.Equal(meant, PixelGestures.OnPurpose(new PlayEvent(period, clock, PlayKind.Foul, true, null, null, ShotZone.Rim, false, his, theirs), 4)); Assert.Equal(meant, PixelGestures.OnPurpose(new PlayEvent(period, clock, PlayKind.Foul, false, null, null, ShotZone.Rim, false, theirs, his), 4));
    }

    // ---------------------------------------------------------------- the hoop and the ball
    /// <summary>The digits over both boards are red under five seconds and yellow before; the board's edge is lit when the shot clock is out with the shot in the air or the horn has gone, and at no other time.</summary>
    [Fact]
    public void The_shot_clock_turns_red_and_the_edge_lights_at_zero()
    {
        const uint red = 0xFFFF3B30, calm = 0xFFFFD35C; var m = Match(); int reds = 0, calms = 0, outs = 0, horns = 0, dark = 0, hidden = 0; bool pictured = false;
        foreach (var c in Games().SelectMany(g => g)) if (c.HornAt != null) Assert.False(PixelMatch.Expired(c.Sample(c.Length)), $"lit at the break, {c.Length - c.HornAt:0.00} s on");
        foreach (var c in Games().SelectMany(g => g).Where((c, i) => i % 6 == 0 || c.HornAt != null || Enumerable.Range(0, (int)(c.Length * 2)).Any(k => c.ShotClockAt(k / 2.0) is <= 1e-6))) for (double t = 0; t < c.Length; t += 0.5)
        {
            var f = c.Sample(t); var left = c.ShotClockAt(t); bool horn = c.HornAt is { } h && t >= h && t < h + PixelMatch.HornGlow, lit = left is <= 1e-6 && f.Holder < 0 || horn; m.Draw(f); Assert.Equal(lit, PixelMatch.Expired(f));
            foreach (bool right in new[] { false, true })
            {
                int d = right ? 1 : -1, board = PixelCanvas.R(PixelArena.Sx(right ? 88.75 : 5.25) + d * 9), y = PixelCanvas.R(PixelArena.Sy(25)); int Count(int x0, int y0, int w, int hh, uint col) { int n = 0; for (int y1 = y0; y1 < y0 + hh; y1++) for (int x = x0; x < x0 + w; x++) if (m.Frame.Get(x, y1) == col) n++; return n; }
                // (A dunk shakes the hoop by two pixels, and a man in front of the board hides some of it.)
                int digitsRed = Count(board - 6, y - 93, 14, 12, red), digitsCalm = Count(board - 6, y - 93, 14, 12, calm), edge = Count(board - 9, y - 72, 20, 34, red);
                if (left == null) Assert.True(digitsCalm == 0 && (digitsRed == 0 || lit)); else if (left < PixelMatch.Hurry) { Assert.Equal(0, digitsCalm); if (digitsRed > 2) reds++; else hidden++; } else { Assert.Equal(0, digitsRed); if (digitsCalm > 2) calms++; else hidden++; }
                if (lit) { Assert.True(edge > 60, $"{edge} at {t:0.00}"); if (horn) horns++; else outs++; } else { Assert.Equal(0, edge); dark++; }
            }
            if (lit && !pictured && Dir != null) { pictured = true; var px = new int[300 * 4 * 130 * 4]; int x0 = (int)PixelArena.Sx(88.75) - 180; for (int y = 0; y < 520; y++) for (int x = 0; x < 1200; x++) px[y * 1200 + x] = (int)m.Frame.Get(x0 + x / 4, 130 + y / 4); Save(px, 1200, 520, "edge"); }
        }
        _out.WriteLine($"red {reds}, yellow {calms}; the edge lit for the shot clock {outs}, for a horn {horns}, not lit {dark}"); Assert.True(reds > 40 && calms > 200 && outs > 4 && horns > 4 && hidden < (reds + calms) / 20, $"{hidden} hidden");
    }

    /// <summary>The page's own shot clock at nothing reads 0 (it read "-0").</summary>
    [Fact]
    public void The_pages_shot_clock_ends_at_nought() { Assert.Equal("0", LiveGameViewModel.ShotClockWords(0)); Assert.Equal("1", LiveGameViewModel.ShotClockWords(0.4)); Assert.Equal("", LiveGameViewModel.ShotClockWords(null)); }

    /// <summary>Its shadow says how high the ball is: wider and fainter all the way up.</summary>
    [Fact]
    public void The_shadow_spreads_and_fades_as_the_ball_goes_up()
    {
        var was = PixelMatch.ShadowOf(0); for (double up = 5; up <= 75; up += 5) { var now = PixelMatch.ShadowOf(up); Assert.True(now.Wide > was.Wide && now.Dark < was.Dark); was = now; }
        Assert.True(was.Dark > 0.2 && was.Wide < 12); Assert.Equal(was, PixelMatch.ShadowOf(200));
    }

    // ---------------------------------------------------------------- what they wear
    private static HolidayLook On(int month, int day, string country = "USA") => HolidayLook.On(new(month > 8 ? 2026 : 2027, month, day), country)!;

    /// <summary>Shoes and pins for the nights that have them, for the share of men that say so, and nothing on any other.</summary>
    [Fact]
    public void The_night_picks_the_shoes_and_the_pins()
    {
        double Share(NightTheme t) => Enumerable.Range(1, 4000).Count(id => PixelWear.Shoes(t, id, Green) != null) / 40.0; const uint coat = 0xFF2A2E3E;
        foreach (var k in new[] { NightKind.Regular, NightKind.Opener, NightKind.Rivalry, NightKind.WhiteOut, NightKind.BlackOut, NightKind.Cup }) Assert.Equal(0, Share(new(k)));
        Assert.InRange(Share(new(NightKind.Playoffs)), 41, 49); Assert.InRange(Share(new(NightKind.Final)), 61, 69); Assert.InRange(Share(new(NightKind.Regular) { Hats = 0.22 }), 31, 39); Assert.InRange(Share(new(NightKind.Regular) { Hats = 0.6, Day = On(12, 25) }), 56, 64);
        foreach (var k in new[] { NightKind.Regular, NightKind.Opener, NightKind.Rivalry, NightKind.WhiteOut, NightKind.BlackOut, NightKind.Playoffs }) Assert.Null(PixelWear.Pin(new(k), coat));
        Assert.NotNull(PixelWear.Pin(new(NightKind.Cup), coat)); Assert.NotNull(PixelWear.Pin(new(NightKind.Final), coat)); Assert.Null(PixelWear.Shoes(null, 7, Green)); Assert.Null(PixelWear.Pin(null, coat));
        // The day's own pin and shoes go together, also when it falls round a country's Christmas (New Year's Eve in Serbia).
        var eve = new NightTheme(NightKind.Regular) { Hats = 0.22, Day = On(12, 31) }; Assert.False(PixelWear.Pin(eve, coat)!.Px.AsSpan().SequenceEqual(PixelWear.Pin(new(NightKind.Regular) { Hats = 0.22 }, coat)!.Px));
        // Every holiday there is: a pair of two colours, and a pin that shows on any coat.
        int days = 0; foreach (string country in Holidays.Countries) for (var d = new DateOnly(2026, 9, 1); d < new DateOnly(2027, 8, 1); d = d.AddDays(1)) if (HolidayLook.On(d, country) is { } h && NightTheme.Party(h))
        {
            days++; var t = new NightTheme(NightKind.Regular) { Day = h }; for (int id = 1; id < 40; id++) if (PixelWear.Shoes(t, id, Green) is { } s) Assert.NotEqual(s.Upper, s.Sole);
            foreach (uint c in new[] { coat, 0xFFF4F1EA, 0xFFD42A36, 0xFF1F8A4C, 0xFFF2C230, 0xFF24202E }) { var pin = PixelWear.Pin(t, c)!; Assert.Contains(pin.Px, x => x != 0 && PixelKit.Contrast(x, c) >= 1.5); }
        }
        _out.WriteLine($"{days} days"); Assert.True(days > 100);
    }

    /// <summary>The theme of a real fixture carries the day it is played on, and no day of remembrance.</summary>
    [Fact]
    public void A_real_fixture_knows_its_day()
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); int kept = 0, plain = 0, round = 0;
        while (s.Today < new DateOnly(2027, 1, 20))
        {
            if (s.MyGames().FirstOrDefault(g => g.Date == s.Today && !g.Played) is { } g && s.LiveCup == null)
            {
                var (home, away) = g.Home ? (s.HumanTeam, g.Opponent) : (g.Opponent, s.HumanTeam); var t = ArenaNight.For(s, home, away, null, ArenaDress.ForPro(home, away, "NBA")).Theme; var h = s.HolidayOf(g);
                if (t.Day != null) { kept++; Assert.Equal(h, t.Day); Assert.True(NightTheme.Party(t.Day)); } else { plain++; Assert.True(h == null || !NightTheme.Party(h) || t.Kind is NightKind.Cup or NightKind.Final); }
                if (t.Hats > 0) round++;
            }
            s.AdvanceDay();
        }
        _out.WriteLine($"{kept} on a holiday, {round} round Christmas, {plain} others"); Assert.True(round > 2 && plain > 20);
    }

    /// <summary>Tape, a wrist wrap and an ankle brace on a few men, always the same ones; and on whoever plays hurt, where it hurts. An official has none.</summary>
    [Fact]
    public void The_taped_men_are_few_and_stay_the_same()
    {
        var looks = Enumerable.Range(1, 3000).Select(id => PlayerLook.Of(id, Ethnicity.African, 25, 200, 98)).ToList(); double Of(Func<PlayerLook, bool> what) => looks.Count(what) / 30.0;
        _out.WriteLine($"tape {Of(l => l.TapedFingers):0.0}%, wrap {Of(l => l.WristWrap > 0):0.0}%, brace {Of(l => l.AnkleBrace):0.0}%, any {Of(l => l.TapedFingers || l.WristWrap > 0 || l.AnkleBrace):0.0}%");
        Assert.InRange(Of(l => l.TapedFingers), 9, 15); Assert.InRange(Of(l => l.WristWrap > 0), 7, 13); Assert.InRange(Of(l => l.AnkleBrace), 8, 14);
        uint[] Draw(PlayerLook l, PixelKit kit, Knock? sore) { var c = new PixelCanvas(64, 76); new PixelMan(l, kit, 7) { Sore = sore }.Draw(c, 32, 62, new Pose(Act.Idle, 0, 0, 0, 0, 0, 1), 0); return c.Px; }
        var bare = looks.First(l => !l.TapedFingers && l.WristWrap == 0 && !l.AnkleBrace && l.Sleeves == 0); var well = Draw(bare, Green, null);
        Assert.False(well.AsSpan().SequenceEqual(Draw(bare, Green, Knock.Leg))); Assert.False(well.AsSpan().SequenceEqual(Draw(bare, Green, Knock.Arm))); Assert.True(well.AsSpan().SequenceEqual(Draw(bare, Green, Knock.Other)));
        var stripes = new PixelKit(0xFFF2EFEA, 0xFF24202E, 0xFF24202E, Stripes: true); var braced = looks.First(l => l.AnkleBrace && l.TapedFingers); Assert.True(Draw(braced, stripes, null).AsSpan().SequenceEqual(Draw(braced, stripes, Knock.Leg)));
        // Nothing of it is in what his card is drawn from.
        Assert.Equal(bare.Key, (bare with { Gear = braced.Gear }).Key);
        if (Dir == null) return;
        var sheet = new PixelCanvas(8 * 40, 60); sheet.Rect(0, 0, sheet.W, sheet.H, 0xFFC99A5E); var day = new NightTheme(NightKind.Regular) { Hats = 0.6 }; var men = new (PlayerLook L, Knock? S, NightTheme? T, int Id)[] { (looks.First(l => l.TapedFingers && l.Sleeves == 0), null, null, 0), (looks.First(l => l.WristWrap == 2 && l.Sleeves == 0), null, null, 0), (looks.First(l => l.AnkleBrace && l.Tights == 0), null, null, 0), (bare, Knock.Leg, null, 0), (bare, null, day, 1), (bare, null, day, 2), (bare, null, new(NightKind.Final), 3), (bare, null, new(NightKind.Playoffs), 4) };
        for (int i = 0; i < men.Length; i++) { int id = men[i].Id * 100; if (men[i].T != null) while (PixelWear.Shoes(men[i].T, id, Green) == null) id++; new PixelMan(men[i].L, Green, 10 + i) { Sore = men[i].S, NightShoes = PixelWear.Shoes(men[i].T, id, Green) }.Draw(sheet, 20 + i * 40, 54, new Pose(Act.Idle, 0, 0, 0, 0, 0, 1), 0); }
        var px = new int[sheet.W * 5 * sheet.H * 5]; for (int y = 0; y < sheet.H * 5; y++) for (int x = 0; x < sheet.W * 5; x++) px[y * sheet.W * 5 + x] = (int)sheet.Get(x / 5, y / 5); Save(px, sheet.W * 5, sheet.H * 5, "wear");
        var coaches = new PixelCanvas(8 * 40, 60); coaches.Rect(0, 0, coaches.W, coaches.H, 0xFF6A5A80); var nights = new[] { new NightTheme(NightKind.Cup), day }.Concat(new[] { On(11, 26), On(2, 14), On(3, 17), On(10, 31), On(1, 1), On(3, 28) }.Select(h => new NightTheme(NightKind.Regular) { Day = h })).ToList();
        for (int i = 0; i < 8; i++) { uint coat = i % 3 == 2 ? 0xFF007A33 : 0xFF2A2E3E; new PixelMan(looks[i * 7], new PixelKit(coat, 0xFFBA9653, 0xFF24202E, Suit: true, Shorts: 0xFF24202E), -1) { Pin = PixelWear.Pin(nights[i], coat) }.Draw(coaches, 20 + i * 40, 54, new Pose(i % 2 == 0 ? Act.Idle : Act.Screen, 0, 0, 0, 0, 0.1, 1), 0); }
        for (int y = 0; y < sheet.H * 5; y++) for (int x = 0; x < sheet.W * 5; x++) px[y * sheet.W * 5 + x] = (int)coaches.Get(x / 5, y / 5); Save(px, sheet.W * 5, sheet.H * 5, "pins");
    }

    // ---------------------------------------------------------------- on the page
    /// <summary>For looking at, and a check that the first minute of a game draws: a real game on the page, stopped at the first of each gesture and at a lit board. HW_TOUCHES: a club's abbreviation and a month and day to play to (BOS:12-23).</summary>
    [AvaloniaFact]
    public void A_real_game_stopped_at_each()
    {
        var ask = Environment.GetEnvironmentVariable("HW_TOUCHES"); bool look = Dir != null && ask is { Length: > 0 }; string club = look ? ask!.Split(':')[0] : "BOS"; DateOnly? to = look && ask!.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : null;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show();
            var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == club).Id, null); while (to is { } d && s.Today < d || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && (to == null || g.Home))) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null);
            void Shot(string name) { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1480, 900)); f.Render(w); if (look) { Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v17-page-{name}.png")); } }
            Shot("start"); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); var got = new HashSet<string>(); int steps = 0;
            for (; steps < (look ? 9000 : 1500) && !page.Complete && got.Count < 5; steps++)
            {
                page.Play(0.05); if (page.MatchFrame is not { Script: not null } f) continue; using (var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1480, 900))) { if (steps % (look ? 1 : 10) == 0) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); if (court.IsEffectivelyVisible) b.Render(court); } }
                if (!look || court.Match is not { } m) continue;
                foreach (var act in Said) if (Array.IndexOf(m.Acts, act) is >= 0 and var i && got.Add(act.ToString())) { for (int k = 0; k < 6; k++) { page.Play(0.05); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(1480, 900)); b.Render(court); } Shot(act.ToString()); page.PixelWhole = true; Shot(act + "-whole"); page.PixelWhole = false; _out.WriteLine($"{act}: {f.Who[i].Name} at step {steps}"); }
                if (PixelMatch.Expired(f) && got.Add("edge")) { page.PixelWhole = true; Shot("edge-whole"); page.PixelWhole = false; Shot("edge"); }
            }
            _out.WriteLine($"{s.Today}: {steps} steps, {string.Join(", ", got)}; {court.FramesDrawn} frames, {court.FrameMs.DefaultIfEmpty().Average():0.0} ms"); Assert.Null(PixelCourt.LastRenderError); Assert.True(court.FramesDrawn > 100, $"{court.FramesDrawn}");
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
