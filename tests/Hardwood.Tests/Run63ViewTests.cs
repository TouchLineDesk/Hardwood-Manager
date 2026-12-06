using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 63: custom views on the big tables (Danny, #465; Phase 3, #653). A View button above Roster, the
/// transfer market, free agents, League Leaders and a team page's roster: ready-made views, a tick box per column,
/// "My view" remembered per table in settings.json.</summary>
[Collection(SharedUiState.Name)]   // run 65: it swaps AppSettings, app-wide state (raced PortraitServiceTests in CI)
public class Run63ViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Tables_offer_views_and_remember_my_view()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var path = Path.Combine(Path.GetTempPath(), $"hw-run63-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        try
        {
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, path);
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 6; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); } }
            ColumnPicker Picker() => window.GetVisualDescendantsOf<ColumnPicker>().Single(p => p.IsEffectivelyVisible);
            List<string> Shown(ColumnPicker p) => p.Target!.Columns.Where(c => c.IsVisible).Select(ColumnPicker.HeaderOf).ToList();

            // Run 344: the Squad page's Players table has its own views and column picker (Run344SquadTests).

            // League Leaders: the rank and Player always show.
            vm.Navigate("League Leaders"); ((LeadersViewModel)vm.CurrentPage!).View = "Full table"; Settle();   // cards first since run 64
            var leaders = Picker();
            leaders.Choose("Scoring"); Settle();
            var shown = Shown(leaders);
            Assert.Equal("#", shown[0]);
            Assert.Contains("Player", shown);
            Assert.DoesNotContain("RPG", shown);
            leaders.SetShown("PPG", false); Settle();
            Assert.Contains("Player", Shown(leaders));

            // The transfer market and free agents have their own views, kept apart from Roster's.
            vm.Navigate("Transactions"); ((TransactionsViewModel)vm.CurrentPage!).MarketView = "Full table"; Settle();   // cards first since run 65
            var market = Picker();
            Assert.Equal("market", market.Key);
            Assert.Equal(ColumnPicker.AllName, market.Current);
            market.Choose("The deal"); Settle();
            Assert.Contains("Likely fee", Shown(market));
            Assert.DoesNotContain("Club", Shown(market));
            Assert.Contains("", Shown(market));   // the unnamed status mark always shows
            var tx = (TransactionsViewModel)vm.CurrentPage!;
            tx.Tab = 3; Settle();
            var fa = window.GetVisualDescendantsOf<ColumnPicker>().Single(p => p.Key == "freeagents");
            fa.Choose("Quick look"); Settle();
            Assert.Equal(new[] { "Player", "Pos", "Age", "OVR", "Status" }, Shown(fa));

            // A team page's roster.
            vm.ShowTeam(s.League.Teams.First(t => t != s.HumanTeam)); Settle();
            ((TeamViewModel)vm.CurrentPage!).SelectedTab = 1; ((TeamViewModel)vm.CurrentPage!).RosterView = "Full table"; Settle();   // the Overview first since run 328   // cards first since run 70
            var team = window.GetVisualDescendantsOf<ColumnPicker>().Single(p => p.Key == "team-roster");
            team.Choose("Stats"); Settle();
            Assert.Equal(new[] { "Player", "Pos", "G", "PPG", "RPG", "APG", "" }, Shown(team));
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
    public void A_repeated_offer_says_so()
    {
        Assert.Equal("He wants more.", TalkViewModel.NumberedReply(1, "He wants more.", ""));
        Assert.Equal("Offer 2, same answer: He wants more.", TalkViewModel.NumberedReply(2, "He wants more.", "He wants more."));
        Assert.Equal("Offer 3: Deal!", TalkViewModel.NumberedReply(3, "Deal!", "He wants more."));
    }

    [Fact]
    public void Old_settings_files_load_without_table_views()
    {
        var file = Path.Combine(Path.GetTempPath(), $"hw-settings-old-{Guid.NewGuid():N}.json");
        var oldPath = AppSettings.FilePath;
        try
        {
            File.WriteAllText(file, "{ \"UiScale\": 1.1, \"GuideOn\": true }");
            AppSettings.FilePath = file;
            var s = AppSettings.Load();
            Assert.Equal(1.1, s.UiScale);
            Assert.Empty(s.TableViews);
        }
        finally { AppSettings.FilePath = oldPath; File.Delete(file); }
    }
}
