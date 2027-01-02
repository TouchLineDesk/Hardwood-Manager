using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>A player you've made open to offers (K78, run 612). It stays after he's taken off, until the window is over, so putting him up
/// again brings no club back twice and his mood isn't hit twice.</summary>
public sealed class SaleListing
{
    public int PlayerId { get; set; }
    /// <summary>The day he was put up: clubs answer some days later (<see cref="OpenOffers.AnswerDays"/>).</summary>
    public DateOnly On { get; set; }
    /// <summary>Taken off again.</summary>
    public bool Off { get; set; }
    /// <summary>What being up for sale does to his mood while he is.</summary>
    public double Mood { get; set; }
    /// <summary>The first season of the deal he was put up on: a new deal ends the listing.</summary>
    public int DealStart { get; set; }
    /// <summary>The window <see cref="Clubs"/> and <see cref="ToldNone"/> are about.</summary>
    public string Window { get; set; } = "";
    /// <summary>The clubs that have bid in that window: each bids once.</summary>
    public List<int> Clubs { get; set; } = new();
    /// <summary>You've been told that nobody bids.</summary>
    public bool ToldNone { get; set; }
}

/// <summary>Who would buy a player today, and if nobody would, what stops them.</summary>
/// <param name="WouldPlay">Clubs he'd be in the rotation of, and would join.</param>
/// <param name="CanPay">Of those, the ones with the money for a fee and a place in the squad.</param>
/// <param name="Offers">Of those, the ones that can carry his wage: what each would bid, and pay him a year.</param>
/// <param name="TooDear">Clubs that could pay the fee, and think his present wage far too much for him.</param>
/// <param name="Asked">Clubs that could take him and have bid in this window already: they don't come back.</param>
/// <param name="LeastWage">The least he'd ask a year of a club that has the fee but not the wage room (0 when none).</param>
public sealed record SaleInterest(int WouldPlay, int CanPay, IReadOnlyList<(Team Club, long Fee, long Wage)> Offers, int TooDear = 0, long LeastWage = 0, int Asked = 0)
{
    public int Clubs => Offers.Count;
}

/// <summary>K78 (run 612): the numbers behind "open to offers".</summary>
public static class OpenOffers
{
    /// <summary>In January a club answers this many days after he's put up (or after the window opens), until <see cref="MostClubs"/> have.</summary>
    public static readonly int[] AnswerDays = { 2, 5, 9, 14, 20 };
    /// <summary>The most clubs that bid for one man in a January; in a summer they all answer at once.</summary>
    public const int MostClubs = 3, SummerClubs = 2;
    /// <summary>A bid for a man everybody knows is for sale: 75 to 95% of his value (an ordinary bid is 85 to 125%).</summary>
    public static long Fee(long value, double u) => (long)(value * (0.75 + 0.2 * u)) / 10_000 * 10_000;
    /// <summary>A club short of the fee bids what it has, down to this share of his value.</summary>
    public const double LeastShare = 0.5;
    /// <summary>How far over its wage budget an owner goes for a man he needs, as a share of that budget. (An ordinary bid doesn't look at the budget
    /// at all when the man's pay is fair; this one does, as you can ask for it.)</summary>
    public const double WageStretch = 0.1;
    /// <summary>The weeks a new man is with you before a club asks about him.</summary>
    public const int SettlingWeeks = 6;

    /// <summary>The most a club bids for a man who came to you for nothing since last season: this share of a year's wage, about what you've paid him by January.</summary>
    public const double FreeManShare = 0.4;

    /// <summary>What it does to his mood: a man who wants out is glad, an unhappy one doesn't mind, a settled one is hurt (4 to 12), more
    /// if he's loyal or one of your best three, half as much far down the bench.</summary>
    public static double Mood(Player p, int rank) =>
        p.TradeRequested ? 6 : p.Morale < 50 ? 0
        : -Math.Round(Math.Clamp((4 + p.Hidden.Loyalty * 0.25 + (rank <= 3 ? 3 : 0)) * (rank > 10 ? 0.5 : 1), 2, 12));
}

/// <summary>
/// K78 (run 612; Danny, Dec 31: "mark a player as for sale, so clubs come with bids"): you make a player open to offers, and in the
/// transfer windows clubs that would play him, and can pay, bid: in January within days, in the summer when free agency opens (at
/// once if it is open). They know he's for sale, so they bid under his value. He has his own view of it. If nobody can take him, the
/// page says what stops them. The draws are hashed: nothing changes in a career where nobody is put up, and the world's stream never moves.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The players you've put up, and this window's taken off again.</summary>
    public List<SaleListing> Listings { get; } = new();

    private SaleListing? ListingOf(Player p) => Listings.FirstOrDefault(x => x.PlayerId == p.Id);

    /// <summary>Is he open to offers now?</summary>
    public bool UpForSale(Player p) => Employed && p.TeamId == HumanTeam.Id && ListingOf(p) is { Off: false };

    /// <summary>Your players open to offers, best first.</summary>
    public List<Player> ForSaleNow() => HumanTeam.Roster.Where(UpForSale).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();

    /// <summary>The summer's bids come once free agency is open: before that, clubs are still settling their own deals.</summary>
    private bool SummerOffersOpen => Phase == SessionPhase.Offseason && Offseason is { Phase: OffseasonPhase.FreeAgency };

    /// <summary>Came to you not long ago: weeks with you far fewer than the rest of the squad's (the men already there when you took over aren't new).</summary>
    private bool CameLately(Player p, int weeks)
    {
        if (p.Contract is { } c && c.StartSeason < League.Season) return false;   // a deal from before this season: he didn't come in it
        int his = HumanTeam.WeeksTogether.GetValueOrDefault(p.Id), most = HumanTeam.Roster.Max(q => HumanTeam.WeeksTogether.GetValueOrDefault(q.Id));
        return his < weeks && most - his >= 4;
    }

    /// <summary>Why he can't be put up for sale, or null.</summary>
    public string? CannotOffer(Player p)
    {
        if (RosterMovesClosed is { } closed) return closed;
        if (p.TeamId != HumanTeam.Id || !HumanTeam.Roster.Contains(p)) return "He isn't your player.";
        if (OnLoan(p)) return "He's on loan: he can't be sold until it ends.";
        if (MyExpiring.Contains(p) || p.Contract is not { Years: >= 1 } c) return "His deal is up, so there's nothing to sell: he can leave for nothing.";
        if (Phase == SessionPhase.Offseason && c.StartSeason > League.Season) return "He has just signed his deal: no club asks about him before January.";
        // Before the summer the last chance of a fee for him is January, while a club still has time to answer.
        if (LastChanceGone(p) || Phase != SessionPhase.Offseason && EndsThisSummer(p, HumanTeam) && Today.Month == 1 && TooLateInJanuary(p)) return "His deal ends this summer, so January was the last chance of a fee for him.";
        if (JustBought(p) || CameLately(p, OpenOffers.SettlingWeeks)) return "He has only just joined: no club asks about him this soon.";
        return null;
    }

    /// <summary>
    /// The clubs that would bid for him today. He'd be one of their best eight, no more than six points past their best, and he'd join them; they have
    /// the fee, a place, and his wage suits them (<see cref="WorthHisPay"/>). Clubs going down don't shop, and neither does one
    /// with a bid for another of your men on the table.
    /// </summary>
    public SaleInterest BuyersFor(Player p)
    {
        var asked = ListingOf(p)?.Clubs; int would = 0, pay = 0, dear = 0, done = 0; long least = 0;
        var offers = new List<(Team, long, long)>();
        if (p.Contract is not { Years: >= 1 } || MissesTheRunIn(p)) return new(0, 0, offers);
        double myScale = SummerGoingDown(HumanTeam) ? Competitions.Get(UsaPyramid.Tier2).SalaryScale : MySalaryScale;
        long? cap = SaleCap(p);
        void Ask(Team t, WorldCompetition? comp)
        {
            if (t == HumanTeam || !t.Money.Ready || t.Roster.Count < 8) return;
            double scale = comp?.Profile.SalaryScale ?? 1;
            var best = t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).ToList();
            if (best[7] > p.CurrentAbility || best[0] + 6 < p.CurrentAbility) return;
            if (TransferMarket.WontJoin(p, myScale, scale, Today) != null || GoesDown(t) || SummerGoingDown(t) || SummerGoingUp(t)) return;
            if (!ForeignPlace(comp, t, p)) return;
            would++;
            if (asked?.Contains(t.Id) == true || TurnedDownFee(p, t) != null) { done++; return; }
            if (t.Money.Embargo || SoldLately(p, t) || t.Roster.Count + AwayOnLoan(t) >= (comp == null ? League.Finance.RosterMax : GameWorld.RosterMaximum)) return;
            long value = ValueOf(p, Math.Min(MySalaryScale, scale)), purse = Math.Min(t.Money.TransferBudget, t.Money.Balance);
            long fee = OpenOffers.Fee(value, VeteranBids.Unit(Seed, League.Season, p.Id, t.Id * 16 + (Phase == SessionPhase.Offseason ? 5 : 4)));
            if (cap is { } most) fee = Math.Min(fee, most / 10_000 * 10_000);
            fee = HurtBid(p, fee).Fee;
            if (fee > purse && purse >= Math.Min(fee, value * OpenOffers.LeastShare)) fee = purse / 10_000 * 10_000;
            if (fee <= 0 || fee > purse || BidsForYours(t)) return;
            pay++;
            long wage = AskOfBuyer(p, t).Wage;
            if (wage <= 0) return;
            if (!WorthHisPay(p, t)) { dear++; return; }
            if (wage > Budgets.Room(t) + (long)(t.Money.WageBudget * OpenOffers.WageStretch)) { least = least == 0 ? wage : Math.Min(least, wage); return; }
            offers.Add((t, fee, wage));
        }
        foreach (var t in League.Teams) Ask(t, null);
        foreach (var comp in World.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic)) foreach (var t in comp.Clubs) Ask(t, comp);
        return new(would, pay, offers, dear, least, done);
    }

    /// <summary>The most a club bids for a man you got lately: within a year, what you paid for him; if he came for nothing since the last
    /// season, <see cref="OpenOffers.FreeManShare"/> of a year's wage, as anybody could have had him. Otherwise putting a man up would turn a cheap signing into money
    /// on demand (H902).</summary>
    private long? SaleCap(Player p)
    {
        long free = (long)((p.Contract?.Salary ?? 0) * OpenOffers.FreeManShare);
        if (TransferLog.LastOrDefault(r => r.PlayerId == p.Id) is { } r && r.ToTeamId == HumanTeam.Id && r.Date > Today.AddDays(-365)) return r.Fee > 0 ? r.Fee : free;
        return CameLately(p, PeopleEngine.DayOneWeeks) && p.Draft?.Year != League.Season && p.Draft?.Year != League.Season + 1 ? free : null;
    }

    /// <summary>What stops the clubs, in a sentence; empty when somebody would bid.</summary>
    public string WhyNobodyBids(Player p, SaleInterest i)
    {
        if (i.Clubs > 0) return "";
        string wage = Budgets.Money(p.Contract?.Salary ?? 0);
        if (MissesTheRunIn(p)) return "Nobody bids for a man who is out for a month or more.";
        if (i.WouldPlay == 0) return "No club he would join has a place for him.";
        string many = $"{i.WouldPlay} club{(i.WouldPlay == 1 ? "" : "s")} would play him";
        if (i.Asked > 0 && i.CanPay == 0) return i.Asked == i.WouldPlay ? "The clubs that would take him have bid already." : $"{many}. {i.Asked} {(i.Asked == 1 ? "has" : "have")} bid already, and none of the others has the fee and a free place.";
        if (i.CanPay == 0) return $"{many}, but none has the fee and a free place for him now.";
        return i.TooDear * 2 > i.CanPay || i.LeastWage == 0 ? $"{many}, but {wage} a year is more than they have room for, or more than they'd pay a man like him."
            : $"{many}, but he'd cost them about {Budgets.Money(i.LeastWage)} a year, and none of those with the fee has the wage room.";
    }

    /// <summary>What he'll make of it, before you decide: the mood line and the words.</summary>
    public (double Mood, string Says) ViewOnSale(Player p)
    {
        int rank = 1 + HumanTeam.Roster.Count(q => q != p && q.CurrentAbility > p.CurrentAbility);
        double mood = ListingOf(p)?.Mood ?? (WantsAway(p) ? 0 : OpenOffers.Mood(p, rank));
        return (mood, mood == 0 && WantsAway(p) ? "He wants to go, so he won't mind." : mood > 0 ? "He asked to leave, so he'd be glad you're trying." : mood == 0 ? "He's unhappy here. He wouldn't mind."
            : mood <= -9 ? "He'd be hurt: he thought he was part of this." : "He wouldn't like it.");
    }

    /// <summary>You promised him a move, or turned one down that he wanted: being put up doesn't hurt him.</summary>
    private bool WantsAway(Player p) => !p.TradeRequested && (MovePromise(p) != null || p.BoostReason == PeopleEngine.DeniedReason && p.BoostUntil > Today);

    /// <summary>In January: no club could answer before the window shuts (for a man who isn't up, or who was put up too late).</summary>
    private bool TooLateInJanuary(Player p) => UpForSale(p) ? NextAnswer(p) == null : Today.Day + OpenOffers.AnswerDays[0] >= LastAnswerDay;

    /// <summary>His deal ends this summer, and January is over: nobody pays a fee for him any more.</summary>
    private bool LastChanceGone(Player p) => Phase != SessionPhase.Offseason && Today.Month is >= 2 and <= 7 && EndsThisSummer(p, HumanTeam);

    /// <summary>When the bids come, for the page: null while they can come now.</summary>
    public string? OffersStart(Player p) => SummerOffersOpen ? null
        : WindowOpen && Phase != SessionPhase.Offseason ? !TooLateInJanuary(p) ? null
            : "It's too late for a club to answer this January." + (EndsThisSummer(p, HumanTeam) ? " His deal ends this summer, so it was the last chance of a fee." : " Bids come in the summer, when free agency opens.")
        : Phase == SessionPhase.Offseason && Offseason is not { Phase: OffseasonPhase.Complete } ? "Bids come when free agency opens."
        : Today.Month is >= 2 and <= 6 && Phase != SessionPhase.Offseason ? "Bids come in the summer, when free agency opens." : "Bids come in January.";

    /// <summary>The next day a club may bid for him this January, or null when nobody else will.</summary>
    public DateOnly? NextAnswer(Player p)
    {
        if (ListingOf(p) is not { Off: false } l || Phase == SessionPhase.Offseason || Today.Month != 1 || l.Clubs.Count >= OpenOffers.MostClubs) return null;
        var from = AnswersFrom(l);
        return OpenOffers.AnswerDays.Select(d => from.AddDays(d)).Where(d => d > Today && d.Month == 1 && d.Day < LastAnswerDay).Cast<DateOnly?>().FirstOrDefault();
    }

    /// <summary>A bid made on this day of January or later couldn't be read and answered in time.</summary>
    private const int LastAnswerDay = 30;

    private DateOnly AnswersFrom(SaleListing l) => l.On.Year == Today.Year && l.On.Month == 1 ? l.On : new DateOnly(Today.Year, 1, 1);

    /// <summary>Where his sale stands, in a sentence for the page.</summary>
    public string SaleStatus(Player p)
    {
        int open = OpenBids.Count(b => b.PlayerId == p.Id);
        if (open > 0) return open == 1 ? "1 bid is waiting for your answer." : $"{open} bids are waiting for your answer.";
        const string again = "Clubs could take him now: take him off and offer him again to ask them.";
        if (ListingOf(p) is { } l && Phase != SessionPhase.Offseason && Today.Month == 1 && NextAnswer(p) == null)
        {
            if (l.Clubs.Count >= OpenOffers.MostClubs) return "No more clubs will bid this January.";
            if (Today.Day + OpenOffers.AnswerDays[0] < LastAnswerDay) return WhyNobodyBids(p, BuyersFor(p)) is { Length: > 0 } stops ? stops : again;
        }
        if (OffersStart(p) is { } later) return later;
        if (WhyNobodyBids(p, BuyersFor(p)) is { Length: > 0 } why) return why;
        return NextAnswer(p) is { } day ? $"The next club should answer by {day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}."
            : ListingOf(p) is { Clubs.Count: < OpenOffers.SummerClubs } ? again : "No more clubs will bid this summer.";
    }

    /// <summary>Put a player up for sale. Returns what happened, for the page.</summary>
    public string OfferForSale(Player p)
    {
        if (CannotOffer(p) is { } no) return no;
        TidyListings();
        if (UpForSale(p)) return $"{p.Name} is already open to offers.";
        var l = ListingOf(p);
        if (l == null)
        {
            l = new SaleListing { PlayerId = p.Id, Mood = ViewOnSale(p).Mood, DealStart = p.Contract!.StartSeason, Window = WindowOpen ? WindowName : "" };
            Listings.Add(l);
            p.Morale = Math.Max(0, p.Morale + Math.Min(0, l.Mood / 2));   // the day he hears; the rest is the mood line while he's up
        }
        l.Off = false; l.On = Today;
        p.ForSaleMood = l.Mood;
        string said = $"{p.Name} is open to offers.";
        if (SummerOffersOpen)
        {
            int n = BringOffers(p, l, OpenOffers.SummerClubs);
            said += n > 0 ? $" {n} club{(n == 1 ? " has" : "s have")} bid." : l.Clubs.Count >= OpenOffers.SummerClubs ? " No other club will bid this summer." : " " + WhyNobodyBids(p, BuyersFor(p));
            l.ToldNone |= n == 0;   // said here, on the page
        }
        else if (WindowOpen && Phase != SessionPhase.Offseason && l.Clubs.Count >= OpenOffers.MostClubs) said += " No other club will bid this January.";
        else said += " " + (OffersStart(p) ?? (WhyNobodyBids(p, BuyersFor(p)) is { Length: > 0 } why ? why : "The first club should answer in a couple of days."));
        SaveNow();
        return said;
    }

    /// <summary>Take him off again. Bids already made stand until they lapse.</summary>
    public string TakeOffSale(Player p)
    {
        if (ListingOf(p) is not { Off: false } l) return "";
        l.Off = true;
        p.ForSaleMood = 0;
        SaveNow();
        return $"{p.Name} is no longer open to offers." + (IncomingBids.Any(b => b.PlayerId == p.Id) ? " A bid already made stands until you answer it." : "");
    }

    /// <summary>A day of the season: in January, on a listed man's answer days, one more club bids.</summary>
    private void OffersDay()
    {
        if (Listings.Count == 0) return;
        TidyListings();
        if (!Employed || InCollege || Phase == SessionPhase.Offseason || Today.Month != 1 || Today.Day >= LastAnswerDay) return;
        foreach (var p in ForSaleNow())
        {
            var l = ListingOf(p)!;
            int day = Array.IndexOf(OpenOffers.AnswerDays, Today.DayNumber - AnswersFrom(l).DayNumber);
            if (day < 0 || l.Clubs.Count >= OpenOffers.MostClubs) continue;
            if (BringOffers(p, l, 1) == 0 && day >= 1 && l.Clubs.Count == 0 && !l.ToldNone)
            {
                l.ToldNone = true;
                Post($"No bids for {p.Name}", $"{p.Name} has been open to offers since {l.On.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}, and nobody has bid. {WhyNobodyBids(p, BuyersFor(p))} He stays open to offers until you take him off.", "Transactions");
            }
        }
    }

    /// <summary>Free agency opens: every club that would have one of your listed men answers at once.</summary>
    private void OffersSummerDay()
    {
        if (Listings.Count == 0) return;
        TidyListings();
        if (!Employed || InCollege) return;
        foreach (var p in ForSaleNow())
        {
            if (CannotOffer(p) != null) continue;
            var l = ListingOf(p)!;
            if (BringOffers(p, l, OpenOffers.SummerClubs) > 0 || l.Clubs.Count > 0) continue;
            l.ToldNone = true;
            Post($"No bids for {p.Name}", $"{p.Name} is open to offers, and nobody has bid as free agency opens. {WhyNobodyBids(p, BuyersFor(p))}", "Transactions");
        }
    }

    /// <summary>Up to <paramref name="most"/> new clubs bid, in one message. Clubs of your level and above come before smaller ones. Returns how many did.</summary>
    private int BringOffers(Player p, SaleListing l, int most)
    {
        bool summer = Phase == SessionPhase.Offseason;
        most = Math.Min(most, (summer ? OpenOffers.SummerClubs : OpenOffers.MostClubs) - l.Clubs.Count);
        if (most <= 0) return 0;
        double Draw(Team t) => VeteranBids.Unit(Seed, League.Season, p.Id, t.Id * 16 + (summer ? 7 : 6));
        var offers = BuyersFor(p).Offers.Where(o => !l.Clubs.Contains(o.Club.Id) && !IncomingBids.Any(b => b.PlayerId == p.Id && b.FromTeamId == o.Club.Id))
            .OrderBy(o => ScaleOf(o.Club) >= MySalaryScale - 1e-9 ? 0 : 1).ThenBy(o => Draw(o.Club)).ThenBy(o => o.Club.Id).Take(most).ToList();
        if (offers.Count == 0) return 0;
        bool first = l.Clubs.Count == 0;
        long value = ValueOf(p, MySalaryScale), wageNow = p.Contract!.Salary;
        long saved = summer ? wageNow : (long)(wageNow * ShareOfSeasonLeft()) / 10_000 * 10_000;
        var expires = summer ? Today.AddDays(14) : Today.Day > 26 ? new DateOnly(Today.Year, 1, 31) : Today.AddDays(5);
        var lines = new List<string>(); string view = "";
        foreach (var (club, fee, wage) in offers)
        {
            l.Clubs.Add(club.Id);
            var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = club.Id, Fee = fee, Expires = expires };
            string wish = BiggerClubSays(bid, p, club, MySalaryScale).Wish;
            IncomingBids.Add(bid);
            lines.Add($"{club.FullName} ({ContextOf(club).Name}) bid {Budgets.Money(fee)}.{(wish.Length > 0 ? wish : $" They'd pay him about {Budgets.Money(wage)} a year.")}");
        }
        string hurt = HurtBid(p, offers[0].Fee).Says;
        string others = IncomingBids.Count(b => b.PlayerId == p.Id && b.Expires >= Today) - offers.Count is > 0 and var n ? $" {(n == 1 ? "An earlier bid is" : $"{n} earlier bids are")} still on the table." : "";
        if (NextAnswer(p) != null) view = " Another club may still come.";
        Post($"Bid for {p.Name}", (first ? $"You made {p.Name} open to offers. " : $"{p.Name} is open to offers, and another club wants him. ") + $"{string.Join("\n", lines)}{hurt}\n\nSelling saves {Budgets.Money(saved)} of wages{(summer ? " next season" : " this season")}; "
            + $"your front office values him at about {Budgets.Money(value)}, and clubs bid less for a man they know is for sale.{SaleBillsLine(offers.Max(o => o.Fee))}{others}{view} Accept or reject on the Transactions page by {expires.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}.", "Transactions");
        return offers.Count;
    }

    /// <summary>Drops the listings of men who have left, or signed a new deal, and last window's of men taken off; a new window starts its clubs afresh.</summary>
    private void TidyListings()
    {
        foreach (var l in Listings.ToList())
        {
            var p = HumanTeam.Roster.FirstOrDefault(x => x.Id == l.PlayerId);
            bool newWindow = WindowOpen && l.Window != WindowName;
            if (p == null || !Employed || p.Contract?.StartSeason != l.DealStart || newWindow && l.Off || LastChanceGone(p))
            {
                Listings.Remove(l);
                if ((p ?? Anywhere(l.PlayerId)) is { } gone) gone.ForSaleMood = 0;
                continue;
            }
            if (newWindow) { l.Window = WindowName; l.Clubs.Clear(); l.ToldNone = false; }
            // He asks to leave while he's up, or makes his peace: his view of it turns with him.
            double mood = p.TradeRequested ? OpenOffers.Mood(p, 1) : WantsAway(p) ? 0 : Math.Min(0, l.Mood);
            if (mood != l.Mood) { l.Mood = mood; if (!l.Off) p.ForSaleMood = mood; }
        }
    }

    /// <summary>A new job: the old club's listings end there.</summary>
    private void DropListings()
    {
        foreach (var l in Listings)
            if (Anywhere(l.PlayerId) is { } p) p.ForSaleMood = 0;
        Listings.Clear();
    }

    private Player? Anywhere(int id) => League.AllActivePlayers.Concat(League.FreeAgents).Concat(World.Competitions.SelectMany(c => c.Clubs).SelectMany(t => t.Roster)).FirstOrDefault(p => p.Id == id);

    /// <summary>After a load: the mood line isn't saved on the player.</summary>
    internal void RestoreListings(IEnumerable<SaleListing> saved)
    {
        Listings.Clear(); Listings.AddRange(saved);
        foreach (var l in Listings.Where(l => !l.Off))
            if (HumanTeam.Roster.FirstOrDefault(p => p.Id == l.PlayerId) is { } p) p.ForSaleMood = l.Mood;
    }

    /// <summary>
    /// The one man worth putting up when a club in a relegation place has January's window open: on real money, 26 or over, outside its
    /// best two, with two clubs or more ready to bid. Null when nobody fits, or when somebody is up already.
    /// </summary>
    public Player? SaleIdea()
    {
        if (!Employed || InCollege || Phase != SessionPhase.RegularSeason && !Abroad || Phase == SessionPhase.Offseason || Today.Month != 1 || Today.Day > 25 || MyRecord.Games < 15 || !AtTheFoot(HumanTeam)) return null;
        if (_saleIdea.Day == Today && _saleIdea.Team == HumanTeam.Id) return Still(_saleIdea.Id);
        int id = 0, clubs = 0;
        if (ForSaleNow().Count == 0 && IncomingBids.Count == 0 && SaleBlocked() == null)
            id = HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Skip(2).Where(p => p.Age(Today) >= 26 && CannotOffer(p) == null && ListingOf(p) == null)
                .OrderByDescending(p => p.Contract!.Salary).ThenBy(p => p.Id).Take(5).FirstOrDefault(p => (clubs = BuyersFor(p).Clubs) >= 2)?.Id ?? 0;
        _saleIdea = (Today, HumanTeam.Id, id); SaleIdeaClubs = clubs;
        return Still(id);

        Player? Still(int who) => who == 0 || ForSaleNow().Count > 0 || IncomingBids.Count > 0 ? null : HumanTeam.Roster.FirstOrDefault(p => p.Id == who && ListingOf(p) == null);
    }
    private (DateOnly Day, int Team, int Id) _saleIdea;
    /// <summary>How many clubs would bid for <see cref="SaleIdea"/>, as counted that day.</summary>
    public int SaleIdeaClubs { get; private set; }
}
