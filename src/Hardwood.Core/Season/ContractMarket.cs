using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Salary expectations and roster valuation shared by the generator, re-signing, free agency and (later) trades.</summary>
public static class ContractMarket
{
    /// <summary>Market salary from ability and age. CA 70 → ~$1.2M, CA 120 → ~$9M, CA 160 → ~$30M, capped at ~$45M. A full roster of average players sits at ~75% of the hard cap.</summary>
    public static long MarketSalary(int ca, int age, Finance finance)
    {
        double m = Math.Pow(Math.Max(0, ca - 55) / 100.0, 2.4) * 36.0 + 1.1;
        // Rookie-scale discount. Run 128 (D80 A): college graduates now turn pro at 22, so their first deals are rookie-scale
        // too, as in the NBA. Keying the discount to the graduation age instead moved every 22-year-old's deal in the
        // established world and changed both pinned bench seasons' champions; this keeps the pro world as it was.
        if (age < 23) m *= 0.55;
        if (age >= 33) m *= 0.75;     // short-term veteran deals
        long salary = (long)Math.Round(Math.Min(m, 45.0) * 1_000_000 / 10_000) * 10_000;
        return Math.Max(salary, finance.MinSalary);
    }

    /// <summary>
    /// H237 (run 236): the most a player can ask, as the NBA's maximum: <see cref="MaxShareYoung"/> of the cap through his
    /// sixth season, <see cref="MaxShareMid"/> in his seventh to ninth, <see cref="MaxShareVeteran"/> from his tenth. The
    /// demand's mark-ups (too good for the team, ambition, unhappy) had lifted a 23-year-old's first deal after his rookie
    /// contract to $52.5M × 3. Seasons in the game are counted from his draft year, else his rookie season, else from age 19.
    /// </summary>
    public static long MaxSalary(Player p, DateOnly on, Finance fin)
    {
        int seasons = ServiceSeasons(p, on);
        double share = seasons <= 6 ? MaxShareYoung : seasons <= 9 ? MaxShareMid : MaxShareVeteran;
        return (long)Math.Round(fin.SalaryCap * share / 10_000) * 10_000;
    }

    /// <summary>H237: completed seasons as a pro by <paramref name="on"/> (the summer after his fourth season counts 4).</summary>
    public static int ServiceSeasons(Player p, DateOnly on)
    {
        int start = p.Draft?.Year ?? p.RookieSeason ?? on.Year - Math.Max(0, p.Age(on) - 19);
        int lastEnded = on.Month >= 7 ? on.Year : on.Year - 1;   // the calendar year the last finished season ended in
        return Math.Max(0, lastEnded - start);
    }

    public const double MaxShareYoung = 0.25, MaxShareMid = 0.30, MaxShareVeteran = 0.35;

    /// <summary>
    /// H61 (run 110, the contracts-economy pass): the least a player takes to play in a league, from what he could earn in
    /// the best league that would have him. Wages below the top league are its market times the league's scale, so a
    /// star's ask fell with the league (Jarrett Allen, CA 145, for $1.05M in tier 4; Giannis renewing in the G League for
    /// $2.35M). Each of <paramref name="options"/> is a league open to him (the top league, and the leagues where he counts
    /// as a local) by its level (mean CA) and wage scale; he qualifies for one when he is <see cref="StarMargin"/> CA above
    /// its level, as its own stars are. He asks <see cref="OptionShare"/> of what the best of those pays him, so he never
    /// prices himself out of the league that sets his floor, only out of leagues that pay well below it.
    /// </summary>
    public static long AskingFloor(Player p, DateOnly on, IEnumerable<(double Level, double Scale)> options)
    {
        double best = 0;
        foreach (var (level, scale) in options)
            if (level > 0 && p.CurrentAbility >= level + StarMargin && scale > best) best = scale;
        if (best <= 0) return 0;
        long top = MarketSalary(p.CurrentAbility, p.Age(on), Finance.HardCapDefault);
        return (long)Math.Round(top * best * OptionShare / 10_000) * 10_000;
    }

    /// <summary>
    /// H61 (run 226, #932 "prices follow ability everywhere"): while the top league's free agency is open, a player clearly
    /// good enough for it (<see cref="TopLeagueMargin"/> CA above its level) waits for its offers: he asks any other club
    /// <see cref="OptionShare"/> of his top-league market. The star rule above left a gap: a CA-140 player was neither a
    /// top-league star (105 + 40) nor anything below, so his floor was 0 and Joel Embiid signed in Lithuania for $1.86M.
    /// 0 when he isn't that good (or <paramref name="topLevel"/> is unknown).
    /// </summary>
    /// Run 265 (H61, hunt 41): the floor no longer starts at a cliff. Every star still signing for pennies sat just under it:
    /// CJ McCollum (CA 119, top level 109.4) at Lietkabelis for $0.71M, Anthony Davis (123 / 113) for $1.44M, Duncan
    /// Robinson (124 / 115) for $0.88M, Aaron Gordon (123 / 116) at tier-4 Worcester for $0.37M: each above the top league's
    /// average player, so a club there would take him. The share now rises in a straight line from nothing at
    /// <see cref="TopLeagueRampFrom"/> (5 under the top league's level: its bench players) to <see cref="OptionShare"/> at
    /// <see cref="TopLeagueMargin"/>, with no step anywhere; further below he is a fringe player and signs abroad at the usual
    /// price. (A first try started the ramp at the level itself: Jrue Holiday (113 at 113.4) still signed at tier 5 for $0.12M
    /// and Luguentz Dort (115 at 115.4) in Lithuania for $0.82M.)
    /// Run 271 (review): <paramref name="rampTo"/> is where the ramp tops out; a relegation summer keeps run 265's
    /// (<see cref="TopLeagueMargin"/>), since its floor is divided by the clause's keep and isn't the H282 case.
    public static long TopLeagueFloor(Player p, DateOnly on, double topLevel, double rampTo = TopLeagueRampTo)
    {
        double share = TopLeagueShare(p.CurrentAbility, topLevel, rampTo);
        if (share <= 0) return 0;
        long top = MarketSalary(p.CurrentAbility, p.Age(on), Finance.HardCapDefault);
        return (long)Math.Round(top * share / 10_000) * 10_000;
    }

    /// <summary>Run 265: the share of his top-league market a free agent of this ability asks of any other club while the top
    /// league's market is open: 0 up to <see cref="TopLeagueRampFrom"/> from its level, rising in a straight line to
    /// <see cref="OptionShare"/> at its level (run 271: <see cref="TopLeagueRampTo"/>).</summary>
    public static double TopLeagueShare(int ca, double topLevel, double rampTo = TopLeagueRampTo)
    {
        if (topLevel <= 0) return 0;
        double t = Math.Clamp((ca - topLevel - TopLeagueRampFrom) / (rampTo - TopLeagueRampFrom), 0, 1);
        return OptionShare * t;
    }

    /// <summary>Run 271 (H282): where the ramp reaches <see cref="OptionShare"/>: the top league's average player. Run 265 ran it
    /// to <see cref="TopLeagueMargin"/> above, so the NBA's average player asked a G League club about a quarter of his market
    /// (Ja Morant, CA 116, for $4.16M × 3 at the Houston Mustangs while NBA clubs were still signing).</summary>
    public const double TopLeagueRampTo = 0;

    /// <summary>
    /// Run 271 (H282, #932 "stars refuse leagues far below their level, unless no better offer comes"): a free agent at or
    /// above the top league's average player won't talk to a club outside it while its free agency is open: he is one of
    /// its rotation players and waits for its offers. Once it closes and nobody there signed him, he talks as usual.
    /// </summary>
    public static bool WaitsForTopOffers(int ca, double topLevel) => topLevel > 0 && ca >= topLevel + TopLeagueRampTo;

    /// <summary>Run 265: how far from the top league's mean ability (CA) a free agent starts to wait for its offers: a bench
    /// player there, 5 under its average.</summary>
    public const double TopLeagueRampFrom = -5;

    /// <summary>H61 (run 247): from this age an American prefers the USA pyramid to a club abroad.</summary>
    public const int HomeAge = 30;
    /// <summary>H61 (run 247): how much more than the best US tier would pay him an ageing American asks to go abroad.</summary>
    public const double HomePremium = 1.25;
    /// <summary>H61 (run 247): the share of ageing Americans who go abroad for the usual price anyway, each summer.</summary>
    public const double AbroadAnyway = 0.3;

    /// <summary>
    /// H61 (run 247): an American aged <see cref="HomeAge"/>+ who would rather stay in the USA pyramid than go abroad this
    /// summer: all but <see cref="AbroadAnyway"/> of them, by a stable draw on the player and the summer (FNV-1a; no random
    /// number is read, so nothing else in the world moves because it was asked).
    /// </summary>
    public static bool PrefersHome(Player p, DateOnly on)
    {
        if (p.Nationality != "USA" || p.Age(on) < HomeAge) return false;
        int summer = on.Month >= 5 ? on.Year : on.Year - 1;
        uint h = 2166136261;
        // The summer year: May 8 (the end of the season) to the next spring. A deal agreed before May counts with the
        // summer it follows.
        static uint Mix(uint h, int v) { for (int i = 0; i < 4; i++) { h ^= (byte)(v >> (8 * i)); h *= 16777619; } return h; }
        h = Mix(Mix(Mix(h, p.Id), summer), 0x4F4D45);
        h ^= h >> 15; h *= 0x2C1B3C6D; h ^= h >> 12;
        return (h % 1000) / 1000.0 >= AbroadAnyway;
    }

    /// <summary>
    /// Run 338 (danny-nba-top-league-dec5): the line above which a player in his prime belongs in the top league. Danny: "no
    /// player aged 30 or under with CA 125+ starts a season unsigned, or in a lower tier or abroad, unless his own club was
    /// relegated". About the NBA's top 30% on day one of a real career.
    /// </summary>
    public const int PrimeLine = 125;
    /// <summary>Run 338: the oldest a player is "in his prime" for <see cref="PrimeLine"/>.</summary>
    public const int PrimeAge = 30;
    /// <summary>Run 338: a free agent the top league must sign before the summer ends (<see cref="PrimeLine"/>, <see cref="PrimeAge"/>).</summary>
    public static bool IsPrime(Player p, DateOnly on) => p.CurrentAbility >= PrimeLine && p.Age(on) <= PrimeAge;

    /// <summary>H1025 (run 590): from this ability a man past <see cref="PrimeAge"/> is still a star, one who would start for
    /// nearly every top-league club. Just above <see cref="Offseason.SettleMinimumCap"/>, up to which a real veteran takes a small deal to stay.</summary>
    public const int StarVeteranLine = Offseason.SettleMinimumCap + 1;
    /// <summary>
    /// H1025 (run 590): a star past his prime whom the top league signs before the summer ends as well, for one season, until
    /// <see cref="Offseason.SettleOldestAge"/>. Before, Luka Dončić (172 at 31) signed for Joventut for $5.0M and Giannis (156 at
    /// 32) for Valencia: too old for <see cref="IsPrime"/>, and too good to be offered the minimum.
    /// </summary>
    public static bool IsStarVeteran(Player p, DateOnly on) =>
        p.CurrentAbility >= StarVeteranLine && p.Age(on) is > PrimeAge and <= Offseason.SettleOldestAge;

    /// <summary>How far above the top league's mean ability (CA) a free agent is one its clubs would sign (about its top 40%).</summary>
    public const double TopLeagueMargin = 10;

    /// <summary>From this age a free agent of top-league ability whom no top-league club signed retires rather than play on
    /// for a small league's wage (#932 "some fading stars retire"). Clubs abroad don't sign free agents over 33.</summary>
    public const int FadingStarAge = 34;

    /// <summary>How far above a league's level (CA) a player is among its very best (the best in Spain, Japan or the G League are
    /// 40-45 above their league's mean), so a club there would pay its top wage for him.</summary>
    public const double StarMargin = 40;
    /// <summary>The share of his best option's wage a player asks of any other league.</summary>
    public const double OptionShare = 0.75;

    /// <summary>
    /// K1 (run 111, Danny's Nov 17 decision): a relegation release clause is a contract term the very best players ask for in
    /// the top league (about its top 15%: CA <see cref="ReleaseClauseCa"/>+), and a few ambitious near-stars too. The clause
    /// lets him leave on a free if his club goes down.
    /// </summary>
    public static bool AsksForReleaseClause(Player p) =>
        p.CurrentAbility >= ReleaseClauseCa || (p.Hidden.Ambition >= 17 && p.CurrentAbility >= ReleaseClauseCa - 10);

    /// <summary>
    /// K1 (run 111): deals already running when the clause arrives (a new real-world career, or a save from before format 13):
    /// the top <see cref="ReleaseClauseTopDeals"/> deals in the top league by salary carry it, and so does anyone who would
    /// ask for it today. Nobody else.
    /// </summary>
    public static int GrantReleaseClauses(League top)
    {
        var signed = top.Teams.SelectMany(t => t.Roster).Where(p => p.Contract != null).ToList();
        var topDeals = signed.OrderByDescending(p => p.Contract!.Salary).ThenBy(p => p.Id).Take(ReleaseClauseTopDeals).ToHashSet();
        int n = 0;
        foreach (var p in signed)
            if (topDeals.Contains(p) || AsksForReleaseClause(p)) { p.Contract!.RelegationRelease = true; n++; }
        return n;
    }

    /// <summary>How many of the top league's biggest running deals carry a release clause at the start (K1 design, part 2).</summary>
    public const int ReleaseClauseTopDeals = 60;

    /// <summary>
    /// U4 (run 483, H320, seen 14×): the ability from which a free agent is a top-league player who won't drop below the G
    /// League: tiers 3–5 can't sign him (he settles in the top league, takes the G League's or a club abroad's offer, or
    /// retires). About an NBA starter. Before, a tier-5 club's best player in season two was Damian Lillard, Jrue Holiday or
    /// Caris LeVert, at that tier's wage.
    /// </summary>
    public const int TopCalibreLine = 120;

    /// <summary>U4 (run 483, H320): a player of the top league's calibre (<see cref="TopCalibreLine"/>).</summary>
    public static bool TopCalibre(Player p) => p.CurrentAbility >= TopCalibreLine;

    /// <summary>The ability from which every top-league player asks for a relegation release clause.</summary>
    public const int ReleaseClauseCa = 148;

    /// <summary>How a front office values a player: today's ability plus upside, discounted for age.</summary>
    public static double Value(Player p, DateOnly on)
    {
        int age = p.Age(on);
        double upside = Math.Max(0, p.PotentialAbility - p.CurrentAbility);
        double ageFactor = age switch
        {
            <= 24 => 1.04,
            <= 29 => 1.00,
            <= 32 => 0.96,
            <= 34 => 0.88,
            _ => 0.78,
        };
        return (p.CurrentAbility + upside * (age <= 22 ? 0.35 : age <= 25 ? 0.2 : 0.05)) * ageFactor;
    }

    /// <summary>A club's payroll: its roster's wages, plus its part of the wages of players it has out on loan (run 488).</summary>
    public static long Payroll(Team t) => t.Roster.Sum(p => p.Contract?.Salary ?? 0) + t.LoanedOutWages;

    /// <summary>
    /// H288 (run 272): a free agent who'd take a minimum deal: his market asks at most twice the minimum, the same line
    /// <c>Offseason.SigningOption</c> uses for its minimum route.
    /// </summary>
    public static bool TakesMinimum(Player p, DateOnly on, Finance fin)
        => MarketSalary(p.CurrentAbility, p.Age(on), fin) <= fin.MinSalary * 2;

    /// <summary>
    /// H288 (run 272): the order in which a club short of the roster minimum fills it with minimum deals. Players who'd take
    /// the minimum come first, best first; then, only if they run out, the rest from the cheapest ask up, so a star is the
    /// last name on the list, never the first. Before, the fills took the best free agents by ability, and Cooper Flagg
    /// (CA 170) signed for a promoted club at $1.2M × 3.
    /// </summary>
    public static List<Player> MinimumFillOrder(IEnumerable<Player> pool, DateOnly on, Finance fin)
        => pool.Select(p => (p, ask: MarketSalary(p.CurrentAbility, p.Age(on), fin)))
            .OrderBy(x => x.ask <= fin.MinSalary * 2 ? 0 : 1)
            .ThenBy(x => x.ask <= fin.MinSalary * 2 ? -Value(x.p, on) : x.ask)
            .ThenBy(x => x.p.Id)
            .Select(x => x.p).ToList();

    public static int ContractLength(Player p, DateOnly on, Rng rng)
    {
        int age = p.Age(on);
        if (age <= 24) return rng.Next(3, 5);
        if (age <= 29) return rng.Next(2, 5);
        if (age <= 32) return rng.Next(1, 4);
        return rng.Next(1, 3);
    }
}
