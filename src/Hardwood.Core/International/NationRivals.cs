namespace Hardwood.Core.International;

/// <summary>N2 (run 585): one senior game two nations played: when, where ("the semi-final of the 2027 World Cup") and the score.</summary>
/// <param name="Year">The year it was played in.</param>
/// <param name="Knockout">A game that sent somebody home, or one for a medal.</param>
/// <param name="Real">Played before this career began (real history), not in it.</param>
public sealed record NationMeeting(DateOnly Day, string Place, string Home, string Away, int HomePts, int AwayPts, bool Knockout, bool Real = false)
{
    public int Year => Day.Year;
    public string Winner => HomePts > AwayPts ? Home : Away;
    public string Loser => HomePts > AwayPts ? Away : Home;
    public int Won => Math.Max(HomePts, AwayPts);
    public int Lost => Math.Min(HomePts, AwayPts);
}

/// <summary>
/// N2 (run 585, <c>claude/usa-depth-plan.md</c>): the USA's named rivals (Serbia, France, Canada, Spain, Australia), and the last time
/// each of them really met the USA at a World Cup or an Olympics before the game's first season (2026-27). Those five scores are real
/// history; everything after them is the career's own. A pure table: nothing is drawn and nothing is saved.
/// </summary>
public static class NationRivals
{
    public const string Usa = "USA";

    /// <summary>The last real World Cup or Olympic meeting with the USA, and the voice's line for the rivalry.</summary>
    private static readonly Dictionary<string, (NationMeeting Last, string Line)> OfUsa = new(StringComparer.Ordinal)
    {
        ["SRB"] = (new(new(2024, 8, 8), "the semi-final of the 2024 Olympics", Usa, "SRB", 95, 91, true, true),
            "USA against Serbia, and there's no easy night in it for either of them."),
        ["FRA"] = (new(new(2024, 8, 10), "the final of the 2024 Olympics", "FRA", Usa, 87, 98, true, true),
            "USA against France: the two who played for gold in Paris in 2024, and nobody in either camp has forgotten it."),
        ["CAN"] = (new(new(2023, 9, 10), "the bronze medal game of the 2023 World Cup", Usa, "CAN", 118, 127, false, true),   // not one to pay back: they have met in the AmeriCup since
            "USA against Canada: the neighbours, and neither likes losing to the other."),
        ["ESP"] = (new(new(2021, 8, 3), "the quarter-final of the Tokyo Olympics in 2021", "ESP", Usa, 81, 95, true, true),
            "USA against Spain: they played for Olympic gold in 2008 and again in 2012, and it still feels like a final."),
        ["AUS"] = (new(new(2021, 8, 5), "the semi-final of the Tokyo Olympics in 2021", Usa, "AUS", 97, 78, true, true),
            "USA against Australia: the Boomers have never needed asking twice for this one."),
    };

    /// <summary>The five, in the plan's order.</summary>
    public static readonly IReadOnlyList<string> Named = new[] { "SRB", "FRA", "CAN", "ESP", "AUS" };

    private static string? Other(string a, string b) => a == Usa && OfUsa.ContainsKey(b) ? b : b == Usa && OfUsa.ContainsKey(a) ? a : null;

    /// <summary>The two are named rivals.</summary>
    public static bool Are(string a, string b) => Other(a, b) != null;

    /// <summary>The voice's line for the rivalry, or null.</summary>
    public static string? Line(string a, string b) => Other(a, b) is { } o ? OfUsa[o].Line : null;

    /// <summary>Their last real World Cup or Olympic meeting before the career, or null.</summary>
    public static NationMeeting? LastReal(string a, string b) => Other(a, b) is { } o ? OfUsa[o].Last : null;
}
