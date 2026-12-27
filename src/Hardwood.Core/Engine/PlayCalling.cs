using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>A play a coach can call for one of his five.</summary>
public enum CalledPlay
{
    /// <summary>A big screens the man guarding him; he comes off it with the ball.</summary>
    BallScreen,
    /// <summary>He gets the ball near the basket, his back to his man.</summary>
    PostUp,
    /// <summary>He runs off a screen without the ball and shoots as it comes to him.</summary>
    OffScreen,
    /// <summary>The others clear out and he takes his man on.</summary>
    Isolation,
}

/// <summary>A play called for a side's next half-court trip: what is run, and for whom.</summary>
public sealed record PlayRequest(CalledPlay Play, Player Man);

/// <summary>Why a called play was never run: its man wasn't on the floor any more, or the clock and the score left only a three to look for.</summary>
public enum PlayLoss { None, OffTheFloor, NeedThree }

/// <summary>A called play that was run (kept on <see cref="GameResult.CalledPlays"/>; not saved).</summary>
/// <param name="GotIt">The first shot of the trip went to the man it was called for (false: the defence took it away, or the ball was lost
/// or a foul sent somebody to the line first).</param>
/// <param name="Shot">The trip had a shot from the field at all.</param>
/// <param name="Points">What the whole trip scored.</param>
public sealed record CalledPlayResult(int Period, double Clock, bool Home, CalledPlay Play, Player Man, bool GotIt, bool Shot, int Points);

/// <summary>
/// Run 547 (Danny's `danny-match-screen-dec24`, slice 4): what calling a play does to one half-court trip. The first shot goes to
/// the man it is called for most of the time, from where that play gets its shots; the defence sees it coming and loads up on him,
/// more so the more often you call one; and it goes better for a man who is good at it, against a defence it hurts. Only a coach on the
/// match screen calls one: with none called the engine draws nothing and adds nothing, so every other game is what it was.
/// <see cref="LiveAdvice.Play"/> reads the same numbers.
/// </summary>
public static class PlayCalling
{
    public static readonly IReadOnlyList<CalledPlay> All = Enum.GetValues<CalledPlay>();

    /// <summary>The system whose play this is: how it does against a scheme (<see cref="Tactics.Matchup"/>), and how the court draws it.</summary>
    public static OffensiveSystem Family(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => OffensiveSystem.PickAndRoll,
        CalledPlay.PostUp => OffensiveSystem.PostCentric,
        CalledPlay.OffScreen => OffensiveSystem.Motion,
        _ => OffensiveSystem.Isolation,
    };

    /// <summary>The rating the play asks of the man it is run for.</summary>
    public static Attr Asks(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => Attr.PickAndRollHandler,
        CalledPlay.PostUp => Attr.PostMoves,
        CalledPlay.OffScreen => Attr.CatchAndShoot,
        _ => Attr.ShotCreation,
    };

    // Rim, short mid-range, long mid-range, corner three, three from up top: on top of the man's own habits.
    private static double[] Mix(CalledPlay p) => p switch
    {
        CalledPlay.BallScreen => new[] { 1.5, 1.4, 0.7, 0.25, 0.9 },
        CalledPlay.PostUp => new[] { 1.7, 2.0, 0.5, 0.05, 0.05 },
        CalledPlay.OffScreen => new[] { 0.15, 0.3, 0.5, 1.5, 1.6 },
        _ => new[] { 1.2, 1.6, 1.2, 0.2, 0.8 },
    };
    /// <summary>A play gets its own shot even from a man who seldom takes it: his habit counts as at least this.</summary>
    private const double LeastHabit = 0.6;

    /// <summary>Where the shot comes from when the play gets to him (shares that add up to 1).</summary>
    public static double[] Zones(Player man, CalledPlay play, DefensiveScheme def, EngineConfig cfg)
    {
        var t = man.Tendencies;
        double rate = t.ThreePointRate <= cfg.ThreeRateKnee ? t.ThreePointRate : cfg.ThreeRateKnee + (t.ThreePointRate - cfg.ThreeRateKnee) * cfg.ThreeRateAboveKnee;
        double three = rate / 35.0, inside = (t.DriveRate + t.PostUpRate) / 40.0, mid = 1 + t.IsolationRate / 40.0;
        if (play == CalledPlay.OffScreen) three = Math.Max(three, LeastHabit); else inside = Math.Max(inside, LeastHabit);
        var (mix, sch) = (Mix(play), Tactics.SchemeZoneMix(def));
        var w = new[] { inside, mid, mid, three, three };
        double sum = 0;
        for (int z = 0; z < 5; z++) sum += w[z] *= cfg.ZoneBaseWeight[z] * mix[z] * sch[z];
        for (int z = 0; z < 5; z++) w[z] /= sum;
        return w;
    }

    /// <summary>How likely the first shot is his, after the defence has seen <paramref name="read"/> of your calls lately.</summary>
    public static double Carry(double read, EngineConfig cfg) => Math.Max(cfg.CallCarryFloor, cfg.CallCarry - cfg.CallReadCarry * read);

    /// <summary>How he does at it beside the four with him, in shot logit: a weak team has a man for a play too.</summary>
    public static double Skill(Player man, CalledPlay play, IReadOnlyList<Player> five, EngineConfig cfg) =>
        cfg.CallSkillLogit * Math.Clamp(man.Attributes[Asks(play)] - five.Average(p => (double)p.Attributes[Asks(play)]), -6, 6);

    /// <summary>What the play does against their defence, beside what you run anyway, in shot logit.</summary>
    public static double Against(CalledPlay play, OffensiveSystem usual, DefensiveScheme def, EngineConfig cfg, bool college) =>
        (college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit) * (Tactics.Matchup(Family(play), def) - Tactics.Matchup(usual, def));

    /// <summary>What the defence takes back because it sees the play coming, in shot logit (never above 0).</summary>
    public static double Seen(double read, EngineConfig cfg) => -cfg.CallLoadLogit - cfg.CallReadLogit * read;

    /// <summary>D99 (run 563): a play run through a big man who passes like a guard (<see cref="Unicorns"/>). When they take it away from him he finds
    /// the man they left, so it isn't a broken play.</summary>
    public static bool FindsTheOpenMan(Player man, Tactic tactic) => Unicorns.Playing(man, tactic.RoleOf(man)) == UnicornGift.Passer;
    /// <summary>The shot somebody else has to make when they took the play away, in shot logit.</summary>
    public static double Broken(Player man, Tactic tactic, EngineConfig cfg) => FindsTheOpenMan(man, tactic) ? 0 : -cfg.CallBrokenLogit;
    /// <summary>How much likelier than usual the pass to that shot is his.</summary>
    public const double OutletPull = 5;

    /// <summary>How often he is set up by a pass, beside the usual for the shot.</summary>
    public static double AssistFactor(CalledPlay p) => p switch { CalledPlay.BallScreen => 0.6, CalledPlay.OffScreen => 1.15, CalledPlay.Isolation => 0.35, _ => 1.0 };

    /// <summary>What the defence remembers of your calls after a trip: some of it fades, and a call adds one.</summary>
    public static double ReadAfter(double read, bool called, EngineConfig cfg) => read * cfg.CallReadKeep + (called ? 1 : 0);
}
