using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;

namespace Hardwood.Core.Season;

/// <summary>
/// W6 (run 249, `claude/world-stories-plan.md`): a named era. A club's run of titles (the pros), or of Final Fours with
/// titles among them (college), close enough together to read as one stretch: "The Chicago Bulls years, 1991–98".
/// Years are the years titles were won (the 2026-27 season's title is 2027). <see cref="Key"/> is the franchise (its
/// abbreviation in the pros) or the school (college).
/// </summary>
public sealed record Era(string Key, string Club, int? TeamId, int First, int Last, IReadOnlyList<int> TitleYears, IReadOnlyList<int> FinalYears,
    bool College, bool Ongoing, bool FromSave, IReadOnlyList<string> Lines)
{
    public int Titles => TitleYears.Count;
    /// <summary>"1991–98", or "1999–2007" across a century.</summary>
    public string Span => Eras.Span(First, Last);
    public string Name => $"The {Club} years, {Span}";
    /// <summary>A dynasty is five titles or more (or, in college, three titles); anything less is an era.</summary>
    public string Kind => (College ? Titles >= 3 : Titles >= 5) ? "Dynasty" : "Era";
}

/// <summary>Run 361: a club's live run toward an era (empty when none is going).</summary>
public sealed record EraPath(IReadOnlyList<int> Titles, IReadOnlyList<int> Fours, int? KeepBy);

/// <summary>One all-decade selection: the player, his position slot, the club he was with then and his decade in a line.</summary>
public sealed record DecadePick(int PlayerId, string Name, string Club, string Slot, double Score, string Line);

/// <summary>W6: a decade's two all-decade teams. <see cref="FromSeason"/> is the decade's first season this career saw.</summary>
public sealed record DecadeTeam(int Decade, int FromSeason, bool College, IReadOnlyList<DecadePick> First, IReadOnlyList<DecadePick> Second)
{
    public string Title => $"The {Decade}s";
    public bool Partial => FromSeason > Decade;
    public string Note => Partial ? $"From {Almanac.SeasonLabel(FromSeason)}, when this career began, to {Almanac.SeasonLabel(Decade + 9)}." : $"{Almanac.SeasonLabel(Decade)} to {Almanac.SeasonLabel(Decade + 9)}.";
}

/// <summary>W6: a draft class looked back on, <see cref="Seasons"/> seasons after it was picked.</summary>
public sealed record DraftRetro(int Year, int Seasons, int Picks, IReadOnlyList<string> Lines)
{
    public string Title => $"The {Year} draft, {Eras.SeasonsOn(Seasons)}";
}

/// <summary>
/// W6 (run 249): eras and dynasties. Built on demand from history only: the real NBA's champions since 1946-47 and the real
/// NCAA tournaments since 1985 (a real world), then this career's seasons on top; the season honours for the all-decade
/// teams; each drafted player's career for the draft classes. Nothing is saved, nothing draws a random number, and
/// nothing here writes to the session, so every older save gets its eras back and the RNG pins don't move. New eras and
/// the five- and ten-year draft retrospectives reach the inbox inside the summer's almanac (one message, as before).
/// </summary>
public static class Eras
{
    public const string AlmanacSection = "History in the making";
    /// <summary>The most seasons between two titles (pros) that still keeps one era going.</summary>
    public const int ProGap = 4;
    /// <summary>The most seasons between two Final Fours (college) that still keeps one era going.</summary>
    public const int CollegeGap = 2;
    /// <summary>A decade this career saw fewer seasons of gets no all-decade team (review: not one from a single season).</summary>
    public const int MinDecadeSeasons = 3;

    public static string Span(int first, int last) => first / 100 == last / 100 ? $"{first}–{last % 100:00}" : $"{first}–{last}";
    public static string SeasonsOn(int n) => n switch { 5 => "five years on", 10 => "ten years on", _ => $"{n} seasons on" };
    private static string Plural(int n, string one, string? many = null) => $"{n} {(n == 1 ? one : many ?? one + "s")}";
    private static string Years(IEnumerable<int> ys) => string.Join(", ", ys);

    // ------------------------------------------------------------------------------------------
    // The pros

    /// <summary>One title: the year won, the franchise key, the club's name then, the team (when in this world), the
    /// Finals MVP, the beaten finalist's key and whether this career played it.</summary>
    private sealed record Title(int Year, string Key, string Club, int? TeamId, string FinalsMvp, string RunnerUpKey, bool Save);

    private static List<Title> ProTimeline(GameSession s, Dictionary<int, Player>? players = null)
    {
        var list = new List<Title>();
        int firstSave = s.League.History.Count > 0 ? s.League.History.Min(h => h.Season) : s.League.Season;
        if (RealWorldData.IsReal(s.League))
            foreach (var r in RealWorldData.Seasons.Where(r => r.Season < firstSave))
            {
                string key = r.ChampionFranchise ?? r.Champion;
                int? id = r.ChampionFranchise is { } abbr ? s.League.Teams.FirstOrDefault(t => t.Abbreviation == abbr)?.Id : null;
                // The one Finals MVP from the beaten side (Jerry West, 1969) isn't the champions' (the pack has no MVP's team).
                string fmvp = r.Season == 1968 && r.FinalsMvp == "Jerry West" ? "" : r.FinalsMvp ?? "";
                list.Add(new Title(r.Season + 1, key, r.Champion, id, fmvp, r.RunnerUpFranchise ?? r.RunnerUp, false));
            }
        players ??= PlayersOf(s);
        foreach (var h in s.League.History.OrderBy(h => h.Season))
        {
            if (s.FindTeam(h.ChampionTeamId) is not { } champ) continue;
            string mvp = h.FinalsMvpPlayerId is { } f && players.TryGetValue(f, out var p) ? p.Name : "";
            list.Add(new Title(h.Season + 1, champ.Abbreviation, champ.FullName, champ.Id, mvp, s.FindTeam(h.RunnerUpTeamId)?.Abbreviation ?? "", true));
        }
        return list;
    }

    /// <summary>The years a club won the top league: its franchise's real titles before this career, then this career's.</summary>
    public static List<int> ProTitleYears(GameSession s, Team team) =>
        ProTimeline(s, new Dictionary<int, Player>()).Where(t => t.TeamId == team.Id).Select(t => t.Year).ToList();

    public static Dictionary<int, Player> PlayersOf(GameSession s) =>
        s.League.AllActivePlayers.Concat(s.League.FreeAgents).Concat(s.League.Retired).Concat(s.World?.Players ?? Enumerable.Empty<Player>())
            .Concat(s.World?.College?.Players ?? Enumerable.Empty<Player>()).Concat(s.Offseason?.Prospects ?? Enumerable.Empty<Player>())
            .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());

    /// <summary>Every pro era, newest first: three titles or more by one franchise, none more than <see cref="ProGap"/>
    /// seasons apart. <paramref name="upTo"/> leaves out titles after that year (the almanac's view of a past summer).</summary>
    public static List<Era> Pro(GameSession s, int upTo = int.MaxValue, Dictionary<int, Player>? players = null) =>
        ProFrom(s, ProTimeline(s, players).Where(t => t.Year <= upTo).ToList());

    private static List<Era> ProFrom(GameSession s, List<Title> timeline)
    {
        var eras = new List<Era>();
        if (timeline.Count == 0) return eras;
        int latest = timeline.Max(t => t.Year);
        foreach (var g in timeline.GroupBy(t => t.Key))
        {
            var titles = g.OrderBy(t => t.Year).ToList();
            foreach (var run in Runs(titles, t => t.Year, ProGap))
            {
                if (run.Count < 3) continue;
                int first = run[0].Year, last = run[^1].Year;
                var lost = timeline.Where(t => t.RunnerUpKey == g.Key && t.Year >= first && t.Year <= last).Select(t => t.Year).OrderBy(y => y).ToList();
                var lines = new List<string> { $"{Plural(run.Count, "title")} in {last - first + 1} seasons: {Years(run.Select(t => t.Year))}." };
                if (lost.Count > 0) lines.Add($"Also beaten in the Finals in {Years(lost)}.");
                var mvps = run.Where(t => t.FinalsMvp.Length > 0).GroupBy(t => t.FinalsMvp).OrderByDescending(x => x.Count()).ThenBy(x => x.Min(t => t.Year))
                    .Select(x => x.Count() > 1 ? $"{x.Key} ×{x.Count()}" : x.Key).ToList();
                if (mvps.Count > 0) lines.Add($"Finals MVP{(mvps.Count == 1 && !mvps[0].Contains('×') ? "" : "s")}: {string.Join(", ", mvps)}.");
                int yours = run.Count(t => t.Save && t.TeamId is { } id && Almanac.TeamThatSeason(s, t.Year - 1, college: false) == id);
                if (yours > 0) lines.Add(yours == run.Count ? "You coached every one of these titles." : $"You coached {(yours == 1 ? "one" : yours.ToString())} of these titles.");
                bool ongoing = latest - last < ProGap && run.Any(t => t.Save || t.Year == latest);
                if (ongoing) lines.Add(last == latest ? "Still going: they are the reigning champions." : $"Still going: one more title by {last + ProGap} keeps it alive.");
                var end = run[^1];
                eras.Add(new Era(g.Key, end.Club, end.TeamId ?? s.League.Teams.FirstOrDefault(t => t.Abbreviation == g.Key)?.Id, first, last,
                    run.Select(t => t.Year).ToList(), lost, College: false, ongoing, run.Any(t => t.Save), lines));
            }
        }
        return eras.OrderByDescending(e => e.Last).ThenByDescending(e => e.Titles).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>Splits years (sorted) into runs where each is at most <paramref name="gap"/> after the one before.</summary>
    private static List<List<T>> Runs<T>(List<T> sorted, Func<T, int> year, int gap)
    {
        var runs = new List<List<T>>();
        foreach (var x in sorted)
            if (runs.Count > 0 && year(x) - year(runs[^1][^1]) <= gap) runs[^1].Add(x);
            else runs.Add(new List<T> { x });
        return runs;
    }

    /// <summary>The eras this career's season <paramref name="season"/> (its first year) named: they reach three titles (or
    /// the college bar) with that season's title. One line each, for the almanac.</summary>
    public static List<Era> NamedBy(GameSession s, int season, bool college, Dictionary<int, Player>? players = null)
    {
        int year = season + 1;
        var with = college ? CollegeEras(s, year) : Pro(s, year, players);
        var before = college ? CollegeEras(s, year - 1) : Pro(s, year - 1, players);
        return with.Where(e => e.Last == year && e.FromSave && !before.Any(b => b.Key == e.Key && b.First == e.First)).ToList();
    }

    // ------------------------------------------------------------------------------------------
    // College

    private sealed record Four(int Year, string School, bool Champion, bool RunnerUp, bool Save);

    private static List<Four> CollegeTimeline(GameSession s)
    {
        var list = new List<Four>();
        if (s.World.College is not { } cw) return list;
        int after = cw.IsReal ? RealCollegeHistory.LastYear : int.MinValue;
        if (cw.IsReal)
            foreach (var t in RealCollegeHistory.Tournaments)
                foreach (var school in t.FinalFour.Distinct().Where(x => !t.Vacated.Contains(x)))
                    list.Add(new Four(t.Year, school, school == t.Champion, school == t.RunnerUp, false));
        // This career's tournaments: the Final Four from the season honours, the final from the champions list.
        var seen = new HashSet<(int, string)>();
        foreach (var h in cw.History.Where(h => h.Year + 1 > after))
        {
            int year = h.Year + 1;
            void Add(int id, bool champ, bool runner)
            {
                if (cw.Program(id) is not { } p || !seen.Add((year, p.City))) return;
                list.Add(new Four(year, p.City, champ, runner, true));
            }
            Add(h.ChampionId, true, false);
            Add(h.RunnerUpId, false, true);
            if (cw.Awards.FirstOrDefault(a => a.Year == h.Year) is { } aw)
                foreach (var (id, r) in aw.Records.Where(kv => kv.Value.Length >= 3 && kv.Value[2] >= 5).OrderBy(kv => kv.Key)) Add(id, false, false);
        }
        return list;
    }

    /// <summary>A college run qualifies as an era with four Final Fours and a title, three Final Fours and two titles, or three titles.</summary>
    public static bool CollegeBar(int fours, int titles) => titles >= 3 || (fours >= 3 && titles >= 2) || (fours >= 4 && titles >= 1);

    /// <summary>Every college era, newest first: Final Fours by one program, none more than <see cref="CollegeGap"/> seasons
    /// apart, that clear <see cref="CollegeBar"/>.</summary>
    public static List<Era> CollegeEras(GameSession s, int upTo = int.MaxValue)
    {
        var eras = new List<Era>();
        var cw = s.World.College;
        var timeline = CollegeTimeline(s).Where(f => f.Year <= upTo).ToList();
        if (cw == null || timeline.Count == 0) return eras;
        int latest = timeline.Max(f => f.Year);
        foreach (var g in timeline.GroupBy(f => f.School))
            foreach (var run in Runs(g.OrderBy(f => f.Year).ToList(), f => f.Year, CollegeGap))
            {
                var titles = run.Where(f => f.Champion).Select(f => f.Year).ToList();
                if (!CollegeBar(run.Count, titles.Count)) continue;
                int first = run[0].Year, last = run[^1].Year;
                var program = cw.Programs.FirstOrDefault(p => p.City == g.Key);
                var lines = new List<string>
                {
                    $"{Plural(run.Count, "Final Four")} in {last - first + 1} seasons: {Years(run.Select(f => f.Year))}.",
                    $"National champions {Years(titles)}.",
                };
                var finals = run.Where(f => f.RunnerUp).Select(f => f.Year).ToList();
                if (finals.Count > 0) lines.Add($"Beaten in the final in {Years(finals)}.");
                var mops = run.Where(f => f.Save && f.Champion).Select(f => cw.Awards.FirstOrDefault(a => a.Year == f.Year - 1))
                    .Where(a => a?.OutstandingId != null).Select(a => a!.NameOf(a.OutstandingId!.Value)).ToList();
                if (mops.Count > 0) lines.Add($"Most Outstanding Player{(mops.Count == 1 ? "" : "s")}: {string.Join(", ", mops)}.");
                int yours = program == null ? 0 : run.Count(f => f.Save && Almanac.TeamThatSeason(s, f.Year - 1, college: true) == program.Id);
                if (yours > 0) lines.Add(yours == run.Count ? "You coached every one of these Final Fours." : $"You coached {(yours == 1 ? "one" : yours.ToString())} of these Final Fours.");
                bool ongoing = latest - last < CollegeGap && run.Any(f => f.Save || f.Year == latest);
                if (ongoing) lines.Add(last == latest ? "Still going: they reached the latest Final Four." : $"Still going: a Final Four by {last + CollegeGap} keeps it alive.");
                eras.Add(new Era(g.Key, program?.FullName ?? g.Key, program?.Id, first, last, titles, run.Select(f => f.Year).ToList(),
                    College: true, ongoing, run.Any(f => f.Save), lines));
            }
        return eras.OrderByDescending(e => e.Last).ThenByDescending(e => e.Titles).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>Run 361: the run your club is on now, toward an era: its title years and (college) Final Four years, as long as
    /// one more next season would still join it. <see cref="EraPath.KeepBy"/> is the last year that keeps it alive.</summary>
    public static EraPath PathOf(GameSession s, Team club, bool college)
    {
        int gap = college ? CollegeGap : ProGap;
        var marks = college ? CollegeTimeline(s).Where(f => f.School == club.City).Select(f => (f.Year, Title: f.Champion)).ToList()
            : ProTimeline(s).Where(t => t.TeamId == club.Id).Select(t => (t.Year, Title: true)).ToList();
        int latest = (college ? CollegeTimeline(s).Select(f => f.Year) : ProTimeline(s).Select(t => t.Year)).DefaultIfEmpty(0).Max();
        var run = Runs(marks.OrderBy(m => m.Year).ToList(), m => m.Year, gap).LastOrDefault();
        if (run == null || latest + 1 - run[^1].Year > gap) return new(Array.Empty<int>(), Array.Empty<int>(), null);
        return new(run.Where(m => m.Title).Select(m => m.Year).ToList(), college ? run.Select(m => m.Year).ToList() : Array.Empty<int>(), run[^1].Year + gap);
    }

    // ------------------------------------------------------------------------------------------
    // All-decade teams

    private sealed class Tally
    {
        public double Score;
        public int Top, First, Teams, Stars, FinalsMvps, Defence, Rookie;
        public readonly Dictionary<string, int> Clubs = new();
    }

    private static string Slot(Player? p) => p?.PrimaryPosition switch
    {
        Position.PG or Position.SG => "G",
        Position.SF or Position.PF => "F",
        Position.C => "C",
        _ => "",
    };

    /// <summary>Two teams of five (two guards, two forwards, a centre where the positions allow, the best left otherwise).</summary>
    private static (List<DecadePick>, List<DecadePick>) Pick(List<DecadePick> ranked)
    {
        List<DecadePick> One(List<DecadePick> pool)
        {
            var team = new List<DecadePick>();
            var need = new Dictionary<string, int> { ["G"] = 2, ["F"] = 2, ["C"] = 1 };
            foreach (var c in pool)
                if (team.Count < 5 && need.TryGetValue(c.Slot, out int n) && n > 0) { team.Add(c); need[c.Slot] = n - 1; }
            foreach (var c in pool)
                if (team.Count < 5 && !team.Contains(c)) team.Add(c);
            return team.OrderBy(c => c.Slot switch { "G" => 0, "F" => 1, "C" => 2, _ => 3 }).ThenByDescending(c => c.Score).ToList();
        }
        var first = One(ranked);
        var second = One(ranked.Where(c => !first.Contains(c)).ToList());
        return (first, second);
    }

    private static string DecadeLine(Tally t, bool college)
    {
        var parts = new List<string>();
        if (t.Top > 0) parts.Add(college ? Plural(t.Top, "National Player of the Year award") : Plural(t.Top, "MVP"));
        if (t.Teams > 0) parts.Add(Plural(t.Teams, college ? "All-America team" : "All-League team") + (t.First > 0 && t.First < t.Teams ? $" ({t.First} first)" : t.First == t.Teams && t.Teams > 0 ? " (all first)" : ""));
        if (t.FinalsMvps > 0) parts.Add(college ? Plural(t.FinalsMvps, "Most Outstanding Player award") : Plural(t.FinalsMvps, "Finals MVP"));
        if (t.Defence > 0) parts.Add(college ? Plural(t.Defence, "Defensive Player of the Year award") : Plural(t.Defence, "DPOY"));
        if (t.Stars > 0) parts.Add(Plural(t.Stars, "All-Star game"));
        if (parts.Count == 0 && t.Rookie > 0) parts.Add(college ? "Freshman of the Year" : "Rookie of the Year");
        return string.Join(" · ", parts);
    }

    /// <summary>The pros' all-decade teams for every decade whose last season (its "9" year) this career has finished.</summary>
    public static List<DecadeTeam> ProDecades(GameSession s, Dictionary<int, Player>? players = null)
    {
        players ??= PlayersOf(s);
        var list = new List<DecadeTeam>();
        foreach (var dec in s.League.History.GroupBy(h => h.Season / 10 * 10).OrderByDescending(g => g.Key))
        {
            if (!dec.Any(h => h.Season == dec.Key + 9) || dec.Count() < MinDecadeSeasons) continue;
            var tally = new Dictionary<int, Tally>();
            Tally T(int id) => tally.TryGetValue(id, out var t) ? t : tally[id] = new Tally();
            foreach (var h in dec)
            {
                var a = h.Awards;
                if ((h.MvpPlayerId ?? a?.Mvp) is { } mvp) { T(mvp).Score += 10; T(mvp).Top++; }
                if (a == null) continue;
                for (int i = 0; i < a.AllLeague.Count && i < 3; i++)
                    foreach (var id in a.AllLeague[i]) { T(id).Score += 6 - 2 * i; T(id).Teams++; if (i == 0) T(id).First++; }
                foreach (var id in a.AllStarsEast.Concat(a.AllStarsWest)) { T(id).Score += 1.5; T(id).Stars++; }
                if (a.Dpoy is { } d) { T(d).Score += 3; T(d).Defence++; }
                if (h.FinalsMvpPlayerId is { } f) { T(f).Score += 4; T(f).FinalsMvps++; }
                if (a.Roy is { } r) { T(r).Score += 1; T(r).Rookie++; }
                // The club as that season's ballots had it (any award's vote line), never where he plays today (review).
                foreach (var v in a.MvpVoting.Concat(a.DpoyVoting).Concat(a.RoyVoting).Concat(a.SixthManVoting).Where(v => v.Team.Length > 0 && tally.ContainsKey(v.PlayerId)))
                    tally[v.PlayerId].Clubs[v.Team] = tally[v.PlayerId].Clubs.GetValueOrDefault(v.Team) + 1;
            }
            var ranked = tally.Where(kv => kv.Value.Score >= 4 && players.ContainsKey(kv.Key))
                .OrderByDescending(kv => kv.Value.Score).ThenBy(kv => kv.Key)
                .Select(kv =>
                {
                    var p = players[kv.Key];
                    string club = kv.Value.Clubs.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key).FirstOrDefault() ?? "";
                    return new DecadePick(p.Id, p.Name, club, Slot(p), kv.Value.Score, DecadeLine(kv.Value, college: false));
                }).ToList();
            if (ranked.Count < 5) continue;
            var (first, second) = Pick(ranked);
            list.Add(new DecadeTeam(dec.Key, dec.Min(h => h.Season), College: false, first, second));
        }
        return list;
    }

    /// <summary>College all-decade teams, from the season honours (CS5) of every finished decade.</summary>
    public static List<DecadeTeam> CollegeDecades(GameSession s, Dictionary<int, Player>? players = null)
    {
        var list = new List<DecadeTeam>();
        if (s.World.College is not { } cw) return list;
        players ??= PlayersOf(s);
        foreach (var dec in cw.Awards.GroupBy(a => a.Year / 10 * 10).OrderByDescending(g => g.Key))
        {
            if (!dec.Any(a => a.Year == dec.Key + 9) || dec.Count() < MinDecadeSeasons) continue;
            var tally = new Dictionary<int, Tally>();
            var names = new Dictionary<int, string>();
            Tally T(int id, CollegeAwards a)
            {
                if (!tally.TryGetValue(id, out var t)) tally[id] = t = new Tally();
                if (a.Names.TryGetValue(id, out var n)) names[id] = n;
                if (cw.Program(a.ProgramOf.GetValueOrDefault(id)) is { } prog) t.Clubs[prog.Abbreviation] = t.Clubs.GetValueOrDefault(prog.Abbreviation) + 1;
                return t;
            }
            foreach (var a in dec)
            {
                if (a.PlayerOfYearId is { } poy) { T(poy, a).Score += 10; tally[poy].Top++; }
                for (int i = 0; i < a.AllAmerica.Count && i < 3; i++)
                    foreach (var id in a.AllAmerica[i]) { T(id, a).Score += 6 - 2 * i; tally[id].Teams++; if (i == 0) tally[id].First++; }
                if (a.DefensiveId is { } d) { T(d, a).Score += 3; tally[d].Defence++; }
                if (a.OutstandingId is { } m) { T(m, a).Score += 4; tally[m].FinalsMvps++; }
                if (a.FreshmanId is { } f) { T(f, a).Score += 1; tally[f].Rookie++; }
            }
            var ranked = tally.Where(kv => kv.Value.Score >= 4 && names.ContainsKey(kv.Key))
                .OrderByDescending(kv => kv.Value.Score).ThenBy(kv => kv.Key)
                .Select(kv => new DecadePick(kv.Key, names[kv.Key],
                    kv.Value.Clubs.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key).FirstOrDefault() ?? "",
                    Slot(players.GetValueOrDefault(kv.Key)), kv.Value.Score, DecadeLine(kv.Value, college: true))).ToList();
            if (ranked.Count < 5) continue;
            var (first, second) = Pick(ranked);
            list.Add(new DecadeTeam(dec.Key, dec.Min(a => a.Year), College: true, first, second));
        }
        return list;
    }

    // ------------------------------------------------------------------------------------------
    // The best teams of this career (the pros; college's are on the College records tab)

    public sealed record BestTeam(int Season, int TeamId, string Club, int Wins, int Losses, string Finish, bool Yours)
    {
        public string Line => $"{Almanac.SeasonLabel(Season)} {Club}: {Wins}-{Losses}" + (Finish.Length > 0 ? $", {Finish}" : "");
    }

    /// <summary>This career's best top-league seasons: winning percentage, with a title worth five points of it and a Finals
    /// trip two.</summary>
    public static List<BestTeam> BestPro(GameSession s, int take = 10) =>
        s.League.History.SelectMany(h => h.Records.Where(r => r.wins + r.losses > 0).Select(r => (h, r)))
            .Select(x => (x.h, x.r, score: x.r.wins / (double)(x.r.wins + x.r.losses) + (x.r.teamId == x.h.ChampionTeamId ? 0.05 : x.r.teamId == x.h.RunnerUpTeamId ? 0.02 : 0)))
            .OrderByDescending(x => x.score).ThenByDescending(x => x.r.wins).ThenBy(x => x.h.Season).ThenBy(x => x.r.teamId)
            .Take(take)
            .Select(x => new BestTeam(x.h.Season, x.r.teamId, s.FindTeam(x.r.teamId)?.FullName ?? "?", x.r.wins, x.r.losses,
                x.r.teamId == x.h.ChampionTeamId ? "champions" : x.r.teamId == x.h.RunnerUpTeamId ? "beaten in the Finals" : "",
                Almanac.TeamThatSeason(s, x.h.Season, college: false) == x.r.teamId))
            .ToList();

    // ------------------------------------------------------------------------------------------
    // Draft classes revisited

    /// <summary>The summer this career is in (or last passed): the year of the newest finished season's title.</summary>
    private static int SummerYear(GameSession s) => s.League.History.Count > 0 ? s.League.History.Max(h => h.Season) + 1 : s.League.Season;

    /// <summary>Every draft held in this career that has at least <paramref name="minSeasons"/> finished seasons behind it, newest first.</summary>
    public static List<DraftRetro> DraftClasses(GameSession s, int minSeasons = 3, Dictionary<int, Player>? players = null)
    {
        players ??= PlayersOf(s);
        int now = SummerYear(s);
        return players.Values.Where(p => p.Draft != null).GroupBy(p => p.Draft!.Year)
            .Where(g => now - g.Key >= minSeasons).OrderByDescending(g => g.Key)
            .Select(g => Retro(s, g.Key, now - g.Key, g.ToList())).OfType<DraftRetro>().ToList();
    }

    /// <summary>One draft class, <paramref name="seasons"/> seasons on (null when it can't be told: no picks, or a class
    /// still in its first seasons).</summary>
    public static DraftRetro? DraftClass(GameSession s, int year, int seasons, Dictionary<int, Player>? players = null)
    {
        players ??= PlayersOf(s);
        return Retro(s, year, seasons, players.Values.Where(p => p.Draft?.Year == year).ToList());
    }

    private static DraftRetro? Retro(GameSession s, int year, int seasons, List<Player> cls)
    {
        if (cls.Count == 0 || seasons < 1) return null;
        string top = Names.Brand.TopShort;
        CareerTotals C(Player p) => s.League.Careers.TryGetValue(p.Id, out var c) ? c : new CareerTotals { PlayerId = p.Id };
        double V(Player p) => C(p).HallScore;
        var byPick = cls.OrderBy(p => p.Draft!.Pick).ToList();
        string Brief(Player p)
        {
            var c = C(p);
            var parts = new List<string>();
            if (c.Mvps > 0) parts.Add(Plural(c.Mvps, "MVP"));
            if (c.AllLeague > 0) parts.Add(Plural(c.AllLeague, "All-League team"));
            if (c.AllStars > 0) parts.Add(Plural(c.AllStars, "All-Star game"));
            if (c.Titles > 0) parts.Add(Plural(c.Titles, "title"));
            if (parts.Count == 0) parts.Add(c.Games > 0 ? $"{c.Ppg:0.0} ppg in {Plural(c.Games, "game")}" : $"no {top} games");
            return string.Join(", ", parts);
        }
        string Fate(Player p)
        {
            var c = C(p);
            if (s.League.Retired.Any(r => r.Id == p.Id)) return $"retired after {Plural(c.Seasons, "season")} ({Brief(p)})";
            // Only what changes at a season's end (careers, retirements), so the summer's edition reads the same all year (review).
            return c.Games > 0 ? Brief(p) : $"no {top} games yet";
        }
        int mvps = cls.Sum(p => C(p).Mvps), stars = cls.Count(p => C(p).AllStars > 0), allLeague = cls.Count(p => C(p).AllLeague > 0), roys = cls.Sum(p => C(p).Roys);
        var haul = new List<string>();
        if (mvps > 0) haul.Add(Plural(mvps, "MVP"));
        if (allLeague > 0) haul.Add(Plural(allLeague, "All-League player"));
        if (stars > 0) haul.Add(Plural(stars, "All-Star"));
        if (roys > 0) haul.Add(Plural(roys, "Rookie of the Year", "Rookies of the Year"));
        var lines = new List<string>
        {
            haul.Count > 0 ? $"{Plural(cls.Count, "pick")}: {JoinAnd(haul)}." : $"{Plural(cls.Count, "pick")}, and no All-Star yet.",
        };
        var first = byPick[0];
        lines.Add($"No. {first.Draft!.Pick}, {first.Name}: {Fate(first)}.");
        var best = cls.OrderByDescending(V).ThenBy(p => p.Draft!.Pick).First();
        var named = new HashSet<int> { first.Id };
        if (V(best) > 0 && named.Add(best.Id)) lines.Add($"The best of the class: {best.Name} (No. {best.Draft!.Pick}), {Brief(best)}.");
        var steal = cls.Where(p => p.Draft!.Pick >= 15 && !named.Contains(p.Id) && (C(p).AllStars > 0 || V(p) >= 8))
            .OrderByDescending(V).ThenBy(p => p.Draft!.Pick).FirstOrDefault();
        if (steal != null && named.Add(steal.Id)) lines.Add($"The steal: {steal.Name} at No. {steal.Draft!.Pick}, {Brief(steal)}.");
        if (seasons >= 3)
        {
            var miss = byPick.Where(p => p.Draft!.Pick <= 5 && C(p).AllStars == 0 && (C(p).Games < 40 * Math.Min(seasons, 5) || C(p).Ppg < 8))
                .OrderBy(p => p.Draft!.Pick).FirstOrDefault();
            if (miss != null && (miss.Id != first.Id || cls.Count == 1) && named.Add(miss.Id)) lines.Add($"The miss: No. {miss.Draft!.Pick} {miss.Name}, {Fate(miss)}.");
            else if (miss != null && miss.Id == first.Id) lines[1] = $"No. {first.Draft!.Pick}, {first.Name}, the miss of the class: {Fate(first)}.";
        }
        var redo = cls.Where(p => V(p) > 0).OrderByDescending(V).ThenBy(p => p.Draft!.Pick).Take(3).ToList();
        if (redo.Count == 3 && redo.Any(p => p.Draft!.Pick != redo.IndexOf(p) + 1))
            lines.Add("Re-drafted today: " + string.Join(" · ", redo.Select((p, i) => $"{i + 1}. {p.Name} (was No. {p.Draft!.Pick})")) + ".");
        return new DraftRetro(year, seasons, cls.Count, lines);
    }

    private static string JoinAnd(List<string> parts) => parts.Count <= 1 ? string.Join("", parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];

    // ------------------------------------------------------------------------------------------
    // The almanac's section

    /// <summary>The almanac's "History in the making": eras this season named, and the drafts five and ten summers back.</summary>
    public static List<string> AlmanacLines(GameSession s, int season, bool college, Dictionary<int, Player>? players = null)
    {
        var lines = new List<string>();
        foreach (var e in NamedBy(s, season, college, players))
            lines.Add($"History names {(e.Kind == "Dynasty" ? "a dynasty" : "an era")}: {e.Name}. {e.Lines[0]}");
        // The draft classes only in the newest edition: a past edition can't know how a class looked that summer.
        if (!college && s.League.History.Count > 0 && season == s.League.History.Max(h => h.Season))
            foreach (int back in new[] { 5, 10 })
            {
                players ??= PlayersOf(s);
                if (DraftClass(s, season + 1 - back, back, players) is { } d)
                    lines.Add($"{d.Title}: {d.Lines[0]} {d.Lines[1]}");
            }
        return lines;
    }
}
