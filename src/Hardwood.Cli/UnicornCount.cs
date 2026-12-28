using System.Globalization;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.World;

namespace Hardwood.Cli;

/// <summary>D99 (run 563): how many players have a gift (<see cref="Unicorns"/>), who they are, and how many of them play enough to show it.</summary>
internal static class UnicornCount
{
    public static void Print(string when, League league, GameWorld world, int show = 12)
    {
        void Row(string name, IEnumerable<Team> clubs)
        {
            var teams = clubs.Distinct().ToList();
            var men = teams.SelectMany(t => t.Roster.Select(p => (t, p, g: Unicorns.Of(p)))).Where(x => x.g != null).ToList();
            var play = teams.Where(t => t.Roster.Count >= 5).SelectMany(t => CoachAi.Rotation(t, null)).ToHashSet();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{when} {name}: {men.Count} of {teams.Sum(t => t.Roster.Count)} ({string.Join(", ", men.GroupBy(x => x.g).OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Count()}"))}), {men.Count(x => play.Contains(x.p))} in a rotation, {teams.Count} clubs"));
            Console.WriteLine("  " + string.Join(", ", men.OrderByDescending(x => x.p.CurrentAbility).Take(show).Select(x => $"{x.p.Name} {x.p.PrimaryPosition} {x.p.CurrentAbility} ({x.g}, {x.t.Abbreviation})")));
        }
        Row("NBA", league.Teams);
        Row("other pros", world.Competitions.SelectMany(c => c.Clubs).Where(t => !league.Teams.Contains(t)));
        if (world.College is { } c) Row("college", c.Programs);
    }

    /// <summary>`hardwood unicorns`; with `--ab N`: each club with one in its rotation plays N games against random clubs of its league twice, same
    /// seeds, with him used for his gift and in his usual role: what building around him is worth.</summary>
    public static int Run(League league, GameWorld world, ulong seed, int ab, double? pass = null, double? own = null, bool only = false)
    {
        Print($"seed {seed}", league, world, 40);
        if (ab <= 0) return 0;
        var cfg = EngineConfig.Default; if (pass is { } pe) cfg.UnicornPassEdge = pe; if (own is { } oe) cfg.UnicornOwnEdge = oe;
        var clubs = league.Teams.Select(t => (t, all: league.Teams.ToList(), college: false))
            .Concat(world.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic).SelectMany(c => c.Clubs.Select(t => (t, all: c.Clubs.ToList(), college: false))))
            .Concat(world.College!.Programs.Select(t => (t, all: world.College.Programs.ToList(), college: true)));
        var sum = new Dictionary<(string, UnicornGift), List<double>>();
        foreach (var (t, all, college) in clubs)
        {
            if (t.Roster.Count < 8 || all.Count < 2) continue;
            // The best one, when he starts or nearly.
            if (CoachAi.Rotation(t, null).Take(6).FirstOrDefault(p => Unicorns.Of(p) != null) is not { } man) continue;
            string where = league.Teams.Contains(t) ? "NBA" : college ? "college" : "other pros";
            var g = Unicorns.Of(man)!.Value;
            var key = (where, g);
            if (only && where != "NBA") continue;
            if (where != "NBA" && sum.TryGetValue(key, out var have) && have.Count >= 8) continue;
            var rules = where == "NBA" ? league.Rules : college ? Rules.College : Rules.Fiba;
            var rng = new Rng(seed ^ (ulong)t.Id);
            double margin = 0, pts = 0; int[] w = new int[2]; double[] ast = new double[2], pointsOf = new double[2];
            for (int i = 0; i < ab; i++)
            {
                Team opp; do opp = all[rng.Next(all.Count)]; while (opp == t || opp.Roster.Count < 8);
                ulong s = rng.NextULong();
                for (int k = 0; k < 2; k++)
                {
                    bool auto = t.Tactic.Auto; t.Tactic.Auto = false;   // (an automatic bench clears the roles)
                    t.Tactic.Roles.Clear(); if (k == 1) t.Tactic.Roles[man.Id] = Roles.BestUsual(man);
                    var r = new GameSimulator(cfg).Simulate(t, opp, rules, s, false);
                    t.Tactic.Auto = auto; t.Tactic.Roles.Clear();
                    double m = r.Home.Points - r.Away.Points; margin += k == 0 ? m : -m; if (m > 0) w[k]++;
                    var l = r.Home.Lines.FirstOrDefault(x => x.Player == man); ast[k] += l?.Assists ?? 0; pointsOf[k] += l?.Points ?? 0;
                }
            }
            if (!sum.TryGetValue(key, out var list)) sum[key] = list = new();
            list.Add(margin / ab);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {where} {man.Name} {man.PrimaryPosition} {man.CurrentAbility} ({g}, {t.Abbreviation}; usual {Roles.BestUsual(man)}): {margin / ab:+0.00;-0.00} points a game, wins {w[0]} v {w[1]} of {ab}, assists {ast[0] / ab:F1} v {ast[1] / ab:F1}, points {pointsOf[0] / ab:F1} v {pointsOf[1] / ab:F1}"));
        }
        foreach (var (k, v) in sum.OrderBy(x => x.Key)) Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{k.Item1} {k.Item2}: {v.Average():+0.00;-0.00} points a game over {v.Count} men x {ab}"));
        return 0;
    }
}
