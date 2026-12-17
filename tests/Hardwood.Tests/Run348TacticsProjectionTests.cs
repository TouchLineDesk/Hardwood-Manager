using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 348 (queue item 6, Tactics part 2): the page's projection plays the engine on copies. It must write nothing (the
/// page opens without changing the world), give the same numbers twice, and move when the plan moves.
/// </summary>
public class Run348TacticsProjectionTests
{
    private readonly ITestOutputHelper _out;
    public Run348TacticsProjectionTests(ITestOutputHelper output) => _out = output;

    private static string Snap(Team t) => System.Text.Json.JsonSerializer.Serialize(t.Tactic)
        + string.Join(",", t.Roster.Select(p => $"{p.Id}:{p.Injury?.ReturnDate}:{p.Morale}"));

    [Fact]
    public void Projection_writes_nothing_repeats_and_follows_the_plan()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var team = s.HumanTeam; var next = s.NextMyGame!;
        team.Tactic.Auto = false; team.Tactic.AssistantPlans = false;
        string before = Snap(team) + "|" + Snap(next.Opponent);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var a = TacticProjection.Project(team, team.Tactic, next.Opponent, s.League.Rules, next.Date)!;
        _out.WriteLine($"one projection ({TacticProjection.Games} games): {sw.ElapsedMilliseconds} ms");
        var b = TacticProjection.Project(team, team.Tactic, next.Opponent, s.League.Rules, next.Date)!;
        Assert.Equal(before, Snap(team) + "|" + Snap(next.Opponent));
        Assert.Equal(a.ScoredPer100, b.ScoredPer100); Assert.Equal(a.AllowedPer100, b.AllowedPer100);
        Assert.InRange(a.ScoredPer100, 85, 140); Assert.InRange(a.Possessions, 80, 115);
        Assert.Equal(1.0, a.ZoneShare.Sum(), 6);

        // Spot-up threes Strong and Post-ups cut: more threes than the system default (same seeds).
        var plan = TacticProjection.Clone(team.Tactic);
        plan.SetLever(PossessionLever.CatchAndShoot, 2); plan.SetLever(PossessionLever.PostUp, -2);
        var nudged = TacticProjection.Project(team, plan, next.Opponent, s.League.Rules, next.Date)!;
        var dflt = TacticProjection.Project(team, TacticProjection.SystemDefault(plan), next.Opponent, s.League.Rules, next.Date)!;
        _out.WriteLine($"threes share: default {dflt.ThreeShare:P1}, nudged {nudged.ThreeShare:P1}; net {dflt.Net:+0.0;-0.0} -> {nudged.Net:+0.0;-0.0}");
        Assert.True(nudged.ThreeShare > dflt.ThreeShare + 0.02);
        Assert.Null(TacticProjection.SystemDefault(plan).Levers);
        // Pace: Fast plays more possessions than Normal.
        // Run 465: 24 seeded games carry about a possession of noise between two plans, and a five-point pace step is worth
        // about 2.5 (the other side keeps its own pace), so set the two ends ten apart: slow 94 v fast 104.
        var normal = TacticProjection.Clone(team.Tactic); normal.Pace = Paces.Nba - 5;
        var pn = TacticProjection.Project(team, normal, next.Opponent, s.League.Rules, next.Date)!;
        var fast = TacticProjection.Clone(team.Tactic); fast.Pace = 104;
        var pf = TacticProjection.Project(team, fast, next.Opponent, s.League.Rules, next.Date)!;
        _out.WriteLine($"possessions: plan {a.Possessions:0.0} (pace {team.Tactic.Pace}), slow {pn.Possessions:0.0}, fast {pf.Possessions:0.0}");
        Assert.True(pf.Possessions > pn.Possessions + 1, $"slow {pn.Possessions:0.0} v fast {pf.Possessions:0.0}");
        var mix = TacticProjection.Clone(team.Tactic); mix.System = OffensiveSystem.Balanced; mix.Pace = 104;
        mix.SetLever(PossessionLever.CatchAndShoot, 2); mix.SetPickAndRoll(-1);
        var pm = TacticProjection.Project(team, mix, next.Opponent, s.League.Rules, next.Date)!;
        var dm = TacticProjection.Project(team, TacticProjection.SystemDefault(mix), next.Opponent, s.League.Rules, next.Date)!;
        var lv = TacticProjection.Clone(mix); lv.Pace = 99;
        var nl = TacticProjection.Clone(mix); nl.Levers = null;
        _out.WriteLine($"levers@99 {TacticProjection.Project(team, lv, next.Opponent, s.League.Rules, next.Date)!.Possessions:0.0}, nolevers@104 {TacticProjection.Project(team, nl, next.Opponent, s.League.Rules, next.Date)!.Possessions:0.0}");
        _out.WriteLine($"mix: plan {pm.Possessions:0.0} pace {mix.Pace}, default {dm.Possessions:0.0} pace {TacticProjection.SystemDefault(mix).Pace}; auto {team.Tactic.Auto}");
        Assert.Equal(Paces.Nba, TacticProjection.SystemDefault(plan).Pace);
    }
}
