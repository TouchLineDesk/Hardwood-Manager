namespace Hardwood.Core.College;

/// <summary>
/// One Cinderella run, kept with the season it happened in (<see cref="CollegeChampion.Cinderellas"/>): a double-digit seed in the
/// Sweet 16 or later, or a 7-seed or worse in the Final Four (<see cref="CollegeWorld.IsCinderella"/>). Names are kept as they were
/// that March, so a renamed or departed opponent still reads as it did.
/// </summary>
/// <param name="Reached">The furthest round played: 3 Sweet 16, 4 Elite Eight, 5 Final Four, 6 the final, 7 champions
/// (<see cref="CollegeWorld.MadnessReached"/>).</param>
/// <param name="Beaten">The teams it beat in the field of 64, with their seeds ("5 Kansas"), round by round.</param>
public sealed record CinderellaRun(int Id, string Name, int Seed, int Reached, List<string> Beaten)
{
    /// <summary>The program's full name that March ("Vermont Catamounts"); older records fall back to <see cref="Name"/>.</summary>
    public string? Full { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public string FullName => Full ?? Name;
}

/// <summary>
/// Run 457 (Danny's `danny-choices-dec16`: CINDERELLAS REMEMBERED): a low seed's deep March run becomes program legend. It is
/// kept with the season's champion record (no new save field: older seasons have none), listed on the program's Team › Legacy,
/// named in the champion's story the night it's made, and recalled when the program is back in March: in the field's story on
/// Selection Sunday and before the tip of its March games. Words only: nothing here draws a random number or changes a result,
/// and no new inbox message is added (the news budget).
/// </summary>
public static class MarchLegends
{
    /// <summary>The most returning legends the field's story names.</summary>
    public const int FieldLines = 3;

    /// <summary>"the Sweet 16", "the Elite Eight", "the Final Four", "the national final", "the title".</summary>
    public static string Stage(int reached) => reached switch
    {
        >= 7 => "the title", 6 => "the national final", 5 => "the Final Four", 4 => "the Elite Eight", _ => "the Sweet 16",
    };

    /// <summary>Short, for a table: "Sweet 16", "Elite Eight", "Final Four", "Final", "Champions".</summary>
    public static string StageShort(int reached) => reached switch
    {
        >= 7 => "Champions", 6 => "Final", 5 => "Final Four", 4 => "Elite Eight", _ => "Sweet 16",
    };

    /// <summary>This season's Cinderella runs, deepest first, once the title is decided.</summary>
    public static List<CinderellaRun> Of(CollegeWorld c)
    {
        var s = c.Season;
        var runs = new List<CinderellaRun>();
        foreach (var (id, seed) in s.Seeds)
        {
            if (!s.Bracket.Contains(id)) continue;          // a First Four loser never reached the 64
            int reached = c.MadnessReached(id);
            if (reached < 3 || !CollegeWorld.IsCinderella(seed, reached) || c.Program(id) is not { } t) continue;
            var beaten = s.Games.Where(g => g.Event == CollegeWorld.Madness && g.Round >= 1 && g.WinnerId == id).OrderBy(g => g.Round)
                .Select(g => g.HomeId == id ? g.AwayId : g.HomeId)
                .Select(o => $"{s.Seeds.GetValueOrDefault(o)} {c.Program(o)?.City ?? "?"}").ToList();
            runs.Add(new CinderellaRun(id, t.City, seed, reached, beaten) { Full = t.FullName });
        }
        return runs.OrderByDescending(r => r.Reached).ThenByDescending(r => r.Seed).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>A program's legend runs from the seasons kept (before <paramref name="beforeYear"/>, the season's begin year, when
    /// given), deepest first, then the most recent.</summary>
    public static List<(int Year, CinderellaRun Run)> For(IEnumerable<CollegeChampion> history, int id, int? beforeYear = null) =>
        history.Where(h => h.Cinderellas != null && (beforeYear == null || h.Year < beforeYear))
            .SelectMany(h => h.Cinderellas!.Where(r => r.Id == id).Select(r => (h.Year, Run: r)))
            .OrderByDescending(x => x.Run.Reached).ThenByDescending(x => x.Run.Seed).ThenByDescending(x => x.Year).ToList();

    /// <summary>The program's best legend before this season, or null.</summary>
    public static (int Year, CinderellaRun Run)? Best(CollegeWorld c, int id) =>
        For(c.History, id, c.Season.Year) is { Count: > 0 } l ? l[0] : null;

    /// <summary>The March a season's tournament is played in (the 2027-28 season's is 2028).</summary>
    public static int MarchOf(int seasonYear) => seasonYear + 1;

    /// <summary>"as a 12-seed to the Elite Eight, past 5 Kansas and 4 Gonzaga" / "as an 11-seed, all the way to the title".</summary>
    public static string RunWords(CinderellaRun r, bool withRoad = true)
    {
        string road = !withRoad || r.Beaten.Count == 0 ? "" : r.Beaten.Count <= 2 ? $", past {string.Join(" and ", r.Beaten)}"
            : $", past {string.Join(", ", r.Beaten.Take(r.Beaten.Count - 1))} and {r.Beaten[^1]}";
        return r.Reached >= 7 ? $"as {CollegeWorld.Article(r.Seed)}-seed, all the way to the title{road}" : $"as {CollegeWorld.Article(r.Seed)}-seed to {Stage(r.Reached)}{road}";
    }

    /// <summary>The champion's story's line on the night: "Legends made this March: 12 Vermont (the Elite Eight), …". Null when
    /// there is none besides the champion itself (whose title already says "Cinderella's crown").</summary>
    public static string? MadeLine(List<CinderellaRun> runs, int championId)
    {
        var others = runs.Where(r => r.Id != championId).ToList();
        if (others.Count == 0) return null;
        return "Legends made this March: " + string.Join(", ", others.Select(r => $"{r.Seed} {r.FullName} ({Stage(r.Reached)})")) + ".";
    }

    /// <summary>The field's story on Selection Sunday: the programs back in March with a legend run behind them, deepest first.</summary>
    public static string? FieldLine(CollegeWorld c)
    {
        var back = c.Season.Bracket.Concat(c.Season.Games.Where(g => g.Event == CollegeWorld.Madness && g.Round == 0).SelectMany(g => new[] { g.HomeId, g.AwayId }))
            .Distinct().Where(id => id > 0).Select(id => (Id: id, Best: Best(c, id))).Where(x => x.Best != null)
            .OrderByDescending(x => x.Best!.Value.Run.Reached).ThenByDescending(x => x.Best!.Value.Run.Seed).ThenBy(x => x.Id).Take(FieldLines).ToList();
        if (back.Count == 0) return null;
        return "Back in March: " + string.Join("; ", back.Select(x =>
            $"{c.WithSeed(x.Id)}, remembered for {MarchOf(x.Best!.Value.Year)}, {RunWords(x.Best.Value.Run, withRoad: false)}")) + ".";
    }

    /// <summary>Before the tip of a March game: "Vermont are back in March, remembered for 2028, as a 12-seed to the Elite Eight,
    /// past 5 Kansas and 4 Gonzaga." Null for a program with no legend before this season.</summary>
    public static string? TipLine(CollegeWorld c, int id, string name)
    {
        if (Best(c, id) is not { } b) return null;
        return $"{name} are back in March, remembered for {MarchOf(b.Year)}, {RunWords(b.Run)}.";
    }
}
