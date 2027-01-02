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
    /// <summary>Conditioning: lowers injury risk.</summary>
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
        StaffRole.AssistantCoach => new[] { ("Mentor", "Stays late with the kids: +0.3 training quality for players 23 and under, -0.2 for the rest."), ("Film junkie", "Breaks down opponents on film: a habit, with no effect on results (scouting was removed).") },
        StaffRole.DevelopmentCoach => new[] { ("Teacher", "Lives for young players: +1 training quality for players 23 and under, -0.3 for the rest."), ("Craftsman", "Polishes finished players: +0.5 training quality for players 24 and over, -0.3 for the young.") },
        StaffRole.StrengthCoach => new[] { ("Conditioner", "Keeps legs fresh: injury risk ×0.95."), ("Builder", "Builds durable bodies: injury risk ×0.97 and recovery time ×0.97.") },
        StaffRole.Physio => new[] { ("Healer", "Gets players back sooner: recovery time ×0.93."), ("Preventer", "Catches problems early: injury risk ×0.96.") },
        _ => new[] { ("Analyst", "Reads the numbers: a habit, with no effect on results (scouting was removed)."), ("Networker", "Knows every college coach: +2 recruiting points a month.") },
    };

    public bool Is(string style) => Style == style;

    public override string ToString() => $"{Name} ({RoleName(Role)}, {KeyAttribute})";
}

/// <summary>Weekly training setup for a team.</summary>
public sealed class TrainingPlan
{
    /// <summary>0 = light, 100 = brutal. Growth and injuries both scale with it (<see cref="Load"/>).</summary>
    public int Intensity { get; set; } = PracticeLoad.Normal;
    /// <summary>H863 (run 609): the practice done so far this season (null: a club you don't coach, one you joined after its last game, or a save
    /// from before it; all read as a balanced week, whatever <see cref="Intensity"/> a coach left behind).</summary>
    public PracticeLoad? Load { get; set; }
    /// <summary>The load a game's injury risk reads: about the last two weeks'.</summary>
    public double RecentLoad => Load?.Recent ?? PracticeLoad.Normal;
    /// <summary>The load a month's growth reads: the average since growth last landed.</summary>
    public double MonthLoad => Load?.MonthAverage ?? PracticeLoad.Normal;
    /// <summary>Attribute group each player works on; missing = balanced.</summary>
    public Dictionary<int, AttrGroup> Focus { get; set; } = new();

    /// <summary>Run 287 (S2): the weekly practice calendar you set (21 slots, <see cref="PracticeWeek.Encode"/>); null = none
    /// set, and the calendar shows the ready week for <see cref="Intensity"/> (older saves, the ready-made weeks, delegated training).</summary>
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

    /// <summary>Sets the intensity directly (a ready-made week, delegated training): the calendar goes back to the ready week.</summary>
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

    /// <summary>H863 (run 609): how fast players grow at a practice load, against a balanced week (1 at 50): a quarter slower with no practice,
    /// a fifth faster at the hardest. It was ±3%, so the week you planned all season did nothing you could see. Rest costs more than the
    /// last hard sessions bring, and the injuries go the other way.</summary>
    public const double RestGrowth = 0.25, HardGrowth = 0.20, RestRisk = 0.30, HardRisk = 0.50;
    /// <summary>College games hurt far fewer men (two or three a program in a season, a pro club thirty), so the same price takes a bigger share:
    /// at the pros' +50% the hardest week cost about one more injury a season for a fifth more growth, and nobody would ever practise less.</summary>
    public const double CollegeRestRisk = 0.50, CollegeHardRisk = 2.0;
    public static double LoadGrowth(double load) => Bend(load, RestGrowth, HardGrowth);

    /// <summary>H863 (run 609): the injury risk at a practice load, against a balanced week: 30% lower with no practice, half as high again
    /// at the hardest (it was ±15%); in college half as high, and three times as high.</summary>
    public static double LoadRisk(double load, bool college = false) => college ? Bend(load, CollegeRestRisk, CollegeHardRisk) : Bend(load, RestRisk, HardRisk);
    private static double Bend(double load, double rest, double hard)
    {
        double off = (Math.Clamp(load, 0, 100) - PracticeLoad.Normal) / 50.0;   // -1 with no practice, 0 at a balanced week, 1 at the hardest
        return 1 + off * (off < 0 ? rest : hard);
    }

    /// <summary>How fast this club's players grow for the practice they did since growth last landed.</summary>
    public static double PracticeGrowth(Team t) => LoadGrowth(t.Training.MonthLoad);

    /// <summary>The injury risk of a balanced week, which every club you don't coach has.</summary>
    private const double NormalRisk = 0.85 + PracticeLoad.Normal / 330.0;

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
        return q + (t.Coach?.TrainingBonus ?? 0)                // your Development rating (decision #70)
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
    /// <param name="college">A college game, where practice weighs more (<see cref="LoadRisk"/>).</param>
    public static double InjuryRiskFactor(Team t, Staff? without = null, bool college = false)
    {
        var sc = Find(t, StaffRole.StrengthCoach, without);
        return Work(sc?.Fitness ?? Empty(t)) * PracticeRisk(t.Training.RecentLoad, college)   // H358: no strength coach is the worst case (×1.25)
               * StrengthStyle(sc) * PhysioRisk(Find(t, StaffRole.Physio, without)) * MedicalRisk(t);
    }

    /// <summary>Injury duration multiplier.</summary>
    public static double RecoveryFactor(Team t, Staff? without = null)
    {
        var ph = Find(t, StaffRole.Physio, without);
        return Work(ph?.Medical ?? Empty(t)) * PhysioStyle(ph) * StrengthTime(Find(t, StaffRole.StrengthCoach, without)) * MedicalTime(t);   // H358: no physio is the worst case (×1.25)
    }

    // The parts of the two factors above (run 613: the Injury balance draws them one by one).
    private static double Work(double rating) => 1.25 - rating / 20.0 * 0.5;
    private static double PracticeRisk(double load, bool college) => NormalRisk * LoadRisk(load, college);
    private static double StrengthStyle(Staff? sc) => sc?.Is("Conditioner") == true ? 0.95 : sc?.Is("Builder") == true ? 0.97 : 1;
    private static double StrengthTime(Staff? sc) => sc?.Is("Builder") == true ? 0.97 : 1;
    private static double PhysioStyle(Staff? ph) => ph?.Is("Healer") == true ? 0.93 : 1;
    private static double PhysioRisk(Staff? ph) => ph?.Is("Preventer") == true ? 0.96 : 1;
    private static double MedicalRisk(Team t) => Math.Clamp(1 - 0.05 * t.Money.Facilities.Medical.Edge, 0.8, 1.2);    // sports science (item M, #281)
    private static double MedicalTime(Team t) => Math.Clamp(1 - 0.06 * t.Money.Facilities.Medical.Edge, 0.76, 1.24);  // the medical centre (item M, #281)

    /// <summary>Run 367: one strength coach's own part of <see cref="InjuryRiskFactor"/> (his Fitness and style), so the Staff page
    /// can compare men rather than clubs.</summary>
    public static double StrengthShare(Staff s) => Work(s.Fitness) * StrengthStyle(s);

    /// <summary>Run 367: one physio's own part of <see cref="RecoveryFactor"/> (his Medical and style).</summary>
    public static double PhysioShare(Staff s) => Work(s.Medical) * PhysioStyle(s);

    /// <summary>Run 613 (Danny, Jan 2): your practice, staff and medical center part by part, each against normal (1).</summary>
    /// <param name="load">A practice load to preview, as if it had been kept up; null reads the practice really done.</param>
    public static InjuryBalance Balance(Team t, bool college, double? load = null)
    {
        var sc = Find(t, StaffRole.StrengthCoach); var ph = Find(t, StaffRole.Physio);
        return new(new(PracticeRisk(load ?? t.Training.RecentLoad, college), 1, load is { } l ? LoadGrowth(l) : PracticeGrowth(t)),
            new(Work(sc?.Fitness ?? Empty(t)) * StrengthStyle(sc), StrengthTime(sc)),
            new(PhysioRisk(ph), Work(ph?.Medical ?? Empty(t)) * PhysioStyle(ph)),
            new(MedicalRisk(t), MedicalTime(t)));
    }
}

/// <summary>Run 613: what one thing does to injuries, time out and player growth, each against normal (1).</summary>
public sealed record BalancePart(double Injuries, double TimeOut, double Growth = 1);

/// <summary>Run 613: the Injury balance: its four parts, and the three totals (the first two are <see cref="StaffEffects.InjuryRiskFactor"/> and
/// <see cref="StaffEffects.RecoveryFactor"/>).</summary>
public sealed record InjuryBalance(BalancePart Practice, BalancePart Strength, BalancePart Physio, BalancePart Medical)
{
    private IEnumerable<BalancePart> Parts => new[] { Practice, Strength, Physio, Medical };
    public double Injuries => Parts.Aggregate(1.0, (x, p) => x * p.Injuries);
    public double TimeOut => Parts.Aggregate(1.0, (x, p) => x * p.TimeOut);
    public double Growth => Parts.Aggregate(1.0, (x, p) => x * p.Growth);
}
