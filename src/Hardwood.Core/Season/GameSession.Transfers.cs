using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>A computer club's bid for one of your players, waiting for your answer.</summary>
public sealed class IncomingBid
{
    public int PlayerId { get; set; }
    public int FromTeamId { get; set; }
    public long Fee { get; set; }
    public DateOnly Expires { get; set; }
    /// <summary>K100 (run 558): a star bid he wants to take, and what they'd pay him a year. Older saves load with neither.</summary>
    public bool WantsToGo { get; set; }
    public long WageThere { get; set; }
}

/// <summary>Where one of your bids stands (Danny, #447: "i cant tell who ive given bids to and for how much").</summary>
public enum MyBidStatus { FeeAgreed, Signed, Countered, Rejected, FellThrough, TermsFailed, Withdrawn }

/// <summary>
/// One player you've bid for this window: your latest offer, the club's answer and reaction, and what happened next
/// (the "My bids" list on the Transactions page, D54). One row per player per window; a new bid updates it.
/// </summary>
public sealed class MyBid
{
    public int PlayerId { get; set; }
    public string Player { get; set; } = "";
    public int ClubId { get; set; }
    public string Club { get; set; } = "";
    /// <summary>The window it was made in, e.g. "Summer 2026" or "January 2027".</summary>
    public string Window { get; set; } = "";
    public long Fee { get; set; }
    /// <summary>How many bids you've made for him this window.</summary>
    public int Bids { get; set; } = 1;
    public MyBidStatus Status { get; set; }
    /// <summary>The club's price when they countered (or what they'd want after a rejection, never shown).</summary>
    public long Counter { get; set; }
    /// <summary>The club's reaction in plain words ("Close", "Well short").</summary>
    public string Reaction { get; set; } = "";
    /// <summary>The day the club answered (clubs answer the day you bid).</summary>
    public DateOnly Answered { get; set; }
    /// <summary>His wage and years once he signs.</summary>
    public long Wage { get; set; }
    public int Years { get; set; }
    /// <summary>Why it fell through, when it did.</summary>
    public string Note { get; set; } = "";
    public bool Open => Status is MyBidStatus.FeeAgreed or MyBidStatus.Countered;
}

/// <summary>
/// The transfer market for your club and the computer's (decision #87). Windows: the whole summer and January.
/// You bid for a player under contract; once the fee is agreed you talk personal terms with him (the same contract
/// talks as free agents) and the deal completes when he signs. Computer clubs buy and sell among themselves and bid
/// for your players; you accept or turn those bids down.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Completed transfers this session's career (latest last; the most recent 150 are kept).</summary>
    public List<TransferRecord> TransferLog { get; } = new();
    /// <summary>Bids for your players waiting for an answer.</summary>
    public List<IncomingBid> IncomingBids { get; } = new();
    /// <summary>Players whose fee you've agreed (player id → fee), waiting on personal terms until the window shuts.</summary>
    public Dictionary<int, long> AgreedFees { get; } = new();
    /// <summary>Your bids this window and the last (D54), newest first.</summary>
    public List<MyBid> MyBids { get; } = new();

    /// <summary>Run 364: the players on your transfer shortlist (Transactions › Find players › Your shortlist), by id.</summary>
    public List<int> TransferTargets { get; } = new();

    /// <summary>Put a player on your transfer shortlist or take him off; true when he's on it now.</summary>
    public bool ToggleTarget(Player p)
    {
        bool on = !TransferTargets.Remove(p.Id);
        if (on) TransferTargets.Add(p.Id);
        SaveNow();
        return on;
    }

    /// <summary>Run 364: walk away from a club's counter. Nothing was agreed, so nothing is owed; you can bid again this window.</summary>
    public void WithdrawBid(MyBid bid)
    {
        if (bid.Status != MyBidStatus.Countered) return;
        bid.Status = MyBidStatus.Withdrawn;
        bid.Note = "You walked away.";
        bid.Answered = Today;
        SaveNow();
    }

    /// <summary>The window's name for the My bids list.</summary>
    public string WindowName => Phase == SessionPhase.Offseason ? $"Summer {Today.Year}" : $"January {Today.Year}";

    /// <summary>How long a settled bid stays on My bids after the club's answer (Danny, D54 C: "a week").</summary>
    public const int SettledBidDays = 7;

    /// <summary>The bids to show: this window's while it's open, otherwise the last window's. A settled bid (signed, turned
    /// down, fallen through) drops off a week after the answer (D54 C); a live one (fee agreed, countered) stays.</summary>
    public List<MyBid> BidsToShow() => WindowBids().Where(b => b.Open || Today <= b.Answered.AddDays(SettledBidDays)).ToList();

    /// <summary>Every bid in the window the list is about, including those that have dropped off.</summary>
    public List<MyBid> WindowBids()
    {
        if (MyBids.Count == 0) return new();
        string w = WindowOpen ? WindowName : MyBids[0].Window;
        return MyBids.Where(b => b.Window == w).ToList();
    }

    /// <summary>The player a bid was for, wherever he is now (his old club, your roster, or elsewhere).</summary>
    public Player? BidPlayer(MyBid b) =>
        FindTeam(b.ClubId)?.Roster.FirstOrDefault(x => x.Id == b.PlayerId) ?? HumanTeam.Roster.FirstOrDefault(x => x.Id == b.PlayerId)
        ?? Market().Select(x => x.player).FirstOrDefault(x => x.Id == b.PlayerId) ?? League.FreeAgents.FirstOrDefault(x => x.Id == b.PlayerId);

    /// <summary>Run 364 (review): what's left of the transfer budget once the fees you've agreed are kept back. Each bid was checked
    /// against the whole budget, so $10M could agree three $10M fees. <paramref name="except"/>: a new bid for him replaces his.</summary>
    public long TransferBudgetLeft(Player? except = null) => Math.Max(0, HumanTeam.Money.TransferBudget + ContenderFund - AgreedFees.Where(a => a.Key != except?.Id).Sum(a => a.Value));   // H665 (run 483): plus the contender's push

    /// <summary>His agent has ended the talks for this window.</summary>
    public bool TalksAreOver(Player p) => _talksOver.Contains(p.Id);

    /// <summary>Run 364 (review): a bid is for a player at that club. Once he isn't there (let go, or
    /// signed elsewhere) the bid ends and no fee is owed.</summary>
    private void SettleFreedBids()
    {
        if (!MyBids.Any(b => b.Open)) return;
        foreach (var b in MyBids.Where(b => b.Open && FindTeam(b.ClubId)?.Roster.Any(p => p.Id == b.PlayerId) != true))
        {
            b.Status = MyBidStatus.FellThrough; b.Note = League.FreeAgents.Any(p => p.Id == b.PlayerId) ? "His club let him go: he's a free agent now, with no fee to pay." : $"He left {b.Club}."; b.Answered = Today;
            AgreedFees.Remove(b.PlayerId);
        }
    }

    /// <summary>The club's reaction to a bid, in plain words, from the same price their answer used.</summary>
    public static string Reaction(BidReply reply, long fee, StanceInfo stance)
    {
        double r = reply.Fee <= 0 ? 1 : (double)fee / reply.Fee;
        return reply.Answer switch
        {
            BidAnswer.Accepted when reply.Text.Contains("release clause") => "Release clause: can't refuse",
            BidAnswer.Accepted => "They'd take it",
            BidAnswer.Countered => r >= 0.92 ? "Close: they want a little more" : "Short, but they'll talk",
            _ when stance.Stance == TransferStance.WontSell && r >= 0.75 => "No sale without a premium",
            _ => r < 0.5 ? "Nowhere near: they're insulted" : "Well short",
        };
    }

    private void RecordBid(Player p, Team seller, long fee, BidReply reply)
    {
        var stance = TransferMarket.Stance(p, seller);
        string window = WindowName;
        var row = MyBids.FirstOrDefault(b => b.PlayerId == p.Id && b.Window == window);
        if (row == null) { row = new MyBid { PlayerId = p.Id, Window = window, Bids = 0 }; MyBids.Insert(0, row); }
        else { MyBids.Remove(row); MyBids.Insert(0, row); }
        row.Player = p.Name; row.ClubId = seller.Id; row.Club = seller.FullName; row.Fee = fee; row.Bids++;
        row.Status = reply.Answer switch { BidAnswer.Accepted => MyBidStatus.FeeAgreed, BidAnswer.Countered => MyBidStatus.Countered, _ => MyBidStatus.Rejected };
        row.Counter = reply.Answer == BidAnswer.Countered ? reply.Fee : 0;
        row.Reaction = Reaction(reply, fee, stance);
        row.Answered = Today;
        row.Note = "";
        // Keep this window and the one before.
        var keep = MyBids.Select(b => b.Window).Distinct().Take(2).ToHashSet();
        MyBids.RemoveAll(b => !keep.Contains(b.Window));
    }

    /// <summary>The window shut: fees agreed without terms fall through (the rows stay to read until the next window).</summary>
    private void BidsWindowShut()
    {
        foreach (var b in MyBids.Where(b => b.Open))
        {
            if (b.Status == MyBidStatus.FeeAgreed) { b.Status = MyBidStatus.FellThrough; b.Note = "The window shut before he agreed terms."; }
            else { b.Status = MyBidStatus.FellThrough; b.Note = "The window shut before you bid again."; }
        }
    }

    /// <summary>A club's wage level: 1 in the NABL, its league's scale abroad. H804 (run 597): 1 for a club that goes up into the top league this
    /// summer, so nobody buys the men it has just signed at a tenth of their price.</summary>
    public double ScaleOf(Team t) =>
        League.Teams.Contains(t) || SummerGoingUp(t) ? 1 : World.Competitions.FirstOrDefault(c => c.Clubs.Contains(t))?.Profile.SalaryScale ?? 0.12;

    /// <summary>The summer (the whole offseason) and January.</summary>
    public bool WindowOpen => Phase == SessionPhase.Offseason || Today.Month == 1;
    public string WindowText => Phase == SessionPhase.Offseason ? "The summer transfer window is open."
        : Today.Month == 1 ? $"The January window is open until Jan 31."
        : $"The transfer window is shut. It reopens on Jan 1{(Today.Month >= 2 && Today.Month <= 6 ? " next season (and all summer)" : "")}.";

    /// <summary>Every player under contract at another club (the transfer list).</summary>
    public IEnumerable<(Player player, Team club)> Market() =>
        League.Teams.Concat(World.Competitions.Where(c => c.Profile.Kind != CompetitionKind.Continental).SelectMany(c => c.Clubs))
            .Where(t => t != HumanTeam).SelectMany(t => t.Roster.Where(p => !OnLoan(p)).Select(p => (p, t)));   // run 488: a player on loan isn't for sale

    /// <summary>The fee a club would want for its player (what your front office expects).</summary>
    public long AskingPrice(Player p) =>
        FindTeam(p.TeamId ?? 0) is { } club ? TransferMarket.Ask(p, club, Today, ScaleOf(club), League.Finance, PaidFor(p)) : 0;

    /// <summary>
    /// H627/H598 (run 451): what your club paid for him and when, from the transfer log: his latest move, if it was to your
    /// club and he's still there. Null for a player who joined without a fee (or whose move has dropped off the log), and for
    /// every player at a computer club: anchoring their asks let you buy a computer club's cheap January signing at twice its
    /// small fee (review High), so the band only stops your own buy-and-flip (H627) and your own signing's drop (H598).
    /// </summary>
    public TransferMarket.Paid? PaidFor(Player p)
    {
        if (!Employed || p.TeamId != HumanTeam.Id) return null;
        for (int i = TransferLog.Count - 1; i >= 0; i--)
        {
            var r = TransferLog[i];
            if (r.PlayerId != p.Id) continue;
            return r.ToTeamId == p.TeamId && r.Fee > 0 ? new TransferMarket.Paid(r.Fee, r.Date) : null;
        }
        return null;
    }

    /// <summary>His value at <paramref name="scale"/>'s money, held near any fee paid for him (H627/H598).</summary>
    public long ValueOf(Player p, double scale) => TransferMarket.Valuation(p, Today, scale, League.Finance, PaidFor(p));

    /// <summary>
    /// H1043 (run L2): the deal a man at another club than <paramref name="buyer"/> gives up by joining it, or null (a free agent, or a deal
    /// that ends this summer once the season is over). He holds out for his pay (<see cref="TransferMarket.PayHeHolds"/>). At a
    /// club on its way down it is what the relegation clause leaves him. Before, he asked the market's price whatever he was on:
    /// of 187 men on $6M or more, 50 asked less than half of it.
    /// </summary>
    public PresentDeal? PresentDealOf(Player p, Team buyer)
    {
        if (p.Contract is not { Years: >= 1 } c || p.TeamId is not int id || id == buyer.Id || FindTeam(id) is not { } club) return null;
        int left = Phase == SessionPhase.Offseason && !ContractsCounted(club) ? c.Years - 1 : c.Years;
        return left < 1 ? null : new PresentDeal(TransferMarket.PayHeHolds(p, PayNow(p, club)), Math.Min(left, 5));
    }

    /// <summary>His wage at <paramref name="club"/> next season: what the relegation clause leaves of it when the club is going down.</summary>
    private long PayNow(Player p, Team club) => SummerGoingDown(club) ? UsaPyramid.KeptFromTheTop(p.Contract!.Salary) : p.Contract!.Salary;

    /// <summary>What a player asks of a computer club that buys him, his present deal counted (H1043).</summary>
    private ContractDemand AskOfBuyer(Player p, Team buyer) =>
        ContractTalks.Demand(p, buyer, Today, ScaleOf(buyer), League.Finance, renewal: false, floor: FloorAt(p, buyer), now: PresentDealOf(p, buyer));

    /// <summary>
    /// H1043 (run L2): now that a man keeps his pay when he moves, a computer club leaves alone one whose pay is above its own offer and
    /// over its wage room, or far above it (<see cref="TransferMarket.FairPay"/>). In a deal's last months only the room counts: he
    /// is bought for the run-in.
    /// </summary>
    internal bool WorthHisPay(Player p, Team buyer)
    {
        if (PresentDealOf(p, buyer) is not { } deal) return true;
        long offer = ContractTalks.Demand(p, buyer, Today, ScaleOf(buyer), League.Finance, renewal: false, floor: FloorAt(p, buyer)).Wage;
        if (deal.Pay <= offer) return true;
        if (deal.Pay > Budgets.Room(buyer)) return false;
        return Phase != SessionPhase.Offseason && deal.Years == 1 || TransferMarket.FairPay(p, deal.Pay, offer, Today, ScaleOf(buyer), League.Finance);
    }

    /// <summary>The selling club's stance on one of its players (roadmap 2b).</summary>
    public StanceInfo? StanceOn(Player p) => FindTeam(p.TeamId ?? 0) is { } club && club != HumanTeam ? TransferMarket.Stance(p, club) : null;

    /// <summary>The fee range your front office expects (±6% around a stable per-player misjudgement; it no longer depends on the head scout).</summary>
    public FeeRange LikelyFee(Player p) => TransferMarket.LikelyFee(p, AskingPrice(p), Scouting.Knowledge(HumanTeam, p));

    /// <summary>
    /// Why he wouldn't come to your club, before you spend a bid on him: a good player won't drop to a weaker league,
    /// and one far above your league aims higher. Null when he'd talk to you.
    /// </summary>
    public string? WontCome(Player p) => FindTeam(p.TeamId ?? 0) is { } club ? WontCome(p, club) : null;

    /// <summary>The same for a player whose club is known (the finder asks it a row). H804 (run 597): both leagues are next season's.</summary>
    public string? WontCome(Player p, Team seller) =>
        seller == HumanTeam ? null
            : TalksAreOver(p) ? $"{p.Name}'s agent won't talk to you again this window."
            : TransferMarket.WontJoin(p, SummerGoingDown(seller) ? Competitions.Get(UsaPyramid.Tier2).SalaryScale : ScaleOf(seller), MyNextLeague().Scale, Today) ?? AimsHigher(p);

    /// <summary>
    /// H367 (run 321): his wage against your wage room, before you spend a fee on him. <c>Ask</c> is his opening ask of your
    /// club (<see cref="PeekDemand"/>, no talks opened), <c>Least</c> the lowest the talks can bring him to
    /// (<see cref="ContractTalks.LowestAccepted"/>) and <c>Room</c> what the owner allows (<see cref="MyWageRoom"/>, as
    /// <see cref="Offer"/> checks it). <c>Fits</c> when his ask fits; <c>CanFit</c> when at least his lowest terms do (or a
    /// minimum deal fills a short roster, which the owner funds over the budget).
    /// </summary>
    public WageCheck WageFit(Player p)
    {
        var demand = PeekDemand(p);
        long ask = demand.Wage, least = ContractTalks.LowestAccepted(demand);
        bool fillsRoster = MyRosterShort > 0 && least <= MyMinimumOffer;
        return new WageCheck(ask, least, MyWageRoom, OwnerAllows(p, ask), OwnerAllows(p, least), fillsRoster);
    }

    /// <summary>H715, H752 (run 536): the wage room left for him once this fee is paid. A contender's one-off push is one pot for
    /// the fee and the wage, so what the bid takes past the fee budget comes off it. No fee (0): the whole push.</summary>
    public long RoomAfterFee(Player p, long fee)
    {
        long held = AgreedFees.Values.Sum(), budget = HumanTeam.Money.TransferBudget;
        long taken = fee <= 0 ? 0 : Math.Max(0, held + fee - budget) - Math.Max(0, held - budget);
        return MyWageRoom + Math.Max(0, ContenderStretchFor(p) - taken);
    }

    /// <summary>H367 (run 321): why a fee would be wasted on wages, or null: even his lowest terms are over your wage room.
    /// Before, Portland's G League club agreed four fees in January, then the owner refused every offer at the player's ask.</summary>
    public string? WagesWontFit(Player p)
    {
        if (!Employed || InCollege) return null;
        var w = WageFit(p);
        if (w.CanFit) return null;
        return $"The owner won't fund his wages: {p.Name} asks {M2(w.Ask)} a year (at least {M2(w.Least)} after talks), "
            + $"and {(ContenderStretchFor(p) is > 0 and var push ? $"the most the owner allows for him is {M2(Math.Max(0, w.Room + push))}" : $"your wage room is {M2(Math.Max(0, w.Room))}")}. Free up wages first (sell or release someone).";
    }

    /// <summary>Money as the talks panel types it: "$1.25M".</summary>
    internal static string M2(long v) => $"${v / 1e6:F2}M";

    /// <summary>H692 (run 512): what the owner will put up for a fee, in the number the check uses (<see cref="TransferBudgetLeft"/>).
    /// A contender's one-off pot is named with the budget, so a refused bid never quotes a smaller number than the ceiling.</summary>
    public string FeeCeilingLine(Player? p = null)
    {
        long budget = HumanTeam.Money.TransferBudget, pot = ContenderFund, left = TransferBudgetLeft(p);
        long agreed = AgreedFees.Where(a => a.Key != p?.Id).Sum(a => a.Value);
        if (pot > 0)
            return $"he'll go up to {M2(left)} for a fee (your {M2(budget)} transfer budget plus a one-off {M2(pot)} for a contender's upgrade"
                + (agreed > 0 ? $", less the {M2(agreed)} in fees you've agreed)." : ").");
        return $"your transfer budget is {M2(budget)}" + (left < budget ? $", {M2(left)} of it left after the fees you've agreed." : ".");
    }

    /// <summary>Bid for a player under contract. On acceptance, talk to him about personal terms.</summary>
    public BidReply Bid(Player p, long fee)
    {
        if (!Employed) return new(BidAnswer.Rejected, 0, "You aren't coaching a club right now.");
        if (InCollege) return new(BidAnswer.Rejected, 0, "A college program doesn't sign professionals: your roster comes from high-school recruiting.");
        if (!WindowOpen) return new(BidAnswer.Rejected, 0, WindowText);
        if (FindTeam(p.TeamId ?? 0) is not { } seller || seller == HumanTeam) return new(BidAnswer.Rejected, 0, "He isn't at another club.");
        if (HumanTeam.Money.Embargo)
            return new(BidAnswer.Rejected, 0, "The club is under a transfer embargo: the debt is more than half a season's revenue. Free agents only, within the wage budget, until it recovers.");
        if (fee > TransferBudgetLeft(p))
            return new(BidAnswer.Rejected, 0, "The owner won't fund it: " + FeeCeilingLine(p));
        if (WontCome(p) is { } why) return new(BidAnswer.Rejected, 0, why);
        if (WagesWontFit(p) is { } wages) return new(BidAnswer.Rejected, 0, wages);
        if (FeeLeavesNoWage(p, fee) is { } spent) return new(BidAnswer.Rejected, 0, spent);   // H732 (run 532)
        var reply = TransferMarket.Answer(p, seller, fee, Today, ScaleOf(seller), League.Finance, PaidFor(p));
        reply = reply with { Text = OneStop(reply.Text) };
        // H309 (run 381): a counter above what the owner will fund for fees can't be met, so the answer says so instead of
        // reading as an invitation to raise (the owner then refused the raise).
        bool overBudget = reply.Answer == BidAnswer.Countered && reply.Fee > TransferBudgetLeft(p);
        if (overBudget)
            reply = reply with { Text = reply.Text + $" That's more than the {M2(TransferBudgetLeft(p))} you have for fees, so the owner won't fund it." };
        // H732 (review): nor one that would leave too little of the push for his wages.
        else if (reply.Answer == BidAnswer.Countered && FeeLeavesNoWage(p, reply.Fee) is { } tooDear)
        {
            overBudget = true;
            reply = reply with { Text = reply.Text + " " + tooDear };
        }
        RecordBid(p, seller, fee, reply);
        if (overBudget) MyBids[0].Reaction = "More than you can fund";   // review: not "Close" for a counter you can't meet
        if (reply.Answer == BidAnswer.Accepted)
        {
            bool held = HeldPush != null;
            AgreedFees[p.Id] = fee;
            ClaimPushForFee(p);   // H665 (run 483)
            _talks.Remove(p.Id);
            reply = reply with { Text = reply.Text + (!held && HeldPush?.PlayerId == p.Id ? $" The owner funds the fee from the club's reserve: your one upgrade for the run-in." : "")
                + OneStop($" Now agree personal terms with {p.Name}.") };
            Post($"Fee agreed: {p.Name}", reply.Text + " His row is on the Transactions page, under My bids.", "Transactions");
        }
        SaveNow();
        return reply;
    }

    /// <summary>H798 (run 546): the bids for your players you can still answer. One lapses the morning after its last day, before that
    /// day is played: on Feb 1, the window shut, two January bids still asked for an answer and went through.</summary>
    public IEnumerable<IncomingBid> OpenBids => IncomingBids.Where(b => b.Expires >= Today);

    /// <summary>Accept a bid for one of your players: he talks to them and, if he agrees, leaves.</summary>
    public string AcceptBid(IncomingBid bid)
    {
        if (RosterMovesClosed is { } closed) return closed; // H43 (run 81): a bid left from a job you no longer have
        if (bid.Expires < Today) { IncomingBids.Remove(bid); return "That bid has lapsed."; }   // H798 (run 546)
        if (SaleBlocked() is { } blocked) return blocked;  // H592 (run 456): no selling below the roster minimum in season
        IncomingBids.Remove(bid);
        var p = HumanTeam.Roster.FirstOrDefault(x => x.Id == bid.PlayerId);
        var buyer = FindTeam(bid.FromTeamId);
        if (p == null || buyer == null) { SaveNow(); return "That bid is no longer on the table."; }
        if (_rng.Chance(0.15))
        {
            Post($"{p.Name} stays", $"{p.Name} couldn't agree terms with {buyer.FullName}. He stays with you.", "Transactions");
            SaveNow();
            return $"{p.Name} couldn't agree terms with {buyer.FullName} and stays.";
        }
        var d = AskOfBuyer(p, buyer);
        bool promised = MovePromise(p) != null;
        CompleteTransfer(p, HumanTeam, buyer, bid.Fee, d.Wage, d.Years);
        SaveNow();
        return $"{p.Name} joins {buyer.FullName} for ${bid.Fee / 1e6:F2}M." + (promised ? " You kept your word to him, and the others noticed." : "");
    }

    /// <summary>
    /// H592 (run 456): in season a sale may not take your roster below the league's minimum (Rook sold the Go-Go down to 11
    /// of 13 in January and played the season out short). Sign a player first, then sell. The summer has its own hold and fill.
    /// </summary>
    public string? SaleBlocked()
    {
        if (!Employed || InCollege || Phase == SessionPhase.Offseason) return null;
        int have = HumanTeam.Roster.Count, min = MyRosterMin;
        return have - 1 >= min ? null
            : $"You can't sell now: you'd have {have - 1} of the {min} players your league needs. Sign a player first, then accept.";
    }

    /// <summary>Turn a bid down. Returns what it led to with a man who wanted to go (K100, run 558), or null.</summary>
    public string? RejectBid(IncomingBid bid)
    {
        IncomingBids.Remove(bid);
        if (FindTeam(bid.FromTeamId) is { } t && HumanTeam.Roster.FirstOrDefault(x => x.Id == bid.PlayerId) is { } p)
            Post($"Bid rejected: {p.Name}", $"You turned down a ${(bid.Fee / 1e6).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}M bid from {t.FullName} for {p.Name}.", "Transactions");
        string? after = bid.Expires >= Today ? MoveDenied(bid, ignored: false) : null;
        SaveNow();
        return after;
    }

    /// <summary>How many transfers the log keeps: about two years of them since the leagues' own rounds (H1044; it was 150, for about 20 a
    /// year). A fee you paid is read from it for two years (<see cref="PaidFor"/>).</summary>
    internal const int TransferLogMost = 700;

    /// <summary>Move a player between clubs: fee paid, new contract, rosters updated, news posted.</summary>
    private void CompleteTransfer(Player p, Team from, Team to, long fee, long wage, int years, bool leagueRound = false)
    {
        bool wanted = TransferTargets.Contains(p.Id) || MyBids.Any(b => b.PlayerId == p.Id && b.Open);
        int oldRank = 1 + from.Roster.Count(q => q != p && q.CurrentAbility > p.CurrentAbility);   // run 521: deadline day's take
        from.Roster.Remove(p);
        if (from == HumanTeam) { PushManGone(p); MoveKept(p); }   // H728 (run 532); K100 (run 558)
        p.Contract = NewDeal(p, to, wage, years, Today);
        p.TeamId = to.Id;
        if (to == HumanTeam) TransferTargets.Remove(p.Id);   // run 364: he's yours now, not a target
        p.DraftRightsTeamId = null;
        to.Roster.Add(p);
        Engine.Lineups.Departed(from, p, Today); Engine.Lineups.Joined(to, p, Today);   // H328 (run 385): one line changes, not the whole rotation
        People.PeopleEngine.Joined(p);
        to.Money.TransferBudget = Math.Max(0, to.Money.TransferBudget - fee);
        to.Money.Balance -= fee;
        from.Money.Balance += fee;
        from.Money.TransferBudget += fee / 2;
        AgreedFees.Remove(p.Id);
        IncomingBids.RemoveAll(b => b.PlayerId == p.Id);
        LoanOfferOff(p, from, to);
        foreach (var b in MyBids.Where(b => b.PlayerId == p.Id && b.Status is not (MyBidStatus.Signed or MyBidStatus.FellThrough or MyBidStatus.TermsFailed or MyBidStatus.Withdrawn)))
        {
            if (to == HumanTeam) { b.Status = MyBidStatus.Signed; b.Wage = wage; b.Years = years; b.Fee = fee; b.Note = ""; }
            else { b.Status = MyBidStatus.FellThrough; b.Note = $"He joined {to.FullName}."; }
        }
        _talks.Remove(p.Id);
        int newRank = 1 + to.Roster.Count(q => q != p && q.CurrentAbility > p.CurrentAbility);
        TransferLog.Add(new TransferRecord(Today, p.Id, p.Name, from.Id, from.FullName, to.Id, to.FullName, fee, oldRank, newRank));
        if (TransferLog.Count > TransferLogMost) TransferLog.RemoveAt(0);
        bool ours = from == HumanTeam || to == HumanTeam;
        string why = SummerGoingDown(from) ? $", after {from.FullName} went down" : "";   // H969 (run B2): Dallas sold Cooper Flagg, and no story said why
        bool big = fee >= (League.Teams.Contains(to) ? 15_000_000 : 1_500_000);
        // CS4 (run 129): for a college coach the pros' transfers are world news (the weekly digest).
        if (!ours && Employed && InCollege)
        {
            if (big) PostWorld($"Transfer: {p.Name} to {to.FullName}", $"{p.Name} moves from {from.FullName} to {to.FullName} for ${fee / 1e6:F2}M{why}.");
        }
        // H1044 (run L3): the leagues' own rounds are told in the digest (the news budget); a man on your target list, or one you have a bid open for, comes to you.
        else if (leagueRound && !wanted)
        {
            if (big || (InNabl ? League.Teams : HumanLeague?.Clubs)?.Contains(to) == true)
                PostWorld($"Transfer: {p.Name} to {to.FullName}", $"{p.Name} moves from {from.FullName} to {to.FullName} for ${fee / 1e6:F2}M{why}.");
        }
        else if (ours || wanted || big || HumanLeague?.Clubs.Contains(to) == true || HumanLeague?.Clubs.Contains(from) == true)
            Post($"Transfer: {p.Name} to {to.FullName}", $"{p.Name} ({p.PrimaryPosition}, {p.Age(Today)}) moves from {from.FullName} to {to.FullName} for ${fee / 1e6:F2}M, "
                + $"on {Budgets.Wage(wage)} a year for {years} year{(years == 1 ? "" : "s")}{why}.", ours ? "Roster" : InCollege ? "League" : "Transactions");
        if (to == HumanTeam && Employed) TieStoriesOnSigning(p, to, from); // career ties step 2 (run 397): a reunion, coming home
    }

    /// <summary>
    /// Computer clubs buy from clubs in the same or a smaller league: a player who'd be in their top five, they can
    /// afford the fee and his wage, and he's willing. Limited to a handful of deals a window so the market moves
    /// without churning every roster.
    /// </summary>
    private void AiTransferRound(int maxDeals)
    {
        var clubs = League.Teams.Concat(World.Competitions.Where(c => c.Profile.Kind != CompetitionKind.Continental).SelectMany(c => c.Clubs))
            .Where(t => t.Id != ControlledTeamId && t.Money.Ready).ToList();
        var moved = MovedThisYear();   // H1044 (run L3): bought within his league this morning, he isn't sold on tonight
        var pool = clubs.SelectMany(t => t.Roster.Where(p => !moved.Contains(p.Id) && p.DraftRightsTeamId == null && p.Contract is { Years: >= 1 } && p.Age(Today) <= 31 && !OnLoan(p) && !LoanOffers.Any(o => o.PlayerId == p.Id)).Select(p => (p, t))).ToList();
        int deals = 0;
        foreach (var buyer in clubs.OrderBy(_ => _rng.NextDouble()))
        {
            if (deals >= maxDeals) break;
            bool nabl = League.Teams.Contains(buyer);
            int max = nabl ? League.Finance.RosterMax : GameWorld.RosterMaximum;
            if (SummerGoingUp(buyer) || BidsForYours(buyer)) continue;   // H804: its fee budget is still the league below's; it signs free agents
            if (buyer.Roster.Count + AwayOnLoan(buyer) >= max || buyer.Money.TransferBudget < 100_000 || buyer.Roster.Count < 5) continue;   // run 489 (review): players away on loan come back
            double scale = ScaleOf(buyer);
            var sorted = buyer.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).ToList();
            int fifth = sorted[Math.Min(4, sorted.Count - 1)], best = sorted[0];
            var pick = pool.Where(x => x.t != buyer && !moved.Contains(x.p.Id) && x.t.Roster.Contains(x.p) && ScaleOf(x.t) <= scale + 1e-9
                                       && x.p.CurrentAbility >= fifth + 4 && x.p.CurrentAbility <= best + 6
                                       && x.t.Roster.Count > (League.Teams.Contains(x.t) ? League.Finance.RosterMin : GameWorld.RosterMinimum)
                                       // U4 (run 483): a club going down doesn't buy from a club staying up (the Aces bought back the
                                       // rookie they had just sold to Atlanta, for $35.7M, on their way to the G League).
                                       && !(SummerGoingDown(buyer) && (SummerGoingUp(x.t) || League.Teams.Contains(x.t) && !SummerGoingDown(x.t)))   // H804 (run 597): nor from one coming up
                                       // H319 (run 498): a club doesn't buy back, within a year, the player it sold.
                                       && !SoldLately(x.p, buyer))
                .OrderByDescending(x => x.p.CurrentAbility + _rng.NextDouble() * 8).Take(6)
                .Select(x => (x.p, x.t, fee: TransferMarket.Ask(x.p, x.t, Today, ScaleOf(x.t), League.Finance, PaidFor(x.p)),
                              wage: AskOfBuyer(x.p, buyer)))
                .FirstOrDefault(x => x.fee <= buyer.Money.TransferBudget && x.wage.Wage <= Budgets.Room(buyer)
                                     && TransferMarket.WontJoin(x.p, ScaleOf(x.t), scale, Today) == null && WorthHisPay(x.p, buyer));
            if (pick.p == null) continue;
            if (pick.t == HumanTeam) continue; // bids for your players go through IncomingBids
            CompleteTransfer(pick.p, pick.t, buyer, pick.fee, pick.wage.Wage, pick.wage.Years);
            moved.Add(pick.p.Id);
            deals++;
        }
    }

    /// <summary>
    /// H61 (run 110): the least <paramref name="p"/> takes to play for <paramref name="club"/>
    /// (<see cref="GameWorld.AskingFloor"/>); 0 for a top-league club.
    /// </summary>
    /// Run 247 (review): a club abroad also meets an ageing American's home floor (<see cref="GameWorld.FloorIn"/>).
    private long FloorAt(Player p, Team club) => League.Teams.Contains(club) ? 0
        : World.LeagueOf(club) is { } comp ? World.FloorIn(p, comp.Profile, Today) : World.AskingFloor(p, Today);

    /// <summary>
    /// Each day of a window: bids for your players now and then; the computer's January deals; expired bids lapse.
    /// When a window shuts, agreed fees without personal terms fall through.
    /// </summary>
    private void DailyTransfers()
    {
        StarBidsLapsed(b => b.Expires < Today);
        DeniedMovesDay();
        OffersDay();   // K78 (run 612): bids for the men you've made open to offers
        if (!WindowOpen)
        {
            if (AgreedFees.Count > 0 || IncomingBids.Count > 0)
            {
                if (AgreedFees.Count > 0) Post("Transfer window shut", "Deals without agreed personal terms have fallen through.", "Transactions");
                AgreedFees.Clear(); IncomingBids.Clear();
            }
            if (MyBids.Any(b => b.Open)) BidsWindowShut();
            return;
        }
        if (Today.Month == 1 && Today.Day == 15) AiTransferRound(6);
        if (Today.Month == 1 && Phase != SessionPhase.Offseason) LeagueMarketsJanuaryDay();   // H1044 (run L3)
        if (Employed && !InCollege && _rng.Chance(0.06)) MaybeBidForYourPlayer();
    }

    /// <summary>H319 (run 498): whether <paramref name="club"/> sold <paramref name="p"/> in the last year (Rook saw a club buy
    /// back the man it had just sold him, at seven times the fee).</summary>
    public bool SoldLately(Player p, Team club) =>
        TransferLog.Any(r => r.PlayerId == p.Id && r.FromTeamId == club.Id && r.Date > Today.AddDays(-365) && r.Date <= Today);

    /// <summary>H643: how far a club raises a bid you turned down (15%, to the next $10K).</summary>
    public const double RaiseAfterNo = 1.15;

    /// <summary>H643: the next bid after a refusal of <paramref name="before"/>.</summary>
    public static long RaisedBid(long before) => (long)Math.Ceiling(before * RaiseAfterNo / 10_000.0) * 10_000;

    /// <summary>
    /// H643 (run 498): the fee of the last bid from <paramref name="buyer"/> for <paramref name="p"/> that you turned down in the
    /// last 45 days (this window), read from the "Bid rejected" message; null if none.
    /// </summary>
    public long? TurnedDownFee(Player p, Team buyer)
    {
        string title = $"Bid rejected: {p.Name}", from = $"bid from {buyer.FullName} for";
        var m = Inbox.Where(x => x.Title == title && x.Body.Contains(from) && x.Date <= Today && x.Date >= Today.AddDays(-45))
            .OrderByDescending(x => x.Date).FirstOrDefault();
        if (m == null) return null;
        var hit = System.Text.RegularExpressions.Regex.Match(m.Body, @"\$(\d+(?:\.\d+)?)M bid from");
        return hit.Success && double.TryParse(hit.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mm)
            ? (long)Math.Round(mm * 1e6) : null;
    }

    /// <summary>A computer club from the same or a bigger league bids for one of your better players.</summary>
    private void MaybeBidForYourPlayer()
    {
        var mine = HumanTeam.Roster.Where(p => p.Contract is { Years: >= 1 } && !IncomingBids.Any(b => b.PlayerId == p.Id) && !OnLoan(p))
            .OrderByDescending(p => ContractMarket.Value(p, Today)).Take(8).ToList();
        if (mine.Count == 0) return;
        var p = mine[_rng.Next(mine.Count)];
        double myScale = MySalaryScale;
        long value = ValueOf(p, myScale);
        var bidders = League.Teams.Concat(World.Competitions.Where(c => c.Profile.Kind != CompetitionKind.Continental).SelectMany(c => c.Clubs))
            .Where(t => t != HumanTeam && t.Money.Ready && ScaleOf(t) >= myScale - 1e-9 && t.Money.TransferBudget >= value * 0.8 && !SoldLately(p, t)
                && !GoesDown(t) && !SummerGoingDown(t))   // H918 (run 572): a club going down sells, it doesn't shop at the level it is leaving
            .Where(t => t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(4).FirstOrDefault() <= p.CurrentAbility)
            .ToList();
        if (bidders.Count == 0) return;
        var buyer = bidders[_rng.Next(bidders.Count)];
        long fee = Math.Min(buyer.Money.TransferBudget, (long)(value * (0.85 + _rng.NextDouble() * 0.4)) / 10_000 * 10_000);
        if (PaidFor(p) is { } paid) fee = Math.Min(fee, (long)TransferMarket.Anchored(fee, paid, Today) / 10_000 * 10_000);   // H627: a bid can't pass the band either
        (fee, string hurtLine) = HurtBid(p, fee);   // H942 (run 572): before a raise, which is never lower than the bid you turned down
        if (fee <= 0) return;
        // H643 (run 498): a club you turned down this window comes back higher, or not at all (Río Breogán bid the same $1.00M
        // twice in a week; Memphis $29.20M twice). Read from the inbox, so a reload agrees.
        string back = "";
        if (TurnedDownFee(p, buyer) is { } before)
        {
            long raised = RaisedBid(before);
            if (fee < raised) fee = raised;
            // Review (PR #579): the raise never passes a quarter over his value or the H627 band, so rejecting again and
            // again can't walk a bid up (a buy-and-flip); past that the club walks away.
            if (fee > buyer.Money.TransferBudget || fee > (long)(value * 1.25)
                || PaidFor(p) is { } paidBefore && fee > (long)TransferMarket.Anchored(fee, paidBefore, Today)) return;
            back = $" They're back after you turned down ${(before / 1e6).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}M.";
        }
        if (Today is { Month: 1, Day: 31 }) return;   // H908 (run 564): read on February 1, it could never be answered (the draws are taken as before)
        if (NoBidNow(p) || !WorthHisPay(p, buyer)) return;   // H942, H943 (run 572), H1043 (run L2): here too the draws are taken as before
        var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = fee, Expires = Today.Month == 1 && Today.Day > 26 ? new DateOnly(Today.Year, 1, 31) : Today.AddDays(5) };
        // K104 (run 562): his wage there, his wish and the assistant's view, as a star bid gives them (K100's promise included).
        var (wish, view) = BiggerClubSays(bid, p, buyer, myScale);
        IncomingBids.Add(bid);
        Post($"Bid for {p.Name}", $"{buyer.FullName} ({ContextOf(buyer).Name}) have bid ${fee / 1e6:F2}M for {p.Name}.{back}{wish} "
            + $"Your front office values him at about ${value / 1e6:F2}M.{hurtLine}{view} Accept or reject on the Transactions page by {bid.Expires:MMM d}.", "Transactions");
    }
}
