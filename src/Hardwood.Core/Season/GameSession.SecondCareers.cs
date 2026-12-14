using Hardwood.Core.Model;
using Hardwood.Core.People;

namespace Hardwood.Core.Season;

/// <summary>W4 (run 243): former players get new jobs (staff posts and head coaches' benches), and the news when they do.</summary>
public sealed partial class GameSession
{
    /// <summary>Every retiree in the book and the job he took, if any.</summary>
    public SecondCareerBook SecondCareerBook => League.SecondCareers;

    /// <summary>How a retiree is one of yours: he played his last season for your club, or he's a graduate of your program.</summary>
    private string YoursText(Player p)
    {
        if (!Employed) return "";
        if (HumanTeamHad(p)) return "he played his last season for you";
        if (InCollege && World.College?.Alumni.TryGetValue(p.Id, out var a) == true && a.ProgramId == HumanTeam.Id)
            return $"{ProgramArticle(HumanTeam.FullName)} {HumanTeam.FullName} graduate";   // H576 (run 432): "an Arizona State … graduate"
        return "";
    }

    /// <summary>
    /// The summer's step (once a summer, just after the offseason begins and the market's new staff candidates are drawn):
    /// the summer's retirees join the book, and up to three of the new candidates take a former player's name.
    /// <paramref name="firstNewStaffId"/> is the first staff id the summer drew.
    /// </summary>
    private void SecondCareersSummer(int summer, int firstNewStaffId)
    {
        var book = League.SecondCareers;
        if (book.Summers.Contains(summer)) return;
        book.Summers.Add(summer);
        KeepLeansOf(SecondCareers.Enrol(League, book, summer, YoursText, TeamNameOf));   // career ties step 6
        var fresh = League.FreeStaff.Where(s => s.Id >= firstNewStaffId).ToList();
        SecondCareers.ToStaff(League, book, fresh, Today, RetiredPlayer);
    }

    private Player? RetiredPlayer(int id) => League.Retired.FirstOrDefault(p => p.Id == id);

    /// <summary>A head coach's bench about to go to <paramref name="drawn"/>: a former player's name instead, when one is
    /// waiting and the hash says so (no random draw). <paramref name="taken"/> is every name already on a bench.</summary>
    private string BenchName(string drawn, Func<string, bool> taken) =>
        SecondCareers.ForBench(League, League.SecondCareers, drawn, Seed, Today, RetiredPlayer, taken)?.Name ?? drawn;

    /// <summary>A college program (its staff goes by college titles), whoever you coach.</summary>
    private bool IsCollegeClub(int teamId) => World.College?.Program(teamId) != null;

    /// <summary>The former player behind a staff member, or null.</summary>
    public SecondCareer? FormerPlayerOf(Staff st) => League.SecondCareers.OfStaff(st.Id);

    /// <summary>The line on a retired player's page: what he does now.</summary>
    public string? SecondCareerLine(Player p)
    {
        if (League.SecondCareers.Of(p.Id) is not { Job: { } job } sc) return null;
        if (job == "staff" && sc.StaffId is { } sid && StaffAnywhere(sid) is { } st)
            return st.TeamId is { } tid && FindTeam(tid) is { } t
                ? $"After playing: {Staff.RoleWords(st.Role, IsCollegeClub(tid))} with {(Employed && t == HumanTeam ? "you" : t.TheFullName)} (from {sc.JobYear})."
                : $"After playing: on the staff market as {Hardwood.Core.Presentation.Articles.With(Staff.RoleWords(st.Role, CollegeWords))}.";
        if ((job == "head coach" || job == "staff" && sc.StaffId is { } g && StaffAnywhere(g) == null) && BenchOf(sc.Name) is { } bench)
            return $"After playing: head coach of {bench.TheFullName} (from {sc.JobYear}).";
        return null;
    }

    private Staff? StaffAnywhere(int id) =>
        League.Teams.SelectMany(t => t.Staff).Concat(HumanTeam?.Staff ?? Enumerable.Empty<Staff>()).Concat(League.FreeStaff)
            .FirstOrDefault(s => s.Id == id); // your staff too, at a college program or a club abroad (review)

    /// <summary>The team whose bench carries this name (college, the league or abroad), or null.</summary>
    private Team? BenchOf(string name) =>
        League.Teams.FirstOrDefault(t => t.CoachName == name) ?? World.Clubs.FirstOrDefault(t => t.CoachName == name)
        ?? World.College?.Programs.FirstOrDefault(t => t.CoachName == name);

    /// <summary>
    /// At the start of the season: one message naming the former players who took a job over the year (yours first, then
    /// the best careers, at most <see cref="SecondCareerNewsMax"/> others), and any of yours waiting on the staff market.
    /// A bench name held for a job that never came (an offer you took) goes back to the book.
    /// </summary>
    private void SecondCareerNews()
    {
        var book = League.SecondCareers;
        if (book.People.Count == 0) return;
        var mine = new List<string>();
        var others = new List<(double Score, string Line)>();
        foreach (var sc in book.People.Where(x => x.Job != null))
        {
            // Your assistant who took a head coach's bench (the coaching tree) is a head coach now (review).
            if (sc.Job == "staff" && sc.StaffId is { } gone && StaffAnywhere(gone) == null && BenchOf(sc.Name) != null)
            { sc.Job = "head coach"; sc.Role = "Head coach"; sc.JobYear = Today.Year; sc.ToldTeamId = null; }
            string who = SecondCareers.Who(sc);
            double score = League.Careers.TryGetValue(sc.PlayerId, out var c) ? c.HallScore : 0;
            if (sc.Job == "staff" && sc.StaffId is { } sid && StaffAnywhere(sid) is { } st)
            {
                string role = Staff.RoleWords(st.Role, CollegeWords);
                if (st.TeamId is { } tid && tid != sc.ToldTeamId && FindTeam(tid) is { } t)
                {
                    // H251 (run 248): the title is the club's, not your world's (an NBA staff has a head scout, not a
                    // recruiting coordinator, even while you coach in college).
                    role = Staff.RoleWords(st.Role, IsCollegeClub(tid));
                    sc.ToldTeamId = tid;
                    bool ours = Employed && t == HumanTeam;
                    string line = ours ? $"{who} joins your staff as {Article(role)} {role}." : $"{who} joins {t.TheFullName} as {Article(role)} {role}.";
                    if (ours || sc.IsYours) mine.Add(line); else others.Add((score, line));
                }
                else if (st.TeamId == null && sc.IsYours && !sc.ToldOnMarket && Employed)
                {
                    sc.ToldOnMarket = true;
                    mine.Add($"{who} wants to coach: he's on the staff market as {Article(role)} {role} (Staff & Training).");
                }
            }
            else if (sc.Job == "head coach" && sc.ToldTeamId == null)
            {
                if (BenchOf(sc.Name) is { } bench)
                {
                    sc.ToldTeamId = bench.Id;
                    string line = $"{who} is the new head coach of {(Employed && bench == HumanTeam ? "your " + (InCollege ? "program" : "club") : bench.TheFullName)}.";
                    if (sc.IsYours) mine.Add(line); else others.Add((score, line));
                }
                else if (!Job.Vacancies.Any(v => v.NextCoach == sc.Name)) { sc.Job = null; sc.Role = ""; } // never took the bench
            }
        }
        var lines = mine.Concat(others.OrderByDescending(x => x.Score).Take(SecondCareerNewsMax).Select(x => x.Line)).ToList();
        if (lines.Count == 0) return;
        Post("Former players in new jobs", string.Join("\n\n", lines), "News");
    }

    public const int SecondCareerNewsMax = 5;

    /// <summary>H576 (run 432, review): "an Arizona State", but "a UCLA", "a UConn", "a Utah" (a program's "U" says "you").</summary>
    internal static string ProgramArticle(string name) => name.StartsWith('U') ? "a" : Article(name);

    private static string Article(string word) => word.Length > 0 && "aeiou".Contains(char.ToLowerInvariant(word[0])) ? "an" : "a";
}
