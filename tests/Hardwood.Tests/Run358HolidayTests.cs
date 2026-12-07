using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 358 (queue item 8, part 4; Danny's holiday note, Dec 5): each country's holidays, and the look from page to page.</summary>
[Collection(SharedUiState.Name)]
public class Run358HolidayTests
{
    private readonly ITestOutputHelper _out;
    public Run358HolidayTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData("USA", "2026-10-31", "HALLOWEEN")]
    [InlineData("USA", "2026-11-26", "THANKSGIVING")]
    [InlineData("USA", "2027-01-18", "MLK DAY")]
    [InlineData("USA", "2027-03-28", "EASTER SUNDAY")]
    [InlineData("USA", "2027-05-31", "MEMORIAL DAY")]
    [InlineData("USA", "2027-01-06", null)]
    [InlineData("Canada", "2026-10-12", "THANKSGIVING")]
    [InlineData("Canada", "2026-11-11", "REMEMBRANCE DAY")]
    [InlineData("Canada", "2026-12-25", "CHRISTMAS DAY")]
    [InlineData("Spain", "2027-01-06", "DÍA DE REYES")]
    [InlineData("Spain", "2026-11-26", null)]
    [InlineData("Serbia", "2027-01-07", "ORTHODOX CHRISTMAS")]
    [InlineData("Serbia", "2026-12-25", null)]
    [InlineData("Greece", "2026-12-25", "CHRISTMAS DAY")]
    [InlineData("Greece", "2027-05-02", "EASTER SUNDAY")]
    [InlineData("Greece", "2025-04-20", "EASTER SUNDAY")]   // both Easters on one day
    [InlineData("Greece", "2024-05-05", "EASTER SUNDAY")]
    [InlineData("Turkey", "2026-10-29", "REPUBLIC DAY")]
    [InlineData("Turkey", "2026-12-25", null)]
    [InlineData("China", "2027-02-06", "LUNAR NEW YEAR")]
    [InlineData("China", "2026-02-17", "LUNAR NEW YEAR")]
    [InlineData("Korea", "2026-02-17", "SEOLLAL")]
    [InlineData("Israel", "2026-12-04", "HANUKKAH")]
    [InlineData("Israel", "2026-12-11", "HANUKKAH")]
    [InlineData("Israel", "2026-12-12", null)]
    [InlineData("Israel", "2025-01-01", "HANUKKAH")]   // the last candle; the first was on Dec 25, 2024
    [InlineData("Korea", "2060-02-02", "SEOLLAL")]   // past the Korean calendar's table
    [InlineData("Brazil", "2027-02-09", "CARNIVAL")]
    [InlineData("Netherlands", "2025-04-26", "KING'S DAY")]
    [InlineData("Atlantis", "2026-12-25", "CHRISTMAS DAY")]
    public void Each_country_keeps_its_own_days(string country, string day, string? name) => Assert.Equal(name, HolidayLook.On(DateOnly.Parse(day), country)?.Name);

    /// <summary>A career can run past the lunar calendars' tables; no year may throw.</summary>
    [Fact]
    public void Every_day_works_for_two_centuries_and_every_look_reads()
    {
        var looks = new HashSet<HolidayLook>();
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026);
        foreach (var c in Holidays.Countries)
            foreach (int y in new[] { 2026, 2027, 2049, 2050, 2051, 2099, 2100, 2101, 2102, 2150, 2226 })
                for (var d = new DateOnly(y, 1, 1); d.Year == y; d = d.AddDays(1)) if (HolidayLook.On(d, c) is { } h) looks.Add(h);
        var top = Broadcasters.Shipped.National("top")[0]; var bos = league.Teams.First(t => t.Abbreviation == "BOS");
        foreach (var h in looks)
        {
            Assert.True(h.Motif == "" || Holidays.Motifs.Contains(h.Motif), h.Name);
            foreach (var night in new[] { new BroadcastNight(BroadcastKind.National, top, "S", "T").For(h), new BroadcastNight(BroadcastKind.Regional, Broadcasters.Shipped.RegionalOf(bos), "S", "T").For(h) })
            {
                var p = BroadcastPackage.For(night, ArenaDress.ForPro(bos, bos, "NBA"), bos);
                foreach (var (ink, back) in new[] { (p.NetInk, p.NetBack), (p.BugTopInk, p.BugTop), (p.Accent, p.ClockBack), ("#E8EBF0", p.TickBack), ("#FFFFFF", h.Clock), (p.ApronInk, p.Apron), (BroadcastPackage.Readable(h.Ink, h.Apron), h.Apron) })
                    Assert.True(BroadcastPackage.Contrast(ink, back) >= 4.5, $"{h.Name}: {ink} on {back}");
            }
        }
        // Every country a club plays its home games in is in the table (a typo would quietly give it Christmas only).
        var lands = world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs.Select(t => GameSession.CountryOf(t, UsaPyramid.IsPyramid(c.Profile.Key) ? "USA" : c.Profile.Country))).Distinct().ToList();
        _out.WriteLine($"{looks.Count} looks, {Holidays.Countries.Count} countries; home games in: {string.Join(", ", lands)}");
        foreach (var c in world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic)) foreach (var t in c.Clubs.Where(t => GameSession.CountryOf(t, c.Profile.Country) == "" && !UsaPyramid.IsPyramid(c.Profile.Key))) _out.WriteLine($"no country: {c.Profile.Key} {t.City}|{t.Name}");
        Assert.Empty(lands.Where(l => l != "" && !Holidays.Countries.Contains(l)));
    }

    [AvaloniaFact]
    public void Every_motif_draws()
    {
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        var panel = new WrapPanel { Background = Avalonia.Media.Brushes.Black };
        var days = Holidays.Countries.SelectMany(c => Enumerable.Range(0, 365).Select(i => HolidayLook.On(new DateOnly(2027, 1, 1).AddDays(i), c))).OfType<HolidayLook>().Distinct().ToList();
        Assert.Equal(Holidays.Motifs.OrderBy(x => x), days.Select(h => h.Motif).Where(m => m != "").Distinct().OrderBy(x => x));
        foreach (var h in days) { panel.Children.Add(new HolidayMark { Look = h, Size = 48, Margin = new Thickness(5) }); panel.Children.Add(new HolidayMark { Look = h, Size = 20, Margin = new Thickness(5) }); }
        var none = new HolidayMark { Margin = new Thickness(5) }; panel.Children.Add(none);
        var w = new Window { Content = panel, Width = 1000, Height = 700 };
        w.Show(); Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        w.CaptureRenderedFrame()?.Dispose();
        using var f = w.CaptureRenderedFrame();
        Assert.False(none.IsVisible);
        Assert.All(panel.Children.Take(days.Count * 2), m => Assert.True(m.IsVisible && m.Bounds.Width >= 20));
        if (dir != null) { Directory.CreateDirectory(dir); f!.Save(Path.Combine(dir, "run358-marks.png")); }
        w.Close();
    }

    /// <summary>The first holiday games of a season: Home, the Schedule, the pre-game page, the court and the box score agree, and
    /// nothing is cut at either size.</summary>
    [AvaloniaTheory]
    [InlineData("BOS")]
    [InlineData("college")]
    [InlineData("abroad")]
    public void The_pages_wear_the_holiday(string who)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false, StudioShow = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } sd ? sd : null;
        MainWindow? window = null;
        try
        {
            var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            // Abroad: a league game on a day the USA doesn't keep.
            int id = who == "BOS" ? league.Teams.First(t => t.Abbreviation == who).Id
                : who == "college" ? world.College!.Programs.First(t => t.FullName.StartsWith("Duke")).Id
                : world.Competitions.Where(c => c.Profile.Country is "Spain" or "Greece" or "Turkey").SelectMany(c => c.Season.Fixtures.Select(f => (c, f)))
                    .Where(x => HolidayLook.On(x.f.Date, x.c.Profile.Country) is { } h && HolidayLook.On(x.f.Date)?.Name != h.Name).OrderBy(x => x.f.Date).First().f.HomeId;
            var s = GameSession.NewGame(2026, id, null);
            if (who == "college")
            {
                // No campus game falls on a holiday in 2026-27 (they're weekdays college doesn't play on, or event days): move one.
                var day = new DateOnly(2026, 11, 11); var cg = s.World.College!.Season.Games;
                cg.First(g => g.HomeId == id && g.Stage == "Non-conference" && !cg.Any(x => x != g && x.Date == day && (x.HomeId == id || x.AwayId == id || x.HomeId == g.AwayId || x.AwayId == g.AwayId))).Date = day;
                cg.Sort((a, b) => a.Date.CompareTo(b.Date));
            }
            var all = s.MyGames();
            Assert.All(all, g => Assert.Equal(s.BroadcastFor(g).Holiday, s.HolidayOf(g)));   // one answer, two ways
            _out.WriteLine(who + " " + s.HumanTeam.FullName + ": " + string.Join(", ", all.Where(g => s.HolidayOf(g) != null).Select(g => $"{g.Date:MMM d} {s.HolidayOf(g)!.Name} ({s.BroadcastFor(g).Slot})")));

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show(); vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            void Sizes(string name)
            {
                foreach (var (size, scale) in new[] { (new Size(1280, 800), 1.3), (new Size(1480, 900), 1.0) })
                {
                    w.ApplyScale(scale); w.Width = size.Width; w.Height = size.Height; Settle(); Settle();
                    w.CaptureRenderedFrame()?.Dispose();
                    if (dir != null) { Directory.CreateDirectory(dir); using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run358-{who}-{name}-{size.Width}.png")); }
                    var cut = LayoutCheck.Scan(w).Select(x => x.ToString()).ToList();
                    Assert.True(cut.Count == 0, $"{name} {size.Width}: " + string.Join("\n", cut));
                }
            }
            var sched = (ScheduleViewModel)vm.Page("Schedule & Results"); vm.CurrentPage = sched; Settle();
            Assert.Contains(sched.Games, g => g.Holiday != null);
            Sizes("schedule"); sched.GameView = "Full table"; Sizes("schedule-table");

            int seen = 0;
            while (seen < 2 && s.Phase != SessionPhase.Offseason && s.Today < new DateOnly(2027, 3, 1))
            {
                if (!s.HumanPlaysToday || s.NextClubGame is not { } next || next.Date != s.Today || s.HolidayOf(next) is not { } look) { s.AdvanceDay(); continue; }
                string file = string.Concat(look.Name.ToLowerInvariant().Where(char.IsAsciiLetter));
                vm.Navigate("Home"); Settle();
                var home = (HomeViewModel)vm.CurrentPage; home.Refresh(); Settle();
                Assert.Equal(look, home.NextHoliday);
                Sizes(file + "-home");
                var pre = new PreGameViewModel(vm); vm.CurrentPage = pre; pre.Refresh(); Settle();
                pre.ProjectionTask.Wait(); Settle();
                Assert.Equal(look, pre.Holiday);
                Assert.True(w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "HolidayBanner").IsEffectivelyVisible);
                Sizes(file + "-pregame");
                var tv = s.BroadcastFor(next);
                var (game, played) = s.BeginLiveDay();
                Assert.NotNull(game);
                vm.InLiveGame = true;
                var page = new LiveGameViewModel(vm, game!, played) { PauseAtBreaks = false };
                vm.CurrentPage = page; Settle();
                Assert.Equal(tv, page.Night);
                Assert.Equal(tv.OnNationalTv, page.NetworkTip.EndsWith("national TV", StringComparison.Ordinal));
                for (int i = 0; i < 200; i++) page.Play(1.0 / 30);
                Sizes(file + "-live");
                Assert.Null(MatchCourt.LastRenderError);
                page.SimToEnd(); Settle();
                var result = game!.Result;
                page.ContinueCommand.Execute(null); Settle();
                vm.ShowBoxScore(result); Settle();
                var box = Assert.IsType<BoxScoreViewModel>(vm.CurrentPage);
                Assert.Equal(page.Look.Package.BugTop, box.Look.Package.BugTop);
                Assert.StartsWith(look.Name, box.StageLine);
                Sizes(file + "-box");
                seen++;
            }
            Assert.True(seen > 0, "no holiday game");
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
