using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// S3 (run 504; Danny, Dec 21: "Fatigue needs to be a mechanic throughout the game"). Players tired only inside a game; now a
/// night's minutes leave tiredness that carries to the next game and goes with days off. A tired man starts below full energy
/// and can't get back above it on the bench (<see cref="EnergyCeiling"/>): he shoots and defends a little worse and the bench
/// sits him sooner. He is likelier to get hurt (<see cref="InjuryFactor"/>), a computer coach rests him on the second
/// night of a back-to-back rather than at random (<c>Lineups.Sits</c>), and a quick result counts it (<see cref="QuickDrag"/>).
/// Every game with a date counts: the full engine (yours, the NBA, the pyramid, cups, playoffs, college games played in full)
/// and the quick results (leagues abroad, college, cup ties). The state is two numbers on the player (the tiredness after his
/// last game and that game's date), saved in the people store; recovery is worked out from the date, so nothing runs daily.
/// No random numbers are drawn.
/// </summary>
public static class Tiredness
{
    /// <summary>His tiredness on <paramref name="on"/> (0 fresh; a heavy back-to-back about 0.1–0.15; packed weeks more).</summary>
    public static double At(Player p, DateOnly on, EngineConfig cfg)
    {
        if (!cfg.TirednessCarries || p.TiredOn is not { } last) return 0;
        int days = on.DayNumber - last.DayNumber;
        // Run 504's CI: the day of his last game again (a replay, or a page asking about tonight) reads what he carried
        // into that game, so a replayed game plays the same; a game before it (out of date order) starts fresh.
        if (days == 0) return p.TiredTip;
        if (days < 0 || p.Tired <= 0) return 0;
        return Math.Max(0, p.Tired - days * RecoveryPerDay(p, on, cfg));
    }

    /// <summary>What a full day off takes away for this man: natural fitness helps, age slows it.</summary>
    public static double RecoveryPerDay(Player p, DateOnly on, EngineConfig cfg)
    {
        double fit = 0.8 + p.Attributes[Attr.NaturalFitness] / 20.0 * 0.4;   // 1 → 0.82, 10 → 1.0, 20 → 1.2
        int age = p.Age(on);
        double ageF = age >= 35 ? 0.7 : age >= 32 ? 0.85 : 1.0;
        return cfg.TiredRecoverPerDay * fit * ageF;
    }

    /// <summary>The tiredness one night adds: minutes against three-quarters of the game, by stamina.</summary>
    public static double Load(Player p, double minutes, int gameMinutes, EngineConfig cfg)
    {
        if (minutes <= 0) return 0;
        double share = minutes / (Math.Max(1, gameMinutes) * 0.75);
        double stamina = 1.3 - p.Attributes[Attr.Stamina] / 20.0 * 0.6;    // 20 → 0.7, 10 → 1.0, 1 → 1.27
        return cfg.TiredPerGame * share * stamina;
    }

    /// <summary>After a game on <paramref name="on"/>: what was left from before plus tonight's load. Call once per game, after
    /// the injuries are rolled (they read tonight's tiredness at tip-off).</summary>
    public static void AfterGame(Player p, double minutes, int gameMinutes, DateOnly on, EngineConfig cfg)
    {
        if (!cfg.TirednessCarries) return;
        if (p.TiredOn is { } last && on < last) return;   // out of date order: never moves the date back or piles up
        double before = At(p, on, cfg);                    // the same day again: what he carried into that game
        double load = Load(p, minutes, gameMinutes, cfg);
        if (load <= 0 && before <= 0 && p.TiredOn == null) return;
        p.TiredTip = Math.Round(before, 4);
        p.Tired = Math.Round(Math.Min(1.0, before + load), 4);   // rounded so a save keeps them exactly
        p.TiredOn = on;
    }

    /// <summary>The most energy he has tonight (1 when fresh).</summary>
    public static double EnergyCeiling(Player p, DateOnly? on, EngineConfig cfg) =>
        on is { } d ? 1.0 - Math.Min(cfg.TiredEnergyCap, At(p, d, cfg)) : 1.0;

    /// <summary>His injury chance tonight against a fresh man's.</summary>
    public static double InjuryFactor(Player p, DateOnly on, EngineConfig cfg) => InjuryFactor(At(p, on, cfg), cfg);

    /// <summary>The same at a tiredness already read.</summary>
    public static double InjuryFactor(double tiredness, EngineConfig cfg) => 1.0 + cfg.TiredInjuryWeight * tiredness;

    /// <summary>The strength points a team's tiredness costs a quick result: the same top-eight weights as
    /// <c>QuickSim.Strength</c>, each man's ability times his tiredness times <see cref="EngineConfig.QuickTiredScale"/>.</summary>
    public static double QuickDrag(IReadOnlyList<Player> bestEight, IReadOnlyList<double> weights, DateOnly on, EngineConfig cfg)
    {
        if (!cfg.TirednessCarries) return 0;
        double drag = 0;
        for (int i = 0; i < bestEight.Count && i < weights.Count; i++)
            drag += weights[i] * bestEight[i].CurrentAbility * Math.Min(cfg.TiredEnergyCap, At(bestEight[i], on, cfg)) * cfg.QuickTiredScale;
        return drag;
    }

    /// <summary>S3 part 3 (run 506): a summer tournament (the World Cup, the Olympics, a continental championship, a U23 or youth
    /// event) starts its players fresh. It comes weeks after the club seasons end, so this is what they would carry anyway; and
    /// because the tournament is played again from its start whenever the national coach's next game is looked up, starting
    /// from fresh makes every replay play the same (a replay never meets its own later games' tiredness).</summary>
    public static void StartFresh(IEnumerable<Player> players)
    {
        foreach (var p in players) { p.Tired = 0; p.TiredTip = 0; p.TiredOn = null; }
    }

    /// <summary>The plain word for a tiredness (for the pages): fresh, a little tired, tired, worn out.</summary>
    public static string Word(double t) => t < 0.03 ? "Fresh" : t < 0.08 ? "A little tired" : t < 0.14 ? "Tired" : "Worn out";
}
