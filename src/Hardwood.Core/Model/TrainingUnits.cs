using Hardwood.Core.Jobs;

namespace Hardwood.Core.Model;

/// <summary>
/// Staff F4 (run 312, Danny's `danny-staff-keep-going-dec3`: "then Training as FM's Overview / Calendar / Coaches"): FM's
/// Training · Coaches view in basketball words. The practice week's sessions fall into six units; each unit is run by the
/// coaches whose rating fits it (you, with one of your own coaching ratings, and the staff post that teaches it), shows a
/// star rating from those ratings, who leads it, and each coach's workload from this week's sessions.
/// <para>Presentation only (#1444): the game reads one training quality for every area (<see cref="StaffEffects.TrainingQuality"/>),
/// so a unit's stars say who teaches it, not a separate growth rate; the workload changes nothing.</para>
/// </summary>
public static class TrainingUnits
{
    public enum Unit { Shooting, BallSkills, Defence, TeamPlay, Conditioning, Medical }

    /// <summary>One coach in a unit: a staff post (null <see cref="Holder"/> = the post is empty) or you (<see cref="IsYou"/>).</summary>
    public sealed record Coach(StaffRole? Role, Staff? Holder, bool IsYou, string Name, string RatingName, int Rating)
    {
        public bool Vacant => !IsYou && Holder == null;
    }

    public sealed record Card(Unit Unit, string Name, string WorksOn, IReadOnlyList<PracticeSession> Sessions, IReadOnlyList<Coach> Coaches,
        Coach? Lead, double Stars, int SessionsThisWeek, double Load, string Workload, double LeadLoad);

    /// <summary>Per-coach weekly load (each session's load shared between the unit's coaches) at which the workload reads Average / Heavy.</summary>
    public const double AverageLoad = 4, HeavyLoad = 8;

    private static readonly (Unit U, string Name, string WorksOn, PracticeSession[] Sessions, StaffRole? Post, CoachAttr? Yours)[] Units =
    {
        (Unit.Shooting, "Shooting", "Shooting", new[] { PracticeSession.Shooting }, StaffRole.DevelopmentCoach, CoachAttr.Offence),
        (Unit.BallSkills, "Ball skills", "Ball-handling and passing", new[] { PracticeSession.Skills }, StaffRole.DevelopmentCoach, CoachAttr.Development),
        (Unit.Defence, "Defence", "Defence", new[] { PracticeSession.Defence }, StaffRole.AssistantCoach, CoachAttr.Defence),
        (Unit.TeamPlay, "Team play", "Reads, sets and game prep", new[] { PracticeSession.TeamOffence, PracticeSession.Film, PracticeSession.Walkthrough, PracticeSession.Scrimmage }, StaffRole.AssistantCoach, CoachAttr.Tactics),
        (Unit.Conditioning, "Conditioning", "Strength and conditioning", new[] { PracticeSession.Conditioning, PracticeSession.Weights }, StaffRole.StrengthCoach, null),
        (Unit.Medical, "Recovery", "Recovery and treatment", new[] { PracticeSession.Recovery }, StaffRole.Physio, null),
    };

    /// <summary>The six unit cards for a team's practice week. <paramref name="injured"/> counts as treatment work for the
    /// recovery unit (one load point each), since the ready weeks hold no recovery sessions.</summary>
    public static List<Card> For(Team team, Jobs.Coach? you, string yourName, IReadOnlyList<PracticeSession> week, int injured = 0, bool college = false)
    {
        // First pass: each coach's sessions and load across the week, shared within a unit.
        var raw = new List<(int I, List<Coach> Coaches, int Count, double Load)>();
        var loadOf = new Dictionary<string, double>();
        for (int i = 0; i < Units.Length; i++)
        {
            var u = Units[i];
            var coaches = new List<Coach>();
            if (u.Post is { } post)
            {
                var h = team.Staff.FirstOrDefault(s => s.Role == post);
                coaches.Add(new Coach(post, h, false, h?.Name ?? Staff.RoleName(post, college), RatingName(post), h == null ? 0 : Rating(h, post)));
            }
            if (u.Yours is { } a)
                // Team play is yours to lead (your system, your film); in the others the staff post's specialist leads.
                coaches.Insert(u.U == Unit.TeamPlay ? 0 : coaches.Count, new Coach(null, null, true, yourName, Jobs.Coach.Label(a), you?[a] ?? 10));
            int count = week.Count(s => u.Sessions.Contains(s));
            double load = week.Where(s => u.Sessions.Contains(s)).Sum(s => PracticeWeek.Of(s).Load);
            if (u.U == Unit.Medical) load += injured;   // treatment: the physio's work that the week doesn't show
            var working = coaches.Where(c => !c.Vacant).ToList();
            foreach (var c in working) loadOf[Key(c)] = loadOf.GetValueOrDefault(Key(c)) + (working.Count == 0 ? 0 : load / working.Count);
            raw.Add((i, coaches, count, load));
        }
        var cards = new List<Card>();
        foreach (var (i, coaches, count, load) in raw)
        {
            var u = Units[i];
            var working = coaches.Where(c => !c.Vacant).ToList();
            var lead = working.FirstOrDefault();   // the first working coach: the specialist (you in team play), else whoever is left
            // Review (run 312): an empty post counts 0 in the average, so firing a coach never raises a unit's stars.
            double stars = working.Count == 0 ? 0 : Math.Round(coaches.Average(c => c.Vacant ? 0 : c.Rating) / 4.0 * 2, MidpointRounding.AwayFromZero) / 2;
            double leadLoad = lead == null ? 0 : loadOf.GetValueOrDefault(Key(lead));
            cards.Add(new Card(u.U, u.Name, u.WorksOn, u.Sessions, coaches, lead, Math.Clamp(stars, 0, 5), count + (u.U == Unit.Medical ? injured : 0), load,
                lead == null ? "None" : WorkloadWord(leadLoad), leadLoad));
        }
        return cards;
    }

    /// <summary>Each working coach's weekly load (shared within each unit) and its word, you first.</summary>
    public static List<(Coach Coach, double Load, string Word)> Workloads(IReadOnlyList<Card> cards) =>
        cards.SelectMany(c => c.Coaches.Where(x => !x.Vacant).Select(x => (Card: c, Coach: x)))
            .GroupBy(x => Key(x.Coach))
            .Select(g =>
            {
                double l = g.Sum(x => x.Card.Load / Math.Max(1, x.Card.Coaches.Count(y => !y.Vacant)));
                return (g.First().Coach, l, WorkloadWord(l));
            })
            .OrderByDescending(x => x.Item1.IsYou).ToList();

    public static string WorkloadWord(double load) => load >= HeavyLoad ? "Heavy" : load >= AverageLoad ? "Average" : "Light";

    private static string Key(Coach c) => c.IsYou ? "you" : c.Role!.Value.ToString();

    private static string RatingName(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => "Coaching", StaffRole.DevelopmentCoach => "Development", StaffRole.StrengthCoach => "Fitness",
        StaffRole.Physio => "Medical", _ => "Scouting",
    };

    private static int Rating(Staff s, StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => s.Coaching, StaffRole.DevelopmentCoach => s.Development, StaffRole.StrengthCoach => s.Fitness,
        StaffRole.Physio => s.Medical, _ => s.Scouting,
    };
}
