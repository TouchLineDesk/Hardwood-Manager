using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// What a front office can see of a player. Since Dec 11, 2026 (Danny: "no more scouting in the game. attributes and
/// abilities are known - rip out the scouting world entirely") there is no fog: every attribute, current ability and
/// potential is exact for every player on every page, yours or not, pro, college, recruit, prospect or free agent.
/// The <see cref="Range"/> type and the knowledge arguments stay so the pages that read through here need no second
/// path; a range is always one number now.
/// </summary>
public static class Scouting
{
    public readonly record struct Range(int Low, int High)
    {
        public bool Exact => Low == High;
        public override string ToString() => Exact ? Low.ToString() : $"{Low}-{High}";
        public double Mid => (Low + High) / 2.0;
    }

    /// <summary>Knowledge a team has of a player: everyone is known exactly (no scouting fog).</summary>
    public static double Knowledge(Team viewer, Player p, bool prospect = false) => 1.0;

    /// <summary>Deterministic pseudo-random in [-1, 1) for (player, salt): a stable per-player hash (the transfer fee's estimate).</summary>
    internal static double Bias(int playerId, int salt)
    {
        unchecked
        {
            uint h = (uint)playerId * 2654435761u ^ (uint)(salt + 1) * 2246822519u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
            return (h / 4294967296.0) * 2 - 1;
        }
    }

    public static Range Attribute(Player p, Attr a, double knowledge = 1.0) => new(p.Attributes[a], p.Attributes[a]);
    public static Range Ability(Player p, double knowledge = 1.0) => new(p.CurrentAbility, p.CurrentAbility);
    public static Range Potential(Player p, double knowledge = 1.0) => new(p.PotentialAbility, p.PotentialAbility);
    public static Range CollegePotential(Player p, double knowledge = 1.0) => new(p.PotentialAbility, p.PotentialAbility);
    public static Range CollegeAbility(Player p, double knowledge = 1.0) => new(p.CurrentAbility, p.CurrentAbility);

    /// <summary>What a coach knows of a college player or recruit: everything (no scouting fog).</summary>
    public static double CollegeKnowledge(Team viewer, Player p, int yearsOnRoster, bool scouted = false) => 1.0;

    public static string GroupAverage(Player p, AttrGroup g, double knowledge = 1.0) => p.Attributes.Average(g).ToString("0.0");
}
