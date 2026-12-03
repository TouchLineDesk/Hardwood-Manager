using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 287 (Danny's Dec 1 note `-staff-training`, slice S2): the weekly practice calendar. A week of 21 slots whose load is the
/// training intensity the game already reads, and whose lean toward one area tilts the players left on Balanced (#1370: no new
/// engine effect). Older saves have no week and show the ready week for their intensity, unchanged.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run287PracticeWeekTests
{
    [Fact]
    public void The_ready_week_for_an_intensity_carries_that_load_and_leans_nowhere()
    {
        for (int i = 0; i <= 100; i += 5)
        {
            var week = PracticeWeek.Template(i);
            Assert.Equal(PracticeWeek.Slots, week.Length);
            Assert.InRange(PracticeWeek.IntensityOf(week), i - 2, i + 2);
            Assert.Null(PracticeWeek.Tilt(week));                         // a ready week is balanced
            Assert.Equal(week, PracticeWeek.Decode(PracticeWeek.Encode(week)));
        }
        Assert.All(PracticeWeek.Template(0), s => Assert.Equal(PracticeSession.Off, s));
        Assert.Equal(PracticeSession.Off, PracticeWeek.Template(50)[6 * 3]);  // Sunday morning off at a normal week
        Assert.Null(PracticeWeek.Decode("short"));
        Assert.Null(PracticeWeek.Decode(new string('?', PracticeWeek.Slots)));
        // Every session has a code of its own.
        Assert.Equal(PracticeWeek.All.Length, PracticeWeek.All.Select(x => x.Code).Distinct().Count());
        Assert.Equal(Enum.GetValues<PracticeSession>(), PracticeWeek.All.Select(x => x.Session));
    }

    [Fact]
    public void A_week_you_set_becomes_the_intensity_and_its_lean_tilts_only_the_balanced_players()
    {
        var plan = new TrainingPlan { Intensity = 50 };
        Assert.Null(plan.Week);
        Assert.Null(plan.FocusFor(1));                     // no week set: Balanced, exactly as before
        Assert.Equal(PracticeWeek.Template(50), plan.Sessions());

        // Fill the mornings and afternoons with shooting: the week is yours, its load the intensity, and it leans to shooting.
        for (int d = 0; d < 6; d++) { plan.Set(d * 3, PracticeSession.Shooting); plan.Set(d * 3 + 1, PracticeSession.Shooting); }
        Assert.NotNull(plan.Week);
        Assert.Equal(PracticeWeek.IntensityOf(plan.Sessions()), plan.Intensity);
        Assert.Equal(AttrGroup.Shooting, PracticeWeek.Tilt(plan.Sessions()));
        Assert.Equal(AttrGroup.Shooting, plan.FocusFor(1));
        plan.Focus[2] = AttrGroup.Defense;
        Assert.Equal(AttrGroup.Defense, plan.FocusFor(2)); // a focus you set still wins

        // A heavier week reads harder; the slider puts the ready week back.
        int before = plan.Intensity;
        plan.Set(20, PracticeSession.Scrimmage);
        Assert.Equal(PracticeWeek.IntensityOf(plan.Sessions()), plan.Intensity);
        Assert.True(plan.Intensity >= before);
        plan.SetIntensity(30);
        Assert.Null(plan.Week);
        Assert.Equal(30, plan.Intensity);
        Assert.Null(plan.FocusFor(1));
    }

    [Fact]
    public void An_older_save_has_no_week_keeps_its_intensity_and_a_week_survives_a_save()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run287-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "career.hwsave");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SaveFixtures", "real-v13.hwsave"), path);
        try
        {
            int saved;
            using (var conn = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT intensity FROM training ORDER BY team_id LIMIT 1";
                saved = Convert.ToInt32(cmd.ExecuteScalar());
            }
            var s = GameSession.Load(path);
            var team = s.League.Teams.OrderBy(t => t.Id).First();
            Assert.Equal(saved, team.Training.Intensity);   // unchanged: results don't move for anyone who never opens the calendar
            Assert.Null(team.Training.Week);
            Assert.All(s.League.Teams, t => Assert.Null(t.Training.Week));

            var mine = s.HumanTeam.Training;
            mine.Set(0, PracticeSession.Conditioning);
            mine.Set(1, PracticeSession.Conditioning);
            var week = mine.Week; int intensity = mine.Intensity;
            s.SaveNow();
            var again = GameSession.Load(path);
            Assert.Equal(week, again.HumanTeam.Training.Week);
            Assert.Equal(intensity, again.HumanTeam.Training.Intensity);
            Assert.Equal(mine.Sessions(), again.HumanTeam.Training.Sessions());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void The_training_tab_shows_the_week_with_the_games_drawn_over_it_and_a_click_paints_a_slot()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run287-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            // Play on to a week with a road game in it, so games, travel and recovery all show.
            for (int i = 0; i < 60; i++)
            {
                var monday = s.Today.AddDays(-(((int)s.Today.DayOfWeek + 6) % 7));
                var week = s.MyGames().Where(g => g.Date >= monday && g.Date <= monday.AddDays(6)).ToList();
                if (week.Count(g => !g.Home && !g.Neutral && g.Date > monday) >= 1 && week.Count >= 2) break;
                s.AdvanceDay();
            }
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.TrainingTab; Settle();
            var grid = window.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "WeekGrid");
            Assert.True(grid.IsEffectivelyVisible);

            Assert.Equal(21, st.WeekCells.Count);
            Assert.Equal(7, st.WeekDays.Count);
            // Row by row: mornings, then afternoons, then evenings.
            Assert.Equal(Enumerable.Range(0, 21).Select(i => (i / 7, i % 7)), st.WeekCells.Select(c => (c.Part, c.Day)));
            Assert.Contains(st.WeekCells, c => c.IsSchedule && (c.Text.StartsWith("vs ") || c.Text.StartsWith("@ ")));
            Assert.Contains(st.WeekCells, c => c.Text == "Travel");
            Assert.All(st.WeekCells.Where(c => c.IsSchedule), c => Assert.False(c.Paintable));
            Assert.False(st.WeekIsYours);
            Assert.Contains("ready week", st.WeekSummary);
            Assert.Contains($"intensity {s.HumanTeam.Training.Intensity}", st.WeekSummary);

            // Pick Conditioning and paint an open slot: the week is yours, the slider follows its load, the cards' lines follow.
            var dev = st.Ours.Single(r => r.Staff.Role == StaffRole.DevelopmentCoach);
            st.PickSessionCommand.Execute(st.SessionChoices.Single(c => c.Session == PracticeSession.Conditioning)); Settle();
            Assert.Single(st.SessionChoices, c => c.Picked);
            Assert.StartsWith("Picked: Conditioning", st.BrushLine);   // the bug finder: a palette press shows something
            var open = st.WeekCells.First(c => c.Paintable && s.HumanTeam.Training.Sessions()[c.Slot] != PracticeSession.Conditioning);
            st.PaintCommand.Execute(open); Settle();
            var plan = s.HumanTeam.Training;
            Assert.NotNull(plan.Week);
            Assert.Equal(PracticeSession.Conditioning, plan.Sessions()[open.Slot]);
            Assert.Equal(PracticeWeek.IntensityOf(plan.Sessions()), plan.Intensity);
            Assert.Equal(plan.Intensity, (int)st.Intensity);
            Assert.True(st.WeekIsYours);
            Assert.Contains("your week", st.WeekSummary);
            Assert.Equal("Fitness", st.WeekCells.Single(c => c.Slot == open.Slot).Text);   // Conditioning, short for the cell
            Assert.Contains($"training quality {StaffEffects.TrainingQuality(s.HumanTeam):0.0} with him", dev.Impact);

            // A schedule slot isn't painted.
            if (st.WeekCells.FirstOrDefault(c => c.IsSchedule) is { } game)
            {
                var keep = plan.Week;
                st.PaintCommand.Execute(game); Settle();
                Assert.Equal(keep, plan.Week);
            }

            // The week survives leaving the page; "Use the ready week" puts it back.
            vm.Navigate("Inbox"); Settle(); vm.Navigate("Staff & Training"); Settle();
            st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            Assert.True(st.WeekIsYours);
            st.ResetWeekCommand.Execute(null); Settle();
            Assert.Null(plan.Week);
            Assert.False(st.WeekIsYours);

            // The slider does the same: moving it goes back to the ready week for the new intensity.
            st.PaintCommand.Execute(st.WeekCells.First(c => c.Paintable)); Settle();
            Assert.NotNull(plan.Week);
            st.Intensity = 80; Settle();
            Assert.Null(plan.Week);
            Assert.Equal(80, plan.Intensity);
            Assert.InRange(PracticeWeek.IntensityOf(plan.Sessions()), 78, 82);

            // Handing training to the development coach locks the calendar.
            st.DelegateTraining = true; Settle();
            // Review (run 313): the editing controls lock; the "?" and the pills' tooltips still read.
            foreach (var name in new[] { "SessionPalette", "WeekGrid", "IntensitySlider" })
                Assert.False(window.GetVisualDescendants().OfType<Control>().Single(b => b.Name == name).IsEffectivelyEnabled, name);
            Assert.True(window.GetVisualDescendants().OfType<Control>().Single(b => b.Name == "WeekHelp").IsEffectivelyEnabled);
            Assert.True(window.GetVisualDescendants().OfType<Control>().Single(b => b.Name == "WeekPills").IsEffectivelyEnabled);
            st.DelegateTraining = false; Settle();

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                st.PaintCommand.Execute(st.WeekCells.First(c => c.Paintable)); Settle();
                foreach (var (w, h, tag) in new[] { (1480, 900, "1480"), (1280, 800, "1280") })
                {
                    window.Width = w; window.Height = h;
                    st.Tab = StaffViewModel.TrainingTab; Settle(); window.CaptureRenderedFrame(); Settle();
                    using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, $"run287-practice-week-{tag}.png"));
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
}
