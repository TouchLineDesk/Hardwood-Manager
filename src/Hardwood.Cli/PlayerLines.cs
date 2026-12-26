using System.Globalization;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Cli;

/// <summary>
/// Run 551 (H729, H730, H743, H755): do the real players' lines come out like the players? One real-world NBA regular season
/// under the engine: who leads in assists, rebounds and blocks, how many men reach the marks a real season has, how each
/// real player's rates per 36 follow his real ones, and the team totals. `--dump file.csv` writes every player.
/// </summary>
internal static class PlayerLines
{
    private static readonly string[] Watch =
    {
        "Nikola Jokić", "Trae Young", "Cade Cunningham", "Tyrese Haliburton", "LaMelo Ball", "Luka Dončić", "James Harden", "Josh Giddey",
        "Stephon Castle", "Davion Mitchell", "Donovan Mitchell", "Victor Wembanyama", "Rudy Gobert", "Karl-Anthony Towns", "Donovan Clingan",
        "Luke Kornet", "Walker Kessler", "Alperen Şengün", "Deandre Ayton", "Jalen Duren", "Chet Holmgren", "Evan Mobley",
    };

    private sealed class Sum
    {
        public int G, Ast, OReb, DReb, Blk, Stl, Tov, Pts, Fta, Ftm, Tpa;
        public double Min;
    }

    public static int Run(League league, ulong seed, string? dump)
    {
        var inv = CultureInfo.InvariantCulture;
        var real = RealPlayers.Rate().GroupBy(r => r.Line.Name).ToDictionary(g => g.Key, g => g.First());
        var rng = new Rng(seed ^ 0xABCDEF);
        var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
        var games = new SeasonSimulator(rng, EngineConfig.Default).Run(league, schedule).RegularSeason;
        var tot = new Dictionary<Player, Sum>();
        foreach (var g in games)
        foreach (var box in new[] { g.Home, g.Away })
        foreach (var l in box.Lines.Where(l => l.Seconds > 0))
        {
            if (!tot.TryGetValue(l.Player, out var t)) tot[l.Player] = t = new Sum();
            t.G++; t.Min += l.Minutes; t.Ast += l.Assists; t.OReb += l.OReb; t.DReb += l.DReb; t.Blk += l.Blocks; t.Stl += l.Steals;
            t.Tov += l.Turnovers; t.Pts += l.Points; t.Fta += l.FTA; t.Ftm += l.FTM; t.Tpa += l.ThreePA;
        }
        double teamGames = games.Count * 2;
        double Team(Func<Sum, int> f) => tot.Values.Sum(f) / teamGames;
        Console.WriteLine($"=== seed {seed}: {games.Count} games ===");
        Console.WriteLine(string.Create(inv, $"a team a game: {Team(t => t.Pts):F1} pts, {Team(t => t.Ast):F1} ast, {Team(t => t.OReb):F1} oreb, {Team(t => t.DReb):F1} dreb, {Team(t => t.Blk):F2} blk, {Team(t => t.Stl):F1} stl, {Team(t => t.Tov):F1} tov, {Team(t => t.Fta):F1} fta at {tot.Values.Sum(t => t.Ftm) / (double)tot.Values.Sum(t => t.Fta):.000}"));

        var qual = tot.Where(kv => kv.Value.G >= 50).ToList();
        void Leaders(string name, Func<Sum, double> f, Func<Player, string> note, params double[] marks)
        {
            Console.WriteLine($"{name}: " + string.Join("   ", marks.Select(m => string.Create(inv, $"{m:F1}+: {qual.Count(kv => f(kv.Value) / kv.Value.G >= m)}"))));
            Console.WriteLine("  " + string.Join(", ", qual.OrderByDescending(kv => f(kv.Value) / kv.Value.G).Take(12)
                .Select(kv => string.Create(inv, $"{kv.Key.LastName} {f(kv.Value) / kv.Value.G:F1} ({note(kv.Key)})"))));
        }
        Leaders("assists", t => t.Ast, p => $"{p.Attributes[Attr.Passing]}/{p.Attributes[Attr.CourtVision]}", 7, 8, 9);
        Leaders("rebounds", t => t.OReb + t.DReb, p => $"{p.Attributes[Attr.OffensiveRebounding]}/{p.Attributes[Attr.DefensiveRebounding]}", 10, 12, 14);
        Leaders("blocks", t => t.Blk, p => $"{p.Attributes[Attr.Block]}", 1.5, 2);
        Leaders("turnovers", t => t.Tov, p => $"{p.Attributes[Attr.BallHandling]}", 3);
        Console.WriteLine($"under 60% from the line (2+ a game): {qual.Count(kv => kv.Value.Fta >= 2 * kv.Value.G && kv.Value.Ftm < 0.6 * kv.Value.Fta)}   8+ threes tried: {qual.Count(kv => kv.Value.Tpa >= 8 * kv.Value.G)}");

        // Each real player's rate per 36 against his real one (800+ minutes in both).
        var both = tot.Where(kv => kv.Value.Min >= 800 && real.TryGetValue(kv.Key.Name, out var r) && r.Rates["Min"] >= 800).ToList();
        foreach (var (name, key, f) in new (string, string, Func<Sum, double>)[]
                 { ("assists", "AST", t => t.Ast), ("off. rebounds", "ORB", t => t.OReb), ("def. rebounds", "DRB", t => t.DReb), ("blocks", "BLK", t => t.Blk), ("steals", "STL", t => t.Stl), ("turnovers", "TOV", t => t.Tov) })
        {
            var sim = both.Select(kv => f(kv.Value) / kv.Value.Min * 36).ToList();
            var act = both.Select(kv => real[kv.Key.Name].Rates[key]).ToList();
            Console.Write(string.Create(inv, $"{name,-14} per 36 v real: r {RealCheck.Correlation(sim, act):F2}, average miss {sim.Zip(act, (a, b) => Math.Abs(a - b)).Average():F2};"));
            foreach (var pos in Enum.GetValues<Position>())
            {
                var at = both.Select((kv, i) => (kv, i)).Where(x => x.kv.Key.PrimaryPosition == pos).Select(x => x.i).ToList();
                Console.Write(string.Create(inv, $" {pos} {at.Average(i => sim[i]):F2}/{at.Average(i => act[i]):F2}"));
            }
            Console.WriteLine();
        }
        Console.WriteLine($"{"",-24} {"role",-13} {"CA",3} {"mpg",5} {"pts",5} {"ast",5} {"reb",5} {"blk",5} {"tov",5}   real per 36: ast orb drb blk   ratings pas/vis or/dr blk ft");
        foreach (var kv in Watch.Select(n => tot.FirstOrDefault(x => x.Key.Name == n)).Where(kv => kv.Key != null))
        {
            var (p, t) = (kv.Key, kv.Value); var a = p.Attributes; var r = real[p.Name].Rates;
            Console.WriteLine(string.Create(inv, $"{p.Name,-24} {league.Teams.First(x => x.Roster.Contains(p)).Tactic.RoleOf(p),-13} {p.CurrentAbility,3} {t.Min / t.G,5:F1} {(double)t.Pts / t.G,5:F1} {(double)t.Ast / t.G,5:F1} {(double)(t.OReb + t.DReb) / t.G,5:F1} {(double)t.Blk / t.G,5:F1} {(double)t.Tov / t.G,5:F1}   {r["AST"],5:F1} {r["ORB"],4:F1} {r["DRB"],4:F1} {r["BLK"],4:F1}   {a[Attr.Passing]}/{a[Attr.CourtVision]} {a[Attr.OffensiveRebounding]}/{a[Attr.DefensiveRebounding]} {a[Attr.Block]} {a[Attr.FreeThrow]}"));
        }
        if (dump != null)
            File.WriteAllLines(dump, new[] { "name,pos,height,ca,g,min,ast36,orb36,drb36,blk36,tov36,ftpct,rast,rorb,rdrb,rblk,rtov,rft,rmin,pas,vis,or,dr,blk,ft,str,ver,pf,crash" }
                .Concat(tot.Where(kv => real.ContainsKey(kv.Key.Name)).Select(kv =>
                {
                    var (p, t) = (kv.Key, kv.Value); var a = p.Attributes; var r = real[p.Name].Rates;
                    string F(double v) => v.ToString("F3", inv);
                    double k = 36 / Math.Max(1, t.Min);
                    return string.Join(",", p.Name.Replace(",", ""), p.PrimaryPosition, p.HeightCm, p.CurrentAbility, t.G, F(t.Min), F(t.Ast * k), F(t.OReb * k), F(t.DReb * k), F(t.Blk * k), F(t.Tov * k), F(t.Fta > 0 ? (double)t.Ftm / t.Fta : 0),
                        F(r["AST"]), F(r["ORB"]), F(r["DRB"]), F(r["BLK"]), F(r["TOV"]), F(r["FT%"]), F(r["Min"]),
                        a[Attr.Passing], a[Attr.CourtVision], a[Attr.OffensiveRebounding], a[Attr.DefensiveRebounding], a[Attr.Block], a[Attr.FreeThrow], a[Attr.Strength], a[Attr.Vertical], p.Tendencies.PassFirst, p.Tendencies.CrashGlass);
                })));
        return 0;
    }
}
