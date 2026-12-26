using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>
/// K74 B (run 437, critic review #34, Danny's pick in <c>danny-choices-dec14-evening</c>): your college players' milestones and
/// the conference honours, told without new messages (the news budget, <c>danny-safeguards-dec14</c>): both ride the next
/// results message as sections, and each milestone is kept as a story on his player page. Senior Night names each senior's
/// four years. No random draw.
/// <list type="bullet">
/// <item><b>First start:</b> a player whose first college game you coached, the first time he starts.</item>
/// <item><b>Career high:</b> a new best of <see cref="CareerHighFloor"/>+ points after <see cref="CareerHighAfterGames"/>
/// games (the first games only set the mark): "a career high" for those players, "his best for you" for a player whose earlier
/// college games you didn't coach.</item>
/// <item><b>1,000 points:</b> a player whose whole career at the program the record book counted, the game he passes it.</item>
/// </list>
/// </summary>
public sealed partial class GameSession
{
    public const int CareerHighFloor = 20, CareerHighAfterGames = 5, ThousandPoints = 1000;
    /// <summary>H843 (run 550): a man first seen within this many days of your first in the job has played every game of his for you.</summary>
    public const int FirstMonths = 120;

    /// <summary>The milestone stories' keys: kept on the player page, told in a results message, never a message of their own.</summary>
    public static readonly IReadOnlySet<string> MilestoneKeys = new HashSet<string> { "firststart", "careerhigh", "1000points" };

    /// <summary>After the day's games (<see cref="EndDay"/>): your program's box lines, read for milestones.</summary>
    private void CollegeMilestonesDay(List<GameResult> played)
    {
        if (!CoachingThisCollegeSeason || World.College is not { } c || Phase == SessionPhase.Offseason) return;
        if (c.Season.Year != CollegeWorld.SchoolYear(Today)) return;
        var me = HumanTeam;
        foreach (var r in played)
        {
            var box = r.Home.Team.Id == me.Id ? r.Home : r.Away.Team.Id == me.Id ? r.Away : null;
            if (box == null) continue;
            var opp = (ReferenceEquals(box, r.Home) ? r.Away : r.Home).Team;
            foreach (var l in box.Lines.Where(l => l.Seconds > 0).OrderBy(l => l.Player.Id).ToList())
                Milestones(c, l, opp);
        }
    }

    private void Milestones(CollegeWorld c, PlayerLine l, Team opp)
    {
        var p = l.Player;
        var book = c.Stories;
        if (!c.Season.Stats.TryGetValue(p.Id, out var st) || st.TeamId != HumanTeam.Id) return;
        var legacy = c.LegacyOf(HumanTeam.Id);
        var prior = legacy.Careers.FirstOrDefault(x => x.PlayerId == p.Id && !x.Done && x.Last < c.Season.Year);
        int priorG = prior?.G ?? 0, priorPts = prior?.Pts ?? 0;
        var origin = c.OriginOf(p.Id);
        // His first college game, coached by you: from here on every start and every point of his is seen.
        if (st.G == 1 && priorG == 0 && origin?.ClassOf == c.Season.Year && !book.Followed.Contains(p.Id)) book.Followed.Add(p.Id);
        bool followed = book.Followed.Contains(p.Id);
        string vs = opp.FullName;
        // Review (PR #518): the games of his the game has seen, and since when (an older save starts counting on its first load).
        int seen = book.SeenGames[p.Id] = book.SeenGames.GetValueOrDefault(p.Id) + 1;
        book.SeenSince.TryAdd(p.Id, Today);

        if (followed && l.Started && !book.Started.Contains(p.Id))
        {
            book.Started.Add(p.Id);
            Milestone(c, p, "firststart", $"{p.Name}: his first college start",
                $"{p.Name} made his first college start, against {vs}: {Count(l.Points, "point")}, {Count(l.Rebounds, "rebound")} and {Count(l.Assists, "assist")} in {Count((int)Math.Round(l.Minutes), "minute")}.");
        }
        // His best game: a career high when every college game of his was yours; otherwise his most since the game first saw
        // him play for you (the games before aren't known, so the message doesn't claim them).
        bool had = book.Highs.TryGetValue(p.Id, out int high);
        if (!had || l.Points > high)
        {
            book.Highs[p.Id] = l.Points;
            if (had && l.Points >= CareerHighFloor && (followed ? priorG + st.G : seen) > CareerHighAfterGames)
            {
                book.Told.RemoveAll(s => s.PlayerId == p.Id && s.Key == "careerhigh"); // one career high on his page: the latest
                string since = book.SeenSince[p.Id].ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
                // H843 (run 550): seen from your first months in the job, it is simply his best for you.
                bool allYours = Job.HiredOn != default && book.SeenSince[p.Id].DayNumber - Job.HiredOn.DayNumber <= FirstMonths;
                Milestone(c, p, "careerhigh", followed ? $"{p.Name}: a career-high {l.Points} points" : $"{p.Name}: {l.Points} points, his {(allYours ? "best for you" : $"most since {since}")}",
                    followed ? $"{p.Name} scored a career-high {l.Points} points against {vs} (his previous best was {high})."
                             : $"{p.Name} scored {l.Points} points against {vs}, his {(allYours ? "best for you" : $"most for you since {since}")} (his previous best was {high}).");
            }
        }
        // 1,000 points: only when the record book has counted every season he played here.
        int counting = legacy.FirstYear == 0 ? c.Season.Year : legacy.FirstYear;
        int total = priorPts + st.Pts;
        if (origin != null && origin.ClassOf >= counting && total >= ThousandPoints && total - l.Points < ThousandPoints)
            Milestone(c, p, "1000points", $"{p.Name}: 1,000 college points",
                $"{p.Name} passed 1,000 college points against {vs} ({l.Points} in the game): {total:N0} in {priorG + st.G} games for {HumanTeam.FullName}.");
    }

    private void Milestone(CollegeWorld c, Player p, string key, string title, string body)
    {
        if (key != "careerhigh" && c.Stories.Has(p.Id, key)) return;
        c.Stories.Told.Add(new PlayerStory
        {
            PlayerId = p.Id, TeamId = HumanTeam.Id, Key = key, Year = c.Season.Year, Date = Today, Title = title, Text = body,
            Posted = true, Pending = true,
        });
    }

    /// <summary>The results message's Milestones section ("" with none waiting); the milestones are then marked told.</summary>
    private string MilestoneSection()
    {
        if (World.College is not { } c) return "";
        var waiting = c.Stories.Told.Where(s => s.Pending).ToList();
        foreach (var s in waiting) s.Pending = false;
        var mine = waiting.Where(s => s.TeamId == HumanTeam.Id).OrderBy(s => s.Date).ThenBy(s => s.PlayerId).ToList();
        return mine.Count == 0 ? "" : "Milestones:\n" + string.Join("\n", mine.Select(s => $"• {s.Text}"));
    }

    /// <summary>The results message's section for your conference's honours, the first results message after they are voted
    /// ("" otherwise); they are then marked told.</summary>
    private string ConferenceHonoursSection()
    {
        if (!InCollege || World.College is not { } c || MyConference is not { } conf) return "";
        if (c.HonoursOf(c.Season.Year, conf.Key) is not { Told: false } h) return "";
        h.Told = true;
        return ConferenceHonoursText(c, h, conf.Short);
    }

    internal string ConferenceHonoursText(CollegeWorld c, ConferenceHonours h, string shortName)
    {
        string Who(int i) => $"{h.NameOf(i)} ({c.Program(h.ProgramOf.GetValueOrDefault(i))?.FullName ?? "-"})";
        var awards = new[] { ("Player of the Year", h.PlayerId), ("Defensive Player of the Year", h.DefensiveId), ("Freshman of the Year", h.FreshmanId) }
            .Where(x => x.Item2 != null).Select(x => $"{x.Item1} {Who(x.Item2!.Value)}").ToList(); // review: no "Freshman of the Year nobody"
        var lines = new List<string> { $"{shortName} honours, {CollegeAwards.SeasonText(h.Year)}: {string.Join("; ", awards)}." };
        var ours = HumanTeam.Roster.Select(p => (p, honours: h.Of(p.Id, shortName))).Where(x => x.honours.Count > 0)
            .OrderBy(x => h.TeamOf(x.p.Id) < 0 ? 9 : h.TeamOf(x.p.Id)).ThenBy(x => x.p.Id).ToList();
        lines.Add(ours.Count == 0 ? "None of your players made the all-conference teams."
            : "Yours: " + string.Join("; ", ours.Select(x => $"{x.p.Name} ({string.Join(", ", x.honours)})")) + ".");
        lines.Add("Each player's honours are on his player page.");
        return string.Join("\n", lines);
    }

    /// <summary>Senior Night (K74): a senior's four years in one line: how he came, his games and points here, his honours.</summary>
    internal string FourYears(CollegeWorld c, Player p)
    {
        var bits = new List<string>();
        if (c.OriginOf(p.Id) is { } o)
            bits.Add(c.WalkOnIds.Contains(p.Id) ? $"a walk-on from {InternationalRecruits.From(p, o.State)}"
                : $"came in as {PlayerStories.RecruitText(o)} from {InternationalRecruits.From(p, o.State)}");
        if (GamesHere(c, p) is { Length: > 0 } here) bits.Add(here);
        var honours = c.HonoursOf(p.Id);
        if (honours.Count > 0) bits.Add(string.Join("; ", honours.Take(3)));
        return string.Join("; ", bits);
    }

    /// <summary>K61 C (run 440, from <see cref="FourYears"/>): "four seasons here: 112 games, 1,204 points" (a whole career
    /// counted from the summer he enrolled), or "60 games and 640 points since 2027-28" when the record book began later; empty
    /// with no game.</summary>
    internal string GamesHere(CollegeWorld c, Player p)
    {
        var legacy = c.LegacyOf(HumanTeam.Id);
        var prior = legacy.Careers.FirstOrDefault(x => x.PlayerId == p.Id && !x.Done && x.Last < c.Season.Year);
        c.Season.Stats.TryGetValue(p.Id, out var st);
        if (st != null && st.TeamId != HumanTeam.Id) st = null;
        int g = (prior?.G ?? 0) + (st?.G ?? 0), pts = (prior?.Pts ?? 0) + (st?.Pts ?? 0);
        int counting = legacy.FirstYear == 0 ? c.Season.Year : legacy.FirstYear;
        if (g > 0)
        {
            int first = prior?.First ?? c.Season.Year;
            bool whole = c.OriginOf(p.Id) is { } oo && oo.ClassOf >= counting;
            // Review (PR #518): a whole career counts from the summer he enrolled, not his first season with games.
            int seasons = c.Season.Year - (whole ? c.OriginOf(p.Id)!.ClassOf : first) + 1;
            return whole
                ? $"{SeasonsWord(seasons)} here: {g} games, {pts:N0} points"
                : $"{g} games and {pts:N0} points since {CollegeAwards.SeasonText(first)}";
        }
        return "";
    }

    /// <summary>Your conference's honours, told on their own when no results message will carry them: the day they are
    /// voted with your season over, or at the national final if still untold (review, PR #518: a program out of its
    /// conference tournament and March never had another results message).</summary>
    private void HonoursIfIdle(CollegeWorld c)
    {
        if (!CoachingThisCollegeSeason || c.Season.Year != CollegeWorld.SchoolYear(Today) || MyConference is not { } conf) return;
        if (c.HonoursOf(c.Season.Year, conf.Key) is not { Told: false }) return;
        if (TellConferenceHonour()) return;   // K89 (run 532)
        bool done = c.GamesOf(HumanTeam.Id).All(g => g.Played) && WeekResults.Count == 0;
        if (!done && c.Season.ChampionId == null) return;
        string body = ConferenceHonoursSection();
        if (MilestoneSection() is { Length: > 0 } ms) body += "\n\n" + ms;
        if (body.Length > 0) Post($"{conf.Short} honours", body, "Roster");
    }

    private static string SeasonsWord(int n) => n switch { 1 => "one season", 2 => "two seasons", 3 => "three seasons", 4 => "four seasons", _ => $"{n} seasons" };
}
