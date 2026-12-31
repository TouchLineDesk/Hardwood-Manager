using Hardwood.Core.International;

namespace Hardwood.Core.Season;

/// <summary>
/// N6b (run 433, <c>claude/national-team-manager-plan.md</c>): applying for an open national job, not only waiting for October's
/// calls. Every national year (from Oct 15 to the next Oct 14) a handful of federations are looking for a head coach
/// (<see cref="NationalJob.Vacancies"/>). A coach without a national team may apply to up to <see cref="NationalJob.MaxApplications"/>
/// of them a year; each federation answers a week later. One that would call a coach of your reputation (or a few places above:
/// you showed you want it) says yes, and its job is offered to you on the International page as an ordinary offer; a stretch
/// further up is a coin the federation tosses on its own hash; anything higher says no, with the reason. Nothing here draws from a
/// shared stream.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>N6b: one open national job, as the International page lists it.</summary>
    /// <param name="Status">"" (you may apply), or why you can't: "Applied Dec 2 · answer Dec 9", "Turned you down", "Offered".</param>
    public sealed record NationalVacancy(string Code, string Name, int Rank, string Chance, string Status, bool CanApply);

    /// <summary>N6b: the national year a day falls in (it starts on Oct 15, the day the federations call).
    /// H799 (bug run B8): a career starts on Oct 14, so its first day counts as the new year: three applications sent that day were gone the next.</summary>
    public static int NationalYearOf(DateOnly day) => Math.Max(Persistence.SaveCard.FirstSeason, day >= NationalJob.OfferDate(day.Year) ? day.Year : day.Year - 1);

    /// <summary>
    /// N6b: this national year's open jobs, best ranked first, each with your chance and whether you can apply. Empty while you
    /// coach a nation (step down first). Reads only.
    /// </summary>
    public IReadOnlyList<NationalVacancy> NationalVacancies(IReadOnlyList<NationalTeam>? ranked = null)
    {
        var job = NationalJobState;
        if (job.Code != null) return Array.Empty<NationalVacancy>();
        ranked ??= NationalTeams.Ranked(this);
        int year = NationalYearOf(Today);
        string? sackedBy = job.Past.LastOrDefault(p => p.Sacked && NationalYearOf(p.To) == year)?.Code;
        var apps = (job.Applications ?? new()).Where(a => NationalYearOf(a.Sent) == year).ToList();
        // The year's jobs as fixed on its first day (review: the ranking moves after every window); a nation you applied to
        // stays listed with its answer even if it isn't among them.
        var codes = job.OpenYear == year && job.OpenJobs != null ? job.OpenJobs
            : NationalJob.Vacancies(ranked, Seed, year, sackedBy).Select(t => t.Nation.Code).ToList();
        var open = codes.Concat(apps.Select(a => a.Code)).Distinct()
            .Select(c => ranked.FirstOrDefault(t => t.Nation.Code == c && t.Rank > 0)).OfType<NationalTeam>().OrderBy(t => t.Rank).ToList();
        int used = apps.Count;
        int best = NationalJob.BestRankFor(Coach.Reputation);
        var list = new List<NationalVacancy>();
        foreach (var t in open)
        {
            var app = apps.FirstOrDefault(a => a.Code == t.Nation.Code);
            string chance = NationalJob.ApplyChance(t.Rank, best) switch { >= 1.0 => "Good", > 0 => "Long shot", _ => "No chance" };
            string status = app == null ? ""
                : app.Answer == null ? $"Applied {app.Sent:MMM d} · answer by {app.ReplyOn:MMM d}"
                : app.Answer == true ? (job.Offers.Any(o => o.Code == app.Code) ? "They want you: answer their offer" : "They wanted you")
                : app.Withdrawn ? "Withdrawn: you took another job" : "Turned you down";
            bool can = app == null && used < NationalJob.MaxApplications && job.Offers.All(o => o.Code != t.Nation.Code);
            // H589 (run 444): a job out of reach is greyed with the reason, not an Apply that can only be turned down.
            if (app == null && chance == "No chance")
            {
                can = false;
                status = $"Out of reach: your reputation gets answers from nations ranked about No. {Math.Max(1, best - 2 * NationalJob.ApplyReach)} and below";
            }
            else if (app == null && used >= NationalJob.MaxApplications) status = $"{NationalJob.MaxApplications} applications a year: you've sent them all";
            else if (app == null && job.Offers.Any(o => o.Code == t.Nation.Code)) status = "They've already offered you the job";
            list.Add(new NationalVacancy(t.Nation.Code, t.Name, t.Rank, chance, status, can));
        }
        return list;
    }

    /// <summary>N6b: apply for an open national job. False when you coach a nation, the job isn't open this year, you've applied
    /// there already or used this year's applications.</summary>
    public bool ApplyForNationalJob(string code)
    {
        var job = NationalJobState;
        var v = NationalVacancies().FirstOrDefault(x => x.Code == code);
        if (v is not { CanApply: true }) return false;
        (job.Applications ??= new()).Add(new NationalApplication(v.Code, v.Name, v.Rank, Today, Today.AddDays(NationalJob.ReplyDays)));
        return true;
    }

    /// <summary>N6b: the federations you applied to answer on their day (run from <see cref="NationalJobDay"/>; no shared draw).</summary>
    private void NationalApplicationsDay()
    {
        var job = NationalJobState;
        if (job.Applications is not { Count: > 0 } apps) return;
        // Last year's applications are forgotten once a new national year starts.
        int year = NationalYearOf(Today);
        apps.RemoveAll(a => NationalYearOf(a.Sent) < year && a.Answer != null);
        for (int i = 0; i < apps.Count; i++)
        {
            var a = apps[i];
            if (a.Answer != null || a.ReplyOn > Today) continue;
            if (job.Code != null) { apps[i] = a with { Answer = false, Withdrawn = true }; continue; } // you took another nation meanwhile
            int best = NationalJob.BestRankFor(Coach.Reputation);
            bool yes = NationalJob.Accepts(a.Rank, best, Seed, a.Code, year);
            apps[i] = a with { Answer = yes };
            if (yes)
            {
                if (job.Offers.Any(o => o.Code == a.Code)) continue; // review: October already offered it (no second message)
                job.Offers.Add(new NationalOffer(a.Code, a.Name, a.Rank, Today, Today.AddDays(NationalJob.OfferDays)));
                Post($"{a.Name} want you as head coach",
                    $"{a.Name} (No. {a.Rank} in the world) answered your application: the job is yours if you want it, alongside "
                    + (Employed ? $"your job at {HumanTeam.TheFullName}" : "whatever club job comes next")
                    + $". Accept or decline on the International page by {Today.AddDays(NationalJob.OfferDays):MMM d}.", "World");
            }
            else
            {
                // Review: a lost coin (a long shot) went to another candidate; beyond the reach, the reputation is the reason.
                string why = NationalJob.ApplyChance(a.Rank, best) > 0
                    ? "they went with another candidate"
                    : $"they want a coach with more of a name: at your reputation ({Coach.Reputation:0}/100) federations ranked about {Ordinal(Math.Max(1, best - NationalJob.ApplyReach))} and below would take you";
                Post($"{a.Name} went another way", $"{a.Name} (No. {a.Rank} in the world) thanked you for applying: {why}.", "World");
            }
        }
        if (apps.Count == 0) job.Applications = null;
    }
}
