using System.Globalization;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;

namespace Hardwood.Core.Guide;

/// <summary>
/// Run 601 (Danny's first session): the one card about the mood for a college coach whose assistant runs the games. Before, ten of fifteen men
/// were "unhappy" by December of a losing start, Home said "the locker room is falling apart" every day for two months, the panel said it again,
/// and the button opened a page with no word on whom to talk to or what to say, or that the minutes aren't his to fix. Now a card shows only
/// while a talk would help: a man who wants a word (one at a time, the most pressing first), or once a month a room that is low. It names him,
/// says which talk he'd take best, and goes when you've talked. Words only: it changes no mood and draws no random number.
/// </summary>
public sealed record RoomTalk(GuideTask Card, string Worry)
{
    public const string MinutesTip = "Your assistant sets the minutes and plays the best men. If you promise him more, set his minutes yourself on the Rotation page.";

    public static bool Applies(GameSession s) => s.Employed && s.InCollege && s.AssistantRunsGames;

    /// <summary>The card to show today, or null: nobody waits for a word, and the room holds or has had its talk lately. A card he has put away
    /// (<paramref name="hidden"/>, by key) makes room for the next man's.</summary>
    public static RoomTalk? Now(GameSession s, IReadOnlySet<string>? hidden = null)
    {
        if (!Applies(s) || s.MyGamesDone) return null;
        var team = s.HumanTeam;
        var low = Assistant.Low(s, team);
        // Not by mood: an answer to the press moves it, and the man who was first this morning would read as done on Home.
        var waiting = low.Where(p => WantsWord(s, p)).OrderByDescending(p => p.ComplaintStage).ThenBy(p => p.ComplaintDate).ThenBy(p => p.Id).ToList();
        if (waiting.Count > 0)
        {
            if (hidden != null) waiting.RemoveAll(p => hidden.Contains(WordKey(s, p)));
            return waiting.Count > 0 ? Word(s, waiting) : null;
        }
        return Room(s, team, low);
    }

    /// <summary>He has raised it with you, or taken it to his team-mates, is still that unhappy, can be talked to today, and nobody has spoken to
    /// him since. Not a man who is out for weeks: his complaint waits until he is back (H775, run L7). A man in despair needs more than one talk (<see cref="PeopleEngine.SettlesAfterEscalation"/> wants his mood at 12).</summary>
    private static bool WantsWord(GameSession s, Player p) => p.ComplaintStage > 0 && !PeopleEngine.LongHurt(p, s.Today) && p.ComplaintDate is { } since && p.UnhappyWeeks > 0 && Talks.Unavailable(p, s.Today) == null
        && (!(p.LastTalk >= since) && !(p.LastLeaderTalk >= since) || p.ComplaintStage >= 2 && p.Morale < 12);

    private static string WordKey(GameSession s, Player p) => Key(s, $"word-{p.Id}-{p.ComplaintDate!.Value.DayNumber}-{p.ComplaintStage}");
    private static string Key(GameSession s, string key) => $"room-{s.Seed}-{s.HumanTeam.Id}-{key}";

    private static RoomTalk Word(GameSession s, List<Player> waiting)
    {
        var p = waiting[0];
        var since = p.ComplaintDate!.Value;
        bool told = p.ComplaintStage >= 2;
        string why = Why(s, p), say = Say(s.SuggestedTalk(p).Topic);
        var last = since.AddDays(PeopleEngine.ResolveWeeks * 7);
        // A true professional makes his peace with it whatever you do; anybody else may sour.
        string detail = told && p.Hidden.Professionalism < 15
            ? $"{why}: talk to him {(last > s.Today ? "before " + last.ToString("MMM d", CultureInfo.InvariantCulture) : "now")}, or he may give up on the season. I'd {say}."
            : $"{why}, so I'd {say}." + (told ? "" : " If he stays this unhappy, he may take it to his team-mates.");
        if (waiting.Count > 1) detail += $" {(waiting.Count == 2 ? "One more man waits" : $"{waiting.Count - 1} more men wait")} for a word after him.";
        return new(Make(WordKey(s, p), 13, told ? $"{p.Name} has taken it to his team-mates" : $"{p.Name} wants a word", detail, "Talk to him", p),
            waiting.Count == 1 ? "a player wants a word" : $"{waiting.Count} players want a word");
    }

    /// <summary>A room that is low, with nobody at your door: said until you've talked to one of them, and again four weeks later if it is still low.</summary>
    private static RoomTalk? Room(GameSession s, Team team, List<Player> low)
    {
        bool cold = team.Chemistry < Assistant.RoomLine;
        if (!cold && low.Count < Assistant.RoomUnhappy) return null;
        string month = $"{s.Today.Year}-{s.Today.Month}";
        if (low.Count == 0) return Assistant.RoomInPieces(s, team) is { } room ? new(room, "the locker room needs work") : null;
        if (team.Roster.Any(p => Lately(p.LastTalk) || Lately(p.LastLeaderTalk))) return null;
        // The man a talk helps most.
        var (who, topic) = low.Where(p => Talks.Unavailable(p, s.Today) == null).Select(p => (p, s.SuggestedTalk(p))).OrderByDescending(x => x.Item2.Lift).ThenBy(x => x.p.Morale).ThenBy(x => x.p.Id)
            .Select(x => (x.p, x.Item2.Topic)).FirstOrDefault();
        if (who == null) return null;
        var rec = s.MyRecord;
        var whys = low.Select(p => Worst(s, p)).ToList();
        int losing = whys.Count(Losing), minutes = whys.Count(Minutes);
        string why = low.Count == 1 ? $"{Why(s, low[0])}." : losing * 2 > low.Count ? $"Most of it is the losing: we're {rec.Wins}-{rec.Losses}, and winning is what lifts them."
            : minutes * 2 > low.Count ? "Most of them want to play more. I play the best men, so not everyone can."
            : losing > 0 && minutes > 0 ? "Some are tired of losing, others want to play more." : "There's no single reason.";
        string count = low.Count == 1 ? "1 player is unhappy" : $"{low.Count} players are unhappy";
        // Few men are unhappy but the room is cold: the room is the news, not the one man.
        bool roomFirst = cold && low.Count < Assistant.RoomUnhappy;
        return new(Make(Key(s, $"low-{month}"), 31, roomFirst ? $"The mood in the locker room is poor: chemistry {team.Chemistry:0}" : count,
            (roomFirst ? $"{count}. " : "") + why + (low.Count == 1 ? $" With {who.Name}, I'd {Say(topic)}." : $" You don't have to talk to them all. One talk helps: with {who.Name}, I'd {Say(topic)}."),
            low.Count == 1 ? "Talk to him" : "Talk to one", who), roomFirst ? "the locker room needs work" : count);

        bool Lately(DateOnly? d) => d is { } x && s.Today.DayNumber - x.DayNumber < 28;
    }

    private static GuideTask Make(string key, int priority, string title, string detail, string button, Player about) =>
        new(key, priority, title, detail, "Squad") { About = about, Button = button };

    /// <summary>The talk to mark on the Squad page and in a letter: an unhappy man's, while your assistant runs the games.</summary>
    public static TalkTopic? TopicFor(GameSession s, Player p) => Applies(s) && PeopleEngine.MoraleShown(p.Morale) < 50 && !s.CollegeCareerOver(p) ? s.SuggestedTalk(p).Topic : null;

    /// <summary>The talk in your assistant's words, after "I'd".</summary>
    public static string Say(TalkTopic t) => t switch
    {
        TalkTopic.DiscussRole => "discuss his role: it suits him, and he'll like to hear it",
        TalkTopic.AskForPatience => "tell him his time will come: he'll believe you",
        TalkTopic.Praise => "praise his play: he has earned it",
        TalkTopic.Criticise => "be honest and criticise his play: he takes that well",
        _ => "just ask how he's feeling: it won't fix it, but he'll know you listened",
    };

    private static string Worst(GameSession s, Player p) => PeopleEngine.Factors(p, s.HumanTeam, s.MyRecord.Games > 0 ? s.MyRecord.WinPct : 0.5, s.MoodStats(p), s.League.Finance, s.Today,
        s.HumanLeague?.Profile.SalaryScale ?? 1, college: true).Where(x => x.effect < 0).OrderBy(x => x.effect).FirstOrDefault().reason ?? "";
    private static bool Losing(string reason) => reason.StartsWith("Frustrated by losing", StringComparison.Ordinal);
    private static bool Minutes(string reason) => reason.StartsWith("Wants more minutes", StringComparison.Ordinal) || reason.StartsWith("A senior who wants his turn", StringComparison.Ordinal);

    private static string Why(GameSession s, Player p) => Worst(s, p) switch
    {
        var r when Losing(r) => "The losing gets to him",
        var r when Minutes(r) => "He wants to play more",
        PeopleEngine.MissesPlaying => "He's hurt, and not playing gets to him",
        var r when r.StartsWith("Doesn't suit his role", StringComparison.Ordinal) => "He doesn't like his role",
        var r when r.StartsWith("Unsettled in the locker room", StringComparison.Ordinal) => "The mood in the locker room gets to him",
        var r when r.StartsWith("Frustrated by his injury", StringComparison.Ordinal) => "His injury gets to him",
        _ => "He isn't happy here",
    };
}
