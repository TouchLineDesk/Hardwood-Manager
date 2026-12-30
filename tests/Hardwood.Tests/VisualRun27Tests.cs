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

/// <summary>Visual run V27 (`claude/danny-pixel-100-ideas-dec28.md`, group 10: 25, 26, 27): falls after hard contact, dives for loose balls, and box-outs.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun27Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun27Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match() => new(new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); foreach (int seed in new[] { 3, 5, 8, 13 }) MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _trips = all; }
    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    private static readonly Act[] Mine = { Act.Fall, Act.Dive, Act.Box };
    private static string Name(PixelBeats.Beat b) => b.Act.ToString().ToLowerInvariant();

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir == null) return; var px = new int[c.W * k * c.H * k]; for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Get(x / k, y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v27-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static void Cut(PixelCanvas to, PixelCanvas from, double x, double y, int w, int h, int tx, int ty) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) to.Set(tx + i, ty + j, from.Get((int)x - w / 2 + i, (int)y - h + 14 + j)); }

    [Fact]
    public void Each_is_what_the_game_had()
    {
        var n = new Dictionary<string, int>(); int fouls = 0, loose = 0; double slid = 0, up = 0; int scored = 0;
        foreach (var c in Trips())
        {
            var beats = new PixelBeats(c); fouls += c.Moments.Count(m => m.E is { Kind: PlayKind.Foul, Zone: ShotZone.Rim, Other: not null }); for (int i = 1; i < c.Moments.Count; i++) if (c.Moments[i].E.Kind is PlayKind.DefensiveRebound or PlayKind.OffensiveRebound && c.Moments[i - 1].E.Blocked) loose++;
            foreach (var b in beats.All.Where(b => Mine.Contains(b.Act)))
            {
                n[Name(b)] = n.GetValueOrDefault(Name(b)) + 1; Assert.True(b.From < b.To && b.To <= c.Length + 0.11);
                if (b.Act == Act.Fall)
                {
                    // (The engine's own shooting foul at the rim, on him, by a man who got to him; and he does nothing with the ball until he is up.)
                    Assert.Contains(c.Moments, m => m.E is { Kind: PlayKind.Foul, Zone: ShotZone.Rim } e && e.Other == c.Players[b.Slot] && e.Actor == c.Players[b.With] && b.From >= m.T - 1.3 && b.From < m.T + 0.1); if (c.Moments.Any(m => m.E is { Kind: PlayKind.Shot, Made: true } && m.E.Actor == c.Players[b.Slot] && m.T < b.From + 0.2 && m.T > b.From - 0.6)) scored++;
                    slid = Math.Max(slid, c.PositionOf(b.Slot, b.At).DistanceTo(c.PositionOf(b.Slot, b.End))); up = Math.Max(up, c.PositionOf(b.Slot, b.End).DistanceTo(c.PositionOf(b.Slot, b.To)));
                    Assert.DoesNotContain(c.Drawn!.Bounces, x => x.Holder == b.Slot && x.T > b.From && x.T < b.To);
                }
                else if (b.Act == Act.Dive)
                {
                    int at = c.Moments.FindIndex(m => m.E.Actor == c.Players[b.Slot] && m.E.Kind is PlayKind.DefensiveRebound or PlayKind.OffensiveRebound && Math.Abs(m.T - b.At) < 0.6); Assert.True(at > 0 && c.Moments[at - 1].E.Blocked);
                    Assert.True(c.Drawn!.At(b.At + 0.01).Holder == b.Slot && c.Drawn.At(b.At - 0.02).Holder < 0); Assert.True(c.PositionOf(b.Slot, b.At - 0.6).DistanceTo(c.PositionOf(b.Slot, b.At)) >= PixelContact.Ran - 0.1);
                    Assert.DoesNotContain(beats.All, x => x is { Act: Act.Rebound } && x.At > b.At - 0.2 && x.At < b.At + 0.2);
                }
                else
                {
                    // (He is of the defence, and nearer the rim than the man on his back.)
                    Assert.NotEqual(b.Slot / 5, b.With / 5); Assert.Contains(beats.All, x => x.Act == Act.Crash && x.Slot == b.With && x.With == b.Slot && x.From == b.From); Assert.True(b.To - b.From >= PixelContact.Shortest);
                    for (double t = b.From; t < b.To; t += 0.1) { var (p, q) = (c.PositionOf(b.With, t), c.PositionOf(b.Slot, t)); Assert.True(p.DistanceTo(q) < 6 && q.DistanceTo(Rim(b.With)) < p.DistanceTo(Rim(b.With)) + 0.5); }
                }
            }
        }
        _out.WriteLine($"{string.Join(", ", n.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; of {fouls} shooting fouls at the rim and {loose} blocked shots somebody got, four games; a man sitting is carried at most {slid:0.0} ft, getting up {up:0.0}; {scored} of them scored"); Assert.True(scored > 0);
        foreach (var a in Mine) Assert.True(n.GetValueOrDefault(a.ToString().ToLowerInvariant()) > (a.ToString() == "Dive" ? 0 : 2), a.ToString()); Assert.True(n["fall"] < fouls / 2.0 && n["dive"] < loose / 2.0);
    }

    /// <summary>Until the ball is down, men box out in the same way whether the shot goes in or not.</summary>
    [Fact]
    public void A_box_out_never_tells_the_result()
    {
        int n = 0, made = 0, missed = 0, ins = 0, outs = 0;
        foreach (var c in Trips()) foreach (var s in c.Ball.Where(s => s.Mode == BallMode.Shot && s.Holder >= 0 && !s.FreeThrow))
        {
            if (PixelBeats.ShotOf(c, s) is not { Blocked: false } x) continue; int at = c.Moments.FindIndex(m => ReferenceEquals(m.E, x)); var was = c.Moments[at]; var seen = new List<string>();
            foreach (bool goes in new[] { true, false })
            {
                c.Moments[at] = (was.T, x with { Made = goes, Other = null }); seen.Add(string.Join(" ", new PixelBeats(c).All.Where(b => b.Act == Act.Box && b.From < s.T1 && b.From > s.T0).Select(b => $"{b.Slot}<{b.With} {b.From:0.00}").Order()));
            }
            c.Moments[at] = was; Assert.Equal(seen[0], seen[1]); bool any = seen[0] != ""; if (any) n++; if (x.Zone == ShotZone.Rim) { Assert.False(any); continue; } if (x.Made) { ins++; if (any) made++; } else { outs++; if (any) missed++; }
        }
        _out.WriteLine($"{n} shots with a box-out in the air, the same made and missed; {made} of {ins} that went in, {missed} of {outs} that didn't"); Assert.True(n > 60); Assert.InRange(made / (double)ins, missed / (double)outs - 0.15, missed / (double)outs + 0.15);
    }

    /// <summary>Nobody's feet are moved, the ball doesn't jump into or out of the hands of a man on the floor, his hands are on it, and a paused picture drawn again is the same.</summary>
    [Fact]
    public void Nobody_is_moved_and_the_ball_does_not_jump()
    {
        var m = Match(); m.Marks.Show = 0; var worst = new Dictionary<string, (double D, string At)>(); int held = 0, low = 0; double off = 0;
        foreach (var c in Trips()) foreach (var b in new PixelBeats(c).All.Where(b => b.Act is Act.Fall or Act.Dive))
        {
            (double X, double Y)? was = null; int i = 0; double stop = Math.Min(c.Length, b.To + 0.5);
            for (double t = Math.Max(0, b.From - 0.6); t < stop; t += 1 / 60.0)
            {
                var f = c.Sample(t); m.Draw(f); for (int k = 0; k < 10; k++) { Assert.Equal(PixelArena.Sx(f.Players[k].X), m.Feet[k].X, 6); Assert.Equal(PixelArena.Sy(f.Players[k].Y), m.Feet[k].Y, 6); }
                string at = $"{t - b.At:0.00} slot {b.Slot} trip {c.Input.Index}"; if (was is { } w && Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) is var d && d > worst.GetValueOrDefault(Name(b)).D) worst[Name(b)] = (d, at); was = m.BallAt;
                if (t > b.From && t < b.To) { Assert.Equal(b.Act, m.Acts[b.Slot]); Assert.NotNull(m.Poses[b.Slot].Low); }
                if (f.Holder == b.Slot && t > b.At + 0.1 && t < b.End)
                {
                    held++; if (m.Feet[b.Slot].Y - m.BallAt.Y < 14) low++; var q = m.Poses[b.Slot].Ball!.Value; var h = m.HandsOf(f.Who[b.Slot]); off = Math.Max(off, Math.Min(Math.Abs(h.Left.X - q.X) + Math.Abs(h.Left.Y - q.Y), Math.Abs(h.Right.X - q.X) + Math.Abs(h.Right.Y - q.Y)));
                }
                if (i++ % 9 == 0) { var px = m.Frame.Px.ToArray(); m.Draw(c.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), at); }
            }
        }
        foreach (var (k, w) in worst) _out.WriteLine($"{k}: the ball moves at most {w.D:0.0} px in a sixtieth of a second, {w.At}"); _out.WriteLine($"{held} frames with the ball on the floor or a knee, {low} of them low; a hand within {off:0.0} px of it");
        Assert.True(held > 60 && low > 20 && off < 7, $"{held} {low} {off}"); foreach (var (k, w) in worst) Assert.True(w.D < 9, $"{k} {w}");
    }

    /// <summary>A box-out drawn again while paused is the same, and nobody's feet are moved for it.</summary>
    [Fact]
    public void A_box_out_holds_still_when_paused()
    {
        var m = Match(); m.Marks.Show = 0; int n = 0;
        foreach (var c in Trips().Where(c => c.Input.Index % 5 == 0)) foreach (var b in new PixelBeats(c).All.Where(b => b.Act == Act.Box))
            for (double t = Math.Max(0, b.From - 0.3), i = 0; t < Math.Min(c.Length, b.To + 0.3); t += 1 / 60.0)
            {
                var f = c.Sample(t); m.Draw(f); foreach (int k in new[] { b.Slot, b.With }) { Assert.Equal(PixelArena.Sx(f.Players[k].X), m.Feet[k].X, 6); Assert.Equal(PixelArena.Sy(f.Players[k].Y), m.Feet[k].Y, 6); }
                if (i++ % 9 == 0) { var px = m.Frame.Px.ToArray(); m.Draw(c.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{t - b.From:0.00} trip {c.Input.Index}"); n++; }
            }
        Assert.True(n > 60, $"{n}");
    }

    /// <summary>A body goes down and gets up without a jump: no joint moves further in a sixtieth of a second than a man moves in one.</summary>
    [Fact]
    public void A_body_does_not_snap()
    {
        foreach (var beat in new[] { new PixelBeats.Beat(0, Act.Fall, 1, 2.6, 1.32, 2.18, 0) { Faces = (1, 0), Off = (1, 0) }, new PixelBeats.Beat(0, Act.Dive, 1, 2.5, 1.24, 2.08, 0) { Faces = (1, 0), Off = (-1, 0) } }) foreach (var (l, b) in new[] { (7, 7), (10, 9) })
        {
            double most = 0, turn = 0, lowest = 99; (PixelContact.Body Is, double Way)? was = null;
            for (double t = 0.95; t < 2.7; t += 1 / 60.0)
            {
                var now = PixelContact.At(beat, t, l, b); lowest = Math.Min(lowest, now.Is.HipY); Assert.True(now.Is.Foot1Y >= 0 && now.Is.Foot2Y >= 0 && now.Is.Hand1Y >= 0 && now.Is.Hand2Y >= 0);
                if (was is { } w) { most = Math.Max(most, new[] { now.Is.HipX - w.Is.HipX, now.Is.HipY - w.Is.HipY, now.Is.Knee1X - w.Is.Knee1X, now.Is.Foot1X - w.Is.Foot1X, now.Is.Foot2X - w.Is.Foot2X, now.Is.Foot1Y - w.Is.Foot1Y, now.Is.BallX - w.Is.BallX, now.Is.BallY - w.Is.BallY }.Max(Math.Abs)); turn = Math.Max(turn, Math.Abs(now.Is.Back - w.Is.Back)); } was = now;
            }
            _out.WriteLine($"{beat.Act} {l}/{b}: a joint moves at most {most:0.0} px a frame, his back {turn:0.0} degrees; hips down to {lowest:0.0}"); Assert.True(most < 2.6 && turn < 12 && lowest < 3.5);
            Assert.Equal(l, PixelContact.At(beat, beat.To, l, b).Is.HipY, 6);
        }
    }

    [Fact]
    public void Look()
    {
        if (Dir == null) return; var m = Match(); m.Marks.Show = 0; var got = new Dictionary<string, int>(); const int w = 110, h = 90, n = 11;
        foreach (var c in Trips()) foreach (var b in new PixelBeats(c).All.Where(b => Mine.Contains(b.Act)))
        {
            string k = Name(b); if (got.GetValueOrDefault(k) >= 6 || b.Act == Act.Box && c.Input.Index % 7 != 0) continue; got[k] = got.GetValueOrDefault(k) + 1; double from = b.From - 0.1, to = Math.Min(c.Length, b.To + 0.1);
            var s = new PixelCanvas(w * n, h); double t = Math.Max(0, from - 1.5); for (int i = 0; i < n; i++) { double end = from + (to - from) * i / (n - 1); for (; t <= end + 1e-9; t += 1 / 60.0) m.Draw(c.Sample(Math.Clamp(t, 0, c.Length))); Cut(s, m.Frame, m.Feet[b.Slot].X, m.Feet[b.Slot].Y, w - 2, h, i * w, 0); } Save(s, $"{k}-{got[k]}", 2);
        }
    }

    /// <summary>For looking at, only when asked: a real home game on the page, both cameras, at the first of each. HW_CONTACT: a club's abbreviation or name, then ":" and a month and day to play to (BOS:12-05).</summary>
    [AvaloniaFact]
    public void A_real_game_with_its_contact()
    {
        if (Environment.GetEnvironmentVariable("HW_CONTACT") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>(); var all = new Dictionary<string, int>(); PixelBeats? was = null; var moves = new List<PixelBeats.Beat>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v27-page-{club.ToLowerInvariant().Replace(' ', '-')}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 120_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; if (page.MatchFrame is not { Script: { } script } now) continue;
                if (was?.Script != script) { was = new PixelBeats(script); moves = was.All.Where(x => Mine.Contains(x.Act)).ToList(); foreach (var x in moves) all[Name(x)] = all.GetValueOrDefault(Name(x)) + 1; }
                // (Only the frames near one that hasn't been pictured are drawn: a whole game would take most of an hour.)
                foreach (var x in moves) { string k = Name(x); double at = x.Act switch { Act.Fall => x.At + 0.25, Act.Dive => x.At + 0.06, _ => (x.From + x.To) / 2 }; if (!got.Contains(k) && now.Time > at - 0.8 && now.Time < at + 0.1) { b.Render(court); if (now.Time > at) Shot(k); break; } }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps; {string.Join(", ", all.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; pictured {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
