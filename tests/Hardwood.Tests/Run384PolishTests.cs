using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Jobs;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 384 (a polish run): the hunt-69 Lows by page: the studio at the half, a club's own past seasons below the
/// top league, a college home game's arena, the recruiting row at 130% and the Selection Show's controls.</summary>
[Collection(SharedUiState.Name)]
public class Run384PolishTests
{
    private readonly ITestOutputHelper _out;
    public Run384PolishTests(ITestOutputHelper o) => _out = o;

    private static void Settle(Window w) { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }

    private static Team T(int id, string abbr) => new() { Id = id, City = abbr, Name = abbr, Abbreviation = abbr, Division = "D", PrimaryColor = "#0033A0", SecondaryColor = "#FFFFFF" };

    /// <summary>H492: at your halftime the other games are shown at their own half, from the periods the engine kept.</summary>
    [Fact]
    public void The_other_games_are_at_the_half_at_your_half()
    {
        var r = new GameResult { Home = new TeamBox { Team = T(1, "BOS"), PointsByPeriod = new[] { 30, 25, 28, 27 } },
                                 Away = new TeamBox { Team = T(2, "NYK"), PointsByPeriod = new[] { 22, 31, 20, 24 } } };
        Assert.Equal((55, 53), StudioProgram_HalfScore(r));
        // College halves: two periods, the first is the half.
        var c = new GameResult { Periods = 2, Home = new TeamBox { Team = T(3, "DUK"), PointsByPeriod = new[] { 40, 38 } }, Away = new TeamBox { Team = T(4, "UNC"), PointsByPeriod = new[] { 33, 41 } } };
        Assert.Equal((40, 33), StudioProgram_HalfScore(c));
        // A result rebuilt without its periods has no half score (the ticker keeps the final).
        Assert.Null(StudioProgram_HalfScore(new GameResult { Home = new TeamBox { Team = T(5, "A") }, Away = new TeamBox { Team = T(6, "B") } }));

        // The desk's line counts the games at the half, and never calls them finals.
        var half = new GameResult { Home = new TeamBox { Team = T(1, "BOS") }, Away = new TeamBox { Team = T(2, "NYK") } };
        var beats = HalftimeDesk.Build(half, 0.6, new[] { "Half: LAL 50, DEN 49", "Half: PHX 61, SAS 58" }, null, DeskContext.None);
        var around = Assert.Single(beats, b => b.Kicker == "AROUND COLLEGE");
        _out.WriteLine(around.Line!.Text);
        Assert.Contains("at the half", around.Line!.Text);
        Assert.DoesNotContain("final", around.Line.Text, StringComparison.OrdinalIgnoreCase);
        // A result kept without its quarters stays a final, and the line says so.
        var mixed = HalftimeDesk.Build(half, 0.6, new[] { "Half: LAL 50, DEN 49", "Final: PHX 110, SAS 108" }, null, DeskContext.None).Single(b => b.Kicker == "AROUND COLLEGE");
        Assert.Equal("One other game at the half around the country, and one already final.", mixed.Line!.Text);
        // The line counts the six rows on the screen, not the whole night.
        var many = HalftimeDesk.Build(half, 0.6, Enumerable.Range(0, 11).Select(i => $"Half: A{i} 50, B{i} 49").ToList(), null, DeskContext.None).Single(b => b.Kicker == "AROUND COLLEGE");
        Assert.Equal(6, many.Rows.Count);
        Assert.StartsWith("6 other games", many.Line!.Text);
    }

    private static (int Home, int Away)? StudioProgram_HalfScore(GameResult r) => GameSession.HalfScore(r);

    /// <summary>H492 end to end: an NBA night's halftime show and its ticker say "Half:", the postgame "Final:".</summary>
    [Fact]
    public void An_nba_halftime_ticker_says_half()
    {
        var s = GameSession.NewGame(31, 1, null);
        // A national night (on a regional one your own desk shows your notebook, not the league).
        // Run 389: which night is national is read from the season so far, so a night picked on day one can turn regional
        // by the time it comes (seed 31 after H394): walk to the next one that is still national on the day.
        MyGame g = null!;
        for (int tries = 0; tries < 10; tries++)
        {
            g = s.MyGames().First(x => !x.Played && x.Date >= s.Today && s.NationalDeskOn(x.Home ? s.HumanTeam : x.Opponent, x.Home ? x.Opponent : s.HumanTeam, x.Date));
            while (s.Today < g.Date) s.AdvanceDay();
            if (s.NationalDeskOn(g.Home ? s.HumanTeam : g.Opponent, g.Home ? g.Opponent : s.HumanTeam, s.Today)) break;
            s.AdvanceDay();
        }
        var home = g.Home ? s.HumanTeam : g.Opponent; var away = g.Home ? g.Opponent : s.HumanTeam;
        Assert.True(s.NationalDeskOn(home, away, s.Today));
        // The rest of the night, played as the game plays it before your tip-off.
        var played = s.Schedule.Where(x => x.Date == s.Today && x.Home != home && x.Away != home).Take(4)
            .Select(x => new GameSimulator().Simulate(x.Home, x.Away, s.League.Rules, (ulong)x.Home.Id * 31 + 7, false, s.Today)).ToList();
        Assert.NotEmpty(played);
        Assert.All(played, p => Assert.InRange(p.Home.PointsByPeriod.Length, 4, 9));   // run 425: an overtime game still has a half
        var mine = new GameSimulator().Simulate(home, away, s.League.Rules, 99, false, s.Today);
        var ht = s.StudioHalftime(mine, 0.5, null, played);
        _out.WriteLine($"{ht.TickLabel}: {string.Join(" | ", ht.Tick)}");
        Assert.DoesNotContain(ht.Tick, t => t.StartsWith("Final", StringComparison.Ordinal));
        Assert.Contains(ht.Tick, t => t.StartsWith("Half:", StringComparison.Ordinal));
        Assert.DoesNotContain(ht.Beats, b => b.Kicker == "AROUND THE LEAGUE" && b.Rows.Any(r => r.Label.StartsWith("Final", StringComparison.Ordinal) || r.Away.StartsWith("Final", StringComparison.Ordinal)));
        var post = s.StudioPostgame(mine, played);
        _out.WriteLine($"{post.TickLabel}: {string.Join(" | ", post.Tick)}");
        Assert.DoesNotContain(post.Tick, t => t.StartsWith("Half:", StringComparison.Ordinal));
        Assert.Contains(post.Tick, t => t.StartsWith("Final:", StringComparison.Ordinal));
    }

    /// <summary>H513: a G League club's Legacy lists the seasons you coached there (the game keeps no table for them).</summary>
    [AvaloniaFact]
    public void A_lower_league_legacy_lists_your_seasons_there()
    {
        var s = Run383BugBatchTests.GLeague();
        var t = s.HumanTeam;
        s.Coach.SeasonLog.Add(new CoachLogSeason(2025, t.Id, t.FullName, false, "NBA G League", 30, 20, 2, "", SeasonGoal.Playoffs, "Made the playoffs", 50));
        s.Coach.SeasonLog.Add(new CoachLogSeason(2024, t.Id + 100000, "Somewhere else", false, "NBA G League", 10, 40, 9, "", SeasonGoal.Playoffs, "Missed the playoffs", 50));
        var vm = new MainViewModel(); vm.AttachSession(s);
        var w = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
        w.Show(); Settle(w);
        try
        {
            vm.ShowTeam(t); Settle(w);
            var page = Assert.IsType<TeamViewModel>(vm.CurrentPage);
            page.SelectedTab = 2; Settle(w);
            foreach (var l in page.SeasonLines) _out.WriteLine($"{l.Year} {l.Record} {l.Result}");
            var line = Assert.Single(page.SeasonLines, l => l.Year == "2025-26");
            Assert.Equal("30-20", line.Record);
            Assert.Equal("Made the playoffs", line.Result);
            Assert.DoesNotContain(page.SeasonLines, l => l.Year == "2024-25");
            Assert.Contains("you coached here", page.BookNote);
        }
        finally { w.Close(); }
    }

    /// <summary>H468: a college home game names the program's arena, not the school.</summary>
    [Fact]
    public void A_college_home_game_is_at_the_arena()
    {
        var (_, world) = RealWorldData.NewWorld(31, 2026, GameSession.DefaultFullSim);
        var s = GameSession.NewGame(31, world.College!.Programs.First(t => t.City == "UCLA").Id, null);
        var g = s.MyGames().First(x => !x.Played && x.Home && !x.Neutral);
        var show = s.BuildStudioShow(s.HumanTeam, g.Opponent, g.Date);
        _out.WriteLine($"{g.Date}: {show.Venue}");
        Assert.Equal(RealColleges.ArenaOf("UCLA"), show.Venue);
        Assert.NotEqual("UCLA", show.Venue);
        if (s.MyGames().FirstOrDefault(x => !x.Played && x.Neutral) is { } n)
            Assert.Equal("", s.BuildStudioShow(n.Home ? s.HumanTeam : n.Opponent, n.Home ? n.Opponent : s.HumanTeam, n.Date).Venue);
    }

    /// <summary>H493: the Selection Show's controls come before the stage, so they're on screen without scrolling.</summary>
    [AvaloniaFact]
    public void The_selection_show_controls_are_above_the_stage()
    {
        var view = new SelectionShowView();
        var panel = Assert.IsType<StackPanel>(view.Content);
        Assert.Equal("ShowControls", (panel.Children[0] as Control)?.Name);
    }
}
