using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Season;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 12: invitational bids follow the world's seed (H542); the Team page's tabs on one row (H272).</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch408Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch408Tests(ITestOutputHelper o) => _out = o;

    /// <summary>H542: two worlds on two seeds don't send the same computer bids; a world with no key (an older save) hashes as before.</summary>
    [Fact]
    public void Computer_bids_follow_the_worlds_seed()
    {
        var a = GameSession.NewGame(2026, Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).Item1.Teams[0].Id, null).World.College!;
        var b = GameSession.NewGame(9, Hardwood.Core.RealWorld.RealWorldData.NewWorld(9).Item1.Teams[0].Id, null).World.College!;
        Assert.NotEqual(0, a.WorldKey);
        Assert.NotEqual(a.WorldKey, b.WorldKey);
        int season = a.Season.Year;
        string Bids(CollegeWorld c) => string.Join(";", c.ComputerBids(season).OrderBy(k => k.Key)
            .Select(k => k.Key + ":" + string.Join(",", k.Value.Select(x => x.Id).OrderBy(i => i))));
        string ba = Bids(a), bb = Bids(b);
        _out.WriteLine($"keys {a.WorldKey} / {b.WorldKey}; bids equal: {ba == bb}");
        Assert.NotEqual(ba, bb);
        // The same seed bids the same way (stable hashes, no stream): a second world on 2026, not the first one's cache.
        var a2 = GameSession.NewGame(2026, Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).Item1.Teams[0].Id, null).World.College!;
        Assert.Equal(ba, Bids(a2));
        // An older save (no key) keeps the hashes it was announced with.
        int key = a.WorldKey;
        a.WorldKey = 0; string old = Bids(a);
        a.WorldKey = key;
        Assert.NotEqual(ba, old);
        Assert.Equal(CollegeWorld.KeyOf(2026), key);
    }

    /// <summary>H542 (review Low): the world's key survives a save and load, so the announced bids don't move on reload.</summary>
    [Fact]
    public void The_worlds_key_survives_save_and_load()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-408-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, 5, path);
            s.SaveNow();
            var c = s.World.College!;
            var l = GameSession.Load(path).World.College!;
            Assert.NotEqual(0, c.WorldKey);
            Assert.Equal(c.WorldKey, l.WorldKey);
            int season = c.Season.Year;
            Assert.Equal(c.ComputerBids(season).Sum(k => k.Value.Count), l.ComputerBids(season).Sum(k => k.Value.Count));
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }

    /// <summary>H272: at 1280 px and 130% with the assistant open, the Team page's tabs stay on one row.</summary>
    [AvaloniaFact]
    public void The_team_tabs_stay_on_one_row_at_1280_and_130()
    {
        var s = Run383BugBatchTests.GLeague();
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
        w.Show();
        try
        {
            foreach (var guide in new[] { true, false })
            {
                w.ApplyScale(1.3); vm.Guide.On = guide;
                vm.Navigate("Home");
                vm.ShowTeam(s.HumanTeam);
                for (int k = 0; k < 4; k++) { w.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
                var view = w.GetVisualDescendants().OfType<TeamView>().First();
                var strip = view.GetVisualDescendants().OfType<ItemsControl>().First(c => c.Name == "TeamTabStrip");
                var tabs = strip.GetVisualDescendants().OfType<Button>().Where(b => b.IsVisible).ToList();
                Assert.NotEmpty(tabs);
                var ys = tabs.Select(t => t.TranslatePoint(new Point(), strip)!.Value.Y).ToList();
                double right = tabs.Max(t => t.TranslatePoint(new Point(t.Bounds.Width, 0), view)!.Value.X);
                _out.WriteLine($"assistant {guide}: {tabs.Count} tabs, rows span {ys.Max() - ys.Min():0}, strip {strip.Bounds.Width:0} of {view.Bounds.Width:0}, right edge {right:0}");
                Assert.True(ys.Max() - ys.Min() < 2, $"the tabs wrap onto a second row (assistant {guide})");
                Assert.True(right <= view.Bounds.Width + 1, "a tab runs off the page");
                if (Environment.GetEnvironmentVariable("HW_RUN408_SHOTS") is { Length: > 0 } dir)
                {
                    Directory.CreateDirectory(dir);
                    using var frame = w.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(dir, $"team-1280-130-{(guide ? "a" : "n")}.png"));
                }
            }
        }
        finally { w.Close(); }
    }
}
