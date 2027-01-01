using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 521 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Trade deadline day",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the January window's deadline board. In this world every move is a
/// transfer (there are no trades on the open market, `danny-no-trades-dec5`), so the deadline is the January window's last day,
/// Jan 31. The board counts down to it, puts the newest deal on the TRANSFER ALERT card with both sides (the player to the buyer,
/// the fee to the seller) and a one-line take, and lists every deal of the window on the deals-done rail. Pure: reads the
/// career's transfer log; nothing is invented for display.
/// </summary>
public static class DeadlineDay
{
    public enum Stage { Before, Open, Day, Shut }

    /// <summary>One deal of the window.</summary>
    /// <param name="Player">The man as he is now (null if he has left the game).</param>
    /// <param name="Yours">You bought or sold him.</param>
    /// <param name="Here">He moved within your league (bought or sold by one of its clubs).</param>
    public sealed record Deal(TransferRecord Record, Player? Player, Team? From, Team? To, bool Yours, bool Here)
    {
        public bool Bought(int? me) => me is { } id && Record.ToTeamId == id;
        public bool Sold(int? me) => me is { } id && Record.FromTeamId == id;
    }

    /// <summary>The board.</summary>
    /// <param name="Year">The January the window is in.</param>
    /// <param name="DaysLeft">Before: days until Jan 1. Open: days until Jan 31. Day and Shut: 0.</param>
    /// <param name="Deals">The window's deals, newest day first; within a day yours, then your league's, then the rest.</param>
    /// <param name="Alert">The TRANSFER ALERT card: the newest day's deal (yours first, then your league's, then the biggest fee).</param>
    /// <param name="TodayCount">How many deals were done today so far (the computer clubs' deals of a day are done as it ends, so
    /// they show the morning after; yours show at once).</param>
    /// <param name="DeadlineCount">How many deals were done on deadline day itself (Jan 31).</param>
    public sealed record Board(int Year, DateOnly Date, Stage Stage, int DaysLeft, IReadOnlyList<Deal> Deals, Deal? Alert, int TodayCount, int DeadlineCount, long Fees)
    {
        /// <summary>The show is "deadline day" on Jan 31 and the morning after, when its deals are in.</summary>
        public bool IsDeadlineShow => Stage == Stage.Day || Date == Shuts(Year).AddDays(1);
    }

    public static DateOnly Opens(int year) => new(year, 1, 1);
    public static DateOnly Shuts(int year) => new(year, 1, 31);

    /// <summary>Where the window stands on <paramref name="today"/>, and the days to count.</summary>
    public static (Stage stage, int days) Where(int year, DateOnly today)
    {
        if (today < Opens(year)) return (Stage.Before, Opens(year).DayNumber - today.DayNumber);
        if (today < Shuts(year)) return (Stage.Open, Shuts(year).DayNumber - today.DayNumber);
        return today == Shuts(year) ? (Stage.Day, 0) : (Stage.Shut, 0);
    }

    /// <summary>
    /// Reads the window of <paramref name="year"/>'s January as it stands on <paramref name="today"/>. <paramref name="find"/>
    /// finds a player anywhere; <paramref name="club"/> a club by id; <paramref name="me"/> is your club; <paramref name="mine"/>
    /// the clubs of your league.
    /// </summary>
    public static Board Read(int year, DateOnly today, IReadOnlyList<TransferRecord> log, Func<int, Player?> find, Func<int, Team?> club, int? me, ISet<int> mine)
    {
        var (stage, days) = Where(year, today);
        var last = today < Shuts(year) ? today : Shuts(year);
        var deals = new List<Deal>();
        for (int i = log.Count - 1; i >= 0; i--)   // the log is in the order the deals were done: newest last
        {
            var r = log[i];
            if (r.Date < Opens(year) || r.Date > last) continue;
            bool yours = me is { } id && (r.FromTeamId == id || r.ToTeamId == id);
            deals.Add(new Deal(r, find(r.PlayerId), club(r.FromTeamId), club(r.ToTeamId), yours, mine.Contains(r.FromTeamId) || mine.Contains(r.ToTeamId)));
        }
        // H1044 (run L3): a day can bring thirty deals from every league, so yours and your league's lead it. Stable: the rest keep newest first.
        deals = deals.OrderByDescending(d => d.Record.Date).ThenByDescending(d => d.Yours).ThenByDescending(d => d.Here).ToList();
        Deal? alert = deals.Count == 0 ? null
            : deals.Where(d => d.Record.Date == deals[0].Record.Date)
                .OrderByDescending(d => d.Yours).ThenByDescending(d => d.Here).ThenByDescending(d => d.Record.Fee).First();
        return new Board(year, today, stage, days, deals, alert, deals.Count(d => d.Record.Date == today), deals.Count(d => d.Record.Date == Shuts(year)), deals.Sum(d => d.Record.Fee));
    }

    /// <summary>The countdown's big line: "16 DAYS", "SHUTS TONIGHT", "WINDOW SHUT", "OPENS IN 12 DAYS".</summary>
    public static string Countdown(Board b) => b.Stage switch
    {
        Stage.Before => $"OPENS IN {b.DaysLeft} {(b.DaysLeft == 1 ? "DAY" : "DAYS")}",
        Stage.Open => $"{b.DaysLeft} {(b.DaysLeft == 1 ? "DAY" : "DAYS")} LEFT",
        Stage.Day => "SHUTS TONIGHT",
        _ => "WINDOW SHUT",
    };

    /// <summary>"their best player", "their No. 3 by ability".</summary>
    public static string Place(int rank) => rank == 1 ? "their best player" : $"their No. {rank} by ability";

    /// <summary>A club's short name ("Real Madrid", "Celtics").</summary>
    public static string Short(Team? t, string fallback) => t == null ? fallback : t.Name.Length > 0 ? t.Name : t.City;

    /// <summary>The fee as the card shows it ("$12.4M", "no fee").</summary>
    public static string Fee(long fee) => fee <= 0 ? "no fee" : Budgets.Money(fee);

    /// <summary>
    /// The card's one-line take, from where he stood at both clubs on the day: "Real Madrid pay $12.4M for Barcelona's best player;
    /// he goes in as Real Madrid's No. 3 by ability." Older records (no ranks kept) get the plain deal.
    /// </summary>
    public static string Take(Deal d)
    {
        var r = d.Record;
        string to = Short(d.To, r.To), from = Short(d.From, r.From);
        string pay = r.Fee > 0 ? $"pay {Budgets.Money(r.Fee)} for" : "sign, for no fee,";
        if (r.OldRank <= 0 || r.NewRank <= 0) return $"{to} {pay} {r.Player} from {from}.";
        return $"{to} {pay} {Possessive(from)} {Place(r.OldRank)[6..]}; he goes in as {Possessive(to)} {Place(r.NewRank)[6..]}.";   // review: name the buyer, not "their"
    }

    /// <summary>"Barcelona's", "Celtics'".</summary>
    public static string Possessive(string name) => name.EndsWith('s') ? name + "'" : name + "'s";
}
