namespace Hardwood.Core.College;

/// <summary>
/// K107 and H898 (run 574): what this season's results say about every program, and nothing from before it. The season's rating
/// (<see cref="CollegeSeason.Elo"/>) opens each October at the squad's strength plus its prestige, and thirty games barely move it, so
/// the committee used to pick March on October's order. This is the same formula settled: the ratings at which every program's
/// results, each weighed against what was expected of it, cancel out. A win always helps and a loss always hurts, more against a
/// stronger or a weaker side. H973 (run 591): a program is judged as one of its league, and the league by its programs' games against the
/// others (<see cref="LeagueSpread"/>); nothing says beforehand which leagues are strong.
/// Worked out from the games, so nothing is saved, and a past day or a "what if" is judged by the same rule.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>The games a program has played, on average, when October's rating stops counting for the committee (about the end of
    /// January). Before that it counts in proportion, so November's order isn't three results. Infinite: the old rule.</summary>
    public static double OctoberGoneBy = 20;

    /// <summary>How far programs spread round their league's level (one standard deviation, in rating points) before a result is in: it holds an unbeaten
    /// or a winless team to a finite rating. <see cref="ResultWorth"/> follows from it.</summary>
    public static double ResultsSpread = 200;

    /// <summary>H973 (run 591): how far the leagues' own levels spread round the average program, in rating points, before a game between them is in.
    /// Without it (0, the rule of run 574) every program is held to the division's average, which draws the leagues together: the SWAC's champions,
    /// 130th in strength, were an 8 seed. The wider it is, the more a league's autumn counts for each of its programs. It is a calibration
    /// (`selection`, four seeds of 15 seasons, at 0 / 50 / 60 / 200): seasons with a small league's champions on a 9 seed or better and below 60th in strength
    /// 75 / 37 / 17 / under 12%; at-large teams from outside the power leagues 5.7 / 3.3 / 2.4 / 1.0; 26-win teams who earned a place and were left out 0 / 0.04 / 0.04 / 0.5 a
    /// season, which is K107 coming back. In a career's first four seasons, twelve seeds, at 0 / 50 / 60: 50 / 12 / 4%, 3.4 / 1.9 / 1.4 at large, and
    /// seasons with none of them 1 / 4 / 13 of 48: 50 keeps the middle leagues in March.
    /// Run 574 aimed at the real field's 4 to 7 at large from outside the power leagues; 50 is below that on purpose, the price of the weak leagues' right seeds.
    /// Four seeds are noisy (45 / 50 / 60 / 75 gave 39 / 37 / 17 / 22%), so don't fine-tune on them.</summary>
    public static double LeagueSpread = 50; // never set in tests: shared by every test class

    /// <summary>One unit's hold on a rating from a spread in rating points: none for an infinite spread.</summary>
    private static double Pull(double spread) => LogOdds / spread * (LogOdds / spread);

    /// <summary>A league's level, given what its programs' ratings add up to (both from an average program, in log odds).</summary>
    private static double LeagueLevel(double sum, int programs) =>
        LeagueSpread <= 0 ? 0 : Pull(ResultsSpread) * sum / (programs * Pull(ResultsSpread) + Pull(LeagueSpread));

    /// <summary>The share of October's rating (the season's own as it stands today, which began there) still in the committee's: all of it before the first game, none from <see cref="OctoberGoneBy"/> games.</summary>
    private double OctoberShare(CollegeSeason s) =>
        double.IsInfinity(OctoberGoneBy) ? 1 : Math.Clamp(1 - 2.0 * s.Games.Count(g => g.Played) / Math.Max(1, Programs.Count) / OctoberGoneBy, 0, 1);

    /// <summary>Rating points in one unit of log odds.</summary>
    private const double LogOdds = 400 / 2.302585092994046;

    /// <summary>One program's rating at the end of a season with these results of its own, everyone else as rated today (the March page's
    /// "what moves you"). It is where <see cref="ResultsRatings"/> puts it once every game is played.</summary>
    internal double SettledAgainst(int id, IEnumerable<CollegeGame> results, Func<int, double> today)
    {
        var mine = results.Where(g => g.Played && (g.HomeId == id || g.AwayId == id)).Select(g =>
        {
            bool home = g.HomeId == id;
            double floor = g.IsNeutral() ? 0 : 60 * HomeCourtPoints(g.HomeId) / 2.5;
            return (Against: today(home ? g.AwayId : g.HomeId) - (home ? floor : -floor), Won: g.WinnerId == id,
                    Weight: Math.Log(Math.Abs(g.HomePts!.Value - g.AwayPts!.Value) + 1) / Math.Log(GuideMargin + 1));
        }).ToList();
        string league = ConferenceOf[id];
        var members = InConference(league).ToList();
        double level = LeagueLevel(members.Sum(t => (today(t.Id) - 1500) / LogOdds), members.Count);
        double pull = Pull(ResultsSpread), x = level;
        for (int i = 0; i < 100; i++)
        {
            double slope = pull, sum = -pull * (x - level);
            foreach (var (against, won, weight) in mine)
            {
                double p = 1 / (1 + Math.Exp((against - 1500) / LogOdds - x));
                sum += weight * ((won ? 1 : 0) - p);
                slope += weight * p * (1 - p);
            }
            double step = Math.Clamp(sum / slope, -1, 1);
            x += step;
            if (Math.Abs(step) < 1e-9) break;
        }
        return 1500 + LogOdds * x;
    }

    /// <summary>Every program's rating on these results alone (1500 is an average program).</summary>
    private Dictionary<int, double> ResultsRatings(CollegeSeason s)
    {
        const double scale = LogOdds;
        int n = Programs.Count;
        var index = new Dictionary<int, int>(n);
        for (int i = 0; i < n; i++) index[Programs[i].Id] = i;
        var home = Programs.Select(t => 60 * HomeCourtPoints(t.Id) / 2.5 / scale).ToArray();
        // Each program's games: the opponent, the floor's edge to this side, the weight of the margin, and whether it won.
        var mine = new List<(int Opp, double Edge, double Weight, bool Won)>[n];
        for (int i = 0; i < n; i++) mine[i] = new(40);
        foreach (var g in s.Games)
        {
            if (!g.Played || !index.TryGetValue(g.HomeId, out int h) || !index.TryGetValue(g.AwayId, out int a)) continue;
            double edge = g.IsNeutral() ? 0 : home[h], weight = Math.Log(Math.Abs(g.HomePts!.Value - g.AwayPts!.Value) + 1) / Math.Log(GuideMargin + 1);
            bool won = g.HomePts > g.AwayPts;
            mine[h].Add((a, edge, weight, won));
            mine[a].Add((h, -edge, weight, !won));
        }
        // One program at a time, a Newton step to where its own results balance, until nobody moves. The solution is unique, so the
        // order doesn't matter to it; the start and the steps are fixed, so the same results always give the same numbers.
        double pull = Pull(ResultsSpread);
        var x = new double[n];
        var leagues = Enumerable.Range(0, n).GroupBy(i => ConferenceOf[Programs[i].Id]).Select(g => g.ToArray()).ToArray();
        var level = new double[leagues.Length];
        var leagueOf = new int[n];
        for (int c = 0; c < leagues.Length; c++) foreach (int i in leagues[c]) leagueOf[i] = c;
        for (int sweep = 0; sweep < 400; sweep++)
        {
            double most = 0;
            for (int i = 0; i < n; i++)
            {
                double slope = pull, sum = -pull * (x[i] - level[leagueOf[i]]);
                foreach (var (opp, edge, weight, won) in mine[i])
                {
                    double p = 1 / (1 + Math.Exp(x[opp] - x[i] - edge));
                    sum += weight * ((won ? 1 : 0) - p);
                    slope += weight * p * (1 - p);
                }
                double step = Math.Clamp(sum / slope, -1, 1);
                x[i] += step;
                most = Math.Max(most, Math.Abs(step));
            }
            // Then each league as a whole: its games against the others move all its programs together (one by one they
            // would follow slowly, held where they are by their games against each other).
            for (int c = 0; c < leagues.Length && LeagueSpread > 0; c++)
            {
                level[c] = LeagueLevel(leagues[c].Sum(i => x[i]), leagues[c].Length);
                double slope = Pull(LeagueSpread), sum = -slope * level[c];
                foreach (int i in leagues[c])
                    foreach (var (opp, edge, weight, won) in mine[i])
                    {
                        if (leagueOf[opp] == c) continue;
                        double p = 1 / (1 + Math.Exp(x[opp] - x[i] - edge));
                        sum += weight * ((won ? 1 : 0) - p);
                        slope += weight * p * (1 - p);
                    }
                double step = slope > 0 ? Math.Clamp(sum / slope, -1, 1) : 0;
                foreach (int i in leagues[c]) x[i] += step;
                level[c] += step;
                most = Math.Max(most, Math.Abs(step));
            }
            if (most < 1e-6) break;
        }
        var d = new Dictionary<int, double>(n);
        for (int i = 0; i < n; i++) d[Programs[i].Id] = 1500 + scale * x[i];
        return d;
    }
}
