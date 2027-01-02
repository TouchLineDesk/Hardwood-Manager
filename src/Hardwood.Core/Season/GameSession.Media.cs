using Hardwood.Core.Model;
using Hardwood.Core.People;

namespace Hardwood.Core.Season;

/// <summary>
/// The press room and the locker room (people part 2): a press conference when there's a story (a streak, an unhappy
/// player, a big game) and now and then a locker-room situation (a feud, a late arrival, a veteran offering to mentor,
/// a team dinner). Each has two or three answers whose effects you can read before you choose; your assistant gives the
/// safe answer if a week goes by. Effects land on morale (fading over a few weeks), the team's spirit (a lasting shift in
/// chemistry's target) and the board.
/// </summary>
public sealed partial class GameSession
{
    public MediaDesk Media => League.Media;

    /// <summary>K49 (run 228): an answer in quotes once. Some answers are already quoted ("\"One bad night\""), and the
    /// outcome printed them as ""One bad night"".</summary>
    public static string Quoted(string label) => $"\"{label.Trim('"')}\"";

    /// <summary>Days between press conferences, and between locker-room moments.</summary>
    public const int PressGapDays = 13, LockerGapDays = 20, AnswerDays = 7;

    /// <summary>Run 343's rule, here since run 369 (the save's card counts them too): the open questions that hold the game. Only one
    /// whose message is still in the Inbox counts; any other lapses with your assistant's safe answer.</summary>
    public List<PendingDecision> WaitingQuestions()
    {
        if (!Employed) return new();
        var ids = Inbox.Select(m => m.Id).ToHashSet();
        return OpenDecisions.Where(d => d.Options.Count > 0 && d.MessageId != 0 && ids.Contains(d.MessageId) && !NoGameToHold(d)).ToList();
    }

    /// <summary>K73 (bug run B16): a locker-room moment of the season (a clash, a late man, a dinner, a mentor) still open when your last game has
    /// been played: there is no game left to hold for it. You can still answer it; left alone, your assistant's safe answer settles it, as before.</summary>
    public bool NoGameToHold(PendingDecision d) => d.Kind == "locker" && d.Topic != DeniedTopic && MyGamesDone;
    public List<PendingDecision> OpenDecisions => Employed ? Media.OpenFor(HumanTeam.Id).OrderBy(d => d.Expires).ToList() : new();

    /// <summary>Recent answered moments (yours and your assistant's), newest first.</summary>
    public List<PendingDecision> RecentDecisions(int n = 6) =>
        Media.Decisions.Where(d => !d.Open && d.TeamId == HumanTeam.Id).OrderByDescending(d => d.Id).Take(n).ToList();

    /// <summary>Wins (positive) or losses (negative) in a row, most recent first.</summary>
    public int MyStreak()
    {
        int streak = 0;
        foreach (var g in MyGames().Where(g => g.Played).OrderByDescending(g => g.Date))
        {
            int sign = (g.Us ?? 0) > (g.Them ?? 0) ? 1 : -1;
            if (streak != 0 && Math.Sign(streak) != sign) break;
            streak += sign;
        }
        return streak;
    }

    /// <summary>The date of the first game in the current run of wins or losses (null before a game is played).</summary>
    public DateOnly? MyStreakStart()
    {
        DateOnly? start = null;
        int sign = 0;
        foreach (var g in MyGames().Where(g => g.Played).OrderByDescending(g => g.Date))
        {
            int s = (g.Us ?? 0) > (g.Them ?? 0) ? 1 : -1;
            if (sign != 0 && s != sign) break;
            sign = s;
            start = g.Date;
        }
        return start;
    }

    /// <summary>
    /// Run 120 (critic #16: losing-streak ×9, winning-streak ×9 in three seasons): the press asks about a run once. A streak that has
    /// already had its press conference is old news until it ends, and a new run of the same kind waits five weeks
    /// (<see cref="RepeatDays"/>), so the next question is about something else.
    /// </summary>
    private bool StreakIsNews(string topic) =>
        Fresh(topic) && !(Media.LastTopic.TryGetValue(topic, out var asked) && MyStreakStart() is { } start && asked >= start);

    /// <summary>The question for a run, varied by its length and the club's place, so a season's streak questions don't read alike.</summary>
    public static string StreakQuestion(int streak, int rank, int teams, int variant, bool favourite = false)
    {
        int n = Math.Abs(streak);
        bool top = teams > 0 && rank > 0 && rank <= Math.Max(1, teams / 4), bottom = teams > 0 && rank > 0 && rank > teams - Math.Max(1, teams / 4);
        if (streak < 0)
        {
            if (n >= 8) return $"\"{n} straight defeats. When does this stop?\"";
            if (top) return $"\"{n} losses in a row for a team near the top. Is something wrong in there?\"";
            return (variant % 3) switch
            {
                0 => $"\"That's {n} defeats in a row. Is this group good enough?\"",
                1 => $"\"{n} losses on the bounce. What are you telling the players?\"",
                _ => $"\"{n} straight defeats. Are you worried about your job?\"",
            };
        }
        if (n >= 8) return $"\"{n} wins in a row. How long can this run go?\"";
        if (bottom) return $"\"{n} straight wins from a team nobody tipped. What's changed?\"";
        return (variant % 3) switch
        {
            0 when favourite => $"\"{n} straight wins. Is this the year?\"",   // H927: not "contenders now?" to the club picked first
            0 => $"\"{n} straight wins. Are you contenders now?\"",
            1 => $"\"{n} on the bounce. What's clicking?\"",
            _ => $"\"{n} wins in a row. Is this the team you wanted?\"",
        };
    }

    /// <summary>The spirit effects on your team right now, as chemistry factors (the Squad page lists them).</summary>
    public List<(string reason, double effect)> SpiritFactors() =>
        Media.Spirit.Where(s => s.TeamId == HumanTeam.Id && s.Until > Today).Select(s => (s.Reason, s.Amount)).ToList();

    private double Motivation => (Coach[Jobs.CoachAttr.Motivation] - 10) / 25.0;

    /// <summary>Monday: settle overdue moments, nudge chemistry by the spirit effects, maybe start a new one.</summary>
    internal void WeeklyMedia()
    {
        if (!Employed) return;
        foreach (var d in OpenDecisions.Where(d => d.Expires <= Today).ToList())
        {
            Resolve(d, d.SafeOption, auto: true);
            Media.AutoAnswered++;
        }
        // Spirit shifts chemistry's target: the weekly update moves a quarter of the way, so do the same for the shift.
        Media.Spirit.RemoveAll(s => s.Until <= Today.AddDays(-60));
        foreach (var s in Media.Spirit.Where(s => s.TeamId == HumanTeam.Id && s.Until > Today))
            HumanTeam.Chemistry = Math.Clamp(HumanTeam.Chemistry + s.Amount * 0.25, 0, 100);

        if (Media.OpenFor(HumanTeam.Id).Count() >= 2 || HumanTeam.Roster.Count < 5) return;
        PendingDecision? opened = null;
        // H662 (run 474): once your club's season is over there's no press conference about it (a "4 straight defeats" a week
        // after the last game held Continue). The week goes on as if it had been asked (the locker room's turn and the random
        // stream unchanged), it just isn't put to you.
        if (Today.DayNumber - Media.LastPress.DayNumber >= PressGapDays && NewPress() is { } press)
        {
            Media.LastPress = Today;
            if (!MyGamesDone) Open(opened = press);
        }
        else if (Today.DayNumber - Media.LastLocker.DayNumber >= LockerGapDays && _rng.Chance(0.5) && NewLocker() is { } locker)
        {
            Media.LastLocker = Today;
            // Run 508 (CI on PR #589): nor a locker-room moment once your season is over ("late for practice again" two weeks after
            // a tier-5 club's last game held Continue); the week's draws are taken as before.
            if (!MyGamesDone) Open(opened = locker);
        }
        // Delegated to the assistant coach (staff part 2): he answers on the spot, his way, and the week's message says so.
        if (opened != null && Delegated.Media && HumanTeam.Staff.Any(x => x.Role == StaffRole.AssistantCoach))
        {
            Resolve(opened, DelegatedAnswer(opened), auto: true, who: $"{HumanTeam.Staff.First(x => x.Role == StaffRole.AssistantCoach).Name} answered");
            Delegated.LastMedia = $"{Today:MMM d}: {opened.Title}: {Quoted(opened.Options[opened.Chosen!.Value].Label)}";
        }
    }

    /// <summary>Run 474 (H662, K73): the press conferences about games (a streak, a blowout, the next big game).</summary>
    private static bool AboutGames(PendingDecision d) => d.Kind == "press" && d.Topic is "losing-streak" or "winning-streak" or "blowout" or "big-game";

    /// <summary>
    /// Run 474 (H662, K73), every day: once your season is over, a press conference about games (a streak, a blowout, "Next up")
    /// lapses with no effect on anyone (Real Madrid's "Next up: Joventut" was still URGENT two weeks after the final). It no
    /// longer holds Continue. During the season a question still holds the game until it's answered (run 343).
    /// </summary>
    internal void LapseStalePress()
    {
        if (!Employed || !MyGamesDone) return;
        foreach (var d in OpenDecisions.Where(AboutGames).ToList())
        {
            d.Chosen = d.SafeOption; d.Auto = true;
            d.Outcome = "Your season is over, so the question lapsed. Nothing changed.";
        }
    }

    /// <summary>Days before the same situation can come up again.</summary>
    private static int RepeatDays(string topic) => topic switch { "mentor" => 300, "feud" or "late" or "dinner" => 90, "winning-streak" or "losing-streak" => 35, DeniedTopic => 120, _ => 0 };   // K100 (run 558): once a window

    private bool Fresh(string topic) => RepeatDays(topic) == 0 || !Media.LastTopic.TryGetValue(topic, out var last) || Today.DayNumber - last.DayNumber >= RepeatDays(topic);

    private void Open(PendingDecision d)
    {
        Media.LastTopic[d.Topic] = Today;
        if (d.Kind == "locker") Media.Told[d.Topic] = Media.Told.GetValueOrDefault(d.Topic) + 1;   // H837 (run 552)
        d.Id = Media.NextId++;
        d.TeamId = HumanTeam.Id;
        d.Created = Today;
        d.Expires = Today.AddDays(AnswerDays);
        Media.Decisions.Add(d);
        if (Media.Decisions.Count > 80) Media.Decisions.RemoveAll(x => !x.Open && x.Id < Media.NextId - 80);
    }

    /// <summary>
    /// After the week's results go out: this week's press conference or locker-room moment rides on that message instead of
    /// adding its own (inbox volume: 230+ messages in three seasons was already over the target).
    /// </summary>
    internal void AttachPressToResults()
    {
        foreach (var d in Media.Decisions.Where(d => (d.Open || d.Created == Today) && d.MessageId == 0 && d.TeamId == HumanTeam.Id))
        {
            bool press = d.Kind == "press";
            string heading = press ? "PRESS CONFERENCE" : "IN THE LOCKER ROOM";
            string ask = d.Open
                ? $"{d.Text}\nAnswer below, or let your assistant."
                : $"{d.Text}\n{d.Outcome}"; // delegated: already handled by your assistant coach
            var week = Inbox.FirstOrDefault(m => m.Date == Today && m.Category == "Game" && IsResultsTitle(m.Title) && Media.ForMessage(m.Id) == null);
            if (week != null)
            {
                Inbox[Inbox.IndexOf(week)] = new InboxMessage { Id = week.Id, Date = week.Date, Title = week.Title + (press ? " · press conference" : " · locker room"),
                    Body = week.Body + $"\n\n{heading}: {ask}", Category = week.Category, Read = week.Read };
                d.MessageId = week.Id;
            }
            else
            {
                Post(d.Title, ask, press ? "Game" : "Squad");
                d.MessageId = Inbox[0].Id;
            }
        }
    }

    /// <summary>The same line twice in four months lands softer: each repeat counts for less ("they've heard it before").</summary>
    private double Freshness(PendingDecision d, int option, out bool repeated)
    {
        string key = $"{d.Topic}:{option}";
        int repeats = Media.Said.Count(x => x.Key == key && Today.DayNumber - x.Date.DayNumber < 120);
        Media.Said.Add(new SaidLine { Key = key, Date = Today });
        Media.Said.RemoveAll(x => Today.DayNumber - x.Date.DayNumber >= 120);
        repeated = repeats > 0;
        return 1 / (1 + 0.6 * repeats);
    }

    // ---- the press room

    private PendingDecision? NewPress()
    {
        int streak = MyStreak();
        var stats = MyStats;
        // The top two decide below whether a random number is drawn: the table's order is part of the result (run 536, H614).
        var table = MyTable;
        int rank = table.FindIndex(r => r.Team == HumanTeam) + 1;
        int variant = Media.Decisions.Count(d => d.TeamId == HumanTeam.Id && d.Topic is "winning-streak" or "losing-streak");   // rotates the wording
        if (streak <= -4 && StreakIsNews("losing-streak"))
            return Press("losing-streak", SeriesPress()?.Title ?? $"{-streak} straight defeats",   // K114 (bug run B1): behind in a series, it's the series they ask about
                SeriesPress()?.Question ?? StreakQuestion(streak, rank, table.Count, variant), 0, new()
                {
                    O("Back the players", "Squad morale up a little; the board would like more urgency"),
                    O("Demand more", "Professionals respond, thin-skinned players sulk; the board approves"),
                    O("Take the blame", "Pressure off the players and spirit up for three weeks; your standing with the board dips"),
                });
        if (streak >= 4 && StreakIsNews("winning-streak"))
            return Press("winning-streak", LeagueRunPress(streak)?.Title ?? $"{streak} wins in a row",   // K103 (run 562): the league's own run
                LeagueRunPress(streak)?.Question ?? StreakQuestion(streak, rank, table.Count, variant, favourite: (rank == 1 && MyRecord.Games >= 20) || Jobs.Board.ProjectedRank(ContextOf(HumanTeam), HumanTeam) <= 2), 1, new()
                {
                    O("\"We can beat anyone\"", "Morale up, the big egos most; the board likes the ambition"),
                    O("\"One game at a time\"", "Spirit up for four weeks"),
                    O($"Credit {TopScorer(stats)?.LastName ?? "the players"}", "Your top scorer gets a lasting lift; the rest a little"),
                });
        var played = MyGames().Where(g => g.Played && g.Date > Today.AddDays(-7)).ToList();
        var last = played.Where(g => !OldNews(g.Date, g.Opponent.Id, played.Select(x => (x.Date, x.Opponent.Id, x.Won)))).OrderByDescending(g => Math.Abs((g.Us ?? 0) - (g.Them ?? 0))).FirstOrDefault();
        if (last != null && (last.Them ?? 0) - (last.Us ?? 0) >= 22)
            return Press("blowout", $"Beaten by {(last.Them ?? 0) - (last.Us ?? 0)} by {last.Opponent.Abbreviation}",
                $"\"{(Hardwood.Core.Presentation.GameCalls.Article(last.Them ?? 0) == "an" ? "An" : "A")} {last.Them}-{last.Us} loss to {last.Opponent.TheFullName}. What happened out there?\"", 0, new()   // H577 (run 432): said as a loss; H838 (run 550): "to Fenerbahçe"
                {
                    O("\"One bad night\"", "Squad morale up a little"),
                    O("\"Unacceptable\"", "Professionals respond, thin-skinned players sulk; the board approves"),
                    O($"Credit {last.Opponent.Abbreviation}", "Spirit up a little for two weeks"),
                });
        // H775 (run L7): not about a man who is out for weeks: he isn't there to look frustrated.
        var sore = HumanTeam.Roster.Where(p => p.Morale < 35 && !People.PeopleEngine.LongHurt(p, Today) && !(Media.AskedAbout.TryGetValue(p.Id, out var d) && Today.DayNumber - d.DayNumber < 60))
            .OrderByDescending(p => p.CurrentAbility).FirstOrDefault();
        if (sore != null)
        {
            Media.AskedAbout[sore.Id] = Today;
            var dp = Press("unhappy-player", $"Questions about {sore.Name}",
                $"\"{sore.Name} looks frustrated. Is there a problem?\"", 1, new()
                {
                    O("Back him in public", $"A lasting lift for {sore.LastName}; big egos in the squad notice"),
                    O("Keep it in house", $"No story; {sore.LastName} appreciates the discretion a little"),
                    O("Call him out", $"{sore.LastName} is hurt, the professionals approve, spirit dips"),
                });
            dp.PlayerIds.Add(sore.Id);
            return dp;
        }
        if (NextMyGame is { } next && table.Count > 2 && table.Take(2).Any(r => r.Team == next.Opponent) && next.Date <= Today.AddDays(4) && _rng.Chance(0.5))
            // H1015 (run B4): the answer can fall due after the game itself, so the question is about them, not about what is next.
            return Press("big-game", $"How good are {next.Opponent.TheFullName}?",
                $"\"{next.Opponent.TheFullNameCap} are near the top of the table. How good are they?\"", 0, new()
                {
                    O("Respect them", "Spirit up a little for three weeks"),
                    O("\"We're the better team\"", "Morale up (more with a motivating coach); the board likes it"),
                    O("No comment", "Nothing changes"),
                });
        return null;
    }

    /// <summary>H975 (run 578): the press doesn't go back to a game once two more are played, or once you have beaten them since.</summary>
    internal static bool OldNews(DateOnly on, int opponent, IEnumerable<(DateOnly Date, int Opponent, bool Won)> played) =>
        played.Where(x => x.Date > on).ToList() is var since && (since.Count >= 2 || since.Any(x => x.Opponent == opponent && x.Won));

    private static PendingDecision Press(string topic, string title, string text, int safe, List<DecisionOption> options) =>
        new() { Kind = "press", Topic = topic, Title = $"Press conference: {title}", Text = text, SafeOption = safe, Options = options };

    private static DecisionOption O(string label, string hint) => new() { Label = label, Hint = hint };

    private Player? TopScorer(Dictionary<int, PlayerSeasonStats> stats) =>
        HumanTeam.Roster.OrderByDescending(p => stats.TryGetValue(p.Id, out var s) && s.Games > 0 ? (double)s.Points / s.Games : 0).FirstOrDefault();

    // ---- the locker room

    internal PendingDecision? NewLocker()
    {
        // H909 (run 564): only men who are here practise, scrimmage or miss the bus (26 of 54 moments starred a man out hurt).
        var here = HumanTeam.Roster.Where(p => p.PlaysFor(HumanTeam, Today)).ToList();
        var rot = here.OrderByDescending(p => p.CurrentAbility).Take(10).ToList();
        var options = new List<Func<PendingDecision?>>
        {
            () =>
            {
                var hot = rot.Where(p => p.Hidden.Ego >= 14 || p.Hidden.Temperament <= 7).OrderByDescending(p => p.Hidden.Ego).ToList();
                // The two biggest egos who haven't had this out twice already (Booker and Goodwin clashed seven times in four years).
                var pair = (from i in Enumerable.Range(0, hot.Count) from j in Enumerable.Range(i + 1, hot.Count - i - 1)
                            orderby i + j, i where LockerTimes("feud", hot[i], hot[j]) < SameMenTimes select (A: hot[i], B: hot[j])).FirstOrDefault();
                if (pair.A == null) return null;
                var (older, younger) = pair.A.Age(Today) >= pair.B.Age(Today) ? (pair.A, pair.B) : (pair.B, pair.A);
                var d = Locker("feud", $"{older.LastName} and {younger.LastName} clash",
                    Worded("feud",
                        $"{older.Name} and {younger.Name} had words at practice and it carried into the film session.",
                        $"A hard screen in a scrimmage, and {older.Name} and {younger.Name} had to be pulled apart.",
                        $"{younger.Name} wanted the ball at the end of practice, {older.Name} told him to earn it, and they haven't spoken since.",
                        $"{older.Name} called out {younger.Name}'s effort in front of everyone. {younger.LastName} didn't take it quietly.") + LastClash(older, younger), 0, new()
                    {
                        O("Sit them down together", "Both calm down; spirit up for three weeks (more with good man-management)"),
                        O($"Back {older.LastName}", $"{older.LastName} is pleased, {younger.LastName} is not"),
                        O("Let them sort it out", "Spirit dips for three weeks"),
                    });
                d.PlayerIds.AddRange(new[] { older.Id, younger.Id });
                return d;
            },
            () =>
            {
                var late = here.Where(p => p.Hidden.Professionalism <= 7 && LockerTimes("late", p) < SameMenTimes).OrderBy(p => p.Hidden.Professionalism).FirstOrDefault();
                if (late == null) return null;
                var d = Locker("late", $"{late.LastName} late for practice",
                    Worded("late",
                        $"{late.Name} turned up late for practice this week. The others noticed.",
                        $"The bus was held ten minutes for {late.Name} this morning. Nobody on it said much.",
                        $"{late.Name} missed the start of film, coffee in hand. A few of the others looked your way.",
                        $"{late.Name} slept through the morning shootaround. His teammates covered for him; the staff didn't."), 1, new()
                    {
                        O("Fine him", $"{late.LastName} sulks; the locker room respects it (spirit up)"),
                        O("A word in private", $"{late.LastName} appreciates it; nothing else changes"),
                        O("Let it go", "Spirit dips for three weeks"),
                    });
                d.PlayerIds.Add(late.Id);
                return d;
            },
            () =>
            {
                var vet = here.Where(p => p.Age(Today) >= 30 && p.Hidden.Professionalism >= 13).OrderByDescending(p => p.Hidden.Professionalism).FirstOrDefault();
                int young = HumanTeam.Roster.Count(p => p.Age(Today) <= 23);
                if (vet == null || young == 0) return null;
                string them = young == 1 ? "our one young player" : $"the {young} young players";   // H870 (run 556): "the 1 young player"
                var d = Locker("mentor", $"{vet.LastName} offers to mentor",
                    Worded("mentor",
                        $"{vet.Name} has offered to take {them} under his wing: extra film, extra shooting, a word after games.",
                        $"{vet.Name} remembers who did it for him as a rookie. He'd like to do the same for {them}{(young == 1 ? "" : " here")}.",
                        $"{vet.Name} has been staying late with {them} anyway. He asks if you'd make it a regular thing."), 0, new()
                    {
                        O("Make it official", $"{vet.LastName} and {(young == 1 ? "the young player" : "the young players")} get a lift; spirit up for four weeks"),
                        O("Not now", $"{vet.LastName} is a little disappointed"),
                    });
                d.PlayerIds.Add(vet.Id);
                return d;
            },
            () =>
            {
                if (MyStreak() < 3) return null;
                // CS4 (run 129): a college program has no money to spend; the dinner is the coach's call, not a bill.
                return Locker("dinner", "A team dinner?",
                    InCollege ? Worded("dinner", "The players want to celebrate the run with a team dinner together.", "Winning is fun, and the players would like an evening together to enjoy it. They ask if you'd set up a dinner.",
                            "The seniors have found a place that seats the whole team. They think this run deserves a dinner.")
                        : Worded("dinner", "The players want to celebrate the run with a team dinner, on the club.", "Winning is fun, and the players would like an evening together to enjoy it, on the club.",
                            "The veterans have found a place that seats the whole team. They think this run deserves a dinner, on the club."), 0, new()
                    {
                        InCollege ? O("Set it up", "Spirit up for four weeks") : O($"Pay for it (${DinnerCost / 1000}K)", "Spirit up for four weeks"),
                        O("Not this time", "Spirit dips a little for two weeks"),
                    });
            },
        };
        // Try them in a random order; the first that fits is this week's moment.
        foreach (var make in options.OrderBy(_ => _rng.NextDouble()))
            if (make() is { } d && Fresh(d.Topic)) return d;
        return null;
    }

    /// <summary>H909 (run 564): the same pair clashes, and the same man is late, at most this often in <see cref="SameMenDays"/>.</summary>
    internal const int SameMenTimes = 2, SameMenDays = 730;

    /// <summary>How often this moment has starred these men in the last two years, read from the moments the game keeps.</summary>
    internal int LockerTimes(string topic, params Player[] men) => Media.Decisions.Count(d => d.Topic == topic && d.TeamId == HumanTeam.Id
        && Today.DayNumber - d.Created.DayNumber < SameMenDays && men.All(p => d.PlayerIds.Contains(p.Id)));

    /// <summary>H837 (run 560): what became of the last quarrel, when the same two clash again: when it was, and what you did about it.
    /// Read from the moments the game keeps; empty when there was none.</summary>
    internal string LastClash(Player a, Player b)
    {
        var last = Media.Decisions.Where(d => d.Topic == "feud" && !d.Open && d.TeamId == HumanTeam.Id && d.PlayerIds.Contains(a.Id) && d.PlayerIds.Contains(b.Id)).MaxBy(d => d.Id);
        if (last?.Chosen is not { } did) return "";
        string when = last.Created.ToString(last.Created.Year == Today.Year ? "MMMM" : "MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        string backed = HumanTeam.Roster.FirstOrDefault(p => p.Id == last.PlayerIds[0])?.LastName ?? a.LastName;
        return $" It isn't their first: in {when} " + did switch
        {
            0 => $"{(last.Auto ? "your assistant" : "you")} sat them down together, and it held until now.",
            1 => $"{(last.Auto ? "your assistant" : "you")} backed {backed}, and the other man hasn't forgotten.",
            _ => $"{(last.Auto ? "your assistant" : "you")} left them to sort it out, and they never did.",
        };
    }

    /// <summary>H837 (run 552): the same moment in other words each time it comes up (<see cref="People.MediaDesk.Told"/> counts them), from a
    /// place that differs between careers. No random number is drawn.</summary>
    internal string Worded(string topic, params string[] ways) => ways[(int)(((ulong)Media.Told.GetValueOrDefault(topic) + Seed) % (ulong)ways.Length)];

    public const long DinnerCost = 40_000;

    private static PendingDecision Locker(string topic, string title, string text, int safe, List<DecisionOption> options) =>
        new() { Kind = "locker", Topic = topic, Title = $"Locker room: {title}", Text = text, SafeOption = safe, Options = options };

    // ---- answers

    /// <summary>Answer an open press question or locker-room moment. Returns what happened.</summary>
    public string Answer(int decisionId, int option)
    {
        var d = Media.Find(decisionId);
        if (d == null || d.TeamId != HumanTeam.Id) return "That moment has passed.";
        if (!d.Open) return d.Outcome ?? "Already answered.";
        if (option < 0 || option >= d.Options.Count) return "Pick one of the answers.";
        if (DeniedAnswerBlocked(d, option) is { } blocked) return blocked;
        Media.Answered++;
        Coach.SeasonAnswers++;
        return Resolve(d, option, auto: false);
    }

    /// <summary>H480 (run 372): leave one question to your assistant, who answers it his way at once.</summary>
    public string LetAssistantAnswer(int decisionId)
    {
        var d = Media.Find(decisionId);
        if (d == null || d.TeamId != HumanTeam.Id) return "That moment has passed.";
        if (!d.Open) return d.Outcome ?? "Already answered.";
        var asst = HumanTeam.Staff.FirstOrDefault(x => x.Role == Model.StaffRole.AssistantCoach);
        return Resolve(d, DelegatedAnswer(d), auto: true, who: asst == null ? "Your bench answered" : $"{asst.Name} answered");
    }

    private string Resolve(PendingDecision d, int option, bool auto, string? who = null)
    {
        d.Chosen = option; d.Auto = auto;
        var team = HumanTeam;
        var squad = team.Roster;
        Player? P(int i) => i < d.PlayerIds.Count ? squad.FirstOrDefault(p => p.Id == d.PlayerIds[i]) : null;
        double fresh = Freshness(d, option, out bool repeated);
        double man = Coach.TalkMultiplier(true);
        double mot = 1 + Motivation;
        var notes = new List<string>();

        void Morale(Player? p, double delta) { if (p != null) p.Morale = Math.Clamp(p.Morale + delta * (delta > 0 ? fresh : 1), 0, 100); }
        void All(double delta, Func<Player, bool>? who = null) { foreach (var p in squad.Where(who ?? (_ => true))) Morale(p, delta); }
        void Lift(Player? p, double amount, int days, string reason) { if (p != null) PeopleEngine.Boost(p, amount * fresh, Today.AddDays(days), reason, Today); }
        void Spirit(double amount, int days, string reason) => Media.Spirit.Add(new SpiritEffect { TeamId = team.Id, Amount = Math.Round(amount > 0 ? amount * fresh : amount, 1), Until = Today.AddDays(days), Reason = reason });
        // The board hears the same line less each time too, so a run of the same answer can't cost (or win) you the job.
        void Board(double delta) { if (Job.Employed) Job.Confidence = Math.Clamp(Job.Confidence + delta * fresh, 0, 100); }

        switch (d.Topic, option)
        {
            case ("losing-streak", 0): All(4 * mot); Board(-1); notes.Add("The players appreciated the support."); break;
            case ("losing-streak", 1):
                All(3, p => p.Hidden.Professionalism >= 13); All(-5, p => p.Hidden.Temperament <= 7); Board(3);
                notes.Add("The professionals took it as a challenge; the thin-skinned took it personally."); break;
            case ("losing-streak", 2): All(3); Spirit(3, 21, "You took the heat in the press"); Board(-3); notes.Add("The pressure is on you now, not them."); break;

            case ("winning-streak", 0): All(4 * mot); All(3, p => p.Hidden.Ego >= 14); Board(2); notes.Add("The squad loved it. Now they have to back it up."); break;
            case ("winning-streak", 1): Spirit(3, 28, "Keeping everyone grounded"); notes.Add("Steady, humble, focused."); break;
            case ("winning-streak", 2):
                var top = TopScorer(MyStats); Lift(top, 8, 28, "Praised in the press"); All(2);
                notes.Add($"{top?.LastName ?? "The team"} enjoyed the headlines."); break;

            case ("unhappy-player", 0):
                Lift(P(0), 10 * man, 30, "Backed in public"); All(-1, p => p.Hidden.Ego >= 15 && p.Id != d.PlayerIds[0]);
                notes.Add($"{P(0)?.LastName} was glad of it; a couple of big egos wondered where their praise was."); break;
            case ("unhappy-player", 1): Morale(P(0), 2); notes.Add("No story today."); break;
            case ("unhappy-player", 2):
                Morale(P(0), -12); if (P(0) is { } sore) sore.UnhappyWeeks += 1;
                All(2, p => p.Hidden.Professionalism >= 14 && p.Id != d.PlayerIds[0]); Spirit(-2, 14, "A teammate criticised in public");
                notes.Add($"{P(0)?.LastName} took it badly."); break;

            case ("blowout", 0): All(3 * mot); notes.Add("The squad moved on quickly."); break;
            case ("blowout", 1):
                All(3, p => p.Hidden.Professionalism >= 13); All(-4, p => p.Hidden.Temperament <= 7); Board(2);
                notes.Add("Practice was sharp the next morning; a couple of players took it personally."); break;
            case ("blowout", 2): Spirit(1.5, 14, "Gracious in defeat"); notes.Add("Honest and calm."); break;

            case ("big-game", 0): Spirit(1.5, 21, "Respect for a rival"); notes.Add("Quiet confidence."); break;
            case ("big-game", 1): All(4 * mot); Board(1); notes.Add("Bulletin-board material, but the squad is fired up."); break;
            case ("big-game", 2): notes.Add("Nothing to report."); break;

            case ("feud", 0): Morale(P(0), 3); Morale(P(1), 3); Spirit(3 * man, 21, "A feud settled"); notes.Add("They shook hands."); break;
            case ("feud", 1): Morale(P(0), 6); Morale(P(1), -8); notes.Add($"{P(1)?.LastName} feels you took sides."); break;
            case ("feud", 2): Spirit(-3, 21, "A feud left to fester"); notes.Add("It hasn't gone away."); break;

            case ("late", 0): Morale(P(0), -6); Spirit(2, 21, "Standards enforced"); notes.Add($"{P(0)?.LastName} paid up, grumbling."); break;
            case ("late", 1): Morale(P(0), 3 * man); notes.Add("He promised it won't happen again."); break;
            case ("late", 2): Morale(P(0), 1); Spirit(-3, 21, "Lateness let go"); notes.Add("The others noticed you let it go."); break;

            case ("mentor", 0):
                Lift(P(0), 5, 42, "Mentoring the young players"); All(4, p => p.Age(Today) <= 23); Spirit(2, 28, "A veteran mentoring the kids");
                notes.Add($"{P(0)?.LastName} has taken the young players under his wing."); break;
            case ("mentor", 1): Morale(P(0), -4); notes.Add("He understood, but he was disappointed."); break;

            case (DeniedTopic, _): if (P(0) is { } denied) notes.Add(AnswerDenied(d, option, denied)); break;   // K100 (run 558)

            case ("dinner", 0): if (!InCollege) team.Money.Balance -= DinnerCost; Spirit(4, 28, "A team dinner"); notes.Add("A good night out."); break;
            case ("dinner", 1): Spirit(-1, 14, "No team dinner"); notes.Add("A few long faces."); break;
        }
        if (repeated) notes.Add("They've heard that one before, so it counted for less.");
        who ??= auto ? "Your assistant answered for you" : "You answered";
        d.Outcome = $"{who}: {Quoted(d.Options[option].Label)}. {string.Join(" ", notes)}";
        return d.Outcome;
    }
}
