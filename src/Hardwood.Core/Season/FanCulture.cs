using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Fan culture (run 455, Danny's pick in <c>danny-choices-dec16</c>, from <c>danny-living-universe-dec14</c>): a pro club's
/// fans have a mood this season, and the mood fills (or empties) the arena. Pure: everything here reads numbers it is given
/// and never draws a random number, so the same results always give the same nights.
/// <list type="bullet">
/// <item><b>Mood</b> (0–100): the fan base sets the resting level; the last ten games and a run of wins or losses move it;
/// a club in its first season after going up has a honeymoon (<see cref="Honeymoon"/>).</item>
/// <item><b>The house</b>: the fan base and the mood fill the seats (<see cref="Fill"/>); a full house is a sell-out.</item>
/// <item><b>Fans turning</b>: below <see cref="TurnLine"/> the arena empties and the coach hears about it.</item>
/// <item><b>A city falling for a promoted club</b>: the honeymoon, and at the summer a promoted club that held its own keeps
/// some of the new following (<see cref="PromotedLift"/>: the only part of this that reaches money).</item>
/// </list>
/// </summary>
public static class FanCulture
{
    /// <summary>The mood a club's fans settle at with no form either way: 40 + a fifth of the fan base (50 → 50).</summary>
    public static double Resting(double fanBase) => 40 + 0.2 * Math.Clamp(fanBase, 0, 100);
    /// <summary>The games of form the mood reads (the last ten), and how far the form moves it: (win share − ½) × 50.</summary>
    public const int FormGames = 10;
    public const double FormWeight = 50;
    /// <summary>A run of wins lifts the mood 2.5 a game past the third (at most 10); a run of losses drops it 3.5 (at most 18).</summary>
    public const double WinRunStep = 2.5, WinRunCap = 10, LossRunStep = 3.5, LossRunCap = 18;
    /// <summary>A newly promoted club's honeymoon: +12 for its first <see cref="HoneymoonGames"/> games up.</summary>
    public const double Honeymoon = 12;
    public const int HoneymoonGames = 41;
    /// <summary>Below this the fans have turned on the coach.</summary>
    public const double TurnLine = 25;
    /// <summary>A home night at or above this share of the seats is a sell-out.</summary>
    public const double SoldOutFill = 0.97;
    /// <summary>The sell-out runs told in the results message.</summary>
    public static readonly int[] StreakMarks = { 10, 20, 30, 41 };
    /// <summary>The summer: a club in its first season after going up, at a .450 record or better, keeps +3 of fan base.</summary>
    public const double PromotedLift = 3, PromotedHeld = 0.45;

    /// <summary>
    /// The fans' mood after these results (oldest first; true = a win). <paramref name="honeymoon"/>: the club went up last
    /// summer (the honeymoon lasts <see cref="HoneymoonGames"/> games).
    /// </summary>
    public static double Mood(double fanBase, IReadOnlyList<bool> results, bool honeymoon)
    {
        double mood = Resting(fanBase);
        int n = results.Count;
        if (n > 0)
        {
            var last = results.Skip(Math.Max(0, n - FormGames)).ToList();
            // Fewer than ten games: the form counts in proportion (one win in the opener isn't a 100% form).
            double share = last.Count(w => w) / (double)last.Count;
            mood += (share - 0.5) * FormWeight * Math.Min(1.0, last.Count / (double)FormGames);
            int run = Run(results);
            if (run >= 4) mood += Math.Min(WinRunCap, WinRunStep * (run - 3));
            else if (run <= -4) mood -= Math.Min(LossRunCap, LossRunStep * (-run - 3));
        }
        if (honeymoon && n < HoneymoonGames) mood += Honeymoon;
        return Math.Round(Math.Clamp(mood, 0, 100), 1);
    }

    /// <summary>Wins (positive) or losses (negative) in a row at the end of the results.</summary>
    public static int Run(IReadOnlyList<bool> results)
    {
        int run = 0;
        for (int i = results.Count - 1; i >= 0; i--)
        {
            int s = results[i] ? 1 : -1;
            if (run != 0 && Math.Sign(run) != s) break;
            run += s;
        }
        return run;
    }

    /// <summary>The share of the seats filled: the fan base's house (½ + fan base / 200, as the arena always drew it) moved by
    /// the mood, ±0.2 at the ends. Never under 0.45, never over a full house.</summary>
    public static double Fill(double fanBase, double mood) =>
        Math.Round(Math.Clamp(0.5 + Math.Clamp(fanBase, 0, 100) / 200 + (mood - 50) / 250, 0.45, 1.0), 2);

    /// <summary>The crowd at a fill, to the nearest ten.</summary>
    public static int Crowd(int capacity, double fill) => Math.Min(capacity, (int)Math.Round(capacity * Math.Clamp(fill, 0, 1) / 10.0) * 10);   // run 581: a sell-out of 19,156 seats isn't 19,160

    /// <summary>H977 (run 578): the house on a night: the same mood isn't the same number twice. Up to 2% of the seats either way, fixed by the club, the day and the
    /// visitors (no random draw), still short of a sell-out when it isn't one.</summary>
    public static int Crowd(int capacity, double fill, int club, DateOnly on, int visitors)
    {
        if (SoldOut(fill)) return Crowd(capacity, fill);
        uint h = 2166136261; foreach (int v in new[] { club, on.DayNumber, visitors }) for (int b = 0; b < 32; b += 8) h = unchecked((h ^ (uint)(v >> b & 255)) * 16777619);
        h ^= h >> 15; h = unchecked(h * 2246822519); h ^= h >> 13;
        return Crowd(capacity, Math.Min(SoldOutFill - 0.005, fill + (h % 401 / 10_000.0 - 0.02)));
    }

    public static bool SoldOut(double fill) => fill >= SoldOutFill;

    /// <summary>The mood in a word (Board, Home, Team).</summary>
    public static string Word(double mood) => mood switch
    {
        >= 80 => "Buzzing",
        >= 62 => "Happy",
        >= 40 => "Patient",
        >= TurnLine => "Restless",
        _ => "Turning",
    };

    /// <summary>The fan base's lift at the summer for a club whose first season after going up ended at a .450 record or
    /// better (the city fell for it); 0 otherwise.</summary>
    public static double SummerLift(bool firstSeasonUp, double winPct) => firstSeasonUp && winPct >= PromotedHeld ? PromotedLift : 0;

    /// <summary>Run 491 (L8): each local on the roster lifts the home crowd's mood this much, to <see cref="LocalDrawCap"/>.</summary>
    public const double LocalDrawStep = 3, LocalDrawCap = 6;

    /// <summary>Run 491 (L8): the mood a club's locals add (people come to see one of their own): 3 each, at most 6.</summary>
    public static double LocalDraw(int locals) => Math.Min(LocalDrawCap, LocalDrawStep * Math.Max(0, locals));

    /// <summary>The mood with the locals' draw, kept within 0–100.</summary>
    public static double WithLocals(double mood, int locals) => Math.Round(Math.Clamp(mood + LocalDraw(locals), 0, 100), 1);

    /// <summary>
    /// How much the crowd loves a player: his ability, his seasons on his current deal (to four), and +12 for a local.
    /// The roster's highest is the club's fan favourite.
    /// </summary>
    public static double Favour(int ca, int seasonsOnDeal, bool local) => ca + 5 * Math.Clamp(seasonsOnDeal, 0, 4) + (local ? 12 : 0);
}

/// <summary>A home night of the club's league season: the mood at the tip (before the result), the house and the result.</summary>
public sealed record FanNight(DateOnly Date, Team Opponent, double Mood, double Fill, int Crowd, bool SoldOut, bool Won, int Streak);
