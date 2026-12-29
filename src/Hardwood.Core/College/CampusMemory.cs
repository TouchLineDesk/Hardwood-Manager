using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.College;

/// <summary>A plaque in the walk: a graduate who turned pro, the summer he left and where he is now.</summary>
/// <param name="Top">In the top league now.</param>
public sealed record CampusPlaque(Player Player, int Class, string Now, bool Top);

/// <summary>
/// Visual run V16 (`danny-campus-extras-dec24`, 3): what a campus remembers, read from the save's own history: the program's Hall of Fame (<see cref="ProgramLegacy.Hall"/>) and the graduates who turned pro. At the program you coach the walk is for the
/// men who played for you; anyone else's is for every graduate of this career. Read only: no random draw, nothing saved.
/// </summary>
/// <param name="Hall">Its members, the greatest first.</param>
/// <param name="Walk">The plaques, the first graduates first.</param>
/// <param name="Before">Graduates in the top league now who have no plaque: they left before you came, or before this career.</param>
public sealed record CampusMemory(IReadOnlyList<LegacyInductee> Hall, IReadOnlyList<CampusPlaque> Walk, IReadOnlyList<CampusPlaque> Before)
{
    public static readonly CampusMemory None = new(Array.Empty<LegacyInductee>(), Array.Empty<CampusPlaque>(), Array.Empty<CampusPlaque>());

    /// <summary>He has had a professional club: he is at one, was drafted, has played in the top league, or was still playing for a living at 28 (<see cref="GameSession.ProRecordOf"/> tells a career's end from a graduate no club wanted the same way).</summary>
    internal static bool TurnedPro(AlumnusLine a, CareerTotals? career, DateOnly today) => a.Player.Draft != null || career is { Games: > 0 } || (a.Retired ? a.Player.Age(today) >= 28 : a.Player.TeamId != null);

    public static CampusMemory Of(GameSession s, Team t)
    {
        var c = s.World.College!; bool mine = s.Employed && s.InCollege && t == s.HumanTeam;
        var hall = c.LegacyOf(t.Id).Hall.OrderByDescending(h => h.Score).ThenBy(h => h.Class).ThenBy(h => h.Name, StringComparer.Ordinal).ToList();
        var walk = new List<CampusPlaque>(); var before = new List<CampusPlaque>();
        foreach (var a in s.ProRecordOf(t).Lines.Where(a => TurnedPro(a, s.League.Careers.GetValueOrDefault(a.Player.Id), s.Today)))
        {
            var p = new CampusPlaque(a.Player, a.Class, a.Club, a.TopLeague);
            if (a.Class > 0 && (!mine || s.PlayedForYou(a.Player)?.ProgramId == t.Id)) walk.Add(p); else if (a.TopLeague) before.Add(p);
        }
        return new(hall, walk.OrderBy(p => p.Class).ThenBy(p => p.Player.Id).ToList(), before);
    }

    /// <summary>As it stood on a day gone by: the classes inducted by the tournament of <paramref name="march"/>, and those who had left for the pros.</summary>
    internal CampusMemory On(DateOnly day, int march) => new(Hall.Where(h => h.Class <= march).ToList(), Walk.Where(p => new DateOnly(p.Class, 7, 1) <= day).ToList(), Array.Empty<CampusPlaque>());

    /// <summary>The names a court or the practice gym can be given: the Hall's members, and you once you have coached there as long as the Hall asks of a coach (<see cref="CoachingLegacy.HallSeasons"/> finished seasons).</summary>
    public static IReadOnlyList<string> Honourable(GameSession s, Team t)
    {
        var x = Of(s, t).Hall.Select(h => h.Name).ToList(); int here = s.World.College!.MyCareer.Seasons.Count(y => y.ProgramId == t.Id);
        if (here >= CoachingLegacy.HallSeasons && s.Employed && t == s.HumanTeam) x.Add(s.Coach.Name);
        return x.Distinct(StringComparer.Ordinal).ToList();
    }
}

public sealed partial class CollegeWorld
{
    /// <summary>The name its coach has given the court ("Keith Craig Court") or the practice gym ("Keith Craig Center"), or null.</summary>
    public static string? GivenCourt(Team program) => program.Money.Program.Look is { Court.Length: > 0 } look ? $"{look.Court} Court" : null;
    public static string? GivenGym(Team program) => program.Money.Program.Look is { Gym.Length: > 0 } look ? $"{look.Gym} Center" : null;
}
