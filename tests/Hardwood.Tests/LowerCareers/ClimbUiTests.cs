using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests.LowerCareers;

/// <summary>Run 493 (L9): the Profile's Legacy tab draws a lower US club's climb (a column of tiers per season) and the men
/// who came up with you, without cutting anything at 1480 and 1280.</summary>
[Collection(SharedUiState.Name)]
public class ClimbUiTests
{
    [AvaloniaFact]
    public void The_legacy_tab_draws_the_climb_and_who_came_up_without_cutting_anything()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
            var club = world.Competitions.First(c => c.Key == UsaPyramid.Tier3).Clubs.OrderBy(t => t.Id).First();
            var s = GameSession.NewGame(31, club.Id, null);
            var vm = new MainViewModel();
            var w = window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            w.Show(); vm.AttachSession(s);

            // First season: one column (this season), nobody came up yet.
            vm.Navigate("Profile");
            var page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            page.View = 3; Settle(w);
            Assert.True(page.HasClimb);
            Assert.Single(page.ClimbColumns);
            Assert.Empty(page.CameUpRows);
            Assert.Contains("first season", page.CameUpEmpty);
            Assert.True(w.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "ClimbPanel").IsEffectivelyVisible);
            Check(w, "1480 first season", problems);

            // As if you'd taken the club up from tier 5: two seasons there, one in tier 4, with men who are still here.
            string Name(string key) => s.World.Competitions.First(c => c.Key == key).Profile.Name;
            var men = s.HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(4).Select(p => p.Id).ToList();
            s.Coach.SeasonLog.Add(new CoachLogSeason(2023, club.Id, club.FullName, false, Name(UsaPyramid.Tier5), 24, 26, 9, "t", SeasonGoal.Develop, "missed the playoffs", 30, true, men.Take(2).ToList()));
            s.Coach.SeasonLog.Add(new CoachLogSeason(2024, club.Id, club.FullName, false, Name(UsaPyramid.Tier5), 38, 12, 1, "t", SeasonGoal.Title, "won the title: promoted", 34, true, men));
            s.Coach.SeasonLog.Add(new CoachLogSeason(2025, club.Id, club.FullName, false, Name(UsaPyramid.Tier4), 33, 17, 2, "t", SeasonGoal.SecondRound, "won the division: promoted", 38, true, men.Take(3).ToList()));
            vm.Navigate("Home"); vm.Navigate("Profile");
            page = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            page.View = 3; Settle(w);
            Assert.Equal(4, page.ClimbColumns.Count);
            Assert.StartsWith($"{club.FullName}: up from tier 5 to tier 3 in four seasons", page.ClimbHeadline);
            Assert.Equal(4, page.CameUpRows.Count);
            Assert.Contains("since 2023-24", page.CameUpRows[0].Line);
            Assert.Equal(5, page.ClimbTiers.Count);
            Check(w, "1480", problems);
            Snap(w, "profile-climb-1480");
            w.Width = 1280; Settle(w);
            Check(w, "1280", problems);
            Snap(w, "profile-climb-1280");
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
        foreach (var p in LayoutCheck.Scan(w)) problems.Add($"{label} Profile climb | {p}");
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
