namespace Hardwood.Core.Model;

/// <summary>Run 286 (Danny's Dec 1 note `-staff-training`, slice S1): the staff grouped the way FM21's Staff Overview groups
/// them, one panel per department.</summary>
public enum StaffDepartment { Coaching, Performance, Scouting }

/// <summary>One post in a department: the role, how many the club pays for, and who holds it (null = empty).</summary>
public sealed record DepartmentPost(StaffRole Role, int Allowed, Staff? Holder);

/// <summary>
/// A department as the Staff Overview shows it: its posts, its quality (the average key rating of its posts, an empty post
/// counting 0) and where that ranks among the clubs in your league that have a staff (null when fewer than three do).
/// </summary>
public sealed record DepartmentReport(StaffDepartment Department, IReadOnlyList<DepartmentPost> Posts, double Quality,
    double? LeagueBest, string? BestClub, double? LeagueAverage, int Rank, int Of)
{
    public int Filled => Posts.Count(p => p.Holder != null);
    public int Allowed => Posts.Sum(p => p.Allowed);
}

public static class StaffDepartments
{
    /// <summary>Every club pays for one of each role (the game has no second assistant yet; slice S5 is the proposal).</summary>
    public const int PostsPerRole = 1;

    public static StaffRole[] RolesOf(StaffDepartment d) => d switch
    {
        StaffDepartment.Coaching => new[] { StaffRole.AssistantCoach },
        StaffDepartment.Performance => new[] { StaffRole.DevelopmentCoach, StaffRole.StrengthCoach, StaffRole.Physio },
        _ => new[] { StaffRole.Scout },
    };

    public static StaffDepartment Of(StaffRole r) => Enum.GetValues<StaffDepartment>().First(d => RolesOf(d).Contains(r));

    public static string Name(StaffDepartment d, bool college = false) => d switch
    {
        StaffDepartment.Coaching => "Coaching",
        StaffDepartment.Performance => college ? "Player development & sports medicine" : "Player development & medical",
        _ => college ? "Recruiting" : "Scouting",
    };

    /// <summary>The average key rating of the department's posts (1-20; an empty post counts 0).</summary>
    public static double Quality(Team t, StaffDepartment d)
    {
        var roles = RolesOf(d);
        return roles.Average(r => (double)(t.Staff.FirstOrDefault(s => s.Role == r)?.KeyAttribute ?? 0));
    }

    /// <summary>The department for <paramref name="mine"/>, ranked against the clubs in <paramref name="league"/> that have a
    /// staff (clubs abroad and other college programs have none: the game rates them by their league's standard).</summary>
    public static DepartmentReport Report(Team mine, IEnumerable<Team> league, StaffDepartment d)
    {
        var posts = RolesOf(d).Select(r => new DepartmentPost(r, PostsPerRole, mine.Staff.FirstOrDefault(s => s.Role == r))).ToList();
        double q = Quality(mine, d);
        var rated = league.Where(t => t.Staff.Count > 0 || t == mine).Distinct().ToList();
        if (!rated.Contains(mine)) rated.Add(mine);
        if (rated.Count < 3) return new DepartmentReport(d, posts, q, null, null, null, 1, rated.Count);
        var scores = rated.Select(t => (t, q: Quality(t, d))).OrderByDescending(x => x.q).ThenBy(x => x.t.Id).ToList();
        var best = scores[0];
        int rank = 1 + scores.Count(x => x.q > q + 1e-9);
        return new DepartmentReport(d, posts, q, best.q, best.t.FullName, scores.Average(x => x.q), rank, scores.Count);
    }
}
