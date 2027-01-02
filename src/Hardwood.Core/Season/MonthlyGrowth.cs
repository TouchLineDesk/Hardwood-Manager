using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>K110 B (run 581): how far a player is through this season's growth. Null outside the season, and for a man who hasn't had a
/// month's growth yet. Saved in the people store (a save from before it: null, and what is left of the year is spread over the months left).</summary>
/// <param name="Grown">Ability points he has gained since the season began, already in his ability.</param>
/// <param name="Done">The share of the year paid out, 0 to 1. July 1 pays the rest.</param>
/// <param name="Earned">What the months so far earned, before luck: ability points for a pro; for a college player, the points his minutes
/// and program added to (or took from) his path.</param>
/// <param name="Luck">His year's luck (a standard normal), drawn once, so a good winter isn't taken back in July.</param>
/// <param name="Roll">Where he rounds (0 to 1), one draw for the year: it decides which month brings each point.</param>
public sealed record GrowthYear(int Grown, double Done, double Earned, double Luck, double Roll)
{
    /// <summary>The share of the year (of the months behind him) he spent working on his mental side, and on his body. July pays both: a skill
    /// focus tilts each month's points as they land, but these two add a yearly extra.</summary>
    public double MentalWork { get; init; }
    public double PhysicalWork { get; init; }

    /// <summary>One more part of the year, spent on <paramref name="focus"/>.</summary>
    internal GrowthYear Next(double share, AttrGroup? focus) => this with
    {
        Done = Math.Round(Done + share, 5),
        MentalWork = Math.Round(MentalWork + (focus == AttrGroup.Mental ? share : 0), 5),
        PhysicalWork = Math.Round(PhysicalWork + (focus == AttrGroup.Physical ? share : 0), 5),
    };

    /// <summary>The whole points <paramref name="gain"/> comes to for him. The average over players is the gain itself.</summary>
    public int Whole(double gain) => (int)Math.Floor(gain + Roll);
}

/// <summary>
/// K110 B (run 581; Danny, Dec 29, 2026: "Month by month growth yes"): young players improve during the season, not all at once on
/// July 1. A year's growth is the same as before; on the first of each month from November to June a ninth of it lands, at the minutes
/// and training he has then, and the summer pays the last ninth. Nobody loses ability in season: a year that goes backwards, and
/// veterans' decline, still land in July.
/// Every draw is on the player's own stream (career seed, player, year), so no other result's dice move.
/// </summary>
public static class MonthlyGrowth
{
    private const ulong Salt = 0x581_6A0_117UL;

    /// <summary>The first of the month, November to June.</summary>
    public static bool FallsOn(DateOnly day) => day.Day == 1 && day.Month is >= 11 or <= 6;

    /// <summary>Every growth day after <paramref name="after"/>, up to and including <paramref name="until"/>.</summary>
    public static IEnumerable<DateOnly> Days(DateOnly after, DateOnly until)
    {
        for (var d = new DateOnly(after.Year, after.Month, 1).AddMonths(1); d <= until; d = d.AddMonths(1)) if (FallsOn(d)) yield return d;
    }

    /// <summary>The July 1 this season's growth is heading for.</summary>
    public static DateOnly SummerOf(DateOnly day) => new(day.Month >= 7 ? day.Year + 1 : day.Year, 7, 1);

    /// <summary>The parts still to pay on <paramref name="day"/>, itself and July 1 included (November 1: nine).</summary>
    private static int PartsLeft(DateOnly day) => (7 - day.Month + 12) % 12 + 1;

    /// <summary>The share of the year that lands on <paramref name="day"/> for a man with <paramref name="done"/> behind him.</summary>
    internal static double ShareOn(DateOnly day, double done) => (1 - done) / PartsLeft(day);

    internal static GrowthYear Start(ulong seed, Player p, DateOnly summer)
    {
        var rng = new Rng(seed ^ Salt ^ ((ulong)(uint)p.Id << 20) ^ ((ulong)summer.Year << 52));
        // Kept to four places, as the save writes them, so playing on equals loading.
        return new(0, 0, 0, Math.Round(rng.NextGaussian(), 4), Math.Round(rng.NextDouble() * 0.9999, 4));
    }

    internal static Rng StreamOf(ulong seed, Player p, DateOnly day) => new(seed ^ Salt ^ ((ulong)(uint)p.Id << 20) ^ ((ulong)day.DayNumber << 44));

    /// <summary>H863 (run 609): what practice does to the growth still to come, each part left counting the same: the week's <paramref name="intensity"/>
    /// until <paramref name="last"/>, the club's last game, and the season's average from then on. With no log yet, the days behind were normal ones.</summary>
    internal static double PracticeAhead(PracticeLoad? log, int intensity, DateOnly today, DateOnly summer, DateOnly last, bool gamesDone)
    {
        if (today >= summer) return StaffEffects.LoadGrowth(log?.MonthAverage ?? PracticeLoad.Normal);
        var ahead = Days(today, summer.AddDays(-1)).Append(summer).ToList();
        if (!gamesDone && last < ahead[0]) last = ahead[0];
        double play = last.DayNumber - today.DayNumber, days = (log?.Days ?? 0) + play;
        double season = days > 0 ? ((log?.Sum ?? 0) + intensity * play) / days : PracticeLoad.Normal;
        double sum = 0, done = log?.MonthDays ?? 0, doneSum = log?.MonthSum ?? 0; var from = today;
        foreach (var day in ahead)
        {
            double length = day.DayNumber - from.DayNumber, on = Math.Clamp(last.DayNumber - from.DayNumber, 0, length);
            sum += StaffEffects.LoadGrowth((doneSum + intensity * on + season * (length - on)) / (done + length));
            (from, done, doneSum) = (day, 0, 0);
        }
        return sum / ahead.Count;
    }

    /// <summary>One pro's month: the clubs of the top league and of every league outside it.</summary>
    public static void Pro(Player p, DateOnly day, double mpg, double quality, AttrGroup? focus, double practice, ulong seed, DevelopmentConfig cfg)
    {
        var summer = SummerOf(day);
        new DevelopmentEngine(StreamOf(seed, p, day), cfg).DevelopMonth(p, day, summer, mpg, quality, focus, p.Growth ?? Start(seed, p, summer), practice);
    }

    /// <summary>The top league's month. Nothing before its first game: the next month pays for both.</summary>
    public static void TopLeague(League league, IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly day, ulong seed)
    {
        if (stats.Count == 0) return;
        var cfg = new DevelopmentConfig(); var summer = SummerOf(day);
        foreach (var team in league.Teams)
        foreach (var p in team.Roster)
            Pro(p, day, stats.TryGetValue(p.Id, out var s) ? s.Mpg : 0, StaffEffects.TrainingQualityFor(team, p, summer), team.Training.FocusFor(p.Id), StaffEffects.PracticeGrowth(team), seed, cfg);
    }
}
