using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// K52 (run 463, Danny's `danny-choices-dec16`): tactical familiarity, as in Football Manager. A side gets better at a
/// system or scheme by running it: each game's tip-off plan moves every option's familiarity a step (<see cref="Learn"/>)
/// toward 1 for the one it ran and toward 0 for the rest, so a coach who sticks with one system reaches about 0.9 in
/// 20 games, and a bench that changes plan every night spreads its familiarity across several.
/// <para>The engine reads it as a shot logit on top of the plan's fit and matchup (<see cref="Logit"/>): the offence's
/// familiarity with its system above the league's usual (<see cref="OffCentre"/>), less the defence's with its scheme
/// above <see cref="DefCentre"/>. The centres are what a computer bench's own plan reaches in a season of re-planning
/// (measured with `TacticsLab familiar`), so the league's shooting doesn't move; a side with no history (a new world,
/// an older save) reads the centre for everything and plays exactly as before.</para>
/// <para>N1 (run 577): every pro game, 48 or 40 minutes; not college. The centres hold abroad: `TacticsLab familiar --league`
/// gave 0.585 / 0.583 in the EuroLeague and 0.59 / 0.56 on average over nine leagues, worth under 0.1 points per 100 trips.
/// Your national team keeps what it learned (<see cref="Keep"/>); every other nation plays at the centre.</para>
/// </summary>
public static class Familiarity
{
    /// <summary>The step a game moves familiarity toward what was run (an exponential average over about ten games).</summary>
    public const double Learn = 0.1;

    /// <summary>The familiarity a computer bench's played system has on a usual night (it re-plans for every opponent).</summary>
    public const double OffCentre = 0.60;
    /// <summary>The same for its played defensive scheme (fewer schemes, more often the same one).</summary>
    public const double DefCentre = 0.57;

    /// <summary>How familiar the side is with this system (the centre when it has no history).</summary>
    public static double Of(Tactic t, OffensiveSystem s) =>
        t.SystemFamiliarity is { } a && (int)s < a.Length ? a[(int)s] : OffCentre;

    /// <summary>How familiar the side is with this scheme (the centre when it has no history).</summary>
    public static double Of(Tactic t, DefensiveScheme s) =>
        t.SchemeFamiliarity is { } a && (int)s < a.Length ? a[(int)s] : DefCentre;

    /// <summary>Put tonight's tip-off plan into the side's familiarity (called with <see cref="CoachAi.Remember"/>).</summary>
    public static void Record(Tactic t)
    {
        if (t.OneEventOnly) return;
        t.SystemFamiliarity = Step(t.SystemFamiliarity, Enum.GetValues<OffensiveSystem>().Length, (int)t.System, OffCentre);
        t.SchemeFamiliarity = Step(t.SchemeFamiliarity, Enum.GetValues<DefensiveScheme>().Length, (int)t.Scheme, DefCentre);
    }

    /// <summary>N1 (run 577): keep what a side built for one game learned (a national team plays each game on a copy of its
    /// saved plan). Only the familiarity comes back: a change made during the game stays with that game.</summary>
    public static void Keep(Tactic saved, Tactic played)
    {
        if (played.SystemFamiliarity is { } s) saved.SystemFamiliarity = (double[])s.Clone();
        if (played.SchemeFamiliarity is { } d) saved.SchemeFamiliarity = (double[])d.Clone();
    }

    private static double[] Step(double[]? a, int n, int ran, double start)
    {
        if (a == null || a.Length != n) { var b = new double[n]; Array.Fill(b, start); if (a != null) Array.Copy(a, b, Math.Min(a.Length, n)); a = b; }
        for (int i = 0; i < n; i++) a[i] = Math.Round(a[i] + Learn * ((i == ran ? 1 : 0) - a[i]), 4);
        return a;
    }

    /// <summary>The shot logit from both sides' familiarity with what they are running now (a halftime switch to a plan the
    /// side rarely runs costs it).</summary>
    public static double Logit(Tactic offSide, OffensiveSystem system, Tactic defSide, DefensiveScheme scheme, EngineConfig cfg) =>
        cfg.FamiliarityLogit * ((Of(offSide, system) - OffCentre) - (Of(defSide, scheme) - DefCentre));

    /// <summary>A word for the Tactics page: how well the side knows a plan.</summary>
    public static string Word(double f) => f switch
    {
        >= 0.85 => "Fluid",
        >= 0.65 => "Comfortable",
        >= 0.40 => "Learning",
        _ => "Unfamiliar",
    };

    /// <summary>Whole games (from tonight) of running only this option until it reaches <paramref name="target"/>.</summary>
    public static int GamesTo(double now, double target = 0.85)
    {
        if (now >= target) return 0;
        int n = 0;
        while (now < target && n < 100) { now += Learn * (1 - now); n++; }
        return n;
    }
}
