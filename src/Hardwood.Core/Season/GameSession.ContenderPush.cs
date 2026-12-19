using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// U4 part 1 (run 483, H665, panel: Tyrell): a contender's owner funds one real upgrade in the season. Seen: OKC at 27-9 on
/// Jan 3 2027 (seed 9) had a $9.70M transfer budget, so the three cheapest players better than its fifth man (RJ Barrett
/// $24.8M, Ty Jerome $42.1M, Immanuel Quickley $43.0M) were all "The owner won't fund it", while the owner kept $139M in
/// reserve. Now, while your club is in its league's top <see cref="ContenderPlaces"/> with <see cref="ContenderGames"/>+ games
/// played, the owner puts up a one-off pot of <see cref="ContenderFundShare"/> of a season's revenue (with money in the bank
/// and no embargo) for one upgrade: it tops up the fee budget, and what the fee doesn't use lets that player's wage go past
/// the wage budget. Once a signing uses it, it's spent for the season (saved), and the owner raises the budget to cover him.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>How high in its league's table a club must be for the owner to fund the push.</summary>
    public const int ContenderPlaces = 4;

    /// <summary>Games a club must have played before its place counts.</summary>
    public const int ContenderGames = 15;

    /// <summary>The push's pot, as a share of a season's revenue (about $25–30M at an NBA club, a real contender's luxury-tax
    /// spend for one rotation player).</summary>
    public const double ContenderFundShare = 0.10;

    /// <summary>The season the owner last funded the push (0: never). Saved (`contender_push`).</summary>
    public int ContenderPushSeason { get; internal set; }

    /// <summary>Your club is a contender now: the regular season, <see cref="ContenderGames"/>+ games played, and in the top
    /// <see cref="ContenderPlaces"/> of its league's table (the whole league, not the conference).</summary>
    public bool Contender
    {
        get
        {
            if (!Employed || InCollege || Phase != SessionPhase.RegularSeason) return false;
            var all = MyStandings.All();
            var me = all.FirstOrDefault(r => r.Team == HumanTeam);
            if (me == null || me.Games < ContenderGames) return false;
            int place = all.OrderByDescending(r => r.WinPct).ThenByDescending(r => r.Wins).ThenByDescending(r => r.PointDiff)
                .ToList().FindIndex(r => r.Team == HumanTeam);
            return place >= 0 && place < ContenderPlaces;
        }
    }

    /// <summary>The push's pot for the one upgrade (0 unless a contender with the push unspent this season, money in the bank
    /// and no embargo). The fee budget counts all of it (<see cref="TransferBudgetLeft"/>).</summary>
    public long ContenderFund =>
        Contender && ContenderPushSeason != League.Season && HumanTeam.Money is { Ready: true, Embargo: false, Balance: > 0 } m
            ? (long)(m.Revenue * ContenderFundShare) / 10_000 * 10_000 : 0;

    /// <summary>How far past the wage budget the owner goes for <paramref name="p"/>: the pot less what his agreed fee took of
    /// it beyond the fee budget (0 when the push isn't there, or for one of your own players).</summary>
    public long ContenderStretchFor(Player p)
    {
        long pot = p.TeamId == HumanTeam.Id ? 0 : ContenderFund;
        if (pot <= 0) return 0;
        long feeOver = Math.Max(0, AgreedFees.GetValueOrDefault(p.Id) - HumanTeam.Money.TransferBudget);
        return Math.Max(0, pot - feeOver);
    }

    /// <summary>Whether signing <paramref name="p"/> at this fee and wage needs the push (more than the fee budget, or the wage
    /// over the budget).</summary>
    private bool NeedsPush(Player p, long fee, long wage) =>
        ContenderFund > 0 && p.TeamId != HumanTeam.Id
        && (fee > HumanTeam.Money.TransferBudget || MyCommittedWages + MyReservedWages + MyRosterFillReserve + wage > MySummerBudget);

    /// <summary>After a signing that needed the push: it's spent for the season, and the owner raises the wage budget to cover
    /// the deal.</summary>
    private void SpendPush(Player p)
    {
        ContenderPushSeason = League.Season;
        ContractRules.OwnerCovers(HumanTeam, MyCommittedWages + MyReservedWages, ContractStart);
        Post($"The owner backs the push: {p.Name}", $"{HumanTeam.Owner.Name} funded {p.Name}'s move from the club's reserve: one upgrade for the run-in. "
            + "That's the push for this season; anything more comes from the usual budgets.", "Board");
    }
}
