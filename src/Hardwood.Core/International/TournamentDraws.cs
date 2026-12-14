using System.Text.Json.Serialization;

namespace Hardwood.Core.International;

/// <summary>One team drawn out of a pot into a group: the draw ceremony's step.</summary>
public sealed record DrawStep(int Pot, string Code, int Group);

/// <summary>
/// Run 434 (Danny's queue `danny-queue-428-437-dec14`: "the World Cup/Olympic/continental draw as an event on its day: pots by
/// ranking, teams drawn into groups one by one, 'group of death' news afterwards; same groups as today's draw"). A tournament's
/// pots (its field in ranking order, one row of pots per group place) and the groups they were drawn into. The World Cup and the
/// continental championships are drawn on <see cref="TournamentDraws.DayIn"/> from the same field and stream the tournament
/// plays from, and saved until it's played; any played tournament's draw is rebuilt from its record (<see cref="FromRecord"/>).
/// </summary>
public sealed class TournamentDraw
{
    /// <summary>The event's calendar name ("FIBA Basketball World Cup 2027", "EuroBasket 2029"): what the tournament looks it up by.</summary>
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public int Year { get; set; }
    public DateOnly Day { get; set; }
    public string Host { get; set; } = "";
    /// <summary>The pots, best first: the field in ranking order, one pot per group place.</summary>
    public List<List<string>> Pots { get; set; } = new();
    public List<List<string>> Groups { get; set; } = new();
    public Dictionary<string, string> Names { get; set; } = new();
    /// <summary>The world rank of each team on the draw's day.</summary>
    public Dictionary<string, int> Ranks { get; set; } = new();

    public string NameOf(string code) => Names.GetValueOrDefault(code, code);
    public int RankOf(string code) => Ranks.GetValueOrDefault(code);

    /// <summary>A short name: "World Cup 2027", "EuroBasket 2029", "Olympics 2028".</summary>
    [JsonIgnore] public string Short => Title.StartsWith("FIBA Basketball World Cup", StringComparison.Ordinal) ? $"World Cup {Year}"
        : Title.StartsWith("Olympic basketball", StringComparison.Ordinal) ? $"Olympics {Year}" : Title.Replace("FIBA ", "");

    /// <summary>The ceremony's order: pot 1 into Group A, B, C…, then pot 2, and so on.</summary>
    [JsonIgnore] public List<DrawStep> Steps
    {
        get
        {
            var steps = new List<DrawStep>();
            for (int p = 0; p < Pots.Count; p++)
                for (int g = 0; g < Groups.Count; g++)
                    foreach (var code in Groups[g].Where(c => Pots[p].Contains(c))) steps.Add(new DrawStep(p, code, g));
            // Review: a team in no pot (a replacement since the draw) is still revealed, last.
            for (int g = 0; g < Groups.Count; g++)
                foreach (var code in Groups[g].Where(c => !Pots.Any(pot => pot.Contains(c)))) steps.Add(new DrawStep(Math.Max(0, Pots.Count - 1), code, g));
            return steps;
        }
    }

    /// <summary>The group of death: the group whose teams' world ranks add up lowest (the strongest), ties to the first.</summary>
    [JsonIgnore] public int DeathGroup
    {
        get
        {
            int best = -1; double low = double.MaxValue;
            for (int g = 0; g < Groups.Count; g++)
            {
                if (Groups[g].Count == 0) continue;
                double mean = Groups[g].Average(c => (double)(RankOf(c) > 0 ? RankOf(c) : 200));
                if (mean < low - 1e-9) { low = mean; best = g; }
            }
            return best;
        }
    }

    /// <summary>"Group C: Serbia (2), Australia (9), Puerto Rico (15) and Japan (26)".</summary>
    public string GroupLine(int g) => $"{WorldCup.GroupName(g)}: " + TeamsLine(g);

    /// <summary>A group's teams with their world ranks, without the group's name (H588).</summary>
    public string TeamsLine(int g) => Joined(Groups[g].Select(c => RankOf(c) > 0 ? $"{NameOf(c)} ({RankOf(c)})" : NameOf(c)).ToList());

    /// <summary>A draw made from a field (best first) and the groups it was drawn into.</summary>
    public static TournamentDraw Make(string key, string title, int year, DateOnly day, string host, IReadOnlyList<NationalTeam> field, List<List<string>> groups)
    {
        var d = new TournamentDraw { Key = key, Title = title, Year = year, Day = day, Host = host, Groups = groups.Select(g => g.ToList()).ToList() };
        int per = Math.Max(1, groups.Count);
        for (int i = 0; i < field.Count; i += per) d.Pots.Add(field.Skip(i).Take(per).Select(t => t.Nation.Code).ToList());
        foreach (var t in field) { d.Names[t.Nation.Code] = t.Name; d.Ranks[t.Nation.Code] = t.Rank; }
        return d;
    }

    /// <summary>A played tournament's draw, from its record (its teams are kept best first, its groups in draw order).</summary>
    public static TournamentDraw? FromRecord(WorldCupRecord rec, string key)
    {
        if (rec.Groups.Count == 0 || rec.Teams.Count == 0) return null;
        var d = new TournamentDraw { Key = key, Title = rec.Title, Year = rec.Year, Host = rec.Host, Groups = rec.Groups.Select(g => g.ToList()).ToList() };
        var order = rec.Teams.Where(t => rec.Groups.Any(g => g.Contains(t.Code))).OrderBy(t => t.Rank <= 0 ? int.MaxValue : t.Rank).ToList();
        int per = rec.Groups.Count;
        for (int i = 0; i < order.Count; i += per) d.Pots.Add(order.Skip(i).Take(per).Select(t => t.Code).ToList());
        foreach (var t in rec.Teams) { d.Names[t.Code] = t.Name; d.Ranks[t.Code] = t.Rank; }
        if (rec.Games.Count > 0 && DateOnly.TryParseExact($"{rec.Games[0].Day} {rec.Year}", "MMM d yyyy", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var first))
            d.Day = rec.Kind == "Olympics" && Olympics.QualifyingIn(rec.Year) is { } q && q.End < first ? q.End.AddDays(1) // drawn once the qualifiers are known
                : rec.Kind is "" or "Continental" && TournamentDraws.DayIn(rec.Year) is { } dd && dd < first ? dd : first.AddDays(-1);
        return d;
    }

    /// <summary>
    /// The groups a tournament plays: the drawn ones, with any team no longer in the field (a nation that can't raise twelve by the
    /// first day) replaced in its slot by the field's next team, best first, as FIBA replaces a withdrawn team. Null when nothing
    /// was drawn for this field (no team in common).
    /// </summary>
    public static List<List<string>>? Keep(IReadOnlyList<List<string>> drawn, IReadOnlyList<string> field)
    {
        var inField = field.ToHashSet();
        var drawnAll = drawn.SelectMany(g => g).ToHashSet();
        if (!drawnAll.Overlaps(inField)) return null;
        var spare = new Queue<string>(field.Where(c => !drawnAll.Contains(c)));
        var groups = drawn.Select(g => g.Select(c => inField.Contains(c) ? c : spare.Count > 0 ? spare.Dequeue() : null)
            .Where(c => c != null).Select(c => c!).ToList()).ToList();
        while (spare.Count > 0) groups.OrderBy(g => g.Count).First().Add(spare.Dequeue()); // a field that grew: the smallest group
        return groups;
    }

    private static string Joined(IReadOnlyList<string> items) => items.Count <= 1 ? string.Join("", items)
        : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];
}

/// <summary>Run 434: when the draws are made.</summary>
public static class TournamentDraws
{
    /// <summary>The draw day of a World Cup or continental year: the Saturday nearest Apr 25, after the last qualifying window
    /// (late February), when every league's regular season is ending (FIBA drew the 2023 World Cup on Apr 29). Null in other years.</summary>
    public static DateOnly? DayIn(int year)
    {
        if (!FibaCalendar.IsWorldCupYear(year) && !FibaCalendar.IsContinentalYear(year)) return null;
        var near = new DateOnly(year, 4, 25);
        int diff = ((int)DayOfWeek.Saturday - (int)near.DayOfWeek + 7) % 7;
        return diff <= 3 ? near.AddDays(diff) : near.AddDays(diff - 7);
    }
}
