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
        static string Versus(Staff him, Staff? yours) => new StaffRow { Staff = him, Yours = yours?.KeyAttribute }.Versus;
        Assert.Equal(("+4", "−4", "level", "new post"), (Versus(st, mine), Versus(mine, st), Versus(st, st), Versus(st, null)));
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
            Assert.All(st.Ours, r => { Assert.Equal(5, r.Bars.Count); Assert.True(r.Bars[0].IsKey); Assert.Equal(r.Key, r.Bars[0].Value); });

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

            // "Find one" on the vacant row opens Staff search on physios (run 368: a card per post), each one filling the vacancy.
            var line = st.Lines.Single(l => l.Role == "Physio");
            Assert.Equal("Find one", line.Button);
            line.Go!.Execute(null); Settle();
            Assert.Equal(StaffRole.Physio, st.SearchRole);
            Assert.Equal(StaffViewModel.SearchTab, st.Tab);
            Assert.True(st.RoleCards.Single(c => c.Title == "PHYSIO").On);
            Assert.All(st.Market, r => { Assert.Equal(StaffRole.Physio, r.Staff.Role); Assert.Equal("new post", r.Versus); });
            Assert.Equal(st.Market.OrderByDescending(r => r.Key).Select(r => r.Key), st.Market.Select(r => r.Key));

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
