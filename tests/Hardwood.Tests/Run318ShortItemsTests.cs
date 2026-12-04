using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 318, the quality block's short items. H268/H270 (panel: Jess, Tyrell): an NBA fan meets 32 clubs, divisions of four,
/// relegation and no trades without a word; the Welcome now names the differences and "About this world" lists them.
/// H290 (panel: Ana, seen 3×): at 1280 px and 130% the summer's talks panel squeezed the wage box to a sliver and put the
/// terms below the fold; a narrow panel now uses the compact talks (no card, Years under the wage).
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run318ShortItemsTests
{
    private readonly ITestOutputHelper _out;
    public Run318ShortItemsTests(ITestOutputHelper output) => _out = output;

    private static int Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private static GameSession Career(ulong seed, Func<Hardwood.Core.Model.League, Hardwood.Core.World.GameWorld, int> pick)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        return GameSession.NewGame(seed, pick(league, world), null);
    }

    [Fact]
    public void H268_H270_the_NBA_career_says_how_this_NBA_differs()
    {
        var s = Career(2026, (l, w) => l.Teams.First(t => t.Abbreviation == "SAS").Id);
        var diff = s.NbaDifferences();
        foreach (var l in diff) _out.WriteLine(l);
        Assert.Equal(4, diff.Count);
        Assert.Contains("32 clubs", diff[0]);
        Assert.Contains("Seattle SuperSonics", diff[0]);
        Assert.Contains("Las Vegas Aces", diff[0]);
        Assert.StartsWith("Eight divisions of four", diff[1]);
        Assert.StartsWith("Relegation", diff[2]);
        Assert.StartsWith("No trades", diff[3]);
        Assert.Equal("32 clubs, relegation and no trades", s.NbaDifferencesShort());

        var welcome = s.Inbox.First(m => m.Title == "Welcome to the job");
        _out.WriteLine(welcome.Body);
        Assert.Contains("32 clubs, relegation and no trades", welcome.Body);
        Assert.Contains("About this world", welcome.Body);
        Assert.True(Words(welcome.Body) < 120, $"{Words(welcome.Body)} words");   // K45's limit
        var about = s.Inbox.First(m => m.Title == "About this world");
        _out.WriteLine(about.Body);
        Assert.Contains("How this NBA differs from the real one:", about.Body);
        foreach (var l in diff) Assert.Contains("• " + l, about.Body);
        Assert.Contains("rosters are the real ones", about.Body);

        // A tier below the NBA is the same world.
        var g = Career(9, (l, w) => w.Competitions.First(c => c.Key == Hardwood.Core.World.UsaPyramid.Tier2).Clubs[0].Id);
        Assert.NotEmpty(g.NbaDifferences());

        // Abroad and in college the NBA isn't the player's world: nothing changes there.
        var abroad = Career(31, (l, w) => w.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName.Contains("Real Madrid")).Id);
        Assert.Empty(abroad.NbaDifferences());
        Assert.Null(abroad.NbaDifferencesShort());
        Assert.DoesNotContain(abroad.Inbox, m => m.Body.Contains("differs from the real one"));
        var college = Career(2026, (l, w) => w.College!.Programs.First().Id);
        Assert.True(college.InCollege);
        Assert.Empty(college.NbaDifferences());
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H290_the_summer_talks_keep_the_wage_box_whole_and_on_screen_at_1280_and_130()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run318-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
            while (s.Offseason!.Phase < OffseasonPhase.ReSigning && guard++ < 3100) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.ReSigning, s.Offseason.Phase);
            Assert.NotEmpty(s.MyExpiring);

            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 3; i++) { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); } }
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            off.Tab = OffseasonViewModel.ContractsTab; Settle();
            off.PickExpiring(off.Expiring[0]); Settle();
            Assert.True(off.ShowTalkPanel);
            var view = window.GetVisualDescendants().OfType<OffseasonView>().Single(v => v.IsEffectivelyVisible);
            var talk = view.GetVisualDescendants().OfType<TalkView>().Single(t => t.IsEffectivelyVisible);

            NumericUpDown WageBox() => talk.GetVisualDescendants().OfType<NumericUpDown>().First(n => n.IsEffectivelyVisible);
            (double width, double bottom) Measure()
            {
                var box = WageBox();
                var p = box.TranslatePoint(new Avalonia.Point(0, box.Bounds.Height), window)!.Value;
                return (box.Bounds.Width, p.Y);
            }

            // 1480 at 100%: the full talks, as before (#1316): the card and one row of terms.
            Assert.False(off.Talk.Compact);
            Assert.True(off.Talk.ShowCard);
            var wide = Measure();
            _out.WriteLine($"1480/100%: panel {view.FindControl<ScrollViewer>("TalkPanel")!.Bounds.Width:0}, wage box {wide.width:0} wide, bottom {wide.bottom:0} of 900");
            Snap("run318-summer-talks-1480.png");

            // 1280 at 130%: the old layout's wage box, for the record (H290's evidence), then the compact one.
            window.Width = 1280; window.Height = 800; window.ApplyScale(1.3); Settle();
            double panel = view.FindControl<ScrollViewer>("TalkPanel")!.Bounds.Width;
            Assert.True(panel < OffseasonView.TalksCompactBelow, $"panel {panel:0}");
            Assert.True(off.Talk.Compact);
            Assert.False(off.Talk.ShowCard);
            off.Talk.Compact = false; Settle();
            var before = Measure();
            off.Talk.Compact = true; Settle();
            var after = Measure();
            _out.WriteLine($"1280/130%: panel {panel:0}; wage box before {before.width:0} wide, bottom {before.bottom:0}; after {after.width:0} wide, bottom {after.bottom:0} of 800");
            Assert.True(after.width >= 100, $"wage box {after.width:0}");
            Assert.True(after.bottom <= 800, $"wage box bottom {after.bottom:0}");
            var offer = talk.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Make offer");
            Assert.True(offer.TranslatePoint(new Avalonia.Point(0, offer.Bounds.Height), window)!.Value.Y <= 800);
            Snap("run318-summer-talks-1280-130.png");
            // Review: the summer's top bar ("Continue to free agency") stays on one row at 1280/130% too.
            vm.AfterTick(); Settle();
            _out.WriteLine($"summer top bar: \"{vm.ContinueShort}\", {window.TopBarWidths}");
            Assert.False(window.TopBarStacked, $"summer top bar {window.TopBarWidths}");

            // Back to 1480: the full talks again.
            window.Width = 1480; window.Height = 900; window.ApplyScale(1.0); Settle();
            Assert.False(off.Talk.Compact);
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
