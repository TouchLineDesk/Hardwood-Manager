using System.Text;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;

namespace Hardwood.Core.Audit;

/// <summary>
/// H453: are the right men the first option? Set a simulated real-world season's shot volume against each player's real
/// volume (Basketball-Reference, blended this season and last, per 36). A club's first option is its man with the most shots
/// a game (40+ games); the real one is its man with the most real shots a game (real per 36 × real minutes), among the
/// players the club has.
/// </summary>
public static class FirstOptionCheck
{
    public sealed record Result(int Clubs, int Same, int InRealTopTwo, double Correlation, int Pairs, List<string> Misses, double RankCorrelation = 0)
    {
        public double SameShare => Clubs == 0 ? 0 : (double)Same / Clubs;
    }

    public static Result Measure(IReadOnlyList<(Player p, int g, int fga, double min, Team team)> season, IReadOnlyDictionary<string, RealRating> real)
    {
        var qual = season.Where(x => x.g >= 40).ToList();
        int clubs = 0, same = 0, top2 = 0;
        var misses = new List<string>();
        var ranks = new List<double>();
        foreach (var club in qual.GroupBy(x => x.team))
        {
            var known = club.Where(x => real.ContainsKey(x.p.Name)).ToList();
            if (known.Count < 3) continue;
            double RealPerGame(Player p) { var r = real[p.Name]; return r.Rates["FGA"] * r.Minutes / 36.0; }
            var simTop = club.OrderByDescending(x => (double)x.fga / x.g).First();
            var realOrder = known.OrderByDescending(x => RealPerGame(x.p)).ToList();
            clubs++;
            // Within the club: the order of its eight busiest shooters here against their real order (Spearman).
            var eight = known.OrderByDescending(x => x.min).Take(8).ToList();
            if (eight.Count >= 5)
                ranks.Add(Pearson(Rank(eight.Select(x => (double)x.fga / x.g).ToList()).Zip(Rank(eight.Select(x => RealPerGame(x.p)).ToList())).ToList()));
            if (simTop.p == realOrder[0].p) same++;
            if (realOrder.Take(2).Any(x => x.p == simTop.p)) top2++;
            else misses.Add($"{club.Key.Abbreviation}: {simTop.p.Name} {(double)simTop.fga / simTop.g:F1} (real {(real.TryGetValue(simTop.p.Name, out var rr) ? (rr.Rates["FGA"] * rr.Minutes / 36).ToString("F1") : "-")}), "
                            + $"real first option {realOrder[0].p.Name} {RealPerGame(realOrder[0].p):F1} (here {SimPerGame(club, realOrder[0].p):F1})");
        }
        // Shots per 36 against real shots per 36, for rotation players with a real sample of 500+ minutes.
        var pairs = qual.Where(x => x.min / x.g >= 15 && real.TryGetValue(x.p.Name, out var r) && r.Rates["Min"] >= 500)
            .Select(x => (sim: x.fga / x.min * 36, real: real[x.p.Name].Rates["FGA"])).ToList();
        return new Result(clubs, same, top2, Pearson(pairs), pairs.Count, misses, ranks.Count == 0 ? 0 : ranks.Average());
    }

    public static string Report(IReadOnlyList<(Player p, int g, int fga, double min, Team team)> season, IReadOnlyDictionary<string, RealRating> real, ulong seed)
    {
        var r = Measure(season, real);
        var sb = new StringBuilder();
        sb.AppendLine($"firstoption seed {seed}: {r.Clubs} clubs");
        sb.AppendLine($"first option = real first option: {r.Same}/{r.Clubs} ({r.SameShare:P0})   in the real top two: {r.InRealTopTwo}/{r.Clubs}   shots per 36 r = {r.Correlation:F2} ({r.Pairs} players)   club order r = {r.RankCorrelation:F2}");
        foreach (var m in r.Misses) sb.AppendLine("  miss " + m);
        return sb.ToString();
    }

    private static double SimPerGame(IEnumerable<(Player p, int g, int fga, double min, Team team)> club, Player p) =>
        club.Where(x => x.p == p).Select(x => (double)x.fga / x.g).FirstOrDefault();

    private static List<double> Rank(List<double> xs) =>
        xs.Select(x => (double)xs.Count(y => y > x) + (xs.Count(y => y == x) - 1) / 2.0).ToList();

    private static double Pearson(List<(double sim, double real)> xs)
    {
        if (xs.Count < 3) return 0;
        double mx = xs.Average(x => x.sim), my = xs.Average(x => x.real);
        double sxy = xs.Sum(x => (x.sim - mx) * (x.real - my)), sxx = xs.Sum(x => (x.sim - mx) * (x.sim - mx)), syy = xs.Sum(x => (x.real - my) * (x.real - my));
        return sxx <= 0 || syy <= 0 ? 0 : sxy / Math.Sqrt(sxx * syy);
    }
}
