using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>A club's answer to a transfer bid.</summary>
public enum BidAnswer { Accepted, Countered, Rejected }

public sealed record BidReply(BidAnswer Answer, long Fee, string Text);

/// <summary>H367 (run 321): a transfer target's wage against your wage room (<see cref="GameSession.WageFit"/>).</summary>
public sealed record WageCheck(long Ask, long Least, long Room, bool Fits, bool CanFit, bool FillsRoster = false);

/// <summary>How the selling club feels about letting a player go (roadmap 2b).</summary>
public enum TransferStance { WontSell, WouldListen, WantsHimGone }

/// <summary>The selling club's stance, with a short label for a chip or column and the reason behind it.</summary>
public sealed record StanceInfo(TransferStance Stance, string Label, string Why);

/// <summary>What your front office expects the fee to be: a range that holds the club's real price.</summary>
public readonly record struct FeeRange(long Low, long High)
{
    public string Text => Low == High ? $"${Low / 1e6:F2}M" : $"${Low / 1e6:F2}–{High / 1e6:F2}M";
    public string Short => Low == High ? $"${Low / 1e6:F1}M" : $"${Low / 1e6:F1}–{High / 1e6:F1}M";
    public long Mid => (Low + High) / 2 / 10_000 * 10_000;
}

/// <summary>A completed transfer, for the news and the Transactions page.</summary>
/// <param name="OldRank">Run 521 (deadline day): his place by ability on the roster he left, 1 = the best (0 in older saves).</param>
/// <param name="NewRank">Run 521: his place by ability on the roster he joined, 1 = the best (0 in older saves).</param>
public sealed record TransferRecord(DateOnly Date, int PlayerId, string Player, int FromTeamId, string From, int ToTeamId, string To, long Fee, int OldRank = 0, int NewRank = 0);

/// <summary>
/// The transfer market (decision #87): clubs buy players who are under contract. A player's value follows his market
/// wage in his league, his age and upside, and the years left on his deal; the selling club wants more for a key player
/// and less when it needs the money or the deal is about to run out. A release clause (the contract's buyout) forces
/// the sale once a bid meets it. After the fee is agreed the player still has to agree personal terms.
/// </summary>
public static class TransferMarket
{
    /// <summary>
    /// What a player is worth on the market, in his current league's money. H393/H334/H406 (run 447): the value follows
    /// his ability on an uncapped curve (<see cref="Worth"/>), so the best players cost the most; the wage curve stops at
    /// $45M from about CA 172 up, which let age and upside alone rank every star (Jalen Duren $189M asked, Jokić $51.7M).
    /// Age (<see cref="AgeFactor"/>) and the years left (<see cref="YearsFactor"/>) are smooth and narrow, so a birthday,
    /// a summer's countdown or a new three-year deal moves the price by steps, not by three to five times.
    /// </summary>
    public static long Valuation(Player p, DateOnly on, double sellerScale, Finance fin, Paid? paid = null)
    {
        double worth = Worth(p.CurrentAbility, fin) * sellerScale;
        double upside = Math.Clamp((p.PotentialAbility - p.CurrentAbility) / 40.0, 0, 1);
        double v = worth * ValueMultiple * YearsFactor(p.Contract?.Years ?? 1) * AgeFactor(p.Age(on)) * (1 + upside * UpsideLift);
        return Round(Anchored(v, paid, on));   // the smallest product (one year, 34+) is 0.41 of worth: no floor needed
    }

    /// <summary>H627/H598 (run 451): the fee a club paid for the player it holds, and when.</summary>
    public readonly record struct Paid(long Fee, DateOnly On);

    /// <summary>H627: a new signing is worth at most this many times his fee while the anchor holds (Rook's flip: a $0.54M
    /// buy from Franca read $29.73M the day he signed).</summary>
    public const double PaidCeiling = 2.0;
    /// <summary>H598: and at least this share of it (Kyle Anderson's $0.70M fee read $0.07M the day he signed).</summary>
    public const double PaidFloor = 0.5;
    /// <summary>The anchor holds in full for a year (the next summer window and the next January), then lets go evenly over a
    /// second year, so the price never jumps on one day (run 447's lesson: no cliffs).</summary>
    public const int PaidHoldDays = 365, PaidFadeDays = 365;

    /// <summary>
    /// H627 + H598 (run 451): a value moved by a transfer alone (a new league's money, a new deal's years) is held near the fee
    /// paid: within <see cref="PaidFloor"/>–<see cref="PaidCeiling"/> × the fee for <see cref="PaidHoldDays"/>, then eased to the
    /// market value over <see cref="PaidFadeDays"/>. No fee (a free agent, a draft pick) means no anchor.
    /// </summary>
    public static double Anchored(double value, Paid? paid, DateOnly on)
    {
        if (paid is not { Fee: > 0 } b) return value;
        int days = on.DayNumber - b.On.DayNumber;
        if (days < 0 || days >= PaidHoldDays + PaidFadeDays) return value;
        double held = Math.Clamp(value, b.Fee * PaidFloor, b.Fee * PaidCeiling);
        double t = days < PaidHoldDays ? 0 : (days - PaidHoldDays) / (double)PaidFadeDays;
        return held + (value - held) * t;
    }

    /// <summary>Run 447: a season's worth of a player of this ability: the market wage curve without its $45M stop
    /// and without the rookie-scale and veteran discounts (those are about his wage, not what he's worth to a buyer).</summary>
    public static double Worth(int ca, Finance fin) =>
        Math.Max(fin.MinSalary, (Math.Pow(Math.Max(0, ca - 55) / 100.0, 2.4) * 36.0 + 1.1) * 1_000_000);

    /// <summary>Run 447: seasons of worth a fee buys for a three-year deal at prime age (the old 3 × 0.5).</summary>
    public const double ValueMultiple = 1.5;
    /// <summary>Run 447: room to grow adds up to a fifth (was a half).</summary>
    public const double UpsideLift = 0.2;
    /// <summary>Run 447: a key player costs a quarter more (was 1.4).</summary>
    public const double KeyPremium = 1.25;

    /// <summary>Run 447 (H334/H406): the years left on his deal. One year 0.45 (he'd leave for nothing next summer), two
    /// 0.75, three 1.0, four or more 1.1. Was years × the age band with a further × 0.6 at one year: 5× between 1 and 3.
    /// 0.6/0.85 was tried first: it priced expiring and young players out of the computer clubs' windows (6/6/6 deals by
    /// February → 3/1/4 on seeds 2026/77/31); 0.45/0.75 keeps 6/6/6.</summary>
    public static double YearsFactor(int years) => Math.Max(years, 1) switch { 1 => 0.45, 2 => 0.75, 3 => 1.0, _ => 1.1 };

    /// <summary>Run 447 (H334): youth is worth up to a fifth more, falling evenly to 1.0 at 28; from 30 the value falls
    /// evenly to 0.6 at 34. Was steps of 1.6 / 1.3 / 1.0 / 0.8 / 0.6, so a 25th birthday cut a price by a fifth overnight.</summary>
    public static double AgeFactor(int age) =>
        age <= 22 ? 1.2 : age < 28 ? 1.2 - (age - 22) * 0.2 / 6 : age <= 30 ? 1.0 : age < 34 ? 1.0 - (age - 30) * 0.1 : 0.6;

    /// <summary>Is he one of the club's three best players?</summary>
    public static bool KeyPlayer(Player p, Team club) =>
        club.Roster.OrderByDescending(x => x.CurrentAbility).Take(3).Contains(p);

    /// <summary>The fee the selling club wants.</summary>
    public static long Ask(Player p, Team seller, DateOnly on, double sellerScale, Finance fin, Paid? paid = null)
    {
        double ask = Valuation(p, on, sellerScale, fin);
        if (KeyPlayer(p, seller)) ask *= KeyPremium;
        if (seller.Money.Ready && seller.Money.Balance < 0) ask *= 0.85;   // needs the money
        if (Unsettled(p)) ask *= 0.85;                                     // he wants out, or is unhappy: they'll cash in
        return Round(Anchored(ask, paid, on));                             // H627: the premiums can't lift a new signing past the band
    }

    /// <summary>The selling club's answer to a bid: the release clause forces it; otherwise accept the ask, counter near it, or refuse.</summary>
    public static BidReply Answer(Player p, Team seller, long bid, DateOnly on, double sellerScale, Finance fin, Paid? paid = null)
    {
        long clause = p.Contract?.Buyout ?? 0;
        if (clause > 0 && bid >= clause)
            return new(BidAnswer.Accepted, bid, $"{seller.FullName} accept: your bid meets {p.LastName}'s release clause (${clause / 1e6:F2}M).");
        long ask = Ask(p, seller, on, sellerScale, fin, paid);
        if (bid >= ask) return new(BidAnswer.Accepted, bid, $"{seller.FullName} accept your bid of ${bid / 1e6:F2}M for {p.Name}.");
        var stance = Stance(p, seller);
        if (bid >= ask * (stance.Stance == TransferStance.WontSell ? 0.85 : 0.75))
            // H795 (run 544): they can't refuse his release clause, so they never ask for more than it.
            return clause > 0 && ask >= clause
                ? new(BidAnswer.Countered, clause, $"{seller.FullName} want more for {p.Name}: his release clause is ${clause / 1e6:F2}M, and they can't refuse that.")
                : new(BidAnswer.Countered, ask, $"{seller.FullName} want more for {p.Name}: they'd sell for ${ask / 1e6:F2}M.");
        return new(BidAnswer.Rejected, ask, $"{seller.FullName} reject the bid out of hand. {p.Name} isn't leaving for that.");
    }

    /// <summary>Unhappy in the Mood column's sense (below 50), or he's asked to leave.</summary>
    public static bool Unsettled(Player p) => p.TradeRequested || p.Morale < 50;

    /// <summary>H1043 (run L2): the pay a man under contract holds out for when he moves: what he is on, or <see cref="WantsOutShare"/> of it
    /// when he is <see cref="Unsettled"/> (to the $10K, never more than he is on).</summary>
    public static long PayHeHolds(Player p, long pay) =>
        Unsettled(p) ? Math.Min(pay, (long)Math.Ceiling(pay * WantsOutShare / 10_000) * 10_000) : pay;

    /// <summary>H1043: the share of his present pay an unhappy man, or one who has asked to leave, holds out for.</summary>
    public const double WantsOutShare = 0.9;

    /// <summary>H1043: how far over its own offer a computer club goes for a man's running deal.</summary>
    public const double MostOverpaid = 1.25;

    /// <summary>H1043: is a man's running deal, at <paramref name="pay"/>, one a computer club would take on? Judged against its
    /// <paramref name="offer"/> to a man like him, and for one under 23 against his price without the rookie discount.</summary>
    public static bool FairPay(Player p, long pay, long offer, DateOnly on, double scale, Finance fin) =>
        pay <= Math.Max(offer, ContractMarket.MarketSalary(p.CurrentAbility, Math.Max(23, p.Age(on)), fin) * scale) * MostOverpaid;

    /// <summary>
    /// The selling club's stance (roadmap 2b), from the same factors as <see cref="Ask"/>, so the label never disagrees
    /// with the price: a player who wants out, or a club in debt, means they want him gone; a key player signed for two
    /// or more years means they won't sell without a premium (and a low bid gets no counter); anyone else they'd listen.
    /// </summary>
    public static StanceInfo Stance(Player p, Team seller)
    {
        int years = p.Contract?.Years ?? 0;
        if (p.TradeRequested) return new(TransferStance.WantsHimGone, "Wants him gone", $"{p.LastName} has asked to leave, so they'll take less.");
        if (seller.Money.Ready && seller.Money.Balance < 0) return new(TransferStance.WantsHimGone, "Wants him gone", "The club is in debt and needs the money.");
        if (KeyPlayer(p, seller) && years >= 2)
            return new(TransferStance.WontSell, "Won't sell", $"One of their three best, signed for {years} more years: only a premium will move him.");
        if (p.Morale < 50) return new(TransferStance.WantsHimGone, "Wants him gone", $"{p.LastName} is unhappy there, so they'll cash in.");
        if (years <= 1) return new(TransferStance.WouldListen, "Would listen", "His deal is up next summer, so the price is low.");
        return new(TransferStance.WouldListen, "Would listen", "Not a key player for them: a fair bid will do.");
    }

    /// <summary>
    /// What your front office expects the club to want: a range around the real asking price, ±6% at full knowledge (every
    /// caller passes 1 since scouting was removed) and up to ±30% at none, centred on a stable per-player misjudgement. The real ask always lies
    /// inside it, so a bid at the top end is accepted; a release clause caps it.
    /// </summary>
    public static FeeRange LikelyFee(Player p, long ask, double knowledge)
    {
        double err = 0.06 + 0.24 * (1 - Math.Clamp(knowledge, 0, 1));
        double mid = ask * (1 + Scouting.Bias(p.Id, 977) * err * 0.6);
        long low = Math.Min(ask, (long)Math.Floor(mid * (1 - err) / 50_000) * 50_000);
        long high = Math.Max(ask, (long)Math.Ceiling(mid * (1 + err) / 50_000) * 50_000);
        if (p.Contract is { Buyout: > 0 } c) { high = Math.Min(high, c.Buyout); low = Math.Min(low, high); }
        return new(Math.Max(0, low), high);
    }

    /// <summary>
    /// Run 364: what your scouts make of a bid before you send it. It reads their range, never the club's real price: a live
    /// read of that price would let you step the bid to the exact dollar. Tone: 2 good, 1 in doubt, 0 no.
    /// </summary>
    public static (string Text, int Tone) ScoutsRead(FeeRange range, long clause, TransferStance stance, long bid)
    {
        if (clause > 0 && bid >= clause) return ("Release clause: they can't refuse", 2);
        if (bid >= range.High) return ("They'd take it", 2);
        if (bid >= range.Low) return ("Might be enough", 1);
        if (bid >= range.Low * (stance == TransferStance.WontSell ? 0.85 : 0.75)) return ("Short, but they may talk", 1);
        if (stance == TransferStance.WontSell) return ("No sale without a premium", 0);
        return bid < range.Low * 0.5 ? ("Nowhere near", 0) : ("Well short", 0);
    }

    /// <summary>
    /// Will the player talk to the buying club at all? Good players won't drop to a clearly weaker league
    /// (unless they're near the end of their careers).
    /// </summary>
    public static string? WontJoin(Player p, double sellerScale, double buyerScale, DateOnly on) =>
        buyerScale < sellerScale * 0.8 && p.CurrentAbility >= 105 && p.Age(on) < 32
            ? $"{p.Name} doesn't want to move to a weaker league." : null;

    private static long Round(double v) => (long)Math.Round(v / 10_000) * 10_000;
}
