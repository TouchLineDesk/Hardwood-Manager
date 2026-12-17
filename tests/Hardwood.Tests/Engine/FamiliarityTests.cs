using System.Text.Json;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.Engine;

/// <summary>K52 (run 463, Danny's `danny-choices-dec16`): manual tactics always lost to auto (TacticsLab: every fixed
/// offence 8–18 points of win % behind, four critic reviews running), because the assistant re-plans for every opponent
/// and a fixed plan is read from film after three games. Now a side learns the plan it runs (familiarity, as in Football
/// Manager), and "keep my system, adjust per opponent" keeps a coach's system and scheme while his assistant sets the
/// star matchup per opponent.</summary>
public sealed class FamiliarityTests
{
    [Fact]
    public void A_plan_run_twenty_games_running_is_fluid_and_the_others_fade()
    {
        var t = new Tactic { Auto = false, System = OffensiveSystem.Motion, Scheme = DefensiveScheme.Zone23 };
        Assert.Null(t.SystemFamiliarity);
        Assert.Equal(Familiarity.OffCentre, Familiarity.Of(t, OffensiveSystem.Motion));
        Assert.Equal(Familiarity.DefCentre, Familiarity.Of(t, DefensiveScheme.Zone23));
        Assert.Equal(0, Familiarity.Logit(t, t.System, new Tactic(), DefensiveScheme.Man, EngineConfig.Default), 12);

        for (int i = 0; i < 20; i++) CoachAi.Remember(new Team { Tactic = t, City = "", Name = "", Abbreviation = "", Division = "" });
        Assert.True(Familiarity.Of(t, OffensiveSystem.Motion) >= 0.85, $"motion {Familiarity.Of(t, OffensiveSystem.Motion)}");
        Assert.True(Familiarity.Of(t, DefensiveScheme.Zone23) >= 0.85);
        Assert.True(Familiarity.Of(t, OffensiveSystem.Isolation) < 0.1);
        Assert.Equal("Fluid", Familiarity.Word(Familiarity.Of(t, OffensiveSystem.Motion)));
        Assert.Equal(0, Familiarity.GamesTo(Familiarity.Of(t, OffensiveSystem.Motion)));
        Assert.Equal(19, Familiarity.GamesTo(0));   // a plan they never ran: about 19 games to fluid

        // The engine reads it as a shot logit: the familiar offence gains, a familiar defence takes it back.
        var stranger = new Tactic();
        double off = Familiarity.Logit(t, OffensiveSystem.Motion, stranger, DefensiveScheme.Man, EngineConfig.Default);
        double def = Familiarity.Logit(stranger, OffensiveSystem.Balanced, t, DefensiveScheme.Zone23, EngineConfig.Default);
        Assert.True(off > 0.02 && def < -0.02, $"{off} {def}");
        // Switching to a plan they've stopped running costs them.
        Assert.True(Familiarity.Logit(t, OffensiveSystem.Isolation, stranger, DefensiveScheme.Man, EngineConfig.Default) < -0.03);
    }

    [Fact]
    public void Familiarity_is_saved_only_once_there_is_some_and_round_trips()
    {
        var t = new Tactic();
        var json = SaveFile.ToJson(t);
        Assert.DoesNotContain("Familiarity", json);
        Assert.DoesNotContain("KeepSystem", json);

        Familiarity.Record(t);
        t.KeepSystem = true;
        var back = SaveFile.FromJson<Tactic>(SaveFile.ToJson(t))!;
        Assert.Equal(t.SystemFamiliarity, back.SystemFamiliarity);
        Assert.Equal(t.SchemeFamiliarity, back.SchemeFamiliarity);
        Assert.True(back.KeepSystem);
        Assert.Equal(Enum.GetValues<OffensiveSystem>().Length, back.SystemFamiliarity!.Length);
        // A projection's copy carries it, so "what if" plays the side's real familiarity.
        Assert.Equal(t.SystemFamiliarity, TacticProjection.Clone(t).SystemFamiliarity);
        Assert.Contains("SystemFamiliarity", JsonSerializer.Serialize(t));
    }

    [Fact]
    public void Keep_my_system_keeps_the_plan_all_game_and_the_assistant_sets_the_star_matchup()
    {
        var lg = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var ranked = lg.Teams.OrderBy(x => QuickSim.Strength(x)).ToList();
        var a = ranked[15]; var b = ranked[14];
        a.Tactic = new Tactic { Auto = false, KeepSystem = true, HalftimeAdjust = true, System = OffensiveSystem.Isolation, Scheme = DefensiveScheme.Drop };
        b.Tactic = new Tactic();

        Assert.Equal((OffensiveSystem.Isolation, DefensiveScheme.Drop), CoachAi.PlanFor(a, b, null));
        var (_, _, stopper, dbl) = CoachAi.HisCall(a, b, null);
        var sim = new GameSimulator();
        int switched = 0;
        for (int i = 0; i < 6; i++)
        {
            var r = sim.Simulate(a, b, lg.Rules, (ulong)(700 + i), keepLog: true);
            Assert.Equal(OffensiveSystem.Isolation, a.Tactic.System);
            Assert.Equal(DefensiveScheme.Drop, a.Tactic.Scheme);
            switched += r.PlayLog.Count(l => l.Contains($"{a.Abbreviation} switch to"));
        }
        Assert.Equal(0, switched);   // no halftime switch while he keeps his system
        Assert.Equal(stopper, a.Tactic.StarStopperId);   // the assistant's star call for this opponent
        Assert.Equal(dbl, a.Tactic.DoubleStar);
        Assert.True(Familiarity.Of(a.Tactic, OffensiveSystem.Isolation) > Familiarity.OffCentre);

        // Without it, a manual coach's star matchup is his own and the halftime read can switch.
        a.Tactic.KeepSystem = false; a.Tactic.StarStopperId = null;
        CoachAi.Prepare(a, b, null);
        Assert.Null(a.Tactic.StarStopperId);
    }
}
