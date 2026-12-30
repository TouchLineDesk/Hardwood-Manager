using System.Globalization;
using System.Text;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Audit;

/// <summary>
/// Run 575: a coached program's money and buildings over a long career, in the college world alone. The assistant recruits every week, the fund buys every arena and gym level as soon as it can and, in one of the two runs, a
/// brand-new arena once the program qualifies. The same seed plays both; they differ from the first dollar spent differently, so compare the means over several seeds.
/// </summary>
public static class ArenaAudit
{
    public sealed record Year(int Season, int Wins, int Losses, int Reached, double Prestige, int Rank, double Boosters, long Fund, int Arena, int Gym, string Site, double Fill, double ClassStars);

    /// <param name="coach">Ability added to each of the program's players for the season alone: a coach who gets more out of them.</param>
    public static List<Year> Career(ulong seed, string school, int seasons, bool newArena, int coach)
    {
        var rng = new Rng(seed); var gen = new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000);
        var cw = CollegeWorld.Generate(gen, rng, new DateOnly(2026, 10, 1), real: true); var sim = new GameSimulator(); var arc = new List<Year>();
        var me = cw.Programs.First(p => p.City == school); cw.ManagedProgramId = me.Id; ProgramBuilding.Ensure(me, cw.Prestige[me.Id]);
        for (int year = 2026; year < 2026 + seasons; year++)
        {
            var was = me.Roster.ToDictionary(p => p, p => p.CurrentAbility); foreach (var p in me.Roster) p.CurrentAbility += coach;
            for (var day = new DateOnly(year, 10, 5); day < new DateOnly(year + 1, 6, 30); day = day.AddDays(7))
            {
                Build(cw, me, day, newArena, inSeason: cw.Season.Games.Any(g => g.Played) && cw.Season.ChampionId == null);
                cw.PlayThroughGrowing(day.AddDays(-7), day, sim, rng, seed); cw.NewTrailWeek(me, CollegeWorld.MondayOf(day), delegated: true);
            }
            cw.PlayThrough(new DateOnly(year + 1, 6, 30), sim, rng);
            var (w, l) = cw.Record(me.Id); int reached = cw.MadnessReached(me.Id); double fill = cw.CampusFill(me, 0);
            foreach (var (p, ability) in was) p.CurrentAbility = ability + (p.Growth?.Grown ?? 0);   // K110 B: the months he grew stay
            var freshmen = cw.Recruits.Values.Where(r => r.CommittedTo == me.Id && r.ClassOf == year + 1).ToList();
            var pool = new List<Player>(); gen = new PlayerGenerator(new Rng(rng.NextULong()), gen.NextId);
            cw.Summer(new DateOnly(year + 1, 7, 1), pool, gen, new DevelopmentEngine(rng), rng);
            var b = me.Money.Program; var f = me.Money.Facilities;
            arc.Add(new(year, w, l, reached, cw.Prestige[me.Id], cw.PrestigeRanks()[me.Id], b.Boosters, b.Fund, f.Arena.Level, f.Practice.Level,
                b.NewArena is { } a ? a.Stage == ArenaStage.Building ? $"building {a.Paid}/{NewArena.Payments}{(a.Slipped > 0 ? $", slipped {a.Slipped}" : "")}" : a.Stage.ToString().ToLowerInvariant() : "", fill, freshmen.Count == 0 ? 0 : freshmen.Average(r => r.Stars)));
            cw.News.Clear(); cw.CoachNews.Clear(); cw.StartSeason(year + 1, rng);
        }
        return arc;
    }

    private static void Build(CollegeWorld cw, Team me, DateOnly day, bool newArena, bool inSeason)
    {
        if (ProgramBuilding.Affordable(me, cw.Prestige[me.Id]) is { } x) ProgramBuilding.Build(me, x.Kind, openNow: !inSeason);
        if (!newArena || me.Money.Facilities.Practice.Level < 5) return;
        if (NewArena.SaveBlocked(cw, me) == null) NewArena.StartSaving(cw, me, day);
        if (NewArena.GroundBlocked(me) == null) NewArena.BreakGround(me, day);
    }

    public static string Run(IReadOnlyList<ulong> seeds, string school, int seasons, int coach, bool detail)
    {
        var sb = new StringBuilder(); var inv = CultureInfo.InvariantCulture;
        sb.AppendLine($"# {school}, {seasons} seasons, coach +{coach}, seeds {string.Join(", ", seeds)}");
        var all = new Dictionary<bool, List<(List<Year> Arc, int? Opens)>> { [false] = new(), [true] = new() };
        foreach (var seed in seeds)
            foreach (bool build in new[] { false, true })
            {
                var arc = Career(seed, school, seasons, build, coach); int? open = arc.FirstOrDefault(y => y.Site == "open")?.Season + 1;
                all[build].Add((arc, open));
                if (detail) foreach (var y in arc)
                    sb.AppendLine(string.Create(inv, $"{seed} {(build ? "new" : "stay")} {y.Season}: {y.Wins}-{y.Losses} r{y.Reached}, prestige {y.Prestige:0.0} (No. {y.Rank}), boosters {y.Boosters:0}, fund {ProgramBuilding.Money(y.Fund)}, arena {y.Arena}, gym {y.Gym}, full {y.Fill:P0}, class {y.ClassStars:0.0} {y.Site}"));
                sb.AppendLine($"seed {seed} {(build ? "with" : "without")}: ground-saving from season {Nth(arc, y => y.Site != "")}, ground broken by {Nth(arc, y => y.Site.StartsWith("building", StringComparison.Ordinal) || y.Site == "open")}, first season in it {(open is { } o ? o - 2026 + 1 : "never")}, slipped {arc.Select(y => y.Site).LastOrDefault(s => s.Contains("slipped", StringComparison.Ordinal)) ?? "none"}");
            }
        // The seasons played in the new building, against the same seasons of the career that stayed.
        for (int i = 0; i < seeds.Count; i++)
            if (all[true][i].Opens is { } o && o < 2026 + seasons) foreach (bool build in new[] { false, true }) sb.AppendLine($"seed {seeds[i]} from season {o - 2026 + 1}, {(build ? "new arena" : "stayed")}: {Mean(all[build][i].Arc.Where(y => y.Season >= o).ToList())}");
        foreach (bool build in new[] { false, true })
            sb.AppendLine($"all seasons, {(build ? "new arena" : "stayed")}: {Mean(all[build].SelectMany(a => a.Arc).ToList())}");
        return sb.ToString();
        string Nth(List<Year> arc, Func<Year, bool> f) => arc.FindIndex(y => f(y)) is var n && n < 0 ? "never" : $"{n + 1}";
        string Mean(List<Year> ys) => ys.Count == 0 ? "-" : string.Create(inv, $"{ys.Count} seasons, wins {ys.Average(y => y.Wins):0.0}, bids {ys.Average(y => y.Reached >= 0 ? 1.0 : 0):P0}, Final Fours {ys.Count(y => y.Reached >= 5)}, titles {ys.Count(y => y.Reached >= 7)}, prestige {ys.Average(y => y.Prestige):0.0}, class {ys.Average(y => y.ClassStars):0.00} stars");
    }
}
