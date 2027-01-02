using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// Run 613 (Danny, Jan 2: "visual graphics that show how these weights and balance are impacted"): what one game does to a player's injury
/// chance, part by part, each as a multiple of a normal man's (1 is normal). <see cref="InjuryEngine.Roll"/> multiplies these parts and the
/// pages draw them, so no page has a formula of its own. Read only: nothing is drawn from a stream here.
/// </summary>
/// <param name="Minutes">His minutes in the game, against 30.</param>
/// <param name="Proneness">The hidden Injury Proneness trait: 0.64 to 1.4.</param>
/// <param name="Age">0.9 to 25, 1 to 30, then 8% more a year.</param>
/// <param name="Durability">1.225 at the worst rating, 0.75 at the best.</param>
/// <param name="Staff">His club's strength coach, physio, medical center and last two weeks of practice (<see cref="StaffEffects.InjuryRiskFactor"/>).</param>
/// <param name="Tired">The tiredness he brings into the game (<see cref="Tiredness.InjuryFactor(Player, DateOnly, EngineConfig)"/>).</param>
/// <param name="ShortBench">A side with fewer than eight fit men is spared (<see cref="InjuryEngine.ShortBenchRisk"/>).</param>
public readonly record struct InjuryRisk(double Minutes, double Proneness, double Age, double Durability, double Staff = 1, double Tired = 1, double ShortBench = 1)
{
    /// <summary>All of it together, against a normal man's risk.</summary>
    public double Total => Chance(1);

    /// <summary>His chance of an injury in the game at <paramref name="rate"/>, the rate at 30 minutes for a normal man. The order of the
    /// multiplication is part of the result: it is the order the engine has always used.</summary>
    public double Chance(double rate) => rate * Minutes * Proneness * Age * Durability * Staff * Tired * ShortBench;

    /// <summary>The player's own parts, with no club and fresh legs (a national tournament's roll uses these alone).</summary>
    public static InjuryRisk Of(Player p, double minutes, DateOnly on)
    {
        int age = p.Age(on);
        return new(minutes / 30.0,
            0.6 + p.Hidden.InjuryProneness / 20.0 * 0.8,             // 0.64 .. 1.4
            age <= 25 ? 0.9 : age <= 30 ? 1.0 : 1.0 + (age - 30) * 0.08,
            1.25 - p.Attributes[Attr.Durability] / 20.0 * 0.5);      // 1.225 .. 0.75
    }

    /// <summary>A club game's parts: his own, the club's and his tiredness that day.</summary>
    /// <param name="team">His club; null leaves its part at 1.</param>
    public static InjuryRisk Of(Player p, double minutes, DateOnly on, EngineConfig cfg, Team? team, bool college, double shortBench = 1) => Of(p, minutes, on) with
    {
        Staff = team != null ? StaffEffects.InjuryRiskFactor(team, college: college) : 1.0,
        Tired = Tiredness.InjuryFactor(p, on, cfg),   // S3 (run 504): a tired man gets hurt more
        ShortBench = shortBench,
    };

    /// <summary>The five steps the pages show: 1 and 2 low, 3 normal, 4 raised, 5 high; 0 for a man who doesn't play.</summary>
    public static int Level(double total) => total <= 0 ? 0 : total < 0.5 ? 1 : total < 0.75 ? 2 : total < 1.1 ? 3 : total < 1.35 ? 4 : 5;

    public static string Word(double total) => Level(total) switch { 0 => "None", 1 or 2 => "Low", 3 => "Normal", 4 => "Raised", _ => "High" };

    /// <summary>The hidden trait in words.</summary>
    public static string PronenessWord(Player p) => p.Hidden.InjuryProneness >= 15 ? "yes" : p.Hidden.InjuryProneness >= 11 ? "a bit" : "no";
}
