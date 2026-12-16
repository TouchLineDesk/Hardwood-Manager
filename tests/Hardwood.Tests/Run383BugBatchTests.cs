using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 383: the eighth bug-fix batch (the 130% layout Mediums and the Lows by page).</summary>
[Collection(SharedUiState.Name)]
public class Run383BugBatchTests
{
    private readonly ITestOutputHelper _out;
    public Run383BugBatchTests(ITestOutputHelper o) => _out = o;

    internal static GameSession GLeague(ulong seed = 2026)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        int id = world[UsaPyramid.Tier2].Clubs.OrderBy(t => QuickSim.Strength(t)).ElementAt(15).Id;
        return GameSession.NewGame(seed, id, null);
    }

    private static T Named<T>(Control root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    /// <summary>H377, H272: at 1280 px and 130% the pro table fits its column (no sideways scroll), and the league chips stay on one row.</summary>
    [AvaloniaFact]
    public void The_pro_table_fits_at_1280_and_130()
    {
        var s = GLeague();
        for (int i = 0; i < 40; i++) s.AdvanceDay();
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
        w.Show();
        try
        {
            foreach (var guide in new[] { true, false })
            {
                w.ApplyScale(1.3); vm.Guide.On = guide;
                vm.Navigate("Standings"); Dispatcher.UIThread.RunJobs();
                for (int k = 0; k < 4; k++) { w.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
                var view = w.GetVisualDescendants().OfType<StandingsView>().First();
                var table = Named<Border>(view, "StTable");
                var sv = table.GetVisualDescendants().OfType<ScrollViewer>().First();
                var tiers = Named<ItemsControl>(view, "StTiers");
                var chips = tiers.GetVisualDescendants().OfType<Button>().ToList();
                double top = chips.Min(c => c.TranslatePoint(new Point(), tiers)!.Value.Y), bottom = chips.Max(c => c.TranslatePoint(new Point(), tiers)!.Value.Y);
                _out.WriteLine($"assistant {guide}: table {table.Bounds.Width:0} wide, extent {sv.Extent.Width:0}, viewport {sv.Viewport.Width:0}; chips {chips.Count}, rows span {bottom - top:0}");
                var team = table.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "TEAM");
                Assert.True(team.Bounds.Width > 20, "the team column folded to nothing");
                if (Environment.GetEnvironmentVariable("HW_RUN383_SHOTS") is { Length: > 0 } dir)
                {
                    Directory.CreateDirectory(dir);
                    using var frame = w.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(dir, $"standings-1280-130-{(guide ? "a" : "n")}.png"));
                }
                Assert.True(sv.Extent.Width <= sv.Viewport.Width + 1, $"table {sv.Extent.Width:0} > {sv.Viewport.Width:0}");
                Assert.True(bottom - top < 5, "the league chips wrap");
            }
        }
        finally { w.ApplyScale(1.0); w.Close(); }
    }

    /// <summary>H524: a G League club's top bar before its first game says when the league opens, and fits at 1280/130%.</summary>
    [AvaloniaFact]
    public void A_lower_league_top_bar_says_when_it_opens()
    {
        var s = GLeague();
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
        w.Show();
        try
        {
            w.ApplyScale(1.3); vm.Guide.On = true;
            vm.Navigate("Home"); vm.RefreshHeader(); Dispatcher.UIThread.RunJobs();
            for (int k = 0; k < 3; k++) { w.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
            _out.WriteLine($"{s.Today}: {vm.PhaseText}");
            Assert.Contains("· opens ", vm.PhaseText);
            Assert.False(w.TopBarOverlap() > 1, $"top bar overlaps by {w.TopBarOverlap():0}");
            int guard = 0;
            while (!s.HumanLeague!.Season.Fixtures.Any(f => f.Played) && guard++ < 40) { foreach (var d in s.OpenDecisions.ToList()) s.Answer(d.Id, d.SafeOption); s.AdvanceDay(); }
            vm.RefreshHeader();
            _out.WriteLine($"{s.Today}: {vm.PhaseText}");
            Assert.DoesNotContain("opens", vm.PhaseText);
        }
        finally { w.ApplyScale(1.0); w.Close(); }
    }

    /// <summary>H526: once the title is won, a champion's record tile names the title, not "playoffs"; mid-season the zone stays.</summary>
    [Fact]
    public void A_champion_tile_names_the_title()
    {
        var s = GameSession.NewGame(383, 1, null);
        Assert.Equal("playoffs", HomeViewModel.ZoneOrTitle(s, "playoffs", open: false));
        s.Job.Current!.Achieved = Hardwood.Core.Jobs.SeasonGoal.Title;
        _out.WriteLine(string.Join(" · ", s.SeasonHonours()));
        Assert.EndsWith("champions", HomeViewModel.ZoneOrTitle(s, "playoffs", open: false));
        Assert.Equal("playoff place", HomeViewModel.ZoneOrTitle(s, "playoff place", open: true));
        Assert.Equal("relegated", HomeViewModel.ZoneOrTitle(s, "relegated", open: false));
    }

    /// <summary>H523: Home's news card says why it's empty.</summary>
    [AvaloniaFact]
    public void An_empty_news_card_says_so()
    {
        var s = GameSession.NewGame(383, 1, null);
        s.Inbox.Clear();
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        w.Show();
        try
        {
            vm.Navigate("Home"); Dispatcher.UIThread.RunJobs();
            var home = Assert.IsType<HomeViewModel>(vm.CurrentPage);
            Assert.Empty(home.Headlines.Where(h => h.Tag != "WATCH"));   // run 454: a milestone watch may lead the card
            _out.WriteLine(home.NewsEmpty);
            Assert.Equal(home.Headlines.Count == 0, home.HasNewsEmpty);   // review (PR #535): no "No stories yet" under a watch
        }
        finally { w.Close(); }
    }

    /// <summary>H527: in a division league "made the playoffs" says it was a top-two finish, so it answers a "top three" goal.</summary>
    [Fact]
    public void A_playoff_result_answers_the_division_goal()
    {
        var s = GameSession.NewGame(383, 1, null);
        var ctx = s.ContextOf(s.HumanTeam);
        Assert.True(ctx.DivisionFormat);
        Assert.Equal("Finish in your division's top three", Hardwood.Core.Jobs.Board.Describe(Hardwood.Core.Jobs.SeasonGoal.PlayIn, ctx));
        Assert.Contains("top two in your division", Hardwood.Core.Jobs.Board.DescribeResult(Hardwood.Core.Jobs.SeasonGoal.Playoffs, ctx));
    }
}
