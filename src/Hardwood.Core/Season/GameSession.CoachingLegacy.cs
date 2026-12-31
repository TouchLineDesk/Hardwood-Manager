using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// Slice 10 of the revised launch plan (#1164, run 201): your coaching legacy. Your college seasons are kept in a book
/// (<see cref="CollegeWorld.MyCareer"/>), milestones are told once, your assistants can leave for head jobs (your coaching
/// tree), and a coach who leaves a program after a long, winning spell, you included, joins its Hall of Fame. No random draw.
/// </summary>
public sealed partial class GameSession
{
    /// <summary>Your college coaching book (empty outside college).</summary>
    public CoachBook MyCoachBook => World.College?.MyCareer ?? new CoachBook();

    /// <summary>You coach your program's current season (review of PR #270: not when you were hired for next season, whose
    /// program's season so far isn't yours).</summary>
    public bool CoachingThisCollegeSeason => Employed && InCollege && Job.HiredSeason <= League.Season;

    /// <summary>The season you just finished, counted on the day it's reviewed (before a sacking, so a fired coach's last
    /// season counts too), or the part of it you coached when you leave before then (a sacking, a resignation, a move).</summary>
    private void RecordMyCollegeSeason()
    {
        if (!CoachingThisCollegeSeason || World.College is not { } cw) return;
        var book = cw.MyCareer;
        if (book.Seasons.Any(x => x.Year == League.Season)) return;
        var all = MyRecord;
        if (all.Wins + all.Losses == 0) return;
        var ran = YourPlanNow();   // career ties step 6: what you ran, for the players and assistants who learned it
        book.Seasons.Add(new CoachSeason
        {
            Year = League.Season, ProgramId = HumanTeam.Id, Program = HumanTeam.FullName, Wins = all.Wins, Losses = all.Losses,
            Seed = cw.SeedOf(HumanTeam.Id), Reached = cw.MadnessReached(HumanTeam.Id),
            System = ran?.System, Scheme = ran?.Scheme,
        });
        ReportMilestones();
    }

    /// <summary>Tells any milestone your career has reached and not yet told: career wins (this season's games count as
    /// they're played), your first NCAA bid, win, Final Four and title, seasons coached and the first branch of your tree.</summary>
    private void ReportMilestones(string? told = null)
    {
        if (!Employed || !InCollege || World.College is not { } cw) return;
        var book = cw.MyCareer;
        // A save from before the book (v0.189.0) doesn't hold your whole career, so its "firsts" would be wrong (review of PR #270).
        if (book.Partial) return;
        bool counted = book.Seasons.Any(x => x.Year == League.Season) || !CoachingThisCollegeSeason;
        int wins = book.Wins + (counted ? 0 : MyRecord.Wins);
        int reached = counted ? -1 : cw.MadnessReached(HumanTeam.Id);
        foreach (var (key, title, body) in CoachingLegacy.Reached(book, Coach.Name, HumanTeam.FullName, wins, book.Seasons.Count, reached, book.Bids).ToList())
        {
            if (book.Has(key)) continue;
            book.Milestones.Add(new CoachMilestone { Key = key, Date = Today, Text = title });
            if (key != told) Post(title, body, "Board");   // H1031 (run B7): the letter about his new job has just said it
            // H657 (run 486): the world's line said the same thing again on the same day ("Alex Morgan: his first NCAA
            // tournament"); your own milestone is told once, in your message. Hall of Fame and tree news stay world news.
        }
    }

    /// <summary>H606 (bug run B11): the field is picked, and the champion settled, after your program's last game is recorded, so "Your first NCAA
    /// tournament" waited for its next game and "Your first national title" for the review.</summary>
    private void MarchFirstsDay()
    {
        if (CoachingThisCollegeSeason && World.College is { Season.Selected: true } cw && cw.Season.Seeds.ContainsKey(HumanTeam.Id)) ReportMilestones();
    }

    /// <summary>Your assistant who takes a computer program's head job this spring, if one is ready (see
    /// <see cref="CoachingLegacy.AssistantReady"/>): never a bigger job than yours, and never a name already on a bench.</summary>
    private Staff? TreeHire(CollegeWorld cw, Team job, int year, HashSet<string> benches)
    {
        if (!Employed || !InCollege || job.Id == HumanTeam.Id || !IsCollegeProgram(HumanTeam)) return null;
        if (CarouselSize(job) > CarouselSize(HumanTeam)) return null;
        int here = cw.MyCareer.Seasons.Count(x => x.ProgramId == HumanTeam.Id);
        return HumanTeam.Staff.Where(x => x.Role == StaffRole.AssistantCoach && !benches.Contains(x.Name))
            .OrderByDescending(x => x.Coaching).ThenBy(x => x.Id)
            .FirstOrDefault(x => CoachingLegacy.AssistantReady(x, year, here));
    }

    /// <summary>The spring's coaching legacy news: coaches into their programs' Halls of Fame, and your assistant's new job.</summary>
    internal void PostCoachingLegacy(CollegeWorld cw, List<(Team Program, LegacyInductee Who)> hall, TreeBranch? branch)
    {
        bool mine = Employed && InCollege;
        foreach (var (t, who) in hall)
        {
            string body = $"{who.Name} joins the {t.FullName} Hall of Fame as a head coach ({who.Years}): {who.Line}.";
            // H919: your own plaque, years after a program let you go, is told to you wherever you work.
            // H1031 (run B6): yours, and one in your own program's Hall, are told in their letter; the headline said it again the next day.
            if (who.Name == Coach.Name && who.PlayerId == 0) { Post($"Into the {t.FullName} Hall of Fame", $"{t.FullName}, one of your old programs, put you in their Hall of Fame: {who.Line}.", "Board"); continue; }
            if (mine && t.Id == HumanTeam.Id) Post($"{who.Name} joins your program's Hall of Fame", body + " His plaque is on the Team page's Legacy tab.", "League");
            else cw.News.Add(($"{t.FullName}: {who.Name} into the Hall of Fame", body));
        }
        if (branch != null && mine)
        {
            int n = cw.MyCareer.Tree.Count;
            string body = $"{branch.Name} leaves your staff to become the head coach at {branch.Program}. "
                + (n == 1 ? "He's the first branch of your coaching tree." : $"He's the {RivalCoaches.Ordinal(n)} branch of your coaching tree.")
                + " His place on your staff is open: hire a new assistant coach on the Staff page.";
            Post($"Your assistant {branch.Name} takes the {branch.Program} job", body, "Board");
        }
        ReportMilestones(branch != null && mine ? "tree-1" : null);
    }

    /// <summary>You leave a college program: after a long, winning spell there you join its Hall of Fame (the coaches' rule),
    /// <see cref="CoachingLegacy.LetGoWait"/> years later (H919, H974).</summary>
    private void InductMe(Team club)
    {
        if (World.College is not { } cw || !IsCollegeProgram(club)) return;
        // Leaving before the review (sacked or resigning mid-season, or moving on before it): the season you coached counts.
        if (Employed && club == HumanTeam) RecordMyCollegeSeason();
        var here = cw.MyCareer.Seasons.Where(x => x.ProgramId == club.Id).ToList();
        if (here.Count == 0) return;
        int w = here.Sum(x => x.Wins), l = here.Sum(x => x.Losses), bids = here.Count(x => x.Seed > 0), titles = here.Count(x => x.Reached >= 7);
        // H974 (run 578): sacked, resigned or gone to a bigger job, he waits: nobody honours a coach the week he walks out. (A career has no retiring.)
        cw.InductCoach(club.Id, Coach.Name, here.Min(x => x.Year), here.Max(x => x.Year), here.Count, w, l, bids, titles, here.Max(x => x.Year) + 1, letGo: true);
    }
}
