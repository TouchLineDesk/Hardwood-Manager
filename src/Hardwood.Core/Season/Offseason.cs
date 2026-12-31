using Hardwood.Core.Generation;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

public sealed record DraftPick(int Round, int Pick, Team Team, Player Player, Team? OriginalTeam = null);

public enum OffseasonPhase { NotStarted, ReSigning, Draft, FreeAgency, Complete }

/// <summary>How a free agent is signed: cap room, the mid-level exception, or a minimum deal.</summary>
public enum SigningRoute { None, CapRoom, MidLevel, Minimum, Budget }

public sealed class OffseasonReport
{
    /// <summary>Your staff whose contracts ran out without an extension.</summary>
    public List<Staff> StaffLeft { get; } = new();
    public int Season { get; init; }
    public List<DevelopmentReport> Development { get; } = new();
    public List<Player> Retired { get; } = new();
    /// <summary>H229 (run 232): real rookie-scale deals whose extension started this summer, with the old and new wage.</summary>
    public List<(Player player, Team team, long from, long to)> RookieExtensions { get; } = new();
    public List<(Player player, Team team)> ReSigned { get; } = new();
    public List<(Player player, Team from)> ToFreeAgency { get; } = new();
    public LotteryResult? Lottery { get; set; }
    public List<(DraftPickAsset pick, int slot)> ProtectionsTriggered { get; } = new();
    public List<DraftPick> Draft { get; } = new();
    public List<(Player player, Team team, long salary, int years)> FreeAgentSignings { get; } = new();
    public List<(Player player, Team team)> Waived { get; } = new();
    public List<Player> LeftUnsigned { get; } = new();
    /// <summary>K1 part 2 (run 121): NBA veterans who took what a club could pay rather than leave.</summary>
    public List<(Player player, Team team, long salary)> Settled { get; } = new();
    public List<Player> HallOfFame { get; } = new();
    public List<(Player player, Team team)> RetiredNumbers { get; } = new();
    public List<(Staff staff, Team team)> StaffReleased { get; } = new();
    public List<(Staff staff, Team team)> StaffHired { get; } = new();
}

/// <summary>
/// Turns one finished season into the next, in phases so a human-controlled team can act at each decision point:
/// development, aging and retirements → contract expiry (re-sign or release) → lottery and draft → free agency → compliance.
/// AI teams decide for themselves; <see cref="RunAll"/> runs the whole thing headless.
/// </summary>
public sealed class Offseason
{
    private readonly Rng _rng;
    private readonly DevelopmentEngine _dev;
    private readonly League _league;
    private readonly SeasonOutcome _outcome;
    private readonly Dictionary<int, PlayerSeasonStats> _stats;

    public OffseasonReport Report { get; }
    public OffseasonPhase Phase { get; private set; } = OffseasonPhase.NotStarted;
    public DateOnly Date { get; }
    public int Season { get; }

    /// <summary>Players whose contracts expired, per team, awaiting a re-sign or release decision.</summary>
    public Dictionary<int, List<Player>> Expiring { get; } = new();
    /// <summary>Lottery result: the slot order by ORIGINAL team (slot 1 = worst / lottery winner).</summary>
    public List<Team> DraftOrder { get; private set; } = new();
    /// <summary>Who actually picks at each slot (60 entries: round 1 then round 2), after ownership and protections.</summary>
    public List<Team> PickOwners { get; private set; } = new();
    public List<Player> Prospects { get; private set; } = new();
    /// <summary>Index of the next pick to be made (0-based into PickOwners).</summary>
    public int NextPickIndex { get; private set; }
    public bool DraftComplete => NextPickIndex >= PickOwners.Count;
    /// <summary>Danny's college draft on the open market (D40, real careers): one round, a lottery order (<see cref="CollegeDraft"/>).</summary>
    public bool CollegeDraftOn => _league.Finance.OpenMarket && PickOwners.Count > 0;
    /// <summary>The season that just ended (standings, playoffs, the third-place tournament).</summary>
    public SeasonOutcome Outcome => _outcome;

    /// <summary>Starts the college draft (D40): the lottery order, one pick each, and the pool taken out of free agency.</summary>
    public void StartCollegeDraft(List<Team> order, List<Player> pool)
    {
        DraftOrder = order.ToList();
        PickOwners = order.ToList();
        NextPickIndex = 0;
        foreach (var p in pool) _league.FreeAgents.Remove(p);
        Prospects = pool.ToList();
    }
    public Team? OnTheClock => DraftComplete ? null : PickOwners[NextPickIndex];
    public int CurrentRound => NextPickIndex / Math.Max(1, DraftOrder.Count) + 1;
    /// <summary>Original team for a given pick index.</summary>
    public Team OriginalTeamAt(int pickIndex) => DraftOrder[pickIndex % DraftOrder.Count];

    /// <summary>The club you manage: its staff contracts are your call (staff part 2), so they aren't renewed for you.</summary>
    public int? HumanTeamId { get; set; }
    /// <summary>H338 (run 407, set by the session): players your club released and may not sign back yet; nothing signs them
    /// for your club (the sporting director, the minimum fill).</summary>
    public Func<Player, bool>? BarredFromHuman { get; set; }
    /// <summary>K46 (run 229): your sporting director makes the end-of-summer signings (Delegation.Signings). Off by default.</summary>
    public bool DelegateSignings { get; set; }
    /// <summary>H129/K47 (run 229): the wage budget your sporting director's signings answer to (GameSession.MySummerBudget).</summary>
    public long? HumanBudgetCap { get; set; }
    /// <summary>Run 255 (H129/K47): the least a free agent asks of your club when your sporting director signs for it
    /// (GameSession.MyRelegationFloor: in a relegation summer a star asks the league below's floor after the cut). Not saved:
    /// the session sets it just before the summer ends.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Func<Player, long>? HumanAskFloor { get; set; }
    /// <summary>A free agent's ask of <paramref name="t"/>: his market ask, or your club's floor for him if that's higher.</summary>
    private long AskOf(Team t, Player p, long ask) => t.Id == HumanTeamId && HumanAskFloor is { } f ? Math.Max(ask, f(p)) : ask;
    /// <summary>
    /// Career ties step 5 (D88 A): how much a club pulls a free agent toward it because it plays where he grew up
    /// (<see cref="People.CareerTies.PullOf"/>), added to the summer choices' club scores. Set by
    /// <see cref="World.WorldMarket.Attach"/> from the world's college book; null (no pull) without a world. Not saved.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public Func<Player, Team, double>? HomePullOf { get; set; }
    private double Pull(Team t, Player p) => HomePullOf?.Invoke(p, t) ?? 0;
    /// <summary>K46 (run 230): the fewest players your club needs next season when that isn't this league's minimum (an NBA
    /// club going down needs the G League's 11, not 13). Null: the league's own minimum.</summary>
    public int? HumanRosterMin { get; set; }
    /// <summary>K46 (run 229): your general manager fills empty staff posts at the end of the summer (Delegation.StaffHiring).</summary>
    public bool DelegateStaff { get; set; }
    /// <summary>
    /// Run 338 (H404; danny-world-rules-dec5 #7 "no relegation clause on deals signed after relegation is decided"): the top
    /// league's clubs going down at the end of this summer, as the world decides it (<see cref="World.WorldMarket.Attach"/>).
    /// Null without a world (no relegation).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public Func<Team, bool>? GoingDown { get; set; }
    /// <summary>Run 338: this club goes down from the top league at the end of the summer.</summary>
    public bool IsGoingDown(Team t) => GoingDown?.Invoke(t) == true;
    /// <summary>
    /// H804 (run 597, Danny's yes on Dec 31): the clubs that go up into the top league at the end of this summer
    /// (<see cref="World.WorldMarket.Attach"/>). They still play below it until then, so the league's free agency passed them by: 18
    /// of them on three seeds opened on $17M to $48M of a $132M to $187M budget. Now they sign from the same pool, at the top
    /// league's wages, on next season's budget. Empty without a world. Your own club is here only when your sporting director signs.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore] public IReadOnlyList<Team> Newcomers { get; set; } = Array.Empty<Team>();
    /// <summary>H804: the wage budget a newcomer will have in the top league (<see cref="Budgets.ProjectedWageBudget"/>).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Func<Team, long>? NewcomerBudget { get; set; }
    /// <summary>H804: this club goes up into the top league at the end of the summer.</summary>
    public bool IsGoingUp(Team t) => Phase != OffseasonPhase.Complete && Newcomers.Contains(t);
    /// <summary>H804: how much of next season's budget a computer club going up spends on free agents and the men it has.</summary>
    public const double NewcomerSpend = 0.85;
    /// <summary>H804: the record a free agent reads into a club going up, against <see cref="LastWinPct"/> for the rest: one of the league's weakest.</summary>
    public const double NewcomerAppeal = 0.30;
    /// <summary>H804: a computer club's wages grow by this when it goes up (<see cref="World.UsaPyramid.PromotionRaise"/>), so its new
    /// top-league deals are written at that part of the wage, as a drafted graduate's is (<see cref="MakePick"/>). Your own club's don't grow.</summary>
    private double RaiseOf(Team t) => t.Id != HumanTeamId && IsGoingUp(t) ? World.UsaPyramid.PromotionRaise : 1;
    /// <summary>The men a club has for next season (your own club going up still holds those whose deals are up).</summary>
    private int Men(Team t) => IsGoingUp(t) ? t.Roster.Count(p => p.Contract is { Years: > 0 }) : t.Roster.Count;
    /// <summary>The club's wage bill in the top league.</summary>
    private long Bill(Team t) => IsGoingUp(t) ? (long)(t.Roster.Where(p => p.Contract is { Years: > 0 }).Sum(p => p.Contract!.Salary) * RaiseOf(t)) : ContractMarket.Payroll(t);
    /// <summary>H804: whether the club has a place for him: a free one, or, at a computer club going up, a bench man's (<see cref="BenchToWaive"/>):
    /// it comes up with the thirteen men it had below, so two signings filled it.</summary>
    private bool HasPlace(Team t, Player p) => Men(t) < _league.Finance.RosterMax || t.Id != HumanTeamId && IsGoingUp(t) && BenchToWaive(t, p) != null;
    /// <summary>H804: a full club going up lets that bench man go; false when he can't be placed.</summary>
    private bool MakePlace(Team t, Player p)
    {
        if (Men(t) < _league.Finance.RosterMax) return true;
        if (!HasPlace(t, p)) return false;
        Waive(t, BenchToWaive(t, p)!);
        return true;
    }
    /// <summary>The clubs that sign in the top league's summer: its own, then those going up (your own among them only for your sporting director).</summary>
    private IEnumerable<Team> Shoppers(int? exceptId) => _league.Teams.Concat(Newcomers).Where(t => t.Id != exceptId);

    /// <summary>Run 338 (H404): a new deal with <paramref name="team"/> carries a relegation release clause only if he asks for
    /// one and the club isn't already going down.</summary>
    public bool ReleaseClause(Team team, Player p) => ContractMarket.AsksForReleaseClause(p) && !IsGoingDown(team);

    /// <summary>What Complete() signed and hired for your club (for the session's one inbox message). Not saved.</summary>
    public List<(Player player, Team team, long salary, int years)> HumanSummerSignings { get; private set; } = new();
    public List<Staff> HumanSummerHires { get; private set; } = new();
    /// <summary>Wages and count of college seniors committed to a club, who sign after the budgets are set (#256).</summary>
    public Func<Team, (long wages, int count)>? PendingCommitments { get; init; }

    public Offseason(League league, SeasonOutcome outcome, Dictionary<int, PlayerSeasonStats> stats, Rng rng, DevelopmentConfig? devConfig = null)
    {
        _league = league; _outcome = outcome; _stats = stats; _rng = rng;
        _dev = new DevelopmentEngine(rng, devConfig);
        Season = league.Season;
        Date = new DateOnly(Season + 1, 7, 1);
        Report = new OffseasonReport { Season = Season };
    }

    /// <summary>Rebuild an in-progress offseason from saved state (development, retirements and lottery already applied).</summary>
    public static Offseason Restore(League league, Rng rng, OffseasonPhase phase, List<int> draftOrderTeamIds, List<int> pickOwnerTeamIds,
        List<Player> prospects, int nextPickIndex, Dictionary<int, List<Player>> expiring, List<DraftPick> picksMade, Func<int, Team?>? findTeam = null)
    {
        Team Find(int id) => findTeam?.Invoke(id) ?? league.TeamById(id);
        var outcome = new SeasonOutcome { Standings = new Standings(league) };
        // Run 185: the season's records, from the summary written when the summer began. Without them every club's last
        // win% read as .500 after a mid-summer load, so re-signing and free agency (which lean to winners) chose differently
        // than the career that saved.
        if (league.History.LastOrDefault(h => h.Season == league.Season) is { Records: { } records })
            foreach (var (id, w, l) in records)
                if (league.Teams.FirstOrDefault(t => t.Id == id) is { } t && outcome.Standings.Has(t))
                {
                    outcome.Standings[t].Wins = w;
                    outcome.Standings[t].Losses = l;
                }
        var o = new Offseason(league, outcome, new Dictionary<int, PlayerSeasonStats>(), rng)
        {
            Phase = phase,
            DraftOrder = draftOrderTeamIds.Select(Find).ToList(),
            PickOwners = pickOwnerTeamIds.Select(Find).ToList(),
            Prospects = prospects,
            NextPickIndex = nextPickIndex,
        };
        foreach (var kv in expiring) o.Expiring[kv.Key] = kv.Value;
        foreach (var t in league.Teams) o.Expiring.TryAdd(t.Id, new List<Player>());
        o.Report.Draft.AddRange(picksMade);
        return o;
    }

    /// <summary>Headless: every team is AI.</summary>
    public static OffseasonReport RunAll(League league, SeasonOutcome outcome, Dictionary<int, PlayerSeasonStats> stats, Rng rng,
                                         World.GameWorld? world = null, Engine.GameSimulator? worldSim = null)
    {
        var o = new Offseason(league, outcome, stats, rng);
        o.Begin();
        if (world != null) { world.BeginSummer(o.Season + 1, worldSim ?? new Engine.GameSimulator(), league.FreeAgents); World.WorldMarket.Attach(world, o, worldSim); }
        o.AiReSignAll();
        if (world != null) CollegeDraft.SetUp(o, league, world, rng);
        o.AdvanceToDraft();
        o.AutoDraftUntil(null);
        o.AdvanceToFreeAgency();
        if (world != null) World.WorldMarket.AiMoves(world, o, null);
        o.AiFreeAgency(null);
        o.Complete();
        return o.Report;
    }

    // ------------------------------------------------------------------------------------------
    // Phase 1: history, development, retirements, contract expiry, lottery
    // ------------------------------------------------------------------------------------------
    public void Begin()
    {
        if (Phase != OffseasonPhase.NotStarted) return;
        RecordHistory();
        var fin0 = _league.Finance;
        if (fin0.OpenMarket)
        {
            // The books close and owners set next season's budgets (decision #88). No draft rights on the open market.
            Budgets.Initialize(_league.Teams, 1, _rng);
            var champ = _outcome.Playoffs.Count > 0 ? _outcome.Playoffs.Last(x => !Postseason.IsThirdPlace(x.Round)).Series.Winner : null;
            Budgets.Summer(_league.Teams, 1, LastWinPct, t => t == champ, Season, RealWorld.RealWorldData.IsReal(_league), PendingCommitments);
            foreach (var p in _league.AllActivePlayers.Concat(_league.FreeAgents)) p.DraftRightsTeamId = null;
            _league.Picks.Clear();
        }

        foreach (var team in _league.Teams)
        {
            double quality = StaffEffects.TrainingQuality(team);
            foreach (var p in team.Roster.ToList())
            {
                double mpg = _stats.TryGetValue(p.Id, out var s) ? s.Mpg : 0;
                // Run 287 (S2): a week you set that leans toward one area tilts the players left on Balanced (#1370).
                Report.Development.Add(_dev.Develop(p, Date, mpg, quality + StaffEffects.TrainingQualityFor(team, p, Date) - StaffEffects.TrainingQuality(team), team.Training.FocusFor(p.Id)));
            }
        }
        foreach (var p in _league.FreeAgents.ToList())
            Report.Development.Add(_dev.Develop(p, Date, 0, 8));

        StaffOffseason();

        foreach (var team in _league.Teams)
        foreach (var p in team.Roster.ToList())
        {
            double mpg = _stats.TryGetValue(p.Id, out var s) ? s.Mpg : 0;
            if (_dev.ShouldRetire(p, Date, mpg, seasonsLeft: p.Contract is { Years: > 1 })) Retire(team, p);   // Years ticks down just below
        }
        ConsiderAllRetired(Season + HallWaitSeasons); // H247: last summer's unsigned and the world's retirees, before the class is called
        InductHallClass();
        foreach (var p in _league.FreeAgents.ToList())
        {
            if (_dev.ShouldRetire(p, Date, 0) || p.CurrentAbility < 60)
            {
                _league.FreeAgents.Remove(p);
                _league.Retired.Add(p);
                Report.Retired.Add(p);
            }
        }

        // Contracts tick down; expiring players wait for a decision.
        foreach (var team in _league.Teams)
        {
            bool extended = false;
            foreach (var p in team.Roster)
            {
                if (p.Contract == null) continue;
                // H229 (run 232): a real rookie-scale deal's extension starts as the rookie year ends.
                if (RealWorld.RealPlayers.RookieExtensionSalary(p, _league.Finance, Date) is { } extension)
                {
                    Report.RookieExtensions.Add((p, team, p.Contract.Salary, extension));
                    p.Contract.Salary = extension;
                    extended = true;
                }
                p.Contract.Years--;
            }
            // H355 (run 315): the budget was set from the rookie wage just above; the owner covers the extended deal.
            if (extended && fin0.OpenMarket) Budgets.CoverExtensions(team, 1, RealWorld.RealWorldData.IsReal(_league), PendingCommitments?.Invoke(team) ?? (0, 0));
            Expiring[team.Id] = team.Roster.Where(p => p.Contract == null || p.Contract.Years <= 0)
                .OrderByDescending(p => ContractMarket.Value(p, Date)).ToList();
        }

        if (fin0.OpenMarket)
        {
            // No draft (decision #80): this summer's college graduates join free agency (decision #90).
            DraftOrder = new List<Team>();
            PickOwners = new List<Team>();
            // College graduates join free agency from the world (decision #98); otherwise a generated class (decision #90).
            Prospects = _league.CollegeActive ? new List<Player>() : GenerateGraduates();
        }
        else
        {
            // Lottery and draft order.
            var reverse = _outcome.Standings.All().Select(r => r.Team).Reverse().ToList();
            var playoffTeams = _outcome.Playoffs.Where(x => x.Round.EndsWith("First Round"))
                .SelectMany(x => new[] { x.Series.Winner.Id, x.Series.Loser.Id }).ToHashSet();
            Report.Lottery = DraftLottery.Run(reverse, playoffTeams, _rng);
            DraftOrder = Report.Lottery.Order;
            ResolvePickOwners();
            Prospects = GenerateProspects();
        }

        Phase = OffseasonPhase.ReSigning;
    }

    /// <summary>Map each slot to the team that owns that original team's pick this year, applying protections.</summary>
    private void ResolvePickOwners()
    {
        int draftYear = Season + 1;
        PickOwners = new List<Team>();
        for (int round = 1; round <= 2; round++)
        for (int slot = 0; slot < DraftOrder.Count; slot++)
        {
            var original = DraftOrder[slot];
            var asset = _league.Picks.FirstOrDefault(p => p.Year == draftYear && p.Round == round && p.OriginalTeamId == original.Id);
            Team owner = original;
            if (asset != null)
            {
                if (asset.ProtectedTop > 0 && slot + 1 <= asset.ProtectedTop && asset.OwnerTeamId != original.Id)
                {
                    // Protection hits: original keeps this pick; the owner gets next year's same-round pick instead (rolls once).
                    var next = _league.Picks.FirstOrDefault(p => p.Year == draftYear + 1 && p.Round == round && p.OriginalTeamId == original.Id && p.OwnerTeamId == original.Id);
                    if (next != null) next.OwnerTeamId = asset.OwnerTeamId;
                    Report.ProtectionsTriggered.Add((asset, slot + 1));
                }
                else owner = _league.TeamById(asset.OwnerTeamId);
                _league.Picks.Remove(asset); // consumed
            }
            PickOwners.Add(owner);
        }
    }

    /// <summary>What an expiring player asks for from his current team (open market: his demand in contract talks).</summary>
    public long Ask(Player p) =>
        _league.Finance.OpenMarket && p.TeamId is { } tid && _league.Teams.FirstOrDefault(t => t.Id == tid) is { } team
            ? ContractTalks.Demand(p, team, Date, 1, _league.Finance, renewal: true).Wage
            : ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), _league.Finance);

    /// <summary>Payroll committed for next season (players under contract beyond this one).</summary>
    public long CommittedPayroll(Team team) => team.Roster.Where(x => x.Contract != null && x.Contract.Years > 0).Sum(x => x.Contract!.Salary);

    /// <summary>Rookie-scale money this team's first-round pick will cost, so re-signing leaves room for it.</summary>
    public long ReservedForDraft(Team team)
    {
        if (Phase != OffseasonPhase.ReSigning || _league.Finance.OpenMarket) return 0;
        long total = 0;
        for (int slot = 0; slot < DraftOrder.Count && slot < PickOwners.Count; slot++)
            if (PickOwners[slot] == team) total += Math.Max(_league.Finance.MinSalary, (long)(_league.Finance.RookieScaleFirstPick * Math.Pow(0.93, slot)));
        return total;
    }

    /// <summary>
    /// Can the team re-sign one of its own players at this salary? With the soft cap (Bird rights) it may go over the
    /// salary cap, up to the apron; with a hard cap it must stay under the cap. On the open market (the NBA has no salary cap,
    /// D81) the wage budget decides, and the club may go past it to keep one of its own players, up to what its finances can
    /// carry (<see cref="ContractRules.NbaMeans"/>), when <paramref name="p"/> is given.
    /// </summary>
    public bool CanAfford(Team team, long salary, Player? p = null) => _league.Finance.OpenMarket
        ? CommittedPayroll(team) + salary <= team.Money.WageBudget + (p == null ? 0 : ContractRules.NbaKeepAllowance(team, p))
        : CommittedPayroll(team) + ReservedForDraft(team) + salary <= _league.Finance.Apron;

    /// <summary>
    /// The most an AI front office will commit: contenders and teams keeping a star go up to the apron, everyone else
    /// stays under the luxury tax line. (With a hard cap, the cap.)
    /// </summary>
    public long AiPayrollLimit(Team team, bool star)
    {
        // H129/K47 (run 229): your sporting director answers to the summer's budget (a relegated club's is the league below's).
        if (team.Id == HumanTeamId && HumanBudgetCap is long cap) return Math.Min(cap, AiPayrollLimitFor(team, star));
        return AiPayrollLimitFor(team, star);
    }

    private long AiPayrollLimitFor(Team team, bool star)
    {
        var fin = _league.Finance;
        if (IsGoingUp(team)) return (long)((NewcomerBudget?.Invoke(team) ?? 0) * (team.Id == HumanTeamId ? 1 : NewcomerSpend));   // H804
        // Open market: the wage budget (a club stretches a little to keep a star).
        if (fin.OpenMarket) return (long)(team.Money.WageBudget * (star ? 1.05 : 1.0));
        if (!fin.SoftCap) return fin.HardCap;
        return star || LastWinPct(team) >= 0.55 ? fin.Apron : fin.TaxLine;
    }

    /// <summary>Re-sign an expiring player at his ask (Bird rights: allowed over the cap, up to the apron).</summary>
    public bool ReSign(Team team, Player p, int? years = null, long? wage = null)
    {
        if (!Expiring.TryGetValue(team.Id, out var list) || !list.Contains(p)) return false;
        long ask = wage ?? Ask(p);
        if (!CanAfford(team, ask, p)) return false;
        if (WontReSign(p)) return false;
        p.Contract = new Contract { Years = years ?? ContractMarket.ContractLength(p, Date, _rng), Salary = ask, StartSeason = Season + 1,
            RelegationRelease = ReleaseClause(team, p) };   // K1 (run 111)
        // D81 (H122 before): keeping his own player over the budget, the owner raises the budget to cover the deals (no-op if they fit).
        if (_league.Finance.OpenMarket) ContractRules.OwnerCovers(team, CommittedPayroll(team), Season + 1);
        list.Remove(p);
        Report.ReSigned.Add((p, team));
        return true;
    }

    /// <summary>A very unhappy player won't sign a new deal with the team that made him unhappy.</summary>
    public static bool WontReSign(Player p) => p.Morale < 25 || p.TradeRequested;

    public void Release(Team team, Player p)
    {
        if (!Expiring.TryGetValue(team.Id, out var list) || !list.Any(x => x.Id == p.Id)) return;
        // H28 (run 75): by id, not by reference. The fired career (seed 55, Brooklyn, v0.88.0) released a player whose
        // roster entry stayed behind ("ReSigning, roster 13 → FreeAgency, roster 13"), so he was in the pool and on the roster.
        team.Roster.RemoveAll(x => x.Id == p.Id);
        p.TeamId = null; p.Contract = null;
        // H28: a player listed twice (or released twice) joins the pool once.
        if (!_league.FreeAgents.Any(x => x.Id == p.Id)) _league.FreeAgents.Add(p);
        list.RemoveAll(x => x.Id == p.Id);
        Report.ToFreeAgency.Add((p, team));
    }

    /// <summary>Last season's win percentage (0.5 if unknown).</summary>
    public double LastWinPct(Team team) => IsGoingUp(team) ? NewcomerAppeal : _outcome.Standings[team] is { Games: > 0 } r ? r.WinPct : 0.5;

    /// <summary>
    /// AI re-signing. Best players are decided first, so cap room goes to them; teams all but always keep stars, and
    /// players are keener to stay on a winning team. (Without this, stars drained from contenders to the teams with
    /// the most cap room every summer and the league flattened out; balance audit, Nov 9.)
    /// </summary>
    public void AiReSign(Team team) => AiReSign(team, TooGoodToGoDown());

    /// <summary>K1 (run 573): the ability from which a player won't sign with a computer club that is going down: <see cref="RefusesDropMargin"/>
    /// above the top league's rotation bar. The league below can sign him later, if nobody in the top league does. Read once per step, before anyone moves.</summary>
    private double TooGoodToGoDown() => GoingDown == null ? double.MaxValue : World.UsaPyramid.RotationBar(_league.Teams) + RefusesDropMargin;
    /// <summary>K1 (run 573): how far above the top league's rotation bar that ability is: a man sure of his place there.</summary>
    public const double RefusesDropMargin = 10;
    private bool RefusesToGoDown(Team team, Player p, double line) => p.CurrentAbility >= line && team.Id != HumanTeamId && IsGoingDown(team);

    private void AiReSign(Team team, double line)
    {
        double winPct = LastWinPct(team);
        foreach (var p in Expiring[team.Id].OrderByDescending(x => ContractMarket.Value(x, Date)).ToList())
        {
            double value = ContractMarket.Value(p, Date);
            double wantToKeep = Math.Clamp((value - 72) / 50.0, 0.05, value >= 140 ? 0.98 : 0.95);
            double wantToStay = Math.Min(0.98, 0.6 + p.Hidden.Loyalty / 20.0 * 0.35 + (winPct >= 0.55 ? 0.15 : winPct >= 0.45 ? 0.05 : 0)
                                               + (People.Personalities.IsHomebody(p) ? People.Personalities.HomebodyStay : 0)) // W7b (run 253)
                                * Math.Clamp(0.55 + p.Morale / 130.0, 0.4, 1.0); // happy players stay
            long ask = Ask(p);
            bool withinBudget = CommittedPayroll(team) + ReservedForDraft(team) + ask <= AiPayrollLimit(team, star: value >= 140)
                                // D81: an AI club goes past its budget, up to its means, for the players it most wants to keep
                                // (a star, or its own young star); the rest stay within the budget.
                                + (_league.Finance.OpenMarket && (value >= 140 || ContractRules.IsYoungStar(p, Date)) ? ContractRules.NbaKeepAllowance(team, p) : 0);
            if (CanAfford(team, ask, p) && withinBudget && _rng.Chance(wantToKeep * wantToStay) && !RefusesToGoDown(team, p, line)) ReSign(team, p);
            else Release(team, p);
        }
    }

    public void AiReSignAll(int? exceptTeamId = null)
    {
        double line = TooGoodToGoDown();
        foreach (var team in _league.Teams) if (team.Id != exceptTeamId) AiReSign(team, line);
    }

    // ------------------------------------------------------------------------------------------
    // Phase 2: draft
    // ------------------------------------------------------------------------------------------
    public void AdvanceToDraft()
    {
        if (Phase != OffseasonPhase.ReSigning) return;
        // Anyone still undecided is released.
        foreach (var team in _league.Teams) foreach (var p in Expiring[team.Id].ToList()) Release(team, p);
        Phase = OffseasonPhase.Draft;
        // Open market: no draft (straight on to free agency, where the graduates are waiting), except Danny's college draft
        // in real careers (D40), which is made before free agency opens.
        if (_league.Finance.OpenMarket && !CollegeDraftOn) AdvanceToFreeAgency();
    }

    /// <summary>
    /// This summer's college graduates (decision #90): 22-year-olds (D80 A), mostly American, from a few ready-made players to
    /// many long shots. Until the college game exists (stage B) they are generated here.
    /// </summary>
    private List<Player> GenerateGraduates()
    {
        var gen = new PlayerGenerator(_rng, _league.NextPlayerId) { Names = NameBook.Of(_league.AllActivePlayers, _league.FreeAgents) };
        var grads = new List<Player>();
        var positions = Enum.GetValues<Position>();
        for (int i = 0; i < 70; i++)
        {
            double u = _rng.NextDouble();
            int ca = u < 0.06 ? _rng.Next(110, 128) : u < 0.32 ? _rng.Next(90, 110) : _rng.Next(60, 92);
            var p = gen.Generate(positions[_rng.Next(5)], ca, Hardwood.Core.College.CollegeWorld.GraduateAge, Date);
            // Same restraint as the old draft classes: a few future stars a year, not a flood (issue #9).
            p.PotentialAbility = Math.Clamp(p.PotentialAbility - _rng.Next(0, 9), p.CurrentAbility, 200);
            p.RookieSeason = Season + 1;
            grads.Add(p);
        }
        _league.NextPlayerId = gen.NextId;
        return grads.OrderByDescending(p => ContractMarket.Value(p, Date)).ToList();
    }

    private List<Player> GenerateProspects()
    {
        var gen = new PlayerGenerator(_rng, _league.NextPlayerId) { Names = NameBook.Of(_league.AllActivePlayers, _league.FreeAgents) };
        var prospects = new List<Player>();
        var positions = Enum.GetValues<Position>();
        for (int i = 0; i < 75; i++)
        {
            int age = _rng.Next(19, 23);
            double u = _rng.NextDouble();
            int ca = u < 0.05 ? _rng.Next(105, 125) : u < 0.30 ? _rng.Next(85, 105) : _rng.Next(55, 88);
            var p = gen.Generate(positions[_rng.Next(5)], ca, age, Date);
            // Prospects get the generator's potential less a little: the NABL also gains about ten players a summer from
            // overseas, so its own classes must hold fewer future stars or the league's talent creeps up (issue #9).
            // (A +0-25 potential bonus here gave ~6 future stars a class against ~3 the league can hold.)
            p.PotentialAbility = Math.Clamp(p.PotentialAbility - _rng.Next(0, 9), p.CurrentAbility, 200);
            p.RookieSeason = Season + 1;
            prospects.Add(p);
        }
        _league.NextPlayerId = gen.NextId;
        return prospects.OrderByDescending(p => ContractMarket.Value(p, Date)).ToList();
    }

    public double AiBoardScore(Team team, Player prospect) =>
        ContractMarket.Value(prospect, Date) + PositionNeed(team, prospect) * NeedWeight;
    internal const double NeedWeight = 4, PickNoise = 6;
    internal static int NeedFor(int count) => count <= 1 ? 2 : count == 2 ? 1 : 0;

    /// <summary>Run 365: everyone in this summer's draft, taken or not.</summary>
    public IEnumerable<Player> Pool() => Prospects.Concat(Report.Draft.Select(d => d.Player)).DistinctBy(p => p.Id);

    /// <summary>Run 365: the player a club's own board takes when its pick is made for it (the human's; null for the computer clubs).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Func<Team, Player?>? BoardPick { get; set; }

    /// <summary>Make the current pick for the team on the clock.</summary>
    public DraftPick MakePick(Player prospect)
    {
        if (Phase != OffseasonPhase.Draft || DraftComplete) throw new InvalidOperationException("No pick on the clock");
        if (!Prospects.Remove(prospect)) throw new InvalidOperationException("Prospect not available");
        var team = OnTheClock!;
        int round = CurrentRound;
        int overall = NextPickIndex + 1;
        var fin = _league.Finance;
        var pick = new DraftPick(round, overall, team, prospect, OriginalTeamAt(NextPickIndex));
        Report.Draft.Add(pick);
        prospect.Draft = new DraftRecord(Date.Year, round, overall);
        if (fin.OpenMarket)
        {
            // D40: a drafted graduate signs at his market wage for three years (the club holds an option on the last). A tier-2
            // club drafts as next season's NBA club: its promotion clause doubles the deal when it goes up (#357), so the deal
            // starts at half.
            long salary = Math.Max(fin.MinSalary, ContractMarket.MarketSalary(prospect.CurrentAbility, prospect.Age(Date), fin));
            bool below = !_league.Teams.Contains(team);
            if (below) salary = Math.Max(fin.MinSalary / 2, salary / 2);
            // Run 358: outside the NBA every deal has a buyout clause; this one used to get it only from a reload, and without
            // one an NBA club could take the pick for nothing in free agency.
            prospect.Contract = new Contract { Years = 3, Salary = salary, StartSeason = Season + 1, TeamOption = true, Buyout = below ? World.GameWorld.BuyoutFor(prospect, salary, 3, Date) : 0 };
            prospect.TeamId = team.Id;
            team.Roster.Add(prospect);
            FundPick(team, salary);
        }
        else if (round == 1)
        {
            long salary = (long)(fin.RookieScaleFirstPick * Math.Pow(0.93, overall - 1));
            prospect.Contract = new Contract { Years = 4, Salary = Math.Max(salary, fin.MinSalary), StartSeason = Season + 1, TeamOption = true };
            prospect.TeamId = team.Id;
            team.Roster.Add(prospect);
        }
        else
        {
            // Second-round picks are unguaranteed: they go to the pool and must earn a deal in free agency.
            _league.FreeAgents.Add(prospect);
        }
        NextPickIndex++;
        return pick;
    }

    /// <summary>
    /// Review #12, Top fix 2 (run 42): a pick is compulsory, so the owner funds it. The wage budget grows by the rookie's
    /// wage when the summer budget is already set (the draft comes after it), so a drafted rookie never leaves the club
    /// over budget (the real strong career carried one 2% over for 16 weeks of 2028).
    /// Only your club: the computer clubs don't answer to a wage goal, and extra room there bought another free agent and
    /// pushed the drafted rookie off the roster at the roster-max trim (caught by `CollegeDraftTests`).
    /// </summary>
    private void FundPick(Team team, long salary)
    {
        if (team.Id == HumanTeamId && team.Money.Ready) team.Money.WageBudget += salary;
    }

    public DraftPick AutoPick()
    {
        var team = OnTheClock ?? throw new InvalidOperationException("Draft complete");
        var best = Prospects.OrderByDescending(p => AiBoardScore(team, p) + _rng.NextGaussian(0, PickNoise)).First();
        // Run 365: your scouts take the top of your board, as the Draft page says (the draws above are made either way).
        return MakePick(BoardPick?.Invoke(team) is { } mine && Prospects.Contains(mine) ? mine : best);
    }

    /// <summary>Run AI picks until the given team is on the clock (or the draft ends). Null = run everything.</summary>
    public void AutoDraftUntil(int? humanTeamId)
    {
        while (!DraftComplete && OnTheClock!.Id != humanTeamId) AutoPick();
    }

    // ------------------------------------------------------------------------------------------
    // Phase 3: free agency
    // ------------------------------------------------------------------------------------------
    public void AdvanceToFreeAgency()
    {
        if (Phase != OffseasonPhase.Draft) return;
        AutoDraftUntil(null);
        // Undrafted prospects try their luck in free agency.
        _league.FreeAgents.AddRange(Prospects);
        Prospects = new List<Player>();
        Phase = OffseasonPhase.FreeAgency;
    }

    /// <summary>Cap room: how far the payroll is under the salary cap.</summary>
    public long Room(Team team) => IsGoingUp(team) ? AiPayrollLimit(team, star: false) - Bill(team) : _league.Finance.OpenMarket ? Budgets.Room(team) : _league.Finance.SalaryCap - ContractMarket.Payroll(team);

    /// <summary>Teams that have used their mid-level exception this offseason.</summary>
    public HashSet<int> MidLevelUsed { get; } = new();

    /// <summary>
    /// How a team could sign a free agent asking <paramref name="ask"/>: with cap room; with the mid-level exception
    /// (soft cap, once per offseason, up to the apron); or on a minimum deal (players asking up to twice the minimum
    /// accept one; a team below the roster minimum may always add one). Returns the route and the salary.
    /// </summary>
    public (SigningRoute Route, long Salary) SigningOption(Team team, long ask)
    {
        var fin = _league.Finance;
        long payroll = Bill(team);
        if (fin.OpenMarket)
        {
            if (ask <= Room(team)) return (SigningRoute.Budget, ask);
            // A club short of players may always add a minimum deal.
            if (ask <= fin.MinSalary * 2 && Men(team) < fin.RosterMin) return (SigningRoute.Minimum, fin.MinSalary);
            return (SigningRoute.None, 0);
        }
        if (ask <= Room(team)) return (SigningRoute.CapRoom, ask);
        if (fin.SoftCap && !MidLevelUsed.Contains(team.Id) && ask <= fin.MidLevel && payroll + ask <= fin.Apron) return (SigningRoute.MidLevel, ask);
        bool mustFill = team.Roster.Count < fin.RosterMin;
        if (ask <= fin.MinSalary * 2 && (mustFill || (fin.SoftCap && payroll + fin.MinSalary <= fin.Apron))) return (SigningRoute.Minimum, fin.MinSalary);
        return (SigningRoute.None, 0);
    }

    /// <summary>Sign a free agent at market salary, using cap room, the mid-level exception or a minimum deal.</summary>
    public bool SignFreeAgent(Team team, Player p, int? years = null, long? wage = null)
    {
        if (!_league.FreeAgents.Contains(p) || Men(team) >= _league.Finance.RosterMax) return false;
        if (p.DraftRightsTeamId is { } rights && rights != team.Id) return false; // another team holds his draft rights
        if (team.Id == HumanTeamId && BarredFromHuman?.Invoke(p) == true) return false;   // H338 (run 407)
        var fin = _league.Finance;
        long ask = wage ?? ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), fin);
        var (route, salary) = SigningOption(team, ask);
        if (route == SigningRoute.None) return false;
        if (route == SigningRoute.MidLevel) MidLevelUsed.Add(team.Id);

        p.Contract = new Contract { Years = years ?? ContractMarket.ContractLength(p, Date, _rng), Salary = (long)(salary / RaiseOf(team)), StartSeason = Season + 1,
            RelegationRelease = ReleaseClause(team, p) };   // K1 (run 111)
        p.TeamId = team.Id;
        p.DraftRightsTeamId = null;
        team.Roster.Add(p);
        _league.FreeAgents.Remove(p);
        Report.FreeAgentSignings.Add((p, team, salary, p.Contract.Years));
        return true;
    }

    public void Waive(Team team, Player p)
    {
        if (!team.Roster.Remove(p)) return;
        p.TeamId = null; p.Contract = null;
        _league.FreeAgents.Add(p);
        Report.Waived.Add((p, team));
    }

    /// <summary>An AI club signs a free agent only if it fits the cap and (except minimum deals) its budget, as in AI free agency.</summary>
    public bool AiSignIfAffordable(Team team, Player p)
    {
        long ask = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), _league.Finance);
        var (route, salary) = SigningOption(team, ask);
        if (route == SigningRoute.None || route != SigningRoute.Minimum && Bill(team) + salary > AiPayrollLimit(team, false)) return false;
        return SignFreeAgent(team, p);
    }

    /// <summary>AI teams fill their rosters; the human team (if any) is skipped.</summary>
    public void AiFreeAgency(int? humanTeamId)
    {
        var fin = _league.Finance;
        double line = TooGoodToGoDown();   // K1 (run 573)
        // Would this AI team make this signing? It must be possible, and (except minimum deals) within its budget.
        bool AiCan(Team t, long ask, bool star)
        {
            var (route, salary) = SigningOption(t, ask);
            return route != SigningRoute.None && (route == SigningRoute.Minimum || Bill(t) + salary <= AiPayrollLimit(t, star));
        }
        // The best free agents choose where to go: among teams that can pay them, they lean toward winners.
        foreach (var p in _league.FreeAgents.Where(p => ContractMarket.Value(p, Date) >= 120).OrderByDescending(p => ContractMarket.Value(p, Date)).ToList())
        {
            long ask = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), fin);
            var choice = Shoppers(humanTeamId)
                .Where(t => HasPlace(t, p) && AiCan(t, AskOf(t, p, ask), star: false) && SigningOption(t, AskOf(t, p, ask)).Route != SigningRoute.Minimum
                            && !(ContractMarket.IsPrime(p, Date) && IsGoingDown(t)) && !RefusesToGoDown(t, p, line))   // run 338: a prime player doesn't join a club going down
                .OrderByDescending(t => LastWinPct(t) + _rng.NextDouble() * 0.35 + PositionNeed(t, p) * 0.05 + Pull(t, p))
                .FirstOrDefault();
            if (choice != null && MakePlace(choice, p)) SignFreeAgent(choice, p, wage: AskOf(choice, p, ask));
        }
        for (int round = 0; round < 6; round++)
        {
            var teams = Shoppers(humanTeamId).Where(t => Men(t) < fin.RosterMax)
                .OrderBy(Men).ThenByDescending(Room).ToList();
            bool any = false;
            foreach (var team in teams)
            {
                var pick = _league.FreeAgents
                    .Select(p => (p, ask: AskOf(team, p, ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), fin))))
                    .Where(x => !RefusesToGoDown(team, x.p, line) && AiCan(team, x.ask, star: false))
                    .OrderByDescending(x => ContractMarket.Value(x.p, Date) + PositionNeed(team, x.p) * 5)
                    .FirstOrDefault();
                if (pick.p == null) continue;
                if (SignFreeAgent(team, pick.p, wage: pick.ask)) any = true;
            }
            if (!any) break;
        }
    }

    /// <summary>The least share of his ask an unsigned NBA veteran takes to stay (K1 part 2).</summary>
    public const double SettleShare = 0.4;

    /// <summary>
    /// K1 part 2 (run 121): at the end of free agency, real players of NBA calibre who are still unsigned (mostly NBA
    /// players whose deals ran out) take what a club can still pay (its wage room, at least <see cref="SettleShare"/> of the ask) on a one- or
    /// two-year deal, rather than leave for scraps abroad (Miles Bridges, CA 135, signed in Korea for $1.33M; run 119).
    /// Open market only. A club over its budget doesn't sign him, so no star stays for the minimum.
    /// </summary>
    public void AiSettle(int? humanTeamId)
    {
        var fin = _league.Finance;
        if (!fin.OpenMarket) return;
        SettlePrime(humanTeamId);
        double line = TooGoodToGoDown();   // K1 (run 573): nor does he settle at a club going down
        // Real players only: they are the ones K1 counts, and they are finite, so the league can't pile up talent over a long
        // career (letting every made-up free agent settle too lifted the audit's NBA top-13 from 114.4 to 118.3 over ten
        // seasons; the world's leagues are where the rest go, the made-up stars SettlePrime has just signed apart). Every unsigned one of NBA calibre, not only this summer's:
        // the report isn't saved, so a reload mid-summer would otherwise change who stays.
        // U4 (run 483, K1 + H320): a veteran still good enough to start (VeteranFloorLine) settles up to SettleOldestAge, as
        // real NBA clubs keep their old starters on one-year deals; before, every real player over 34 left the league at
        // the end of his deal, and the best of them were the tier-4 and tier-5 bargains H320 found (Lillard, Holiday, LeVert).
        var leaving = _league.FreeAgents.Where(p => p.CurrentAbility >= SettleCalibre && p.DraftRightsTeamId == null
                                                   && (p.Age(Date) <= 34 || p.CurrentAbility >= VeteranFloorLine && p.Age(Date) <= SettleOldestAge)
                                                   && RealWorld.RealNames.IsRealPlayer(p.Name))
            .OrderByDescending(p => ContractMarket.Value(p, Date)).ThenBy(p => p.Id).ToList();
        foreach (var p in leaving)
        {
            long ask = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), fin);
            long floor = Math.Max(fin.MinSalary, (long)Math.Round(ask * SettleShare / 10_000) * 10_000);
            var offers = Shoppers(humanTeamId)
                .Where(t => Men(t) < fin.RosterMax && !RefusesToGoDown(t, p, line))
                .Select(t => (t, wage: Math.Min(ask, Math.Min(Room(t), AiPayrollLimit(t, star: false) - Bill(t)))))
                .Where(x => x.wage >= floor)
                .ToList();
            // A rotation player (not a star) takes a veteran's minimum for one season from a club with a spot, if it keeps
            // the club within 3% of its budget. Stars (above SettleMinimumCap) don't play for the minimum.
            bool minimum = false;
            if (offers.Count == 0 && p.CurrentAbility <= SettleMinimumCap)
            {
                offers = _league.Teams
                    .Where(t => t.Id != humanTeamId && t.Roster.Count < fin.RosterMax && !RefusesToGoDown(t, p, line)
                                && ContractMarket.Payroll(t) + fin.MinSalary <= AiPayrollLimit(t, star: false) * 1.03)
                    .Select(t => (t, wage: fin.MinSalary)).ToList();
                minimum = true;
            }
            if (offers.Count == 0) continue;
            var (team, wage) = offers.OrderByDescending(x => LastWinPct(x.t) + _rng.NextDouble() * 0.35 + PositionNeed(x.t, p) * 0.05 + Pull(x.t, p)).First();
            // H315 (run 449): a starter-level veteran (VeteranFloorLine and up) doesn't play a season for the minimum: the
            // club that would have signed him at it pays the settle floor for one season instead, and the owner covers it,
            // as SettlePrime does. This player's club and draw are as before (later players see that club's higher payroll).
            // Review (#530): an owner in debt funds nothing (Budgets.OwnerFunds), so then he takes the minimum as before
            // rather than leave the league.
            if (minimum && p.CurrentAbility >= VeteranFloorLine)
            {
                ContractRules.OwnerCovers(team, ContractMarket.Payroll(team) + floor, Season + 1);
                if (SignFreeAgent(team, p, 1, floor) || SignAtMinimum(team, p)) Report.Settled.Add((p, team, p.Contract!.Salary));
                continue;
            }
            wage = Math.Max(fin.MinSalary, wage / 10_000 * 10_000);
            if (minimum ? SignAtMinimum(team, p) : SignFreeAgent(team, p, p.Age(Date) >= 30 ? 1 : 2, wage)) Report.Settled.Add((p, team, wage));
        }
    }

    /// <summary>
    /// Run 338 (danny-nba-top-league-dec5): no player in his prime of top-league calibre (<see cref="ContractMarket.IsPrime"/>,
    /// real or made-up) leaves the summer unsigned or for a lower tier or a club abroad. Measured on seed 2026 over three
    /// summers: Ingram (147), Zion (154), Avdija (154) and Jarrett Allen (144) unsigned on opening night, Quickley (142) at a
    /// G League club for $2.55M, Hartenstein (141) in Japan: no club had wage room, and <see cref="AiSettle"/> wanted 40% of
    /// his ask from the room alone and let a star (above <see cref="SettleMinimumCap"/>) go rather than take the minimum.
    /// Now, best first, every computer club with a roster place (or a minimum-deal bench player well below him to waive)
    /// bids what its room and its means (<see cref="ContractRules.NbaMeans"/>, as for keeping its own) can carry, up to his
    /// ask; he takes the best of them at <see cref="SettleShare"/> of his ask or more, and the owner raises the budget to
    /// cover it. If no club's means reach that, the club with the most to spare signs him at that share anyway: an owner
    /// doesn't let a prime player of that level go to a lower league. Never a club going down this summer (whose new deals
    /// carry no release clause, H404). Draws one random number per player who signs.
    /// H1025 (run 590): a star past his prime (<see cref="ContractMarket.IsStarVeteran"/>) is signed the same way, for one season.
    /// </summary>
    private void SettlePrime(int? humanTeamId)
    {
        var fin = _league.Finance;
        var prime = _league.FreeAgents.Where(p => (ContractMarket.IsPrime(p, Date) || ContractMarket.IsStarVeteran(p, Date)) && p.DraftRightsTeamId == null)
            .OrderByDescending(p => ContractMarket.Value(p, Date)).ThenBy(p => p.Id).ToList();
        foreach (var p in prime)
        {
            long ask = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(Date), fin);
            long floor = Math.Max(fin.MinSalary, (long)Math.Round(ask * SettleShare / 10_000) * 10_000);
            var clubs = Shoppers(humanTeamId).Where(t => !IsGoingDown(t) && (Men(t) < fin.RosterMax || BenchToWaive(t, p) != null)).ToList();
            if (clubs.All(IsGoingUp)) continue;
            long Spare(Team t) => IsGoingUp(t) ? Math.Max(0, Room(t)) : Math.Max(Math.Max(0, Room(t)), Math.Max(ContractRules.NbaMeans(t), t.Money.WageBudget) - ContractMarket.Payroll(t));
            var offers = clubs.Select(t => (t, wage: Math.Min(ask, Spare(t)))).Where(x => x.wage >= floor).ToList();
            var (team, wage) = offers.Count > 0
                ? offers.OrderByDescending(x => LastWinPct(x.t) + _rng.NextDouble() * 0.35 + PositionNeed(x.t, p) * 0.05 + x.wage / (double)ask * 0.2 + Pull(x.t, p)).First()
                : (clubs.Where(t => !IsGoingUp(t)).OrderByDescending(t => t.Money.Balance >= 0).ThenByDescending(Spare).ThenBy(t => t.Id).First(), floor);   // review of #719: an owner in debt funds nothing (Budgets.OwnerFunds), so the deal would fail
            if (offers.Count == 0) _rng.NextDouble();   // one draw per signing either way
            wage = Math.Max(fin.MinSalary, wage / 10_000 * 10_000);
            // Review (run 338): the owner raises the budget before the deal (SignFreeAgent's open-market route needs the wage
            // room), and the bench player goes only once the deal is certain. Lauri Markkanen (CA 137, seed 31) had stayed
            // unsigned when the offer above the club's room was refused.
            if (Men(team) >= fin.RosterMax)
            {
                if (BenchToWaive(team, p) is not { } cut) continue;
                Waive(team, cut);
            }
            if (!IsGoingUp(team)) ContractRules.OwnerCovers(team, ContractMarket.Payroll(team) + wage, Season + 1);   // H804: a newcomer bids only what it has
            if (!SignFreeAgent(team, p, p.Age(Date) > ContractMarket.PrimeAge ? 1 : p.Age(Date) >= 28 ? 2 : 3, wage)) continue;
            Report.Settled.Add((p, team, wage));
        }
    }

    /// <summary>Run 338: the bench player a full club would let go to sign <paramref name="p"/>: its weakest on a minimum-level
    /// deal (up to twice the minimum), at least 20 below him, never a player in his prime.</summary>
    internal Player? BenchToWaive(Team team, Player p)
    {
        var fin = _league.Finance;
        return team.Roster.Where(x => !(IsGoingUp(team) && x.Draft != null && x.RookieSeason >= Season + 1)   // H804: nor the man it has just drafted (run 48's rule)
                                      && (x.Contract?.Salary ?? 0) <= fin.MinSalary * 2 && x.CurrentAbility <= p.CurrentAbility - 20 && !ContractMarket.IsPrime(x, Date))
            .OrderBy(x => ContractMarket.Value(x, Date)).ThenBy(x => x.Id).FirstOrDefault();
    }

    /// <summary>The best player who takes a veteran's minimum to stay (K1 part 2): rotation players, not stars.</summary>
    public const int SettleMinimumCap = 135;

    /// <summary>H315 (run 449): from this ability a veteran who settles with no club's room is paid <see cref="SettleShare"/> of
    /// his ask for one season (the owner covering it), not the minimum. About an NBA starter: Duncan Robinson (CA 130–132 at
    /// 33) signed for $1.2M in two of three worlds.</summary>
    public const int VeteranFloorLine = 120;

    /// <summary>A one-year minimum deal outside the usual routes (the club is over its budget by at most 3%).</summary>
    private bool SignAtMinimum(Team team, Player p)
    {
        if (!_league.FreeAgents.Contains(p) || team.Roster.Count >= _league.Finance.RosterMax) return false;
        long salary = _league.Finance.MinSalary;
        p.Contract = new Contract { Years = 1, Salary = salary, StartSeason = Season + 1, RelegationRelease = ReleaseClause(team, p) };
        p.TeamId = team.Id;
        p.DraftRightsTeamId = null;
        team.Roster.Add(p);
        _league.FreeAgents.Remove(p);
        Report.FreeAgentSignings.Add((p, team, salary, 1));
        return true;
    }

    /// <summary>U4 (run 483): the oldest veteran who settles in the top league, if he is still at <see cref="VeteranFloorLine"/>.</summary>
    public const int SettleOldestAge = 38;

    /// <summary>Who settles: NBA rotation players and up (the audit's NBA top-13 average is about 110).</summary>
    public const int SettleCalibre = 115;

    // ------------------------------------------------------------------------------------------
    // Phase 4: compliance and roll the calendar
    // ------------------------------------------------------------------------------------------
    public void Complete()
    {
        if (Phase == OffseasonPhase.Complete) return;
        if (Phase < OffseasonPhase.FreeAgency) { AdvanceToDraft(); AdvanceToFreeAgency(); }
        var fin = _league.Finance;

        // Every team, human included, must be legal: trim over the roster max, get under the apron (the cap itself
        // under a hard cap), reach the minimum.
        foreach (var team in _league.Teams)
        {
            if (fin.OpenMarket)
            {
                // Open market: only the roster limit is enforced; a club over its budget pays for it from its balance.
                while (team.Roster.Count > fin.RosterMax) Waive(team, team.Roster.OrderBy(p => ContractMarket.Value(p, Date)).First());
                continue;
            }
            while (team.Roster.Count > fin.RosterMax ||
                   (ContractMarket.Payroll(team) > fin.Apron && team.Roster.Count > fin.RosterMin))
            {
                var cut = ContractMarket.Payroll(team) > fin.Apron
                    ? team.Roster.OrderBy(p => ContractMarket.Value(p, Date) - (p.Contract?.Salary ?? 0) / 1e6 * 1.5).First()
                    : team.Roster.OrderBy(p => ContractMarket.Value(p, Date)).First();
                Waive(team, cut);
            }

            // Leave room for the minimum signings still needed to reach the roster minimum: those may take a team
            // over the apron (the cap, under a hard cap) by at most two minimum deals. If they would go further,
            // release the worst-value contract (an expensive player replaced by a minimum deal lowers the payroll).
            long allowance = fin.Apron + fin.MinSalary * 2;
            while (ContractMarket.Payroll(team) + Math.Max(0, fin.RosterMin - team.Roster.Count) * fin.MinSalary > allowance)
            {
                var cut = team.Roster.Where(p => (p.Contract?.Salary ?? 0) > fin.MinSalary)
                    .OrderBy(p => ContractMarket.Value(p, Date) - (p.Contract?.Salary ?? 0) / 1e6 * 1.5).FirstOrDefault();
                if (cut == null) break;
                Waive(team, cut);
            }
        }
        // K46 (run 229, Danny's Nov 27 decision): your club goes through the computer's free agency only when you handed the
        // end-of-summer signings to your sporting director (DelegateSignings); otherwise the game signs nobody for you. The
        // session holds "Start new season" while your roster is short (GameSession.SeasonStartHold), so the minimum fill below
        // reaches your club only from a caller that skips that hold, and then only one-year minimum deals, which the session
        // names in the inbox.
        int signedBefore = Report.FreeAgentSignings.Count, hiredBefore = Report.StaffHired.Count;
        AiFreeAgency(DelegateSignings ? null : HumanTeamId);
        AiSettle(HumanTeamId);
        // Every club reaches the roster minimum before opening night (review #10: a promoted club opened with 10; #358): the
        // players still unsigned who'd take the minimum take a one-year minimum deal (H288, run 272: it took the best by value,
        // so a star nobody could afford filled a short roster for $1.2M; now he's the last name on the list).
        int MinFor(Team t) => t.Id == HumanTeamId && HumanRosterMin is int hm ? hm : fin.RosterMin;
        foreach (var team in _league.Teams.Where(t => t.Roster.Count < MinFor(t)))
            foreach (var p in ContractMarket.MinimumFillOrder(_league.FreeAgents.Where(p => p.DraftRightsTeamId == null || p.DraftRightsTeamId == team.Id), Date, fin))
            {
                if (team.Roster.Count >= MinFor(team)) break;
                SignFreeAgent(team, p, 1, fin.MinSalary);
            }
        // H56 (run 88): your sporting director's end-of-summer signings (the last of them a minimum deal that may go over
        // the budget to reach the roster minimum) are the owner's to fund, as run 87 did abroad (GameWorld) and for your own
        // minimum offers. The Spurs opened 2027-28 at $172.93M on $171.90M (nba-real-strong, seed 31) without it.
        if (fin.OpenMarket && HumanTeamId is int hid && _league.Teams.FirstOrDefault(t => t.Id == hid) is { } human)
        {
            Budgets.OwnerFunds(human, ContractMarket.Payroll(human));
            Budgets.KeepInjuryRoom(human, fin.MinSalary);   // H354 (run 446): room for one injury signing, once a season
        }
        AiHireStaff(DelegateStaff ? null : HumanTeamId);
        if (HumanTeamId is int me)
        {
            HumanSummerSignings = Report.FreeAgentSignings.Skip(signedBefore).Where(x => x.team.Id == me).ToList();
            HumanSummerHires = Report.StaffHired.Skip(hiredBefore).Where(x => x.team.Id == me).Select(x => x.staff).ToList();
        }

        // The rest of the world signs from the pool before the leftovers retire (decision #41).
        BeforeFreeAgentCleanup?.Invoke(this);

        // K13 (run 133, critic review #18): this summer's college graduates good enough to have started in college (CA 72+)
        // don't retire at 22 when no club took them in their first summer. They stay on the market a year (clubs at home and
        // abroad look at them again next summer); the rest leave pro basketball as before.
        bool Waiting(Player p) => p.RookieSeason == Season + 1 && p.Age(Date) <= 23 && p.CurrentAbility >= GraduateFloor;
        foreach (var p in _league.FreeAgents.ToList())
        {
            if (Waiting(p)) continue;
            if (p.CurrentAbility < 80 || p.Age(Date) >= 35) { _league.FreeAgents.Remove(p); _league.Retired.Add(p); Report.LeftUnsigned.Add(p); }
        }
        foreach (var p in _league.FreeAgents.Where(p => !Waiting(p)).OrderByDescending(p => ContractMarket.Value(p, Date)).Skip(90).ToList())
        {
            _league.FreeAgents.Remove(p); _league.Retired.Add(p); Report.LeftUnsigned.Add(p);
        }

        ConsiderAllRetired(Season + 1 + HallWaitSeasons); // H247: this summer's retired free agents and the unsigned

        // Injuries heal over the summer unless they run past opening night.
        foreach (var p in _league.AllActivePlayers)
            if (p.Injury != null && p.Injury.ReturnDate <= new DateOnly(Season + 1, 10, 15)) p.Injury = null;

        // New season, fresh start: moods settle and trade requests lapse (unhappy players have had their chance to leave).
        People.PeopleEngine.Summer(_league);
        _league.Season = Season + 1;
        if (!fin.OpenMarket) _league.EnsurePicks();
        Phase = OffseasonPhase.Complete;
    }

    // ------------------------------------------------------------------------------------------
    public SeasonSummary? Summary { get; private set; }

    /// <summary>Runs at the end of free agency, before unsigned players retire: overseas clubs sign from the pool here.</summary>
    public Action<Offseason>? BeforeFreeAgentCleanup { get; set; }

    /// <summary>K13 (run 133): the ability from which an unsigned new graduate waits a year on the market rather than leaving the game.</summary>
    public const int GraduateFloor = 72;
    public League League => _league;

    /// <summary>Finals MVP: the champions' best man across the Finals games (points, rebounds and assists weighed), or null
    /// without box scores. Run 525: shared with the Finals board, so both name the same man.</summary>
    public static int? FinalsMvpOf(IEnumerable<Engine.GameResult> games, Team champion)
    {
        var best = games.SelectMany(g => new[] { g.Home, g.Away }).Where(b => b.Team == champion).SelectMany(b => b.Lines)
            .GroupBy(l => l.Player.Id).Select(g => (id: g.Key, score: g.Sum(l => l.Points + l.Rebounds * 0.7 + l.Assists * 0.9)))
            .OrderByDescending(x => x.score).FirstOrDefault();
        return best.id != 0 ? best.id : null;
    }

    private void RecordHistory()
    {
        var finals = _outcome.Playoffs.Last(x => !Postseason.IsThirdPlace(x.Round)).Series;
        var scoring = _stats.Values.Where(s => s.Games >= 50).OrderByDescending(s => s.Ppg).FirstOrDefault();
        var awards = new AwardsEngine(_league, _outcome.Standings, _stats, _rng).EndOfSeason(_league.Season, _outcome.Midseason);

        int? finalsMvp = FinalsMvpOf(finals.Games, finals.Winner);

        Summary = new SeasonSummary
        {
            Season = _league.Season,
            ChampionTeamId = finals.Winner.Id,
            RunnerUpTeamId = finals.Loser.Id,
            // H33 (run 82): in table order (win %, then point difference), so the summer's relegation breaks ties as Standings shows them.
            Records = _outcome.Standings.All().Where(r => _league.Teams.Contains(r.Team)).Select(r => (r.Team.Id, r.Wins, r.Losses)).ToList(),
            ScoringLeaderPlayerId = scoring?.PlayerId,
            MvpPlayerId = awards.Mvp,
            FinalsMvpPlayerId = finalsMvp,
            Awards = awards,
        };
        awards.ThirdPlaceWinnerId = _outcome.ThirdPlaceWinner?.Id;
        _league.History.Add(Summary);
        AccumulateCareers(Summary);
    }

    private void AccumulateCareers(SeasonSummary summary)
    {
        foreach (var s in _stats.Values)
        {
            if (!_league.Careers.TryGetValue(s.PlayerId, out var c)) _league.Careers[s.PlayerId] = c = new CareerTotals { PlayerId = s.PlayerId };
            c.Seasons++; c.Games += s.Games; c.Points += s.Points; c.Rebounds += s.OReb + s.DReb; c.Assists += s.Assists;
            c.Steals += s.Steals; c.Blocks += s.Blocks; c.Minutes += s.Minutes;
            c.GamesByTeam[s.TeamId] = c.GamesByTeam.GetValueOrDefault(s.TeamId) + s.Games;
        }
        var a = summary.Awards!;
        void Bump(int? id, Action<CareerTotals> act) { if (id is { } i && _league.Careers.TryGetValue(i, out var c)) act(c); }
        Bump(a.Mvp, c => c.Mvps++); Bump(a.Dpoy, c => c.Dpoys++); Bump(a.Roy, c => c.Roys++); Bump(a.SixthMan, c => c.SixthMen++);
        Bump(summary.FinalsMvpPlayerId, c => c.FinalsMvps++);
        foreach (var id in a.AllLeague.SelectMany(t => t)) Bump(id, c => c.AllLeague++);
        foreach (var id in a.AllStarsEast.Concat(a.AllStarsWest)) Bump(id, c => c.AllStars++);
        var champ = _league.TeamById(summary.ChampionTeamId);
        foreach (var p in champ.Roster) Bump(p.Id, c => c.Titles++);
    }

    public const double HallLine = 60;
    public double HallOfFameThreshold { get; set; } = HallLine;

    /// <summary>Staff contracts tick down; AI teams re-sign good staff or hire from the market; retirements and new faces.</summary>
    private void StaffOffseason()
    {
        var gen = new Generation.StaffGenerator(_rng);
        foreach (var team in _league.Teams)
        {
            foreach (var st in team.Staff.ToList())
            {
                st.ContractYears--;
                if (st.ContractYears > 0) continue;
                if (team.Id == HumanTeamId)
                {
                    // Not extended during the season: he moves on.
                    team.Staff.Remove(st); st.TeamId = null; _league.FreeStaff.Add(st); Report.StaffLeft.Add(st);
                    continue;
                }
                bool keep = st.KeyAttribute >= 10 && _rng.Chance(0.75);
                if (keep) { st.ContractYears = _rng.Next(1, 4); st.Salary = Generation.StaffGenerator.SalaryFor(st); }
                else { team.Staff.Remove(st); st.TeamId = null; _league.FreeStaff.Add(st); Report.StaffReleased.Add((st, team)); }
            }
        }
        // Old staff retire; the market gets fresh candidates.
        foreach (var st in _league.FreeStaff.ToList())
            if (st.Age(Date) >= 65 || _rng.Chance(0.15)) _league.FreeStaff.Remove(st);
        for (int i = 0; i < 12; i++)
            _league.FreeStaff.Add(gen.Generate(_league, Enum.GetValues<StaffRole>()[_rng.Next(5)], Date, (int)Math.Round(Math.Clamp(_rng.NextGaussian(10, 3), 3, 18))));
    }

    /// <summary>AI teams fill empty staff roles with the best available; the human team is left alone.</summary>
    public void AiHireStaff(int? humanTeamId)
    {
        foreach (var team in _league.Teams.Where(t => t.Id != humanTeamId))
        foreach (var role in Enum.GetValues<StaffRole>())
        {
            if (team.Staff.Any(s => s.Role == role)) continue;
            // Run 459 (review): your general manager doesn't hire a man who ended the talks with you this season.
            var best = _league.FreeStaff.Where(s => s.Role == role && !(team.Id == HumanTeamId && _league.StaffTalksOff.Bars(s.Id, team.Id, _league.Season)))
                .OrderByDescending(s => s.KeyAttribute).FirstOrDefault();
            if (best == null) continue;
            Hire(team, best);
        }
    }

    public void Hire(Team team, Staff st)
    {
        if (!_league.FreeStaff.Remove(st)) return;
        var existing = team.Staff.FirstOrDefault(s => s.Role == st.Role);
        if (existing != null) Fire(team, existing);
        st.TeamId = team.Id;
        st.ContractYears = Math.Max(1, st.ContractYears);
        team.Staff.Add(st);
        Report.StaffHired.Add((st, team));
    }

    public void Fire(Team team, Staff st)
    {
        if (!team.Staff.Remove(st)) return;
        st.TeamId = null;
        _league.FreeStaff.Add(st);
        Report.StaffReleased.Add((st, team));
    }

    private void Retire(Team team, Player p)
    {
        team.Roster.Remove(p);
        p.TeamId = null; p.Contract = null;
        _league.Retired.Add(p);
        Report.Retired.Add(p);
        ConsiderHallOfFame(p);
    }

    /// <summary>H244 (run 240): the real Hall's rule. A player becomes eligible once he has been retired four full seasons,
    /// so one who retires this summer joins the class inducted four summers from now (Stephen Curry was inducted the
    /// summer he retired).</summary>
    public const int HallWaitSeasons = 4;

    private void ConsiderHallOfFame(Player p) => ConsiderHallOfFame(p, Season + 1 + HallWaitSeasons);

    private void ConsiderHallOfFame(Player p, int classYear)
    {
        if (_league.HallPending.ContainsKey(p.Id)) return;
        if (!_league.Careers.TryGetValue(p.Id, out var c)) return;
        if (c.HallScore < HallOfFameThreshold) return;
        if (_league.HallOfFame.Any(h => h.PlayerId == p.Id)) return;
        _league.HallPending[p.Id] = classYear;
    }

    /// <summary>H247 (run 244): only a rostered retirement (<see cref="Retire"/>) was considered for the Hall, so a star who
    /// retired as a free agent, was left unsigned at the summer's end, retired abroad or retired as a fading star never got in
    /// (Julius Randle, Anthony Davis, Rudy Gobert and Josh Hart sat unsigned at 33-35 in May 2028). Every retiree not yet
    /// waiting or inducted is now considered, whatever path he took. Called at the start of the summer (for last summer's
    /// end and the season's retirements abroad: the class four seasons from the one just played) and at the end (this
    /// summer's: the class four from the one coming). Reads no random numbers.</summary>
    private void ConsiderAllRetired(int classYear)
    {
        foreach (var p in _league.Retired) ConsiderHallOfFame(p, classYear);
    }

    /// <summary>H244 (run 240): each summer, the waiting retirees whose class has come are inducted.</summary>
    private void InductHallClass()
    {
        foreach (var (id, year) in _league.HallPending.Where(kv => kv.Value <= Season + 1).OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).ToList())
        {
            _league.HallPending.Remove(id);
            var p = _league.Retired.FirstOrDefault(x => x.Id == id);
            if (p == null || !_league.Careers.TryGetValue(id, out var c) || _league.HallOfFame.Any(h => h.PlayerId == id)) continue;
            Induct(p, c, year);
        }
    }

    private void Induct(Player p, CareerTotals c, int year)
    {
        _league.HallOfFame.Add(new HallOfFamer(p.Id, year, Math.Round(c.HallScore, 1)));
        Report.HallOfFame.Add(p);
        // A franchise retires the number of a Hall of Famer who gave it at least six seasons' worth of games.
        if (c.GamesByTeam.Count == 0) return;
        var home = c.GamesByTeam.OrderByDescending(kv => kv.Value).First();
        // (His franchise may since have been relegated out of the NABL; a club down the pyramid doesn't retire numbers.
        // Looking it up in the NABL alone crashed the summer, 35 seasons into a 100-season run; critic audit, Nov 10.)
        if (home.Value >= 6 * 60 && _league.Teams.FirstOrDefault(t => t.Id == home.Key) is { } team)
        {
            if (!team.RetiredNumbers.Contains(p.Id)) { team.RetiredNumbers.Add(p.Id); Report.RetiredNumbers.Add((p, team)); }
        }
    }

    private static int PositionNeed(Team team, Player p)
    {
        return NeedFor(team.Roster.Count(x => x.PrimaryPosition == p.PrimaryPosition));
    }
}
