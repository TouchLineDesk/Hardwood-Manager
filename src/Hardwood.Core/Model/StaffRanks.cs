namespace Hardwood.Core.Model;

/// <summary>Run 367 (`danny-staff-player-mockup-approved-dec5`): your staff against the league's, post by post. It replaced the
/// department panels of runs 286 and 301.</summary>
public static class StaffRanks
{
    /// <summary>A post's key rating (an empty post reads 0).</summary>
    public static int KeyOf(Team t, StaffRole r) => t.Staff.FirstOrDefault(s => s.Role == r)?.KeyAttribute ?? 0;

    /// <summary>Your post's key rating against the men the other clubs have in it (<see cref="RankOf"/>). A computer club's vacancy
    /// is left out: all summer their posts stand empty until the market refills them, and that mustn't flatter your coach.</summary>
    public static (double Average, int Rank, int Of)? Post(Team mine, IEnumerable<Team> league, StaffRole role) =>
        RankOf(mine, league.Where(t => t == mine || KeyOf(t, role) > 0), t => KeyOf(t, role), high: true);

    /// <summary>Any number a staff produces (training quality, the injury factor, scouting): the league's average and your place,
    /// level clubs sharing it. Null when fewer than three clubs have a staff (clubs abroad and other college programs have none:
    /// the game rates them by their league's standard).</summary>
    public static (double Average, int Rank, int Of)? RankOf(Team mine, IEnumerable<Team> league, Func<Team, double> value, bool high)
    {
        var rated = league.Where(t => t.Staff.Count > 0 || t == mine).Append(mine).Distinct().Select(value).ToList();
        if (rated.Count < 3) return null;
        double me = value(mine);
        return (rated.Average(), 1 + rated.Count(v => high ? v > me + 1e-9 : v < me - 1e-9), rated.Count);
    }
}
