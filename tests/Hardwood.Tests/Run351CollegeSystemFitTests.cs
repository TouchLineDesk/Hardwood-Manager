using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 351 (run 348's finding): offensive-system fits are measured against college rotations in a college game.
/// Against the pros' centres every college rotation fit every system but Balanced at 0, so every college bench ran
/// Balanced, the Tactics page read 0 for every system, and a college coach who picked a system paid the worst fit's
/// price on every shot. The pros are unchanged.
/// </summary>
public class Run351CollegeSystemFitTests
{
    private readonly ITestOutputHelper _out;
    public Run351CollegeSystemFitTests(ITestOutputHelper output) => _out = output;

    private static readonly OffensiveSystem[] NonBalanced = Enum.GetValues<OffensiveSystem>().Where(s => s != OffensiveSystem.Balanced).ToArray();

    private static CollegeWorld NewWorld(ulong seed)
    {
        var rng = new Rng(seed);
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        return CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1));
    }

    [Fact]
    public void College_rotations_fit_systems_around_the_middle_not_at_zero()
    {
        var c = NewWorld(31);
        var rots = c.Programs.Select(t => (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null)).ToList();
        foreach (var s in NonBalanced)
        {
            double pro = rots.Average(r => Systems.Fit(s, r));            // the pros' scale: what the page showed before
            double col = rots.Average(r => Systems.Fit(s, r, college: true));
            int perfect = rots.Count(r => Systems.Fit(s, r, true) >= 0.999), zero = rots.Count(r => Systems.Fit(s, r, true) <= 0.001);
            _out.WriteLine($"{s}: pros' scale {pro:0.00} → college {col:0.00} (0: {zero}, 1: {perfect} of {rots.Count})");
            Assert.True(pro < 0.1, $"{s} read about 0 on the pros' scale ({pro:0.00})");
            Assert.InRange(col, 0.4, 0.6);
            Assert.True(zero < rots.Count / 10 && perfect < rots.Count / 10, $"{s}: the spread is 4 SD, so few rotations sit at either end");
        }
    }

    [Fact]
    public void The_pros_are_measured_as_before()
    {
        var lg = RealWorldData.NewWorld(31).League;
        foreach (var t in lg.Teams)
        {
            var rot = CoachAi.Rotation(t, null);
            // The pros' centres and spreads as they were before run 351 (review L3: checked against the numbers, not the default argument).
            double[] c0 = { 0, 16.26, 12.81, 15.79, 12.85, 15.39 }, s0 = { 1, 3.7, 2.5, 3.9, 3.1, 4.3 };
            foreach (var s in Enum.GetValues<OffensiveSystem>())
                Assert.Equal(s == OffensiveSystem.Balanced ? 0.5 : Math.Clamp(0.5 + (Systems.Raw(s, rot) - c0[(int)s]) / s0[(int)s], 0, 1), Systems.Fit(s, rot), 12);
            Assert.Equal(CoachAi.RankSystems(rot), CoachAi.RankSystems(rot, null, college: false));
        }
        var a = lg.Teams[0].Tactic; var b = lg.Teams[1].Tactic;
        var five = CoachAi.Rotation(lg.Teams[0], null).Take(5).ToList(); var five2 = CoachAi.Rotation(lg.Teams[1], null).Take(5).ToList();
        a.System = OffensiveSystem.PickAndRoll;
        double expected = EngineConfig.Default.MatchupLogit * Tactics.Matchup(a.System, b.Scheme) + EngineConfig.Default.SystemFitLogit * (Systems.Fit(a.System, five) - 0.5)
                          - (b.Scheme == DefensiveScheme.Man ? 0 : EngineConfig.Default.SchemeFitLogit * (Systems.Fit(b.Scheme, five2) - 0.5));
        Assert.Equal(expected, Tactics.FitLogit(a, b, five, five2, EngineConfig.Default), 12);
    }

    [Fact]
    public void College_benches_run_a_mix_of_systems_not_only_balanced()
    {
        var c = NewWorld(31);
        var picks = c.Programs.Select(t => CoachAi.BestSystem(CoachAi.Rotation(t, null), null, college: true)).ToList();
        double Share(OffensiveSystem s) => picks.Count(x => x == s) / (double)picks.Count;
        _out.WriteLine(string.Join(" · ", Enum.GetValues<OffensiveSystem>().Select(s => $"{s} {Share(s):P0}")));
        var before = c.Programs.Select(t => CoachAi.BestSystem(CoachAi.Rotation(t, null))).ToList();
        Assert.All(before, s => Assert.Equal(OffensiveSystem.Balanced, s));   // the finding: on the pros' scale only Balanced
        Assert.True(Share(OffensiveSystem.Balanced) < 0.6, "most programs suit some system better than the baseline");
        Assert.True(NonBalanced.Count(s => Share(s) >= 0.03) >= 4, "every system is somebody's");
    }

    [Fact]
    public void In_a_college_game_a_system_fit_counts_a_fifth_of_a_pro_fit()
    {
        var c = NewWorld(77);
        var ranked = c.Programs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ToList();
        var five = CoachAi.Rotation(ranked[10], null).Take(5).ToList();
        var opp = CoachAi.Rotation(ranked[100], null).Take(5).ToList();
        var def = new Tactic { Scheme = DefensiveScheme.Man };
        foreach (var s in NonBalanced)
        {
            var off = new Tactic { System = s };
            double l = Tactics.FitLogit(off, def, five, opp, EngineConfig.Default, college: true) - Tactics.Matchup(s, def.Scheme);
            Assert.Equal(EngineConfig.Default.SystemFitLogit * Tactics.CollegeSystemFitScale * (Systems.Fit(s, five, true) - 0.5), l, 12);
            Assert.True(Math.Abs(l) <= EngineConfig.Default.SystemFitLogit * 0.5 * Tactics.CollegeSystemFitScale + 1e-12);
        }
        // Balanced is still the baseline: no fit term at all.
        Assert.Equal(Tactics.Matchup(OffensiveSystem.Balanced, def.Scheme),
            Tactics.FitLogit(new Tactic { System = OffensiveSystem.Balanced }, def, five, opp, EngineConfig.Default, college: true), 12);
    }

    [Fact]
    public void The_page_and_the_guide_read_the_college_scale()
    {
        var c = NewWorld(31);
        var best = c.Programs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).First();
        var rot = CoachAi.Rotation(best, null);
        var reasons = Systems.Reasons(OffensiveSystem.PickAndRoll, rot, college: true);
        Assert.NotEmpty(reasons);
        Assert.Contains(reasons, r => r.Effect > 0);   // the best program is better than an average college rotation at something
        var guide = string.Join(" ", TacticsGuide.HowItWorks(true, null).SelectMany(s => s.Lines));
        Assert.DoesNotContain("pros' scale", guide);
        Assert.True(TacticsGuide.SystemFitSwing(null, college: true) < TacticsGuide.SystemFitSwing());
    }
    /// <summary>The A/B (paired: same opponent, same seeds, no date so no injuries): a college program running the system
    /// its rotation suits best against running Balanced. Before run 351 the same pick cost the worst fit's price on every
    /// shot (−0.04 logit, about −1 point of shooting); now it is worth what the fit (at a fifth) and the matchup say.</summary>
    [Fact]
    public void A_college_programs_best_system_is_no_longer_a_penalty()
    {
        var c = NewWorld(77);
        var ranked = c.Programs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ToList();
        var us = ranked[30]; var them = ranked[60];
        us.Tactic.Auto = false; them.Tactic.Auto = false;
        us.Tactic.HalftimeAdjust = false; them.Tactic.HalftimeAdjust = false;   // review M2: each arm plays its system all game
        them.Tactic.System = OffensiveSystem.Balanced; them.Tactic.Scheme = DefensiveScheme.Man;
        us.Tactic.Scheme = DefensiveScheme.Man;
        var rot = CoachAi.Rotation(us, null);
        var best = CoachAi.RankSystems(rot, DefensiveScheme.Man, college: true).First(s => s != OffensiveSystem.Balanced);
        int games = int.TryParse(Environment.GetEnvironmentVariable("HW_AB_GAMES"), out var n) ? n : 200;
        var sim = new GameSimulator();
        double Net(OffensiveSystem s)
        {
            us.Tactic.System = s;
            double pts = 0, poss = 0;
            for (int i = 0; i < games; i++)
            {
                var r = sim.Simulate(us, them, Rules.College, (ulong)(5100 + i));
                pts += r.Home.Points - r.Away.Points; poss += r.Home.Possessions;
            }
            return 100 * pts / poss;
        }
        double balanced = Net(OffensiveSystem.Balanced), withBest = Net(best);
        _out.WriteLine($"{us.Name} (fit {Systems.Fit(best, rot, true):0.00} for {best}) v {them.Name}, {games} games: Balanced {balanced:+0.00;-0.00} per 100, {best} {withBest:+0.00;-0.00} per 100");
        Assert.InRange(withBest - balanced, -1.0, 2.0);
        // The engine's own term: what the pick is worth on every shot now (at most a fifth of the pros' ±0.08 logit, and
        // positive for a best fit), where before run 351 it was the full −0.08 × 0.5 = −0.04.
        var five = rot.Take(5).ToList(); var theirs = CoachAi.Rotation(them, null).Take(5).ToList();
        double term = Tactics.FitLogit(new Tactic { System = best }, them.Tactic, five, theirs, EngineConfig.Default, college: true) - Tactics.Matchup(best, them.Tactic.Scheme);
        Assert.True(term > -0.004, $"the best system's fit term {term:0.0000}");
    }
}
