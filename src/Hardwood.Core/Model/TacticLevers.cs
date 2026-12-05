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

    /// <summary>0–100 for one meter.</summary>
    public static double Read(Meter m, DefensiveScheme s, double aggression, bool press = false)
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
        DefAssignment.Shooter => "Shooter", DefAssignment.FreeSafety => "Free safety", _ => "Head coach decides",
    };
}
