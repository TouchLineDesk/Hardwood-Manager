using Avalonia.Media;
using Hardwood.Core.People;
using Hardwood.Core.Season;

namespace Hardwood.Desktop.ViewModels;

/// <summary>
/// Run 343 (Danny's Inbox mock-up, Dec 5: "needs reply should work where i cant continue the game forward until i respond
/// to those specific items. for everything else in the inbox, i can just skip over, read at my leisure, or delete."):
/// one place that says what a question is, when it's due, how a message is tagged and which page it links to, so Home's
/// Needs you, the Inbox and the top bar's Continue all read the same rule.
/// </summary>
public static class InboxRules
{
    /// <summary>The open questions for your club (press and locker-room moments), soonest first. A question delegated to
    /// your assistant is answered the day it opens, so it never waits here.</summary>
    /// <remarks>Review (run 343): only a question whose message is still in the Inbox holds the game. One whose message is
    /// gone (the inbox's 400-message trim, an old club's question, an old save) can't be answered on screen, so it is left
    /// to lapse with your assistant's safe answer, as before, rather than holding the game for ever.</remarks>
    public static List<PendingDecision> Questions(GameSession s) => s.WaitingQuestions();

    /// <summary>How many questions hold the game (the Continue button reads "Answer N first").</summary>
    public static int Waiting(GameSession s) => Questions(s).Count;

    /// <summary>K77 (run 501): the messages the Inbox's badge counts, the same ones Home and the assistant count: the questions that
    /// hold the game and the unread mail worth reading (<see cref="Hardwood.Core.Guide.Assistant.WorthReading"/>). Results and
    /// world news don't light the badge.</summary>
    public static int BadgeCount(GameSession s)
    {
        // Review (run 501): out of work, a job offer is the mail that matters most: the board's unread mail lights the badge.
        if (!s.Employed) return s.Inbox.Count(m => !m.Read && m.Category == "Board");
        var ids = Hardwood.Core.Guide.Assistant.WorthReading(s).Select(m => m.Id).ToHashSet();
        foreach (var m in s.Inbox) if (IsQuestion(s, m)) ids.Add(m.Id);
        return ids.Count;
    }

    /// <summary>A question with a natural deadline: it lapses by tomorrow, or your next game is today or tomorrow.</summary>
    public static bool DueToday(GameSession s, PendingDecision d) =>
        d.Expires <= s.Today.AddDays(1) || s.NextMyGame is { } g && g.Date <= s.Today.AddDays(1);

    public static PendingDecision? QuestionOf(GameSession s, InboxMessage m) =>
        s.Media.ForMessage(m.Id) is { } d && d.TeamId == s.HumanTeam.Id ? d : null;

    /// <summary>A message that asks you something and hasn't been answered.</summary>
    public static bool IsQuestion(GameSession s, InboxMessage m) => s.Employed && QuestionOf(s, m) is { Open: true, Options.Count: > 0 };

    /// <summary>The filter chip a message belongs to (All and Needs reply aside).</summary>
    public static string Group(InboxMessage m) => m.Category switch
    {
        "Squad" or "Roster" or "Staff" => "Squad",
        "Medical" or "Injury" => "Medical",
        "Game" or "Results" => "Results",
        "Board" => "Board",
        "Scouting" or "Draft" or "Recruiting" or "College" => "Scouting",
        "World" or "International" => "World",
        _ => "League",
    };

    public static readonly string[] Chips = { "All", "Needs reply", "Squad", "Medical", "Results", "Board", "Scouting", "League", "World" };

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    /// <summary>The coloured tag (as drawn: blue squad/league, red medical, green results/board, purple scouting, grey world).</summary>
    public static (string tag, IBrush bg, IBrush fg) Tag(InboxMessage m) => Group(m) switch
    {
        "Squad" => ("SQUAD", B("#2B3A55"), B("#CFE0FF")),
        "Medical" => ("MEDICAL", B("#3A1F1F"), B("#F3A0A0")),
        "Results" => ("RESULTS", B("#1E3A2A"), B("#7FDCA0")),
        "Board" => ("BOARD", B("#1E3A2A"), B("#7FDCA0")),
        "Scouting" => ("SCOUTING", B("#2A2150"), B("#C9B8FF")),
        "World" => ("WORLD", B("#1D222C"), B("#C8CDD6")),
        _ => m.Category == "Awards" ? ("AWARD", B("#3A2F17"), B("#F0C56A")) : m.Category == "Transactions" ? ("TRANSFER", B("#2B3A55"), B("#CFE0FF")) : ("LEAGUE", B("#2B3A55"), B("#CFE0FF")),
    };

    /// <summary>Run 525: this season's Finals messages open the HSN Finals board, for a coach who has its tab (H712: in the NBA, or out
    /// of work), your players' milestones the milestone chase (run 529), your season review the year in review (run 530),
    /// a results message with the power rankings in it their board (run 531), the columnists' picks the season preview while it is up (run 534),
    /// this season's All-Star Game message the starters' reveal (run 533), the college coach's signing-day message its board (run 535),
    /// a retired jersey's message his banner on the club's page (run 537), a summer tournament's message its medals (run 538); every other message goes by its category.</summary>
    public static (string text, string? page) Link(GameSession s, InboxMessage m) =>
        (!s.Employed || s.InNabl) && FinalsShow.IsStory(s, m) ? (MainViewModel.FinalsPage, MainViewModel.FinalsPage)
        : YearReview.IsStory(s, m) ? (MainViewModel.YearReviewPage, MainViewModel.YearReviewPage)   // run 530
        : PowerRankings.IsStory(s, m) ? (MainViewModel.PowerRankingsPage, MainViewModel.PowerRankingsPage)   // run 531
        : AllStarShow.IsStory(s, m) && !s.InCollege ? ("All-Star starters", MainViewModel.AllStarPage)   // run 533
        : GameSession.IsProudMoment(m) && m.Title.StartsWith(GameSession.HonoursLead, StringComparison.Ordinal) ? ("Awards", "Awards")   // run 532
        : SeasonPreview.IsStory(s, m) ? (MainViewModel.SeasonPreviewPage, MainViewModel.SeasonPreviewPage)   // run 534
        : Hardwood.Core.College.SigningDayShow.IsStory(s, m) ? (MainViewModel.SigningDayPage, MainViewModel.SigningDayPage)   // run 535
        : JerseyShow.Story(s, m) is { } jersey ? ("His banner", MainViewModel.JerseyLink(jersey.Club, jersey.PlayerId))   // run 537
        : Hardwood.Core.International.MedalShow.Story(s, m) is { } medals ? ("Medal ceremony", MainViewModel.MedalLink(medals))   // run 538
        : m.Category == "League" && m.Title.StartsWith("Milestone: ", StringComparison.Ordinal) ? ("Milestones", MainViewModel.MilestonesPage) : Link(m);   // run 529

    /// <summary>The link button under a message: its words and the page it opens (null: none).</summary>
    public static (string text, string? page) Link(InboxMessage m) => m.Category switch
    {
        "Game" or "Results" => ("Schedule & Results", "Schedule & Results"),
        "Board" => ("Board", "Board"),
        "Squad" => ("Squad", "Squad"),
        "Roster" => ("Roster", "Roster"),
        "Staff" => ("Staff & Training", "Staff & Training"),
        "Medical" or "Injury" => ("Squad", "Squad"),
        "Transactions" or "Trade" => ("Transactions", "Transactions"),
        "Draft" => ("Summer", "Offseason"),
        "Recruiting" or "College" or "Scouting" => ("College", "College"),
        "League" or "Awards" or "News" => ("Standings", "Standings"),
        "World" or "International" => ("International", "International"),
        _ => ("", null),
    };

    /// <summary>The tone of an answer's consequence (green good, amber mixed, red bad), read from its own words.</summary>
    public static string Tone(string hint)
    {
        string h = hint.ToLowerInvariant();
        bool bad = new[] { "dips", "sulk", "hurt", " down", "↓", "drops", "falls", "worse", "angry", "upset", "costs", "risk", "furious" }.Any(h.Contains);
        bool good = new[] { " up", "lift", "approve", "appreciates", "likes", "respond", "no story", "pressure off", "steady", "safe" }.Any(h.Contains) || h.StartsWith("spirit up") || h.StartsWith("morale up");
        return bad && good ? "mixed" : bad ? "bad" : good ? "good" : "mixed";
    }
}
