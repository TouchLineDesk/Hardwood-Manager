using System.Diagnostics;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;

namespace Hardwood.Cli;

/// <summary>
/// Console runner for the prototype:
///   hardwood season [--seed N]          generate a league, play 82 games + playoffs, print standings, leaders, averages
///   hardwood game [--seed N] [--log]     generate a league, play one game, print the box score (and play log)
///   hardwood roster [--seed N] [--team ABBR]
///   hardwood audit [--seed N] [--seasons N] [--out report.md] [--full-sim]
///                                        play N seasons (the NBA + world) and check the results against real basketball
///   hardwood fanbases [--seed N]        H476: day-one fan bases, revenue and wage budgets (top league; real clubs abroad)
///   hardwood potentials [--seed N]      H522: the potentials of the made-up under-22s outside the NBA on day one
///   hardwood collegebox [--seed N] [--games N]   K11: the college box score under the full engine (ORB%, TOV%, FTA/FGA, 3PA rate)
///   hardwood lategame [--seed N] [--games N]   K28: intentional fouls late in college and NBA games
///   hardwood madness [--seed N] [--tournaments N] [--weights a,b,c] [--drift below,above] [--out report.md]
///                                        the real Division I alone: March Madness seed results over many tournaments
///   hardwood bench [--seeds 2026,77] [--games 200] [--seasons 5] [--repeat 3] [--out baseline.md] [--skip-career]
///                                        Phase 0's baseline (#596): game, season, world and career timings, save sizes
/// Every command uses the real world (the made-up NABL was removed in v0.74.0, D61 B); `--real` is still accepted and ignored.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var cmd = args.Length > 0 ? args[0] : "season";
        // Phase 0 (#596): the baseline benchmark builds its own worlds.
        if (cmd == "bench") return Bench.Run(args, ArgValue);
        ulong seed = (ulong)(ArgValue(args, "--seed") is { } s ? long.Parse(s) : 2026);
        var today = new DateOnly(2026, 10, 1);

        var (league, gameWorld) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026);

        if (cmd == "audit")
        {
            int seasons = int.Parse(ArgValue(args, "--seasons") ?? "10");
            // Career ties step 5 (D88 A): the A/B for the home pull (0 = off, as before).
            if (ArgValue(args, "--homepull") is { } hp) Hardwood.Core.People.CareerTies.HomePull = double.Parse(hp, System.Globalization.CultureInfo.InvariantCulture);
            var full = args.Contains("--full-sim") ? Hardwood.Core.World.Competitions.All.Select(c => c.Key) : null;
            var report = Hardwood.Core.Audit.BalanceAudit.Run(seed, seasons, full, msg => Console.Error.WriteLine(msg));
            var md = report.ToMarkdown();
            if (ArgValue(args, "--out") is { } outFile) { File.WriteAllText(outFile, md); Console.WriteLine($"Wrote {outFile}"); }
            else Console.WriteLine(md);
            Console.WriteLine(report.Flags.Any() ? $"{report.Flags.Count()} metric(s) out of range: {string.Join(", ", report.Flags.Select(f => f.Name))}" : "All checked metrics in range.");
            return 0;
        }

        if (cmd == "giants")
        {
            // K53 (run 445): do Europe's giants stay giants? `--hold 0` = as before (the standing shapes day one only).
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--hold") is { } h) Hardwood.Core.World.GameWorld.StandingHold = double.Parse(h, inv);
            if (ArgValue(args, "--pull") is { } pl) Hardwood.Core.World.GameWorld.GiantPull = double.Parse(pl, inv);
            if (ArgValue(args, "--scale") is { } sc) Hardwood.Core.World.GameWorld.DayOneStanding = double.Parse(sc, inv);
            if (ArgValue(args, "--luck") is { } lk) Hardwood.Core.World.GameWorld.DayOneLuck = double.Parse(lk, inv);
            int seasons = int.Parse(ArgValue(args, "--seasons") ?? "10");
            var report = Hardwood.Core.Audit.BalanceAudit.Run(seed, seasons, null, msg => Console.Error.WriteLine(msg));
            var g = report.Giants;
            string Span(List<double> l, int from, int to) => l.Count > from ? l.Skip(from).Take(to - from).Average().ToString("0.00", inv) : "-";
            Console.WriteLine($"seed {seed} · {seasons} seasons · hold {Hardwood.Core.World.GameWorld.StandingHold} · pull {Hardwood.Core.World.GameWorld.GiantPull} · scale {Hardwood.Core.World.GameWorld.DayOneStanding} · luck {Hardwood.Core.World.GameWorld.DayOneLuck}");
            Console.WriteLine($"rank r(standing, wins): season 1 {Span(g.RankR, 0, 1)} · 2-5 {Span(g.RankR, 1, 5)} · 6-10 {Span(g.RankR, 5, 10)} · 11+ {Span(g.RankR, 10, 999)}");
            Console.WriteLine($"top-two finish (0 first): season 1 {Span(g.GiantFinish, 0, 1)} · 2-5 {Span(g.GiantFinish, 1, 5)} · 6-10 {Span(g.GiantFinish, 5, 10)} · 11+ {Span(g.GiantFinish, 10, 999)}");
            Console.WriteLine($"rank r(standing, strength): season 1 {Span(g.StrengthR, 0, 1)} · 2-5 {Span(g.StrengthR, 1, 5)} · 6-10 {Span(g.StrengthR, 5, 10)} · 11+ {Span(g.StrengthR, 10, 999)}");
            Console.WriteLine($"top-two strength over league mean: season 1 {Span(g.GiantGap, 0, 1)} · 2-5 {Span(g.GiantGap, 1, 5)} · 6-10 {Span(g.GiantGap, 5, 10)} · 11+ {Span(g.GiantGap, 10, 999)}");
            Console.WriteLine($"domestic titles by a top-two standing club: {g.GiantTitles} of {g.Titles} ({g.GiantTitleShare:0%})");
            foreach (var (key, l) in g.ByLeague.OrderBy(x => x.Key))
                Console.WriteLine($"  {key} ({l.Count(x => x.Giant)}/{l.Count}): {string.Join(" ", l.Select(x => x.Giant ? x.Abbr + "*" : x.Abbr))}");
            if (report.WorldChampions.TryGetValue("EuroLeague", out var el)) Console.WriteLine($"  EuroLeague: {string.Join(" ", el.Select(x => x[(x.IndexOf(':') + 2)..]))}");
            foreach (var row in report.Metrics.Where(x => x.Group == "Overseas" && x.Name.Contains("mean ability"))) Console.WriteLine($"  {row.Name}: {string.Join(" ", row.PerSeason.Select(v => v.ToString("0.0", inv)))}");
            return 0;
        }

        if (cmd == "names")
        {
            // D18 (run 35): shared full names among living made-up players in a new (real) world.
            var gw = gameWorld;
            var everyone = league.AllActivePlayers.Concat(league.FreeAgents).Concat(gw.Players).Concat(gw.College?.Players ?? Enumerable.Empty<Player>()).ToList();
            var (madeUp, sharing) = NameBook.Census(everyone);
            var dup = everyone.GroupBy(p => NameBook.Key(p.FirstName, p.LastName)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            var top = league.AllActivePlayers.ToList();
            int topShare = top.Count(p => !Hardwood.Core.RealWorld.RealNames.IsReal(p.FirstName, p.LastName) && dup.Contains(NameBook.Key(p.FirstName, p.LastName)));
            Console.WriteLine($"living players {everyone.Count}, made up {madeUp}, sharing a full name {sharing} ({sharing / (double)Math.Max(1, madeUp):P1})");
            Console.WriteLine($"top league: {top.Count} players, {topShare} made-up sharing a full name with someone alive");
            foreach (var g in everyone.GroupBy(p => p.Nationality).OrderByDescending(g => g.Count()).Take(80))
                Console.WriteLine($"  {g.Key}: {g.Count()} players, {g.Select(p => NameBook.Key(p.FirstName, p.LastName)).Distinct().Count()} distinct names");
            return 0;
        }

        if (cmd == "realcheck")
        {
            int seasons = int.Parse(ArgValue(args, "--seasons") ?? "3");
            Console.WriteLine(Hardwood.Core.RealWorld.RealCheck.Run(seed, seasons, msg => Console.Error.WriteLine(msg)));
            return 0;
        }

        if (cmd == "calib" && args.Contains("--pros"))
        {
            // K43 (run 220): the pro studio's win chance from the full engine: margin per strength point, the home edge and
            // the residual spread over random NBA pairings, then predicted against actual home wins by decile.
            var sim2 = new GameSimulator(); var rr = new Rng(seed + 1);
            int n = int.Parse(ArgValue(args, "--games") ?? "2000");
            var teams = league.Teams.ToList();
            var xs = new List<(double x, double y)>();
            for (int i = 0; i < n; i++)
            {
                var a = teams[rr.Next(teams.Count)]; var b = teams[rr.Next(teams.Count)];
                if (a == b) continue;
                var r = sim2.Simulate(a, b, Rules.Nba, rr.NextULong());
                xs.Add((Hardwood.Core.World.QuickSim.Strength(a) - Hardwood.Core.World.QuickSim.Strength(b), r.Home.Points - r.Away.Points));
            }
            double mx = xs.Average(t => t.x), my = xs.Average(t => t.y);
            double k = xs.Sum(t => (t.x - mx) * (t.y - my)) / xs.Sum(t => (t.x - mx) * (t.x - mx)), h = my - k * mx;
            double sd = Math.Sqrt(xs.Average(t => Math.Pow(t.y - k * t.x - h, 2)));
            Console.WriteLine($"engine pros: margin per strength point {k:0.000}, home edge {h:0.00}, residual sd {sd:0.00}, n {xs.Count}, gap sd {Math.Sqrt(xs.Average(t => t.x * t.x)):0.0}");
            void Deciles(string name, Func<double, double> chance)
            {
                var rows = xs.Select(t => (p: chance(t.x), won: t.y > 0 ? 1.0 : 0.0)).OrderBy(t => t.p).ToList();
                double worst = 0; var parts = new List<string>();
                for (int d = 0; d < 10; d++)
                {
                    var bin = rows.Skip(d * rows.Count / 10).Take(rows.Count / 10).ToList();
                    double p = bin.Average(t => t.p), a = bin.Average(t => t.won);
                    worst = Math.Max(worst, Math.Abs(p - a)); parts.Add($"{100 * p:0}/{100 * a:0}");
                }
                Console.WriteLine($"  {name}: predicted/actual by decile {string.Join(" ", parts)} · worst gap {100 * worst:0.0} pts");
            }
            // The probit that fits the wins best (log loss over a grid), as a check on the least-squares line.
            double bestA = 0, bestB = 0, bestL = double.MaxValue;
            for (double a = 0.030; a <= 0.070; a += 0.001)
                for (double b = 0.0; b <= 0.40; b += 0.01)
                {
                    double ll = 0;
                    foreach (var (x, y) in xs) { double p = Math.Clamp(Hardwood.Core.Engine.GameFlow.Phi(a * x + b), 1e-6, 1 - 1e-6); ll -= y > 0 ? Math.Log(p) : Math.Log(1 - p); }
                    if (ll < bestL) (bestL, bestA, bestB) = (ll, a, b);
                }
            Console.WriteLine($"  best probit: Phi({bestA:0.000} x gap + {bestB:0.00}) · least squares gives Phi({k / sd:0.000} x gap + {h / sd:0.00})");
            Deciles("studio now", x => Hardwood.Core.Season.StudioShow.ProChance(x));
            var big = xs.Where(t => Math.Abs(t.x) >= 30).ToList();
            if (big.Count > 0)
                Console.WriteLine($"  gaps of 30+: {big.Count} games, favourite predicted {100 * big.Average(t => Math.Max(Hardwood.Core.Season.StudioShow.ProChance(t.x), 1 - Hardwood.Core.Season.StudioShow.ProChance(t.x))):0.0}%"
                    + $", won {100.0 * big.Count(t => t.x * t.y > 0) / big.Count:0.0}%");
            return 0;
        }

        if (cmd == "calib")
        {
            var gen = new Hardwood.Core.Generation.PlayerGenerator(new Rng(5), 2_000_000);
            var c = Hardwood.Core.College.CollegeWorld.Generate(gen, new Rng(seed), today);
            var sim2 = new GameSimulator(); var rr = new Rng(seed + 1);
            double sxy = 0, sxx = 0, sres = 0; int n = int.Parse(ArgValue(args, "--games") ?? "2000");
            var xs = new List<(double x, double y)>();
            for (int i = 0; i < n; i++)
            {
                var a = c.Programs[rr.Next(c.Programs.Count)]; var b = c.Programs[rr.Next(c.Programs.Count)];
                if (a == b) continue;
                var r = sim2.Simulate(a, b, Rules.CollegeNeutral, rr.NextULong());
                double x = Hardwood.Core.World.QuickSim.Strength(a) - Hardwood.Core.World.QuickSim.Strength(b), y = r.Home.Points - r.Away.Points;
                xs.Add((x, y)); sxy += x * y; sxx += x * x;
            }
            double k = sxy / sxx;
            foreach (var (x, y) in xs) sres += (y - k * x) * (y - k * x);
            Console.WriteLine($"engine college: margin per strength point {k:0.000}, residual sd {Math.Sqrt(sres / xs.Count):0.00}, n {xs.Count}, mean gap sd {Math.Sqrt(xs.Average(t => t.x * t.x)):0.0}");
            return 0;
        }

        if (cmd == "fanbases")
        {
            // H476 (run 425): day-one fan bases, revenue and wage budgets as a new career sets them (the session's money stream),
            // the top league in order, then the real clubs abroad by standing.
            Hardwood.Core.Jobs.Board.EnsureOwnersAndCoaches(league, gameWorld, seed);
            var moneyRng = new Rng(seed ^ 0x4D4F4E4559UL);
            Budgets.Initialize(league.Teams, 1, moneyRng);
            foreach (var c in gameWorld.Competitions.Where(c => c.Clubs.Count > 0)) Budgets.Initialize(c.Clubs, c.Profile.SalaryScale, moneyRng);
            var nba = league.Teams.OrderByDescending(t => t.Money.FanBase).ToList();
            foreach (var t in nba)
                Console.WriteLine($"{t.Abbreviation,-4} fans {t.Money.FanBase,5:0.0}  anchor {FanBases.Anchor(t)?.ToString("0.0") ?? "-",5}  market {FanBases.MarketOf(t)?.ToString("0.0") ?? "-",5}  titles {FanBases.RealTitles(t)?.ToString() ?? "-",2}  seats {t.ArenaCapacity,6:N0}  revenue {Budgets.Money(t.Money.Revenue),6}  wages {Budgets.Money(t.Money.WageBudget),6}");
            double Corr(IReadOnlyList<Team> ts, Func<Team, double> f)
            {
                var x = ts.Select(f).ToList(); var y = ts.Select(t => t.Money.FanBase).ToList();
                double mx = x.Average(), my = y.Average();
                return x.Zip(y).Sum(z => (z.First - mx) * (z.Second - my)) / Math.Sqrt(x.Sum(v => (v - mx) * (v - mx)) * y.Sum(v => (v - my) * (v - my)));
            }
            var withMarket = nba.Where(t => FanBases.MarketOf(t) != null).ToList();
            Console.WriteLine($"top league: r(fans, ln market) {Corr(withMarket, t => Math.Log(FanBases.MarketOf(t)!.Value)):0.00}, r(fans, seats) {Corr(nba, t => t.ArenaCapacity):0.00}, "
                + $"top five {string.Join(" ", nba.Take(5).Select(t => t.Abbreviation))}, bottom five {string.Join(" ", nba.TakeLast(5).Select(t => t.Abbreviation))}");
            var abroad = gameWorld.Competitions.SelectMany(c => c.Clubs).Where(t => Hardwood.Core.World.RealClubs.Of(t) != null).DistinctBy(t => t.Id).ToList();
            foreach (var g in abroad.GroupBy(t => Hardwood.Core.World.RealClubs.Of(t)!.Standing).OrderByDescending(g => g.Key))
                Console.WriteLine($"abroad standing {g.Key,2}: {g.Count(),3} clubs, fans mean {g.Average(t => t.Money.FanBase):0.0} (min {g.Min(t => t.Money.FanBase):0}, max {g.Max(t => t.Money.FanBase):0})"
                    + (g.Key >= 7 ? "  " + string.Join(", ", g.Select(t => $"{t.Abbreviation} {t.Money.FanBase:0}")) : ""));
            if (abroad.Count > 3) Console.WriteLine($"abroad: r(fans, standing) {Corr(abroad, t => Hardwood.Core.World.RealClubs.Of(t)!.Standing):0.00}, r(fans, seats) {Corr(abroad, t => t.ArenaCapacity):0.00}");
            return 0;
        }

        if (cmd == "potentials")
        {
            // H522 (run 411): the potential of the made-up under-22s outside the NBA (abroad and the USA pyramid) on day one:
            // how many share the top value, how many distinct values, and the share past the top league's prime line.
            var day = new DateOnly(2026, 10, 1);
            var young = gameWorld.Competitions.SelectMany(c => c.Clubs).SelectMany(t => t.Roster).DistinctBy(p => p.Id)
                .Where(p => !Hardwood.Core.RealWorld.RealNames.IsReal(p.FirstName, p.LastName) && p.Age(day) < 22).ToList();
            int top = young.Max(p => p.PotentialAbility);
            Console.WriteLine($"under-22s outside the NBA: {young.Count}; potential max {top} ({young.Count(p => p.PotentialAbility == top)} at it), "
                + $"at 124 {young.Count(p => p.PotentialAbility == 124)}, distinct {young.Select(p => p.PotentialAbility).Distinct().Count()}, "
                + $">= {ContractMarket.PrimeLine} {young.Count(p => p.PotentialAbility >= ContractMarket.PrimeLine)}, "
                + $"headroom (PA-CA) mean {young.Average(p => p.PotentialAbility - p.CurrentAbility):0.0}, 0-headroom {young.Count(p => p.PotentialAbility == p.CurrentAbility)}");
            foreach (var g in young.GroupBy(p => p.PotentialAbility / 4 * 4).OrderBy(g => g.Key))
                Console.WriteLine($"  PA {g.Key}-{g.Key + 3}: {g.Count()}");
            return 0;
        }

        if (cmd == "schemefits")
        {
            // Run 194: the raw fit scores of every defensive scheme and the press, over top-9 rotations (mean and 4 SD),
            // for the pros' clubs and the college programs, to set Systems.DefCenter/DefSpread and PressCenter/PressSpread.
            void Row(string name, List<IReadOnlyCollection<Player>> rots, bool college)
            {
                string Stat(Func<IReadOnlyCollection<Player>, double> f) { var v = rots.Select(f).ToList(); double m = v.Average(); double sd = Math.Sqrt(v.Average(x => (x - m) * (x - m))); return $"{m:0.00}/{4 * sd:0.00}"; }
                Console.WriteLine($"{name} ({rots.Count}): " + string.Join(" · ", Enum.GetValues<DefensiveScheme>().Where(d => d != DefensiveScheme.Man).Select(d => $"{d} {Stat(r => Systems.Raw(d, r))}"))
                    + $" · press {Stat(Systems.PressRaw)}");
                // Run 351: the offensive systems too (OffCenter/OffSpread, OffCenterCollege/OffSpreadCollege).
                Console.WriteLine("   systems: " + string.Join(" · ", Enum.GetValues<OffensiveSystem>().Where(o => o != OffensiveSystem.Balanced).Select(o => $"{o} {Stat(r => Systems.Raw(o, r))}")));
                Console.WriteLine("   system fits now: " + string.Join(" · ", Enum.GetValues<OffensiveSystem>().Select(o => $"{o} {rots.Average(r => Systems.Fit(o, r, college)):0.00}")));
                Console.WriteLine("   fits now: " + string.Join(" · ", Enum.GetValues<DefensiveScheme>().Select(d => $"{d} {rots.Average(r => Systems.Fit(d, r, college)):0.00}")) + $" · press {rots.Average(r => Systems.PressFit(r)):0.00}");
            }
            Row("pros", league.Teams.Select(t => (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null)).ToList(), false);
            Row("college", gameWorld.College!.Programs.Select(t => (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null)).ToList(), true);
            if (args.Contains("--leagues"))
            {
                // H517 (run 410): every league's rotations against its level (mean CA of the top-9), to fit the systems'
                // and schemes' centres as a line in the league's level.
                FitLevel Lvl(string name, int offset) => name == "NBA" ? default : new FitLevel(FitLevel.LevelOf(offset));
                void Lv(string name, int offset, List<IReadOnlyCollection<Player>> rots)
                {
                    if (rots.Count == 0) return;
                    double ca = rots.Average(r => r.Average(p => (double)p.CurrentAbility));
                    Console.WriteLine($"LV {name} n={rots.Count} off={offset} ca={ca:0.0} lvl={FitLevel.LevelOf(offset):0.0} "
                        + string.Join(" ", Enum.GetValues<OffensiveSystem>().Where(o => o != OffensiveSystem.Balanced).Select(o => $"{o}={rots.Average(r => Systems.Raw(o, r)):0.00}"))
                        + " " + string.Join(" ", Enum.GetValues<DefensiveScheme>().Where(d => d != DefensiveScheme.Man).Select(d => $"{d}={rots.Average(r => Systems.Raw(d, r)):0.00}"))
                        + " | fits " + string.Join(" ", Enum.GetValues<OffensiveSystem>().Select(o => $"{o}={rots.Average(r => Systems.Fit(o, r, Lvl(name, offset))):0.00}"))
                        + " " + string.Join(" ", Enum.GetValues<DefensiveScheme>().Take(4).Select(d => $"{d}={rots.Average(r => Systems.Fit(d, r, Lvl(name, offset))):0.00}")));
                }
                Lv("NBA", 0, league.Teams.Select(t => (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null)).ToList());
                foreach (var c in gameWorld.Competitions.Where(c => c.Profile.Kind == Hardwood.Core.World.CompetitionKind.Domestic && c.Clubs.Count > 0))
                    Lv(c.Key, c.Profile.StrengthOffset, c.Clubs.Where(t => t.Roster.Count >= 5).Select(t => (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null)).ToList());
            }
            return 0;
        }

        if (cmd == "collegebox")
        {
            // K11 (run 134): the college box score under the full engine, over the season's own scheduled games.
            var cw = gameWorld.College!;
            int n = int.Parse(ArgValue(args, "--games") ?? "600");
            var games = cw.Season.Games.Where(Hardwood.Core.College.CollegeWorld.IsRegularSeason).Take(n).ToList();
            // D91 C part 3 (run 415): --liveball / --credit override college's live-ball clock and its trip credit for an A/B.
            var ccfg = EngineConfig.Default;
            var cinv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--liveball") is { } clb) ccfg.CollegeLiveBallClock = double.Parse(clb, cinv);
            if (ArgValue(args, "--credit") is { } ccr) ccfg.CollegeLiveBallTripCredit = double.Parse(ccr, cinv);
            var sim = new GameSimulator(ccfg); var rr = new Rng(seed + 7);
            double pts = 0, fga = 0, tpa = 0, fta = 0, ftm = 0, orb = 0, drb = 0, tov = 0, pf = 0, fgm = 0, tpm = 0, poss = 0, ast = 0; int teams = 0;
            int homeWins = 0; double mpp = 0, sxx = 0; var xs = new List<(double x, double y)>();
            // Run 194: who plays which scheme, who presses, and what the press does to the team facing it.
            var schemes = new Dictionary<DefensiveScheme, int>(); int presses = 0; double vsTov = 0, vsPoss = 0, vsPts = 0, pressPace = 0; int vsN = 0, pressGames = 0;
            double pressWinsOver = 0; int pressDecided = 0;
            foreach (var g in games)
            {
                var h = cw.Program(g.HomeId)!; var a = cw.Program(g.AwayId)!;
                var r = sim.Simulate(h, a, cw.GameRules(g), rr.NextULong());
                if (r.Home.Points > r.Away.Points) homeWins++;
                foreach (var (t, b, o) in new[] { (h, r.Home, r.Away), (a, r.Away, r.Home) })
                {
                    schemes[t.Tactic.Scheme] = schemes.GetValueOrDefault(t.Tactic.Scheme) + 1;
                    if (!t.Tactic.FullCourtPress) continue;
                    presses++; vsN++; vsTov += o.Turnovers; vsPoss += o.FGA - o.OReb + o.Turnovers + 0.44 * o.FTA; vsPts += o.Points;
                }
                if (h.Tactic.FullCourtPress != a.Tactic.FullCourtPress)
                {
                    var pt = h.Tactic.FullCourtPress ? h : a;
                    double edge = Hardwood.Core.World.QuickSim.Strength(pt) - Hardwood.Core.World.QuickSim.Strength(pt == h ? a : h);
                    bool won = (r.Home.Points > r.Away.Points) == (pt == h);
                    pressWinsOver += (won ? 1 : 0) - 1 / (1 + Math.Exp(-edge * 0.12)); pressDecided++;
                }
                if (h.Tactic.FullCourtPress || a.Tactic.FullCourtPress) { pressGames++; pressPace += (r.Home.FGA - r.Home.OReb + r.Home.Turnovers + 0.44 * r.Home.FTA + r.Away.FGA - r.Away.OReb + r.Away.Turnovers + 0.44 * r.Away.FTA) / 2; }
                foreach (var (b, o) in new[] { (r.Home, r.Away), (r.Away, r.Home) })
                {
                    teams++; pts += b.Points; fga += b.FGA; fgm += b.FGM; tpa += b.ThreePA; tpm += b.ThreePM; fta += b.FTA; ftm += b.FTM;
                    tov += b.Turnovers; pf += b.Fouls; ast += b.Assists;
                    orb += b.OReb; drb += o.DReb; poss += b.FGA - b.OReb + b.Turnovers + 0.44 * b.FTA;
                }
                double x = Hardwood.Core.World.QuickSim.Strength(h) - Hardwood.Core.World.QuickSim.Strength(a);
                xs.Add((x, r.Home.Points - r.Away.Points)); mpp += x * (r.Home.Points - r.Away.Points); sxx += x * x;
            }
            double k = mpp / sxx, hp = xs.Average(t => t.y - k * t.x), sres = Math.Sqrt(xs.Average(t => Math.Pow(t.y - k * t.x - hp, 2)));
            Console.WriteLine($"college full engine, seed {seed}, {games.Count} games ({teams} team-games)");
            Console.WriteLine($"  points {pts / teams:0.0} a side · possessions {poss / teams:0.0} · ORtg {100 * pts / poss:0.0}");
            Console.WriteLine($"  ORB% {100 * orb / (orb + drb):0.0} · TOV% {100 * tov / poss:0.0} · FTA/FGA {100 * fta / fga:0.0} · 3PA rate {100 * tpa / fga:0.0}");
            Console.WriteLine($"  FG% {100 * fgm / fga:0.0} · 3P% {100 * tpm / Math.Max(1, tpa):0.0} · FT% {100 * ftm / Math.Max(1, fta):0.0} · fouls {pf / teams:0.0} · FTA {fta / teams:0.0} · assists {ast / teams:0.0}");
            Console.WriteLine($"  home wins {100.0 * homeWins / games.Count:0.0}% · margin per strength point {k:0.000} · home edge {hp:0.0} · residual sd {sres:0.00}");
            Console.WriteLine("  schemes: " + string.Join(" · ", schemes.OrderByDescending(x => x.Value).Select(x => $"{Systems.Name(x.Key)} {100.0 * x.Value / teams:0.0}%")));
            if (vsN > 0)
                Console.WriteLine($"  press: {100.0 * presses / teams:0.0}% of team-games · facing it: TOV% {100 * vsTov / vsPoss:0.0}, ORtg {100 * vsPts / vsPoss:0.0} · possessions in press games {pressPace / Math.Max(1, pressGames):0.0}"
                    + $" · pressers' wins over expectation {100 * pressWinsOver / Math.Max(1, pressDecided):+0.0;-0.0}% ({pressDecided} games)");
            return 0;
        }

        if (cmd == "fibabox")
        {
            // D91 C part 3 (run 415): the 40-minute games' box line (FIBA club rules and the national-team rules) with the
            // league's clubs, paired fixtures, so a live-ball clock A/B (--liveball, --credit) reads possessions and points.
            int n = int.Parse(ArgValue(args, "--games") ?? "600");
            var fcfg = EngineConfig.Default;
            var finv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--liveball") is { } flb) fcfg.CollegeLiveBallClock = double.Parse(flb, finv);
            if (ArgValue(args, "--credit") is { } fcr) fcfg.CollegeLiveBallTripCredit = double.Parse(fcr, finv);
            var fsim = new GameSimulator(fcfg);
            var clubs = league.Teams.ToList();
            foreach (var (name, rules) in new[] { ("FIBA", Rules.Fiba), ("FIBA national", Rules.FibaNational) })
            {
                var fr = new Rng(seed + 13);
                double pts = 0, poss = 0, tov = 0, orb = 0, fta = 0; int sides = 0, ot = 0;
                for (int i = 0; i < n; i++)
                {
                    var h = clubs[i % clubs.Count]; var a = clubs[(i * 7 + 3) % clubs.Count]; if (a == h) a = clubs[(i + 1) % clubs.Count];
                    var r = fsim.Simulate(h, a, rules, fr.NextULong());
                    if (r.Overtimes > 0) ot++;
                    foreach (var b in new[] { r.Home, r.Away })
                    { sides++; pts += b.Points; poss += b.FGA - b.OReb + b.Turnovers + 0.44 * b.FTA; tov += b.Turnovers; orb += b.OReb; fta += b.FTA; }
                }
                Console.WriteLine($"{name}, seed {seed}, {n} games: points {pts / sides:0.0} a side · possessions {poss / sides:0.0} · turnovers {tov / sides:0.0} · OREB {orb / sides:0.0} · FTA {fta / sides:0.0} · OT {100.0 * ot / n:0.0}%");
            }
            return 0;
        }

        if (cmd == "timeouts")
        {
            // #1064 (run 168): how often benches call timeouts under the full engine, and why. NBA games from the league's
            // own clubs; college games from the season's own schedule.
            int n = int.Parse(ArgValue(args, "--games") ?? "400");
            var sim = new GameSimulator(); var rr = new Rng(seed + 11);
            void Report(string name, IEnumerable<GameResult> results)
            {
                var list = results.ToList();
                int sides = list.Count * 2;
                var calls = list.SelectMany(r => r.Timeouts).ToList();
                double pts = list.Average(r => (r.Home.Points + r.Away.Points) / 2.0);
                Console.WriteLine($"{name}: {list.Count} games · timeouts a side {calls.Count / (double)sides:0.00} " +
                    $"(stop a run {calls.Count(c => c.Reason == TimeoutReason.StopRun) / (double)sides:0.00}, last play {calls.Count(c => c.Reason == TimeoutReason.LastPlay) / (double)sides:0.00}, late {calls.Count(c => c.Reason == TimeoutReason.LatePlay) / (double)sides:0.00}, breather {calls.Count(c => c.Reason == TimeoutReason.Breather) / (double)sides:0.00}, clock {calls.Count(c => c.Reason is TimeoutReason.StopClock or TimeoutReason.SetDefense) / (double)sides:0.00}) · " +
                    $"games with none {100.0 * list.Count(r => r.Timeouts.Count == 0) / list.Count:0}% · points a side {pts:0.0} · OT {100.0 * list.Count(r => r.Overtimes > 0) / list.Count:0.0}%");
                // K38 (run 208): the late-game misuses the critic saw, and the media timeouts.
                int last = list.Count == 0 ? 0 : list[0].Periods;
                bool Final(TimeoutCall c) => c.Period >= last;
                int Margin(TimeoutCall c) => c.Home ? c.HomeScore - c.AwayScore : c.AwayScore - c.HomeScore;
                Console.WriteLine($"    down 15+ in the last 2:00: {calls.Count(c => Final(c) && c.Clock <= 120 && Margin(c) <= -15)} · " +
                    $"breathers in the last 4:00 within 3: {calls.Count(c => Final(c) && c.Clock <= 240 && Math.Abs(Margin(c)) <= 3 && c.Reason == TimeoutReason.Breather)} · " +
                    $"media timeouts a game {list.Average(r => r.MediaTimeouts.Count):0.00} · margin {list.Average(r => Math.Abs(r.Home.Points - r.Away.Points)):0.0}");
            }
            var nbaTeams = league.Teams.ToList();
            Report("NBA", Enumerable.Range(0, n).Select(i => { var h = nbaTeams[i % nbaTeams.Count]; var a = nbaTeams[(i * 7 + 3) % nbaTeams.Count]; if (a == h) a = nbaTeams[(i + 1) % nbaTeams.Count]; return sim.Simulate(h, a, Rules.Nba, rr.NextULong()); }));
            var fibaTeams = nbaTeams;
            Report("FIBA rules", Enumerable.Range(0, n / 2).Select(i => { var h = fibaTeams[i % fibaTeams.Count]; var a = fibaTeams[(i * 5 + 1) % fibaTeams.Count]; if (a == h) a = fibaTeams[(i + 1) % fibaTeams.Count]; return sim.Simulate(h, a, Rules.Fiba, rr.NextULong()); }));
            var cw = gameWorld.College!;
            Report("College", cw.Season.Games.Where(Hardwood.Core.College.CollegeWorld.IsRegularSeason).Take(n)
                .Select(g => sim.Simulate(cw.Program(g.HomeId)!, cw.Program(g.AwayId)!, cw.GameRules(g), rr.NextULong())));
            return 0;
        }

        if (cmd == "boxline")
        {
            // H394 (run 389): the NBA's box line and scoring spread over a real-world regular season under the engine's
            // NBA rules: per team-game averages against real targets, how many players average 28+ (min 50 games), and the
            // top scorers. Pro-only overrides for an A/B (college keeps its own College* values): --tov, --oreb, --sharp,
            // --cap, --over, --starcap, --starbonus, --rebpow (H537), --stretch (D84 B).
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--tov") is { } tv) cfg.TurnoverBase = double.Parse(tv, inv);
            if (ArgValue(args, "--oreb") is { } ob) cfg.OffensiveReboundBase = double.Parse(ob, inv);
            if (ArgValue(args, "--sharp") is { } sh) cfg.UsageSharpness = double.Parse(sh, inv);
            if (ArgValue(args, "--cap") is { } cp) cfg.MaxShotShare = double.Parse(cp, inv);
            if (ArgValue(args, "--over") is { } ov) cfg.ShotShareOverCap = double.Parse(ov, inv);
            if (ArgValue(args, "--starcap") is { } sc) cfg.StarAbilityCap = double.Parse(sc, inv);
            if (ArgValue(args, "--starbonus") is { } sb) cfg.StarShareBonus = double.Parse(sb, inv);
            if (ArgValue(args, "--stretch") is { } st) cfg.HalfCourtStretch = double.Parse(st, inv); // D84 B (run 409)
            if (ArgValue(args, "--liveball") is { } lb) cfg.LiveBallClock = double.Parse(lb, inv); // D91 C (run 412)
            if (ArgValue(args, "--rebpow") is { } rpw) cfg.ReboundSharePower = double.Parse(rpw, inv);
            if (ArgValue(args, "--famk") is { } fk) cfg.FamiliarityLogit = double.Parse(fk, inv); // K52 (run 463): 0 = no familiarity
            // H609 + H599 (run 465): the thief weights; --stlpow 2 --gampow 1 --stldecay 1 = the old pick.
            if (ArgValue(args, "--stlpow") is { } spw) cfg.StealRatingPower = double.Parse(spw, inv);
            if (ArgValue(args, "--gampow") is { } gpw) cfg.StealGamblePower = double.Parse(gpw, inv);
            if (ArgValue(args, "--stldecay") is { } sdc) cfg.StealRepeatDecay = double.Parse(sdc, inv);
            // H271 + H581 (run 443): the three-point zones' base (added to both) and the shooting knobs.
            if (ArgValue(args, "--three") is { } th) { double d = double.Parse(th, inv); cfg.ZoneBaseLogit = cfg.ZoneBaseLogit.Select((x, z) => z >= 3 ? x + d : x).ToArray(); }
            if (ArgValue(args, "--two") is { } tw) { double d = double.Parse(tw, inv); cfg.ZoneBaseLogit = cfg.ZoneBaseLogit.Select((x, z) => z < 3 ? x + d : x).ToArray(); }
            if (ArgValue(args, "--threerate") is { } tr) { double k = double.Parse(tr, inv); cfg.ZoneBaseWeight = cfg.ZoneBaseWeight.Select((x, z) => z >= 3 ? x * k : x).ToArray(); }
            if (ArgValue(args, "--skill") is { } sk) cfg.SkillBeta = double.Parse(sk, inv);
            if (ArgValue(args, "--threeshare") is { } ts) cfg.ThreeSkillShare = double.Parse(ts, inv);
            if (ArgValue(args, "--knee") is { } kn) cfg.ShotSkillKnee = double.Parse(kn, inv);
            if (ArgValue(args, "--above") is { } ab) cfg.ShotSkillAboveKnee = double.Parse(ab, inv);
            var rng = new Rng(seed ^ 0xABCDEF);
            var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
            var outcome = new SeasonSimulator(rng, cfg).Run(league, schedule);
            var games = outcome.RegularSeason;
            Console.WriteLine($"boxline seed {seed}: {games.Count} games");
            Console.WriteLine(LeagueAverages.From(games).Report());
            var tot = new Dictionary<Player, (int g, int pts, int reb, double min, int fgm, int fga, int tpm, int tpa)>();
            foreach (var g in games)
            foreach (var box in new[] { g.Home, g.Away })
            foreach (var l in box.Lines.Where(l => l.Seconds > 0))
            {
                var t = tot.GetValueOrDefault(l.Player);
                tot[l.Player] = (t.g + 1, t.pts + l.Points, t.reb + l.Rebounds, t.min + l.Minutes, t.fgm + l.FGM, t.fga + l.FGA, t.tpm + l.ThreePM, t.tpa + l.ThreePA);
            }
            var qual = tot.Where(kv => kv.Value.g >= 50).Select(kv => (p: kv.Key, ppg: (double)kv.Value.pts / kv.Value.g, rpg: (double)kv.Value.reb / kv.Value.g,
                fg: kv.Value.fga == 0 ? 0 : (double)kv.Value.fgm / kv.Value.fga, tp: kv.Value.tpa == 0 ? 0 : (double)kv.Value.tpm / kv.Value.tpa,
                tpa: (double)kv.Value.tpa / kv.Value.g)).ToList();
            Console.WriteLine($"28+ ppg: {qual.Count(x => x.ppg >= 28)}   25+ ppg: {qual.Count(x => x.ppg >= 25)}   20+ ppg: {qual.Count(x => x.ppg >= 20)}   12+ rpg: {qual.Count(x => x.rpg >= 12)}");
            Console.WriteLine("top: " + string.Join(", ", qual.OrderByDescending(x => x.ppg).Take(8).Select(x => $"{x.p.LastName} {x.ppg:F1} ({x.fg:.000}/{x.tp:.000})")));
            // H581 (run 443): the scorers' efficiency. Real 2024-25: 20+ scorers about .48 FG and .36 from three; volume
            // shooters (5+ threes a game) at .40+: about a dozen; 7+ threes a game on .52+ from the field: none.
            var top20 = qual.Where(x => x.ppg >= 20).ToList();
            var vol = qual.Where(x => x.tpa >= 5).ToList();
            Console.WriteLine($"20+ scorers: {top20.Count}, FG {(top20.Count == 0 ? 0 : top20.Average(x => x.fg)):.000}, 3P {(top20.Count == 0 ? 0 : top20.Where(x => x.tpa >= 2).DefaultIfEmpty().Average(x => x.tp)):.000}   " +
                $"5+ 3PA at .400+: {vol.Count(x => x.tp >= 0.40)} of {vol.Count}   7+ 3PA on .520+ FG: {qual.Count(x => x.tpa >= 7 && x.fg >= 0.52)}");
            Console.WriteLine("reb: " + string.Join(", ", qual.OrderByDescending(x => x.rpg).Take(4).Select(x => $"{x.p.LastName} {x.rpg:F1}")));
            // H609 + H599 (run 465): who steals. Real 2024-25: about 3 players at 2.0+ a game (50+ games), the leaders
            // defensive specialists (Daniels 3.0); scorers like Brunson under 1.2; an 11-steal game twice in 50 years.
            var stl = new Dictionary<Player, (int g, int s)>();
            int bestGame = 0; string bestWho = "";
            foreach (var g in games)
            foreach (var box in new[] { g.Home, g.Away })
            foreach (var l in box.Lines.Where(l => l.Seconds > 0))
            {
                var t = stl.GetValueOrDefault(l.Player);
                stl[l.Player] = (t.g + 1, t.s + l.Steals);
                if (l.Steals > bestGame) (bestGame, bestWho) = (l.Steals, l.Player.LastName);
            }
            var spg = stl.Where(kv => kv.Value.g >= 50).Select(kv => (p: kv.Key, v: (double)kv.Value.s / kv.Value.g)).ToList();
            var realStl = Hardwood.Core.RealWorld.RealPlayers.Rate().GroupBy(r => r.Line.Name).ToDictionary(r => r.Key, r => r.First().Rates["STL"]);
            string Real(Player p) => realStl.TryGetValue(p.Name, out var r) ? $" [real {r:F1}/36]" : "";
            Console.WriteLine($"2.0+ spg: {spg.Count(x => x.v >= 2.0)}   1.5+ spg: {spg.Count(x => x.v >= 1.5)}   most in a game: {bestGame} ({bestWho})");
            Console.WriteLine("stl: " + string.Join(", ", spg.OrderByDescending(x => x.v).Take(8).Select(x => $"{x.p.LastName} {x.v:F2} (st {x.p.Attributes[Attr.Steal]}, gam {x.p.Tendencies.GambleSteals}){Real(x.p)}")));
            var scorers = qual.OrderByDescending(x => x.ppg).Take(10).Select(x => x.p).ToHashSet();
            Console.WriteLine("top-10 scorers' spg: " + string.Join(", ", spg.Where(x => scorers.Contains(x.p)).OrderByDescending(x => x.v).Select(x => $"{x.p.LastName} {x.v:F2} (st {x.p.Attributes[Attr.Steal]}, gam {x.p.Tendencies.GambleSteals})")));
            return 0;
        }

        // Run 551: the real players' assists, rebounds and blocks against their real rates.
        double? Num(string a) => ArgValue(args, a) is { } v ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : null;
        if (cmd == "unicorns") return UnicornCount.Run(league, gameWorld, seed, int.Parse(ArgValue(args, "--ab") ?? "0"), Num("--pass"), Num("--own"), args.Contains("--nba"));
        if (cmd == "playerlines") return PlayerLines.Run(league, seed, ArgValue(args, "--dump"));

        if (cmd == "firstoption")
        {
            // H453: who takes the shots. A real-world NBA regular season under the engine, set against each player's real
            // shooting volume (Basketball-Reference, this season and last, per 36): how many clubs' first option (the most
            // shots a game, 40+ games) is the man who leads them in real life, how often he is in their real top two, the
            // correlation of shots per 36, the order of each club's eight busiest men, and the misses. Overrides for an A/B:
            // --sc (shot creation's weight), --rolepow (how hard a role steers shots); --dump file.csv writes every player.
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--sc") is { } sc) cfg.ShotCreationUsageWeight = double.Parse(sc, inv);
            if (ArgValue(args, "--rolepow") is { } rp) cfg.RoleUsagePower = double.Parse(rp, inv);
            var real = Hardwood.Core.RealWorld.RealPlayers.Rate().ToDictionary(r => r.Line.Name, r => r);
            var rng = new Rng(seed ^ 0xABCDEF);
            var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
            var games = new SeasonSimulator(rng, cfg).Run(league, schedule).RegularSeason;
            var tot = new Dictionary<Player, (int g, int fga, double min, Team team, int tpa)>();
            foreach (var g in games)
            foreach (var box in new[] { g.Home, g.Away })
            foreach (var l in box.Lines.Where(l => l.Seconds > 0))
            {
                var t = tot.GetValueOrDefault(l.Player);
                tot[l.Player] = (t.g + 1, t.fga + l.FGA, t.min + l.Minutes, box.Team, t.tpa + l.ThreePA);
            }
            if (ArgValue(args, "--dump") is { } dump)
                File.WriteAllLines(dump, new[] { "name,team,role,g,min,simfga36,realfga36,realfta36,realmin,realmpg,ca,sc,tp,cs,bh,pm,mr,lay,pf,habit,gotow,sim3pa36,real3pa36,t3" }
                    .Concat(tot.Where(kv => kv.Value.g >= 40 && real.ContainsKey(kv.Key.Name)).Select(kv =>
                    {
                        var p = kv.Key; var r = real[p.Name]; var a = p.Attributes; var tac = kv.Value.team.Tactic;
                        return string.Join(",", p.Name.Replace(",", ""), kv.Value.team.Abbreviation, tac.RoleOf(p), kv.Value.g, (kv.Value.min / kv.Value.g).ToString("F1", inv),
                            (kv.Value.fga / kv.Value.min * 36).ToString("F2", inv), r.Rates["FGA"].ToString("F2", inv), r.Rates["FTA"].ToString("F2", inv), r.Rates["Min"].ToString("F0", inv), r.Minutes.ToString("F1", inv),
                            p.CurrentAbility, a[Attr.ShotCreation], a[Attr.ThreePoint], a[Attr.CloseShot], a[Attr.BallHandling], a[Attr.PostMoves], a[Attr.MidRange], a[Attr.Layup], p.Tendencies.PassFirst, p.Tendencies.ShotHabit,
                            GameSimulator.GoToWeight(p, tac, null, cfg).ToString("F2", inv),
                            (kv.Value.tpa / kv.Value.min * 36).ToString("F2", inv), r.Rates["3PA"].ToString("F2", inv), p.Tendencies.ThreePointRate);
                    })));
            Console.WriteLine(Hardwood.Core.Audit.FirstOptionCheck.Report(tot.Select(kv => (kv.Key, kv.Value.g, kv.Value.fga, kv.Value.min, kv.Value.team)).ToList(), real, seed));
            return 0;
        }

        if (cmd == "availability")
        {
            // H357 (run 391): who plays. A real-world NBA regular season under the engine (no transfers): players who play all
            // 82, 70+ and under 60 (of those who played at all), the games of the men who average 30+ minutes, and the games
            // each club's roster misses hurt. Real 2024-25/2025-26: 11 and 18 players at 82; 273-536 games missed a club.
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--injury") is { } ir) cfg.InjuryBaseRate = double.Parse(ir, inv);
            if (ArgValue(args, "--dnp") is { } dn) cfg.CoachDecisionChance = double.Parse(dn, inv);
            if (ArgValue(args, "--vet") is { } vt) { var v = vt.Split(','); cfg.VeteranRestBase = double.Parse(v[0], inv); cfg.VeteranRestPerYear = double.Parse(v[1], inv); cfg.VeteranRestMax = double.Parse(v[2], inv); }
            if (ArgValue(args, "--star") is { } st) cfg.StarRestChance = double.Parse(st, inv);
            if (ArgValue(args, "--mindays") is { } md) cfg.InjuryMinDays = int.Parse(md, inv);
            if (ArgValue(args, "--severe") is { } sv) cfg.SevereInjuryWeightScale = double.Parse(sv, inv);
            if (ArgValue(args, "--days") is { } dy) cfg.InjuryDaysScale = double.Parse(dy, inv);
            if (ArgValue(args, "--sdays") is { } sd) cfg.SevereInjuryDaysScale = double.Parse(sd, inv);
            if (args.Contains("--fresh")) cfg.TirednessCarries = false;   // S3 (run 504): the A/B's "before"
            var rng = new Rng(seed ^ 0xABCDEF);
            var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
            var outcome = new SeasonSimulator(rng, cfg).Run(league, schedule);
            var games = outcome.RegularSeason;
            var gp = new Dictionary<Player, (int g, double min)>();
            foreach (var g in games)
            foreach (var box in new[] { g.Home, g.Away })
            foreach (var l in box.Lines.Where(l => l.Seconds > 0))
            {
                var t = gp.GetValueOrDefault(l.Player);
                gp[l.Player] = (t.g + 1, t.min + l.Minutes);
            }
            int injuries = games.Sum(g => g.Injuries.Count);
            int longOnes = games.Sum(g => g.Injuries.Count(x => x.injury.Severity >= InjurySeverity.Severe));
            int lasting = games.Sum(g => g.Injuries.Count(x => x.injury.AttributeLoss > 0));
            // Games each injury cost: the club's games from the day after it to the day before his return.
            var dates = games.SelectMany(g => new[] { (t: g.Home.Team, d: g.Date) , (t: g.Away.Team, d: g.Date) })
                .Where(x => x.d != null).GroupBy(x => x.t).ToDictionary(x => x.Key, x => x.Select(y => y.d!.Value).OrderBy(d => d).ToList());
            int missed = 0;
            foreach (var g in games)
            foreach (var (pl, inj) in g.Injuries)
            {
                var team = g.Home.Lines.Any(l => l.Player == pl) ? g.Home.Team : g.Away.Team;
                missed += dates[team].Count(d => d > inj.Occurred && d < inj.ReturnDate);
            }
            var heavy = gp.Where(kv => kv.Value.min / kv.Value.g >= 30).Select(kv => kv.Value.g).ToList();
            Console.WriteLine($"availability seed {seed}: {games.Count} games, {gp.Count} players played");
            Console.WriteLine($"82 games: {gp.Count(kv => kv.Value.g >= 82)}   70+: {gp.Count(kv => kv.Value.g >= 70)}   under 60: {gp.Count(kv => kv.Value.g < 60)}");
            var iron = gp.Where(kv => kv.Value.g >= 82).Select(kv => kv.Value.min / kv.Value.g).ToList();
            Console.WriteLine($"the 82s by minutes: under 15 {iron.Count(m => m < 15)} · 15-25 {iron.Count(m => m is >= 15 and < 25)} · 25-30 {iron.Count(m => m is >= 25 and < 30)} · 30+ {iron.Count(m => m >= 30)}");
            Console.WriteLine($"30+ mpg: {heavy.Count} players, mean games {(heavy.Count == 0 ? 0 : heavy.Average()):0.0}, at 82 {heavy.Count(x => x >= 82)}");
            Console.WriteLine($"injuries a club {injuries / (double)league.Teams.Count:0.0}   games missed hurt a club {missed / (double)league.Teams.Count:0}   " +
                $"severe+ {longOnes} ({lasting} with lasting loss) in the league");
            // S3 (run 504): back-to-backs. A club on the second night of a back-to-back against a rested one (two days or more
            // off): its win share and margin; the stars' (top-two minutes) points and minutes on those nights against the rest.
            var played = new Dictionary<Team, HashSet<DateOnly>>();
            foreach (var g in games) if (g.Date is { } gd) foreach (var t in new[] { g.Home.Team, g.Away.Team }) { if (!played.TryGetValue(t, out var hs)) played[t] = hs = new(); hs.Add(gd); }
            bool B2b(Team t, DateOnly d) => played[t].Contains(d.AddDays(-1));
            bool Rested(Team t, DateOnly d) => !played[t].Contains(d.AddDays(-1)) && !played[t].Contains(d.AddDays(-2));
            int bw = 0, bn = 0; double bm = 0; int fsits = 0, fsitsB2b = 0;
            var starTired = new List<(double pts, double min)>(); var starRest = new List<(double pts, double min)>();
            var top2 = gp.GroupBy(kv => kv.Key.TeamId).ToDictionary(x => x.Key ?? -1, x => x.OrderByDescending(kv => kv.Value.min).Take(2).Select(kv => kv.Key).ToHashSet());
            foreach (var g in games)
            {
                if (g.Date is not { } d) continue;
                foreach (var (us, them) in new[] { (g.Home, g.Away), (g.Away, g.Home) })
                {
                    bool b2b = B2b(us.Team, d);
                    if (b2b && Rested(them.Team, d)) { bn++; int m = us.Points - them.Points; bm += m; if (m > 0) bw++; }
                    foreach (var l in us.Lines)
                    {
                        if (!top2.TryGetValue(us.Team.Id, out var stars) || !stars.Contains(l.Player)) continue;
                        bool hurt = l.Player.InjuryHistory.Any(i => i.Occurred <= d && i.ReturnDate > d);
                        if (l.Seconds <= 0 && !hurt) { fsits++; if (b2b) fsitsB2b++; continue; }
                        if (l.Seconds <= 0) continue;
                        (b2b ? starTired : starRest).Add((l.Points, l.Minutes));
                    }
                }
            }
            Console.WriteLine($"back-to-back v rested: {bn} games, win share {(bn == 0 ? 0 : bw / (double)bn):0.000}, margin {(bn == 0 ? 0 : bm / bn):+0.00;-0.00}");
            Console.WriteLine($"stars (top-two minutes) on back-to-backs: {(starTired.Count == 0 ? 0 : starTired.Average(x => x.pts)):0.0} pts in {(starTired.Count == 0 ? 0 : starTired.Average(x => x.min)):0.0} min; " +
                $"other nights {(starRest.Count == 0 ? 0 : starRest.Average(x => x.pts)):0.0} in {(starRest.Count == 0 ? 0 : starRest.Average(x => x.min)):0.0}; fit nights sat {fsits} ({fsitsB2b} on back-to-backs)");
            return 0;
        }

        if (cmd == "planrange")
        {
            // D82 B (run 403): what a plan is worth. Every NBA club against opponents in turn (copies, no date, so no injuries;
            // paired game seeds), under three plans: the computer coach's best (CoachAi.PlanFor), its worst (the last system and
            // scheme of its own ranking against the opponent's expected plan) and the baseline (Balanced, man-to-man). Net points
            // per 100 for each, and the gaps. Overrides for an A/B: --fitk (multiplies both fit logits), --mk (MatchupLogit).
            // Add --college to play college programs from the season's schedule instead.
            int per = int.Parse(ArgValue(args, "--games") ?? "40");
            int opps = int.Parse(ArgValue(args, "--opps") ?? "6");
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--fitk") is { } fk) { double k = double.Parse(fk, inv); cfg.SystemFitLogit *= k; cfg.SchemeFitLogit *= k; }
            bool college = args.Contains("--college");
            if (ArgValue(args, "--mk") is { } mk) { if (college) cfg.CollegeMatchupLogit = double.Parse(mk, inv); else cfg.MatchupLogit = double.Parse(mk, inv); }   // review L1: college reads its own
            if (college && gameWorld.College == null) { Console.WriteLine("planrange --college: this world has no college game"); return 1; }
            var rules = Rules.Nba;
            List<Team> teams;
            if (college)
            {
                var cw = gameWorld.College!;
                teams = cw.Programs.OrderBy(p => p.Name).Where((_, i) => i % 12 == 0).ToList();
                rules = cw.GameRules(cw.Season.Games.First(Hardwood.Core.College.CollegeWorld.IsRegularSeason));
            }
            else if (ArgValue(args, "--league") is { } lk)
            {
                // H517 (run 410): a league abroad or in the pyramid, its clubs measured against their own league (or, with
                // --nbascale, against the NBA's rotations as before).
                var comp = gameWorld.Competitions.FirstOrDefault(c => c.Key == lk && c.Clubs.Count > 0);
                if (comp == null) { Console.WriteLine($"planrange --league: no league {lk}"); return 1; }
                gameWorld.SyncFitLevels();
                if (args.Contains("--nbascale")) foreach (var t in comp.Clubs) t.FitLeague = null;
                teams = comp.Clubs.ToList(); rules = comp.Profile.Rules;
            }
            else teams = league.Teams.ToList();
            Tactic Plan(Team us, OffensiveSystem sys, DefensiveScheme sch)
            {
                var t = TacticProjection.Clone(us.Tactic);
                t.Auto = false; t.AssistantPlans = false; t.HalftimeAdjust = false;
                t.System = sys; t.Scheme = sch; t.Roles.Clear(); t.StarStopperId = null; t.DoubleStar = false;
                t.Matchups = null; t.Assignments = null; t.FullCourtPress = false;
                return t;
            }
            var bests = new List<double>(); var worsts = new List<double>(); var bases = new List<double>();
            var fitOnly = new List<double>();
            for (int i = 0; i < teams.Count; i++)
            {
                var us = teams[i];
                var rot = CoachAi.Rotation(us, null);
                if (rot.Count < 5) continue;
                for (int j = 1; j <= opps; j++)
                {
                    var opp = teams[(i + j * 7) % teams.Count];
                    if (opp == us) continue;
                    var (theirSys, theirSch) = CoachAi.PlanFor(opp, us, null, college);
                    var best = CoachAi.PlanFor(us, opp, null, college);
                    var lvl = FitLevel.Between(us, opp, college);
                    var worst = (CoachAi.RankSystems(rot, theirSch, lvl)[^1], CoachAi.RankSchemes(rot, theirSys, lvl)[^1]);
                    var byFit = (CoachAi.RankSystems(rot, null, lvl)[0], CoachAi.RankSchemes(rot, null, lvl)[0]);
                    double Net(OffensiveSystem s, DefensiveScheme d) =>
                        TacticProjection.Project(us, Plan(us, s, d), opp, rules, null, per, cfg) is { } l ? l.ScoredPer100 - l.AllowedPer100 : double.NaN;
                    double b = Net(best.system, best.scheme), w = Net(worst.Item1, worst.Item2), z = Net(OffensiveSystem.Balanced, DefensiveScheme.Man);
                    double f = Net(byFit.Item1, byFit.Item2);
                    if (double.IsNaN(b) || double.IsNaN(w) || double.IsNaN(z) || double.IsNaN(f)) continue;
                    bests.Add(b); worsts.Add(w); bases.Add(z); fitOnly.Add(f);
                }
            }
            if (bests.Count < 2) { Console.WriteLine($"planrange: only {bests.Count} pairings played; try more --opps"); return 1; }   // review L2
            double Se(IEnumerable<double> x) { var a = x.ToList(); double m = a.Average(); return Math.Sqrt(a.Sum(y => (y - m) * (y - m)) / (a.Count - 1) / a.Count); }
            var bw = bests.Zip(worsts, (a, b) => a - b).ToList(); var bz = bests.Zip(bases, (a, b) => a - b).ToList(); var fz = fitOnly.Zip(bases, (a, b) => a - b).ToList();
            var bf = bests.Zip(fitOnly, (a, b) => a - b).ToList();
            Console.WriteLine($"planrange {(college ? "college" : ArgValue(args, "--league") is { } lk2 ? lk2 + (args.Contains("--nbascale") ? " (NBA scale)" : "") : "NBA")} seed {seed}: {bests.Count} pairings x {per} games · fit x{cfg.SystemFitLogit / 0.16:0.##} (system {cfg.SystemFitLogit:0.###}, scheme {cfg.SchemeFitLogit:0.###}) · matchup x{(college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit):0.##}");
            Console.WriteLine($"net per 100: best {bests.Average():+0.00;-0.00} · fit only {fitOnly.Average():+0.00;-0.00} · baseline {bases.Average():+0.00;-0.00} · worst {worsts.Average():+0.00;-0.00}");
            Console.WriteLine($"best - worst {bw.Average():0.00} (se {Se(bw):0.00}) · best - baseline {bz.Average():0.00} (se {Se(bz):0.00}) · fit only - baseline {fz.Average():0.00} (se {Se(fz):0.00}) · matchup's part (best - fit only) {bf.Average():0.00} (se {Se(bf):0.00})");
            return 0;
        }

        if (cmd == "liveadvice")
        {
            // Run 543 (Danny's clarity rule for the match screen): is the bench's advice true? A trial inside the game: every four
            // minutes one kind of choice is looked at, a coin decides whether the coach takes it or leaves things alone, and the
            // points of the next four minutes are counted. "Good" must beat leaving it, "Poor" must do worse, and the gain promised
            // should be about the gain seen. --games, --college, --window (seconds), --kind sub|offence|defence|matchup|shout|tip,
            // --set (matchups: from pairs dealt at random instead of the usual ones), --by (each change on its own).
            int games = int.Parse(ArgValue(args, "--games") ?? "2000");
            double window = double.Parse(ArgValue(args, "--window") ?? "240", System.Globalization.CultureInfo.InvariantCulture);
            string? only = ArgValue(args, "--kind");
            bool college = args.Contains("--college");
            var rules = college ? gameWorld.College!.GameRules(gameWorld.College.Season.Games.First(Hardwood.Core.College.CollegeWorld.IsRegularSeason)) : Rules.Nba;
            var teams = college ? gameWorld.College!.Programs.OrderBy(p => p.Name).Where((_, i) => i % 8 == 0).ToList() : league.Teams.ToList();
            var rng = new Rng(seed ^ 0x543);
            // Per kind and tag, taken or left: windows, points for and against and their trips, and the sum of squares of the net.
            var cells = new SortedDictionary<string, (int N, double Net, double Sq, double Promised)>(StringComparer.Ordinal);
            var points = new List<(string Kind, string What, double Promised, bool Taken, double Net)>();
            if (args.Contains("--follow"))
            {
                // Run 545: whole games. A coin decides whether the coach takes every tip the match screen's one line gives him, with its
                // rests between them, or leaves the game to his assistant. --tips subs|plans takes only those.
                string? which = ArgValue(args, "--tips");
                var nets = new[] { new List<double>(), new List<double>() }; int took = 0;
                for (int g = 0; g < games; g++)
                {
                    int i = rng.Next(teams.Count), j = (i + 1 + rng.Next(teams.Count - 1)) % teams.Count;
                    if (TacticProjection.Take(teams[i], teams[i].Tactic, teams[j], null) is not { } snap) continue;
                    var (us, them) = (snap.Us, snap.Them);
                    if (args.Contains("--anyplan")) { us.Tactic.Auto = us.Tactic.AssistantPlans = us.Tactic.HalftimeAdjust = false; (us.Tactic.System, us.Tactic.Scheme) = (rng.Pick(Enum.GetValues<OffensiveSystem>()), rng.Pick(Tactics.Schemes(college))); }
                    bool home = rng.Chance(0.5), follow = rng.Chance(0.5);
                    var live = new GameSimulator().StartLive(home ? us : them, home ? them : us, rules, rng.NextULong());
                    int trips = 0, planAt = -99, subsAt = -99;
                    while (live.Step())
                    {
                        trips++;
                        if (!follow || live.Complete) continue;
                        var floor = (home ? live.HomeOnCourt : live.AwayOnCourt).ToList(); var their = (home ? live.AwayOnCourt : live.HomeOnCourt).ToList();
                        if (floor.Count != 5 || their.Count != 5) continue;
                        var box = home ? live.Result.Home : live.Result.Away;
                        var bench = which != "plans" && trips - subsAt >= LiveAdvice.Rest && !live.LineupPending(us) ? us.Roster.Where(p => !floor.Contains(p) && !box.LineFor(p).FouledOut).ToList() : new List<Player>();
                        if (LiveAdvice.Best(FloorSide.Of(us, them, floor, live.EnergyOf, college), FloorSide.Of(them, us, their, live.EnergyOf, college), bench, which != "subs" && trips - planAt >= LiveAdvice.Rest, live.Config, college) is not { } tip) continue;
                        took++;
                        if (tip.In != null) { live.RequestLineup(us, floor.Select(x => x == tip.Out ? tip.In : x)); subsAt = trips; }
                        else { (us.Tactic.System, us.Tactic.Scheme) = (tip.System ?? us.Tactic.System, tip.Scheme ?? us.Tactic.Scheme); planAt = trips; }
                    }
                    nets[follow ? 1 : 0].Add(200.0 * (home ? live.HomeScore - live.AwayScore : live.AwayScore - live.HomeScore) / Math.Max(1, trips));
                }
                double Se(List<double> x) { double m = x.Average(); return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / x.Count / x.Count); }
                Console.WriteLine($"liveadvice --follow {which ?? "all"} {(college ? "college" : "NBA")} seed {seed}: followed {nets[1].Average():+0.0;-0.0} ({nets[1].Count} games, {took / (double)Math.Max(1, nets[1].Count):0.0} tips a game) · left alone {nets[0].Average():+0.0;-0.0} ({nets[0].Count}) · gain {nets[1].Average() - nets[0].Average():+0.0;-0.0} (se {Math.Sqrt(Math.Pow(Se(nets[0]), 2) + Math.Pow(Se(nets[1]), 2)):0.0}) points per 100 trips");
                return 0;
            }
            if (only == "play")
            {
                // Run 547: called plays. A coin decides, trip by trip, whether one play of a tag picked at random is called; the points of
                // that one trip are counted. --every: a coach who calls the best play on every trip against one who never does, whole
                // games. --pick N: calls only what is Good, at most once in N trips.
                // --timeout (run 549): only the trips that follow a timeout of our own, the last two minutes' too.
                bool every = args.Contains("--every"), afterOurs = args.Contains("--timeout"); int gap = int.Parse(ArgValue(args, "--pick") ?? "0");
                var cell = new SortedDictionary<string, (int N, double Sum, double Sq, double Promised)>(StringComparer.Ordinal);
                void Add(string key, double net, double promised) { var c = cell.GetValueOrDefault(key); cell[key] = (c.N + 1, c.Sum + net, c.Sq + net * net, c.Promised + promised); }
                var bests = new List<double>(); int goodLooks = 0, looks = 0, calls = 0, callers = 0; double most = 0; var strengths = new List<(double S, bool Good)>();
                for (int g = 0; g < games; g++)
                {
                    int i = rng.Next(teams.Count), j = (i + 1 + rng.Next(teams.Count - 1)) % teams.Count;
                    if (TacticProjection.Take(teams[i], teams[i].Tactic, teams[j], null) is not { } snap) continue;
                    var (us, them) = (snap.Us, snap.Them);
                    bool home = rng.Chance(0.5), follow = rng.Chance(0.5);
                    var live = new GameSimulator().StartLive(home ? us : them, home ? them : us, rules, rng.NextULong());
                    int trips = 0, last = -99, tripStart = 0; (string Key, double Promised, bool Call)? on = null; bool ours = false, best = false;
                    int Score() => home ? live.HomeScore : live.AwayScore;
                    double full = rules.GameMinutes * 60.0;
                    while (!live.Complete)
                    {
                        // Our trip is next? Then look.
                        ours = trips > 0 && live.Result.HomeBall == home && !live.BreakNext;
                        if (afterOurs)
                        {
                            if (ours && rng.Chance(0.12)) live.RequestTimeout(us);
                            int had = live.Result.Timeouts.Count; live.OpenTrip();
                            ours = live.Result.Timeouts.Count > had && live.Result.Timeouts[^1].Home == home && live.OpenBall == home && !live.OpenNeedsThree;
                        }
                        on = null;
                        if (ours)
                        {
                            var floor = (home ? live.HomeOnCourt : live.AwayOnCourt).ToList(); var their = (home ? live.AwayOnCourt : live.HomeOnCourt).ToList();
                            if (floor.Count == 5 && their.Count == 5 && (every || gap > 0 ? follow : (afterOurs || live.Result.Elapsed < full - 120) && live.PlayRead(us) < 0.25))
                            {
                                var a = FloorSide.Of(us, them, floor, live.EnergyOf, college); var b = FloorSide.Of(them, us, their, live.EnergyOf, college);
                                var read = new LiveAdvice.PlayBench(a, b, live.Config, college);
                                var all = PlayCalling.All.SelectMany(p => floor.Select(m => (P: p, M: m, G: read.Gain(p, m, live.PlayRead(us)).Total))).OrderByDescending(x => x.G).ToList();
                                if (every || gap > 0)
                                {
                                    if (every || all[0].G >= LiveAdvice.Notable && trips - last >= gap * 2) { live.RequestPlay(us, all[0].P, all[0].M); calls++; last = trips; }
                                }
                                else
                                {
                                    bests.Add(all[0].G); looks++; bool good = all[0].G >= LiveAdvice.Notable; if (good) goodLooks++;
                                    strengths.Add((us.Roster.OrderByDescending(p => p.CurrentAbility).Take(8).Average(p => p.CurrentAbility), good));
                                    // Mostly the best play there is (the one a coach would call); else any play of a tag.
                                    bool top = rng.Chance(0.65), call = rng.Chance(0.5);
                                    var pick = top ? all[0] : rng.Pick(rng.Pick(all.GroupBy(x => LiveAdvice.Tag(x.G)).OrderBy(x => x.Key).ToList()).ToList());
                                    if (call) { live.RequestPlay(us, pick.P, pick.M); calls++; }
                                    on = ($"{LiveAdvice.Tag(pick.G),-5}", pick.G, call); best = top;
                                }
                            }
                        }
                        tripStart = Score(); int ran = live.Result.CalledPlays.Count;
                        live.Step(); trips++;
                        if (on is { } w)
                        {
                            // A break never runs the play: such a trip counts on neither side.
                            bool didRun = live.Result.CalledPlays.Count > ran;
                            live.CancelPlay(us);
                            if (!w.Call || didRun) { Add($"{w.Key} {(w.Call ? "called" : "left")}", 100.0 * (Score() - tripStart), w.Promised); if (best) Add($"best  {(w.Call ? "called" : "left")}", 100.0 * (Score() - tripStart), w.Promised); }
                            if (w.Call && didRun) { var r = live.Result.CalledPlays[^1]; Add($"~{r.Play,-10} {(r.GotIt ? "his" : r.Shot ? "taken away" : "no shot")}", 100.0 * r.Points, 0); }
                        }
                    }
                    if (every || gap > 0)
                    {
                        Add(follow ? "followed" : "left", 200.0 * (home ? live.HomeScore - live.AwayScore : live.AwayScore - live.HomeScore) / Math.Max(1, trips), 0);
                        if (follow) { callers++; most += (home ? live.Result.Home : live.Result.Away).Lines.Max(l => l.Points); }
                        else Add("~top scorer when left", (home ? live.Result.Home : live.Result.Away).Lines.Max(l => l.Points), 0);
                    }
                }
                double SeOf((int N, double Sum, double Sq, double Promised) c) => Math.Sqrt((c.Sq / c.N - Math.Pow(c.Sum / c.N, 2)) / c.N);
                Console.WriteLine($"liveadvice play {(every ? "every trip" : gap > 0 ? $"Good only, once in {gap}" : afterOurs ? "after our timeout" : "one trip")} {(college ? "college" : "NBA")} seed {seed}: {games} games, {calls} calls");
                void Row(string name, string y, string n)
                {
                    if (!cell.TryGetValue(y, out var a) || !cell.TryGetValue(n, out var b)) return;
                    Console.WriteLine($"  {name} called {a.Sum / a.N,6:0.0} ({a.N}) · left {b.Sum / b.N,6:0.0} ({b.N}) · gain {a.Sum / a.N - b.Sum / b.N,6:+0.0;-0.0} (se {Math.Sqrt(Math.Pow(SeOf(a), 2) + Math.Pow(SeOf(b), 2)):0.0}) · promised {(a.Promised + b.Promised) / (a.N + b.N),6:+0.0;-0.0}");
                }
                foreach (var tag in new[] { "best ", "Good ", "Ok   ", "Poor " }) Row(tag, $"{tag} called", $"{tag} left");
                Row("game ", "followed", "left");
                foreach (var (k, c) in cell.Where(x => x.Key[0] == '~')) Console.WriteLine($"  {k} {c.Sum / c.N:0.0} ({c.N})");
                if (callers > 0) Console.WriteLine($"  top scorer when followed {most / callers:0.0}");
                if (looks > 0)
                {
                    bests.Sort(); var mid = strengths.Select(x => x.S).OrderBy(x => x).ElementAt(looks / 2);
                    Console.WriteLine($"  a Good play on {100.0 * goodLooks / looks:0}% of trips (weaker half {100.0 * strengths.Where(x => x.S < mid).Average(x => x.Good ? 1 : 0):0}%, stronger {100.0 * strengths.Where(x => x.S >= mid).Average(x => x.Good ? 1 : 0):0}%) · the best is worth {bests[looks / 10]:0.0} / {bests[looks / 2]:0.0} / {bests[looks * 9 / 10]:0.0} (tenth, middle, ninetieth)");
                }
                return 0;
            }
            string[] kinds = only != null ? new[] { only } : new[] { "sub", "offence", "defence", "matchup" };
            for (int g = 0; g < games; g++)
            {
                int i = rng.Next(teams.Count), j = (i + 1 + rng.Next(teams.Count - 1)) % teams.Count;
                if (TacticProjection.Take(teams[i], teams[i].Tactic, teams[j], null) is not { } snap) continue;
                var (us, them) = (snap.Us, snap.Them);
                us.Tactic.Auto = false; us.Tactic.AssistantPlans = false; us.Tactic.HalftimeAdjust = false;
                (us.Tactic.System, us.Tactic.Scheme) = (rng.Pick(Enum.GetValues<OffensiveSystem>()), rng.Pick(Tactics.Schemes(college)));
                bool home = rng.Chance(0.5);
                var live = new GameSimulator().StartLive(home ? us : them, home ? them : us, rules, rng.NextULong());
                var cfg = live.Config;
                (string Kind, string What, double Promised, bool Taken, Action? Undo, double Until, int For, int Against, int Trips)? on = null;
                int trips = 0;
                double full = rules.GameMinutes * 60.0;
                while (true)
                {
                    double t = live.Result.Elapsed;
                    int For() => home ? live.HomeScore : live.AwayScore; int Against() => home ? live.AwayScore : live.HomeScore;
                    if (on is { } w && (t >= w.Until || live.Complete))
                    {
                        w.Undo?.Invoke();
                        if (t >= w.Until && trips - w.Trips >= 10)
                        {
                            // Only the end of the floor the choice is about (a sub: both), so the other end's luck isn't counted.
                            double net = 200.0 * ((w.Kind is "sub" or "offence" or "shout" or "tip" ? For() - w.For : 0) - (w.Kind == "offence" ? 0 : Against() - w.Against)) / (trips - w.Trips);
                            var key = $"{w.Kind,-8} {LiveAdvice.Tag(w.Promised, w.Kind == "matchup"),-5} {(w.Taken ? "taken" : "left")}";
                            var c = cells.GetValueOrDefault(key);
                            cells[key] = (c.N + 1, c.Net + net, c.Sq + net * net, c.Promised + w.Promised);
                            points.Add((w.Kind, w.What, w.Promised, w.Taken, net));
                        }
                        on = null;
                    }
                    if (on == null && t > 0 && t < full - window - 60 && Math.Abs(For() - Against()) < 20)
                    {
                        var floor = (home ? live.HomeOnCourt : live.AwayOnCourt).ToList(); var their = (home ? live.AwayOnCourt : live.HomeOnCourt).ToList();
                        var a = FloorSide.Of(us, them, floor, live.EnergyOf, college); var b = FloorSide.Of(them, us, their, live.EnergyOf, college);
                        string kind = rng.Pick(kinds);
                        var tac = us.Tactic;
                        var choices = new List<(string What, double Gain, Func<Action?> Do)>();
                        if (kind == "offence")
                            foreach (var opt in Enum.GetValues<OffensiveSystem>().Where(x => x != tac.System))
                                choices.Add(($"{tac.System}>{opt}", LiveAdvice.Offence(a, b, them.Tactic.Scheme, tac.System, opt, cfg, college).Total, () => { var was = tac.System; tac.System = opt; return () => tac.System = was; }));
                        else if (kind == "defence")
                            foreach (var opt in Tactics.Schemes(college).Where(x => x != tac.Scheme))
                                choices.Add(($"{tac.Scheme}>{opt}", LiveAdvice.Defence(a, b, them.Tactic.System, tac.Scheme, opt, cfg, college).Total, () => { var was = tac.Scheme; tac.Scheme = opt; return () => tac.Scheme = was; }));
                        else if (kind == "sub")
                        {
                            var box = home ? live.Result.Home : live.Result.Away;
                            foreach (var o in floor)
                            foreach (var p in us.Roster.Where(p => !floor.Contains(p) && !box.LineFor(p).FouledOut))
                            {
                                var next = floor.Select(x => x == o ? p : x).ToList();
                                choices.Add(($"{Math.Min(4, Math.Abs((int)p.PrimaryPosition - (int)o.PrimaryPosition))}", LiveAdvice.Sub(a, o, p, b, cfg, college).Total, () => { live.RequestLineup(us, next); return null; }));
                            }
                        }
                        else if (kind == "tip")
                        {
                            // The assistant's one line: the best change there is, when it is a Good one.
                            var box = home ? live.Result.Home : live.Result.Away;
                            var bench = us.Roster.Where(p => !floor.Contains(p) && !box.LineFor(p).FouledOut).ToList();
                            if (LiveAdvice.Best(a, b, bench, true, cfg, college) is { } tip)
                                choices.Add((tip.In != null ? "sub" : tip.System != null ? "offence" : "defence", tip.Gain, () =>
                                {
                                    if (tip.In != null) { live.RequestLineup(us, floor.Select(x => x == tip.Out ? tip.In : x)); return null; }
                                    var (o, d) = (tac.System, tac.Scheme);
                                    (tac.System, tac.Scheme) = (tip.System ?? o, tip.Scheme ?? d);
                                    return () => (tac.System, tac.Scheme) = (o, d);
                                }));
                        }
                        else if (kind == "shout")
                        {
                            foreach (var info in Hardwood.Core.Presentation.Shouts.All)
                            {
                                choices.Add((info.Label, 0, () => { var was = Hardwood.Core.Presentation.Shouts.Apply(tac, info.Shout, rules.OneAndOne ? tac.Pace : Paces.Nba); return () => Hardwood.Core.Presentation.Shouts.Cancel(tac, was); }));
                            }
                        }
                        else if (!Tactics.IsZone(tac.Scheme))
                        {
                            var (x, y) = (floor.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).ToList(), their.OrderBy(p => p.PrimaryPosition).ThenBy(p => p.Id).ToList());
                            var now = Enumerable.Range(0, 5).ToDictionary(k => y[k].Id, k => x[k]);
                            tac.StarStopperId = null;
                            // --set: the matchups now are the coach's own, dealt at random, and stay on when he leaves things alone.
                            bool own = args.Contains("--set");
                            if (own) { var men = x.ToList(); rng.Shuffle(men); now = Enumerable.Range(0, 5).ToDictionary(k => y[k].Id, k => men[k]); x = men; tac.Matchups = now.ToDictionary(kv => kv.Key, kv => kv.Value.Id); }
                            for (int m = 0; m < 5; m++)
                            for (int n = m + 1; n < 5; n++)
                            {
                                var next = new Dictionary<int, Player>(now) { [y[m].Id] = x[n], [y[n].Id] = x[m] };
                                choices.Add(("swap", LiveAdvice.Guards(a, b, now, next, own, cfg), () => { tac.Matchups = next.ToDictionary(kv => kv.Key, kv => kv.Value.Id); return () => tac.Matchups = null; }));
                            }
                        }
                        // Any choice of its tag, since the page shows them all.
                        if (choices.Count > 0)
                        {
                            var groups = choices.GroupBy(c => LiveAdvice.Tag(c.Gain, kind == "matchup")).OrderBy(x => x.Key).ToList();
                            var tag = rng.Pick(groups).Key;
                            var pool = groups.Single(x => x.Key == tag).OrderByDescending(c => c.Gain).ToList();
                            var pick = rng.Pick(pool);
                            bool take = rng.Chance(0.5);
                            on = (kind, pick.What, pick.Gain, take, take ? pick.Do() : () => { if (kind == "matchup") tac.Matchups = null; }, t + window, For(), Against(), trips);
                        }
                    }
                    if (!live.Step()) { if (live.Complete && on == null) break; if (live.Complete) { on?.Undo?.Invoke(); break; } }
                    trips++;
                }
            }
            Console.WriteLine($"liveadvice {(college ? "college" : "NBA")} seed {seed}: {games} games, {points.Count} windows of {window:0} s, tags at {LiveAdvice.Notable:0.#} points per 100 trips");
            foreach (var kind in kinds)
            {
                foreach (var tag in new[] { AdviceTag.Good, AdviceTag.Ok, AdviceTag.Poor })
                {
                    var (y, n) = (cells.GetValueOrDefault($"{kind,-8} {tag,-5} taken"), cells.GetValueOrDefault($"{kind,-8} {tag,-5} left"));
                    if (y.N < 2 || n.N < 2) continue;
                    double Var((int N, double Net, double Sq, double Promised) c) => (c.Sq / c.N - Math.Pow(c.Net / c.N, 2)) / c.N;
                    Console.WriteLine($"  {kind,-8} {tag,-5} taken {y.Net / y.N,6:+0.0;-0.0} ({y.N}) · left {n.Net / n.N,6:+0.0;-0.0} ({n.N}) · gain {y.Net / y.N - n.Net / n.N,6:+0.0;-0.0} (se {Math.Sqrt(Var(y) + Var(n)):0.0}) · promised {(y.Promised + n.Promised) / (y.N + n.N),6:+0.0;-0.0}");
                }
                // How much of the promise comes true: the taken windows' slope less the left ones'.
                (double B, double Se) Slope(bool taken)
                {
                    var q = points.Where(p => p.Kind == kind && p.Taken == taken).ToList();
                    if (q.Count < 10) return (0, 0);
                    double mx = q.Average(p => p.Promised), my = q.Average(p => p.Net), sxx = q.Sum(p => Math.Pow(p.Promised - mx, 2));
                    double sl = q.Sum(p => (p.Promised - mx) * (p.Net - my)) / sxx;
                    return (sl, Math.Sqrt(q.Sum(p => Math.Pow(p.Net - my - sl * (p.Promised - mx), 2)) / (q.Count - 2) / sxx));
                }
                var (s1, s0) = (Slope(true), Slope(false));
                Console.WriteLine($"  {kind,-8} each point promised brings {s1.B - s0.B:0.00} (se {Math.Sqrt(s1.Se * s1.Se + s0.Se * s0.Se):0.00})");
                static double Spread(List<(string Kind, string What, double Promised, bool Taken, double Net)> q) { double m = q.Average(p => p.Net); return q.Sum(p => (p.Net - m) * (p.Net - m)) / q.Count / q.Count; }
                if (args.Contains("--by"))
                    foreach (var h in points.Where(p => p.Kind == kind).GroupBy(p => p.What).OrderBy(x => x.Key, StringComparer.Ordinal))
                    {
                        var (ty, tn) = (h.Where(p => p.Taken).ToList(), h.Where(p => !p.Taken).ToList());
                        if (ty.Count > 20 && tn.Count > 20) Console.WriteLine($"      {h.Key,-32} gain {ty.Average(p => p.Net) - tn.Average(p => p.Net),6:+0.0;-0.0} (se {Math.Sqrt(Spread(ty) + Spread(tn)):0.0}) · promised {h.Average(p => p.Promised),6:+0.0;-0.0} ({h.Min(p => p.Promised):+0.0;-0.0} to {h.Max(p => p.Promised):+0.0;-0.0}) ({h.Count()})");
                    }
            }
            return 0;
        }

        if (cmd == "slidercost")
        {
            // #1350 (run 405): what the offensive glass and defensive aggression sliders are worth. Every NBA club (or, with
            // --college, every 12th program) against opponents in turn, playing its own tactic with one slider moved to 0, 50 or
            // 100 (paired game seeds, copies, no injuries). Prints net points per 100, points allowed per 100, fouls and turnovers
            // forced, per setting. Overrides for an A/B: --runout, --backedge, --foulk.
            int per = int.Parse(ArgValue(args, "--games") ?? "40");
            int opps = int.Parse(ArgValue(args, "--opps") ?? "4");
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--runout") is { } ro) cfg.GlassRunOut = double.Parse(ro, inv);
            if (ArgValue(args, "--liveball") is { } lbs) cfg.LiveBallClock = double.Parse(lbs, inv); // D91 C (run 412)
            if (ArgValue(args, "--stretch") is { } sts) cfg.HalfCourtStretch = double.Parse(sts, inv);
            bool college = args.Contains("--college");
            if (ArgValue(args, "--foulk") is { } fk) { if (college) cfg.CollegeAggressionFouls = double.Parse(fk, inv); else cfg.AggressionFouls = double.Parse(fk, inv); }
            if (ArgValue(args, "--backedge") is { } bo) { if (college) cfg.CollegeGlassBackEdge = double.Parse(bo, inv); else cfg.GlassBackEdge = double.Parse(bo, inv); }
            if (college && gameWorld.College == null) { Console.WriteLine("slidercost --college: this world has no college game"); return 1; }
            var rules = Rules.Nba;
            List<Team> teams;
            if (college)
            {
                var cw = gameWorld.College!;
                teams = cw.Programs.OrderBy(p => p.Name).Where((_, i) => i % 12 == 0).ToList();
                rules = cw.GameRules(cw.Season.Games.First(Hardwood.Core.College.CollegeWorld.IsRegularSeason));
            }
            else teams = league.Teams.ToList();
            int[] values = { 0, 50, 100 };
            foreach (var slider in new[] { "glass", "aggression" })
            {
                var net = values.ToDictionary(v => v, _ => new List<double>());
                var fouls = values.ToDictionary(v => v, _ => new List<double>());
                var forced = values.ToDictionary(v => v, _ => new List<double>());
                var allowed = values.ToDictionary(v => v, _ => new List<double>());
                for (int i = 0; i < teams.Count; i++)
                {
                    var us = teams[i];
                    if (CoachAi.Rotation(us, null).Count < 5) continue;
                    for (int j = 1; j <= opps; j++)
                    {
                        var opp = teams[(i + j * 7) % teams.Count];
                        if (opp == us) continue;
                        var lines = new Dictionary<int, TacticProjection.Line>();
                        foreach (var v in values)
                        {
                            var t = TacticProjection.Clone(us.Tactic);
                            t.Auto = false; t.AssistantPlans = false; t.HalftimeAdjust = false;
                            if (slider == "glass") t.CrashGlass = v; else t.DefensiveAggression = v;
                            if (TacticProjection.Project(us, t, opp, rules, null, per, cfg) is { } l) lines[v] = l;
                        }
                        if (lines.Count < values.Length) continue;
                        foreach (var v in values)
                        {
                            net[v].Add(lines[v].Net); fouls[v].Add(lines[v].Fouls); forced[v].Add(lines[v].TheirTurnovers);
                            allowed[v].Add(lines[v].AllowedPer100);
                        }
                    }
                }
                double Se(List<double> a, List<double> b) { var d = a.Zip(b, (x, y) => x - y).ToList(); double m = d.Average(); return Math.Sqrt(d.Sum(y => (y - m) * (y - m)) / Math.Max(1, d.Count - 1) / d.Count); }
                Console.WriteLine($"slidercost {(college ? "college" : "NBA")} seed {seed} {slider}: {net[50].Count} pairings x {per} games · run-out {cfg.GlassRunOut:0.###} · back edge {(college ? cfg.CollegeGlassBackEdge : cfg.GlassBackEdge):0.#} · foul k {(college ? cfg.CollegeAggressionFouls : cfg.AggressionFouls):0.###}");
                foreach (var v in values)
                    Console.WriteLine($"  {v,3}: net {net[v].Average():+0.00;-0.00} (v 50 {net[v].Average() - net[50].Average():+0.00;-0.00}, se {Se(net[v], net[50]):0.00}) · allowed {allowed[v].Average():0.0} · fouls {fouls[v].Average():0.0} · forced {forced[v].Average():0.0}");
            }
            return 0;
        }

        if (cmd == "margins")
        {
            // H432 (run 387): how leads move in the last quarter. Random NBA pairings, FIBA games and the college schedule
            // under the full engine: the margin after three quarters (after the first half in college), the final margin,
            // blowouts, close games and overtime. `--catchup X` overrides the catch-up logit for an A/B.
            int n = int.Parse(ArgValue(args, "--games") ?? "1500");
            var cfg = EngineConfig.Default;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (ArgValue(args, "--catchup") is { } cu) cfg.CatchUpLogit = double.Parse(cu, inv);
            if (ArgValue(args, "--catchup-max") is { } cm) cfg.CatchUpMaxLead = int.Parse(cm, inv);
            if (ArgValue(args, "--catchup-min") is { } cn) cfg.CatchUpMinLead = int.Parse(cn, inv);
            if (ArgValue(args, "--catchup-lead") is { } cl) cfg.CatchUpLeaderShare = double.Parse(cl, inv);
            var sim = new GameSimulator(cfg); var rr = new Rng(seed + 29);
            void Report(string name, IEnumerable<GameResult> results)
            {
                var list = results.ToList();
                double Late(GameResult r)
                {
                    int periods = Math.Min(r.Home.PointsByPeriod.Length, r.Away.PointsByPeriod.Length);
                    int upTo = r.Periods == 2 ? 1 : 3;
                    if (periods < upTo) return double.NaN;
                    return Math.Abs(r.Home.PointsByPeriod.Take(upTo).Sum() - r.Away.PointsByPeriod.Take(upTo).Sum());
                }
                var late = list.Select(Late).Where(x => !double.IsNaN(x)).ToList();
                var margins = list.Select(r => Math.Abs(r.Home.Points - r.Away.Points)).ToList();
                // Leads of 10-19 going into the last period: how many points they lose on average, and how often they're lost.
                var mid = list.Where(r => Late(r) is >= 10 and < 20).ToList();
                double midShrink = mid.Count == 0 ? 0 : mid.Average(r =>
                {
                    int upTo = r.Periods == 2 ? 1 : 3;
                    int lead = r.Home.PointsByPeriod.Take(upTo).Sum() - r.Away.PointsByPeriod.Take(upTo).Sum();
                    return Math.Abs(lead) - Math.Sign(lead) * (r.Home.Points - r.Away.Points);
                });
                int midLost = mid.Count(r =>
                {
                    int upTo = r.Periods == 2 ? 1 : 3;
                    int lead = r.Home.PointsByPeriod.Take(upTo).Sum() - r.Away.PointsByPeriod.Take(upTo).Sum();
                    return Math.Sign(lead) != Math.Sign(r.Home.Points - r.Away.Points);
                });
                Console.WriteLine($"{name}: {list.Count} games · margin {(list[0].Periods == 2 ? "at the half" : "after 3")} {late.Average():0.0} → final {margins.Average():0.0} · " +
                    $"won by 20+ {100.0 * margins.Count(m => m >= 20) / list.Count:0.0}% · by 3 or less {100.0 * margins.Count(m => m <= 3) / list.Count:0.0}% · " +
                    $"OT {100.0 * list.Count(r => r.Overtimes > 0) / list.Count:0.0}% · points a side {list.Average(r => (r.Home.Points + r.Away.Points) / 2.0):0.0} · " +
                    $"leads of 10-19 into the last period: {mid.Count}, shrink {midShrink:0.0}, lost {100.0 * midLost / Math.Max(1, mid.Count):0.0}%");
            }
            var nbaTeams = league.Teams.ToList();
            Report("NBA", Enumerable.Range(0, n).Select(_ => { var h = nbaTeams[rr.Next(nbaTeams.Count)]; var a = nbaTeams[rr.Next(nbaTeams.Count)]; if (a == h) a = nbaTeams[(nbaTeams.IndexOf(h) + 1) % nbaTeams.Count]; return sim.Simulate(h, a, Rules.Nba, rr.NextULong()); }));
            Report("FIBA rules", Enumerable.Range(0, n / 3).Select(_ => { var h = nbaTeams[rr.Next(nbaTeams.Count)]; var a = nbaTeams[rr.Next(nbaTeams.Count)]; if (a == h) a = nbaTeams[(nbaTeams.IndexOf(h) + 1) % nbaTeams.Count]; return sim.Simulate(h, a, Rules.Fiba, rr.NextULong()); }));
            var cw = gameWorld.College!;
            Report("College", cw.Season.Games.Where(Hardwood.Core.College.CollegeWorld.IsRegularSeason).Take(n)
                .Select(g => sim.Simulate(cw.Program(g.HomeId)!, cw.Program(g.AwayId)!, cw.GameRules(g), rr.NextULong())));
            return 0;
        }

        if (cmd == "lategame")
        {
            // K28 (run 177): late-game fouling under the full engine. College games from the season's own schedule; the NBA
            // from the league's clubs (its window is the old one, so its numbers shouldn't move).
            int n = int.Parse(ArgValue(args, "--games") ?? "600");
            var sim = new GameSimulator(); var rr = new Rng(seed + 13);
            void Report(string name, IEnumerable<GameResult> results)
            {
                var list = results.ToList();
                var fouls = list.SelectMany(r => r.LateFouls).ToList();
                int chances = list.Sum(r => r.LateFoulChances);
                int inWindow = fouls.Count(f => f.Clock <= LateGame.FoulWindowSeconds && f.Margin is >= LateGame.FoulMin and <= LateGame.FoulMax);
                Console.WriteLine($"{name}: {list.Count} games · intentional fouls a game {fouls.Count / (double)list.Count:0.00} " +
                    $"(stop the clock {fouls.Count(f => f.Kind == LateGame.Foul.StopClock)}, one-and-one {fouls.Count(f => f.Kind == LateGame.Foul.OneAndOne)}) · " +
                    $"games with one {100.0 * list.Count(r => r.LateFouls.Count > 0) / list.Count:0.0}% · " +
                    (chances > 0 ? $"down 4-10 in the last minute: {chances} trips, fouled on {100.0 * inWindow / chances:0}% · " : "") +
                    $"down 7-10 {fouls.Count(f => f.Margin >= 7 && f.Margin <= 10)} · points a side {list.Average(r => (r.Home.Points + r.Away.Points) / 2.0):0.0} · " +
                    $"FTA a side {list.Average(r => (r.Home.FTA + r.Away.FTA) / 2.0):0.0} · margin {list.Average(r => Math.Abs(r.Home.Points - r.Away.Points)):0.0} · OT {100.0 * list.Count(r => r.Overtimes > 0) / list.Count:0.0}%");
            }
            var nbaTeams = league.Teams.ToList();
            Report("NBA", Enumerable.Range(0, n).Select(i => { var h = nbaTeams[i % nbaTeams.Count]; var a = nbaTeams[(i * 7 + 3) % nbaTeams.Count]; if (a == h) a = nbaTeams[(i + 1) % nbaTeams.Count]; return sim.Simulate(h, a, Rules.Nba, rr.NextULong()); }));
            var cw = gameWorld.College!;
            Report("College", cw.Season.Games.Where(Hardwood.Core.College.CollegeWorld.IsRegularSeason).Take(n)
                .Select(g => sim.Simulate(cw.Program(g.HomeId)!, cw.Program(g.AwayId)!, cw.GameRules(g), rr.NextULong())));
            return 0;
        }

        if (cmd == "madness")
        {
            int n = int.Parse(ArgValue(args, "--tournaments") ?? "100");
            // K27 A (run 441): `--weights a,b,c` tries other prestige form weights (newest season first; one per remembered season, extras refused) for this process.
            if (ArgValue(args, "--weights") is { } wts)
            {
                var w = wts.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (w.Length > Hardwood.Core.College.CollegeWorld.FormWeights.Length) { Console.Error.WriteLine($"--weights takes at most {Hardwood.Core.College.CollegeWorld.FormWeights.Length} values"); return 2; }
                for (int i = 0; i < Hardwood.Core.College.CollegeWorld.FormWeights.Length; i++) Hardwood.Core.College.CollegeWorld.FormWeights[i] = i < w.Length ? w[i] : 0;
            }
            if (!SetLift(args) || !SetCommittee(args)) return 2;
            if (ArgValue(args, "--drift") is { } dr) // `--drift below,above`: the summer's pull back to the baseline
            {
                var d = dr.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (d.Length != 2) { Console.Error.WriteLine("--drift takes two values: below,above"); return 2; }
                Hardwood.Core.College.CollegeWorld.DriftBelowBaseline = d[0]; Hardwood.Core.College.CollegeWorld.DriftAboveBaseline = d[1];
            }
            var (tally, elapsed) = Hardwood.Core.Audit.MadnessAudit.Run(seed, n, msg => Console.Error.WriteLine(msg));
            var md = Hardwood.Core.Audit.MadnessAudit.Report(tally, seed, elapsed);
            if (ArgValue(args, "--out") is { } outFile) File.WriteAllText(outFile, md);
            Console.WriteLine(md);
            return 0;
        }

        if (cmd == "selection")
        {
            // K107 (run 574): what the committee goes by on Selection Sunday: `selection --seed 31 --seasons 6 [--october old|games] [--spread points] [--leagues points]`.
            if (!SetCommittee(args)) return 2;
            Console.WriteLine(Hardwood.Core.Audit.SelectionAudit.Run(seed, int.Parse(ArgValue(args, "--seasons") ?? "6")));
            return 0;
        }

        if (cmd == "arena")
        {
            // Run 575: a coached program's buildings over a career, with and without a brand-new arena: `arena --school Drake --seasons 18 --coach 6 [--seeds 31,77,2026] [--detail]`.
            string at = ArgValue(args, "--school") ?? "Drake";
            if (Hardwood.Core.RealWorld.RealColleges.Programs.All(p => p.School != at)) { Console.Error.WriteLine($"No program is called {at}"); return 2; }
            Console.WriteLine(Hardwood.Core.Audit.ArenaAudit.Run((ArgValue(args, "--seeds") ?? $"{seed}").Split(',').Select(ulong.Parse).ToList(), at,
                int.Parse(ArgValue(args, "--seasons") ?? "18"), int.Parse(ArgValue(args, "--coach") ?? "0"), args.Contains("--detail")));
            return 0;
        }

        if (cmd == "climb")
        {
            // K91 B (run 571): how far winning takes one program: `climb --school Drake --strength 80 --good 0-7 --seasons 12 [--lift 0]`.
            if (!SetLift(args) || !SetCommittee(args)) return 2;
            string school = ArgValue(args, "--school") ?? "Drake";
            if (Hardwood.Core.RealWorld.RealColleges.Programs.All(p => p.School != school)) { Console.Error.WriteLine($"No program is called {school}"); return 2; }
            var span = (ArgValue(args, "--good") ?? "0-7").Split('-').Select(int.Parse).ToArray();
            var arc = Hardwood.Core.Audit.MadnessAudit.Climb(seed, school, double.Parse(ArgValue(args, "--strength") ?? "80", System.Globalization.CultureInfo.InvariantCulture),
                Enumerable.Range(span[0], span[^1] - span[0] + 1).ToHashSet(), int.Parse(ArgValue(args, "--seasons") ?? "12"));
            foreach (var y in arc) Console.WriteLine($"{y.Year}: prestige {y.Prestige:0.0}, drifts to {y.UsualLevel:0.0}, No. {y.Rank}{(y.LastBid ? ", a bid last season" : "")}{(y.Good ? " | made good this season" : "")}");
            return 0;
        }

        if (cmd == "madtune")
        {
            // K21 (run 163): replay one season's real 64-team field many times at several team-form spreads. Quicker than
            // `madness` for tuning Rules.MadnessTeamFormSd: same field, same rosters, only the tournament's spread changes.
            int brackets = int.Parse(ArgValue(args, "--brackets") ?? "40");
            var sds = (ArgValue(args, "--sds") ?? "0,0.08,0.12,0.16,0.2").Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var tss = (ArgValue(args, "--ts") ?? Rules.CollegeMadness.TalentScale.ToString(System.Globalization.CultureInfo.InvariantCulture)).Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var rng = new Rng(seed);
            var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
            var cw = Hardwood.Core.College.CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1), real: true);
            var sim = new GameSimulator();
            cw.PlayThrough(new DateOnly(2027, 4, 30), sim, rng);
            var field = cw.Season.Bracket.ToList();
            var seedOf = cw.Season.Seeds;
            var day = new DateOnly(2027, 3, 20);
            Console.WriteLine("strength by seed (quick-sim points a strength point = 0.52): " + string.Join(" ", Enumerable.Range(1, 16).Select(i =>
                $"{i}:{field.Where(id => seedOf[id] == i).Average(id => Hardwood.Core.World.QuickSim.Strength(cw.Program(id)!, day)):0.0}")));
            foreach (var ts in tss)
            foreach (var sd in sds)
            {
                var rules = Rules.CollegeMadness with { TeamFormSd = sd, TalentScale = ts };
                var rr = new Rng(seed * 31 + 7);
                var titles = new int[17]; int g116 = 0, w116 = 0, g512 = 0, w512 = 0;
                for (int b = 0; b < brackets; b++)
                {
                    var cur = field.ToList();
                    while (cur.Count > 1)
                    {
                        var next = new List<int>();
                        for (int i = 0; i < cur.Count; i += 2)
                        {
                            int h = cur[i], a = cur[i + 1];
                            var r = sim.Simulate(cw.Program(h)!, cw.Program(a)!, rules, rr.NextULong(), false, new DateOnly(2027, 3, 20));
                            int w = r.Home.Points > r.Away.Points ? h : a;
                            int sh = seedOf[h], sa = seedOf[a], hi = Math.Min(sh, sa), lo = Math.Max(sh, sa);
                            bool hiWon = seedOf[w] == hi && hi != lo;
                            if (hi == 1 && lo == 16) { g116++; if (hiWon) w116++; }
                            if (hi == 5 && lo == 12) { g512++; if (hiWon) w512++; }
                            next.Add(w);
                        }
                        cur = next;
                    }
                    titles[seedOf[cur[0]]]++;
                }
                Console.WriteLine($"ts {ts:0.00} sd {sd:0.00}: 1-seed titles {titles[1] / (double)brackets:P0} · 5v12 {w512 / (double)Math.Max(1, g512):P0} ({g512}) · 1v16 {w116 / (double)Math.Max(1, g116):P1} ({g116}) · 5+ champs {titles.Skip(5).Sum()} · by seed {string.Join(" ", Enumerable.Range(1, 8).Select(i => titles[i]))}");
            }
            return 0;
        }

        switch (cmd)
        {
            case "season": return RunSeason(league, seed, today);
            case "game": return RunGame(league, seed, args.Contains("--log"));
            case "roster": return ShowRoster(league, ArgValue(args, "--team") ?? "BOS");
            case "sim-years": return SimYears(league, seed, int.Parse(ArgValue(args, "--years") ?? "10"), ArgValue(args, "--save") ?? "hardwood.save");
            case "load": return LoadSave(ArgValue(args, "--save") ?? "hardwood.save");
            default:
                Console.Error.WriteLine("Usage: hardwood season|game|roster|sim-years|load|audit [--seed N] [--log] [--team ABBR] [--years N] [--save FILE] [--seasons N] [--out FILE] [--full-sim]");
                return 1;
        }
    }

    /// <summary>K91 B (run 571): `--lift points[,full to,gone at]` for `madness` and `climb`: what a repeated March bid adds, and the usual
    /// levels it is whole up to and gone at (0 = the rule off).</summary>
    private static bool SetLift(string[] args)
    {
        if (ArgValue(args, "--lift") is not { } text) return true;
        var v = text.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (v.Length is not (1 or 3)) { Console.Error.WriteLine("--lift takes one value or three: points,full to,gone at"); return false; }
        Hardwood.Core.College.CollegeWorld.LiftPerBid = v[0];
        if (v.Length == 3) (Hardwood.Core.College.CollegeWorld.LiftFullTo, Hardwood.Core.College.CollegeWorld.LiftGoneAt) = (v[1], v[2]);
        return true;
    }

    /// <summary>K107 (run 574): `--october games` for `madness`, `climb` and `selection`: when October's rating stops counting for the committee ("old": never),
    /// `--spread points` (programs round their league's level) and `--leagues points` (the leagues' own levels; 0: the rule before run 591).</summary>
    private static bool SetCommittee(string[] args)
    {
        if (ArgValue(args, "--october") is { } o)
        {
            double games = double.PositiveInfinity;
            if (o != "old" && !(double.TryParse(o, System.Globalization.CultureInfo.InvariantCulture, out games) && games > 0))
            { Console.Error.WriteLine("--october takes a number of games above 0, or old"); return false; }
            Hardwood.Core.College.CollegeWorld.OctoberGoneBy = games;
        }
        if (ArgValue(args, "--spread") is { } sp) Hardwood.Core.College.CollegeWorld.ResultsSpread = double.Parse(sp, System.Globalization.CultureInfo.InvariantCulture);
        if (ArgValue(args, "--leagues") is { } ls) Hardwood.Core.College.CollegeWorld.LeagueSpread = double.Parse(ls, System.Globalization.CultureInfo.InvariantCulture);
        return true;
    }

    private static string? ArgValue(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static int RunSeason(League league, ulong seed, DateOnly today)
    {
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        Console.WriteLine($"{league.Name} {league.Season}-{league.Season + 1}: {league.Teams.Count} teams, {schedule.Count} games, seed {seed}");
        Console.WriteLine($"Season runs {schedule.First().Date} to {schedule.Last().Date}");

        var sw = Stopwatch.StartNew();
        var season = new SeasonSimulator(rng);
        var outcome = season.Run(league, schedule);
        sw.Stop();
        Console.WriteLine($"Simulated regular season + playoffs in {sw.Elapsed.TotalSeconds:F1}s ({schedule.Count / sw.Elapsed.TotalSeconds:F0} games/s)\n");

        foreach (var conf in new[] { Conference.East, Conference.West })
        {
            Console.WriteLine($"=== {conf} ===");
            Console.WriteLine($"{"#",2} {"Team",-24} {"W",3} {"L",3} {"Pct",5} {"Diff",6} {"Home",7}");
            int rank = 1;
            foreach (var r in outcome.Standings.Conference(conf))
                Console.WriteLine($"{rank++,2} {r.Team.FullName,-24} {r.Wins,3} {r.Losses,3} {r.WinPct,5:F3} {r.PointDiff,6:+0.0;-0.0} {r.HomeWins + "-" + r.HomeLosses,7}");
            Console.WriteLine();
        }

        Console.WriteLine("=== Playoffs ===");
        foreach (var (round, s) in outcome.Playoffs)
            Console.WriteLine($"{round,-22} {s.Winner.FullName,-24} def. {s.Loser.FullName,-24} {s.WinnerGames}-{s.LoserGames}");
        Console.WriteLine($"\nCHAMPION: {outcome.Champion!.FullName}\n");

        PrintLeaders(league, outcome.RegularSeason);

        var injuries = outcome.RegularSeason.SelectMany(g => g.Injuries).ToList();
        Console.WriteLine($"=== Injuries: {injuries.Count} in the regular season ({injuries.Count / 30.0:F1} per team), avg {injuries.Average(x => x.injury.ReturnDate.DayNumber - x.injury.Occurred.DayNumber):F1} days ===");
        foreach (var g in injuries.GroupBy(x => x.injury.Severity).OrderBy(g => g.Key))
            Console.WriteLine($"  {g.Key,-13} {g.Count(),4}   e.g. {g.First().player.Name}: {g.First().injury.Name}, {g.First().injury.ReturnDate.DayNumber - g.First().injury.Occurred.DayNumber} days");
        Console.WriteLine();

        Console.WriteLine("=== League averages vs. real-world targets ===");
        Console.WriteLine(LeagueAverages.From(outcome.RegularSeason).Report());
        return 0;
    }

    private static void PrintLeaders(League league, List<GameResult> games)
    {
        var totals = new Dictionary<Player, (int g, double min, int pts, int reb, int ast, int fgm, int fga, int tpm, int tpa)>();
        foreach (var g in games)
        foreach (var box in new[] { g.Home, g.Away })
        foreach (var l in box.Lines)
        {
            if (l.Seconds <= 0) continue;
            var t = totals.GetValueOrDefault(l.Player);
            totals[l.Player] = (t.g + 1, t.min + l.Minutes, t.pts + l.Points, t.reb + l.Rebounds, t.ast + l.Assists, t.fgm + l.FGM, t.fga + l.FGA, t.tpm + l.ThreePM, t.tpa + l.ThreePA);
        }

        var teamOf = league.Teams.SelectMany(t => t.Roster.Select(p => (p, t))).ToDictionary(x => x.p, x => x.t);
        Console.WriteLine("=== Scoring leaders (min 50 games) ===");
        Console.WriteLine($"{"Player",-24} {"Team",-4} {"Pos",-3} {"CA",3} {"GP",3} {"MPG",5} {"PPG",5} {"RPG",5} {"APG",5} {"FG%",5} {"3P%",5}");
        foreach (var (p, t) in totals.Where(kv => kv.Value.g >= 50).OrderByDescending(kv => (double)kv.Value.pts / kv.Value.g).Take(15))
        {
            Console.WriteLine($"{p.Name,-24} {teamOf[p].Abbreviation,-4} {p.PrimaryPosition,-3} {p.CurrentAbility,3} {t.g,3} {t.min / t.g,5:F1} {(double)t.pts / t.g,5:F1} {(double)t.reb / t.g,5:F1} {(double)t.ast / t.g,5:F1} {(t.fga > 0 ? 100.0 * t.fgm / t.fga : 0),5:F1} {(t.tpa > 0 ? 100.0 * t.tpm / t.tpa : 0),5:F1}");
        }
        Console.WriteLine();
        // H94 (run 109): the block leaders, so the shot blocker's choice can be checked against real ones.
        var blk = new Dictionary<Player, (int g, int b)>();
        int teamGames = 0, teamBlocks = 0;
        foreach (var g in games)
        foreach (var box in new[] { g.Home, g.Away })
        {
            teamGames++; teamBlocks += box.Lines.Sum(l => l.Blocks);
            foreach (var l in box.Lines.Where(l => l.Seconds > 0))
            {
                var t = blk.GetValueOrDefault(l.Player);
                blk[l.Player] = (t.g + 1, t.b + l.Blocks);
            }
        }
        Console.WriteLine($"=== Block leaders (min 50 games; {(double)teamBlocks / Math.Max(1, teamGames):F2} blocks a team a game) ===");
        foreach (var (p, t) in blk.Where(kv => kv.Value.g >= 50).OrderByDescending(kv => (double)kv.Value.b / kv.Value.g).Take(10))
            Console.WriteLine($"{p.Name,-24} {teamOf[p].Abbreviation,-4} {p.PrimaryPosition,-3} {p.HeightCm,4}cm blk {p.Attributes[Attr.Block],2} {(double)t.b / t.g,5:F2}");
        Console.WriteLine();
    }

    private static int RunGame(League league, ulong seed, bool log)
    {
        var home = league.Teams[0];
        var away = league.Teams[15];
        var sim = new GameSimulator();
        var r = sim.Simulate(home, away, league.Rules, seed, keepLog: log);
        PrintBox(r);
        if (log) foreach (var line in r.PlayLog) Console.WriteLine(line);
        return 0;
    }

    public static void PrintBox(GameResult r)
    {
        Console.WriteLine(r.Summary());
        Console.WriteLine($"{"",-10} {string.Join(" ", r.Away.PointsByPeriod.Select(p => $"{p,3}"))} | {r.Away.Points,3}   ({r.Away.Team.Abbreviation})");
        Console.WriteLine($"{"",-10} {string.Join(" ", r.Home.PointsByPeriod.Select(p => $"{p,3}"))} | {r.Home.Points,3}   ({r.Home.Team.Abbreviation})\n");
        foreach (var box in new[] { r.Away, r.Home })
        {
            Console.WriteLine($"--- {box.Team.FullName} ({box.Possessions} poss) ---");
            Console.WriteLine($"{"Player",-24} {"MIN",5} {"PTS",3} {"FG",5} {"3P",5} {"FT",5} {"REB",3} {"AST",3} {"ST",2} {"BL",2} {"TO",2} {"PF",2} {"+/-",4}");
            foreach (var l in box.Lines.Where(l => l.Seconds > 0).OrderByDescending(l => l.Started).ThenByDescending(l => l.Seconds))
                Console.WriteLine(l);
            Console.WriteLine($"{"TOTAL",-24} {"",5} {box.Points,3} {box.FGM,2}-{box.FGA,-2} {box.ThreePM,2}-{box.ThreePA,-2} {box.FTM,2}-{box.FTA,-2} {box.OReb + box.DReb,3} {box.Assists,3} {box.Steals,2} {box.Blocks,2} {box.Turnovers,2} {box.Fouls,2}\n");
        }
    }

    private static int SimYears(League league, ulong seed, int years, string savePath)
    {
        if (File.Exists(savePath)) File.Delete(savePath);
        var save = new SaveFile(savePath);
        var career = new Career(new Rng(seed ^ 0x5EA50), save);
        Console.WriteLine($"Simulating {years} seasons of {league.Name} from {league.Season}-{league.Season + 1}, saving to {savePath}\n");
        Console.WriteLine($"{"Season",-9} {"Champion",-24} {"Runner-up",-24} {"Rec",-6} {"MVP",-26} {"Scoring leader",-30} {"Lg CA",5} {"Ret",3} {"Draft #1",-26}");

        var sw = Stopwatch.StartNew();
        for (int y = 0; y < years; y++)
        {
            var played = career.PlaySeason(league);
            var h = league.History.Last();
            var champ = league.TeamById(h.ChampionTeamId);
            var ru = league.TeamById(h.RunnerUpTeamId);
            var rec = played.Outcome.Standings[champ];
            var all = league.AllActivePlayers.Concat(league.FreeAgents).Concat(league.Retired).ToDictionary(p => p.Id);
            string Name(int? id, Dictionary<int, PlayerSeasonStats> st) => id is { } i && all.TryGetValue(i, out var p) ? $"{p.Name} ({st[i].Ppg:F1})" : "-";
            double lgCa = league.AllActivePlayers.Average(p => p.CurrentAbility);
            var first = played.Offseason.Draft.First();
            Console.WriteLine($"{played.Season}-{(played.Season + 1) % 100:00} {champ.FullName,-24} {ru.FullName,-24} {rec.Wins + "-" + rec.Losses,-6} {Name(h.MvpPlayerId, played.Stats),-26} {Name(h.ScoringLeaderPlayerId, played.Stats),-30} {lgCa,5:F1} {played.Offseason.Retired.Count,3} {first.Player.Name + " (" + first.Team.Abbreviation + ")",-26}");
        }
        sw.Stop();
        Console.WriteLine($"\n{years} seasons in {sw.Elapsed.TotalSeconds:F1}s. Save file: {new FileInfo(savePath).Length / 1024} KB");

        // Age and ability profile of the league after the run.
        var today = new DateOnly(league.Season, 10, 1);
        var active = league.AllActivePlayers.ToList();
        Console.WriteLine($"\nActive players: {active.Count}  avg age {active.Average(p => p.Age(today)):F1}  avg CA {active.Average(p => p.CurrentAbility):F1}  max CA {active.Max(p => p.CurrentAbility)}  free agents {league.FreeAgents.Count}  retired {league.Retired.Count}");
        Console.WriteLine("Age distribution: " + string.Join("  ", active.GroupBy(p => p.Age(today) / 3 * 3).OrderBy(g => g.Key).Select(g => $"{g.Key}-{g.Key + 2}:{g.Count()}")));
        var best = active.OrderByDescending(p => p.CurrentAbility).First();
        Console.WriteLine($"Best player: {best} age {best.Age(today)} on {league.TeamById(best.TeamId!.Value).FullName}");
        Console.WriteLine("Payrolls: " + string.Join(" ", league.Teams.OrderByDescending(ContractMarket.Payroll).Take(5).Select(t => $"{t.Abbreviation} ${ContractMarket.Payroll(t) / 1e6:F0}M")) + $"  (cap ${league.Finance.HardCap / 1e6:F0}M)");
        Console.WriteLine("Titles: " + string.Join(", ", league.History.GroupBy(x => x.ChampionTeamId).OrderByDescending(g => g.Count()).Select(g => $"{league.TeamById(g.Key).Abbreviation} {g.Count()}")));
        return 0;
    }

    private static int LoadSave(string savePath)
    {
        if (!File.Exists(savePath)) { Console.Error.WriteLine($"No save at {savePath}"); return 1; }
        var league = new SaveFile(savePath).Load();
        Console.WriteLine($"Loaded {league.Name}, season {league.Season}-{league.Season + 1}: {league.Teams.Count} teams, {league.AllActivePlayers.Count()} active players, {league.History.Count} seasons of history");
        foreach (var h in league.History)
            Console.WriteLine($"  {h.Season}-{(h.Season + 1) % 100:00}: {league.TeamById(h.ChampionTeamId).FullName} over {league.TeamById(h.RunnerUpTeamId).FullName}");
        return 0;
    }

    private static int ShowRoster(League league, string abbr)
    {
        var team = league.Teams.FirstOrDefault(t => t.Abbreviation.Equals(abbr, StringComparison.OrdinalIgnoreCase));
        if (team == null) { Console.Error.WriteLine($"No team {abbr}"); return 1; }
        var today = new DateOnly(2026, 10, 1);
        Console.WriteLine($"{team.FullName} ({team.Conference}, {team.Division})  payroll ${team.Roster.Sum(p => p.Contract!.Salary) / 1_000_000.0:F1}M");
        Console.WriteLine($"{"Player",-24} {"Pos",-5} {"Age",3} {"Ht",5} {"CA",4} {"PA",4} {"OVR",5} {"Sho",4} {"Ply",4} {"Def",4} {"Men",4} {"Phy",4} {"Salary",8}");
        foreach (var p in team.Roster.OrderByDescending(p => p.Overall))
        {
            var a = p.Attributes;
            string pos = p.PrimaryPosition + (p.SecondaryPosition is { } s2 ? "/" + s2 : "");
            Console.WriteLine($"{p.Name,-24} {pos,-5} {p.Age(today),3} {p.HeightCm,5} {p.CurrentAbility,4} {p.PotentialAbility,4} {p.Overall,5:F1} {a.Average(AttrGroup.Shooting),4:F1} {a.Average(AttrGroup.Playmaking),4:F1} {a.Average(AttrGroup.Defense),4:F1} {a.Average(AttrGroup.Mental),4:F1} {a.Average(AttrGroup.Physical),4:F1} {"$" + (p.Contract!.Salary / 1_000_000.0).ToString("F1") + "M",8}");
        }
        return 0;
    }
}
