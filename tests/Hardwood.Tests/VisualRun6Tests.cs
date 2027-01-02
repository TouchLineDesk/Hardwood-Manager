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
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V6 (`claude/danny-pixel-match-view-dec25.md`, PV4): the pixel view draws what the disc view does (names, tiredness, trails, matchups, lanes, shots, the call), by the same rules and at every speed and text size.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun6Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun6Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private const CourtMarks All = CourtMarks.Usual | CourtMarks.Matchups | CourtMarks.Lanes | CourtMarks.Shots;

    private static PixelMatch Match() => new(
        new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)),
        PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    // ---------------------------------------------------------------- the picture by itself
    [Fact]
    public void Names_never_cover_each_other_or_another_man_s_face_and_hold_still()
    {
        var m = Match(); m.Marks.Show = All; int trip = 0, frames = 0, named = 0, hopped = 0, blinks = 0, noHolder = 0; double secs = 0;
        var was = new Dictionary<int, (int Dx, int Dy)>(); var gone = new Dictionary<int, double>();
        MovementProbe.Play(3, c =>
        {
            if (trip++ % 6 != 0) return; was.Clear(); gone.Clear();
            for (double t = 0; t < c.Length; t += 1 / 30.0)
            {
                var f = c.Sample(t); m.Draw(f); frames++; secs += 1 / 30.0; var names = m.Marks.Names; named += names.Count;
                if (f.Holder >= 0 && names.All(n => n.Slot != f.Holder)) noHolder++;
                for (int a = 0; a < names.Count; a++)
                {
                    var x = names[a]; if (x.Slot == f.Holder) continue;
                    foreach (var y in names) if (y.Slot != x.Slot) Assert.False(x.X < y.X + y.W && y.X < x.X + x.W && x.Y < y.Y + y.H && y.Y < x.Y + x.H, $"{x} on {y}");
                    for (int j = 0; j < 10; j++) if (j != x.Slot && f.Holder != j) { double hx = m.Feet[j].X, hy = m.Feet[j].Y - m.Poses[j].Air - 24; Assert.False(m.Acts[j] != Act.Dunk && hx > x.X && hx < x.X + x.W && hy > x.Y && hy < x.Y + x.H, $"{x} on the face of {j}"); }
                    var off = ((int)Math.Round(x.X - m.Feet[x.Slot].X), (int)Math.Round(x.Y - m.Feet[x.Slot].Y));
                    if (was.TryGetValue(x.Slot, out var o) && Math.Abs(o.Dx - off.Item1) + Math.Abs(o.Dy - off.Item2) > 20) hopped++;
                    was[x.Slot] = off;
                }
                for (int i = 0; i < 10; i++) { bool on = names.Any(n => n.Slot == i); if (on && gone.TryGetValue(i, out double g)) { if (t - g < 0.3) blinks++; } if (on) gone.Remove(i); else gone.TryAdd(i, t); }
            }
        }, stoppages: true);
        _out.WriteLine($"{frames} frames: {named / (double)frames:0.0} men named at a time; {hopped / secs:0.00} names a second change sides, {blinks / secs:0.00} go for under 0.3 s and come back");
        Assert.Equal(0, noHolder);
        Assert.True(named >= frames * 7, "too few names"); Assert.True(hopped <= secs * 2 && blinks <= secs * 0.1);
    }

    [Fact]
    public void A_tired_man_has_a_bar_at_the_discs_own_marks_and_only_yours()
    {
        var m = Match(); bool done = false;
        MovementProbe.Play(3, c =>
        {
            if (done) return; done = true; var f = c.Sample(0.5);
            m.Marks.Energy = new Dictionary<Player, double> { [f.Who[0]] = 1, [f.Who[1]] = 0.9, [f.Who[2]] = 0.8, [f.Who[3]] = 0.5, [f.Who[4]] = 0.96 };
            m.Marks.Show = CourtMarks.Tired; m.Draw(f);
            Assert.Equal(new[] { (1, 0.9), (2, 0.8), (3, 0.5) }, m.Marks.Bars.OrderBy(b => b.Slot));
            m.Marks.Show = CourtMarks.None; m.Draw(f); Assert.Empty(m.Marks.Bars); Assert.Empty(m.Marks.Names);
        });
        Assert.True(done);
    }

    [Fact]
    public void A_man_is_found_by_his_name_and_in_the_air_where_he_is_drawn()
    {
        var m = Match(); int names = 0, leaps = 0, trip = 0;
        MovementProbe.Play(3, c =>
        {
            trip++;
            foreach (var b in c.Ball.Where(b => b.Mode == BallMode.Shot && b.Holder >= 0 && !b.FreeThrow && b.T0 < c.Length - 0.1))
            {
                var f = c.Sample(b.T0 + 0.05); m.Draw(f);
                foreach (var n in m.Marks.Names) { names++; Assert.Equal(n.Slot, m.ManAt(n.X + n.W / 2.0, n.Y + n.H / 2.0)); }
                double air = m.Poses[b.Holder].Air; if (air < 4 || Enumerable.Range(0, 10).Any(j => j != b.Holder && Math.Abs(m.Feet[j].X - m.Feet[b.Holder].X) < 24)) continue;
                leaps++; Assert.Equal(b.Holder, m.ManAt(m.Feet[b.Holder].X, m.Feet[b.Holder].Y - air - 26));
            }
        });
        _out.WriteLine($"{names} names, {leaps} men in the air"); Assert.True(names > 100 && leaps > 3);
    }

    /// <summary>At 2x and up the points of two free throws were printed on top of each other (the review): the next basket's take the last one's place.</summary>
    [Fact]
    public void Only_one_basket_s_points_are_up_at_a_time()
    {
        var m = Match(); int two = 0, seen = 0;
        MovementProbe.Play(3, c =>
        {
            if (c.Moments.Count(x => x.E.Made && x.E.Kind is PlayKind.Shot or PlayKind.FreeThrow) < 2) return; two++;
            foreach (double pace in new[] { 1.0, 8 }) { m.Pace = pace; for (double t = 0; t < c.Length; t += pace / 30) { m.Draw(c.Sample(t)); Assert.True(m.Popped <= 1); seen += m.Popped; } }
        });
        _out.WriteLine($"{two} trips with two baskets or more"); Assert.True(two > 3 && seen > 50);
    }

    /// <summary>A paused game's clock stands still, so a name hidden by the larger letters of the other camera could not wait its moment to come back (the review).</summary>
    [Fact]
    public void Changing_the_camera_while_paused_brings_every_name_back()
    {
        var m = Match(); int looked = 0, trip = 0;
        MovementProbe.Play(3, c =>
        {
            if (trip++ % 4 != 0) return;
            for (double t = 0; t < c.Length; t += 1.5)
            {
                var f = c.Sample(t); m.Draw(f); List<(int, string, int, int, int, int)> Seen((bool, int) letters) { m.Marks.Letters = letters; m.Draw(f); return m.Marks.Names.ToList(); }
                Seen((true, 2)); var first = Seen((false, 1)); Seen((true, 2)); Assert.Equal(first, Seen((false, 1))); looked++; Assert.True(first.Count > 1);   // run 588: a crowded picture may have room for few names
            }
        });
        Assert.True(looked > 100);
    }

    [AvaloniaFact]
    public void A_small_whole_court_still_names_most_men() => InGame("BOS", (w, page, pixels, settle, shot) =>
    {
        page.PixelWhole = true; int names = 0, n = 0;
        for (int i = 0; i < 60; i++) { page.Play(0.5); settle(); w.CaptureRenderedFrame()?.Dispose(); names += pixels.Match!.Marks.Names.Count; n++; if (i is 40 or 50) shot($"small-{i}"); }
        _out.WriteLine($"scale {pixels.Scale:0.00}: {names / (double)n:0.0} names, letters {pixels.Match!.Marks.Letters}"); Assert.True(names >= n * 4);
    }, 1280, 800, 1.3);

    /// <summary>At 8x the stands clapped sixteen times a second: a flicker. They go by the watcher's own seconds now, and the men by the game's.</summary>
    [Fact]
    public void The_crowd_keeps_its_own_time_at_every_speed()
    {
        foreach (double pace in new[] { 1.0, 8 })
        {
            var m = Match(); m.Pace = pace; double real = 0; int beats = 0; bool? up = null; int trip = 0;
            MovementProbe.Play(3, c =>
            {
                if (trip++ > 11) return;
                for (double t = 0; t < c.Length; t += pace / 60) { m.Draw(c.Sample(t)); real += 1 / 60.0; bool now = Math.Sin(m.RealClock * 13) > 0; if (up is { } u && u != now) beats++; up = now; }
            });
            _out.WriteLine($"{pace}x: {beats / real / 2:0.0} beats a second");
            Assert.InRange(beats / real / 2, 1, 2.3);
        }
    }

    [Theory]
    [InlineData(2.0, 1, false, 1)]
    [InlineData(1.47, 1, true, 1)]
    [InlineData(1.0, 1.3, false, 2)]
    [InlineData(1.56, 1.3, true, 1)]
    public void The_lettering_grows_as_the_picture_shrinks(double scale, double unit, bool big, int k)
    {
        Assert.Equal((big, k), PixelMarks.LettersFor(scale, unit));
        for (double s = 0.7; s < 6; s += 0.1) foreach (double u in new[] { 1, 1.3 }) if (14 * s >= 7.6 * u) Assert.True(PixelFont.Height(PixelMarks.LettersFor(s, u).Big, PixelMarks.LettersFor(s, u).K) * s >= 7.6 * u);
    }

    // ---------------------------------------------------------------- on the page, in a career's own home game
    private void InGame(string club, Action<MainWindow, LiveGameViewModel, PixelCourt, Action, Action<string>> body, int width = 1480, int height = 900, double scale = 1)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true, UiScale = scale });
        try
        {
            var l = RealWorldData.NewWorld(2026, 2026); int id = l.League.Teams.FirstOrDefault(t => t.Abbreviation == club)?.Id ?? l.World.College!.Programs.First(p => p.FullName.Contains(club)).Id;
            var s = GameSession.NewGame(2026, id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home)) s.AdvanceDay();
            var (live, played) = s.BeginLiveDay(); var vm = new MainViewModel(); var w = window = new MainWindow { DataContext = vm, Width = width, Height = height }; w.Show(); vm.AttachSession(s);
            var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name)
            {
                Settle(); if (Dir is not { } dir) { w.CaptureRenderedFrame()?.Dispose(); return; }
                Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height)); f.Render(w); f.Save(Path.Combine(dir, $"v6-{name}.png"));
            }
            Settle(); body(w, page, w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"), Settle, Shot);
            Assert.Null(PixelCourt.LastRenderError);
        }
        catch (Exception e) when (PixelCourt.LastRenderError is { } drawing && !e.Message.Contains(drawing)) { throw new InvalidOperationException("The picture failed to draw: " + drawing, e); }   // (run 610: else only "Match is null")
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    [AvaloniaTheory]
    [InlineData("BOS", 1480, 900, 1.0)]
    [InlineData("Duke", 1480, 900, 1.0)]
    [InlineData("BOS", 1280, 800, 1.3)]
    public void Both_views_draw_the_same_marks_of_the_same_moment(string club, int width, int height, double scale) => InGame(club, (w, page, pixels, settle, shot) =>
    {
        page.Layout = page.Layout with { Marks = (int)All }; var discs = w.GetVisualDescendants().OfType<MatchCourt>().First(c => c.Name == "Match"); string tag = $"{club}-{width}-{scale * 100:0}";
        for (int i = 0; i < 9000 && page.CourtShots.Count < 45; i++) page.Play(0.25);
        int lanes = 0, guards = 0, inMan = 0, calls = 0, bars = 0, seen = 0;
        for (int i = 0; i < 400 && seen < 24; i++)
        {
            page.Play(0.4); if (page.MatchFrame is not { Holder: >= 0 } f || f.Time < 3) continue; seen++;
            page.PixelView = false; settle(); w.CaptureRenderedFrame()?.Dispose(); page.PixelView = true; settle(); w.CaptureRenderedFrame()?.Dispose();
            var m = pixels.Match!.Marks;
            Assert.Equal((discs.ShotsDrawn, discs.MatchupsDrawn, discs.LanesDrawn, discs.LanesShut), (m.ShotsDrawn, m.MatchupsDrawn, m.LanesDrawn, m.LanesShut));
            Assert.Equal(page.CourtEnergy!.Count(e => f.Who.Contains(e.Key) && e.Value < MatchCourt.FullRim), m.Bars.Count);
            Assert.Equal(f.Call, m.CallDrawn); lanes += m.LanesDrawn; guards += m.MatchupsDrawn; if (f.Script?.GuardsAt(f.Time) != null) inMan++; bars += m.Bars.Count; if (f.Call.Length > 0) calls++;
            if (seen is 6 or 14 or 20 && Dir != null) foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; shot($"{tag}-all-{seen}-{(whole ? "whole" : "follow")}"); }
            if (seen is 6 or 14 or 20 && Dir != null) { page.Layout = page.Layout with { Marks = (int)CourtMarks.Usual }; foreach (bool whole in new[] { true, false }) { page.PixelWhole = whole; shot($"{tag}-usual-{seen}-{(whole ? "whole" : "follow")}"); } page.Layout = page.Layout with { Marks = (int)All }; }
        }
        _out.WriteLine($"{tag}: {seen} moments, {page.CourtShots.Count} shots on the floor, {lanes} lanes, {guards} matchups, {bars} bars, {calls} calls; follow {pixels.Scale:0.00}");
        // A zone has no matchups to draw (run 581: Duke's first home game is now one zone against another).
        Assert.Equal(5 * inMan, guards); if (club == "BOS") Assert.True(guards > 0);
        Assert.True(seen >= 20 && lanes > 0 && bars > 0 && page.CourtShots.Count > 20);
    }, width, height, scale);

    [AvaloniaFact]
    public void The_page_tells_the_picture_how_fast_the_play_goes() => InGame("BOS", (w, page, pixels, settle, shot) =>
    {
        page.Play(0.05); page.SkipMomentCommand.Execute(null);   // (V10: the opener's fives are introduced first)
        foreach (var (key, pace) in new[] { ("1", 1.0), ("8", 8.0), ("2", 2.0) }) { page.SetSpeedCommand.Execute(key); page.Play(0.05); settle(); Assert.Equal(pace, pixels.Pace); }
        page.SetSpeedCommand.Execute("key"); var paces = new HashSet<double>(); for (int i = 0; i < 400; i++) { page.Play(0.1); paces.Add(page.PixelPace); }
        Assert.Equal(new[] { LiveGameViewModel.KeyWatch, LiveGameViewModel.KeySkip }, paces.OrderBy(x => x)); settle(); Assert.Equal(page.PixelPace, pixels.Pace);
    });

    /// <summary>How long a frame takes with every mark on, at each window size and speed. A report only: a shared CI machine can't promise a time.</summary>
    [AvaloniaTheory]
    [InlineData(1480, 900)]
    [InlineData(1920, 1080)]
    public void A_frame_is_drawn_in_time(int width, int height) => InGame("BOS", (w, page, pixels, settle, shot) =>
    {
        page.Layout = page.Layout with { Marks = (int)All }; for (int i = 0; i < 60; i++) page.Play(0.5);
        foreach (string speed in new[] { "1", "8" })
        {
            page.SetSpeedCommand.Execute(speed); pixels.FrameMs.Clear();
            for (int i = 0; i < 120; i++) { page.Play(1 / 60.0); settle(); w.CaptureRenderedFrame()?.Dispose(); }
            var ms = pixels.FrameMs.OrderBy(x => x).ToList(); _out.WriteLine($"{width} x {height} at {speed}x: {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms");
            Assert.True(ms.Count > 100);
        }
    }, width, height);
}
