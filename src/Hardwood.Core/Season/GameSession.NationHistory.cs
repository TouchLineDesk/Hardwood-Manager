using System.Globalization;
using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>Run 435: one medal a nation won ("2027", "World Cup 2027", "gold").</summary>
public sealed record NationMedal(int Year, string Event, string Medal, bool Senior);

/// <summary>Run 435: one tournament a nation played, with its placing and record.</summary>
/// <param name="Level">"Senior", "U23" or "Youth".</param>
/// <param name="Coached">You were the nation's head coach when it ended.</param>
public sealed record NationTournament(int Year, string Event, string Level, string Placing, int Won, int Lost, string Medal, bool Coached);

/// <summary>Run 435: a qualifying cycle's record ("2027 World Cup", 9-3).</summary>
public sealed record NationCycle(string Target, int Won, int Lost);

/// <summary>Run 435: a player's senior tournaments for his nation.</summary>
/// <param name="Games">Caps: senior tournament games he played (qualifying windows keep results only).</param>
/// <param name="Exact">False when a game or point count comes partly from an older record that kept only the top scorers.</param>
/// <param name="Playing">Still playing anywhere in the world (a club, a college program or free agency).</param>
public sealed record NationLeader(int PlayerId, string Name, int Tournaments, int Games, int Pts, int Medals, int Golds, string Awards,
    int First, int Last, bool Exact, bool Playing)
{
    public double Ppg => Games == 0 ? 0 : Math.Round((double)Pts / Games, 1);
    public string Years => First == Last ? $"{First}" : $"{First}–{Last}";
}

/// <summary>Run 435: one of your spells in charge of the nation.</summary>
public sealed record NationSpell(DateOnly From, DateOnly? To, bool Sacked, int Won, int Lost, int Tournaments, string Best);

/// <summary>
/// Run 435 (`danny-queue-428-437-dec14`, the national history page): a nation's story in this career, from the saved records only:
/// medals by year, every tournament's placing and record, the qualifying cycles, its caps and all-time leaders (games, points),
/// your own record as its coach, and its legends (leaders who no longer play).
/// </summary>
public sealed record NationHistory(
    string Code, string Name, int Gold, int Silver, int Bronze, int YouthMedals,
    IReadOnlyList<NationMedal> Medals, IReadOnlyList<NationTournament> Tournaments, IReadOnlyList<NationCycle> Cycles,
    int Won, int Lost, IReadOnlyList<NationLeader> Caps, IReadOnlyList<NationLeader> Scorers, IReadOnlyList<NationLeader> Legends,
    IReadOnlyList<NationSpell> Spells, bool Partial)
{
    public bool Empty => Tournaments.Count == 0 && Cycles.Count == 0;
    public string Record => $"{Won}-{Lost}";
}

public sealed partial class GameSession
{
    /// <summary>Run 435: how many leaders the page lists.</summary>
    public const int HistoryLeaders = 10;

    /// <summary>Run 435: the senior tournaments a nation's caps count (the Olympic qualifiers count; U23 and youth events don't).</summary>
    private static IEnumerable<WorldCupRecord> SeniorRecords(InternationalHistory h) =>
        h.WorldCups.Concat(h.Olympics).Concat(h.Continentals).Concat(h.OlympicQualifiers);

    /// <summary>Run 435: every nation that has played a tournament or a qualifying game in this career, by name.</summary>
    public List<(string Code, string Name)> NationsWithHistory()
    {
        var h = World.International;
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var rec in SeniorRecords(h).Concat(h.U23Cups).Concat(h.YouthCups))
            foreach (var t in rec.Teams) names.TryAdd(t.Code, t.Name);
        foreach (var w in h.Windows)
            foreach (var g in w.Games)
                foreach (var c in new[] { g.Home, g.Away })
                    if (!names.ContainsKey(c)) names[c] = NationalTeams.ByCode(c)?.Name ?? c;
        return names.Select(kv => (kv.Key, kv.Value)).OrderBy(x => x.Value, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Run 435: a nation's history page. Reads only. <paramref name="playing"/> (the ids of everyone still playing) can be passed
    /// by a page that shows several nations; null builds it.
    /// </summary>
    public NationHistory NationHistoryOf(string code, IReadOnlySet<int>? playing = null)
    {
        var h = World.International;
        var inv = CultureInfo.InvariantCulture;
        string name = NationalTeams.ByCode(code)?.Name
                      ?? SeniorRecords(h).Concat(h.U23Cups).Concat(h.YouthCups).SelectMany(r => r.Teams).FirstOrDefault(t => t.Code == code)?.Name ?? code;

        // ---- your spells in charge of this nation (the current one last)
        var job = NationalJobState;
        var spells = job.Past.Where(p => p.Code == code).Select(p => (p.From, To: (DateOnly?)p.To, p.Sacked)).ToList();
        if (job.Code == code) spells.Add((job.Since ?? Today, null, false));
        bool CoachedOn(DateOnly d) => spells.Any(sp => d >= sp.From && d <= (sp.To ?? Today).AddDays(1));

        // ---- tournaments, oldest first
        var tours = new List<NationTournament>();
        var medals = new List<NationMedal>();
        int gold = 0, silver = 0, bronze = 0, youthMedals = 0, won = 0, lost = 0;
        IEnumerable<(WorldCupRecord R, string Level)> all = SeniorRecords(h).Select(r => (r, "Senior"))
            .Concat(h.U23Cups.Select(r => (r, "U23"))).Concat(h.YouthCups.Select(r => (r, "Youth")));
        foreach (var (rec, level) in all.OrderBy(x => x.R.Year).ThenBy(x => FinalDay(x.R)).ThenBy(x => x.R.Title, StringComparer.Ordinal))
        {
            if (rec.Teams.All(t => t.Code != code) || rec.Games.Count == 0) continue;
            var mine = rec.Games.Where(g => g.Home == code || g.Away == code).ToList();
            int w = mine.Count(g => g.Winner == code), l = mine.Count - w;
            // An Olympic qualifier awards a place, not a medal: its winner "qualified".
            bool qualifier = rec.Kind == "Olympic qualifying";
            string placing = qualifier ? (rec.Gold == code ? "qualified for the Olympics" : "didn't qualify") : Placing(rec, code);
            string medal = qualifier ? "" : code == rec.Gold ? "gold" : code == rec.Silver ? "silver" : code == rec.Bronze ? "bronze" : "";
            var end = FinalDay(rec);
            tours.Add(new NationTournament(rec.Year, rec.Short, level, placing, w, l, medal, level == "Senior" && CoachedOn(end)));
            if (level == "Senior") { won += w; lost += l; }
            if (medal == "") continue;
            medals.Add(new NationMedal(rec.Year, rec.Short, medal, level == "Senior"));
            if (level != "Senior") { youthMedals++; continue; }
            if (medal == "gold") gold++; else if (medal == "silver") silver++; else bronze++;
        }

        // ---- qualifying cycles (results only: the windows are quick results)
        var cycles = new List<NationCycle>();
        foreach (var grp in h.Windows.GroupBy(x => x.Target))
        {
            var mine = grp.SelectMany(x => x.Games).Where(g => g.Home == code || g.Away == code).ToList();
            if (mine.Count == 0) continue;
            int w = mine.Count(g => g.Winner == code);
            cycles.Add(new NationCycle(grp.Key, w, mine.Count - w));
            won += w; lost += mine.Count - w;
        }

        // ---- caps and points: every senior tournament's lines (an older record without them: its top scorers and its twelve)
        var acc = new Dictionary<int, CapTally>();
        // Review: one pass over the world for the names an older record's twelve needs (not one scan per player per tournament).
        Dictionary<int, string>? namesCache = null;
        Dictionary<int, string> Names() => namesCache ??= EveryPlayerName();
        bool partial = false;
        foreach (var rec in SeniorRecords(h).OrderBy(r => r.Year))
        {
            var team = rec.Teams.FirstOrDefault(t => t.Code == code);
            if (team == null || rec.Games.Count == 0) continue;
            int teamGames = rec.Games.Count(g => g.Home == code || g.Away == code);
            bool quick = rec.Lines == null && rec.TopScorers.Count == 0 && rec.AllStarFive.Count == 0; // a quick-result qualifier
            if (quick) continue; // no player played a recorded game: nothing to count
            string medal = rec.Kind == "Olympic qualifying" ? "" : code == rec.Gold ? "gold" : code == rec.Silver ? "silver" : code == rec.Bronze ? "bronze" : "";
            var lines = rec.Lines?.Where(p => p.Code == code).ToDictionary(p => p.PlayerId);
            var known = rec.TopScorers.Concat(rec.AllStarFive).Concat(rec.Mvp is { } m ? new[] { m } : Array.Empty<CupPlayer>())
                .Where(p => p.Code == code).GroupBy(p => p.PlayerId).ToDictionary(g => g.Key, g => g.First());
            var ids = lines != null ? lines.Keys.Union(team.Squad).Distinct() : team.Squad.AsEnumerable();
            foreach (int id in ids)
            {
                CupPlayer? line = lines != null ? lines.GetValueOrDefault(id) : known.GetValueOrDefault(id);
                bool exact = lines != null || line != null;
                if (lines != null && line == null) continue; // in the twelve but never played a game: no cap
                int g = line?.Games ?? teamGames, pts = line?.Pts ?? 0;
                if (!exact) partial = true;
                string nm = line?.Name ?? (acc.TryGetValue(id, out var known0) ? known0.Name : Names().GetValueOrDefault(id) ?? "");
                if (nm == "") continue;
                if (!acc.TryGetValue(id, out var c)) acc[id] = c = new CapTally { Name = nm, First = rec.Year, Last = rec.Year };
                c.T++; c.G += g; c.Pts += pts;
                if (medal != "") c.Med++;
                if (medal == "gold") c.Gold++;
                if (rec.Mvp?.PlayerId == id) c.Mvp++;
                if (rec.AllStarFive.Any(x => x.PlayerId == id)) c.Five++;
                c.First = Math.Min(c.First, rec.Year); c.Last = Math.Max(c.Last, rec.Year); c.Exact &= exact;
            }
        }
        playing ??= PlayingIds();
        var leaders = acc.Select(kv =>
        {
            var v = kv.Value;
            var aw = new List<string>();
            if (v.Mvp > 0) aw.Add(v.Mvp == 1 ? "MVP" : $"{v.Mvp}× MVP");
            if (v.Five > 0) aw.Add(v.Five == 1 ? "all-tournament five" : $"{v.Five}× all-tournament five");
            return new NationLeader(kv.Key, v.Name, v.T, v.G, v.Pts, v.Med, v.Gold, string.Join(", ", aw), v.First, v.Last, v.Exact, playing.Contains(kv.Key));
        }).ToList();
        var caps = leaders.OrderByDescending(x => x.Games).ThenByDescending(x => x.Pts).ThenBy(x => x.PlayerId).Take(HistoryLeaders).ToList();
        var scorers = leaders.Where(x => x.Pts > 0).OrderByDescending(x => x.Pts).ThenByDescending(x => x.Games).ThenBy(x => x.PlayerId).Take(HistoryLeaders).ToList();
        // Legends: no longer playing, with a medal, an award or at least two tournaments; the most decorated first.
        var legends = leaders.Where(x => !x.Playing && (x.Medals > 0 || x.Awards != "" || x.Tournaments >= 2))
            .OrderByDescending(x => x.Golds).ThenByDescending(x => x.Medals).ThenByDescending(x => x.Games).ThenByDescending(x => x.Pts).ThenBy(x => x.PlayerId)
            .Take(HistoryLeaders).ToList();

        // ---- your record as its coach
        // Review: an Olympic qualifier's winner "qualified"; it is never a spell's medal.
        var qualifiers = h.OlympicQualifiers.Select(r => r.Short).ToHashSet(StringComparer.Ordinal);
        var mySpells = new List<NationSpell>();
        foreach (var sp in spells)
        {
            var ev = FederationEvents(code, sp.From, sp.To ?? Today);
            var best = ev.Where(e => e.Tournament && !qualifiers.Contains(e.Name)).Select(e => (e, Rank: e.Result.StartsWith("gold", StringComparison.Ordinal) ? 0
                : e.Result.StartsWith("silver", StringComparison.Ordinal) ? 1 : e.Result.StartsWith("bronze", StringComparison.Ordinal) ? 2 : 3))
                .OrderBy(x => x.Rank).ThenBy(x => x.e.End).FirstOrDefault().e;
            mySpells.Add(new NationSpell(sp.From, sp.To, sp.Sacked, ev.Sum(e => e.Won), ev.Sum(e => e.Lost), ev.Count(e => e.Tournament),
                best == null ? "" : $"{best.Name}: {best.Result.Split(" · ")[0]}"));
        }

        return new NationHistory(code, name, gold, silver, bronze, youthMedals, medals, tours, cycles, won, lost, caps, scorers, legends, mySpells, partial);
    }

    private sealed class CapTally
    {
        public string Name = "";
        public int T, G, Pts, Med, Gold, Mvp, Five, First, Last;
        public bool Exact = true;
    }

    private Dictionary<int, string> EveryPlayerName()
    {
        var d = new Dictionary<int, string>();
        foreach (var p in League.Teams.SelectMany(t => t.Roster).Concat(League.FreeAgents).Concat(League.Retired).Concat(World.Players)
                     .Concat(World.College?.Players ?? Enumerable.Empty<Hardwood.Core.Model.Player>()).Concat(Offseason?.Prospects ?? Enumerable.Empty<Hardwood.Core.Model.Player>()))
            d.TryAdd(p.Id, p.Name);
        return d;
    }

    /// <summary>Run 435: everyone still playing: club rosters at home and abroad, college programs and free agents.</summary>
    public HashSet<int> PlayingIds()
    {
        var ids = new HashSet<int>();
        foreach (var t in League.Teams) foreach (var p in t.Roster) ids.Add(p.Id);
        foreach (var t in World.Clubs) foreach (var p in t.Roster) ids.Add(p.Id);
        if (World.College?.Programs is { } programs) foreach (var t in programs) foreach (var p in t.Roster) ids.Add(p.Id);
        foreach (var p in League.FreeAgents) ids.Add(p.Id);
        return ids;
    }
}
