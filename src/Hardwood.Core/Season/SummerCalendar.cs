namespace Hardwood.Core.Season;

/// <summary>
/// K79 (run 458, `danny-choices-dec16`): the summer's steps on their own days. Before, every summer message bore the day the
/// season ended (Washington's review, lottery, draft, "Free agency is open" and the end-of-summer fill all on May 8). The
/// summer's clock now moves to each step's day as the coach presses Continue: draft night, free agency's opening, and the
/// summer's close (the end-of-summer fill). Pure; no random draw.
/// </summary>
public static class SummerCalendar
{
    /// <summary>Draft night: the last Thursday on or before June 27 of the summer's year (the real draft's late-June slot).</summary>
    public static DateOnly DraftNight(int year)
    {
        var d = new DateOnly(year, 6, 27);
        while (d.DayOfWeek != DayOfWeek.Thursday) d = d.AddDays(-1);
        return d;
    }

    /// <summary>Free agency opens on July 1 (the day summer contracts are dated, <see cref="Offseason.Date"/>).</summary>
    public static DateOnly FreeAgencyOpens(int year) => new(year, 7, 1);

    /// <summary>The summer's close: the end-of-summer fill and the director's last signings, before any league's preseason
    /// (the earliest leagues abroad open in mid-September).</summary>
    public static DateOnly SummerCloses(int year) => new(year, 8, 31);
}

/// <summary>
/// K78's smallest part (run 458, `danny-choices-dec16`): in the January window computer clubs bid for a club's veterans
/// (30+) on expiring deals, the last window anyone pays a fee for them. Pure helpers; choices by a stable FNV-1a hash of the
/// world's seed, the season and the player (never the session's random stream, so seeded worlds don't move).
/// </summary>
public static class VeteranBids
{
    /// <summary>The January days the bids come (two a window at most on the first, one more on the second).</summary>
    public const int FirstDay = 8, SecondDay = 22;
    /// <summary>The youngest a "veteran" is.</summary>
    public const int MinAge = 30;
    /// <summary>How many of your veterans draw a bid on <see cref="FirstDay"/> / <see cref="SecondDay"/>.</summary>
    public const int FirstDayBids = 2, SecondDayBids = 1;

    /// <summary>A stable unit draw in [0, 1) for one (seed, season, player, salt).</summary>
    public static double Unit(ulong seed, int season, int playerId, int salt)
    {
        uint h = 2166136261;
        static uint Mix(uint h, ulong v, int bytes) { for (int i = 0; i < bytes; i++) { h ^= (byte)(v >> (8 * i)); h *= 16777619; } return h; }
        h = Mix(h, seed, 8); h = Mix(h, (ulong)(uint)season, 4); h = Mix(h, (ulong)(uint)playerId, 4); h = Mix(h, (ulong)(uint)salt, 4);
        return h / 4294967296.0;
    }

    /// <summary>The fee for an expiring veteran: 80–110% of his value (which already prices one year left), in $10K steps.</summary>
    public static long Fee(long value, double u) => (long)(value * (0.8 + 0.3 * u)) / 10_000 * 10_000;

    /// <summary>The coach's choice in words, by the club's record so far: a winning club has a push to keep him for.</summary>
    public static string Framing(int wins, int losses) => wins + losses == 0 ? "Keep him, or take the fee and the wage room."
        : wins >= losses ? $"You're {wins}-{losses}: keep him for the playoff push, or take the fee and the wage room."
        : $"You're {wins}-{losses}: a fee now beats watching him walk for nothing in the summer.";
}
