using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Portraits;
using Hardwood.Core.Presentation;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.PixelArt;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Visual run V11 (`claude/danny-pixel-match-view-dec25.md`, PV9): more moves, and the small things left over from the slices before it.</summary>
[Collection(SharedUiState.Name)]
public class VisualRun11Tests
{
    private readonly ITestOutputHelper _out;
    public VisualRun11Tests(ITestOutputHelper output) => _out = output;
    private static string? Dir => Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
    private static readonly DateOnly Day = new(2026, 11, 5);

    private static PixelArena Arena(string left = "BOSTON", string right = "CELTICS") => new(PixelCourt.House(new ArenaDress("#007A33", "#BA9653", "#F4F1EA", left, right, "", null, "BOS", false), CourtMarkings.Nba, 0xFF007A33, 0xFFF2F4F8));
    private static PixelMatch Match(PixelArena? arena = null) => new(arena ?? Arena(), PixelKit.Of(0xFF007A33, 0xFFBA9653), PixelKit.Of(0xFFF2F4F8, 0xFF00538C), p => PlayerLook.Of(p, Day), p => p.Id % 55);

    private static List<Choreography>? _games;
    /// <summary>Two games' trips, one of them against a defence that switches everything.</summary>
    private static List<Choreography> Games()
    {
        if (_games != null) return _games; var all = new List<Choreography>(); MovementProbe.Play(3, all.Add, stoppages: true);
        MovementProbe.Play(5, all.Add, stoppages: true, coach: g => { g.Result.Home.Team.Tactic.Scheme = DefensiveScheme.SwitchEverything; g.Result.Away.Team.Tactic.Scheme = DefensiveScheme.SwitchEverything; }); return _games = all;
    }

    private static void Strip(PixelMatch m, Choreography c, int slot, double from, double to, string name, int n = 8)
    {
        if (Dir is not { } dir) return; Directory.CreateDirectory(dir); const int W = 96, H = 84, K = 3; using var b = new SKBitmap(new SKImageInfo(W * K * n, H * K, SKColorType.Bgra8888, SKAlphaType.Opaque)); var px = new int[W * K * n * H * K];
        for (int i = 0; i < n; i++)
        {
            double end = from + (to - from) * i / (n - 1); for (double t = Math.Max(0, end - 0.4); t <= end + 1e-9; t += 1 / 30.0) m.Draw(c.Sample(t)); var pic = m.Draw(c.Sample(end)); int x0 = (int)m.Feet[slot].X - W / 2, y0 = (int)m.Feet[slot].Y - H + 20;
            for (int y = 0; y < H * K; y++) for (int x = 0; x < W * K; x++) px[y * W * K * n + i * W * K + x] = (int)pic.Get(x0 + x / K, y0 + y / K);
        }
        System.Runtime.InteropServices.Marshal.Copy(px, 0, b.GetPixels(), px.Length); using var f = File.Create(Path.Combine(dir, $"v11-{name}.png")); b.Encode(f, SKEncodedImageFormat.Png, 100);
    }

    /// <summary>Every new move turns up in two games, for as long as a move takes, and each is a man who is there to make it.</summary>
    [Fact]
    public void The_new_moves_are_made_by_the_men_the_play_gives_them()
    {
        var m = Match(); var seen = new Dictionary<string, List<double>>(); var shown = new Dictionary<string, int>(); int trip = 0;
        void Saw(string what, Choreography c, int slot, double from, double to) { if (!seen.TryGetValue(what, out var l)) seen[what] = l = new(); l.Add(to - from); if (l.Count <= 3) Strip(m, c, slot, Math.Max(0, from - 0.15), Math.Min(c.Length, to + 0.25), $"{what}-{l.Count}"); }
        foreach (var c in Games())
        {
            trip++; var b = new PixelBeats(c);
            foreach (var x in b.All) if (x.Act is Act.Inbound or Act.Post or Act.Call or Act.Chin or Act.Scoop) Saw(x.Act.ToString(), c, x.Slot, x.From, x.To);
            if (PixelMoves.Caller(c) is { } up) Saw("Raise", c, up.Slot, up.From, up.To);
            foreach (var p in PixelMoves.Pointers(c)) Saw("Point", c, p.Slot, p.From, p.To);
        }
        foreach (var (what, l) in seen) _out.WriteLine($"{what}: {l.Count} in {trip} trips, {l.Average():0.00} s on average, {l.Min():0.00} to {l.Max():0.00}");
        foreach (string what in new[] { "Inbound", "Post", "Call", "Chin", "Scoop", "Raise", "Point" }) { Assert.True(seen.ContainsKey(what), what); Assert.All(seen[what], x => Assert.InRange(x, 0.15, 6.5)); }
        // A hand up for the play is for the calls that matter, not every trip.
        Assert.True(seen["Raise"].Count < trip * 0.35, $"{seen["Raise"].Count} of {trip}");
    }

    /// <summary>The ball goes up over his head for a throw-in and comes down to the man it is for, without a jump; a man posting up has his back to the rim and the ball away from it; everybody stays on his spot.</summary>
    [Fact]
    public void The_ball_goes_with_the_moves_and_nobody_is_moved()
    {
        var m = Match(); int ins = 0, posts = 0, frames = 0; double worst = 0, usual = 0;
        foreach (var c in Games())
        {
            var b = new PixelBeats(c); var mine = b.All.Where(x => x.Act is Act.Inbound or Act.Post).ToList(); if (mine.Count == 0) continue;
            foreach (var x in mine)
            {
                (double X, double Y)? was = null; bool released = false;
                for (double t = Math.Max(0, x.From - 0.2); t < Math.Min(c.Length, x.End + 0.3); t += 1 / 60.0)
                {
                    var f = c.Sample(t); m.Draw(f); frames++; for (int i = 0; i < 10; i++) { Assert.Equal(PixelArena.Sx(f.Players[i].X), m.Feet[i].X, 6); Assert.Equal(PixelArena.Sy(f.Players[i].Y), m.Feet[i].Y, 6); }
                    double step = was is { } w ? Math.Sqrt(Math.Pow(m.BallAt.X - w.X, 2) + Math.Pow(m.BallAt.Y - w.Y, 2)) : 0; was = m.BallAt; if (t > x.From && t < x.To) worst = Math.Max(worst, step); else usual = Math.Max(usual, step);
                    if (x.Act == Act.Inbound && !released && t >= x.At - 0.05 && t < x.At) { released = true; ins++; Assert.True(m.Feet[x.Slot].Y - m.BallAt.Y > 27, $"{m.Feet[x.Slot].Y - m.BallAt.Y:0} px up"); }
                    if (x.Act == Act.Post && t > x.From + 0.45 && t < x.To - 0.2 && m.Acts[x.Slot] == Act.Post)
                    {
                        posts++; double rx = (x.Slot < 5 ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft) - f.Players[x.Slot].X, ry = 25 - f.Players[x.Slot].Y; var p = m.Poses[x.Slot];
                        Assert.True(p.FaceX * rx * PixelArena.FootX + p.FaceY * ry * PixelArena.FootY <= 0.01, $"faces {p.FaceX:0.0},{p.FaceY:0.0}, the rim is {rx:0.0},{ry:0.0} off");
                    }
                }
            }
        }
        _out.WriteLine($"{ins} throw-ins, {posts} frames of posting up, {frames} in all; the ball moved at most {worst:0.0} px in a sixtieth of a second in them, {usual:0.0} beside them"); Assert.True(ins > 5 && posts > 60); Assert.True(worst < 14 && usual < 14, $"{worst:0.0} {usual:0.0}");
    }

    /// <summary>A paused picture drawn again is the same picture, in every move and at the points on the basket, in a view just opened as in one that has been running.</summary>
    [Fact]
    public void A_moment_drawn_twice_is_the_same_picture()
    {
        var arena = Arena(); var running = Match(arena); var counts = new Dictionary<Act, int>(); int looked = 0;
        foreach (var c in Games()) foreach (var x in new PixelBeats(c).All.Where(x => x.Act is Act.Inbound or Act.Post or Act.Call or Act.Chin or Act.Scoop))
        {
            if (counts.GetValueOrDefault(x.Act) >= 5) continue; counts[x.Act] = counts.GetValueOrDefault(x.Act) + 1; double next = x.From;
            for (double t = Math.Max(0, x.From - 0.2); t < Math.Min(c.Length, Math.Max(x.To, x.End)); t += 1 / 30.0)
            {
                var f = c.Sample(t); running.Draw(f); if (t < next) continue; next += 0.08; looked++;
                foreach (var m in new[] { running, Match(arena) }) { m.Draw(f); var at = m.BallAt; var px = m.Frame.Px.ToArray(); m.Draw(f); Assert.Equal(at, m.BallAt); Assert.True(px.AsSpan().SequenceEqual(m.Frame.Px), $"{x.Act} at {t - x.At:0.00}, {(m == running ? "running" : "just opened")}"); }
            }
        }
        _out.WriteLine($"{looked} moments"); Assert.Equal(5, counts.Count);
    }

    /// <summary>H946: "+2" goes up over the names, not on them.</summary>
    [Fact]
    public void The_points_never_cover_a_name()
    {
        var m = Match(); int pops = 0, raised = 0;
        foreach (var c in Games().Where((_, i) => i % 3 == 0)) foreach (var (t, e) in c.Moments)
        {
            if (!e.Made || e.Kind is not (PlayKind.Shot or PlayKind.FreeThrow)) continue;
            for (double at = t - 0.3; at < Math.Min(c.Length, t + 1); at += 0.1)
            {
                m.Draw(c.Sample(at)); double plain = PixelArena.Sy(25) - PixelArena.Rim - 30;
                foreach (var p in m.PopAt) { pops++; if (p.Y < plain - 14) raised++; foreach (var n in m.Marks.Names) Assert.False(p.X < n.X + n.W && n.X < p.X + p.W && p.Y < n.Y + n.H && n.Y < p.Y + p.H, $"over {n.Name} at {at:0.0}"); }
            }
        }
        _out.WriteLine($"{pops} looked at, {raised} of them lifted"); Assert.True(pops > 200 && raised > 0);
    }

    /// <summary>The names on the baselines are clear of the hoops' arms unless one is too long for the room under them.</summary>
    [Theory]
    [InlineData("BOSTON", "CELTICS", true, true)]
    [InlineData("SACRAMENTO", "JAZZ", true, true)]
    [InlineData("MISSISSIPPI VALLEY STATE", "DELTA DEVILS", false, false)]
    [InlineData("GEORGIA SOUTHERN", "EAGLES", false, true)]
    public void The_baselines_names_stand_clear_of_the_arms(string left, string right, bool lowLeft, bool lowRight)
    {
        var a = Arena(left, right); Assert.Equal((lowLeft, lowRight), a.NamesLow);
        // No lettering from under the arm to the top of the floor.
        foreach (bool r in new[] { false, true }) if (r ? lowRight : lowLeft) for (int x = r ? PixelArena.X0 + PixelArena.CourtW + 6 : PixelArena.X0 - PixelArena.ApronX + 6; x < (r ? PixelArena.X0 + PixelArena.CourtW + PixelArena.ApronX - 6 : PixelArena.X0 - 6); x++)
            for (int y = PixelArena.Y0 + 4; y < PixelArena.Y0 + PixelArena.CourtH / 2 - PixelArena.UnderArm; y++) Assert.True(PixelCanvas.Luma(a.Still.Get(x, y)) < 0.6, $"{x},{y}");
    }

    /// <summary>A pixel view opened in the middle of a game knows who has just sat down.</summary>
    [Fact]
    public void A_view_opened_in_mid_game_has_the_towels()
    {
        var all = Games(); var c = all.First(x => x.Input is { Index: > 30, Events.Count: > 0 }); var home = all.SelectMany(x => x.Players[..5]).Distinct().ToList(); var away = all.SelectMany(x => x.Players[5..]).Distinct().ToList();
        typeof(Choreography).GetProperty(nameof(Choreography.Input))!.SetValue(c, c.Input with { Dressed = home.Concat(away).ToList(), HomeDressed = home.ToHashSet() });
        var off = home.Concat(away).Where(p => !c.Players.Contains(p)).ToList(); int Towels(int ago) { var m = Match(); m.People = new CourtPeople { Played = off.ToHashSet(), LastOn = off.ToDictionary(p => p, _ => c.Input.Index - ago) }; m.Draw(c.Sample(c.Length / 2)); return m.Benches.Towels; }
        Assert.Equal(0, Towels(PixelBench.TowelFor + 1)); Assert.True(Towels(3) > 2);
    }

    // ---------------------------------------------------------------- on the page
    private static void OnGame(LiveGameViewModel page, MainWindow w, string name, int width, int height)
    {
        for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } if (Dir is not { } dir) { w.CaptureRenderedFrame()?.Dispose(); return; }
        Directory.CreateDirectory(dir); using var f = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height)); f.Render(w); f.Save(Path.Combine(dir, $"v11-{name}.png"));
    }
    private static void InWindow(Action<MainWindow, MainViewModel> body, AppSettings settings, int width = 1480, int height = 900)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null; PixelCourt.ForgetError();
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json"); AppSettings.Use(settings);
        try { var vm = new MainViewModel(); window = new MainWindow { DataContext = vm, Width = width, Height = height }; window.Show(); body(window, vm); Assert.Null(PixelCourt.LastRenderError); }
        finally { window?.Close(); try { File.Delete(AppSettings.FilePath); } catch { } AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }

    /// <summary>The disc view keeps count too, so changing over in the middle of a game shows who has just come off.</summary>
    [AvaloniaFact]
    public void The_page_counts_the_trips_in_either_view() => InWindow((w, vm) =>
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); while (!s.MyGames().Any(g => g.Date == s.Today && !g.Played)) s.AdvanceDay();
        var (live, played) = s.BeginLiveDay(); vm.AttachSession(s); var page = new LiveGameViewModel(vm, live!, played) { PauseAtBreaks = false }; vm.InLiveGame = true; vm.CurrentPage = page; Assert.False(page.PixelView);
        var five = page.MatchFrame!.Who.ToHashSet(); int looks = 0; while (page.MatchFrame!.Who.All(five.Contains) && looks++ < 60000) page.Play(0.1);
        page.PixelView = true; for (int i = 0; i < 160; i++) page.Play(0.05); OnGame(page, w, "mid-game", 1480, 900); var off = five.Where(p => !page.MatchFrame!.Who.Contains(p)).ToList();
        Assert.NotEmpty(off); Assert.All(off, p => Assert.True(page.PixelPeople!.LastOn[p] > 0)); Assert.True(w.GetVisualDescendants().OfType<PixelCourt>().First(c => c.Name == "PixelMatch").Match!.Benches.Towels >= 1);
    }, new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = false });

    /// <summary>H935: real faces chosen with no pack on the PC: the pixel men stay, and the setting says why. The Squad page shows them too.</summary>
    [AvaloniaFact]
    public void Without_a_face_pack_the_pixel_men_stay() => InWindow((w, vm) =>
    {
        var s = GameSession.NewGame(2026, RealWorldData.NewWorld(2026, 2026).League.Teams.First(t => t.Abbreviation == "BOS").Id, null); vm.AttachSession(s); var man = s.HumanTeam.Roster[0];
        byte[] Face() { var a = new Avatar { Player = man, Team = s.HumanTeam, Width = 48, Height = 48 }; a.Measure(new Size(48, 48)); a.Arrange(new Rect(0, 0, 48, 48)); using var b = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(48, 48)); b.Render(a); using var m = new MemoryStream(); b.Save(m); return m.ToArray(); }
        var pixel = Face(); AppSettings.Current.PixelCards = false; Assert.Equal(pixel, Face());
        var settings = new GraphicsSettingsViewModel(() => Array.Empty<(string, IEnumerable<Team>)>()); settings.FaceFolder = Path.Combine(Path.GetTempPath(), "no-such-pack"); Assert.Contains("No face pack was found", settings.CardsNote);
        vm.Navigate("Roster"); if (((RosterViewModel)vm.CurrentPage!).Rows is { Count: > 0 } rows) ((RosterViewModel)vm.CurrentPage!).Selected = rows[1]; OnGame(null!, w, "squad", 1480, 900); Assert.True(w.GetVisualDescendants().OfType<Avatar>().Count(a => a.IsEffectivelyVisible && a.Player != null) >= 8);
    }, new AppSettings { AutoPortraits = false, StudioShow = false });

    /// <summary>For looking at: careers played as they come, and each kind of special night the club has, home or away, on the page. HW_NIGHTS lists the clubs (an abbreviation, or part of a program's name).</summary>
    [AvaloniaFact]
    public void Nights()
    {
        if (Environment.GetEnvironmentVariable("HW_NIGHTS") is not { Length: > 0 } clubs || Dir == null) return;
        foreach (string club in clubs.Split(',')) InWindow((w, vm) =>
        {
            var l = RealWorldData.NewWorld(2026, 2026); var s = GameSession.NewGame(2026, l.League.Teams.FirstOrDefault(t => t.Abbreviation == club)?.Id ?? l.World.College!.Programs.First(p => p.FullName.Contains(club)).Id, null); vm.AttachSession(s); var seen = new HashSet<string>(); int year = s.League.Season;
            var log = new List<string>();
            for (int day = 0; day < 330 && s.League.Season == year && s.Phase != SessionPhase.Offseason; day++)
            {
                var (live, played) = s.BeginLiveDay(); if (live == null) { s.FinishLiveDay(null, played); continue; }
                var page = new LiveGameViewModel(vm, live, played) { PauseAtBreaks = false }; var n = page.PixelNight; string prize = (n?.HomePrize ?? "") + (n?.AwayPrize ?? "");
                string kind = $"{n?.Theme.Kind}{(n?.Theme.Hats > 0 ? "-hats" : "")}{(prize.Length > 0 ? "-prize" : "")}{(n?.Seniors.Count > 0 ? "-seniors" : "")}{(n?.Back != null ? "-return" : "")}{(n?.Split == true ? "-split" : "")}";
                if (n != null && kind != "Regular" && seen.Add(kind))
                {
                    vm.InLiveGame = true; vm.CurrentPage = page; string name = $"night-{club}-{kind}"; page.Play(0.05); bool intro = page.MomentUp;
                    if (intro) { while (page.MomentUp && page.MomentAt < 4.4) page.Play(0.05); OnGame(page, w, name + "-0", 1480, 900); page.SkipMomentCommand.Execute(null); }
                    for (int i = 0; i < 700; i++) page.Play(0.05); OnGame(page, w, name + "-1", 1480, 900); page.PixelWhole = true; OnGame(page, w, name + "-2", 1480, 900); page.PixelWhole = false;
                    if (prize.Length > 0) { page.PlayThrough(0.5); if (page.MomentUp) { for (double t = 0; t < 7; t += 0.05) page.Play(0.05); OnGame(page, w, name + "-3", 1480, 900); page.SkipMomentCommand.Execute(null); } }
                    log.Add($"{s.Today:MMM d}: {kind}, {page.HomeTeam.FullName} v {page.AwayTeam.FullName}, prize '{prize}'{(intro ? ", introduced" : "")}, {page.HomeScore}-{page.AwayScore}");
                }
                if (!page.Complete) page.SimToEnd(); vm.InLiveGame = false; s.FinishLiveDay(live, played); ((Avalonia.Threading.DispatcherTimer)typeof(LiveGameViewModel).GetField("_timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(page)!).Stop();
            }
            File.WriteAllLines(Path.Combine(Dir!, $"nights-{club}.txt"), log.Append($"to {s.Today}, {s.Phase}"));
        }, new AppSettings { AutoPortraits = false, StudioShow = false, PixelMatch = true });
    }
}
