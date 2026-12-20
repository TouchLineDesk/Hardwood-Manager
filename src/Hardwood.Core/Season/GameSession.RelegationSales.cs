using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// U4 part 1 (run 483, K1; `claude/usa-depth-plan.md`, Danny's "real players stay in the NBA instead of draining to the G
/// League"): a computer club going down from the top league sells its rotation players to top-league clubs at the start of
/// free agency, as a relegated club in Football Manager's Premier League does. Measured before (CriticBot `nba-real-mid 3`,
/// seeds 31, 77, 2026): after one season 54–83 real players were in the G League, 58 of them (seed 2026) on the five real
/// clubs that went down, 22 of those at CA 115+ (an NBA rotation player). Only the release clauses (the very best, CA 148+,
/// D79 A / K1 run 111) let anyone leave, so the rest played a season or more in the G League while promoted clubs fielded
/// G League rosters.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The most players a club going down sells to the top league in one summer (the best first).</summary>
    public const int RelegationSalesMax = 6;

    /// <summary>A club going down stops selling at this many players.</summary>
    public const int RelegationSellerFloor = 8;

    /// <summary>The share of his usual asking fee a club going down takes: he wants to stay up, his wage is too big for the league
    /// below, and the buyers know it.</summary>
    public const double RelegationSaleShare = 0.5;

    /// <summary>How far above a buyer's eighth man a player must be for the buyer to want him (a rotation upgrade).</summary>
    public const int RelegationSaleNeed = 3;

    /// <summary>The sales of the last summer that ran them (player, from, to, fee), for the probe and tests; not saved.</summary>
    public List<(Player Player, Team From, Team To, long Fee)> RelegationSold { get; } = new();

    /// <summary>
    /// Right after the release clauses (<see cref="UseReleaseClauses"/>): every computer club going down sells up to
    /// <see cref="RelegationSalesMax"/> players who are good enough to stay up (the release clause's own line: within
    /// <see cref="UsaPyramid.ReleaseMargin"/> of the top league's rotation bar, under <see cref="UsaPyramid.ReleaseMaxAge"/>,
    /// under contract for next season), best first, each to the top-league club that wants him most: not going down, not
    /// yours, with a roster place, his ability at least <see cref="RelegationSaleNeed"/> above its eighth man's, his wage
    /// within its payroll limit, and the fee (<see cref="RelegationSaleShare"/> of his asking price) within its transfer budget.
    /// He keeps his wage and years. Your own club going down sells nobody here (its players' bids come to you, L4). No random
    /// number is read, so the summer's other draws are unchanged.
    /// </summary>
    private void RelegationSales()
    {
        RelegationSold.Clear();
        if (InCollege || Offseason == null || !League.Finance.OpenMarket || !RelegationSalesOn) return;
        var t2 = World.Competitions.FirstOrDefault(c => c.Key == UsaPyramid.Tier2);
        if (t2 == null) return;
        var down = UsaPyramid.TopLeagueDown(League, t2).Down.Where(t => t.Id != ControlledTeamId).ToList();
        if (down.Count == 0) return;
        double bar = UsaPyramid.RotationBar(League.Teams);
        var fin = League.Finance;
        var date = Offseason.Date;
        int Eighth(Team t) => t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(7).DefaultIfEmpty(0).First();
        foreach (var seller in down.OrderBy(t => t.Id))
        {
            var forSale = seller.Roster.Where(p => p.Contract is { Years: >= 1 } && p.CurrentAbility >= bar - UsaPyramid.ReleaseMargin
                                                   && p.Age(date) < UsaPyramid.ReleaseMaxAge)
                .OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(RelegationSalesMax).ToList();
            foreach (var p in forSale)
            {
                // Review of #564: the seller keeps a core (the summer's end refills it to the league's size from the pool).
                if (seller.Roster.Count <= RelegationSellerFloor) break;
                long fee = Math.Max(0, (long)(TransferMarket.Ask(p, seller, date, ScaleOf(seller), fin, PaidFor(p)) * RelegationSaleShare) / 10_000 * 10_000);
                long wage = p.Contract!.Salary;
                var buyer = League.Teams
                    .Where(t => t.Id != ControlledTeamId && !Offseason.IsGoingDown(t) && t.Money.Ready && t.Roster.Count < fin.RosterMax
                                && !SoldLately(p, t)   // H319 (run 498, review)
                                && p.CurrentAbility >= Eighth(t) + RelegationSaleNeed
                                && fee <= t.Money.TransferBudget
                                && ContractMarket.Payroll(t) + wage <= Math.Max(Offseason.AiPayrollLimit(t, star: false), ContractRules.NbaMeans(t)))
                    .OrderByDescending(t => p.CurrentAbility - Eighth(t)).ThenBy(t => t.Id)
                    .FirstOrDefault();
                if (buyer == null) continue;
                // As for a prime free agent (run 338's SettlePrime): the owner raises the wage budget to cover a deal his means carry.
                ContractRules.OwnerCovers(buyer, ContractMarket.Payroll(buyer) + wage, League.Season + 1);
                CompleteTransfer(p, seller, buyer, fee, wage, p.Contract.Years);
                RelegationSold.Add((p, seller, buyer, fee));
            }
        }
        foreach (var g in RelegationSold.GroupBy(x => x.From))
            World.News.Add(($"{g.Key.FullName} sell as they go down",
                $"Going down, the {g.Key.FullName} sell {string.Join(", ", g.Select(x => $"{x.Player.Name} to the {x.To.FullName} (${x.Fee / 1e6:F2}M)"))}. "
                + $"{(g.Count() == 1 ? "He stays" : "They stay")} in the {Hardwood.Core.Names.Brand.Top}."));
    }

    /// <summary>Off only for the probe's A/B.</summary>
    public static bool RelegationSalesOn = true;
}
