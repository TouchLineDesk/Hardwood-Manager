using Hardwood.Core.Season;

namespace Hardwood.Core.International;

/// <summary>
/// Run 538 (broadcast package item 6; Danny's canvas board "Olympic groups and medal podium"): a played tournament's group tables
/// with who went through and why, then its medals. Read from the kept <see cref="WorldCupRecord"/> alone: no draw, nothing saved.
/// </summary>
/// <param name="Mine">The nation you coached there, else null.</param>
/// <param name="Tables">The first groups, then (a World Cup) the second-round groups.</param>
public sealed record MedalShow(WorldCupRecord Rec, string? Mine, IReadOnlyList<MedalShow.Table> Tables)
{
    /// <param name="Tab">"A", or "A+B" for a second-round group.</param>
    /// <param name="Line">How many places go straight through in every group: the gold line is drawn under them (0: none).</param>
    /// <param name="Note">The rule in words.</param>
    /// <param name="Games">The games the table counts, in the order played.</param>
    public sealed record Table(string Tab, string Title, IReadOnlyList<Row> Rows, int Line, string Note, IReadOnlyList<CupGame> Games);

    /// <param name="Points">Points as FIBA counts them: two for a win, one for a loss.</param>
    public sealed record Row(int Place, string Code, string Name, int Won, int Lost, int Diff, int Points, bool Through, string Tag);

    private static string Next(string round) => round switch
    {
        WorldCup.SecondRound => "second round", Tournament.RoundOf16 => "round of 16", WorldCup.QuarterRound => "quarter-finals", _ => "semi-finals",
    };

    private static string Word(int n) => n switch { 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture) };
    private static string Place(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", _ => AwardsEngine.Ordinal(n) };

    public static MedalShow Build(GameSession s, WorldCupRecord rec)
    {
        var tables = new List<Table>();
        if (rec.Groups.Count > 0)
        {
            bool second = rec.Games.Any(g => g.Round == WorldCup.SecondRound);
            string first = second ? WorldCup.SecondRound
                : new[] { Tournament.RoundOf16, WorldCup.QuarterRound, WorldCup.SemiRound }.FirstOrDefault(r => rec.Games.Any(g => g.Round == r)) ?? WorldCup.FinalRound;
            tables.AddRange(Stage(rec, Enumerable.Range(0, rec.Groups.Count).Select(i => (Tab: WorldCup.GroupName(i)["Group ".Length..],
                Title: WorldCup.GroupName(i), Codes: rec.Groups[i], Counts: (Func<CupGame, bool>)(g => g.Round == WorldCup.GroupName(i)))).ToList(), first));
            if (second)
            {
                // As the tournament played it: the top two of each pair of groups, with the game the two from one group had already played.
                var pairs = new List<(string, string, List<string>, Func<CupGame, bool>)>();
                for (int i = 0; i + 1 < rec.Groups.Count; i += 2)
                    pairs.Add(($"{tables[i].Tab}+{tables[i + 1].Tab}", $"Second round, groups {tables[i].Tab} and {tables[i + 1].Tab}",
                        tables[i].Rows.Take(2).Concat(tables[i + 1].Rows.Take(2)).Select(r => r.Code).ToList(),
                        g => g.Round == WorldCup.SecondRound || g.Round.StartsWith("Group ", StringComparison.Ordinal)));
                tables.AddRange(Stage(rec, pairs, WorldCup.QuarterRound, carried: true));
            }
        }
        return new(rec, Coached(s, rec), tables);
    }

    private static bool Young(WorldCupRecord rec) => rec.Kind is U23Cup.Kind or YouthCups.U19Kind or YouthCups.U18Kind;

    /// <summary>The nation you coached at a tournament, or null. A youth twelve belongs to whoever holds the job at the summer's jump
    /// (<see cref="GameSession.CoachOfYouthEvent"/>), a senior one to the coach on the day of the final.</summary>
    private static string? Coached(GameSession s, WorldCupRecord rec) =>
        (Young(rec) ? s.CoachOfYouthEvent(rec) : s.NationCoachedOn(GameSession.FinalDay(rec))) is { } code && rec.Teams.Any(t => t.Code == code) ? code : null;

    /// <summary>One stage's tables. Who went through is read from the next round's games, so the board can't disagree with the bracket.</summary>
    private static List<Table> Stage(WorldCupRecord rec, List<(string Tab, string Title, List<string> Codes, Func<CupGame, bool> Counts)> groups, string next, bool carried = false)
    {
        var on = rec.Games.Where(g => g.Round == next).SelectMany(g => new[] { g.Home, g.Away }).ToHashSet();
        var lists = groups.Select(g =>
        {
            var games = rec.Games.Where(x => g.Counts(x) && g.Codes.Contains(x.Home) && g.Codes.Contains(x.Away)).ToList();
            var rows = WorldCup.Table(rec, g.Codes, g.Counts).Select((c, i) =>
            {
                int w = games.Count(x => x.Winner == c), l = games.Count(x => x.Loser == c);
                int diff = games.Sum(x => x.Home == c ? x.HomePts - x.AwayPts : x.Away == c ? x.AwayPts - x.HomePts : 0);
                return new Row(i + 1, c, rec.NameOf(c), w, l, diff, w * 2 + l, on.Contains(c), "");
            }).ToList();
            return (Rows: rows, Games: games);
        }).ToList();
        var all = lists.SelectMany(x => x.Rows).ToList();
        int deepest = all.Count == 0 ? 0 : all.Max(r => r.Place), line = 0;
        while (line < deepest && all.Where(r => r.Place == line + 1).All(r => r.Through)) line++;
        // The place after the line: some of its teams go through, the best first.
        var best = all.Where(r => r.Place == line + 1 && r.Through).ToList();
        static double Pct(Row r) => r.Won + r.Lost == 0 ? 0 : r.Won / (double)(r.Won + r.Lost);
        var last = best.OrderBy(Pct).ThenBy(r => r.Diff).FirstOrDefault();
        string to = Next(next);
        string Tag(Row r) => r.Through ? r.Place <= line ? to.ToUpperInvariant() : $"BEST {Place(r.Place).ToUpperInvariant()}: IN"
            : last == null || r.Place != line + 1 || Pct(r) < Pct(last) ? "ELIMINATED"
            : r.Diff < last.Diff ? "OUT ON POINT DIFF"
            : Young(rec) ? "OUT ON TIE-BREAK" : "OUT ON RANKING";   // the youth fields carry no ranking points
        string straight = line == 0 ? "" : line == deepest ? $"Everyone goes on to the {to}" : line == 1 ? $"The winners go to the {to}" : $"The top {Word(line)} go to the {to}";
        string rest = best.Count == 0 ? "" : $"the {(best.Count == 1 ? "best" : Word(best.Count) + " best")} {Place(line + 1)}-placed team{(best.Count == 1 ? "" : "s")} across the groups";
        string note = straight == "" ? rest == "" ? "" : $"{char.ToUpperInvariant(rest[0])}{rest[1..]} go{(best.Count == 1 ? "es" : "")} to the {to}."
            : straight + (rest == "" ? "." : $"; {rest} join{(best.Count == 1 ? "s" : "")} them.");
        if (carried) note += " The game two teams from one group had already played counts here too.";
        // A table where the smaller point difference is on top looks wrong without the rule that put it there.
        static string Level(List<Row> rows) => rows.Zip(rows.Skip(1)).Any(p => p.First.Won == p.Second.Won && p.First.Diff < p.Second.Diff)
            ? " Teams level on wins are split by the games between them first." : "";
        return groups.Select((g, i) => new Table(g.Tab, g.Title, lists[i].Rows.Select(r => r with { Tag = Tag(r) }).ToList(), line == deepest ? 0 : line,
            note + Level(lists[i].Rows), lists[i].Games)).ToList();
    }

    /// <summary>The tournament a summer message is about ("Olympics 2028: USA win gold"), while its record is kept; else null. The
    /// message about four continental (or U18) championships opens the one your nation played in, else the last to end.</summary>
    public static WorldCupRecord? Story(GameSession s, InboxMessage m)
    {
        if (m.Category != "World") return null;
        // The title first: an inbox row asks this of every world message, and the records take sorting.
        if (m.Title.EndsWith(" win gold", StringComparison.Ordinal))
            return s.CeremonyRecords().FirstOrDefault(r => m.Title == $"{r.Short}: {r.NameOf(r.Gold)} win gold");
        const string seniors = "Continental championships ", juniors = "U18 championships ";
        string? kind = m.Title.StartsWith(seniors, StringComparison.Ordinal) ? "Continental" : m.Title.StartsWith(juniors, StringComparison.Ordinal) ? YouthCups.U18Kind : null;
        if (kind == null) return null;
        string lead = kind == "Continental" ? seniors : juniors;
        var many = s.CeremonyRecords().Where(r => r.Kind == kind && m.Title.StartsWith($"{lead}{r.Year}: ", StringComparison.Ordinal)).ToList();
        return many.FirstOrDefault(r => Coached(s, r) != null) ?? many.FirstOrDefault();
    }
}
