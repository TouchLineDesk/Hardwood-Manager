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
/// Run 602: the winter has steps too, until the end of January: your class so far, each month's growth, conference play and the rival. On a
/// day without a step Home says what is coming up (<see cref="ComingUp"/>).
/// Nothing holds the game, each step can be skipped, and the whole guide can be hidden. What was done is kept with the app settings, per
/// job, in <see cref="GuideProgress.FirstWeek"/>; nothing is added to the save, and nothing here draws a random number.
/// </summary>
public static class FirstMonth
{
    public const string Letter = "letter", Squad = "squad", Recruit = "recruit", Grow = "grow", Play = "play",
        GameDay = "gameday", Signing = "signing", Grown = "grown", Boss = "boss",
        Class = "class", Conference = "conference", Rival = "rival";
    /// <summary>The first growth after the one <see cref="Grown"/> tells of: December's and January's, a step each.</summary>
    public const string GrownDecember = "grown-12", GrownJanuary = "grown-1";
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
    private static readonly string[] Order = { GameDay, Letter, Squad, Recruit, Grow, Play, Signing, Rival, Conference, Boss, Class, GrownDecember, GrownJanuary, Grown };
    private static readonly string[] Winter = { Class, GrownDecember, GrownJanuary, Conference, Rival };
    /// <summary>A step that has done its work once its button is pressed, whatever page it opens.</summary>
    public static bool DoneWhenPressed(string key) => key != Rival && (key == Grown || Winter.Contains(key));   // the rival's is done once his game is opened

    /// <summary>The steps of autumn go by New Year (they speak of November), the winter's by February, and all of them once the season is done.</summary>
    private static bool Over(GameSession s) => s.Today >= new DateOnly(s.League.Season + 1, 2, 1) || s.MyGamesDone;
    private static bool AutumnOver(GameSession s) => s.Today >= new DateOnly(s.League.Season + 1, 1, 1);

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
        if (AutumnOver(s) && !Winter.Contains(key)) return null;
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
                        { Here = "Pick a name from the list. Under his name, at \"Recruit him\", press \"Offer a scholarship\" or \"Call him\". Nobody can join us without an offer." };
            case Grow:
                return games >= ChoicesGone || FirstWeek.Items(s, marks).First(i => i.Step == FirstWeekStep.Practice).Done ? null
                    : new(key, "Choose what your players work on", "Young players improve a little every month of the season. Choose what each one works on, or let the coaches plan it for you.", "Staff & Training", "Choose yourself", "Let the coaches plan it");
            case Play:
                return games > 0 || next == null || next.Date <= today ? null
                    : new(key, $"Play on to your first game, {Day(next.Date)}", $"We play {Where(next)}. Nothing else has to be done before then, so skip the quiet days. I'll stop if something needs you.", null, "Go to game day");
            case GameDay:
                return games > 0 || next == null || next.Date != today ? null
                    : new(key, "Your first game is today", $"We play {Where(next)}. I've set the lineup and the plan, and I make the subs. With \"Watch games\" ticked at the top you can follow it live; without it you just get the result.", null, "Open the game") { Here = WatchOrSkip };
            case Signing:
                if (!s.TrailOpen || today < CollegeWorld.EarlySigningStart(cls).AddDays(-3) || today > CollegeWorld.EarlySigningEnd(cls) || now.Open <= 0) return null;
                int offers = c.OffersOut(team, cls);
                return new(key, "Recruits can sign from " + Day(CollegeWorld.EarlySigningStart(cls)).Split(", ")[^1],
                    $"Until {CollegeWorld.EarlySigningEnd(cls).ToString("MMM d", CultureInfo.InvariantCulture)} a high-school senior who picks us signs at once. "
                    + (offers == 0 ? "We haven't offered anyone a place yet, and nobody can pick us without an offer." : $"We have {offers} offer{(offers == 1 ? "" : "s")} out: bringing one of them here on an official visit is the best push."), "Recruiting", "Open Recruiting");
            case Grown:
                // From December each month has its own step.
                if (games == 0 || today.Month == 12 || marks.Contains(Done(Signing)) is false && today <= CollegeWorld.EarlySigningEnd(cls) && now.Open > 0) return null;
                return Better(team) is { } up ? new(key, "See who is getting better", $"{up} since the season began. Young players improve on the first of each month, and playing more helps. See how much better each one can still get.", "Roster", "See who can grow") : null;
            case Boss:
                if (games < BossAfter || s.Job.Current is not { } e) return null;
                var rec = s.MyRecord;
                return new(key, "See how your athletic director judges you", $"We're {rec.Wins}-{rec.Losses}. The goal is about {e.TargetWins} wins in the regular season, and the big review comes when it ends, so {(rec.Wins * 2 < rec.Games ? "a slow start isn't a disaster" : "a good start doesn't settle it")}. Games in our own conference start in January.", "Program", "Open Program");
            case GrownDecember:
            case GrownJanuary:
                // The first two weeks of its month.
                if (games == 0 || today.Month != (key == GrownDecember ? 12 : 1) || today.Day > 14 || Better(team) is not { } since) return null;
                return new(key, $"{today.ToString("MMMM", CultureInfo.InvariantCulture)} 1: see who is getting better", $"{since} since the season began. The next one is {today.AddMonths(1).ToString("MMM", CultureInfo.InvariantCulture)} 1. What each man works on decides where he improves, and you can change it any time.", "Roster", "See who can grow");
            case Class:
                if (games == 0 || !s.TrailOpen || today <= CollegeWorld.EarlySigningEnd(cls) || today > CollegeWorld.EarlySigningEnd(cls).AddDays(21)) return null;
                var won = c.ClassOf(cls).Where(p => c.Recruits[p.Id].CommittedTo == team.Id).OrderBy(p => c.Recruits[p.Id].Rank).ToList();
                if (won.Count == 0 && now.Open == 0) return null;
                string names = won.Count switch { 0 => "", 1 => won[0].Name, 2 => $"{won[0].Name} and {won[1].Name}", _ => $"{won[0].Name}, {won[1].Name} and {won.Count - 2} more" };
                string signing = CollegeWorld.SigningDay(cls).ToString("MMMM d", CultureInfo.InvariantCulture);
                string next2 = c.OffersOut(team, cls) == 0 ? "We have no offers out, and nobody can pick us without one: offer a place to the ones you like."
                    : staffRecruits ? "Call the ones you like best yourself; I use the hours you leave." : "Keep calling the ones you like.";
                string left = now.Open == 0 ? "Every place for next season is taken." : $"{now.Open} {(now.Open == 1 ? "place is" : "places are")} still open. Recruits can pick a school in any week until {signing}, and most who are left decide in March and April. {next2}";
                // A man who picked us after the early period hasn't signed: another school can still turn him.
                int unsigned = won.Count(p => !CollegeWorld.Signed(c.Recruits[p.Id], today));
                string sure = unsigned == 0 ? "" : unsigned == won.Count ? $" {(unsigned == 1 ? "He hasn't" : "They haven't")} signed yet, so {(unsigned == 1 ? "he" : "they")} can still change {(unsigned == 1 ? "his mind" : "their minds")} until {signing}." : $" {unsigned} of them {(unsigned == 1 ? "hasn't" : "haven't")} signed yet and can still change {(unsigned == 1 ? "his mind" : "their minds")} until {signing}.";
                return won.Count == 0
                    ? new(key, "Nobody has picked us yet, and there's time", left, "Recruiting", "Open Recruiting")
                    : new(key, won.Count == 1 ? "One recruit has picked us" : $"{won.Count} recruits have picked us", $"{names} {(won.Count == 1 ? "wants" : "want")} to play for us next season.{sure} {left}", "Recruiting", "See your recruits");
            case Conference:
                if (FirstConferenceGame(s.MyGames()) is not { } first || first.Date < today || first.Date.DayNumber - today.DayNumber > 7 || s.MyConference is not { } conf) return null;
                int places = c.TournamentPlaces(conf.Key), members = s.MyStandings.All().Count;
                return new(key, $"Our first conference game is {(first.Date == today ? "today" : Day(first.Date))}",
                    $"From here we play the other teams of our own league, the {conf.Short}{(LevelStart(c, conf.Key, first.Date) ? ", and everyone starts level again" : "")}. {(places < members ? $"The best {places} of {members} go to its tournament in March" : "Everyone goes to its tournament in March")}. Win that, and we're in March Madness, whatever our record is.", "Standings", "See the table");
            case Rival:
                if (games == 0 || next?.Rivalry is not { } rivalry || next.Opponent.Id != RivalId(s) || next.Date < today || next.Date.DayNumber - today.DayNumber > 7) return null;
                string series = c.SeriesLine(team.Id, next.Opponent.Id) is { } line ? $"{line}." : "It's your first meeting as coach here.";
                return new(key, $"{(next.Date == today ? "Today" : "Next game")}: our rival, {next.Opponent.City}", $"{(next.Date == today ? "We" : $"On {Day(next.Date)} we")} play {Where(next)}, {rivalry.Label}. {series} With \"Watch games\" ticked at the top you can follow it live.", null, next.Date == today ? "Open the game" : "Go to game day")
                    { Here = next.Date == today ? WatchOrSkip : "" };
            default: return null;
        }
    }

    /// <summary>Nobody in the conference has played a conference game before that day (an odd-sized one gives a team a day off each round).</summary>
    private static bool LevelStart(CollegeWorld c, string conference, DateOnly day) =>
        !c.Season.Games.Any(g => g.Stage == "Conference" && g.Date < day && c.ConferenceOf.GetValueOrDefault(g.HomeId) == conference);

    /// <summary>The rival the welcome letter names; a program can have several, and an in-state neighbour isn't all of them.</summary>
    internal static int? RivalId(GameSession s) => s.World.College!.RivalsOf(s.HumanTeam.Id).Select(r => (int?)r.RivalId).FirstOrDefault();

    private const string WatchOrSkip = "Press \"Watch live\" to see it on the court, or \"Simulate to the result\" for the score. I run the bench either way.";

    /// <summary>"A +2, B +1, C +1 and 4 more": who has gained ability since the season began, or null while nobody has.</summary>
    private static string? Better(Model.Team team)
    {
        var up = team.Roster.Where(p => p.Growth is { Grown: > 0 }).OrderByDescending(p => p.Growth!.Grown).ThenBy(p => p.Id).ToList();
        return up.Count == 0 ? null : $"{string.Join(", ", up.Take(3).Select(p => $"{p.Name} +{p.Growth!.Grown}"))}{(up.Count > 3 ? $" and {up.Count - 3} more" : "")}";
    }

    /// <summary>The first game in your own conference, or null once it is played.</summary>
    internal static MyGame? FirstConferenceGame(IEnumerable<MyGame> mine) => mine.Where(g => g.Group == ScheduleFilter.Conference).MinBy(g => g.Date) is { Played: false } first ? first : null;

    /// <summary>This job's welcome letter: "Welcome to the job" in a new career, "Welcome to ..." the club after a move.</summary>
    public static InboxMessage? LetterOf(GameSession s) => s.Inbox.Where(m => m.Date >= s.Job.HiredOn && m.Category == "Board" && m.Title.StartsWith("Welcome to ", StringComparison.Ordinal)).MinBy(m => m.Id);
    private static string Seen(string key) => "month:seen-" + key;
    internal static string Day(DateOnly d) => d.ToString("ddd, MMM d", CultureInfo.InvariantCulture);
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
            case "Recruiting": Open(Recruit, Seen(Recruit)); Open(Signing, Done(Signing)); Open(Class, Done(Class)); break;
            case "Standings" or "College standings": Open(Conference, Done(Conference)); break;
        }
        if (add.Count == 0) return false;
        FirstWeek.Marks(s, progress).UnionWith(add);
        return true;
    }

    /// <summary>Whether the guide is on for this coach: not hidden, and he didn't ask for less help.</summary>
    internal static bool On(GameSession s, GuideProgress progress, GuideLevel level) =>
        level is not (GuideLevel.Experienced or GuideLevel.StrategyOnly) && Applies(s) && !FirstWeek.Peek(s, progress).Contains(Hidden);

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
