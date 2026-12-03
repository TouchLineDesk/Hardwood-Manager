using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 314: H358 (an empty staff post beat a weak coach: training 4.3 with a Dev 3 coach, 7.1 without him) and H349 ("bigger
/// jobs" ranked across college and the pros: a G League club "a step up" from Virginia Tech, the Hawks offered after 12-18).
/// </summary>
[Collection(SharedUiState.Name)]
public class Run314EmptyPostJobsTests
{
    [Fact]
    public void An_empty_post_is_never_better_than_the_worst_coach()
    {
        foreach (var (seed, abbr) in new[] { (77UL, "SAS"), (31UL, "PHX") })
        {
            var probe = GameSession.NewGame(seed, 1, null);
            var s = GameSession.NewGame(seed, probe.League.Teams.First(t => t.Abbreviation == abbr).Id, null);
            var t = s.HumanTeam;
            Staff Post(StaffRole r) => t.Staff.Single(x => x.Role == r);
            foreach (var rating in new[] { 1, 3, 6 })
            {
                var dev = Post(StaffRole.DevelopmentCoach); dev.Development = rating;
                var asst = Post(StaffRole.AssistantCoach); asst.Coaching = rating;
                var sc = Post(StaffRole.StrengthCoach); sc.Fitness = rating;
                var ph = Post(StaffRole.Physio); ph.Medical = rating;
                var scout = Post(StaffRole.Scout); scout.Scouting = rating;
                // Appalachian State's Dev 3 coach: the post is worse without him, never better.
                Assert.True(StaffEffects.TrainingQuality(t) > StaffEffects.TrainingQuality(t, dev), $"dev {rating}");
                Assert.True(StaffEffects.TrainingQuality(t) > StaffEffects.TrainingQuality(t, asst), $"assistant {rating}");
                Assert.True(StaffEffects.InjuryRiskFactor(t) < StaffEffects.InjuryRiskFactor(t, sc), $"strength {rating}");
                Assert.True(StaffEffects.RecoveryFactor(t) < StaffEffects.RecoveryFactor(t, ph), $"physio {rating}");
                Assert.True(StaffEffects.ScoutingKnowledge(t) > StaffEffects.ScoutingKnowledge(t, scout), $"scout {rating}");
            }
            // No scout sees what the summary always said: 30% (plus the analytics edge and a film junkie, within the clamp).
            Assert.Equal(Math.Clamp(0.3 + (Post(StaffRole.AssistantCoach).Is("Film junkie") ? 0.03 : 0) + 0.03 * t.Money.Facilities.Analytics.Edge, 0.3, 0.97),
                StaffEffects.ScoutingKnowledge(t, Post(StaffRole.Scout)), 6);

            // A club you don't coach keeps the old standard for a vacancy (7; scouting 4), so the world plays as before.
            var ai = s.League.Teams.First(x => x != t);
            var aiDev = ai.Staff.Single(x => x.Role == StaffRole.DevelopmentCoach);
            double q7 = 7 * 0.7 + (ai.Staff.Single(x => x.Role == StaffRole.AssistantCoach).Coaching) * 0.3
                + StaffEffects.IntensityQuality(ai.Training.Intensity) + 0.4 * ai.Money.Facilities.Practice.Edge;
            Assert.Equal(q7, StaffEffects.TrainingQuality(ai, aiDev), 9);
            var aiScout = ai.Staff.Single(x => x.Role == StaffRole.Scout);
            Assert.Equal(Math.Clamp(0.3 + 4 / 20.0 * 0.65 + (ai.Staff.Single(x => x.Role == StaffRole.AssistantCoach).Is("Film junkie") ? 0.03 : 0)
                + 0.03 * ai.Money.Facilities.Analytics.Edge, 0.3, 0.97), StaffEffects.ScoutingKnowledge(ai, aiScout), 9);
            // And the club you leave goes back to it.
            var dev0 = Post(StaffRole.DevelopmentCoach);
            s.Fire();
            Assert.Equal(7 * 0.7 + Post(StaffRole.AssistantCoach).Coaching * 0.3 + StaffEffects.IntensityQuality(t.Training.Intensity)
                + 0.4 * t.Money.Facilities.Practice.Edge, StaffEffects.TrainingQuality(t, dev0), 9);
        }
    }

    [Fact]
    public void A_job_across_college_and_the_pros_is_a_move_not_a_step_up_and_a_losing_college_coach_isnt_sold_pro_jobs()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
        var cw = world.College!;
        var program = cw.Programs.OrderBy(p => cw.Prestige[p.Id]).Skip(100).First();
        var coach = new Coach { FirstName = "Danny", LastName = "Garrett", Reputation = 40 };
        var s = GameSession.NewGame(5, program.Id, null, coach: coach);
        Assert.True(s.InCollege);
        var pros = s.League.Teams.OrderByDescending(t => s.JobPrestige(t)).Take(2).ToList();
        var bigger = s.World.College!.Programs.OrderByDescending(p => s.World.College!.Prestige[p.Id]).First();
        Assert.Equal(JobMove.ToPros, s.MoveKind(pros[0]));
        Assert.Equal(JobMove.StepUp, s.MoveKind(bigger));
        Assert.Equal("a move to the pros", GameSession.MoveWords(s.MoveKind(pros[0])));

        // After a losing season (Virginia Tech, 12-18): no pro club opens to him, and the Board says why.
        s.Job.LastSeasonWinning = false;
        Assert.True(s.LosingCollegeSeasonInWork);
        Assert.Equal(0, s.HireChanceFor(pros[0]));
        Assert.Contains("pro clubs won't consider you", s.LosingSeasonJobsNote());
        s.CoachLeaves(pros[0], "fired");
        Assert.DoesNotContain(s.Job.Vacancies, v => v.TeamId == pros[0].Id);

        // A winning season (or a big name) opens them again.
        s.Job.LastSeasonWinning = true;
        Assert.False(s.LosingCollegeSeasonInWork);
        Assert.Equal("", s.LosingSeasonJobsNote());
        s.CoachLeaves(pros[1], "fired");
        Assert.Contains(s.Job.Vacancies, v => v.TeamId == pros[1].Id && v.WhileEmployed);
        s.Job.LastSeasonWinning = false; s.Coach.Reputation = 95;
        Assert.False(s.LosingCollegeSeasonInWork);

        // And the other way: to an NBA coach a college program is a move to college, another NBA club a step up.
        var nba = GameSession.NewGame(5, 1, null);
        Assert.Equal(JobMove.ToCollege, nba.MoveKind(nba.World.College!.Programs[0]));
        Assert.Equal(JobMove.StepUp, nba.MoveKind(nba.League.Teams.First(t => t != nba.HumanTeam)));
        nba.Fire();
        Assert.Equal(JobMove.None, nba.MoveKind(nba.League.Teams[2])); // out of work: every opening is just a job
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_job_centre_marks_a_step_up_and_a_move_across()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run314-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(5, 2026, GameSession.DefaultFullSim);
            var cw = world.College!;
            var program = cw.Programs.OrderBy(p => cw.Prestige[p.Id]).Skip(100).First();
            var s = GameSession.NewGame(5, program.Id, path, coach: new Coach { FirstName = "Danny", LastName = "Garrett", Reputation = 60 });
            var pro = s.League.Teams.OrderByDescending(t => s.JobPrestige(t)).First();
            var big = s.World.College!.Programs.OrderByDescending(p => s.World.College!.Prestige[p.Id]).First();
            foreach (var t in new[] { big, pro }) s.Job.Vacancies.Add(new Vacancy { TeamId = t.Id, Opened = s.Today, WhileEmployed = true });

            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("Board"); Settle();
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            board.Refresh(); Settle();

            Assert.Equal("Your career: open jobs", board.JobsTitle);
            Assert.DoesNotContain("would be a step up", board.JobsNote);
            var up = board.Vacancies.Single(r => r.Team == big);
            var across = board.Vacancies.Single(r => r.Team == pro);
            Assert.Equal("Step up", up.Move);
            Assert.Equal("To the pros", across.Move);
            Assert.Contains("aren't one ladder", across.MoveTip);

            foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
            {
                window.ApplyScale(scale); window.Width = width; window.Height = height; Settle();
                var panel = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "JobCentre");
                Assert.True(panel.IsEffectivelyVisible);
                Assert.Empty(Run311StaffF3Tests.Sentences(panel));
                Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "To the pros");
                Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
                {
                    panel.BringIntoView(); Settle(); window.CaptureRenderedFrame(); Settle();
                    using var f = window.CaptureRenderedFrame();
                    f?.Save(Path.Combine(dir, $"run314-job-centre-{width}{(scale > 1 ? "-130" : "")}.png"));
                }
            }

            // Only bigger jobs on your own side: the old title and line.
            s.Job.Vacancies.RemoveAll(v => v.TeamId == pro.Id);
            board.Refresh(); Settle();
            Assert.Equal("Your career: bigger jobs", board.JobsTitle);
            Assert.Contains("would be a step up", board.JobsNote);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
