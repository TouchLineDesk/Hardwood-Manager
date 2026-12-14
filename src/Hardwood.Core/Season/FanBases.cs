using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// H476 (Danny's answer A, Dec 9): a real club's fan base comes from its market and its history, not from its arena's size
/// plus a dice roll. Before, every club's support was 50 + (arena / the league's typical arena − 1) × 60 + N(0, 10), so on seed
/// 77 the Knicks and Lakers started at 44 and Portland at 74, and FC Barcelona 27 on seed 31; and every summer pulled it back
/// toward 50, so even a club that started right drifted to the middle.
/// <para>The 32 top-league franchises (the real 30 and Danny's two expansion clubs) take an anchor from the metro area they
/// play in (<see cref="Markets"/>; a shared market's second club is counted at the part of it that follows that club) and
/// their real titles (<see cref="RealWorldData.Seasons"/>). Real clubs abroad take theirs from <see cref="ClubSeed.Standing"/>,
/// their place in the real hierarchy (Real Madrid, Zalgiris and Panathinaikos +8; Lleida and Gargzdai below 0). Everyone else
/// (the made-up clubs of the pyramid and abroad) keeps the old rule and drifts toward 50, so their worlds don't move.</para>
/// <para>A club's anchor is also where its summer drift leads (<see cref="Budgets.Summer"/>), so winning and titles still move
/// support, but a small market that wins for a decade doesn't overtake New York for good. No save change: the anchor is worked
/// out from the club's name each time.</para>
/// </summary>
public static class FanBases
{
    /// <summary>
    /// The people a franchise draws its support from, in millions: its metro area (2023 US Census Bureau metropolitan
    /// statistical area estimates; Toronto the 2021 Canadian census metropolitan area). A shared metro is split: the Knicks
    /// and the Lakers keep the whole, the Nets and the Clippers (the later arrivals, with no title) a part.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, double> Markets = new Dictionary<string, double>
    {
        ["BOS"] = 4.9, ["NYK"] = 19.5, ["BKN"] = 8.0, ["PHI"] = 6.2, ["TOR"] = 6.2,
        ["CHI"] = 9.3, ["CLE"] = 2.2, ["DET"] = 4.3, ["IND"] = 2.1, ["MIL"] = 1.6,
        ["ATL"] = 6.3, ["CHA"] = 2.8, ["MIA"] = 6.2, ["ORL"] = 2.8, ["WAS"] = 6.3,
        ["DEN"] = 3.0, ["MIN"] = 3.7, ["OKC"] = 1.5, ["POR"] = 2.5, ["UTA"] = 1.3,
        ["GSW"] = 4.6, ["LAL"] = 12.8, ["LAC"] = 6.0, ["PHX"] = 5.1, ["SAC"] = 2.4,
        ["DAL"] = 8.1, ["HOU"] = 7.5, ["MEM"] = 1.3, ["NOP"] = 1.0, ["SAS"] = 2.7,
        ["SEA"] = 4.0, ["LVA"] = 2.3,
    };

    /// <summary>Support at an anchor of a typical market with no title.</summary>
    public const double Base = 48;
    /// <summary>Points per doubling of the market: 14 × ln(market / 2.5 million).</summary>
    public const double MarketWeight = 14;
    /// <summary>The market a franchise of <see cref="Base"/> plays in (millions).</summary>
    public const double TypicalMarket = 2.5;
    /// <summary>Points for titles: 6 × ln(1 + titles) (one title 4.2, five 10.8, seventeen 17.3).</summary>
    public const double TitleWeight = 6;
    /// <summary>A real club abroad: 50 + 4 per point of standing (+8 → 82, −4 → 34).</summary>
    public const double StandingWeight = 4;
    /// <summary>A real club's luck on day one: the old rule's N(0, 10) draw, scaled down (the draw is still taken, so every
    /// club after it in the stream draws the same numbers as before).</summary>
    public const double RealLuck = 0.3;
    /// <summary>Where an anchor may sit.</summary>
    public const double MinAnchor = 25, MaxAnchor = 92;

    private static readonly Lazy<Dictionary<string, int>> Titles = new(() =>
        RealWorldData.Seasons.Where(s => s.ChampionFranchise != null).GroupBy(s => s.ChampionFranchise!).ToDictionary(g => g.Key, g => g.Count()));

    private static readonly Lazy<Dictionary<string, string>> ExpansionByName = new(() =>
        RealWorldData.Expansion.ToDictionary(t => Key(t.City, t.Name), t => t.Abbr));

    private static string Key(string city, string name) => $"{city}|{name}".ToLowerInvariant();

    /// <summary>
    /// The franchise a top-league club is, or null. The 30 real franchises hold team ids 1–30 in their slot order
    /// (<see cref="RealWorldData.Apply"/>) whatever a name pack later calls them (review: keyed on the name, a renamed Knicks
    /// lost its anchor and a made-up club named "Los Angeles Lakers" took it); Danny's two expansion clubs are found by name.
    /// </summary>
    private static string? FranchiseOf(Team t) =>
        t.Id >= 1 && t.Id <= RealWorldData.Teams.Count ? RealWorldData.Teams[t.Id - 1].Abbr
        : ExpansionByName.Value.TryGetValue(Key(t.City, t.Name), out var abbr) ? abbr : null;

    /// <summary>The real titles a top-league franchise won before the game began (null for any other club).</summary>
    public static int? RealTitles(Team t) => FranchiseOf(t) is { } a ? Titles.Value.GetValueOrDefault(a) : null;

    /// <summary>The franchise's market in millions (null for any other club).</summary>
    public static double? MarketOf(Team t) => FranchiseOf(t) is { } a && Markets.TryGetValue(a, out var m) ? m : null;

    /// <summary>
    /// The support a real club settles toward: a top-league franchise from its market and real titles, a real club abroad from
    /// its standing. Null for a made-up club (it keeps the old rule: arena and luck on day one, a drift toward 50).
    /// </summary>
    public static double? Anchor(Team t)
    {
        if (MarketOf(t) is { } market)
            return Math.Clamp(Base + MarketWeight * Math.Log(market / TypicalMarket) + TitleWeight * Math.Log(1 + RealTitles(t)!.Value), MinAnchor, MaxAnchor);
        if (RealClubs.Of(t) is { } seed)
            return Math.Clamp(50 + StandingWeight * seed.Standing, MinAnchor, MaxAnchor);
        return null;
    }

    /// <summary>
    /// How much of a real club's support above or below 50 reaches its money (revenue, and the facilities a new world seeds
    /// from it). The old fan bases were luck that faded toward 50 each summer; an anchored one lasts, and at full weight the big
    /// markets' extra revenue and facilities cut the different champions in 25 seasons from 12–13 to 9–10 (audit seeds 77 and
    /// 2026); at half weight 12–11, with the wins' spread 12.4. Danny chose full weight (Dec 14, #1830 reversed: run 428), accepting
    /// fewer different champions (D89 B). The page shows the whole fan base; a made-up club's money reads it whole, as before.
    /// The match-day plan's ticket demand (<see cref="Business.Plan"/>, your club only) reads the whole fan base on purpose: a big
    /// following is what lets a club charge more (review answer).
    /// </summary>
    public const double MoneyShare = 1.0;

    /// <summary>The fan base a club's money reads: a real club's at <see cref="MoneyShare"/> of its distance from 50.</summary>
    public static double MoneyFans(Team t) => Anchor(t) is null ? t.Money.FanBase : 50 + MoneyShare * (t.Money.FanBase - 50);

    /// <summary>Where a club's support drifts each summer: its anchor, or 50 for a made-up club (as before).</summary>
    public static double DriftTarget(Team t) => Anchor(t) ?? 50;

    /// <summary>A club's fan base on day one. <paramref name="luck"/> is the N(0, 10) draw the old rule took for every club.</summary>
    public static double FirstDay(Team t, double typicalArena, double luck) =>
        Anchor(t) is { } a
            ? Math.Clamp(a + RealLuck * luck, 15, 95)
            : Math.Clamp(50 + (t.ArenaCapacity / typicalArena - 1) * 60 + luck, 15, 95);
}
