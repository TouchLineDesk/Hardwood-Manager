using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;

namespace Hardwood.Core.Audit;

/// <summary>K107 (run 574): what the committee goes by, read on each Selection Sunday of a real Division I left to itself: how closely
/// its order follows October's, who gets the at-large places, who is left out with a season that earned one, and how far the poll and the bracket disagree.</summary>
public static class SelectionAudit
{
    public static string Run(ulong seed, int seasons)
    {
        var sb = new System.Text.StringBuilder();
        var rng = new Rng(seed);
        var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        var cw = CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1), real: true);
        var sim = new GameSimulator();
        var rows = new List<double[]>();
        sb.AppendLine($"# Selection Sundays: seed {seed}, {seasons} seasons");
        for (int year = 2026; year < 2026 + seasons; year++)
        {
            var ids = cw.Programs.Select(t => t.Id).ToList();
            var october = Order(ids, cw.SelectionRating());
            cw.PlayThroughGrowing(new DateOnly(year, 10, 1), cw.SelectionDay(), sim, rng, seed);
            var s = cw.Season;
            var net = cw.NetRanks();
            var strength = Order(ids, id => QuickSim.Strength(cw.Program(id)!));
            var margins = Order(ids, Margins(cw));
            var poll = cw.LivePollOrder();
            bool Power(int id) => CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[id]).Power;
            string Say(int id) { var (w, l) = cw.Record(id); return $"{cw.Program(id)!.City} {w}-{l} (NET {net[id]}, on margins {margins[id]}, October {october[id]}, strength {strength[id]})"; }
            var auto = s.ConferenceChampions.Values.ToHashSet();
            var atLarge = s.Seeds.Keys.Where(id => !auto.Contains(id)).ToList();
            var outside = atLarge.Where(id => !Power(id)).ToList();
            var robbed = ids.Where(id => !s.Seeds.ContainsKey(id) && cw.Record(id).wins >= 26 && margins[id] <= 45).ToList();
            var thin = atLarge.Where(id => cw.Record(id) is var (w, l) && w - l <= 4).ToList();
            var ranked = poll.Select((id, i) => (id, Line: i / 4 + 1)).ToList();
            var pollOut = ranked.Take(20).Where(x => !s.Seeds.ContainsKey(x.id)).Select(x => x.id).ToList();
            var topLow = ranked.Take(5).Where(x => s.Seeds.GetValueOrDefault(x.id, 17) > 3).Select(x => x.id).ToList();
            int off = ranked.Count(x => Math.Abs(s.Seeds.GetValueOrDefault(x.id, 12) - x.Line) >= 3);
            // H973 (run 591): the leagues whose champion is a low seed nearly every real March.
            bool Small(int id) => CollegeWorld.Conferences.First(c => c.Key == cw.ConferenceOf[id]) is { Power: false, Short: not ("Pac-12" or "Mountain West" or "WCC" or "A-10" or "American") };
            var small = s.ConferenceChampions.Values.Where(Small).ToList();
            var weak = atLarge.Where(id => strength[id] > 90).ToList();
            rows.Add(new double[] { Agree(net, october), Agree(net, strength), Agree(net, margins), outside.Count, robbed.Count, thin.Count, pollOut.Count, topLow.Count, off,
                weak.Count, atLarge.Count(Small), small.Count(id => s.Seeds[id] <= 9) > 0 ? 1 : 0, small.Count(id => s.Seeds[id] <= 7) > 0 ? 1 : 0, small.Count(id => s.Seeds[id] <= 9 && strength[id] > 60) > 0 ? 1 : 0, small.Average(id => s.Seeds[id]), small.Min(id => s.Seeds[id]) });
            if (year < 2029)
            {
                sb.AppendLine($"\n{year + 1}: at-large outside the power leagues: {string.Join("; ", outside.Select(Say))}");
                sb.AppendLine($"  26+ wins, top 45 on margins, left out: {string.Join("; ", robbed.Select(Say))}");
                sb.AppendLine($"  at large, four games over .500 or fewer: {string.Join("; ", thin.Select(Say))}");
                sb.AppendLine($"  top 20 in the poll, left out: {string.Join("; ", pollOut.Select(Say))}; top 5, below a 3 seed: {string.Join("; ", topLow.Select(id => $"{Say(id)} a {s.Seeds.GetValueOrDefault(id)} seed"))}");
                sb.AppendLine($"  small leagues' champions on a 10 seed or better: {string.Join("; ", small.Where(id => s.Seeds[id] <= 10).Select(id => $"{Say(id)} a {s.Seeds[id]} seed"))}; at large, below 90th in strength: {string.Join("; ", weak.Select(Say))}");
                sb.AppendLine($"  1 seeds: {string.Join("; ", s.Seeds.Where(x => x.Value == 1).Select(x => Say(x.Key)))}");
            }
            cw.PlayThroughGrowing(cw.SelectionDay(), new DateOnly(year + 1, 6, 30), sim, rng, seed);
            gen = new PlayerGenerator(new Rng(rng.NextULong()), gen.NextId);
            cw.Summer(new DateOnly(year + 1, 7, 1), new List<Player>(), gen, new DevelopmentEngine(rng), rng);
            cw.News.Clear();
            cw.StartSeason(year + 1, rng);
        }
        sb.AppendLine("\n| A season, on average | |\n|---|---|");
        string[] names = { "The committee's order against October's (rank correlation)", "against true strength", "against margins alone", "At-large bids outside the power leagues",
            "26+ wins and top 45 on margins, left out", "At large at four games over .500 or fewer", "Top 20 in the poll, left out", "Top 5 in the poll, below a 3 seed", "Ranked teams three lines or more from their poll place",
            "At large, below 90th in strength", "At large from a small league", "Seasons with a small league's champions on a 9 seed or better", "on a 7 seed or better", "on a 9 seed or better, below 60th in strength", "A small league's champions, mean seed", "the best of them" };
        for (int i = 0; i < names.Length; i++) sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"| {names[i]} | {rows.Average(r => r[i]):0.00} |");
        return sb.ToString();
    }

    private static Dictionary<int, int> Order(List<int> ids, Func<int, double> by) =>
        ids.OrderByDescending(by).ThenBy(id => id).Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i + 1);

    private static double Agree(IReadOnlyDictionary<int, int> a, IReadOnlyDictionary<int, int> b)
    {
        double n = a.Count;
        return 1 - 6 * a.Sum(kv => Math.Pow(kv.Value - b[kv.Key], 2)) / (n * (n * n - 1));
    }

    /// <summary>A yardstick the game doesn't use: average margin (capped at 20) against the schedule, least squares, one game's pull to the mean.</summary>
    private static Func<int, double> Margins(CollegeWorld cw)
    {
        var x = cw.Programs.ToDictionary(t => t.Id, _ => 0.0);
        var games = cw.Programs.ToDictionary(t => t.Id, _ => new List<(int Opp, double Margin)>());
        foreach (var g in cw.Season.Games.Where(g => g.Played))
        {
            double m = Math.Clamp(g.HomePts!.Value - g.AwayPts!.Value - (g.IsNeutral() ? 0 : cw.HomeCourtPoints(g.HomeId)), -20, 20);
            games[g.HomeId].Add((g.AwayId, m)); games[g.AwayId].Add((g.HomeId, -m));
        }
        for (int sweep = 0; sweep < 300; sweep++)
            foreach (var (id, list) in games) x[id] = list.Sum(g => g.Margin + x[g.Opp]) / (list.Count + 1);
        return id => x[id];
    }
}
