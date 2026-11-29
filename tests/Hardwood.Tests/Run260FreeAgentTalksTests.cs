using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 260 (bug hunt H253, quality block): Transactions → Free agents at 1280 px and 130%. The talks panel took
/// 330 of about 700 px, so the table lost every column after OVR. Now, when narrow, the panel steps aside until a player
/// is picked, then comes back 280 px wide without the player card (Years under the wage), and the least-needed rating
/// columns step aside so the name, OVR and Status always show. At 1480 px nothing changes.</summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run260FreeAgentTalksTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H253_the_free_agents_talks_panel_fits_at_1280_and_130()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run260-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            // A real NBA season has no free agents in season: cut six men loose from other clubs, and make room on yours.
            foreach (var p in s.League.Teams.Where(t => t != s.HumanTeam).Take(6).Select(t => t.Roster.OrderByDescending(x => x.Name.Length).First()).ToList())
            {
                s.League.Teams.First(t => t.Roster.Contains(p)).Roster.Remove(p);
                p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
            }
            var cut = s.HumanTeam.Roster.OrderBy(x => x.CurrentAbility).First();
            s.HumanTeam.Roster.Remove(cut); cut.TeamId = null; cut.Contract = null; s.League.FreeAgents.Add(cut);
            vm.AfterTick();
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            void Snap(string name) { if (dir != null) { Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }
            vm.Navigate("Transactions"); Settle();
            var tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            var view = window.GetVisualDescendants().OfType<TransactionsView>().Single(v => v.IsEffectivelyVisible);
            T Named<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            view.GetVisualDescendants().OfType<TabControl>().First().SelectedIndex = 3;   // Free agents
            Settle();
            var panel = Named<ScrollViewer>("FaTalkPanel");
            var layout = Named<Grid>("FaLayout");

            // 1480 px at 100%: as before, the panel beside the cards at 330 px, with the player card.
            Assert.False(view.TalksCompact);
            Assert.True(panel.IsVisible);
            Assert.Equal(TransactionsView.TalksWideWidth, layout.ColumnDefinitions[1].Width.Value);
            Assert.NotEmpty(tx.FreeAgentCards);
            tx.PickFreeAgentCard(tx.FreeAgentCards[0]); Settle();
            Assert.True(tx.Talk.ShowCard);
            Snap("run260-fa-1480.png");

            // 1280 px at 130%, the table, as the page opens (it picks the best free agent itself): the panel waits for your
            // pick, and the name, OVR, CA, PA, Sho and Status show (review, PR #329: the page's own pick doesn't count).
            window.Width = 1280; window.Height = 800; window.ApplyScale(1.3);
            vm.Navigate("Home"); Settle();
            vm.Navigate("Transactions"); Settle();
            tx = Assert.IsType<TransactionsViewModel>(vm.CurrentPage);
            view = window.GetVisualDescendants().OfType<TransactionsView>().Single(v => v.IsEffectivelyVisible);
            view.GetVisualDescendants().OfType<TabControl>().First().SelectedIndex = 3; Settle();
            panel = Named<ScrollViewer>("FaTalkPanel"); layout = Named<Grid>("FaLayout");
            tx.FaView = "Full table"; Settle();
            Assert.True(view.TalksCompact);
            Assert.False(tx.FaUserPicked);
            Assert.False(panel.IsVisible);
            Assert.Equal(0, layout.ColumnDefinitions[1].Width.Value);
            var grid = Named<DataGrid>("FreeAgentGrid");
            var picker = view.GetVisualDescendants().OfType<ColumnPicker>().Single(p => p.Key == "freeagents");
            double Used() => grid.Columns.Where(c => c.IsVisible).Sum(ColumnPicker.WidthOf);
            Assert.True(Used() <= grid.Bounds.Width + 0.5, $"{Used()} > {grid.Bounds.Width}");
            foreach (var key in new[] { "Player", "Pos", "Age", "OVR", "CA", "PA", "Sho", "Status" })
                Assert.True(grid.Columns.Single(c => c.Header as string == key).IsVisible, key);
            int asideUnpicked = picker.FitHidden.Count;
            Snap("run260-fa-table-1280-130.png");

            // You pick a player: the panel comes back narrow, without the card, Years under the wage, and Make offer on screen.
            tx.SelectedFreeAgent = tx.FreeAgents[1]; Settle();
            Assert.True(tx.FaUserPicked);
            Assert.Equal(tx.FreeAgents[1].Player, tx.Talk.Player);
            Assert.True(panel.IsVisible);
            Assert.Equal(TransactionsView.TalksNarrowWidth, layout.ColumnDefinitions[1].Width.Value);
            Assert.True(tx.Talk.Compact);
            Assert.False(tx.Talk.ShowCard);
            Assert.True(tx.Talk.CanTalk, tx.Talk.AskText);
            var terms = panel.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "CompactTerms");
            Assert.True(terms.IsEffectivelyVisible);
            var offer = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Make offer");
            var at = Avalonia.VisualExtensions.TranslatePoint(offer, new Avalonia.Point(0, 0), panel);
            Assert.NotNull(at);
            Assert.True(at!.Value.Y + offer.Bounds.Height <= panel.Bounds.Height, "Make offer is below the fold");
            Assert.True(at.Value.X + offer.Bounds.Width <= panel.Bounds.Width);
            foreach (var key in new[] { "Player", "OVR", "Status" })
                Assert.True(grid.Columns.Single(c => c.Header as string == key).IsVisible, key);
            Assert.True(Used() <= grid.Bounds.Width + 0.5, $"{Used()} > {grid.Bounds.Width}");
            Assert.True(picker.FitHidden.Count >= asideUnpicked);
            Assert.Equal(new[] { "Phy", "Def", "Ply", "Sho", "PA", "Age", "Pos", "CA" }.Take(picker.FitHidden.Count), picker.FitHidden);
            Assert.Equal(ColumnPicker.AllName, picker.Current);   // the saved view is untouched
            Snap("run260-fa-table-picked-1280-130.png");

            // The cards, picked.
            tx.FaView = "Cards"; Settle();
            if (tx.Talk.Player == null) { tx.PickFreeAgentCard(tx.FreeAgentCards[0]); Settle(); }
            Assert.True(panel.IsVisible);
            Snap("run260-fa-cards-picked-1280-130.png");

            // The Transfer market shows the same talks: never compact there (review, PR #329).
            view.GetVisualDescendants().OfType<TabControl>().First().SelectedIndex = 0; Settle();
            Assert.False(tx.Talk.Compact);
            view.GetVisualDescendants().OfType<TabControl>().First().SelectedIndex = 3; Settle();
            Assert.True(tx.Talk.Compact);

            // Back to 1480 px at 100%: the wide panel and the card come back.
            window.Width = 1480; window.Height = 900; window.ApplyScale(1.0); Settle();
            Assert.False(view.TalksCompact);
            Assert.False(tx.Talk.Compact);
            Assert.True(tx.Talk.ShowCard);
            Assert.Equal(TransactionsView.TalksWideWidth, layout.ColumnDefinitions[1].Width.Value);
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
