using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 262 (bug hunt H267, seen 2×; the quality block's next dead end): in the NBA's free agency the summer's Contracts up tab was
/// greyed with no reason, and a page that showed it anyway (the finder's tour: the Spurs, May 6 2027; the Aces, May 7 2027) was
/// blank beside "Sign Pau Munoz", a free agent's talks from the other tab. "Start new season" stayed the primary button with the
/// roster at 8/15, and only the inbox said why after the press.
/// Now Contracts up stays open and says the decisions are made, with a button to Free agents; the talks panel steps aside there;
/// the greyed Free agents tab of the re-signing step says why; and the page names the season-start hold.
/// </summary>
[Collection(SharedUiState.Name)]   // it swaps AppSettings, app-wide state
public class Run262ContractsDoneTests
{
    private readonly ITestOutputHelper _out;
    public Run262ContractsDoneTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_done_line_counts_this_summers_decisions_and_says_what_comes_next()
    {
        var team = new Hardwood.Core.Model.Team { Id = 1, Abbreviation = "AAA", City = "A", Name = "A", Division = "D" };
        var other = new Hardwood.Core.Model.Team { Id = 2, Abbreviation = "BBB", City = "B", Name = "B", Division = "D" };
        var r = new OffseasonReport();
        Assert.Equal("No contracts are up this summer. Press Continue to move the summer on to the draft and free agency.",
            OffseasonViewModel.ContractsDone(r, team, stillRenewing: true, freeAgency: false));
        Assert.Equal("No contract decisions are left this summer. Next: sign players on the Free agents tab.",
            OffseasonViewModel.ContractsDone(r, team, stillRenewing: false, freeAgency: true));
        // Review (PR #332): during the NBA's draft the line doesn't send you "on to the draft".
        Assert.Equal("No contract decisions are left this summer. Next: the draft; free agency opens when it ends.",
            OffseasonViewModel.ContractsDone(r, team, stillRenewing: false, freeAgency: false, draftNow: true));
        var p = new Hardwood.Core.Model.Player { Id = 7, FirstName = "A", LastName = "B" };
        r.ReSigned.Add((p, team)); r.ReSigned.Add((p, team)); r.ToFreeAgency.Add((p, team)); r.ToFreeAgency.Add((p, other));
        Assert.Equal("All contract decisions are made: 2 renewed, 1 let go. Next: sign players on the Free agents tab.",
            OffseasonViewModel.ContractsDone(r, team, stillRenewing: false, freeAgency: true));
        // Outside the NBA the summer's report doesn't hold the renewals, so the line has no counts there.
        Assert.Equal("No contract decisions are left this summer. Next: sign players on the Free agents tab.",
            OffseasonViewModel.ContractsDone(r, team, stillRenewing: false, freeAgency: true, counts: false));
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void H267_an_empty_Contracts_up_says_the_decisions_are_made_and_hides_the_free_agents_talks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run262-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        string? dir = Environment.GetEnvironmentVariable("HW_SHOTS") is { Length: > 0 } d ? d : null;
        try
        {
            // The finder's `nba-contender` career (seed 2026, San Antonio), to its first summer's re-signing step.
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
            var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "SAS").Id, path);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
            while (s.Offseason!.Phase < OffseasonPhase.ReSigning && guard++ < 3100) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.ReSigning, s.Offseason.Phase);

            var vm = new MainViewModel();
            var window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            void Snap(string name) { if (dir != null) { Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle(); using var f = window.CaptureRenderedFrame(); f?.Save(Path.Combine(dir, name)); } }   // the first frame can lag (run 158)
            vm.Navigate("Offseason"); Settle();
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            var view = window.GetVisualDescendants().OfType<OffseasonView>().Single(v => v.IsEffectivelyVisible);
            TabItem TabNamed(string header) => view.GetVisualDescendants().OfType<TabItem>().Single(t => t.Header as string == header);

            // The re-signing step: the greyed Free agents tab says why (ShowOnDisabled), and Contracts up is open.
            Assert.False(off.ShowFreeAgency);
            Assert.False(TabNamed("Free agents").IsEnabled);
            Assert.StartsWith("Free agency opens after the contract decisions and the draft", ToolTip.GetTip(TabNamed("Free agents")) as string);
            Assert.True(ToolTip.GetShowOnDisabled(TabNamed("Free agents")));
            Assert.True(TabNamed("Contracts up").IsEnabled);
            _out.WriteLine($"ReSigning: {off.Expiring.Count} up; done line \"{off.ContractsDoneText}\"");
            Assert.Equal(off.Expiring.Count == 0, off.HasContractsDone);

            // Decide them all: renew whoever will stay and fits, let the rest go.
            int kept = 0, gone = 0;
            foreach (var p in s.MyExpiring.ToList())
            {
                if (s.Offseason.ReSign(s.HumanTeam, p)) kept++;
                else { s.Offseason.Release(s.HumanTeam, p); gone++; }
            }
            _out.WriteLine($"renewed {kept}, let go {gone}");
            guard = 0;
            while (s.Offseason.Phase != OffseasonPhase.FreeAgency && guard++ < 10) s.AdvanceOffseason();
            Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
            vm.AfterTick();   // the top bar follows the summer's step, as after a Continue press
            vm.Navigate("Home"); Settle();
            vm.Navigate("Offseason"); Settle();
            off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            view = window.GetVisualDescendants().OfType<OffseasonView>().Single(v => v.IsEffectivelyVisible);
            T Named<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            Assert.Empty(s.MyExpiring);
            Assert.Equal(OffseasonViewModel.FreeAgentsTab, off.Tab);   // the page still opens where the work is
            Assert.True(off.ShowTalkPanel);

            // H267: Contracts up is open (not greyed with no reason) and says what happened and what's next.
            Assert.True(TabNamed("Contracts up").IsEnabled);
            off.Tab = OffseasonViewModel.ContractsTab; Settle();
            Assert.Equal(OffseasonViewModel.ContractsTab, off.Tab);
            _out.WriteLine(off.ContractsDoneText);
            Assert.True(off.HasContractsDone);
            Assert.Equal(OffseasonViewModel.ContractsDone(s.Offseason.Report, s.HumanTeam, false, true), off.ContractsDoneText);
            if (kept + gone > 0) Assert.Contains($"{kept} renewed, {gone} let go", off.ContractsDoneText);
            Assert.EndsWith("Next: sign players on the Free agents tab.", off.ContractsDoneText);
            Assert.True(Named<Border>("ContractsDonePanel").IsEffectivelyVisible);
            // ...and the free agent's talks from the other tab step aside ("Sign Pau Munoz").
            Assert.False(off.ShowTalkPanel);
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<TalkView>(), t => t.IsEffectivelyVisible);
            Snap("run262-contracts-done-1480.png");

            // The way on, pressed with the mouse in both views (review, PR #332: the empty cards and table drawn over the
            // panel took its clicks, and the table's opaque background hid the line).
            var go = Named<Button>("GoToFreeAgentsButton");
            void Press()
            {
                // The hit test reads the last rendered scene, which can lag a tab change by a frame or more on a loaded CI
                // runner (run 277: 4 sightings across runs 269-277). Re-render until the scene has caught up, at most 5 times;
                // the assertion below still fails if the button is covered.
                Avalonia.Point? c = null; Avalonia.Visual? hit = null;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    Settle(); window.CaptureRenderedFrame()?.Dispose(); Settle();
                    c = Avalonia.VisualExtensions.TranslatePoint(go, new Avalonia.Point(go.Bounds.Width / 2, go.Bounds.Height / 2), window);
                    Assert.NotNull(c);
                    hit = window.InputHitTest(c!.Value) as Avalonia.Visual;
                    if (hit == go || (hit != null && hit.GetVisualAncestors().Contains(go))) break;
                }
                Assert.True(hit == go || (hit != null && hit.GetVisualAncestors().Contains(go)), $"the press lands on {hit?.GetType().Name} {(hit as Control)?.Name} in " + string.Join(" < ", (hit?.GetVisualAncestors() ?? Enumerable.Empty<Avalonia.Visual>()).Take(8).Select(v => v.GetType().Name + ":" + (v as Control)?.Name)));
                window.MouseDown(c!.Value, Avalonia.Input.MouseButton.Left); window.MouseUp(c.Value, Avalonia.Input.MouseButton.Left); Settle();
            }
            Assert.True(go.IsEffectivelyVisible && go.IsEnabled);
            Press();
            Assert.Equal(OffseasonViewModel.FreeAgentsTab, off.Tab);
            Assert.True(off.ShowTalkPanel);
            off.View = "Full table"; off.Tab = OffseasonViewModel.ContractsTab; Settle();
            Assert.False(Named<DataGrid>("ExpiringGrid").IsEffectivelyVisible);
            Assert.True(Named<Border>("ContractsDonePanel").IsEffectivelyVisible);
            Press();
            Assert.Equal(OffseasonViewModel.FreeAgentsTab, off.Tab);
            off.View = "Cards"; Settle();

            // The season-start hold is named on the page (the roster cut short by hand: 8 left, as the Aces had).
            Assert.Equal(s.SeasonStartHold() is { } h0 ? "Start new season is held: " + h0 : "", off.SeasonHoldText);
            foreach (var p in s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).Take(Math.Max(0, s.HumanTeam.Roster.Count - 8)).ToList())
            { s.HumanTeam.Roster.Remove(p); p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p); }
            off.Refresh(); Settle();
            var hold = s.SeasonStartHold();
            Assert.NotNull(hold);
            Assert.Equal("Start new season is held: " + hold, off.SeasonHoldText);
            Assert.True(Named<TextBlock>("SeasonHoldLine").IsEffectivelyVisible);
            _out.WriteLine(off.SeasonHoldText);

            // At 1280 px and 130% the done line and its button are on screen, uncut.
            window.Width = 1280; window.Height = 800; window.ApplyScale(1.3);
            off.Tab = OffseasonViewModel.ContractsTab; Settle();
            var panel = Named<Border>("ContractsDonePanel");
            var at = Avalonia.VisualExtensions.TranslatePoint(go, new Avalonia.Point(0, 0), window);
            Assert.NotNull(at);
            Assert.True(at!.Value.Y + go.Bounds.Height <= window.ClientSize.Height + 0.5, "the button is below the fold");
            Assert.True(panel.Bounds.Width > 200);
            Snap("run262-contracts-done-1280-130.png");
            Press();
            Assert.Equal(OffseasonViewModel.FreeAgentsTab, off.Tab);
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
