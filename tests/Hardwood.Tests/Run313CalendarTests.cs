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
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 313 (Danny's `danny-staff-keep-going-dec3`, after Staff F4; `danny-less-text-fm-layout-dec2`): Training's Calendar and
/// Individual sub-tabs carry pills, short numbers and a "?" each; every sentence is a tooltip. The week's load, intensity,
/// whose week, happiness and lean are pills; the session card shows short values with the sentence as its tooltip.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run313CalendarTests(ITestOutputHelper output)
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_calendar_is_pills_and_numbers_pro_at_1480() => Check(college: false, 1480, 900, 1.0);

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_calendar_reads_the_same_in_college_at_1280_and_130_percent() => Check(college: true, 1280, 800, 1.3);

    /// <summary>The card's short words come from the same numbers as its sentences.</summary>
    [Fact]
    public void The_card_and_pills_say_what_the_sentences_say()
    {
        Assert.Equal("Shooting", new CardLine("Works on", "Shooting.", "Shooting").Shown);
        Assert.Equal("Long sentence.", new CardLine("Load", "Long sentence.").Shown);
    }

    private void Check(bool college, double width, double height, double scale)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run313-{Guid.NewGuid():N}.hwsave");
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
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show();
            window.ApplyScale(scale); window.Width = width; window.Height = height;
            vm.AttachSession(s);
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.TrainingTab; Settle();
            var sub = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "TrainingTabs");
            Assert.Equal(StaffViewModel.CalendarSub, sub.SelectedIndex);

            // First sight of the Calendar: no sentence, nothing cut.
            var found = Run311StaffF3Tests.Sentences(sub);
            output.WriteLine($"calendar sentences at first sight: {found.Count}");
            Assert.Empty(found);
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));

            // The pills: load, intensity, whose week, happiness (and the lean where the week has one); each with its sentence.
            var plan = s.HumanTeam.Training;
            Assert.Equal(new[] { "Load", "Intensity", "Whose", "Happiness" }, st.WeekPills.Take(4).Select(p => p.Name));
            Assert.Equal($"Load {PracticeWeek.Load(plan.Sessions()):0.#} / {PracticeWeek.FullLoad:0}", st.WeekPills[0].Text);
            Assert.StartsWith($"Intensity {plan.Intensity} · ", st.WeekPills[1].Text);
            Assert.Equal("Ready week", st.WeekPills[2].Text);
            Assert.Equal("Happiness 0", st.WeekPills[3].Text);   // the ready week costs none
            Assert.Equal(st.WeekMorale, st.WeekPills[3].Tip);
            Assert.Equal(st.WeekSummary, st.WeekPills[0].Tip);
            Assert.All(st.WeekPills, p => Assert.False(string.IsNullOrEmpty(p.Tip)));
            var pillRow = window.GetVisualDescendants().OfType<ItemsControl>().Single(x => x.Name == "WeekPills");
            Assert.True(pillRow.IsEffectivelyVisible);
            // The "?" holds the old paragraph.
            var help = window.GetVisualDescendants().OfType<HelpButton>().Single(x => x.Name == "WeekHelp");
            Assert.True(help.IsEffectivelyVisible);
            Assert.Equal(st.WeekHelpLines.Length + 1, help.Build().Children.Count);
            Assert.Contains(help.Lines!, l => l.StartsWith("Pick a session"));
            Assert.Equal($"{plan.Intensity} · {st.IntensityText.Split(':')[0]}", st.IntensityWord);
            Assert.Contains(st.IntensityHelp, st.IntensityTip);

            // The session card: short values, the sentence its tooltip.
            if (st.TrainingManual)
            {
                st.PickSessionCommand.Execute(st.SessionChoices.Single(c => c.Session == PracticeSession.Conditioning)); Settle();
                var card = st.CardLines.ToDictionary(l => l.Label);
                Assert.StartsWith("Conditioning", card["Works on"].Shown);
                Assert.Equal($"3 / 40 · +8 intensity", card["Load"].Shown);
                Assert.Matches(@"^(\+\d+\.\d% |Maxed)", card["Injury risk"].Shown + " ");
                Assert.All(st.CardLines, l => Assert.NotEqual(l.Text, l.Shown));
                Assert.StartsWith("Picked: Conditioning", st.BrushLine);
                Assert.Empty(Run311StaffF3Tests.Sentences(sub));

                // Paint a week of scrimmages: the week is yours, the happiness pill turns red with the cost, the lean pill stays honest.
                st.PickSessionCommand.Execute(st.SessionChoices.Single(c => c.Session == PracticeSession.Scrimmage)); Settle();
                foreach (var c in st.WeekCells.Where(c => c.Paintable).ToList()) st.PaintCommand.Execute(st.WeekCells.Single(x => x.Slot == c.Slot));
                Settle();
                var week = plan.Sessions();
                double cost = PracticeWeek.MoraleEffect(week);
                Assert.Equal("Your week", st.WeekPills[2].Text);
                Assert.True(cost <= -0.5);
                Assert.Equal($"Happiness −{-cost:0.#} · {PracticeWeek.HardDays(week)} hard", st.WeekPills[3].Text);
                Assert.Contains($"take {-cost:0.#} off", st.WeekPills[3].Tip);
                Assert.Empty(Run311StaffF3Tests.Sentences(sub));
                Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));
                if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir0)
                {
                    window.CaptureRenderedFrame(); Settle();
                    using var f0 = window.CaptureRenderedFrame();
                    f0?.Save(Path.Combine(dir0, $"run313-calendar-painted-{(college ? "college" : "pro")}-{width}{(scale > 1 ? "-130" : "")}.png"));
                }
                st.ResetWeekCommand.Execute(null); Settle();
                Assert.Equal("Ready week", st.WeekPills[2].Text);
            }

            // Individual: the focus explanation is a "?", the chips are short.
            st.TrainingSub = StaffViewModel.IndividualSub; Settle();
            var found2 = Run311StaffF3Tests.Sentences(sub);
            output.WriteLine($"individual sentences: {found2.Count}");
            Assert.Empty(found2);
            var focus = window.GetVisualDescendants().OfType<HelpButton>().Single(x => x.Name == "FocusHelp");
            Assert.True(focus.IsEffectivelyVisible);
            Assert.True(st.FocusHelpLines.Length >= 2);
            Assert.All(st.DevelopmentChips, c => Assert.False(string.IsNullOrEmpty(c.Tip)));
            Assert.True(LayoutCheck.Scan(window).Count == 0, string.Join("\n", LayoutCheck.Scan(window)));

            st.TrainingSub = StaffViewModel.CalendarSub; Settle();
            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                window.CaptureRenderedFrame(); Settle();
                using var f = window.CaptureRenderedFrame();
                f?.Save(Path.Combine(dir, $"run313-calendar-{(college ? "college" : "pro")}-{width}{(scale > 1 ? "-130" : "")}.png"));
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
