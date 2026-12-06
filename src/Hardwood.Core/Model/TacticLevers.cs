using Hardwood.Core.Engine;

namespace Hardwood.Core.Model;

/// <summary>
/// TX1 (run 329, Danny's Dec 4 tactics redo, `claude/team-overview-tactics-design.md`): the five steps every new lever
/// takes. Normal (0) is today's engine exactly (#TX-a); the cuts and boosts become real multipliers slice by slice
/// (location TX2, possession and pick &amp; roll TX3).
/// </summary>
public static class LeverSteps
{
    public const int Min = -2, Max = 2;
    public static int Clamp(int step) => Math.Clamp(step, Min, Max);

    /// <summary>The step as a word: Heavy cut, Slight cut, Normal, Increased, Strong.</summary>
    public static string Word(int step) => Clamp(step) switch { -2 => "Heavy cut", -1 => "Slight cut", 1 => "Increased", 2 => "Strong", _ => "Normal" };

    /// <summary>The step as arrows (H344: shape as well as colour): ↓↓, ↓, –, ↑, ↑↑.</summary>
    public static string Arrow(int step) => Clamp(step) switch { -2 => "↓↓", -1 => "↓", 1 => "↑", 2 => "↑↑", _ => "–" };

    /// <summary>TX2 (run 330): a step's weight multiplier: ×0.6, ×0.8, ×1, ×1.2, ×1.4. Normal is exactly 1.</summary>
    public static double Multiplier(int step) => Clamp(step) switch { -2 => 0.6, -1 => 0.8, 1 => 1.2, 2 => 1.4, _ => 1.0 };
}

/// <summary>TX1: the four shot locations the Location influence dials weigh.</summary>
public enum LocationLever { Post, Midrange, Corner3, AboveBreak3 }

/// <summary>TX1: the six play types the Possession influence rows weigh.</summary>
public enum PossessionLever { CatchAndShoot, PullUp, PostUp, DriveAndPass, DriveAndShoot, BallMovement }

/// <summary>TX1 (TX4 plays it): what a defender is told to do. <see cref="HeadCoach"/> = not set, the head coach decides.</summary>
public enum DefAssignment { HeadCoach, PostPlayer, PerimeterPlayer, BallHandler, Shooter, FreeSafety }

/// <summary>
/// TX1: the tactics redo's new offensive levers, saved on <see cref="Tactic.Levers"/> (null = every lever Normal, so an
/// untouched team's saved tactic is byte-for-byte what it was). Each value is a step from −2 to +2.
/// </summary>
public sealed class TacticLevers
{
    /// <summary>Run 347: a copy (the head coach's own set-up is kept apart from the live one).</summary>
    public TacticLevers Clone() => (TacticLevers)MemberwiseClone();

    public int Post { get; set; }
    public int Midrange { get; set; }
    public int Corner3 { get; set; }
    public int AboveBreak3 { get; set; }
    public int CatchAndShoot { get; set; }
    public int PullUp { get; set; }
    public int PostUp { get; set; }
    public int DriveAndPass { get; set; }
    public int DriveAndShoot { get; set; }
    public int BallMovement { get; set; }
    public int PickAndRoll { get; set; }

    public int Get(LocationLever l) => l switch
    {
        LocationLever.Post => Post, LocationLever.Midrange => Midrange, LocationLever.Corner3 => Corner3, _ => AboveBreak3,
    };

    public void Set(LocationLever l, int step)
    {
        step = LeverSteps.Clamp(step);
        switch (l)
        {
            case LocationLever.Post: Post = step; break;
            case LocationLever.Midrange: Midrange = step; break;
            case LocationLever.Corner3: Corner3 = step; break;
            default: AboveBreak3 = step; break;
        }
    }

    public int Get(PossessionLever p) => p switch
    {
        PossessionLever.CatchAndShoot => CatchAndShoot, PossessionLever.PullUp => PullUp, PossessionLever.PostUp => PostUp,
        PossessionLever.DriveAndPass => DriveAndPass, PossessionLever.DriveAndShoot => DriveAndShoot, _ => BallMovement,
    };

    public void Set(PossessionLever p, int step)
    {
        step = LeverSteps.Clamp(step);
        switch (p)
        {
            case PossessionLever.CatchAndShoot: CatchAndShoot = step; break;
            case PossessionLever.PullUp: PullUp = step; break;
            case PossessionLever.PostUp: PostUp = step; break;
            case PossessionLever.DriveAndPass: DriveAndPass = step; break;
            case PossessionLever.DriveAndShoot: DriveAndShoot = step; break;
            default: BallMovement = step; break;
        }
    }

    /// <summary>Every lever at Normal: the tactic stores null instead.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNormal => Post == 0 && Midrange == 0 && Corner3 == 0 && AboveBreak3 == 0 && CatchAndShoot == 0 && PullUp == 0
                            && PostUp == 0 && DriveAndPass == 0 && DriveAndShoot == 0 && BallMovement == 0 && PickAndRoll == 0;

    public TacticLevers Copy() => (TacticLevers)MemberwiseClone();

    /// <summary>TX2 (run 330): which shot zones each Location dial weighs. Post = shots at the rim; Midrange = both two-point
    /// jumper zones; the corner and above-the-break threes are their own zones.</summary>
    public static LocationLever LocationOf(ShotZone z) => z switch
    {
        ShotZone.Rim => LocationLever.Post, ShotZone.ShortMid or ShotZone.LongMid => LocationLever.Midrange,
        ShotZone.CornerThree => LocationLever.Corner3, _ => LocationLever.AboveBreak3,
    };

    /// <summary>
    /// TX2 (run 330): weigh a shooter's five zone weights by the four Location dials, then rescale so the total weight is
    /// unchanged (the dials move shots between zones, not the number of shots). With every dial at Normal (or no levers)
    /// the weights aren't touched at all, so the engine draws exactly what it drew before (#TX-a).
    /// </summary>
    public static void ApplyLocation(TacticLevers? levers, double[] w)
    {
        if (levers == null || (levers.Post == 0 && levers.Midrange == 0 && levers.Corner3 == 0 && levers.AboveBreak3 == 0)) return;
        double before = 0, after = 0;
        for (int i = 0; i < w.Length; i++) before += w[i];
        for (int i = 0; i < w.Length; i++) { w[i] *= LeverSteps.Multiplier(levers.Get(LocationOf((ShotZone)i))); after += w[i]; }
        if (after <= 0) return;
        for (int i = 0; i < w.Length; i++) w[i] *= before / after;
    }

    /// <summary>TX3 (run 331): the six Possession rows and the Pick &amp; roll card are all at Normal.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PossessionNormal => CatchAndShoot == 0 && PullUp == 0 && PostUp == 0 && DriveAndPass == 0 && DriveAndShoot == 0
                                    && BallMovement == 0 && PickAndRoll == 0;

    private static bool Off(TacticLevers? l) => l == null || l.PossessionNormal;

    /// <summary>TX3: a step as a tilt exponent, 2 × (multiplier − 1): −0.8, −0.4, 0, +0.4, +0.8. A player (or zone) whose
    /// fit for the play type is f gets f^k, so the step leans toward the players who suit the play, within their ratings.</summary>
    public static double Tilt(int step) => 2 * (LeverSteps.Multiplier(step) - 1);

    private static double Pow(double f, int step) => step == 0 ? 1.0 : Math.Pow(Math.Max(0.05, f), Tilt(step));

    /// <summary>
    /// TX3 (run 331): who takes the shots. Each Possession row and the Pick &amp; roll card lean the shot share toward the
    /// players who suit that play: catch-and-shoot shooters, shot creators for pull-ups, post scorers, drivers, and the
    /// ball-screen handler and rolling big (the engine's own pick-and-roll usage). Returns exactly 1 at Normal.
    /// </summary>
    public static double Usage(TacticLevers? l, Player p)
    {
        if (Off(l)) return 1.0;
        var a = p.Attributes;
        double u = 1.0;
        u *= Pow(0.8 + a[Attr.CatchAndShoot] / 50.0, l!.CatchAndShoot);
        u *= Pow(0.8 + a[Attr.ShotCreation] / 50.0, l.PullUp);
        u *= Pow(0.8 + a[Attr.PostMoves] / 40.0, l.PostUp);
        u *= Pow(0.5 + p.Tendencies.DriveRate / 60.0, l.DriveAndShoot);
        u *= Pow(Tactics.SystemUsage(OffensiveSystem.PickAndRoll, p), l.PickAndRoll);
        return u;
    }

    /// <summary>TX3: Ball movement spreads the shots (extra passes find whoever is open): the shot weights are raised to
    /// 1/multiplier, so Strong flattens the share and Heavy cut sharpens it toward the go-to man. Normal touches nothing.</summary>
    public static void SpreadShots(TacticLevers? l, double[] weights)
    {
        if (l == null || l.BallMovement == 0) return;
        double e = 1 / LeverSteps.Multiplier(l.BallMovement), max = weights.Max();
        if (max <= 0) return;
        for (int i = 0; i < weights.Length; i++) weights[i] = max * Math.Pow(weights[i] / max, e);
    }

    // The engine's pick-and-roll and balanced zone mixes: the P&R card leans the shot mix by their ratio.
    private static readonly double[] PnrLean = Enumerable.Range(0, 5)
        .Select(i => Tactics.SystemZoneMix(OffensiveSystem.PickAndRoll)[i] / Tactics.SystemZoneMix(OffensiveSystem.Balanced)[i]).ToArray();

    /// <summary>
    /// TX3 (run 331): where the shots come from, by play type, rescaled to the same total like the Location dials.
    /// Catch &amp; shoot: threes (and long twos a little); pull-ups: two-point jumpers (and above-the-break threes a little);
    /// post-ups: the rim and low block (and short twos a little); drive &amp; shoot: the rim; drive &amp; pass: kick-outs to the corners (and
    /// above the break a little); ball movement: threes a little; pick &amp; roll: the engine's pick-and-roll lean (rolls to the
    /// rim, fewer long twos). Full steps move the named zone by the multiplier, "a little" by its square root.
    /// </summary>
    public static void ApplyPossession(TacticLevers? l, double[] w)
    {
        if (Off(l)) return;
        double M(int step) => LeverSteps.Multiplier(step);
        double H(int step) => Math.Sqrt(LeverSteps.Multiplier(step));
        double before = w.Sum();
        int rim = (int)ShotZone.Rim, sm = (int)ShotZone.ShortMid, lm = (int)ShotZone.LongMid, c3 = (int)ShotZone.CornerThree, ab = (int)ShotZone.AboveBreakThree;
        w[c3] *= M(l!.CatchAndShoot); w[ab] *= M(l.CatchAndShoot); w[lm] *= H(l.CatchAndShoot);
        w[sm] *= M(l.PullUp); w[lm] *= M(l.PullUp); w[ab] *= H(l.PullUp);
        w[rim] *= M(l.PostUp); w[sm] *= H(l.PostUp);   // review: the low block is the Rim zone (as the Post dial and PostUpRate read it)
        w[rim] *= M(l.DriveAndShoot);
        w[c3] *= M(l.DriveAndPass); w[ab] *= H(l.DriveAndPass);
        w[c3] *= H(l.BallMovement); w[ab] *= H(l.BallMovement);
        if (l.PickAndRoll != 0) for (int i = 0; i < 5; i++) w[i] *= Math.Pow(PnrLean[i], Tilt(l.PickAndRoll));
        double after = w.Sum();
        if (after <= 0) return;
        for (int i = 0; i < w.Length; i++) w[i] *= before / after;
    }

    /// <summary>
    /// TX3: how often a make is assisted. Catch &amp; shoot raises it on jumpers, drive &amp; pass on threes, ball movement
    /// everywhere (each by the square root of its multiplier); pull-ups lower it on jumpers and drive &amp; shoot at the rim. Exactly 1 at Normal.
    /// </summary>
    public static double AssistShare(TacticLevers? l, ShotZone z)
    {
        if (Off(l)) return 1.0;
        double f = Math.Sqrt(LeverSteps.Multiplier(l!.BallMovement));   // A/B (run 331): the full step took Strong to 90% assisted
        if (z != ShotZone.Rim) f *= Math.Sqrt(LeverSteps.Multiplier(l.CatchAndShoot)) / Math.Sqrt(LeverSteps.Multiplier(l.PullUp));
        if (z.IsThree()) f *= Math.Sqrt(LeverSteps.Multiplier(l.DriveAndPass));
        if (z == ShotZone.Rim) f /= Math.Sqrt(LeverSteps.Multiplier(l.DriveAndShoot));
        return f;
    }

    public static string Name(LocationLever l) => l switch
    {
        LocationLever.Post => "Post", LocationLever.Midrange => "Midrange", LocationLever.Corner3 => "Corner 3", _ => "Above-the-break 3",
    };

    public static string Name(PossessionLever p) => p switch
    {
        PossessionLever.CatchAndShoot => "Catch & shoot", PossessionLever.PullUp => "Pull-up jumpers", PossessionLever.PostUp => "Post-ups",
        PossessionLever.DriveAndPass => "Drive & pass", PossessionLever.DriveAndShoot => "Drive & shoot", _ => "Ball movement",
    };

    public static string Tip(LocationLever l) => l switch
    {
        LocationLever.Post => "How often your shots come at the rim and on the low block.",
        LocationLever.Midrange => "How often your shots are two-point jumpers.",
        LocationLever.Corner3 => "How often your threes come from the corners.",
        _ => "How often your threes come from above the break.",
    };

    public static string Tip(PossessionLever p) => p switch
    {
        PossessionLever.CatchAndShoot => "Spot-up shots off a pass.",
        PossessionLever.PullUp => "Jumpers off the dribble.",
        PossessionLever.PostUp => "Back-to-the-basket plays for your bigs.",
        PossessionLever.DriveAndPass => "Drives that kick the ball out to a shooter.",
        PossessionLever.DriveAndShoot => "Drives that finish at the rim.",
        _ => "Extra passes before the shot.",
    };
}

/// <summary>
/// TX1 (#TX-b): the Defensive strategy box's five read-outs, computed from the scheme, the pressure slider and (college)
/// the press. Paint protection and 3-point risk come from the engine's own scheme numbers (<see cref="Tactics.SchemeZoneMix"/>,
/// <see cref="Tactics.SchemeContest"/>); pressure from the slider, the scheme's forced turnovers and the press; help and
/// switching describe how each scheme guards. Pure: nothing here changes a game.
/// </summary>
public static class DefenceProfile
{
    public enum Meter { Pressure, Help, Switching, Paint, ThreeRisk }

    public static readonly Meter[] All = { Meter.Pressure, Meter.Help, Meter.Switching, Meter.Paint, Meter.ThreeRisk };

    public static string Name(Meter m) => m switch
    {
        Meter.Pressure => "Pressure", Meter.Help => "Help defence", Meter.Switching => "Switching", Meter.Paint => "Paint protection", _ => "3-point risk",
    };

    /// <summary>0–100 for one meter. TX4: <paramref name="assignments"/> (the starters' assignments) shift it
    /// (<see cref="MatchupAssignments.MeterShift"/>); none = the scheme and aggression alone.</summary>
    public static double Read(Meter m, DefensiveScheme s, double aggression, bool press = false, IEnumerable<DefAssignment>? assignments = null)
    {
        var mix = Tactics.SchemeZoneMix(s);
        double v = m switch
        {
            Meter.Pressure => aggression * 0.8 + 10 + Tactics.TurnoverShift(new Tactic(), new Tactic { Scheme = s }) * 2000 + (press ? 25 : 0),
            Meter.Help => s switch
            {
                DefensiveScheme.Zone23 => 80, DefensiveScheme.Zone131 => 85, DefensiveScheme.MatchUpZone => 70,
                DefensiveScheme.Drop => 60, DefensiveScheme.SwitchEverything => 35, _ => 50,
            },
            Meter.Switching => s switch
            {
                DefensiveScheme.SwitchEverything => 95, DefensiveScheme.MatchUpZone => 55, DefensiveScheme.Man => 25,
                DefensiveScheme.Zone131 => 20, DefensiveScheme.Drop => 15, _ => 10,
            },
            Meter.Paint => 50 + (1 - mix[(int)ShotZone.Rim]) * 250 + Tactics.SchemeContest(s, ShotZone.Rim) * 25 - (aggression - 50) * 0.1,
            _ => 50 + ((mix[(int)ShotZone.CornerThree] + mix[(int)ShotZone.AboveBreakThree]) / 2 - 1) * 250
                 - (Tactics.SchemeContest(s, ShotZone.CornerThree) + Tactics.SchemeContest(s, ShotZone.AboveBreakThree)) / 2 * 25
                 + (aggression - 50) * 0.2,
        };
        if (assignments != null) v += MatchupAssignments.MeterShift(m, assignments);
        return Math.Clamp(v, 0, 100);
    }

    /// <summary>The meter's word: Low, Moderate, High or Extreme.</summary>
    public static string Word(double v) => v < 35 ? "Low" : v < 60 ? "Moderate" : v < 80 ? "High" : "Extreme";

    public static string Tip(Meter m) => m switch
    {
        Meter.Pressure => "How hard you go after the ball: the pressure slider, the scheme's forced turnovers and (college) the press.",
        Meter.Help => "How much your defenders leave their man to help at the rim.",
        Meter.Switching => "How often your defenders swap men on screens.",
        Meter.Paint => "How much the scheme takes away shots at the rim.",
        _ => "How many open threes the scheme gives up.",
    };

    public static string AssignmentName(DefAssignment a) => a switch
    {
        DefAssignment.PostPlayer => "Post player", DefAssignment.PerimeterPlayer => "Perimeter player", DefAssignment.BallHandler => "Ball handler",
        DefAssignment.Shooter => "Shooter", DefAssignment.FreeSafety => "Free safety", _ => "Not set",   // TX4: "Head coach decides" was cut in the picker at 1280; the tooltip says it
    };
}

/// <summary>
/// TX4 (run 333, `claude/team-overview-tactics-design.md`): what each matchup assignment means on the floor. One owner for
/// the engine (who guards a shooter, who helps) and the Tactics page (the GUARDS column), so the two can't disagree.
/// <list type="bullet">
/// <item>Ball handler: the opponent's best ball handler on the floor.</item>
/// <item>Shooter: their best three-point shooter on the floor ("the marked shooter").</item>
/// <item>Post player: their power forwards and centres.</item>
/// <item>Perimeter player: their guards and small forwards.</item>
/// <item>Free safety: nobody; he helps.</item>
/// </list>
/// </summary>
public static class MatchupAssignments
{
    /// <summary>The man with the best ball handling (first on ties).</summary>
    public static Player? Handler(IEnumerable<Player> five) => five.MaxBy(p => p.Attributes[Attr.BallHandling]);

    /// <summary>The man with the best three-point shooting (first on ties).</summary>
    public static Player? MarkedShooter(IEnumerable<Player> five) => five.MaxBy(p => p.Attributes[Attr.ThreePoint]);

    /// <summary>Whether a defender with assignment <paramref name="a"/> takes <paramref name="man"/>.</summary>
    public static bool Takes(DefAssignment a, Player man, Player? handler, Player? shooter) => a switch
    {
        DefAssignment.BallHandler => man == handler,
        DefAssignment.Shooter => man == shooter,
        DefAssignment.PostPlayer => man.PrimaryPosition is Position.PF or Position.C,
        DefAssignment.PerimeterPlayer => man.PrimaryPosition is Position.PG or Position.SG or Position.SF,
        _ => false,
    };

    /// <summary>The man at a defender's position in <paramref name="theirFive"/> (his primary position, else his second).</summary>
    public static Player? Positional(Player defender, IReadOnlyList<Player> theirFive) =>
        theirFive.FirstOrDefault(p => p.PrimaryPosition == defender.PrimaryPosition) ?? theirFive.FirstOrDefault(p => p.PrimaryPosition == defender.SecondaryPosition);

    /// <summary>The man across from an assigned defender: the first of <paramref name="theirFive"/> his assignment takes,
    /// preferring <paramref name="positional"/> (the man at his position) when it takes him; null for a Free safety, the head
    /// coach's choice, or when none of them fits.</summary>
    public static Player? Guards(DefAssignment a, IReadOnlyList<Player> theirFive, Player? positional)
    {
        if (a is DefAssignment.HeadCoach or DefAssignment.FreeSafety || theirFive.Count == 0) return null;
        var h = Handler(theirFive); var s = MarkedShooter(theirFive);
        if (positional != null && Takes(a, positional, h, s)) return positional;
        return theirFive.FirstOrDefault(p => Takes(a, p, h, s));
    }

    /// <summary>The meters' shift for the assignments of the players named (TX4, #TX-b): each Free safety adds help and paint
    /// protection and a little 3-point risk; each Shooter takes help and paint away and lowers the 3-point risk; a Ball handler
    /// adds pressure; each man with a fixed matchup switches a little less.</summary>
    public static double MeterShift(DefenceProfile.Meter m, IEnumerable<DefAssignment> assignments)
    {
        double v = 0;
        foreach (var a in assignments)
            v += (m, a) switch
            {
                (DefenceProfile.Meter.Help, DefAssignment.FreeSafety) => 12,
                (DefenceProfile.Meter.Help, DefAssignment.Shooter) => -8,
                (DefenceProfile.Meter.Paint, DefAssignment.FreeSafety) => 8,
                (DefenceProfile.Meter.Paint, DefAssignment.Shooter) => -5,
                (DefenceProfile.Meter.ThreeRisk, DefAssignment.FreeSafety) => 6,
                (DefenceProfile.Meter.ThreeRisk, DefAssignment.Shooter) => -10,
                (DefenceProfile.Meter.Pressure, DefAssignment.BallHandler) => 5,
                (DefenceProfile.Meter.Switching, not DefAssignment.HeadCoach and not DefAssignment.FreeSafety) => -4,
                _ => 0,
            };
        return v;
    }

    /// <summary>The assignment's tooltip.</summary>
    public static string Tip(DefAssignment a) => a switch
    {
        DefAssignment.PostPlayer => "Guards their bigs (power forwards and centres).",
        DefAssignment.PerimeterPlayer => "Guards their guards and wings.",
        DefAssignment.BallHandler => "Picks up their best ball handler and adds pressure on the ball.",
        DefAssignment.Shooter => "Stays home on their best shooter: fewer and tougher threes for him, less help at the rim.",
        DefAssignment.FreeSafety => "Guards nobody: helps at the rim and contests jumpers late.",
        _ => "Not set: the head coach decides.",
    };
}
