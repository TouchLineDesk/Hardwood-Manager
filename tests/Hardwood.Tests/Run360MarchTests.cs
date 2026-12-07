using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.College;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 360 (`danny-march-mockup-dec5`): the March Madness page as drawn, and the projections under it.</summary>
[Collection(SharedUiState.Name)]
public class Run360MarchTests
{
    private readonly ITestOutputHelper _out;
    public Run360MarchTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void A_scenario_reads_as_its_worse_end()
    {
        static MarchRow Row(int w, int of, MarchSpot a, MarchSpot b) => CollegeViewModel.ScenarioRow(new(w, of, a, b), "ACC");
        var safe = new MarchSpot(MarchStanding.Safe, 7, 14); var safe8 = new MarchSpot(MarchStanding.Safe, 8, 12);
        var last = new MarchSpot(MarchStanding.LastFour, 11, 2); var out1 = new MarchSpot(MarchStanding.Out, 0, -2);
        var title = new MarchSpot(MarchStanding.TitleOnly, 13, 0);
        Assert.Equal(("Win 3 of 4", "A 7 or 8 seed", "SAFE"), Parts(Row(3, 4, safe, safe8)));
        Assert.Equal(("Split 2-2", "An 8 seed", "IN"), Parts(Row(2, 4, new(MarchStanding.In, 8, 5), new(MarchStanding.In, 8, 5))));
        Assert.Equal(("Lose 3 of 4", "Last four in: a First Four game in Dayton", "BUBBLE"), Parts(Row(1, 4, last, last)));
        Assert.Equal(("Lose all 4", "First four out unless you win the ACC tournament", "AT RISK"), Parts(Row(0, 4, out1, out1)));
        Assert.Equal("BUBBLE", Row(1, 2, last, out1).Tag);
        Assert.Equal(("Win both", "A 13 seed, if you win the ACC tournament", "TITLE ONLY"), Parts(Row(2, 2, title, title)));
        static (string, string, string) Parts(MarchRow r) => (r.If, r.Then, r.Tag);
    }

    [AvaloniaTheory]
    [InlineData("Clemson")]
    [InlineData("Duke")]
    [InlineData("Drake")]
    public void The_march_page_tells_the_truth_and_fits(string school)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run360-{Guid.NewGuid():N}.save");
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
            start.SavePath = path; start.SeedText = "360"; start.PlayLeague = "College basketball";
            start.SelectedTeam = start.Teams.First(t => t.Team.City == school);
            start.NewGame();
            var s = vm.Session!; var cw = s.World.College!; int me = s.HumanTeam.Id, y = cw.Season.Year;

            // The field each morning, kept as it was, against the one worked back from the results since.
            var feb22 = new DateOnly(y + 1, 2, 22);
            var kept = new Dictionary<DateOnly, (List<int> Field, int Seed)>();
            while (s.Today < feb22)
            {
                if ((feb22.DayNumber - s.Today.DayNumber) % 7 == 0 && s.Today >= new DateOnly(y + 1, 1, 20)) { var p = cw.ProjectNow(); kept[s.Today] = (p.Field, p.Seeds.GetValueOrDefault(me)); }
                s.AdvanceDay();
            }
            var elo = new Dictionary<int, double>(cw.Season.Elo); int played = cw.Season.Games.Count(g => g.Played);
            var days = Enumerable.Range(1, 4).Select(w => feb22.AddDays(-7 * w)).ToList();
            var past = cw.ProjectionsOn(days);
            for (int i = 0; i < 4; i++) { Assert.Equal(kept[days[i]].Field, past[i].Field); Assert.Equal(kept[days[i]].Seed, past[i].Seeds.GetValueOrDefault(me)); }

            Page("ology", 0);
            var rows = cw.MarchScenarios(me);
            Assert.Equal(elo, cw.Season.Elo); Assert.Equal(played, cw.Season.Games.Count(g => g.Played));   // nothing in the season moved
            Assert.Equal(rows.OrderByDescending(r => r.Wins).Select(r => r.Wins), rows.Select(r => r.Wins));
            int Worth(MarchSpot m) => m.In ? 100 - m.Seed : m.Cushion;
            Assert.True(Worth(rows[0].Best) >= Worth(rows[^1].Worst));
            var college = (CollegeViewModel)vm.CurrentPage!;
            Assert.Equal(16, college.SeedLadder.Count);
            Assert.Equal(5, college.SeedTrend.Split('→').Length);
            Assert.False(college.ShowProjectedField);
            college.ToggleFieldCommand.Execute(null); Assert.True(college.ShowProjectedField); college.ToggleFieldCommand.Execute(null);

            // The conference tournament's week.
            while (!cw.Season.Games.Any(g => g.Stage == "Conference tournament" && g.Played) && !cw.Season.Selected) s.AdvanceDay();
            Page("tournament", 0);
            while (!cw.Season.Games.Any(g => g.Event == CollegeWorld.Madness && g.Round == 2 && g.Played)) s.AdvanceDay();
            Page("bracket", Math.Max(0, cw.RegionOf(me)));
            college = (CollegeViewModel)vm.CurrentPage!;
            Assert.True(college.ShowRegion);
            Assert.Equal(new[] { 8, 4, 2, 1 }, college.RegionRounds.Select(r => r.Games.Count));
            Assert.Equal(cw.Season.Seeds.ContainsKey(me), college.HasWorth);
            while (cw.Season.ChampionId == null) s.AdvanceDay();
            Page("champions", Math.Max(0, cw.RegionOf(me)));

            void Page(string name, int region)
            {
                vm.AfterTick(); vm.Navigate("Home"); vm.Navigate("College");
                var page = (CollegeViewModel)vm.CurrentPage!;
                page.Tab = 2;
                if (cw.Season.Selected) page.BracketView = MadnessBracket.Regions[region];
                _out.WriteLine($"{school} {name} {s.Today}: {page.MarchHeadline} | {string.Join(" | ", page.MarchTiles.Select(t => $"{t.Key} {t.Value} ({t.Sub})"))} | {page.SeedTrend}");
                foreach (var r in page.MarchRows) _out.WriteLine($"   {r.If}: {r.Then} [{r.Tag}]");
                _out.WriteLine($"   {page.MarchNextRound} {page.MarchNextTeams} {page.MarchNextWhen} {page.MarchNextChance} | {page.WorthNow} | {page.WorthNext} | {string.Join("; ", page.MarchUpsets.Select(u => $"{u.Tag} {u.Text}"))}");
                foreach (var (w, scale) in new[] { (1480, 1.0), (1280, 1.3) })
                {
                    window!.Width = w; window.Height = w == 1480 ? 900 : 800;
                    UiScale.Set(scale);
                    for (int i = 0; i < 5; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
                    foreach (var p in LayoutCheck.Scan(window)) problems.Add($"{school} {name} {w} | {p}");
                    if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } shots)
                    {
                        Directory.CreateDirectory(shots);
                        using var frame = window.CaptureRenderedFrame();
                        frame?.Save(Path.Combine(shots, $"run360-{school}-{name}-{w}.png"));
                    }
                }
                UiScale.Set(1.0); window!.Width = 1480; window.Height = 900;
            }
        }
        finally
        {
            UiScale.Set(1.0);
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
        Assert.Empty(problems);
    }
}
