namespace Hardwood.Core.College;

/// <summary>
/// N4 (run 495, the USA depth plan, Danny's answer 4: "coaching the USA connects to college recruiting"): a high-school prospect
/// you coached on a national youth twelve (the U19 World Cup, a U18 championship) while you held that nation's job. Read from the
/// saved youth records and your national spells; nothing new is saved.
/// </summary>
/// <param name="Events">How many youth events he played for you.</param>
/// <param name="Medal">Whether one of them ended with a medal.</param>
/// <param name="Line">"the USA's U18 AmeriCup 2028 twelve (gold)": the last event, for a story.</param>
public sealed record CoachedYouthTie(int Events, bool Medal, string Line);

public sealed partial class CollegeWorld
{
    /// <summary>N4: what coaching a prospect on a youth twelve is worth with him (appeal points, for the coached program only):
    /// <see cref="CoachedFirst"/> for the first event, 1 for each more, 1 for a medal together, at most <see cref="MaxCoachedEdge"/>.
    /// About a promise or a pro record (<see cref="PromiseAppeal"/> 4, <see cref="MaxProPitch"/> 6): fair, and
    /// small beside prestige, so a mid-major that coached a five-star still can't simply take him from a blue blood.</summary>
    public const double CoachedFirst = 3, MaxCoachedEdge = 5;

    /// <summary>N4: the prospects you coached on a youth twelve, by player id (set by the session, not saved: derived from the
    /// youth records and your national spells, so it follows you to any program).</summary>
    public Dictionary<int, CoachedYouthTie> CoachedYouth { get; } = new();

    /// <summary>N4: the appeal a youth tie adds with him (0 when you never coached him).</summary>
    public double CoachedEdge(int playerId) => CoachedYouth.TryGetValue(playerId, out var t) ? CoachedPoints(t) : 0;

    public static double CoachedPoints(CoachedYouthTie t) =>
        t.Events <= 0 ? 0 : Math.Min(MaxCoachedEdge, CoachedFirst + (t.Events - 1) + (t.Medal ? 1 : 0));

    /// <summary>N4: a commitment story's line for a prospect you coached: " He played for you on the USA's U18 AmeriCup 2028
    /// twelve (gold), and it counted." (to you) or " He played for you on …, but it wasn't enough." (elsewhere); "" otherwise.</summary>
    public string CoachedNote(int playerId, bool toYou) => CoachedYouth.TryGetValue(playerId, out var t)
        ? $" He played for you on {t.Line}" + (t.Events > 1 ? $" and {t.Events - 1} other youth event{(t.Events == 2 ? "" : "s")}" : "") + (toYou ? ", and it counted." : ", but it wasn't enough.")
        : "";
}
