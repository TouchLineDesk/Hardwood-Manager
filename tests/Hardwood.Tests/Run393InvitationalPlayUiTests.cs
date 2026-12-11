using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Hardwood.Core.College;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 393 (I2), on screen: an event page's Bracket &amp; schedule, Past champions and Rules, before and after Thanksgiving
/// week, and the Board page's line that replaces the old holiday drop-down; at 1480, 1280 and 1280 at 130%.</summary>
[Collection(SharedUiState.Name)]
public class Run393InvitationalPlayUiTests
{
    private readonly ITestOutputHelper _out;
    public Run393InvitationalPlayUiTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_bracket_past_champions_and_rules_tabs_work_and_fit()
    {
        var report = Environment.GetEnvironmentVariable("HW_LAYOUT_REPORT");
        var path = Path.Combine(Path.GetTempPath(), $"hw-run393ui-{Guid.NewGuid():N}.save");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { FaceFolder = oldSettings.FaceFolder, LogoFolder = oldSettings.LogoFolder, AutoPortraits = false });
        var problems = new List<string>();
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var start = (StartViewModel)vm.CurrentPage!;
            start.SavePath = path; start.SeedText = "2026";
            start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == "Wake Forest");
            start.NewGame();
            var s = vm.Session!;
            var c = s.World.College!;
            vm.AfterTick();

            // The Board page: one line and a link where the holiday drop-down and showcase box were.
            vm.Navigate("Board");
            var board = (BoardViewModel)vm.CurrentPage!;
            _out.WriteLine(board.PlanEvents);
            Assert.Matches("invitationals this season|This season: ", board.PlanEvents);
            board.OpenInvitationalsCommand.Execute(null);
            var page = Assert.IsType<InvitationalsViewModel>(vm.CurrentPage);

            // A Thanksgiving bracket before it's played: the first round drawn, the later rounds waiting, the dates fixed.
            var e = CollegeWorld.Catalog.First(x => x.Key == "holycity");
            page.OpenEvent(e);
            Assert.All(page.EventTabs, t => Assert.True(t.Enabled));
            page.EventTabs[1].Go.Execute(null);
            Assert.True(page.ShowBracketTab);
            Assert.False(page.ShowFieldTab);
            Assert.Equal(new[] { "QUARTERFINALS", "SEMIFINALS", "FINAL" }, page.Rounds.Select(r => r.Title));
            Assert.Equal(4, page.Rounds[0].Games.Count);
            Assert.DoesNotContain(page.Rounds[0].Games, g => g.Top == "To be drawn");
            Assert.StartsWith("Winner of quarterfinal 1", page.Rounds[1].Games[0].Top);
            _out.WriteLine(page.BracketNote);
            Check("bracket before");
            page.EventTabs[2].Go.Execute(null);
            Assert.True(page.ShowPastTab);
            Assert.Empty(page.PastRows);
            Assert.Contains("kept here once it's played", page.PastEmpty);
            page.EventTabs[3].Go.Execute(null);
            Assert.True(page.ShowRulesTab);
            Assert.Equal(7, page.RuleRows.Count);
            Assert.Contains(page.RuleRows, r => r.Label == "DATES" && r.Text.Contains("Thu, Nov"));
            Check("rules");

            // After Thanksgiving week: scores in every round, a champion on Past champions.
            var t = CollegeWorld.Thanksgiving(c.Season.Year);
            int guard = 0;
            while (s.Today <= t.AddDays(4) && guard++ < 200) s.AdvanceDay();
            vm.AfterTick();
            vm.Navigate("Invitationals");
            page = (InvitationalsViewModel)vm.CurrentPage!;
            page.OpenEvent(e);
            page.EventTabs[1].Go.Execute(null);
            Assert.All(page.Rounds, r => Assert.All(r.Games, g => Assert.True(g.TopWon || g.BottomWon)));
            Check("bracket played");
            page.EventTabs[2].Go.Execute(null);
            var row = Assert.Single(page.PastRows);
            Assert.Equal($"{c.Season.Year}-{(c.Season.Year + 1) % 100:00}", row.Season);
            Assert.StartsWith("Final: ", row.Line);
            _out.WriteLine($"{row.Season} {row.Champion} · {row.Line}");
            Check("past champions");

            // A showcase's card.
            page.OpenEvent(CollegeWorld.Catalog.First(x => x.Key == "queencity"));
            page.EventTabs[1].Go.Execute(null);
            Assert.Equal("THE CARD", Assert.Single(page.Rounds).Title);
            Assert.Equal(2, page.Rounds[0].Games.Count);
            Assert.Equal("Past results", page.EventTabs[2].Label);
            Check("showcase card");

            void Check(string what)
            {
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.0), (1280, 1.3) })
                {
                    window.Width = w; window.ApplyScale(scale);
                    Settle(window);
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{w}px {scale:0.0}x {what} | {p}");
                    Snap(window, $"run393-{what.Replace(' ', '-')}-{w}-{scale * 100:0}");
                }
                window.Width = 1480; window.ApplyScale(1.0); Settle(window);
            }
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        foreach (var p in problems) _out.WriteLine(p);
        if (report is { Length: > 0 }) File.AppendAllLines(report, problems);
        Assert.Empty(problems);
    }

    private static void Settle(MainWindow window)
    {
        for (int i = 0; i < 3; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
    }

    private static void Snap(MainWindow window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        using var frame = window.CaptureRenderedFrame();
        frame?.Save(Path.Combine(shots, $"{name}.png"));
    }
}
