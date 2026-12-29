using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 484 (USA depth plan L4, "selling your stars"; the critic's K78 for the pyramid): in each window, bigger clubs (the NBA,
/// a higher US tier, a richer league abroad) bid for a lower US club's best players. Each bid names the fee, the wages a sale
/// saves, what he'd earn there and whether he wants to go; the assistant frames the choice by the promotion race. Bids come on
/// fixed days (Jan 5 and 19, and the day free agency opens) and draw nothing from the world's random stream.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>A coach of a lower US club, in work: the clubs above him shop in his roster.</summary>
    private bool StarBidsOn => Employed && !InCollege && League.Finance.OpenMarket && HumanLeague is { } l && UsaPyramid.IsPyramid(l.Key);

    /// <summary>Your best players a bigger club would pay for (best first): under contract past today, 31 or under.</summary>
    public List<Player> StarsOnShow() => !StarBidsOn ? new()
        : HumanTeam.Roster.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(StarBids.Considered)
            .Where(p => p.Contract is { Years: >= 1 } && p.Age(Today) <= StarBids.MaxAge && !OnLoan(p)).ToList();

    /// <summary>January's star bids, on their days.</summary>
    private void StarBidsJanuaryDay()
    {
        if (!StarBidsOn || !JanuaryWindowStories) return;
        if (Today.Day == StarBids.FirstDay) BidForStars(StarBids.JanuaryBids, salt: 31, summer: false);
        else if (Today.Day == StarBids.SecondDay) BidForStars(StarBids.JanuaryBids, salt: 32, summer: false);
    }

    /// <summary>The summer's star bids, the day free agency opens.</summary>
    internal void StarBidsSummerDay()
    {
        if (StarBidsOn) BidForStars(StarBids.SummerBids, salt: 33, summer: true);
    }

    /// <summary>Whether he has had a bid this window that rules out a star bid (one bid a man a window).</summary>
    /// Review (PR #565): in January any bid for him counts (a veteran bid on the 8th, or a star bid on the 5th), so one man
    /// never draws a star bid and a veteran bid in one window.
    private bool StarBidThisWindow(Player p, bool summer) => Inbox.Any(m => m.Title == $"Bid for {p.Name}"
        && (summer ? m.Body.Contains(StarBidMark) && m.Date.Year == Today.Year && m.Date.Month >= 5
                   : m.Date.Year == Today.Year && m.Date.Month == 1 && (m.Body.Contains(StarBidMark) || m.Body.Contains("ends this summer"))));

    /// <summary>The words every star bid carries (how a reload tells one from the other bids).</summary>
    private const string StarBidMark = "a step up for him";

    /// <summary>K104 (run 562, critic #44): a coach of any club below the NBA, in work: what a bigger club's bid means to the player is
    /// told, and refusing it has a price. (The number of bids is as it was: <see cref="StarBidsOn"/> is still the US pyramid's.)</summary>
    private bool BiggerClubsCall => Employed && !InCollege && !InNabl && League.Finance.OpenMarket && HumanLeague != null;

    /// <summary>K104: a bid from a clearly bigger club, in words: his wage there, whether he wants to go, and your assistant's view. It
    /// marks the bid, so a refusal opens the same talk a star bid's does. Empty when the buyer isn't bigger.</summary>
    private (string Wish, string View) BiggerClubSays(IncomingBid bid, Player p, Team buyer, double myScale)
    {
        if (GoesDown(buyer) || SummerGoingDown(buyer)) return ("", "");   // H918: no step up to a club going down
        myScale = Math.Max(myScale, MyTalksScale);   // nor to a club in the league yours has just gone up to
        if (!BiggerClubsCall || ScaleOf(buyer) < myScale * StarBids.BiggerBy || p.Contract is not { } c) return ("", "");
        bool summer = Phase == SessionPhase.Offseason;
        bid.WageThere = ContractTalks.Demand(p, buyer, Today, ScaleOf(buyer), League.Finance, false, floor: FloorAt(p, buyer)).Wage;
        // Only one of your best three, or a man you promised a move, brings it to your door: a bench man's bid must not use up the
        // window's one talk before your star's.
        bool wants = StarBids.WantsToGo(c.Salary, bid.WageThere);
        bid.WantsToGo = wants && (MovePromise(p) != null
            || HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).ThenBy(x => x.Id).Take(StarBids.Considered).Contains(p));
        long saved = summer ? c.Salary : (long)(c.Salary * ShareOfSeasonLeft()) / 10_000 * 10_000;
        string? place = summer || MyRecord.Games == 0 || MyRank <= 0 ? null : $"we're {Ordinal(MyRank)} in the {HumanLeagueName}";
        return ($" They'd pay him about {Budgets.Money(bid.WageThere)} a year (he's on {Budgets.Money(c.Salary)} with you). "
                + (bid.WantsToGo ? WantsToGoLine(p) : wants ? "He'd like the move, but he won't make a fuss about it." : "He'd listen, but he's settled here."),
            $"\n\nYour assistant: \"Selling funds two signings at about {Budgets.Money(StarBids.EachOfTwo(bid.Fee, saved))} each, or keep him{(place == null ? " for next season" : $": {place}")}.\"");
    }

    /// <summary>H942, H943 (run 572): a man nobody bids for just now. In the season: one out for a month or more (he'd miss the run-in he is
    /// bought for). Any time: one who joined you for a fee in the last <see cref="JustBoughtDays"/> days.</summary>
    private bool NoBidNow(Player p) => Phase != SessionPhase.Offseason && p.Injury is { } i && i.DaysOut(Today) >= 30
        || TransferLog.Any(r => r.PlayerId == p.Id && r.ToTeamId == HumanTeam.Id && r.Date > Today.AddDays(-JustBoughtDays) && r.Date <= Today);

    /// <summary>H943 (run 572): how long a man you bought is left alone, about one window.</summary>
    public const int JustBoughtDays = 45;

    /// <summary>H942 (run 572): a summer bid for a man who will miss the start of the season is lower, and says so.</summary>
    private (long Fee, string Says) HurtBid(Player p, long fee) => Phase == SessionPhase.Offseason && p.Injury is { } i && i.ReturnDate > new DateOnly(Today.Year, 11, 1)
        ? ((long)(fee * 0.7) / 10_000 * 10_000, $" He's out until about {i.ReturnDate.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)} ({i.InWords}), and they've bid less for it.") : (fee, "");

    private void BidForStars(int count, int salt, bool summer)
    {
        double myScale = MySalaryScale;
        // H918 (run 568): a club going down sells, it doesn't shop (the relegated Aces offered a G League star $12.1M a year as "a step up"),
        // and a club in the league you are going up to is no step up from yours.
        double toBeat = summer ? Math.Max(myScale, MyTalksScale) : myScale;
        int made = 0;
        var clubs = League.Teams.Concat(World.Competitions.Where(c => c.Profile.Kind != CompetitionKind.Continental).SelectMany(c => c.Clubs))
            .Where(t => t != HumanTeam && t.Money.Ready && ScaleOf(t) >= toBeat * StarBids.BiggerBy
                && !(summer && (GoesDown(t) || SummerGoingDown(t)))).ToList();
        // K100 (run 558): a man you promised a move is shown first, whatever the others are worth.
        var show = StarsOnShow();
        var promised = HumanTeam.Roster.Where(p => MovePromise(p) != null && p.Contract is { Years: >= 1 } && !OnLoan(p)).OrderBy(p => p.Id).ToList();
        foreach (var p in promised.Concat(show.Except(promised)).ToList())
        {
            if (made >= count) break;
            if (IncomingBids.Any(b => b.PlayerId == p.Id) || StarBidThisWindow(p, summer) || NoBidNow(p)) continue;
            long value = ValueOf(p, myScale);
            if (value <= 0) continue;
            long fee = StarBids.Fee(value, VeteranBids.Unit(Seed, League.Season, p.Id, salt));
            if (PaidFor(p) is { } paid) fee = Math.Min(fee, (long)TransferMarket.Anchored(fee, paid, Today) / 10_000 * 10_000);
            (fee, string hurtLine) = HurtBid(p, fee);
            if (fee <= 0) continue;
            var bidders = clubs
                .Where(t => !SoldLately(p, t)) // H319 (run 498)
                .Where(t => t.Money.TransferBudget >= fee && t.Roster.Count < (League.Teams.Contains(t) ? League.Finance.RosterMax : GameWorld.RosterMaximum))
                // he'd play for them: at least their eighth man, and no further than six past their best
                .Where(t => t.Roster.Count >= 8
                         && t.Roster.Select(x => x.CurrentAbility).OrderByDescending(x => x).Skip(7).First() <= p.CurrentAbility
                         && t.Roster.Max(x => x.CurrentAbility) + 6 >= p.CurrentAbility)
                .Select(t => (t, d: ContractTalks.Demand(p, t, Today, ScaleOf(t), League.Finance, false, floor: FloorAt(p, t))))
                .Where(x => x.d.Wage <= Math.Max(0, Budgets.Room(x.t)) && x.d.Wage > 0)
                .OrderBy(x => x.t.Id).ToList();
            if (bidders.Count == 0) continue;
            var (buyer, demand) = bidders[(int)(VeteranBids.Unit(Seed, League.Season, p.Id, salt + 10) * bidders.Count) % bidders.Count];
            var expires = summer ? Today.AddDays(14) : new DateOnly(Today.Year, 1, 31);
            long wage = p.Contract!.Salary;
            long saved = summer ? wage : (long)(wage * ShareOfSeasonLeft()) / 10_000 * 10_000;
            bool wants = StarBids.WantsToGo(wage, demand.Wage);
            IncomingBids.Add(new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = fee, Expires = expires, WantsToGo = wants, WageThere = demand.Wage });
            int rank = HumanTeam.Roster.OrderByDescending(x => x.CurrentAbility).ThenBy(x => x.Id).ToList().IndexOf(p) + 1;
            string who = rank == 1 ? "your best player" : rank <= StarBids.Considered ? "one of your best three" : "one of your players";
            var race = summer ? null : HumanLeague is { } lg ? PromotionRace.Of(lg, HumanTeam, Today) : null;
            string? raceLine = race == null ? null
                : race.First ? $"We're top of the {race.Division} division{(race.Back < 0 ? $", {PromotionRace.Games(-race.Back)} clear" : "")}."
                : $"We're {Ordinal(race.Place)} in the {race.Division} division, {BackOf(race, race.Leader.Team.FullName)}.";
            bool inRace = race != null && race.UpAlive && (race.First || race.Back <= 4);
            Post($"Bid for {p.Name}",
                $"{buyer.FullName} ({ContextOf(buyer).Name}) have bid {Budgets.Money(fee)} for {p.Name}, {who} (CA {p.CurrentAbility}, {p.Age(Today)}). "
                + $"It's {StarBidMark}: they'd pay him about {Budgets.Money(demand.Wage)} a year (he's on {Budgets.Money(wage)} with you). "
                + (wants ? WantsToGoLine(p) : "He'd listen, but he's settled here.")
                + $" Selling saves {Budgets.Money(saved)} of wages{(summer ? " next season" : " this season")}; your front office values him at about {Budgets.Money(value)}.{hurtLine}{SaleBillsLine(fee)}\n\n"
                + StarBids.Framing(fee, saved, raceLine, inRace, summer, race?.UpAlive == true) + $" Accept or reject on the Transactions page by {expires:MMM d}.", "Transactions");
            made++;
        }
    }


    /// <summary>
    /// L5 (run 485): in a lower division, where money is tight, what a fee means to the books: its share of a season's revenue,
    /// and what it does to a debt. Empty elsewhere.
    /// </summary>
    internal string SaleBillsLine(long fee)
    {
        var m = HumanTeam.Money;
        if (!m.Tight || !m.Ready || m.Revenue <= 0 || fee <= 0) return "";
        string share = $" Money is tight here: the fee is {Math.Round(100.0 * fee / m.Revenue):0}% of a season's revenue";
        if (m.Balance >= 0) return share + ".";
        long debt = -m.Balance;
        return share + (fee >= debt ? $" and would clear the club's {Budgets.Money(debt)} debt." : $" and would pay off {Budgets.Money(fee)} of the club's {Budgets.Money(debt)} debt.");
    }
}
