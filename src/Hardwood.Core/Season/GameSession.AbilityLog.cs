using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 367 (queue item 15, the Player page): what "Ability by season" reads, and when a staff deal ends.</summary>
public sealed partial class GameSession
{
    /// <summary>The season is over: keep the ability of the NBA's players and your own before the summer develops them.</summary>
    private void LogAbility()
    {
        var log = new Dictionary<int, int>();
        foreach (var p in League.Teams.SelectMany(t => t.Roster).Concat(Employed ? HumanTeam.Roster : Enumerable.Empty<Player>())) log[p.Id] = p.CurrentAbility;
        League.AbilityLog[League.Season] = log;
    }

    /// <summary>A player's ability at the end of each season the save kept, then now. Once the finished season is in the log,
    /// "now" belongs to the next one.</summary>
    public List<(int Season, int Ability)> AbilityBySeason(Player p)
    {
        var list = League.AbilityLog.Where(x => x.Value.ContainsKey(p.Id)).OrderBy(x => x.Key).Select(x => (x.Key, x.Value[p.Id])).ToList();
        list.Add((League.AbilityLog.ContainsKey(League.Season) ? League.Season + 1 : League.Season, p.CurrentAbility));
        return list;
    }

    /// <summary>The summer (its year) your staff member's deal ends, or null where staff contracts don't run out: only the
    /// NBA's summer counts them down (<see cref="Offseason"/>), and it does so on the summer's first day.</summary>
    public int? StaffDealEnds(Staff st) => !InNabl ? null : League.Season + Math.Max(1, st.ContractYears) + (StaffSummerDone ? 1 : 0);

    /// <summary>His deal ends with the season being played (or its coming summer).</summary>
    public bool StaffDealEnding(Staff st) => StaffDealEnds(st) == League.Season + 1;

    /// <summary>This summer's staff contracts have been counted down and the new season's year hasn't begun (it begins when the
    /// summer completes, also in a summer held by your nation's tournament).</summary>
    private bool StaffSummerDone => Phase == SessionPhase.Offseason && Offseason is { Phase: not OffseasonPhase.Complete };
}
