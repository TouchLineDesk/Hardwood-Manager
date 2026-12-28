using Hardwood.Core.Model;

namespace Hardwood.Core.World;

/// <summary>
/// H934 (run 570): the EuroLeague's Final Four is one weekend in one city, chosen beforehand, and nobody is at home there. Baskonia
/// played their semi-final "at EFS" and the final "at MLG", each with the other side's home edge. Nothing is stored: a game is one of the
/// three by its round, and the city follows from the season.
/// </summary>
public static class FinalFourHost
{
    /// <summary>A Final Four's city and its arena.</summary>
    public sealed record Host(string City, string Arena)
    {
        public override string ToString() => $"{Arena}, {City}";
    }

    /// <summary>The real host of 2027 and 2029 (euroleaguebasketball.net, Oct 27, 2026).</summary>
    public static readonly Host AbuDhabi = new("Abu Dhabi", "Etihad Arena");
    /// <summary>The other springs go round real arenas that have held it before, in cities whose clubs are seldom in the
    /// EuroLeague (chosen beforehand, as the real one is: a club from the city that gets there still has no home edge).</summary>
    private static readonly Host[] Others =
    {
        new("Berlin", "Uber Arena"), new("Cologne", "Lanxess Arena"), new("London", "The O2"), new("Prague", "O2 Arena"),
    };

    /// <summary>Whether a round is one of the Final Four's: the competition's last two, single games.</summary>
    public static bool IsRound(CompetitionProfile p, string stage) =>
        p.FinalFour && p.Playoffs.Length >= 2 && p.Playoffs.TakeLast(2).Any(r => r.BestOf == 1 && r.Name == stage);

    /// <summary>The host of the season that starts in <paramref name="year"/> (its Final Four is the next spring): Abu Dhabi in odd
    /// springs, the others in turn between.</summary>
    public static Host Of(int year) => (year + 1) % 2 == 1 ? AbuDhabi : Others[(year + 1) / 2 % Others.Length];

    /// <summary>Where a world game is played when that isn't the home side's arena, or null.</summary>
    public static Host? Of(WorldCompetition c, Fixture f) => IsRound(c.Profile, f.Stage) ? Of(c.Season.Year) : null;

    /// <summary>The rules a world game is played by: the competition's, with no home edge at a Final Four.</summary>
    public static Rules RulesFor(WorldCompetition c, Fixture f) => IsRound(c.Profile, f.Stage) ? c.Profile.Rules with { NeutralSite = true } : c.Profile.Rules;
}
