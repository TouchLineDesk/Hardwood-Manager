using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Views;
using Hardwood.Desktop.ViewModels;
using Hardwood.Core.Engine;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.College;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V3 (`claude/danny-pixel-match-view-dec25.md`, PVM): how the pixel men move. Poses only: where a man is stays the simulation's.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun3Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun3Tests(ITestOutputHelper output) => _out = output;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static PixelMatch Match(Choreography c, ArenaDress? dress = null) => new(
        new PixelArena(PixelCourt.House(dress ?? new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)),
        PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    /// <summary>A career's own home game as a film, for looking at. With HW_FILM_DIR set, HW_FILM_SECONDS of it from HW_FILM_FROM (seconds of play) are written as raw 430 x 280 BGRA frames, 30 a second, the camera on the ball,
    /// with a line for each frame (where everybody is, his pose and how he moves). HW_FILM_CLUB is a club's abbreviation or a college's town.</summary>
    [AvaloniaFact]
    public void Film()
    {
        if (Environment.GetEnvironmentVariable("HW_FILM_DIR") is not { Length: > 0 } dir) return;
        double Read(string name, double or) => double.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : or;
        double from = Read("HW_FILM_FROM", 20), secs = Read("HW_FILM_SECONDS", 60); string club = Environment.GetEnvironmentVariable("HW_FILM_CLUB") is { Length: > 0 } n ? n : "BOS";
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var l = RealWorldData.NewWorld(2026, 2026); int id = l.League.Teams.FirstOrDefault(t => t.Abbreviation == club)?.Id ?? l.World.College!.Programs.First(p => p.City == club).Id;
            var s = GameSession.NewGame(2026, id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); vm.AttachSession(s);
            var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
            w.CaptureRenderedFrame()?.Dispose(); var m = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch").Match!;
            const int W = 430, H = 280; double cam = double.NaN; var bytes = new byte[W * H * 4]; Directory.CreateDirectory(dir); int k = 0; Choreography? trip = null;
            using var f = File.Create(Path.Combine(dir, "film.bgra")); using var log = new StreamWriter(Path.Combine(dir, "film.txt")); using var at = new StreamWriter(Path.Combine(dir, "film.csv"));
            for (int i = 0; i < (from + secs) * 30; i++)
            {
                page.Play(1 / 30.0); if (page.MatchFrame is not { } fr) continue;
                var p = page.Moment is { } show ? m.Draw(fr, show, page.MomentAt) : m.Draw(fr); double want = Math.Clamp((m.Focus ?? m.BallAt.X + (fr.HomeOffense ? 40 : -40)) - W / 2.0, 100, PixelArena.W - W - 100); cam = double.IsNaN(cam) ? want : cam + (want - cam) * 0.083;
                if (i < from * 30) continue;
                if (!ReferenceEquals(trip, fr.Script)) { trip = fr.Script; if (trip != null) log.WriteLine($"frame {k}: " + string.Join("; ", trip.Moments.Select(e => FormattableString.Invariant($"{k + (e.T - fr.Time) * 30:0} {e.E.Kind} {(e.E.Kind == PlayKind.Shot ? e.E.Zone + (e.E.Made ? " in" : " out") : "")}")))); }
                int x0 = (int)cam, y0 = 68; for (int y = 0; y < H; y++) Buffer.BlockCopy(p.Px, ((y0 + y) * p.W + x0) * 4, bytes, y * W * 4, W * 4);
                f.Write(bytes); at.WriteLine(FormattableString.Invariant($"{k++},0,{fr.Time:0.00},{string.Join(",", Enumerable.Range(0, 10).Select(q => FormattableString.Invariant($"{m.Feet[q].X - x0:0},{m.Feet[q].Y - y0:0},{m.Acts[q]},{m.Poses[q].Gait?.Kind}")))}"));
            }
            Assert.Null(PixelCourt.LastRenderError);
        }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>One game's worth of moving men (every twelfth trip at 30 frames a second): a foot that is down stays put, he is never stretched, his hands and his turns run on instead of popping.</summary>
    [Fact]
    public void Feet_stay_where_they_are_put_and_nobody_flickers()
    {
        PixelMatch? m = null; int trip = 0, frames = 0, swings = 0, against = 0, flips = 0, blinks = 0, turns = 0, changes = 0, pops = 0, stretched = 0; double secs = 0, ran = 0, slid = 0, worst = 0, reach = 0;
        var side = new int[10]; var before = new int[10]; var turned = new double[10]; var act = new Act[10]; var acted = new double[10]; var gaits = new int[7];
        var foot = new (double X, double Y, bool Down)[20]; var hands = new (double X, double Y)[20]; var feet = new (double X, double Y)[10];
        MovementProbe.Play(3, c =>
        {
            m ??= Match(c); if (trip++ % 12 != 0) return;
            for (int i = 0; i < 10; i++) (side[i], turned[i], acted[i]) = (-1, -9, -9);
            for (double t = 0; t < c.Length; t += 1 / 30.0)
            {
                m.Draw(c.Sample(t)); secs += 1 / 30.0; frames++;
                for (int i = 0; i < 10; i++)
                {
                    var p = m.Poses[i]; var g = p.Gait!; int s = PixelMan.IsSide(p.FaceX, p.FaceY) ? p.FaceX < 0 ? 0 : 1 : p.FaceY < 0 ? 2 : 3; gaits[(int)g.Kind]++;
                    bool first = side[i] < 0;
                    for (int k = 0; k < 2; k++)
                    {
                        var (ox, oy, lift, down) = g.At(k); var now = (X: m.Feet[i].X + ox, Y: m.Feet[i].Y + oy, down); var was = foot[i * 2 + k]; foot[i * 2 + k] = now;
                        reach = Math.Max(reach, Math.Sqrt(ox * ox + oy * oy)); if (Math.Sqrt(ox * ox + oy * oy) > 14) stretched++;
                        Assert.True(lift >= 0 && (!down || lift == 0));
                        if (!first && down && was.Down) slid += Math.Sqrt(Math.Pow((now.X - was.X) / PixelArena.FootX, 2) + Math.Pow((now.Y - was.Y) / PixelArena.FootY, 2));
                    }
                    if (!first) ran += Math.Sqrt(Math.Pow((m.Feet[i].X - feet[i].X) / PixelArena.FootX, 2) + Math.Pow((m.Feet[i].Y - feet[i].Y) / PixelArena.FootY, 2));
                    feet[i] = m.Feet[i];
                    var (l, r) = m.HandsOf(c.Players[i]);
                    // Running, his arms go against his legs: the hand on a side is back (or low) while the foot on it is forward.
                    if (p.Act == Act.Idle && g.Kind is Gait.Walk or Gait.Jog or Gait.Run or Gait.Sprint && g.Speed > 5 && Math.Abs(g.Swing) > 0.6)
                    { double hand = s < 2 ? (r.X - l.X) * Math.Sign(p.FaceX) : r.Y - l.Y; if (Math.Abs(hand) > 1.5) { swings++; if (hand * g.Swing < 0) against++; } }
                    foreach (var (k, h) in new[] { (0, l), (1, r) })
                    {
                        double d = Math.Sqrt(Math.Pow(h.X - hands[i * 2 + k].X, 2) + Math.Pow(h.Y - hands[i * 2 + k].Y, 2)); hands[i * 2 + k] = h;
                        if (!first && p.Ball == null) { worst = Math.Max(worst, d); if (d > 11) pops++; }
                    }
                    if (first) { side[i] = before[i] = s; act[i] = p.Act; continue; }
                    if (s != side[i]) { turns++; if (s == before[i] && t - turned[i] < 0.35) flips++; (before[i], side[i], turned[i]) = (side[i], s, t); }
                    if (p.Act != act[i]) { changes++; if (t - acted[i] < 0.12) blinks++; (act[i], acted[i]) = (p.Act, t); }
                }
            }
        }, stoppages: true);
        double man = secs * 10 / 60;
        _out.WriteLine($"{secs:0} s: a man turns {turns / man:0.0} times a minute, {flips / man:0.00} undone within 0.35 s; changes pose {changes / man:0.0}, {blinks / man:0.00} of them held under 0.12 s");
        _out.WriteLine($"feet on the floor slid {slid:0.0} ft while the men covered {ran:0} ft; furthest foot {reach:0.0} px, {stretched} over 14; a free hand moved at most {worst:0.0} px in a thirtieth of a second, {pops} over 11");
        _out.WriteLine("time: " + string.Join(", ", Enum.GetValues<Gait>().Select(k => $"{k} {100.0 * gaits[(int)k] / (frames * 10):0.0}%")));
        Assert.True(slid < ran * 0.01, $"{slid:0.0} ft slid of {ran:0}");
        Assert.True(flips / man < 3 && blinks / man < 1, $"{flips / man:0.00} turns undone, {blinks / man:0.00} blinks a man a minute");
        _out.WriteLine($"arms against the legs in {against} of {swings} strides jumped at");
        Assert.True(swings > 500 && against > swings * 0.85, $"{against} of {swings}");
        Assert.Equal(0, stretched);
        Assert.True(pops < 30, $"{pops} jumping hands of {frames} frames");
        Assert.All(gaits, n => Assert.True(n > 0));
    }

    [Fact]
    public void How_he_moves_follows_his_speed_and_the_way_he_faces()
    {
        Assert.Equal((Gait.Stand, Gait.Walk, Gait.Jog, Gait.Run, Gait.Sprint), (PixelGait.Of(0.3, 1), PixelGait.Of(4, 1), PixelGait.Of(8, 1), PixelGait.Of(13, 1), PixelGait.Of(19, 1)));
        Assert.Equal((Gait.Back, Gait.Slide, Gait.Sprint), (PixelGait.Of(8, -1), PixelGait.Of(8, 0), PixelGait.Of(19, 0)));
        // A man running along the floor: he lands, holds, lifts. The faster he goes the longer the step, never a foot on the floor for more than a stride can hold.
        foreach (double v in new[] { 4.0, 8, 13, 19 })
        {
            var g = new PixelGait(); double x = 300; int steps = 0; bool was = true;
            for (int i = 0; i < 600; i++) { x += v / 60 * PixelArena.FootX; g.Step(x, 250, v, 0, 0, 0, 1, 0, 1.4, false, false, 1 / 60.0); bool down = g.At(0).Down; if (down && !was) steps++; was = down; }
            double strides = v * 10 / (2 * PixelGait.Stride(PixelGait.Of(v, 1), v).Step);
            Assert.InRange(steps, strides - 2, strides + 2);
        }
        // Stopped, both feet come down under him and stay.
        var s = new PixelGait(); for (int i = 0; i < 60; i++) s.Step(300 + i * 1.3, 250, 13, 0, 0, 0, 1, 0, 1.4, false, false, 1 / 60.0);
        for (int i = 0; i < 60; i++) s.Step(377, 250, 0, 0, 0, 0, 1, 0, 1.4, false, false, 1 / 60.0);
        var at = (s.At(0), s.At(1)); s.Step(377, 250, 0, 0, 0, 0, 1, 0, 1.4, false, false, 1 / 60.0);
        Assert.True(at.Item1.Down && at.Item2.Down && Math.Abs(at.Item1.X) < 4 && Math.Abs(at.Item2.X) < 4); Assert.Equal(at, (s.At(0), s.At(1)));
    }

    /// <summary>Paused, the picture stands still however often it is drawn, with men walking off too; at 8 and 16 times the speed nobody's foot is left behind him.</summary>
    [Fact]
    public void A_paused_game_stands_still_and_every_speed_draws()
    {
        int n = 0, stills = 0, walkers = 0; double furthest = 0; PixelMatch? m = null;
        MovementProbe.Play(4, c =>
        {
            bool off = c.Leaving.Count > 0 && walkers < 3; if (n++ % 25 != 5 && !off) return;
            m ??= Match(c); if (off) walkers++;
            for (double t = 0; t < Math.Min(c.Length, 12); t += 1 / 30.0)
            {
                var one = m.Draw(c.Sample(t)); if ((int)(t * 30) % 17 != 0) continue;
                var px = one.Px.ToArray(); Assert.True(px.AsSpan().SequenceEqual(m.Draw(c.Sample(t)).Px), $"trip {n} at {t:0.00}"); stills++;
            }
            foreach (double step in new[] { 0.133, 0.267, 3 }) for (double t = 0; t < c.Length; t += step)
            {
                var f = c.Sample(t); m.Draw(f);
                for (int i = 0; i < 10; i++)
                {
                    Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6);
                    for (int k = 0; k < 2; k++) { var (x, y, _, _) = m.Poses[i].Gait!.At(k); furthest = Math.Max(furthest, Math.Sqrt(x * x + y * y)); }
                }
            }
        }, stoppages: true);
        _out.WriteLine($"{stills} stills, {walkers} trips with men walking off; furthest foot at 8x and 16x {furthest:0.0} px");
        Assert.True(stills > 50 && walkers > 0); Assert.True(furthest < 14.5, $"{furthest:0.0}");
    }

    [Fact]
    public void The_moments_have_their_poses()
    {
        PixelMatch? m = null; int catches = 0, steals = 0, contests = 0, seals = 0, ready = 0, looks = 0; int trip = 0;
        MovementProbe.Play(3, c =>
        {
            m ??= Match(c); if (trip++ % 3 != 0) return;
            // A pass is thrown as the ball leaves him, the man taking it out of the net included.
            foreach (var b in new PixelBeats(c).All.Where(b => b.Act == Act.Pass && !c.Ball.Any(s => s.Mode == BallMode.Pass && s.T0 == b.At)))
                Assert.True(c.Drawn!.At(b.At - 0.021).Holder == b.Slot && c.Drawn.At(b.At + 0.001).Holder != b.Slot, $"a pass by {b.Slot} at {b.At:0.00}");
            foreach (var s in c.Ball.Where(b => b is { Mode: BallMode.Pass, Holder: >= 0, To: >= 0 } && b.T1 < c.Length && b.T1 - b.T0 > 0.2))
            {
                // The man it goes to has his hands out for it as it arrives.
                for (double t = s.T1 - 0.15; t < s.T1 - 0.04; t += 0.05) m.Draw(c.Sample(t));
                if (m.Acts[s.To] == Act.Catch) catches++; looks++;
            }
            for (double t = 0; t < c.Length; t += 0.25) { m.Draw(c.Sample(t)); if (m.Acts.Contains(Act.Seal)) Assert.True(c.Sample(t).Holder < 0); foreach (var a in m.Acts) { if (a == Act.Reach) steals++; if (a == Act.Contest) contests++; if (a == Act.Seal) seals++; if (a == Act.Ready) ready++; } }
        }, stoppages: true);
        _out.WriteLine($"{catches} of {looks} passes caught with the hands out; seen: reaching for a steal {steals}, a hand up {contests}, holding ground inside {seals}, set at a free throw {ready}");
        Assert.True(catches > looks * 0.8, $"{catches} of {looks}");
        Assert.True(steals > 0 && contests > 0 && seals > 0 && ready > 0);
    }
}
