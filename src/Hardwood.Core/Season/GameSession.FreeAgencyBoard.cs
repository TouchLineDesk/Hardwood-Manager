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
        var free = League.FreeAgents.Select(p => p.Id).ToHashSet();
        var retired = League.Retired.Select(p => p.Id).ToHashSet();
        Team? ClubOf(Player p) => free.Contains(p.Id) || p.TeamId is not { } id ? null : FindTeam(id);
        return FreeAgencyTracker.Read(c, o.Date, AnyPlayer, ClubOf, p => retired.Contains(p.Id),
            Employed && !InCollege ? HumanTeam : null, closed: o.Phase == OffseasonPhase.Complete);
    }

    /// <summary>The tracker's money line: your wage room this summer (empty outside a pro club in work).</summary>
    public string FreeAgencyRoomLine()
    {
        if (!Employed || InCollege) return "";
        long budget = MySummerBudget, committed = MyCommittedWages;
        return $"to spend · wages {Budgets.Money(committed)} of {Budgets.Money(budget)}";
    }
}
