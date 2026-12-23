namespace Hardwood.Core.Season;

/// <summary>Run 521 (broadcast package item 5): the January window's deadline-day board.</summary>
public sealed partial class GameSession
{
    /// <summary>
    /// The deadline board for this season's January window, or null where there is none to show: out of work or at a college
    /// program, in the summer (the free agency tracker has it), and in a capped league with trades instead of a window.
    /// </summary>
    public DeadlineDay.Board? DeadlineBoard()
    {
        if (RosterMovesClosed != null || !League.Finance.OpenMarket) return null;
        if (Phase is not (SessionPhase.RegularSeason or SessionPhase.Postseason)) return null;
        var mine = new HashSet<int>((InNabl ? League.Teams : HumanLeague?.Clubs ?? League.Teams).Select(t => t.Id));
        return DeadlineDay.Read(League.Season + 1, Today, TransferLog, AnyPlayer, FindTeam, HumanTeam.Id, mine);
    }
}
