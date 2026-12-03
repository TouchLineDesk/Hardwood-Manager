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
/// Run 311 (Danny's `danny-staff-keep-going-dec3`, Staff F3; `danny-less-text-fm-layout-dec2`): the Your staff cards and the
/// Board's job list (FM's Job Centre) carry numbers and short pills; every sentence is a tooltip. Before: 23 sentences on
/// Your staff at first sight (pro and college) and 4–5 on the job list; after: 0.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run311StaffF3Tests
{
    /// <summary>A sentence: two lower-case letters, then a full stop, "!" or "?" ("St. John's" is not one).</summary>
    internal static readonly System.Text.RegularExpressions.Regex Sentence = new(@"[a-z]{2}[.!?](\s|$)");

    internal static List<string> Sentences(Control root) => root.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text) && Sentence.IsMatch(t.Text!)).Select(t => t.Text!).ToList();

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Your_staff_cards_are_numbers_and_pills() => CheckStaff(college: false, 1480, 900, 1.0);

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_college_staff_reads_the_same_at_1280_and_130_percent() => CheckStaff(college: true, 1280, 800, 1.3);

    private static void CheckStaff(bool college, double width, double height, double scale)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run311-{Guid.NewGuid():N}.hwsave");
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
            // A vacancy, so the vacant card is on the page too.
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
            st.Tab = StaffViewModel.StaffTab; Settle();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "StaffTabs");

            // No sentence at first sight: the job, the formula sentence, a former player's past, a vacancy's cost, the
            // coach's ratings and how they grow are all tooltips.
            Assert.Empty(Sentences(tabs));
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));

            // Each card: one chip with the number with him and with the post empty, from the game's own formulas.
            var t = s.HumanTeam;
            Assert.NotEmpty(st.Ours);
            foreach (var r in st.Ours)
            {
                Assert.False(string.IsNullOrEmpty(r.ImpactChip));
                Assert.True(r.ImpactChip.Contains(" · empty ") || r.ImpactChip == "Growth: league standard", r.ImpactChip);
                    Assert.False(string.IsNullOrEmpty(r.Job));
                Assert.Contains(r.Impact, r.JobTip);
                var chip = tabs.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Text == r.ImpactChip && x.DataContext == r);
                Assert.True(chip.IsEffectivelyVisible);
            }
            if (st.Ours.FirstOrDefault(r => r.Staff.Role == StaffRole.StrengthCoach) is { } sc)
            {
                Assert.Equal($"Injury risk ×{StaffEffects.InjuryRiskFactor(t):0.00} · empty ×{StaffEffects.InjuryRiskFactor(t, sc.Staff):0.00}", sc.ImpactChip);
                // The chip follows the intensity slider, as the sentence does.
                st.Intensity = t.Training.Intensity >= 50 ? 10 : 90; Settle();
                Assert.Equal($"Injury risk ×{StaffEffects.InjuryRiskFactor(t):0.00} · empty ×{StaffEffects.InjuryRiskFactor(t, sc.Staff):0.00}", sc.ImpactChip);
                Assert.Contains($"×{StaffEffects.InjuryRiskFactor(t):0.00} with him", sc.JobTip);
            }
            // A vacancy's cost is the card's tooltip.
            foreach (var v in st.Vacant)
            {
                var card = tabs.GetVisualDescendants().OfType<Border>().First(b => b.DataContext == v && b.Classes.Contains("panel"));
                Assert.Equal(v.Text, ToolTip.GetTip(card));
            }
            Assert.NotEmpty(st.Vacant);
            // The coach's ratings say what they do in their tooltips; this season's count is one short line.
            Assert.All(st.CoachChips, c => { Assert.Equal("", c.Sub); Assert.NotEmpty(c.Tip); });
            Assert.StartsWith("This season: ", st.CoachLine);
            Assert.Equal(st.CoachNote, ToolTip.GetTip(tabs.GetVisualDescendants().OfType<TextBlock>().Single(x => x.Name == "CoachLine")));

            // Picking a man gives one short renewal line; his answer in full is its tooltip.
            var pick = st.Ours[0];
            st.SelectedOurs = pick; Settle();
            Assert.Equal(s.StaffRenewal(pick.Staff).Text, st.RenewalTip);
            Assert.StartsWith(pick.Name + " · ", st.Renewal);
            Assert.DoesNotMatch(Sentence, st.Renewal);
            Assert.Empty(Sentences(tabs));

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                window.CaptureRenderedFrame(); Settle();
                using var f = window.CaptureRenderedFrame();
                f?.Save(Path.Combine(dir, $"run311-your-staff-{(college ? "college" : "pro")}-{width}{(scale > 1 ? "-130" : "")}.png"));
            }
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_job_centre_is_a_count_line_pills_and_one_press_to_apply()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run311j-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            // Run 254's sacked coach: clubs wait before deciding, so the panel has a reason to hold you back.
            var s = GameSession.NewGame(31, 3, path);
            s.Coach.Reputation = 40;
            int guard = 0;
            while ((s.Phase != SessionPhase.RegularSeason || s.MyRecord.Games < 6) && guard++ < 200) s.AdvanceDay();
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            s.Fire();
            foreach (var t in s.League.Teams.Where(t => t != s.HumanTeam).OrderBy(t => s.JobPrestige(t)).Take(3)) s.CoachLeaves(t, "fired");
            vm.AfterTick(); Settle();
            vm.Navigate("Board"); Settle();
            var board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            board.Refresh(); Settle();

            var panel = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "JobCentre");
            Assert.True(panel.IsEffectivelyVisible);
            Assert.Empty(Sentences(panel));
            Assert.Equal(board.JobsNote, Assert.Single(board.JobsHelp));
            int open = board.Vacancies.Count;
            Assert.True(open >= 3);
            Assert.Equal($"{open} open · 0 applied · 0 offers", board.JobsSummary);
            var wait = Assert.Single(board.JobFlags, f => f.Text.StartsWith("Clubs wait"));
            Assert.Equal($"Clubs wait: {s.Job.ClubsWaitUntil:MMM d}", wait.Text);
            Assert.Equal(s.SackingNote(), wait.Tip);
            foreach (var r in board.Vacancies)
            {
                Assert.Contains(r.League, r.Detail);
                Assert.Contains(r.Record, r.Detail);
                Assert.Contains(r.Chance.ToLowerInvariant(), r.Detail);
                Assert.StartsWith("Open · ", r.State);
                Assert.Contains(r.Team.Owner.Name, r.BossTip);
            }

            // One press applies: the row's Apply button.
            var first = board.Vacancies[0];
            var apply = panel.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Apply" && b.DataContext == first);
            apply.Command!.Execute(null); Settle();
            board = Assert.IsType<BoardViewModel>(vm.CurrentPage);
            var row = board.Vacancies.Single(r => r.Team == first.Team);
            Assert.Equal($"Applied · {s.Job.ClubsWaitUntil:MMM d}", row.State);
            Assert.Equal($"Applied · decision by {s.Job.ClubsWaitUntil:MMM d}", row.Status);   // the full line is its tooltip
            Assert.Equal($"{open - 1} open · 1 applied · 0 offers", board.JobsSummary);

            // Review: an offer lapses on its date, so the pill carries the date the full line gives.
            var second = s.Job.Vacancies.First(v => v.Status == "open");
            second.Status = "offered"; second.DecideOn = s.Today.AddDays(5);
            board.Refresh(); Settle();
            var offered = board.Vacancies.Single(r => r.Team.Id == second.TeamId);
            Assert.True(offered.HasOffer);
            Assert.Equal($"Offer · {second.DecideOn:MMM d}", offered.State);
            Assert.EndsWith($"Answer by {second.DecideOn:MMM d}", offered.Status);
            Assert.Equal($"{open - 2} open · 1 applied · 1 offer", board.JobsSummary);

            foreach (var (width, height, scale) in new[] { (1480.0, 900.0, 1.0), (1280.0, 800.0, 1.0), (1280.0, 800.0, 1.3) })
            {
                window.ApplyScale(scale); window.Width = width; window.Height = height; Settle();
                panel = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "JobCentre");
                Assert.Empty(Sentences(panel));
                Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
                {
                    panel.BringIntoView(); Settle(); window.CaptureRenderedFrame(); Settle();
                    using var f = window.CaptureRenderedFrame();
                    f?.Save(Path.Combine(dir, $"run311-job-centre-{width}{(scale > 1 ? "-130" : "")}.png"));
                }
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
