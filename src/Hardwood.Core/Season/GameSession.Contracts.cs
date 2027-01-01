using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>
/// The money model for your club (decisions #87-90), the same in the NABL and abroad: your budget, the players whose
/// deals are up, and contract talks (offer and counter) for renewals and free agents.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Your league's wage level (1 for the NABL; an overseas league pays a fraction).</summary>
    public double MySalaryScale => InCollege ? CollegeStaffScale : HumanLeague?.Profile.SalaryScale ?? 1;
    /// <summary>College staff are paid on a modest scale (C2): the programs have no player wages at all.</summary>
    public const double CollegeStaffScale = 0.12;

    /// <summary>The day contracts are dated from: the summer's date in the offseason, otherwise today.</summary>
    private DateOnly ContractDate => Offseason?.Date ?? Today;
    /// <summary>The first season a contract signed now covers.</summary>
    private int ContractStart => Phase == SessionPhase.Offseason ? League.Season + 1 : League.Season;

    /// <summary>Players whose contracts are up and wait for your decision (summer only).</summary>
    public IReadOnlyList<Player> MyExpiring =>
        !Employed ? Array.Empty<Player>()
        : InNabl ? (Offseason is { Phase: OffseasonPhase.ReSigning } o && o.Expiring.TryGetValue(HumanTeam.Id, out var l) ? l : Array.Empty<Player>())
        : World.AwaitingDecision.TryGetValue(HumanTeam.Id, out var w) ? w : Array.Empty<Player>();

    /// <summary>The fewest players your league lets you carry (H29: the one number every screen, the assistant and the
    /// sporting director use: the NBA's 13, or 11 in tiers 2-5 and abroad).
    /// Run 230 (review): in the summer it is next season's league's (<see cref="NextSeasonRosterMin"/>), so the hold, the
    /// minimum deals that fill the roster, releases and the pages all count to the same number.</summary>
    public int MyRosterMin => Employed && !InCollege && Phase == SessionPhase.Offseason ? NextSeasonRosterMin
        : InNabl ? League.Finance.RosterMin : GameWorld.RosterMinimum;
    /// <summary>The most players your league lets you carry (the NBA's 15, or 15 outside it).</summary>
    public int MyRosterMax => InNabl ? League.Finance.RosterMax : GameWorld.RosterMaximum;

    /// <summary>
    /// H25/H30: true once this summer has counted a club's contracts down (the NBA's offseason from re-signing on; the world's
    /// summer for clubs abroad and in tiers 2-5). Before that, a deal with one year left is in its final season.
    /// </summary>
    public bool ContractsCounted(Team team) =>
        Phase == SessionPhase.Offseason
        && (League.Teams.Contains(team)
            ? Offseason is { } o && o.Phase != OffseasonPhase.NotStarted
            : World.SummerStarted == League.Season + 1);

    /// <summary>H30: deals that end this summer: in season, those in their final year (Years 1); once counted, those at 0.</summary>
    public bool EndsThisSummer(Player p, Team team) => p.Contract is { } c && c.Years <= (ContractsCounted(team) ? 0 : 1);

    /// <summary>
    /// Run 120 (critic #16: "the Offseason page is an empty dead end in season"): before the summer, the page previews it:
    /// the deals that end, best first, and what the rest of the squad is already owed for next season.
    /// </summary>
    public string SummerPreview()
    {
        if (!Employed || InCollege) return "";
        var team = HumanTeam;
        var ending = team.Roster.Where(p => EndsThisSummer(p, team)).OrderByDescending(p => p.CurrentAbility).ToList();
        long staying = team.Roster.Where(p => p.Contract != null && !EndsThisSummer(p, team)).Sum(p => p.Contract!.Salary);
        int kept = team.Roster.Count(p => p.Contract != null) - ending.Count;   // review: a player without a deal isn't under contract
        if (ending.Count == 0)
            return $"No deals end this summer: all {kept} players with deals are under contract for next season ({Budgets.Money(staying)}).";
        string names = string.Join(", ", ending.Take(4).Select(p => p.Name)) + (ending.Count > 4 ? $" and {ending.Count - 4} more" : "");
        return $"Deals ending this summer ({ending.Count}): {names}, {Budgets.Money(ending.Sum(p => p.Contract!.Salary))}{(ending.Count > 1 ? " between them" : "")}. "
             + $"The other {kept} are under contract for next season ({Budgets.Money(staying)}).";
    }

    /// <summary>Over the wage budget by more than a rounding margin (1%), as the owner sees it.</summary>
    public bool OverWageBudget => HumanTeam.Money.Ready && MyCommittedWages > Math.Max(HumanTeam.Money.WageBudget, MyPromotedBudget() ?? 0) * 1.01;   // H414 (run 446): going up, the budget it will have

    /// <summary>Wages already committed for the season a new contract would start in.</summary>
    public long MyCommittedWages => HumanTeam.Roster.Where(p => !MyExpiring.Contains(p)).Sum(p => p.Contract?.Salary ?? 0);

    /// <summary>
    /// In the summer, the wages of college seniors committed to you who haven't signed yet (they sign on graduation day).
    /// The summer budget makes room for them (#256), so a renewal or free agent can't take that room (run 22: three
    /// signings filled the budget to $10k, then two committed seniors signed and the club was $2.4M over all season).
    /// </summary>
    public long MyReservedWages => Phase == SessionPhase.Offseason ? PendingCommitments(HumanTeam).wages : 0;

    /// <summary>
    /// The minimum deals still needed to reach the league's roster minimum after one more signing. Those deals may go over the
    /// budget (they fill the roster), so a bigger deal that takes their room leaves the club over for the season (review #10:
    /// `nba-real-mid` opened year 3 over after a $5.85M deal and three minimums). The owner keeps that room back.
    /// </summary>
    public long MyRosterFillReserve
    {
        get
        {
            int signed = HumanTeam.Roster.Count(x => !MyExpiring.Contains(x)) + (Phase == SessionPhase.Offseason ? PendingCommitments(HumanTeam).count : 0);
            int missing = Math.Max(0, MyRosterMin - signed - 1);
            return missing * (long)(League.Finance.MinSalary * MyTalksScale);
        }
    }

    /// <summary>How far past the wage budget the owner goes to keep this player of yours, whose deal is up; 0 in season, for
    /// anyone else, or when the club is in debt. In the NBA (D81, run 159: no salary cap) any of your own players, up to
    /// what the club's finances can carry; elsewhere (H122) only your own young star (CA 150+, under 26), by up to 35%.</summary>
    public long MyStretchFor(Player p)
    {
        if (!MyExpiring.Contains(p)) return 0;
        long stretch = InNabl ? ContractRules.NbaKeepAllowance(HumanTeam, p) : ContractRules.KeepOwnAllowance(HumanTeam, p, ContractDate, ContractStart);
        // Review (run 229): in a relegation summer the stretch shrinks with the budget, as the league below's means are smaller.
        long budget = HumanTeam.Money.WageBudget, summer = MySummerBudget;
        return summer < budget && budget > 0 ? (long)(stretch * (double)summer / budget) : stretch;
    }

    /// <summary>D81: whether your renewals are bound by the club's means (the NBA: no salary cap) rather than the 35% young-star stretch.</summary>
    public bool KeepsByMeans => InNabl;

    /// <summary>The most the owner would go past the budget for a player of yours (for the summer page and the probe).</summary>
    public long KeepOwnAllowance() => InNabl ? Math.Max(0, ContractRules.NbaMeans(HumanTeam) - HumanTeam.Money.WageBudget) : ContractRules.Allowance(HumanTeam, ContractStart);

    /// <summary>H122: whether this renewal's wage fits the room the owner allows him (the budget, stretched for a young star).</summary>
    public bool CanKeep(Player p, long wage) => MyCommittedWages + MyReservedWages + MyRosterFillReserve + wage <= MySummerBudget + MyStretchFor(p);

    /// <summary>H280 (run 267): the league's minimum deal for your club (the minimum salary at your league's wage level).</summary>
    public long MyMinimumDeal => (long)(League.Finance.MinSalary * MyTalksScale);   // H414: the league above's in a promotion summer

    /// <summary>H280 (the review of #337): the minimum deal as an offer can be typed: rounded up to $10K, as the talks panel sends
    /// offers (a 0.14-scale league's $168,000 minimum goes in as $170,000, and must still count as the minimum).</summary>
    public long MyMinimumOffer => (MyMinimumDeal + 9_999) / 10_000 * 10_000;

    /// <summary>H280 (run 267): how many players your roster is short of the league's minimum (not counting players whose deals
    /// are up); 0 out of work or in college. While it is short, a minimum deal fills it whatever the budget (<see cref="Offer"/>),
    /// so the free-agent cards count a player asking the minimum as one who fits.</summary>
    public int MyRosterShort => !Employed || InCollege ? 0 : Math.Max(0, MyRosterMin - HumanTeam.Roster.Count(x => !MyExpiring.Contains(x)));

    /// <summary>What's left for a new deal: the budget less committed wages, the summer's reserved seniors and the minimum deals
    /// the roster will still need.</summary>
    public long MyWageRoom => MySummerBudget - MyCommittedWages - MyReservedWages - MyRosterFillReserve;

    private readonly Dictionary<int, (ContractDemand opening, int round)> _talks = new();
    private readonly HashSet<int> _talksOver = new();

    /// <summary>Run 338 (H404; danny-world-rules-dec5 #7): in the summer, the top-league club going down at its end; a deal
    /// signed with it then carries no relegation release clause.</summary>
    public bool SummerGoingDown(Team t) => Phase == SessionPhase.Offseason && (t == HumanTeam ? InNabl && GoingDown() : Offseason?.IsGoingDown(t) == true);

    /// <summary>
    /// H61 (run 110): the least this player takes to play in your league (<see cref="GameWorld.AskingFloor"/>, from the
    /// best league open to him); 0 in the top league and at college.
    /// </summary>
    /// Run 226: in the summer, a free agent good enough for the top league waits for its offers
    /// (<see cref="GameWorld.SummerAskingFloor"/>); your own players and players under contract elsewhere (who can't take
    /// those offers) ask the usual floor.
    /// Run 247 (H61, #932): a club abroad also meets an ageing American's home floor (<see cref="GameWorld.HomeFloor"/>), unless
    /// he's one of yours already (he chose to be there).
    /// Run 255 (H129/K47, #932 "stars refuse leagues far below their level"): in a relegation summer a top-league club is
    /// bargaining for the league it's going to. A player good enough to ask a floor of a club there asks it after the
    /// relegation cut (<see cref="MyRelegationFloor"/>).
    public long MyAskingFloor(Player p) => InCollege ? 0
        : InNabl ? MyRelegationFloor(p)
        : GoingUpToTop ? 0   // H804 (run 597): next season it is a top-league club
        : Math.Max(Math.Max(League.FreeAgents.Contains(p) ? World.SummerAskingFloor(p, ContractDate) : World.AskingFloor(p, ContractDate), MyHomeFloor(p)),
                   MyLadderFloor(p).Floor);

    /// <summary>K51 (run 273): what a player good enough for a higher US tier asks to drop to your club in the pyramid
    /// (<see cref="GameWorld.LadderFloor"/>); (0, null) outside it, or for your own player (he chose to be here, as with
    /// <see cref="MyHomeFloor"/>; your own expiring players renew on the usual floor, #1325). Free agents only (review): a player
    /// under contract elsewhere can't take the higher tier's offers, as with run 226's summer floor.</summary>
    public (long Floor, string? League) MyLadderFloor(Player p) =>
        InNabl || InCollege || HumanLeague is not { } hl || p.TeamId == HumanTeam.Id || !League.FreeAgents.Contains(p)
            ? (0, null) : World.LadderFloor(p, MyNextLeague().Key is { } next && next != hl.Key ? Competitions.Get(next) : hl.Profile, ContractDate);   // H804: the tier it plays in next season

    /// <summary>
    /// Run 255 (H129/K47): what a player asks of your top-league club in a summer it is going down: the floor he'd ask of a
    /// club in the league below (a free agent's summer floor, or your own player's usual one), divided by the share of the
    /// deal the relegation clause keeps (<see cref="RelegationOutlook"/>'s Keep), so after the cut he is paid what he'd take
    /// there. Capped at his maximum deal. 0 when you aren't going down, or he'd play there for its usual wage: a role player
    /// still signs at his ordinary ask and takes the cut. Before, Jimmy Butler (37) signed for the Aces at $21.7M the summer
    /// they went down to the G League.
    /// </summary>
    public long MyRelegationFloor(Player p)
    {
        if (!Employed || !InNabl || Phase != SessionPhase.Offseason || RelegationKeep() is not double keep || keep >= 1) return 0;
        long floor = League.FreeAgents.Contains(p) ? World.SummerAskingFloor(p, ContractDate, relegation: true) : World.AskingFloor(p, ContractDate);
        if (floor <= 0) return 0;
        long gross = (long)Math.Round(floor / keep / 10_000) * 10_000;
        return Math.Min(gross, ContractMarket.MaxSalary(p, ContractDate, League.Finance));
    }

    /// <summary>The share of a deal the relegation clause keeps this summer (RelegationOutlook's Keep), or null when you aren't
    /// going down. Kept for the day and the summer's step: lists ask it once a player.</summary>
    private double? RelegationKeep()
    {
        var key = (Today, Offseason?.Phase, HumanTeam.Id);
        if (_keepKey != key) { _keep = RelegationOutlook()?.Keep; _keepKey = key; }
        return _keep;
    }
    private (DateOnly, OffseasonPhase?, int)? _keepKey;
    private double? _keep;

    /// <summary>Run 247: what an ageing American asks to leave the USA pyramid for your club abroad (0 at a US club, or for your own player).</summary>
    public long MyHomeFloor(Player p) => InNabl || InCollege || HumanLeague is not { } hl || UsaPyramid.IsPyramid(hl.Key) || hl.Profile.Kind != CompetitionKind.Domestic
        || p.TeamId == HumanTeam.Id ? 0 : World.HomeFloor(p, ContractDate);

    /// <summary>Run 226 (review): a free agent's opening demand, made while the top league's market was open, is dropped once it
    /// closes, so the talks and the lists agree on his (lower) ask.</summary>
    private void ForgetStaleTalks()
    {
        bool open = World.TopMarketOpen;
        if (open == _talksMarketOpen) return;
        _talksMarketOpen = open;
        foreach (var id in _talks.Keys.Where(id => League.FreeAgents.Any(x => x.Id == id)).ToList()) _talks.Remove(id);
    }
    private bool _talksMarketOpen;

    /// <summary>
    /// Why his ask is above your league's usual wage for his level, for the talks screen; null when it isn't.
    /// </summary>
    public string? AskingFloorNote(Player p)
    {
        if (PresentDealNote(p) is { } held) return held;
        long floor = MyAskingFloor(p);
        long scaled = (long)(ContractMarket.MarketSalary(p.CurrentAbility, p.Age(ContractDate), League.Finance) * MyTalksScale);
        if (floor <= scaled) return null;
        if (MyRelegationFloor(p) is > 0 and var down && down >= floor && RelegationOutlook() is { } o)
            return $"{p.Name} knows {HumanTeam.TheFullName} are going down: the relegation clause would cut his deal to the {o.League}'s scale at the end of the summer, so he asks at least {Budgets.Money(floor)} a year (about {Budgets.Money((long)(floor * o.Keep))} once cut).";
        if (MyHomeFloor(p) is > 0 and var home && home >= floor && home > World.AskingFloor(p, ContractDate))
            return $"{p.Name} would rather play on at home in the USA, where the lower leagues still carry a name: to move abroad he asks at least {Budgets.Money(floor)} a year.";
        // K51 (run 273): a veteran good enough for a higher US tier asks what it would pay him.
        if (MyLadderFloor(p) is { Floor: > 0 and var ladder, League: { } above } && ladder >= floor)
            return $"{p.Name} is good enough to play in the {above}, so he asks at least {Budgets.Money(floor)} a year to drop to the {HumanLeague!.Profile.Name}.";
        if (floor > World.AskingFloor(p, ContractDate))
            // Run 265 (review): the ramp's low end is the NBA's bench. Run 271 (H282): outside the top league a free agent at its
            // level or above won't talk at all while its market is open (WaitsForTopOffers), so there only the bench's line shows.
            return World.TopLevelForTalks(p) is var top && p.CurrentAbility < top
                ? $"{p.Name} could still get a deal in the {Hardwood.Core.Names.Brand.Top} and is waiting for its offers: until its free agency ends he asks at least {Budgets.Money(floor)} a year."
                : $"{p.Name} is good enough for the {Hardwood.Core.Names.Brand.Top} and is waiting for its offers: until its free agency ends he asks at least {Budgets.Money(floor)} a year.";
        return $"{p.Name} could earn far more in a bigger league, so he asks more than the {HumanLeague!.Profile.Name}'s usual wage for his level: at least {Budgets.Money(floor)} a year.";
    }

    /// <summary>H1043 (run L2): why he asks more than your club would usually pay a man like him: he is on it now. Null when his present
    /// deal doesn't set his ask.</summary>
    public string? PresentDealNote(Player p)
    {
        if (PeekDemand(p) is not { HeldByDeal: true } ask || p.Contract is not { } c || FindTeam(p.TeamId ?? 0) is not { } club || PresentDealOf(p, HumanTeam) is not { } deal) return null;
        string left = $"{deal.Years} year{(deal.Years == 1 ? "" : "s")} left";
        string on = $"{p.Name} is on {Budgets.Money(c.Salary)} a year at {club.TheFullName}, with {left}";
        string cut = SummerGoingDown(club) ? $" (about {Budgets.Money(UsaPyramid.KeptFromTheTop(c.Salary))} once they go down)" : "";
        // Read from the ask itself, which stands for the length of the talks whatever his mood does.
        return ask.Wage < PayNow(p, club) ? $"{on}{cut}. {(p.TradeRequested ? "He has asked to leave" : "He isn't happy there")}, so he'd take a little less."
            : $"{on}{cut}, and he won't take less to move.";
    }

    /// <summary>
    /// Career ties step 5 (D88 A): the talks' line for a tie (<see cref="TieShare"/>), or null. When the league's floor already
    /// sets his ask, the tie can't lower it, and the line says so instead of claiming a discount.
    /// </summary>
    public string? TieNote(Player p)
    {
        var (share, line) = TieShare(p);
        if (line == null) return null;
        bool renewal = p.TeamId == HumanTeam.Id;
        long floor = MyAskingFloor(p);
        var now = PresentDealOf(p, HumanTeam);
        long without = ContractTalks.Demand(p, HumanTeam, ContractDate, MyTalksScale, League.Finance, renewal, floor, now: now).Wage;
        var tied = ContractTalks.Demand(p, HumanTeam, ContractDate, MyTalksScale, League.Finance, renewal, floor, tie: share, now: now);
        long with = tied.Wage;
        if (with >= without && tied.HeldByDeal) return line[..line.IndexOf(':')] + ", but what he earns now sets his ask. He'll still be glad to join.";   // H1043 (run L2)
        if (with >= without) return line[..line.IndexOf(':')] + ", but the least he takes in your league already sets his ask. He'll still be glad to join.";
        // Review (PR #510): the floor or the minimum can take back part of the cut; say what he really gives.
        int full = (int)Math.Round(share * 100), real = (int)Math.Round((without - with) * 100.0 / without);
        return real >= full ? line : line.Replace($"he asks {full}% less of you", $"he asks {Math.Max(1, real)}% less of you ({(tied.HeldByDeal ? "what he earns now" : "the least he takes in your league")} holds the rest)");
    }

    /// <summary>K1 (run 111): in the top league, a star's deal includes a relegation release clause; the talks say so.</summary>
    public string? ReleaseClauseNote(Player p) =>
        (InNabl || GoingUpToTop) && ContractMarket.AsksForReleaseClause(p) && !SummerGoingDown(HumanTeam)   // run 338 (H404): not once you're going down
            ? $"His deal will include a relegation release clause: if {HumanTeam.TheFullName} go down, he can leave on a free."
            : null;

    /// <summary>A player's demand of your club (fixed for the length of the talks).</summary>
    public ContractDemand DemandOf(Player p)
    {
        ForgetStaleTalks();
        if (_talks.TryGetValue(p.Id, out var t)) return t.opening;
        var d = ContractTalks.Demand(p, HumanTeam, ContractDate, MyTalksScale, League.Finance, renewal: p.TeamId == HumanTeam.Id, floor: MyAskingFloor(p), tie: TieShare(p).Share, now: PresentDealOf(p, HumanTeam));
        _talks[p.Id] = (d, 0);
        return d;
    }

    /// <summary>A player's current ask of your club, without opening talks (for lists).</summary>
    public ContractDemand PeekDemand(Player p)
    {
        ForgetStaleTalks();
        return _talks.TryGetValue(p.Id, out var t) ? t.opening
        : ContractTalks.Demand(p, HumanTeam, ContractDate, MyTalksScale, League.Finance, renewal: p.TeamId == HumanTeam.Id, floor: MyAskingFloor(p), tie: TieShare(p).Share, now: PresentDealOf(p, HumanTeam));
    }

    /// <summary>
    /// Bug hunt H43/H44 (run 81): why waiving, trading or accepting bids is closed to you, or null. Out of work, the
    /// session still points at your old club (<see cref="Fire"/> leaves <c>HumanTeam</c> there), so without this a
    /// manager with no job could cut or trade its players; a college program has scholarship players, not pros.
    /// </summary>
    public string? RosterMovesClosed =>
        !Employed ? "You aren't coaching a club right now."
        : InCollege ? "A college program doesn't sign, release or sell professionals: your roster is your scholarship players and walk-ons, and it changes through recruiting (College → Recruiting)."
        : null;

    /// <summary>H1091 (bug run B16): a release can't take you under the roster minimum, except in the summer, when the squad is being rebuilt.</summary>
    public bool RosterMinimumHolds => Phase != SessionPhase.Offseason;

    /// <summary>
    /// Waive one of your players: he becomes a free agent at once (H44, run 81: moved here from the Transactions page so
    /// the checks live with the rule). Returns null when done, else why not. Reads no random numbers.
    /// H279 + H338 (run 407, D87 B): a player under contract costs the club what he has earned this season and half of
    /// what's left on his deal (<see cref="ReleaseCostOf"/>), and can't sign for your club again for a year
    /// (<see cref="WaiverBar"/>). A deal that is up costs nothing and bars nothing. The summer page passes
    /// <paramref name="ignoreMinimum"/>: the roster minimum is the season's rule, checked before the season starts
    /// (<see cref="RosterMinimumHolds"/>; the Transactions page asks the same since H1091).
    /// </summary>
    public string? Waive(Player p, bool ignoreMinimum = false)
    {
        if (RosterMovesClosed is { } closed) return closed;
        var team = HumanTeam;
        if (!team.Roster.Contains(p)) return $"{p.Name} isn't on your roster.";
        if (LoanOf(p) is { } loan) return $"{p.Name} is here on loan from {FindTeam(loan.ParentId)?.FullName ?? "his club"}: he goes back when the season ends.";   // L6 (run 488)
        if (!ignoreMinimum && team.Roster.Count <= MyRosterMin) return $"You need at least {MyRosterMin} players.";
        LoanOffers.RemoveAll(o => o.PlayerId == p.Id);   // run 488 (review)
        IncomingBids.RemoveAll(b => b.PlayerId == p.Id);
        // Run 364 (review): a player whose deal is up leaves the summer's list too. Released the plain way he stayed on it, so he
        // could "re-sign" without coming back to the roster.
        if (MyExpiring.Contains(p)) { ReleaseExpiring(p); return null; }
        var cost = ChargeRelease(p);
        // The NBA's summer keeps its own list of the summer's releases (its report); elsewhere the roster changes here.
        if (InNabl && Phase == SessionPhase.Offseason && Offseason is { Phase: not OffseasonPhase.NotStarted } summer) summer.Waive(team, p);
        else
        {
            team.Roster.Remove(p);
            p.TeamId = null; p.Contract = null;
            League.FreeAgents.Add(p);
        }
        PushManGone(p);   // H728 (run 532)
        _talks.Remove(p.Id);
        Engine.Lineups.Departed(team, p, Today);   // H328 (run 385)
        string paid = cost.Charge > 0 ? $" It cost the club {Budgets.Money(cost.Charge)}." : "";
        Post($"Released {p.Name}", $"{p.Name} has been released and is a free agent.{paid} He can't sign for {team.FullName} again for a year.", "Transactions");
        SaveNow();
        return null;
    }

    /// <summary>
    /// Bug hunt H45 (run 81): your wages against the budget, the way every summer screen counts them. In the summer the
    /// deals that are up (and leave unless renewed) aren't counted as spent; they're named beside it, so the
    /// Transactions header, the Offseason page and the summer inbox lines agree. In season it is <see cref="Budgets.Describe"/>.
    /// </summary>
    public string MyBudgetLine
    {
        get
        {
            var expiring = MyExpiring;
            // H129 (run 554): the summer's letter quotes the budget the deals answer to (the next league's, going up or down), as the pages do.
            if (expiring.Count == 0) return Budgets.Describe(HumanTeam, budget: MySummerBudget);
            long up = expiring.Sum(p => p.Contract?.Salary ?? 0);
            return Budgets.Describe(HumanTeam, MyCommittedWages, "wages committed", MySummerBudget)
                + $" (not counting {Budgets.Money(up)} of {expiring.Count} expiring deal{(expiring.Count == 1 ? "" : "s")})";
        }
    }

    /// <summary>Rounds of talks so far with this player (0 = not started).</summary>
    public int TalkRound(Player p) => _talks.TryGetValue(p.Id, out var t) ? t.round : 0;

    /// <summary>H263/H261 (run 259): whether every place on your roster is taken. It counts every player on it, those whose
    /// deals are up included (they hold a place until you renew or let them go), the same number the summer's header shows.</summary>
    public bool RosterFull => Employed && !InCollege && HumanTeam.Roster.Count >= MyRosterMax;

    /// <summary>H263 (run 259): the roster-full reason with its numbers and the way out, or null when there's room.
    /// "Your roster is full (15/15). Release someone first." Free agency read 24 "Roster full" chips and nothing else.</summary>
    public string? RosterFullReason
    {
        get
        {
            if (!RosterFull) return null;
            int up = MyExpiring.Count;
            return $"Your roster is full ({HumanTeam.Roster.Count}/{MyRosterMax}"
                + (up == 1 ? ", 1 of them with a deal up" : up > 1 ? $", {up} of them with deals up" : "")
                + "). Release someone first" + (up > 0 ? ", or let a player whose deal is up go." : ".");
        }
    }

    /// <summary>Run 365: the NBA's summer before free agency (the contract decisions and, since this run, the draft too: on the
    /// clock you could sign free agents from Transactions before any other club).</summary>
    public bool FreeAgencyToCome => (InNabl || GoingUpToTop) && Phase == SessionPhase.Offseason && Offseason?.Phase is OffseasonPhase.ReSigning or OffseasonPhase.Draft;
    public const string FreeAgencyShut = "Free agency opens after your contract decisions and the draft.";

    /// <summary>Why you can't talk to this player right now, or null if you can.</summary>
    public string? CannotTalk(Player p) => CannotTalk(p, ignoreRoster: false);

    /// <summary>H263 (run 259): why you couldn't talk to him even with a free place on your roster (null: you could), so a
    /// full roster's free-agent cards can still say who would come and whose ask fits the budget.</summary>
    public string? CannotTalkWithRoom(Player p) => CannotTalk(p, ignoreRoster: true);

    private string? CannotTalk(Player p, bool ignoreRoster)
    {
        if (!Employed) return "You aren't coaching a club right now.";
        if (InCollege) return "A college program doesn't sign professionals: your roster comes from high-school recruiting.";
        if (_talksOver.Contains(p.Id)) return $"{p.Name}'s agent won't talk to you again this window.";
        bool renewal = MyExpiring.Contains(p);
        if (renewal) return Offseason.WontReSign(p) ? $"{p.Name} is too unhappy here to sign a new deal." : null;
        if (p.TeamId == HumanTeam.Id) return "His contract isn't up yet.";
        if (WaiverBar(p) is { } barred) return barred;   // H338 (run 407): no waive-and-re-sign, nor a buy-back within the year
        if (AgreedFees.ContainsKey(p.Id))
            return !WindowOpen ? WindowText : !ignoreRoster && RosterFullReason is { } fullFee ? fullFee : null;
        if (!League.FreeAgents.Contains(p)) return $"{p.Name} is under contract elsewhere. Agree a fee with his club first (Transactions page).";
        // Run 274 (H304): the reasons a free place wouldn't help come before "release someone first", so the panel doesn't ask
        // for a release (which can't be undone) to talk to a player who won't sign anyway (Houston's Ajay Mitchell, waiting
        // for the NBA).
        if (AimsHigher(p) is { } higher) return higher;
        if (WaitsForTopOffers(p) is { } waits) return waits;
        if (WontGoDown(p) is { } stays) return stays;
        if (FreeAgencyToCome) return FreeAgencyShut;
        if (!ignoreRoster && RosterFullReason is { } full) return full;
        return null;
    }

    /// <summary>
    /// A free agent far better than your league won't sign for a club in it while he's young enough to do better
    /// (critic review #2: a local club stacked with tier-2 players climbed three levels in three seasons, first every time).
    /// Players aged 31+ will drop down; so will anyone within about 22 CA of the league's level.
    /// </summary>
    public string? AimsHigher(Player p)
    {
        if (InNabl || HumanLeague is not { } lg) return null;
        // H804 (run 597): he weighs the league your club plays in next season, up or down.
        if (MyNextLeague() is var (key, _) && key == null) return null;
        string name = key == lg.Key ? lg.Profile.Name : Competitions.Get(key).Name;
        // U4 (run 483, H320): a player of the top league's calibre won't drop below the G League, whatever his age (unless he
        // already plays at this level or below).
        if (UsaPyramid.BelowSecondTier(key) && ContractMarket.TopCalibre(p)
            && !(LeagueLevelOfPlayer(p) is { } at && World.Levels.TryGetValue(key, out var here) && at <= here))
            return $"{p.Name} is aiming higher than the {name}. A player of his level plays in the {Hardwood.Core.Names.Brand.Top}, the G League or a top league abroad, whatever his age.";
        if (p.Age(Today) >= 31) return null;
        if (!World.Levels.TryGetValue(key, out var level)) return null;
        // H587 (run 438): a player already in your league (or a weaker one) isn't "aiming higher" than it: Žalgiris's own
        // starters read as too good for the LKL. And a club in the Euro Elite League plays on a bigger stage than its league.
        if (LeagueLevelOfPlayer(p) is { } his && his <= level) return null;
        if (World.Competitions.Any(c => c.Profile.Key == Hardwood.Core.World.Competitions.Elite && c.Season.Participants.Contains(HumanTeam.Id))) level += EliteStageLift;
        double gap = p.CurrentAbility - level;
        return gap > 22 ? $"{p.Name} is aiming higher than the {name}. Players of his level want a stronger league." : null;
    }

    /// <summary>H587: how much a Euro Elite League place adds to a club's league level when a player weighs whether it's a
    /// strong enough stage (about a third of the gap a player will drop).</summary>
    public const double EliteStageLift = 8;

    /// <summary>H587: the level of the domestic league the player plays in now (null for a free agent, a college player or a
    /// club with no measured level).</summary>
    public double? LeagueLevelOfPlayer(Player p)
    {
        // Review (run 438): one lookup by his club, not a walk of every roster (the Transactions finder asks this per row).
        if (p.TeamId is not int id || FindTeam(id) is not { } club || !club.Roster.Contains(p) || World.LeagueOf(club) is not { } c) return null;
        return World.Levels.TryGetValue(c.Key, out var l) ? l : null;
    }

    /// <summary>
    /// Run 271 (H282): a free agent good enough for the top league won't talk to a club outside it while its free agency is
    /// open (<see cref="GameWorld.WaitsForTopOffers"/>). Before, Houston's G League club could sign Ja Morant (CA 116, the NBA's
    /// average player) for $4.16M while NBA clubs were still signing. Null in the top league, at college and once it closes.
    /// </summary>
    public string? WaitsForTopOffers(Player p)
    {
        if (InNabl || InCollege || GoingUpToTop || !League.FreeAgents.Contains(p) || !World.WaitsForTopOffers(p)) return null;
        string top = Hardwood.Core.Names.Brand.Top;
        return $"{p.Name} is good enough for the {top} and is waiting for its offers. If no {top} club has signed him when its free agency ends, he'll listen to yours then, unless a club abroad signs him first or, at 34 or older, he retires.";
    }

    /// <summary>
    /// H804 (run 597): your top-league club is going down: a free agent the league's clubs are sure to sign before the summer ends
    /// (<see cref="ContractMarket.IsPrime"/>, <see cref="ContractMarket.IsStarVeteran"/>) doesn't go down with it, as he doesn't with a
    /// computer club. The relegated Kings (12-70) could talk to all 25 of the best free agents.
    /// </summary>
    private string? WontGoDown(Player p) =>
        SummerGoingDown(HumanTeam) && (ContractMarket.IsPrime(p, ContractDate) || ContractMarket.IsStarVeteran(p, ContractDate))
            ? $"{p.Name} won't sign for a club on its way down to the {Competitions.Get(UsaPyramid.Tier2).Name}: a club staying in the {Hardwood.Core.Names.Brand.Top} will have him." : null;

    /// <summary>A new deal with your club or a computer club, as the league it plays in next season writes it. H804 (run 597): a club going
    /// up into the top league signs top-league deals: no buyout, a star's relegation release.</summary>
    private Contract NewDeal(Player p, Team to, long wage, int years, DateOnly on) =>
        League.Teams.Contains(to) || SummerGoingUp(to) || to == HumanTeam && GoingUpToTop
            ? new Contract { Years = years, Salary = wage, StartSeason = ContractStart, RelegationRelease = ContractMarket.AsksForReleaseClause(p) && !SummerGoingDown(to) }
            : GameWorld.ContractAt(p, wage, years, on, ContractStart);

    /// <summary>
    /// The owner's wage rule for one offer (run 321's review: one function for <see cref="Offer"/> and
    /// <see cref="WageFit"/>): committed wages, the summer's reserved seniors and the minimum deals the roster still needs,
    /// plus this wage, within the summer budget (stretched for your own star, <see cref="MyStretchFor"/>); or a minimum deal
    /// that fills a short roster, which the owner funds over the budget.
    /// </summary>
    public bool OwnerAllows(Player p, long wage) =>
        (wage <= MyMinimumOffer && MyRosterShort > 0)
        || MyCommittedWages + MyReservedWages + MyRosterFillReserve + wage <= MySummerBudget + MyStretchFor(p) + ContenderStretchFor(p);   // H665 (run 483)

    /// <summary>H1010 (bug run B1): ", $10K over" when the two figures print the same ("$16.1M against a $16.1M budget").</summary>
    internal static string OverBy(long wages, long budget) => wages > budget && $"{wages / 1e6:F1}" == $"{budget / 1e6:F1}" ? $", {Budgets.Money(Math.Max(1_000, wages - budget))} over" : "";

    /// <summary>
    /// Make an offer. The player accepts (and signs at once), counters, or ends the talks.
    /// The owner won't let you go over the wage budget; that doesn't cost you a round.
    /// </summary>
    public TalkReply Offer(Player p, long wage, int years)
    {
        SettleFreedBids();   // run 364: an agreed fee is only good while he's still at that club
        var demand = DemandOf(p);
        if (CannotTalk(p) is { } why) return new TalkReply(false, false, demand, why);
        years = Math.Clamp(years, 1, 5);
        // H122 / D81: the owner goes past the budget to keep your own young star (CA 150+, under 26), or in the NBA any of
        // your own players, up to the club's means.
        long stretch = MyStretchFor(p) + ContenderStretchFor(p);   // H665 (run 483): the contender's push
        long budget = MySummerBudget + stretch;
        // Over the budget only for a minimum deal that fills the roster to the league's minimum (critic review #3:
        // renewals and minimum deals let the strong club creep over its budget every summer).
        bool fillsRoster = wage <= MyMinimumOffer && MyRosterShort > 0;
        long reserved = MyReservedWages;
        long fill = fillsRoster ? 0 : MyRosterFillReserve;
        if (!OwnerAllows(p, wage))
            return new TalkReply(false, false, demand,
                $"The owner won't sanction it: that would take wages to ${(MyCommittedWages + reserved + fill + wage) / 1e6:F1}M against a ${budget / 1e6:F1}M budget{OverBy(MyCommittedWages + reserved + fill + wage, budget)}"
                + (stretch > 0 ? (MyStretchFor(p) == 0 ? $" (stretched by {Budgets.Money(stretch)}: the owner's push for the run-in)"
                    : InNabl ? $" (the most the club's finances can carry to keep {p.Name})" : $" (stretched by {Budgets.Money(stretch)} to keep {p.Name})") : "")
                + (reserved > 0 ? $", counting ${reserved / 1e6:F1}M for your committed college seniors" : "")
                + (fill > 0 ? $", counting {Budgets.Money(fill)} for the minimum deals the roster still needs" : "") + "."
                + (MyExpiring.Contains(p) ? " Free up wages first (sell or release someone), or let him go." : ""));

        if (RenewalUnaffordable(p, wage))
            return new TalkReply(false, false, demand,
                $"The owner won't sanction it: the club's finances can't carry {p.Name} at {Budgets.Money(wage)} a year. Free up wages first (sell or release someone), or let him go.");

        var (opening, round) = _talks[p.Id];
        var reply = ContractTalks.Respond(p, opening, wage, years, ref round);
        _talks[p.Id] = (opening, round);
        if (reply.WalkedAway)
        {
            _talksOver.Add(p.Id);
            _talks.Remove(p.Id);
            if (AgreedFees.ContainsKey(p.Id))
                foreach (var b in MyBids.Where(b => b.PlayerId == p.Id && b.Status == MyBidStatus.FeeAgreed))
                { b.Status = MyBidStatus.TermsFailed; b.Note = "He walked away from your terms."; }
            AgreedFees.Remove(p.Id);   // run 364 (review): the deal is off, so the fee is too
            Post($"Talks off: {p.Name}", reply.Text, "Roster");
        }
        else if (reply.Accepted)
        {
            _talks.Remove(p.Id);
            Sign(p, wage, years);
            // H56 (run 87): a minimum deal that makes up the roster may go over the budget (above); the owner funds it.
            if (fillsRoster) Budgets.OwnerFunds(HumanTeam, MyCommittedWages);
        }
        SaveNow();
        return reply;
    }

    private void Sign(Player p, long wage, int years, bool quiet = false)
    {
        bool renewal = MyExpiring.Contains(p);
        var team = HumanTeam;
        double tie = renewal || quiet ? 0 : TieShare(p).Share;   // D88 A: read before he joins (a player of yours has none; a graduating recruit signs on his recruiting terms)
        // H665 (run 483): read before the deal moves money (a minimum filling the roster never uses it).
        bool fills = wage <= MyMinimumOffer && MyRosterShort > 0;
        bool push = !renewal && UsesPush(p, wage, fills);
        long pot = HeldPush?.Pot ?? ContenderFund;
        if (AgreedFees.TryGetValue(p.Id, out var fee) && FindTeam(p.TeamId ?? 0) is { } seller && seller != team)
        {
            CompleteTransfer(p, seller, team, fee, wage, years);
            if (push && p.TeamId == team.Id) SpendPush(p, pot);
            if (tie > 0 && p.TeamId == team.Id) p.Morale = Math.Min(100, p.Morale + People.CareerTies.MoraleLift(tie));
            return;
        }
        if (renewal)
        {
            if (InNabl) Offseason!.ReSign(team, p, years, wage);
            else
            {
                p.Contract = NewDeal(p, team, wage, years, ContractDate);
                World.AwaitingDecision[team.Id].Remove(p);
            }
            // H122 / D81: a player kept over the budget (a young star; in the NBA anyone of yours): the owner raises the budget
            // to cover the deals (no-op when they fit).
            if (InNabl || ContractRules.IsYoungStar(p, ContractDate)) ContractRules.OwnerCovers(team, MyCommittedWages + MyReservedWages, ContractStart);
            Post($"{p.Name} re-signs", $"{p.Name} agrees a new deal: {Budgets.Wage(wage)} a year for {years} year{(years == 1 ? "" : "s")}.", "Roster");
            return;
        }
        TransferTargets.Remove(p.Id);   // run 364: he's yours now, not a target
        League.FreeAgents.RemoveAll(x => x.Id == p.Id);   // H28: every entry, never one of two
        p.Contract = NewDeal(p, team, wage, years, ContractDate);
        p.TeamId = team.Id;
        p.DraftRightsTeamId = null;
        team.Roster.RemoveAll(x => x.Id == p.Id && x != p);   // H28: never a stale copy beside him
        if (!team.Roster.Contains(p)) team.Roster.Add(p);
        Engine.Lineups.Joined(team, p, Today);   // H328 (run 385): your rotation stays
        People.PeopleEngine.Joined(p);
        if (tie > 0) p.Morale = Math.Min(100, p.Morale + People.CareerTies.MoraleLift(tie));   // D88 A: glad to be here
        if ((InNabl || GoingUpToTop) && Offseason != null) Offseason.Report.FreeAgentSignings.Add((p, team, wage, years));
        if (!quiet) Post($"{p.Name} signs", $"{p.Name} ({p.PrimaryPosition}, {p.Age(ContractDate)}) joins {team.TheFullName}: {Budgets.Wage(wage)} a year for {years} year{(years == 1 ? "" : "s")}.", "Roster");
        if (!quiet) TieStoriesOnSigning(p, team, null); // career ties step 2 (run 397): a reunion, coming home
        if (push) SpendPush(p, pot);   // H665 (run 483)
    }

    /// <summary>
    /// H323 (run 341, Danny's approved summer mock-up, danny-summer-mockup-approved-dec5): the summer stop. True when the next
    /// Continue would let every undecided expiring player walk: the NBA's re-signing step (they become free agents at the
    /// draft), or elsewhere the last step of the summer (anyone not renewed leaves at its end, <see cref="GameWorld.EndSummer"/>).
    /// Continue stops on the Offseason page with the list until each deal is decided: nobody walks without your say.
    /// </summary>
    public bool SummerStopDue =>
        Employed && !InCollege && Phase == SessionPhase.Offseason && Offseason is { } o
        && (InNabl ? o.Phase == OffseasonPhase.ReSigning : o.Phase == OffseasonPhase.FreeAgency)
        && MyExpiring.Count > 0;

    /// <summary>The deals the summer stop asks about, best first (empty when the stop isn't due).</summary>
    public IReadOnlyList<Player> SummerStopOpen =>
        SummerStopDue ? MyExpiring.OrderByDescending(p => p.CurrentAbility).ToList() : Array.Empty<Player>();

    /// <summary>The summer stop's "starter" mark: in the five your club would start today (the engine's one rule, run 336).</summary>
    public bool IsMyStarter(Player p) =>
        Employed && !InCollege && HumanTeam.Roster.Contains(p) && Hardwood.Core.Engine.Lineups.StartingFive(HumanTeam, null).Contains(p);

    /// <summary>Why "Re-sign at ask" can't be pressed for him (null when it can): he won't stay, or his ask is over what the
    /// owner allows (<see cref="OwnerAllows"/>, the same rule an offer is judged by).</summary>
    public string? ReSignAtAskBlocked(Player p)
    {
        if (!MyExpiring.Contains(p)) return "His deal isn't up.";
        if (CannotTalk(p) is { } why) return why;
        var d = PeekDemand(p);
        return OwnerAllows(p, d.Wage) && !RenewalUnaffordable(p, d.Wage) ? null
            : $"His ask ({Budgets.Money(d.Wage)}) is over what the owner allows. Negotiate, free up wages, or let him go.";
    }

    /// <summary>Run 341's review: an NBA renewal is also bound by the summer's own rule (<see cref="Offseason.CanAfford"/>),
    /// which <see cref="Offseason.ReSign"/> applies; an offer it would refuse must not read as accepted.</summary>
    public bool RenewalUnaffordable(Player p, long wage) =>
        InNabl && MyExpiring.Contains(p) && Offseason is { } o && !o.CanAfford(HumanTeam, wage, p);

    /// <summary>H323: re-sign him on exactly what he asks (wage and years): an offer at his opening ask, which he accepts.</summary>
    public TalkReply ReSignAtAsk(Player p)
    {
        if (ReSignAtAskBlocked(p) is { } why) return new TalkReply(false, false, PeekDemand(p), why);
        var d = DemandOf(p);
        return Offer(p, d.Wage, d.Years);
    }

    /// <summary>Let an expiring player go: he joins the free-agent pool.</summary>
    public void ReleaseExpiring(Player p)
    {
        if (!MyExpiring.Contains(p)) return;
        if (InNabl) Offseason!.Release(HumanTeam, p);
        else
        {
            World.AwaitingDecision[HumanTeam.Id].Remove(p);
            HumanTeam.Roster.Remove(p);
            p.TeamId = null; p.Contract = null;
            if (!League.FreeAgents.Contains(p)) League.FreeAgents.Add(p);
        }
        _talks.Remove(p.Id);
        Engine.Lineups.Departed(HumanTeam, p, Today);   // H328 (run 385)
        Post($"{p.Name} released", $"{p.Name} leaves as a free agent.", "Roster");
        SaveNow();
    }

    /// <summary>A new window: agents talk to you again and asks are recalculated.</summary>
    private void NewWindow()
    {
        _talks.Clear();
        _talksOver.Clear();
    }
}
