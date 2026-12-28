using Avalonia.Headless.XUnit;
using Hardwood.Core.Engine;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// TX2 (run 330, `claude/team-overview-tactics-design.md`): the four Location influence dials play. Each step weighs its
/// zones ×0.6/0.8/1/1.2/1.4 and rescales the total; Normal (or no levers) touches nothing, so untouched careers and every
/// computer team draw exactly what they drew before (#TX-a).
/// </summary>
public class Run330LocationLeversTests
{
    private readonly ITestOutputHelper _out;
    public Run330LocationLeversTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void The_dials_weigh_their_zones_and_keep_the_total()
    {
        Assert.Equal(new[] { 0.6, 0.8, 1.0, 1.2, 1.4 }, Enumerable.Range(-2, 5).Select(LeverSteps.Multiplier));
        var w = new[] { 30.0, 10, 10, 15, 35 };
        var same = (double[])w.Clone();
        TacticLevers.ApplyLocation(null, same);
        Assert.Equal(w, same);
        TacticLevers.ApplyLocation(new TacticLevers(), same);
        Assert.Equal(w, same);

        var lv = new TacticLevers { Corner3 = 2, Midrange = -2 };
        var x = (double[])w.Clone();
        TacticLevers.ApplyLocation(lv, x);
        Assert.Equal(w.Sum(), x.Sum(), 9);
        Assert.Equal(1.4 / 0.6, (x[3] / w[3]) / (x[1] / w[1]), 9);
        Assert.Equal(x[2] / w[2], x[1] / w[1], 9);   // Midrange weighs both jumper zones
        Assert.Equal(x[0] / w[0], x[4] / w[4], 9);   // the untouched zones move together
        Assert.Equal(LocationLever.Post, TacticLevers.LocationOf(ShotZone.Rim));
        Assert.Equal(LocationLever.AboveBreak3, TacticLevers.LocationOf(ShotZone.AboveBreakThree));
    }

    [Fact]
    public void Normal_levers_play_the_same_game_and_a_dial_moves_the_shots()
    {
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var a = lg.Teams[3]; var b = lg.Teams[7];
        var sim = new GameSimulator();
        string Line(GameResult r) => $"{r.Home.Points}-{r.Away.Points} {string.Join(",", r.Home.Lines.Select(l => l.Points))} {string.Join(",", r.Away.Lines.Select(l => l.FGA))}";

        a.Tactic = new Tactic(); b.Tactic = new Tactic();
        var plain = Line(sim.Simulate(a, b, lg.Rules, 4242));
        a.Tactic = new Tactic { Levers = new TacticLevers() }; b.Tactic = new Tactic();   // all Normal but not null: still the same draws. (Run 565: both benches start over; the other one had changed its plan in the first game.)
        Assert.Equal(plain, Line(sim.Simulate(a, b, lg.Rules, 4242)));

        double Share(TacticLevers? lv, ShotZone z)
        {
            a.Tactic = new Tactic { Levers = lv };
            double zone = 0, all = 0;
            for (int i = 0; i < 40; i++)
            {
                var r = sim.Simulate(a, b, lg.Rules, (ulong)(7000 + i));
                foreach (var l in r.Home.Lines) { zone += l.ZoneAttempts[(int)z]; all += l.ZoneAttempts.Sum(); }
            }
            return zone / all;
        }
        foreach (var (lever, zone) in new[] { (LocationLever.Post, ShotZone.Rim), (LocationLever.Midrange, ShotZone.LongMid), (LocationLever.Corner3, ShotZone.CornerThree), (LocationLever.AboveBreak3, ShotZone.AboveBreakThree) })
        {
            var cut = new TacticLevers(); cut.Set(lever, -2);
            var boost = new TacticLevers(); boost.Set(lever, 2);
            double lo = Share(cut, zone), mid = Share(null, zone), hi = Share(boost, zone);
            _out.WriteLine($"{lever}: {lo:P1} / {mid:P1} / {hi:P1}");
            Assert.True(lo < mid && mid < hi, $"{lever}: {lo:P1} < {mid:P1} < {hi:P1}");
        }
    }

    [Fact]
    public void A_club_you_leave_goes_back_to_normal_levers()
    {
        // Review (PR #405): the computer runs the club you leave at Normal, not on your dials.
        var s = GameSession.NewGame(2026, 5, null);
        var club = s.HumanTeam;
        club.Tactic.SetLever(LocationLever.Corner3, 2);
        club.Tactic.SetAssignment(club.Roster[0].Id, DefAssignment.Shooter);
        Assert.Null(s.Resign());
        Assert.False(s.Employed);
        Assert.Null(club.Tactic.Levers);
        Assert.Null(club.Tactic.Assignments);
    }

    [Fact]
    public void A_national_setup_carries_its_levers_into_the_game()
    {
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var side = lg.Teams[0];
        var setup = new NationalSetup { Tactic = new Tactic() };
        setup.Tactic.SetLever(LocationLever.Corner3, 2);
        NationalSetup.Dress(side, setup);
        Assert.Equal(2, side.Tactic.Lever(LocationLever.Corner3));
        Assert.NotSame(setup.Tactic.Levers, side.Tactic.Levers);   // a copy: the game never edits the saved setup
    }
}

[Collection(SharedUiState.Name)]
public class Run330LocationLeversUiTests
{
    [AvaloniaFact]
    public void The_location_dials_can_be_set_saved_and_reloaded()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var path = Path.Combine(Path.GetTempPath(), $"hw-run330-{Guid.NewGuid():N}.hwsave");
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1480, Height = 900 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var s = GameSession.NewGame(2026, 5, path);
            vm.AttachSession(s);
            vm.Navigate("Tactics"); Settle();
            var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            Assert.All(t.LocationRows, r => Assert.True(r.Enabled));
            Assert.All(t.PossessionRows, r => Assert.True(r.Enabled));   // TX3 (run 331)

            var corner = t.LocationRows.Single(r => r.Name == "Corner 3");
            corner.Segments[4].PickCommand.Execute(null); Settle();
            Assert.Equal(2, corner.Step);
            Assert.Equal("Strong", corner.Word);
            Assert.Equal(2, s.HumanTeam.Tactic.Lever(LocationLever.Corner3));
            t.LocationRows.Single(r => r.Name == "Midrange").Segments[0].PickCommand.Execute(null); Settle();

            var back = GameSession.Load(path);
            Assert.Equal(2, back.HumanTeam.Tactic.Lever(LocationLever.Corner3));
            Assert.Equal(-2, back.HumanTeam.Tactic.Lever(LocationLever.Midrange));
            Assert.All(back.League.Teams.Where(x => x != back.HumanTeam), x => Assert.Null(x.Tactic.Levers));

            // Back to Normal: the tactic saves no levers again.
            corner.Segments[2].PickCommand.Execute(null);
            t.LocationRows.Single(r => r.Name == "Midrange").Segments[2].PickCommand.Execute(null); Settle();
            Assert.Null(s.HumanTeam.Tactic.Levers);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
