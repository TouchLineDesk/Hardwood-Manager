using System.Text;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Audit;

/// <summary>One measured quantity, with the range real basketball lands in (null = for information only).</summary>
public sealed record AuditMetric(string Group, string Name, string Format, List<double> PerSeason, double? Low, double? High, string Source)
{
    public double Mean => PerSeason.Count == 0 ? double.NaN : PerSeason.Average();
    public string Status => Low is null || High is null || double.IsNaN(Mean) ? "info" : Mean < Low ? "LOW" : Mean > High ? "HIGH" : "ok";
    public bool OutOfRange => Status is "LOW" or "HIGH";
}

public sealed class AuditReport
{
    public ulong Seed { get; init; }
    public int Seasons { get; init; }
    public TimeSpan Elapsed { get; set; }
    public List<AuditMetric> Metrics { get; } = new();
    public List<string> Champions { get; } = new();
    public Dictionary<string, List<string>> WorldChampions { get; } = new();
    public List<string> Notes { get; } = new();
    /// <summary>K53 (run 445): real clubs abroad against their real standing, season by season.</summary>
    public GiantsTally Giants { get; } = new();

    public AuditMetric this[string name] => Metrics.First(m => m.Name == name);
    public IEnumerable<AuditMetric> Flags => Metrics.Where(m => m.OutOfRange);

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Balance audit");
        sb.AppendLine();
        sb.AppendLine($"Seed {Seed} · {Seasons} seasons · {Elapsed.TotalSeconds:F0}s · {Flags.Count()} of {Metrics.Count(m => m.Low != null)} checked metrics out of range");
        sb.AppendLine();
        if (Flags.Any())
        {
            sb.AppendLine("**Out of range:** " + string.Join(", ", Flags.Select(f => $"{f.Name} ({f.Status.ToLower()})")));
            sb.AppendLine();
        }
        foreach (var g in Metrics.GroupBy(m => m.Group))
        {
            sb.AppendLine($"## {g.Key}");
            sb.AppendLine();
            sb.AppendLine("| Metric | Average | Seasons (min–max) | Real range | Status |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var m in g)
            {
                string f(double v) => v.ToString(m.Format);
                var range = m.Low is { } lo && m.High is { } hi ? $"{f(lo)}–{f(hi)}" : "";
                var spread = m.PerSeason.Count > 1 ? $"{f(m.PerSeason.Min())}–{f(m.PerSeason.Max())}" : "";
                var status = m.Status switch { "ok" => "ok", "info" => "", _ => $"**{m.Status}**" };
                sb.AppendLine($"| {m.Name} | {f(m.Mean)} | {spread} | {range} | {status} |");
            }
            sb.AppendLine();
        }
        sb.AppendLine("## Champions");
        sb.AppendLine();
        sb.AppendLine("- NABL: " + string.Join(" · ", Champions));
        foreach (var (k, v) in WorldChampions) sb.AppendLine($"- {k}: " + string.Join(" · ", v));
        sb.AppendLine();
        if (Notes.Count > 0)
        {
            sb.AppendLine("## Notes");
            sb.AppendLine();
            foreach (var n in Notes) sb.AppendLine("- " + n);
            sb.AppendLine();
        }
        sb.AppendLine("Real ranges: NBA 2018–2025 league averages (NABL); EuroLeague, ACB, BSL, NBL and CBA recent seasons (overseas). Sources are noted per metric in `BalanceAudit.cs`.");
        return sb.ToString();
    }
}

/// <summary>
/// Plays a whole career headlessly (the NABL season by season with offseasons, and the world around it) and measures
/// what a basketball fan would notice: scoring and shooting, records, dynasties, star counts, how players age and
/// develop, retirements, the draft, cap health and overseas scoring. Each metric carries the range real basketball
/// lands in, so drift after a change shows up as a flag. Run it with `hardwood audit`.
/// </summary>
public static class BalanceAudit
{
    public static AuditReport Run(ulong seed, int seasons, IEnumerable<string>? fullSimLeagues = null, Action<string>? progress = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var report = new AuditReport { Seed = seed, Seasons = seasons };
        // Real world only since v0.74.0 (D61 B, #478): the NBA's real teams and players on the generated world.
        var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, fullSimLeagues);
        report.Notes.Add("Real world: the NBA's real teams and players (R2).");
        // Owners as a career has them (run 34): each club's owner has his own ambition, which decides how far he builds
        // facilities and his transfer budget. Before, every audit club had the default owner (ambition 10).
        Jobs.Board.EnsureOwnersAndCoaches(league, world, seed);
        var career = new Career(new Rng(seed ^ 0xA0D17));
        var sim = new GameSimulator();
        var fin = league.Finance;

        var pts = new List<double>(); var poss = new List<double>(); var fg = new List<double>(); var tp = new List<double>();
        var tpRate = new List<double>(); var ftRate = new List<double>(); var home = new List<double>(); var ot = new List<double>();
        var rimShare = new List<double>(); var astPer = new List<double>(); var andOnes = new List<double>();
        var tovPer = new List<double>(); var orebPer = new List<double>(); var at28 = new List<double>(); // H394 (run 389)
        var at12reb = new List<double>(); var rebLeader = new List<double>(); // H537 (run 406)
        var blkPer = new List<double>(); var at2blk = new List<double>(); // H730 (run 551)
        var gifted = new List<double>(); var at8ast = new List<double>(); // D99 (run 563)
        var at2stl = new List<double>(); var stlGameMax = new List<double>(); // H609 + H599 (run 465)
        var at33 = new List<double>(); var bigTop = new List<double>(); var wins70 = new List<double>(); // H615 + H616 (run 464)
        var best = new List<double>(); var worst = new List<double>(); var spread = new List<double>(); var leader = new List<double>(); var threesLeader = new List<double>();
        var meanCa = new List<double>(); var topCa = new List<double>(); var stars = new List<double>(); var elite170 = new List<double>(); var elite180 = new List<double>(); var meanAge = new List<double>();
        var devYoung = new List<double>(); var devPrime = new List<double>(); var devOld = new List<double>();
        var retiredN = new List<double>(); var retiredAge = new List<double>(); var firstPick = new List<double>(); var rookieTop5 = new List<double>();
        var overCap = new List<double>(); var payroll = new List<double>(); var faPool = new List<double>(); var taxTeams = new List<double>();
        var devByAge = new Dictionary<int, List<int>>();
        var medBalance = new List<double>(); var richClubs = new List<double>(); var facLevel = new List<double>(); var facSpread = new List<double>(); var facTop = new List<double>(); var arenas = new List<double>(); var invested = new List<double>(); var paidOut = new List<double>();
        var pyrBank = new List<double>(); var pyrDebt = new List<double>(); var pyrWages = new List<double>(); var pyrRich = new List<double>(); var pyrDebtLow = new List<double>(); var pyrUse = new List<double>(); var pyrStaff = new List<double>(); var pyrRev = new List<double>(); // L5 (run 485)
        var lowerOver = new List<double>(); var lowerWorst = new List<double>(); var smallestLocal = new List<double>();
        var overBudget = new List<double>(); var budgetUse = new List<double>(); var gradsSigned = new List<double>(); var bestGrad = new List<double>();
        var buyouts = new List<double>(); var stashes = new List<double>(); var signedAbroad = new List<double>(); var intlPicks = new List<double>(); var cameOver = new List<double>(); var faHome = new List<double>(); var faRegion = new List<double>();
        var namesShared = new List<double>(); var namesTop = new List<double>();
        var worldPts = new Dictionary<string, List<double>>(); var worldCa = new Dictionary<string, List<double>>();
        var college = new MadnessTally();
        var giants = report.Giants; // K53 (run 445)
        // H804 (run 597): the clubs that came up last summer: their wage bill against the league's middle club, their wins, how many stay.
        var upWages = new List<double>(); var upWins = new List<double>(); var upLow = new List<double>(); var upStay = new List<double>();
        HashSet<int>? lastTop = null; var cameUp = new List<Team>();
        // CP1 (run 130): the college pipeline. Every player who reaches 21 in college is a college product; follow each one's
        // best ability through 27 and how many of the NBA's top 10 are college products.
        var pipe = new Dictionary<int, Pipeline>();
        var gradsTop10 = new List<double>(); var bestProduct = new List<double>();

        for (int s = 0; s < seasons; s++)
        {
            int year = league.Season;
            var start = new DateOnly(year, 10, 1);
            var players = league.AllActivePlayers.ToList();
            if (cameUp.Count > 0) upStay.Add(cameUp.Count(league.Teams.Contains) / (double)cameUp.Count);
            cameUp = lastTop == null ? new() : league.Teams.Where(t => !lastTop.Contains(t.Id)).ToList();
            lastTop = league.Teams.Select(t => t.Id).ToHashSet();
            if (cameUp.Count > 0)
            {
                var bills = league.Teams.Except(cameUp).Select(t => (double)ContractMarket.Payroll(t)).OrderBy(x => x).ToList();
                double BestEight(Team t) => t.Roster.Select(p => (double)p.CurrentAbility).OrderByDescending(x => x).Take(8).DefaultIfEmpty(0).Average();
                upWages.Add(cameUp.Average(t => ContractMarket.Payroll(t)) / Math.Max(1, bills[bills.Count / 2]));
                report.Notes.Add($"{year} promoted: " + string.Join(", ", cameUp.Select(t => $"{t.Abbreviation} ${ContractMarket.Payroll(t) / 1e6:0}M of ${t.Money.WageBudget / 1e6:0}M, best eight {BestEight(t):0}"))
                    + $"; the rest ${bills[bills.Count / 2] / 1e6:0}M (middle), best eight {league.Teams.Except(cameUp).Average(BestEight):0}");
            }
            meanCa.Add(players.Average(p => p.CurrentAbility));
            // Review #12, Top fix 3 (run 43): the same number of players from every club every season. A new real career opens
            // with the real 15-man rosters (two-way and end-of-bench players around CA 90), and the summers keep about 13.5 a
            // club, so the whole-roster mean jumps about 3 points in the first summers without anyone getting better (each
            // club's top 13: 112.6 in 2026, 111.0-114.9 through 2033).
            topCa.Add(league.Teams.SelectMany(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(fin.RosterMin)).Average(p => p.CurrentAbility));
            stars.Add(players.Count(p => p.CurrentAbility >= 160));
            elite170.Add(players.Count(p => p.CurrentAbility >= 170));
            elite180.Add(players.Count(p => p.CurrentAbility >= 180));
            meanAge.Add(players.Average(p => p.Age(start)));
            overCap.Add(league.Teams.Count(t => ContractMarket.Payroll(t) > fin.Apron + fin.MinSalary * 2));
            payroll.Add(league.Teams.Average(t => ContractMarket.Payroll(t)) / fin.SalaryCap);
            taxTeams.Add(league.Teams.Count(t => ContractMarket.Payroll(t) > fin.TaxLine));
            if (league.Teams.All(t => t.Money.Ready))
            {
                overBudget.Add(league.Teams.Count(t => ContractMarket.Payroll(t) > t.Money.WageBudget * 1.05));
                budgetUse.Add(league.Teams.Average(t => ContractMarket.Payroll(t) / (double)Math.Max(1, t.Money.WageBudget)));
            }
            faPool.Add(league.FreeAgents.Count);
            // D18 (run 35): made-up players sharing a full name with another living player (review #11: 46 of 463 in the top league).
            var everyoneAlive = players.Concat(league.FreeAgents).Concat(world.Players).Concat(world.College?.Players ?? Enumerable.Empty<Player>());
            var (madeUp, sharing) = Generation.NameBook.Census(everyoneAlive);
            namesShared.Add(sharing / (double)Math.Max(1, madeUp));
            var topNames = everyoneAlive.GroupBy(p => Generation.NameBook.Key(p.FirstName, p.LastName)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            namesTop.Add(players.Count(p => !Hardwood.Core.RealWorld.RealNames.IsReal(p.FirstName, p.LastName) && topNames.Contains(Generation.NameBook.Key(p.FirstName, p.LastName))));
            if (league.Teams.All(t => t.Money.Ready))
            {
                // Item M (#281): money has somewhere to go. Review #9 found the median balance at 7.5 seasons' revenue after 25 seasons.
                var ratios = league.Teams.Select(t => t.Money.Balance / (double)Math.Max(1, t.Money.Revenue)).OrderBy(x => x).ToList();
                medBalance.Add(ratios[ratios.Count / 2]);
                var everyone = league.Teams.Concat(world.Clubs).Where(t => t.Money.Ready).ToList();
                richClubs.Add(everyone.Count(t => t.Money.Balance > t.Money.Revenue) / (double)Math.Max(1, everyone.Count));
                var clubFac = league.Teams.Select(t => Model.ClubFacilities.Kinds.Average(k => (double)t.Money.Facilities.Get(k).Level)).ToList();
                facLevel.Add(clubFac.Average());
                // Review #11, Top fix 2: a real spread, not everyone at the top.
                double facMean = clubFac.Average();
                facSpread.Add(Math.Sqrt(clubFac.Average(x => (x - facMean) * (x - facMean))));
                facTop.Add(clubFac.Count(x => x >= 4.5) / (double)clubFac.Count);
                arenas.Add(league.Teams.Sum(t => t.Money.Facilities.ArenasBuilt));
                invested.Add(league.Teams.Average(t => t.Money.Facilities.LastInvested + t.Money.Facilities.LastUpkeep) / 1e6);
                paidOut.Add(league.Teams.Average(t => t.Money.Facilities.LastDistribution) / 1e6);
            }
            // #363 (run 31): relegated clubs carry top-league contracts into tiers 2 and 3. Information, not a gate.
            var lower = world.Competitions.Where(c => UsaPyramid.Level(c.Key) is 2 or 3).SelectMany(c => c.Clubs).Where(t => t.Money.Ready && t.Money.WageBudget > 0).ToList();
            if (lower.Count > 0)
            {
                lowerOver.Add(lower.Count(t => ContractMarket.Payroll(t) > t.Money.WageBudget * 1.05));
                lowerWorst.Add(lower.Max(t => ContractMarket.Payroll(t) / (double)t.Money.WageBudget));
            }
            // L5 (run 485): tight lower-division money. Tiers 3-5: the median bank in seasons of revenue, the share of clubs in
            // debt, and wages plus staff as a share of the season's income (a real lower-league club spends nearly all it earns).
            var pyr = world.Competitions.Where(c => UsaPyramid.Level(c.Key) is >= 3 and <= 5).SelectMany(c => c.Clubs).Where(t => t.Money.Ready && t.Money.Revenue > 0).ToList();
            if (pyr.Count > 0)
            {
                var banks = pyr.Select(t => t.Money.Balance / (double)t.Money.Revenue).OrderBy(x => x).ToList();
                pyrBank.Add(banks[banks.Count / 2]);
                pyrDebt.Add(pyr.Count(t => t.Money.Balance < 0) / (double)pyr.Count);
                pyrRich.Add(pyr.Count(t => t.Money.Balance > t.Money.Revenue) / (double)pyr.Count);
                pyrWages.Add(pyr.Average(t => (ContractMarket.Payroll(t) + t.Staff.Sum(x => x.Salary)) / (double)Math.Max(1, t.Money.Income)));
                pyrUse.Add(pyr.Average(t => ContractMarket.Payroll(t) / (double)Math.Max(1, t.Money.WageBudget)));
                pyrStaff.Add(pyr.Average(t => t.Staff.Sum(x => x.Salary) / (double)Math.Max(1, t.Money.Income)));
                pyrRev.Add(world.Competitions.Where(c => UsaPyramid.Level(c.Key) == 4).SelectMany(c => c.Clubs).Where(t => t.Money.Ready).Select(t => t.Money.Revenue / 1e6).DefaultIfEmpty(0).Average());
                var t5 = world.Competitions.Where(c => UsaPyramid.Level(c.Key) == 5).SelectMany(c => c.Clubs).Where(t => t.Money.Ready).ToList();
                if (t5.Count > 0) pyrDebtLow.Add(t5.Count(t => t.Money.Balance < 0) / (double)t5.Count);
            }
            // Review #11 (run 32): a local league drained to one club by season 45 and the world crashed. Since D39 A (#385) every
            // lower tier is a league of 32: gated on the smallest in any season.
            if (world.Competitions.Where(c => UsaPyramid.Level(c.Key) >= 2).Select(c => c.Clubs.Count).DefaultIfEmpty(-1).Min() is var minLower and >= 0)
                smallestLocal.Add(minLower);
            foreach (var c in world.Competitions.Where(c => c.Clubs.Count > 0))
            {
                // The USA pyramid swaps clubs between its leagues every summer: measure it by level, not by league.
                string label = UsaPyramid.Level(c.Key) is var lv and > 0
                    ? $"USA tier {lv}" : c.Profile.Name;
                if (UsaPyramid.Level(c.Key) > 0 && worldCa.TryGetValue(label, out var done) && done.Count > s) continue;
                var levelPlayers = (UsaPyramid.Level(c.Key) is var lv2 and > 0
                    ? world.Competitions.Where(x => UsaPyramid.Level(x.Key) == lv2).SelectMany(x => x.Clubs) : c.Clubs).SelectMany(t => t.Roster).ToList();
                (worldCa.TryGetValue(label, out var l) ? l : worldCa[label] = new()).Add(levelPlayers.Average(p => p.CurrentAbility));
            }

            if (world.College != null)
                // Age groups are set on July 1 (the date classes enroll and graduate on), not the October snapshot (review).
                foreach (var p in world.College.Players.Where(p => p.Age(new DateOnly(year, 7, 1)) == 21 && p.TeamId != null && !pipe.ContainsKey(p.Id)))
                    pipe[p.Id] = new Pipeline(year + 1, p.BirthDate, p.PotentialAbility);
            var all = players.Concat(league.FreeAgents).Concat(world.Players);
            foreach (var p in all)
                if (pipe.TryGetValue(p.Id, out var pl) && p.Age(start) <= 27) pl.Best = Math.Max(pl.Best, p.CurrentAbility);
            if (year > 2026)
            {
                gradsTop10.Add(players.OrderByDescending(p => p.CurrentAbility).Take(10).Count(p => pipe.ContainsKey(p.Id)));
                bestProduct.Add(all.Where(p => pipe.ContainsKey(p.Id)).Select(p => (double)p.CurrentAbility).DefaultIfEmpty(0).Max());
            }

            progress?.Invoke($"Season {year}-{(year + 1) % 100:00}");
            // The world: its seasons end before the NABL summer starts; measure them, then the summer moves players.
            world.FinishSeasonsGrowing(sim, year, career.GrowthSeed);
            if (world.College != null) college.Add(world.College); // C4 step 0: March Madness and college scoring
            foreach (var c in world.Playing)
            {
                var regular = c.Season.Fixtures.Where(f => f.Played && f.Stage == CompetitionSeason.RegularSeason).ToList();
                if (regular.Count > 0) (worldPts.TryGetValue(c.Profile.Name, out var l) ? l : worldPts[c.Profile.Name] = new()).Add(regular.Average(f => (f.HomePts!.Value + f.AwayPts!.Value) / 2.0));
                if (c.Season.ChampionId is { } id) (report.WorldChampions.TryGetValue(c.Profile.Name, out var w) ? w : report.WorldChampions[c.Profile.Name] = new()).Add($"{year}: {world.TeamById(id)?.Abbreviation}");
            }
            giants.Add(world);
            var played = career.PlaySeason(league, world: world, worldSim: sim);
            buyouts.Add(world.BuyoutMoves.Count);
            stashes.Add(world.Stashes.Count);
            signedAbroad.Add(world.SignedAbroad.Count);
            cameOver.Add(world.LeftClub.Count(x => x.player.TeamId is { } id && league.Teams.Any(t => t.Id == id)) + world.BuyoutMoves.Count);
            {
                // Career ties step 5 (D88 A): of the summer's top-league free-agent signings (made and settled), the share at a
                // club in his home state or country, and in his home region.
                var signed = played.Offseason.FreeAgentSignings.Select(x => (x.player, x.team)).Concat(played.Offseason.Settled.Select(x => (x.player, x.team)))
                    .DistinctBy(x => x.player.Id).ToList();
                int n = 0, atHome = 0, inRegion = 0;
                foreach (var (p, t) in signed)
                {
                    var r = People.CareerTies.Of(p, world.College, People.SecondCareers.IsReal(p));
                    if (r.State == null && r.Country == "USA") continue;   // no home the game can name
                    n++;
                    string? st = People.CareerTies.StateOfClub(t);
                    if (People.CareerTies.IsHome(r, st, t.City == "Toronto" ? "Canada" : "USA")) atHome++;
                    else if (People.CareerTies.IsHomeRegion(r, st)) inRegion++;
                }
                faHome.Add(n == 0 ? 0 : atHome / (double)n);
                faRegion.Add(n == 0 ? 0 : inRegion / (double)n);
            }
            var games = played.Outcome.RegularSeason;
            var boxes = games.SelectMany(g => new[] { g.Home, g.Away }).ToList();
            pts.Add(boxes.Average(b => b.Points));
            poss.Add(boxes.Average(b => b.Possessions));
            fg.Add(boxes.Sum(b => b.FGM) / (double)boxes.Sum(b => b.FGA));
            tp.Add(boxes.Sum(b => b.ThreePM) / (double)boxes.Sum(b => b.ThreePA));
            tpRate.Add(boxes.Sum(b => b.ThreePA) / (double)boxes.Sum(b => b.FGA));
            ftRate.Add(boxes.Sum(b => b.FTA) / (double)boxes.Sum(b => b.FGA));
            rimShare.Add(boxes.Sum(b => b.Lines.Sum(l => l.ZoneAttempts[0])) / (double)boxes.Sum(b => b.FGA));
            astPer.Add(boxes.Average(b => b.Assists));
            andOnes.Add(boxes.Average(b => b.Lines.Sum(l => l.AndOnes)));
            tovPer.Add(boxes.Average(b => b.Turnovers));
            orebPer.Add(boxes.Average(b => b.OReb));
            at28.Add(boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Count(g => g.Count() >= 50 && g.Average(l => l.Points) >= 28));
            // H615 (run 464): the top of the scoring table, and the best big's line (PF/C).
            var ppgs = boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Where(g => g.Count() >= 50).Select(g => (p: g.Key, ppg: g.Average(l => (double)l.Points))).ToList();
            at33.Add(ppgs.Count(x => x.ppg >= 33));
            report.Notes.Add($"{year} top scorers: " + string.Join(", ", ppgs.OrderByDescending(x => x.ppg).Take(4).Select(x =>
            {
                var ls = boxes.SelectMany(b => b.Lines).Where(l => l.Player == x.p && l.Seconds > 0).ToList();
                double fgp = ls.Sum(l => l.FGM) / (double)Math.Max(1, ls.Sum(l => l.FGA));
                return $"{x.p.LastName} {x.p.PrimaryPosition} {x.ppg:0.0} ({fgp:.000}, {ls.Average(l => (double)l.FGA):0.0} FGA, {ls.Average(l => (double)l.FTA):0.0} FTA, {ls.Average(l => l.Minutes):0} min, CA {x.p.CurrentAbility})";
            })));
            bigTop.Add(ppgs.Where(x => x.p.PrimaryPosition is Position.C or Position.PF).Select(x => x.ppg).DefaultIfEmpty(0).Max());
            var rpg = boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Where(g => g.Count() >= 50).Select(g => g.Average(l => (double)l.Rebounds)).ToList();
            at12reb.Add(rpg.Count(r => r >= 12));
            rebLeader.Add(rpg.DefaultIfEmpty(0).Max());
            // H730 (run 551): blocks weren't checked (14-19 men at 2.0+ a game before run 551).
            blkPer.Add(boxes.Average(b => (double)b.Lines.Sum(l => l.Blocks)));
            at2blk.Add(boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Count(g => g.Count() >= 50 && g.Average(l => (double)l.Blocks) >= 2.0));
            // D99 (run 563): the rare players who play their own way, and who runs an offence.
            gifted.Add(boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Count(g => Unicorns.Of(g.Key) != null && g.Count() >= 50 && g.Average(l => l.Minutes) >= 15));
            at8ast.Add(boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Count(g => g.Count() >= 50 && g.Average(l => (double)l.Assists) >= 8));
            // H609 + H599 (run 465): who steals, and the most steals one man takes in a game.
            var spgs = boxes.SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Where(g => g.Count() >= 50).Select(g => (p: g.Key, spg: g.Average(l => (double)l.Steals))).ToList();
            at2stl.Add(spgs.Count(x => x.spg >= 2.0));
            report.Notes.Add($"{year} steals: {spgs.Count(x => x.spg >= 2.0)} at 2.0+; " + string.Join(", ", spgs.OrderByDescending(x => x.spg).Take(5)
                .Select(x => $"{x.p.LastName} {x.spg:0.00} (st {x.p.Attributes[Attr.Steal]}, gam {x.p.Tendencies.GambleSteals}, CA {x.p.CurrentAbility})")));
            stlGameMax.Add(boxes.SelectMany(b => b.Lines).Select(l => l.Steals).DefaultIfEmpty(0).Max());
            home.Add(games.Count(g => g.Winner == g.Home) / (double)games.Count);
            ot.Add(games.Count(g => g.Overtimes > 0) / (double)games.Count);
            var table = played.Outcome.Standings.All();
            best.Add(table.Max(r => r.Wins)); worst.Add(table.Min(r => r.Wins));
            wins70.Add(table.Count(r => r.Wins >= 70)); // H616 (run 464)
            double mw = table.Average(r => r.Wins);
            if (table.Where(r => cameUp.Contains(r.Team)).Select(r => (double)r.Wins).ToList() is { Count: > 0 } theirs)
            {
                upWins.Add(theirs.Average()); upLow.Add(theirs.Count(w => w <= 20) / (double)theirs.Count);
                report.Notes.Add($"{year} promoted, wins: " + string.Join(", ", table.Where(r => cameUp.Contains(r.Team)).Select(r => $"{r.Team.Abbreviation} {r.Wins}")));
            }
            spread.Add(Math.Sqrt(table.Average(r => (r.Wins - mw) * (r.Wins - mw))));
            leader.Add(played.Stats.Values.Where(x => x.Games >= 58).Select(x => x.Ppg).DefaultIfEmpty(0).Max());
            threesLeader.Add(played.Stats.Values.Select(x => (double)x.ThreePM).DefaultIfEmpty(0).Max());
            report.Champions.Add($"{year}: {played.Outcome.Champion?.Abbreviation ?? "?"}");

            var off = played.Offseason;
            var dev = off.Development;
            foreach (var d in dev) (devByAge.TryGetValue(d.Age, out var l) ? l : devByAge[d.Age] = new()).Add(d.NewCa - d.OldCa);
            devYoung.Add(dev.Where(d => d.Age <= 22).Select(d => (double)(d.NewCa - d.OldCa)).DefaultIfEmpty(0).Average());
            devPrime.Add(dev.Where(d => d.Age is >= 26 and <= 29).Select(d => (double)(d.NewCa - d.OldCa)).DefaultIfEmpty(0).Average());
            devOld.Add(dev.Where(d => d.Age >= 32).Select(d => (double)(d.NewCa - d.OldCa)).DefaultIfEmpty(0).Average());
            retiredN.Add(off.Retired.Count);
            retiredAge.Add(off.Retired.Select(p => (double)p.Age(new DateOnly(year + 1, 7, 1))).DefaultIfEmpty(0).Average());
            var grads = off.FreeAgentSignings.Where(x => x.player.RookieSeason == year + 1).ToList();
            gradsSigned.Add(grads.Count);
            if (grads.Count > 0) bestGrad.Add(grads.Max(x => x.player.CurrentAbility));
            var draft = off.Draft.OrderBy(d => d.Pick).ToList();
            if (draft.Count > 0) { firstPick.Add(draft[0].Player.CurrentAbility); rookieTop5.Add(draft.Take(5).Average(d => d.Player.CurrentAbility)); }
            intlPicks.Add(draft.Count == 0 ? 0 : draft.Count(d => WorldMarket.IsInternational(d.Player)) / (double)draft.Count);
        }

        var m = report.Metrics;
        // NBA league averages 2018-19 to 2024-25 (basketball-reference): pts 111-118, pace 98-101, FG% .460-.476,
        // 3P% .353-.367, 3PA/FGA .359-.42, FTA/FGA .24-.26, home win% .54-.58 (2021 bubble excluded), OT ~5-6% of games.
        m.Add(new("NABL games", "Points per team per game", "0.0", pts, 108, 120, "NBA 2018-25"));
        m.Add(new("NABL games", "Possessions per team per game", "0.0", poss, 96, 103, "NBA pace 2018-25"));
        m.Add(new("NABL games", "Field goal %", "0.000", fg, 0.450, 0.485, "NBA 2018-25"));
        m.Add(new("NABL games", "Three-point %", "0.000", tp, 0.345, 0.375, "NBA 2018-25"));
        m.Add(new("NABL games", "Threes as share of shots", "0.000", tpRate, 0.34, 0.44, "NBA 2018-25"));
        m.Add(new("NABL games", "Free throws per shot (FTA/FGA)", "0.000", ftRate, 0.22, 0.28, "NBA 2018-25"));
        // Review #6: shots at the rim and assists weren't checked (39% and 24.2 a game); and-ones joined Nov 11.
        // NBA 2018-25: shots within 3 ft ~28-33% of FGA, assists 24.6-26.9 a team, and-ones ~2-3 a team.
        m.Add(new("NABL games", "Shots at the rim (share of FGA)", "0.000", rimShare, 0.27, 0.35, "NBA 2018-25, 0-3 ft"));
        m.Add(new("NABL games", "Assists per team per game", "0.0", astPer, 24, 28, "NBA 2018-25"));
        m.Add(new("NABL games", "And-ones per team per game", "0.0", andOnes, 1.6, 3.6, "NBA 2018-25"));
        // H394 (run 389): turnovers and offensive rebounds weren't checked (12.9-13.1 and 9.4-9.7 a team before run 389).
        // NBA 2018-25: turnovers about 13.2-14.8 a team, offensive rebounds about 9.7-11.3; players at 28+ ppg 3-7 a season.
        m.Add(new("NABL games", "Turnovers per team per game", "0.0", tovPer, 13.0, 15.5, "NBA 2018-25"));
        m.Add(new("NABL games", "Offensive rebounds per team per game", "0.0", orebPer, 9.7, 12.0, "NBA 2018-25"));
        m.Add(new("NABL competitive balance", "Players at 28+ points a game (50+ games)", "0", at28, 2, 8, "NBA 2018-25: about 3-7"));
        // H537 (run 406): the boards went to the same few bigs (16-18 players at 12+ a game, leader 15+). NBA 2018-25: about
        // 3-6 players at 12+ (50+ games), the leader 13.5-15.6 (Drummond 15.6, Gobert 14.7, Sabonis 13.9).
        m.Add(new("NABL competitive balance", "Players at 12+ rebounds a game (50+ games)", "0", at12reb, 2, 8, "NBA 2018-25: about 3-6"));
        m.Add(new("NABL competitive balance", "Rebounding leader (per game)", "0.0", rebLeader, 12.5, 16.0, "NBA 2018-25: 13.5-15.6"));
        // H730 (run 551): 2025-26 had 4.8 blocks a team a game (the game's own data pack) and one man at 2.0+ over 50 games; most seasons 3-8.
        m.Add(new("NABL games", "Blocks per team per game", "0.0", blkPer, 4.4, 5.4, "NBA 2025-26: 4.8"));
        m.Add(new("NABL competitive balance", "Players at 2.0+ blocks a game (50+ games)", "0", at2blk, 1, 9, "NBA: about 1-8"));
        m.Add(new("NABL competitive balance", "Players at 8+ assists a game (50+ games)", "0", at8ast, 3, 12, "NBA: about 5-9"));
        m.Add(new("NABL competitive balance", "Players with a gift their position doesn't have (50+ games, 15+ minutes)", "0.0", gifted, null, null, ""));
        // H609 + H599 (run 465): 9-17 men averaged 2.0+ steals (star scorers among them) and 11-12 steal games came every
        // few seasons. Real 2024-25: about 3 at 2.0+; 11 steals in a game twice in 50 years, 10 a handful of times.
        m.Add(new("NABL competitive balance", "Players at 2.0+ steals a game (50+ games)", "0", at2stl, 1, 6, "NBA 2018-25: about 1-4 (band 1-6: the 25-season mean)"));
        m.Add(new("NABL competitive balance", "Most steals by one player in a game", "0", stlGameMax, 5, 10, "NBA: 11 is the record (twice); 7-9 most seasons"));
        m.Add(new("NABL games", "Home win %", "0.000", home, 0.53, 0.60, "NBA 2018-25"));
        m.Add(new("NABL games", "Games going to overtime", "0.000", ot, 0.04, 0.08, "NBA ~5-6%"));
        // Records: NBA best record 57-68 wins, worst 15-25, spread (SD of wins) ~11-14 over recent seasons.
        m.Add(new("NABL competitive balance", "Best record (wins)", "0", best, 56, 68, "NBA 2015-25"));
        m.Add(new("NABL competitive balance", "Worst record (wins)", "0", worst, 12, 26, "NBA 2015-25"));
        m.Add(new("NABL competitive balance", "Spread of wins (std dev)", "0.0", spread, 10, 14.5, "NBA 2015-25"));
        m.Add(new("NABL competitive balance", "Scoring leader (points per game)", "0.0", leader, 28, 36, "NBA 2015-25"));
        // H615 + H616 (run 464): big men at 34-38 a game from season two, and computer clubs at 70+ wins in 5 of 12 seasons.
        // NBA 2015-25: a 33+ scorer in about one season in three (Harden 36.1, Curry 32.0 under), no big above 33 (Embiid
        // 33.1, 2022-23); 70+ wins once (Golden State 73, 2015-16).
        m.Add(new("NABL competitive balance", "Players at 33+ points a game (50+ games)", "0.00", at33, 0, 1, "NBA 2015-25: 0-1"));
        m.Add(new("NABL competitive balance", "Best big's points a game (PF/C, 50+ games)", "0.0", bigTop, 24, 34, "NBA 2015-25: about 26-33"));
        m.Add(new("NABL competitive balance", "Clubs at 70+ wins", "0.00", wins70, 0, 0.25, "NBA 2015-25: once in ten seasons"));
        // H804 (run 597): information, not a gate (the audit plays no promotion playoffs, so eight clubs go up every summer).
        m.Add(new("NABL competitive balance", "Promoted clubs: wage bill against the league's middle club", "0%", upWages, null, null, "H804: at least half"));
        m.Add(new("NABL competitive balance", "Promoted clubs: wins in the first season up", "0.0", upWins, null, null, ""));
        m.Add(new("NABL competitive balance", "Promoted clubs: share with 20 wins or fewer", "0%", upLow, null, null, ""));
        m.Add(new("NABL competitive balance", "Promoted clubs: share still up a season later", "0%", upStay, null, null, ""));
        // Gated since run 19 (#255): the leader averaged 424-514 before the engine's three-point volume was tuned
        // (seasons up to 618). NBA leaders 2015-25 made about 240-400 threes (record 402). Run 20 (#259, Danny's D15 B):
        // a little looser, so the record falls now and then; the gate is 250-425.
        m.Add(new("NABL competitive balance", "Threes leader (made in a season)", "0", threesLeader, 250, 425, "NBA 2015-25: about 240-400 (record 402)"));
        int distinct = report.Champions.Select(c => c[(c.IndexOf(':') + 2)..]).Distinct().Count();
        // Real leagues have dynasties and repeat winners: the NBA had 7 different champions in 2015-24, 6 in 2005-14.
        // NBA: 6-7 different champions in a decade, but only ~20 franchises in 77 years: repeat winners pile up over
        // long runs, so the band narrows with length (critic review #2: 40-80 per century was impossible).
        double champLo = seasons <= 20 ? Math.Ceiling(seasons * 0.4) : Math.Ceiling(8 + seasons * 0.15), champHi = seasons <= 20 ? Math.Ceiling(seasons * 0.8) : Math.Ceiling(16 + seasons * 0.3);
        m.Add(new("NABL competitive balance", "Different champions", "0", new() { distinct }, seasons >= 5 ? champLo : null, seasons >= 5 ? champHi : null, "NBA: 6-7 per decade; ~20 in 77 years"));
        int mostTitles = report.Champions.GroupBy(c => c[(c.IndexOf(':') + 2)..]).Select(g => g.Count()).DefaultIfEmpty(0).Max();
        m.Add(new("NABL competitive balance", "Most titles by one team", "0", new() { mostTitles }, seasons >= 5 ? 1 : null, seasons >= 5 ? Math.Ceiling(seasons * 0.4) : null, "NBA: 4 in 10 (GSW 2015-24)"));
        // Review #9 (#261): title streaks abroad (review #8 found six leagues with 8+ in 100 seasons). Information for now;
        // the target is at most 2 leagues with an 8+ streak per 100 seasons.
        var streaks = report.WorldChampions.Select(kv => Streak(kv.Value)).ToList();
        m.Add(new("Overseas", "Longest title streak in any league abroad", "0", new() { streaks.DefaultIfEmpty(0).Max() }, null, null, "Maccabi Tel Aviv: 23 (Israel, 1970-92)"));
        m.Add(new("Overseas", "Leagues abroad with a title streak of 8+", "0", new() { streaks.Count(x => x >= 8) }, null, null, "target: at most 2 per 100 seasons"));
        // K53 (run 445): Europe's giants keep the strength their real standing gives them. Information rows.
        if (giants.Seasons > 0)
        {
            m.Add(new("Overseas", "Real standing v wins, rank r (leagues with real clubs)", "0.00", giants.RankR, null, null, "real: the big clubs stay big"));
            m.Add(new("Overseas", "Domestic titles won by each league's top-two standing clubs", "0%", new() { giants.GiantTitleShare }, null, null, "ACB/Greece/Turkey: most of them"));
            m.Add(new("Overseas", "Top-two standing clubs' mean finish (0 = first, 1 = last)", "0.00", giants.GiantFinish, null, null, "real: near the top"));
        }
        // Players: league talent should neither inflate nor collapse; stars ~1-2 per 3 teams.
        // Gated on each club's top 13 since run 43 (review #12, Top fix 3): the whole-roster mean moves with roster sizes
        // (real careers open with 15-man rosters; summers keep about 13.5), so it prints as information.
        m.Add(new("NABL players", "Mean ability (CA), each club's top 13", "0.0", topCa, topCa[0] - 5, topCa[0] + 5, "stable within ±5 of season 1"));
        m.Add(new("NABL players", "Mean ability (CA) of rostered players", "0.0", meanCa, null, null, "moves with roster sizes; gated on the top 13"));
        m.Add(new("NABL players", "Stars (CA 160+)", "0.0", stars, Math.Max(3, stars[0] * 0.6), stars[0] * 1.5 + 1, "stable around season 1"));
        // D92 A (run 413, Danny's note `danny-elite-growth-dec12`): a save that spans decades must keep making MVPs. Target in any
        // season over 50 years: about 2-4 at CA 180+, 8-12 at 170+, 12-18 at 160+. Gated on the mean; the decades print below.
        m.Add(new("NABL players", "MVP level (CA 180+)", "0.0", elite180, seasons >= 20 ? 1.5 : null, seasons >= 20 ? 4.5 : null, "D92: about 2-4 in any season"));
        m.Add(new("NABL players", "CA 170+", "0.0", elite170, seasons >= 20 ? 6 : null, seasons >= 20 ? 13 : null, "D92: about 8-12 in any season"));
        for (int d = 0; d * 10 < seasons; d++)
        {
            var span = Enumerable.Range(d * 10, Math.Min(10, seasons - d * 10)).ToList();
            // The name carries the 170+ and 160+ means, so one row per decade reads all three tiers.
            m.Add(new("NABL players", $"CA 180+, seasons {d * 10 + 1}-{d * 10 + span.Count} (170+ {span.Average(i => elite170[i]):0.0} · 160+ {span.Average(i => stars[i]):0.0})", "0.0",
                new() { span.Average(i => elite180[i]) }, null, null, "D92: a steady 2-4 / 8-12 / 12-18"));
        }
        m.Add(new("NABL players", "Mean age", "0.0", meanAge, 25.5, 27.5, "NBA ~26-27"));
        // Peak age: the youngest age at which players, on average, stop improving (a plain "best average ability by age"
        // is skewed by survivorship: only great players are still around at 35).
        var peak = devByAge.Where(kv => kv.Key >= 20 && kv.Value.Count >= 10).OrderBy(kv => kv.Key)
            .FirstOrDefault(kv => kv.Value.Average() <= 0).Key;
        m.Add(new("NABL players", "Age players stop improving", "0", new() { peak }, 26, 30, "NBA aging curves peak ~27"));
        // CP1 (run 130, `claude/college-pipeline-design.md`): college products become stars. Information rows; the design's
        // targets are in the source column.
        m.Add(new("College pipeline", "College products in the NBA's top 10", "0.0", gradsTop10, null, null, "CP1: at least 3 by season 10"));
        m.Add(new("College pipeline", "Best college product anywhere (CA)", "0", bestProduct, null, null, "CP1: one reaches 170+ within 15 seasons"));
        int lastSnapshot = league.Season - 1; // the summer after the last season moved league.Season on
        // A class counts once its players have all been seen at 27 (graduated at 22 → the snapshot 5 seasons later).
        var measured = pipe.Values.Where(x => x.Class + 5 <= lastSnapshot).ToList();
        var classes = measured.Select(x => x.Class).Distinct().Count();
        m.Add(new("College pipeline", "Graduates reaching CA 160+ by 27, per class", "0.00",
            new() { classes == 0 ? double.NaN : measured.Count(x => x.Best >= 160) / (double)classes }, null, null, $"CP1: 1-3 a class ({classes} classes measured)"));
        var high = measured.Where(x => x.Potential >= 165).ToList();
        m.Add(new("College pipeline", "PA 165+ prospects falling 15+ short by 27 (share)", "0.00",
            new() { high.Count == 0 ? double.NaN : high.Count(x => x.Best <= x.Potential - 15) / (double)high.Count }, null, null, $"CP1: at least 0.25 bust ({high.Count} prospects)"));
        m.Add(new("NABL development", "Yearly ability change, age 22 and under", "+0.0;-0.0", devYoung, 2, 12, "young players improve"));
        m.Add(new("NABL development", "Yearly ability change, age 26-29", "+0.0;-0.0", devPrime, -2, 3, "prime: roughly flat"));
        m.Add(new("NABL development", "Yearly ability change, age 32+", "+0.0;-0.0", devOld, -10, -1, "decline"));
        // Here many veterans finish their careers abroad or down the pyramid instead of retiring from the NABL.
        m.Add(new("NABL development", "Retirements per season", "0", retiredN, 8, 50, "NBA ~20-40; veterans here often move abroad first"));
        m.Add(new("NABL development", "Average retirement age", "0.0", retiredAge, 32, 37, "NBA ~33-35"));
        if (fin.OpenMarket)
        {
            // Open market (decisions #80, #88, #90): college graduates instead of a draft; budgets instead of a cap.
            m.Add(new("NABL graduates", "College graduates signed by NABL clubs", "0.0", gradsSigned, 8, 40, "a draft placed ~30-45 rookies a year"));
            m.Add(new("NABL graduates", "Best graduate signed (CA)", "0", bestGrad, null, null, ""));
            m.Add(new("NABL money", "Clubs over their wage budget at season start", "0.0", overBudget, 0, 8, "a few overspend"));
            m.Add(new("NABL money", "Average payroll as share of budget", "0.00", budgetUse, 0.80, 1.05, "clubs spend most of it"));
            // Item M (#281): balances stay realistic once money buys facilities.
            m.Add(new("NABL money", "Median bank balance (seasons of revenue)", "0.00", medBalance, -0.5, 1.2, "item M target: under about one season's revenue"));
            m.Add(new("NABL money", "Clubs anywhere holding more than a season's revenue", "0.00", richClubs, 0, 0.5, "review #9: all 748 by season 15"));
            m.Add(new("NABL money", "Average facility level (1-5)", "0.00", facLevel, 3.0, 4.3, "review #11 target 3.5-4.3 (it was 4.86 over 100 seasons)"));
            m.Add(new("NABL money", "Spread of clubs' facility levels (st. dev.)", "0.00", facSpread, null, null, "a real spread between the best-run and worst-run clubs"));
            m.Add(new("NABL money", "Share of clubs averaging 4.5+ across their facilities", "0.00", facTop, null, null, "review #11: nearly all of them"));
            m.Add(new("NABL money", "USA tiers 2-3: clubs over their wage budget at season start", "0.0", lowerOver, null, null, "#363: relegated clubs' old contracts"));
            m.Add(new("NABL money", "USA tiers 2-3: worst payroll as share of budget", "0.00", lowerWorst, null, null, "#363: nabl-weak was 2.9 after two drops"));
            m.Add(new("Pyramid money", "USA tiers 3-5: median bank (seasons of revenue)", "0.00", pyrBank, null, null, "L5: lower-league clubs live season to season"));
            m.Add(new("Pyramid money", "USA tiers 3-5: share of clubs in debt", "0.00", pyrDebt, null, null, "L5: a real struggle, some clubs owe money"));
            m.Add(new("Pyramid money", "USA tiers 3-5: share holding more than a season's revenue", "0.00", pyrRich, null, null, "L5: few should"));
            m.Add(new("Pyramid money", "USA tiers 3-5: wages and staff as share of income", "0.00", pyrWages, null, null, "L5: lower-league clubs spend nearly all they earn"));
            m.Add(new("Pyramid money", "USA tiers 3-5: payroll as share of wage budget", "0.00", pyrUse, null, null, "L5"));
            m.Add(new("Pyramid money", "USA tiers 3-5: staff as share of income", "0.00", pyrStaff, null, null, "L5"));
            m.Add(new("Pyramid money", "USA tier 4: average revenue ($M)", "0.00", pyrRev, null, null, "L5"));
            m.Add(new("Pyramid money", "USA tier 5: share of clubs in debt", "0.00", pyrDebtLow, null, null, "L5"));
            m.Add(new("Player movement", "USA tiers 2-5: the smallest league in any season (clubs)", "0", new() { smallestLocal.DefaultIfEmpty(32).Min() }, 30, 34, "D39 A: five tiers of 32 (review #11: a local league once drained to one club)"));
            m.Add(new("NABL money", "Spent on facilities a club a season ($M)", "0.0", invested, null, null, "running costs plus projects"));
            m.Add(new("NABL money", "Owners' distributions a club a season ($M)", "0.0", paidOut, null, null, "the last resort when there's nothing to build"));
            m.Add(new("NABL money", "New arenas opened (career total)", "0", new() { arenas.DefaultIfEmpty(0).Max() }, null, null, "NBA: 13 opened 2000-2024"));
        }
        else
        {
            m.Add(new("NABL draft", "No. 1 pick ability (CA)", "0", firstPick, null, null, ""));
            m.Add(new("NABL draft", "Top-5 picks average ability (CA)", "0", rookieTop5, null, null, ""));
            m.Add(new("NABL money", "Teams over the apron at season start", "0", overCap, 0, 0, "must be 0"));
            m.Add(new("NABL money", "Average payroll as share of the cap", "0.00", payroll, fin.SoftCap ? 0.95 : 0.80, fin.SoftCap ? 1.25 : 1.00, fin.SoftCap ? "NBA ~1.05-1.15" : "hard-cap league"));
            m.Add(new("NABL money", "Teams paying luxury tax", "0.0", taxTeams, fin.SoftCap ? 0 : null, fin.SoftCap ? 10 : null, "NBA ~5-8"));
        }
        m.Add(new("NABL money", "Free agents available at season start", "0", faPool, null, null, ""));
        // Movement (decisions #53-56). NBA: roughly 2-6 draft-and-stash picks a year; a few overseas players bought out
        // each summer; international players are about a quarter to a third of draftees.
        if (!fin.OpenMarket)
        {
            m.Add(new("Player movement", "International share of draft picks", "0.00", intlPicks, 0.15, 0.40, "NBA drafts 2015-25"));
            m.Add(new("Player movement", "Draft picks stashed overseas", "0.0", stashes, 1, 8, "NBA ~2-6"));
        }
        m.Add(new("Player movement", "Overseas players bought out by NABL teams", "0.0", buyouts, 0.5, 8, "NBA a few a summer"));
        // With no draft, NABL clubs fill more of their rosters from the shared free-agent pool (open market).
        m.Add(new("Player movement", "Overseas players joining NABL teams (free agency + buyouts)", "0.0", cameOver, 3, fin.OpenMarket ? 40 : 15,
            fin.OpenMarket ? "open market, 45 leagues to come from: more players cross over without a draft" : "rough estimate: NBA ~5-15 a summer incl. players returning from abroad"));
        m.Add(new("Player movement", "Free agents signed by overseas clubs", "0", signedAbroad, null, null, ""));
        m.Add(new("Player movement", "Top-league free agents signing where they grew up (share)", "0.000", faHome, null, null, "career ties step 5 (D88 A): a tiebreaker"));
        m.Add(new("Player movement", "Top-league free agents signing in their home region, not state (share)", "0.000", faRegion, null, null, ""));
        m.Add(new("Players", "Made-up players sharing a full name with another living player (share)", "0.000", namesShared, 0, 0.01, "D18: rare (review #11: 46 of 463 top-league players)"));
        m.Add(new("Players", "Top-league made-up players whose full name someone else alive has", "0.0", namesTop, null, null, "review #11: 46"));
        // Overseas: EuroLeague ~80-84 pts per team, ACB ~82-85, Turkish BSL ~82-86, NBL ~88-92, CBA ~100-105 (fast, high-scoring).
        foreach (var (name, list) in worldPts)
        {
            // Each league scores at its own level (critic review #2); the check is that level ± 6.
            double target = name switch
            {
                "USA tier 2" => 110, "USA tier 3" => 105, "USA tier 4" => 100, "USA tier 5" => 96,
                _ => Competitions.All.FirstOrDefault(c => c.Name == name)?.PointsPerTeam ?? 80,
            };
            (double lo, double hi) = (target - 6, target + 6);
            m.Add(new("Overseas", $"{name}: points per team per game", "0.0", list, lo, hi, "recent seasons"));
        }
        foreach (var (name, list) in worldCa)
            m.Add(new("Overseas", $"{name}: mean ability (CA)", "0.0", list, list[0] - 6, list[0] + 6, "stable within ±6 of season 1"));
        if (college.Tournaments > 0) college.AddMetrics(m, seasons);
        report.Elapsed = sw.Elapsed;
        return report;
    }

    /// <summary>The longest run of titles by one club in a "year: ABC" champions list.</summary>
    private sealed class Pipeline
    {
        public Pipeline(int cls, DateOnly born, int potential) { Class = cls; Born = born; Potential = potential; }
        public int Class { get; }
        public DateOnly Born { get; }
        public int Potential { get; }
        public int Best { get; set; }
    }

    public static int Streak(IReadOnlyList<string> champions)
    {
        int best = 0, run = 0; string? prev = null;
        foreach (var c in champions)
        {
            var who = c[(c.IndexOf(':') + 2)..];
            run = who == prev ? run + 1 : 1; prev = who;
            if (run > best) best = run;
        }
        return best;
    }
}


/// <summary>K53 (run 445): do Europe's giants stay giants? Each season, for every domestic league abroad with real clubs of more
/// than one standing: the rank correlation of real standing with regular-season wins, and how the league's top-two standing
/// clubs finished and whether one of them won the title.</summary>
public sealed class GiantsTally
{
    public List<double> RankR { get; } = new();
    public List<double> GiantFinish { get; } = new();
    /// <summary>Rank r of real standing with roster strength (the end of each season, before the summer).</summary>
    public List<double> StrengthR { get; } = new();
    /// <summary>The top-two standing clubs' strength above their league's mean.</summary>
    public List<double> GiantGap { get; } = new();
    public int Titles { get; private set; }
    public int GiantTitles { get; private set; }
    public int Seasons => RankR.Count;
    public double GiantTitleShare => Titles == 0 ? 0 : GiantTitles / (double)Titles;
    /// <summary>Per league: its name, then each season's champion and whether it was a top-two standing club.</summary>
    public Dictionary<string, List<(string Abbr, bool Giant)>> ByLeague { get; } = new();

    public void Add(World.GameWorld world)
    {
        var rs = new List<double>(); var finish = new List<double>(); var strengthR = new List<double>(); var gap = new List<double>();
        foreach (var c in world.Playing.Where(c => c.Profile.Kind == World.CompetitionKind.Domestic && c.Clubs.Count > 3 && World.UsaPyramid.Level(c.Key) == 0))
        {
            var standing = c.Clubs.ToDictionary(t => t.Id, t => (double)world.StandingOf(t));
            if (standing.Values.Distinct().Count() < 3) continue;
            var wins = c.Clubs.ToDictionary(t => t.Id, _ => 0.0);
            foreach (var f in c.Season.Fixtures.Where(f => f.Played && f.Stage == World.CompetitionSeason.RegularSeason))
                if (f.WinnerId is int w && wins.ContainsKey(w)) wins[w]++;
            if (wins.Values.Sum() == 0) continue;
            var ids = c.Clubs.Select(t => t.Id).ToList();
            rs.Add(Spearman(ids.Select(i => standing[i]).ToList(), ids.Select(i => wins[i]).ToList()));
            strengthR.Add(Spearman(ids.Select(i => standing[i]).ToList(), c.Clubs.Select(t => World.GameWorld.Strength(t)).ToList()));
            double avg = c.Clubs.Average(t => World.GameWorld.Strength(t));
            // Exactly two per league: ties for second go to the lower id (review).
            var giantIds = ids.OrderByDescending(i => standing[i]).ThenBy(i => i).Take(2).ToHashSet();
            gap.Add(c.Clubs.Where(t => giantIds.Contains(t.Id)).Average(t => World.GameWorld.Strength(t)) - avg);
            var order = ids.OrderByDescending(i => wins[i]).ToList();
            foreach (var g in giantIds) finish.Add(order.IndexOf(g) / (double)Math.Max(1, order.Count - 1));
            if (c.Season.ChampionId is int champ)
            {
                Titles++;
                bool giant = giantIds.Contains(champ);
                if (giant) GiantTitles++;
                (ByLeague.TryGetValue(c.Profile.Name, out var l) ? l : ByLeague[c.Profile.Name] = new()).Add((world.TeamById(champ)?.Abbreviation ?? "?", giant));
            }
        }
        if (rs.Count == 0) return;
        RankR.Add(rs.Average());
        GiantFinish.Add(finish.Average());
        StrengthR.Add(strengthR.Average());
        GiantGap.Add(gap.Average());
    }

    private static double Spearman(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        var rx = Ranks(x); var ry = Ranks(y);
        double mx = rx.Average(), my = ry.Average();
        double num = rx.Zip(ry).Sum(z => (z.First - mx) * (z.Second - my));
        double den = Math.Sqrt(rx.Sum(v => (v - mx) * (v - mx)) * ry.Sum(v => (v - my) * (v - my)));
        return den == 0 ? 0 : num / den;
    }

    private static List<double> Ranks(IReadOnlyList<double> v)
    {
        var r = new double[v.Count];
        var idx = Enumerable.Range(0, v.Count).OrderBy(i => v[i]).ToList();
        for (int i = 0; i < idx.Count;)
        {
            int j = i; while (j + 1 < idx.Count && v[idx[j + 1]] == v[idx[i]]) j++;
            for (int k = i; k <= j; k++) r[idx[k]] = (i + j) / 2.0;
            i = j + 1;
        }
        return r.ToList();
    }
}
