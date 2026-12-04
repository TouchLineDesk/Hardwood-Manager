using Hardwood.Core.Model;

namespace Hardwood.Core.International;

/// <summary>
/// N1 (run 323, `claude/national-team-manager-plan.md`): the national team you manage, kept like a club's: its tactic, its
/// rotation (starters and minutes) and its captains. Saved in <see cref="NationalCoaching.Setup"/>, an optional field, so an
/// older save (or a coach who never opened it) has none and plays exactly as before: the federation's default tactic, no
/// depth chart. Every game your nation plays (the windows live or by your assistant, and every summer tournament) is dressed
/// with it (<see cref="Dress"/>); the AI's nations never are.
/// </summary>
public sealed class NationalSetup
{
    public Tactic Tactic { get; set; } = new();
    public DepthChart? Depth { get; set; }
    public List<int> Captains { get; set; } = new();

    /// <summary>A saved rotation still used for a game must give minutes to at least this many of the day's twelve (a squad
    /// that changed a lot since leaves it to the engine, as #N-e's "new players fill in by ability").</summary>
    public const int MinPlayed = 8;

    /// <summary>Put the setup on a side built for one game. The tactic and depth chart are copies (a game's own halftime or
    /// late-game changes never reach the saved ones), with anyone not in today's twelve left out; a depth chart that no longer
    /// names five starters from the twelve is dropped, so the engine picks the five as it does for every other nation.</summary>
    public static void Dress(Team side, NationalSetup? setup)
    {
        if (setup == null) return;
        var ids = side.Roster.Select(p => p.Id).ToHashSet();
        var tactic = Clone(setup.Tactic) ?? new Tactic();
        foreach (var id in tactic.Roles.Keys.Where(k => !ids.Contains(k)).ToList()) tactic.Roles.Remove(id);
        if (tactic.StarStopperId is { } stopper && !ids.Contains(stopper)) tactic.StarStopperId = null;
        side.Tactic = tactic;
        side.DepthChart = null;
        if (setup.Depth is { } d)
        {
            var starters = d.Starters.Where(ids.Contains).Distinct().ToList();
            int played = d.MinutesTargets.Count(kv => ids.Contains(kv.Key) && kv.Value > 0);
            if (starters.Count == 5 && played >= MinPlayed)
                side.DepthChart = new DepthChart
                {
                    Starters = starters,
                    MinutesTargets = d.MinutesTargets.Where(kv => ids.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value),
                };
        }
        side.CaptainIds.Clear();
        foreach (var c in setup.Captains.Where(ids.Contains)) side.CaptainIds.Add(c);
    }

    /// <summary>A deep copy through the save's own JSON, so the copy is exactly what a reload would give.</summary>
    internal static T? Clone<T>(T value) => Persistence.SaveFile.FromJson<T>(Persistence.SaveFile.ToJson(value));
}
