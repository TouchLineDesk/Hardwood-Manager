using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 66 (review #13 rank 5, Danny's #464): Staff &amp; Training opens on staff cards (a role badge, the five
/// ratings as bars with the role's key one first, the deal as a chip), a vacant role as a card that finds you one, and
/// the staff market as cards with roles as chips and a "vs yours" chip. Both tables are one click away.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run66StaffCardTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Bars_put_the_key_rating_first_and_compare_with_your_man()
    {
        var st = new Staff { Id = 7, FirstName = "Ann", LastName = "Lee", Role = StaffRole.Physio, Medical = 16, Coaching = 5, Scouting = 9 };
        var bars = StaffCards.Bars(st);
        Assert.Equal(5, bars.Count);
        Assert.Equal(("Med", 16, true), (bars[0].Label, bars[0].Value, bars[0].IsKey));
        Assert.Single(bars, b => b.IsKey);
        Assert.Same(StandingRow.PlayoffBrush, bars[0].Brush);
        Assert.Contains("16 of 20", bars[0].Tip);
        Assert.Equal(new[] { "Med", "Coa", "Dev", "Fit", "Sco" }, bars.Select(b => b.Label));
        Assert.Same(StandingRow.RelegationBrush, StaffCards.BandBrush(7));
        Assert.Equal(0.5, RatingBar.Share(10, 20));
        Assert.Equal(1, RatingBar.Share(25, 20));
        Assert.Equal(0, RatingBar.Share(3, 0));

        var mine = new Staff { Id = 8, FirstName = "Bo", LastName = "Hart", Role = StaffRole.Physio, Medical = 12 };
        var up = StaffViewModel.CompareWith(mine, st);
        Assert.Equal("+4", up.Text); Assert.Contains("Bo Hart", up.Tip); Assert.Same(StandingRow.PlayoffBrush, up.Brush);
        Assert.Equal("-4", StaffViewModel.CompareWith(st, mine).Text);   // H360 (run 312): the number alone; the name is the tip
        Assert.Equal("Level", StaffViewModel.CompareWith(st, st).Text);
        Assert.Equal("Vacancy", StaffViewModel.CompareWith(null, st).Text);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Staff_opens_on_cards_and_the_tables_are_one_click_away()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run66-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            // Leave the physio's job open so the vacant card shows.
            var physio = s.HumanTeam.Staff.FirstOrDefault(x => x.Role == StaffRole.Physio);
            if (physio != null) s.FireStaff(physio);
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            vm.Navigate("Staff & Training"); Settle();
            var st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            T Named<T>(string name) where T : Control => window.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

            // Run 367: one table on the Overview; the vacant physio is its own row.
            Assert.Equal(StaffViewModel.OverviewTab, st.Tab);
            Assert.Equal(s.HumanTeam.Staff.Count, st.Ours.Count);
            Assert.Equal(6, st.Lines.Count);
            Assert.Equal("Physio", Assert.Single(st.Lines, l => l.Vacant).Role);
            Assert.All(st.Ours, r => { Assert.Equal(5, r.Bars.Count); Assert.True(r.Bars[0].IsKey); Assert.Equal(r.Key, r.Bars[0].Value); Assert.False(r.HasCompare); });

            // Pressing his name opens his panel with his renewal answer.
            Assert.False(Named<Border>("StaffPick").IsVisible);
            st.Lines.Single(l => l.Name == st.Ours[0].Name).Open!.Execute(null); Settle();
            Assert.Same(st.Ours[0], st.SelectedOurs);
            Assert.True(st.Ours[0].Picked);
            Assert.True(Named<Border>("StaffPick").IsEffectivelyVisible);
            Assert.False(string.IsNullOrEmpty(st.Renewal));
            st.PickOurs(st.Ours[1]);
            Assert.False(st.Ours[0].Picked); Assert.True(st.Ours[1].Picked);
            // Releasing him leaves nothing picked and no stale renewal line (code review).
            int before = st.Ours.Count;
            st.Fire(); Settle();
            st = Assert.IsType<StaffViewModel>(vm.CurrentPage);
            Assert.Equal(before - 1, st.Ours.Count);
            Assert.Null(st.SelectedOurs);
            Assert.DoesNotContain(st.Ours, r => r.Picked);
            Assert.False(st.CanExtend);

            // The market (run 310: one table, best key rating first); role chips with counts that add up.
            Assert.Equal(st.Market.OrderByDescending(r => r.Key).Select(r => r.Key), st.Market.Select(r => r.Key));
            Assert.Equal(st.RoleFilters, st.RoleChips.Select(c => c.Name));
            int all = int.Parse(st.RoleChips[0].Record.Replace(",", ""));
            Assert.Equal(all, st.RoleChips.Skip(1).Sum(c => int.Parse(c.Record.Replace(",", ""))));
            Assert.All(st.Market, r => Assert.True(r.HasCompare));

            // "Find one" on the vacant row shows physios, each one filling the vacancy.
            Assert.False(Named<Border>("StaffPick").IsVisible);
            var line = st.Lines.Single(l => l.Role == "Physio");
            Assert.Equal("Find one", line.Button);
            line.Go!.Execute(null); Settle();
            Assert.Equal("Physio", st.RoleFilter);
            Assert.Equal(StaffViewModel.SearchTab, st.Tab);
            Assert.True(st.RoleChips.Single(c => c.Name == "Physio").Selected);
            Assert.All(st.Market, r => Assert.Equal(StaffRole.Physio, r.Staff.Role));
            Assert.All(st.Market, r => Assert.Equal("Vacancy", r.Compare));

            // A role chip; a market row picks him for Interview.
            var chip = window.GetVisualDescendants().OfType<Button>().First(b => b.DataContext is FilterChip { Name: "Head scout" });
            chip.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Settle();
            Assert.Equal("Head scout", st.RoleFilter);
            st.SetRole("nonsense"); Assert.Equal("Head scout", st.RoleFilter);
            if (st.Market.Count > 0)
            {
                Named<DataGrid>("StaffMarketGrid").SelectedItem = st.Market[0]; Settle();
                Assert.Same(st.Market[0], st.SelectedMarket);
                Assert.True(st.Market[0].Picked);
                Assert.EndsWith("› Interview", st.Interview);
                var hint = st.Interview;
                st.InterviewCandidate();
                Assert.NotEqual(hint, st.Interview);
                Assert.False(string.IsNullOrEmpty(st.Interview));
                // A role that hides him drops the pick.
                st.SetRole("Physio"); Settle();
                Assert.Null(st.SelectedMarket);
                Assert.Equal("", st.Interview);
            }
            st.SetRole("All roles"); Settle();
            Assert.Equal("", st.EmptyNote);
            Assert.True(Named<DataGrid>("StaffMarketGrid").IsEffectivelyVisible);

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
