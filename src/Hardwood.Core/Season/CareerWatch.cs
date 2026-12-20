namespace Hardwood.Core.Season;

/// <summary>
/// Milestones celebrated on the night (Danny's `danny-choices-dec16`, run 454). The career milestones themselves are the
/// record book's (<see cref="RecordBook.MilestoneSteps"/>, roadmap 4, unchanged); this is the night around them: a player
/// within reach of a big one before a game (the live tip and Home's milestone watch), the call when he passes it in a
/// watched game, and the night told in the inbox. Pure: it reads totals and never draws.
/// </summary>
/// <param name="Lower">Run 493 (L9): a step of his career in the US lower leagues (<see cref="LowerCareers"/>), not the top league's.</param>
public sealed record CareerMark(int PlayerId, string Name, string Stat, int Threshold, int Before, bool Lower = false)
{
    /// <summary>"in his career", or "below the NBA" for a lower-league career.</summary>
    public string Where => Lower ? LowerCareers.Where : "in his career";

    /// <summary>How many more he needs tonight (games: 1 = tonight is the game).</summary>
    public int Need => Threshold - Before;
}

public static class CareerWatch
{
    /// <summary>The steps big enough to celebrate on the night: the ones the inbox already tells on their own for your club
    /// (points 10,000+, games 750+, rebounds 5,000+, assists 4,000+).</summary>
    public static bool Big(string stat, int at) => at >= stat switch { "points" => 10_000, "games" => 750, "rebounds" => 5_000, _ => 4_000 };

    /// <summary>The next big step above <paramref name="total"/> for <paramref name="stat"/>, or null past the last.</summary>
    public static int? Next(string stat, int total)
    {
        foreach (var (s, steps) in RecordBook.MilestoneSteps)
            if (s == stat)
                foreach (int at in steps)
                    if (at > total && Big(stat, at)) return at;
        return null;
    }

    /// <summary>Within reach tonight: a big step he could pass in one game (about one and a half of his nights, never
    /// less than a few). Games: tonight is the one.</summary>
    public static bool InReach(string stat, int need, double perGame) => stat switch
    {
        "games" => need == 1,
        "points" => need <= Math.Max(10, Math.Round(perGame * 1.5)),
        "rebounds" => need <= Math.Max(5, Math.Round(perGame * 1.5)),
        _ => need <= Math.Max(4, Math.Round(perGame * 1.5)),
    };

    public static string Unit(string stat, int n) => stat switch
    {
        "points" => n == 1 ? "point" : "points",
        "rebounds" => n == 1 ? "rebound" : "rebounds",
        "assists" => n == 1 ? "assist" : "assists",
        _ => n == 1 ? "game" : "games",
    };

    /// <summary>The tip's line: "Milestone watch: LeBron James needs 12 points for 40,000 in his career."</summary>
    public static string TipLine(CareerMark m) => m.Stat == "games"
        ? $"Milestone watch: tonight is {m.Name}'s {Ordinal(m.Threshold)} career game{(m.Lower ? " " + m.Where : "")}."
        : $"Milestone watch: {m.Name} needs {m.Need} {Unit(m.Stat, m.Need)} for {m.Threshold:N0} {m.Where}.";

    /// <summary>The live call when he passes it: "That's 40,000 career points for LeBron James! The crowd is on its feet."</summary>
    public static string Call(CareerMark m, bool home) =>
        (m.Lower ? $"That's {m.Threshold:N0} {m.Stat} {m.Where} for {m.Name}! " : $"That's {m.Threshold:N0} career {m.Stat} for {m.Name}! ") + (home ? "The building is on its feet." : "Even the home crowd stands to applaud.");

    /// <summary>Home's milestone watch: "LeBron James: 12 points from 40,000 · next: v BOS, Dec 3".</summary>
    public static string WatchLine(CareerMark m) => m.Stat == "games"
        ? $"{m.Name}: his {Ordinal(m.Threshold)} career game{(m.Lower ? " " + m.Where : "")} is next"
        : m.Lower ? $"{m.Name}: {m.Need} {Unit(m.Stat, m.Need)} from {m.Threshold:N0} {m.Stat} {m.Where}"
        : $"{m.Name}: {m.Need} {Unit(m.Stat, m.Need)} from {m.Threshold:N0} career {m.Stat}";

    public static string Ordinal(int n)
    {
        string s = n.ToString("N0");
        int t = n % 100;
        return s + (t is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    }
}
