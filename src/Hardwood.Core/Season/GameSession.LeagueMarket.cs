using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// H1044 (logic run L3; Danny, Dec 31: "During two transfer windows (like European soccer) players can be bought and sold within
/// leagues"): in the summer and in January, computer clubs buy from the other clubs of their own league, in every pro league. A
/// fee, then a contract: no trades. Before, one round of deals served the whole world (<see cref="AiTransferRound"/>, still
/// there, for moves between leagues), and no NBA club that stayed up ever sold a man.
/// Each league's rounds draw from a stream of their own and take nothing from the session's.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A league's most deals between its own clubs: one for this many clubs, over the summer and over January.</summary>
    public const int ClubsPerSummerDeal = 3, ClubsPerJanuaryDeal = 6;

    /// <summary>The January days the leagues' clubs deal on: early, the middle, and deadline day.</summary>
    public static readonly int[] LeagueDealDays = { 8, 18, 31 };

    /// <summary>The oldest man a club pays a fee for: in the summer, and for a January run-in.</summary>
    private const int OldestInSummer = 32, OldestInJanuary = 34;

    /// <summary>The men a club keeps when it sells as free agency opens: every squad is short then, with the summer to fill it.</summary>
    private const int CoreKeptAtOpening = 8;

    /// <summary>How much better than the buyer's eighth man he must be: a new face in the rotation, not cover.</summary>
    private const int BetterThanEighth = 3;

    private const ulong LeagueMarketStream = 0x4C334831303434UL;

    /// <summary>January: a third of each league's deals on each of <see cref="LeagueDealDays"/>.</summary>
    private void LeagueMarketsJanuaryDay()
    {
        int part = Array.IndexOf(LeagueDealDays, Today.Day);
        if (part >= 0) LeagueMarkets(ClubsPerJanuaryDeal, part, LeagueDealDays.Length, summer: false);
    }

    /// <summary>The summer: two thirds as free agency opens, before the free agents take the clubs' wage room, the rest before the clubs fill their squads.</summary>
    private void LeagueMarketsSummer(bool opening)
    {
        if (!League.Finance.OpenMarket) return;
        if (opening) { LeagueMarkets(ClubsPerSummerDeal, 0, 3, summer: true, CoreKeptAtOpening); LeagueMarkets(ClubsPerSummerDeal, 1, 3, summer: true, CoreKeptAtOpening); }
        else LeagueMarkets(ClubsPerSummerDeal, 2, 3, summer: true);
    }

    /// <summary>One move a man a year between computer clubs: nobody is sold on, or back to the club that sold him (H319).</summary>
    private HashSet<int> MovedThisYear() =>
        TransferLog.Where(r => r.Date > Today.AddDays(-365) && r.Date <= Today).Select(r => r.PlayerId).ToHashSet();

    /// <summary>A club whose bid for one of your players is on the table keeps the money and the place for him.</summary>
    private bool BidsForYours(Team t) => IncomingBids.Any(b => b.FromTeamId == t.Id);

    private void LeagueMarkets(int clubsPerDeal, int part, int parts, bool summer, int? keep = null)
    {
        var moved = MovedThisYear();
        LeagueMarket(null, League.Teams.ToList(), clubsPerDeal, part, parts, summer, moved, keep);
        foreach (var comp in World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic))
            LeagueMarket(comp, comp.Clubs.ToList(), clubsPerDeal, part, parts, summer, moved, keep);
    }

    /// <summary>One league's round: clubs in a drawn order each look for one man they need and can pay for. A club that sells has the
    /// fee, the wage and the place to spend, so it looks again after the others. No club buys or sells twice in a round.</summary>
    private void LeagueMarket(WorldCompetition? comp, List<Team> all, int clubsPerDeal, int part, int parts, bool summer, HashSet<int> moved, int? keep)
    {
        int quota = (int)Math.Ceiling(all.Count / (double)clubsPerDeal);
        int deals = quota * (part + 1) / parts - quota * part / parts;
        if (deals == 0) return;
        ulong key = 14695981039346656037UL;   // FNV-1a: stable, unlike GetHashCode
        foreach (char ch in comp?.Key ?? "top") key = (key ^ ch) * 1099511628211UL;
        var rng = new Rng(Seed ^ LeagueMarketStream ^ key ^ ((ulong)League.Season << 8) ^ (ulong)(part + (summer ? 8 : 0)));

        int max = comp == null ? League.Finance.RosterMax : GameWorld.RosterMaximum;
        // In season a club keeps its league's minimum. In the summer it may go one under: the clubs fill up before October.
        int least = keep ?? (comp == null ? League.Finance.RosterMin : GameWorld.RosterMinimum) - (summer ? 1 : 0);
        double scale = comp == null ? 1 : comp.Profile.SalaryScale;
        var clubs = all.Where(t => t.Id != ControlledTeamId && t.Money.Ready && !SummerGoingUp(t)).ToList();
        // The league's own idea of a rotation man: eight a club. A squad with places to fill doesn't pay a fee for less.
        int rotation = all.SelectMany(t => t.Roster).Select(p => p.CurrentAbility).OrderByDescending(x => x).Skip(8 * all.Count - 1).FirstOrDefault();
        var down = summer ? clubs.Where(t => GoesDown(t) || SummerGoingDown(t)).ToHashSet() : new HashSet<Team>();   // H918: a club going down sells, it doesn't shop
        var queue = new Queue<Team>(clubs.Where(t => !down.Contains(t)).OrderBy(_ => rng.NextDouble()).ToList());
        HashSet<Team> bought = new(), sold = new(), again = new();
        while (deals > 0 && queue.TryDequeue(out var buyer))
        {
            if (bought.Contains(buyer) || buyer.Money.Embargo || BidsForYours(buyer) || buyer.Roster.Count < 5 || buyer.Roster.Count + AwayOnLoan(buyer) >= max) continue;
            long purse = Math.Min(buyer.Money.TransferBudget, buyer.Money.Balance);   // a fee never puts a club in debt
            if (purse <= 0) continue;
            long room = Budgets.Room(buyer);
            var sorted = buyer.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).ToList();
            int bar = Math.Max(rotation, sorted.ElementAtOrDefault(7) + BetterThanEighth), top = sorted[0] + 6;
            double wants = bar + rng.NextDouble() * Math.Max(0, top - bar);   // some clubs look for a star, more for a rotation man or a starter
            var pick = clubs.Where(t => t != buyer && !sold.Contains(t) && t.Roster.Count > least)
                .SelectMany(t => t.Roster.Where(p => p.CurrentAbility >= bar && p.CurrentAbility <= top && ForSale(p, t, summer, moved)
                                                     && Needs(buyer, p) && ForeignPlace(comp, buyer, p)).Select(p => (p, t)))
                .OrderBy(x => Math.Abs(x.p.CurrentAbility - wants)).ThenBy(x => x.p.Id)
                .Select(x => (x.p, x.t, fee: TransferMarket.Ask(x.p, x.t, Today, scale, League.Finance)))
                .Where(x => x.fee <= purse)
                .Select(x => (x.p, x.t, x.fee, wage: AskOfBuyer(x.p, buyer)))
                .FirstOrDefault(x => x.wage.Wage <= room && WorthHisPay(x.p, buyer));
            if (pick.p == null) continue;
            CompleteTransfer(pick.p, pick.t, buyer, pick.fee, pick.wage.Wage, pick.wage.Years, leagueRound: true);
            moved.Add(pick.p.Id);
            bought.Add(buyer); sold.Add(pick.t);
            deals--;
            if (!down.Contains(pick.t) && !bought.Contains(pick.t) && again.Add(pick.t)) queue.Enqueue(pick.t);
        }
    }

    /// <summary>
    /// Would his club sell him to a rival? The same reading as the label on his page (<see cref="TransferMarket.Stance"/>): one of its
    /// three best, signed for two more years and content, stays. One of the three in his deal's last months goes in January only
    /// if the club is losing: a winner keeps him for the run-in.
    /// </summary>
    private bool ForSale(Player p, Team club, bool summer, HashSet<int> moved)
    {
        if (p.Contract is not { Years: >= 1 } c || p.Age(Today) > (summer ? OldestInSummer : OldestInJanuary)) return false;
        if (summer && c.StartSeason > League.Season) return false;   // he signed this summer
        if (p.DraftRightsTeamId != null) return false;   // a stashed pick: a sale would end his NBA club's rights to him
        if (moved.Contains(p.Id) || OnLoan(p) || AgreedFees.ContainsKey(p.Id) || LoanOffers.Any(o => o.PlayerId == p.Id)) return false;
        if (!summer && p.Injury is { } hurt && hurt.DaysOut(Today) >= 30) return false;   // H942: he'd miss the run-in he is bought for
        if (TransferMarket.Stance(p, club).Stance == TransferStance.WontSell) return false;
        return summer || TransferMarket.Unsettled(p) || !TransferMarket.KeyPlayer(p, club) || RecordOf(club) is var r && r.Wins < r.Losses;
    }

    /// <summary>Fewer than two men at least as good in his position.</summary>
    private static bool Needs(Team buyer, Player p) =>
        buyer.Roster.Count(q => q.PrimaryPosition == p.PrimaryPosition && q.CurrentAbility >= p.CurrentAbility) < 2;

    /// <summary>A league's limit on players from abroad (decision #56) holds for a man bought too.</summary>
    private bool ForeignPlace(WorldCompetition? comp, Team buyer, Player p)
    {
        if (comp == null) return true;
        var locals = GameWorld.LocalsOf(comp.Profile, GameWorld.ClubOf(comp, buyer));
        return locals.Contains(p.Nationality) || buyer.Roster.Count(q => !locals.Contains(q.Nationality)) < comp.Profile.ForeignLimit;
    }
}
