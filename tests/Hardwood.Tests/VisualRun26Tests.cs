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

/// <summary>Visual run V26 (`claude/danny-pixel-100-ideas-dec28.md`, group 9: 19, 23, 24): lobs, blocks from behind, and shots swatted, tipped or pinned.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun26Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun26Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match() => new(new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); foreach (int seed in new[] { 3, 5, 8, 13 }) MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _trips = all; }
    private static bool Shot(PixelBeats.Beat b) => b.Act is Act.Shoot or Act.Layup or Act.Dunk && !b.Floor;
    private static Spot Rim(int slot) => new(slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
    /// <summary>What this run draws in a trip: each lob, and each block by its sort; with the shot it goes with.</summary>
    private static List<(string Kind, PixelBeats.Beat Is, BallSegment Shot)> Of(PixelBeats beats)
    {
        var got = new List<(string, PixelBeats.Beat, BallSegment)>();
        foreach (var b in beats.All)
            if (b is { Act: Act.Dunk, Lobbed: > 0 }) { var s = beats.Script.Ball.First(x => x.Mode == BallMode.Shot && x.T0 == b.At); got.Add((PixelBeats.ShotOf(beats.Script, s) is { } e && e.Made ? "lob" : "lob-off", b, s)); }
            else if (b is { Act: Act.Block, Block: not BlockKind.None }) got.Add(((b.Chases ? "chase-" : "") + b.Block.ToString().ToLowerInvariant(), b, beats.Script.Ball.First(x => x.Mode == BallMode.Shot && x.T0 == b.Gathers)));
        return got;
    }

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir == null) return; var px = new int[c.W * k * c.H * k]; for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Get(x / k, y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v26-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static void Cut(PixelCanvas to, PixelCanvas from, double x, double y, int w, int h, int tx, int ty) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) to.Set(tx + i, ty + j, from.Get((int)x - w / 2 + i, (int)y - h + 14 + j)); }

    [Fact]
    public void Each_is_what_the_game_had()
    {
        var n = new Dictionary<string, int>(); int rims = 0, blocks = 0;
        foreach (var c in Trips())
        {
            var beats = new PixelBeats(c); rims += beats.All.Count(b => b.Act is Act.Layup or Act.Dunk); int all = c.Flashes.Count(f => f.Kind == FlashKind.Block); blocks += all; Assert.Equal(all, beats.All.Count(b => b is { Act: Act.Block, Block: not BlockKind.None }));
            foreach (var (kind, b, s) in Of(beats))
            {
                n[kind] = n.GetValueOrDefault(kind) + 1; var e = PixelBeats.ShotOf(c, s)!; var rim = Rim(s.Holder);
                if (kind.StartsWith("lob"))
                {
                    // (A real pass to him, in the air off the floor, caught on the run and gone from his hands in under half a second; he dunks.)
                    var pass = Assert.Single(beats.All, x => x is { Act: Act.Pass, Pass: PassKind.Lob } && x.With == b.Slot && x.End == b.Lobbed); Assert.Equal(ShotZone.Rim, e.Zone); Assert.True(c.Players[b.Slot].Attributes[Attr.Dunk] >= Choreography.DunkRating); Assert.InRange(b.At - b.Lobbed, 0, PixelRim.Quick);
                    Assert.True(pass.Slot / 5 == b.Slot / 5 && c.PositionOf(pass.Slot, pass.At).DistanceTo(c.PositionOf(b.Slot, pass.End)) >= PixelRim.Far); Assert.DoesNotContain(c.Drawn!.Bounces, x => x.T > pass.At && x.T < b.At && (x.Holder < 0 || x.Holder == b.Slot)); continue;
                }
                Assert.True(e.Blocked); Assert.Same(e.Other, c.Players[b.Slot]);
                if (b.Chases)
                {
                    // (He really was behind the shooter, and ran.)
                    double back = Math.Max(0, s.T0 - PixelRim.Before); Assert.True(c.PositionOf(b.Slot, back).DistanceTo(rim) > c.PositionOf(s.Holder, back).DistanceTo(rim) + 2); Assert.True(c.PositionOf(b.Slot, back).DistanceTo(c.PositionOf(b.Slot, b.At)) > 4);
                }
                if (b.Block == BlockKind.Pin) Assert.True(e.Zone == ShotZone.Rim && c.PositionOf(b.Slot, b.At).DistanceTo(rim) < PixelRim.Reaches);
            }
        }
        _out.WriteLine($"{string.Join(", ", n.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; of {rims} shots at the rim and {blocks} blocks, four games"); foreach (string k in new[] { "lob", "lob-off", "swat", "tip", "pin" }) Assert.True(n.GetValueOrDefault(k) > 1, k); Assert.True(n.Where(x => x.Key.StartsWith("chase")).Sum(x => x.Value) > 1);
    }

    /// <summary>A lob is thrown, caught and gone up with in the same way whether the shot goes in, misses or is blocked.</summary>
    [Fact]
    public void A_lob_never_tells_the_result()
    {
        int n = 0;
        foreach (var c in Trips()) foreach (var s in c.Ball.Where(s => s.Mode == BallMode.Shot && s.Holder >= 0 && !s.FreeThrow))
        {
            if (PixelBeats.ShotOf(c, s) is not { Zone: ShotZone.Rim } x) continue; int at = c.Moments.FindIndex(m => ReferenceEquals(m.E, x)); var was = c.Moments[at]; var seen = new List<(PixelBeats.Beat?, PixelBeats.Beat?)>(); var air = new List<double>();
            foreach (var e in new[] { x with { Made = true, Other = null }, x with { Made = false, Other = null }, x with { Made = false, Other = c.Players[s.Holder < 5 ? 7 : 2] } })
            {
                c.Moments[at] = (was.T, e); var all = new PixelBeats(c).All; PixelBeats.Beat? lob = null, pass = null; foreach (var b in all) { if (b.Slot == s.Holder && b.At == s.T0 && b is { Act: Act.Dunk, Lobbed: > 0 }) lob = b; if (b is { Act: Act.Pass, Pass: PassKind.Lob } && b.With == s.Holder && b.End > s.T0 - 0.5 && b.End <= s.T0) pass = b; }
                seen.Add((lob, pass));
            }
            c.Moments[at] = was; Assert.Single(seen.Distinct()); if (seen[0].Item1 != null) { Assert.NotNull(seen[0].Item2); n++; }
        }
        _out.WriteLine($"{n} lobs the same made, missed and blocked"); Assert.True(n > 2);   // run 588: 4 in these games
    }

    /// <summary>Nobody's feet are moved, nobody jumps up or down at once, and the ball doesn't jump from the pass to the rim, or from a shot to where a block sends it.</summary>
    [Fact]
    public void Nobody_is_moved_and_the_ball_does_not_jump()
    {
        var m = Match(); m.Marks.Show = 0; var worst = new Dictionary<string, (double D, string At)>(); var jerk = new Dictionary<string, (double D, string At)>(); var hop = new Dictionary<string, (double D, string At)>(); var glass = new List<double>(); var low = new List<double>(); double lean = 0; int held = 0;
        foreach (var c in Trips()) { var beats = new PixelBeats(c); foreach (var (kind, b, s) in Of(beats))
        {
            bool lob = kind.StartsWith("lob"); double from = lob ? beats.All.First(x => x is { Act: Act.Pass, Pass: PassKind.Lob } && x.End == b.Lobbed).At - 0.1 : s.T0 - 0.3, to = lob ? s.T1 : b.At + PixelRim.Drops; (double X, double Y)? was = null, went = null; double up = 0, hands = 0; (double X, double Y) drawn = default; int i = 0;
            for (double t = Math.Max(0, from); t < Math.Min(c.Length, to); t += 1 / 60.0)
            {
                var f = c.Sample(t); m.Draw(f); for (int k = 0; k < 10; k++) { Assert.Equal(PixelArena.Sx(f.Players[k].X), m.Feet[k].X, 6); Assert.Equal(PixelArena.Sy(f.Players[k].Y), m.Feet[k].Y, 6); }
                double air = m.Poses[b.Slot].Air; string at = $"{t - b.At:0.00} slot {b.Slot} trip {c.Input.Index}"; if (i > 0 && Math.Abs(air - up) > hop.GetValueOrDefault(kind).D) hop[kind] = (Math.Abs(air - up), at); up = air;
                // (Where he is drawn, his lean with it, doesn't jump either; and with a lob in his hands they are where the ball is.)
                var shown = m.DrawnAt(b.Slot); if (i > 0) lean = Math.Max(lean, Math.Abs(shown.X - drawn.X - (m.Feet[b.Slot].X - hands))); (drawn, hands) = (shown, m.Feet[b.Slot].X);
                if (lob && f.Holder == b.Slot && t < s.T0) { held++; Assert.True(m.Poses[b.Slot].Ball is { } q && Math.Abs(m.Feet[b.Slot].Y + q.Y - m.Poses[b.Slot].Air - m.BallAt.Y) < 1, at); if (t > b.Lobbed + 0.05) Assert.True(m.Poses[b.Slot].Ball!.Value.Y < -30, at); }
                if (was is { } w && Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) is var d && d > worst.GetValueOrDefault(kind).D) worst[kind] = (d, at);
                (double X, double Y)? go = was is { } o ? (m.BallAt.X - o.X, m.BallAt.Y - o.Y) : null; if (lob && t > from + 0.15 && t < s.T0 - 0.02 && Math.Abs(t - b.Lobbed) > 0.05 && go is { } g && went is { } h && Math.Sqrt(Math.Pow(g.X - h.X, 2) + Math.Pow(g.Y - h.Y, 2)) is var j && j > jerk.GetValueOrDefault(kind).D) jerk[kind] = (j, at); went = go; was = m.BallAt;
                if (b.Block is BlockKind.Swat or BlockKind.Tip && b.Lands > 0 && Math.Abs(t - b.Lands) < 0.009) { low.Add(PixelArena.Sy(f.Ball.Y) - m.BallAt.Y); }
                if (b.Block == BlockKind.Pin && t > b.At + 0.02 && t < b.At + PixelRim.Holds - 0.02) glass.Add(Math.Abs(m.BallAt.X - PixelArena.Sx(Rim(s.Holder).X)));
                if (i++ % 9 == 0 && t < (lob ? s.T0 : b.At + PixelRim.Drops - 0.1)) { var px = m.Frame.Px.ToArray(); m.Draw(c.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{kind} {at}"); }
            }
        } }
        foreach (var (k, w) in worst) _out.WriteLine($"{k}: the ball moves at most {w.D:0.0} px in a sixtieth of a second, {w.At}; he rises or falls at most {hop[k].D:0.0}, {hop[k].At}{(jerk.TryGetValue(k, out var j) ? $"; its speed changes at most {j.D:0.0}, {j.At}" : "")}");
        _out.WriteLine($"{low.Count} first bounces, at most {low.Max():0.0} px off the floor"); Assert.True(low.Count > 12 && glass.Count > 20); Assert.All(low, x => Assert.InRange(x, 2, 7));
        _out.WriteLine($"a lean moves him at most {lean:0.0} px a frame; {held} frames with a lob in his hands"); Assert.True(held > 50 && lean < 2.5, $"{lean}");
        Assert.All(glass, x => Assert.InRange(x, 2, 8)); foreach (var (k, w) in worst) Assert.True(w.D < 9, $"{k} {w}"); foreach (var (k, w) in jerk) Assert.True(w.D < 3, $"{k} {w}"); foreach (var (k, w) in hop) Assert.True(w.D < 3, $"{k} {w}");
    }

    [Fact]
    public void Look()
    {
        if (Dir == null) return; var m = Match(); m.Marks.Show = 0; var got = new Dictionary<string, int>(); const int w = 110, h = 104, n = 11;
        foreach (var c in Trips()) { var beats = new PixelBeats(c); foreach (var (k, b, shot) in Of(beats))
        {
            if (got.GetValueOrDefault(k) >= 5) continue; got[k] = got.GetValueOrDefault(k) + 1; bool lob = k.StartsWith("lob"); double from = lob ? b.Lobbed - 0.42 : shot.T0 - 0.15, to = lob ? shot.T1 + 0.2 : b.At + 0.6; if (from < 0.1) continue;
            var s = new PixelCanvas(w * n, h); double t = Math.Max(0, from - 1.5); for (int i = 0; i < n; i++) { double end = from + (to - from) * i / (n - 1); for (; t <= end + 1e-9; t += 1 / 60.0) m.Draw(c.Sample(Math.Min(c.Length, t))); Cut(s, m.Frame, m.Feet[b.Slot].X, m.Feet[b.Slot].Y, w - 2, h, i * w, 0); } Save(s, $"{k}-{got[k]}", 2);
        } }
    }

    /// <summary>For looking at, only when asked: a real home game on the page, both cameras, at the first of each. HW_RIM: a club's abbreviation or name, then ":" and a month and day to play to (BOS:12-05).</summary>
    [AvaloniaFact]
    public void A_real_game_at_the_rim()
    {
        if (Environment.GetEnvironmentVariable("HW_RIM") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>(); var all = new Dictionary<string, int>(); PixelBeats? was = null; var moves = new List<(string Kind, PixelBeats.Beat Is, BallSegment Shot)>();
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v26-page-{club.ToLowerInvariant().Replace(' ', '-')}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 120_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; if (page.MatchFrame is not { Script: { } script } now) continue;
                if (was?.Script != script) { was = new PixelBeats(script); moves = Of(was); foreach (var x in moves) all[x.Kind] = all.GetValueOrDefault(x.Kind) + 1; }
                // (Only the frames near one that hasn't been pictured are drawn: a whole game would take most of an hour.)
                foreach (var (k, x, shot) in moves) { double at = k.StartsWith("lob") ? shot.T0 - 0.12 : x.At + 0.03; if (!got.Contains(k) && now.Time > at - 0.8 && now.Time < at + 0.1) { b.Render(court); if (now.Time > at) Shot(k); break; } }
                // (And the hall's word for a home side's lob, just after it is down.)
                foreach (var (k, x, shot) in moves) if (k == "lob" && shot.Holder < 5 && now.Time > shot.T1 + 0.05 && !got.Contains("word")) { b.Render(court); Shot("word"); }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps; {string.Join(", ", all.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; pictured {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
