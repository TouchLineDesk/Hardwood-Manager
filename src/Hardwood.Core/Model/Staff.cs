namespace Hardwood.Core.Model;

public enum StaffRole { AssistantCoach, DevelopmentCoach, StrengthCoach, Physio, Scout }

/// <summary>A member of the coaching, medical or scouting staff. Attributes 1–20; only the ones for the role matter much.</summary>
public sealed class Staff
{
    public int Id { get; init; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string Name => $"{FirstName} {LastName}";
    public DateOnly BirthDate { get; init; }
    public StaffRole Role { get; set; }

    /// <summary>Tactical and in-game coaching; also feeds development.</summary>
    public int Coaching { get; set; } = 10;
    /// <summary>Teaching young players: the main driver of growth.</summary>
    public int Development { get; set; } = 10;
    /// <summary>Conditioning: lowers injury risk, slows physical decline.</summary>
    public int Fitness { get; set; } = 10;
    /// <summary>Medical: shortens injuries.</summary>
    public int Medical { get; set; } = 10;
    /// <summary>Judging players: narrows the fog on other teams' players and prospects.</summary>
    public int Scouting { get; set; } = 10;
    public int Reputation { get; set; } = 10;

    public int? TeamId { get; set; }
    public long Salary { get; set; }
    public int ContractYears { get; set; }

    public int Age(DateOnly on)
    {
        var age = on.Year - BirthDate.Year;
        if (on < BirthDate.AddYears(age)) age--;
        return age;
    }

    /// <summary>The attribute that defines the role.</summary>
    public int KeyAttribute => Role switch
    {
        StaffRole.AssistantCoach => Coaching,
        StaffRole.DevelopmentCoach => Development,
        StaffRole.StrengthCoach => Fitness,
        StaffRole.Physio => Medical,
        _ => Scouting,
    };

    public static string RoleName(StaffRole r, bool college = false) => r switch
    {
        StaffRole.AssistantCoach => "Assistant coach",
        StaffRole.DevelopmentCoach => "Development coach",
        StaffRole.StrengthCoach => "Strength & conditioning",
        StaffRole.Physio => college ? "Athletic trainer" : "Physio",
        _ => college ? "Recruiting coordinator" : "Head scout",
    };

    /// <summary>The role inside a sentence, lower case and in full: "joins as a strength & conditioning coach" (H251, run 248:
    /// "joins the Cleveland Cavaliers as a strength & conditioning" read clipped).</summary>
    public static string RoleWords(StaffRole r, bool college = false) =>
        r == StaffRole.StrengthCoach ? "strength & conditioning coach" : RoleName(r, college).ToLowerInvariant();

    // K14 (run 133, critic review #18): with college = true a college coach's staff goes by college titles (the athletic
    // trainer, the recruiting coordinator). The caller passes it (GameSession.CollegeWords); no global state, so careers and
    // parallel tests can't see each other's words.

    /// <summary>
    /// His way of working (staff depth, roadmap 12): one of two styles per role, fixed for a person. Derived from his id so
    /// every career and older save has it without a save change.
    /// </summary>
    public string Style => Styles(Role)[(int)((uint)Id * 2654435761u >> 16) % 2].Name;
    public string StyleText => Styles(Role).First(x => x.Name == Style).Text;

    public static (string Name, string Text)[] Styles(StaffRole r) => r switch
    {
        StaffRole.AssistantCoach => new[] { ("Mentor", "Stays late with the kids: +0.3 training quality for players 23 and under, -0.2 for the rest."), ("Film junkie", "Breaks down opponents: +3% scouting knowledge.") },
        StaffRole.DevelopmentCoach => new[] { ("Teacher", "Lives for young players: +1 training quality for players 23 and under, -0.3 for the rest."), ("Craftsman", "Polishes finished players: +0.5 training quality for players 24 and over, -0.3 for the young.") },
        StaffRole.StrengthCoach => new[] { ("Conditioner", "Keeps legs fresh: injury risk ×0.95."), ("Builder", "Builds durable bodies: injury risk ×0.97 and recovery time ×0.97.") },
        StaffRole.Physio => new[] { ("Healer", "Gets players back sooner: recovery time ×0.93."), ("Preventer", "Catches problems early: injury risk ×0.96.") },
        _ => new[] { ("Analyst", "Reads the numbers: +5% scouting knowledge."), ("Networker", "Knows every college coach: +2 recruiting points a month.") },
    };

    public bool Is(string style) => Style == style;

    public override string ToString() => $"{Name} ({RoleName(Role)}, {KeyAttribute})";
}

/// <summary>Weekly training setup for a team.</summary>
public sealed class TrainingPlan
{
    /// <summary>0 = light, 100 = brutal. Growth and injuries both scale with it.</summary>
    public int Intensity { get; set; } = 50;
    /// <summary>Attribute group each player works on; missing = balanced.</summary>
    public Dictionary<int, AttrGroup> Focus { get; set; } = new();

    /// <summary>Run 287 (S2): the weekly practice calendar you set (21 slots, <see cref="PracticeWeek.Encode"/>); null = none
    /// set, and the calendar shows the ready week for <see cref="Intensity"/> (older saves, the slider, delegated training).</summary>
    public string? Week { get; set; }

    /// <summary>The week the calendar shows: yours if you set one, else the intensity's ready week.</summary>
    public PracticeSession[] Sessions() => PracticeWeek.Decode(Week) ?? PracticeWeek.Template(Intensity);

    /// <summary>Puts one session in one slot: the week becomes yours and its load becomes the intensity the game reads.</summary>
    public void Set(int slot, PracticeSession s)
    {
        var week = Sessions();
        week[slot] = s;
        Week = PracticeWeek.Encode(week);
        Intensity = PracticeWeek.IntensityOf(week);
    }

    /// <summary>Run 368: puts a whole week in place (a ready-made one with a lean); its load becomes the intensity.</summary>
    public void SetWeek(string code)
    {
        if (PracticeWeek.Decode(code) is not { } week) return;
        Week = code;
        Intensity = PracticeWeek.IntensityOf(week);
    }

    /// <summary>Sets the intensity directly (the slider, delegated training): the calendar goes back to the ready week.</summary>
    public void SetIntensity(int intensity)
    {
        Intensity = Math.Clamp(intensity, 0, 100);
        Week = null;
    }

    /// <summary>The area a player works on: his own focus if set, else the area your week leans toward (only a week you set
    /// tilts; the ready weeks are balanced), else null (Balanced).</summary>
    public AttrGroup? FocusFor(int playerId) =>
        Focus.TryGetValue(playerId, out var f) ? f : PracticeWeek.Decode(Week) is { } w ? PracticeWeek.Tilt(w) : null;
}

/// <summary>Convenience views over a team's staff, with sensible defaults when a role is empty.</summary>
public static class StaffEffects
{
    private static Staff? Find(Team t, StaffRole role, Staff? without = null) => t.Staff.FirstOrDefault(s => s.Role == role && s != without);

    /// <summary>Run 288 (S3): what the intensity adds to training quality (±2 at 0 and 100), read by <see cref="TrainingQuality"/>
    /// and by the session card, so the card's numbers are the game's.</summary>
    public static double IntensityQuality(int intensity) => (intensity - 50) / 50.0 * 2.0;

    /// <summary>Run 288 (S3): the intensity's share of the injury risk (<see cref="InjuryRiskFactor"/>).</summary>
    public static double IntensityRisk(int intensity) => 0.85 + intensity / 330.0;

    /// <summary>H358 (run 314): the rating an empty post works at: 0, below the worst coach (ratings run 1-20), so a weak coach
    /// is never worse than nobody and firing him never improves the staff's work. It was 7, so any coach under 7 made his post
    /// worse than leaving it empty (Appalachian State: training 4.3 with a Dev 3 coach, 7.1 without him). The Staff page's
    /// stars and bars already count an empty post as 0 (runs 286 and 312).</summary>
    public const int EmptyPost = 0;

    /// <summary>H358: a club you don't coach works at the old standard for an empty post: 7 for coaching, development, fitness
    /// and medical, 4 for scouting (clubs abroad and computer-run college programs have no staff at all, and a computer-run
    /// club's vacancy is the market's, not a choice). Only the club you coach (the one whose posts you fill or empty) works an
    /// empty post at <see cref="EmptyPost"/>, so the world plays exactly as before. Review (run 314): keyed on "staff of its
    /// own" instead, a club abroad or a program you had left would have kept your vacancy at 0 for good.</summary>
    public const int Unstaffed = 7, UnstaffedScouting = 4;

    /// <summary>H358: the club you coach (its <see cref="Team.Coach"/> is you).</summary>
    private static bool Staffed(Team t) => t.Coach != null;

    /// <summary>H358: what an empty post works at for this club.</summary>
    private static int Empty(Team t, int unstaffed = Unstaffed) => Staffed(t) ? EmptyPost : unstaffed;

    /// <summary>Training quality fed into development (about 1-20; an empty post works at <see cref="EmptyPost"/>).</summary>
    /// <param name="without">Run 286 (Danny's `-staff-training` note): read the team as if this man's post were empty, so the
    /// Staff page can say what he changes from the same formula the game plays with.</param>
    public static double TrainingQuality(Team t, Staff? without = null)
    {
        var dev = Find(t, StaffRole.DevelopmentCoach, without);
        var asst = Find(t, StaffRole.AssistantCoach, without);
        double q = ((dev?.Development ?? Empty(t)) * 0.7 + (asst?.Coaching ?? Empty(t)) * 0.3);
        return q + IntensityQuality(t.Training.Intensity)  // intensity shifts it ±2
               + (t.Coach?.TrainingBonus ?? 0)                  // your Development rating (decision #70)
               + 0.4 * t.Money.Facilities.Practice.Edge;        // the practice facility against the league's (item M, #281)
    }

    /// <summary>
    /// Training quality for one player: the team's, plus the coaching styles' tilt. Each style trades young players against
    /// established ones (Teacher and Mentor toward the young, Craftsman toward the rest), so styles shape a squad without
    /// inflating the league's talent.
    /// </summary>
    public static double TrainingQualityFor(Team t, Player p, DateOnly on)
    {
        bool young = p.Age(on) <= 23;
        double tilt = 0;
        var dev = Find(t, StaffRole.DevelopmentCoach);
        if (dev?.Is("Teacher") == true) tilt += young ? 1.0 : -0.3;
        if (dev?.Is("Craftsman") == true) tilt += young ? -0.3 : 0.5;
        if (Find(t, StaffRole.AssistantCoach)?.Is("Mentor") == true) tilt += young ? 0.3 : -0.2;
        tilt += People.Personalities.MentorTilt(t, p, on); // W7b (run 253): a veteran mentor on the roster
        return TrainingQuality(t) + tilt;
    }

    /// <summary>Facilities' training edge alone (clubs abroad have no staff model: they train at 10 plus this).</summary>
    public static double FacilityTraining(Team t, Player p, DateOnly on) => 0.4 * t.Money.Facilities.Practice.Edge;

    /// <summary>Injury probability multiplier.</summary>
    public static double InjuryRiskFactor(Team t, Staff? without = null)
    {
        var sc = Find(t, StaffRole.StrengthCoach, without);
        double fit = sc?.Fitness ?? Empty(t); // H358: no strength coach is the worst case (×1.25)
        return (1.25 - fit / 20.0 * 0.5) * IntensityRisk(t.Training.Intensity)
               * (sc?.Is("Conditioner") == true ? 0.95 : sc?.Is("Builder") == true ? 0.97 : 1) * (Find(t, StaffRole.Physio, without)?.Is("Preventer") == true ? 0.96 : 1)
               * Math.Clamp(1 - 0.05 * t.Money.Facilities.Medical.Edge, 0.8, 1.2); // sports science (item M, #281)
    }

    /// <summary>Injury duration multiplier.</summary>
    public static double RecoveryFactor(Team t, Staff? without = null)
    {
        var ph = Find(t, StaffRole.Physio, without);
        double med = ph?.Medical ?? Empty(t); // H358: no physio is the worst case (×1.25)
        return (1.25 - med / 20.0 * 0.5) * (ph?.Is("Healer") == true ? 0.93 : 1) * (Find(t, StaffRole.StrengthCoach, without)?.Is("Builder") == true ? 0.97 : 1)
               * Math.Clamp(1 - 0.06 * t.Money.Facilities.Medical.Edge, 0.76, 1.24); // the medical centre (item M, #281)
    }

    /// <summary>Run 367: one strength coach's own part of <see cref="InjuryRiskFactor"/> (his Fitness and style), so the Staff page
    /// can compare men rather than clubs.</summary>
    public static double StrengthShare(Staff s) => (1.25 - s.Fitness / 20.0 * 0.5) * (s.Is("Conditioner") ? 0.95 : s.Is("Builder") ? 0.97 : 1);

    /// <summary>Run 367: one physio's own part of <see cref="RecoveryFactor"/> (his Medical and style).</summary>
    public static double PhysioShare(Staff s) => (1.25 - s.Medical / 20.0 * 0.5) * (s.Is("Healer") ? 0.93 : 1);

    /// <summary>How much of the truth the team sees about outsiders: 0.3 (no scout) to 0.95.</summary>
    public static double ScoutingKnowledge(Team t, Staff? without = null)
    {
        var sc = Find(t, StaffRole.Scout, without);
        double judge = sc?.Scouting ?? Empty(t, UnstaffedScouting); // H358: no scout sees 30%, below the worst scout
        double style = (sc?.Is("Analyst") == true ? 0.05 : 0) + (Find(t, StaffRole.AssistantCoach, without)?.Is("Film junkie") == true ? 0.03 : 0);
        return Math.Clamp(0.3 + judge / 20.0 * 0.65 + style + 0.03 * t.Money.Facilities.Analytics.Edge, 0.3, 0.97); // analytics (item M, #281)
    }
}
