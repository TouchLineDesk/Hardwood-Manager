using Hardwood.Core.Engine;
using Hardwood.Core.Season;

namespace Hardwood.Core.Guide;

/// <summary>The three things a new job's first week asks of you (run 307, tactics overhaul slice T4).</summary>
public enum FirstWeekStep { Tactics, Rotation, Practice }

/// <summary>One card in Home's first-week strip: a short title, a one- or two-word state, and the two presses it offers
/// (open the page, or hand it to the staff). <see cref="Tip"/> is the card's tooltip, the only sentence it carries.</summary>
public sealed record FirstWeekItem(FirstWeekStep Step, string Title, string Icon, string State, bool Done, string Page, string HandOff, string Tip);

/// <summary>
/// Run 307 (Danny's note `danny-playtest-dec3-v0287`, point D: "the game feels like it has a large steep learning curve";
/// `claude/tactics-overhaul-design.md`, slice T4): the first hour. A new job opens with three cards on Home (tactics,
/// rotation, practice week), each one press to open its page or one press to hand it to the staff, so the first week is
/// set in three presses at most. What you did is kept with the app settings, per job (<see cref="GuideProgress.FirstWeek"/>),
/// beside what the game itself records (a rotation you set, a practice week you painted, training handed to the staff):
/// nothing is added to the save.
/// </summary>
public static class FirstWeek
{
    /// <summary>The strip goes once you've coached this many games in the job (or set all three, or hidden it).</summary>
    public const int GamesShown = 3;

    /// <summary>Marks kept per job.</summary>
    public const string TacticsAssistant = "tactics:assistant", TacticsSeen = "tactics:seen", RotationAuto = "rotation:auto",
        RotationSeen = "rotation:seen", PracticeSeen = "practice:seen", Hidden = "hidden";

    /// <summary>The job this first week belongs to: the world, the coach, the club and the day he was hired. A new job gets a
    /// new first week; reloading the same save keeps its marks.</summary>
    public static string Key(GameSession s) => $"{s.Seed:x}|{s.Coach.Name}|{s.HumanTeam.Id}|{s.Job.HiredOn:yyyy-MM-dd}";

    public static HashSet<string> Marks(GameSession s, GuideProgress progress)
    {
        var key = Key(s);
        if (!progress.FirstWeek.TryGetValue(key, out var marks)) progress.FirstWeek[key] = marks = new();
        return marks;
    }

    /// <summary>Games you've coached in this job so far.</summary>
    public static int GamesCoached(GameSession s) => s.MyGames().Count(g => g.Played && g.Date > s.Job.HiredOn);

    /// <summary>Whether Home shows the strip: you coach a club, the job is young, something is left and you haven't hidden it.</summary>
    public static bool Shows(GameSession s, GuideProgress progress)
    {
        if (!s.Employed) return false;
        // A read: don't add an entry for a job just by asking.
        var marks = progress.FirstWeek.TryGetValue(Key(s), out var have) ? have : new HashSet<string>();
        if (marks.Contains(Hidden)) return false;
        if (GamesCoached(s) >= GamesShown) return false;
        return Items(s, marks).Any(i => !i.Done);
    }

    /// <summary>The assistant panel leaves tactics, rotation and the practice week to the strip while it shows, and once all
    /// three are set from it (so a hand-off doesn't bring back "Look at Rotation").</summary>
    public static bool Owns(GameSession s, GuideProgress progress)
    {
        if (!s.Employed) return false;
        var marks = progress.FirstWeek.TryGetValue(Key(s), out var have) ? have : new HashSet<string>();
        return Shows(s, progress) || Items(s, marks).All(i => i.Done);
    }

    public static IReadOnlyList<FirstWeekItem> Items(GameSession s, HashSet<string> marks)
    {
        var team = s.HumanTeam;
        string tactics = marks.Contains(TacticsAssistant) ? "Assistant's" : marks.Contains(TacticsSeen) ? "Reviewed" : "To do";
        string rotation = team.DepthChart != null ? "Set by you" : marks.Contains(RotationAuto) ? "Automatic" : marks.Contains(RotationSeen) ? "Reviewed" : "To do";
        string practice = s.Delegated.Training ? "Staff's" : team.Training.Week != null ? "Your week" : marks.Contains(PracticeSeen) ? "Reviewed" : "To do";
        return new[]
        {
            new FirstWeekItem(FirstWeekStep.Tactics, "Tactics", "ClipboardList", tactics, tactics != "To do", "Tactics", "Assistant's set-up",
                "How we play: the system, the defence and each player's role. \"Assistant's set-up\" picks the system and scheme that suit the roster and puts everyone in his best role; you can change any of it later."),
            new FirstWeekItem(FirstWeekStep.Rotation, "Rotation", "Repeat", rotation, rotation != "To do", "Rotation", "Keep automatic",
                "Who starts and how many minutes each player gets. \"Keep automatic\" lets your assistant pick the five and share the minutes before every game, around injuries and fatigue."),
            new FirstWeekItem(FirstWeekStep.Practice, "Practice week", "Dumbbell", practice, practice != "To do", "Staff & Training", "Staff runs it",
                "The weekly practice calendar: how hard the team works and on what. \"Staff runs it\" hands it to your development coach, who sets the intensity and each young player's focus every Monday."),
        };
    }

    public static int DoneCount(GameSession s, HashSet<string> marks) => Items(s, marks).Count(i => i.Done);

    /// <summary>The card's second press: hand the step to the staff. Returns the line the strip shows.</summary>
    public static string HandOff(GameSession s, FirstWeekStep step, HashSet<string> marks)
    {
        var team = s.HumanTeam;
        switch (step)
        {
            case FirstWeekStep.Tactics:
                var presets = team.Tactic.Presets; var late = team.Tactic.LateGamePreset;
                CoachAi.AssistantSetup(team, s.InCollege);
                team.Tactic.Presets = presets; team.Tactic.LateGamePreset = late;
                marks.Add(TacticsAssistant);
                return "Tactics: your assistant's set-up.";
            case FirstWeekStep.Rotation:
                team.DepthChart = null;
                marks.Add(RotationAuto);
                return "Rotation: automatic before every game.";
            default:
                s.Delegated.Training = true;
                s.DelegateTrainingNow();
                return "Practice: your staff plans the week.";
        }
    }

    /// <summary>A page you opened in this job counts as reviewed for its card.</summary>
    public static void Visited(GameSession s, string page, GuideProgress progress)
    {
        if (!s.Employed) return;
        // The practice card counts the Training tab, not the Staff page's Overview (StaffViewModel passes "Training").
        string? mark = page switch { "Tactics" => TacticsSeen, "Rotation" => RotationSeen, "Training" => PracticeSeen, _ => null };
        if (mark != null) Marks(s, progress).Add(mark);
    }
}
