using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Desktop;
using Hardwood.Desktop.ViewModels;
using Hardwood.Desktop.Views;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// TX4 (run 333, `claude/team-overview-tactics-design.md`): the matchup assignments play. The defender assigned to a
/// shooter's kind of player takes him (<see cref="MatchupAssignments.Takes"/>); a Free safety helps at the rim and closes out
/// late; a Shooter stays home on the marked shooter's threes, denies him some catches and helps less; a Ball handler counts
/// double in the ball pressure. None set (null) plays exactly as before (#TX-a), and the meters read the assignments.
/// </summary>
public class Run333AssignmentsTests
{
    private readonly ITestOutputHelper _out;
    public Run333AssignmentsTests(ITestOutputHelper o) => _out = o;

    private static Player P(int id, Position pos, int handle, int three)
    {
        var q = new Player { Id = id, FirstName = "T", LastName = $"P{id}", BirthDate = new DateOnly(2000, 1, 1), PrimaryPosition = pos };
        q.Attributes[Attr.BallHandling] = handle; q.Attributes[Attr.ThreePoint] = three;
        q.Attributes[Attr.Steal] = 10; q.Attributes[Attr.PerimeterDefense] = 10;
        return q;
    }

    [Fact]
    public void Each_assignment_takes_its_kind_of_player_and_the_meters_read_them()
    {
        var pg = P(1, Position.PG, 18, 12); var sg = P(2, Position.SG, 12, 19); var sf = P(3, Position.SF, 10, 14);
        var pf = P(4, Position.PF, 8, 9); var c = P(5, Position.C, 6, 5);
        var five = new List<Player> { pg, sg, sf, pf, c };
        Assert.Equal(pg, MatchupAssignments.Handler(five));
        Assert.Equal(sg, MatchupAssignments.MarkedShooter(five));
        Assert.Equal(pg, MatchupAssignments.Guards(DefAssignment.BallHandler, five, sf));
        Assert.Equal(sg, MatchupAssignments.Guards(DefAssignment.Shooter, five, null));
        Assert.Equal(pf, MatchupAssignments.Guards(DefAssignment.PostPlayer, five, pf));
        Assert.Equal(c, MatchupAssignments.Guards(DefAssignment.PostPlayer, five, c));
        Assert.Equal(pf, MatchupAssignments.Guards(DefAssignment.PostPlayer, five, null));
        Assert.Equal(sf, MatchupAssignments.Guards(DefAssignment.PerimeterPlayer, five, sf));
        Assert.Null(MatchupAssignments.Guards(DefAssignment.FreeSafety, five, pg));
        Assert.Null(MatchupAssignments.Guards(DefAssignment.HeadCoach, five, pg));
        Assert.True(MatchupAssignments.Takes(DefAssignment.PostPlayer, c, pg, sg));
        Assert.False(MatchupAssignments.Takes(DefAssignment.PostPlayer, sg, pg, sg));

        // The meters: none (null or all head coach) read as TX1 did; a Free safety adds help, a Shooter lowers the 3-point risk.
        foreach (var m in DefenceProfile.All)
        {
            double plain = DefenceProfile.Read(m, DefensiveScheme.Man, 50);
            Assert.Equal(plain, DefenceProfile.Read(m, DefensiveScheme.Man, 50, false, null));
            Assert.Equal(plain, DefenceProfile.Read(m, DefensiveScheme.Man, 50, false, Enumerable.Repeat(DefAssignment.HeadCoach, 5)));
        }
        double Help(params DefAssignment[] a) => DefenceProfile.Read(DefenceProfile.Meter.Help, DefensiveScheme.Man, 50, false, a);
        double Risk(params DefAssignment[] a) => DefenceProfile.Read(DefenceProfile.Meter.ThreeRisk, DefensiveScheme.Man, 50, false, a);
        double Pressure(params DefAssignment[] a) => DefenceProfile.Read(DefenceProfile.Meter.Pressure, DefensiveScheme.Man, 50, false, a);
        Assert.True(Help(DefAssignment.FreeSafety) > Help());
        Assert.True(Help(DefAssignment.Shooter) < Help());
        Assert.True(Risk(DefAssignment.Shooter) < Risk());
        Assert.True(Pressure(DefAssignment.BallHandler) > Pressure());
        Assert.InRange(DefenceProfile.Read(DefenceProfile.Meter.Help, DefensiveScheme.Zone131, 100, true, Enumerable.Repeat(DefAssignment.FreeSafety, 5)), 0, 100);
    }

    [Fact]
    public void The_contest_and_pressure_terms_follow_each_assignment_and_are_zero_with_none()
    {
        var cfg = new EngineConfig();
        var pg = P(1, Position.PG, 18, 12); var sg = P(2, Position.SG, 12, 19); var sf = P(3, Position.SF, 10, 14);
        var pf = P(4, Position.PF, 8, 9); var c = P(5, Position.C, 6, 5);
        var five = new List<Player> { pg, sg, sf, pf, c };
        var none = new Tactic();
        foreach (var z in Enum.GetValues<ShotZone>()) Assert.Equal(0, GameSimulator.GameState.AssignmentContest(none, five, pg, sg, sg, z, cfg));

        var t = new Tactic(); t.SetAssignment(c.Id, DefAssignment.FreeSafety); t.SetAssignment(sg.Id, DefAssignment.Shooter);
        // The Free safety on the ball away from the rim closes out late; at the rim he and the help add contest.
        Assert.Equal(-cfg.FreeSafetyCloseout + cfg.FreeSafetyRimHelp * 0.5 - cfg.ShooterRimHelp * 0.5,
            GameSimulator.GameState.AssignmentContest(t, five, c, pf, sg, ShotZone.ShortMid, cfg), 9);
        Assert.Equal(cfg.FreeSafetyRimHelp - cfg.ShooterRimHelp, GameSimulator.GameState.AssignmentContest(t, five, pf, pf, sg, ShotZone.Rim, cfg), 9);
        Assert.Equal(-cfg.FreeSafetyCloseout, GameSimulator.GameState.AssignmentContest(t, five, c, pg, sg, ShotZone.AboveBreakThree, cfg), 9);
        // The Shooter stays home on the marked shooter's three, and only on his.
        Assert.Equal(cfg.ShooterStaysHome, GameSimulator.GameState.AssignmentContest(t, five, sg, sg, sg, ShotZone.CornerThree, cfg), 9);
        Assert.Equal(0, GameSimulator.GameState.AssignmentContest(t, five, sg, sf, sg, ShotZone.CornerThree, cfg), 9);
        // The Shooter on the floor helps less at the rim when someone else is on the ball.
        var only = new Tactic(); only.SetAssignment(sg.Id, DefAssignment.Shooter);
        Assert.True(GameSimulator.GameState.AssignmentContest(only, five, c, pf, sg, ShotZone.Rim, cfg) < 0);

        // Pressure: all at head coach (or no one) = the plain average; a Ball handler counts double.
        double plain = five.Average(p => (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0);
        var empty = new Tactic { Assignments = new() { [999999] = DefAssignment.Shooter } };
        Assert.Equal(plain, GameSimulator.GameState.PressureWithAssignments(empty, five, cfg), 12);
        pg.Attributes[Attr.Steal] = 20; pg.Attributes[Attr.PerimeterDefense] = 20;
        var bh = new Tactic(); bh.SetAssignment(pg.Id, DefAssignment.BallHandler);
        Assert.True(GameSimulator.GameState.PressureWithAssignments(bh, five, cfg) > five.Average(p => (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0));
    }

    [Fact]
    public void No_assignments_play_the_same_game_and_a_shooter_assignment_takes_threes_from_their_shooter()
    {
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var a = lg.Teams[3]; var b = lg.Teams[7];
        var sim = new GameSimulator();
        string Line(GameResult r) => $"{r.Home.Points}-{r.Away.Points} {string.Join(",", r.Home.Lines.Select(l => $"{l.Points}/{l.Rebounds}"))} {string.Join(",", r.Away.Lines.Select(l => l.FGA))}";

        // Null, and a dictionary naming only someone who never plays, both play exactly the Normal game.
        // Each set of games on a fresh world (a game leaves injuries and form behind), the same seeds.
        List<string> Games(Func<Team, Tactic> tac)
        {
            var l = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
            var x = l.Teams[3]; var y = l.Teams[7];
            x.Tactic = tac(x); y.Tactic = new Tactic();
            return Enumerable.Range(0, 4).Select(i => Line(sim.Simulate(x, y, l.Rules, (ulong)(400 + i)))).ToList();
        }
        var normal = Games(_ => new Tactic());
        Assert.Equal(normal, Games(_ => new Tactic()));
        Assert.Equal(normal, Games(_ => new Tactic { Assignments = new() { [999999] = DefAssignment.FreeSafety } }));
        Assert.NotEqual(normal, Games(t => { var x = new Tactic(); x.SetAssignment(CoachAi.Rotation(t, null)[0].Id, DefAssignment.FreeSafety); return x; }));

        // Their marked shooter takes fewer threes when your best perimeter defender is assigned to him.
        var theirs = CoachAi.Rotation(b, null).Take(5).ToList();
        var marked = MatchupAssignments.MarkedShooter(theirs)!;
        var stopper = CoachAi.Rotation(a, null).Take(5).MaxBy(p => p.Attributes[Attr.PerimeterDefense])!;
        (double tpa, double rimPct) Run(Tactic tac)
        {
            a.Tactic = tac; b.Tactic = new Tactic();
            double tpa = 0, rimA = 0, rimM = 0; int n = 160;
            for (int i = 0; i < n; i++)
            {
                var r = i % 2 == 0 ? sim.Simulate(a, b, lg.Rules, (ulong)(7000 + i)) : sim.Simulate(b, a, lg.Rules, (ulong)(7000 + i));
                var them = r.Home.Team == b ? r.Home : r.Away;
                tpa += them.Lines.Where(l => l.Player.Id == marked.Id).Sum(l => l.ThreePA);
                rimA += them.Lines.Sum(l => l.ZoneAttempts[0]); rimM += them.Lines.Sum(l => l.ZoneMakes[0]);
            }
            return (tpa / n, rimM * 100 / rimA);
        }
        var plain = Run(new Tactic());
        var shooter = new Tactic(); shooter.SetAssignment(stopper.Id, DefAssignment.Shooter);
        var withShooter = Run(shooter);
        _out.WriteLine($"{marked.Name}: 3PA {plain.tpa:F2} -> {withShooter.tpa:F2} with {stopper.Name} on him");
        Assert.True(withShooter.tpa < plain.tpa * 0.97, $"{plain.tpa:F2} -> {withShooter.tpa:F2}");
        a.Tactic = new Tactic(); b.Tactic = new Tactic();
    }
}

/// <summary>TX4: the Strategy tab's matchup rows are live: the picker saves, GUARDS follows the assignment, the meters move.</summary>
[Collection("SharedUiState")]
public class Run333AssignmentsUiTests
{
    private readonly ITestOutputHelper _out;
    public Run333AssignmentsUiTests(ITestOutputHelper o) => _out = o;

    [AvaloniaFact]
    public void Picking_an_assignment_saves_it_changes_guards_and_moves_the_meters()
    {
        var oldSettings = AppSettings.Current; var oldPath = AppSettings.FilePath;
        AppSettings.FilePath = Path.Combine(Path.GetTempPath(), $"hw-settings-{Guid.NewGuid():N}.json");
        AppSettings.Use(new AppSettings { AutoPortraits = false });
        var path = Path.Combine(Path.GetTempPath(), $"hw-run333-{Guid.NewGuid():N}.hwsave");
        MainWindow? window = null;
        try
        {
            var vm = new MainViewModel();
            window = new MainWindow { DataContext = vm, Width = 1280, Height = 800 };
            window.Show();
            var w = window;
            void Settle() { for (int i = 0; i < 4; i++) { Avalonia.Threading.Dispatcher.UIThread.RunJobs(); w.UpdateLayout(); } }
            var s = GameSession.NewGame(2026, 5, path);
            vm.AttachSession(s);
            vm.Navigate("Tactics"); Settle();
            var t = Assert.IsType<TacticsViewModel>(vm.CurrentPage);
            t.SelectedTab = TacticsViewModel.DefenceTab; Settle();   // run 348: the matchups are on the Defence tab
            // Run 349: the assignments sit behind Advanced under the Defence chain.
            w.GetVisualDescendants().OfType<Avalonia.Controls.Expander>().First(x => x.Name == "AdvancedDefence").IsExpanded = true; Settle();
            Assert.True(t.CanAssign);
            Assert.Equal(5, t.AssignmentRows.Count);
            Assert.True(w.GetVisualDescendants().OfType<ComboBox>().Count(c => c.IsEffectivelyVisible && c.ItemsSource is IReadOnlyList<AssignmentChoice>) == 5);

            double Meter(string name) => t.Meters.Single(m => m.Name == name).Value;
            double help0 = Meter("Help defence"), risk0 = Meter("3-point risk");
            var row0 = t.AssignmentRows[4];
            row0.Selected = AssignmentRow.Choices.Single(c => c.Value == DefAssignment.FreeSafety); Settle();
            Assert.Equal("Helps", row0.Opponent);
            Assert.Equal(DefAssignment.FreeSafety, s.HumanTeam.Tactic.AssignmentOf(row0.Player.Id));
            Assert.True(Meter("Help defence") > help0);
            Assert.Contains("helps at the rim", row0.Tip);

            var row1 = t.AssignmentRows[1];
            row1.Selected = AssignmentRow.Choices.Single(c => c.Value == DefAssignment.Shooter); Settle();
            Assert.True(Meter("3-point risk") < risk0 + 6);
            if (s.NextMyGame is { } g)
            {
                var their = TacticSetups.StartingFive(g.Opponent, g.Date);
                Assert.Equal(MatchupAssignments.MarkedShooter(their)!.Name, row1.Opponent);
            }
            _out.WriteLine(string.Join(" | ", t.AssignmentRows.Select(r => $"{r.Pos} {r.Defender} [{r.Selected!.Label}] v {r.Opponent}")));
            _out.WriteLine("meters: " + string.Join(", ", t.Meters.Select(m => $"{m.Name} {m.Value:0} {m.Word}")));

            // The longest label on every row fits at 1280 and 1280/130% (with the assistant open, as the layout gate has it).
            var problems = new List<string>();
            foreach (var r in t.AssignmentRows) r.Selected = AssignmentRow.Choices.Single(c => c.Value == DefAssignment.PerimeterPlayer);
            foreach (var scale in new[] { 1.0, 1.3 })
            {
                w.ApplyScale(scale); Settle();
                foreach (var p in LayoutCheck.Scan(w)) if (p.ToString() is var ps && ps.Contains("TacticsView")) problems.Add($"{scale:P0} | {p}");
            }
            w.ApplyScale(1.0); Settle();
            Assert.True(problems.Count == 0, string.Join("\n", problems));
            foreach (var r in t.AssignmentRows) r.Selected = AssignmentRow.Choices[0];
            row0.Selected = AssignmentRow.Choices.Single(c => c.Value == DefAssignment.FreeSafety);
            row1.Selected = AssignmentRow.Choices.Single(c => c.Value == DefAssignment.Shooter); Settle();

            // Saved and reloaded; the computer's clubs carry none.
            var back = GameSession.Load(path);
            Assert.Equal(DefAssignment.FreeSafety, back.HumanTeam.Tactic.AssignmentOf(row0.Player.Id));
            Assert.Equal(DefAssignment.Shooter, back.HumanTeam.Tactic.AssignmentOf(row1.Player.Id));
            Assert.All(back.League.Teams.Where(x => x.Id != back.HumanTeam.Id), x => Assert.Null(x.Tactic.Assignments));

            // Review: a bench player's assignment (it plays when he subs in) gets its own row, to see and clear it.
            var bench = s.HumanTeam.Roster.First(p => t.AssignmentRows.All(r => r.Player.Id != p.Id));
            s.HumanTeam.Tactic.SetAssignment(bench.Id, DefAssignment.Shooter);
            t.Refresh(); Settle();
            Assert.Equal(6, t.AssignmentRows.Count);
            var benchRow = t.AssignmentRows[5];
            Assert.Equal("BN", benchRow.Pos);
            benchRow.Selected = AssignmentRow.Choices[0]; Settle();
            Assert.Equal(DefAssignment.HeadCoach, s.HumanTeam.Tactic.AssignmentOf(bench.Id));
            t.Refresh(); Settle();
            Assert.Equal(5, t.AssignmentRows.Count);
            row0 = t.AssignmentRows[4]; row1 = t.AssignmentRows[1];

            // Back to the head coach: none saved, and the meters return.
            row0.Selected = AssignmentRow.Choices[0]; row1.Selected = AssignmentRow.Choices[0]; Settle();
            Assert.Null(s.HumanTeam.Tactic.Assignments);
            Assert.Equal(help0, Meter("Help defence"), 9);
        }
        finally
        {
            window?.Close();
            AppSettings.Use(oldSettings); AppSettings.FilePath = oldPath;
            try { File.Delete(path); } catch { }
        }
    }
}
