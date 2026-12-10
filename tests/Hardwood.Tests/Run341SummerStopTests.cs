using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 341 (H323, Medium, seen 10×; Danny's approved summer mock-up, the summer stop): one Continue let every undecided
/// expiring player walk (starters included). Now Continue stops on "Before free agency" with every open deal (starters marked),
/// Re-sign at ask / Negotiate / Let go for each, tiles that follow the decisions, and the way on locked until each is decided.
/// </summary>
[Collection(SharedUiState.Name)]
public class Run341SummerStopTests
{
    private readonly ITestOutputHelper _out;
    public Run341SummerStopTests(ITestOutputHelper output) => _out = output;

    private static GameSession ToReSigning(ulong seed, string abbr, string path)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == abbr).Id, path);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
        while (s.Offseason!.Phase < OffseasonPhase.ReSigning && guard++ < 3100) s.AdvanceOffseason();
        Assert.Equal(OffseasonPhase.ReSigning, s.Offseason.Phase);
        return s;
    }

    [Fact]
    public void The_stop_is_due_while_a_deal_is_open_and_re_sign_at_ask_signs_on_his_ask()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run341-{Guid.NewGuid():N}.hwsave");
        var s = ToReSigning(2026, "SAS", path);
        var open = s.SummerStopOpen;
        _out.WriteLine($"{open.Count} open: {string.Join(", ", open.Select(p => $"{p.Name} {p.CurrentAbility}{(s.IsMyStarter(p) ? " S" : "")} {s.ReSignAtAskBlocked(p) ?? "ok"}"))}");
        Assert.NotEmpty(open);
        Assert.True(s.SummerStopDue);
        Assert.Equal(open.OrderByDescending(p => p.CurrentAbility).Select(p => p.Id), open.Select(p => p.Id));

        // Review (PR #417): "Re-sign at ask" is open only where the summer's own renewal rule would sign him too.
        foreach (var p in open.Where(p => s.ReSignAtAskBlocked(p) == null))
            Assert.True(s.Offseason!.CanAfford(s.HumanTeam, s.PeekDemand(p).Wage, p), p.Name);

        // Re-sign at ask: signed on exactly what he asked.
        var keep = open.FirstOrDefault(p => s.ReSignAtAskBlocked(p) == null);
        Assert.NotNull(keep);
        var ask = s.PeekDemand(keep!);
        var reply = s.ReSignAtAsk(keep!);
        _out.WriteLine(reply.Text);
        Assert.True(reply.Accepted);
        Assert.DoesNotContain(keep!, s.MyExpiring);
        Assert.Contains(keep!, s.HumanTeam.Roster);
        Assert.Equal(ask.Wage, keep!.Contract!.Salary);

        // A blocked one says why and changes nothing.
        foreach (var p in s.MyExpiring.Where(p => s.ReSignAtAskBlocked(p) != null).ToList())
        {
            var r = s.ReSignAtAsk(p);
            Assert.False(r.Accepted);
            Assert.Contains(p, s.MyExpiring);
        }

        // Let the rest go: the stop is no longer due, and the summer moves on.
        foreach (var p in s.MyExpiring.ToList()) s.ReleaseExpiring(p);
        Assert.False(s.SummerStopDue);
        Assert.Empty(s.SummerStopOpen);
        s.AdvanceOffseason();
        Assert.NotEqual(OffseasonPhase.ReSigning, s.Offseason!.Phase);
        Assert.False(s.SummerStopDue);
    }

    [Fact]
    public void Abroad_the_stop_comes_at_the_summers_last_step()
    {
        var (probe, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var club = world[Competitions.Spain].Clubs.OrderByDescending(t => QuickSim.Strength(t)).First();
        var s = GameSession.NewGame(31, club.Id, Path.Combine(Path.GetTempPath(), $"hw-run341a-{Guid.NewGuid():N}.hwsave"));
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 3000) s.AdvanceDay();
        bool sawOpen = false;
        while (s.Phase == SessionPhase.Offseason && s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 3100)
        {
            if (s.MyExpiring.Count > 0) { sawOpen = true; Assert.False(s.SummerStopDue); }   // not yet: free agency is still to come
            s.AdvanceOffseason();
        }
        if (s.Phase != SessionPhase.Offseason) return;   // the summer ended in one step (nothing to decide)
        _out.WriteLine($"{club.FullName}: {s.MyExpiring.Count} up at {s.Offseason!.Phase} (seen earlier: {sawOpen})");
        Assert.Equal(s.MyExpiring.Count > 0, s.SummerStopDue);
        foreach (var p in s.MyExpiring.ToList()) s.ReleaseExpiring(p);
        Assert.False(s.SummerStopDue);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Continue_stops_on_the_list_until_every_deal_is_decided()
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw-run341u-{Guid.NewGuid():N}.hwsave");
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        MainWindow? window = null;
        try
        {
            var s = ToReSigning(2026, "SAS", path);
            int up = s.MyExpiring.Count;
            Assert.True(up > 0);
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            vm.AttachSession(s);
            void Settle() { for (int i = 0; i < 3; i++) { window.UpdateLayout(); Avalonia.Threading.Dispatcher.UIThread.RunJobs(); } }
            // Run 389: a question in the inbox holds Continue first (Danny's Dec 5 rule); this test is about the summer stop.
            BugFinderTests.AnswerQuestions(vm);
            up = s.MyExpiring.Count;
            vm.Navigate("Home"); Settle();

            // Continue: the summer doesn't move; the stop opens on the Offseason page with every open deal.
            vm.ContinueCommand.Execute(null); Settle();
            Assert.Equal(OffseasonPhase.ReSigning, s.Offseason!.Phase);
            Assert.Equal(up, s.MyExpiring.Count);
            var off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            Assert.True(off.ShowSummerStop);
            Assert.Equal(up, off.StopRows.Count);
            Assert.Equal(off.StopHeadline, off.Status);
            Assert.StartsWith($"{up} deal", off.StopHeadline);
            Assert.False(off.CanLeaveStop);
            Assert.Equal("Decide every open deal to continue.", off.StopFooter);
            Assert.Equal(vm.ContinueText, off.StopLeaveText);
            var view = window.GetVisualDescendants().OfType<OffseasonView>().Single(v => v.IsEffectivelyVisible);
            T Named<T>(string name) where T : Control => view.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);
            Assert.True(Named<Border>("SummerStop").IsEffectivelyVisible);
            Assert.False(Named<Button>("StopLeave").IsEffectivelyEnabled);
            Assert.Equal(s.SummerStopOpen.Count(p => s.IsMyStarter(p)), off.StopRows.Count(r => r.Starter));

            // Each size: nothing on the stop is cut.
            var problems = new List<string>();
            foreach (var (width, height, scale) in new[] { (1280, 800, 1.3), (1480, 900, 1.0), (1280, 800, 1.0) })
            {
                window.Width = width; window.Height = height; window.ApplyScale(scale); Settle();
                if (Environment.GetEnvironmentVariable("HW_LAYOUT_SHOTS") is { Length: > 0 } dir)
                {
                    Directory.CreateDirectory(dir);
                    window.CaptureRenderedFrame()?.Dispose(); Settle();
                    using var frame = window.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(dir, $"run341-stop-{width}-{scale * 100:0}.png"));
                }
                foreach (var pr in LayoutCheck.Scan(window)) problems.Add($"{width}px {scale:P0} | {pr}");
            }
            window.ApplyScale(1.0); window.Width = 1480; window.Height = 900; Settle();
            Assert.True(problems.Count == 0, string.Join("\n", problems));

            // Continue again while deals are open: still held.
            vm.ContinueCommand.Execute(null); Settle();
            Assert.Equal(OffseasonPhase.ReSigning, s.Offseason.Phase);
            off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);

            // Negotiate: back to Contracts up, talking to him; Continue brings the list back.
            var first = off.StopRows[0];
            off.StopNegotiateCommand.Execute(first); Settle();
            Assert.False(off.ShowSummerStop);
            Assert.Equal(OffseasonViewModel.ContractsTab, off.Tab);
            Assert.Equal(first.Player, off.Talk.Player);
            vm.ContinueCommand.Execute(null); Settle();
            off = Assert.IsType<OffseasonViewModel>(vm.CurrentPage);
            Assert.True(off.ShowSummerStop);

            // Decide them: re-sign at ask where allowed, let the rest go. The tiles follow.
            int lettingGoStarters = 0;
            while (off.StopRows.Count > 0)
            {
                var row = off.StopRows[0];
                if (row.CanReSign) off.StopReSignCommand.Execute(row);
                else { if (row.Starter) lettingGoStarters++; off.StopLetGoCommand.Execute(row); }
                Settle();
                _out.WriteLine($"{off.Status} | {off.StopHeadline} | room {off.StopRoomText} | roster {off.StopRosterText} | starters {off.StopStartersText}");
            }
            Assert.Empty(s.MyExpiring);
            Assert.Equal("All decided", off.StopHeadline);
            Assert.Equal(lettingGoStarters.ToString(), off.StopStartersText);
            Assert.True(off.CanLeaveStop);
            Assert.True(Named<Button>("StopLeave").IsEffectivelyEnabled);

            // The way on: the summer moves on and the stop closes.
            off.LeaveSummerStopCommand.Execute(null); Settle();
            Assert.NotEqual(OffseasonPhase.ReSigning, s.Offseason.Phase);
            if (vm.CurrentPage is OffseasonViewModel after) Assert.False(after.ShowSummerStop);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }
}
