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

/// <summary>Visual run V25 (`claude/danny-pixel-100-ideas-dec28.md`, group 8: 13, 14, 16): euro steps, step-back and side-step threes, hooks and up-and-unders.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun25Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun25Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match() => new(new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); foreach (int seed in new[] { 3, 5, 8, 13 }) MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _trips = all; }
    private static bool Shot(PixelBeats.Beat b) => b.Act is Act.Shoot or Act.Layup or Act.Dunk && !b.Floor;
    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    /// <summary>What a shot has of this run's: its sort, or the step before it.</summary>
    private static List<(string Kind, PixelBeats.Beat Shot, PixelBeats.Beat? Step)> Of(PixelBeats beats, Choreography c)
    {
        var got = new List<(string, PixelBeats.Beat, PixelBeats.Beat?)>();
        foreach (var b in beats.All.Where(Shot))
        {
            PixelBeats.Beat? step = null; foreach (var x in beats.All) if (x.Act is Act.Euro or Act.Hop && x.Slot == b.Slot && x.To <= b.At && b.At - x.To < 0.6) step = x;
            if (step is { } s) got.Add((s.Act == Act.Euro ? "euro" : PixelSteps.Sideways(c, s) ? "side-step" : "step-back", b, s)); if (b.Shot is ShotKind.Hook or ShotKind.UpUnder) got.Add((b.Shot == ShotKind.Hook ? "hook" : "up-and-under", b, step));
        }
        return got;
    }

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir == null) return; var px = new int[c.W * k * c.H * k]; for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Get(x / k, y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v25-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static void Cut(PixelCanvas to, PixelCanvas from, double x, double y, int w, int h, int tx, int ty) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) to.Set(tx + i, ty + j, from.Get((int)x - w / 2 + i, (int)y - h + 14 + j)); }

    [Fact]
    public void Each_is_one_he_could_be_making()
    {
        var n = new Dictionary<string, int>(); int threes = 0, rims = 0;
        foreach (var c in Trips())
        {
            var beats = new PixelBeats(c); foreach (var b in beats.All.Where(Shot)) { var z = PixelBeats.ShotOf(c, c.Ball.First(s => s.Mode == BallMode.Shot && s.T0 == b.At))!.Zone; if (z == ShotZone.Rim) rims++; else if (z is ShotZone.CornerThree or ShotZone.AboveBreakThree) threes++; }
            foreach (var (kind, b, step) in Of(beats, c))
            {
                n[kind] = n.GetValueOrDefault(kind) + 1; var p = c.Players[b.Slot]; var a = p.Attributes; var e = PixelBeats.ShotOf(c, c.Ball.First(s => s.Mode == BallMode.Shot && s.T0 == b.At))!; var foes = Enumerable.Range(b.Slot < 5 ? 5 : 0, 5).ToList(); var at = c.PositionOf(b.Slot, b.At);
                switch (kind)
                {
                    case "euro": Assert.Equal(ShotZone.Rim, e.Zone); Assert.True((a[Attr.BallHandling] + a[Attr.Agility]) / 2.0 >= PixelSteps.Handles); { var from = c.PositionOf(b.Slot, b.At - 0.7); Assert.Contains(foes, o => c.PositionOf(o, b.At - 0.6).DistanceTo(from) < PixelSteps.InFront); } break;
                    case "step-back" or "side-step":
                    {
                        // (He really goes that way: the hop is the choreography's own run off the line.)
                        Assert.True(e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree); var (q, r) = (c.PositionOf(b.Slot, step!.Value.At), c.PositionOf(b.Slot, step.Value.End)); Assert.True((r.X - q.X) * step.Value.Off.X + (r.Y - q.Y) * step.Value.Off.Y > 0.4, $"{q} {r}"); if (kind == "step-back") Assert.True(r.DistanceTo(Rim(b.Slot)) > q.DistanceTo(Rim(b.Slot)) + 0.3);
                        Assert.True(step.Value.End <= b.At - PixelSteps.Down + 1e-9 && c.Drawn!.At(step.Value.At).Holder == b.Slot); break;
                    }
                    case "hook": Assert.Equal(ShotZone.ShortMid, e.Zone); Assert.True(p.HeightCm >= PixelShots.Tall && a[Attr.PostMoves] >= PixelShots.Hooks); Assert.Contains(foes, o => c.PositionOf(o, b.At).DistanceTo(at) < PixelShots.On); break;
                    case "up-and-under": Assert.Equal(Act.Layup, b.Act); Assert.True(a[Attr.Dunk] < Choreography.DunkRating); Assert.InRange(b.At - b.From, PixelShots.Shortest - 1e-9, PixelShots.Longest + 0.03); Assert.Equal(b.Slot, c.Drawn!.At(b.From).Holder); break;
                }
            }
        }
        _out.WriteLine($"{string.Join(", ", n.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; of {threes} threes and {rims} shots at the rim"); foreach (string k in new[] { "euro", "step-back", "side-step", "hook", "up-and-under" }) Assert.True(n.GetValueOrDefault(k) > 2, k);
    }

    /// <summary>The step is the same whether the shot goes in, misses or is blocked: a man who dunks takes a euro step into his dunk and into his miss.</summary>
    [Fact]
    public void A_step_never_tells_the_result()
    {
        int n = 0, dunkers = 0, sorts = 0;
        foreach (var c in Trips()) foreach (var s in c.Ball.Where(s => s.Mode == BallMode.Shot && s.Holder >= 0 && !s.FreeThrow))
        {
            if (PixelBeats.ShotOf(c, s) is not { } x) continue; int at = c.Moments.FindIndex(m => ReferenceEquals(m.E, x)); var was = c.Moments[at]; var seen = new List<PixelBeats.Beat?>();
            foreach (var e in new[] { x with { Made = true, Other = null }, x with { Made = false, Other = null }, x with { Made = false, Other = c.Players[s.Holder < 5 ? 7 : 2] } }) { c.Moments[at] = (was.T, e); seen.Add(new PixelBeats(c).All.Where(b => b.Act is Act.Euro or Act.Hop && b.Slot == s.Holder && b.To <= s.T0 && b.To > s.T0 - 0.6).Select(b => (PixelBeats.Beat?)b).FirstOrDefault()); }
            // (And all of a hook or an up-and-under, not only its name.)
            var whole = new List<PixelBeats.Beat>(); foreach (var e in new[] { x with { Made = true, Other = null }, x with { Made = false, Other = null }, x with { Made = false, Other = c.Players[s.Holder < 5 ? 7 : 2] } }) { c.Moments[at] = (was.T, e); whole.Add(new PixelBeats(c).All.Single(b => Shot(b) && b.Slot == s.Holder && b.At == s.T0)); }
            if (whole.Any(b => b.Shot is ShotKind.Hook or ShotKind.UpUnder)) { Assert.Single(whole.Distinct()); sorts++; }
            c.Moments[at] = was; Assert.Single(seen.Distinct()); if (seen[0] is { } step) { n++; if (step.Act == Act.Euro && c.Players[s.Holder].Attributes[Attr.Dunk] >= Choreography.DunkRating) dunkers++; }
        }
        _out.WriteLine($"{n} steps the same made, missed and blocked, {dunkers} by men who dunk; {sorts} hooks and up-and-unders"); Assert.True(n > 20 && sorts > 10);
    }

    /// <summary>Nobody is moved for any of it, his body stays within a foot of his feet, and the ball doesn't jump from before the step to the rim.</summary>
    [Fact]
    public void Nobody_is_moved_and_the_ball_does_not_jump()
    {
        var m = Match(); m.Marks.Show = 0; var seen = new Dictionary<string, int>(); var worst = new Dictionary<string, (double D, string At)>(); double far = 0; var jerk = new Dictionary<string, (double D, string At)>();
        foreach (var c in Trips()) foreach (var (kind, b, step) in Of(new PixelBeats(c), c))
        {
            seen[kind] = seen.GetValueOrDefault(kind) + 1; (double X, double Y)? was = null, went = null; int i = 0; double calm = c.Drawn!.Bounces.Where(x => x.T < b.At).Select(x => x.T).DefaultIfEmpty(0).Max() + 0.1; for (double q = calm; q < b.At; q += 0.02) if (c.Drawn.At(q).Holder != b.Slot) calm = q + 0.04;
            for (double t = Math.Max(0, b.At - 1); t < Math.Min(c.Length, b.End - 0.01); t += 1 / 60.0)
            {
                var f = c.Sample(t); m.Draw(f); Assert.Equal(PixelArena.Sx(f.Players[b.Slot].X), m.Feet[b.Slot].X, 6); Assert.Equal(PixelArena.Sy(f.Players[b.Slot].Y), m.Feet[b.Slot].Y, 6);
                var sway = m.Poses[b.Slot].Sway; double off = Math.Sqrt(Math.Pow(sway.X / PixelArena.FootX, 2) + Math.Pow(sway.Y / PixelArena.FootY, 2)); far = Math.Max(far, off); if (t >= b.At) Assert.Equal(0, off, 6);
                if (was is { } w && Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) is var d && d > worst.GetValueOrDefault(kind).D) worst[kind] = (d, $"{t - b.At:0.00}");
                // (Nor does it jerk: once it is off the floor and in his hands, its speed changes little from one frame to the next. A pose handing over to another with the ball elsewhere shows here first.)
                (double X, double Y)? go = was is { } o ? (m.BallAt.X - o.X, m.BallAt.Y - o.Y) : null; if (t > calm && t < b.At - 0.03 && go is { } g && went is { } h && Math.Sqrt(Math.Pow(g.X - h.X, 2) + Math.Pow(g.Y - h.Y, 2)) is var j && j > jerk.GetValueOrDefault(kind).D) jerk[kind] = (j, $"{t - b.At:0.00} slot {b.Slot}"); went = go; was = m.BallAt;
                // (Up to the release: a defender's glance after it can differ in a second drawing, which is older than these.)
                if (i++ % 9 == 0 && t < b.At + 0.1) { var px = m.Frame.Px.ToArray(); m.Draw(c.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{kind} {t - b.At:0.00}"); }
            }
        }
        foreach (var (k, w) in worst) _out.WriteLine($"{k} ({seen[k]}): the most in a sixtieth of a second {w.D:0.0} px, {w.At} s from it"); _out.WriteLine($"his body at most {far:0.00} ft from over his feet"); foreach (var (k, w) in jerk) _out.WriteLine($"{k}: its speed changes at most {w.D:0.0} px a frame, {w.At}");
        Assert.InRange(far, 0.5, 1); foreach (var (k, w) in worst) Assert.True(w.D < 5.5, $"{k} {w}"); foreach (var (k, w) in jerk) Assert.True(w.D < 2.5, $"{k} {w}");
    }

    [Fact]
    public void Look()
    {
        if (Dir == null) return; var m = Match(); m.Marks.Show = 0; var got = new Dictionary<string, int>(); const int w = 100, h = 96, n = 11;
        foreach (var c in Trips()) foreach (var (k, b, step) in Of(new PixelBeats(c), c))
        {
            if (b.At < 1.5 || got.GetValueOrDefault(k) >= 8) continue; got[k] = got.GetValueOrDefault(k) + 1;
            var s = new PixelCanvas(w * n, h); double from = b.At - 0.72, to = b.At + 0.18, t = Math.Max(0, from - 1.5); for (int i = 0; i < n; i++) { double end = from + (to - from) * i / (n - 1); for (; t <= end + 1e-9; t += 1 / 60.0) m.Draw(c.Sample(Math.Min(c.Length, t))); Cut(s, m.Frame, m.Feet[b.Slot].X, m.Feet[b.Slot].Y, w - 2, h, i * w, 0); } Save(s, $"{k}-{got[k]}", 2);
        }
    }

    /// <summary>For looking at, only when asked: a real home game on the page, both cameras, at the first of each. HW_STEPS: a club's abbreviation or name, then ":" and a month and day to play to (BOS:12-05).</summary>
    [AvaloniaFact]
    public void A_real_game_with_its_steps()
    {
        if (Environment.GetEnvironmentVariable("HW_STEPS") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>(); var all = new Dictionary<string, int>(); PixelBeats? was = null; var moves = new List<(string Kind, PixelBeats.Beat Shot, PixelBeats.Beat? Step)>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v25-page-{club.ToLowerInvariant().Replace(' ', '-')}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 120_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; if (page.MatchFrame is not { Script: { } script } now) continue;
                if (was?.Script != script) { was = new PixelBeats(script); moves = Of(was, script); foreach (var x in moves) all[x.Kind] = all.GetValueOrDefault(x.Kind) + 1; }
                // (Only the frames near one that hasn't been pictured are drawn: a whole game would take most of an hour.)
                foreach (var (k, x, step) in moves) { double at = k is "euro" ? x.At - 0.34 : step is { Act: Act.Hop } hop ? hop.At + 0.1 : k == "hook" ? x.At - 0.06 : x.At - 0.24; if (!got.Contains(k) && now.Time > at - 0.8 && now.Time < at + 0.1) { b.Render(court); if (now.Time > at) Shot(k); break; } }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps; {string.Join(", ", all.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; pictured {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
