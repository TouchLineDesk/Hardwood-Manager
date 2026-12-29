namespace Hardwood.Core.College;

/// <summary>
/// K107 and H898 (run 574): what this season's results say about every program, and nothing from before it. The season's rating
/// (<see cref="CollegeSeason.Elo"/>) opens each October at the squad's strength plus its prestige, and thirty games barely move it, so
/// the committee used to pick March on October's order. This is the same formula settled: the ratings at which every program's
/// results, each weighed against what was expected of it, cancel out. A win always helps and a loss always hurts, more against a
/// stronger or a weaker side. A strong league shows in its games against the others, so no conference has a weight of its own.
/// Worked out from the games, so nothing is saved, and a past day or a "what if" is judged by the same rule.
/// </summary>
public sealed partial class CollegeWorld
{
    /// <summary>The games a program has played, on average, when October's rating stops counting for the committee (about the end of
    /// January). Before that it counts in proportion, so November's order isn't three results. Infinite: the old rule.</summary>
    public static double OctoberGoneBy = 20;

    /// <summary>How far programs spread (one standard deviation, in rating points) before a result is in: it holds an unbeaten
    /// or a winless team to a finite rating. It is a calibration too: a smaller spread draws the leagues together, because only the autumn's
    /// games tie them, and so sends more small-league teams at large (`selection`, three seeds: about 8 a year at 130, 4.7 at 200, 2.5 at
    /// 350; the real field has about 4 to 7). <see cref="ResultWorth"/> follows from it.</summary>
    public static double ResultsSpread = 200;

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
        double pull = LogOdds / ResultsSpread * (LogOdds / ResultsSpread), x = 0;
        for (int i = 0; i < 100; i++)
        {
            double slope = pull, sum = -pull * x;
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
        double pull = scale / ResultsSpread * (scale / ResultsSpread);
        var x = new double[n];
        for (int sweep = 0; sweep < 400; sweep++)
        {
            double most = 0;
            for (int i = 0; i < n; i++)
            {
                double slope = pull, sum = -pull * x[i];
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
            if (most < 1e-6) break;
        }
        var d = new Dictionary<int, double>(n);
        for (int i = 0; i < n; i++) d[Programs[i].Id] = 1500 + scale * x[i];
        return d;
    }
}
