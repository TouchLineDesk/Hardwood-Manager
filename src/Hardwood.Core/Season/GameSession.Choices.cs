using System.Globalization;
using System.Text.RegularExpressions;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>What selling a man would move: your bank, your wage room and the average ability of your best eight, before and after.</summary>
public sealed record SaleEffect(long BankNow, long BankThen, long RoomNow, long RoomThen, double BestNow, double BestThen);

/// <summary>What lending a man would move: the part of his yearly wage you pay, and his place by ability here and there.</summary>
public sealed record LoanEffect(long PaysNow, long PaysThen, int PlaceHere, int PlaceThere);

/// <summary>Run 614 (`danny-inbox-decisions-jan2`): a bid for your player or a request to borrow him, as one choice in the Inbox. Everything
/// here only reads: what an answer would do, which message a bid came in, and what became of a message that is no longer open.</summary>
public sealed partial class GameSession
{
    /// <summary>How many men "your best eight" counts.</summary>
    public const int BestMen = 8;

    /// <summary>What accepting this bid would do (null when he or the club is gone). <see cref="AcceptBid"/> does the same sums.</summary>
    public SaleEffect? IfSold(IncomingBid bid)
    {
        if (!Employed || HumanTeam.Roster.FirstOrDefault(x => x.Id == bid.PlayerId) is not { } p) return null;
        bool counted = !MyExpiring.Contains(p);   // a deal that is up is off the books already
        long committed = MyCommittedWages - (counted ? p.Contract?.Salary ?? 0 : 0);
        int signed = HumanTeam.Roster.Count(x => x != p && !MyExpiring.Contains(x)) + (Phase == SessionPhase.Offseason ? PendingCommitments(HumanTeam).count : 0);
        long reserve = Math.Max(0, MyRosterMin - signed - 1) * (long)(League.Finance.MinSalary * MyTalksScale);
        return new(HumanTeam.Money.Balance, HumanTeam.Money.Balance + bid.Fee, MyWageRoom, SummerBudgetWithout(p, committed, bid.Fee) - committed - MyReservedWages - reserve,
            BestAverage(null), BestAverage(p));
    }

    private double BestAverage(Player? without) =>
        HumanTeam.Roster.Where(x => x != without).Select(x => (double)x.CurrentAbility).OrderByDescending(x => x).Take(BestMen).DefaultIfEmpty(0).Average();

    /// <summary>What lending him would do (null when he or the club is gone).</summary>
    public LoanEffect? IfLent(LoanOffer o)
    {
        if (!Employed || !o.ForYourPlayer || HumanTeam.Roster.FirstOrDefault(x => x.Id == o.PlayerId) is not { } p || FindTeam(o.BorrowerId) is not { } there) return null;
        long wage = p.Contract?.Salary ?? 0;
        return new(wage, wage - Math.Min(o.BorrowerPays, wage), PlaceIn(HumanTeam, p), PlaceIn(there, p));
    }

    /// <summary>His place in a squad by ability (1 is the best), as the loan letter counts it.</summary>
    public static int PlaceIn(Team t, Player p) => 1 + t.Roster.Count(x => x != p && x.CurrentAbility > p.CurrentAbility);

    // ---- the letters

    private const string BidLetter = "Bid for ", LoanLetter = "Loan request: ";

    /// <summary>The bids for your players you can answer now, the ones that lapse first at the front.</summary>
    public List<IncomingBid> BidsToAnswer() => RosterMovesClosed != null ? new()
        : OpenBids.Where(b => HumanTeam.Roster.Any(p => p.Id == b.PlayerId) && FindTeam(b.FromTeamId) != null).OrderBy(b => b.Expires).ThenByDescending(b => b.Fee).ThenBy(b => b.FromTeamId).ToList();

    /// <summary>The requests to borrow your players you can answer now.</summary>
    public List<LoanOffer> RequestsToAnswer() => RosterMovesClosed != null ? new()
        : LoanOffers.Where(o => o.ForYourPlayer && o.Expires >= Today && HumanTeam.Roster.Any(p => p.Id == o.PlayerId) && FindTeam(o.BorrowerId) != null).OrderBy(o => o.Expires).ThenBy(o => o.PlayerId).ToList();

    /// <summary>The message this bid came in, or null when it has been deleted.</summary>
    public InboxMessage? LetterOf(IncomingBid b) => LetterFrom(BidLetter, b.PlayerId, b.FromTeamId, b.Expires);
    public InboxMessage? LetterOf(LoanOffer o) => LetterFrom(LoanLetter, o.PlayerId, o.BorrowerId, o.Expires);

    private InboxMessage? LetterFrom(string kind, int player, int club, DateOnly expires)
    {
        if (HumanTeam.Roster.FirstOrDefault(x => x.Id == player) is not { } p || FindTeam(club) is not { } t) return null;
        // No bid stands for more than a month (January 1 to 31), so last season's letter from the same club isn't this one's.
        string title = kind + p.Name;
        return Inbox.Where(m => m.Title == title && m.Date >= expires.AddDays(-31) && NamesClub(m.Body, t.FullName)).MaxBy(m => m.Id);
    }

    /// <summary>A letter names each club that asks as "Denver Nuggets (NBA)", at the start of a line or a sentence.</summary>
    private static bool NamesClub(string body, string club)
    {
        for (int at = body.IndexOf(club + " (", StringComparison.Ordinal); at >= 0; at = body.IndexOf(club + " (", at + 1, StringComparison.Ordinal))
            if (at == 0 || body[at - 1] == '\n' || at > 1 && body[at - 1] == ' ' && body[at - 2] == '.') return true;
        return false;
    }

    /// <summary>A letter that brought a bid for your player, or a request to borrow him.</summary>
    public static bool IsMarketLetter(InboxMessage m) => m.Category == "Transactions"
        && (m.Title.StartsWith(BidLetter, StringComparison.Ordinal) || m.Title.StartsWith(LoanLetter, StringComparison.Ordinal));

    [GeneratedRegex(@"\s*Accept or (?:reject|decline) on the Transactions page(?: \(Bids for your players\))? by ([^\n]+?)\.\s*$")]
    private static partial Regex AskedBy();

    /// <summary>The last day a letter can be answered, as it says itself (null when it doesn't).</summary>
    public static DateOnly? AnswerBy(InboxMessage m)
    {
        if (AskedBy().Match(m.Body) is not { Success: true } hit) return null;
        string day = hit.Groups[1].Value;
        foreach (var c in new[] { CultureInfo.CurrentCulture, CultureInfo.InvariantCulture })
            if (DateTime.TryParseExact($"{day} {m.Date.Year}", "MMM d yyyy", c, DateTimeStyles.None, out var d))
                return DateOnly.FromDateTime(d) is var on && on < m.Date ? on.AddYears(1) : on;
        return null;
    }

    /// <summary>The letter's words without the last line, which asks for an answer: once it's settled there is nothing to answer.</summary>
    public static string WithoutTheAsk(InboxMessage m) => AskedBy().Replace(m.Body, "");

    /// <summary>What became of a bid or a loan request that can't be answered any more: a short word for the list ("lapsed Jan 18") and a
    /// sentence. Null while it is open, and for any other message. Read from the transfer log and the messages that followed: nothing is kept for it.</summary>
    public (string Short, string Says)? WhatBecameOf(InboxMessage m)
    {
        if (!IsMarketLetter(m)) return null;
        bool loan = m.Title.StartsWith(LoanLetter, StringComparison.Ordinal);
        string name = m.Title[(loan ? LoanLetter : BidLetter).Length..];
        if (loan ? RequestsToAnswer().Any(o => LetterOf(o) == m) : BidsToAnswer().Any(b => LetterOf(b) == m)) return null;
        if (!Employed || m.Date < Job.HiredOn) return ("closed", "You have left that club, so there is nothing to answer.");
        static string D(DateOnly d) => d.ToString("MMM d", CultureInfo.InvariantCulture);
        var by = AnswerBy(m);
        var last = by ?? m.Date.AddDays(31);
        bool During(DateOnly d) => d >= m.Date && d <= last;
        var after = Inbox.Where(x => x.Id > m.Id && During(x.Date) && (x.Category is "Transactions" or "Roster")).OrderBy(x => x.Id).ToList();

        // A club can come back for the same man while this letter's days still run: what follows its later letter belongs to that one.
        var later = Inbox.Where(x => x.Id > m.Id && x.Title == m.Title).ToList();
        // An answer is only known from the messages after the letter. When one of those has been deleted, all that is sure is that its last day has gone.
        int next = Inbox.Where(x => x.Id > m.Id && x.Date > last).Select(x => x.Id).DefaultIfEmpty(_nextMessageId).Min();
        bool whole = Inbox.Count(x => x.Id >= m.Id && x.Id < next) == next - m.Id;
        bool Ours(string club, int before) => NamesClub(m.Body, club) && !later.Any(x => x.Id < before && NamesClub(x.Body, club));

        if (TransferLog.LastOrDefault(r => r.Player == name && r.FromTeamId == HumanTeam.Id && During(r.Date)) is { } sale)
            return !loan && NamesClub(m.Body, sale.To) && !later.Any(x => x.Date <= sale.Date && NamesClub(x.Body, sale.To)) ? ($"sold {D(sale.Date)}", $"Sold to {sale.To} for {Budgets.Money(sale.Fee)} on {D(sale.Date)}.")
                : ($"closed {D(sale.Date)}", $"{name} joined {sale.To} on {D(sale.Date)}, so this is closed.");
        if (after.FirstOrDefault(x => x.Title.StartsWith($"On loan: {name} to ", StringComparison.Ordinal)) is { } lent)
        {
            string to = lent.Title[$"On loan: {name} to ".Length..];
            return loan && NamesClub(m.Body, to) ? ($"lent {D(lent.Date)}", $"He joined {to} on loan on {D(lent.Date)}.") : ($"closed {D(lent.Date)}", $"{name} went to {to} on loan on {D(lent.Date)}, so this is closed.");
        }
        if (loan)
        {
            if (after.FirstOrDefault(x => x.Title == $"Loan turned down: {name}") is { } no) return ($"turned down {D(no.Date)}", $"You turned it down on {D(no.Date)}: {name} stayed with you.");
        }
        else
        {
            // One letter can bring several clubs, and each bid has its own end.
            var clubs = new List<(string Club, string Short, string Says)>();
            foreach (var x in after)
            {
                if (x.Title == $"Bid rejected: {name}" && Regex.Match(x.Body, @"M bid from (.+) for ") is { Success: true } r && Ours(r.Groups[1].Value, x.Id))
                    clubs.Add((r.Groups[1].Value, $"turned down {D(x.Date)}", $"You turned down {r.Groups[1].Value} on {D(x.Date)}."));
                else if (x.Title == $"{name} stays" && Regex.Match(x.Body, @"couldn't agree terms with (.+)\. He stays") is { Success: true } f && Ours(f.Groups[1].Value, x.Id))
                    clubs.Add((f.Groups[1].Value, $"fell through {D(x.Date)}", $"You accepted {f.Groups[1].Value}'s bid on {D(x.Date)}, but he couldn't agree terms with them and stayed."));
            }
            if (clubs.Count > 0)
            {
                int asked = Math.Max(1, Regex.Matches(m.Body, @"\) (?:have )?bid \$").Count), left = asked - clubs.Select(x => x.Club).Distinct().Count();
                string rest = left <= 0 || !whole ? "" : by is { } end && Today > end ? $" The other {(left == 1 ? "bid" : "bids")} lapsed on {D(end)}." : $" The other {(left == 1 ? "bid is" : "bids are")} off the table too.";
                return (clubs[^1].Short, string.Join(" ", clubs.Select(x => x.Says)) + rest);
            }
        }
        bool past = by is { } lastDay && Today > lastDay;
        bool mine = HumanTeam.Roster.Any(p => p.Name == name) || ActiveLoans.Any(l => l.ParentId == HumanTeam.Id && FindPlayer(l.PlayerId)?.Name == name);
        if (past) return whole && mine ? ($"lapsed {D(last)}", $"It lapsed on {D(last)}.") : ("closed", $"Its last day was {D(last)}.");
        return ("closed", mine ? "It is off the table, so there is nothing to answer." : $"{name} isn't your player any more, so there is nothing to answer.");
    }
}
