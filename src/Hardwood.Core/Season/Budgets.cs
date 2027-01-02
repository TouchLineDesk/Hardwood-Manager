using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Club money (decision #88): revenue from the league's market, the arena, the fan base and recent success;
/// the owner turns it into a wage budget (ambitious owners spend more of it) and a transfer budget.
/// Calibrated so an average NABL club earns about $245M and may pay about $160M in wages (the old payrolls
/// averaged $150M), and clubs abroad earn in proportion to their league's wages.
/// </summary>
public static class Budgets
{
    /// <summary>An average NABL club's revenue.</summary>
    public const long NablRevenue = 245_000_000;
    /// <summary>Overseas clubs' revenue relative to their league's wage scale (their payrolls sit at ~0.85 of the NABL's once scaled).</summary>
    public const double OverseasFactor = 0.85;

    /// <summary>Share of revenue the owner lets the club spend on wages: 50% (careful) to 80% (win-now).</summary>
    /// <remarks>Kept narrow so the richest, keenest club tops out near the old apron (~$220M): without it a rich winner
    /// kept every star and won 5-6 titles a decade (balance audit, Nov 9).</remarks>
    public static double WageShare(Jobs.Owner o) => Math.Clamp(0.65 + (o.Ambition - 11) * 0.012, 0.55, 0.74);

    /// <summary>
    /// L5 (run 485, USA depth plan; Danny: "lower-division money: tight, a real struggle"). A US lower-division club (tiers 3-5,
    /// <see cref="ClubFinance.Tight"/>) earns this share of what its league's market would give it: before, these clubs spent
    /// 42% of their income on wages and staff and banked the rest (seeds 31/77, 10 seasons: median bank 0.86 seasons of revenue,
    /// 1% in debt). Its owner lets nearly all of it go on wages (<see cref="TightWageShare"/>), so a season's books turn on
    /// results, the gate and sales, and promotion (the G League isn't tight) is a big money jump.
    /// </summary>
    public const double TightRevenue = 0.62;
    /// <summary>L5 (run 485): a lower-division owner's share of revenue for wages: 78% (careful) to 88% (win-now). It leaves about
    /// what staff (about a tenth of a tight club's revenue) and running costs need, so a club that spends its whole budget about
    /// breaks even, and the gate, results and sales decide the rest (review: 86-95% left a full spend losing money every season).</summary>
    public static double TightWageShare(Jobs.Owner o) => Math.Clamp(0.83 + (o.Ambition - 11) * 0.01, 0.78, 0.88);
    /// <summary>The owner's wage share for this club: <see cref="TightWageShare"/> in a US lower division, else <see cref="WageShare(Jobs.Owner)"/>.</summary>
    public static double WageShare(Team t) => t.Money.Tight ? TightWageShare(t.Owner) : WageShare(t.Owner);

    /// <summary>
    /// What staff are paid in a league, relative to NABL staff (critic review #3: a tier-5 club paid NABL-style staff
    /// wages out of a $0.8M revenue and lost money every season, even going 32-2).
    /// </summary>
    public static double StaffScale(double salaryScale) => salaryScale >= 0.999 ? 1 : Math.Min(1, salaryScale * 1.5);

    /// <summary>Put a club's staff on its league's pay scale.</summary>
    public static void ScaleStaff(Team t, double salaryScale)
    {
        foreach (var st in t.Staff)
            st.Salary = Math.Max(1_000, (long)Math.Round(Generation.StaffGenerator.SalaryFor(st) * StaffScale(salaryScale) / 1000) * 1000);
    }

    /// <summary>K1 (run 111): a league's media money per club, the part of its revenue a parachute is a share of (about 40%, as
    /// the NBA's national TV money is of a club's revenue).</summary>
    public static long MediaMoney(double salaryScale) => Round(LeagueRevenue(salaryScale) * MediaShare);
    public const double MediaShare = 0.4;
    /// <summary>K1 (run 111): the EPL's parachute schedule, as shares of the media money of the league the club left.</summary>
    public static readonly double[] ParachuteShares = { 0.55, 0.45, 0.20 };
    /// <summary>A club that spent only one season up gets the first two years (as in the EPL).</summary>
    public const int ShortParachuteYears = 2;

    /// <summary>Base revenue of a league's average club: the NABL, or an overseas league by its wage scale.</summary>
    public static long LeagueRevenue(double salaryScale) => salaryScale >= 0.999 ? NablRevenue : (long)(NablRevenue * salaryScale * OverseasFactor);

    /// <summary>H151 (run 266): the share of its budget a league's typical club spends on wages, which a league's market is set to.</summary>
    public const double TargetWageUse = 0.80;

    /// <summary>
    /// H151 (run 266, seen 9×): a league's market, from what its players actually cost. A league's revenue came from its wage
    /// scale alone, while its players' wages follow their ability, so a league weaker than its scale assumed paid half its budget
    /// (seed 31, day one: tiers 4 and 5 spent a median 46–47% of budget, 42 of 64 clubs under half; Poland, the Benelux and the
    /// Baltics 46–48%; Spain 90%). Each league's market is now scaled down, never up, so its middle club spends about
    /// <see cref="TargetWageUse"/> of its budget, from that club's payroll against its owner's share of the scale's revenue (not
    /// against last season's budget, so it can't ratchet). The NBA (scale 1) is unchanged; a league of fewer than 4 clubs too.
    /// </summary>
    public static double MarketFactor(IReadOnlyList<Team> clubs, double salaryScale)
    {
        if (salaryScale >= 0.999 || clubs.Count < 4) return 1;
        double lr = LeagueRevenue(salaryScale);
        var use = clubs.Select(t => ContractMarket.Payroll(t) / (lr * WageShare(t.Owner))).OrderBy(x => x).ToList();
        double median = use.Count % 2 == 1 ? use[use.Count / 2] : (use[use.Count / 2 - 1] + use[use.Count / 2]) / 2;
        return Math.Clamp(median / TargetWageUse, MinMarketFactor, 1.0);
    }
    /// <summary>The lowest a league's market goes against its wage scale's (H151).</summary>
    public const double MinMarketFactor = 0.4;

    /// <summary>
    /// H151 (run 266): the end of the summer re-reads a league's market from the squads it signed. <see cref="MarketFactor"/>
    /// sets next season's money at the summer's start, from the squads that ended the season, but the summer's moves cheapen the
    /// US lower tiers (their best players go up, cheaper ones come in): seed 31's tier 4 went from a median 75% of budget in May
    /// to 51% on opening night. When a league's middle club spends under <see cref="TargetWageUse"/> of its budget, each club's
    /// revenue and wage budget come down by that ratio (never below its payroll, and never more than half in one summer), so the
    /// money a club is said to have matches what its league's players cost. Clubs in <paramref name="skip"/> (yours) keep the
    /// budget their owner gave at the summer's start: you may have planned to spend it. No random numbers.
    /// </summary>
    public static void SettleMarket(IReadOnlyList<Team> clubs, double salaryScale, ISet<int> skip)
    {
        if (salaryScale >= 0.999 || clubs.Count < 4) return;
        var ready = clubs.Where(t => t.Money.Ready && t.Money.WageBudget > 0).ToList();
        if (ready.Count < 4) return;
        var use = ready.Select(t => ContractMarket.Payroll(t) / (double)t.Money.WageBudget).OrderBy(x => x).ToList();
        double median = use.Count % 2 == 1 ? use[use.Count / 2] : (use[use.Count / 2 - 1] + use[use.Count / 2]) / 2;
        if (median >= TargetWageUse) return;
        double k = Math.Max(median / TargetWageUse, 0.5);
        foreach (var t in ready)
        {
            if (skip.Contains(t.Id)) continue;
            var m = t.Money;
            // Never below the payroll (+4%), and never raised: a club already over its budget keeps the one it had.
            long floor = Math.Min(m.WageBudget, (long)Math.Ceiling(ContractMarket.Payroll(t) * 1.04 / 100_000.0) * 100_000);
            m.WageBudget = Math.Max(Round(m.WageBudget * k), floor);
            // The revenue still pays that budget at the owner's share (review): a club held at its payroll keeps the income
            // to pay it, rather than a cut that would put it in debt at the next books.
            m.Revenue = Math.Min(m.Revenue, Math.Max(Round(m.Revenue * k), Round(m.WageBudget / WageShare(t))));
        }
    }

    /// <summary>A season's revenue: league market × (fan base, arena size against the league's typical arena, last season's record).</summary>
    public static long Revenue(Team t, long leagueRevenue, double typicalArena, double lastWinPct, bool? tight = null)
    {
        double fan = Math.Clamp(FanBases.MoneyFans(t), 0, 100) / 100.0;   // H476 (run 425): a real club's at half its distance from 50
        double arena = Math.Clamp(t.ArenaCapacity / Math.Max(1, typicalArena), 0.5, 1.5);
        // Item M (#281): premium seating and a renovated arena earn more than the league's average arena.
        double premium = 0.02 * t.Money.Facilities.Arena.Edge;
        double f = 0.85 + 0.3 * fan + 0.08 * (arena - 1) + 0.12 * (lastWinPct - 0.5) + premium;
        return Round(leagueRevenue * Math.Clamp(f, 0.8, 1.2) * ((tight ?? t.Money.Tight) ? TightRevenue : 1));
    }

    /// <summary>
    /// First time a club is seen (a new career, a club that just appeared, or a save from before the money model):
    /// a fan base (a real club's from its market and history, H476; a made-up club's from its arena and a little luck), revenue, and a wage budget that at least covers the wages it already pays.
    /// </summary>
    public static void Initialize(IReadOnlyList<Team> clubs, double salaryScale, Rng rng)
    {
        if (clubs.Count == 0) return;
        double typical = clubs.Average(t => (double)t.ArenaCapacity);
        long lr = (long)(LeagueRevenue(salaryScale) * MarketFactor(clubs, salaryScale));
        foreach (var t in clubs)
        {
            var m = t.Money;
            if (m.Ready) continue;
            // H476 (run 425): a real club from its market and history, a made-up one from its arena; the luck draw is taken either way.
            m.FanBase = FanBases.FirstDay(t, typical, rng.NextGaussian(0, 10));
            m.Revenue = Revenue(t, lr, typical, 0.5);
            long payroll = ContractMarket.Payroll(t);
            m.WageBudget = Math.Max(Round(m.Revenue * WageShare(t)), Round(payroll * 1.04));
            m.TransferBudget = Round(m.Revenue * 0.04 * (0.5 + t.Owner.Ambition / 20.0));
            m.Balance = Round(m.Revenue * rng.NextDouble() * 0.2);
            m.Ready = true;
        }
        // Item M (#281): facilities, seeded per club without touching the random stream.
        foreach (var t in clubs) Franchise.Seed(t, typical);
        Franchise.SetEdges(clubs);
    }

    /// <summary>
    /// End of a season: the books close (revenue in, wages and staff out), the fan base moves with results (and drifts toward
    /// <see cref="FanBases.DriftTarget"/>: a real club's anchor, 50 for a made-up one), and
    /// the owner sets next season's budgets. Clubs deep in debt are made to cut back.
    /// </summary>
    /// <param name="endedSeason">The season that just finished: contracts running past it are already committed, and an
    /// owner who isn't in debt won't set a budget below them (critic review #3: a club whose revenue dipped was "over
    /// budget" all season on deals it signed within budget the year before). -1 leaves budgets purely to revenue.</param>
    /// <param name="pending">College seniors who committed to a club during the season, with their agreed wage: they sign
    /// on graduation day, after these budgets are set, so the floor makes room for them (run 19, #256).</param>
    public static void Summer(IReadOnlyList<Team> clubs, double salaryScale, Func<Team, double> winPct, Func<Team, bool> champion, int endedSeason = -1, bool fillRoster = false,
        Func<Team, (long wages, int count)>? pending = null)
    {
        if (clubs.Count == 0) return;
        double typical = clubs.Average(t => (double)t.ArenaCapacity);
        long lr = (long)(LeagueRevenue(salaryScale) * MarketFactor(clubs, salaryScale));
        foreach (var t in clubs)
        {
            var m = t.Money;
            double wp = winPct(t);
            long staff = t.Staff.Sum(s => s.Salary);
            long income = m.Income, wages = ContractMarket.Payroll(t) + staff;
            m.Balance += income - wages;
            // Item M (#281): running costs, projects, ageing, and the owner's investments (or your proposals).
            // L5 (run 485): a lower division's facilities cost what its tight economy can pay (running costs and projects at its share).
            Franchise.Summer(t, m.Tight ? (long)(lr * TightRevenue) : lr, typical, endedSeason + 1);
            m.Facilities.LastIncome = income; m.Facilities.LastWages = wages;
            // D81 (run 169): the season's match-day plan moves the fan base (0 at standard), then next season's prices come in.
            m.FanBase = Math.Clamp(m.FanBase + (wp - 0.5) * 10 + (champion(t) ? 3 : 0) + (FanBases.DriftTarget(t) - m.FanBase) * 0.06 + 0.6 * m.Facilities.Arena.Edge
                + Business.FanDelta(m.Business.Now)
                // Fan culture (run 455): a club whose first season up ended at .450 or better keeps some of the city's new following.
                + FanCulture.SummerLift(GameSession.FirstSeasonUp(t), wp), 5, 100);
            m.Business.Now = Business.Clamp(m.Business.Next);
            m.Business.BooksClosed = true;
            m.Business.ClearStart();
            m.Revenue = Revenue(t, lr, typical, wp);
            // K1 (run 111): an EPL-style parachute pays the next share of its schedule; an older save's (no base) halves as before.
            if (m.ParachuteYears > 0)
            {
                m.ParachuteYears--; m.ParachuteYear++;
                m.Parachute = m.ParachuteYears <= 0 ? 0
                    : m.ParachuteBase > 0 ? Round(m.ParachuteBase * ParachuteShares[Math.Min(m.ParachuteYear, ParachuteShares.Length) - 1])
                    : m.Parachute / 2;
            }
            if (m.ParachuteYears <= 0) { m.Parachute = 0; m.ParachuteBase = 0; m.ParachuteYear = 0; }
            m.ParachuteCarried = 0;
            m.SeasonsAtLevel++;
            double share = WageShare(t);
            if (m.Balance < -m.Revenue * 0.25) share -= 0.06;       // in debt: the owner cuts back
            // L5 part 2 (run 487): a careful lower-division owner cuts back as soon as the club owes anything.
            else if (m.Tight && m.Balance < 0 && Franchise.StyleOf(t.Owner) == Franchise.MoneyStyle.Careful) share -= 0.04;
            else if (m.Balance > m.Revenue * 0.5) share += 0.02;    // flush: a little more to spend
            m.WageBudget = Round(m.Income * share);
            if (endedSeason >= 0 && m.Balance >= 0)
                // Contract.Years counts the seasons left including the one just ended (it's decremented after the books close),
                // so a deal that runs into next season has more than one left.
                m.WageBudget = Math.Max(m.WageBudget, CommittedFloor(t, salaryScale, fillRoster, pending?.Invoke(t) ?? (0, 0), p => p.Contract is { Years: > 1 }));
            // Deep debt: a transfer embargo until the balance recovers (critic review, Nov 10).
            m.Embargo = m.Balance < -m.Revenue * 0.5;
            m.TransferBudget = m.Embargo ? 0 : Round(Math.Max(0, m.Revenue * 0.04 * (0.5 + t.Owner.Ambition / 20.0) + Math.Max(0, m.Balance) * 0.15));
            m.Ready = true;
        }
        Franchise.SetEdges(clubs);
    }

    /// <summary>
    /// The least a solvent owner sets next season's wage budget to (critic review #3, run 17, run 19): the contracts that run into
    /// next season (<paramref name="runsOn"/> picks them), the committed college seniors' agreed wages (<paramref name="owed"/>),
    /// and in the real NBA the minimum deals that make the roster up to its legal size, rounded up to $0.1M.
    /// Committed seniors are signings the owner already approved (the offer was checked against the budget), so they count as
    /// signed: without them a commitment signed on top of the floor and the club opened the season over budget (run 18: SAS and
    /// POR, 29 weeks each). In the real NBA, plus minimum deals to fill the roster to its legal size (run 17, #221): real payrolls
    /// sit at this floor, so a floor of only what's signed left a club over budget the moment it made up its numbers.
    /// (Fictional leagues open inside their budgets and keep the old floor: the balance audit moved when they got it too.)
    /// </summary>
    public static long CommittedFloor(Team t, double salaryScale, bool fillRoster, (long wages, int count) owed, Func<Player, bool> runsOn)
    {
        var signed = t.Roster.Where(runsOn).ToList();
        long committed = signed.Sum(p => p.Contract!.Salary) + owed.wages;
        int filled = signed.Count + owed.count;
        if (fillRoster) committed += Math.Max(0, MinRoster - filled) * (long)(MinWage * Math.Min(1, salaryScale));
        return (long)Math.Ceiling(committed / 100_000.0) * 100_000;
    }

    /// <summary>
    /// H355 (run 315): a real rookie-scale deal's extension starts as the rookie year ends, after <see cref="Summer"/> has set
    /// the budget from the rookie wage, so the Spurs' budget ($158.7M) sat $19.5M under the deals they had signed all summer
    /// (Wembanyama's $13.8M became $41.25M) until opening night's top-up. Once the extensions are in, a solvent owner raises the
    /// budget to cover the deals that run into next season (Years already ticked down), as the summer floor does. Never lowers it;
    /// returns how much it went up.
    /// </summary>
    public static long CoverExtensions(Team t, double salaryScale, bool fillRoster, (long wages, int count) owed) =>
        OwnerFunds(t, CommittedFloor(t, salaryScale, fillRoster, owed, p => p.Contract is { Years: > 0 }));

    /// <summary>The share of his wage a relegation clause leaves a player: the new league's scale over the old one's, never below half.</summary>
    public static double RelegationKeep(double newScale, double oldScale) => oldScale > newScale ? Math.Max(0.5, newScale / oldScale) : 1;

    /// <summary>A wage after the relegation clause's cut (<see cref="RelegationKeep"/>), to the thousand.</summary>
    public static long AfterRelegation(long wage, double keep) => (long)Math.Round(wage * keep / 1000) * 1000;

    /// <summary>
    /// A club that changed league (promotion or relegation): revenue and budgets for its new league straight away.
    /// Its balance and fan base carry over. Going down (critic review, Nov 10): every contract has a relegation
    /// clause that halves the wage (never below what the new league would pay him), and the club gets parachute
    /// money worth half the revenue it lost, then a quarter, so it can see out its old contracts; a parachute still being
    /// paid from an earlier drop carries over on top (#363). Going up, the parachute stops.
    /// </summary>
    public static void Rescale(Team t, double salaryScale, double typicalArena, double oldScale = 0)
    {
        var m = t.Money;
        long oldBudget = m.Ready ? m.WageBudget : 0;
        long oldRevenue = m.Ready ? m.Revenue : (oldScale > 0 ? Revenue(t, LeagueRevenue(oldScale), typicalArena, 0.5) : 0);
        m.Revenue = Revenue(t, LeagueRevenue(salaryScale), typicalArena, 0.5);
        if (oldScale > salaryScale)
        {
            double keep = RelegationKeep(salaryScale, oldScale);
            foreach (var p in t.Roster)
                if (p.Contract is { } c)
                    c.Salary = AfterRelegation(c.Salary, keep);
            // K1 (run 111, Danny's Nov 17 decision): EPL-style parachutes, shares of the media money of the league the club left
            // (55%, 45%, 20% over three seasons; a club that spent only one season up gets the first two). A second drop while a
            // parachute is still being paid (#363) keeps the old one, from a richer league, on its schedule (a club that fell
            // NBA → tier 2 → tier 3 in two summers otherwise had tier-3 money and half-cut NBA contracts).
            if (m.ParachuteYears > 0) m.ParachuteCarried = m.Parachute;
            else
            {
                m.ParachuteBase = MediaMoney(oldScale);
                m.ParachuteYear = 1;
                m.ParachuteYears = m.SeasonsAtLevel <= 1 ? ShortParachuteYears : ParachuteShares.Length;
                m.Parachute = Round(m.ParachuteBase * ParachuteShares[0]);
                m.ParachuteCarried = 0;
            }
        }
        else if (oldScale > 0 && oldScale < salaryScale) { m.Parachute = 0; m.ParachuteYears = 0; m.ParachuteCarried = 0; m.ParachuteBase = 0; m.ParachuteYear = 0; }
        if (oldScale > 0 && Math.Abs(oldScale - salaryScale) > 1e-9) m.SeasonsAtLevel = 0;
        if (oldScale > 0 && Math.Abs(oldScale - salaryScale) > 1e-9 && t.Staff.Count > 0) ScaleStaff(t, salaryScale);
        m.Business.ClearStart();
        m.WageBudget = Round(m.Income * WageShare(t));
        // Going down (#363, run 31): the contracts the club carries were signed within its old budget and already cut by
        // the relegation clauses, so an owner who isn't in debt funds them, as the summer budget does (critic review #3).
        // Without it a relegated club was "over budget" (and failing the board's wage goal) for deals it couldn't shed.
        if (oldScale > salaryScale && m.Balance >= 0)
            m.WageBudget = Math.Max(m.WageBudget, (long)Math.Ceiling(ContractMarket.Payroll(t) / 100_000.0) * 100_000);
        // Going up (H86, run 104): a promoted club never has less to spend than it had in the league below. Its old budget
        // could include a parachute that stops on promotion (and the payroll floor from a relegation), so the new league's
        // revenue alone gave the Kings $14.5M in the G League after $28.8M in the ABA, $6.5M under the contracts they
        // carried up. A solvent owner keeps the old budget and funds the contracts the club brings with it.
        if (oldScale > 0 && oldScale < salaryScale && m.Balance >= 0)
            m.WageBudget = Math.Max(m.WageBudget, Math.Max(oldBudget, (long)Math.Ceiling(ContractMarket.Payroll(t) / 100_000.0) * 100_000));
        m.TransferBudget = Round(m.Revenue * 0.04 * (0.5 + t.Owner.Ambition / 20.0) + Math.Max(0, m.Balance) * 0.15);
        m.Ready = true;
    }

    /// <summary>
    /// H129/K47 (run 229): next season's wage budget for a club going down, as Rescale will set it when the summer ends, worked
    /// out without touching the club: the new league's revenue, the parachute (a new one, or the one already being paid), the
    /// owner's wage share, and (a solvent owner) at least the cut contracts. The business plan's change is left out.
    /// </summary>
    public static long ProjectedWageBudget(Team t, double salaryScale, double typicalArena, double oldScale, long payrollAfter, bool tight = false, bool? solvent = null)
    {
        var m = t.Money;
        // L5 (run 485): the new league's money (tight in tiers 3-5) and its owner's share there.
        long revenue = Revenue(t, LeagueRevenue(salaryScale), typicalArena, 0.5, tight);
        // H414 (run 446): going up, the parachute stops (Rescale), and a solvent owner keeps the old budget and funds the deals carried up.
        bool up = oldScale > 0 && oldScale < salaryScale;
        long parachute = oldScale > salaryScale ? (m.ParachuteYears > 0 ? m.Parachute : Round(MediaMoney(oldScale) * ParachuteShares[0])) : up ? 0 : m.Parachute;
        long budget = Round((revenue + parachute) * (tight ? TightWageShare(t.Owner) : WageShare(t.Owner)));
        bool pays = solvent ?? m.Balance >= 0;   // run 614: a fee still to come can clear a debt
        if (oldScale > salaryScale && pays)
            budget = Math.Max(budget, (long)Math.Ceiling(payrollAfter / 100_000.0) * 100_000);
        if (up && pays)
            budget = Math.Max(budget, Math.Max(m.WageBudget, (long)Math.Ceiling(payrollAfter / 100_000.0) * 100_000));
        return budget;
    }

    /// <summary>The roster a club must carry (Finance.RosterMin) and the league minimum (Finance.MinSalary), for the budget floor.</summary>
    private const int MinRoster = 13;
    private static long MinWage => Finance.HardCapDefault.MinSalary;

    /// <summary>
    /// H56 (run 87): the owner funds wages the coach can't refuse: the contracts he inherits when he takes the job, and the
    /// minimum deals that make up a short roster. An owner who isn't in debt raises the wage budget to cover
    /// <paramref name="committed"/> (rounded up to $0.1M), as #374's floor does at the summer and on relegation; an owner in
    /// debt doesn't. Returns how much the budget went up (0 if it already covered them).
    /// Before, a solvent club's budget could sit below wages nobody could shed: the Knicks hired a coach on Oct 21 with
    /// $190.2M of contracts on a $181.0M budget (28 weeks "over"), and the Aces' sporting director filled the roster past a
    /// budget set at exactly the signed deals (30 weeks over by $0.6M), so the board judged the coach on a budget he couldn't meet.
    /// </summary>
    public static long OwnerFunds(Team t, long committed)
    {
        var m = t.Money;
        if (!m.Ready || m.Balance < 0 || committed <= m.WageBudget) return 0;
        long was = m.WageBudget;
        m.WageBudget = (long)Math.Ceiling(committed / 100_000.0) * 100_000;
        return m.WageBudget - was;
    }

    /// <summary>
    /// H354 (run 446, seen 23×): a top-league club's wage budget read its payroll to the $10K all season (Phoenix $187.54M of
    /// $187.60M; the Spurs $225.08M of $225.11M). A real NBA payroll is above the owner's share of revenue, so the budget is
    /// whatever the owner funded, and every renewal he covered set it to the deals exactly (<see cref="OwnerFunds"/>), leaving no
    /// room even for an injury signing. At the summer's end a solvent owner keeps room for one minimum deal past the payroll,
    /// once a season (so it can't ratchet through the summer's renewals). Returns how much the budget went up.
    /// </summary>
    public static long KeepInjuryRoom(Team t, long minWage)
    {
        var m = t.Money;
        if (!m.Ready || m.Balance < 0 || minWage <= 0) return 0;
        long payroll = ContractMarket.Payroll(t);
        if (m.WageBudget - payroll >= minWage) return 0;
        long was = m.WageBudget;
        m.WageBudget = Math.Max(m.WageBudget, (long)Math.Ceiling((payroll + minWage) / 100_000.0) * 100_000);
        return m.WageBudget - was;
    }

    /// <summary>Wages the club has room for under its budget right now.</summary>
    public static long Room(Team t) => t.Money.WageBudget - ContractMarket.Payroll(t);

    /// <summary>Money as the budget lines show it: "$58M", or "$4.2M" under ten million.</summary>
    // H98 (run 109): one decimal under $100M ("$12.6M", not "$13M"), so a budget, its wages and what's left add up;
    // a whole number drops its ".0" from $10M up ("$34M").
    // H115 (run 117): wages under $100K (tier 5) read in thousands, not "$0.0M".
    public static string Money(long v) => v < 0 ? "-" + Money(-v)   // H390 (run 386): "-$40K", not "$-40K"
        : v != 0 && v < 100_000 ? $"${v / 1e3:0}K" : v >= 100_000_000 ? $"${v / 1e6:F0}M" : v >= 10_000_000 ? $"${v / 1e6:0.#}M" : $"${v / 1e6:F1}M";

    /// <summary>H970 (run B2): one man's wage: "$1.47M", or "$20K" in the lowest tiers, where two decimals read "$0.02M".</summary>
    public static string Wage(long v) => v is > 0 and < 100_000 ? Money(v) : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"${v / 1e6:F2}M");

    /// <summary>The wage line. <paramref name="payroll"/> defaults to every contract on the roster; the summer passes the
    /// committed wages instead (H45, run 81: <see cref="GameSession.MyBudgetLine"/>).</summary>
    public static string Describe(Team t, long? payroll = null, string label = "wages", long? budget = null)
    {
        static string M(long v) => Money(v);
        long pay = payroll ?? ContractMarket.Payroll(t);
        long of = budget ?? t.Money.WageBudget;
        return $"{label} {M(pay)} of a {M(of)} budget" + (pay > of ? $" ({M(pay - of)} over)" : $" · {M(of - pay)} to spend")
            + (t.Money.Parachute > 0 ? $" · parachute {M(t.Money.Parachute)}" : "") + (t.Money.Embargo ? " · TRANSFER EMBARGO (debt)" : "");
    }

    private static long Round(double v) => (long)Math.Round(v / 100_000) * 100_000;
}
