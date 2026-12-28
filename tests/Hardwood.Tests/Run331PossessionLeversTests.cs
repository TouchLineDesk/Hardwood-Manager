using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// TX3 (run 331, `claude/team-overview-tactics-design.md`): the six Possession influence rows and the Pick &amp; roll card
/// play. Each leans who shoots (<see cref="TacticLevers.Usage"/>, <see cref="TacticLevers.SpreadShots"/>), where from
/// (<see cref="TacticLevers.ApplyPossession"/>) and how often a make is assisted (<see cref="TacticLevers.AssistShare"/>).
/// Normal (or no levers) touches nothing, so untouched careers and the computer draw exactly what they drew before (#TX-a).
/// </summary>
public class Run331PossessionLeversTests
{
    private readonly ITestOutputHelper _out;
    public Run331PossessionLeversTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Normal_touches_nothing_and_the_zone_total_is_kept()
    {
        var p = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League.Teams[0].Roster[0];
        var w = new[] { 30.0, 10, 10, 15, 35 };
        foreach (var lv in new TacticLevers?[] { null, new TacticLevers(), new TacticLevers { Corner3 = 2 } })   // a Location dial isn't a possession lever
        {
            var x = (double[])w.Clone();
            TacticLevers.ApplyPossession(lv, x);
            Assert.Equal(w, x);
            Assert.Equal(1.0, TacticLevers.Usage(lv, p));
            foreach (var z in Enum.GetValues<ShotZone>()) Assert.Equal(1.0, TacticLevers.AssistShare(lv, z));
            var shots = new[] { 5.0, 3, 2, 1, 0.5 };
            TacticLevers.SpreadShots(lv, shots);
            Assert.Equal(new[] { 5.0, 3, 2, 1, 0.5 }, shots);
        }

        var boost = new TacticLevers { DriveAndShoot = 2, PickAndRoll = -1 };
        var y = (double[])w.Clone();
        TacticLevers.ApplyPossession(boost, y);
        Assert.Equal(w.Sum(), y.Sum(), 9);
        Assert.Equal(new[] { -0.8, -0.4, 0, 0.4, 0.8 }, Enumerable.Range(-2, 5).Select(s => Math.Round(TacticLevers.Tilt(s), 9)));

        // Ball movement Strong spreads the shots; Heavy cut narrows them toward the go-to man.
        var spread = new[] { 5.0, 3, 2, 1, 0.5 };
        TacticLevers.SpreadShots(new TacticLevers { BallMovement = 2 }, spread);
        Assert.True(spread[4] / spread[0] > 0.1);
        var narrow = new[] { 5.0, 3, 2, 1, 0.5 };
        TacticLevers.SpreadShots(new TacticLevers { BallMovement = -2 }, narrow);
        Assert.True(narrow[4] / narrow[0] < 0.1);
    }

    [Fact]
    public void Normal_levers_play_the_same_game_and_each_row_moves_its_play()
    {
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var a = lg.Teams[3]; var b = lg.Teams[7];
        var sim = new GameSimulator();
        string Line(GameResult r) => $"{r.Home.Points}-{r.Away.Points} {string.Join(",", r.Home.Lines.Select(l => $"{l.Points}/{l.Assists}"))} {string.Join(",", r.Away.Lines.Select(l => l.FGA))}";

        a.Tactic = new Tactic(); b.Tactic = new Tactic();
        var plain = Line(sim.Simulate(a, b, lg.Rules, 4242));
        a.Tactic = new Tactic { Levers = new TacticLevers() }; b.Tactic = new Tactic();   // all Normal but not null: the same draws. (Run 565: both benches start over; the other one had changed its plan in the first game.)
        Assert.Equal(plain, Line(sim.Simulate(a, b, lg.Rules, 4242)));

        // Over 40 games: the share of shots (or, for Ball movement, of assisted makes) each row is about.
        double Measure(TacticLevers? lv, Func<TeamBox, (double part, double all)> what)
        {
            a.Tactic = new Tactic { Levers = lv };
            double part = 0, all = 0;
            for (int i = 0; i < 40; i++)
            {
                var r = sim.Simulate(a, b, lg.Rules, (ulong)(7100 + i));
                var (x, y) = what(r.Home); part += x; all += y;
            }
            return part / all;
        }
        Func<TeamBox, (double, double)> Zones(params ShotZone[] zs) =>
            box => (box.Lines.Sum(l => zs.Sum(z => l.ZoneAttempts[(int)z])), box.Lines.Sum(l => l.ZoneAttempts.Sum()));
        var assisted = new Func<TeamBox, (double, double)>(box => (box.Lines.Sum(l => l.Assists), box.Lines.Sum(l => l.FGM)));

        var cases = new (string name, Action<TacticLevers, int> set, Func<TeamBox, (double, double)> what)[]
        {
            ("Catch & shoot", (l, s) => l.CatchAndShoot = s, Zones(ShotZone.CornerThree, ShotZone.AboveBreakThree)),
            ("Pull-ups", (l, s) => l.PullUp = s, Zones(ShotZone.ShortMid, ShotZone.LongMid)),
            ("Post-ups", (l, s) => l.PostUp = s, Zones(ShotZone.Rim)),
            ("Drive & pass", (l, s) => l.DriveAndPass = s, Zones(ShotZone.CornerThree)),
            ("Drive & shoot", (l, s) => l.DriveAndShoot = s, Zones(ShotZone.Rim)),
            ("Ball movement", (l, s) => l.BallMovement = s, assisted),
            ("Pick & roll", (l, s) => l.PickAndRoll = s, Zones(ShotZone.Rim)),
        };
        foreach (var (name, set, what) in cases)
        {
            var cut = new TacticLevers(); set(cut, -2);
            var boost = new TacticLevers(); set(boost, 2);
            double lo = Measure(cut, what), mid = Measure(null, what), hi = Measure(boost, what);
            _out.WriteLine($"{name}: {lo:P1} / {mid:P1} / {hi:P1}");
            Assert.True(lo < mid && mid < hi, $"{name}: {lo:P1} < {mid:P1} < {hi:P1}");
        }

        // Review (PR #406): stacked rows never make every make assisted (the share is capped off Normal).
        var stacked = new TacticLevers { CatchAndShoot = 2, DriveAndPass = 2, BallMovement = 2 };
        Assert.True(Measure(stacked, assisted) < 0.97);
    }

    [Fact]
    public void The_halftime_and_late_game_copies_keep_the_levers()
    {
        // Run 330's review: the engine's own copies (the halftime read and a late-game preset) must play the base's levers.
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var team = lg.Teams[0];
        team.Tactic = new Tactic { System = OffensiveSystem.Balanced };
        team.Tactic.SetLever(PossessionLever.DriveAndShoot, 2);
        team.Tactic.SetLever(LocationLever.Corner3, -1);
        team.Tactic.SetPickAndRoll(1);
        team.Tactic.SetAssignment(team.Roster[0].Id, DefAssignment.Shooter);

        var half = GameSimulator.GameState.HalftimeTactic(team.Tactic, OffensiveSystem.Motion, DefensiveScheme.Zone23);
        Assert.Equal(OffensiveSystem.Motion, half.System);
        Assert.Same(team.Tactic.Levers, half.Levers);
        Assert.Same(team.Tactic.Assignments, half.Assignments);

        var side = new GameSimulator.Side(team, new TeamBox { Team = team }, new Rng(1), EngineConfig.Default, isHome: true, date: null);
        var preset = new TacticPreset { Name = "close", System = OffensiveSystem.Isolation, Scheme = DefensiveScheme.SwitchEverything };
        var clutch = side.ClutchTactic(preset);
        Assert.Equal(OffensiveSystem.Isolation, clutch.System);
        Assert.Same(team.Tactic.Levers, clutch.Levers);
        Assert.Equal(2, clutch.Lever(PossessionLever.DriveAndShoot));
        Assert.Equal(1, clutch.PickAndRollStep);

        // After a halftime switch, the late-game copy is built from the adjusted tactic and still keeps the levers.
        side.Adjusted = half;
        Assert.Same(team.Tactic.Levers, side.ClutchTactic(preset).Levers);
    }
}
