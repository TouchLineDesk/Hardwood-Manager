using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 541 (Danny's note `danny-match-discs-dec23`): the updated match discs. The ball handler's ring, the rim that
/// empties as he tires, the flashes, the guard's arms and the sprint trails, all read from what is already on screen.</summary>
[Collection(SharedUiState.Name)]
public class Run541MatchDiscTests
{
    private readonly ITestOutputHelper _out;
    public Run541MatchDiscTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Every_shot_block_and_steal_flashes_by_the_man_who_did_it()
    {
        int shots = 0, blocks = 0, steals = 0;
        MovementProbe.Play(3, c =>
        {
            foreach (var (t, e) in c.Moments)
            {
                if (e.Kind == PlayKind.Steal)
                {
                    var f = c.Sample(t + 0.1);
                    Assert.Equal(FlashKind.Steal, f.Stop?.Kind);
                    Assert.Same(e.Actor, f.Stop!.Who);
                    Assert.Equal(e.Home, f.Stop.Home);
                    Assert.True(f.StopAt.DistanceTo(c.PositionOf(f.Stop.Slot, t)) < 0.01);
                    steals++;
                }
                if (e.Kind != PlayKind.Shot) continue;
                shots++;
                if (!e.Blocked) continue;
                var b = c.Sample(t + 0.1);
                Assert.Equal(FlashKind.Block, b.Stop?.Kind);
                Assert.Same(e.Other, b.Stop!.Who);
                Assert.NotEqual(e.Home, b.Stop.Home);
                Assert.Same(e.Actor, b.Shot?.Who);
                blocks++;
            }
            Assert.Equal(c.Moments.Count(m => m.E.Kind == PlayKind.Shot), c.Flashes.Count(f => f.Kind == FlashKind.Shot));
            // The word has had its time by the end of the trip, so the next one doesn't cut it off.
            foreach (var f in c.Flashes.Where(f => f.Kind == FlashKind.Steal)) Assert.True(c.Length - f.T >= Choreography.StopFlash - 0.01);
        });
        _out.WriteLine($"{shots} shots, {blocks} blocks, {steals} steals");
        Assert.True(shots > 100 && blocks > 0 && steals > 3);
    }

    [Fact]
    public void Only_a_near_defender_guards_a_live_ball_and_only_a_full_run_leaves_a_trail()
    {
        int live = 0, guarded = 0, frames = 0, busy = 0, any = 0;
        MovementProbe.Play(5, c =>
        {
            for (double t = 0; t < c.Length; t += 0.1)
            {
                var f = c.Sample(t); frames++;
                int trails = f.Speeds.Count(v => MatchCourt.TrailLevel(v) > 0);
                if (trails > 0) any++;
                if (trails > 6) busy++;
                if (f.Holder >= 0 && (f.Holder < 5) == c.HomeOffense && t < c.DefenceUntil && Math.Abs(f.Players[f.Holder].X - 47) > 20) live++;
                if (f.Guard < 0) continue;
                guarded++;
                Assert.True(f.Holder >= 0 && f.Guard < 5 != f.Holder < 5, "a guard is on the other side");
                Assert.True(f.Players[f.Guard].DistanceTo(f.Players[f.Holder]) <= Choreography.GuardReach);
                Assert.True(c.ClockAt(t) > c.ClockAt(t + 0.1), "nobody guards a dead ball");
            }
            // Read back past the start of the trip, a run has no jump in it.
            for (int i = 0; i < 10; i++)
                Assert.True(c.PositionBack(i, -0.05).DistanceTo(c.PositionOf(i, 0)) < 0.05 * 30);
        }, stoppages: true);
        _out.WriteLine($"guarded {guarded} of {live} front-court frames with the ball held; a trail in {100.0 * any / frames:0.0}% of frames, seven or more in {100.0 * busy / frames:0.00}%");
        Assert.True(guarded > live / 2);
        Assert.True(busy < frames * 0.01);
        Assert.Equal(0, MatchCourt.TrailLevel(Motion.Run));
        Assert.Equal(0, MatchCourt.TrailLevel(Motion.Push));
        Assert.True(MatchCourt.TrailLevel(Motion.Lane) > 0);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_court_draws_each_mark_and_never_over_a_name()
    {
        var s = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026).League;
        var home = s.Teams.First(t => t.Abbreviation == "BOS"); var away = s.Teams.First(t => t.Abbreviation == "DAL");
        var who = home.Roster.Take(5).Concat(away.Roster.Take(5)).ToArray();
        var at = new Spot[10];
        for (int i = 0; i < 5; i++) { at[i] = new Spot(20 + i * 12, 12); at[5 + i] = new Spot(20 + i * 12, 38); }
        at[5] = new Spot(26, 12);
        ChoreoFrame F() => new(at, new double[10], new bool[10], new Spot(21, 13), 0, 0, 600, 0, 0, "", false, null, 0, true, who);
        var court = new MatchCourt
        {
            Width = 1160, Height = 760, Dress = ArenaDress.ForPro(home, away, "NBA"), HomeKit = Color.Parse("#007A33"), HomeTrim = Color.Parse("#BA9653"),
            AwayKit = Color.Parse("#F2F4F8"), AwayTrim = Color.Parse("#00538C"), Frame = F(),
        };
        var w = new Window { Width = 1160, Height = 760, Content = court };
        w.Show();
        try
        {
            var (scale, o) = MatchCourt.Fit(new Size(1160, 760), court.Reserve);
            double r = Math.Max(7, scale * 1.05);
            Color At(Spot p, double dx, double dy)
            {
                for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); court.InvalidateVisual(); w.CaptureRenderedFrame()?.Dispose(); }
                using var f = w.CaptureRenderedFrame()!;
                using var buf = f.Lock();
                int x = (int)Math.Round(o.X + p.X * scale + dx * r), y = (int)Math.Round(o.Y + p.Y * scale + dy * r);
                var px = new byte[4];
                System.Runtime.InteropServices.Marshal.Copy(buf.Address + y * buf.RowBytes + x * 4, px, 0, 4);
                bool bgra = buf.Format == Avalonia.Platform.PixelFormat.Bgra8888;
                return bgra ? Color.FromRgb(px[2], px[1], px[0]) : Color.FromRgb(px[0], px[1], px[2]);
            }
            static double Off(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
            // The ball handler's white ring (at the top, away from his name).
            Assert.True(Off(At(at[0], 0, -MatchCourt.HolderRingAt), Colors.White) < 120);
            Assert.True(Off(At(at[1], 0, -MatchCourt.HolderRingAt), Colors.White) > 120);
            // The rims: just before the top (99%) is dark once it has emptied; the first stretch says how tired he is.
            court.Energy = new Dictionary<Player, double> { [who[1]] = 1.0, [who[2]] = 0.80, [who[3]] = 0.60 };
            Assert.True(Off(At(at[1], 0.5, -0.866), Color.Parse("#BA9653")) < 60);
            Assert.True(Off(At(at[2], 0.5, -0.866), Color.Parse("#FF9430")) < 60);
            Assert.True(Off(At(at[3], 0.5, -0.866), Color.Parse("#FF4B3E")) < 60);
            Assert.True(Off(At(at[2], -0.5, -0.866), Color.Parse("#15181E")) < 60);
            // The man on the ball has his arms out; nobody else has.
            double ax = Math.Cos(-1.1) * 1.5, ay = Math.Sin(-1.1) * 1.5;   // his upper arm, away from the name under him
            Color none = At(at[5], ax, ay), other = At(at[7], ax, ay);
            court.Frame = F() with { Guard = 5 };
            Assert.True(Off(none, At(at[5], ax, ay)) > 60);
            Assert.True(Off(other, At(at[7], ax, ay)) < 10);
            // A steal's word sits clear of every man and name, and the names stay on top.
            court.Frame = F() with { Stop = new Flash(0, FlashKind.Steal, 7, false, who[7]), StopAt = at[7], StopAge = 0.2, Shot = new Flash(0, FlashKind.Shot, 3, true, who[3]), ShotAt = at[3], ShotAge = 0.1 };
            At(at[0], 0, 0);
            Assert.Equal("STEAL", court.LastWord);
            Assert.DoesNotContain(court.NamesDrawn, n => n.Box.Intersects(court.LastWordBox));
            Assert.Equal(10, court.NamesDrawn.Count);
            // The ball handler's name clears his ring.
            var mine = court.NamesDrawn.First(n => n.Who == who[0]).Box;
            Assert.True(mine.Y - (o.Y + at[0].Y * scale) >= r * MatchCourt.HolderRingAt);
            Assert.Null(MatchCourt.LastRenderError);
        }
        finally { w.Close(); }
    }

    [Fact]
    public void The_marks_show_on_the_floor_they_lie_on()
    {
        // Every NBA club's floor and every college's, with the home side's colours and a visitor's, and a painted cup floor.
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var floors = league.Teams.Select(t => (t, ArenaDress.ForPro(t, t, "NBA")))
            .Concat(world.College!.Programs.Select(t => (t, ArenaDress.For(t, null, t, world.College))));
        var tones = new HashSet<Color>();
        int n = 0, twoTone = 0;
        foreach (var (t, dress) in floors)
        {
            var (kit, trim) = LiveGameViewModel.HomeKits(t.PrimaryColor, t.SecondaryColor);
            foreach (var floor in new[] { MatchCourt.FloorTone(dress), Color.Parse(BroadcastPackage.CupWood) })
            {
                tones.Add(floor); n++;
                // Run 542: a two-tone campus floor has the lighter wood inside the arcs too, and the visitors' marks lie on both.
                var inner = floor == MatchCourt.FloorTone(dress) ? MatchCourt.InnerTone(dress) : null;
                if (inner != null) twoTone++;
                foreach (var wood in new[] { floor, inner ?? floor })
                {
                    Assert.True(ThemeService.Contrast(MatchCourt.OnFloor(floor, inner, trim, kit, Colors.White), wood) >= 1.5, $"{t.FullName} at home on {wood}");
                    foreach (var v in league.Teams)
                        Assert.True(ThemeService.Contrast(MatchCourt.OnFloor(floor, inner, Color.Parse(v.PrimaryColor), Color.Parse("#F2F4F8")), wood) >= 1.5, $"{v.FullName} at {t.FullName} on {wood}");
                }
                Assert.True(ThemeService.Contrast(MatchCourt.OnFloor(floor, trim, kit, Colors.White), floor) >= 1.5, $"{t.FullName} on {floor}");
            }
        }
        _out.WriteLine($"{n} floors, {tones.Count} tones");
        Assert.True(tones.Count >= 4 && twoTone > 0);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_live_page_gives_the_court_your_players_energy_as_the_panel_has_it()
    {
        Assert.Equal(new EngineConfig().SubOutEnergy, MatchCourt.WornBelow);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run541-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
        MainWindow? w = null;
        try
        {
            var vm = new MainViewModel();
            w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; w.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.SelectedTeam = start.Teams.First(t => t.Team.Abbreviation == "BOS"); start.NewGame();
            var s = vm.Session!;
            var us = s.HumanTeam; var them = s.League.Teams.First(t => t.Abbreviation == "DAL");
            var game = new GameSimulator().StartLive(them, us, s.League.Rules, 314, s.Today);   // away, so your men are 5–9
            var page = new LiveGameViewModel(vm, game, new()); vm.InLiveGame = true; vm.CurrentPage = page;
            void Settle() { for (int i = 0; i < 5; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w!.UpdateLayout(); } }
            Settle();
            var court = w.GetVisualDescendants().OfType<MatchCourt>().Single(v => v.IsEffectivelyVisible);
            Assert.NotNull(court.Energy);
            page.PlayPause();
            Choreography? seen = null; int trips = 0, pictures = 0;
            var before = us.Roster.ToDictionary(p => p, game.EnergyOf);
            for (int i = 0; i < 60_000 && trips < 60; i++)
            {
                page.Play(0.05);
                if (page.Script is { } sc && !ReferenceEquals(sc, seen))
                {
                    seen = sc; trips++;
                    Assert.Same(page.CourtEnergy, court.Energy);
                    Assert.Equal(us.Roster.ToHashSet(), court.Energy!.Keys.ToHashSet());
                    Assert.All(us.Roster, p => Assert.Equal(before[p], court.Energy[p], 9));
                    before = us.Roster.ToDictionary(p => p, game.EnergyOf);
                }
                if (dir != null && pictures < 12 && page.MatchFrame is { } f && (f.StopAge is > 0.2 and < 0.26 || f.ShotAge is > 0.2 and < 0.26 || f.Guard >= 0 && i % 211 == 0))
                {
                    Settle(); Directory.CreateDirectory(dir);
                    for (int k = 0; k < 2; k++) { court.InvalidateVisual(); w.CaptureRenderedFrame()?.Dispose(); }
                    using var shot = w.CaptureRenderedFrame(); shot?.Save(Path.Combine(dir, $"run541-{pictures++}.png"));
                }
            }
            Assert.True(trips >= 60);
            page.Open("subs"); Settle();
            var row = page.OurFive.First();
            Assert.Contains("rim", row.Tip);
            Assert.All(page.TheirFive, x => Assert.Null(x.Tip));
            Assert.Null(MatchCourt.LastRenderError);
        }
        finally
        {
            w?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
