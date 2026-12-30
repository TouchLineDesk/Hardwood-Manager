using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>
/// K97 (run 546): what a night's voice, boards and studio call a club. Brooklyn, relegated, met Long Island and the final read
/// "Nets 99, Nets 83": eleven NBA clubs have a G League namesake, and the lower tiers are full of Uniteds and Athletics.
/// A nickname both sides share is never said: the city is. Display only.
/// </summary>
public static class ClubNames
{
    /// <summary>Nicknames that say only "a basketball club" (H684: "Basketball Club ball", for Tucson Basketball Club).</summary>
    private static bool SaysNothing(string name) => name is "BC" or "FC" or "Club" or "Basket" or "Basketball" or "Basketball Club";

    /// <summary>The two clubs go by one nickname (or one of them has none and the other's is its city).</summary>
    public static bool Clash(Team a, Team b) => string.Equals(Nick(a), Nick(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The nickname, or the city for a side without one (a national team) or with one that says nothing.</summary>
    public static string Nick(Team t) => t.Name.Length == 0 || SaysNothing(t.Name) && t.City.Length > 0 ? t.City : t.Name;

    /// <summary>What to call him where only one club is named (H1000, run B3: "NEXT: VS UNITED"): a nickname half the lower tiers
    /// share ("United", "City", "Athletic") gives way to the city, but never to your own: Milwaukee United is still "United" to
    /// Milwaukee BC. On a night, with both sides named, <see cref="Call"/> decides.</summary>
    public static string Alone(Team t, Team us) => string.Equals(t.City, us.City, StringComparison.OrdinalIgnoreCase) ? Call(t, us)
        : t.Name is "United" or "City" or "Athletic" && t.City.Length > 0 ? t.City : Nick(t);

    /// <summary>What to call <paramref name="t"/> on a night against <paramref name="other"/>: the nickname, or the city when the
    /// two share one, or the full name when they share the city as well.</summary>
    public static string Call(Team t, Team? other)
    {
        string nick = Nick(t);
        if (other == null || other == t) return nick;
        bool clash = Clash(t, other), oneCity = string.Equals(t.City, other.City, StringComparison.OrdinalIgnoreCase);
        // Review: Tucson BC at home to Tucson United isn't "Tucson" either.
        if (oneCity && t.Name.Length > 0 && (clash || nick == t.City)) return t.FullName;
        return clash ? t.City : nick;
    }

    /// <summary>"the Nets", "United" or, beside a namesake, "Brooklyn".</summary>
    public static string TheCall(Team t, Team? other) => Call(t, other) is var n && n == t.Name && Team.TakesArticle(n) ? $"the {n}" : n;
}
