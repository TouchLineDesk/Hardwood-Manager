namespace Hardwood.Core.Season;

/// <summary>Run 493 (USA depth plan L9): a man's games in the US lower leagues (the G League to tier 5) before this season.</summary>
public sealed class LowerTotals
{
    public int Games { get; set; }
    public int Points { get; set; }
    public int Rebounds { get; set; }
    public int Assists { get; set; }

    public int Of(string stat) => stat switch { "points" => Points, "rebounds" => Rebounds, "assists" => Assists, _ => Games };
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

    /// <summary>H957 (run 576): the made-up years below the top league of a man who was already a pro when the career began
    /// (<see cref="LowerCareers.YearsBefore"/>). Written once, the day the book opens; null in a book opened before v0.579.0, where every
    /// veteran began at nothing.</summary>
    public Dictionary<int, LowerTotals>? Before { get; set; }

    private HashSet<(int, string, int)>? _seen;

    public bool Has(int playerId, string stat, int at)
    {
        if (Before?.GetValueOrDefault(playerId) is { } b && b.Of(stat) >= at) return true;   // passed before the career began: never news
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

    /// <summary>H957 (run 576): a step of your player's that gets a letter. Since veterans have a past, a club's men pass 13 of the
    /// <see cref="Yours"/> marks in a season and a half (it was 3); the letters stay for the ones a career is remembered by. The others are
    /// still watched before the game, called live and kept in the book.</summary>
    public static bool Letter(string stat, int at) => stat switch { "points" => at is 1_000 or 5_000 or 10_000, "rebounds" => at >= 2_500, "assists" => at >= 2_000, _ => at is 300 or 500 };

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

    /// <summary>H957: the age a lower-league career starts at (out of college), and the most years of it the past counts.</summary>
    public const int StartAge = 22, MostYears = 14;
    /// <summary>H957: a season's games below the top league, and a team's points in one.</summary>
    private const double SeasonGames = 50, TeamPoints = 106;

    /// <summary>
    /// H957 (run 576): what a club's men had done below the top league before the career began, so a man of 38 doesn't get a letter for his
    /// 1,000th point. Each year from <see cref="StartAge"/> to his age now: most of a season's games, at a line between a regular's and the
    /// one his place in this club gives him (the shares the quick results use). The luck is a stable hash of his id: no draw, and the
    /// same past in every career with that man. Men of <see cref="StartAge"/> or younger have none.
    /// </summary>
    public static IEnumerable<(int Id, LowerTotals Past)> YearsBefore(IReadOnlyCollection<Model.Player> squad, DateOnly on)
    {
        var order = squad.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        double[] minutes = { 33, 31, 29, 27, 25, 20, 15, 11, 8 };
        double Min(int i) => i < minutes.Length ? minutes[i] : 6;
        double points = order.Select((p, i) => Min(i) * Math.Pow(p.CurrentAbility, 2)).Sum();
        double boards = order.Select((p, i) => Min(i) * World.QuickSim.ReboundWeight(p)).Sum(), passes = order.Select((p, i) => Min(i) * World.QuickSim.AssistWeight(p)).Sum();
        for (int i = 0; i < order.Count; i++)
        {
            var p = order[i];
            int years = Math.Min(MostYears, p.Age(on) - StartAge);
            if (years <= 0) continue;
            double luck = Luck(p.Id, 1), min = Math.Max(18, (Min(i) + 24) / 2);   // a bench man of 33 had better years; a starter of 24 worse ones
            int games = (int)Math.Round(years * SeasonGames * (0.72 + 0.24 * luck));
            double per = 0.85 + 0.3 * Luck(p.Id, 2);
            yield return (p.Id, new LowerTotals
            {
                Games = games,
                Points = (int)Math.Round(games * per * TeamPoints * min * Math.Pow(p.CurrentAbility, 2) / Math.Max(1, points)),
                Rebounds = (int)Math.Round(games * World.QuickSim.TeamRebounds48 * min * World.QuickSim.ReboundWeight(p) / Math.Max(1, boards)),
                Assists = (int)Math.Round(games * World.QuickSim.TeamAssists48 * min * World.QuickSim.AssistWeight(p) / Math.Max(1, passes)),
            });
        }
    }

    /// <summary>A number in [0, 1) from a man's id, the same everywhere (FNV-1a).</summary>
    private static double Luck(int id, int salt)
    {
        uint h = 2166136261;
        foreach (byte b in new[] { (byte)id, (byte)(id >> 8), (byte)(id >> 16), (byte)(id >> 24), (byte)salt }) h = (h ^ b) * 16777619;
        h ^= h >> 15; h *= 2246822519; h ^= h >> 13;
        return h / 4294967296.0;
    }

    /// <summary>"in the lower leagues" with the top league named: "below the NBA".</summary>
    public static string Where => $"below the {Hardwood.Core.Names.Brand.TopShort}";
}
