using Hardwood.Core.Engine;

namespace Hardwood.Core.Presentation;

/// <summary>
/// K90 (critic #40, run 528): the last two minutes of a one-possession game are told as such. A miss, a turnover and a trip
/// to the line name what was at stake and are big calls, and a routine offensive rebound is one only in the last five
/// minutes. Presentation only: read from the engine's plays, no random draw.
/// </summary>
public static class CrunchCalls
{
    /// <summary>The window, in seconds left in the last period or overtime, and the margin that is one possession.</summary>
    public const double Window = 120, LateWindow = 300;
    public const int OnePossession = 3;

    /// <summary>The margin before the play, from the side of the player who made it.</summary>
    private static int Margin(PlayEvent e)
    {
        int m = e.Home ? e.HomeScore - e.AwayScore : e.AwayScore - e.HomeScore;
        return e.Kind == PlayKind.FreeThrow && e.Made ? m - 1 : m;
    }

    private static bool LastPeriod(PossessionInput input, PlayEvent e) => e.Period >= input.Periods;

    /// <summary>The last two minutes of a one-possession game, as the play began.</summary>
    public static bool On(PossessionInput input, PlayEvent e) =>
        LastPeriod(input, e) && e.Clock <= Window && Math.Abs(Margin(e)) <= OnePossession;

    /// <summary>An offensive rebound worth a big call: the last five minutes.</summary>
    public static bool LateBoard(PossessionInput input, PlayEvent e) => LastPeriod(input, e) && e.Clock <= LateWindow;

    /// <summary>A missed shot in crunch time, with what it was for; null outside it.</summary>
    public static string? Miss(PossessionInput input, PlayEvent e, string who, bool three, bool buzzer)
    {
        if (!On(input, e)) return null;
        int m = Margin(e), worth = three ? 3 : 2;
        string shot = three ? "three" : "shot", at = buzzer ? " at the buzzer" : "";
        string no = buzzer ? "no good" : PossessionChoreographer.Vary(input.Index, "no good", "it won't go", "off the rim");
        if (m == -worth) return $"{who}'s {shot} to tie it{at}... {no}!";
        if (m <= 0 && m > -worth) return $"{who}'s {shot} {(buzzer ? "to win it at the buzzer" : "for the lead")}... {no}!";
        if (buzzer) return null;
        string off = e.Home ? input.HomeName : input.AwayName, def = e.Home ? input.AwayName : input.HomeName;
        return m > 0 ? $"{who} misses! {def} still have a chance" : $"{who} misses! {off} still trail by {-m}";
    }

    /// <summary>A turnover in crunch time: whose ball, the margin and the time; null outside it.</summary>
    public static string? Turnover(PossessionInput input, PlayEvent e, string who)
    {
        if (!On(input, e)) return null;
        if (Expired(e)) return $"{who} turns it over as time runs out!";
        int m = -Margin(e);   // from the side that now has the ball
        string side = e.Home ? input.AwayName : input.HomeName;
        return $"{who} turns it over! {side} ball, {(m == 0 ? "all square" : m > 0 ? $"up {m}" : $"down {-m}")} with {TimeLeft(e.Clock)} left";
    }

    /// <summary>A trip to the line in crunch time (<paramref name="shots"/> free throws he is sure of); null outside it.</summary>
    public static string? ToTheLine(PossessionInput input, PlayEvent e, string who, int shots)
    {
        if (!On(input, e)) return null;
        int m = Margin(e);
        return m > 0 ? $"{who} goes to the line, up {m} with {(Expired(e) ? "no time" : TimeLeft(e.Clock))} left"
            : m > -shots ? $"{who} goes to the line with a chance to take the lead"
            : m == -shots ? $"{who} goes to the line with a chance to tie it"
            : $"{who} goes to the line, down {-m} with {(Expired(e) ? "no time" : TimeLeft(e.Clock))} left";
    }

    private static bool Expired(PlayEvent e) => e.Clock < 0.1;

    /// <summary>"1:27", or "15 seconds" inside the last minute.</summary>
    public static string TimeLeft(double clock)
    {
        int s = Math.Max(1, (int)Math.Ceiling(clock));
        return s >= 60 ? $"{s / 60}:{s % 60:00}" : s == 1 ? "1 second" : $"{s} seconds";
    }
}
