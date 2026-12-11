using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.Controls;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 261 (bug hunt H125/H126, seen 9×; the quality block's next dead end): the summer's Overseas (buyouts) tab, as hunt 39
/// saw it on the bug finder's `nba-contender` career (seed 2026, San Antonio, May 2027):
/// - the side panel said "Sign Jared Hubbard", a free agent from another tab, beside the overseas list;
/// - "Buy out selected" was greyed with no reason (nobody was picked as the tab opened);
/// - the Club and Contract columns were cut, and the buyout cost wasn't readable;
/// - G League and ABA clubs were listed as "abroad".
/// Now the best player is picked, the side panel is his buyout (contract, clause, what you and he pay, what he'd sign for),
/// the button says why it's greyed, the columns fit at 1280 px and 130%, and the US lower tiers are their own list.
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class OverseasBuyoutsTests
{
    private readonly ITestOutputHelper _out;
    public OverseasBuyoutsTests(ITestOutputHelper output) => _out = output;

    /// <summary>The finder's `nba-contender` career: seed 2026, San Antonio, played to its first summer's free agency.</summary>
    private static GameSession SpursFreeAgency(string? path)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
        int guard = 0;
        while (!(s.Phase == SessionPhase.Offseason && s.Offseason?.Phase == OffseasonPhase.FreeAgency) && guard++ < 3000)
        {
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason();
            else s.AdvanceDay();
        }
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason!.Phase);
        return s;
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H125_H126_the_buyouts_tab_picks_someone_says_why_and_fits_at_1280_and_130()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run261-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            var s = SpursFreeAgency(path);
            _out.WriteLine($"{s.HumanTeam.FullName} {s.Today:MMM d yyyy}: roster {s.HumanTeam.Roster.Count}, room {s.MyWageRoom}");
            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }   // the first frame can lag (run 158)
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            Assert.True(off.ShowBuyouts);
            off.Tab = OffseasonViewModel.BuyoutsTab; Settle();
            var view = window.GetVisualDescendants().OfType<OffseasonView>().Single(v => v.IsEffectivelyVisible);
            T Named<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

            // H126: the side panel is the picked player's buyout, not the contract talk from another tab.
            Assert.False(off.ShowTalkPanel);
            Assert.NotEmpty(off.Overseas);
            var first = Assert.IsType<OverseasRow>(off.SelectedOverseas);   // the best player is picked as the tab opens
            Assert.Equal(off.Overseas[0], first);
            _out.WriteLine($"{first.Name} ({first.Club}, {first.League}): {first.Salary}, buyout {first.Buyout}, you {first.YouPay}, he {first.HePays}; {first.CanSign}: {first.Terms}");

            // Run 365: each card's button is open exactly when the terms allow it, and a greyed one says why.
            Assert.All(off.BuyoutCards, r => Assert.Equal(r.Possible, r.CanPress));
            Assert.All(off.BuyoutCards.Where(r => !r.CanPress), r => Assert.Equal(r.Deal.Note, r.Blocked));
            Assert.Equal(off.Overseas.Any(r => r.Possible), off.BuyoutCards[0].Possible);   // the ones you can sign come first
            Assert.All(off.Overseas, r => Assert.False(string.IsNullOrEmpty(r.CanSign)));
            Assert.All(off.Overseas, r => Assert.Equal(r.Possible, r.CanSign == "Yes"));
            foreach (var g in off.Overseas.GroupBy(r => r.CanSign)) _out.WriteLine($"  {g.Key}: {g.Count()}");

            // Your own pick: a row further down (review, PR #331: the pick must survive the other list's fill).
            var mine = off.Overseas[Math.Min(4, off.Overseas.Count - 1)];
            off.SelectedOverseas = mine; Settle();

            // H126: "abroad" means abroad: no club of the US pyramid in the default list; the lower tiers are their own list.
            var pyramid = s.World.Competitions.Where(c => UsaPyramid.IsPyramid(c.Key)).SelectMany(c => c.Clubs).ToHashSet();
            Assert.All(off.Overseas, r => Assert.False(r.Home));
            Assert.All(off.Overseas, r => Assert.DoesNotContain(WorldMarket.ClubOf(s.World, r.Player)!, pyramid));
            Snap("run261-buyouts-1480.png");
            off.BuyoutWhere = OffseasonViewModel.HomeWhere; Settle();
            Assert.NotEmpty(off.Overseas);
            Assert.All(off.Overseas, r => Assert.True(r.Home));
            Assert.All(off.Overseas, r => Assert.Contains(WorldMarket.ClubOf(s.World, r.Player)!, pyramid));
            Assert.NotNull(off.SelectedOverseas);
            _out.WriteLine($"lower tiers: {off.Overseas.Count}, first {off.Overseas[0].Name} ({off.Overseas[0].League})");
            off.BuyoutWhere = OffseasonViewModel.AbroadWhere; Settle();
            Assert.Equal(mine.Player, off.SelectedOverseas!.Player);   // your pick survives the other list and the rebuild
            off.SelectedOverseas = off.Overseas.First(r => r.Player == first.Player); Settle();

            // At 1280 px and 130% nothing on the cards is cut.
            window.Width = 1280; window.Height = 800; window.ApplyScale(1.3); Settle();
            var cut = LayoutCheck.Scan(window);
            Assert.True(cut.Count == 0, string.Join("\n", cut));
            Snap("run261-buyouts-1280-130.png");

            // A buyout that goes through leaves the list and the next best is picked.
            if (off.Overseas.FirstOrDefault(r => r.Possible) is { } yes)
            {
                off.SelectedOverseas = yes; Settle();
                off.BuyOutRowCommand.Execute(yes); Settle();
                _out.WriteLine(off.Status);
                Assert.Contains(yes.Player, s.HumanTeam.Roster);
                Assert.DoesNotContain(off.Overseas, r => r.Player == yes.Player);
                Assert.NotNull(off.SelectedOverseas);
            }

            // Another tab: the talks panel comes back.
            off.Tab = 1; Settle();
            Assert.True(off.ShowTalkPanel);
            window.ApplyScale(1.0);
            window.Close();
        }
        finally
        {
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + "*")) File.Delete(f);
        }
    }
}
