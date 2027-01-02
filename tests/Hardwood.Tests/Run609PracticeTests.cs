using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Avalonia.Headless;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 609 (H863; Danny, Dec 31): the whole season's practice counts, with a real trade-off between growth and injuries.</summary>
[Collection(SharedUiState.Name)]
public class Run609PracticeTests
{
    private readonly ITestOutputHelper _out;
    public Run609PracticeTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_balanced_week_is_what_every_other_club_has_and_hard_work_pays_and_costs()
    {
        Assert.Equal(1.0, StaffEffects.LoadGrowth(50)); Assert.Equal(1.0, StaffEffects.LoadRisk(50));
        Assert.Equal(1.20, StaffEffects.LoadGrowth(100), 9); Assert.Equal(1.50, StaffEffects.LoadRisk(100), 9);
        Assert.Equal(0.75, StaffEffects.LoadGrowth(0), 9); Assert.Equal(0.70, StaffEffects.LoadRisk(0), 9);
        Assert.Equal((1.0, 3.0, 0.5), (StaffEffects.LoadRisk(50, true), StaffEffects.LoadRisk(100, true), StaffEffects.LoadRisk(0, true)));
        for (int i = 1; i <= 100; i++) { Assert.True(StaffEffects.LoadGrowth(i) > StaffEffects.LoadGrowth(i - 1)); Assert.True(StaffEffects.LoadRisk(i) > StaffEffects.LoadRisk(i - 1)); }
    }

    [Fact]
    public void One_day_changes_little_and_a_day_counts_once()
    {
        var day = new DateOnly(2026, 11, 1); PracticeLoad? log = null;
        for (int i = 0; i < 29; i++) log = PracticeLoad.Add(log, 2026, day.AddDays(i), 0);
        Assert.InRange(log!.Recent, 0, 5);
        log = PracticeLoad.Add(log, 2026, day.AddDays(29), 100);   // rest all month, one brutal day before growth lands
        Assert.Equal(log, PracticeLoad.Add(log, 2026, day.AddDays(29), 100));
        Assert.Equal(100 / 30.0, log.MonthAverage!.Value, 6);
        Assert.InRange(log.Recent, 10, 15);
        // Two weeks of a new load are most of the way there.
        for (int i = 30; i < 44; i++) log = PracticeLoad.Add(log, 2026, day.AddDays(i), 100);
        Assert.InRange(log.Recent, 75, 90);
        // A paid month starts again; with no practice since, the season's average counts.
        log = log.MonthPaid();
        Assert.Equal(log.SeasonAverage, log.MonthAverage);
        Assert.Equal(log, PracticeLoad.Decode(log.Encode()));
        Assert.Null(PracticeLoad.Decode("2026;nonsense")); Assert.Null(PracticeLoad.Decode(null));
        // After the last game the season's average fills the month, so three hard days at the end don't decide it.
        var end = PracticeLoad.Add(log, 2026, log.Day.AddDays(1), 100).SeasonOver(log.Day.AddDays(2)); double usual = end.SeasonAverage!.Value;
        for (int i = 3; i < 31; i++) end = end.SeasonOver(log.Day.AddDays(i));
        Assert.InRange(end.MonthAverage!.Value, usual, usual + 3);
        Assert.Equal(end, PracticeLoad.Decode(end.Encode()));
        // Hired on the 27th: the month was a normal one until then.
        var late = PracticeLoad.Add(null, 2026, new DateOnly(2027, 2, 27), 100);
        Assert.InRange(late.MonthAverage!.Value, 50, 55);
        // No log: a balanced week, whatever intensity a coach left behind.
        var left = new TrainingPlan { Intensity = 90 };
        Assert.Equal((50.0, 50.0), (left.MonthLoad, left.RecentLoad));
        // A new season starts from normal legs.
        var next = PracticeLoad.Add(log, 2027, new DateOnly(2027, 10, 1), 50);
        Assert.Equal((1, 50.0), (next.Days, next.Recent));
    }

    [Fact]
    public void The_growth_ahead_reads_the_week_while_the_club_plays_and_the_season_after()
    {
        var summer = new DateOnly(2027, 7, 1); var end = new DateOnly(2027, 4, 12);
        double Ahead(PracticeLoad? log, int load, DateOnly today, bool done) => MonthlyGrowth.PracticeAhead(log, load, today, summer, done ? today : end, done);
        PracticeLoad? log = null;
        for (var d = new DateOnly(2026, 10, 1); d < new DateOnly(2027, 4, 20); d = d.AddDays(1)) { if (d.Day == 1 && log != null) log = log.MonthPaid(); log = PracticeLoad.Add(log, 2026, d, 50); }
        var april = new DateOnly(2027, 4, 20);
        // Still in the playoffs: the week counts. Out: it doesn't, and neither does a month's last hard fortnight for the months after.
        Assert.True(Ahead(log, 100, april, false) > Ahead(log, 50, april, false) + 0.01);
        Assert.Equal(1, Ahead(log, 50, april, false), 9);
        Assert.Equal(Ahead(log, 0, april, true), Ahead(log, 100, april, true));
        for (int i = 0; i < 10; i++) log = PracticeLoad.Add(log, 2026, april.AddDays(i), 100);
        Assert.InRange(Ahead(log, 50, april.AddDays(10), true), 1.01, 1.05);
        // No log yet: normal days behind, and nothing to divide by.
        Assert.Equal(1, Ahead(null, 50, april, false), 9); Assert.Equal(1, Ahead(null, 100, april, true), 9);
        // A full year at one load, and a season abroad that runs past July 1.
        Assert.Equal(1.2, Ahead(null, 100, new DateOnly(2026, 9, 30), false), 9);
        Assert.InRange(Ahead(log, 100, new DateOnly(2027, 7, 5), false), 1, 1.2);
    }

    private static GameSession Career(string kind, string? path = null)
    {
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        return GameSession.NewGame(31, kind switch
        {
            "college" => world.College!.Programs[40].Id, "abroad" => world.Competitions.First(c => c.Profile.Name.Contains("ACB")).Clubs[0].Id,
            _ => league.Teams.OrderBy(t => t.Roster.Average(p => p.Age(new DateOnly(2026, 10, 1)))).First().Id,
        }, path);
    }

    /// <summary>The growth the squad has earned by <paramref name="until"/> (before luck), practising at <paramref name="load"/>.</summary>
    private static double Earned(string kind, DateOnly until, Func<DateOnly, int> load)
    {
        var s = Career(kind); double sum = 0;
        while (s.Today < until) { s.HumanTeam.Training.SetIntensity(load(s.Today)); s.AdvanceDay(); }
        foreach (var p in s.HumanTeam.Roster) sum += p.Growth?.Earned ?? 0;
        return sum;
    }

    [Theory] [InlineData("nba")] [InlineData("abroad")] [InlineData("college")]
    public void The_whole_month_counts_and_the_day_it_lands_does_not(string kind)
    {
        var until = new DateOnly(2026, 12, 2);
        double rest = Earned(kind, until, _ => 0), hard = Earned(kind, until, _ => 100), trick = Earned(kind, until, d => d.AddDays(1).Day == 1 || d.Day == 1 ? 100 : 0);
        _out.WriteLine($"{kind}: rest {rest:0.00}, hard {hard:0.00}, hard only as growth lands {trick:0.00}");
        Assert.True(hard > rest + 0.25, $"hard {hard:0.00}, rest {rest:0.00}");
        Assert.True(trick - rest < (hard - rest) * 0.25, $"rest {rest:0.00}, trick {trick:0.00}, hard {hard:0.00}");
    }

    [Fact]
    public void The_log_is_saved_an_older_save_has_none_and_it_leaves_with_you()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-609-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = Career("abroad", path);
            s.HumanTeam.Training.SetIntensity(90);
            for (int i = 0; i < 12; i++) s.AdvanceDay();
            s.SaveNow();
            var log = s.HumanTeam.Training.Load;
            Assert.Equal(s.Today.AddDays(-1), log!.Day); Assert.True(log.Recent > 75);
            var back = GameSession.Load(path);
            Assert.Equal(log, back.HumanTeam.Training.Load);
            Assert.Equal(StaffEffects.InjuryRiskFactor(s.HumanTeam), StaffEffects.InjuryRiskFactor(back.HumanTeam));

            SqliteConnection.ClearAllPools();
            using (var conn = new SqliteConnection($"Data Source={path}"))
            {
                conn.Open(); using var cmd = conn.CreateCommand();
                cmd.CommandText = "ALTER TABLE training DROP COLUMN load"; cmd.ExecuteNonQuery();
            }
            SqliteConnection.ClearAllPools();
            var old = GameSession.Load(path);
            Assert.Null(old.HumanTeam.Training.Load);
            Assert.Equal(PracticeLoad.Normal, old.HumanTeam.Training.RecentLoad);   // no log: normal legs, whatever week is set
            var day = old.Today; old.AdvanceDay(); old.SaveNow();
            Assert.Equal((day, day.Day), (GameSession.Load(path).HumanTeam.Training.Load!.Day, old.HumanTeam.Training.Load!.Days));

            var club = s.HumanTeam; s.Fire();
            Assert.Null(club.Training.Load); Assert.Equal(PracticeLoad.Normal, club.Training.Intensity);
        }
        finally { SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } }
    }

    [Avalonia.Headless.XUnit.AvaloniaTheory] [InlineData("nba")] [InlineData("abroad")] [InlineData("college")]
    public void The_page_prices_both_sides_of_the_week(string kind)
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath; MainWindow? window = null;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = Career(kind); bool college = kind == "college";
            while (s.Today < new DateOnly(2026, 11, 20)) s.AdvanceDay();
            var vm = new MainViewModel(); window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 }; var w = window; w.Show(); vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("Staff & Training"); Settle();
            var st = (StaffViewModel)vm.CurrentPage!;
            PlanGauge G(string label) => st.Gauges.Single(g => g.Label == label);
            Assert.Equal(("Normal", "Normal"), (G("Development pace").Value, G("Injury risk").Value));
            st.UseReadyWeek(100);
            Assert.Equal(("+20%", college ? "+200%" : "+50%"), (G("Development pace").Value, G("Injury risk").Value));
            Assert.Contains("ability points across your squad", G("Development pace").Text);
            Assert.True(s.PracticeWorth().Points > 0);
            var was = s.HumanTeam.Training.Load;
            for (int i = 0; i < 3; i++) s.AdvanceDay();
            Assert.True(s.HumanTeam.Training.RecentLoad > was!.Recent);
            vm.Navigate("Home"); Settle(); vm.Navigate("Staff & Training"); Settle(); st = (StaffViewModel)vm.CurrentPage!; st.Tab = StaffViewModel.TrainingTab; Settle();
            var problems = new List<string>();
            foreach (var (wd, h, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
            {
                w.ApplyScale(scale); w.Width = wd; w.Height = h; Settle();
                problems.AddRange(LayoutCheck.Scan(w).Select(x => $"{kind} {wd}/{scale}: {x}"));
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is not { Length: > 0 } dir) continue;
                Directory.CreateDirectory(dir); w.Height = h * 1.6; Settle(); w.CaptureRenderedFrame(); Settle();
                using var f = w.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run609-{kind}-{wd}{(scale > 1 ? "-130" : "")}.png"));
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
            _out.WriteLine(string.Join("\n", st.Gauges.Select(g => $"{g.Label} {g.Value}: {g.Text}")) + "\n" + st.PracticeSoFar);
            st.UseReadyWeek(0);
            Assert.Equal(("−25%", college ? "−50%" : "−30%"), (G("Development pace").Value, G("Injury risk").Value));
            Assert.Contains("it costs about", G("Development pace").Text);
            Assert.True(s.PracticeWorth().Points < 0);
            Assert.StartsWith("Your practice so far", st.PracticeSoFar);
            _out.WriteLine(G("Development pace").Text + "\n" + G("Injury risk").Text + "\n" + st.PracticeSoFar);
        }
        finally { window?.Close(); AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath; }
    }
}
