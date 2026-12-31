using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Run 519: one of the summer's ten best free agents as the market opened (saved with the career, so the board still knows who
/// they were and where they came from after a reload mid-summer; the summer's report isn't saved).
/// </summary>
/// <param name="PlayerId">The player.</param>
/// <param name="LastClubId">The club he left (0 when none is known).</param>
/// <param name="LastClub">That club's name as the market opened ("" when none is known).</param>
public sealed record FreeAgencyClassEntry(int PlayerId, int LastClubId, string LastClub);

/// <summary>Run 519: the class of one summer (the year the new season starts).</summary>
public sealed record FreeAgencyClass(int Year, DateOnly Opened, List<FreeAgencyClassEntry> Entries);

/// <summary>
/// Run 519 (broadcast package item 5, `danny-broadcast-graphics-dec22`; Danny's canvas board "Free agency tracker",
/// https://claude.ai/artifact/EzNwPrfUmBRxh6VdBcueZv): the summer's top ten free agents as the market opened, each with where he
/// stands now (still on the market, signed, re-signed, signed by you, retired), the deal he signed, the headline deal as the
/// AGREED card, and your wage room. Pure: reads the class and the players as they are now; nothing is invented for display
/// (the canvas's VISITING and RESTRICTED chips have no source here, since the game has no visits or restricted free agency).
/// </summary>
public static class FreeAgencyTracker
{
    /// <summary>How many the class holds.</summary>
    public const int ClassSize = 10;

    public enum Status { Market, Signed, ReSigned, Yours, Retired }

    /// <summary>A row of the board.</summary>
    public sealed record Row(int Rank, Player Player, int Age, string LastClub, Status Status, Team? Club, long Salary, int Years, bool LeftYou)
    {
        /// <summary>H804 (run 597): the club comes up from the league below, so it is named in full ("South Bay Lakers", not "Lakers").</summary>
        public bool ComingUp { get; init; }
        /// <summary>The deal is new this summer (a wage and years to show).</summary>
        public bool HasDeal => Salary > 0 && Years > 0;
        public string Chip => Status switch
        {
            Status.Market => "ON THE MARKET",
            Status.Signed => "SIGNED",
            Status.ReSigned => "RE-SIGNED",
            Status.Yours => LeftYou ? "RE-SIGNED · YOU" : "SIGNED · YOU",
            _ => "RETIRED",
        };
        /// <summary>The row's second line: where he went and for what, or where he came from.</summary>
        public string Line => Status switch
        {
            Status.Market => LastClub.Length > 0 ? $"Last with {LastClub}" : "No club",
            Status.Retired => "Retired this summer",
            _ => (ComingUp ? Club!.FullName : ShortName(Club)) + (HasDeal ? $" · {DealText(Salary, Years)}" : ""),
        };
    }

    /// <summary>The board.</summary>
    /// <param name="Agreed">The headline deal: yours if you signed one of the ten, else the biggest wage among the ten's new deals.</param>
    public sealed record Board(int Year, IReadOnlyList<Row> Rows, Row? Agreed, int Signed, int OnMarket, bool Closed);

    /// <summary>"$31.4M × 4 yrs".</summary>
    public static string DealText(long salary, int years) => $"{Budgets.Money(salary)} × {years} {(years == 1 ? "yr" : "yrs")}";

    /// <summary>The class: the pool's best <see cref="ClassSize"/> by ability now (then potential, then id), each with the club
    /// he left (<paramref name="lastClub"/>; null when none is known).</summary>
    public static FreeAgencyClass Snap(int year, DateOnly opened, IEnumerable<Player> pool, Func<Player, Team?> lastClub) =>
        new(year, opened, pool.OrderByDescending(p => p.CurrentAbility).ThenByDescending(p => p.PotentialAbility).ThenBy(p => p.Id)
            .Take(ClassSize).Select(p => lastClub(p) is { } t ? new FreeAgencyClassEntry(p.Id, t.Id, t.FullName) : new FreeAgencyClassEntry(p.Id, 0, "")).ToList());

    /// <summary>
    /// Reads the class as it stands. <paramref name="find"/> finds a player anywhere; <paramref name="clubOf"/> a player's club
    /// now (null on the market); <paramref name="retired"/> says he has retired; <paramref name="me"/> is your club.
    /// </summary>
    public static Board Read(FreeAgencyClass c, DateOnly today, Func<int, Player?> find, Func<Player, Team?> clubOf, Func<Player, bool> retired, Team? me, bool closed, Func<Team, bool>? comingUp = null)
    {
        var rows = new List<Row>();
        foreach (var e in c.Entries)
        {
            if (find(e.PlayerId) is not { } p) continue;
            int age = p.Age(today);
            bool leftYou = me != null && e.LastClubId == me.Id;
            if (retired(p)) { rows.Add(new Row(rows.Count + 1, p, age, e.LastClub, Status.Retired, null, 0, 0, leftYou)); continue; }
            var club = clubOf(p);
            if (club == null) { rows.Add(new Row(rows.Count + 1, p, age, e.LastClub, Status.Market, null, 0, 0, leftYou)); continue; }
            // A deal is shown only when it started this summer (a new contract for the coming season).
            bool fresh = p.Contract is { } kc && kc.StartSeason == SeasonOf(c) && kc.Years > 0;
            var status = me != null && club.Id == me.Id ? Status.Yours : club.Id == e.LastClubId ? Status.ReSigned : Status.Signed;
            rows.Add(new Row(rows.Count + 1, p, age, e.LastClub, status, club, fresh ? p.Contract!.Salary : 0, fresh ? p.Contract!.Years : 0, leftYou) { ComingUp = comingUp?.Invoke(club) == true });
        }
        var dealt = rows.Where(r => r.Status is Status.Signed or Status.ReSigned or Status.Yours && r.HasDeal).ToList();
        var agreed = dealt.Where(r => r.Status == Status.Yours).OrderByDescending(r => r.Salary).FirstOrDefault()
                     ?? dealt.OrderByDescending(r => r.Salary).ThenBy(r => r.Rank).FirstOrDefault();
        return new Board(c.Year, rows, agreed, rows.Count(r => r.Status is Status.Signed or Status.ReSigned or Status.Yours), rows.Count(r => r.Status == Status.Market), closed);
    }

    /// <summary>The season a deal signed this summer starts (the season a new contract's <see cref="Contract.StartSeason"/> names).</summary>
    public static int SeasonOf(FreeAgencyClass c) => c.Year;

    /// <summary>A club's short name for a row ("Timberwolves"; a national side or a one-word club keeps its city).</summary>
    public static string ShortName(Team? t) => t == null ? "" : t.Name.Length > 0 ? t.Name : t.City;

    /// <summary>The man came back to the club he left (a re-signing, by you or by them).</summary>
    public static bool CameBack(Row r) => r.Status == Status.ReSigned || (r.Status == Status.Yours && r.LeftYou);

    /// <summary>The AGREED card's sentence: who, where from, the deal.</summary>
    public static string AgreedLine(Row r) =>
        (r.LastClub.Length == 0 ? "" : CameBack(r) ? $"Stays with {r.LastClub}. " : $"Leaves {r.LastClub}. ")
        + $"{DealText(r.Salary, r.Years)}" + (r.Rank == 1 ? ", the best free agent of the summer." : $", No. {r.Rank} on the board.");
}
