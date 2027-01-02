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
        if (!Employed || Phase == SessionPhase.Offseason) return;
        var plan = HumanTeam.Training;
        if (!MyGamesDone) plan.Load = PracticeLoad.Add(plan.Load, League.Season, Today, plan.Intensity);
        else if (plan.Load is { } log && log.Season == League.Season) plan.Load = log.SeasonOver(Today);
    }

    /// <summary>H863: what practice does to the growth still to come this year, if the week stands at <paramref name="intensity"/>: the month under
    /// way is part done, and the months after the club's last game read the season's average (the regular season's end stands for it; a team still playing then practises on to the next growth day at least).</summary>
    public double PracticeAhead(int intensity)
    {
        if (Phase == SessionPhase.Offseason) return StaffEffects.LoadGrowth(intensity);
        var summer = GrowthSummer;
        var log = HumanTeam.Training.Load is { } own && own.Season == League.Season ? own : null;
        return MonthlyGrowth.PracticeAhead(log, intensity, Today, summer, MyGamesDone ? Today : InCollege ? new DateOnly(summer.Year, 3, 8) : new DateOnly(summer.Year, 4, 12), MyGamesDone);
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
