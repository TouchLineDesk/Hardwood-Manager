using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 458 (`danny-choices-dec16`): K79, the summer's steps on their own days; and K78's smallest part, the January
/// window's veteran bids and the "window closes tomorrow" story.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The day the summer began (the season's last day). Saved (optional) with the transfers, so the jump to the new
    /// season still lives the summer's world from its first day after the summer's clock has moved on.</summary>
    internal DateOnly? SummerBegan { get; set; }

    /// <summary>
    /// The summer's clock moves for a pro coach in work without a national job (a national coach's summer is walked day by
    /// day by his tournament, and a college coach's summer holds its day, as before; #1930).
    /// </summary>
    private bool SummerClockOn => Employed && !InCollege && NationalJobState.Code == null && Phase == SessionPhase.Offseason;

    /// <summary>Moves the summer's clock forward to <paramref name="day"/> (never back).</summary>
    private void SummerClockTo(DateOnly day)
    {
        if (!SummerClockOn || day <= Today) return;
        SummerBegan ??= Today;   // review (PR #539): a save from before v0.444.0 has no first day: it's today, before the move
        // Review: a federation's offer open when the clock moves keeps the days it had left (the summer used to stand still).
        var job = NationalJobState;
        int moved = day.DayNumber - Today.DayNumber;
        for (int i = 0; i < job.Offers.Count; i++)
            if (job.Offers[i].Expires >= Today) job.Offers[i] = job.Offers[i] with { Expires = job.Offers[i].Expires.AddDays(moved) };
        Today = day;
    }

    /// <summary>A drafted graduate's college program (the alumni record), or null.</summary>
    private string? SchoolOfGraduate(Player p) =>
        World.College is { } c && c.Alumni.TryGetValue(p.Id, out var a) && c.Program(a.ProgramId) is { } prog ? prog.FullName : null;

    /// <summary>H924 (run 568): where a man who has never played a pro season comes from ("Villanova (17 points a game)"), or null.</summary>
    internal string? FreshFromCollege(Player p)
    {
        if (InCollege || p.RookieSeason != League.Season + 1 || SchoolOfGraduate(p) is not { } school) return null;
        return World.College!.Season.Stats.TryGetValue(p.Id, out var st) && st.G > 0 ? $"{school} ({st.Ppg:0} points a game)" : school;
    }

    private int SummerYear => Offseason?.Date.Year ?? Today.Year;

    /// <summary>The first day of the summer the new season's jump lives from: the earliest of the summer's own day, a held
    /// national summer's day and today.</summary>
    private DateOnly SummerFirstDay()
    {
        var day = Today;
        if (SummerBegan is { } b && b < day) day = b;
        if (NationalJobState.SummerHeldOn is { } h && h < day) day = h;
        return day;
    }

    /// <summary>The digest's fortnight is counted from the summer's first day while the summer's clock runs, so a moved
    /// clock doesn't add a summer digest (the news budget).</summary>
    private DateOnly DigestDay => Phase == SessionPhase.Offseason && SummerBegan is { } b && b < Today ? b : Today;

    // ------------------------------------------------------------------------------------------
    // K78: the January window
    // ------------------------------------------------------------------------------------------

    private bool JanuaryWindowStories => Employed && !InCollege && League.Finance.OpenMarket && Phase == SessionPhase.RegularSeason
        && Today.Month == 1 && Today.Year == League.Season + 1;

    /// <summary>Each January day: the veteran bids on their days, the window-eve story on the 30th.</summary>
    private void JanuaryWindowDay()
    {
        if (!JanuaryWindowStories) return;
        if (Today.Day == VeteranBids.FirstDay) BidForVeterans(VeteranBids.FirstDayBids, salt: 1);
        else if (Today.Day == VeteranBids.SecondDay) BidForVeterans(VeteranBids.SecondDayBids, salt: 2);
        StarBidsJanuaryDay();   // run 484 (L4): bigger clubs bid for a lower club's best players on the 5th and 19th
        if (Today.Day == 30) WindowEve();   // H908 (run 564): read on the morning of the 31st, with a day left; it came on Feb 1
    }

    /// <summary>Your veterans (30+) whose deals end this summer, best first.</summary>
    public List<Player> ExpiringVeterans() => !Employed || InCollege ? new()
        : HumanTeam.Roster.Where(p => p.Age(Today) >= VeteranBids.MinAge && EndsThisSummer(p, HumanTeam) && !OnLoan(p))
            .OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();

    /// <summary>Computer clubs of your league's level or above that would use the veteran in their rotation bid for him.</summary>
    private void BidForVeterans(int count, int salt)
    {
        double myScale = MySalaryScale;
        int made = 0;
        foreach (var p in ExpiringVeterans())
        {
            if (made >= count) break;
            if (IncomingBids.Any(b => b.PlayerId == p.Id) || NoBidNow(p)) continue;
            // Review (PR #539): one veteran bid a man a window: a bid rejected on the 8th doesn't come back on the 22nd.
            if (Inbox.Any(m => m.Title == $"Bid for {p.Name}" && m.Date.Year == Today.Year && m.Date.Month == 1 && (m.Body.Contains("ends this summer") || m.Body.Contains(StarBidMark)))) continue;
            long value = ValueOf(p, myScale);
            if (value <= 0) continue;
            long fee = VeteranBids.Fee(value, VeteranBids.Unit(Seed, League.Season, p.Id, salt));
            if (PaidFor(p) is { } paid) fee = Math.Min(fee, (long)TransferMarket.Anchored(fee, paid, Today) / 10_000 * 10_000);
            if (fee <= 0) continue;
            var bidders = League.Teams.Concat(World.Competitions.Where(c => c.Profile.Kind != CompetitionKind.Continental).SelectMany(c => c.Clubs))
                .Where(t => t != HumanTeam && t.Money.Ready && ScaleOf(t) >= myScale - 1e-9 && t.Money.TransferBudget >= fee && !SoldLately(p, t))   // H319 (run 498)
                // a rotation piece for them: no better than their fifth-best player now, and at least their eighth
                .Where(t => t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(4).FirstOrDefault() <= p.CurrentAbility + 4
                         && t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(7).FirstOrDefault() <= p.CurrentAbility)
                .Where(t => WorthHisPay(p, t))   // H1043 (run L2): he brings his wage, so it must fit
                .OrderBy(t => t.Id).ToList();
            if (bidders.Count == 0) continue;
            var buyer = bidders[(int)(VeteranBids.Unit(Seed, League.Season, p.Id, salt + 10) * bidders.Count) % bidders.Count];
            var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = fee, Expires = new DateOnly(Today.Year, 1, 31) };
            IncomingBids.Add(bid);
            string wish = BiggerClubSays(bid, p, buyer, myScale).Wish;   // K104 (run 562): the framing below is the veteran's own
            long saved = (long)(p.Contract!.Salary * ShareOfSeasonLeft()) / 10_000 * 10_000;
            var rec = MyRecord;
            Post($"Bid for {p.Name}",
                $"{buyer.FullName} ({ContextOf(buyer).Name}) want {p.Name} for their run-in and have bid {Budgets.Money(fee)}. "
                + $"He's {p.Age(Today)} and his deal ends this summer, so this is the last window anyone will pay a fee for him.{wish} "
                + $"{(saved > 0 ? $"Selling saves {Budgets.Money(saved)} of his wages this season; your" : "Your")} front office values him at about {Budgets.Money(value)}.\n\n"
                + VeteranBids.Framing(rec.Wins, rec.Losses) + $" Accept or reject on the Transactions page by {bid.Expires:MMM d}.", "Transactions");
            made++;
        }
    }

    /// <summary>Names the day: it is written on the 30th and read on the 31st, so "tomorrow" was wrong on one of them.</summary>
    internal const string WindowEveTitle = "The window closes on January 31";

    /// <summary>The evening of January 30: the window closes the next night. One story with what's still open (it replaces the
    /// "window has shut" line of February 1, so the news budget holds).</summary>
    private void WindowEve()
    {
        var lines = new List<string>();
        foreach (var b in IncomingBids.Where(b => b.Expires > Today))   // one that ends tonight can't be answered tomorrow
            if (HumanTeam.Roster.FirstOrDefault(p => p.Id == b.PlayerId) is { } p && FindTeam(b.FromTeamId) is { } club)
                lines.Add($"{Possessive(club.FullName)} {Budgets.Money(b.Fee)} bid for {p.Name} is waiting for your answer.");
        foreach (var m in MyBids.Where(m => m.Open))
            lines.Add(m.Status == MyBidStatus.FeeAgreed ? $"{m.Club} accepted your fee for {m.Player}: agree his terms by January 31, or the deal falls through."
                : $"{m.Club} countered at {Budgets.Money(m.Counter)} for {m.Player}: bid again by January 31, or he stays.");
        foreach (var p in ForSaleNow().Where(p => !IncomingBids.Any(b => b.PlayerId == p.Id))) lines.Add($"{p.Name} is open to offers, with no bid on the table.");   // K78 (run 612)
        var unbid = ExpiringVeterans().Where(p => !IncomingBids.Any(b => b.PlayerId == p.Id) && !UpForSale(p)).Take(3).ToList();
        if (unbid.Count > 0)
            lines.Add($"Expiring and 30 or over, with no bid on the table: {string.Join(", ", unbid.Select(p => $"{p.Name} ({p.Age(Today)}, CA {p.CurrentAbility})"))}. {(unbid.Count == 1 ? "He stays" : "They stay")} for the run-in, and can leave for nothing in the summer.");   // H832 (run 550); a man open to offers has his own line
        var rec = MyRecord;
        string head = $"The January window closes on the night of January 31. After that nobody joins or leaves until the summer. You're {rec.Wins}-{rec.Losses}.";
        Post(WindowEveTitle, head + (lines.Count == 0 ? "\n\nNothing is open: no bids for your players and none of yours waiting." : "\n\n" + string.Join("\n", lines)), "Transactions");
    }

    /// <summary>Whether the window-eve story was told two days ago, for February 1 (read from the inbox, so it survives a reload).</summary>
    private bool WindowEveTold => Inbox.Any(m => m.Title == WindowEveTitle && m.Date == Today.AddDays(-2));
}
