using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// Run 310 (Danny's `danny-staff-keep-going-dec3`, Staff F2; FM's Staff Search, `claude/fm-reference-dec2.md` §3): Staff search
/// is one table with a coloured cell per rating (the role's key rating outlined), sortable by any column, under a strip
/// (posts filled, staff payroll, people found, shortlist). A star in each row puts the man on a shortlist saved with the
/// career; "★ Shortlist" shows only them. No sentence on the tab at first sight.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run310StaffSearchTests
{
    [Fact]
    public void The_shortlist_is_saved_with_the_career_and_a_hire_takes_him_off_it()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run310-{Guid.NewGuid():N}.hwsave");
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            Assert.Empty(s.League.StaffShortlist);
            var two = s.League.FreeStaff.OrderByDescending(x => x.KeyAttribute).Take(2).ToList();
            Assert.True(s.ToggleShortlist(two[0]));
            Assert.True(s.ToggleShortlist(two[1]));
            Assert.False(s.ToggleShortlist(two[1]));   // a second press takes him off
            Assert.True(s.ToggleShortlist(two[1]));
            Assert.True(s.IsShortlisted(two[0]));

            var loaded = GameSession.Load(path);
            Assert.Equal(new[] { two[0].Id, two[1].Id }, loaded.League.StaffShortlist);
            Assert.True(loaded.IsShortlisted(loaded.League.FreeStaff.First(x => x.Id == two[0].Id)));

            // Hiring a starred man takes him off the shortlist (he's yours now). Review: pick one who's known to say yes.
            var target = loaded.League.FreeStaff.First(x => loaded.Interview(x).Willing);
            if (!loaded.IsShortlisted(target)) loaded.ToggleShortlist(target);
            Assert.Contains("has joined", loaded.HireOnTerms(target));
            Assert.False(loaded.IsShortlisted(target));
            Assert.Contains(target, loaded.HumanTeam.Staff);
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Staff_search_is_one_coloured_table_with_a_strip_and_a_shortlist() => Check(college: false, 1480, 900, 1.0);

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void A_college_staff_search_reads_the_same_at_1280_and_130_percent() => Check(college: true, 1280, 800, 1.3);

    private static void Check(bool college, double width, double height, double scale)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run310ui-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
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
            var window = new MainWindow { DataContext = vm, Width = width, Height = height };
            window.Show();
            window.ApplyScale(scale); window.Width = width; window.Height = height;
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            st.Tab = StaffViewModel.SearchTab; Settle();
            T Named<T>(string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            var grid = Named<DataGrid>("StaffMarketGrid");

            // The strip: four short pairs, "Found" equal to the table's rows and "Best" its first row.
            Assert.Equal(new[] { "Found", "Best", "Typical ask", "Shortlist" }, st.SearchChips.Select(c => c.Label));
            Assert.Equal($"{st.Market[0].Key} · {st.Market[0].Staff.LastName}", st.SearchChips.Single(c => c.Label == "Best").Value);
            Assert.Equal(st.Market.Count.ToString("N0"), st.SearchChips.Single(c => c.Label == "Found").Value);
            Assert.True(st.Market.Count > 0);
            Assert.True(grid.IsEffectivelyVisible);
            // Every visible column fits the table (no "Asks" behind a sideways scroll); at 1280/130% Age and Style step aside.
            Assert.Equal(grid.Bounds.Width < StaffView.NarrowTable, !grid.Columns.Single(c => c.Header as string == "Style").IsVisible);
            double used = grid.Columns.Where(c => c.IsVisible).Sum(c => c.ActualWidth);
            if (grid.Bounds.Width >= 780) Assert.True(used <= grid.Bounds.Width + 1, $"{used} > {grid.Bounds.Width}");
            // Narrower still (1280/130% with the assistant open, ~450 px), the table scrolls sideways with ★, role and name frozen.
            else Assert.Equal(3, grid.FrozenColumnCount);

            // One coloured cell per rating, the role's key one outlined, sortable by every rating column.
            var headers = grid.Columns.Select(c => c.Header as string).ToList();
            Assert.Equal(new[] { "★", "Role", "Name", "Age", "Coa", "Dev", "Fit", "Med", "Sco", "Style", "vs yours", "Asks" }, headers);
            Assert.All(grid.Columns, c => Assert.True(c.CanUserSort));
            Assert.Equal(new[] { "Coaching", "Development", "Fitness", "Medical", "Scouting" }, grid.Columns.Skip(4).Take(5).Select(c => c.SortMemberPath));
            foreach (var r in st.Market.Take(20))
            {
                var cells = new[] { r.CoaCell, r.DevCell, r.FitCell, r.MedCell, r.ScoCell };
                Assert.Single(cells, c => c.IsKey);
                Assert.Equal(r.Key, cells.Single(c => c.IsKey).Value);
                Assert.All(cells, c => Assert.Same(StaffCards.BandBrush(c.Value), c.Brush));
            }

            // No sentence on the tab at first sight: every explanation is a tooltip.
            // Run 311: a TabItem doesn't hold its page (the TabControl's content host does), so the check reads the tab control.
            var tab = window.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "StaffTabs");
            Assert.Empty(Run311StaffF3Tests.Sentences(tab));
            var visible = tab.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!).ToList();
            Assert.DoesNotContain(visible, t => t.Contains(". ") || t.TrimEnd().EndsWith('.'));
            // Nothing on the tab is cut.
            foreach (var t in tab.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text) && t.TextTrimming != Avalonia.Media.TextTrimming.None))
                Assert.True(t.DesiredSize.Width <= t.Bounds.Width + 1 || t.TextLayout.TextLines.All(l => !l.HasCollapsed), $"cut: {t.Text}");

            // Picking a row says who, in one short line.
            st.PickMarket(st.Market[1]); Settle();
            Assert.Equal($"{st.Market[1].Name} · {st.Market[1].Role} › Interview", st.Interview);
            Assert.DoesNotContain(". ", st.Interview);
            // Review: an interview answer survives a rebuild that keeps the same man picked (a shortlist toggle elsewhere).
            st.InterviewCandidate(); var answer = st.Interview; var canHire = st.CanHire;
            var (picked, other) = (st.Market[1].Staff, st.Market[3].Staff);
            st.ToggleShortlist(st.Market[1]); st.ToggleShortlist(st.Market[3]);
            st.ShortlistOnly = true; Settle();
            st.ToggleShortlist(st.Market.First(r => r.Staff == other)); Settle();   // the shortlist view rebuilds
            Assert.Same(picked, st.SelectedMarket!.Staff);
            Assert.Equal((answer, canHire), (st.Interview, st.CanHire));
            st.ShortlistOnly = false; Settle();
            st.ToggleShortlist(st.Market.First(r => r.Staff == picked)); Settle();
            Assert.Equal((answer, canHire), (st.Interview, st.CanHire));
            Assert.Equal("★ Shortlist 0", st.ShortlistLabel);
            // A star press shortlists him (1 press); "★ Shortlist" then shows only him (1 more press).
            var first = st.Market[0];
            var star = grid.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("star") && b.DataContext == first);
            Assert.Equal("☆", star.Content);
            star.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Settle();
            Assert.True(first.Shortlisted);
            Assert.Equal("★", first.Star);
            Assert.True(s.IsShortlisted(first.Staff));
            Assert.Equal("★ Shortlist 1", st.ShortlistLabel);
            Assert.Equal("1", st.SearchChips.Single(c => c.Label == "Shortlist").Value);
            Named<ToggleButton>("ShortlistToggle").IsChecked = true; Settle();
            Assert.True(st.ShortlistOnly);
            Assert.Equal(first.Staff, Assert.Single(st.Market).Staff);
            Assert.Equal("1", st.SearchChips.Single(c => c.Label == "Found").Value);
            // Unstarring him while the shortlist is shown empties it, with one short line.
            st.ToggleShortlist(st.Market[0]); Settle();
            Assert.Empty(st.Market);
            Assert.StartsWith("Shortlist empty", st.EmptyNote);
            Assert.True(Named<TextBlock>("SearchEmpty").IsEffectivelyVisible);
            Assert.False(grid.IsEffectivelyVisible);
            // Review: a starred man who has left the market doesn't count: the shortlist reads empty, not "try All roles".
            st.ShortlistOnly = false; st.SetRole("All roles"); Settle();
            var gone = st.Market[0].Staff; st.ToggleShortlist(st.Market[0]);
            s.League.FreeStaff.Remove(gone);
            st.ShortlistOnly = true; Settle();
            Assert.Equal("★ Shortlist 0", st.ShortlistLabel);
            Assert.StartsWith("Shortlist empty", st.EmptyNote);
            s.League.FreeStaff.Add(gone); s.League.StaffShortlist.Remove(gone.Id);
            // A role chip shows that role's market, never an empty shortlist view (the bug finder's chips "changed nothing").
            st.ShortlistOnly = true; st.SetRole(st.RoleFilters[1]); Settle();
            Assert.False(st.ShortlistOnly);
            Assert.NotEmpty(st.Market);
            // "Find one ›" from a vacancy shows the whole market for that role again.
            st.FindFor(StaffRole.Physio); Settle();
            Assert.False(st.ShortlistOnly);
            Assert.All(st.Market, r => Assert.Equal(StaffRole.Physio, r.Staff.Role));

            if (Environment.GetEnvironmentVariable("HW_SCREENSHOT_DIR") is { Length: > 0 } dir)
            {
                st.SetRole("All roles"); st.ToggleShortlist(st.Market[1]); st.PickMarket(st.Market[2]); Settle();
                window.CaptureRenderedFrame(); Settle();
                using var f = window.CaptureRenderedFrame();
                f?.Save(Path.Combine(dir, $"run310-staff-search-{(college ? "college" : "pro")}-{width}{(scale > 1 ? "-130" : "")}.png"));
            }
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
