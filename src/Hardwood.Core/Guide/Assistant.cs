using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Guide;

/// <summary>How much the assistant explains (decision #118). Auto grows with you.</summary>
public enum GuideLevel { Auto, Beginner, Experienced, StrategyOnly }

/// <summary>Where the assistant thinks you are: learning the screens, playing seasons, or past that.</summary>
public enum GuideStage { Beginner, Experienced, Strategy }

/// <summary>Something to do now, most urgent first. <see cref="Page"/> is the page that does it (null: just press Continue).</summary>
public sealed record GuideTask(string Key, int Priority, string Title, string Detail, string? Page)
{
    /// <summary>H388: whether the panel tags this task NEEDS YOU. Unread mail is worth reading but holds nothing (the Inbox says
    /// "Nothing waiting on you"), so it ranks among the soon tasks without the tag.</summary>
    public bool NeedsYou => Step == null && Priority < 30 && !Key.StartsWith("inbox-", StringComparison.Ordinal) && !Key.StartsWith("scout-", StringComparison.Ordinal);
    /// <summary>A question that must be answered today (only a question's card has a day of its own).</summary>
    public bool DueToday { get; init; }
    /// <summary>Run 598: the first month's step this card stands for, with its own buttons (null: any other card).</summary>
    public FirstMonthStep? Step { get; init; }
    /// <summary>Run 601: the player the card is about: its button opens the Squad page at him (null: the page as it is).</summary>
    public Player? About { get; init; }
    /// <summary>Run 601: the button's own words ("" goes by the page).</summary>
    public string Button { get; init; } = "";
    /// <summary>H388 (bug run B13): the one word for how pressing a task is. Home's list and the assistant's card both read it: Home said
    /// SOON beside the card's NEEDS YOU for the same thing.</summary>
    public string Tag => Key.StartsWith("scout-", StringComparison.Ordinal) ? "GAME" : Step != null ? "INFO" : Priority <= 10 || DueToday ? "URGENT" : NeedsYou ? "SOON" : "INFO";
}

public sealed record GuideAdvice(GuideStage Stage, string Headline, IReadOnlyList<GuideTask> Tasks, string PageTitle, string PageTip, IReadOnlyList<string> Strategy,
    string LastGameTitle = "", IReadOnlyList<string>? LastGameWhy = null);

/// <summary>A strategy note with a key that stays the same while its point does (for "don't repeat yourself").</summary>
public sealed record StrategyNote(string Key, string Text);

/// <summary>What the player has seen and done, kept with the app settings (it's the person who learns, not the save).</summary>
public sealed class GuideProgress
{
    public HashSet<string> PagesSeen { get; set; } = new();
    public HashSet<string> Dismissed { get; set; } = new();
    public int DaysPlayed { get; set; }
    public int SeasonsPlayed { get; set; }
    /// <summary>On how many different days each strategy note has been shown; a note goes quiet after three (critic review #2).</summary>
    public Dictionary<string, int> NoteDays { get; set; } = new();
    public Dictionary<string, int> NoteLastDay { get; set; } = new();
    /// <summary>Run 307 (T4): Home's first-week strip, per job (<see cref="FirstWeek.Key"/>): what you handed off, looked at or hid.</summary>
    public Dictionary<string, HashSet<string>> FirstWeek { get; set; } = new();
}

/// <summary>
/// The in-game assistant (decisions #115-118): reads your situation and says what to do next, explains the page you're
/// on, and offers strategy, in the voice of your assistant coach. Everything comes from the save; nothing is hidden
/// information (every player's ratings are exact: there is no scouting fog).
/// </summary>
public static class Assistant
{
    /// <summary>Days of play before Auto moves from beginner help to the experienced level.</summary>
    public const int BeginnerDays = 45;
    /// <summary>Below this confidence the assistant says the board is losing patience (the Board page's line agrees, H536).</summary>
    public const double BoardPatienceLine = 40;
    /// <summary>H557 (run 432): a hurt starter is a heads-up, not NEEDS YOU (under 30): the engine already stands someone in.</summary>
    public const int HurtStarterPriority = 32;
    /// <summary>Run 471: players away on national duty are a heads-up too (the engine plays around them).</summary>
    public const int DutyPriority = 33;
    /// <summary>S3 part 2 (run 505): a tired starter before the next game is a heads-up too: resting him is the coach's call.</summary>
    public const int TiredPriority = 34;

    /// <summary>K91 (run 569): money waiting in the booster fund is a heads-up too: saving it is a fair choice.</summary>
    public const int FundPriority = 35;

    /// <summary>H850 (run 554): the promotion playoff's card: first on the list, a game to play and not a chore (so no NEEDS YOU).</summary>
    public const string PromotionKey = "scout-promotion-";

    /// <summary>H690 (run 556): the card for a star who misses the playoff games ahead: news for the next game, not a chore. The key carries the
    /// men and the day the first is back, so a card dismissed says nothing about the next injury.</summary>
    public const string StarOutKey = "scout-star-";

    /// <summary>The headline when a card on the list is about the games that decide the season (the promotion playoff, then a star out of the
    /// playoffs); null otherwise. Home's headline reads it too.</summary>
    public static string? GameNews(GameSession s, IEnumerable<GuideTask> tasks)
    {
        var keys = tasks.Select(t => t.Key).ToList();
        if (keys.Any(k => k.StartsWith(PromotionKey, StringComparison.Ordinal))) return "The promotion playoff decides our season.";
        return keys.Any(k => k.StartsWith(StarOutKey, StringComparison.Ordinal)) && s.PlayoffStarsOut is { Count: > 0 } o ? $"We play on without {Names(o)}." : null;
    }

    public static GuideStage StageFor(GuideLevel level, GuideProgress progress) => level switch
    {
        GuideLevel.Beginner => GuideStage.Beginner,
        GuideLevel.Experienced => GuideStage.Experienced,
        GuideLevel.StrategyOnly => GuideStage.Strategy,
        _ => progress.SeasonsPlayed >= 1 ? GuideStage.Strategy : progress.DaysPlayed < BeginnerDays ? GuideStage.Beginner : GuideStage.Experienced,
    };

    public static GuideAdvice Advise(GameSession s, string page, GuideLevel level, GuideProgress progress, bool rotationHolds = false, Player? heldBy = null)
    {
        var stage = StageFor(level, progress);
        int day = s.Today.DayNumber;
        // Run 601: the card about one unhappy man is on Home's own list, so on Home the panel doesn't say it again.
        var tasks = OneMoodCard(Tasks(s, stage, progress).Where(t => page != "Home" || t.About == null), t => !progress.Dismissed.Contains(t.Key) && ReminderDue(s, t, progress, day)).Where(t => !progress.Dismissed.Contains(t.Key) && ReminderDue(s, t, progress, day)).OrderBy(t => t.Priority).ToList();
        // H686 (run 512): what holds Continue is the panel's first card, with the reason. Before, "One thing needs you before we
        // play on" sat over "The board is losing patience" alone, and nothing said why Clarkson had to come out.
        if (rotationHolds && heldBy != null)
        {
            // Review (run 512): the heads-up "X is hurt: Y starts instead" says nothing holds, so it goes while the hold card shows.
            tasks.RemoveAll(t => t.Key.StartsWith("hurt-", StringComparison.Ordinal) && t.Key[5..].Split('.').Contains(heldBy.Id.ToString())
                || t.Key.StartsWith($"{StarOutKey}{heldBy.Id}-", StringComparison.Ordinal));   // the only star out: a card for two still names the other
            tasks.Insert(0, HoldCard(s, heldBy));
            // H654 (run B4): the game-day card doesn't say "Press Continue" beside "Fix rotation first".
            int game = tasks.FindIndex(t => t.Key.StartsWith("scout-", StringComparison.Ordinal) && t.Detail.EndsWith(PlayOn, StringComparison.Ordinal));
            if (game >= 0) tasks[game] = tasks[game] with { Detail = tasks[game].Detail.Replace(PlayOn, WaitsForYou) };
        }
        // Run 598: a first month shows one next step, first on the list; what the step is about isn't listed twice.
        string headline = Headline(s, tasks, rotationHolds, FirstWeek.Shows(s, progress));
        if (!rotationHolds && FirstMonth.Current(s, progress, level) is { } step)
        {
            tasks.RemoveAll(t => OfStep(t, step));
            if (!tasks.Any(t => t.Priority <= 10 && !t.Key.StartsWith("scout-", StringComparison.Ordinal))) headline = Worry(s) is { } w ? $"Here's what I'd do next, but {w}." : "Here's what I'd do next.";
            tasks.Insert(0, FirstMonth.Card(step));
        }
        var (title, tip) = PageTip(page, stage, s.Employed && s.InCollege);
        if (page == "Transactions" && stage == GuideStage.Beginner && !s.InCollege && !TradesOpen(s)) tip = NoTradesPageTip;   // H369
        var notes = new List<string>();
        foreach (var n in StrategyNotes(s, stage))
        {
            int shown = progress.NoteDays.GetValueOrDefault(n.Key);
            if (shown >= MaxNoteDays) continue;
            if (progress.NoteLastDay.GetValueOrDefault(n.Key) != day) { progress.NoteDays[n.Key] = shown + 1; progress.NoteLastDay[n.Key] = day; }
            notes.Add(n.Text);
        }
        var (gameTitle, why) = LastGame(s);
        return new GuideAdvice(stage, headline, tasks, title, tip, notes, gameTitle, why);
    }

    /// <summary>Run 598: a card that says what the first month's step says: the unread mail beside the letter.</summary>
    public static bool OfStep(GuideTask t, FirstMonthStep step) => step.Key == FirstMonth.Letter && t.Key.StartsWith("inbox-", StringComparison.Ordinal);

    /// <summary>H687 (run 560): chemistry under this, or this many unhappy men, is a locker room in pieces.</summary>
    public const double RoomLine = 40;
    public const int RoomUnhappy = 5;

    /// <summary>H687 (run 560): one card about the mood, not two: the room's while it shows, else the unhappy men's.</summary>
    public static List<GuideTask> OneMoodCard(IEnumerable<GuideTask> tasks, Func<GuideTask, bool> shows)
    {
        var all = tasks.ToList();
        if (all.Any(t => t.Key.StartsWith("room-", StringComparison.Ordinal) && shows(t))) all.RemoveAll(t => t.Key.StartsWith("morale-", StringComparison.Ordinal));
        return all;
    }

    /// <summary>H687 (run 560): a locker room in pieces is a card with its reason ("Nothing urgent" sat over chemistry 36 and seven unhappy
    /// men). A new month brings a dismissed one back. Null when the room holds, and once the season is over.</summary>
    internal static GuideTask? RoomInPieces(GameSession s, Team team)
    {
        if (s.MyGamesDone || team.Roster.Count == 0) return null;
        // The Squad page's count and Home's: an unhappy man reads under 50.
        // K37 A: a man who has soured for the season has said his piece.
        var low = Low(s, team);
        bool cold = team.Chemistry < RoomLine;
        if (!cold && low.Count < RoomUnhappy) return null;
        var worst = People.PeopleEngine.ChemistryFactors(team, s.InCollege).Where(f => f.effect <= -2).OrderBy(f => f.effect).Take(2)
            .Select(f => People.PeopleEngine.LowerReason(f.reason, team)).ToList();
        string who = low.Count == 0 ? "" : (low.Count > 2 ? $"{low[0].Name}, {low[1].Name} and {low.Count - 2} more" : Names(low)) + $" {(low.Count == 1 ? "is" : "are")} unhappy. ";
        return new($"room-{s.Seed}-{team.Id}-{s.Today.Year}-{s.Today.Month}", 13,
            cold ? $"The locker room is falling apart: chemistry {team.Chemistry:0}" : $"{low.Count} players are unhappy",
            who + (worst.Count > 0 ? $"What hurts the room: {string.Join("; ", worst)}. " : "")
            + (low.Count > 0 ? "Unhappy players play below themselves. Talk to them on the Squad page: it shows why, and a promise helps if you can keep it."
                : "A room like that costs you on the floor. The Squad page shows each man's mood and what moves it."), "Squad");
    }

    /// <summary>The men a room's card counts, the unhappiest first.</summary>
    internal static List<Player> Low(GameSession s, Team team) => team.Roster.Where(p => People.PeopleEngine.MoraleShown(p.Morale) < 50 && !s.CollegeCareerOver(p)
        && !(p.BoostReason == People.PeopleEngine.SouredReason && p.BoostUntil > s.Today)).OrderBy(p => p.Morale).ThenBy(p => p.Id).ToList();

    /// <summary>H686 (run 512): the card for a hurt player left in the rotation you set (it holds Continue). Never dismissed.</summary>
    public static GuideTask HoldCard(GameSession s, Player p)
    {
        var next = s.NextClubGame;
        string back = p.Injury is { } inj && inj.IsOut(s.Today) ? $" (out until {inj.BackOn(s.Today)})" : p.OutShort(s.Today) is { Length: > 0 } o ? $" ({o})" : "";
        return new($"rotation-hold-{p.Id}", 1, $"Take {p.Name} out of your rotation",
            $"He can't play{back} and is still in the rotation you set{(next != null ? $" for {next.Date:MMM d}" : "")}. The game waits until he's out: "
            + "drag a fit player onto his spot on Rotation, or press Suggest rotation.", "Rotation");
    }

    /// <summary>
    /// CS4 (run 129): standing reminders (the board's patience, staff contracts ending) are shown on at most
    /// <see cref="MaxReminderDays"/> days per season phase, then go quiet until the phase changes ("The AD is losing
    /// patience" sat on the panel 22-43 days and "N staff contracts end this summer" 42 days per three seasons). The board's
    /// reminder comes back once if confidence falls below 20.
    /// </summary>
    public const int MaxReminderDays = 2;

    /// <summary>The reminder's slot for this phase, or null for a task that isn't a standing reminder.</summary>
    public static string? ReminderSlot(GameSession s, GuideTask t)
    {
        // The progress is app-wide, so the slot names the career (seed and club) as well as the season and phase (review).
        string career = $"{s.Seed}-{s.HumanTeam.Id}-{s.League.Season}";
        if (t.Key.StartsWith("board-")) return $"remind:board{(s.Job.Confidence < 20 ? "-low" : "")}:{career}-{s.Phase}";
        if (t.Key.StartsWith("fund-", StringComparison.Ordinal)) return $"remind:fund:{career}-{s.Phase}";   // K91 (run 569)
        if (t.Key.StartsWith("staffdeal-")) return $"remind:staffdeal:{career}"; // one decision a summer: once a season
        // K37 (run 208): a missing staff role is a standing reminder too ("Hire an assistant coach" sat on the panel 30 days).
        if (t.Key.StartsWith("staff-")) return $"remind:{t.Key}:{career}";   // H300 (run 375): once a season for each vacancy ("Hire an assistant coach" came back every phase)
        // K37's leftover (run 220): an unhappy player is named on at most two days per spell and phase ("Devante Summers is
        // unhappy" sat on the panel 23 times); the Squad page keeps his mood, and a new name starts a new reminder.
        if (t.Key.StartsWith("room-")) return $"remind:{t.Key}";   // H687 (run 560): its key is the career's month
        if (t.Key.StartsWith("morale-")) return $"remind:{t.Key}:{career}-{s.Phase}";
        return null;
    }

    /// <summary>Run 603: a standing reminder that has had its days this phase. Home asks, so it goes quiet there when the panel does ("The booster
    /// fund covers a better arena" sat on Home every day from Nov 8). Reads only.</summary>
    public static bool ReminderQuiet(GameSession s, GuideTask t, GuideProgress progress) =>
        ReminderSlot(s, t) is { } slot && progress.NoteDays.GetValueOrDefault(slot) >= MaxReminderDays && progress.NoteLastDay.GetValueOrDefault(slot) != s.Today.DayNumber;

    private static bool GymToo(Team team, double prestige, FacilityKind first) =>
        first == FacilityKind.Arena && College.ProgramBuilding.AffordableOf(team, prestige, FacilityKind.Practice) != null;

    private static string FundTitle(Team team, double prestige, FacilityKind first) =>
        $"We can afford a better {(first == FacilityKind.Practice ? "practice gym" : GymToo(team, prestige, first) ? "arena or practice gym" : "arena")}";

    /// <summary>Run 603 (Danny's first session): whether it's a good idea comes first, because Home shows only the first sentence; then what each
    /// building does and costs.</summary>
    private static string FundWords(GameSession s, Team team, double prestige, (FacilityKind Kind, int Level, long Cost) build)
    {
        static string M(long v) => College.ProgramBuilding.Money(v);
        static string Gym(long cost) => $"a better practice gym costs {M(cost)}, makes players grow faster and brings +{College.ProgramBuilding.GymAppeal:0} recruiting appeal";
        string lead = s.ProgramBuildsNow ? "Worth doing now: what we order before the season's first game is ready for it."
            : "Worth doing, and there's no hurry: what we order this season opens next summer.";
        var gym = College.ProgramBuilding.AffordableOf(team, prestige, FacilityKind.Practice);
        string what = build.Kind == FacilityKind.Practice ? Gym(build.Cost) + "."
            : $"a better arena costs {M(build.Cost)} and brings +{College.ProgramBuilding.ArenaAppeal:0} recruiting appeal"
              + (gym is { } g ? $"; {Gym(g.Cost)}.{(s.ProgramBuildsNow ? "" : " One project at a time.")}" : ".");
        return $"{lead} The booster fund holds {M(College.ProgramBuilding.FundOf(team, prestige))}: {what}";
    }

    private static bool ReminderDue(GameSession s, GuideTask t, GuideProgress progress, int day)
    {
        if (ReminderSlot(s, t) is not { } slot) return true;
        int shown = progress.NoteDays.GetValueOrDefault(slot);
        if (progress.NoteLastDay.GetValueOrDefault(slot) == day) return true;
        if (shown >= MaxReminderDays) return false;
        progress.NoteDays[slot] = shown + 1; progress.NoteLastDay[slot] = day;
        return true;
    }

    /// <summary>A strategy note is shown on at most this many days (its key changes when the situation does).</summary>
    public const int MaxNoteDays = 3;

    // ------------------------------------------------------------------------------------------
    // Why the last game went the way it did (critic review #2: "the assistant never says why")

    public static (string title, IReadOnlyList<string> why) LastGame(GameSession s)
    {
        if (!s.Employed) return ("", Array.Empty<string>());
        var g = s.MyGames().LastOrDefault(x => x.Played && x.Result != null);
        if (g?.Result is not { } r || s.Today.DayNumber - g.Date.DayNumber > 6) return ("", Array.Empty<string>());
        var us = r.Home.Team == s.HumanTeam ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        bool won = us.Points > them.Points;
        // K86/K82 (run 502): a loss that knocked us out of something isn't "nothing to panic about".
        string? ended = won ? null : Ended(s, g, us.Points, them.Points);
        var why = Factors(us, them, won, live: false, ended);
        string title = $"Last game: {(won ? "W" : "L")} {us.Points}-{them.Points} {g.At} {g.Opponent.Abbreviation}";
        return (title, why);
    }

    /// <summary>K86/K82 (run 502): the line for a loss that ended something: a National Cup exit, or the season's last game
    /// in the playoffs (a decider). Null for any other loss.</summary>
    internal static string? Ended(GameSession s, MyGame g, int us, int them)
    {
        int by = them - us;
        string margin = by <= 3 ? $"by {by}, one basket short" : $"by {by}";
        if (g.Competition == NationalCup.Name)
            return g.Opponent is { } o && s.UsTier(o.Id) is var t and > 0 && t > s.UsTier(s.HumanTeam.Id)
                ? $"Out of the {NationalCup.Name} {margin}, to a club from a lower tier: a giant-killing, and we were the giant."
                : $"Out of the {NationalCup.Name} {margin}. One game, no second chance.";
        if (g.Stage != "Regular season" && s.MyGamesDone)
            return $"That's the season over, {margin}. {(s.InCollege ? "Next year's team is the job now" : "It hurts tonight; the summer starts now")}.";
        return null;
    }

    /// <summary>The three things that decided a game (or, live, are deciding it), from our side: <paramref name="ahead"/> is
    /// whether we won (or lead), so each edge is weighed by whether it helped the result.</summary>
    public static List<string> Factors(Engine.TeamBox us, Engine.TeamBox them, bool ahead, bool live, string? ended = null)
    {
        bool won = ahead;
        var factors = new List<(double weight, string text)>();
        void Add(double edge, string good, string bad) { if (Math.Abs(edge) >= 1) factors.Add((won ? edge : -edge, edge > 0 ? good : bad)); }
        int to = them.Turnovers - us.Turnovers;
        Add(to * 1.1, $"We won the turnover battle ({us.Turnovers} to {them.Turnovers}).", $"Turnovers: we gave it away {us.Turnovers} times to their {them.Turnovers}.");
        int reb = (us.OReb + us.DReb) - (them.OReb + them.DReb);
        Add(reb * 0.8, $"We owned the glass ({(us.OReb + us.DReb)}-{(them.OReb + them.DReb)}, {us.OReb} offensive).", $"They out-rebounded us {(them.OReb + them.DReb)}-{(us.OReb + us.DReb)} ({them.OReb} offensive boards).");
        double our3 = us.ThreePA == 0 ? 0 : (double)us.ThreePM / us.ThreePA, their3 = them.ThreePA == 0 ? 0 : (double)them.ThreePM / them.ThreePA;
        Add((our3 - their3) * 40, $"Shooting from three: {us.ThreePM}/{us.ThreePA} against their {them.ThreePM}/{them.ThreePA}.", $"They shot {them.ThreePM}/{them.ThreePA} from three to our {us.ThreePM}/{us.ThreePA}.");
        Add((us.FTA - them.FTA) * 0.4, $"We got to the line {us.FTA} times to their {them.FTA}.", $"They got to the line {them.FTA} times to our {us.FTA}.");
        var ourTop = us.Lines.OrderByDescending(l => l.Points).First();
        var theirTop = them.Lines.OrderByDescending(l => l.Points).First();
        int hurt = live ? 18 : 30, carried = live ? 18 : 28;
        if (theirTop.Points >= hurt) factors.Add((won ? -2 : 4, $"{theirTop.Player.Name} {(live ? "is hurting us" : "hurt us")}: {theirTop.Points} points." + (won ? (live ? " Keep a body on him." : " We survived it.") : live ? " Put a stopper on him." : " Put a stopper on him next time.")));
        if (ourTop.Points >= carried) factors.Add((won ? 4 : 1, $"{ourTop.Player.Name} {(live ? "is carrying us" : "carried us")} with {ourTop.Points}."));
        // H899 (run 564): the men who didn't start, as the box score and the desk count them (this was everyone outside the five who played most).
        int bench = Season.PostgameDesk.BenchPoints(us), theirBench = Season.PostgameDesk.BenchPoints(them);
        Add((bench - theirBench) * 0.25, $"The bench outscored theirs {bench}-{theirBench}.", $"Their bench outscored ours {theirBench}-{bench}.");
        if (ended != null) factors.Add((10, ended));   // K86 (run 502): the exit leads the read
        else if (!live && Math.Abs(us.Points - them.Points) <= 4) factors.Add((3, won ? "A coin flip at the end that went our way." : "Lost a coin flip at the end: nothing to panic about."));
        // H1116 (bug run B17): after the game the list says why it ended as it did, so what went the other way is left out ("Last game: W 95-89
        // … Their bench outscored ours. They shot 14/27 from three to our 12/30."). During a game it stays: it is what to watch.
        if (!live && factors.Any(f => f.weight > 0)) factors.RemoveAll(f => f.weight <= 0);
        return factors.OrderByDescending(f => f.weight).Take(3).Select(f => f.text).ToList();
    }

    /// <summary>
    /// K10 (run 136, critic review #17): during a live game the panel reads this game, not the last one. Before, Boston
    /// trailing 49-82 in the third quarter saw "Nothing urgent … Last game: W 113-107". Returns the headline ("Live, Q3 6:12:
    /// we trail 49-82"), the title of the why-list and up to three things deciding it so far (none before the first points).
    /// </summary>
    public static (string Headline, string Title, IReadOnlyList<string> Why) LiveRead(Engine.GameResult r, Team me, string period, string clock, bool complete)
    {
        var us = r.Home.Team == me ? r.Home : r.Away;
        var them = us == r.Home ? r.Away : r.Home;
        int a = us.Points, b = them.Points, gap = a - b;
        string where = complete ? "Final" : clock.Length == 0 ? period : $"Live, {period} {clock}";   // H703 (run B6): "Halftime", not "Live, Q3 0:00"
        string state = complete ? (gap > 0 ? $"we won {a}-{b}" : $"we lost {a}-{b}")
            : a + b == 0 ? "no score yet" : gap > 0 ? $"we lead {a}-{b}" : gap < 0 ? $"we trail {a}-{b}" : $"tied {a}-{a}";
        string urge = complete || a + b == 0 ? ""
            : gap <= -15 ? " Something has to change: pause and look at the five and the tactics."
            : gap <= -8 ? " We need a run."
            : gap >= 15 ? " In control: think about resting the starters."
            : "";
        string headline = $"{where}: {state}." + urge;
        if (a + b == 0) return (headline, "", Array.Empty<string>());
        string title = $"{(complete ? "This game" : "So far")} against {them.Team.Abbreviation}";
        return (headline, title, Factors(us, them, gap >= 0, live: !complete));
    }

    // ------------------------------------------------------------------------------------------
    // What to do next

    private const string WaitsForYou = "The game waits for you first.";
    /// <summary>Run 600: no button named: on the day of a game you watch it reads "Open the game", else "Continue".</summary>
    private const string PlayOn = "Play on when you're ready.";

    /// <summary>H654 (run B4): what Home still lists after its card here has gone quiet (a reminder shows on two days a month): "Nothing urgent.
    /// Nothing needs you" sat beside "The board is losing patience" and beside four unhappy men. Null when all is well.</summary>
    public static string? Worry(GameSession s) => !s.Employed ? null
        : s.Job.Confidence < BoardPatienceLine && !s.GoalStillAlive ? s.InCollege ? "the athletic director is losing patience" : "the board is losing patience"
        : RoomTalk.Applies(s) ? RoomTalk.Now(s)?.Worry
        : RoomInPieces(s, s.HumanTeam) != null ? "the locker room needs work"
        : s.Phase != SessionPhase.Offseason && Unhappy(s) is { Count: > 0 } low ? $"{(low.Count == 1 ? "a man is" : $"{low.Count} men are")} unhappy"
        : null;

    /// <summary>The unhappy men a card names. K37 A (run 442): not a player who has soured for the season (he said his piece; the inbox told you
    /// once). H258: nor a senior whose career is over.</summary>
    private static List<Player> Unhappy(GameSession s) => s.InCollege && s.MyGamesDone ? new()   // H1096 (bug run B16): no minutes to talk about before the autumn
        : s.HumanTeam.Roster.Where(p => p.Morale < 35 && !s.CollegeCareerOver(p)
        && !(p.BoostReason == People.PeopleEngine.SouredReason && p.BoostUntil > s.Today)).OrderBy(p => p.Morale).ToList();

    private static string Headline(GameSession s, List<GuideTask> tasks, bool rotationHolds, bool firstWeek = false)
    {
        if (!s.Employed) return JobSearch(s).Headline;
        // H388 (run 374): only a question, a call-up that's due or a hurt player in your rotation holds the game, so only they "need you before we play on"; the
        // rest reads as Home's headline does.
        int holding = s.WaitingQuestions().Count + (s.CallUpStopDue ? 1 : 0) + (rotationHolds ? 1 : 0);
        if (holding > 0) return holding == 1 ? "One thing needs you before we play on." : $"{holding} things need you before we play on.";
        // H575 (run 456): one voice on day one. While Home's first-week strip shows its steps, the assistant points to it rather
        // than saying "Ready to play on" beside three "To do" steps.
        // H687 (run 560): the room's card goes quiet after two days a month, but it is never "nothing urgent".
        string calm = s.SeasonStartHold() != null ? "The new season waits for our roster." : Worry(s) is { } worry ? $"Nothing holds the game, but {worry}." : "Nothing urgent. We're good to play on.";
        if (firstWeek && !tasks.Any(t => t.Priority <= 10 && !t.Key.StartsWith("scout-")))
            return "First week: set the steps on Home, or hand them to me. All optional.";
        if (GameNews(s, tasks) is { } news && !tasks.Any(t => t.Priority <= 10 && !t.Key.StartsWith("scout-"))) return news;
        return tasks.Any(t => t.Priority <= 10 && !t.Key.StartsWith("scout-")) ? "Ready to play on, but one thing is urgent."
            : tasks.Any(t => t.Priority < 30) ? EasyLine(s)
            : calm;
    }

    /// <summary>H1057 (bug run B10): the headline over small jobs, the same from the assistant and on Home. No number: the two lists have
    /// different lengths, and "a couple of things" stood over one.</summary>
    public const string WhenYouHaveTime = "Ready to play on. The rest can wait until you have time.";

    /// <summary>H388 (bug run B13): the same, but it names what is wrong: "The rest can wait" stood over a board at 12 out of 100.</summary>
    public static string EasyLine(GameSession s) => Worry(s) is { } worry ? $"Ready to play on, but {worry}." : WhenYouHaveTime;

    /// <summary>A question with a natural deadline: it lapses by tomorrow, or your next game is today or tomorrow.</summary>
    public static bool QuestionDueToday(GameSession s, People.PendingDecision d) =>
        d.Expires <= s.Today.AddDays(1) || s.NextMyGame is { } g && g.Date <= s.Today.AddDays(1);

    /// <summary>Out of work: what the search needs today. H1117 (bug run B18): "Apply for a job" stayed the one urgent card when every application was
    /// in, and with an offer waiting, which is gone after a week.</summary>
    private static (string Headline, GuideTask Task) JobSearch(GameSession s)
    {
        static string On(DateOnly? d) => d is { } x ? x.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) : "";
        bool summer = s.Phase == SessionPhase.Offseason;
        var live = s.Job.Vacancies.Where(v => v.Status is "offered" or "applied" or "open").Select(v => (V: v, T: s.FindTeam(v.TeamId))).Where(x => x.T != null).ToList();
        var offers = live.Where(x => x.V.Status == "offered").OrderBy(x => x.V.DecideOn).ThenBy(x => x.V.TeamId).ToList();
        if (offers.Count > 0)
        {
            string by = summer ? "before the new season starts" : $"by {On(offers[0].V.DecideOn)}";
            string lapses = offers.Count == 1 ? "it lapses" : summer ? "they lapse" : "the first one lapses";
            return (offers.Count == 1 ? "We have a job offer, coach." : $"We have {offers.Count} job offers, coach.",
                new($"job-offer-{s.Seed}-{string.Join("-", offers.Select(x => $"{x.V.TeamId}.{x.V.DecideOn?.DayNumber}"))}", 1, offers.Count == 1 ? $"Answer {offers[0].T!.TheFullName}" : $"Answer {offers.Count} job offers",
                    (offers.Count == 1 ? $"They want you as head coach ({s.ContextOf(offers[0].T!).Name})." : $"{string.Join(", ", offers.Select(x => x.T!.FullName))} want you as head coach.")
                    + $" Accept or decline on the Board page {by}, or {lapses}.", "Board"));
        }
        var applied = live.Where(x => x.V.Status == "applied").ToList();
        int open = live.Count(x => x.V.Status == "open");
        if (applied.Count > 0)
        {
            string when = s.ClubsWaiting ? s.WaitsOutSummer ? "Clubs take their time over a coach just sacked: answers come once the summer is over."
                    : $"Clubs take their time over a coach just sacked: no answer before {On(s.Job.ClubsWaitUntil)}."
                : summer ? "They answer at the next step of the summer."
                : applied.Min(x => x.V.DecideOn) < s.Today ? "They answer any day now."   // a date from the summer
                : applied.Count == 1 ? $"They decide by {On(applied[0].V.DecideOn)}." : $"The first answer comes by {On(applied.Min(x => x.V.DecideOn))}.";
            return ("Our applications are in, coach.", new($"job-wait-{s.Seed}-{applied.Max(x => x.V.DecideOn)?.DayNumber}", 30, applied.Count == 1 ? "1 application is out" : $"{applied.Count} applications are out",
                when + (open > 0 ? $" {(open == 1 ? "One more job is" : $"{open} more jobs are")} open on the Board page." : " Nothing else is open now: press Continue."), "Board"));
        }
        // H183 (run 176): out of a college job, the assistant speaks college.
        // H785 (run 540): "The board let us go" was said to a coach who never had a job, and to one who resigned.
        string smaller = open == 0 ? "No job is open today. Clubs post one on the Board page when they change coach: press Continue."
            : "Open jobs are on the Board page; clubs choose by your reputation against their prestige, so smaller clubs answer first.";
        return ("We need a job, coach.", new(open == 0 ? "job-none" : "job", open == 0 ? 30 : 1, open == 0 ? "Wait for a job to open" : "Apply for a job", s.NeverCoached ? $"You're looking for your first job. {smaller}"
            : s.Coach.History.LastOrDefault() is { Ended: "Resigned" } ? $"We're between jobs. {smaller}"
            : s.RecentlySackedFromCollege
            ? "The athletic director let us go. " + (open == 0 ? smaller : "Open jobs are on the Board page; programs and clubs choose by your reputation against their prestige, so smaller programs answer first.")
            : $"The board let us go. {smaller}", "Board"));
    }

    public static IEnumerable<GuideTask> Tasks(GameSession s, GuideStage stage, GuideProgress progress)
    {
        var team = s.HumanTeam;
        var today = s.Today;
        if (!s.Employed)
        {
            yield return JobSearch(s).Task;
        }

        // Run 366: your nation's call-up: it holds the game once it's due. H389 (run 374): out of work too.
        if (s.MyCallUp is { Final: false } cu && !s.CallUpReady)
            yield return new($"callup-{cu.Key}-{s.CallUpStopDue}", s.CallUpStopDue ? 3 : 35, $"Pick {s.NationalJobState.Name}'s {(cu.AgeLimit is { } al ? $"U{al} " : cu.Youth ? "U23 " : "")}twelve",
                (s.CallUpStopDue ? $"The twelve for {cu.Event} is due now: the game waits for it. " : $"The call-up for {cu.Event} is open until {cu.Deadline:MMM d}. ")
                + (cu.AgeLimit is { } lim ? $"Under-{lim}s only ({International.YouthCups.EligibleLine(cu.Deadline.Year, lim)}), high-school prospects included: choose"
                   : cu.Youth ? $"Under-23s only ({International.U23Cup.EligibleLine(cu.Deadline.Year)}): choose" : "Choose")
                + " from every eligible player on the International page, or take my twelve there.", "International");
        if (!s.Employed) yield break;

        // ---- the offseason has its own steps
        if (s.Phase == SessionPhase.Offseason && s.Offseason is { } off)
        {
            if (off.Phase == OffseasonPhase.ReSigning && s.MyExpiring.Count > 0)
                yield return new($"resign-{today.Year}", 5, $"Decide on {s.MyExpiring.Count} expiring contract{(s.MyExpiring.Count == 1 ? "" : "s")}",
                    $"{Names(s.MyExpiring.OrderByDescending(p => p.CurrentAbility).Take(3))} {(s.MyExpiring.Count > 3 ? "and others are" : s.MyExpiring.Count == 1 ? "is" : "are")} out of contract. Offer what they ask to keep them, counter if it's too much, or let them go. Anyone you don't decide on leaves.", "Offseason");
            // D40 (run 42): the draft's "on the clock" is a task here, not a message of its own.
            if (off.Phase == OffseasonPhase.Draft && off.CollegeDraftOn && !off.DraftComplete && off.OnTheClock == team)
                yield return new($"draft-{today.Year}-{off.NextPickIndex}", 4, $"You're on the clock: pick {off.NextPickIndex + 1}",
                    $"{off.Prospects.Count} graduates remain. Choose one on the Offseason page (Draft), or press Continue and your scouts pick for you.", "Offseason");
            int min = RosterMin(s);
            // H742 (run 536): the season start's own hold (men signed for next season, in next season's league) and the contracts it
            // stops for, so "the roster is legal" is never said over a summer that can't be finished.
            int signed = team.Roster.Count(p => !s.MyExpiring.Contains(p));
            bool open = off.Phase == OffseasonPhase.FreeAgency && !s.InCollege;
            string? hold = open ? s.SeasonStartHold() : null;
            if (open && s.SummerStopDue && s.SummerStopOpen is { Count: > 0 } up)
                yield return new($"resign-{today.Year}", 5, $"Decide on {up.Count} expiring contract{(up.Count == 1 ? "" : "s")}",
                    $"{Names(up.Take(3))} {(up.Count > 3 ? "and others are" : up.Count == 1 ? "is" : "are")} out of contract, and the new season waits until each is decided."
                    + (hold != null && s.OverRosterMax == 0 ? $" {signed} are signed for next season and we need at least {s.NextSeasonRosterMin}: renew or sign {s.NextSeasonRosterMin - signed} more." : ""), "Offseason");
            else if (hold != null && s.OverRosterMax is int over and > 0)
                yield return new($"over-{today.Year}", 6, $"Release {over} player{(over == 1 ? "" : "s")}", hold, "Offseason");
            else if (off.Phase == OffseasonPhase.FreeAgency && team.Roster.Count < min)
                yield return new($"fa-{today.Year}", 6, $"Sign {min - team.Roster.Count} more player{(min - team.Roster.Count == 1 ? "" : "s")}",
                    $"We have {team.Roster.Count} and need at least {min}. Free agents and college graduates are on the Transactions page; check your wage room on the Board page first.", "Transactions");
            if (s.InCollege)
                yield return new($"college-summer-{today.Year}", 40, "Nothing to sign this summer",
                    "College programs don't sign pros. The seniors have graduated and the new class has enrolled (see Roster). There is nothing to sign until the new season.", "Roster");
            else if (off.Phase == OffseasonPhase.FreeAgency && team.Roster.Count >= min && hold == null && !s.SummerStopDue)
                yield return new($"summer-done-{today.Year}", 40, "Finish the summer when you're happy",
                    "The roster is legal. Keep shopping if you have money left, or start the new season.", null);
        }

        // ---- money and the market
        var bids = s.OpenBids.ToList();
        if (bids.Count > 0)
            yield return new($"{BidsKey}{bids.Count}-{today}", 8, $"Answer {bids.Count} transfer bid{(bids.Count == 1 ? "" : "s")}",
                $"Another club wants {Names(bids.Select(b => s.League.AllActivePlayers.Concat(team.Roster).FirstOrDefault(p => p.Id == b.PlayerId)).OfType<Player>().Distinct().Take(2))}. Accept, reject, or let it expire; "
                + (bids.Any(b => s.StarsOnShow().Any(p => p.Id == b.PlayerId))
                    ? "a bigger club's fee for one of your best players can fund two signings, or keep him for the push."
                    : "a fee can fund a replacement."), "Transactions") { Button = s.BidsToAnswer().Count > 0 ? DecideButton : "" };
        // Run 614: a club that asks to borrow one of your men had no card of its own, only "unread messages worth reading".
        var borrow = s.RequestsToAnswer();
        if (borrow.Count > 0)
            yield return new($"{LoanAskKey}{borrow.Count}-{today}", 12, borrow.Count == 1 ? "Answer a loan request" : $"Answer {borrow.Count} loan requests",
                $"{s.FindTeam(borrow[0].BorrowerId)!.TheFullNameCap} want to borrow {team.Roster.First(p => p.Id == borrow[0].PlayerId).Name}, for the games he'd get there. Lend him, keep him, or let it lapse on {borrow[0].Expires.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}.", "Transactions") { Button = DecideButton };
        // K78 (run 612): in a relegation place with January's window open, the market is the way out, and nothing here named it.
        if (s.SaleIdea() is { } sell)
            yield return new($"sell-{today.Year}", 31, $"Offer {sell.Name} for sale?",
                $"We're in a relegation place, and the window shuts on January 31. {s.SaleIdeaClubs} clubs would bid for him today. He earns {Budgets.Money(sell.Contract!.Salary)} a year: the fee and his wage would pay for help. Offer him on his own page, or under Bids for your players.", "Transactions");
        if (s.OverWageBudget)
            yield return new($"budget-{today.Year}", 20, "We're over the wage budget",
                $"Wages of ${s.MyCommittedWages / 1e6:F1}M against a budget of ${team.Money.WageBudget / 1e6:F1}M. The owner notices; trim the bench or sell before signing anyone.", "Board");

        // ---- the roster
        if (s.Phase != SessionPhase.Offseason)
        {
            int min = RosterMin(s);
            if (team.Roster.Count < min)
                yield return new($"short-{today}", 4, $"We're short: {team.Roster.Count} players",
                    $"A club needs at least {min}. Sign a free agent on the Transactions page.", "Transactions");
            // H940 (run 572): too few fit men for the next game: who plays hurt, or that nobody can.
            if (!s.MyGamesDone && s.NextClubGame is { } soon && soon.Date <= today.AddDays(1) && team.Roster.Count(p => p.PlaysFor(team, soon.Date)) is var fitMen and < Engine.Lineups.FullBench)
            {
                var limp = Engine.Lineups.PlayHurt(team, soon.Date);
                yield return new($"plays-hurt-{soon.Date:yyyyMMdd}", HurtStarterPriority - 1,
                    $"{fitMen} fit {(fitMen == 1 ? "man" : "men")} for {(soon.Date == today ? "tonight" : "tomorrow")}" + (limp.Count == 0 ? "" : $": {Names(limp)} {(limp.Count == 1 ? "plays" : "play")} hurt"),
                    limp.Count == 0 ? "Nobody who is hurt is close enough to fit to help, so the fit men share every minute."
                    : fitMen < 5 ? "We can't field five fit men, so somebody who is hurt starts."
                    : $"{(limp.Count == 1 ? "He makes" : "They make")} up the numbers off the bench. The fit men start and play the most, and anyone further from fit sits out.", "Rotation");
            }
            var chart = team.DepthChart;
            // H690 (run 556): a star out past the week of a playoff game was an INFO row like an ankle sprain's, and no row at all while the
            // rotation is the assistant's.
            var stars = s.PlayoffStarsOut;
            if (stars.Count > 0)
            {
                var lineup = Engine.Lineups.StartingFive(team, s.NextClubGame?.Date ?? today);
                var slots = stars.Select(p => chart?.Starters.IndexOf(p.Id) ?? -1).Where(i => i >= 0).ToHashSet();
                var ins = lineup.Count == 5 && chart?.Starters.Count == 5 ? lineup.Where((p, i) => slots.Contains(i) && !chart.Starters.Contains(p.Id)).ToList() : new List<Player>();
                yield return new($"{StarOutKey}{string.Join('.', stars.Select(p => p.Id))}-{stars.Min(p => p.Injury!.ReturnDate.DayNumber)}", 3, stars.Count == 1 ? $"{stars[0].Name} is {s.OutWords(stars[0])}" : $"{Names(stars)} are out",
                    (stars.Count == 1 ? "" : string.Join("; ", stars.Select(p => $"{p.Name} is {s.OutWords(p)}")) + ". ")
                    + (ins.Count > 0 ? $"{Names(ins)} {(ins.Count == 1 ? "starts" : "start")} instead. " : "")
                    + $"Look at who takes {(stars.Count == 1 ? "his" : "their")} minutes and shots.", "Rotation");
            }
            // H620 (run 474): once the club's season is over there's no next game to start, so no hurt-starter or ineligible card.
            if (chart != null && !s.MyGamesDone)
            {
                // H833 (run 550): who is out of the next game, as the Squad page's line asks, not who is hurt this morning.
                var gameDay = s.NextClubGame?.Date ?? today;
                var hurt = chart.Starters.Select(id => team.Roster.FirstOrDefault(p => p.Id == id)).OfType<Player>().Where(p => p.IsHurt(gameDay)).ToList();
                hurt.RemoveAll(p => stars.Contains(p));   // H690 (run 556): told on their own card
                if (hurt.Count > 0)
                {
                    // H557 (run 432): the engine already starts a healthy man in a hurt starter's slot (Lineups.StartingFive), so
                    // this is a heads-up that names him, not a NEEDS YOU item every day of the injury.
                    // Review: only the hurt men's slots (an ineligible starter's stand-in is told on his own line below).
                    var five = Engine.Lineups.StartingFive(team, gameDay);
                    var hurtSlots = hurt.Select(p => chart.Starters.IndexOf(p.Id)).ToHashSet();
                    var standIns = five.Count == 5 && chart.Starters.Count == 5
                        ? five.Where((p, i) => hurtSlots.Contains(i) && !chart.Starters.Contains(p.Id)).ToList() : new List<Player>();
                    yield return new($"hurt-{string.Join('.', hurt.Select(p => p.Id))}", HurtStarterPriority, $"{Names(hurt)} {(hurt.Count == 1 ? "is" : "are")} hurt: {(standIns.Count > 0 ? $"{Names(standIns)} {(standIns.Count == 1 ? "starts" : "start")} instead" : "the rotation covers")}",
                        hurt.Count == 1 ? "Until he's back the rotation starts the best healthy fit in his place. Pick someone else on the Rotation page if you prefer."
                            : "Until they're back the rotation starts the best healthy fits in their places. Pick others on the Rotation page if you prefer.", "Rotation");
                }
                // K101 (run 554): a man taken out while he was hurt, fit again and still on the bench behind a worse one.
                foreach (var t in FitAgain(s, team, chart, gameDay)) yield return t;
                // S3 part 2 (run 505; Danny: "resting a star is a real decision"): a tired starter, said once per game day.
                foreach (var t in TiredStarters(s, team, chart.Starters, today)) yield return t;
                // Run 176 (academics' polish): an ineligible starter gets his own line; he can't play until his date.
                var benched = chart.Starters.Select(id => team.Roster.FirstOrDefault(p => p.Id == id)).OfType<Player>()
                    .Where(p => !p.IsHurt(gameDay) && p.IsIneligible(gameDay)).ToList();
                if (benched.Count > 0)
                    yield return new($"inelig-{string.Join('.', benched.Select(p => p.Id))}", 10, $"{Names(benched)} {(benched.Count == 1 ? "is" : "are")} academically ineligible but still starting",
                        $"{(benched.Count == 1 ? "He sits" : "They sit")} out until {benched.Min(p => p.IneligibleUntil!.Value):MMM d} for {(benched.Count == 1 ? "his" : "their")} grades. Pick another starter on the Rotation page, or reset to the automatic rotation.", "Rotation");
            }
            // H571 (run 508 review): with no chart at all the rotation is the assistant's, and he rests men; the heads-up reads
            // the five the engine will pick for the next game.
            else if (chart == null && !s.MyGamesDone && s.NextClubGame is { } ng)
                foreach (var t in TiredStarters(s, team, Engine.Lineups.StartingFive(team, ng.Date).Select(p => p.Id).ToList(), today)) yield return t;
            // Run 471 (S2): players away with their national teams for a FIBA window, from three days before they leave.
            var duty = s.MyPlayersOnDuty.Where(p => p.AwayFrom is { } f && f <= today.AddDays(3)).ToList();
            if (duty.Count > 0)
            {
                var missed = duty.SelectMany(p => s.GamesMissed(p)).Select(g => g.Date).Distinct().Count();
                string with = duty.Select(p => p.AwayWith).Distinct().Count() == 1 ? $"with {duty[0].AwayWith}" : "with their national teams";
                var back = duty.Max(p => p.AwayUntil!.Value);
                yield return new($"duty-{string.Join('.', duty.Select(p => p.Id))}", DutyPriority,
                    $"{Names(duty)} {(duty.Count == 1 ? "is" : "are")} away {with} until {back:MMM d}",
                    // H880 (run 558): on the window's last day the games they missed are played, so "no games" was wrong.
                    (missed == 0 && duty.Any(p => s.MyGames().Any(g => g.Played && g.Date >= p.AwayFrom && g.Date <= p.AwayUntil)) ? "FIBA window: no more of our games to miss. "
                        : missed == 0 ? $"FIBA window: we have no games while {(duty.Count == 1 ? "he's" : "they're")} away. "
                        : $"FIBA window: {(duty.Count == 1 ? "he misses" : "they miss")} {missed} game{(missed == 1 ? "" : "s")} of ours. ")
                    + "The rotation plays the best fit in an away man's place; change it on the Rotation page if you prefer.", "Squad");
            }
            bool myTalks = RoomTalk.Applies(s);   // run 601: one card with one man to talk to, and no other about the mood
            if (myTalks && RoomTalk.Now(s, progress.Dismissed) is { } talk) yield return talk.Card;
            var unhappy = myTalks ? new List<Player>() : Unhappy(s);
            if (!myTalks && RoomInPieces(s, team) is { } room) yield return room;   // H687 (run 560): it stands in for the next card (OneMoodCard)
            if (unhappy.Count > 0)
                yield return new($"morale-{string.Join('.', unhappy.Select(p => p.Id))}", 15, $"{Names(unhappy.Take(2))} {(unhappy.Count == 1 ? "is" : "are")} unhappy",
                    s.InCollege
                        // K9 (run 165): a college player can't leave, so the mood stays in the room.
                        ? "Unhappy players play below themselves, and in college they can't leave, so it spreads through the locker room. Left alone, he takes it to his teammates, then settles or sours for the season. A talk on the Squad page shows why; a promise (minutes, a role) helps if you can keep it."
                        : "Unhappy players play worse and want out. A talk on the Squad page shows why; a promise (minutes, a role) helps if you can keep it.", "Squad");
        }

        // ---- the recruiting trail (C3, #177): open scholarships with too few offers out, when you're recruiting alone.
        if (s.TrailOpen && s.Phase != SessionPhase.Offseason && s.TrailWorld is { } tw)
        {
            int cls = tw.Season.Year + 1;
            int open = tw.OpenScholarships(team, cls), offers = tw.OffersOut(team, cls);
            if (open > 0 && today < College.CollegeWorld.SigningDay(cls) && today >= College.CollegeWorld.CommitmentsOpen(cls) && offers < open && !s.Delegated.Recruiting)
                yield return new($"trail-{cls}-{open}-{offers}", 18, $"{open} scholarship{(open == 1 ? "" : "s")} open, {offers} offer{(offers == 1 ? "" : "s")} out",
                    $"Signing day is {College.CollegeWorld.SigningDay(cls):MMM d}. Seniors only commit to schools that offered. Best fits on the College page's Recruiting tab. Or turn on \"Assistant uses my leftover hours\" there: each Monday he offers the seniors he can land and spends the week's spare hours on visits and calls.", "College");
        }

        // H990 (run 584): a promise to a freshman that is going wrong is named while there is time to keep it.
        foreach (var p in s.PromisesSlipping())
        {
            var so = s.PromiseSoFar(p);
            yield return new($"promise-{p.Id}", HurtStarterPriority, $"You promised {p.Name} a starting role",
                $"He was fit for {so.Fit} games, played in {so.Played} and started {so.Starts}{(so.Played == 0 ? "" : $", {so.Mpg:0} minutes a game over all of them")}. {(today < new DateOnly(today.Month == 12 ? today.Year + 1 : today.Year, 1, 15) ? "In mid-January he judges it" : "He judges it any week now")}: half those games started, or {College.CollegeWorld.PromiseMpg:0} minutes a game. "
                + (team.AssistantRunsGames ? "I pick the five, and I go by who is best: start him yourself on the Rotation page." : "Start him on the Rotation page."), "Rotation");
        }

        // H1005 (run 586): so are the minutes you promised a man on loan: the rotation broke your word for you, and the first you heard was his club's warning.
        foreach (var (l, p, mpg, games) in s.LoansSlipping())
            yield return new($"loan-{p.Id}-{l.JudgedAt}", HurtStarterPriority, $"You promised {p.Name} about {l.PromisedMinutes:0} minutes a game",
                $"He's on loan, and he's had {mpg:0} over the last {games} games. {s.FindTeam(l.ParentId)?.FullName ?? "His club"} {(l.Warned ? "have warned you once: after another short run they'll take him back" : "look every few games: the first short run brings a warning, the second takes him back")}. "
                + (team.AssistantRunsGames ? "I pick the men, and I go by who is best: set his minutes yourself on the Rotation page." : "Set his minutes on the Rotation page."), "Rotation");

        // ---- the board
        // H654 (run 486): a club certain to go down isn't "all clear" while it waits for the review: the review judges the
        // relegation, and a coach who has gone down can lose the job (a second relegation, a final warning).
        if (s.Job.Confidence >= BoardPatienceLine && s.Job.Current is { Achieved: null } && !s.HiredAfterSeason() && s.RelegatedTo() is { } down)
            yield return new($"relegated-{s.League.Season}", 14, $"Relegated: the owner's review will judge it",
                $"The club goes down to {Hardwood.Core.Names.Words.TheLeague(down)} at the end of the summer. The owner reviews the season when it ends, and a coach who goes down can lose the job. {Goal(s)}", "Board");
        // H893 (run 560): not while a playoff can still meet the goal, or already has: a club that had just won its division read this a week
        // before its promotion playoff, and four days later the owner was delighted.
        if (s.Job.Confidence < BoardPatienceLine && !s.GoalStillAlive)
            yield return new($"board-{(int)s.Job.Confidence / 5}", 12, s.InCollege ? "The AD is losing patience" : "The board is losing patience",
                $"Confidence is {s.Job.Confidence:F0}/100. {Goal(s)} Check the {(s.InCollege ? "Program" : "Board")} page for what else they want.", "Board");

        // K91 (run 569): the booster fund covers a build. Drake's reached $10.5M and only the June letter ever mentioned it. Not in the
        // first week.
        if (s.HasProgramBuilding && !FirstWeek.Owns(s, progress)
            && s.World.College!.Prestige.GetValueOrDefault(team.Id, 50) is var prestige && College.ProgramBuilding.Affordable(team, prestige) is { } build)
            yield return new($"fund-{s.Seed}-{team.Id}-{build.Kind}-{build.Level}", FundPriority,
                FundTitle(team, prestige, build.Kind), FundWords(s, team, prestige, build), "Program");

        // Run 575: the new arena. The day the boosters would back one when nothing else is left to build, and the day the fund can break ground.
        if (s.HasProgramBuilding && !FirstWeek.Owns(s, progress) && team.Money.Program.Ready)
        {
            var c = s.World.College!;
            if (College.NewArena.GroundBlocked(team) == null)
                yield return new($"arena-ground-{s.Seed}-{team.Id}", FundPriority, "The fund can break ground on the new arena",
                    $"It holds {College.ProgramBuilding.Money(team.Money.Program.Fund)}. The arena takes three payments of {College.ProgramBuilding.Money(College.NewArena.Payment)}, one a summer, and at today's gifts it opens about {College.NewArena.OpensBy(c, team, s.NextProgramSummer)}. Once ground is broken there is no way back.", "Program");
            else if (College.NewArena.Of(team) == null && team.Money.Facilities.Practice.Level >= 5 && College.NewArena.SaveBlocked(c, team) == null && College.NewArena.Advise(c, team).Word != "Poor")
                yield return new($"arena-save-{s.Seed}-{team.Id}", FundPriority, "The boosters would back a brand-new arena",
                    $"{College.NewArena.Advise(c, team).Why} It costs {College.ProgramBuilding.Money(College.NewArena.Price)}; the Program page sets it beside staying where you are.", "Program");
        }

        // ---- staff
        var missing = Enum.GetValues<StaffRole>().Where(r => team.Staff.All(st => st.Role != r)).ToList();
        if (missing.Count > 0)
            yield return new($"staff-{string.Join('.', missing)}", 25, $"Hire {Article(Staff.RoleWords(missing[0], s.CollegeWords))}",
                $"{string.Join(", ", missing.Select(r => Staff.RoleName(r, s.CollegeWords)))} {(missing.Count == 1 ? "is" : "are")} missing. Staff improve training, development, fitness and recruiting; hire on the Staff & Training page.", "Staff & Training");

        // Staff part 2: contracts you have to extend yourself, raised from February so there's time.
        if (s.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason && today.Month is >= 2 and <= 6 && s.StaffExpiring is { Count: > 0 } ending)
            yield return new($"staffdeal-{today.Year}-{ending.Count}", 26, $"{ending.Count} staff contract{(ending.Count == 1 ? " ends" : "s end")} this summer",
                $"{string.Join(", ", ending.Select(x => x.Name))}. Extend on the Staff & Training page or they leave when the season ends.", "Staff & Training");

        // ---- the press room and the locker room (people part 2)
        foreach (var d in s.OpenDecisions.Where(d => !s.NoGameToHold(d)).Take(1))
            yield return new($"decision-{d.Id}", 18, d.Title,
                $"Answer it in the Inbox: the game waits for your answer. Each answer shows what it will do.", "Inbox") { DueToday = QuestionDueToday(s, d) };

        // ---- inbox
        // Only mail that needs you (critic review #2: "26 unread messages" sat at the top of the panel all season).
        // Only the last fortnight's: an unread note from two months ago no longer needs you (dial-in item 4: the task sat on the
        // panel 87 weeks out of 87 because old unread mail kept it alive).
        var important = WorthReading(s);
        if (important.Count > 0)
            yield return new($"inbox-{important.Max(m => m.Id)}", 22, $"{important.Count} unread message{(important.Count == 1 ? "" : "s")} worth reading",   // H388 (run 382): they don't hold the game, so they don't "need you"
                $"Latest: {important[0].Title}{(important[0].Title is [.., '.' or '!' or '?' or '"'] ? "" : ".")} {(s.InCollege ? "AD, medical, squad and recruiting" : "Board, medical, squad and transfer")} news is worth reading; results and world news can wait.", "Inbox");

        // ---- game day
        // H850 (run 554): the games that decide the league you play in next season come first, from the day the pairing is drawn.
        var tie = s.Phase == SessionPhase.Offseason ? null : s.MyPromotionTie;
        if (tie != null && s.NextMyGame is { } decider && decider.Opponent == tie.Opponent)
            yield return new($"{PromotionKey}{decider.Date.DayNumber}", 2, $"Promotion playoff: {decider.At} {tie.Opponent.FullName}", $"{tie.Stakes} It's on {decider.Date.ToString("ddd, MMM d", System.Globalization.CultureInfo.InvariantCulture)}.", "Tactics");
        else tie = null;
        // H797 (run 546): a club abroad opens weeks before the NBA: from its first game it is in season, whatever the NBA's phase.
        bool underWay = s.Phase == SessionPhase.Preseason && !s.InNabl && s.MyGames().Any(g => g.Played);
        bool held = s.WaitingQuestions().Count > 0 || s.CallUpStopDue;   // H654 (run B4): "Press Continue to play" sat beside a button that said "Answer 1 first"
        if ((underWay || s.Phase is SessionPhase.RegularSeason or SessionPhase.Postseason) && s.NextMyGame is { } next && next.Date <= today.AddDays(1) && stage != GuideStage.Strategy && tie == null
            && !team.AssistantRunsGames)   // run 600: the plan is his, so there is nothing to look at before every game; Home has the game itself
            yield return new($"scout-{next.Date}", 30, $"Next up: {next.At} {next.Opponent.FullName}",
                team.Tactic.Auto || team.Tactic.AssistantPlans ? $"Your assistant sets the plan for this opponent. {(held ? WaitsForYou : PlayOn)}"   // H839 (run 550)
                    : "On the Tactics page, \"Fill it in for me\" sets your assistant's plan for this opponent." + " " + (held ? WaitsForYou : PlayOn), "Tactics");
        // Run 307 (T4): while Home's first-week strip shows, it owns tactics, rotation and the practice week; the panel
        // doesn't repeat them.
        bool firstWeek = FirstWeek.Owns(s, progress);
        if (s.Phase == SessionPhase.Preseason && !firstWeek && !underWay)
            yield return new($"preseason-{today.Year}", 20, "Get ready for opening night",
                team.AssistantRunsGames ? "Your assistant sets the lineup and the tactics. Have a look, or press Continue."   // run 582
                    : "Set the rotation (who starts, who plays how long) and the tactics. The automatic choices are sensible if you'd rather play first.", "Rotation");

        // ---- first steps: every page, once
        // Run 598: not where the first month's steps lead the way; and while the games are the assistant's, no tour of his two pages.
        if (stage == GuideStage.Beginner && !FirstMonth.Applies(s))
        {
            int order = 50;
            // The sidebar's Squad opens the Roster, and a college coach's Board is his Program page: a card for either stayed for weeks after he had been there.
            bool Seen(string pg) => progress.PagesSeen.Contains(pg) || pg == "Squad" && progress.PagesSeen.Contains("Roster") || pg == "Board" && s.InCollege && progress.PagesSeen.Contains("Program");
            foreach (var (pg, why) in FirstSteps)
                if (!Seen(pg) && !(team.AssistantRunsGames && pg is "Rotation" or "Tactics") && !(s.InCollege && pg is "Transactions" or "Offseason") // hidden for a college coach (C2)
                    && !(firstWeek && pg is "Rotation" or "Tactics" or "Staff & Training"))
                    yield return new($"visit-{pg}", order++, $"Look at {MenuName(pg, s.InCollege)}", s.InCollege && CollegeFirstSteps.TryGetValue(pg, out var cw) ? cw
                        : pg == "Transactions" && !TradesOpen(s) ? NoTradesFirstStep : why, pg);
        }
    }

    /// <summary>H445 (run 371): the sidebar's name for a page. Roster and Rotation are Squad's tabs (run 344), and a college coach's
    /// Board is his Program page (run 345).</summary>
    public static string MenuName(string page, bool college) => page switch
    {
        "Roster" => "Squad", "Rotation" => "Squad › Rotation", "Board" when college => "Program", _ => page,
    };

    /// <summary>"an assistant coach", "a physio" (K10: "Hire a assistant coach").</summary>
    public static string Article(string noun) => (noun.Length > 0 && "aeiou".Contains(noun[0]) ? "an " : "a ") + noun;

    /// <summary>CS4 (run 129): the first steps a college coach reads where the pros' wording (the owner, the club's money) is wrong.</summary>
    private static readonly Dictionary<string, string> CollegeFirstSteps = new()
    {
        ["Squad"] = "Who we have: ability, potential, class year, health and morale. Nobody is paid.",
        ["Board"] = "What the athletic director expects this season, how confident the AD is in you, and the program's prestige.",
        ["Staff & Training"] = "Your assistants, physio and scouts, and the training plan.",
    };

    private static readonly (string Page, string Why)[] FirstSteps =
    {
        ("Squad", "Who we have: ability, potential, contracts, health, morale and chemistry."),
        ("Rotation", "Who starts and how many minutes each player gets."),
        ("Tactics", "How we play: the offensive system, the defence, pace, and each player's role."),
        ("Board", "What the owner expects this season, how confident they are in you, and the club's money."),
        ("Staff & Training", "Your coaches, physio and scouts, and the training plan."),
        ("Transactions", NoTradesFirstStep),
        ("Schedule & Results", "The fixture list and every result, with box scores."),
    };

    /// <summary>Run 614: the cards whose button opens the choice itself in the Inbox (a bid for your player, a request to borrow one).</summary>
    public const string DecideButton = "Decide";
    private const string BidsKey = "bids-", LoanAskKey = "loanask-";
    public static bool OpensChoice(GuideTask t) => t.Button == DecideButton && (t.Key.StartsWith(BidsKey, StringComparison.Ordinal) || t.Key.StartsWith(LoanAskKey, StringComparison.Ordinal));
    public static bool IsLoanAsk(GuideTask t) => t.Key.StartsWith(LoanAskKey, StringComparison.Ordinal);

    /// <summary>The unread mail worth reading: the last fortnight's board, medical, transfer, squad and staff news, newest first.
    /// K77 (run 501): the Inbox's badge and header count the same messages the assistant does.</summary>
    public static List<InboxMessage> WorthReading(GameSession s)
    {
        int from = s.Today.DayNumber - WorthReadingDays;
        return s.Inbox.Where(m => !m.Read && m.Date.DayNumber >= from && m.Category is "Board" or "Medical" or "Transactions" or "Squad" or "Staff")
            .Where(m => m.Title != GameSession.WindowEveTitle || s.Today.DayNumber <= m.Date.DayNumber + 1)   // H719 (run B6): the night before the window shut is no news once it has
            .Where(m => !InTheLetter(s, m) && !AnsweredOffer(s, m))
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).ToList();
    }

    /// <summary>Run 603: a new college career's goal comes twice on its first day, and the welcome letter has it: the second message isn't a second thing to do.</summary>
    private static bool InTheLetter(GameSession s, InboxMessage m) => s.InCollege && m.Date == s.Job.HiredOn && m.Title.StartsWith("Expectations for ", StringComparison.Ordinal)
        && s.Inbox.Any(x => x.Date == m.Date && x.Title.StartsWith("Welcome to ", StringComparison.Ordinal) && x.Body.Contains(" wants you to ", StringComparison.Ordinal));   // H1120: a new job's letter too

    /// <summary>H1118 (bug run B18): "Latest: Job offer: NH Ostrava" stood on Home for two weeks after he took the job. An offer taken, turned down or
    /// lapsed is no longer worth reading.</summary>
    private static bool AnsweredOffer(GameSession s, InboxMessage m)
    {
        bool one = m.Title.StartsWith(GameSession.JobOfferTitle, StringComparison.Ordinal), several = m.Title.EndsWith(" job offers", StringComparison.Ordinal);
        if (!one && !several) return false;
        return !s.Job.Vacancies.Any(v => v.Status == "offered" && s.FindTeam(v.TeamId) is { } t
            && (one ? Hardwood.Core.Names.Written.Same.Equals(m.Title, GameSession.JobOfferTitle + t.FullName) : Hardwood.Core.Names.Written.Holds(m.Body, t.TheFullName)));
    }

    /// <summary>How far back unread mail still counts as worth reading.</summary>
    public const int WorthReadingDays = 14;

    /// <summary>H369 (run 320): trades exist only in a top league that isn't an open market (as <c>TransactionsViewModel.TradesOpen</c>);
    /// everywhere else the assistant doesn't send the coach looking for them.</summary>
    public static bool TradesOpen(GameSession s) => !s.League.Finance.OpenMarket && s.InNabl;
    private const string NoTradesFirstStep = "Signing free agents and transfer bids (no trades: players move for a fee while the window is open).";
    private const string NoTradesPageTip = "Sign free agents, bid for players at other clubs and answer bids for yours (there are no trades: players move for a fee). Free agents need contract talks: offer wage and years, and they accept, counter or walk.";

    private static int RosterMin(GameSession s) => s.InCollege ? 0 : s.MyRosterMin;

    /// <summary>S3 part 2 (run 505): a starter who reads Tired or Worn out for a game today or tomorrow. H571 (run 508): while
    /// the rotation is the assistant's (no minutes of your own) he rests men by the computer coaches' rule, so a tired starter
    /// he sits is told as his call (its own key, so a dismissed "tired" line doesn't hide it).</summary>
    private static IEnumerable<GuideTask> TiredStarters(GameSession s, Team team, IReadOnlyList<int> starters, DateOnly today)
    {
        if (s.InCollege && team.AssistantRunsGames) yield break;   // run 603: he sets the minutes, nobody is rested in college, and there is nothing for the coach to do
        if (s.NextClubGame is not { } nextGame || nextGame.Date > today.AddDays(1)) yield break;
        var tired = starters.Select(id => team.Roster.FirstOrDefault(p => p.Id == id)).OfType<Player>()
            .Where(p => p.PlaysFor(team, nextGame.Date) && s.ShowsTired(p, nextGame.Date))   // review: not a man hurt or away (his own card says so)
            .OrderByDescending(p => s.TirednessOn(p, nextGame.Date)).Take(3).ToList();
        if (tired.Count == 0) yield break;
        bool b2b = s.NextIsBackToBack;
        string when = nextGame.Date == today ? "tonight" : "tomorrow";
        var dressed = s.InCollege ? null : Engine.Lineups.Dressed(team, nextGame.Date, Engine.EngineConfig.Default).ToHashSet();
        var resting = dressed == null ? new List<Player>() : tired.Where(p => !dressed.Contains(p)).ToList();
        var playing = tired.Except(resting).ToList();
        string ids = string.Join('.', tired.Select(p => p.Id));
        if (playing.Count == 0)
        {
            yield return new($"rest-{nextGame.Date:yyyyMMdd}-{ids}", TiredPriority,
                $"I'm resting {Names(resting)} {when}" + (b2b ? ", the second night running" : ""),
                $"{(resting.Count == 1 ? "He's" : "They're")} tired, and while the rotation is mine I rest tired men as the other coaches do. "
                + $"Set {(resting.Count == 1 ? "his" : "their")} minutes on the Rotation page if you want {(resting.Count == 1 ? "him" : "them")} to play.", "Rotation");
            yield break;
        }
        string words = playing.Count == 1 ? Engine.Tiredness.Word(s.TirednessOn(playing[0], nextGame.Date)).ToLowerInvariant() : "tired";
        yield return new($"{(resting.Count > 0 ? "rest" : "tired")}-{nextGame.Date:yyyyMMdd}-{ids}", TiredPriority,
            $"{Names(playing)} {(playing.Count == 1 ? "is" : "are")} {words} for {when}'s game" + (b2b ? ", the second night running" : ""),
            "Tired legs shoot and defend a little worse, come off sooner and get hurt more often. "
            + (resting.Count > 0 ? $"I'm resting {Names(resting)}. " : "")
            + (team.AssistantRunsGames ? $"I set the minutes; change {(playing.Count == 1 ? "his" : "theirs")} on the Rotation page if you want to. "   // run 582
                : $"Resting {(playing.Count == 1 ? "him" : "them")} or cutting {(playing.Count == 1 ? "his" : "their")} minutes is your call on the Rotation page. ")
            + "Two days off clears most of it.", "Rotation");
    }

    /// <summary>K101 (run 554): how much better than a starter a returning man must be, how few minutes he must have, and for how many days
    /// after his return it is said.</summary>
    public const int BackBetterBy = 10, BackMinutes = 15, BackDays = 45;

    /// <summary>K101 (run 554): the critic's stars came back in April, twenty days before the decider, and stayed on the bench behind an 81:
    /// "Nothing urgent". Read from the rotation and each man's injury history, so nothing is kept.</summary>
    private static IEnumerable<GuideTask> FitAgain(GameSession s, Team team, DepthChart chart, DateOnly gameDay)
    {
        var five = chart.Starters.Select(id => team.Roster.FirstOrDefault(p => p.Id == id)).OfType<Player>().Where(p => p.PlaysFor(team, gameDay)).OrderBy(p => p.CurrentAbility).ToList();
        if (five.Count == 0) yield break;
        var weakest = five[0];
        var back = team.Roster.Where(p => !chart.Starters.Contains(p.Id) && chart.MinutesTargets.GetValueOrDefault(p.Id) < BackMinutes && p.PlaysFor(team, gameDay)
                && p.InjuryHistory.LastOrDefault() is { } inj && inj.ReturnDate <= gameDay && gameDay.DayNumber - inj.ReturnDate.DayNumber <= BackDays
                && p.CurrentAbility >= weakest.CurrentAbility + BackBetterBy)
            .OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        if (back.Count == 0) yield break;
        bool one = back.Count == 1;
        yield return new($"back-{string.Join('.', back.Select(p => p.Id))}", 14, $"{Names(back)} {(one ? "is" : "are")} fit again: back into the rotation?",
            $"{(one ? "He's" : "They're")} still where the injury left {(one ? "him" : "them")}, on the bench, while {weakest.Name} ({weakest.CurrentAbility}) starts. {back[0].Name} is {back[0].CurrentAbility}. "
            + "On Rotation, press Suggest rotation or drag him in.", "Rotation");
    }

    private static string Names(IEnumerable<Player> ps)
    {
        var l = ps.Select(p => p.Name).ToList();
        return l.Count switch { 0 => "", 1 => l[0], 2 => $"{l[0]} and {l[1]}", _ => string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1] };
    }

    private static string Goal(GameSession s)
    {
        if (s.Job.Current is not { } e) return "";
        var ctx = s.ContextOf(s.HumanTeam);
        return $"The goal is '{Board.Upper(Board.GoalText(e, ctx))}' ({(s.MidSeasonGoal ? $"the pace of a {e.TargetWins}-win season, your own games only" : $"{e.TargetWins} wins")}).";
    }

    // ------------------------------------------------------------------------------------------
    // Strategy: what an assistant would point out about this team right now

    /// <summary>The notes as plain text (all of them, ignoring what has been shown).</summary>
    public static IReadOnlyList<string> Strategy(GameSession s, GuideStage stage) => StrategyNotes(s, stage).Select(n => n.Text).ToList();

    public static List<StrategyNote> StrategyNotes(GameSession s, GuideStage stage)
    {
        var tips = new List<StrategyNote>();
        if (!s.Employed) return tips;
        var team = s.HumanTeam;
        var today = s.Today;
        var rec = s.MyRecord;
        int games = rec.Wins + rec.Losses;
        var ctx = s.ContextOf(team);

        // Pace against the board's target.
        var judged = s.MyJudgedRecord;   // H265 (run 375): a mid-season hire's own games
        int ours = judged.Own ? judged.Wins + judged.Losses : games;
        if (s.Job.Current is { } e && ours >= 10 && s.Phase == SessionPhase.RegularSeason)
        {
            double pace = (judged.Own ? judged.Wins : rec.Wins) / (double)ours * ctx.SeasonGames;
            string boss = s.InCollege ? "the AD" : "the board";
            tips.Add(new($"pace-{s.League.Season}-{(int)(pace - e.TargetWins) / 5}", judged.Own
                ? $"We're {judged.Wins}-{judged.Losses} since you came; the target's pace is {Board.TargetPace(e.TargetWins, ours, ctx)}. {Board.Upper(boss)} judges you on your own games."
                : pace >= e.TargetWins
                ? $"We're on pace for {pace:F0} wins; {boss} wants {e.TargetWins}. Keep the rotation steady."
                : $"We're on pace for {pace:F0} wins and {boss} wants {e.TargetWins}. Look at the weakest starter, or a tactic that suits our best players."));
        }

        // Young players who need minutes.
        var stats = s.MyStats;
        var young = team.Roster.Where(p => p.Age(today) <= 22)
            .Select(p => (p, pot: Scouting.Potential(p, Scouting.Knowledge(team, p)).Mid, mpg: stats.TryGetValue(p.Id, out var st) ? st.Mpg : 0,
                          games: stats.TryGetValue(p.Id, out var sg) ? sg.Games : 0))
            // Only once the games have started (review #14: in preseason every player "plays 0 minutes"); a player
            // who hasn't appeared at all while the team has played 3+ games still counts.
            .Where(x => x.pot >= x.p.CurrentAbility + 15 && x.mpg < 15 && x.p.IsAvailable(today) && (x.games > 0 || s.MyRecord.Games >= 3))
            .OrderByDescending(x => x.pot).Take(2).ToList();
        foreach (var (p, pot, mpg, played) in young)
            tips.Add(new($"young-{p.Id}-{s.Phase == SessionPhase.Offseason}", s.Phase == SessionPhase.Offseason && s.FreshFromCollege(p) is { } from
                // H924 (run 568): this summer's pick wasn't here last season: "played 0 minutes a game" was said of a college star.
                ? $"{p.Name} ({p.Age(today)}) could become a {Level((int)pot, s.InNabl && !s.InCollege)}. He comes from {from}. Plan real minutes for him next year."
                // H1048 (bug run B10): nor was a freshman who enrolled this week: he was in high school.
                : s.Phase == SessionPhase.Offseason && played == 0 && s.InCollege && College.CollegeWorld.ClassYearOf(p, s.League.Season) == null
                ? $"{p.Name} ({p.Age(today)}) could become a {Level((int)pot, false)}. He has just arrived from high school. Plan real minutes for him in his first year."
                : s.Phase == SessionPhase.Offseason && played == 0   // new here, or he never got on
                ? $"{p.Name} ({p.Age(today)}) could become a {Level((int)pot, s.InNabl && !s.InCollege)} and played no games for us last season. Plan real minutes for him next year."
                : s.Phase == SessionPhase.Offseason
                ? $"{p.Name} ({p.Age(today)}) could become a {Level((int)pot, s.InNabl && !s.InCollege)} but played {mpg:F0} minutes a game last season. Plan real minutes for him next year."
                : $"{p.Name} ({p.Age(today)}) could become a {Level((int)pot, s.InNabl && !s.InCollege)} but plays {mpg:F0} minutes. Young players develop faster with real minutes."));

        // Heavy minutes.
        var tired = s.Phase == SessionPhase.Offseason ? new List<Player>()
            : team.Roster.Where(p => stats.TryGetValue(p.Id, out var st) && st.Games >= 5 && st.Mpg > 37).ToList();
        if (tired.Count > 0)
            tips.Add(new($"tired-{string.Join('.', tired.Select(p => p.Id))}", $"{Names(tired.Take(2))} average{(tired.Count == 1 ? "s" : "")} over 37 minutes. Tired legs mean worse shooting late and more injuries."));

        // The weakest position.
        var byPos = team.Roster.GroupBy(p => p.PrimaryPosition).ToDictionary(g => g.Key, g => g.Max(p => p.CurrentAbility));
        var gaps = Enum.GetValues<Position>().Where(pos => !byPos.ContainsKey(pos)).ToList();
        if (gaps.Count > 0) tips.Add(new($"gap-{gaps[0]}", $"No natural {gaps[0]} on the roster. Players out of position lose effectiveness."));
        else if (byPos.Count >= 5)
        {
            var weakest = byPos.OrderBy(kv => kv.Value).First();
            var best = byPos.Values.Max();
            if (best - weakest.Value >= 15)
                tips.Add(new($"weak-{weakest.Key}-{s.League.Season}", $"Our best {weakest.Key} is well below the rest of the starters. {(s.InCollege ? "That's the position to recruit for." : "That's the position to upgrade when money allows.")}"));
        }

        // Money.
        if (team.Money.Ready)
        {
            long room = s.MyWageRoom;
            if (room > team.Money.WageBudget * 0.08)
                tips.Add(new($"room-{s.League.Season}-{s.WindowOpen}", $"There's ${room / 1e6:F1}M of wage room. A free agent or a transfer could use it{(s.WindowOpen ? " while the window is open" : "")}."));
        }

        // College (C2): this year's graduates, and who replaces them.
        if (s.InCollege && s.World.College is { } cw && s.Phase != SessionPhase.Offseason)
        {
            var summer = new DateOnly(cw.Season.Year + 1, 7, 1);
            var leaving = team.Roster.Where(p => p.Age(summer) >= College.CollegeWorld.GraduateAge).OrderByDescending(p => p.CurrentAbility).ToList();
            var next = team.Roster.Where(p => p.Age(summer) <= 20).OrderByDescending(p => p.PotentialAbility).FirstOrDefault();
            if (leaving.Count > 0)
                tips.Add(new($"grads-{cw.Season.Year}-{leaving.Count}", $"{Names(leaving.Take(2))}{(leaving.Count > 2 ? $" and {leaving.Count - 2} more" : "")} turn pro next summer. "
                    + (next != null ? $"{next.Name} is the one to grow into the gap: give him minutes now." : "Plan who takes their minutes.")));
            if (cw.Season.Selected && !cw.Season.Seeds.ContainsKey(team.Id))
                tips.Add(new($"nit-{cw.Season.Year}", "We missed March Madness. The AD remembers; next year's goal starts here."));
        }

        // Ageing stars on long deals.
        var old = team.Roster.Where(p => p.Age(today) >= 31 && (p.Contract?.Years ?? 0) >= 3).OrderByDescending(p => p.Contract!.Salary).FirstOrDefault();
        if (old != null)
            tips.Add(new($"old-{old.Id}-{s.League.Season}", $"{old.Name} is {old.Age(today)} with {old.Contract!.Years} years left. Ability falls after 30; his value is highest now if you ever want to sell."));

        // General principles, one at a time, for players past the basics.
        if (stage != GuideStage.Beginner)
        {
            var list = s.InCollege ? CollegePrinciples : Principles;
            int k = (today.DayNumber / 7) % list.Length;
            tips.Add(new($"{(s.InCollege ? "college-" : "")}principle-{k}-{today.DayNumber / 7}", list[k]));
        }
        return tips;
    }

    /// <summary>H574 (run 456): in the top league a potential is told against that league (Dëmin, a lottery pick already in the
    /// NBA, read "could become a pro in a good league").</summary>
    private static string Level(int ca, bool topLeague) => topLeague && ca < 140
        ? ca >= 120 ? "rotation player here" : "bench player here"
        : Level(ca);

    private static string Level(int ca) => ca switch
    {
        >= 160 => "star",
        >= 140 => "starter in a top league",
        >= 120 => "solid rotation player",
        >= 100 => "pro in a good league",
        _ => "pro in a lower league",
    };

    private static readonly string[] Principles =
    {
        "Fit beats raw talent: a system that suits your best two players is worth more than a slightly better bench.",
        "Morale moves slowly. Promises you can't keep cost more than the talk they fixed.",
        "Contracts in a player's final year are cheapest to sell and riskiest to keep.",
        "Hard practice grows young players faster and hurts more men. A squad of veterans gains nothing from it.",
        "The board judges the season against the goal they set, not the table. Know the target.",
        "Depth matters in the playoffs: injuries pile up, and an eight-man rotation needs eight real players.",
        "Pace up when you have the athletes and the depth; slow down to hide a short bench.",
        "Every player's ratings are exact on his page: compare the attributes you need before you pay for a name.",
    };

    /// <summary>College coaching in a sentence each (C2): no money, four-year players, March Madness.</summary>
    private static readonly string[] CollegePrinciples =
    {
        "In college nobody is paid: the roster you have is the roster you coach. Develop it.",
        "Players stay four seasons. A freshman's minutes now are next year's senior leader.",
        "The AD watches the conference table all winter and judges the season in March. The tournament gets you paid in prestige.",
        "Home court is worth more in college. Win your home games and you're on the bubble's right side.",
        "Fit beats raw talent: a system that suits your best two players is worth more than a slightly better bench.",
    };

    // ------------------------------------------------------------------------------------------
    // This page

    public static (string Title, string Tip) PageTip(string page, GuideStage stage) => PageTip(page, stage, false);

    public static (string Title, string Tip) PageTip(string page, GuideStage stage, bool college)
    {
        if (college && CollegePages.TryGetValue(page, out var c)) return (page, stage == GuideStage.Beginner ? c.Beginner : c.Experienced);
        if (!Pages.TryGetValue(page, out var t)) return (page, "");
        return (page, stage == GuideStage.Beginner ? t.Beginner : t.Experienced);
    }

    /// <summary>Page tips for a college coach (C2), where they differ from the pros'.</summary>
    private static readonly Dictionary<string, (string Beginner, string Experienced)> CollegePages = new()
    {
        ["College"] = ("The Recruiting tab is yours: 24 coach hours a week for high-school prospects. Pitch what a kid wants (it's on his card), call, visit, then offer. No offer, no commitment.",
                       "Look at Leaning before you spend hours: a prospect who prefers three schools to you needs an official visit, not a call."),
        ["Home"] = ("Your program at a glance: the overall record, the conference race (from January), the next game and news. Press Continue to move a day forward.",
                    "Every game counts for the committee, November's as much as February's: who you play and where matter. Conference games also decide the conference tournament's seeds."),
        ["Roster"] = ("Your scholarship players (13, plus up to 2 walk-ons). Nobody is paid. Players stay four years, until they turn 22, then graduate into the pros.",
                      "Watch who graduates next summer (the chip at the top) and who grows into their minutes."),
        ["Board"] = ("Your athletic director: the season goal (judged by March Madness), how confident the AD is in you, and the program's prestige and national rank. ADs fire coaches.",
                     "Track the target wins and the tournament goal; the rank is the poll's. The NET on the College page says where the selection committee sees you."),
        ["Campus"] = ("Your program from above, as it stands today. Click a building for its level and what the next one costs. Play shows it growing since you came.",
                      "The cars and tents follow the crowd, so a good winter shows here before the summer's gift does. Customize names the arena, the court and the student section."),
        ["Standings"] = ("Your conference's table from conference games, and the national Top 25. Each conference's tournament takes its real field (most take everyone, the top seeds with byes); the champion gets an automatic bid.",
                         "Win the conference tournament and you're in March Madness whatever your rating."),
        ["Schedule & Results"] = ("Every game this season: non-conference in November and December, conference play from January, then the conference tournament and March Madness.",
                                  "Invitationals and showcases against big names lift your rating for Selection Sunday."),
    };

    private static readonly Dictionary<string, (string Beginner, string Experienced)> Pages = new()
    {
        ["Home"] = ("Your dashboard: record, next game, the board's mood and recent news. Press Continue (top right) to move a day forward; Sim week and Next game (Week and Next at big text sizes) go faster, and with Watch games ticked they stop on the day of your game.",
                    "Glance at the board meter and next opponent, then play on. Next game skips quiet days."),
        ["Inbox"] = ("Messages from the board, your staff, players and the league. Most are news; the coloured ones need a decision.",
                     "Skim for injuries, offers and board warnings; the rest is colour."),
        ["Roster"] = ("Everyone on the team. CA is current ability, PA potential. Click a player for his full page: attributes, contract, history.",
                      "Sort by CA to see the real pecking order; watch contract years for who to extend or sell."),
        ["Rotation"] = ("Who starts and how many minutes each player plays. Leave it on automatic to let your assistant choose, or set it yourself. Five spots share the minutes: 240 in a 48-minute game, 200 in a 40-minute one.",
                        "Starters around two thirds of the game, an 8-9 man rotation, and real minutes for prospects you want to grow."),
        ["Tactics"] = ("How we play, in five steps: offence, defence, matchups, roles and game day. More stars mean your players suit it better.",
                       "Match the system to your best two players, then set the pace and how many threes you want."),
        ["Squad"] = ("Morale (how happy each player is) and chemistry (how well they play together). Talk to players here; promises raise morale but must be kept.",
                     "Fix the unhappy ones early; low morale spreads and costs games."),
        ["Board"] = ("What the owner expects this season, how confident they are in you (let it fall too low and you can be sacked), and the club's money: revenue, wage budget and balance.",
                     "Track the target wins and any extra demands. The wage budget is the ceiling for signings."),
        ["The block"] = ("Your club from above, as it stands today. Click a building for its level, and approve what the front office proposes for it.",
                         "The streets follow the league: go up and the town grows round the arena, go down and shops close."),
        ["Staff & Training"] = ("Your assistant, development and strength coaches, physio and scout. Better staff mean better training, faster development, fewer injuries and, in college, more recruiting.",
                                "Development coaches pay off with young rosters; a good physio matters for older ones."),
        ["Schedule & Results"] = ("Every game this season. Click a played game for its box score.",
                                  "Look ahead for back-to-backs and tough stretches."),
        ["Standings"] = ($"The league table. In the {Hardwood.Core.Names.Brand.Top} the top teams make the playoffs; in leagues without playoffs the table decides it.",
                         "Watch the teams around you and the playoff line."),
        ["Leagues"] = ("Every league in the game, ours included: standings, schedule and results, stat leaders, the rules and format, and past champions. Pick a region, then a league. Click any team or player name to open their page.",
                     "Look at other clubs' rosters from here: a team's page shows its players' exact ratings."),
        ["International"] = ("National teams: every country with twelve players anywhere in the world (pros, clubs abroad, college and free agents) fields a team, ranked in the FIBA world ranking (results in the qualifying windows, the World Cup, the Olympics and the continental championships move it). Pick a nation to see its twelve; the champions, the medal table and the FIBA calendar are here too.",
                             "Each other nation's twelve is its federation's pick on true ability; every rating you see is exact. If you coach a nation, you pick its twelve for every event it plays: the windows, the World Cup, the Olympics and their qualifying tournaments, the continental championships and the U23 Nations Cup (under-23s only), whose side keeps its own tactic, rotation and captains (the U23 button beside the flag in a U23 summer). The tournaments are played over the summer; your club keeps its players."),
        ["College"] = ("College basketball: the Top 25, conferences, March Madness, prospects and the high-school recruiting classes. Seniors sign by mid-April, enroll at 18 and turn pro at 22, after four years.",
                       "Track the best 21-year-olds in Prospects; they're free agents next summer at 22."),
        ["Awards race"] = ($"Who would win the {Hardwood.Core.Names.Brand.TopShort}'s awards if the season ended today, drawn up every Monday by the rule that decides them.", "Coach of the Year goes to the club furthest above where its roster ranks; a losing club only if there is no other."),
        ["League Leaders"] = ("The best players in the league by points, rebounds, assists and more.", "Spot breakout players before their value rises."),
        ["Transactions"] = ("Sign free agents, bid for players at other clubs, answer bids for yours and put your own up for sale (there are no trades: players move for a fee). Free agents need contract talks: offer wage and years, and they accept, counter or walk.",
                            "Bid when the window is open; players with a year left are cheaper. Mind the wage budget."),
        ["Offseason"] = ("The summer, in steps: re-sign or release expiring players, then free agency. Continue moves to the next step.",
                         "Decide on every expiring player, then fill the roster before the season starts."),
        ["Profile"] = ("You, the coach: your reputation, coaching attributes, the jobs you've held, your honours and, in college, your career book and the rival coaches you face.",
                       "Reputation opens doors: winning seasons and deep runs lift it, a sacking costs it."),
        ["Awards"] = ("Season awards: MVP, All-League teams and more.", "Awards lift a player's reputation and his next contract."),
        ["History"] = ("Past champions and seasons.", "Champions and records over the years."),
        ["Settings"] = ("Face and logo packs, and the assistant: turn it off, or choose how much it explains.", "Assistant level, face and logo packs."),
    };
}
