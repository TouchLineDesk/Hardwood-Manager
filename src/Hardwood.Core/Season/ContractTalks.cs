using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>What a player wants: a yearly wage and a number of years. H1043 (run L2): a man under contract elsewhere never signs for less
/// than <paramref name="Least"/> a year or fewer than <paramref name="LeastYears"/> years (<see cref="PresentDeal"/>); 0 for anyone else.</summary>
public sealed record ContractDemand(long Wage, int Years, long Least = 0, int LeastYears = 0)
{
    /// <summary>His present deal sets the ask: a club would usually pay a man like him less.</summary>
    public bool HeldByDeal => Least > 0 && Wage == Least;

    /// <summary><see cref="Least"/> as an offer is typed and an ask is printed, to the $10K: a wage cut by a relegation clause ($612,000)
    /// reads "$0.61M", and an offer of that is one of his present pay.</summary>
    public long LeastOffer => (long)Math.Round(Least / 10_000.0) * 10_000;
}

/// <summary>H1043 (run L2): what a man under contract gives up by moving: the pay he holds out for a year, and the years left on it.</summary>
public sealed record PresentDeal(long Pay, int Years);

/// <summary>The player's answer to an offer.</summary>
public sealed record TalkReply(bool Accepted, bool WalkedAway, ContractDemand Ask, string Text);

/// <summary>
/// Contract talks, offer and counter (decision #89). A player's demand starts from the market rate for his ability and
/// age in the club's league, then moves with who he is and where he'd be: loyal players give their club a discount
/// when renewing, unhappy ones want more (or won't stay), stars ask more to join a weak team, and ambitious players
/// want to be paid like it. Offers close to the demand are accepted, reasonable ones get a counter (he gives a little
/// each round), and repeated low offers end the talks.
/// </summary>
public static class ContractTalks
{
    /// <summary>Rounds of low offers a player puts up with before walking away.</summary>
    public const int Patience = 3;

    /// <summary>The ability of a club's best eight (what a player judges a team by).</summary>
    public static double Level(Team t) =>
        t.Roster.Select(p => (double)p.CurrentAbility).OrderByDescending(x => x).Take(8).DefaultIfEmpty(80).Average();

    /// <summary>The years a player would like: long security when young or in his prime, short deals when older.</summary>
    public static int PreferredYears(Player p, DateOnly on)
    {
        int age = p.Age(on);
        return age <= 25 ? 4 : age <= 29 ? 3 : age <= 32 ? 2 : 1;
    }

    /// <summary>
    /// What the player asks of this club. <paramref name="salaryScale"/> is the league's wage level (1 for the NABL).
    /// <paramref name="renewal"/>: he's already at the club. <paramref name="floor"/>: the least he takes in this league
    /// (<see cref="ContractMarket.AskingFloor"/>; 0 in the top league).
    /// </summary>
    /// <param name="personality">False leaves out who he is (W7b, run 253: the loyalty discount and
    /// <see cref="People.Personalities.RenewalFactor"/>), so a note can say whether it moved this ask at all.</param>
    /// <param name="now">H1043 (run L2): the deal he is on at another club (<see cref="GameSession.PresentDealOf"/>), null for a free agent
    /// or a renewal. He asks at least that pay, for at least the years left; when it sets the ask, for just those years.</param>
    public static ContractDemand Demand(Player p, Team club, DateOnly on, double salaryScale, Finance fin, bool renewal, long floor = 0, bool personality = true, double tie = 0,
        PresentDeal? now = null)
    {
        double wage = Math.Max(ContractMarket.MarketSalary(p.CurrentAbility, p.Age(on), fin) * salaryScale, floor);
        var h = p.Hidden;
        if (renewal)
        {
            if (personality) wage *= 1 - Math.Clamp(h.Loyalty - 10, 0, 10) * 0.012;        // loyal players give up to 12%
            if (p.Morale < 45) wage *= 1.08 + (45 - p.Morale) / 100.0;   // unhappy: pay me to stay
            if (personality) wage *= People.Personalities.RenewalFactor(p); // W7b (run 253): a mercenary asks more, a homebody less
        }
        double gap = p.CurrentAbility - Level(club);
        if (gap > 8) wage *= 1 + Math.Min(0.2, (gap - 8) / 100.0);       // too good for this team
        wage *= 1 + Math.Max(0, h.Ambition - 12) * 0.01;                 // ambitious: wants top money
        long min = (long)(fin.MinSalary * salaryScale);
        // H237 (run 236): never above the league's maximum for his years in the game (Stephon Castle asked $52.5M at 23,
        // more than the MVP's $40.8M).
        wage = Math.Min(wage, ContractMarket.MaxSalary(p, on, fin) * salaryScale);
        // Career ties step 5 (D88 A): a former player of yours, or a player whose home is where the club plays, asks a little
        // less (capped at People.CareerTies.MaxTieShare); the floors below still hold.
        wage *= 1 - Math.Clamp(tie, 0, People.CareerTies.MaxTieShare);
        // Review (run 110): the floor holds after a loyal player's renewal discount too, so the ask never reads under the
        // "at least $X" the talks panel shows.
        long ask = Math.Max(Math.Max(min, Round(wage)), floor);
        int years = PreferredYears(p, on);
        if (now == null) return new ContractDemand(ask, years);
        return now.Pay > ask ? new ContractDemand(now.Pay, now.Years, now.Pay, now.Years)
            : new ContractDemand(ask, Math.Max(years, now.Years), now.Pay, now.Years);
    }

    /// <summary>
    /// The player's reply to an offer. <paramref name="round"/> counts this player's rounds of talks so far and is
    /// updated (reset when he agrees or walks). <paramref name="demand"/> is his opening ask.
    /// </summary>
    public static TalkReply Respond(Player p, ContractDemand demand, long wage, int years, ref int round)
    {
        // Each round he comes down a little toward a fair offer: 4% of the gap per round, up to 3 rounds.
        double give = 1 - 0.04 * Math.Min(round, 3);
        long ask = Math.Max(Round(demand.Wage * give), demand.Least);
        var counter = demand with { Wage = ask };
        bool yearsOk = Math.Abs(years - demand.Years) <= 1 && years >= demand.LeastYears;
        if (wage >= Math.Max(ask * 0.98, demand.LeastOffer) && yearsOk)   // H1043: never under the deal he is on
        {
            round = 0;
            return new TalkReply(true, false, counter, $"{p.Name} accepts: {Budgets.Wage(wage)} a year for {years} year{(years == 1 ? "" : "s")}.");
        }
        round++;
        if (wage < ask * 0.8 && round >= Patience)
        {
            round = 0;
            return new TalkReply(false, true, counter, $"{p.Name}'s agent has ended the talks: your offers were nowhere near what he's worth.");
        }
        string why = wage < ask * 0.8 ? "That's well short." : wage < ask * 0.98 ? "Close, but not there yet." : "The money's right, but not the length.";
        return new TalkReply(false, false, counter,
            $"{why} {p.Name} wants {Budgets.Wage(ask)} a year for {demand.Years} year{(demand.Years == 1 ? "" : "s")}.");
    }

    /// <summary>
    /// H367 (run 321): the least <see cref="Respond"/> will ever accept against this opening ask: he comes down 4% a round
    /// for up to 3 rounds and takes 98% of that, rounded up to the $10K an offer is typed in. A club that can't pay this can't
    /// sign him, however the talks go.
    /// </summary>
    public static long LowestAccepted(ContractDemand demand)
    {
        double least = Math.Max(Round(demand.Wage * (1 - 0.04 * 3)) * 0.98, demand.LeastOffer);
        return (long)Math.Ceiling(least / 10_000) * 10_000;
    }

    private static long Round(double v) => (long)Math.Round(v / 10_000) * 10_000;
}
