namespace Hardwood.Core.Season;

/// <summary>
/// Run 484 (USA depth plan L4; the critic's K78, pyramid half): bigger clubs bid in each window for a lower US club's best
/// players. The draws are hashed from (seed, season, player, salt), like <see cref="VeteranBids"/>, so the world's random
/// stream doesn't move and a reload makes the same bids.
/// </summary>
public static class StarBids
{
    /// <summary>The January days the bids come (between the veteran bids' 8th and 22nd).</summary>
    public const int FirstDay = 5, SecondDay = 19;
    /// <summary>How many of your best players draw a bid on each January day, and on the day free agency opens.</summary>
    public const int JanuaryBids = 1, SummerBids = 2;
    /// <summary>Your best players by ability that bigger clubs look at.</summary>
    public const int Considered = 3;
    /// <summary>The oldest a player a bigger club pays a fee for here.</summary>
    public const int MaxAge = 31;
    /// <summary>A buyer's league must pay at least this much more than yours (its salary scale) to count as bigger.</summary>
    public const double BiggerBy = 1.25;

    /// <summary>The fee: 100–140% of his value at your club (a bigger club pays up to take him), in $10K steps.</summary>
    public static long Fee(long value, double u) => (long)(value * (1.0 + 0.4 * u)) / 10_000 * 10_000;

    /// <summary>Whether he wants to go, in words: a clear pay rise at a bigger club, or he'd listen but is settled.</summary>
    public static bool WantsToGo(long wageNow, long wageThere) => wageThere >= wageNow * 1.2;

    /// <summary>What a fee plus the wages it frees would buy: two signings at about half of it each.</summary>
    public static long EachOfTwo(long fee, long wagesSaved) => (fee + wagesSaved) / 2 / 10_000 * 10_000;

    /// <summary>
    /// The assistant's framing of the choice. <paramref name="raceLine"/> is where the club stands in its promotion race
    /// (null in the summer or outside one); <paramref name="inRace"/> says whether the club is in the race (top, or within four
    /// games), <paramref name="alive"/> whether the promotion place can still be won at all.
    /// </summary>
    public static string Framing(long fee, long wagesSaved, string? raceLine, bool inRace, bool summer, bool alive = false)
    {
        string fund = $"selling funds two signings at about {Budgets.Money(EachOfTwo(fee, wagesSaved))} each";
        if (summer) return $"Your assistant: \"{Capital(fund)}, or keep him for next season's push. A club at our level can't turn down money like this often.\"";
        if (raceLine != null && inRace) return $"Your assistant: \"{raceLine} Keep him for the promotion push, or {fund}.\"";
        if (raceLine != null) return $"Your assistant: \"{raceLine} The promotion place is {(alive ? "a long way off" : "out of reach this season")}: {fund}, and he leaves on a high.\"";
        return $"Your assistant: \"{Capital(fund)}, or keep him for the run-in.\"";
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
