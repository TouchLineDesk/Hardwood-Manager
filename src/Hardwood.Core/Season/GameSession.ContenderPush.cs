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

    /// <summary>The push this season, once claimed: the season, the club, the player it's for and the pot as it stood (null:
    /// never). Claimed when a fee is agreed past the fee budget, or a signing's wage goes past the wage budget; a claim whose
    /// fee fell through (he's neither agreed nor yours) frees the push again. Saved (`contender_push`).</summary>
    public PushClaim? ContenderPush { get; internal set; }

    /// <summary>The push's claim: season, club, player and pot.</summary>
    public sealed record PushClaim(int Season, int ClubId, int PlayerId, long Pot);

    /// <summary>The claim this season at this club that still holds (his fee is agreed, or he signed), or null.</summary>
    private PushClaim? HeldPush =>
        ContenderPush is { } c && c.Season == League.Season && c.ClubId == HumanTeam.Id
        && (AgreedFees.ContainsKey(c.PlayerId) || HumanTeam.Roster.Any(x => x.Id == c.PlayerId)) ? c : null;

    /// <summary>The season the owner last funded the push (0: never).</summary>
    public int ContenderPushSeason => HeldPush?.Season ?? 0;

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

    /// <summary>The push's pot for the one upgrade (0 unless a contender with the push unclaimed this season at this club,
    /// money in the bank and no embargo). The fee budget counts all of it (<see cref="TransferBudgetLeft"/>).</summary>
    public long ContenderFund =>
        Contender && HeldPush == null && HumanTeam.Money is { Ready: true, Embargo: false, Balance: > 0 } m
            ? (long)(m.Revenue * ContenderFundShare) / 10_000 * 10_000 : 0;

    /// <summary>The agreed fees past the fee budget (what the push pays toward fees).</summary>
    private long FeesOverBudget => Math.Max(0, AgreedFees.Values.Sum() - HumanTeam.Money.TransferBudget);

    /// <summary>How far past the wage budget the owner goes for <paramref name="p"/>: the pot less what the agreed fees took
    /// of it beyond the fee budget. Only for the player the push is claimed for, or anyone while it's unclaimed (0 for one of
    /// your own players).</summary>
    public long ContenderStretchFor(Player p)
    {
        if (p.TeamId == HumanTeam.Id) return 0;
        long pot = HeldPush is { } c ? (c.PlayerId == p.Id && !HumanTeam.Roster.Any(x => x.Id == p.Id) ? c.Pot : 0) : ContenderFund;
        return pot <= 0 ? 0 : Math.Max(0, pot - FeesOverBudget);
    }

    /// <summary>On a fee agreed: when the agreed fees now go past the fee budget, the push is claimed for this player (review of
    /// #564: before, several fees could share it and only the one signed last marked it spent).</summary>
    private void ClaimPushForFee(Player p)
    {
        if (HeldPush == null && ContenderFund is long pot and > 0 && AgreedFees.Values.Sum() > HumanTeam.Money.TransferBudget)
            ContenderPush = new PushClaim(League.Season, HumanTeam.Id, p.Id, pot);
    }

    /// <summary>Whether this signing used the push: it's the player it was claimed for, or (unclaimed) his wage goes past the
    /// wage budget on a deal that isn't a minimum filling the roster.</summary>
    private bool UsesPush(Player p, long wage, bool fillsRoster) =>
        HeldPush is { } c ? c.PlayerId == p.Id
        : ContenderFund > 0 && !fillsRoster && MyCommittedWages + MyReservedWages + MyRosterFillReserve + wage > MySummerBudget;

    /// <summary>After a signing that used the push: it's spent for the season, and the owner raises the wage budget to cover
    /// the deal.</summary>
    private void SpendPush(Player p, long pot)
    {
        ContenderPush = new PushClaim(League.Season, HumanTeam.Id, p.Id, pot);
        ContractRules.OwnerCovers(HumanTeam, MyCommittedWages + MyReservedWages, ContractStart);
        Post($"The owner backs the push: {p.Name}", $"{HumanTeam.Owner.Name} funded {p.Name}'s move from the club's reserve: one upgrade for the run-in. "
            + "That's the push for this season; anything more comes from the usual budgets.", "Board");
    }
}
