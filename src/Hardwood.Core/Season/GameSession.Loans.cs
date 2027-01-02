using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 488 (USA depth plan L6, part 1): loans between US clubs, the human's side (<see cref="Loans"/> has the rules).
/// <list type="bullet">
/// <item>On Oct 18 and Jan 3 and 12, a bigger US club offers a lower club's coach one of its young players for the rest of the
/// season, and a lower US club asks a bigger club's coach for one of his young players. Each is a card on Transactions (under
/// Bids for your players) and a message; it stays open a week.</item>
/// <item>On loan, he plays for the borrower on a contract showing the borrower's part of his wage; the parent club's payroll keeps
/// the rest (<see cref="Team.LoanedOutWages"/>). The borrower pays its part for the games left on the day he joins.</item>
/// <item>He goes back the day either club's season is over (or when the summer starts), with a line on how it went.</item>
/// <item>A player on loan can't be sold, bid for or released, by anyone.</item>
/// <item>Run 489 (part 2): you promise a player you borrow about 20 minutes a game, checked every 8 of your games (a warning, then
/// he's recalled); you can recall a player you lent after three weeks; and computer clubs make loans of their own on Oct 18 and
/// Jan 3 (about one lower club in eight, at most ten a day, one or two tiers down).</item>
/// </list>
/// Saved as <c>loans</c> in the career (optional: older saves have none).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Loans in force: yours (as parent or borrower) and, from run 489, computer clubs' own (<see cref="MyLoans"/> is yours).</summary>
    public List<LoanDeal> ActiveLoans { get; } = new();
    /// <summary>Open loan offers to you and requests for your players.</summary>
    public List<LoanOffer> LoanOffers { get; } = new();

    /// <summary>A club's tier in the US leagues: 1 for the NBA, 2–5 for the pyramid; null abroad, in college or elsewhere.</summary>
    public int? UsTier(Team t)
    {
        if (League.Teams.Contains(t)) return 1;
        if (World.LeagueOf(t) is { } c && Array.IndexOf(UsaPyramid.LowerTiers, c.Profile.Key) is int i and >= 0) return i + 2;
        return null;
    }

    /// <summary>The loan he is on, if any.</summary>
    public LoanDeal? LoanOf(Player p) => ActiveLoans.FirstOrDefault(l => l.PlayerId == p.Id);

    /// <summary>Whether he is on loan (he can't be sold, bid for or released until he goes back).</summary>
    public bool OnLoan(Player p) => ActiveLoans.Any(l => l.PlayerId == p.Id);

    /// <summary>A coach in work at a US club on the open market (the NBA or the pyramid).</summary>
    private bool LoansOn => Employed && !InCollege && League.Finance.OpenMarket && UsTier(HumanTeam) is not null;

    private int RosterMinOf(Team t) => t == HumanTeam ? MyRosterMin : League.Teams.Contains(t) ? League.Finance.RosterMin : GameWorld.RosterMinimum;
    private int RosterMaxOf(Team t) => League.Teams.Contains(t) ? League.Finance.RosterMax : GameWorld.RosterMaximum;

    /// <summary>Whether a club's season is over (the NBA's when the summer starts; a world league's when its champion is crowned).</summary>
    private bool LoanSeasonOver(Team t) => League.Teams.Contains(t) ? Phase == SessionPhase.Offseason
        : World.LeagueOf(t) is not { } c || c.Season.IsComplete;

    /// <summary>The borrower's league games played so far this season.</summary>
    private int LeagueGamesPlayed(Team t) => World.LeagueOf(t) is { } c
        ? c.Season.Fixtures.Count(f => f.Played && (f.HomeId == t.Id || f.AwayId == t.Id)) : 0;

    /// <summary>The share of a world club's league games still to play (1 before the first).</summary>
    private double LeagueShareLeft(Team t)
    {
        if (World.LeagueOf(t) is not { } c) return 1;
        var games = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == t.Id || f.AwayId == t.Id)).ToList();
        return games.Count == 0 ? 1 : games.Count(f => !f.Played) / (double)games.Count;
    }

    /// <summary>H678 (run 552): what a loan takes from your bank the day he joins.</summary>
    public long LoanPaidNow(LoanOffer o) => FindTeam(o.BorrowerId) is { } b ? Loans.PaidNow(o.BorrowerPays, LeagueShareLeft(b)) : 0;

    /// <summary>H678: the most of a yearly wage your club can take on: its wage room, and what its bank covers for the games left.</summary>
    private long LoanRoom(Team t)
    {
        double left = LeagueShareLeft(t);
        long bank = Math.Max(0, t.Money.Balance);
        return Math.Min(Budgets.Room(t), left <= 0 ? long.MaxValue : (long)Math.Min(1e15, bank / left));
    }

    /// <summary>Whether today is a loan day: Oct 18 before opening night, Jan 3 and Jan 12 in the window.</summary>
    private bool LoanDay => Phase == SessionPhase.Preseason && Today == new DateOnly(League.Season, Loans.PreseasonMonth, Loans.PreseasonDay)
        || JanuaryWindowStories && Today.Day is Loans.JanuarySecond or Loans.JanuaryFirst;

    /// <summary>Each day: loans whose season is over go back, old offers lapse, and on a loan day new ones come.</summary>
    private void LoansDay()
    {
        foreach (var l in ActiveLoans.ToList())
            if (Phase == SessionPhase.Offseason || FindTeam(l.BorrowerId) is not { } b || FindTeam(l.ParentId) is not { } par
                || LoanSeasonOver(b) || LoanSeasonOver(par))
                EndLoan(l);
        LoanOffers.RemoveAll(o => o.Expires < Today);
        JudgeLoanMinutes();
        if (LoansOn && LoanDay)
        {
            int salt = Today.Month == 10 ? 41 : Today.Day == Loans.JanuaryFirst ? 42 : 43;
            OfferYouALoan(salt);
            AskForYourPlayer(salt + 10);
        }
        ComputerLoans();   // run 489: after your offers, so a player offered to you isn't taken first
    }

    /// <summary>H700 (bug run B13): an offer its club can no longer make is taken back at the end of the day that happens, with a line, rather
    /// than refused when you accept it ("Memphis Grizzlies can't spare him now", a day after the letter). Runs after the day's loans and
    /// transfers between other clubs; an offer undone on the day it was made was never made, so its letter goes too.</summary>
    private void WithdrawLoans()
    {
        foreach (var o in LoanOffers.Where(o => !o.ForYourPlayer).ToList())
        {
            if (FindTeam(o.ParentId) is not { } parent || parent.Roster.FirstOrDefault(x => x.Id == o.PlayerId) is not { } p) continue;
            if (parent.Roster.Count - 1 >= RosterMinOf(parent)) continue;
            LoanOffers.Remove(o);
            if (o.Expires == Today.AddDays(Loans.OpenDays)) { Inbox.RemoveAll(m => m.Date == Today && m.Title == $"Loan offer: {p.Name}"); continue; }
            Post($"Loan offer withdrawn: {p.Name}", $"{parent.TheFullNameCap} are down to {parent.Roster.Count} players and can't spare {p.Name} now, so their loan offer is off.", "Transactions");
        }
    }

    /// <summary>H700: he changes clubs for good while a club's offer to lend him to you is open.</summary>
    private void LoanOfferOff(Player p, Team from, Team to)
    {
        if (LoanOffers.RemoveAll(o => o.PlayerId == p.Id && !o.ForYourPlayer) > 0 && to != HumanTeam)
            Post($"Loan offer withdrawn: {p.Name}", $"{from.TheFullNameCap} have sold {p.Name} to {to.TheFullName}, so their loan offer is off.", "Transactions");
        LoanOffers.RemoveAll(o => o.PlayerId == p.Id);   // run 488 (review): an open loan offer for him goes with him
    }

    /// <summary>Whether he has had an offer or request this season already (one a season a man: an answer stands).</summary>
    private bool LoanOfferedLately(Player p) => LoanOffers.Any(o => o.PlayerId == p.Id)
        || Inbox.Any(m => (m.Title == $"Loan offer: {p.Name}" || m.Title == $"Loan request: {p.Name}") && m.Date >= new DateOnly(League.Season, 8, 1));

    /// <summary>The young players a club would lend: 24 or under, under contract, outside its best nine, not already away.</summary>
    private List<Player> Lendable(Team t)
    {
        var best = t.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(Loans.ParentKeeps).ToHashSet();
        return t.Roster.Where(p => !best.Contains(p) && p.Age(Today) <= Loans.MaxAge && p.Contract is { Years: >= 1, Salary: > 0 }
                                   && !OnLoan(p) && p.IsAvailable(Today))
            .OrderBy(p => p.Id).ToList();
    }

    /// <summary>The ability a player needs to be in a club's rotation (its seventh best now).</summary>
    private static int StarterLine(Team t) => t.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).Skip(Loans.BorrowerStarts - 1).DefaultIfEmpty(0).First();

    /// <summary>A bigger US club offers you (a lower club) one of its young players who would be in your rotation.</summary>
    private void OfferYouALoan(int salt)
    {
        if (UsTier(HumanTeam) is not int mine || mine < 2 || HumanTeam.Roster.Count >= RosterMaxOf(HumanTeam)) return;
        int line = StarterLine(HumanTeam);
        var pool = League.Teams.Concat(World.Clubs).Where(t => t != HumanTeam && UsTier(t) is int tier && tier < mine
                                                             && t.Roster.Count - 1 >= RosterMinOf(t))
            .SelectMany(t => Lendable(t).Select(p => (p, t)))
            .Where(x => x.p.CurrentAbility >= line && !LoanOfferedLately(x.p))
            .Select(x => (x.p, x.t, pays: HumanTeam.Money.Ready ? Loans.PaysWithin(x.p.Contract!.Salary, mine - UsTier(x.t)!.Value, LoanRoom(HumanTeam))
                                                                : Loans.BorrowerPays(x.p.Contract!.Salary, mine - UsTier(x.t)!.Value)))
            .Where(x => x.pays != null).Select(x => (x.p, x.t, pays: x.pays!.Value))
            .OrderByDescending(x => x.p.CurrentAbility).ThenBy(x => x.p.Id).Take(6).ToList();
        if (pool.Count == 0) return;
        var (p, parent, pays) = pool[(int)(VeteranBids.Unit(Seed, League.Season, HumanTeam.Id, salt) * pool.Count) % pool.Count];
        var offer = new LoanOffer { PlayerId = p.Id, ParentId = parent.Id, BorrowerId = HumanTeam.Id, BorrowerPays = pays, Expires = Today.AddDays(Loans.OpenDays) };
        LoanOffers.Add(offer);
        int down = mine - UsTier(parent)!.Value;
        int rank = HumanTeam.Roster.Count(x => x.CurrentAbility > p.CurrentAbility) + 1;
        Post($"Loan offer: {p.Name}",
            $"{parent.FullName} ({ContextOf(parent).Name}, {Loans.TiersFromYou(down, above: true)}) will loan you {p.Name} ({p.PrimaryPosition}, {p.Age(Today)}, CA {p.CurrentAbility}) "
            + $"for the rest of the season. He'd be your {Loans.Best(rank)} player. "
            + $"You'd pay {Budgets.Money(pays)} a year of his {Budgets.Money(p.Contract!.Salary)} wage ({Math.Round(100.0 * pays / p.Contract!.Salary):0}%), for the games left; they pay the rest.{(LoanPaidNow(offer) is > 0 and var now ? $" {Budgets.Money(now)} of it leaves your bank the day he joins ({Budgets.Money(HumanTeam.Money.Balance)} there now)." : "")} "
            + $"They lend him to play: about {Loans.PromisedMinutes:0} minutes a game. If he doesn't get them, they'll warn you, then take him back. "
            + $"He goes back when the season ends, and he can't be sold or released while he's here.{(HumanTeam.Money.Tight ? " Money is tight here: a loan is a rotation player without a fee." : "")}\n\n"
            + $"Accept or decline on the Transactions page (Bids for your players) by {offer.Expires:MMM d}.", "Transactions");
    }

    /// <summary>A lower US club asks to borrow one of your young players who isn't in your rotation and would be in theirs.</summary>
    private void AskForYourPlayer(int salt)
    {
        if (UsTier(HumanTeam) is not int mine || mine >= 5 || HumanTeam.Roster.Count - 1 < MyRosterMin) return;
        var spare = Lendable(HumanTeam).Where(p => !LoanOfferedLately(p) && !IncomingBids.Any(b => b.PlayerId == p.Id)).ToList();
        if (spare.Count == 0) return;
        var p = spare[(int)(VeteranBids.Unit(Seed, League.Season, HumanTeam.Id, salt) * spare.Count) % spare.Count];
        var clubs = World.Clubs.Where(t => UsTier(t) is int tier && tier > mine && t.Money.Ready && t.Roster.Count < RosterMaxOf(t)
                                           && StarterLine(t) <= p.CurrentAbility)
            .Select(t => (t, pays: Loans.PaysWithin(p.Contract!.Salary, UsTier(t)!.Value - mine, Budgets.Room(t))))
            .Where(x => x.pays != null).Select(x => (x.t, pays: x.pays!.Value))
            // the nearest tier first: a loan to the level just below is where he learns the most
            .OrderBy(x => UsTier(x.t)).ThenBy(x => x.t.Id).ToList();
        if (clubs.Count == 0) return;
        int nearest = UsTier(clubs[0].t)!.Value;
        clubs = clubs.Where(x => UsTier(x.t) == nearest).ToList();
        var (borrower, pays) = clubs[(int)(VeteranBids.Unit(Seed, League.Season, p.Id, salt + 1) * clubs.Count) % clubs.Count];
        var offer = new LoanOffer { PlayerId = p.Id, ParentId = HumanTeam.Id, BorrowerId = borrower.Id, BorrowerPays = pays, Expires = Today.AddDays(Loans.OpenDays), ForYourPlayer = true };
        LoanOffers.Add(offer);
        int down = UsTier(borrower)!.Value - mine;
        int rank = borrower.Roster.Count(x => x.CurrentAbility > p.CurrentAbility) + 1;
        int ours = HumanTeam.Roster.Count(x => x.CurrentAbility > p.CurrentAbility) + 1;
        Post($"Loan request: {p.Name}",
            $"{borrower.FullName} ({ContextOf(borrower).Name}, {Loans.TiersFromYou(down, above: false)}) ask to borrow {p.Name} ({p.PrimaryPosition}, {p.Age(Today)}, CA {p.CurrentAbility}) for the rest of the season. "
            + $"He's your {Loans.Best(ours)} player; there he'd be their {Loans.Best(rank)}, and he'd play. "
            + $"They'd pay {Budgets.Money(pays)} a year of his {Budgets.Money(p.Contract!.Salary)} wage ({Math.Round(100.0 * pays / p.Contract!.Salary):0}%) for the games left; your club pays the rest and keeps his contract. "
            + $"He comes back when the season ends, or sooner if you recall him (after {Loans.RecallAfterDays} days).\n\nAccept or decline on the Transactions page (Bids for your players) by {offer.Expires:MMM d}.", "Transactions");
    }

    /// <summary>Why an open offer can't be accepted now, or null.</summary>
    public string? LoanBlocked(LoanOffer o)
    {
        if (RosterMovesClosed is { } closed) return closed;
        if (FindTeam(o.ParentId) is not { } parent || FindTeam(o.BorrowerId) is not { } borrower
            || parent.Roster.FirstOrDefault(x => x.Id == o.PlayerId) is not { } p || OnLoan(p))
            return "That loan is no longer on the table.";
        if (o.ForYourPlayer)
            return HumanTeam.Roster.Count - 1 < MyRosterMin ? $"You can't lend him now: you'd have {HumanTeam.Roster.Count - 1} of the {MyRosterMin} players your league needs." : null;
        if (HumanTeam.Roster.Count >= RosterMaxOf(HumanTeam)) return $"Your roster is full ({HumanTeam.Roster.Count}). Release a player first.";
        if (HumanTeam.Money.Ready && o.BorrowerPays > Budgets.Room(HumanTeam)) return $"His {Budgets.Money(o.BorrowerPays)} doesn't fit your wage room ({Budgets.Money(Math.Max(0, Budgets.Room(HumanTeam)))}).";
        // H678 (run 552): a loan never puts the club in debt (Fort Wayne went from $0.10M to -$0.56M on one).
        if (HumanTeam.Money.Ready && LoanPaidNow(o) is > 0 and var due && due > HumanTeam.Money.Balance)
            return $"The bank can't cover it: {Exact(due)} is due the day he joins, and you {(HumanTeam.Money.Balance < 0 ? "owe" : "have")} {Exact(Math.Abs(HumanTeam.Money.Balance))}.";
        if (parent.Roster.Count - 1 < RosterMinOf(parent)) return $"{parent.FullName} can't spare him now.";
        return null;
    }

    /// <summary>Two sums side by side, near each other: to the thousand under a million ("$140K", "$110K", not "$0.1M" twice).</summary>
    private static string Exact(long v) => v < 1_000_000 ? v < 1000 ? "$0" : $"${v / 1000}K" : v < 10_000_000 ? FormattableString.Invariant($"${v / 1e6:0.00}M") : Budgets.Money(v);

    /// <summary>Accept a loan offer or request: he moves at once.</summary>
    public string AcceptLoan(LoanOffer o)
    {
        if (LoanBlocked(o) is { } why) { if (why.StartsWith("That loan")) LoanOffers.Remove(o); return why; }
        LoanOffers.Remove(o);
        var parent = FindTeam(o.ParentId)!; var borrower = FindTeam(o.BorrowerId)!;
        var p = parent.Roster.First(x => x.Id == o.PlayerId);
        StartLoan(p, parent, borrower, o.BorrowerPays);
        SaveNow();
        return o.ForYourPlayer ? $"{p.Name} goes to {borrower.FullName} on loan for the rest of the season." : $"{p.Name} joins you on loan from {parent.FullName}.";
    }

    /// <summary>Decline a loan offer or request.</summary>
    public void DeclineLoan(LoanOffer o)
    {
        LoanOffers.Remove(o);
        if (FindTeam(o.ForYourPlayer ? o.BorrowerId : o.ParentId) is { } t && FindPlayer(o.PlayerId) is { } p)
            Post($"Loan turned down: {p.Name}", o.ForYourPlayer ? $"You told {t.TheFullName} that {p.Name} stays with you." : $"You told {t.TheFullName} you don't need {p.Name} this season.", "Transactions");
        SaveNow();
    }

    /// <summary>A player by id, at any club.</summary>
    private Player? FindPlayer(int id) => League.Teams.Concat(World.Clubs).SelectMany(t => t.Roster).FirstOrDefault(x => x.Id == id);

    /// <summary>He moves to the borrower for the rest of the season; the borrower pays its part for the games left.</summary>
    internal void StartLoan(Player p, Team parent, Team borrower, long pays)
    {
        parent.Roster.Remove(p);
        borrower.Roster.Add(p);
        p.TeamId = borrower.Id;
        Engine.Lineups.Departed(parent, p, Today); Engine.Lineups.Joined(borrower, p, Today);
        long full = p.Contract!.Salary;
        pays = Math.Min(pays, full);
        p.Contract.Salary = pays;
        parent.LoanedOutWages += full - pays;
        long now = Loans.PaidNow(pays, LeagueShareLeft(borrower));
        borrower.Money.Balance -= now; parent.Money.Balance += now;
        int before = LeagueGamesPlayed(borrower);
        ActiveLoans.Add(new LoanDeal { PlayerId = p.Id, ParentId = parent.Id, BorrowerId = borrower.Id, FullSalary = full, BorrowerPays = pays, Since = Today, GamesBefore = before, WeeksHere = parent == HumanTeam ? parent.WeeksTogether.GetValueOrDefault(p.Id) : 0,
            // run 489: you promise him minutes when you borrow him; checked every few games (JudgeLoanMinutes)
            PromisedMinutes = borrower == HumanTeam ? Loans.PromisedMinutes : 0, JudgedAt = before,
            MinutesAtJudge = borrower == HumanTeam ? MyStats.GetValueOrDefault(p.Id)?.Minutes ?? 0 : 0 });
        IncomingBids.RemoveAll(b => b.PlayerId == p.Id); AgreedFees.Remove(p.Id); TransferTargets.Remove(p.Id);
        LoanOffers.RemoveAll(o => o.PlayerId == p.Id);
        string money = now > 0 ? $" {borrower.FullName} pay {Budgets.Money(now)} toward his wages for the games left." : "";
        if (parent == HumanTeam)
            Post($"On loan: {p.Name} to {borrower.FullName}", $"{p.Name} joins {borrower.FullName} ({ContextOf(borrower).Name}) on loan for the rest of the season.{money} He comes back when the season ends.", "Roster");
        else if (borrower == HumanTeam)
            Post($"On loan: {p.Name} joins you", $"{p.Name} ({p.PrimaryPosition}, {p.Age(Today)}) joins you on loan from {parent.FullName} for the rest of the season, on {Budgets.Money(pays)} a year (your part of his wage).{(now > 0 ? $" The club pays {Budgets.Money(now)} for the games left." : "")} "
                + $"You've promised him about {Loans.PromisedMinutes:0} minutes a game: {parent.FullName} check every {Loans.JudgeGames} games. He goes back when the season ends.{LoanMinutesHint}", "Roster");
    }

    /// <summary>He goes back to his club, on his full wage. A recall (<paramref name="recalled"/>) says why instead of the
    /// season-over lines, and the parent gives back the borrower's part for the games it won't have him.</summary>
    private void EndLoan(LoanDeal l, string? recalled = null)
    {
        ActiveLoans.Remove(l);
        var parent = FindTeam(l.ParentId); var borrower = FindTeam(l.BorrowerId);
        if (recalled != null && parent != null && borrower != null && borrower.Roster.Any(x => x.Id == l.PlayerId))
        {
            long refund = Loans.Refund(l.BorrowerPays, LeagueShareLeft(borrower));
            parent.Money.Balance -= refund; borrower.Money.Balance += refund;
        }
        if (parent != null) parent.LoanedOutWages = Math.Max(0, parent.LoanedOutWages - (l.FullSalary - l.BorrowerPays));
        var p = borrower?.Roster.FirstOrDefault(x => x.Id == l.PlayerId);
        if (p == null || parent == null || borrower == null) return;
        int games = Math.Max(0, LeagueGamesPlayed(borrower) - l.GamesBefore);
        borrower.Roster.Remove(p);
        parent.Roster.Add(p);
        p.TeamId = parent.Id;
        if (p.Contract != null) p.Contract.Salary = l.FullSalary;
        if (l.WeeksHere > 0 && parent == HumanTeam) parent.WeeksTogether[p.Id] = l.WeeksHere;   // run 612
        Engine.Lineups.Departed(borrower, p, Today); Engine.Lineups.Joined(parent, p, Today);
        string spell = games > 0 ? $" {borrower.FullName} played {games} {(games == 1 ? "game" : "games")} while he was there." : "";
        if (recalled != null)
        {
            if (parent == HumanTeam || borrower == HumanTeam)
                Post($"Recalled: {p.Name}", recalled + spell + (parent == HumanTeam && parent.Roster.Count > RosterMaxOf(parent)
                    ? $" That makes {parent.Roster.Count} players, over your league's {RosterMaxOf(parent)}: release one before your next game." : ""), "Roster");
            return;
        }
        if (parent == HumanTeam)
            Post($"Back from loan: {p.Name}", $"{p.Name} is back from his loan at {borrower.FullName}, their season over.{spell} He's on your roster again, on his {Budgets.Money(l.FullSalary)} wage."
                + (parent.Roster.Count > RosterMaxOf(parent) ? $" That makes {parent.Roster.Count} players, over your league's {RosterMaxOf(parent)}: release one before your next game." : ""), "Roster");
        else if (borrower == HumanTeam)
            Post($"Loan over: {p.Name}", $"{p.Name} goes back to {parent.FullName}: the season is over.{spell}", "Roster");
    }

    // ------------------------------------------------------------------------------------------
    // Part 2 (run 489): minutes promised, recalls, and computer clubs' own loans
    // ------------------------------------------------------------------------------------------

    /// <summary>Loans you've made: your players away (you can recall them) and the players you've borrowed.</summary>
    public IEnumerable<LoanDeal> MyLoans => ActiveLoans.Where(l => l.ParentId == HumanTeam.Id || l.BorrowerId == HumanTeam.Id);

    /// <summary>His minutes at your club over the games since the last check: (minutes, your games).</summary>
    public (double minutes, int games) LoanMinutesSinceCheck(LoanDeal l, Player p) =>
        ((MyStats.GetValueOrDefault(p.Id)?.Minutes ?? 0) - l.MinutesAtJudge, LeagueGamesPlayed(HumanTeam) - l.JudgedAt);

    /// <summary>H1005 (run 586): who sees to the promised minutes when the rotation isn't his: the automatic one goes by who is best.</summary>
    private string LoanMinutesHint => HumanTeam.DepthChart == null ? " Your rotation is automatic and goes by who is best: set his minutes on the Rotation page to be sure of them." : "";

    /// <summary>H1005 (run 586): the borrowed men fit to play who are short of the minutes you promised, before their club looks (from the third game of a block).</summary>
    internal List<(LoanDeal Loan, Player Player, double Mpg, int Games)> LoansSlipping()
    {
        var list = new List<(LoanDeal, Player, double, int)>();
        if (MySeasonDone) return list;   // review: no game left to play him in, and no check to come
        foreach (var l in ActiveLoans.Where(l => l.BorrowerId == HumanTeam.Id && l.PromisedMinutes > 0))
        {
            if (HumanTeam.Roster.FirstOrDefault(x => x.Id == l.PlayerId) is not { } p || !p.IsAvailable(Today)) continue;
            var (minutes, games) = LoanMinutesSinceCheck(l, p);
            if (games >= 3 && !Loans.Kept(minutes, games, l.PromisedMinutes)) list.Add((l, p, minutes / games, games));
        }
        return list;
    }

    /// <summary>Every few of your games, the parent checks the minutes you promised a player you borrowed: a short block brings
    /// a warning and costs his morale; a second brings him home.</summary>
    private void JudgeLoanMinutes()
    {
        foreach (var l in ActiveLoans.Where(l => l.BorrowerId == HumanTeam.Id && l.PromisedMinutes > 0).ToList())
        {
            if (HumanTeam.Roster.FirstOrDefault(x => x.Id == l.PlayerId) is not { } p || FindTeam(l.ParentId) is not { } parent) continue;
            var (minutes, games) = LoanMinutesSinceCheck(l, p);
            // Hurt, he can't play: the block starts again when he's fit (nobody is warned for an injury).
            if (!p.IsAvailable(Today)) { l.JudgedAt += games; l.MinutesAtJudge += minutes; continue; }
            if (games < Loans.JudgeGames) continue;
            l.JudgedAt += games; l.MinutesAtJudge += minutes;
            double mpg = minutes / games;
            if (Loans.Kept(minutes, games, l.PromisedMinutes))
            {
                People.PeopleEngine.Boost(p, 4, Today.AddDays(28), "Playing on loan, as promised", Today);
                l.Warned = false;   // review: a kept block clears the warning, so a later short block warns again first
                continue;
            }
            p.Morale = Math.Max(0, p.Morale - Loans.BrokenMorale);
            if (!l.Warned)
            {
                l.Warned = true;
                Post($"Loan warning: {p.Name}", $"{parent.FullName} lent you {p.Name} to play. You promised about {l.PromisedMinutes:0} minutes a game; "
                    + $"he's had {mpg:0} over your last {games}. He's unhappy, and if the next {Loans.JudgeGames} games are the same, they'll take him back.{LoanMinutesHint}", "Squad");
            }
            else
                EndLoan(l, $"{parent.FullName} have recalled {p.Name}: he got {mpg:0} minutes a game over your last {games}, after their warning, against the {l.PromisedMinutes:0} you promised. "
                    + "They gave back your part of his wages for the games left.");
        }
    }

    /// <summary>Why you can't recall a player you lent, or null.</summary>
    public string? RecallBlocked(LoanDeal l)
    {
        if (l.ParentId != HumanTeam.Id || !ActiveLoans.Contains(l)) return "Only his own club can recall him.";
        int days = Today.DayNumber - l.Since.DayNumber;
        if (days < Loans.RecallAfterDays) return $"You can recall him from {l.Since.AddDays(Loans.RecallAfterDays):MMM d} ({Loans.RecallAfterDays} days after he went).";
        if (HumanTeam.Roster.Count >= RosterMaxOf(HumanTeam)) return $"Your roster is full ({HumanTeam.Roster.Count}). Release a player first.";
        if (FindTeam(l.BorrowerId) is { } b && b.Roster.Count - 1 < RosterMinOf(b)) return $"{b.FullName} are down to {b.Roster.Count} players: they can't spare him now.";
        // H678 (run 552): what you give back mustn't put the club in debt either.
        if (HumanTeam.Money.Ready && FindTeam(l.BorrowerId) is { } bc && Loans.Refund(l.BorrowerPays, LeagueShareLeft(bc)) is > 0 and var back && back > HumanTeam.Money.Balance)
            return $"The bank can't cover it: you'd give back {Exact(back)}, and you {(HumanTeam.Money.Balance < 0 ? "owe" : "have")} {Exact(Math.Abs(HumanTeam.Money.Balance))}.";
        return null;
    }

    /// <summary>A club's players away on loan (they come back to its roster).</summary>
    internal int AwayOnLoan(Team t) => ActiveLoans.Count(l => l.ParentId == t.Id);

    /// <summary>Recall a player you lent: he's back today; you give back the borrower's part for the games left.</summary>
    public string RecallLoan(LoanDeal l)
    {
        if (RecallBlocked(l) is { } why) return why;
        var p = FindPlayer(l.PlayerId); var borrower = FindTeam(l.BorrowerId);
        string name = p?.Name ?? "He", club = borrower?.FullName ?? "his loan club";
        EndLoan(l, $"You recalled {name} from {club}. You gave back their part of his wages for the games left.");
        if (p != null) p.Morale = Math.Max(0, p.Morale - 4);   // he was playing there
        SaveNow();
        return $"{name} is back from {club}.";
    }

    /// <summary>Whether today is one of the computer clubs' loan days: Oct 18 (before the lower leagues open) and Jan 3.</summary>
    private bool ComputerLoanDay => Today == new DateOnly(League.Season, Loans.PreseasonMonth, Loans.PreseasonDay) && Phase == SessionPhase.Preseason
        || Today == new DateOnly(League.Season + 1, 1, Loans.JanuaryFirst) && Phase == SessionPhase.RegularSeason;

    /// <summary>Computer clubs' own loans (Danny's answer 2: "any player"): on Oct 18 and Jan 3, some lower US clubs (hashed, about
    /// one in eight, at most ten a day) borrow a young player who'd be in their rotation from a club one or two tiers up. Never your
    /// club, either way (you get offers and requests instead). Hashed, so the world's random stream doesn't move.</summary>
    private void ComputerLoans()
    {
        if (!ComputerLoanDay || !League.Finance.OpenMarket) return;
        int salt = Today.Month == 10 ? 61 : 62;
        var tiers = League.Teams.Concat(World.Clubs).Where(t => t != HumanTeam && UsTier(t) is not null)
            .ToDictionary(t => t, t => UsTier(t)!.Value);
        var borrowers = tiers.Where(x => x.Value >= 2)
            .Select(x => (t: x.Key, tier: x.Value, u: VeteranBids.Unit(Seed, League.Season, x.Key.Id, salt)))
            .Where(x => x.u < Loans.ComputerChance && x.t.Money.Ready && x.t.Roster.Count < RosterMaxOf(x.t)
                        && !ActiveLoans.Any(l => l.BorrowerId == x.t.Id))
            .OrderBy(x => x.u).ThenBy(x => x.t.Id).ToList();
        var lentToday = new HashSet<int>();
        int started = 0;
        foreach (var (b, tier, _) in borrowers)
        {
            if (started >= Loans.ComputerPerDay) break;
            int line = StarterLine(b);
            var pick = tiers.Where(x => x.Value < tier && tier - x.Value <= Loans.ComputerReach && !lentToday.Contains(x.Key.Id)
                                        && x.Key.Roster.Count - 1 >= RosterMinOf(x.Key) && x.Key.Roster.Count + AwayOnLoan(x.Key) <= RosterMaxOf(x.Key))   // room for him when he's back
                .SelectMany(x => Lendable(x.Key).Select(p => (p, parent: x.Key, down: tier - x.Value)))
                .Where(x => x.p.CurrentAbility >= line && !LoanOffers.Any(o => o.PlayerId == x.p.Id) && !IncomingBids.Any(bid => bid.PlayerId == x.p.Id)
                            && !AgreedFees.ContainsKey(x.p.Id) && !TransferTargets.Contains(x.p.Id) && !MyBids.Any(bid => bid.Open && bid.PlayerId == x.p.Id))   // never one you're after
                .Select(x => (x.p, x.parent, pays: Loans.PaysWithin(x.p.Contract!.Salary, x.down, Budgets.Room(b))))
                .Where(x => x.pays != null)
                .OrderByDescending(x => x.p.CurrentAbility).ThenBy(x => x.p.Id).FirstOrDefault();
            if (pick.p == null) continue;
            StartLoan(pick.p, pick.parent, b, pick.pays!.Value);
            lentToday.Add(pick.parent.Id);
            started++;
        }
    }

    /// <summary>After a load: the parent clubs' payroll carries their part of the wages of players away on loan.</summary>
    internal void RebuildLoanWages()
    {
        foreach (var t in League.Teams.Concat(World.Clubs)) t.LoanedOutWages = 0;
        foreach (var l in ActiveLoans) if (FindTeam(l.ParentId) is { } t) t.LoanedOutWages += l.FullSalary - l.BorrowerPays;
    }
}
