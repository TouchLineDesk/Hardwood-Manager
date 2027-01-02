using System.Globalization;

namespace Hardwood.Core.Model;

/// <summary>
/// H863 (run 609; Danny, Dec 31: "the whole season's practice counts, with a real trade-off between growth and injuries"): the practice
/// your club has really done. One entry a day while its season lasts, for the club you coach only; every other club practises at
/// <see cref="Normal"/>. Growth reads a month's average on the first of the next one, and the injury risk reads about the last two weeks,
/// so neither a heavy week the day before growth lands nor a light day on game day buys anything.
/// </summary>
/// <param name="Season">The season's start year: a new season starts a new count.</param>
/// <param name="Day">The last day counted.</param>
/// <param name="Recent">What the legs carry: a running average of the load, 0 to 100, the newest days counting most.</param>
/// <param name="Days">Practice days counted this season, and the sum of their loads.</param>
/// <param name="MonthDays">The same since growth last landed.</param>
public sealed record PracticeLoad(int Season, DateOnly Day, double Recent, int Days, double Sum, int MonthDays, double MonthSum)
{
    /// <summary>The load of a balanced week, and of every club you don't coach.</summary>
    public const int Normal = 50;
    /// <summary>How much of <see cref="Recent"/> one day is: a new week is half of it after a week and nearly three quarters after two.</summary>
    public const double DayShare = 0.1;

    /// <summary>One more day of practice at <paramref name="intensity"/>. A day is counted once. A new log (a new season, a new job, a save from
    /// before it was kept) starts from normal legs, and the days of its first month before it were normal ones: a man hired on the 27th doesn't
    /// decide the whole month in three days.</summary>
    public static PracticeLoad Add(PracticeLoad? log, int season, DateOnly day, int intensity)
    {
        if (log == null || log.Season != season) log = new(season, day.AddDays(-1), Normal, day.Day - 1, (day.Day - 1) * Normal, day.Day - 1, (day.Day - 1) * Normal);
        if (day <= log.Day) return log;
        // Four places, as the save writes it, so playing on equals loading.
        return log with { Day = day, Recent = Math.Round(log.Recent + (intensity - log.Recent) * DayShare, 4),
            Days = log.Days + 1, Sum = log.Sum + intensity, MonthDays = log.MonthDays + 1, MonthSum = log.MonthSum + intensity };
    }

    /// <summary>A day after your last game: nobody practises, and the growth still to come reads the season you had.</summary>
    public PracticeLoad SeasonOver(DateOnly day) => day <= Day || SeasonAverage is not { } usual ? this
        : this with { Day = day, MonthDays = MonthDays + 1, MonthSum = Math.Round(MonthSum + usual, 4) };

    /// <summary>The month's growth has landed: the next one starts a new count.</summary>
    public PracticeLoad MonthPaid() => this with { MonthDays = 0, MonthSum = 0 };

    public double? SeasonAverage => Days > 0 ? Sum / Days : null;
    /// <summary>The average since growth last landed; with no day in it yet, the whole season's.</summary>
    public double? MonthAverage => MonthDays > 0 ? MonthSum / MonthDays : SeasonAverage;

    public string Encode() => string.Create(CultureInfo.InvariantCulture, $"{Season};{Day:yyyy-MM-dd};{Recent:0.####};{Days};{Sum:0};{MonthDays};{MonthSum:0.####}");

    /// <summary>Reads a saved log; anything malformed reads as none.</summary>
    public static PracticeLoad? Decode(string? text)
    {
        var c = CultureInfo.InvariantCulture;
        return text?.Split(';') is [var s, var d, var r, var n, var sum, var mn, var msum]
            && int.TryParse(s, NumberStyles.Integer, c, out int season) && DateOnly.TryParseExact(d, "yyyy-MM-dd", c, DateTimeStyles.None, out var day)
            && double.TryParse(r, NumberStyles.Float, c, out double recent) && int.TryParse(n, NumberStyles.Integer, c, out int days) && double.TryParse(sum, NumberStyles.Float, c, out double total)
            && int.TryParse(mn, NumberStyles.Integer, c, out int monthDays) && double.TryParse(msum, NumberStyles.Float, c, out double month)
            ? new(season, day, Math.Clamp(recent, 0, 100), days, total, monthDays, month) : null;
    }
}
