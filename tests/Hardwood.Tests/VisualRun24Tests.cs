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

/// <summary>Visual run V24 (`claude/danny-pixel-100-ideas-dec28.md`, group 7: 15, 17, 18, 21, 22): floaters, fadeaways, finger rolls and reverse layups, and passes thrown as their distance and the passer ask.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun24Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun24Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);
    private static readonly PixelKit Green = PixelKit.Of(0xFF007A33, 0xFFBA9653), White = PixelKit.Of(0xFFF2F4F8, 0xFF00538C);
    private static PixelMatch Match() => new(new PixelArena(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", "BOSTON", "CELTICS", "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8)), Green, White, p => PlayerLook.Of(p, Day), p => p.Id % 55);
    private static List<Choreography>? _trips;
    private static List<Choreography> Trips() { if (_trips != null) return _trips; var all = new List<Choreography>(); foreach (int seed in new[] { 3, 5, 8, 13 }) MovementProbe.Play(seed, all.Add, stoppages: true, farBenches: true); return _trips = all; }
    private static string Kind(PixelBeats.Beat b) => b.Act == Act.Pass ? b.Pass.ToString() : b.Shot.ToString();

    private static void Save(PixelCanvas c, string name, int k = 1)
    {
        if (Dir == null) return; var px = new int[c.W * k * c.H * k]; for (int y = 0; y < c.H * k; y++) for (int x = 0; x < c.W * k; x++) px[y * c.W * k + x] = (int)(c.Get(x / k, y / k) | 0xFF000000);
        using var b = new SKBitmap(new SKImageInfo(c.W * k, c.H * k, SKColorType.Bgra8888, SKAlphaType.Opaque)); System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); Directory.CreateDirectory(Dir); using var f = File.Create(Path.Combine(Dir, $"v24-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }
    private static void Cut(PixelCanvas to, PixelCanvas from, double x, double y, int w, int h, int tx, int ty) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) to.Set(tx + i, ty + j, from.Get((int)x - w / 2 + i, (int)y - h + 14 + j)); }

    // ---------------------------------------------------------------- 15, 17, 18: the sort of shot
    [Fact]
    public void Each_sort_of_shot_is_one_he_could_be_taking()
    {
        var n = new Dictionary<(ShotZone, ShotKind), int>();
        foreach (var c in Trips()) foreach (var b in new PixelBeats(c).All.Where(b => b.Act is Act.Shoot or Act.Layup or Act.Dunk && !b.Floor))
        {
            var e = PixelBeats.ShotOf(c, c.Ball.First(s => s.Mode == BallMode.Shot && s.T0 == b.At))!; n[(e.Zone, b.Shot)] = n.GetValueOrDefault((e.Zone, b.Shot)) + 1; var p = c.Players[b.Slot]; var at = c.PositionOf(b.Slot, b.At); var foes = Enumerable.Range(b.Slot < 5 ? 5 : 0, 5).ToList();
            switch (b.Shot)
            {
                case ShotKind.Floater: Assert.Equal(ShotZone.ShortMid, e.Zone); Assert.True(p.HeightCm < PixelShots.TooBig); Assert.Contains(foes, o => c.Players[o].HeightCm >= PixelShots.Big && c.Players[o].HeightCm > p.HeightCm && c.PositionOf(o, b.At).DistanceTo(at) < 9); break;
                case ShotKind.Fade: Assert.True(e.Zone is ShotZone.ShortMid or ShotZone.LongMid); Assert.Contains(foes, o => c.PositionOf(o, b.At).DistanceTo(at) < PixelShots.Close); break;
                case ShotKind.FingerRoll or ShotKind.Reverse: Assert.Equal(Act.Layup, b.Act); Assert.True(p.Attributes[Attr.Dunk] < Choreography.DunkRating); if (b.Shot == ShotKind.Reverse) { var from = c.PositionOf(b.Slot, b.At - 0.6); Assert.True((from.Y - 25) * (at.Y - 25) <= 0 || Math.Abs(at.Y - 25) < 1); } break;
            }
        }
        foreach (var g in n.GroupBy(x => x.Key.Item1).OrderBy(g => g.Key)) _out.WriteLine($"{g.Key}: {string.Join(", ", g.OrderByDescending(x => x.Value).Select(x => $"{x.Key.Item2} {x.Value}"))}");
        foreach (var k in Enum.GetValues<ShotKind>()) Assert.True(n.Where(x => x.Key.Item2 == k).Sum(x => x.Value) > (k == ShotKind.Reverse ? 0 : 2), $"{k}");   // run 588: a reverse needs his path to cross the baseline: 1 in these four games
    }

    // ---------------------------------------------------------------- 21, 22: passes
    [Fact]
    public void A_pass_is_thrown_by_its_distance_and_by_who_throws_it()
    {
        var n = new Dictionary<PassKind, int>(); int best = 0, shown = 0;
        foreach (var c in Trips())
        {
            var beats = new PixelBeats(c); foreach (var b in beats.All.Where(b => b.Act == Act.Pass))
            {
                n[b.Pass] = n.GetValueOrDefault(b.Pass) + 1; double far = c.PositionOf(b.Slot, b.At).DistanceTo(c.PositionOf(b.With, b.End)); var a = c.Players[b.Slot].Attributes; bool great = (a[Attr.Passing] + a[Attr.CourtVision]) / 2.0 >= PixelPasses.Best, bounce = c.Drawn!.Bounces.Any(x => x.Holder < 0 && x.T > b.At && x.T < b.End); if (great) best++;
                switch (b.Pass)
                {
                    case PassKind.OneHand: Assert.True(far >= PixelPasses.Outlet); break;
                    case PassKind.Overhead: Assert.InRange(far, PixelPasses.Long, PixelPasses.Outlet); break;
                    case PassKind.Bounce: Assert.True(bounce); break;
                    case PassKind.NoLook or PassKind.Behind: Assert.True(c.ClockAt(b.At - 0.4) > c.ClockAt(b.At - 0.1)); { var from = c.PositionOf(b.Slot, b.At); Assert.True(from.X is > 1.6 and < 92.4 && from.Y is > 0.8 and < 49.2, $"{from}"); } Assert.True(great && far < PixelPasses.Long && !(b.Pass == PassKind.Behind && bounce)); shown++; break;
                }
                // (He has it as long as he needs for it.)
                if (b.Pass is PassKind.Overhead or PassKind.OneHand or PassKind.Behind) for (double t = b.At - PixelPasses.Takes(b.Pass) + 0.02; t < b.At - 0.01; t += 0.02) Assert.Equal(b.Slot, c.Drawn.At(t).Holder);
            }
        }
        _out.WriteLine($"{string.Join(", ", n.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; {best} by the best passers, {shown} of them shown off"); foreach (var k in Enum.GetValues<PassKind>()) Assert.True(n.GetValueOrDefault(k) > 2, $"{k}"); Assert.True(shown < best * 0.35);
    }

    /// <summary>The picture must not tell the result before the ball does: the same shot made, missed or blocked is the same sort of shot.</summary>
    [Fact]
    public void The_sort_of_shot_never_tells_the_result()
    {
        int n = 0, dunkers = 0;
        foreach (var c in Trips())
        {
            // (The whole of what he is drawn doing, not only the sort: a dunk is one for a made shot only, so a man who dunks never gets a sort that would tell it from one.)
            foreach (var s in c.Ball.Where(s => s.Mode == BallMode.Shot && s.Holder >= 0 && !s.FreeThrow))
            {
                if (PixelBeats.ShotOf(c, s) is not { } x) continue; int at = c.Moments.FindIndex(m => ReferenceEquals(m.E, x)); var was = c.Moments[at]; bool dunks = x.Zone == ShotZone.Rim && c.Players[s.Holder].Attributes[Attr.Dunk] >= Choreography.DunkRating; var seen = new List<PixelBeats.Beat>();
                foreach (var e in new[] { x with { Made = true, Other = null }, x with { Made = false, Other = null }, x with { Made = false, Other = c.Players[s.Holder < 5 ? 7 : 2] } }) { c.Moments[at] = (was.T, e); seen.Add(new PixelBeats(c).All.Single(b => b.Act is Act.Shoot or Act.Layup or Act.Dunk && !b.Floor && b.Slot == s.Holder && b.At == s.T0)); } c.Moments[at] = was;
                if (dunks) { Assert.All(seen, b => Assert.Equal(ShotKind.Plain, b.Shot)); dunkers++; } else { Assert.Single(seen.Select(b => (b.Act, b.Shot, b.From, b.To)).Distinct()); n++; }
            }
        }
        _out.WriteLine($"{n} shots drawn the same made, missed and blocked; {dunkers} at the rim by men who dunk, never a fancy layup"); Assert.True(n > 300 && dunkers > 20, $"{n} {dunkers}");
    }

    /// <summary>The ball never jumps, whatever the shot or the pass, from when he starts it until it is caught or at the rim; and a picture drawn twice is the same.</summary>
    [Fact]
    public void The_ball_does_not_jump_in_a_shot_or_a_pass()
    {
        var m = Match(); m.Marks.Show = 0; var seen = new Dictionary<string, int>(); var worst = new Dictionary<string, (double D, string At)>();
        foreach (var c in Trips()) foreach (var b in new PixelBeats(c).All.Where(b => b.Act is Act.Shoot or Act.Layup or Act.Pass && !b.Floor).ToList())
        {
            string k = Kind(b) == "Plain" ? "Plain " + b.Act : Kind(b); if ((seen[k] = seen.GetValueOrDefault(k) + 1) > 12) continue; (double X, double Y)? was = null; int i = 0;
            for (double t = Math.Max(0, b.From - 0.1); t < Math.Min(c.Length, b.End - 0.01); t += 1 / 60.0)
            {
                m.Draw(c.Sample(t)); if (was is { } w && Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) is var d && d > worst.GetValueOrDefault(k).D) worst[k] = (d, $"{t - b.At:0.00}"); was = m.BallAt;
                if (i++ % 9 == 0) { var px = m.Frame.Px.ToArray(); m.Draw(c.Sample(t)); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{k} {t - b.At:0.00}"); }
            }
        }
        foreach (var (k, w) in worst) _out.WriteLine($"{k} ({seen[k]}): the most in a sixtieth of a second {w.D:0.0} px, {w.At} s from it");
        foreach (var (k, w) in worst) Assert.True(w.D < 8, $"{k} {w}");
    }

    [Fact]
    public void Look()
    {
        if (Dir == null) return; var m = Match(); m.Marks.Show = 0; var got = new Dictionary<string, int>(); const int w = 100, h = 96, n = 9;
        foreach (var c in Trips()) foreach (var b in new PixelBeats(c).All)
        {
            if (b.Act is not (Act.Pass or Act.Shoot or Act.Layup) || b.Floor || b.At < 1) continue; string k = Kind(b); if (k is "Plain" or "Chest" || got.GetValueOrDefault(k) >= 4) continue; got[k] = got.GetValueOrDefault(k) + 1;
            var s = new PixelCanvas(w * n, h); double from = b.At - 0.36, to = b.At + 0.36, t = Math.Max(0, from - 1.5); for (int i = 0; i < n; i++) { double end = from + (to - from) * i / (n - 1); for (; t <= end + 1e-9; t += 1 / 60.0) m.Draw(c.Sample(Math.Min(c.Length, t))); Cut(s, m.Frame, m.Feet[b.Slot].X, m.Feet[b.Slot].Y, w - 2, h, i * w, 0); } Save(s, $"{k}-{got[k]}", 2);
        }
    }

    /// <summary>Who shows off with a pass: a few men in a league of real players, the best passers in it.</summary>
    [Fact]
    public void Only_a_few_men_show_off()
    {
        var teams = RealWorldData.NewWorld(2026, 2026).League.Teams; double Of(Player p) => (p.Attributes[Attr.Passing] + p.Attributes[Attr.CourtVision]) / 2.0; var men = teams.SelectMany(t => t.Roster).ToList(); var few = men.Where(p => Of(p) >= PixelPasses.Best).OrderByDescending(Of).ToList();
        _out.WriteLine($"{few.Count} of {men.Count}, at {teams.Count(t => t.Roster.Any(few.Contains))} of {teams.Count} clubs: {string.Join(", ", few.Take(25).Select(p => $"{p.Name} {Of(p):0.0}"))}"); Assert.InRange(few.Count, 10, men.Count / 8);
    }

    /// <summary>For looking at, only when asked: a real home game on the page, both cameras, at the first of each. HW_SHOTS: a club's abbreviation or name, then ":" and a month and day to play to (BOS:12-05).</summary>
    [AvaloniaFact]
    public void A_real_game_with_its_shots_and_passes()
    {
        if (Environment.GetEnvironmentVariable("HW_SHOTS") is not { Length: > 0 } ask || Dir == null) return; string club = ask.Split(':')[0]; DateOnly to = ask.Contains(':') ? DateOnly.ParseExact("2026-" + ask.Split(':')[1], "yyyy-MM-dd") : default;
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? w = null; PixelCourt.ForgetError(); AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
        try
        {
            var vm = new MainViewModel(); w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show(); var teams = RealWorldData.NewWorld(2026, 2026); var me = teams.League.Teams.Concat(teams.World.Clubs).Concat(teams.World.College!.Programs).First(t => t.Abbreviation == club && teams.League.Teams.Contains(t) || t.FullName.Contains(club) || t.City == club); var s = GameSession.NewGame(2026, me.Id, null); int days = 0;
            while (s.Today < to || !s.MyGames().Any(g => g.Date == s.Today && !g.Played && g.Home && !g.Neutral)) { s.AdvanceDay(); Assert.True(++days < 250); }
            var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; page.Play(0.05); if (page.MomentUp) page.SkipMomentCommand.Execute(null); var got = new HashSet<string>(); var all = new Dictionary<string, int>(); PixelBeats? was = null;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            void Shot(string name) { if (!got.Add(name)) return; foreach (bool whole in new[] { false, true }) { page.PixelWhole = whole; Settle(); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); f.Render(w!); Directory.CreateDirectory(Dir!); f.Save(Path.Combine(Dir!, $"v24-page-{club.ToLowerInvariant().Replace(' ', '-')}-{name}{(whole ? "-whole" : "")}.png")); } page.PixelWhole = false; }
            Settle(); var court = w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch"); _out.WriteLine($"{s.Today}: {page.AwayTeam.FullName} at {page.HomeTeam.FullName}"); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(1480, 900)); int steps = 0;
            for (; steps < 120_000 && !page.Complete; steps++)
            {
                page.Play(0.05); if (page.Complete) break; if (page.MatchFrame is not { Script: { } script } now) continue;
                if (was?.Script != script) { was = new PixelBeats(script); foreach (var x in was.All) if (x.Act is Act.Pass or Act.Shoot or Act.Layup && !x.Floor) all[Kind(x)] = all.GetValueOrDefault(Kind(x)) + 1; }
                // (Only the frames near one that hasn't been pictured are drawn: a whole game would take most of an hour.)
                foreach (var x in was!.All) if (x.Act is Act.Pass or Act.Shoot or Act.Layup && !x.Floor && Kind(x) is not ("Plain" or "Chest") and var k && !got.Contains(k) && now.Time > x.At - 0.7 && now.Time < x.At + 0.08) { b.Render(court); if (now.Time > x.At - (x.Act == Act.Pass ? 0.06 : 0.02)) Shot(k); break; }
            }
            var ms = court.FrameMs.Skip(5).OrderBy(x => x).ToList(); _out.WriteLine($"{steps} steps; {string.Join(", ", all.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}; pictured {string.Join(", ", got)}; {ms.Count} frames, median {ms[ms.Count / 2]:0.0} ms, 95% within {ms[(int)(ms.Count * 0.95)]:0.0} ms"); Assert.Null(PixelCourt.LastRenderError);
        }
        finally { w?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
