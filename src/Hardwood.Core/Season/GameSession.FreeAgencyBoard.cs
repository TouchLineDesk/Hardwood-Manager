using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Run 519 (broadcast package item 5): the free agency tracker's class and board.</summary>
public sealed partial class GameSession
{
    /// <summary>This summer's ten best free agents as the market opened (saved; null before free agency opens, and in saves
    /// from before v0.505.0).</summary>
    internal FreeAgencyClass? FreeAgencyClassBook { get; set; }

    /// <summary>Takes the class just before the market's first moves (the world's, the computer clubs').</summary>
    private void SnapFreeAgencyClass()
    {
        if (Offseason == null) return;
        int year = Offseason.Season + 1;
        if (FreeAgencyClassBook?.Year == year) return;   // once a summer
        var from = new Dictionary<int, Team>();
        foreach (var (p, t) in Offseason.Report.ToFreeAgency) from[p.Id] = t;
        foreach (var (p, t) in World.LeftClub) from.TryAdd(p.Id, t);
        Team? LastClub(Player p) => from.TryGetValue(p.Id, out var t) ? t
            : Stats.TryGetValue(p.Id, out var st) && st.TeamId != 0 ? FindTeam(st.TeamId) : null;
        FreeAgencyClassBook = FreeAgencyTracker.Snap(year, Today, League.FreeAgents.Where(p => p.DraftRightsTeamId == null), LastClub);
    }

    /// <summary>The tracker's board for this summer, or null outside a pro summer whose market has opened.</summary>
    public FreeAgencyTracker.Board? FreeAgencyBoard()
    {
        if (Offseason is not { } o || Phase != SessionPhase.Offseason || o.Phase < OffseasonPhase.FreeAgency) return null;
        if (FreeAgencyClassBook is not { } c || c.Year != o.Season + 1) return null;
        // Review (run 519): one pass over the world for the ten, not a scan per man.
        var ids = c.Entries.Select(e => e.PlayerId).ToHashSet();
        var free = new HashSet<int>(); var retired = new HashSet<int>(); var found = new Dictionary<int, Player>();
        foreach (var p in League.FreeAgents) if (ids.Contains(p.Id)) { free.Add(p.Id); found.TryAdd(p.Id, p); }
        foreach (var p in League.Retired) if (ids.Contains(p.Id)) { retired.Add(p.Id); found.TryAdd(p.Id, p); }
        foreach (var p in League.Teams.SelectMany(t => t.Roster).Concat(World.Players)) if (ids.Contains(p.Id)) found.TryAdd(p.Id, p);
        Team? ClubOf(Player p) => free.Contains(p.Id) || p.TeamId is not { } id ? null : FindTeam(id);
        return FreeAgencyTracker.Read(c, o.Date, id => found.TryGetValue(id, out var p) ? p : AnyPlayer(id), ClubOf, p => retired.Contains(p.Id),
            Employed && !InCollege ? HumanTeam : null, closed: o.Phase == OffseasonPhase.Complete, comingUp: o.IsGoingUp);
    }

    /// <summary>The tracker's money line: your wage room this summer (empty outside a pro club in work).</summary>
    public string FreeAgencyRoomLine()
    {
        if (!Employed || InCollege) return "";
        long budget = MySummerBudget, committed = MyCommittedWages, held = Math.Max(0, budget - committed - Math.Max(0, MyWageRoom));
        // Review (run 519): the room is what's left after the wages and what's held back (seniors, the roster's minimum deals).
        return held > 0 ? $"to spend · wages {Budgets.Money(committed)} + {Budgets.Money(held)} held, of {Budgets.Money(budget)}"
            : $"to spend · wages {Budgets.Money(committed)} of {Budgets.Money(budget)}";
    }
}
