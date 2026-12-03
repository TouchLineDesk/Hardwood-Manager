using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 301 (Danny's `danny-staff-replicate-fm-dec2`: "staff page is still a mess … replicate it"; and the standing rule
/// `danny-less-text-fm-layout-dec2`): the Staff Overview rebuilt to FM's. Each department panel is a coloured header, a big
/// headcount, person icons, filled/allowed lines and a Team Comparison chart (your post's key rating; the league's highest
/// and lowest as yellow and purple ticks). No sentence sits on a panel: the explanations are tooltips.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run301StaffOverviewFmTests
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
    public void The_comparison_reads_each_posts_key_rating_against_the_leagues_highest_and_lowest()
    {
        var me = Club(1, (StaffRole.DevelopmentCoach, 15), (StaffRole.StrengthCoach, 12));   // no physio
        var a = Club(2, (StaffRole.DevelopmentCoach, 10), (StaffRole.StrengthCoach, 9), (StaffRole.Physio, 10));
        var b = Club(3, (StaffRole.DevelopmentCoach, 18), (StaffRole.StrengthCoach, 16), (StaffRole.Physio, 17));
        var noStaff = new Team { Id = 4, City = "X", Name = "Y", Abbreviation = "XY", Division = "D" };
        var rows = StaffDepartments.Compare(me, new[] { me, a, b, noStaff }, StaffDepartment.Performance);
        Assert.Equal(new[] { "Dev", "Fit", "Med" }, rows.Select(r => r.Short));
        Assert.Equal((15, 18, 10), (rows[0].Mine, rows[0].High!.Value, rows[0].Low!.Value));
        Assert.Equal((12, 16, 9), (rows[1].Mine, rows[1].High!.Value, rows[1].Low!.Value));
        Assert.Equal(b.FullName, rows[1].HighClub);
        Assert.Equal(a.FullName, rows[1].LowClub);
        Assert.Equal((0, 17, 0), (rows[2].Mine, rows[2].High!.Value, rows[2].Low!.Value));   // the empty post reads 0, and is the low
        Assert.Equal(me.FullName, rows[2].LowClub);

        // Fewer than three rated clubs: no league ticks rather than made-up ones.
        var lone = StaffDepartments.Compare(me, new[] { me, noStaff }, StaffDepartment.Coaching);
        Assert.Equal(("Coa", 0), (lone.Single().Short, lone.Single().Mine));
        Assert.Null(lone.Single().High);

        // Every role is charted exactly once.
        Assert.Equal(Enum.GetValues<StaffRole>().OrderBy(x => x),
            Enum.GetValues<StaffDepartment>().SelectMany(d => StaffDepartments.ChartOf(d).Select(c => c.Role)).OrderBy(x => x));
        Assert.Equal(0, TeamCompareBar.TickX(0, 20, 100));
        Assert.Equal(100, TeamCompareBar.TickX(25, 20, 100));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_overview_is_fm_shaped_with_no_paragraphs_on_the_panels()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run301-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            s.FireStaff(s.HumanTeam.Staff.First(x => x.Role == StaffRole.Physio));
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            Assert.Equal(StaffViewModel.OverviewTab, st.Tab);

            var panels = window.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "DepartmentPanels");
            // Five bars (Coa; Dev, Fit, Med; Sco), each with both league ticks in the NBA.
            var bars = panels.GetVisualDescendants().OfType<TeamCompareBar>().ToList();
            Assert.Equal(5, bars.Count);
            Assert.All(bars, b => { Assert.True(b.High >= 0 && b.Low >= 0); Assert.True(b.Bounds.Width > 100); });
            // The headers are FM's capitals; the panel's status and rank are pills.
            Assert.Equal(new[] { "COACHING", "PLAYER DEVELOPMENT & MEDICAL", "SCOUTING" }, st.Departments.Select(d => d.Header));
            Assert.Equal("1 empty", st.Departments[1].Status);
            Assert.Equal("Full", st.Departments[0].Status);
            Assert.All(st.Departments, d => Assert.Matches(@"^\d+(st|nd|rd|th)/\d+$", d.Rank));
            Assert.Equal("2", st.Departments[0].HeadNumber);
            // No paragraph on a panel: every visible text on it is short (the sentences are tooltips).
            var texts = panels.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).ToList();
            Assert.NotEmpty(texts);
            Assert.All(texts, t => Assert.True(t.Text!.Length <= 34, $"paragraph on the Overview: \"{t.Text}\""));
            // The owner's line on the department's size and the league rank are still there, as tooltips.
            Assert.Contains("1 is empty", st.Departments[1].BossLine);
            Assert.Contains("clubs", st.Departments[1].CompareNote);

            // FM's footer buttons.
            var search = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "OverviewSearch");
            search.Command!.Execute(null); Settle();
            Assert.Equal(StaffViewModel.SearchTab, st.Tab);
            st.Tab = StaffViewModel.OverviewTab; Settle();
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "OverviewDuties").Command!.Execute(null); Settle();
            Assert.Equal(StaffViewModel.DutiesTab, st.Tab);

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                foreach (var (w, h, tag) in new[] { (1480, 900, "1480"), (1280, 800, "1280") })
                {
                    window.Width = w; window.Height = h;
                    st.Tab = StaffViewModel.OverviewTab; Settle(); window.CaptureRenderedFrame(); Settle();
                    using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run301-staff-overview-{tag}.png"));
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

    // Run 310: on the UI thread, since StaffViewModel's static brushes belong to whichever thread touched them first
    // (a plain [Fact] after the headless UI tests threw "Call from invalid thread").
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Every_nba_clubs_header_is_readable_and_the_ticks_show_on_the_bars()
    {
        // Review (run 301): the header is the club's accent, and gold/yellow accents (Golden State, the Lakers, Indiana …)
        // made white text vanish; the bars wore the accent too, hiding the yellow "highest" tick.
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        foreach (var t in probe.Teams)
        {
            var accent = ThemeService.AccentFor(t);
            Assert.True(ThemeService.Contrast(ThemeService.ReadableOn(accent, Avalonia.Media.Colors.White), accent) >= 3, t.FullName);
        }
        var fill = ((Avalonia.Media.ISolidColorBrush)StaffViewModel.BarFill).Color;
        Assert.True(ThemeService.Contrast(((Avalonia.Media.ISolidColorBrush)TeamCompareBar.HighBrush).Color, fill) >= 1.8);
    }

    [Fact]
    public void A_college_staff_has_no_league_ticks()
    {
        var s = Run282RecruitOutlookTests.Miami();
        var league = s.ContextOf(s.HumanTeam).Teams;
        if (league.Count(t => t.Staff.Count > 0) >= 3) return;   // only meaningful while other programs have no staff model
        foreach (var d in Enum.GetValues<StaffDepartment>())
            Assert.All(StaffDepartments.Compare(s.HumanTeam, league, d), r => Assert.Null(r.High));
    }
}
