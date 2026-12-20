using Hardwood.Core.College;
using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>
/// N4 (run 495, the USA depth plan): a high-school prospect you coached on a national youth twelve thinks more of you when you
/// recruit him (a fair, capped edge: <see cref="CollegeWorld.CoachedEdge"/>), and the stories say so. Derived from the saved youth
/// records and your national spells (nothing new is saved, and nothing draws).
/// </summary>
public sealed partial class GameSession
{
    /// <summary>The nation you coached on <paramref name="day"/> (its FIBA code), or null: the job you hold now from the day you
    /// took it, else a finished spell that covers the day.</summary>
    public string? NationCoachedOn(DateOnly day)
    {
        var job = NationalJobState;
        if (job.Code != null && (job.Since ?? DateOnly.MaxValue) <= day) return job.Code;
        return job.Past.LastOrDefault(s => s.From <= day && day <= s.To)?.Code;
    }

    /// <summary>
    /// The nation whose youth twelve you coached at an event, or null. A youth event is played at the summer's jump with the twelve
    /// of whoever holds the job then (review, run 495), and every league's new season (the jump) starts after September 1, so the
    /// spell must cover both the final and September 1 of that year: a coach who stepped down in August didn't pick that twelve.
    /// </summary>
    public string? CoachOfYouthEvent(WorldCupRecord rec)
    {
        var final = FinalDay(rec);
        var jump = new DateOnly(rec.Year, 9, 1);
        return NationCoachedOn(final) is { } code && NationCoachedOn(final > jump ? final : jump) == code ? code : null;
    }

    /// <summary>
    /// Every player you coached on a youth twelve, by id: the youth events whose final came while you held that nation's job, and
    /// the players in that nation's twelve. Oldest event first, so the tie's line is the latest one.
    /// </summary>
    public Dictionary<int, CoachedYouthTie> CoachedYouthTies()
    {
        var map = new Dictionary<int, CoachedYouthTie>();
        var h = World.International;
        if (h.Coaching is not { } job || (job.Code == null && job.Past.Count == 0)) return map;
        foreach (var rec in h.YouthCups.Where(r => r.Final != null).OrderBy(r => r.Year).ThenBy(r => FinalDay(r)).ThenBy(r => r.Name, StringComparer.Ordinal))
        {
            if (CoachOfYouthEvent(rec) is not { } code || rec.Teams.FirstOrDefault(t => t.Code == code) is not { } team) continue;
            string placing = Placing(rec, code);
            bool medal = placing is "gold" or "silver" or "bronze";
            string line = $"{YouthPossessive(team.Name)} {rec.Short} twelve ({placing})";
            foreach (var id in team.Squad.Where(id => !YouthCups.IsAcademy(id)))
                map[id] = map.TryGetValue(id, out var t) ? new CoachedYouthTie(t.Events + 1, t.Medal || medal, line) : new CoachedYouthTie(1, medal, line);
        }
        return map;
    }

    /// <summary>"the USA's" / "Canada's" (a team name for a youth line).</summary>
    private static string YouthPossessive(string name) => Possessive(name is "USA" or "United States" ? "the USA"
        : name is "Netherlands" or "Philippines" or "Bahamas" or "Dominican Republic" or "Czech Republic" or "Central African Republic"
            or "United Kingdom" or "United Arab Emirates" or "Virgin Islands" or "Ivory Coast" ? "the " + name : name);

    /// <summary>N4: set the college world's youth ties (not saved). Run with the pro pitch: on load, a new job, the summer.</summary>
    public void RefreshCoachedYouth()
    {
        if (World.College is not { } c) return;
        c.CoachedYouth.Clear();
        foreach (var (id, tie) in CoachedYouthTies())
            if (c.Recruits.ContainsKey(id)) c.CoachedYouth[id] = tie; // only a prospect (or a past one) can be recruited
    }

    /// <summary>N4: the summer youth story's line for a college coach who coached prospects there: who, and what it's worth.</summary>
    private string CoachedProspectsLine(WorldCupRecord rec)
    {
        if (!Employed || !InCollege || World.College is not { } c || !c.Programs.Contains(HumanTeam)) return "";
        if (CoachOfYouthEvent(rec) is not { } code || rec.Teams.FirstOrDefault(t => t.Code == code) is not { } team) return "";
        var hs = c.Prospects.Select(p => p.Id).ToHashSet();
        var kids = team.Squad.Where(hs.Contains).Select(id => (P: AnyPlayer(id), R: c.Recruits[id])).Where(x => x.P != null)
            .OrderBy(x => x.R.ClassOf).ThenBy(x => x.R.Rank).ToList();
        if (kids.Count == 0) return "";
        string names = string.Join(", ", kids.Take(4).Select(x => $"{x.P!.Name} ({CollegeWorld.StarText(x.R.Stars)}, Class of {x.R.ClassOf})"))
            + (kids.Count > 4 ? $" and {kids.Count - 4} more" : "");
        bool committed = kids.All(x => x.R.CommittedTo != null);
        return $"You coached {kids.Count} high-school prospect{(kids.Count == 1 ? "" : "s")} on that twelve: {names}. "
            + (committed ? "They've all made their college choice already."
               : $"They know you now: when you recruit them, your program starts up to {CollegeWorld.MaxCoachedEdge:0} points ahead with each (it shows as \"coached him\" on Recruiting).");
    }
}
