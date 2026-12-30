using Hardwood.Core.International;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

public sealed partial class GameSession
{
    /// <summary>
    /// Youth pipeline part 2 (run 431; Danny's queue: "a monthly scouting report on your nation's pool (club form, injuries, a
    /// newly eligible prospect)"). On the first of each month a national coach gets one message: his twelve's fitness and who is
    /// hurt, who is in form at his club, and the youth pool (its best prospect, and the best who came of youth age this month).
    /// Read-only: no draws, nothing written but the message. H967 (run B2): only in the five weeks before a window, and on June 1 before
    /// a summer tournament; every first of the month told him the same three men again, in May and June of a season that was over.
    /// </summary>
    private void NationalScoutingDay()
    {
        if (Today.Day != 1 || NationalJobState.Code is not { } code || !NationalGamesSoon(code)) return;
        if (NationalScoutingReport(code, Today) is not { } body) return;
        Post($"{NationalJobState.Name} scouting report: {Today:MMMM yyyy}", body, "World");
    }

    /// <summary>H967: a qualifying window or the Olympic qualifiers start within five weeks; or it is June 1 and a tournament of his zone is this
    /// summer's (the clubs' summer moves in steps, so there is no first of July or August to tell him on).</summary>
    internal bool NationalGamesSoon(string code)
    {
        var zone = NationalTeams.ByCode(code)?.Zone;
        return FibaCalendar.From(Today, 1).Any(e => e.Start > Today && (e.Kind switch
        {
            FibaEventKind.Window or FibaEventKind.OlympicQualifying => e.Start <= Today.AddDays(35),
            FibaEventKind.WorldCup or FibaEventKind.Olympics => Today.Month == 6 && e.Start.Year == Today.Year,
            FibaEventKind.Continental => Today.Month == 6 && e.Start.Year == Today.Year
                && Continentals.Events.Any(c => c.Zone == zone && e.Name.StartsWith(c.Prefix, StringComparison.Ordinal)),
            _ => false,
        }));
    }

    /// <summary>The monthly report's body for <paramref name="code"/>'s pool on <paramref name="day"/>, or null when the nation has no team.</summary>
    public string? NationalScoutingReport(string code, DateOnly day)
    {
        // H1019 (run B4): before a qualifying window, the men the window can call: NBA clubs keep theirs, and a report on Durant and Brunson
        // said nothing about the twelve that played.
        bool window = FibaCalendar.From(day, 1).Where(e => e.Start > day && e.Start <= day.AddDays(35) && e.Kind is FibaEventKind.Window or FibaEventKind.OlympicQualifying)
            .OrderBy(e => e.Start).FirstOrDefault()?.Kind == FibaEventKind.Window;
        var teams = window ? NationalTeams.For(this, day, window: true, hurtToo: true) : NationalTeams.Build(this);
        if (teams.FirstOrDefault(t => t.Nation.Code == code) is not { } team) return null;
        var lines = new List<string>();
        var hurt = team.Squad.Where(x => x.Player.IsHurt(day)).ToList();
        lines.Add($"Your twelve{(window ? " for the window" : "")}: {team.Squad.Count - hurt.Count} of {team.Squad.Count} fit"
            + (hurt.Count == 0 ? "." : ". Hurt: " + string.Join(", ", hurt.Select(x => $"{x.Player.Name} ({ClubWord(x)}, back {x.Player.Injury!.ReturnDate:MMM d})")) + "."));
        // Club form only while the season is on (in the summer the lines are last season's).
        var form = Phase == SessionPhase.Offseason || day.Month is >= 5 and <= 9 ? new() : team.Pool.Take(24).Select(x => (x, Line: FormOf(x.Player))).Where(f => f.Line.G >= 5).OrderByDescending(f => f.Line.Ppg).Take(3).ToList();
        if (form.Count > 0)
            lines.Add("In form: " + string.Join(", ", form.Select(f => $"{f.x.Player.Name} ({ClubWord(f.x)}) {f.Line.Ppg:0.0} points a game")) + ".");
        // The youth pool: the nation's best under-19, and the best who turned fifteen (the youth pools' floor) in the month just gone.
        var youth = YouthCups.Entries(this, day, 19).Where(e => NationalTeams.NationOf(e.P.Nationality)?.Code == code && e.P.Age(day) >= YouthCups.MinAge)
            .OrderByDescending(e => e.P.CurrentAbility).ThenBy(e => e.P.Id).ToList();
        if (youth.Count > 0)
        {
            var best = youth[0];
            lines.Add($"Youth pool: {youth.Count:N0} under-19s. The best: {YouthWord(best.P, best.Club, best.College)}.");
            var month = day.AddMonths(-1);
            if (youth.FirstOrDefault(e => e.P.Age(day) == YouthCups.MinAge && e.P.Age(month) < YouthCups.MinAge) is { P: not null } fresh && fresh.P != best.P)
                lines.Add($"Newly eligible: {YouthWord(fresh.P, fresh.Club, fresh.College)}, turned fifteen in {month:MMMM}.");
        }
        return string.Join("\n\n", lines);
    }

    private static string ClubWord(NationalPick x) => x.Club?.FullName ?? "free agent";

    /// <summary>"Jalen Price (PG, ability 92, a 5-star at Oak Hill Academy, Class of 2029)" / "(SF, ability 104, Duke Blue Devils)".</summary>
    private string YouthWord(Player p, Team? club, bool college)
    {
        string where = club != null ? club.FullName
            : World.College?.RecruitOf(p) is { } r ? $"a {Hardwood.Core.College.CollegeWorld.StarText(r.Stars)} at {r.HighSchool}, Class of {r.ClassOf}"
            : "no club";
        return $"{p.Name} ({p.PrimaryPosition}, ability {p.CurrentAbility}, {where})";
    }

    /// <summary>His games and points this season, from whichever competitions he plays in.</summary>
    private (int G, double Ppg) FormOf(Player p)
    {
        if (Stats.TryGetValue(p.Id, out var cur) && cur.Games > 0) return (cur.Games, cur.Ppg);
        int g = 0, pts = 0;
        var sources = World.Playing.Select(c => c.Season.Stats).ToList();
        if (World.College is { } cw) sources.Add(cw.Season.Stats);
        foreach (var src in sources)
            if (src.TryGetValue(p.Id, out var l)) { g += l.G; pts += l.Pts; }
        return (g, g == 0 ? 0 : (double)pts / g);
    }
}
