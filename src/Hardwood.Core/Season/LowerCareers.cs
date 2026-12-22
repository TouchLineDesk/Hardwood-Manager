namespace Hardwood.Core.Season;

/// <summary>Run 493 (USA depth plan L9): a man's games in the US lower leagues (the G League to tier 5) before this season.</summary>
public sealed class LowerTotals
{
    public int Games { get; set; }
    public int Points { get; set; }
    public int Rebounds { get; set; }
    public int Assists { get; set; }
}

/// <summary>
/// Run 493 (USA depth plan L9, Danny's `danny-usa-depth-dec17`): careers in the US lower leagues and their milestones. The top
/// league's record book counts top-league careers only (<see cref="RecordBook.CheckMilestones"/>); a man who spends his career in
/// the G League and the tiers below it had none. This book adds each finished season of the pyramid's leagues to his lower-league
/// totals (every league below the top one counts together, so a club's promotion or a move between tiers doesn't start him
/// again), and keeps the round numbers he has passed. Saved inside the optional <c>honour_nights</c> meta: an older save starts
/// counting with the season it's in (the steps already behind a man are noted quietly the first day, never told late).
/// Nothing here draws a random number.
/// </summary>
public sealed class LowerCareerBook
{
    /// <summary>The last season (start year) added to <see cref="Past"/>; 0 for none.</summary>
    public int Through { get; set; }
    /// <summary>The steps already behind every man were noted quietly once (the first day the book was kept).</summary>
    public bool Seeded { get; set; }
    /// <summary>Each man's lower-league totals from finished seasons, by player id.</summary>
    public Dictionary<int, LowerTotals> Past { get; set; } = new();
    /// <summary>The round numbers passed, oldest first (quiet ones included, so none is told twice).</summary>
    public List<Milestone> Milestones { get; set; } = new();

    private HashSet<(int, string, int)>? _seen;

    public bool Has(int playerId, string stat, int at)
    {
        _seen ??= Milestones.Select(m => (m.PlayerId, m.Stat, m.Threshold)).ToHashSet();
        return _seen.Contains((playerId, stat, at));
    }

    /// <summary>After the book drops entries: the lookup is rebuilt on its next use.</summary>
    public void Reindex() => _seen = null;

    public void Add(Milestone m)
    {
        Milestones.Add(m);
        _seen?.Add((m.PlayerId, m.Stat, m.Threshold));
    }
}

/// <summary>Run 493: the round numbers of a lower-league career and how each is told.</summary>
public static class LowerCareers
{
    /// <summary>Lower-league seasons are about 50 games, and a long career below the top league is 8–12 of them.</summary>
    public static readonly (string Stat, int[] At)[] Steps =
    {
        ("points", new[] { 1_000, 2_500, 5_000, 7_500, 10_000 }),
        ("rebounds", new[] { 500, 1_000, 2_500, 4_000, 5_000 }),
        ("assists", new[] { 500, 1_000, 2_000, 3_000, 4_000 }),
        ("games", new[] { 100, 200, 300, 400, 500 }),
    };

    /// <summary>A step told to you on its own, watched before the game and called live when it's your player's. H680 (run 516):
    /// only the big marks (1,000 points, rebounds or assists and up; his 300th game and up). Tucson's inbox had 36 milestones
    /// in three tier-5 seasons, 11 of them 100th games; the smaller steps are kept in the book and told nowhere.</summary>
    public static bool Yours(string stat, int at) => stat == "games" ? at >= 300 : at >= 1_000;

    /// <summary>A step big enough for the world digest when it's another club's man: a long career's.</summary>
    public static bool Landmark(string stat, int at) => at >= stat switch { "points" => 5_000, "rebounds" => 2_500, "assists" => 2_000, _ => 400 };

    /// <summary>The next step above <paramref name="total"/> worth watching, or null past the last.</summary>
    public static int? Next(string stat, int total)
    {
        foreach (var (s, steps) in Steps)
            if (s == stat)
                foreach (int at in steps)
                    if (at > total && Yours(stat, at)) return at;
        return null;
    }

    /// <summary>"in the lower leagues" with the top league named: "below the NBA".</summary>
    public static string Where => $"below the {Hardwood.Core.Names.Brand.TopShort}";
}
