using System.Globalization;
using Hardwood.Core.College;
using Hardwood.Core.Season;

namespace Hardwood.Core.Guide;

/// <summary>Run 598: one step of a college coach's first month. <paramref name="Why"/> says in a sentence or two why it matters;
/// <paramref name="Button"/> does it; <paramref name="HandOff"/> gives it to the staff (null: nobody to hand it to).</summary>
public sealed record FirstMonthStep(string Key, string Title, string Why, string? Page, string Button, string? HandOff = null)
{
    /// <summary>"Step 2 of 5" for the steps of day one, "" for the ones that come up later.</summary>
    public string Count { get; init; } = "";
    /// <summary>What the panel says once he is on the step's page ("" says <see cref="Why"/> there too).</summary>
    public string Here { get; init; } = "";
}

/// <summary>
/// Run 598 (Danny, Dec 31, 2026: starting a career "feels like having to learn every mechanic and process"): while your assistant runs
/// the games, a college coach's first month shows one next step at a time, on Home and in the assistant's panel. It takes the place of
/// the first-week strip (two of its three cards were the assistant's already) and of the panel's "Look at ..." cards. The five steps of
/// day one lead to the first game; the later ones wait until they matter (game day, the signing period, the first growth, a run of games).
/// Nothing holds the game, each step can be skipped, and the whole guide can be hidden. What was done is kept with the app settings, per
/// job, in <see cref="GuideProgress.FirstWeek"/>; nothing is added to the save, and nothing here draws a random number.
/// </summary>
public static class FirstMonth
{
    public const string Letter = "letter", Squad = "squad", Recruit = "recruit", Grow = "grow", Play = "play",
        GameDay = "gameday", Signing = "signing", Grown = "grown", Boss = "boss";
    /// <summary>The panel card's key, before the step's own.</summary>
    public const string TaskKey = "month-";
    public const string Hidden = "month:hidden";

    /// <summary>After this many games the steps of day one that are still open go: reading the letter and meeting the squad after one,
    /// the two choices after four.</summary>
    private const int FirstGameGone = 1, ChoicesGone = 4;
    /// <summary>The AD's step comes after this many games.</summary>
    public const int BossAfter = 3;
    private static readonly string[] DayOne = { Letter, Squad, Recruit, Grow, Play };

    private static string Done(string key) => "month:" + key;

    /// <summary>Whether this job has a first-month guide (shown, hidden or finished): a college program that hired you before its season
    /// began, this season, with your assistant running the games.</summary>
    public static bool Applies(GameSession s) => s.Employed && s.InCollege && s.AssistantRunsGames && s.World.College != null && !FirstWeek.Waits(s)
        && s.Job.HiredSeason == s.League.Season && s.Phase != SessionPhase.Offseason && !s.MyGames().Any(g => g.Date <= s.Job.HiredOn);

    /// <summary>The one step to show now, or null: nothing left, hidden, the coach asked for less help, or something holds the game (that
    /// comes first).</summary>
    public static FirstMonthStep? Current(GameSession s, GuideProgress progress, GuideLevel level)
    {
        if (level is GuideLevel.Experienced or GuideLevel.StrategyOnly || !Applies(s)) return null;
        var marks = FirstWeek.Peek(s, progress);
        if (marks.Contains(Hidden) || s.WaitingQuestions().Count > 0 || s.CallUpStopDue) return null;
        var left = Order.Where(k => !marks.Contains(Done(k))).ToList();
        if (left.Count == 0 || Over(s)) return null;
        var now = new Facts(s);
        foreach (var key in left)
            if (Step(now, key, marks) is { } step)
                return Array.IndexOf(DayOne, key) is var i and >= 0 ? step with { Count = $"Step {i + 1} of {DayOne.Length}" } : step;
        return null;
    }

    /// <summary>Game day first; what the signing period and the AD say has a date, so neither waits behind a step he leaves open.</summary>
    private static readonly string[] Order = { GameDay, Letter, Squad, Recruit, Grow, Play, Signing, Boss, Grown };

    /// <summary>The first month is long gone: conference play is here (the steps speak of November), or the season is done.</summary>
    private static bool Over(GameSession s) => s.Today >= new DateOnly(s.League.Season + 1, 1, 1) || s.MyGamesDone;

    /// <summary>What the steps read, worked out once for a look at all of them (a season's games and the open places are costly).</summary>
    private sealed class Facts
    {
        public readonly GameSession S; public readonly int Games, Cls; public readonly MyGame? Next;
        private readonly Lazy<int> _open;
        public int Open => _open.Value;
        public Facts(GameSession s)
        {
            S = s; Games = FirstWeek.GamesCoached(s); Next = s.NextMyGame; Cls = s.World.College!.RecruitingClass(s.Today);
            _open = new(() => s.World.College!.OpenScholarships(s.HumanTeam, Cls));
        }
    }

    /// <summary>The step if it matters today, else null.</summary>
    private static FirstMonthStep? Step(Facts now, string key, HashSet<string> marks)
    {
        var s = now.S; var c = s.World.College!; var team = s.HumanTeam; var today = s.Today;
        int games = now.Games, cls = now.Cls; var next = now.Next;
        bool staffRecruits = s.Delegated.Recruiting;
        switch (key)
        {
            case Letter:
                return games >= FirstGameGone || LetterOf(s) == null ? null
                    : new(key, "Read your welcome letter", "It says what your athletic director wants this season, who your rival is and when you first play. One minute, and you know the job.", "Inbox", "Read the letter");
            case Squad:
                return games >= FirstGameGone ? null
                    : new(key, "Meet your players", "These are the men you coach this season. The coloured number is how good each one is now. Click a name to see how good he can become.", "Roster", "Meet the squad");
            case Recruit:
                if (games >= ChoicesGone || !s.TrailOpen || now.Open is not (> 0 and var open)) return null;
                bool begun = c.Recruits.Values.Any(r => r.ClassOf == cls && r.CourtedBy == team.Id);
                if (begun && marks.Contains(Seen(key))) return null;
                string spots = $"You have {open} {(open == 1 ? "place" : "places")} to fill for next season.";
                return begun
                    ? new(key, "See who we're recruiting", $"{spots} A few high-school players have us on their list already. {(c.OffersOut(team, cls) >= c.OfferLimit(team, cls) ? "See who has our offers, and call the ones you like." : "See who they are, and offer a place to the ones you like.")}", "Recruiting", "Open Recruiting")
                    : new(key, "Call your first recruit", $"{spots} Pick a high-school player from the list and call him: the ones you win over now join the team next season. "
                        + (staffRecruits ? "I use the recruiting hours you leave." : "You can also leave it to me."), "Recruiting", "Open Recruiting", "Leave it to my assistant")
                        { Here = "Pick a name from the list. Then go down his page to \"Recruit him\" and press \"Offer a scholarship\" or \"Call him\". Nobody can join us without an offer." };
            case Grow:
                return games >= ChoicesGone || FirstWeek.Items(s, marks).First(i => i.Step == FirstWeekStep.Practice).Done ? null
                    : new(key, "Choose what your players work on", "Young players improve a little every month of the season. Choose what each one works on, or let the coaches plan it for you.", "Staff & Training", "Choose yourself", "Let the coaches plan it");
            case Play:
                return games > 0 || next == null || next.Date <= today ? null
                    : new(key, $"Play on to your first game, {Day(next.Date)}", $"We play {Where(next)}. Nothing else has to be done before then, so skip the quiet days. I'll stop if something needs you.", null, "Go to game day");
            case GameDay:
                return games > 0 || next == null || next.Date != today ? null
                    : new(key, "Your first game is today", $"We play {Where(next)}. I've set the lineup and the plan, and I make the subs. With \"Watch games\" ticked at the top you can follow it live; without it you just get the result.", null, "Open the game") { Here = "Press \"Watch live\" to see it on the court, or \"Simulate to the result\" for the score. I run the bench either way." };
            case Signing:
                if (!s.TrailOpen || today < CollegeWorld.EarlySigningStart(cls).AddDays(-3) || today > CollegeWorld.EarlySigningEnd(cls) || now.Open <= 0) return null;
                int offers = c.OffersOut(team, cls);
                return new(key, "Recruits can sign from " + Day(CollegeWorld.EarlySigningStart(cls)).Split(", ")[^1],
                    $"Until {CollegeWorld.EarlySigningEnd(cls).ToString("MMM d", CultureInfo.InvariantCulture)} a high-school senior who picks us signs at once. "
                    + (offers == 0 ? "We haven't offered anyone a place yet, and nobody can pick us without an offer." : $"We have {offers} offer{(offers == 1 ? "" : "s")} out: bringing one of them here on an official visit is the best push."), "Recruiting", "Open Recruiting");
            case Grown:
                if (games == 0 || marks.Contains(Done(Signing)) is false && today <= CollegeWorld.EarlySigningEnd(cls) && now.Open > 0) return null;
                var up = team.Roster.Where(p => p.Growth is { Grown: > 0 }).OrderByDescending(p => p.Growth!.Grown).ThenBy(p => p.Id).ToList();
                if (up.Count == 0) return null;
                return new(key, "See who is getting better", $"{string.Join(", ", up.Take(3).Select(p => $"{p.Name} +{p.Growth!.Grown}"))}{(up.Count > 3 ? $" and {up.Count - 3} more" : "")} since the season began. Young players improve on the first of each month, and playing more helps. See how much better each one can still get.", "Roster", "See who can grow");
            case Boss:
                if (games < BossAfter || s.Job.Current is not { } e) return null;
                var rec = s.MyRecord;
                return new(key, "See how your athletic director judges you", $"We're {rec.Wins}-{rec.Losses}. The goal is about {e.TargetWins} wins in the regular season, and the big review comes when it ends, so {(rec.Wins * 2 < rec.Games ? "a slow start isn't a disaster" : "a good start doesn't settle it")}. Games in our own conference start in January.", "Program", "Open Program");
            default: return null;
        }
    }

    /// <summary>This job's welcome letter: "Welcome to the job" in a new career, "Welcome to ..." the club after a move.</summary>
    public static InboxMessage? LetterOf(GameSession s) => s.Inbox.Where(m => m.Date >= s.Job.HiredOn && m.Category == "Board" && m.Title.StartsWith("Welcome to ", StringComparison.Ordinal)).MinBy(m => m.Id);
    private static string Seen(string key) => "month:seen-" + key;
    private static string Day(DateOnly d) => d.ToString("ddd, MMM d", CultureInfo.InvariantCulture);
    private static string Where(MyGame g) => g.Neutral ? $"{g.Opponent.TheFullName} on a neutral court" : g.Home ? $"{g.Opponent.TheFullName} at home" : $"{g.Opponent.TheFullName} away";

    /// <summary>A page opened in this job: the steps it does, if they matter today, are done. True when a mark was added.</summary>
    public static bool Visited(GameSession s, string page, GuideProgress progress)
    {
        if (!Applies(s) || Over(s)) return false;
        var now = new Facts(s);
        var peek = FirstWeek.Peek(s, progress);
        var add = new List<string>();
        void Open(string key, string mark) { if (!peek.Contains(mark) && !peek.Contains(Done(key)) && Step(now, key, peek) != null) add.Add(mark); }
        switch (page)
        {
            case "Inbox" when s.WaitingQuestions().Count == 0: Open(Letter, Done(Letter)); break;
            case "Roster": Open(Squad, Done(Squad)); break;
            case "Training": Open(Grow, Done(Grow)); break;
            case "Program": Open(Boss, Done(Boss)); break;
            case "Recruiting": Open(Recruit, Seen(Recruit)); Open(Signing, Done(Signing)); break;
        }
        if (add.Count == 0) return false;
        FirstWeek.Marks(s, progress).UnionWith(add);
        return true;
    }

    /// <summary>"Skip", or a button that did the whole step.</summary>
    public static void Finish(GameSession s, string key, GuideProgress progress) => FirstWeek.Marks(s, progress).Add(Done(key));
    public static void Hide(GameSession s, GuideProgress progress) => FirstWeek.Marks(s, progress).Add(Hidden);
    /// <summary>Brings a hidden guide back. True when it was hidden.</summary>
    public static bool Unhide(GameSession s, GuideProgress progress) => FirstWeek.Peek(s, progress).Contains(Hidden) && FirstWeek.Marks(s, progress).Remove(Hidden);

    /// <summary>The step's second button: the staff takes it.</summary>
    public static void GiveToStaff(GameSession s, string key, GuideProgress progress)
    {
        if (key == Recruit) s.Delegated.Recruiting = true;
        else if (key == Grow) FirstWeek.HandOff(s, FirstWeekStep.Practice, FirstWeek.Marks(s, progress));
        else return;
        Finish(s, key, progress);
    }

    /// <summary>The step as a card in the assistant's panel.</summary>
    public static GuideTask Card(FirstMonthStep step) => new(TaskKey + step.Key, 0, step.Title, step.Why, step.Page) { Step = step };
}
