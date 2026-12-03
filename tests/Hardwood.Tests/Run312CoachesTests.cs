using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 312 (Danny's `danny-staff-keep-going-dec3`, Staff F4; `danny-less-text-fm-layout-dec2`): the Training tab as FM's
/// Training sub-tabs (Calendar · Coaches · Individual), with FM's Coaches view: six unit cards, each with stars, one dot per
/// coach, "Led by …" and a workload pill. Presentation only: the cards read the practice week and the staff, change nothing.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run312CoachesTests
{
    private readonly ITestOutputHelper _out;
    public Run312CoachesTests(ITestOutputHelper o) => _out = o;

    private static Team Club(int dev, int asst, int fit, int? med)
    {
        var t = new Team { Id = 1, City = "Test", Name = "Club", Abbreviation = "TST", Division = "D" };
        Staff S(StaffRole r) => new() { Id = (int)r + 1, FirstName = "A", LastName = r.ToString(), Role = r };
        var d = S(StaffRole.DevelopmentCoach); d.Development = dev; t.Staff.Add(d);
        var a = S(StaffRole.AssistantCoach); a.Coaching = asst; t.Staff.Add(a);
        var f = S(StaffRole.StrengthCoach); f.Fitness = fit; t.Staff.Add(f);
        if (med is { } m) { var p = S(StaffRole.Physio); p.Medical = m; t.Staff.Add(p); }
        return t;
    }

    [Fact]
    public void Units_read_the_week_and_the_ratings()
    {
        var t = Club(16, 12, 8, null);
        var you = new Hardwood.Core.Jobs.Coach();
        you.Attributes[Hardwood.Core.Jobs.CoachAttr.Offence] = 14;
        var week = PracticeWeek.Template(50);
        var cards = TrainingUnits.For(t, you, you.Name, week, injured: 2);
        Assert.Equal(6, cards.Count);
        // Every practice session with a load falls in exactly one unit (Off is no practice).
        foreach (var s in Enum.GetValues<PracticeSession>().Where(s => s != PracticeSession.Off))
            Assert.Single(cards, c => c.Sessions.Contains(s));
        int practice = week.Count(s => s != PracticeSession.Off && s != PracticeSession.Recovery);
        Assert.Equal(practice, cards.Where(c => c.Unit != TrainingUnits.Unit.Medical).Sum(c => c.SessionsThisWeek));

        var shooting = cards.Single(c => c.Unit == TrainingUnits.Unit.Shooting);
        Assert.Equal(week.Count(s => s == PracticeSession.Shooting), shooting.SessionsThisWeek);
        Assert.Equal(4.0, shooting.Stars);                       // (16 + 14) / 2 = 15 → 3.75 → 4
        Assert.Equal(StaffRole.DevelopmentCoach, shooting.Lead!.Role);
        var cond = cards.Single(c => c.Unit == TrainingUnits.Unit.Conditioning);
        Assert.Equal(2.0, cond.Stars);                           // 8 / 4
        // An empty physio post: no coach, no stars; the treatment of two injured players still counts as work.
        var med = cards.Single(c => c.Unit == TrainingUnits.Unit.Medical);
        Assert.Null(med.Lead); Assert.Equal(0, med.Stars); Assert.Equal("None", med.Workload);
        Assert.True(Assert.Single(med.Coaches).Vacant);
        // With the development coach gone, you lead shooting on your own rating.
        t.Staff.RemoveAll(x => x.Role == StaffRole.DevelopmentCoach);
        var after = TrainingUnits.For(t, you, you.Name, week).Single(c => c.Unit == TrainingUnits.Unit.Shooting);
        Assert.True(after.Lead!.IsYou);
        Assert.Equal(2.0, after.Stars);                          // review: the empty post counts 0: (0 + 14) / 2 = 7 → 1.75 → 2
        Assert.True(after.Stars < shooting.Stars);               // firing a coach never raises the stars
    }

    [Fact]
    public void Workload_grows_with_the_week()
    {
        var t = Club(12, 12, 12, 12);
        var you = new Hardwood.Core.Jobs.Coach();
        string Lead(int intensity) => string.Join(" ", TrainingUnits.Workloads(TrainingUnits.For(t, you, you.Name, PracticeWeek.Template(intensity)))
            .Select(w => $"{(w.Coach.IsYou ? "you" : w.Coach.Role.ToString())}={w.Load:0.#}/{w.Word}"));
        foreach (int i in new[] { 0, 20, 50, 80, 100 }) _out.WriteLine($"{i}: {Lead(i)}");
        var light = TrainingUnits.Workloads(TrainingUnits.For(t, you, you.Name, PracticeWeek.Template(10)));
        var heavy = TrainingUnits.Workloads(TrainingUnits.For(t, you, you.Name, PracticeWeek.Template(100)));
        Assert.All(light, w => Assert.Equal("Light", w.Word));
        Assert.Contains(heavy, w => w.Word == "Heavy");
        // A coach's load is his units' load shared with their other coach: the strip adds up to the week's load.
        Assert.Equal(PracticeWeek.Load(PracticeWeek.Template(100)), heavy.Sum(w => w.Load), 3);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_coaches_view_is_cards_and_pills_pro_at_1480() => Check(college: false, 1480, 900, 1.0);

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_coaches_view_reads_the_same_in_college_at_1280_and_130_percent() => Check(college: true, 1280, 800, 1.3);

    private static void Check(bool college, double width, double height, double scale)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run312-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            GameSession s;
            if (college) s = Run282RecruitOutlookTests.Miami();
            else
            {
                var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
                s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            }
            if (s.HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.Physio) is { } physio) s.FireStaff(physio);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show();
            window.ApplyScale(scale); window.Width = width; window.Height = height;
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            // H331: the summary tiles show on Overview and Your staff, not on the tabs with their own controls.
            var tiles = window.GetVisualDescendants().OfType<Control>().Single(x => x.Name == "StaffTiles");
            Assert.True(tiles.IsEffectivelyVisible);
            foreach (int tab in new[] { StaffViewModel.SearchTab, StaffViewModel.DutiesTab, StaffViewModel.TrainingTab })
            {
                st.Tab = tab; Settle();
                Assert.False(tiles.IsVisible);
            }
            st.Tab = StaffViewModel.StaffTab; Settle();
            Assert.True(tiles.IsEffectivelyVisible);
            if (college)
            {
                // At 1280/130% the search table now starts in the first screen.
                st.Tab = StaffViewModel.SearchTab; Settle();
                var grid = window.GetVisualDescendants().OfType<DataGrid>().First(g => g.IsEffectivelyVisible);
                var top = grid.TranslatePoint(new Avalonia.Point(0, 0), window)!.Value.Y;
                Assert.True(top < window.Bounds.Height - 120, $"search table starts at {top} of {window.Bounds.Height}");
            }
            st.Tab = StaffViewModel.TrainingTab; Settle();
            var sub = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "TrainingTabs");
            Assert.Equal(StaffViewModel.CalendarSub, sub.SelectedIndex);   // the calendar is still what Training opens on
            Assert.Equal(new[] { "Calendar", "Coaches", "Individual" }, sub.Items.OfType<TabItem>().Select(i => i.Header as string));
            // The Individual focus table moved off the Calendar.
            Assert.DoesNotContain(sub.GetVisualDescendants().OfType<TextBlock>(), x => x.IsEffectivelyVisible && x.Text == "Individual focus");

            st.TrainingSub = StaffViewModel.CoachesSub; Settle();
            var view = window.GetVisualDescendants().OfType<StackPanel>().Single(x => x.Name == "CoachesView");
            Assert.True(view.IsEffectivelyVisible);
            Assert.Empty(Run311StaffF3Tests.Sentences(sub));
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));

            Assert.Equal(6, st.UnitCards.Count);
            var cards = view.GetVisualDescendants().OfType<Border>().Where(b => b.DataContext is UnitCard && b.Classes.Contains("panel")).ToList();
            Assert.Equal(6, cards.Count);
            foreach (var c in st.UnitCards)
            {
                Assert.InRange(c.StarsOn.Length + c.StarsHalf.Length + c.StarsOff.Length, 5, 5);
                Assert.NotEmpty(c.Coaches);
                Assert.Contains(c.Workload, new[] { "Light", "Average", "Heavy", "None" });
                Assert.False(string.IsNullOrEmpty(c.StarsTip)); Assert.False(string.IsNullOrEmpty(c.WorkloadTip)); Assert.False(string.IsNullOrEmpty(c.Tip));
            }
            // The empty physio post: the recovery card says "No coach" in red and points to Staff search.
            var rec = st.UnitCards.Single(c => c.Name == "Recovery");
            Assert.True(rec.NoCoach);
            Assert.Contains("Staff search", rec.LedByTip);
            Assert.Contains(st.UnitCards, c => c.LedBy.StartsWith("Led by You (head coach)"));
            // The strip: you first, one chip per working coach.
            Assert.Equal("You", st.Workloads[0].Name);
            Assert.Equal(s.HumanTeam.Staff.Count(x => x.Role is StaffRole.AssistantCoach or StaffRole.DevelopmentCoach or StaffRole.StrengthCoach or StaffRole.Physio) + 1, st.Workloads.Count);

            // A change to the week moves the workloads: a week of conditioning makes the strength coach's heavy.
            if (s.HumanTeam.Staff.Any(x => x.Role == StaffRole.StrengthCoach) && st.TrainingManual)
            {
                var cond = st.SessionChoices.Single(c => c.Session == PracticeSession.Conditioning);
                st.PickSessionCommand.Execute(cond);
                foreach (var cell in st.WeekCells.Where(c => c.Paintable).Take(6)) st.PaintCommand.Execute(cell);
                Settle();
                Assert.Equal("Heavy", st.UnitCards.Single(c => c.Name == "Conditioning").Workload);
                Assert.Empty(Run311StaffF3Tests.Sentences(sub));
            }

            // FM's footer: Staff search › and Calendar ›.
            st.OpenCalendarCommand.Execute(null); Settle();
            Assert.Equal(StaffViewModel.CalendarSub, sub.SelectedIndex);
            st.OpenCoachesCommand.Execute(null); Settle();
            Assert.Equal(StaffViewModel.CoachesSub, sub.SelectedIndex);

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                window.CaptureRenderedFrame(); Settle();
                using var f = window.CaptureRenderedFrame();
                f?.Save(Path.Combine(dir, $"run312-coaches-{(college ? "college" : "pro")}-{width}{(scale > 1 ? "-130" : "")}.png"));
            }
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
