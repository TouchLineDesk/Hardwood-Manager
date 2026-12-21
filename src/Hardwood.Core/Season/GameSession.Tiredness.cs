using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// S3 part 2 (run 505; Danny, Dec 21: "Fatigue needs to be a mechanic throughout the game"): what the pages say about the
/// tiredness run 504 carries between games. One reading for every page: the man's tiredness at your next game when it is
/// within three days (that is the night it costs him), otherwise today. Read only: nothing is saved and nothing is drawn.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>From this tiredness a page calls it out (the word "Tired" and worse): a 36-minute man on the second night of a
    /// back-to-back carries about 0.085.</summary>
    public const double TiredShownFrom = 0.08;

    /// <summary>The day the pages read tiredness on: your next game within three days (the playoffs' next game too, so
    /// <see cref="NextClubGame"/>), else today.</summary>
    public DateOnly TirednessDay => NextClubGame is { } g && g.Date <= Today.AddDays(3) ? g.Date : Today;

    /// <summary>His tiredness on a given day (0 when fresh, or with tiredness turned off).</summary>
    public double TirednessOn(Player p, DateOnly on) => Tiredness.At(p, on, _sim.Config);

    /// <summary>His tiredness on <see cref="TirednessDay"/> (or <paramref name="day"/>, when the caller has it). Read on today
    /// after he played today, it is what tonight left him with, not what he carried into it (run 505's review).</summary>
    public double TirednessOf(Player p, DateOnly? day = null)
    {
        var on = day ?? TirednessDay;
        return on == Today && p.TiredOn == Today && _sim.Config.TirednessCarries ? p.Tired : TirednessOn(p, on);
    }

    /// <summary>"Fresh", "A little tired", "Tired" or "Worn out" (<see cref="Tiredness.Word"/>) on <see cref="TirednessDay"/>.</summary>
    public string TiredWordOf(Player p) => Tiredness.Word(TirednessOf(p));

    /// <summary>True when he reads "Tired" or "Worn out" on that day.</summary>
    public bool ShowsTired(Player p, DateOnly on) => TirednessOn(p, on) >= TiredShownFrom;

    /// <summary>Your next game is the second night running (you played the day before it).</summary>
    public bool NextIsBackToBack => NextClubGame is { } next
        && MyGames().Any(g => g.Played && g.Date == next.Date.AddDays(-1));

    /// <summary>For the pages' tips: how long until he reads fresh again with days off (whole days, at least 1).</summary>
    public int DaysToFresh(Player p, DateOnly on)
    {
        double t = TirednessOf(p, on);
        if (t < 0.03) return 0;
        double per = Tiredness.RecoveryPerDay(p, on, _sim.Config);
        return per <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((t - 0.03) / per));
    }
}
