using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 278 (Danny's Dec 1 note `-coach-profile`): "not sure why rival coaches and your coaching career is in the board tab.
/// should be a separate profile tab for the user coach with this and any other personal record keeping data." The coach's
/// records moved to a Profile page in the side menu; the Board keeps a short card with a link there.
/// </summary>
public class Run278CoachProfileTests
{
    [Fact]
    public void Honours_count_only_the_clubs_and_seasons_you_coached()
    {
        var s = GameSession.NewGame(2026, 5, null);
        int season = s.League.Season;
        var mine = s.HumanTeam;
        var other = s.League.Teams.First(t => t.Id != mine.Id);
        var third = s.League.Teams.First(t => t.Id != mine.Id && t.Id != other.Id);
        s.League.History.Clear();   // a new game may carry real past seasons; this test writes its own
        // A past job: two seasons at another club, then this one.
        s.Coach.History.Add(new JobRecord(other.Id, other.FullName, season - 2, season - 1, 50, 32, "Left for " + mine.FullName));

        Assert.Contains((mine.Id, season), s.CoachedSeasons());
        Assert.Contains((other.Id, season - 2), s.CoachedSeasons());
        Assert.DoesNotContain((other.Id, season), s.CoachedSeasons());
        Assert.Equal(3, s.SeasonsCoached());

        s.League.History.Add(new SeasonSummary { Season = season - 3, ChampionTeamId = other.Id, RunnerUpTeamId = third.Id });  // before your time
        s.League.History.Add(new SeasonSummary { Season = season - 2, ChampionTeamId = third.Id, RunnerUpTeamId = other.Id,
            Awards = new SeasonAwards { Season = season - 2, CoachOfYearTeamId = other.Id } });
        s.League.History.Add(new SeasonSummary { Season = season - 1, ChampionTeamId = other.Id, RunnerUpTeamId = third.Id,
            Awards = new SeasonAwards { Season = season - 1, CoachOfYearTeamId = third.Id } });                               // someone else's award
        s.League.History.Add(new SeasonSummary { Season = season, ChampionTeamId = mine.Id, RunnerUpTeamId = other.Id });

        var honours = s.CoachHonours().Select(h => h.Text).ToList();
        string league = s.League.Name;
        Assert.Equal(new[]
        {
            $"{JobRecords.Season(season)} · {league} champions with {mine.FullName}",
            $"{JobRecords.Season(season - 1)} · {league} champions with {other.FullName}",
            $"{JobRecords.Season(season - 2)} · Reached the {league} final with {other.FullName}",
            $"{JobRecords.Season(season - 2)} · {league} Coach of the Year with {other.FullName}",
        }, honours);
        // Review of PR #349: a job you left mid-season doesn't take that season's title (your successor won it), a summer
        // hire who left before the season coached nothing, and a Coach of the Year named for someone else isn't yours.
        var fourth = s.League.Teams.First(t => t.Id != mine.Id && t.Id != other.Id && t.Id != third.Id);
        s.Coach.History.Add(new JobRecord(third.Id, third.FullName, season - 4, season - 4, 9, 11, "Sacked"));
        s.Coach.History.Add(new JobRecord(fourth.Id, fourth.FullName, season - 5, season - 5, 0, 0, "Left for " + other.FullName));
        s.League.History.Add(new SeasonSummary { Season = season - 4, ChampionTeamId = third.Id, RunnerUpTeamId = other.Id,
            Awards = new SeasonAwards { Season = season - 4, CoachOfYearTeamId = third.Id, CoachOfYearName = "Somebody Else" } });
        s.League.History.Add(new SeasonSummary { Season = season - 5, ChampionTeamId = fourth.Id, RunnerUpTeamId = other.Id });
        Assert.Contains((third.Id, season - 4), s.CoachedSeasons());              // he did coach 20 games there
        Assert.DoesNotContain((fourth.Id, season - 5), s.CoachedSeasons());       // but none here
        Assert.Equal(honours, s.CoachHonours().Select(h => h.Text).ToList());
        s.League.History.Add(new SeasonSummary { Season = season - 6, ChampionTeamId = third.Id, RunnerUpTeamId = other.Id,
            Awards = new SeasonAwards { Season = season - 6, CoachOfYearTeamId = mine.Id, CoachOfYearName = s.Coach.Name } });
        Assert.Equal(honours, s.CoachHonours().Select(h => h.Text).ToList());    // named for you, but you weren't there then
    }
}

[Collection(SharedUiState.Name)]
public class Run278CoachProfilePageTests
{
    private readonly ITestOutputHelper _out;
    public Run278CoachProfilePageTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void The_profile_page_holds_the_coachs_records_and_the_board_links_to_it()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        var oldSink = Avalonia.Logging.Logger.Sink;
        var problems = new List<string>();
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var sink = new BugFinder.BindingSink();
            Avalonia.Logging.Logger.Sink = sink;

            // A pro career: the Board keeps a short card; its button opens the Profile page.
            vm.AttachSession(GameSession.NewGame(2026, 5, null));
            Assert.Contains(vm.Nav, n => n.Name == "Profile");
            vm.Navigate("Board"); Settle();
            Assert.DoesNotContain(w.GetVisualDescendants().OfType<Border>(), b => b.Name is "MyCareerPanel" or "RivalCoachesPanel");
            var open = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "OpenProfileButton");
            Assert.True(open.IsEffectivelyVisible);
            open.Command!.Execute(null); Settle();
            var p = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            Assert.True(vm.Nav.First(n => n.Name == "Profile").IsActive);
            var s = vm.Session!;
            Assert.Equal(s.Coach.Name, p.CoachName);
            Assert.StartsWith($"Head coach of {s.HumanTeam.TheFullName} since ", p.CurrentJob);
            Assert.Equal(7, p.CoachAttrs.Count);
            Assert.All(p.CoachAttrs, a => Assert.EndsWith(".", a.What));
            Assert.Contains("current job", p.Jobs[0]);
            Assert.False(p.HasHonours);
            Assert.StartsWith("None yet", p.HonoursNote);
            Assert.False(p.HasMyCareer);
            Assert.False(p.HasRivalCoaches);
            Assert.Equal("1", p.SummaryChips[0].Value);
            foreach (var line in new[] { p.CurrentJob, p.ReputationText }.Concat(p.Jobs)) _out.WriteLine(line);
            Check(w, "pro 1480", problems); Snap(w, "run278-profile-pro-1480");
            w.Width = 1280; w.Height = 800; Settle();
            Check(w, "pro 1280", problems); Snap(w, "run278-profile-pro-1280");
            w.ApplyScale(1.3); Settle();
            Check(w, "pro 1280 at 130%", problems); Snap(w, "run278-profile-pro-1280-130");
            w.ApplyScale(1.0); Settle();
            vm.Navigate("Board"); Settle();
            Check(w, "board 1280", problems); Snap(w, "run278-board-1280");

            // A college career: the career book and the rival coaches are on the Profile page.
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
            int id = world.College!.Programs.First(t => t.FullName.StartsWith("Clemson")).Id;
            vm.AttachSession(GameSession.NewGame(2026, id, null));
            w.Width = 1480; w.Height = 900; Settle();
            vm.Navigate("Profile"); Settle();
            p = Assert.IsType<ProfileViewModel>(vm.CurrentPage);
            Assert.True(p.HasMyCareer);
            Assert.True(p.HasRivalCoaches);
            Assert.DoesNotContain("licence", p.CoachBio);
            p.View = 2; Settle(); // run 361: rival coaches are the third tab
            Assert.Contains(w.GetVisualDescendants().OfType<Border>(), b => b.Name == "RivalCoachesPanel" && b.IsEffectivelyVisible);
            Check(w, "college 1480", problems); Snap(w, "run278-profile-college-1480");
            w.Width = 1280; w.Height = 800; Settle();
            Check(w, "college 1280", problems); Snap(w, "run278-profile-college-1280");
            w.ApplyScale(1.3); Settle();
            Check(w, "college 1280 at 130%", problems); Snap(w, "run278-profile-college-1280-130");
            w.ApplyScale(1.0); Settle();

            Assert.Empty(sink.Errors);
        }
        finally
        {
            Avalonia.Logging.Logger.Sink = oldSink;
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
        }
        Assert.Empty(problems);
    }

    private static void Check(MainWindow w, string label, List<string> problems)
    {
        foreach (var x in LayoutCheck.Scan(w)) problems.Add($"{label} | {x}");
    }

    private static void Snap(MainWindow w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        using (w.CaptureRenderedFrame()) { }   // headless capture lags a layout change by a frame (run 158)
        using var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, $"{name}.png"));
    }
}
