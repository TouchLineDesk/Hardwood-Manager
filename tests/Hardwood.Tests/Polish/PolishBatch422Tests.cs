using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>The polish batch of Dec 13 (hunt 72's Mediums): the abroad summer report survives a reload (H548); the Board's
/// line agrees with the assistant (H536); "make the playoffs" reads Missed once the club is out (H561); the left menu fits
/// at 1280/130% (H560); a long league line keeps the top bar on one row (H396).</summary>
[Collection(SharedUiState.Name)]
public class PolishBatch422Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch422Tests(ITestOutputHelper o) => _out = o;

    private static GameSession Club(ulong seed, Func<Hardwood.Core.Model.Team, bool> pick, string? path = null)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        return GameSession.NewGame(seed, world.Competitions.SelectMany(c => c.Clubs).First(pick).Id, path);
    }

    /// <summary>H548: the roster the summer began with is saved, so a career reloaded mid-summer abroad still gets "Summer business".</summary>
    [Fact]
    public void The_abroad_summer_report_survives_a_reload()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-422-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Club(2026, t => t.FullName.Contains("Barcelona"), path);
            Assert.True(s.Abroad);
            var start = s.HumanTeam.Roster.Select(p => p.Id).Skip(1).Append(-7).ToList();   // one "joined", one "left" (unknown id: dropped)
            s.SummerRosterIds = start;
            s.SaveNow();
            var l = GameSession.Load(path);
            Assert.Equal(start, l.SummerRosterIds);
            typeof(GameSession).GetMethod("SummerReport", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(l, null);
            var msg = l.Inbox.Last(m => m.Title == "Summer business");
            _out.WriteLine(msg.Body);
            Assert.Contains("Joined: " + l.HumanTeam.Roster[0].Name, msg.Body);
            Assert.Null(l.SummerRosterIds);   // reported once
            // An older save (no field) loads with none: no report, as before.
            l.SaveNow();
            Assert.Null(GameSession.Load(path).SummerRosterIds);
        }
        finally { foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*")) File.Delete(f); }
    }

    /// <summary>H536: below the assistant's "losing patience" line the Board page doesn't say "the board needs nothing from
    /// you"; "starts judging after five games" isn't drawn as a warning over a secure board.</summary>
    [AvaloniaFact]
    public void The_boards_line_agrees_with_the_assistant()
    {
        var s = Run383BugBatchTests.GLeague();
        var vm = new MainViewModel(); vm.AttachSession(s);
        BoardViewModel Board() { vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("Board"); return (BoardViewModel)vm.CurrentPage!; }

        s.Job.Confidence = 70;
        var b = Board();
        _out.WriteLine($"70: {b.BoardLine}");
        Assert.Contains("needs nothing", b.BoardLine);
        Assert.Equal(SquadHeaderModel.Muted, b.BoardLineBrush);

        s.Job.Confidence = 20;
        Assert.Contains(Hardwood.Core.Guide.Assistant.Tasks(s, Hardwood.Core.Guide.GuideStage.Experienced, new Hardwood.Core.Guide.GuideProgress()), t => t.Title.Contains("losing patience"));
        b = Board();
        _out.WriteLine($"20: {b.BoardLine}");
        Assert.DoesNotContain("needs nothing", b.BoardLine);
        Assert.Contains("needs wins", b.BoardLine);
        Assert.NotEqual(SquadHeaderModel.Muted, b.BoardLineBrush);
    }

    /// <summary>H561: once the league's playoffs are drawn without the club, "make the playoffs" reads Missed, not "Not yet".</summary>
    [AvaloniaFact]
    public void Make_the_playoffs_reads_missed_once_the_club_is_out()
    {
        var (_, world) = RealWorldData.NewWorld(2026);
        int id = world[UsaPyramid.Tier3].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;   // tier 2's wait for the promotion draw
        var s = GameSession.NewGame(2026, id, null);
        var e = s.Job.Current!;
        if (!e.Demands.Contains(Demand.MakePlayoffs)) e.Demands.Add(Demand.MakePlayoffs);
        Assert.False(BoardViewModel.MissedPlayoffs(s, s.HumanTeam));
        var hl = s.HumanLeague!;
        int guard = 0;
        while (hl.Season.Stage == CompetitionSeason.RegularSeason && guard++ < 400) s.AdvanceDay();
        bool inPlayoffs = hl.Season.Series.Any(x => x.HighId == id || x.LowId == id);
        _out.WriteLine($"{s.Today} {hl.Season.Stage}: {s.MyRecord.Wins}-{s.MyRecord.Losses}, in the playoffs {inPlayoffs}");
        Assert.Equal(!inPlayoffs, BoardViewModel.MissedPlayoffs(s, s.HumanTeam));
        if (inPlayoffs) return;   // a weakest club that made it: nothing more to see
        var vm = new MainViewModel(); vm.AttachSession(s);
        vm.Navigate("Board");
        var b = (BoardViewModel)vm.CurrentPage!;
        var row = b.Demands.First(d => d.Text == Hardwood.Core.Jobs.Board.Describe(Demand.MakePlayoffs));
        _out.WriteLine($"{row.Text} · {row.State} | {b.BoardLine}");
        // U2 (run 478): a club out of its league's playoffs is reviewed that day, so the row reads the review's "Not done".
        Assert.Contains(row.State, new[] { "Missed", "Not done" });
        Assert.False(row.Met);
    }

    /// <summary>H561 (review High): the NBA's best club isn't "Missed" while the play-in is played without it (seeds 1-6 wait
    /// for the first round), nor once it is drawn in.</summary>
    [Fact]
    public void A_top_seed_isnt_missed_during_the_play_in()
    {
        var s = GameSession.NewGame(2026, Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026).Item1.Teams[0].Id, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Postseason && guard++ < 400) s.AdvanceDay();
        Assert.Equal(SessionPhase.Postseason, s.Phase);
        var post = s.Postseason!;
        var best = s.League.Teams.OrderByDescending(t => s.Standings[t].Wins).First();
        _out.WriteLine($"{s.Today}: {post.Series.Count} series ({string.Join(", ", post.Series.Select(x => x.Round).Distinct())}); best {best.FullName}");
        Assert.False(BoardViewModel.MissedPlayoffs(s, best));
        while (post.Series.All(x => x.Round.Contains("Play-In")) && guard++ < 460) s.AdvanceDay();
        Assert.Contains(post.Series, x => x.Higher == best || x.Lower == best);
        Assert.False(BoardViewModel.MissedPlayoffs(s, best));
        var worst = s.League.Teams.OrderBy(t => s.Standings[t].Wins).First();
        Assert.True(BoardViewModel.MissedPlayoffs(s, worst) || post.Series.Any(x => x.Higher == worst || x.Lower == worst));
    }

    /// <summary>H560 and H396: at 1280 px and 130% (assistant open) the left menu's last item is fully drawn, and a club
    /// abroad with a long league line ("Latvian-Estonian Basketball League · regular season") keeps the top bar on one row.</summary>
    [AvaloniaFact]
    public void The_menu_and_the_top_bar_fit_at_1280_and_130()
    {
        var s = Club(2026, t => t.FullName.Contains("Pärnu"));
        var vm = new MainViewModel(); vm.AttachSession(s);
        while (s.Today < s.OpeningNight.AddDays(1)) s.AdvanceDay();
        var w = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
        w.Show();
        try
        {
            foreach (var (scale, guide) in new[] { (1.0, true), (1.3, true), (1.3, false), (1.0, false) })
            {
                w.ApplyScale(scale); vm.Guide.On = guide;
                vm.AfterTick(); vm.Navigate("Home");
                for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
                var nav = w.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.Name == "NavScroll");
                _out.WriteLine($"{scale} guide {guide}: phase '{vm.PhaseText}', bar {w.TopBarWidths}, stacked {w.TopBarStacked}; menu extent {nav.Extent.Height:0} of {nav.Viewport.Height:0}, tight {w.NavTight}");
                Assert.True(nav.Extent.Height <= nav.Viewport.Height + 0.5, $"menu {nav.Extent.Height} > {nav.Viewport.Height} at {scale}");
                if (scale > 1)
                {
                    Assert.False(w.TopBarStacked, $"top bar on two rows at {scale}, guide {guide}");   // at 100% it may stack, as before
                    Assert.StartsWith(s.HumanLeague!.Profile.Short + " · ", vm.PhaseShort);
                    Assert.Empty(LayoutCheck.Scan(w).Where(p => p.ToString().Contains("trimmed")));
                }
            }
        }
        finally { w.Close(); UiScale.Set(1.0); }
    }
}
