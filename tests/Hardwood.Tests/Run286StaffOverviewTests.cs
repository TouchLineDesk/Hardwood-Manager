using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 286 (Danny's Dec 1 note `-staff-training`, slice S1): Staff &amp; Training laid out like FM21's Staff screen. It opens on
/// an Overview with one panel per department (a headcount, the owner's or AD's line on its size, one marker per person,
/// filled/allowed by role and the department's quality against the league's best and average), and every staff member's
/// card says what he does and what his ratings change, read from the formulas the game plays with.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run286StaffOverviewTests
{
    private static Team Club(int id, params (StaffRole r, int key)[] staff)
    {
        var t = new Team { Id = id, City = $"C{id}", Name = $"N{id}", Abbreviation = $"A{id}", Division = "D" };
        int sid = id * 10;
        foreach (var (r, k) in staff)
            t.Staff.Add(new Staff
            {
                Id = sid++, FirstName = "F", LastName = $"L{sid}", Role = r, TeamId = id,
                Coaching = r == StaffRole.AssistantCoach ? k : 5, Development = r == StaffRole.DevelopmentCoach ? k : 5,
                Fitness = r == StaffRole.StrengthCoach ? k : 5, Medical = r == StaffRole.Physio ? k : 5, Scouting = r == StaffRole.Scout ? k : 5,
            });
        return t;
    }

    [Fact]
    public void A_department_is_ranked_by_its_posts_with_an_empty_post_counting_nothing()
    {
        var me = Club(1, (StaffRole.DevelopmentCoach, 15), (StaffRole.StrengthCoach, 12));   // no physio
        var a = Club(2, (StaffRole.DevelopmentCoach, 10), (StaffRole.StrengthCoach, 10), (StaffRole.Physio, 10));
        var b = Club(3, (StaffRole.DevelopmentCoach, 18), (StaffRole.StrengthCoach, 16), (StaffRole.Physio, 17));
        var noStaff = new Team { Id = 4, City = "X", Name = "Y", Abbreviation = "XY", Division = "D" };
        var r = StaffDepartments.Report(me, new[] { me, a, b, noStaff }, StaffDepartment.Performance);
        Assert.Equal(9.0, r.Quality, 3);                       // (15 + 12 + 0) / 3
        Assert.Equal((2, 3), (r.Filled, r.Allowed));
        Assert.Null(r.Posts.Single(p => p.Role == StaffRole.Physio).Holder);
        Assert.Equal(17.0, r.LeagueBest!.Value, 3);
        Assert.Equal(b.FullName, r.BestClub);
        Assert.Equal((3, 3), (r.Rank, r.Of));                   // the club with no staff isn't rated
        Assert.Equal((9 + 10 + 17) / 3.0, r.LeagueAverage!.Value, 3);

        // Fewer than three rated clubs: no chart rather than a made-up one.
        var lone = StaffDepartments.Report(me, new[] { me, noStaff }, StaffDepartment.Coaching);
        Assert.Null(lone.LeagueBest);
        Assert.Equal(0, lone.Quality);

        // Every role sits in exactly one department.
        Assert.Equal(Enum.GetValues<StaffRole>().OrderBy(x => x), Enum.GetValues<StaffDepartment>().SelectMany(StaffDepartments.RolesOf).OrderBy(x => x));
        Assert.Equal("Recruiting", StaffDepartments.Name(StaffDepartment.Scouting, college: true));
    }

    [Fact]
    public void Reading_a_team_without_one_man_matches_the_team_with_his_post_empty()
    {
        var t = Club(1, (StaffRole.AssistantCoach, 14), (StaffRole.DevelopmentCoach, 16), (StaffRole.StrengthCoach, 15), (StaffRole.Physio, 13), (StaffRole.Scout, 17));
        foreach (var st in t.Staff.ToList())
        {
            double q = StaffEffects.TrainingQuality(t, st), inj = StaffEffects.InjuryRiskFactor(t, st), rec = StaffEffects.RecoveryFactor(t, st), sc = StaffEffects.ScoutingKnowledge(t, st);
            t.Staff.Remove(st);
            Assert.Equal(StaffEffects.TrainingQuality(t), q, 9);
            Assert.Equal(StaffEffects.InjuryRiskFactor(t), inj, 9);
            Assert.Equal(StaffEffects.RecoveryFactor(t), rec, 9);
            Assert.Equal(StaffEffects.ScoutingKnowledge(t), sc, 9);
            t.Staff.Add(st);
        }
        // And with nobody left out it's the plain reading.
        Assert.Equal(StaffEffects.TrainingQuality(t), StaffEffects.TrainingQuality(t, null), 9);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_page_opens_on_the_overview_and_each_card_says_what_he_does()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run286-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var physio = s.HumanTeam.Staff.First(x => x.Role == StaffRole.Physio);
            s.FireStaff(physio);
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            Assert.Equal(StaffViewModel.OverviewTab, st.Tab);
            Assert.Equal(new[] { "Overview", "Your staff", "Staff search", "Responsibilities", "Training" }, st.Tabs);
            var panels = window.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "DepartmentPanels");
            Assert.True(panels.IsEffectivelyVisible);

            // Three departments: coaching (you first, then the assistant), development & medical (the empty physio), scouting.
            Assert.Equal(new[] { "Coaching", "Player development & medical", "Scouting" }, st.Departments.Select(d => d.Name));
            var coaching = st.Departments[0];
            Assert.Contains("(you)", coaching.People[0].Tip);
            Assert.Equal("Head coach (you)", coaching.Posts[0].Role);
            Assert.Equal("2 staff", coaching.Headcount);
            var perf = st.Departments[1];
            Assert.False(perf.BossHappy);
            Assert.Contains("1 is empty", perf.BossLine);
            Assert.Contains(s.HumanTeam.Owner.Name, perf.BossLine);
            Assert.Equal(3, perf.People.Count);
            Assert.Single(perf.People, p => p.Vacant);
            Assert.Equal("0/1", perf.Posts.Single(p => p.Role == "Physio").Count);
            Assert.True(perf.Posts.Single(p => p.Role == "Physio").Short);
            Assert.True(st.Departments[2].BossHappy);
            // The NBA's clubs all have staff, so each department is charted against the league (run 301: FM's Team
            // Comparison, one bar per post's key rating with the league's highest and lowest as ticks).
            Assert.Equal(new[] { "Coa", "Dev|Fit|Med", "Sco" }, st.Departments.Select(d => string.Join("|", d.Bars.Select(b => b.Label))));
            Assert.All(st.Departments.SelectMany(d => d.Bars), b => Assert.True(b.High >= b.Value && b.Value >= b.Low && b.Low >= 0));
            Assert.Contains("clubs", perf.CompareNote);
            // The physio's empty post reads 0 and is the league's lowest.
            var t = s.HumanTeam;
            Assert.Equal(t.Staff.First(x => x.Role == StaffRole.DevelopmentCoach).Development, perf.Bars[0].Value);
            Assert.Equal(0, perf.Bars[2].Value);
            Assert.Equal(0, perf.Bars[2].Low);

            // Your staff: each card says what he does and what his rating changes, from the game's own formulas.
            st.Tab = StaffViewModel.StaffTab; Settle();
            Assert.All(st.Ours, r => { Assert.True(r.HasJob); Assert.False(string.IsNullOrEmpty(r.Impact)); });
            var dev = st.Ours.Single(r => r.Staff.Role == StaffRole.DevelopmentCoach);
            Assert.Contains($"training quality {StaffEffects.TrainingQuality(t):0.0} with him, {StaffEffects.TrainingQuality(t, dev.Staff):0.0} with the post empty", dev.Impact);
            var sc = st.Ours.Single(r => r.Staff.Role == StaffRole.StrengthCoach);
            Assert.Contains($"×{StaffEffects.InjuryRiskFactor(t):0.00} with him", sc.Impact);
            // Review: the cards' numbers follow the intensity slider.
            st.Intensity = t.Training.Intensity >= 50 ? 10 : 90; Settle();
            Assert.Contains($"training quality {StaffEffects.TrainingQuality(t):0.0} with him", dev.Impact);
            Assert.Contains($"×{StaffEffects.InjuryRiskFactor(t):0.00} with him", sc.Impact);
            // Run 311 (Staff F3): his job and the sentence are the tooltip of one chip with the numbers.
            var jobChip = window.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == dev.ImpactChip && x.DataContext == dev);
            Assert.True(jobChip.IsEffectivelyVisible);
            Assert.Contains(dev.Job, dev.JobTip);

            // Responsibilities follow the switches.
            st.Tab = StaffViewModel.DutiesTab; Settle();
            Assert.Equal("You", st.Duties[0].Who);
            st.DelegateTraining = true; Settle();
            Assert.Contains(t.Staff.First(x => x.Role == StaffRole.DevelopmentCoach).Name, st.Duties[0].Who);
            st.DelegateTraining = false; Settle();
            Assert.Equal("You", st.Duties[0].Who);   // and back (the screenshot caught it staying with the coach)
            Assert.DoesNotContain("set intensity", st.DelegationNote);

            // A vacancy's "Find one" opens Staff search on that role.
            st.FindFor(StaffRole.Physio); Settle();
            Assert.Equal(StaffViewModel.SearchTab, st.Tab);
            Assert.Equal("Physio", st.RoleFilter);

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                foreach (var (w, h, tag) in new[] { (1480, 900, "1480"), (1280, 800, "1280") })
                {
                    window.Width = w; window.Height = h;
                    foreach (var (tab, name) in new[] { (StaffViewModel.OverviewTab, "overview"), (StaffViewModel.StaffTab, "yours"), (StaffViewModel.DutiesTab, "duties") })
                    {
                        st.Tab = tab; Settle(); window.CaptureRenderedFrame(); Settle();
                        using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run286-staff-{name}-{tag}.png"));
                    }
                }
            }
            window.Close();
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(AppSettings.FilePath)) File.Delete(AppSettings.FilePath);
            AppSettings.FilePath = oldPath; AppSettings.Use(oldSettings);
        }
    }

    [Fact]
    public void A_college_staff_reads_in_college_words_and_has_no_made_up_league_chart()
    {
        var s = Run282RecruitOutlookTests.Miami();
        var league = s.ContextOf(s.HumanTeam).Teams;
        var r = StaffDepartments.Report(s.HumanTeam, league, StaffDepartment.Scouting);
        // Other programs have no staff model, so there's nothing honest to rank against.
        if (league.Count(t => t.Staff.Count > 0) < 3) Assert.Null(r.LeagueBest);
        Assert.Equal("Recruiting", StaffDepartments.Name(StaffDepartment.Scouting, s.CollegeWords));
        Assert.Contains("recruits", StaffViewModel.JobOf(StaffRole.Scout, college: true));
        Assert.Contains("athletic trainer", StaffViewModel.JobOf(StaffRole.Physio, college: true));
    }

    [Fact]
    public void Abroad_the_projection_reads_the_league_standard_the_summer_plays_with()
    {
        // GameWorld's summer grows a club abroad (yours included) at 10 plus facilities: no staff, no focus. The Staff page's
        // projection used your staff's training quality there; it now reads the same number the summer does.
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var acb = world.Competitions.First(c => c.Profile.Name.Contains("ACB"));
        var s = GameSession.NewGame(31, acb.Clubs[0].Id, null);
        Assert.False(s.InNabl);
        var summer = new DateOnly(s.League.Season + 1, 7, 1);
        foreach (var p in s.HumanTeam.Roster.Take(5))
        {
            double mpg = s.MyStats.TryGetValue(p.Id, out var st) ? st.Mpg : 0;
            var (g, d) = Hardwood.Core.Season.DevelopmentEngine.Expected(p, p.Age(summer), mpg, 10 + StaffEffects.FacilityTraining(s.HumanTeam, p, summer));
            var (g0, d0) = Hardwood.Core.Season.DevelopmentEngine.Expected(p, p.Age(summer), mpg, 10);
            var (change, fromStaff) = s.Projection(p);
            Assert.Equal((g - d) - (g0 - d0), fromStaff, 9);
            Assert.Equal(Math.Min(g - d, p.PotentialAbility - p.CurrentAbility), change, 9);
        }
    }
}
