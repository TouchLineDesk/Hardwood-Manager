using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Persistence;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>The weekly inbox posts: the world digest, results, recruiting and job openings. (Moved out of GameSession.cs; no logic changes.)</summary>
public sealed partial class GameSession
{
    /// <summary>World headlines waiting for the weekly digest (critic review, Nov 10: 150-190 world messages a season buried the board's warnings).</summary>
    public List<DigestItem> WorldDigest { get; } = new();
    public DateOnly LastDigest { get; set; }

    /// <summary>World news: anything about your club goes straight to the inbox; the rest waits for the weekly "Around the world".</summary>
    /// <remarks>
    /// K16 (run 155): a college coach's digest carries the college world only. Stories from the pros and abroad (records,
    /// milestones, transfers, coaching changes, champions) are dropped for him unless <paramref name="college"/> says the
    /// story is a college one (they're still on the Leagues page). College stories come from <see cref="Hardwood.Core.World.GameWorld.CollegeTitles"/>.
    /// </remarks>
    public void PostWorld(string title, string body, bool college = false)
    {
        // CS4 (run 129): a top recruit's national headline about your own program repeats the trail's "commits to you".
        bool ownCommit = Employed && InCollege && TrailOpen && title.EndsWith($"commits to {HumanTeam.FullName}");
        if (ownCommit) return;
        if (TellAsYours(title, body)) return;   // K89 (run 532): your own award or title, told as yours
        if (!ownCommit && Employed && (title.Contains(HumanTeam.FullName) || body.Contains(HumanTeam.FullName))) { Post(title, body, "World"); return; }
        // March Madness is a college coach's own event (C4 part 2, #306): its round-by-round stories come straight to the
        // inbox. Pro careers read them in the world digest.
        if (Employed && InCollege && Hardwood.Core.College.CollegeWorld.IsMadnessHeadline(title))
        {
            // CS4 (run 129): a Cinderella story rides in today's March Madness message instead of one of its own
            // ("Cinderella" was 8-11 messages per three seasons).
            // Run 129 also folds the champion and an upset into the same day's March Madness message.
            if (Inbox.FirstOrDefault(m => m.Date == Today && m.Category == "World" && Hardwood.Core.College.CollegeWorld.IsMadnessHeadline(m.Title)) is { } round)
            {
                Inbox[Inbox.IndexOf(round)] = new InboxMessage { Id = round.Id, Date = round.Date, Title = round.Title, Body = round.Body + $"\n\n{title}. {body}", Category = round.Category, Read = round.Read };
                return;
            }
            Post(title, body, "World"); return;
        }
        if (Employed && InCollege && !college && !World.CollegeTitles.Contains(title)) return;
        if (!(Employed && InCollege) && body.Contains(College.CollegeWorld.AutoBidWords, StringComparison.Ordinal)) { TellAutoBid(title); return; }
        // H985 (run B2): an All-Star game's rosters are no news beside its result.
        if (title.IndexOf(" win the ", StringComparison.Ordinal) is var won and > 0)
            WorldDigest.RemoveAll(d => d.Title.EndsWith(" rosters are named", StringComparison.Ordinal) && d.Title.StartsWith("The ", StringComparison.Ordinal)
                && title.AsSpan(won + 9).StartsWith(d.Title.AsSpan(4, d.Title.Length - 4 - " rosters are named".Length)));
        WorldDigest.Add(new DigestItem(Today, title, FirstSentence(body)));
        if (WorldDigest.Count > 200) WorldDigest.RemoveRange(0, WorldDigest.Count - 200);
    }

    /// <summary>H864 (run 556): a coach outside college reads Championship Week as one story, not one for each of 32 conferences (31 or 32 of the
    /// 36 to 38 stories in the week of March 15): the digest's line counts the bids and names the latest.</summary>
    private void TellAutoBid(string title)
    {
        if (World.College is not { } c) return;
        int at = WorldDigest.FindLastIndex(d => d.Title.StartsWith(AutoBidLead, StringComparison.Ordinal));
        // Counted from the season, not from the digest, which starts again after each message.
        var all = c.Active.ToList();
        int won = all.Count(x => c.Season.EventWinners.ContainsKey($"{x.Short} tournament"));
        var item = new DigestItem(Today, $"{AutoBidLead}: {(won == all.Count ? $"all {won}" : $"{won} of {all.Count}")} automatic bids to March Madness are won", $"The latest: {title}.");
        if (at < 0) WorldDigest.Add(item); else WorldDigest[at] = item;
    }
    private const string AutoBidLead = "College Championship Week";

    /// <summary>
    /// H579 (run 431): the digest's order. A coach outside college reads his own level's news first: the high-school recruiting
    /// headlines ("5-star … commits to …") go to the end, in their own order (nothing is dropped; a college coach's order is as posted).
    /// </summary>
    private IEnumerable<DigestItem> DigestInOrder() =>
        Employed && InCollege ? WorldDigest : WorldDigest.OrderBy(d => IsRecruitHeadline(d.Title) ? 1 : 0);

    /// <summary>H579 (run 432): a coach outside college with a digest made only of high-school recruiting.</summary>
    private bool OnlyRecruitingForAPro() => !(Employed && InCollege) && WorldDigest.Count > 0 && WorldDigest.All(d => IsRecruitHeadline(d.Title));

    /// <summary>A national recruiting headline: "5-star Jonah Armstrong commits to UCLA Bruins" or "… flips from … to …".</summary>
    /// H579 (run 432): also the class rankings ("Signing day: the top recruiting classes of 2029").
    internal static bool IsRecruitHeadline(string title) =>
        System.Text.RegularExpressions.Regex.IsMatch(title, @"^(\d-star|unrated) .+ (commits to|flips from) ")
        || title.Contains("recruiting class", StringComparison.OrdinalIgnoreCase);

    /// <summary>Once a week (or when it fills up), the world's headlines arrive as one message.</summary>
    private void MaybePostDigest(bool now = false)
    {
        if (WorldDigest.Count == 0 && WeekRecruiting.Count == 0) return;
        // Review #12, Top fix 1 (run 42): during the regular season the headlines ride in the weekly results message
        // instead of a message of their own ("Around the world" was 53 of ~280 messages per three seasons).
        // Run 48: also between a Monday's results and the next game (WeekResults is empty then), so a burst of news early
        // in the week waits for next Monday's message instead of arriving on its own.
        // CS4 (run 129): a college coach's results come only while his program plays (November to March), not all through the
        // pros' regular season, so the digest isn't held back for results that won't come.
        bool resultsComing = WeekResults.Count > 0 || (Employed && (InCollege ? NextMyGame is { } ng && ng.Date.DayNumber - Today.DayNumber <= 7 : Phase == SessionPhase.RegularSeason
            // H456's review (run 372): playoff games outside the NBA no longer bring a weekly message.
            && (InNabl || World.FixturesOf(HumanTeam.Id).Any(x => !x.fixture.Played && x.fixture.Stage == CompetitionSeason.RegularSeason))));
        if (!now && resultsComing && WorldDigest.Count < 80 && WeekRecruiting.Count < 12) return;
        if (!now && DigestDay.DayNumber - LastDigest.DayNumber < 14 && WorldDigest.Count < 40 && WeekRecruiting.Count < 12) return; // fortnightly (review #4)
        // H579 (run 432): a coach outside college isn't sent a digest that is only high-school recruiting (Phoenix's October
        // digests were four commitments and nothing else); the stories stay on the Leagues page's news.
        if (WeekRecruiting.Count == 0 && OnlyRecruitingForAPro())
        {
            WorldDigest.Clear();
            LastDigest = Today;
            return;
        }
        var lines = DigestInOrder().Select(d => $"• {d.Title}" + (d.Line.Length > 0 ? $": {d.Line}" : ""));
        string stories = $"{WorldDigest.Count} {(WorldDigest.Count == 1 ? "story" : "stories")}";
        // CS4 (run 129): recruits you courted who chose another school lead the digest when no results message is coming.
        // H674 (run 503): the recruiting news and the world's stories are two messages, each under its own tab ("Recruiting: a
        // target chose other schools; around the world: 14 stories" was one Squad message).
        if (WeekRecruiting.Count > 0)
            Post($"Recruiting: {Targets(WeekRecruiting.Count)} chose {(WeekRecruiting.Count == 1 ? "another school" : "other schools")}", RecruitingLines(), "Roster");
        if (WorldDigest.Count > 0)
            Post($"Around the world: {stories}", string.Join("\n", lines) + "\n\nTables, results and leaders are on the Leagues page.", "World");
        WorldDigest.Clear();
        WeekRecruiting.Clear();
        LastDigest = Today;
    }

    /// <summary>K18 (run 155): a freshman's potential ("PA 158"; exact since run 289, Danny's "no ranges on pa").</summary>
    private string NewcomerPotential(Player p) => CollegePotentialOf(p) is { } r ? $"PA {r}" : "potential unknown";

    private static string Targets(int n) => n == 1 ? "a target" : $"{n} targets";

    /// <summary>The recruits you courted who chose another school, as a message section ("" when there are none).</summary>
    private string RecruitingLines() => WeekRecruiting.Count == 0 ? ""
        : "Recruiting (targets who chose other schools):\n" + string.Join("\n", WeekRecruiting.Select(k => $"• {k}")) + "\nYour board is on the College page's Recruiting tab.";

    public static string FirstSentence(string body)
    {
        var all = body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var line = all.FirstOrDefault() ?? "";
        // H733 (run 532): a line that only opens a list ("Next, in Las Vegas:") says nothing without the first of it.
        if (line.EndsWith(':') && all.Length > 1) line += " " + all[1].TrimStart('•', ' ');
        int dot = -1;
        for (int from = 0; (dot = line.IndexOf(". ", from, StringComparison.Ordinal)) > 0; from = dot + 2)
            if (!EndsWithAbbreviation(line, dot) && !EndsWithListNumber(line, dot)) break; // K10 (run 129): "The No. 3 player ..." stays whole
        if (dot > 0) line = line[..(dot + 1)];
        // H584 (review): a long list is cut between its entries, not inside a name.
        if (line.Length > 180 && line.LastIndexOf(" · ", 177, StringComparison.Ordinal) is var cut and > 60) return line[..cut] + " ...";
        return line.Length > 180 ? line[..177] + "..." : line;
    }

    /// <summary>H584 (run 432): a list number ("1. Duke Blue Devils …", "· 2. Kentucky") isn't a sentence's end: the signing-day
    /// story read "1." and stopped.</summary>
    private static bool EndsWithListNumber(string line, int dot)
    {
        int i = dot;
        while (i > 0 && char.IsDigit(line[i - 1])) i--;
        if (i == dot || dot - i > 2) return false;
        return i == 0 || (i >= 2 && line[i - 1] == ' ' && line[i - 2] is '·' or ':');
    }

    private static readonly string[] Abbreviations = { "No", "St", "Jr", "Sr", "Mt", "Dr", "vs", "Ft" };

    /// <summary>True when the ". " at <paramref name="dot"/> ends an abbreviation ("No.", "St.", "Jr.") or an initial ("J."), not a sentence.</summary>
    private static bool EndsWithAbbreviation(string line, int dot)
    {
        int start = dot;
        while (start > 0 && char.IsLetter(line[start - 1])) start--;
        var word = line[start..dot];
        return word.Length == 1 && char.IsUpper(word[0]) || Abbreviations.Contains(word);
    }

    /// <summary>
    /// H889 (run 560): the gym follows the season, and the results message says so the week it changes: the last ordinary home night's crowd has
    /// a new word ("a big crowd") and is the season's best or worst so far. "" otherwise. Read from the season's games, so nothing is kept.
    /// </summary>
    internal string CollegeStands(int span)
    {
        if (!Employed || !InCollege || World.College is not { } c) return "";
        var nights = c.GamesOf(HumanTeam.Id).Where(g => g.Played && g.HomeId == HumanTeam.Id && !g.IsNeutral() && CollegeWorld.IsRegularSeason(g) && !c.IsBigNight(g))
            .Select(g => (g.Date, Opp: c.Program(g.AwayId), At: c.CrowdAt(g))).ToList();
        // Review: every fresh night against the nights before it, the latest that changed the picture: a crowd that crossed the line on Tuesday
        // and slipped back on Saturday was never told.
        if (nights.Count < 2) return "";
        double opened = nights[0].At.Fill;
        // Another word than the opener's, and seats enough to be a story: 230 more isn't one. A losing record moves a gym less than a winning one.
        bool Story(double fill) => CollegeWorld.CrowdWord(fill) != CollegeWorld.CrowdWord(opened) && Math.Round(fill - opened, 2) is >= 0.08 or <= -0.04;
        for (int i = nights.Count - 1; i > 0; i--)
        {
            var (day, opp, at) = nights[i];
            if (day <= Today.AddDays(-span) || day <= Job.HiredOn) break;
            string word = CollegeWorld.CrowdWord(at.Fill);
            if (day > Today || !Story(at.Fill) || nights.Take(i).Any(n => CollegeWorld.CrowdWord(n.At.Fill) == word && Story(n.At.Fill))) continue;
            bool up = at.Fill > opened;
            // The reason only when it is the record's (a ranking lost empties seats for a winning team too).
            string why = up && MyRecord.Wins > MyRecord.Losses ? "Winning fills the gym, and recruits notice." : !up && MyRecord.Wins < MyRecord.Losses ? "Losing empties the gym, and recruits notice." : "Recruits notice.";
            return $"In the stands: {at.Count:N0} for {opp?.TheFullName ?? "the visitors"} ({word}), {(up ? "up" : "down")} from {nights[0].At.Count:N0} on {nights[0].Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}. {why}";
        }
        return "";
    }

    public void MarkAllRead() { foreach (var m in Inbox) m.Read = true; }

    /// <summary>The regular-season results since the last results message, posted together every Monday (or every other, by setting).</summary>
    public List<string> WeekResults { get; } = new();

    /// <summary>Short injuries (no lasting loss, back within <see cref="KnockDays"/> days) from regular-season games, carried by the next results message.</summary>
    public List<string> WeekKnocks { get; } = new();

    /// <summary>CS4 (run 129): recruits you courted who chose another school, carried by the next results message in season.</summary>
    public List<string> WeekRecruiting { get; } = new();
    public const int KnockDays = 14;

    /// <summary>A results message's title starts with one of these ("This week: 3-1 …", "Last two weeks: 5-2 …").</summary>
    public static bool IsResultsTitle(string title) => title.StartsWith("This week") || title.StartsWith("Last two weeks");

    /// <summary>
    /// H374 (run 324): what the weekly title's record counts. College's record is every game; elsewhere it's the league table,
    /// while the week lists every competition's games (Real Madrid's "3-0 (22-7 overall)" when all games were 51-15).
    /// </summary>
    public string WeekRecordWhere => InCollege ? "overall" : InNabl ? "in the league" : $"in the {HumanLeagueName}";

    private void MaybePostResults(bool now = false)
    {
        // H109 (run 117): out of work there is no "this week" of yours (the fired career's inbox got the Pelicans' 0-3 and 0-4).
        if (!Employed) { WeekResults.Clear(); WeekKnocks.Clear(); WeekRecruiting.Clear(); _resultsSince = null; return; }
        if (WeekResults.Count == 0) return;
        if (!now && Today.DayOfWeek != DayOfWeek.Monday) return;
        // Every Monday again since v0.56.0 (Danny, #243): the inbox can be cleaned, so volume is his choice. The inbox
        // settings keep the every-other-Monday rhythm (critic review #8) as an option; a press conference or
        // locker-room moment still rides on a results message, so its week posts one anyway.
        bool evenWeek = !InboxSettings.ResultsEveryOtherWeek || Today.DayNumber / 7 % 2 == 0;
        bool decisionWaiting = Media.Decisions.Any(d => (d.Open || d.Created == Today) && d.MessageId == 0 && d.TeamId == HumanTeam.Id);
        if (!now && !evenWeek && !decisionWaiting) return;
        bool twoWeeks = WeekResults.Count > 0 && _resultsSince is { } since && Today.DayNumber - since.DayNumber > 7;
        int w = WeekResults.Count(l => l.Contains("  W ")), l = WeekResults.Count - w;
        string body = string.Join("\n", WeekResults) + "\n\nBox scores are on the Schedule & Results page.";
        // Review #12, Top fix 1 (run 42): short knocks and the world's headlines ride along instead of arriving one by one.
        if (WeekKnocks.Count > 0) body += "\n\nKnocks (back within two weeks):\n" + string.Join("\n", WeekKnocks.Select(k => $"• {k}"));
        // K74 (run 437): your conference's honours and your players' milestones ride the results message (no new messages).
        TellConferenceHonour();   // K89 (run 532): one of yours won an award: a message of its own, not a line in here
        if (ConferenceHonoursSection() is { Length: > 0 } honours) body += "\n\n" + honours;
        if (MilestoneSection() is { Length: > 0 } milestones) body += "\n\n" + milestones;
        if (VisitSection() is { Length: > 0 } visits) body += "\n\n" + visits; // K75 B (run 439)
        if (FanSection(twoWeeks ? 14 : 7) is { Length: > 0 } stands) body += "\n\n" + stands; // fan culture (run 455)
        if (CollegeStands(twoWeeks ? 14 : 7) is { Length: > 0 } gym) body += "\n\n" + gym; // H889 (run 560)
        if (WeekRecruiting.Count > 0) body += "\n\n" + RecruitingLines();
        // H579 (review): the results message doesn't carry an "Around the world" of only high-school recruiting either.
        if (OnlyRecruitingForAPro()) { WorldDigest.Clear(); LastDigest = Today; }
        if (WorldDigest.Count > 0)
        {
            body += $"\n\nAround the world ({WorldDigest.Count} {(WorldDigest.Count == 1 ? "story" : "stories")}):\n" + string.Join("\n", DigestInOrder().Select(d => $"• {d.Title}" + (d.Line.Length > 0 ? $": {d.Line}" : "")));
            WorldDigest.Clear();
            LastDigest = Today;
        }
        string euro = MyContinental() is { } ec ? $", {ec.Wins}-{ec.Losses} in the {ec.Name}" : "";   // K103 (run 562)
        Post($"{(twoWeeks ? "Last two weeks" : "This week")}: {w}-{l} ({MyRecord.Wins}-{MyRecord.Losses} {WeekRecordWhere}{euro})", body, "Game");
        WeekResults.Clear();
        WeekKnocks.Clear();
        WeekRecruiting.Clear();
        _resultsSince = null;
    }

    /// <summary>The day of the oldest result waiting in <see cref="WeekResults"/> (saved since run B5; an older save has none, and
    /// its next message says "This week").</summary>
    private DateOnly? _resultsSince;

    /// <summary>
    /// Openings while you're out of work, posted together once a week (critic review #3: 104 separate "Job opening"
    /// messages in one spell out of work). The vacancies themselves are on the Board page straight away.
    /// </summary>
    public List<string> JobOpenings { get; } = new();
    private DateOnly _lastJobsPost;

    /// <summary>H1028 (run B5): the days the weekly messages count from, for the save. The openings lines go beside them.</summary>
    internal (DateOnly? Jobs, DateOnly? Results) WeeklyMarks
    {
        get => (_lastJobsPost == default ? null : _lastJobsPost, _resultsSince);
        set => (_lastJobsPost, _resultsSince) = (value.Jobs ?? default, value.Results);
    }

    private void MaybePostJobs()
    {
        if (Employed) { JobOpenings.Clear(); return; }
        if (JobOpenings.Count == 0 || (Today.DayNumber - _lastJobsPost.DayNumber < 7 && _lastJobsPost != default)) return;
        Post(JobOpenings.Count == 1 ? "A new job opening" : $"{JobOpenings.Count} new job openings",
            string.Join("\n", JobOpenings) + "\n\nApply on the Board page; smaller clubs answer first.", "Board");
        JobOpenings.Clear();
        _lastJobsPost = Today;
    }

    private static string Count(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";

    /// <param name="on">H402 (run 375): the day it happened, for news the summer's jump passes over (never after today).</param>
    public void Post(string title, string body, string category = "News", DateOnly? on = null)
    {
        body = OneStop(body);
        // H765 (run 560): a story told late with its own day ("U19 World Cup · Jul 5", posted in October) goes among that day's messages, not on top.
        int at = on is { } day && day < Today ? Inbox.FindIndex(m => m.Date <= day) : 0;
        Inbox.Insert(at < 0 ? Inbox.Count : at, new InboxMessage { Id = _nextMessageId++, Date = on is { } d && d < Today ? d : Today, Title = title, Body = body, Category = category });
        if (Inbox.Count > 400) Inbox.RemoveRange(400, Inbox.Count - 400);
    }

    /// <summary>H916 (run 564): "your bid for Darius Acuff Jr.. Now agree terms": a name that ends in a full stop takes no second one.
    /// (An ellipsis after it stays.)</summary>
    internal static string OneStop(string text) => text.Contains("r..", StringComparison.Ordinal) ? DoubleStop().Replace(text, "$1.") : text;

    [System.Text.RegularExpressions.GeneratedRegex(@"\b(Jr|Sr)\.\.(?!\.)")]
    private static partial System.Text.RegularExpressions.Regex DoubleStop();

    /// <summary>H903 (run 564): "1 day", "12 days".</summary>
    public static string DayCount(int days) => days == 1 ? "1 day" : $"{days} days";
}
