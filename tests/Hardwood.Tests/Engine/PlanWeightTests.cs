using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>D82 B (approved by Danny, #1611): a plan was worth about 1 net point per 100 in the pros (the best plan over
/// Balanced/man-to-man, `hardwood planrange`), so a weak assistant's misses and a coach's choice of system cost almost
/// nothing. System fit, scheme fit and the matchup now count twice what they did in the pros. The matchup table and the
/// fits keep their relative values, so every bench, label and suggestion picks as before; only the stakes moved. College
/// keeps its old weights until its own plan weighting (run 351's review M1) is fixed.</summary>
public sealed class PlanWeightTests
{
    private readonly ITestOutputHelper _out;
    public PlanWeightTests(ITestOutputHelper output) => _out = output;

    private static readonly OffensiveSystem[] Systems_ = Enum.GetValues<OffensiveSystem>();

    [Fact]
    public void The_pros_count_fit_and_the_matchup_twice_and_college_keeps_its_old_weights()
    {
        var cfg = EngineConfig.Default;
        Assert.Equal(0.32, cfg.SystemFitLogit, 9);
        Assert.Equal(0.32, cfg.SchemeFitLogit, 9);
        Assert.Equal(2.0, cfg.MatchupLogit, 9);
        Assert.Equal(1.0, cfg.CollegeMatchupLogit, 9);
        // College: the same 0.032 logit per unit of fit as before (0.16 × 0.2).
        Assert.Equal(0.16 * 0.2, cfg.SystemFitLogit * Tactics.CollegeSystemFitScale, 12);
        Assert.Equal(0.16 * 0.2, cfg.SchemeFitLogit * Tactics.CollegeSchemeFitScale, 12);
    }

    [Fact]
    public void The_shot_logit_is_the_old_sum_doubled_in_the_pros_and_unchanged_in_college()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var teams = s.League.Teams;
        var five = CoachAi.Rotation(teams[0], null).Take(5).ToList();
        var five2 = CoachAi.Rotation(teams[1], null).Take(5).ToList();
        var old = new EngineConfig { SystemFitLogit = 0.16, SchemeFitLogit = 0.16, MatchupLogit = 1.0 };
        foreach (var sys in Systems_)
            foreach (var sch in Tactics.Schemes(false))
            {
                var off = new Tactic { System = sys }; var def = new Tactic { Scheme = sch };
                double now = Tactics.FitLogit(off, def, five, five2, EngineConfig.Default);
                Assert.Equal(2 * Tactics.FitLogit(off, def, five, five2, old), now, 12);
            }
        // College reads its own scales: identical to the pre-D82 numbers (fit 0.16 × 0.2, matchup × 1).
        foreach (var sys in Systems_)
            foreach (var sch in Tactics.Schemes(true))
            {
                var off = new Tactic { System = sys }; var def = new Tactic { Scheme = sch };
                double expected = Tactics.Matchup(sys, sch)
                    + (sys == OffensiveSystem.Balanced ? 0 : 0.16 * 0.2 * (Systems.Fit(sys, five, true) - 0.5))
                    - (sch == DefensiveScheme.Man ? 0 : 0.16 * 0.2 * (Systems.Fit(sch, five2, true) - 0.5));
                Assert.Equal(expected, Tactics.FitLogit(off, def, five, five2, EngineConfig.Default, college: true), 12);
            }
    }

    [Fact]
    public void The_guide_quotes_the_doubled_stakes()
    {
        var pro = TacticsGuide.HowItWorks(false, null).SelectMany(x => x.Lines).ToList();
        Assert.Contains(pro, l => l.Contains("worth up to about 4 points of shooting percentage"));
        Assert.Contains(pro, l => l.Contains("Matchup: some systems beat some schemes, worth up to about 3 points."));
        var college = TacticsGuide.HowItWorks(true, null).SelectMany(x => x.Lines).ToList();
        Assert.Contains(college, l => l.Contains("Matchup: some systems beat some schemes, worth up to about 1.5 points."));
    }

    /// <summary>A small paired A/B (copies with no date, the same game seeds): with the pros' doubled weights the computer
    /// coach's best plan beats its worst by clearly more than under the old weights. `hardwood planrange` is the full measure
    /// (run 403: best over worst 3.4 → about 6 net points per 100, seed 2026).</summary>
    [Fact]
    public void A_good_plan_is_worth_more_than_it_was()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var teams = s.League.Teams.ToList();
        var old = new EngineConfig { SystemFitLogit = 0.16, SchemeFitLogit = 0.16, MatchupLogit = 1.0 };
        double Gap(EngineConfig cfg)
        {
            double sum = 0; int n = 0;
            for (int i = 0; i < 8; i++)
            {
                var us = teams[i * 4]; var opp = teams[(i * 4 + 7) % teams.Count];
                var rot = CoachAi.Rotation(us, null);
                var (theirSys, theirSch) = CoachAi.PlanFor(opp, us, null);
                var best = CoachAi.PlanFor(us, opp, null);
                var worst = (CoachAi.RankSystems(rot, theirSch)[^1], CoachAi.RankSchemes(rot, theirSys)[^1]);
                double Net(OffensiveSystem sys, DefensiveScheme sch)
                {
                    var t = TacticProjection.Clone(us.Tactic);
                    t.Auto = false; t.AssistantPlans = false; t.HalftimeAdjust = false; t.System = sys; t.Scheme = sch;
                    t.Roles.Clear(); t.StarStopperId = null; t.DoubleStar = false; t.Matchups = null; t.Assignments = null;
                    var l = TacticProjection.Project(us, t, opp, s.League.Rules, null, 30, cfg)!;
                    return l.ScoredPer100 - l.AllowedPer100;
                }
                sum += Net(best.system, best.scheme) - Net(worst.Item1, worst.Item2); n++;
            }
            return sum / n;
        }
        double before = Gap(old), after = Gap(EngineConfig.Default);
        _out.WriteLine($"best - worst net per 100: old weights {before:0.00}, D82 B {after:0.00}");
        Assert.True(after > before + 1.0, $"{before:0.00} → {after:0.00}");
    }
}
