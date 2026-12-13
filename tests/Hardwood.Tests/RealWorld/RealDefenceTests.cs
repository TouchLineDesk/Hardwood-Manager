using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.RealWorld;
using Xunit;

namespace Hardwood.Tests.RealWorld;

/// <summary>
/// H508: a real player's defence ratings come from how he defends (steals, blocks, size, his defensive honours and how
/// much of his team's offence he carries), not from his overall ability. Jokić guarded the rim as well as Gobert;
/// Dončić guarded the perimeter far better than Caruso.
/// </summary>
[Collection(NamePackCollection.Name)]
public class RealDefenceTests
{
    private static readonly string[] Watch =
    {
        "Nikola Jokić", "Rudy Gobert", "Victor Wembanyama", "Evan Mobley", "Jaren Jackson Jr.", "Ivica Zubac", "Draymond Green",
        "Luka Dončić", "Alex Caruso", "Shai Gilgeous-Alexander", "Dyson Daniels", "Luguentz Dort", "Amen Thompson", "Herbert Jones",
        "Derrick White", "Jrue Holiday", "Toumani Camara", "Trae Young", "Stephen Curry", "Anthony Edwards", "Kevin Durant", "Jalen Brunson",
    };

    private static List<Player> Rotation(League league) =>
        league.Teams.Take(30).SelectMany(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(9)).ToList();

    private static List<Player> Top5(League league) =>
        league.Teams.Take(30).SelectMany(t => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(5)).ToList();

    /// <summary>The DPOY rating the awards read (Awards.DefenseScore's attribute part).</summary>
    private static double Guard(Player p) =>
        Math.Max(p.Attributes[Attr.PerimeterDefense], p.Attributes[Attr.InteriorDefense]) * 0.6 + p.Attributes[Attr.HelpDefense] * 0.4;

    [Fact]
    public void Rim_and_perimeter_defence_belong_to_the_real_defenders_not_the_best_players()
    {
        try
        {
            var league = RealCheck.Build(2026);
            var all = league.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Name);
            Player P(string n) => all[n];
            int Int(string n) => P(n).Attributes[Attr.InteriorDefense];
            int Per(string n) => P(n).Attributes[Attr.PerimeterDefense];
            Assert.True(Int("Rudy Gobert") >= Int("Nikola Jokić") + 3, $"Gobert {Int("Rudy Gobert")} v Jokić {Int("Nikola Jokić")}");
            Assert.True(Int("Victor Wembanyama") > Int("Nikola Jokić"));
            Assert.True(Per("Alex Caruso") > Per("Luka Dončić"), $"Caruso {Per("Alex Caruso")} v Dončić {Per("Luka Dončić")}");
            Assert.True(Per("Dyson Daniels") >= Per("Trae Young") + 2, $"Daniels {Per("Dyson Daniels")} v Young {Per("Trae Young")}");
            // Across the real rotations, defence no longer follows overall ability.
            var rot = Rotation(league);
            double r = RealCheck.Correlation(rot.Select(p => (double)p.CurrentAbility).ToList(), rot.Select(Guard).ToList());
            Assert.True(r < 0.55, $"r(CA, defence) = {r:F2}");
            // The ten best rated defenders include the league's known stoppers, and at most three of the ten best players.
            var top10 = rot.OrderByDescending(Guard).ThenByDescending(p => p.CurrentAbility).Take(10).Select(p => p.Name).ToList();
            Assert.Contains("Rudy Gobert", top10);
            Assert.Contains("Victor Wembanyama", top10);
            var stars = rot.OrderByDescending(p => p.CurrentAbility).Take(10).Select(p => p.Name).ToHashSet();
            Assert.True(top10.Count(stars.Contains) <= 3, string.Join(", ", top10));
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void Shaping_defence_keeps_the_mean_his_ability_implies()
    {
        var rated = RealPlayers.Rate().ToDictionary(r => r.Line.Name);
        foreach (var (name, ca) in new[] { ("Nikola Jokić", 185), ("Rudy Gobert", 140), ("Alex Caruso", 112), ("Luka Dončić", 182) })
        {
            var p = RealPlayers.Build(rated[name], ca, 1, new Rng(9), new DateOnly(2027, 2, 1));
            double mean = AttrInfo.All.Average(a => (double)p.Attributes[a]);
            Assert.InRange(mean, Hardwood.Core.Generation.PlayerGenerator.MeanAttributeFor(ca) - 0.8, Hardwood.Core.Generation.PlayerGenerator.MeanAttributeFor(ca) + 0.8);
        }
        // Across the whole real league (review): the mean drift stays small on average (the restore works in whole points).
        try
        {
            var league = RealCheck.Build(2026);
            var names = RealPlayers.Lines.Select(l => l.Name).ToHashSet();
            var real = league.Teams.SelectMany(t => t.Roster).Where(p => names.Contains(p.Name)).ToList();
            double drift = real.Average(p => AttrInfo.All.Average(a => (double)p.Attributes[a]) - Hardwood.Core.Generation.PlayerGenerator.MeanAttributeFor(p.CurrentAbility));
            Assert.InRange(drift, -0.2, 0.2);
        }
        finally { Brand.Real = false; }
    }

    /// <summary>Probe (HW_DEFPROBE=file): the watch list and the league-wide picture, for the run file.</summary>
    [Fact]
    public void Probe()
    {
        var path = Environment.GetEnvironmentVariable("HW_DEFPROBE");
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            var lines = new List<string>();
            foreach (ulong seed in new ulong[] { 2026, 77 })
            {
                var league = RealCheck.Build(seed);
                var all = league.Teams.SelectMany(t => t.Roster).GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
                lines.Add($"seed {seed}: name CA per int help stl blk guard");
                foreach (var n in Watch.Where(all.ContainsKey))
                {
                    var a = all[n].Attributes;
                    lines.Add($"  {n,-26} {all[n].CurrentAbility,3} {a[Attr.PerimeterDefense],2} {a[Attr.InteriorDefense],2} {a[Attr.HelpDefense],2} {a[Attr.Steal],2} {a[Attr.Block],2} {Guard(all[n]):F1}");
                }
                var rot = Rotation(league);
                lines.Add($"  r(CA, guard) = {RealCheck.Correlation(rot.Select(p => (double)p.CurrentAbility).ToList(), rot.Select(Guard).ToList()):F2}; " +
                          $"r(CA, per) = {RealCheck.Correlation(rot.Select(p => (double)p.CurrentAbility).ToList(), rot.Select(p => (double)p.Attributes[Attr.PerimeterDefense]).ToList()):F2}; " +
                          $"r(CA, int) = {RealCheck.Correlation(rot.Select(p => (double)p.CurrentAbility).ToList(), rot.Select(p => (double)p.Attributes[Attr.InteriorDefense]).ToList()):F2}");
                lines.Add($"  rotation means: per {rot.Average(p => p.Attributes[Attr.PerimeterDefense]):F2} int {rot.Average(p => p.Attributes[Attr.InteriorDefense]):F2} help {rot.Average(p => p.Attributes[Attr.HelpDefense]):F2}; starters' (top 5) per {Top5(league).Average(p => p.Attributes[Attr.PerimeterDefense]):F2} int {Top5(league).Average(p => p.Attributes[Attr.InteriorDefense]):F2} help {Top5(league).Average(p => p.Attributes[Attr.HelpDefense]):F2}");
                var deep = league.Teams.Take(30).SelectMany(t => t.Roster).Where(p => p.CurrentAbility < 90).ToList();
                lines.Add($"  under CA 90 ({deep.Count}): per {deep.Average(p => p.Attributes[Attr.PerimeterDefense]):F2} int {deep.Average(p => p.Attributes[Attr.InteriorDefense]):F2} help {deep.Average(p => p.Attributes[Attr.HelpDefense]):F2}");
                lines.Add("  top 10 guard: " + string.Join(", ", rot.OrderByDescending(Guard).ThenByDescending(p => p.CurrentAbility).Take(10).Select(p => $"{p.Name} {Guard(p):F1}")));
                var stars = rot.OrderByDescending(p => p.CurrentAbility).Take(10).Select(p => p.Name).ToHashSet();
                lines.Add($"  stars in top 10 guard: {rot.OrderByDescending(Guard).ThenByDescending(p => p.CurrentAbility).Take(10).Count(p => stars.Contains(p.Name))}");
            }
            File.WriteAllLines(path, lines);
        }
        finally { Brand.Real = false; }
    }
}
