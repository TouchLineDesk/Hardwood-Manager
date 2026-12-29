using Hardwood.Core; using Hardwood.Core.Engine; using Hardwood.Core.Generation; using Hardwood.Core.Model; using Hardwood.Core.World;
// N1 (run 577): which benches the lab reads: `--league nba` (the default), a league's key abroad (`esp`, `eel`: 40 minutes,
// FIBA rules), `nations` (national twelves on FibaNational) or `college`.
string leagueKey = "nba";
if (Array.IndexOf(args, "--league") is >= 0 and var at && at + 1 < args.Length) { leagueKey = args[at + 1]; args = args.Where((_, i) => i != at && i != at + 1).ToArray(); }
(List<Team> Teams, Rules Rules) Benches(ulong seed)
{
    var (league, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
    if (leagueKey == "nba") return (league.Teams.ToList(), league.Rules);
    world.SyncFitLevels();
    if (leagueKey == "college") return (world.College!.Programs.OrderByDescending(t => QuickSim.Strength(t)).Take(80).ToList(), Rules.College);
    if (leagueKey == "nations")
    {
        var s = new Hardwood.Core.Season.GameSession(league, league.Teams[0], seed, world: world);
        int id = -1;
        return (Hardwood.Core.International.NationalTeams.For(s, s.Today).Where(t => t.Rank > 0).OrderBy(t => t.Rank).Take(32).Select(t => { var side = t.Side(id--); side.Tactic.OneEventOnly = false; return side; }).ToList(), Rules.FibaNational);
    }
    var c = world[leagueKey];
    if (c.Clubs.Count == 0) return (c.Season.Participants.Select(id => world.Clubs.First(t => t.Id == id)).ToList(), c.Profile.Rules);   // the EuroLeague owns no clubs
    return (c.Clubs.ToList(), c.Profile.Rules);
}
// Tactics lab across several matchups: each option for team A vs B on auto; win % averaged over matchups.
if (args.Length > 0 && args[0] == "centers")
{
    // Fit centres on real rosters (run 48): mean raw score of each NBA club's top-9 rotation, and 4 standard deviations.
    var offRaw = new Dictionary<OffensiveSystem, List<double>>(); var defRaw = new Dictionary<DefensiveScheme, List<double>>();
    foreach (ulong seed in new ulong[] { 11, 12, 13, 14 })
        foreach (var t in Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed).League.Teams)
        {
            var rot = CoachAi.Rotation(t, null);
            foreach (var s in Enum.GetValues<OffensiveSystem>()) (offRaw.TryGetValue(s, out var l) ? l : offRaw[s] = new()).Add(Systems.Raw(s, rot));
            foreach (var d in Enum.GetValues<DefensiveScheme>()) (defRaw.TryGetValue(d, out var l) ? l : defRaw[d] = new()).Add(Systems.Raw(d, rot));
        }
    static (double m, double sd4) Ms(List<double> l) { double m = l.Average(); return (m, 4 * Math.Sqrt(l.Average(x => (x - m) * (x - m)))); }
    foreach (var (k, l) in offRaw) { var (m, s4) = Ms(l); Console.WriteLine($"O {k,-14} centre {m:F2} spread {s4:F2}"); }
    foreach (var (k, l) in defRaw) { var (m, s4) = Ms(l); Console.WriteLine($"D {k,-14} centre {m:F2} spread {s4:F2}"); }
    return;
}
if (args.Length > 0 && args[0] == "assignments")
{
    // TX4 (run 333): the matchup assignments A/B. A mid club defends with each assignment set against Normal (no
    // assignments), 200 games each on the same seeds, alternating home: the opponent's points per 100, their marked shooter's
    // threes a game and 3P%, their rim FG%, their jumper FG% (two-point jumpers and threes), their turnovers a game, and A's win %.
    int n = args.Length > 1 ? int.Parse(args[1]) : 200;
    var labSim = new GameSimulator();
    var lg0 = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
    var ranked = lg0.Teams.OrderBy(t => QuickSim.Strength(t)).ToList();
    var A = ranked[15]; var B = ranked[14];
    var five = CoachAi.Rotation(A, null).Take(5).ToList();
    var theirs = CoachAi.Rotation(B, null).Take(5).ToList();
    var marked = MatchupAssignments.MarkedShooter(theirs)!;
    Player Best(Func<Player, double> f) => five.MaxBy(f)!;
    var perim = Best(p => p.Attributes[Attr.PerimeterDefense]);
    var helper = Best(p => p.Attributes[Attr.HelpDefense] + p.Attributes[Attr.InteriorDefense]);
    var worst = five.MinBy(p => p.Attributes[Attr.PerimeterDefense])!;
    Console.WriteLine($"{A.Name} defend v {B.Name}, {n} games each; marked shooter {marked.Name}; best perimeter {perim.Name}; helper {helper.Name}; worst perimeter {worst.Name}");
    (double ortg, double msA, double msPct, double rim, double jump, double tov, double win) Run(Dictionary<int, DefAssignment>? asg)
    {
        // A fresh world for each set (a game leaves injuries and form behind), so every set starts from the same clubs.
        lg0 = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
        var order = lg0.Teams.OrderBy(t => QuickSim.Strength(t)).ToList();
        A = order[15]; B = order[14];
        A.Tactic = new Tactic { Assignments = asg }; B.Tactic = new Tactic();
        double pts = 0, poss = 0, ms3a = 0, ms3m = 0, rimA = 0, rimM = 0, jA = 0, jM = 0, tov = 0; int w = 0;
        for (int i = 0; i < n; i++)
        {
            var r = i % 2 == 0 ? labSim.Simulate(A, B, lg0.Rules, (ulong)(9000 + i)) : labSim.Simulate(B, A, lg0.Rules, (ulong)(9000 + i));
            var mine = r.Home.Team == A ? r.Home : r.Away; var them = r.Home.Team == A ? r.Away : r.Home;
            pts += them.Points; poss += them.Possessions; tov += them.Lines.Sum(l => l.Turnovers);
            foreach (var l in them.Lines)
            {
                rimA += l.ZoneAttempts[0]; rimM += l.ZoneMakes[0];
                for (int z = 1; z < 5; z++) { jA += l.ZoneAttempts[z]; jM += l.ZoneMakes[z]; }
                if (l.Player.Id == marked.Id) { ms3a += l.ThreePA; ms3m += l.ThreePM; }
            }
            if (mine.Points > them.Points) w++;
        }
        return (pts * 100 / poss, ms3a / n, ms3a > 0 ? ms3m * 100 / ms3a : 0, rimM * 100 / rimA, jM * 100 / jA, tov / n, w * 100.0 / n);
    }
    void Print(string k, (double ortg, double msA, double msPct, double rim, double jump, double tov, double win) r) =>
        Console.WriteLine($"{k,-30} oppORtg {r.ortg,6:F1} | marked 3PA {r.msA,4:F1} 3P% {r.msPct,5:F1} | rim FG% {r.rim,5:F1} jumper FG% {r.jump,5:F1} | TOV {r.tov,5:F2} | win {r.win,5:F1}");
    Print("Normal (none)", Run(null));
    Print($"Shooter: {perim.LastName}", Run(new() { [perim.Id] = DefAssignment.Shooter }));
    Print($"Shooter: {worst.LastName} (worst)", Run(new() { [worst.Id] = DefAssignment.Shooter }));
    Print($"Free safety: {helper.LastName}", Run(new() { [helper.Id] = DefAssignment.FreeSafety }));
    Print($"Free safety: {worst.LastName}", Run(new() { [worst.Id] = DefAssignment.FreeSafety }));
    Print($"Ball handler: {perim.LastName}", Run(new() { [perim.Id] = DefAssignment.BallHandler }));
    Print($"Ball handler: {worst.LastName} (worst)", Run(new() { [worst.Id] = DefAssignment.BallHandler }));
    Print($"Post player: {helper.LastName}", Run(new() { [helper.Id] = DefAssignment.PostPlayer }));
    Print($"Perimeter: {perim.LastName}", Run(new() { [perim.Id] = DefAssignment.PerimeterPlayer }));
    return;
}
if (args.Length > 0 && (args[0] == "location" || args[0] == "possession"))
{
    // TX2 (run 330): the Location influence A/B. For each dial and step, 200 games of a mid club against its neighbour
    // (alternating home), the same seeds as Normal: its shot mix by zone, points per 100 possessions, eFG% and win %.
    int n = args.Length > 1 ? int.Parse(args[1]) : 200;
    var labSim = new GameSimulator();
    var lg0 = Hardwood.Core.RealWorld.RealWorldData.NewWorld(11).League;
    var ranked = lg0.Teams.OrderBy(t => QuickSim.Strength(t)).ToList();
    var A = ranked[15]; var B = ranked[14];
    (double[] mix, double ortg, double efg, double win, double tpa, double top, double ast) Run(TacticLevers? lv)
    {
        A.Tactic = new Tactic { Levers = lv }; B.Tactic = new Tactic();
        var za = new double[5]; double pts = 0, poss = 0, fgm = 0, fga = 0, tpm = 0, tpa = 0, top = 0, ast = 0; int w = 0;
        for (int i = 0; i < n; i++)
        {
            var r = i % 2 == 0 ? labSim.Simulate(A, B, lg0.Rules, (ulong)(9000 + i)) : labSim.Simulate(B, A, lg0.Rules, (ulong)(9000 + i));
            var mine = r.Home.Team == A ? r.Home : r.Away; var them = r.Home.Team == A ? r.Away : r.Home;
            foreach (var l in mine.Lines) for (int z = 0; z < 5; z++) za[z] += l.ZoneAttempts[z];
            pts += mine.Points; poss += mine.Possessions; fgm += mine.FGM; fga += mine.FGA; tpm += mine.ThreePM; tpa += mine.ThreePA;
            top += mine.Lines.Max(l => l.FGA); ast += mine.Lines.Sum(l => l.Assists);
            if (mine.Points > them.Points) w++;
        }
        double tot = za.Sum();
        return (za.Select(x => x * 100 / tot).ToArray(), pts * 100 / poss, (fgm + 0.5 * tpm) * 100 / fga, w * 100.0 / n, tpa / n, top * 100 / fga, ast * 100 / fgm);
    }
    void Print(string k, (double[] mix, double ortg, double efg, double win, double tpa, double top, double ast) r) =>
        Console.WriteLine($"{k,-22} rim {r.mix[0],5:F1} smid {r.mix[1],5:F1} lmid {r.mix[2],5:F1} c3 {r.mix[3],5:F1} ab3 {r.mix[4],5:F1} | 3PA {r.tpa,5:F1} ORtg {r.ortg,6:F1} eFG {r.efg,5:F1} win {r.win,5:F1} top {r.top,4:F1} ast {r.ast,4:F1}");
    Console.WriteLine($"{A.Name} v {B.Name}, {n} games each");
    Print("Normal (null)", Run(null));
    if (args[0] == "possession")
    {
        // TX3 (run 331): the six Possession rows and the Pick & roll card, each step against Normal; plus the share of
        // shots taken by the club's top scorer and the assisted share of makes.
        foreach (var row in Enum.GetValues<PossessionLever>())
            foreach (var step in new[] { -2, -1, 1, 2 })
            {
                var lv = new TacticLevers(); lv.Set(row, step);
                Print($"{row} {step:+0;-0}", Run(lv));
            }
        foreach (var step in new[] { -2, -1, 1, 2 }) Print($"PickAndRoll {step:+0;-0}", Run(new TacticLevers { PickAndRoll = step }));
        return;
    }
    foreach (var lever in Enum.GetValues<LocationLever>())
        foreach (var step in new[] { -2, -1, 1, 2 })
        {
            var lv = new TacticLevers(); lv.Set(lever, step);
            Print($"{lever} {step:+0;-0}", Run(lv));
        }
    return;
}
if (args.Length > 0 && args[0] == "familiar")
{
    // K52 (run 463): the familiarity a computer bench's own plan reaches when it re-plans for every opponent. Every club
    // of a real world plays 82 games against random opponents; from game 21 on, the familiarity of the system and scheme
    // each side runs at tip-off is averaged (the centres in Familiarity.OffCentre / DefCentre).
    var fsim = new GameSimulator();
    double so = 0, sd = 0; int nn = 0;
    foreach (ulong seed in new ulong[] { 11, 12, 13 })
    {
        var (teams, rules) = Benches(seed);
        var rng = new Random((int)seed);
        for (int round = 0; round < 82; round++)
        {
            var order = teams.OrderBy(_ => rng.Next()).ToList();
            for (int i = 0; i + 1 < order.Count; i += 2)
            {
                fsim.Simulate(order[i], order[i + 1], rules, (ulong)(seed * 100000 + (ulong)(round * 100 + i)));
                if (round < 20) continue;
                foreach (var t in new[] { order[i], order[i + 1] })
                { so += Familiarity.Of(t.Tactic, t.Tactic.System); sd += Familiarity.Of(t.Tactic, t.Tactic.Scheme); nn++; }
            }
        }
        Console.Error.WriteLine($"seed {seed}: off {so / nn:F3} def {sd / nn:F3}");
    }
    Console.WriteLine($"Played system familiarity {so / nn:F3}, played scheme {sd / nn:F3} ({nn} side-games)");
    return;
}
// K52 (run 463): HW_FAMK sets the familiarity logit for an A/B (0 = no familiarity).
var labCfg = new EngineConfig();
if (Environment.GetEnvironmentVariable("HW_FAMK") is { } famk) labCfg.FamiliarityLogit = double.Parse(famk, System.Globalization.CultureInfo.InvariantCulture);
var sim = new GameSimulator(labCfg);
var results = new Dictionary<string, List<double>>();
bool keepOnly = args.Contains("--keep"); args = args.Where(x => x != "--keep").ToArray();   // N1 (run 577): only the two "K" rows
int nGames = int.Parse(args.Length > 0 ? args[0] : "160");
foreach (ulong seed in new ulong[] { 11, 12, 13, 14, 15, 16 })
{
    var (benches, rules) = Benches(seed); // real teams only (D61 B, #478)
    bool college = rules.Periods == 2;
    var teams = benches.OrderBy(t => QuickSim.Strength(t)).ToList();
    var a = teams[teams.Count / 2]; var b = teams[teams.Count / 2 - 1];
    double early = 0, late = 0;   // K52 (run 463): win % in the first 20 games and after (familiarity grows with use)
    double Win(Action<Team> set, bool everyGame = false)
    {
        int we = 0, wl = 0;
        a.Tactic = new Tactic(); set(a); b.Tactic = new Tactic();
        if (!a.Tactic.Auto) { var (star, dbl) = CoachAi.TheirStar(b, null); a.Tactic.StarStopperId = star != null ? CoachAi.Stopper(CoachAi.Rotation(a, null))?.Id : null; a.Tactic.DoubleStar = dbl; }
        int w = 0;
        for (int i = 0; i < nGames; i++)
        {
            if (everyGame) set(a);
            // K52 (run 463): in a season a bench that re-plans for every opponent sits at the league's usual familiarity
            // (the lab plays one opponent all along, so auto would learn its one plan); only a side that keeps one plan
            // (a fixed system or "keep my system") learns it here.
            if (a.Tactic.Auto || everyGame) { a.Tactic.SystemFamiliarity = null; a.Tactic.SchemeFamiliarity = null; }
            b.Tactic.SystemFamiliarity = null; b.Tactic.SchemeFamiliarity = null;
            var r = i % 2 == 0 ? sim.Simulate(a, b, rules, (ulong)(5000 + i)) : sim.Simulate(b, a, rules, (ulong)(5000 + i));
            var mine = r.Home.Team == a ? r.Home : r.Away; var them = r.Home.Team == a ? r.Away : r.Home;
            if (mine.Points > them.Points) { w++; if (i < 20) we++; else wl++; }
        }
        early = we * 100.0 / Math.Min(20, nGames); late = nGames > 20 ? wl * 100.0 / (nGames - 20) : 0;
        return w * 100.0 / nGames;
    }
    void Add(string k, double v) { (results.TryGetValue(k, out var l) ? l : results[k] = new()).Add(v); }
    double auto = Win(_ => { });
    double autoEarly = early, autoLate = late;
    Add("auto", 0);
    void Split(string k) { Add(k + " g1-20", early - autoEarly); Add(k + " g21+", late - autoLate); }
    if (!keepOnly)
    {
    // The halftime read is on by default (D20), so every row but "scout+half" turns it off to measure the choice alone (review #10).
    // A manual coach who copies, before the game, exactly what auto would pick: measures the cost of being "read".
    Add("M mirror-auto", Win(t => { t.Tactic.Auto = true; CoachAi.Prepare(t, b, null); t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = false; }, everyGame: true) - auto);
    // A manual coach who takes the assistant's suggestion before every game (the Tactics page's "Use suggestion").
    Add("M scout", Win(t => { t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = false; var rot = CoachAi.Rotation(t, null); var (ts, td) = CoachAi.TheirPlan(b, t, null);
        t.Tactic.System = CoachAi.BestSystem(rot, td); t.Tactic.Scheme = CoachAi.BestScheme(rot, ts); }, everyGame: true) - auto);
    // The same, plus the halftime read (#268): the assistant counters what they're really running for the second half.
    Add("M scout+half", Win(t => { t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = true; var rot = CoachAi.Rotation(t, null); var (ts, td) = CoachAi.TheirPlan(b, t, null);
        t.Tactic.System = CoachAi.BestSystem(rot, td); t.Tactic.Scheme = CoachAi.BestScheme(rot, ts); }, everyGame: true) - auto);
    foreach (var os in Enum.GetValues<OffensiveSystem>()) { Add($"O {os}", Win(t => { t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = false; t.Tactic.System = os; t.Tactic.Scheme = CoachAi.BestScheme(CoachAi.Rotation(t, null)); }) - auto); Split($"O {os}"); }
    foreach (var d in Enum.GetValues<DefensiveScheme>()) { Add($"D {d}", Win(t => { t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = false; t.Tactic.Scheme = d; t.Tactic.System = CoachAi.BestSystem(CoachAi.Rotation(t, null)); }) - auto); Split($"D {d}"); }
    }
    // K52 (run 463): "keep my system, adjust per opponent": the roster's best system and scheme, kept all game, with the
    // assistant's star matchup and double for the night.
    Add("K keep best", Win(t => { t.Tactic.Auto = false; t.Tactic.KeepSystem = true; var rot = CoachAi.Rotation(t, null); t.Tactic.System = CoachAi.BestSystem(rot, null, FitLevel.Of(t, college)); t.Tactic.Scheme = CoachAi.BestScheme(rot, null, FitLevel.Of(t, college)); }) - auto); Split("K keep best");
    // N1 (run 577): the same plan without it: the halftime read may switch (what a coach who picks a system had by default).
    Add("K best, read at half", Win(t => { t.Tactic.Auto = false; t.Tactic.HalftimeAdjust = true; var rot = CoachAi.Rotation(t, null); t.Tactic.System = CoachAi.BestSystem(rot, null, FitLevel.Of(t, college)); t.Tactic.Scheme = CoachAi.BestScheme(rot, null, FitLevel.Of(t, college)); }) - auto); Split("K best, read at half");
    Console.Error.WriteLine($"seed {seed} auto {auto:F1}");
}
foreach (var (k, l) in results) Console.WriteLine($"{k,-22} {l.Average():+0.0;-0.0}  [{string.Join(" ", l.Select(x => x.ToString("+0;-0")))}]");
