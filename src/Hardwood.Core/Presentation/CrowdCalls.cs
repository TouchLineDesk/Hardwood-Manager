using Hardwood.Core.College;
using Hardwood.Core.Engine;

namespace Hardwood.Core.Presentation;

/// <summary>What the home crowd does at a moment, as the commentary hears it (K25's leftover, run 237).</summary>
public enum CrowdRead
{
    /// <summary>The house comes down: a home dunk, an and-one or a late lead change (the sound's eruption).</summary>
    Erupt,
    /// <summary>A home foul in a tight finish, or now and then: the crowd boos the call (the sound's boo).</summary>
    Boo,
    /// <summary>A home three rims out in a close game (the sound's "ohh").</summary>
    Oh,
    /// <summary>The visitors take the lead late, or hit a three in a close finish: the building goes quiet (the sound's
    /// loudest groan).</summary>
    Silenced,
    /// <summary>The home side has just fallen 15 behind: the crowd gives up on the small things (the sound's blowout rule).</summary>
    Hushed,
}

/// <summary>
/// K25's leftover (critic reviews #22–#23; Danny's `danny-broadcast-nov27` (c)): the commentary hears the crowd. The
/// reads come from the same moments and the same rules as the crowd's sounds (<c>Hardwood.Desktop.Audio.Reactions</c>,
/// which uses <see cref="BlowoutDeficit"/>, <see cref="IsAndOne"/> and <see cref="LateLeadChange"/> from here), so the
/// words never say the building erupted when the sound groaned. Presentation only: no engine, RNG or save change, and
/// the wording is keyed on the possession's number, never the choreographer's random stream.
/// <para>At most one crowd line a possession. It is its own line a second after the play when the bar has room;
/// otherwise a short clause on the play's own line. Nothing is said after a period's horn.</para>
/// </summary>
public static class CrowdCalls
{
    /// <summary>Down this many or more, the home crowd only answers the big plays (Danny's run 157 note).</summary>
    public const int BlowoutDeficit = 15;
    /// <summary>A crowd line of its own waits this long after the play (the play's line stays up first).</summary>
    public const double Delay = 1.0;
    /// <summary>H1053 (bug run B10): the building "erupts" in the last period of a game within this many points; before that a dunk gets a
    /// cheer. "All square at 2-2. The crowd is on its feet!" came 28 seconds in.</summary>
    public const int CloseEnough = 10;
    /// <summary>The room a crowd line of its own needs before the next line.</summary>
    public const double Room = 1.6;

    /// <summary>A made shot at <paramref name="i"/> that has exactly one free throw by the shooter after it (an and-one).</summary>
    public static bool IsAndOne(IReadOnlyList<(double T, PlayEvent E)> moments, int i)
    {
        var e = moments[i].E;
        return moments.Skip(i + 1).TakeWhile(m => m.E.Kind is PlayKind.Foul or PlayKind.FreeThrow)
            .Count(m => m.E.Kind == PlayKind.FreeThrow && m.E.Actor == e.Actor) == 1;
    }

    /// <summary>In the last regulation period (or overtime), the home side goes from level or behind to in front.</summary>
    public static bool LateLeadChange(PlayEvent e, int periods, int homeBefore, int awayBefore) =>
        e.Period >= periods && homeBefore <= awayBefore && e.HomeScore > e.AwayScore;

    /// <summary>The crowd's reads for one possession, in time order, from the choreography's moments.</summary>
    public static List<(double T, CrowdRead Read)> Reads(Choreography c)
    {
        var reads = new List<(double, CrowdRead)>();
        var input = c.Input;
        int home = input.StartHomeScore, away = input.StartAwayScore;
        var moments = c.Moments;
        int deepest = Math.Max(input.HomeDeepestDeficit, input.StartAwayScore - input.StartHomeScore);
        for (int i = 0; i < moments.Count; i++)
        {
            var (t, e) = moments[i];
            int hBefore = home, aBefore = away;
            home = e.HomeScore; away = e.AwayScore;
            bool late = e.Period >= input.Periods;
            bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
            switch (e.Kind)
            {
                case PlayKind.Shot when e.Made && e.Home:
                    // Beaten badly, the words only now and then (a rare cheer isn't rare four times a quarter).
                    if ((Choreography.IsDunk(e) || IsAndOne(moments, i) || LateLeadChange(e, input.Periods, hBefore, aBefore))
                        && (aBefore - hBefore < BlowoutDeficit || input.Index % 3 == 0)) reads.Add((t, CrowdRead.Erupt));
                    break;
                case PlayKind.Shot when e.Made:
                    // The visitors: a late go-ahead basket, or a three in a one-possession finish.
                    if (late && (aBefore <= hBefore && away > home || three && Math.Abs(hBefore - aBefore) <= 3)) reads.Add((t, CrowdRead.Silenced));
                    else if (deepest < BlowoutDeficit && away - home >= BlowoutDeficit) reads.Add((t, CrowdRead.Hushed));
                    deepest = Math.Max(deepest, away - home);
                    break;
                // Run 464 (found by Run237 in CI): a home airball groans (Reactions' airball cue), so the words don't say "ohh".
                case PlayKind.Shot when e.Home && !e.Blocked && three && Math.Abs(hBefore - aBefore) <= 6 && !c.Airballs.Contains(e):
                    // The sound's "ohh" plays at every close miss from deep; the words only in a one-possession game, late
                    // (or now and then earlier), so it isn't said a dozen times a game.
                    if (late && Math.Abs(hBefore - aBefore) <= 3 || input.Index % 5 == 0) reads.Add((t, CrowdRead.Oh));
                    break;
                case PlayKind.Foul when e.Home:
                    // The sound boos every home foul; the words only now and then, and always in a tight finish.
                    if (late && Math.Abs(hBefore - aBefore) <= 8 || input.Index % 4 == 0) reads.Add((t, CrowdRead.Boo));
                    break;
            }
        }
        return reads;
    }

    /// <summary>The order a possession's reads are said in (one a possession).</summary>
    private static int Rank(CrowdRead r) => r switch { CrowdRead.Erupt => 0, CrowdRead.Silenced => 1, CrowdRead.Hushed => 2, CrowdRead.Oh => 3, _ => 4 };

    /// <summary>Visual run V16: a student section with a name is heard by it, on about a third of the cheers and boos; null leaves the line as it always was.</summary>
    private static string? Named(CrowdRead read, int index, bool beaten, StudentSection? section) => section == null || beaten || index % 3 != 0 ? null : read switch
    {
        CrowdRead.Erupt => PossessionChoreographer.Vary(index / 3, $"Listen to {section.Said}!", $"That one is for {section.Said}!", $"What a noise from {section.Said}!"),
        CrowdRead.Boo => PossessionChoreographer.Vary(index / 3, $"Boos from {section.Said}", $"No love for that call from {section.Said}"),
        _ => null,
    };

    /// <summary>The crowd's line, as its own line on the bar.</summary>
    /// <param name="beaten">The home side was already down <see cref="BlowoutDeficit"/> or more.</param>
    public static string Line(CrowdRead read, int index, string homeName, bool beaten, bool late, bool neutral = false, string awayName = "", StudentSection? section = null) =>
        neutral ? NeutralLine(read, index, homeName, awayName, beaten, late) : Named(read, index, beaten, section) ?? read switch
    {
        CrowdRead.Erupt when beaten => PossessionChoreographer.Vary(index, "A rare cheer from the home crowd tonight", "Something for the home fans to cheer, at last"),
        CrowdRead.Erupt => PossessionChoreographer.Vary(index, "The building erupts!", "Listen to this place!", $"The {homeName} crowd is on its feet!", "The roof just about comes off!"),
        CrowdRead.Boo => PossessionChoreographer.Vary(index, "The crowd lets the officials hear it", "Boos rain down on that call", $"The {homeName} fans don't like that one"),
        CrowdRead.Oh => PossessionChoreographer.Vary(index, "Ohh! The crowd thought that one was down", "So close: the building groans"),
        CrowdRead.Silenced => PossessionChoreographer.Vary(index, "That quiets the building", "You could hear a pin drop in here", "That one silences the crowd"),
        _ => late ? PossessionChoreographer.Vary(index, "The home fans start heading for the exits", "The crowd has seen enough")
                  : PossessionChoreographer.Vary(index, "The crowd has gone quiet", "Not much for the home fans to shout about"),
    };

    /// <summary>H1053 (bug run B10): a home dunk or an and-one before the game is in the balance: the crowd likes it, the roof stays on.</summary>
    public static string Cheer(int index, string homeName, bool neutral = false, StudentSection? section = null) =>
        neutral ? PossessionChoreographer.Vary(index, $"A cheer from the {homeName} end", $"The {homeName} fans enjoyed that one", $"The {homeName} end likes what it sees")
        : section != null && index % 3 == 0 ? PossessionChoreographer.Vary(index / 3, $"That one pleased {section.Said}", $"A cheer from {section.Said}")
        : PossessionChoreographer.Vary(index, "The crowd liked that one", $"A big cheer from the {homeName} crowd", "That one gets the fans going", "The home fans enjoyed that", "Plenty of noise for that one");

    /// <summary>The same, as a clause on the play's own line.</summary>
    public static string CheerClause(int index, string homeName, bool neutral = false, StudentSection? section = null) =>
        neutral ? PossessionChoreographer.Vary(index, $"A cheer from the {homeName} end", $"The {homeName} fans liked that")
        : section != null && index % 3 == 0 ? $"A cheer from {section.Said}"
        : PossessionChoreographer.Vary(index, "The crowd likes it", "A cheer from the stands", "The home fans enjoyed that one", "That gets the crowd going");

    /// <summary>The crowd's clause, added to the play's own line when the bar has no room for a line of its own.</summary>
    public static string Clause(CrowdRead read, int index, bool beaten, bool neutral = false, string homeName = "", string awayName = "", StudentSection? section = null) =>
        neutral ? NeutralClause(read, index, homeName, awayName) : Named(read, index, beaten, section) ?? read switch
    {
        CrowdRead.Erupt when beaten => PossessionChoreographer.Vary(index, "A rare cheer from the home crowd", "Something for the home fans"),
        CrowdRead.Erupt => PossessionChoreographer.Vary(index, "The building erupts!", "Listen to this place!", "The crowd is on its feet!"),
        CrowdRead.Boo => PossessionChoreographer.Vary(index, "Boos from the stands", "The crowd doesn't like it"),
        CrowdRead.Oh => PossessionChoreographer.Vary(index, "The crowd groans", "Ohh from the crowd", "A groan around the arena"),   // run 351: a third variant, so a game with many misses repeats it less (Run237: no crowd line more than 3×)
        CrowdRead.Silenced => PossessionChoreographer.Vary(index, "The building goes quiet", "That silences the crowd"),
        _ => "The crowd has gone quiet",
    };

    /// <summary>K61 C (run 440): a neutral floor (an event, March) has no home crowd: each school's end answers its own side.
    /// The same moments as at home, said from the right end (the critic's "That silences the crowd" on every Tech basket in a
    /// Round of 64 game was the "home" crowd that wasn't there).</summary>
    public static string NeutralLine(CrowdRead read, int index, string homeName, string awayName, bool beaten, bool late) => read switch
    {
        CrowdRead.Erupt when beaten => PossessionChoreographer.Vary(index, $"Something for the {homeName} end to cheer, at last", $"A rare cheer from the {homeName} fans"),
        CrowdRead.Erupt => PossessionChoreographer.Vary(index, $"The {homeName} end erupts!", $"Listen to the {homeName} fans!", $"The {homeName} section is on its feet!"),
        CrowdRead.Boo => PossessionChoreographer.Vary(index, $"The {homeName} fans let the officials hear it", "Boos from one end on that call"),
        CrowdRead.Oh => PossessionChoreographer.Vary(index, $"Ohh! The {homeName} end thought that one was down", $"So close: a groan from the {homeName} fans"),
        CrowdRead.Silenced => PossessionChoreographer.Vary(index, $"The {awayName} end comes alive", $"Now it's the {awayName} fans on their feet", $"The {awayName} section roars"),
        _ => late ? PossessionChoreographer.Vary(index, $"Some of the {homeName} fans start heading for the exits", $"The {awayName} end is loving this")
                  : PossessionChoreographer.Vary(index, $"The {homeName} end has gone quiet", $"The {awayName} fans are making all the noise now"),
    };

    /// <summary>K61 C: the neutral floor's clause.</summary>
    public static string NeutralClause(CrowdRead read, int index, string homeName, string awayName) => read switch
    {
        CrowdRead.Erupt => PossessionChoreographer.Vary(index, $"The {homeName} end erupts!", $"The {homeName} fans are on their feet!"),
        CrowdRead.Boo => PossessionChoreographer.Vary(index, "Boos from one end", $"The {homeName} fans don't like it"),
        CrowdRead.Oh => PossessionChoreographer.Vary(index, $"A groan from the {homeName} end", $"Ohh from the {homeName} fans"),
        CrowdRead.Silenced => PossessionChoreographer.Vary(index, $"The {awayName} end comes alive", $"The {awayName} fans roar"),
        _ => $"The {homeName} end has gone quiet",
    };

    /// <summary>Adds the possession's crowd line (if any) to the choreography's commentary. Called by
    /// <see cref="PossessionChoreographer.Build"/> once the moments are placed, before the lines are sorted.</summary>
    public static void AddLines(Choreography c)
    {
        var reads = Reads(c);
        if (reads.Count == 0) return;
        var input = c.Input;
        // Nothing after a period's horn, and no crowd line between the period's last play and the horn.
        double horn = c.Moments.Where(m => m.E.Kind == PlayKind.PeriodEnd).Select(m => m.T).DefaultIfEmpty(double.MaxValue).Min();
        var (t, read) = reads.Where(r => r.T < horn).OrderBy(r => Rank(r.Read)).ThenBy(r => r.T).FirstOrDefault((-1, CrowdRead.Erupt));
        if (t < 0) return;
        // The score before the play, for the blowout rule.
        int home = input.StartHomeScore, away = input.StartAwayScore;
        foreach (var (mt, e) in c.Moments) { if (mt >= t) break; home = e.HomeScore; away = e.AwayScore; }
        bool beaten = away - home >= BlowoutDeficit;
        bool late = c.Moments.FirstOrDefault(m => m.T >= t).E?.Period >= input.Periods;
        double at = t + Delay;
        bool loud = late && Math.Abs(home - away) <= CloseEnough;
        bool room = horn == double.MaxValue && at + 0.5 <= c.Length && !c.Lines.Any(l => l.T > t + 1e-6 && l.T < at + Room);
        if (room)
        {
            c.Lines.Add(new CommentaryLine(at, read == CrowdRead.Erupt && !beaten && !loud ? Cheer(input.Index, input.HomeName, input.Neutral, input.Section)
                : Line(read, input.Index, input.HomeName, beaten, late, input.Neutral, input.AwayName, input.Section), read == CrowdRead.Erupt && !beaten && loud));
            return;
        }
        int k = c.Lines.FindLastIndex(l => Math.Abs(l.T - t) < 1e-6);
        if (k < 0 || c.Lines[k].Text.EndsWith("...")) return;
        var line = c.Lines[k];
        string text = line.Text.TrimEnd();
        string sep = text.EndsWith('!') || text.EndsWith('.') ? " " : ". ";
        c.Lines[k] = line with { Text = text + sep + (read == CrowdRead.Erupt && !beaten && !loud ? CheerClause(input.Index, input.HomeName, input.Neutral, input.Section)
            : Clause(read, input.Index, beaten, input.Neutral, input.HomeName, input.AwayName, input.Section)) };
    }
}
