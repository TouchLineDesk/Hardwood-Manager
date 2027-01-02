namespace Hardwood.Core.Model;

/// <summary>Run 287 (Danny's Dec 1 note `-staff-training`, slice S2): a practice session in the weekly calendar.</summary>
public enum PracticeSession { Off, Recovery, Walkthrough, Film, Shooting, Skills, Defence, TeamOffence, Scrimmage, Conditioning, Weights }

/// <summary>
/// Run 287 (S2): the weekly practice calendar, FM21's Training Calendar in basketball words. A week is 21 slots (Monday to
/// Sunday, morning / afternoon / evening) and repeats every week; games, travel and recovery are drawn over it on the page.
/// <para>The week's load <b>is</b> the training intensity; what the season's weeks add up to drives growth and injuries
/// (<see cref="PracticeLoad"/>, run 609), and a week weighted toward one area tilts the focus of players left on Balanced, the same focus the
/// Training tab's table sets by hand.</para>
/// </summary>
public static class PracticeWeek
{
    public const int Days = 7, Parts = 3, Slots = Days * Parts;
    public static readonly string[] DayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    public static readonly string[] PartNames = { "Morning", "Afternoon", "Evening" };

    /// <summary>Load at which the week reads 100 intensity (one load point = 2.5 intensity).</summary>
    public const double FullLoad = 40;

    public sealed record Info(PracticeSession Session, char Code, string Name, string Kind, double Load, AttrGroup? Trains, string Colour, string Text)
    {
        /// <summary>The calendar slot's label (the grid's cells are narrow at 1280 and 130%).</summary>
        public string Short => Session switch
        {
            PracticeSession.Walkthrough => "Walk-thru", PracticeSession.TeamOffence => "Offence", PracticeSession.Conditioning => "Fitness",
            PracticeSession.Scrimmage => "Scrim", _ => Name,
        };
    }

    public static readonly Info[] All =
    {
        new(PracticeSession.Off, 'O', "Off", "Rest", 0, null, "#5B6470", "No practice. Legs and minds rest."),
        new(PracticeSession.Recovery, 'R', "Recovery", "Rest", 0, null, "#2E9C8F", "Stretching, the pool and treatment. No load."),
        new(PracticeSession.Walkthrough, 'W', "Walkthrough", "Game prep", 1, AttrGroup.Mental, "#8E6BC9", "Shootaround and the opponent's sets at walking pace. Light."),
        new(PracticeSession.Film, 'F', "Film", "Tactical", 0.5, AttrGroup.Mental, "#6F7FD6", "Film session: reads, rotations and the game plan. Very light."),
        new(PracticeSession.Shooting, 'S', "Shooting", "Technical", 2, AttrGroup.Shooting, "#E0A030", "Form shooting, spot-ups and free throws."),
        new(PracticeSession.Skills, 'K', "Skills", "Technical", 2, AttrGroup.Playmaking, "#D9772E", "Ball-handling and passing drills."),
        new(PracticeSession.Defence, 'D', "Defence", "Defensive", 2.5, AttrGroup.Defense, "#3F8FD9", "Shell drill, closeouts, help and rotations."),
        new(PracticeSession.TeamOffence, 'T', "Team offence", "Tactical", 2, AttrGroup.Mental, "#5868C4", "Your sets and spacing, five on none."),
        new(PracticeSession.Scrimmage, 'M', "Scrimmage", "Mixed", 3, null, "#C44E5E", "Five on five, game speed. Works everything; the heaviest court session."),
        new(PracticeSession.Conditioning, 'C', "Conditioning", "Physical", 3, AttrGroup.Physical, "#4FA650", "Sprints and court work. Heavy."),
        new(PracticeSession.Weights, 'G', "Weights", "Physical", 2.5, AttrGroup.Physical, "#3B8A45", "Strength room."),
    };

    public static Info Of(PracticeSession s) => All[(int)s];

    /// <summary>The ready week the calendar shows for an intensity (and what an older save, or the slider, gets): sessions
    /// added in a balanced order until the week's load reaches the intensity, Sunday last.</summary>
    public static PracticeSession[] Template(int intensity)
    {
        var week = new PracticeSession[Slots];
        double target = Math.Clamp(intensity, 0, 100) / 100.0 * FullLoad, load = 0;
        var skipped = new List<int>();
        foreach (var (slot, s) in FillOrder)
        {
            double l = Of(s).Load;
            if (load + l > target + 0.25) { skipped.Add(slot); continue; }
            week[slot] = s;
            load += l;
        }
        // Close the last gap with light sessions in the slots left open, so the week's load reads the intensity (within 1).
        foreach (int slot in skipped)
            foreach (var light in new[] { PracticeSession.Walkthrough, PracticeSession.Film })
                if (load + Of(light).Load <= target + 0.25) { week[slot] = light; load += Of(light).Load; break; }
        return week;
    }

    /// <summary>Run 368: the ready-made "Defence focus" week: the Balanced week's load (20, intensity 50), five of its sessions defence, no
    /// day of three loaded sessions.</summary>
    public const string DefenceWeek = "DGF" + "ROO" + "DDO" + "WOO" + "DCO" + "DOO" + "FOO";

    private static int Slot(int day, int part) => day * Parts + part;

    // Mornings first (one court session a day, Saturday a walkthrough), then afternoons (strength and court), then evenings and Sunday.
    private static readonly (int Slot, PracticeSession S)[] FillOrder =
    {
        (Slot(0, 0), PracticeSession.Shooting), (Slot(1, 0), PracticeSession.Defence), (Slot(2, 0), PracticeSession.Skills),
        (Slot(3, 0), PracticeSession.TeamOffence), (Slot(4, 0), PracticeSession.Shooting), (Slot(5, 0), PracticeSession.Walkthrough),
        (Slot(0, 1), PracticeSession.Weights), (Slot(2, 1), PracticeSession.Conditioning), (Slot(1, 1), PracticeSession.Skills),
        (Slot(3, 1), PracticeSession.Defence), (Slot(4, 1), PracticeSession.Scrimmage), (Slot(0, 2), PracticeSession.Film),
        (Slot(5, 1), PracticeSession.Conditioning), (Slot(1, 2), PracticeSession.Shooting), (Slot(2, 2), PracticeSession.Weights),
        (Slot(3, 2), PracticeSession.Scrimmage), (Slot(6, 0), PracticeSession.Skills), (Slot(4, 2), PracticeSession.Defence),
        (Slot(6, 1), PracticeSession.Shooting), (Slot(5, 2), PracticeSession.Conditioning), (Slot(6, 2), PracticeSession.Scrimmage),
    };

    public static double Load(IReadOnlyList<PracticeSession> week) => week.Sum(s => Of(s).Load);
    public static double DayLoad(IReadOnlyList<PracticeSession> week, int day) => Enumerable.Range(0, Parts).Sum(p => Of(week[Slot(day, p)]).Load);

    /// <summary>The intensity (0–100) a week sets: its load against <see cref="FullLoad"/>.</summary>
    public static int IntensityOf(IReadOnlyList<PracticeSession> week) => (int)Math.Clamp(Math.Round(Load(week) / FullLoad * 100), 0, 100);

    /// <summary>Share of a week's area work above which it tilts Balanced players toward that area.</summary>
    public const double TiltShare = 0.4;

    /// <summary>Load on one area a lean needs at the least (three court sessions), so a near-empty week doesn't lean.</summary>
    public const double TiltMinLoad = 6;

    /// <summary>The area a week leans toward (at least <see cref="TiltShare"/> of the area work and <see cref="TiltMinLoad"/>
    /// spent on one area), else null.</summary>
    public static AttrGroup? Tilt(IReadOnlyList<PracticeSession> week)
    {
        var byArea = week.Select(Of).Where(i => i.Trains != null && i.Load > 0).GroupBy(i => i.Trains!.Value).Select(g => (Area: g.Key, Load: g.Sum(i => i.Load))).ToList();
        double total = byArea.Sum(x => x.Load);
        if (total <= 0) return null;
        var top = byArea.OrderByDescending(x => x.Load).First();
        return top.Load / total >= TiltShare && top.Load >= TiltMinLoad ? top.Area : null;
    }

    // --- Run 288 (S3, #1371): the one new effect. A day of three loaded sessions costs a little happiness; a full day off wins
    // some of it back (never more than the hard days took). Read only for a week you set (a ready week costs nothing, so nothing
    // changes for anyone who never touches the calendar), and only for your club.

    /// <summary>A session at this load or more is "loaded" (court or strength work: Shooting, Skills and up).</summary>
    public const double LoadedSession = 2;
    /// <summary>What one hard day (three loaded sessions) takes off each player's morale target.</summary>
    public const double HardDayCost = 1.5;
    /// <summary>What one full day off (no load at all) wins back.</summary>
    public const double DayOffBack = 1;
    /// <summary>The most a week can take off a morale target.</summary>
    public const double MaxWeekCost = 6;

    /// <summary>Days with three loaded sessions.</summary>
    public static int HardDays(IReadOnlyList<PracticeSession> week) =>
        Enumerable.Range(0, Days).Count(d => Enumerable.Range(0, Parts).All(p => Of(week[Slot(d, p)]).Load >= LoadedSession));

    /// <summary>Days with no load at all (off, recovery).</summary>
    public static int DaysOff(IReadOnlyList<PracticeSession> week) => Enumerable.Range(0, Days).Count(d => DayLoad(week, d) <= 0);

    public static bool IsHardDay(IReadOnlyList<PracticeSession> week, int day) => Enumerable.Range(0, Parts).All(p => Of(week[Slot(day, p)]).Load >= LoadedSession);

    /// <summary>The week's effect on each player's morale target: 0 or less (days off only win back what hard days took).</summary>
    public static double MoraleEffect(IReadOnlyList<PracticeSession> week)
    {
        int hard = HardDays(week);
        if (hard == 0) return 0;
        return -Math.Min(MaxWeekCost, Math.Max(0, hard * HardDayCost - DaysOff(week) * DayOffBack));
    }

    /// <summary>The morale line a week you set adds for your club's players (null when it costs nothing).</summary>
    public static (string Reason, double Effect)? MoraleFactor(TrainingPlan plan)
    {
        if (Decode(plan.Week) is not { } week) return null;
        double e = MoraleEffect(week);
        if (e > -0.5) return null;
        int hard = HardDays(week);
        return ($"A hard practice week ({hard} day{(hard == 1 ? "" : "s")} of three loaded sessions)", e);
    }

    public static string Encode(IReadOnlyList<PracticeSession> week) => new(week.Select(s => Of(s).Code).ToArray());

    /// <summary>Reads a saved week; anything malformed reads as no week (the calendar then shows the intensity's template).</summary>
    public static PracticeSession[]? Decode(string? text)
    {
        if (text is not { Length: Slots }) return null;
        var week = new PracticeSession[Slots];
        for (int i = 0; i < Slots; i++)
        {
            var info = All.FirstOrDefault(x => x.Code == text[i]);
            if (info == null) return null;
            week[i] = info.Session;
        }
        return week;
    }
}
