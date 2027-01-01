using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Headless;
using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 522, broadcast package item (6), the live March Madness bracket (notebook note <c>danny-broadcast-graphics-dec22</c>): a
/// region's results come in one at a time in the order they were played, filling the rounds up to the Final Four; upsets and
/// Cinderellas are the game's own rules, and the perfect-bracket counter only ever falls.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run522LiveBracketTests
{
    private readonly ITestOutputHelper _out;
    public Run522LiveBracketTests(ITestOutputHelper o) => _out = o;

    private static (CollegeWorld World, GameSimulator Sim, Rng Rng) NewWorld(ulong seed)
    {
        var rng = new Rng(seed);
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        return (CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1)), new GameSimulator(), rng);
    }

    [Fact]
    public void A_finished_region_fills_every_round_in_play_order_and_matches_the_bracket()
    {
        var (c, sim, rng) = NewWorld(77);
        var s = c.Season;
        c.PlayThrough(MarchCalendar.SelectionSunday(s.Year).AddDays(30), sim, rng);
        Assert.NotNull(s.ChampionId);
        var boxes = MadnessBracket.Boxes(s);
        int upsetsAll = 0;
        for (int region = 0; region < 4; region++)
        {
            var results = LiveBracket.Results(s, region);
            Assert.Equal(15, results.Count);
            // Play order: never a later round before an earlier one on the same day, never a day out of order.
            for (int i = 1; i < results.Count; i++) Assert.True((results[i].Date, results[i].Round) .CompareTo((results[i - 1].Date, results[i - 1].Round)) >= 0);
            var start = LiveBracket.Build(s, region, 0);
            Assert.Equal("THE BRACKET", start.Round);
            // Before the region's first result: only the field's games on earlier days have cost the pool anything.
            Assert.True(start.Perfect <= LiveBracket.Pool);
            if (!s.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round >= 1 && g.Date < results[0].Date)) Assert.Equal(LiveBracket.Pool, start.Perfect);
            Assert.Equal(16, start.Columns[0].Slots.Count(x => x.Team != null));
            Assert.All(start.Columns.Skip(1), col => Assert.All(col.Slots, x => Assert.Null(x.Team)));
            // The Round of 64's sixteen are the bracket's, in seed order 1, 16, 8, 9 ...
            Assert.Equal(MadnessBracket.Order, start.Columns[0].Slots.Select(x => x.Seed));
            long perfect = start.Perfect;
            for (int n = 1; n <= 15; n++)
            {
                var b = LiveBracket.Build(s, region, n);
                Assert.Equal(n, b.Columns.Skip(1).Sum(col => col.Slots.Count(x => x.Team != null)));
                Assert.Equal(results[n - 1], b.Last);
                Assert.Single(b.Columns.SelectMany(col => col.Slots), x => x.Fresh);
                Assert.True(b.Perfect <= perfect);
                perfect = b.Perfect;
            }
            var full = LiveBracket.Build(s, region, 99);
            Assert.True(full.AllShown);
            Assert.Equal("TO THE FINAL FOUR", full.Round);
            // The region's champion is the Final Four's team from this region.
            var semi = boxes.First(x => x.Round == 5 && x.Slot == region / 2);
            Assert.Equal(region % 2 == 0 ? semi.TeamA : semi.TeamB, full.Champion);
            // Upsets are the bracket's own (a seed four lines worse), Cinderellas double-digit seeds from the Sweet 16 on.
            Assert.Equal(boxes.Count(x => x.Round is >= 1 and <= 4 && MadnessBracket.RegionOf(x) == region && x.Upset), full.Upsets);
            Assert.All(full.Columns.SelectMany((col, k) => col.Slots.Select(x => (x, k))).Where(p => p.x.Team != null),
                p => Assert.Equal(p.x.Seed >= 10 && p.k >= 2, p.x.Cinderella));
            // Every team but the champion is out by the end.
            Assert.Equal(15, full.Columns.SelectMany(col => col.Slots).Where(x => x.Team != null).Select(x => x.Team).Distinct()
                .Count(t => full.Columns.SelectMany(col => col.Slots).Any(x => x.Team == t && x.Out)));
            upsetsAll += full.Upsets;
            _out.WriteLine($"{MadnessBracket.Regions[region]}: {full.Upsets} upsets, champion {c.Program(full.Champion!.Value)!.City}, perfect left {LiveBracket.Count(full.Perfect)}");
        }
        _out.WriteLine($"upsets in the four regions: {upsetsAll}");
    }

    [Fact]
    public void The_board_opens_at_the_start_of_the_last_day_and_the_pool_share_follows_the_seeds()
    {
        Assert.Equal(0.5, LiveBracket.PickShare(8, 8));
        Assert.InRange(LiveBracket.PickShare(1, 16), 0.985, 0.995);
        Assert.InRange(LiveBracket.PickShare(5, 12), 0.78, 0.84);
        Assert.InRange(LiveBracket.PickShare(8, 9), 0.55, 0.65);
        Assert.Equal(1 - LiveBracket.PickShare(1, 16), LiveBracket.PickShare(16, 1), 9);
        Assert.Equal("10,000,000", LiveBracket.Count(LiveBracket.Pool));
        Assert.Equal("412,000", LiveBracket.Count(412_345));
        Assert.Equal("3,180", LiveBracket.Count(3_180));

        var (c, sim, rng) = NewWorld(31);
        var s = c.Season;
        // Into the Round of 32: the first weekend's second day.
        var day = MarchCalendar.SelectionSunday(s.Year);
        while (!s.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 2 && g.Played))
        {
            day = day.AddDays(1);
            c.PlayThrough(day, sim, rng);
        }
        for (int region = 0; region < 4; region++)
        {
            var results = LiveBracket.Results(s, region);
            int open = LiveBracket.Opening(results);
            Assert.True(open < results.Count);
            Assert.All(results.Take(open), r => Assert.True(r.Date < results[^1].Date));
            Assert.All(results.Skip(open), r => Assert.Equal(results[^1].Date, r.Date));
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_live_bracket_tab_brings_results_in_one_at_a_time_and_fits()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run522-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        bool oldMotion = LiveBracketView.Motion;
        LiveBracketView.Motion = false;
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "522"; start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams[1];
            start.NewGame();
            var s = vm.Session!; var cw = s.World.College!;
            string? dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } d ? d : null;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window!.UpdateLayout(); } }
            void Look(string name)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    Settle();
                    Assert.Empty(SmallPrint.Under(9.5, window.GetVisualDescendants().OfType<LiveBracketView>().First(v => v.IsEffectivelyVisible), window));   // H1076 (run B14)
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{name} {w} | {p}");
                    if (dir != null) { using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run522-{name}-{w}.png")); }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900; Settle();
            }
            CollegeViewModel Open()
            {
                vm.Navigate("Home"); vm.Navigate("College");
                var college = (CollegeViewModel)vm.CurrentPage!;
                college.Tab = 2;
                college.BracketView = CollegeViewModel.LiveView;
                Settle();
                return college;
            }

            // Selection Sunday: the field, no results yet.
            while (!cw.Season.Selected) s.AdvanceDay();
            vm.AfterTick();
            var page = Open();
            Assert.Contains(CollegeViewModel.LiveView, page.BracketViews);
            Assert.True(page.ShowLive);
            var live = page.Live;
            Assert.Equal(4, live.RegionTabs.Count);
            Assert.Equal(5, live.Columns.Count);
            Assert.Equal(16, live.Columns[0].Slots.Count);
            Assert.Equal("THE BRACKET", live.RoundTitle);
            Assert.False(live.CanNext);
            Assert.Equal("10,000,000", live.Perfect);
            Look("selection");

            // Into the Round of 32: the second day's results wait to be brought in.
            while (!cw.Season.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 1 && g.Played)) s.AdvanceDay();
            s.AdvanceDay();
            vm.AfterTick();
            page = Open(); live = page.Live;
            // H713 (run 528): March Madness's own round while it's on, never the NIT's.
            Assert.Equal("Round of 32", cw.MadnessStageText);
            Assert.StartsWith("March Madness: Round of 32 · ", page.Summary);
            page.BracketView = page.BracketViews.First(v => v != CollegeViewModel.SelectionView && v != CollegeViewModel.LiveView && v != CollegeViewModel.FinalFourView); Settle();
            Assert.Equal("Round of 32", page.MadnessChips.First(ch => ch.Label == "Stage").Value);
            page = Open(); live = page.Live;
            _out.WriteLine($"{live.Kicker} | {live.RoundTitle} | {live.Progress} | {live.LastText}");
            int filled() => live.Columns.Skip(1).Sum(col => col.Slots.Count(x => x.Filled));
            int before = filled();
            if (live.CanNext)
            {
                live.NextCommand.Execute(null);
                Settle();
                Assert.Equal(before + 1, filled());
                Assert.StartsWith("Final: ", live.LastText);
                Assert.Single(live.Columns.SelectMany(col => col.Slots), x => x.Fresh);
                Assert.True(live.CanReset);
                Look("next");
            }
            live.AllCommand.Execute(null);
            Settle();
            Assert.False(live.CanNext);
            // Another region from the tabs.
            live.RegionTabs.First(t => !t.Active).Go.Execute(null);
            Settle();
            Assert.Contains("REGION", live.Kicker);
            live.ResetCommand.Execute(null);
            Assert.Equal("THE BRACKET", live.RoundTitle);
            Assert.Equal(0, filled());

            // H1076 (run B14): the longest region's line stands clear of the tiles beside it on a narrow page.
            live.RegionTabs.First(t => t.Label.StartsWith("MIDWEST", StringComparison.OrdinalIgnoreCase)).Go.Execute(null);
            Look("midwest");
            window.Width = 1280; window.Height = 800; UiScale.Set(1.3); Settle();
            var slim = window.GetVisualDescendants().OfType<LiveBracketView>().First(v => v.IsEffectivelyVisible);
            Assert.True(slim.Narrow);
            var kicker = slim.FindControl<TextBlock>("LbKicker")!; var tiles = slim.FindControl<StackPanel>("LbTiles")!;
            Assert.Contains("MIDWEST", kicker.Text);
            double scale = kicker.TransformToVisual(window)!.Value.M11;
            Assert.True(kicker.TranslatePoint(new Avalonia.Point(kicker.DesiredSize.Width, 0), window)!.Value.X <= tiles.TranslatePoint(default, window)!.Value.X - 4 * scale);
            UiScale.Set(1.0); window.Width = 1480; window.Height = 900; Settle();

            // Find a day with an upset and show it with its banner.
            while (cw.Season.ChampionId == null)
            {
                s.AdvanceDay();
                bool any = false;
                for (int r = 0; r < 4 && !any; r++)
                {
                    var res = LiveBracket.Results(cw.Season, r);
                    if (res.Count > 0 && res[^1].Upset && res[^1].Date == s.Today.AddDays(-1)) any = true;
                }
                if (any) break;
            }
            vm.AfterTick();
            page = Open(); live = page.Live;
            for (int r = 0; r < 4; r++)
            {
                live.RegionTabs[r].Go.Execute(null);
                var res = LiveBracket.Results(cw.Season, r);
                if (res.Count == 0 || !res[^1].Upset) continue;
                live.AllCommand.Execute(null);
                Settle();
                Assert.True(live.HasBanner);
                Assert.Contains(" beat ", live.BannerText);
                _out.WriteLine($"banner: {live.BannerText} | upsets {live.Upsets} | perfect {live.Perfect}");
                Look("upset");
                break;
            }
        }
        finally
        {
            UiScale.Set(1.0);
            LiveBracketView.Motion = oldMotion;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.Empty(problems);
    }
}
