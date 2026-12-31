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

    /// <summary>K1 (run 573): how far above a club's tenth man a player leaving a relegated club must be for it to have him (a place in its ten).</summary>
    public const int RelegationLeaverNeed = 3;

    /// <summary>K1 (run 573): this far above the top league's rotation bar (about its starters) a player always leaves a club
    /// going down if a top-league club has a place for him. Below it he stays once more departures would leave the club's best
    /// eight under the league below's average, or once it is down to <see cref="RelegationSellerFloor"/> men, so it can still compete there.</summary>
    public const int RelegationStarMargin = 20;

    /// <summary>The sales of the last summer that ran them (player, from, to, fee), for the probe and tests; not saved.</summary>
    public List<(Player Player, Team From, Team To, long Fee)> RelegationSold { get; } = new();

    /// <summary>K1 (run 573): who left a club going down on a free that summer (player, from, to), for the probe and tests; not saved.</summary>
    public List<(Player Player, Team From, Team To)> RelegationLeft { get; } = new();

    /// <summary>K1 (run 573): what each club going down had left right after (its men, its best eight's ability, the league below's, the top league's rotation bar at the step), for tests; not saved.</summary>
    public List<(Team Club, int Men, double BestEight, double Below, double Bar)> RelegationKept { get; } = new();

    /// <summary>
    /// Right after the release clauses (<see cref="UseReleaseClauses"/>): every computer club going down sells up to
    /// <see cref="RelegationSalesMax"/> players who are good enough to stay up (the release clause's own line: within
    /// <see cref="UsaPyramid.ReleaseMargin"/> of the top league's rotation bar, under <see cref="UsaPyramid.ReleaseMaxAge"/>,
    /// under contract for next season), best first, each to the top-league club that wants him most: not going down, not
    /// yours, with a roster place, his ability at least <see cref="RelegationSaleNeed"/> above its eighth man's, his wage
    /// within its payroll limit, and the fee (<see cref="RelegationSaleShare"/> of his asking price) within its transfer budget.
    /// He keeps his wage and years. Your own club going down sells nobody here (its players' bids come to you, L4). No random
    /// number is read, so the summer's other draws are unchanged. H1033 (run 593): a college coach's NBA has it too.
    /// </summary>
    private void RelegationSales()
    {
        RelegationSold.Clear();
        RelegationLeft.Clear();
        RelegationKept.Clear();
        if (Offseason == null || !League.Finance.OpenMarket || !RelegationSalesOn) return;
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
        LeaveOnRelegation(down, bar);
        // One story a club: who was sold, and who left on a free.
        foreach (var club in down.OrderBy(t => t.Id))
        {
            var sold = RelegationSold.Where(x => x.From == club).ToList();
            var left = RelegationLeft.Where(x => x.From == club).ToList();
            if (sold.Count + left.Count == 0) continue;
            string body = "";
            if (sold.Count > 0) body += $"Going down, {club.TheFullName} sell {Names.Words.And(sold.Select(x => $"{x.Player.Name} to {x.To.TheFullName} (${x.Fee / 1e6:F2}M)"))}. ";
            if (left.Count > 0) body += $"Leaving on a free rather than going down: {Names.Words.And(left.Select(x => $"{x.Player.Name} to {x.To.TheFullName}"))}. ";
            World.News.Add((sold.Count > 0 ? $"{club.FullName} sell as they go down" : $"{club.FullName} lose players as they go down",
                body + $"{(sold.Count + left.Count == 1 ? "He stays" : "They stay")} in the {Hardwood.Core.Names.Brand.Top}."));
        }
    }

    /// <summary>
    /// K1 (run 573; Danny, Dec 21: "any player good enough for the NBA, not only the release-clause stars, can leave for an NBA
    /// club"): after the sales, whoever is still under contract at a computer club going down and good enough to stay up
    /// (<see cref="UsaPyramid.ReleaseMargin"/> under the rotation bar, at any age) leaves on a free if a top-league club has a
    /// place in its ten for him. Best first over all the clubs, each to the club he helps most of those that can pay his wage. A man who
    /// signed a new deal there this summer stays. He keeps his wage and years; if
    /// nobody can carry the wage he takes less, down to <see cref="Season.Offseason.SettleShare"/> of his ask, but never much under what he'd keep by staying (H1042, <see cref="UsaPyramid.LeastToLeave"/>). A full club waives a
    /// bench man for him, as it does for a prime free agent. Nobody wants him: he stays. No random number is read.
    /// The club keeps a core (<see cref="RelegationStarMargin"/>). Without that, relegated clubs won 13 to 20 of 50 games below
    /// (Dallas 4-46) and went down again; before this run they won 32 to 35 (Miami 45-5) with Randle (CA 154), Ingram (140) and
    /// Irving (135) on their books. With it: 23 to 30, never under 16. (Six seeds, four summers; `claude/runs/run-573.md`.)
    /// Your own club's players still go only by a release clause or a bid you accept.
    /// </summary>
    private void LeaveOnRelegation(List<Team> down, double bar)
    {
        var o = Offseason!;
        var fin = League.Finance;
        double BestEight(Team t, Player? without = null) => t.Roster.Where(x => x != without).Select(x => (double)x.CurrentAbility).OrderByDescending(x => x).Take(8).Sum() / 8;   // a missing man counts as nothing (review of #684)
        int Tenth(Team t) => t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(9).DefaultIfEmpty(0).First();
        var leavers = down.SelectMany(t => t.Roster.Where(p => p.Contract is { Years: >= 1 } c && c.StartSeason != League.Season + 1   // he has just signed for the way down
                                                             && p.CurrentAbility >= bar - UsaPyramid.ReleaseMargin).Select(p => (p, t)))
            .OrderByDescending(x => x.p.CurrentAbility).ThenBy(x => x.p.Id).ToList();
        double level = World[UsaPyramid.Tier2].Clubs.Average(t => BestEight(t));
        foreach (var (p, from) in leavers)
        {
            if (p.CurrentAbility < bar + RelegationStarMargin && (from.Roster.Count <= RelegationSellerFloor || BestEight(from, without: p) < level)) continue;
            long ask = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(o.Date), fin);
            long own = p.Contract!.Salary, least = LeaversLeast(p, ask, fin);
            long Spare(Team t) => Math.Max(o.AiPayrollLimit(t, star: false), ContractRules.NbaMeans(t)) - ContractMarket.Payroll(t);
            var to = League.Teams
                .Where(t => t.Id != ControlledTeamId && !o.IsGoingDown(t) && t.Money.Ready && !SoldLately(p, t)
                            && (t.Roster.Count < fin.RosterMax || o.BenchToWaive(t, p) != null)
                            && p.CurrentAbility >= Tenth(t) + RelegationLeaverNeed && Spare(t) >= least)
                .OrderByDescending(t => Spare(t) >= own).ThenByDescending(t => p.CurrentAbility - Tenth(t)).ThenBy(t => t.Id).FirstOrDefault();
            if (to == null) continue;
            long wage = Math.Max(least, Math.Min(own, Spare(to) / 10_000 * 10_000));
            if (to.Roster.Count >= fin.RosterMax) o.Waive(to, o.BenchToWaive(to, p)!);
            ContractRules.OwnerCovers(to, ContractMarket.Payroll(to) + wage, League.Season + 1);
            CompleteTransfer(p, from, to, 0, wage, p.Contract.Years);
            RelegationLeft.Add((p, from, to));
        }
        foreach (var t in down) RelegationKept.Add((t, t.Roster.Count, BestEight(t), level, bar));
    }

    /// <summary>The least a man under contract at a club going down takes to leave on a free: <see cref="Season.Offseason.SettleShare"/> of his ask,
    /// and near what he'd keep by staying (H1042, run L1: <see cref="UsaPyramid.LeastToLeave"/>); never more than he is on.</summary>
    internal static long LeaversLeast(Player p, long ask, Finance fin)
    {
        long own = p.Contract!.Salary;
        long settle = Math.Max(fin.MinSalary, (long)Math.Round(ask * Season.Offseason.SettleShare / 10_000) * 10_000);
        return Math.Min(own, Math.Max(settle, UsaPyramid.LeastToLeave(p, UsaPyramid.KeptFromTheTop(own)) / 10_000 * 10_000));
    }

    /// <summary>Off only for the probe's A/B.</summary>
    public static bool RelegationSalesOn = true;
}
