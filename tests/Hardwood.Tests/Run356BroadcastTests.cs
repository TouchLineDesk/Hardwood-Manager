using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 356 (queue item 8, part 2; Danny's broadcast note, Dec 5): who shows which game, and each broadcast's look.</summary>
[Collection(SharedUiState.Name)]
public class Run356BroadcastTests
{
    private readonly ITestOutputHelper _out;
    public Run356BroadcastTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_shipped_channels_read_and_a_players_own_file_replaces_them()
    {
        var b = Broadcasters.Shipped;
        Assert.Equal("HSN", b.National("top")[0].Code);
        Assert.Equal("Estonia Hoops TV", b.National("Estonia")[0].Name);
        Assert.Equal("ABA TV", b.National("ABA")[0].Code);
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        Assert.DoesNotContain(b.All, o => world.Competitions.Any(c => c.Profile.Short == o.Code));   // a channel never borrows a league's logo file
        Assert.Equal(b.All.Count(), b.All.Select(o => o.Code).Distinct().Count());
        // Nothing real ships.
        string[] real = { "ESPN", "NBC", "CBS", "FOX", "ABC", "TNT", "NESN", "YES", "MSG", "Bally", "FanDuel", "SportsNet", "Peacock", "DAZN", "Movistar", "Altitude", "Marquee", "Monumental", "Spectrum" };
        Assert.DoesNotContain(b.All, o => real.Any(r => o.Name.Split(' ').Contains(r, StringComparer.OrdinalIgnoreCase) || o.Code == r));

        var dir = Path.Combine(Path.GetTempPath(), $"hw-run356-{Guid.NewGuid():N}");
        try
        {
            Assert.Null(Broadcasters.Use(dir));
            Assert.True(Broadcasters.WriteTo(dir));
            Assert.False(Broadcasters.WriteTo(dir));   // never over his own
            var path = Path.Combine(dir, Broadcasters.FileName);
            var text = File.ReadAllText(path);
            File.WriteAllText(path, text.Replace("Bay State Sports", "My Channel"));
            Assert.True(Broadcasters.Use(dir));
            Assert.Equal("My Channel", Broadcasters.Current.Regional["Boston"].Name);
            foreach (var bad in new[] { "{", "{}", "null", text.Replace("#0D1B3D", "navy"), text.Replace("\"code\": \"HSN\"", "\"code\": null") })
            {
                File.WriteAllText(path, bad);
                Assert.False(Broadcasters.Use(dir));
                Assert.Same(Broadcasters.Shipped, Broadcasters.Current);
            }
        }
        finally { Broadcasters.Use(null); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Every_look_reads_in_every_clubs_colours()
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        var top = Broadcasters.Shipped.National("top")[0];
        int n = 0;
        foreach (var t in league.Teams.Concat(world.College!.Programs).Concat(world.Clubs))
            foreach (var night in new[]
            {
                new BroadcastNight(BroadcastKind.Regional, Broadcasters.Shipped.RegionalOf(t), "S", "T"),
                new BroadcastNight(BroadcastKind.National, top, "S", "T"),
                new BroadcastNight(BroadcastKind.National, top with { Back = "#FFFFFF", Ink = "#102040" }, "S", "T"),   // a player's own light channel
                new BroadcastNight(BroadcastKind.Holiday, top, "S", "T", Holiday: HolidayLook.On(new DateOnly(2026, 12, 25))),
                new BroadcastNight(BroadcastKind.Event, top, "S", "T"),
            })
            {
                var p = BroadcastPackage.For(night, ArenaDress.ForPro(t, t, "NBA"), t);
                foreach (var (ink, back) in new[] { (p.NetInk, p.NetBack), (p.BugTopInk, p.BugTop), (p.Accent, p.ClockBack), ("#E8EBF0", p.TickBack), ("#E8EBF0", p.ClockBack) }.Concat(p.DressesFloor ? new[] { (p.ApronInk, p.Apron) } : Array.Empty<(string, string)>()))
                    Assert.True(BroadcastPackage.Contrast(ink, back) >= 4.5, $"{t.FullName} {night.Kind}: {ink} on {back}");
                n++;
            }
        _out.WriteLine($"{n} looks");
    }

    [Fact]
    public void Midweek_is_regional_the_weekend_takes_the_best_games_and_the_holidays_go_national()
    {
        int id = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026).League.Teams[0].Id;
        var s = GameSession.NewGame(2026, id, null);
        var kinds = new Dictionary<BroadcastKind, int>();
        foreach (var t in s.League.Teams.Take(1))
            foreach (var g in s.MyGames())
            {
                var b = s.BroadcastFor(g);
                kinds[b.Kind] = kinds.GetValueOrDefault(b.Kind) + 1;
                bool holiday = HolidayLook.On(g.Date) != null, weekend = g.Date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;
                if (g.Stage == NbaCup.Name) Assert.Equal(BroadcastKind.Cup, b.Kind);
                else if (holiday) Assert.Equal(BroadcastKind.Holiday, b.Kind);
                else if (!weekend && g.Date != s.OpeningNight)
                {
                    Assert.Equal(BroadcastKind.Regional, b.Kind);
                    Assert.Equal(Broadcasters.Current.RegionalOf(g.Home ? s.HumanTeam : g.Opponent).Name, b.Outlet.Name);   // the home club's channel
                }
            }
        _out.WriteLine(string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}")));
        Assert.True(kinds[BroadcastKind.Regional] > 40);
        var home = s.MyGames().First(g => g.Home && s.BroadcastFor(g).Kind == BroadcastKind.Regional);
        Assert.Equal("BAY STATE SPORTS · CELTICS LIVE", s.BroadcastFor(home).Slot);
        // A better record and a bigger following draw more; the record outweighs the following once it's made.
        Assert.True(GameSession.SpotlightDraw((30, 40), 0.5, 50) > GameSession.SpotlightDraw((12, 40), 0.5, 90));
        Assert.True(GameSession.SpotlightDraw((0, 0), 0.7, 80) > GameSession.SpotlightDraw((0, 0), 0.3, 40));
        Assert.Equal("MLK DAY", HolidayLook.On(new DateOnly(2027, 1, 18))!.Name);
        Assert.Equal("THANKSGIVING", HolidayLook.On(new DateOnly(2026, 11, 26))!.Name);
        Assert.Null(HolidayLook.On(new DateOnly(2026, 11, 25)));
    }

    [AvaloniaFact]
    public void Every_holiday_and_special_floor_draws()
    {
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        var bos = league.Teams.First(t => t.Abbreviation == "BOS");
        var top = Broadcasters.Shipped.National("top")[0];
        foreach (var day in new[] { new DateOnly(2026, 12, 25), new DateOnly(2026, 11, 26), new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 18) })
        {
            var h = HolidayLook.On(day)!;
            var bare = ArenaDress.ForPro(bos, league.Teams[1], "NBA");
            var pk = BroadcastPackage.For(new(BroadcastKind.Holiday, top, "HSN " + h.Name, h.Name, Holiday: h), bare, bos, "TD Garden", 18);
            var court = new MatchCourt { Dress = BroadcastPackage.Dress(bare, pk), Width = 1160, Height = 720, HomeKit = Avalonia.Media.Color.Parse(bos.PrimaryColor) };
            var w = new Window { Content = court, Width = 1160, Height = 720 };
            w.Show(); Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            w.CaptureRenderedFrame()?.Dispose();
            using var f = w.CaptureRenderedFrame();
            Assert.Null(MatchCourt.LastRenderError);
            if (dir != null) { Directory.CreateDirectory(dir); f!.Save(Path.Combine(dir, $"run356-floor-{day:MMdd}.png")); }
            w.Close();
        }
    }

    /// <summary>A season's nights on the live screen, each kind the first time it comes up: the bug, the strip and the floor wear
    /// it, nothing is cut, and the box score afterwards names the same channel. To New Year by default; with
    /// HW_SCREENSHOT_DIR the whole season, playoffs included.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_kind_of_night_wears_its_own_broadcast(bool college)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        MainWindow? window = null;
        try
        {
            var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = college ? world.College!.Programs.First(t => t.FullName.StartsWith("Duke")).Id : league.Teams.First(t => t.Abbreviation == "SAS").Id;
            var s = GameSession.NewGame(2026, id, null);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Shot(string name) { if (dir == null) return; Directory.CreateDirectory(dir); Settle(); w.CaptureRenderedFrame()?.Dispose(); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run356-{(college ? "college" : "pro")}-{name}.png")); }
            var seen = new HashSet<string>();
            var until = new DateOnly(2027, dir != null ? 7 : 1, 2);
            while (s.Today < until && s.Phase != SessionPhase.Offseason)
            {
                var next = s.HumanPlaysToday ? s.NextClubGame : null;
                if (next == null || next.Date != s.Today) { s.AdvanceDay(); continue; }
                var b = s.BroadcastFor(next);
                string tag = b.Kind switch { BroadcastKind.Holiday => b.Holiday!.Name, BroadcastKind.Event => b.Title, BroadcastKind.Playoffs => b.Title, _ => b.Kind.ToString() };
                if (!seen.Add(tag)) { s.AdvanceDay(); continue; }
                var (game, played) = s.BeginLiveDay();
                if (game == null) continue;
                vm.InLiveGame = true;
                var page = new LiveGameViewModel(vm, game, played) { PauseAtBreaks = false };
                vm.CurrentPage = page; Settle();
                _out.WriteLine($"{s.Today:MMM d ddd} {tag}: {page.SlotLine} [{page.Look.TickLabel}] floor {page.FloorDress.Broadcast!.SideTop} / {page.FloorDress.Broadcast.SideBottom}");
                Assert.Equal(b.Slot, page.SlotLine);
                for (int i = 0; i < 200; i++) page.Play(1.0 / 30);
                string file = string.Concat(tag.ToLowerInvariant().Where(char.IsLetterOrDigit));
                foreach (var (size, scale) in new[] { (new Size(1280, 800), 1.3), (new Size(1480, 900), 1.0) })
                {
                    w.ApplyScale(scale); w.Width = size.Width; w.Height = size.Height; Settle(); Settle();
                    w.CaptureRenderedFrame()?.Dispose();
                    var cut = LayoutCheck.Scan(w).Select(x => x.ToString()).ToList();
                    Shot($"{file}-{size.Width}");
                    Assert.True(cut.Count == 0, $"{tag} {size.Width}: " + string.Join("\n", cut));
                }
                Assert.Null(MatchCourt.LastRenderError);
                page.SimToEnd(); Settle();
                var result = game.Result; string code = page.Look.Code;
                page.ContinueCommand.Execute(null); Settle();
                vm.ShowBoxScore(result); Settle();
                var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
                Assert.Equal(code, box.Look.Code);
                Assert.Equal(page.Look.Package.BugTop, box.Look.Package.BugTop);
                Shot($"{file}-box");
            }
            _out.WriteLine(string.Join(", ", seen));
            Assert.Contains("Regional", seen);
            Assert.True(seen.Count >= 3, string.Join(", ", seen));
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
    }
}
