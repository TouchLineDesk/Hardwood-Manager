namespace Hardwood.Core.Season;

/// <summary>
/// Run 488 (USA depth plan L6, part 1; Danny's answer 2, Dec 17: "loans: yes, any player"): a player at a club in the US
/// leagues goes down to a lower US club for the rest of the season, and comes back when either club's season is over. The
/// borrower pays a share of his wages (the fewer tiers between the clubs, the bigger the share); his parent club pays the rest
/// and keeps his contract. There are still no affiliate or farm links: a loan is one deal, one season.
/// <para>Part 1 is the human's side: offers of a bigger club's young player to a lower club's coach, and requests from lower clubs
/// for a coach's young players, on fixed days (Oct 18, Jan 3 and Jan 12). Part 2 (run 489): computer clubs' own loans, minutes
/// promised and recalls. The draws are hashed (<see cref="SummerCalendar"/>'s <c>VeteranBids.Unit</c>), so the world's random
/// stream doesn't move and a reload makes the same offers.</para>
/// </summary>
public static class Loans
{
    /// <summary>The days loan offers and requests come: before the lower leagues' opening night, and twice in the January window.</summary>
    public const int PreseasonMonth = 10, PreseasonDay = 18, JanuaryFirst = 3, JanuarySecond = 12;
    /// <summary>The oldest player a club offers on loan, or asks to borrow (a young player who needs minutes).</summary>
    public const int MaxAge = 24;
    /// <summary>A parent club lends only a player outside its best this many (its rotation).</summary>
    public const int ParentKeeps = 9;
    /// <summary>A borrower wants a player who would be one of its best this many (in its rotation, so he plays).</summary>
    public const int BorrowerStarts = 7;
    /// <summary>How long an offer or request stays open.</summary>
    public const int OpenDays = 7;

    /// <summary>The share of his wages the borrower pays: half one tier down, 30% two, 15% three or four.</summary>
    public static double BorrowerShare(int tiersDown) => tiersDown <= 1 ? 0.5 : tiersDown == 2 ? 0.3 : 0.15;

    /// <summary>The borrower's part of an annual wage, in $10K steps (at least $10K).</summary>
    public static long BorrowerPays(long salary, int tiersDown) => Math.Max(10_000, (long)(salary * BorrowerShare(tiersDown)) / 10_000 * 10_000);

    /// <summary>H677 (run 516): the least share of his wage a borrower pays, however tight its wage room (an NBA club lent a
    /// CA 106 forward to a tier-5 club for $10K of his $4.8M, "0%").</summary>
    public const double MinShare = 0.10;

    /// <summary>The least a borrower pays: <see cref="MinShare"/> of the wage, in $10K steps (at least $10K).</summary>
    public static long FloorPays(long salary) => Math.Max(10_000, (long)Math.Ceiling(salary * MinShare / 10_000.0) * 10_000);

    /// <summary>What the borrower pays: its share, or less when that is all its wage room holds (the parent wants him to play,
    /// and pays the rest), but never under <see cref="FloorPays"/>; null when the room can't hold that floor (the parent lends
    /// him elsewhere).</summary>
    public static long? PaysWithin(long salary, int tiersDown, long room)
    {
        long share = BorrowerPays(salary, tiersDown);
        long floor = Math.Min(share, FloorPays(salary));
        long pays = Math.Min(share, Math.Max(0, room) / 10_000 * 10_000);
        return pays >= floor && pays >= 10_000 ? pays : null;
    }

    /// <summary>The share of a season a loan covers that was paid on its first day: the share of the borrower's games left.</summary>
    public static long PaidNow(long borrowerPays, double shareLeft) => (long)(borrowerPays * Math.Clamp(shareLeft, 0, 1)) / 10_000 * 10_000;

    // ---- Part 2 (run 489): minutes promised, recalls and computer clubs' own loans ----

    /// <summary>The minutes a game a borrower promises a player it takes on loan (he came to play).</summary>
    public const double PromisedMinutes = 20;
    /// <summary>The borrower's games between checks on the promise.</summary>
    public const int JudgeGames = 8;
    /// <summary>A block within this many minutes a game of the promise counts as kept.</summary>
    public const double Slack = 3;
    /// <summary>What a broken block costs his morale.</summary>
    public const double BrokenMorale = 8;
    /// <summary>The days a parent waits before it may recall a player it lent.</summary>
    public const int RecallAfterDays = 21;
    /// <summary>The chance a lower US club borrows on one of the computer clubs' loan days (Oct 18, Jan 3).</summary>
    public const double ComputerChance = 0.12;
    /// <summary>At most this many computer clubs' loans start on one day, across the whole pyramid.</summary>
    public const int ComputerPerDay = 10;
    /// <summary>A computer club borrows from at most this many tiers above it.</summary>
    public const int ComputerReach = 2;

    /// <summary>Whether a block of games kept the promise.</summary>
    public static bool Kept(double minutes, int games, double promised) => games <= 0 || minutes / games >= promised - Slack;

    /// <summary>What the parent gives back when it recalls him early: the borrower's part for the games it won't have him.</summary>
    public static long Refund(long borrowerPays, double shareLeft) => PaidNow(borrowerPays, shareLeft);

    /// <summary>H675 (run 502): the gap from your club's side: "one tier above you", "four tiers below you".</summary>
    public static string TiersFromYou(int tiers, bool above)
    {
        string n = tiers switch { 1 => "one tier", 2 => "two tiers", 3 => "three tiers", 4 => "four tiers", _ => $"{tiers} tiers" };
        return $"{n} {(above ? "above" : "below")} you";
    }

    /// <summary>H675 (run 502): "best", "2nd-best".</summary>
    public static string Best(int rank) => rank <= 1 ? "best" : $"{CareerWatch.Ordinal(rank)}-best";

    /// <summary>"one tier down", "two tiers down".</summary>
    public static string TiersWords(int tiersDown) => tiersDown switch { 1 => "one tier down", 2 => "two tiers down", 3 => "three tiers down", _ => $"{tiersDown} tiers down" };
}

/// <summary>A loan in force: the player is on the borrower's roster on a contract showing the borrower's part of his wage.</summary>
public sealed class LoanDeal
{
    public int PlayerId { get; set; }
    /// <summary>The club that owns his contract, and gets him back.</summary>
    public int ParentId { get; set; }
    public int BorrowerId { get; set; }
    /// <summary>His full annual salary, restored when he goes back.</summary>
    public long FullSalary { get; set; }
    /// <summary>The borrower's part of it (his contract shows this while he's away).</summary>
    public long BorrowerPays { get; set; }
    public DateOnly Since { get; set; }
    /// <summary>The borrower's games before he came, to count his games there.</summary>
    public int GamesBefore { get; set; }
    /// <summary>Run 489: the minutes a game the borrower promised (only when you borrow; 0 for none). Optional in the save.</summary>
    public double PromisedMinutes { get; set; }
    /// <summary>Run 489: the borrower's games played at the last check of the promise (starts at <see cref="GamesBefore"/>).</summary>
    public int JudgedAt { get; set; }
    /// <summary>Run 489: his minutes at the last check.</summary>
    public double MinutesAtJudge { get; set; }
    /// <summary>Run 489: the parent has warned that he isn't playing (a second short block brings him home).</summary>
    public bool Warned { get; set; }
    /// <summary>Run 612: the weeks he had been with you when you lent him, given back when he returns: he isn't a new face. Optional in the save.</summary>
    public int WeeksHere { get; set; }
}

/// <summary>An open loan offer (a club offers you its player) or request (a club asks to borrow yours).</summary>
public sealed class LoanOffer
{
    public int PlayerId { get; set; }
    public int ParentId { get; set; }
    public int BorrowerId { get; set; }
    /// <summary>The borrower's part of his annual wage.</summary>
    public long BorrowerPays { get; set; }
    public DateOnly Expires { get; set; }
    /// <summary>True when a club asks to borrow your player; false when a club offers you theirs.</summary>
    public bool ForYourPlayer { get; set; }
}
