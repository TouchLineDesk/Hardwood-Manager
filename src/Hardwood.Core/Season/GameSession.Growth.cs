using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>K110 B (run 581): young players improve month by month during the season (<see cref="MonthlyGrowth"/>).</summary>
public sealed partial class GameSession
{
    /// <summary>The first of the month, November to June: a month's growth for every club in the world. It draws from no shared stream.</summary>
    private void GrowthDay()
    {
        if (Phase == SessionPhase.Offseason || !MonthlyGrowth.FallsOn(Today)) return;
        MonthlyGrowth.TopLeague(League, Stats, Today, Seed);
        World.GrowMonth(Today, Seed);
        // H863: a league that hasn't played yet pays two months at the next; its practice waits with it.
        if (Employed && HumanTeam.Training.Load is { } log && HumanTeam.Roster.Any(p => p.Growth is { Done: > 0 })) HumanTeam.Training.Load = log.MonthPaid();
    }

    /// <summary>H863 (run 609): today's practice goes on your club's log, from its first day back until its last game.</summary>
    private void PracticeDay()
    {
        if (!Employed || Phase == SessionPhase.Offseason || MyGamesDone) return;
        HumanTeam.Training.Load = PracticeLoad.Add(HumanTeam.Training.Load, League.Season, Today, HumanTeam.Training.Intensity);
    }

    /// <summary>H863: what practice does to the growth still to come this year, if the week stands at <paramref name="intensity"/> until July:
    /// the month under way is part done, and once your games are over the season's average counts.</summary>
    public double PracticeAhead(int intensity)
    {
        var log = HumanTeam.Training.Load;
        if (log == null || Phase == SessionPhase.Offseason || log.Season != GrowthSummer.Year - 1) return StaffEffects.LoadGrowth(intensity);
        if (MyGamesDone) return StaffEffects.PracticeGrowth(HumanTeam);
        var next = new DateOnly(Today.Year, Today.Month, 1).AddMonths(1);
        while (!MonthlyGrowth.FallsOn(next) && next.Month != 7) next = next.AddMonths(1);
        int left = next.DayNumber - Today.DayNumber, parts = MonthlyGrowth.PartsLeft(next);
        double month = (log.MonthSum + (double)intensity * left) / Math.Max(1, log.MonthDays + left);
        return (StaffEffects.LoadGrowth(month) + (parts - 1) * StaffEffects.LoadGrowth(intensity)) / parts;
    }

    /// <summary>H863: the ability points this week brings (or costs) your whole squad by July 1, against a balanced week, and who gains or loses the most.</summary>
    public (double Points, Player? Most) PracticeWorth()
    {
        double sum = 0, top = 0; Player? most = null;
        foreach (var p in HumanTeam.Roster)
        {
            double d = Projection(p).Change - Projection(p, PracticeLoad.Normal).Change;
            // A college projection is the year's total by the share of the year left, so the months ahead are in it twice.
            if (InCollege && p.Growth is { Done: < 1 } year) d /= 1 - year.Done;
            sum += d;
            if (Math.Abs(d) > top) (top, most) = (Math.Abs(d), p);
        }
        return (sum, most);
    }

    /// <summary>The July 1 a player's growth is heading for. Once the summer has begun this year's is paid, so it is the
    /// next one (a summer held by your nation's tournament already has the new season's year).</summary>
    public DateOnly GrowthSummer => new(League.Season + (StaffSummerDone ? 2 : 1), 7, 1);

    /// <summary>What he has gained since the season began (0 in the summer and for a man who isn't growing).</summary>
    public static int GrownThisSeason(Player p) => p.Growth?.Grown ?? 0;
}
