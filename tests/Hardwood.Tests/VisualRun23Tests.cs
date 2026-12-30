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

/// <summary>Visual run V23 (`claude/danny-pixel-100-ideas-dec28.md`, group 6: 28, 29, 43, 60, 62, 66): the officials and their signals, a bench with towels, each man's own shot, routine and build.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun23Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun23Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match(CourtMarkings lines = CourtMarkings.Nba) => new(new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), lines, 0xFF007A33, 0xFFF2F4F8)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static List<List<Choreography>>? _games;
    private static List<List<Choreography>> Games() { if (_games != null) return _games; var all = new List<List<Choreography>>(); foreach (int seed in new[] { 3, 5, 8 }) { var g = new List<Choreography>(); MovementProbe.Play(seed, g.Add, stoppages: true, farBenches: true); all.Add(g); } return _games = all; }
    private static IEnumerable<Choreography> Trips() => Games().SelectMany(g => g);

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir == null) return; var px = new int[c.W * k * c.H * k]; for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Get(x / k, y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v23-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static void Cut(PixelCanvas to, PixelCanvas from, double x, double y, int w, int h, int tx, int ty) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) to.Set(tx + i, ty + j, from.Get((int)x - w / 2 + i, (int)y - h + 14 + j)); }

    // ---------------------------------------------------------------- 60: what they signal
    /// <summary>Every signal is about something that happened, one at a time, and every three, foul and lost ball has its own.</summary>
    [Fact]
    public void The_officials_signal_what_happened_and_nothing_else()
    {
        var n = new Dictionary<Act, int>();
        foreach (var c in Trips())
        {
            var calls = PixelOfficials.Calls(c); for (int i = 1; i < calls.Count; i++) Assert.True(calls[i].From >= calls[i - 1].To - 1e-9);
            foreach (var x in calls)
            {
                n[x.Act] = n.GetValueOrDefault(x.Act) + 1; bool Near(PlayKind k, double a, double b, Func<PlayEvent, bool>? and = null) => c.Moments.Any(m => m.E.Kind == k && x.From - m.T >= a - 1e-6 && x.From - m.T <= b + 1e-6 && (and == null || and(m.E)));
                bool three(PlayEvent e) => e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
                switch (x.Act)
                {
                    case Act.TryThree: Assert.Contains(c.Moments, m => m.E.Kind == PlayKind.Shot && three(m.E) && m.T > x.From); break;
                    case Act.Good: Assert.True(Near(PlayKind.Shot, 0, 0.02, e => e.Made && three(e))); break;
                    case Act.Fist: Assert.True(Near(PlayKind.Foul, 0, 0.06)); break;
                    case Act.Count: Assert.True(Near(PlayKind.Foul, 0.6, 0.8)); break;
                    case Act.One: Assert.True(Near(PlayKind.Foul, 1.1, 1.3)); Assert.Single(c.Moments, m => m.E.Kind == PlayKind.FreeThrow && m.T > x.From); break;
                    case Act.Halt: case Act.Way: { double late = x.Act == Act.Halt ? 0.05 : 0.5; Assert.True(Near(PlayKind.Turnover, late, late) || c.OutOfBounds.Any(t => Math.Abs(x.From - t - late) < 1e-6)); if (x.Act == Act.Way) Assert.Equal(c.HomeOffense ? -1 : 1, x.Way); break; }
                    default: Assert.Fail($"{x.Act}"); break;
                }
            }
            Assert.Equal(c.Moments.Count(m => m.E.Kind == PlayKind.Foul), calls.Count(x => x.Act == Act.Fist));
        }
        _out.WriteLine(string.Join(", ", n.Select(x => $"{x.Key} {x.Value}"))); foreach (var a in new[] { Act.TryThree, Act.Good, Act.Fist, Act.Count, Act.One, Act.Halt, Act.Way }) Assert.True(n.GetValueOrDefault(a) > 2, $"{a}");
    }

    // ---------------------------------------------------------------- 62: the crew
    /// <summary>Two in college, three in the pros. The three are where a crew is: one under the basket the ball goes to, one behind the play. Nobody jumps, or runs faster than a man can, or stands on the floor.</summary>
    [Theory]
    [InlineData(CourtMarkings.Nba, 3)] [InlineData(CourtMarkings.Fiba, 3)] [InlineData(CourtMarkings.College, 2)]
    public void The_crew_gets_up_and_down_the_floor(CourtMarkings lines, int count)
    {
        var m = Match(lines); Assert.Equal(count, m.Officials.Count); (double X, double Y)[]? was = null; int frames = 0, set = 0, late = 0; double top = 0;
        foreach (var c in Games()[0].Take(90)) for (double t = 1 / 30.0; t < c.Length; t += 1 / 30.0)
        {
            var f = c.Sample(t); m.Officials.Follow(f, null, frames == 0, 1 / 30.0); var now = m.Officials.Spots.ToArray(); frames++;
            foreach (var (x, y) in now) Assert.False(x > PixelArena.Sx(0) - 2 && x < PixelArena.Sx(94) + 2 && y > PixelArena.Sy(0) && y < PixelArena.Sy(50), "on the floor");
            if (was != null) for (int i = 0; i < now.Length; i++) { double dx = (now[i].X - was[i].X) / PixelArena.FootX, dy = (now[i].Y - was[i].Y) / PixelArena.FootY; top = Math.Max(top, Math.Sqrt(dx * dx + dy * dy) * 30); }
            was = now;
            if (count == 3 && t > 6) { bool right = f.HomeOffense; if (now.Any(p => right ? p.X > PixelArena.Sx(94) : p.X < PixelArena.Sx(0))) set++; else late++; }
        }
        _out.WriteLine($"{frames} frames, top speed {top:0.0} ft/s, under the basket after six seconds {set} of {set + late}"); Assert.True(top < 21); if (count == 3) Assert.True(set > (set + late) * 0.93);
    }

    // ---------------------------------------------------------------- 66: the towels
    /// <summary>The towels go round only when a side scores in a run of eight or more, and only on its own bench; the run is the one the plays say.</summary>
    [Fact]
    public void A_bench_waves_its_towels_on_a_run()
    {
        int waves = 0, scores = 0, quiet = 0; var arena = Match().Arena;
        foreach (var g in Games().Take(2))
        {
            var home = g.SelectMany(x => x.Players[..5]).Distinct().ToList(); var away = g.SelectMany(x => x.Players[5..]).Distinct().ToList(); var m = new PixelMatch(arena, Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55); int run = 0; var shown = new List<PlayEvent>();
            foreach (var c in g)
            {
                typeof(Choreography).GetProperty(nameof(Choreography.Input))!.SetValue(c, c.Input with { Dressed = home.Concat(away).ToList(), HomeDressed = home.ToHashSet() });
                m.People = CourtPeople.None with { Run = run, Counted = shown.ToHashSet() }; bool? whose = null; bool any = false;
                foreach (var (_, e) in c.Moments.Where(x => x.E.Made)) { int pts = e.Kind == PlayKind.FreeThrow ? 1 : e.Kind != PlayKind.Shot ? 0 : e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree ? 3 : 2; if (pts == 0) continue; any = true; if (!e.Home) pts = -pts; run = Math.Sign(run) == Math.Sign(pts) ? run + pts : pts; if (Math.Abs(run) >= GameCalls.FirstRun) { whose = e.Home; scores++; } }
                shown.AddRange(c.Moments.Select(x => x.E)); if (whose == null && (!any || quiet >= 12)) continue; if (whose == null) quiet++;
                (int Home, int Away) most = default; m = new PixelMatch(arena, Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55) { People = m.People };
                for (double t = 0.02; t < c.Length; t += 0.1) { m.Draw(c.Sample(t)); most = (Math.Max(most.Home, m.Benches.Towelling.Home), Math.Max(most.Away, m.Benches.Towelling.Away)); } Assert.Equal(run, m.RunAt(c.Sample(c.Length)));
                if (whose is { } side) { if (waves == 0 && Dir != null) { var pic = new PixelCanvas(PixelArena.W, 150 * 3); double from = c.Moments.Last(x => x.E.Made && x.E.Home == side).T; m = new PixelMatch(arena, Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55) { People = m.People }; for (double t = 0; t < from; t += 0.1) m.Draw(c.Sample(t)); for (int i = 0; i < 3; i++) { for (double t = 0; t <= 0.2; t += 0.05) m.Draw(c.Sample(Math.Min(c.Length, from + 0.05 + i * 0.22 + t))); for (int y = 0; y < 146; y++) for (int x = 0; x < PixelArena.W; x++) pic.Set(x, i * 150 + y, m.Frame.Get(x, y + 40)); } Save(pic, "bench", 2); } Assert.True((side ? most.Home : most.Away) >= 2, $"{most}"); Assert.Equal(0, side ? most.Away : most.Home); waves++; } else Assert.Equal((0, 0), most);
                // (The same trip as the next one begins: its plays are counted by then, and nobody starts again.)
                m.People = CourtPeople.None with { Run = run, Counted = shown.ToHashSet() }; Assert.Equal(run, m.RunAt(c.Sample(c.Length)));
            }
        }
        _out.WriteLine($"{scores} scores in a run, {waves} trips with towels, {quiet} other scoring trips without"); Assert.True(waves > 4 && quiet == 12);
    }

    /// <summary>Two baskets close together: nobody who is up sits down between them. The other side's basket ends it.</summary>
    [Fact]
    public void The_towels_stay_up_through_a_second_basket()
    {
        var g = Games()[0]; var home = g.SelectMany(x => x.Players[..5]).Distinct().ToList(); var away = g.SelectMany(x => x.Players[5..]).Distinct().ToList(); var c = g[3];
        typeof(Choreography).GetProperty(nameof(Choreography.Input))!.SetValue(c, c.Input with { Dressed = home.Concat(away).ToList(), HomeDressed = home.ToHashSet() });
        var b = new PixelBench(Match().Arena, Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55); var to = new PixelCanvas(PixelArena.W, PixelArena.H); var f = c.Sample(1); int Up(double at) { b.Draw(to, f, CourtPeople.None, new HashSet<Player>(), new Dictionary<Player, int>(), new double[2], false, at); Assert.Equal(0, b.Towelling.Away); return b.Towelling.Home; }
        b.Wave(true, 10); int all = Up(10.5); Assert.True(all >= 2); b.Wave(true, 11.9); for (double at = 11.9; at < 14.2; at += 0.05) Assert.Equal(all, Up(at)); Assert.Equal(0, Up(14.4)); b.Wave(true, 20); Assert.Equal(all, Up(20.5)); b.Calm(true); Assert.Equal(0, Up(20.6));
    }

    /// <summary>The officials after a skip and at 8x: nobody is left on the floor, and a signal is still made.</summary>
    [Fact]
    public void The_crew_keeps_up_at_any_speed()
    {
        var m = Match(); int calls = 0; foreach (var c in Games()[1].Take(60)) { var beats = new PixelBeats(c); for (double t = 0.1; t < c.Length; t += 0.27) { m.Officials.Follow(c.Sample(t), beats, c.Input.Index % 7 == 0 && t < 0.2, 0.25); if (m.Officials.Signal != null) calls++; Assert.All(m.Officials.Spots, p => Assert.False(p.X > PixelArena.Sx(0) - 2 && p.X < PixelArena.Sx(94) + 2 && p.Y > PixelArena.Sy(0) && p.Y < PixelArena.Sy(50))); } } Assert.True(calls > 20, $"{calls}");
    }

    // ---------------------------------------------------------------- 28 and 29
    [Fact]
    public void Every_man_has_his_own_shot_and_routine()
    {
        double Share(int cm, ShotForm f) => Enumerable.Range(1, 4000).Count(id => LineRoutine.FormOf(id, cm) == f) / 40.0;
        Assert.InRange(Share(195, ShotForm.Classic), 40, 48); Assert.InRange(Share(195, ShotForm.High), 15, 21); Assert.InRange(Share(213, ShotForm.High), 38, 46); Assert.InRange(Share(213, ShotForm.Low), 5, 11);
        var all = Enumerable.Range(1, 4000).Select(LineRoutine.Of).ToList(); for (int n = 1; n <= 5; n++) Assert.InRange(all.Count(r => r.Dribbles == n), 300, 1500); Assert.All(all, r => Assert.InRange(r.Dribbles, 1, 5)); Assert.InRange(all.Count(r => r.Spin) / 40.0, 20, 40); Assert.InRange(all.Count(r => r.Breath) / 40.0, 28, 48);
        foreach (var f in Enum.GetValues<ShotForm>()) { Assert.Equal(0, PixelForms.Way(f, 0), 6); Assert.Equal(1, PixelForms.Way(f, 1), 6); for (double u = 0; u < 1; u += 0.01) Assert.True(Math.Abs(PixelForms.Way(f, u + 0.01) - PixelForms.Way(f, u)) < 0.05); }
        bool dips = false; for (double u = 0; u < 1; u += 0.01) dips |= PixelForms.Way(ShotForm.Hitch, u + 0.01) < PixelForms.Way(ShotForm.Hitch, u) - 1e-6; Assert.True(dips);
    }

    /// <summary>At the line he bounces it as often as he always does; the flip and the breath come before that, with the ball in his hands; and the flight still ends when the engine says.</summary>
    [Fact]
    public void A_routine_at_the_line_is_his_own()
    {
        int trips = 0, own = 0, spins = 0, breaths = 0, split = 0, andOnes = 0;
        foreach (var c in Trips())
        {
            var beats = new PixelBeats(c); int last = -1;
            foreach (var s in c.Ball)
            {
                if (!s.FreeThrow || s.Holder == last) continue; last = s.Holder; var his = LineRoutine.Of(c.Players[s.Holder].Id); double t = s.T0 - 0.02; while (t > 0 && c.Drawn!.At(t).Holder == s.Holder) t -= 0.02; double whistle = c.Moments.Where(m => m.E.Kind == PlayKind.Foul && m.T < s.T0).Select(m => m.T).DefaultIfEmpty(0).Max();
                int n = c.Drawn!.Bounces.Count(b => b.Holder == s.Holder && b.T > Math.Max(Math.Max(t, whistle + 0.1), c.Drawn.Approaches.Where(a => a.Slot == s.Holder && a.T < s.T0).Select(a => a.T).DefaultIfEmpty(0).Max()) && b.T < s.T0); trips++; bool walked = c.Drawn.Approaches.Any(x => x.Slot == s.Holder && x.T < s.T0); Assert.True(walked ? n == his.Dribbles : n <= his.Dribbles, $"{n} for {his.Dribbles}, {(walked ? "with" : "without")} time"); if (n == his.Dribbles) own++; if (c.Moments.Select((x, i) => i).Any(i => c.Moments[i].E is { Kind: PlayKind.Shot, Made: true } && CrowdCalls.IsAndOne(c.Moments, i))) { andOnes++; }
            }
            foreach (var a in c.Drawn!.Approaches) { split++; var (was, now) = (c.Drawn.At(a.T - 0.01), c.Drawn.At(a.T + 0.01)); Assert.Equal((a.Slot, a.Slot), (was.Holder, now.Holder)); Assert.True(was.Ball.DistanceTo(now.Ball) < 0.6 && Math.Abs(was.Z - now.Z) < 0.12, $"{was} {now} {a} length {c.Length:0.0}, free throws {string.Join(' ', c.Ball.Where(x => x.FreeThrow).Select(x => x.T0))}"); }
            foreach (var b in beats.All.Where(b => b.Act is Act.Twirl or Act.Breathe))
            {
                var his = LineRoutine.Of(c.Players[b.Slot].Id); Assert.True(b.Act == Act.Twirl ? his.Spin : his.Breath); if (b.Act == Act.Twirl) spins++; else breaths++;
                for (double t = b.From + 0.02; t < b.To; t += 0.05) { Assert.Equal(b.Slot, c.Drawn!.At(t).Holder); Assert.False(beats.Dribbles(b.Slot, t) && t < b.To - 0.2); } Assert.Contains(c.Ball, s => s.FreeThrow && s.Holder == b.Slot && s.T0 > b.To);
            }
        }
        _out.WriteLine($"{trips} trips to the line, his own number {own}; {spins} flips, {breaths} breaths; {split} walked up dribbling first; {andOnes} and-ones"); Assert.True(split > 20 && andOnes > 2); Assert.True(trips > 40 && own > trips * 0.85 && spins >= 6 && breaths >= 6);
    }

    /// <summary>The same and-one, made and then missed and rebounded by the other side: he does the same before both. (Miss it, and his dribble used to say so.)</summary>
    [Fact]
    public void Nothing_at_the_line_tells_the_result_before_the_shot()
    {
        int n = 0;
        foreach (var c in Trips())
        {
            var ev = c.Input.Events; int i = Enumerable.Range(0, ev.Count).FirstOrDefault(k => ev[k].Kind == PlayKind.FreeThrow, -1); if (i < 2 || ev.Count(e => e.Kind == PlayKind.FreeThrow) != 1 || !ev[i].Made || ev[i - 2] is not { Kind: PlayKind.Shot, Made: true }) continue;
            var e = ev[i]; var miss = e with { Made = false, HomeScore = e.HomeScore - (e.Home ? 1 : 0), AwayScore = e.AwayScore - (e.Home ? 0 : 1) }; var board = miss with { Kind = PlayKind.DefensiveRebound, Home = !e.Home, Actor = c.Players[e.Home ? 9 : 4] };
            PixelBeats Of(params PlayEvent[] last) => new(PossessionChoreographer.Build(c.Input with { Events = ev.Take(i).Concat(last).ToList() })); var (good, bad) = (Of(e), Of(miss, board)); Assert.Equal(PossessionStart.AfterStop, bad.Script.Next);
            // (Who stands on the lane depends on who rebounds, so the wait can differ by a moment, and a step of the walk with it.)
            int Own(PixelBeats b) { double up = b.Script.Ball.First(x => x.FreeThrow).T0, own = b.Script.Drawn!.Approaches.Select(x => x.T).DefaultIfEmpty(-1).Last(); return own < 0 ? -1 : b.Script.Drawn.Bounces.Count(x => x.T > own && x.T < up); } Assert.Equal(Own(good), Own(bad)); Assert.True(Own(bad) >= 1); Assert.Equal(good.All.Count(b => b.Act is Act.Twirl or Act.Breathe), bad.All.Count(b => b.Act is Act.Twirl or Act.Breathe)); n++;
        }
        _out.WriteLine($"{n} and-ones, each made and missed"); Assert.True(n > 2, $"{n}");
    }

    /// <summary>The ball never jumps in the picture: from the gather through the release, whatever his form (and through a flip).</summary>
    [Fact]
    public void The_ball_does_not_jump_in_any_form()
    {
        var m = Match(); var seen = new Dictionary<ShotForm, int>(); double worst = 0; string at = ""; int flips = 0;
        foreach (var c in Trips())
        {
            foreach (var b in new PixelBeats(c).All.Where(b => b.Act is Act.Shoot or Act.Twirl).ToList())
            {
                var form = LineRoutine.FormOf(c.Players[b.Slot]); if (b.Act == Act.Twirl ? flips++ >= 6 : (seen[form] = seen.GetValueOrDefault(form) + 1) > 12) continue; (double X, double Y)? was = null;
                for (double t = Math.Max(0, b.From - 0.1); t < Math.Min(c.Length, b.To + 0.1); t += 1 / 60.0) { m.Draw(c.Sample(t)); if (was is { } w && Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) is var d && d > worst) (worst, at) = (d, $"{b.Act} {form} {t - b.At:0.00} s from it"); was = m.BallAt; }
            }
        }
        _out.WriteLine($"{string.Join(", ", seen)}; the most in a sixtieth of a second {worst:0.0} px, {at}"); Assert.Equal(4, seen.Count); Assert.True(worst < 9, $"{worst} {at}");
    }

    // ---------------------------------------------------------------- 43: builds
    /// <summary>His arms are as long as the game says they are; wide and sloping shoulders and big calves are on some men, always the same ones; nobody in stripes or a suit has any of it, and his card's key doesn't change.</summary>
    [Fact]
    public void Bodies_differ_by_more_than_height_and_weight()
    {
        var men = RealWorldData.NewWorld(2026, 2026).League.Teams.SelectMany(t => t.Roster).ToList(); var looks = men.Select(p => PlayerLook.Of(p, Day)).ToList(); for (int i = 0; i < men.Count; i++) Assert.Equal(men[i].WingspanCm - men[i].HeightCm, looks[i].Span);
        double Of(Func<PlayerLook, bool> what) => looks.Count(what) * 100.0 / looks.Count; _out.WriteLine($"{looks.Count} men: long arms {Of(l => l.Arms > 0):0}% (very long {Of(l => l.Arms > 1):0}%), short {Of(l => l.Arms < 0):0}%, wide shoulders {Of(l => l.Shoulders > 0):0}%, sloping {Of(l => l.Shoulders < 0):0}%, big calves {Of(l => l.BigCalves):0}%, none of these {Of(l => l is { Arms: 0, Shoulders: 0, BigCalves: false }):0}%");
        Assert.InRange(Of(l => l.Arms > 0), 5, 35); Assert.InRange(Of(l => l.Arms < 0), 2, 20); Assert.InRange(Of(l => l.Shoulders > 0), 14, 32); Assert.InRange(Of(l => l.Shoulders < 0), 7, 24); Assert.InRange(Of(l => l.BigCalves), 10, 28);
        uint[] Draw(PlayerLook l, PixelKit kit, Act a) { var c = new PixelCanvas(64, 76); new PixelMan(l, kit, 7).Draw(c, 32, 62, new Pose(a, 0, 0, 0, 0, 0, 1), 0); return c.Px; }
        var plain = looks.First(l => l is { Arms: 0, Shoulders: 0, BigCalves: false }); var longer = plain with { Span = 22 }; Assert.False(Draw(plain, Green, Act.Guard).AsSpan().SequenceEqual(Draw(longer, Green, Act.Guard))); Assert.Equal(plain.Key, longer.Key);
        foreach (var kit in new[] { new PixelKit(0xFFF2EFEA, 0xFF24202E, 0xFF24202E, Stripes: true), new PixelKit(0xFF2A2E3E, 0xFFBA9653, 0xFF24202E, Suit: true) }) Assert.True(Draw(plain, kit, Act.Guard).AsSpan().SequenceEqual(Draw(longer, kit, Act.Guard)));
        if (Dir == null) return; var sheet = new PixelCanvas(9 * 44, 130); sheet.Rect(0, 0, sheet.W, sheet.H, 0xFFC99A5E); var few = new[] { plain, longer, plain with { Span = 3 }, looks.First(l => l is { Shoulders: 1, Arms: 0 }), looks.First(l => l is { Shoulders: -1, Arms: 0 }), looks.First(l => l is { BigCalves: true, Tights: 0, Shoulders: 0 }), looks.First(l => l is { Shoulders: 1, BigCalves: true }), looks.OrderByDescending(l => l.Span).First(), looks.OrderBy(l => l.Span).First() };
        for (int i = 0; i < few.Length; i++) foreach (var (a, y) in new[] { (Act.Idle, 58), (Act.Guard, 122) }) new PixelMan(few[i], Green, 10 + i).Draw(sheet, 22 + i * 44, y, new Pose(a, 0, 0, 0, 0, 0, 1), 0); Save(sheet, "builds", 4);
    }

    /// <summary>A paused picture drawn again is the same picture, in trips with a whistle.</summary>
    [Fact]
    public void A_picture_drawn_twice_is_the_same()
    {
        var m = Match(); int n = 0; foreach (var c in Games()[1].Where(c => c.Moments.Any(x => x.E.Kind is PlayKind.Foul or PlayKind.Turnover)).Take(14)) for (double t = 0; t < c.Length; t += 0.2) { var f = c.Sample(t); m.Draw(f); var px = m.Frame.Px.ToArray(); m.Draw(f); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{c.Input.Index} {t:0.0}"); n++; } Assert.True(n > 200);
    }

    // ---------------------------------------------------------------- for looking at
    [Fact]
    public void Look()
    {
        if (Dir == null) return; var m = Match(); m.Marks.Show = 0; var got = new Dictionary<string, int>(); const int w = 110, h = 92;
        void Strip(Choreography c, double from, double to, Func<(double X, double Y)> on, string name, int n = 8) { var s = new PixelCanvas(w * n, h); for (int i = 0; i < n; i++) { double end = from + (to - from) * i / (n - 1); for (double t = Math.Max(0, i == 0 ? end - 1.5 : from + (to - from) * (i - 1) / (n - 1)); t <= end + 1e-9; t += 1 / 60.0) m.Draw(c.Sample(Math.Min(c.Length, t))); var (x, y) = on(); Cut(s, m.Frame, x, y, w - 2, h, i * w, 0); } Save(s, name, 2); }
        foreach (var c in Trips())
        {
            foreach (var x in PixelOfficials.Calls(c)) { string k = x.Act.ToString(); if (got.GetValueOrDefault(k) >= 3) continue; got[k] = got.GetValueOrDefault(k) + 1; Strip(c, x.From + 0.05, x.To - 0.02, () => m.Officials.Signal is { } s ? m.Officials.Spots.ElementAt(s.Who) : (0, 0), $"call-{k}-{got[k]}", 4); }
            foreach (var b in new PixelBeats(c).All) { if (b.Act is not (Act.Shoot or Act.Twirl or Act.Breathe)) continue; string k = b.Act == Act.Shoot ? $"{LineRoutine.FormOf(c.Players[b.Slot])}" : b.Act.ToString(); if (got.GetValueOrDefault(k) >= 3) continue; got[k] = got.GetValueOrDefault(k) + 1; Strip(c, b.Act == Act.Shoot ? b.At - 0.42 : b.From, b.Act == Act.Shoot ? b.At + 0.3 : b.To, () => m.Feet[b.Slot], $"form-{k}-{got[k]}"); }
        }
        var sheet = new PixelCanvas(8 * 60, 70); sheet.Rect(0, 0, sheet.W, sheet.H, 0xFFC99A5E); for (int i = 0; i < 8; i++) new PixelMan(PlayerLook.Of(100 + i, Ethnicity.African, 25, 200, 98), i % 2 == 0 ? Green : White, 10 + i).Draw(sheet, 30 + i * 60, 62, new Pose(Act.Whirl, 0, 0, 0, 0, 0, 1) { Jacket = i % 3 == 0 ? 1 : 0 }, i * 0.11); Save(sheet, "towels", 3);
    }

    /// <summary>For looking at, only when asked: a real game on the page, both cameras, at the first of each. HW_CREW: a club's abbreviation or name, then ":" and a month and day to play to (BOS:12-05).</summary>
    [AvaloniaFact]
    public void A_real_game_with_its_crew()
    {
        if (Environment.GetEnvironmentVariable("HW_CREW") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v23-page-{club.ToLowerInvariant().Replace(' ', '-')}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 30_000 && !page.Complete && got.Count < 9; steps++)
            {
                page.Play(0.05); if (page.Complete) break; b.Render(court); if (court.Match is not { } m) continue; if (m.Officials.Signal is { } sig && sig.Act is Act.Good or Act.Fist or Act.One or Act.Way && !got.Contains(sig.Act.ToString())) { for (int k = 0; k < 6; k++) { page.Play(0.05); b.Render(court); } if (m.Officials.Signal?.Act == sig.Act) Shot(sig.Act.ToString()); }
                if (m.Benches.Waving > 3) Shot("towels"); foreach (var a in new[] { Act.Twirl, Act.Breathe }) if (m.Acts.Contains(a) && !got.Contains(a.ToString())) { for (int k = 0; k < 5; k++) { page.Play(0.05); b.Render(court); } Shot(a.ToString()); } if (steps > 150 && m.BallAt.X > 640) Shot("play");
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps, {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
