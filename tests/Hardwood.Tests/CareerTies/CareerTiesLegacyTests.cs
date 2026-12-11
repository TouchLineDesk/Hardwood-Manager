using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Career ties, step 4 (`docs/career-ties-plan.md`): Legacy mode, read-only. Your profile's Legacy tab lists the players you
/// coached in college and where they are now, your Hall of Fame case at each program (by the rule that decides it when you
/// leave), and your former players who coach. Built from what the save keeps; it saves nothing.
/// </summary>
[Collection(SharedUiState.Name)]
public class CareerTiesLegacyTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesLegacyTests(ITestOutputHelper output) => _out = output;

    /// <summary>Two finished seasons at your program and four former players of yours (an NBA man, one abroad, a free agent and
    /// a man who left before your seasons): the list has the three who played for you, top league first.</summary>
    private static (Player Nba, Player Abroad, Player Free, Player Before) Seed(GameSession s)
    {
        var cw = s.World.College!; var me = s.HumanTeam;
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2023, ProgramId = me.Id, Program = me.FullName, Wins = 20, Losses = 12 });
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2024, ProgramId = me.Id, Program = me.FullName, Wins = 24, Losses = 9, Seed = 8, Reached = 2 });
        var nba = s.League.Teams.SelectMany(t => t.Roster).First();
        nba.Draft = new DraftRecord(2025, 1, 12); // he left in an in-game summer: the draft is on record
        var abroad = s.World.Clubs.SelectMany(t => t.Roster).First();
        var freeClub = s.World.Clubs.First(t => t.Roster.Count > 1 && !t.Roster.Contains(abroad));
        var free = freeClub.Roster[^1];
        freeClub.Roster.Remove(free); s.League.FreeAgents.Add(free); // released: a free agent
        var before = s.League.Teams.SelectMany(t => t.Roster).First(p => p != nba);
        cw.Ties[nba.Id] = new PlayerTie { State = "VA", ProgramId = me.Id, From = 2021, To = 2025 };
        cw.Ties[abroad.Id] = new PlayerTie { State = "MD", ProgramId = me.Id, From = 2024, To = 2026 };
        cw.Ties[free.Id] = new PlayerTie { State = "VA", ProgramId = me.Id, From = 2023, To = 2024 };
        cw.Ties[before.Id] = new PlayerTie { State = "VA", ProgramId = me.Id, From = 2019, To = 2023 }; // gone before your first season
        return (nba, abroad, free, before);
    }

    [Fact]
    public void Your_former_players_and_your_hall_case_come_from_the_book()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
        var me = world.College!.Programs.First(t => t.FullName.StartsWith("George Mason"));
        var s = GameSession.NewGame(9, me.Id, null);
        Assert.Empty(s.FormerPlayers());
        Assert.Empty(s.HallCases());
        var (nba, abroad, free, before) = Seed(s);

        var list = s.FormerPlayers();
        foreach (var f in list) _out.WriteLine($"{f.Player.Name} | {f.For.Line} | {f.Now} | {f.Drafted} | {f.Hall}");
        Assert.Equal(new[] { nba, abroad, free }, list.Select(x => x.Player));
        Assert.DoesNotContain(list, x => x.Player == before);
        Assert.Equal(0, list[0].Level);
        Assert.Equal($"{s.League.Teams.First(t => t.Roster.Contains(nba)).FullName} · {Hardwood.Core.Names.Brand.TopShort}", list[0].Now);
        Assert.Equal($"Pick {nba.Draft!.Pick}, {nba.Draft.Year}", list[0].Drafted);
        Assert.Equal((2023, 2024, 2), (list[0].For.First, list[0].For.Last, list[0].For.Seasons));
        Assert.Equal(1, list[1].Level);
        Assert.Equal(2024, list[1].For.First);
        Assert.Equal("Free agent", list[2].Now);
        Assert.All(s.HumanTeam.Roster, p => Assert.DoesNotContain(list, x => x.Player == p));

        // The Hall of Fame case: not yet with two seasons; earned with a title in five; in once the program inducts you.
        var cases = s.HallCases();
        Assert.Single(cases);
        Assert.Equal((2, 44, 21, 1, 0, false, false), (cases[0].Seasons, cases[0].Wins, cases[0].Losses, cases[0].Bids, cases[0].Titles, cases[0].In, cases[0].Earned));
        foreach (int y in new[] { 2025, 2026, 2027 })
            s.World.College!.MyCareer.Seasons.Add(new CoachSeason { Year = y, ProgramId = me.Id, Program = me.FullName, Wins = 25, Losses = 8, Seed = 4, Reached = y == 2027 ? 7 : 3 });
        Assert.True(s.HallCases()[0].Earned);
        s.World.College!.InductCoach(me.Id, s.Coach.Name, 2023, 2027, 5, 119, 45, 4, 1, 2028);
        Assert.Equal((true, false), (s.HallCases()[0].In, s.HallCases()[0].Earned));

        // A program Hall of Fame player is marked as one.
        s.World.College!.LegacyOf(me.Id).Hall.Add(new LegacyInductee { PlayerId = abroad.Id, Name = abroad.Name, Class = 2026, First = 2024, Last = 2025 });
        Assert.Equal($"{me.FullName} Hall of Fame", s.FormerPlayers().Single(x => x.Player == abroad).Hall);
    }

    [AvaloniaFact]
    public void The_profile_legacy_tab_lists_them_without_cutting_anything()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9, 2026, GameSession.DefaultFullSim);
            var me = world.College!.Programs.First(t => t.FullName.StartsWith("George Mason"));
            var s = GameSession.NewGame(9, me.Id, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);

            vm.Navigate("Profile");
            var page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            Assert.Equal("Legacy", page.Tabs[3].Label);
            page.View = 3; Settle(w);
            Assert.Empty(page.FormerRows);
            Assert.Contains("first finished college season", page.FormerEmpty);
            Assert.False(page.HasHallCases);
            Check(w, "1480 empty", problems);

            var (nba, _, _, _) = Seed(s);
            vm.Navigate("Home"); vm.Navigate("Profile");
            page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            page.View = 3; Settle(w);
            Assert.True(page.IsLegacy);
            Assert.Equal(3, page.FormerRows.Count);
            Assert.Equal(nba, page.FormerRows[0].Player);
            Assert.Equal("3", page.LegacyFacts[0].Value);
            Assert.Equal("1", page.LegacyFacts[1].Value);
            Assert.Equal("NOT YET", page.HallCaseRows.Single().Status);
            page.View = 0; Assert.True(page.IsCoach); page.View = 3; Assert.Equal(3, page.FormerRows.Count); // rebuilt when reopened
            Assert.StartsWith("Long road: 2/10 seasons · .677/.600 · 1/5 bids", page.HallCaseRows[0].Route1);
            Assert.Equal("", page.FormerEmpty);
            Assert.True(w.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "FormerPlayersPanel").IsEffectivelyVisible);
            Assert.False(w.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "RivalCoachesPanel").IsEffectivelyVisible);
            Check(w, "1480", problems);
            Snap(w, "profile-legacy-1480");
            w.Width = 1280; Settle(w);
            Check(w, "1280", problems);
            Snap(w, "profile-legacy-1280");
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        if (report is { Length: > 0 }) File.AppendAllLines(report, problems);
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, List<string> problems)
    {
        var tab = w.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "LegacyTab");
        var sv = tab.GetVisualAncestors().OfType<ScrollViewer>().First();
        if (tab.TranslatePoint(new Point(0, 0), (Visual)sv.Content!) is { } at) sv.Offset = new Vector(0, Math.Max(0, at.Y - 8));
        Settle(w);
        foreach (var p in LayoutCheck.Scan(w)) problems.Add($"{label} Profile legacy | {p}");
    }

    private static void Settle(MainWindow w)
    {
        for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); }
    }

    private static void Snap(MainWindow w, string name)
    {
        Settle(w);
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"{name}.png"));
    }
}
