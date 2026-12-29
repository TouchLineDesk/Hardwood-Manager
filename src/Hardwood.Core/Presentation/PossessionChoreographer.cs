using Hardwood.Core.Engine;
using Hardwood.Core.Model;

namespace Hardwood.Core.Presentation;

/// <summary>A spot on the floor in feet: x 0..94 baseline to baseline (home attacks the right basket), y 0..50 sideline to sideline.</summary>
public readonly record struct Spot(double X, double Y)
{
    public static Spot Lerp(Spot a, Spot b, double u) => new(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u);
    public double DistanceTo(Spot o) => Math.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y));
    public Spot Clamp() => new(Math.Clamp(X, 0.8, 93.2), Math.Clamp(Y, 0.8, 49.2));
}

/// <summary>How the ball moves in one stretch of a possession.</summary>
public enum BallMode { Held, Pass, Shot, Loose }

/// <summary>One stretch of the ball's path. Holder and To are slots 0–9 (home 0–4, away 5–9), or −1.</summary>
public sealed record BallSegment(double T0, double T1, BallMode Mode, int Holder, int To, Spot From, Spot Dest, double Arc, bool FreeThrow = false);

/// <summary>A line for the commentary bar, from <see cref="T"/> seconds into the possession.</summary>
public sealed record CommentaryLine(double T, string Text, bool Big);

/// <summary>A flash on the floor: a made basket (gold ring at the rim) or a block (white ring).</summary>
public sealed record Burst(double T, Spot At, bool Made);

/// <summary>What a flash marks (run 541): the ball leaving a shooter's hands, a block or a steal.</summary>
public enum FlashKind { Shot, Block, Steal }

/// <summary>Run 541 (Danny's match discs): a flash by a player, from <see cref="T"/> seconds into the possession.
/// <see cref="Who"/> is the shooter, the blocker or the thief; <see cref="At"/> is
/// the spot, or null for where <see cref="Slot"/> stands at that moment.</summary>
public sealed record Flash(double T, FlashKind Kind, int Slot, bool Home, Player? Who, Spot? At = null);

/// <summary>What the match view draws at one moment.</summary>
public sealed record ChoreoFrame(Spot[] Players, double[] Headings, bool[] Moving, Spot Ball, double BallZ, int Holder,
    double Clock, int HomeScore, int AwayScore, string Line, bool LineBig, Burst? Burst, double BurstAge, bool HomeOffense, Player[] Who)
{
    /// <summary>Players walking off to the scorer's table at a substitution (M2), drawn faded; empty most of the time.</summary>
    public IReadOnlyList<ExitingPlayer> Exits { get; init; } = Array.Empty<ExitingPlayer>();
    /// <summary>Run 291 (B2): a defender closing out or contesting a shot has a hand up (drawn by the match view).</summary>
    public bool[] HandsUp { get; init; } = new bool[10];
    /// <summary>Run 305 (Danny's note `danny-playtest-dec3-v0287`, A: "do they run formation plays or is it just random
    /// spacing and passing"): the half-court play the offence called ("HORNS", "HIGH PNR"), shown on the floor from
    /// the walk-up until the play is over; empty when none is up.</summary>
    public string Call { get; init; } = "";
    /// <summary>Run 541: the defender on the man with the ball (0–9), or −1: nobody near him, or the ball is dead. He is
    /// drawn with his arms out.</summary>
    public int Guard { get; init; } = -1;
    /// <summary>Run 541: how fast each man is going, ft/s (empty in a frame made by hand).</summary>
    public double[] Speeds { get; init; } = Array.Empty<double>();
    /// <summary>Run 541: the shot just let go and the block or steal just made, with where each is drawn and its age in
    /// seconds; null most of the time.</summary>
    public Flash? Shot { get; init; }
    public Spot ShotAt { get; init; }
    public double ShotAge { get; init; }
    public Flash? Stop { get; init; }
    public Spot StopAt { get; init; }
    public double StopAge { get; init; }
    /// <summary>Run 541: the choreography this frame was read from and when, so a view can look back along a man's run.</summary>
    public Choreography? Script { get; init; }
    public double Time { get; init; }
    /// <summary>Where a man was <paramref name="ago"/> seconds before this frame (where he is now, in a frame made by hand).</summary>
    public Spot Before(int slot, double ago) => Script?.PositionBack(slot, Time - ago) ?? Players[slot];
}

/// <summary>A player leaving the floor at a dead ball, where he is now.</summary>
public sealed record ExitingPlayer(Player Who, bool Home, Spot At);

/// <summary>Something the choreography drew (M2): a tag such as screen, roll, pop, cut, post-up, drive, clear-out,
/// four-out, drag, lanes, get-back, drop, switch, sub or to-bench, by the player in <see cref="Slot"/> (0–9, or −1 for a
/// whole side), from <see cref="T"/> seconds into the possession. Tests read these; nothing else depends on them.</summary>
public sealed record ChoreoAction(double T, string Tag, int Slot);

/// <summary>Everything the choreographer needs for one possession. Presentation only: it is built from what the engine
/// already decided and read-only state, so nothing here can change a result.</summary>
/// <param name="Index">The possession's number in the game.</param>
/// <param name="Seed">The game's seed.</param>
/// <param name="Events">The engine's plays for this possession, in order.</param>
/// <param name="StartClock">The game clock when the possession began (seconds left in the period).</param>
/// <param name="Home">The home five on the floor (after the engine's subs).</param>
/// <param name="Away">The away five.</param>
/// <param name="Start">Where each player stood when the last possession ended (players not in it walk on from the
/// scorer's table), or null for the tip.</param>
public sealed record PossessionInput(int Index, ulong Seed, IReadOnlyList<PlayEvent> Events, double StartClock, double EndClock,
    IReadOnlyList<Player> Home, IReadOnlyList<Player> Away, IReadOnlyDictionary<Player, Spot>? Start,
    int StartHomeScore, int StartAwayScore, bool HomeBallIfNoEvents, string HomeName, string AwayName,
    DefensiveScheme HomeScheme, DefensiveScheme AwayScheme, PossessionStart How, int Periods, bool LateAndClose)
{
    /// <summary>Each side's offensive system (M2): the set it runs. Balanced mixes the others.</summary>
    public OffensiveSystem HomeSystem { get; init; } = OffensiveSystem.Balanced;
    public OffensiveSystem AwaySystem { get; init; } = OffensiveSystem.Balanced;
    /// <summary>A player's role on his team (null: his best natural role). Read only.</summary>
    public Func<Player, Role>? RoleOf { get; init; }
    /// <summary>A player's energy, 0.3–1.0 (null: everyone fresh). Tired players move a little slower, on screen only.</summary>
    public Func<Player, double>? EnergyOf { get; init; }
    /// <summary>H215 (run 224): both dressed rosters, so a surname shared with a man on the bench is said with an initial too.</summary>
    public IReadOnlyList<Player>? Dressed { get; init; }
    /// <summary>K85 (run 502): the home side's dressed players, so a man leaving the floor is put on the right bench in the
    /// substitution line. Null (tests, old callers): by club id.</summary>
    public IReadOnlyCollection<Player>? HomeDressed { get; init; }
    /// <summary>Run 547: the play the coach called that the engine ran on this trip, so the court runs it for the same man. Null: none.</summary>
    public CalledPlayResult? Called { get; init; }
    /// <summary>Run 555 (MV2): the plays each side has run in the game so far, oldest first, so the next call isn't the last one again. Null: a
    /// caller that doesn't keep them.</summary>
    public IReadOnlyList<RanPlay>? HomeRan { get; init; }
    public IReadOnlyList<RanPlay>? AwayRan { get; init; }
    /// <summary>Target pace (possessions per 48): a faster side runs harder in transition.</summary>
    public double HomePace { get; init; } = 99;
    public double AwayPace { get; init; } = 99;
    /// <summary>Defensive aggression, 0–100: higher closes the gaps (less sag off the ball).</summary>
    public int HomeAggression { get; init; } = 50;
    public int AwayAggression { get; init; } = 50;
    /// <summary>Run 194: the side presses full court (college). The walk-up line says the press was beaten.</summary>
    public bool HomePress { get; init; }
    public bool AwayPress { get; init; }
    /// <summary>M3: three-point emphasis, 0–100. High spreads the floor four out; low brings the shooters in to attack.</summary>
    public int HomeThrees { get; init; } = 50;
    public int AwayThrees { get; init; } = 50;
    /// <summary>M3: offensive glass, 0–100. High sends bodies to the rim on a miss; low sends them back.</summary>
    public int HomeGlass { get; init; } = 50;
    public int AwayGlass { get; init; } = 50;
    /// <summary>M3: the defence sends a second man at the other side's best scorer.</summary>
    public bool HomeDouble { get; init; }
    public bool AwayDouble { get; init; }
    /// <summary>M3: what the benches changed since the last possession, for the commentary bar ("Duke switch to a 2-3
    /// zone"). Said as the possession starts.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    /// <summary>M5 (run 152): the bigger calls from the last possession (a run, a lead change, a milestone, foul trouble;
    /// <see cref="GameCalls"/>), said after <see cref="Notes"/> as this possession starts.</summary>
    public IReadOnlyList<string> Calls { get; init; } = Array.Empty<string>();
    /// <summary>Everything said before the bring-up line: the benches' changes, then the calls.</summary>
    public IReadOnlyList<string> Said => Calls.Count == 0 ? Notes : Notes.Concat(Calls).ToList();
    /// <summary>K25 (run 174): who had the ball as the last possession ended (the outlet's target, a stealer), so the push
    /// after a stop starts with him. Null: the point guard.</summary>
    public Player? BallWith { get; init; }
    /// <summary>Run 379 (#1677): the last possession ended on a steal (a pace-100 side runs after about 2 in 5 steals,
    /// against about 1 in 4 defensive rebounds). False: a rebound or an old caller.</summary>
    public bool AfterSteal { get; init; }
    /// <summary>Run 237 (K25's crowd lines): the most the home side has trailed by earlier in the game, so the crowd's
    /// "gone quiet" line is said the first time the home side falls <see cref="CrowdCalls.BlowoutDeficit"/> behind, not
    /// every time the gap swings back over it.</summary>
    public int HomeDeepestDeficit { get; init; }
    /// <summary>Run 290 (Danny's Dec 2 note `danny-playtest-dec2-match-day`, B1): how fast and which way each player was
    /// running as the last possession ended (ft/s), so the next one carries on from it instead of starting from a stand.
    /// Null (the tip, an old caller): everyone starts still.</summary>
    public IReadOnlyDictionary<Player, (double X, double Y)>? StartVelocity { get; init; }
    /// <summary>D91 C part 2 (run 414, Danny's note `danny-d91-c-dec12`: "the stoppages play out on the 2D court, not
    /// skipped"): play the dead balls out. A timeout (<see cref="Timeout"/>) sends both fives to their huddles; after it, and
    /// after any dead ball (a turnover out of bounds, a whistle), the ten walk back and the ball is inbounded from where it
    /// went dead (<see cref="DeadBallAt"/>) with the game clock stopped until the catch. False (tests built before run 414,
    /// old callers): the trip starts as it did.</summary>
    public bool ShowStoppages { get; init; }
    /// <summary>Visual run V7: the picture has its benches and scorer's table along the far sideline (the pixel view), so the huddles, the subs and the walk off go there, the home side to the right of the table. False: the near sideline, the home side to the left.</summary>
    public bool FarBenches { get; init; }
    /// <summary>A place by the benches, given for the near sideline with the home side to the left: turned half round when the benches are the pixel view's.</summary>
    public Spot ByBench(Spot near) => FarBenches ? new Spot(94 - near.X, 50 - near.Y) : near;
    /// <summary>Run 414: a timeout (a coach's or a media timeout) was taken at the dead ball before this possession.</summary>
    public bool Timeout { get; init; }
    /// <summary>Run 414: where the ball was when the last possession ended (the inbound is taken from the nearest line).
    /// Null: from the backcourt sideline.</summary>
    public Spot? DeadBallAt { get; init; }
    /// <summary>Run 559: how high it was (<see cref="ChoreoFrame.BallZ"/>). The drawn ball carries on from there, whatever kind of trip this is.</summary>
    public double DeadBallZ { get; init; }
    /// <summary>K61 C (run 440): the game is on a neutral floor (a college event, March): no home crowd, so the crowd's lines
    /// come from each school's end (<see cref="CrowdCalls.NeutralLine"/>). False: the home side's building.</summary>
    public bool Neutral { get; init; }
    /// <summary>Visual run V16: the home side's student section, when its coach has named it.</summary>
    public Hardwood.Core.College.StudentSection? Section { get; init; }
    /// <summary>Run 542: the league's shot clock (<see cref="Choreography.ShotClockAt"/>).</summary>
    public ShotClockRules ShotClock { get; init; } = ShotClockRules.Nba;
    /// <summary>Run 542: who guards whom when each side defends: from the defence's five and the offence's five as drawn, each of
    /// the offence's men and his defender. Null, or a zone: by position.</summary>
    public Func<IReadOnlyList<Player>, IReadOnlyList<Player>, IReadOnlyDictionary<Player, Player>>? HomeGuards { get; init; }
    public Func<IReadOnlyList<Player>, IReadOnlyList<Player>, IReadOnlyDictionary<Player, Player>>? AwayGuards { get; init; }
}

/// <summary>How the possession began: from the tip or a period's start, after a make (an inbound under the basket),
/// after a defensive rebound or a steal (a push), or after a dead ball.</summary>
public enum PossessionStart { PeriodStart, AfterMake, AfterStop, DeadBall }

/// <summary>
/// One possession played out over its real game-clock time (M1 of the 2D match engine, `claude/match-engine-2d-design.md`):
/// ten tracks of keyframes, the ball's path, the clock, the score and the commentary. Pure: no UI types, and
/// nothing in it is drawn at random (run 555): the few picks that aren't choices are hashes of the game seed and the possession's index.
/// </summary>
public sealed class Choreography
{
    public required PossessionInput Input { get; init; }
    /// <summary>Home 0–4, away 5–9, as drawn (an engine actor missing from a five is swapped into it).</summary>
    public required Player[] Players { get; init; }
    public List<(double T, Spot P)>[] Tracks { get; } = Enumerable.Range(0, 10).Select(_ => new List<(double, Spot)>()).ToArray();
    public List<BallSegment> Ball { get; } = new();
    public List<CommentaryLine> Lines { get; } = new();
    public List<(double T, int Home, int Away)> Scores { get; } = new();
    public List<(double T, double Clock)> ClockPoints { get; } = new();
    public List<Burst> Bursts { get; } = new();
    /// <summary>Run 541: the shots, blocks and steals to flash, in order.</summary>
    public List<Flash> Flashes { get; } = new();
    /// <summary>Run 541: how long a shot's ring shows, and a block's or steal's word (seconds; a steal's trip
    /// runs 0.8 s and its epilogue past it, just as long).</summary>
    public const double ShotFlash = 0.7, StopFlash = 1.3;
    /// <summary>Run 541: how close a man must be to the ball handler to be guarding him (feet).</summary>
    public const double GuardReach = 9;
    /// <summary>M6 (run 153): when each of the engine's events lands on screen (a shot's make or miss as the ball
    /// arrives, a block, a steal, a whistle, a rebound, a free throw, a period's end). The crowd reacts to these and
    /// nothing else, so the sound never says anything the engine didn't do.</summary>
    public List<(double T, PlayEvent E)> Moments { get; } = new();
    /// <summary>Run 295 (A2): the missed threes drawn short of the rim (<see cref="PossessionChoreographer.IsAirball"/>):
    /// no rim or net sound, and the students let the shooter hear it.</summary>
    public HashSet<PlayEvent> Airballs { get; } = new(ReferenceEqualityComparer.Instance);
    /// <summary>Run 303 (Danny's note B): when a miss nobody rebounded (the engine's team rebound) crossed the line: a
    /// dead ball the referee whistles.</summary>
    public List<double> OutOfBounds { get; } = new();
    /// <summary>What was drawn, in order (M2): the set's signature, the defence's answer, transition, dead balls.</summary>
    public List<ChoreoAction> Actions { get; } = new();
    /// <summary>The set actually run this possession (Balanced resolves to one of the others).</summary>
    public OffensiveSystem Set { get; set; } = OffensiveSystem.Balanced;
    /// <summary>The defence's scheme this possession.</summary>
    public DefensiveScheme Scheme { get; set; }
    /// <summary>Run 284 (V2, #1362): which of the set's actions this trip runs, 0–2 (see <see cref="PossessionChoreographer.ActionsOf"/>).</summary>
    public int Variant { get; set; }
    /// <summary>Run 284 (V2): the offence ran the floor at the start of this trip (after a stop, or a fast side after a
    /// make); a slow side walks it up instead.</summary>
    public bool Pushed { get; set; }
    /// <summary>Run 553 (MV1): the plan of a drive and kick-out, or null for any other trip.</summary>
    public DriveKick? Plan { get; set; }
    /// <summary>Run 555 (MV2): the plan of the trip's first half-court play, whichever it was, or null (no play got that far).</summary>
    public HalfCourt? Play { get; set; }
    /// <summary>Run 284 (V2): the half-court action actually drawn (a tag from <see cref="PossessionChoreographer.ActionsOf"/>), or
    /// null when the trip had no time for a set.</summary>
    public string? SetAction { get; set; }
    /// <summary>Run 555 (MV2): the play this trip ran and whether its side scored from it, for <see cref="PossessionInput.HomeRan"/>; null without one.</summary>
    public RanPlay? Ran => SetAction == null ? null : new RanPlay(SetAction, Input.Events.Any(e => e.Made && e.Home == HomeOffense), Asked);
    /// <summary>Run 555 (MV2): the play called for the trip (<see cref="SetPlay.Choose"/>). The one run (<see cref="SetAction"/>) can be another of its
    /// family, or none, when there wasn't the time for it.</summary>
    public string? Asked { get; set; }
    /// <summary>Run 305 (note A): the play call for <see cref="SetAction"/> (<see cref="PlayCalls.Name"/>), and when it
    /// is up on the floor: from the walk-up, before the action starts, until the action is done or the trip ends.</summary>
    public string? Call { get; set; }
    public double CallFrom { get; set; }
    public double CallTo { get; set; }
    /// <summary>Players walking off at a substitution: from where they stood to the scorer's table over [0, ExitTime].</summary>
    public List<(Player Who, bool Home, Spot From)> Leaving { get; } = new();
    public double ExitTime { get; set; }
    /// <summary>The possession's length on screen at 1× (its game-clock time plus the dead-ball moments).</summary>
    public double Length { get; set; }
    /// <summary>A possession worth watching at Key moments speed: a make, a block, a steal, or a late, close game.</summary>
    public bool Key { get; set; }
    /// <summary>K28 (run 203): a college trip in the last minute by a side down 4 to 10, shot early with no set run.</summary>
    public bool Hurried { get; set; }
    public bool HomeOffense { get; set; }
    /// <summary>How the next possession starts.</summary>
    public PossessionStart Next { get; set; } = PossessionStart.DeadBall;
    /// <summary>K25 (run 174): who holds the ball as the possession ends, or null (the next push starts with him).</summary>
    public Player? EndHolder { get; set; }
    /// <summary>Run 379 (#1677): the possession ended on a steal (the next one's break is likelier than after a rebound).</summary>
    public bool EndedOnSteal { get; set; }
    /// <summary>Run 414 (D91 C part 2): the dead ball played out before the clock starts: when both fives reached their
    /// huddles (a timeout; null without one), and when the inbound was caught (the clock starts; null: no inbound drawn).</summary>
    public double? HuddleAt { get; set; }
    public double? InboundCaught { get; set; }
    /// <summary>K93 (run 539): when the clock runs out in a trip that ends the period: the horn sounds here, with the last
    /// shot perhaps still in the air. The result and the period's line follow it.</summary>
    public double? HornAt { get; set; }
    /// <summary>K93: the period's last seconds were played as such (<see cref="PossessionChoreographer.LastSeconds"/>), and
    /// whether the shot was thrown up from wherever he had got to.</summary>
    public bool LastPlay { get; set; }
    public bool Heave { get; set; }
    /// <summary>Run 414: where the inbound was taken from (out of bounds by a step) and who took it out.</summary>
    public Spot? InboundFrom { get; set; }
    public int Inbounder { get; set; } = -1;

    /// <summary>The Dunk rating at which a made shot at the rim is called (and heard) as a dunk (run 157).</summary>
    public const int DunkRating = 14;

    /// <summary>A made shot at the rim by a finisher who dunks (Dunk 14+ of 20) is a dunk (run 157). The engine has no dunk
    /// event, so this reads the shooter's own rating: no draw, the same answer every time, and the commentary and the
    /// crowd agree on it.</summary>
    public static bool IsDunk(PlayEvent e) =>
        e.Kind == PlayKind.Shot && e.Made && e.Zone == ShotZone.Rim && e.Actor is { } p && p.Attributes[Attr.Dunk] >= DunkRating;

    /// <summary>Run 283 (`-2d-movement`, V1): each slot's top running speed in ft/s (tired legs run slower).</summary>
    public double[] TopSpeed { get; } = Enumerable.Repeat(Motion.Run, 10).ToArray();
    /// <summary>Run 283: the keys a player must meet (the engine's play needs him there: the shooter, the passer, the
    /// rebounder); he may run harder for them. The rest are where he drifts to at his own pace.</summary>
    public HashSet<(int Slot, int Key)> HardKeys { get; } = new();
    /// <summary>Run 291 (B2): the guarding pass's keys, a target that moves every 0.1 s: he follows it rather than
    /// stopping on each one (see <see cref="Motion.Run10"/>).</summary>
    public HashSet<(int Slot, int Key)> FollowKeys { get; } = new();
    /// <summary>Run 291 (B2): the closeouts' last keys, run in under control (a chop over the last 6 ft).</summary>
    public HashSet<(int Slot, int Key)> ChopKeys { get; } = new();
    /// <summary>Run 292 (B3): keys a man runs through on time and carries straight on from (the outlet's catch, the
    /// steal, a quick inbound), by their time: he never arrives early and dawdles on the spot (see <see cref="Motion.Run10"/>).</summary>
    public HashSet<(int Slot, double T)> CarryKeys { get; } = new();
    /// <summary>Run 379 (#1677): keys run at their own pace (ft/s), by their time: the walk-up (9), the push (15), a lane in
    /// transition and the get-back (17). The rest run at <see cref="TopSpeed"/> (12 in the half court) or, for a key the
    /// play needs, <see cref="Motion.HardRun"/>.</summary>
    public Dictionary<(int Slot, double T), double> KeyCaps { get; } = new();
    /// <summary>Run 553 (MV1): how fast he picks up speed for a key (ft/s²), by its time, from his own abilities; without one,
    /// <see cref="Motion.Accel"/>.</summary>
    public Dictionary<(int Slot, double T), double> KeyQuick { get; } = new();
    /// <summary>Run 291 (B2): who guards whom over time (defender k, slot defence base + k, guards the offence's slot
    /// offence base + G[k]), so the view can turn each defender to his man and the ball.</summary>
    public List<(double T, int[] G)> Guards { get; } = new();
    /// <summary>Run 542: who guards whom at <paramref name="t"/>, as drawn: for each of the defence's five, the offence's man he
    /// has (both 0–4 in their side), or null: a zone, or the ball has changed hands.</summary>
    public int[]? GuardsAt(double t)
    {
        if (Scheme is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone || t >= DefenceUntil) return null;
        int[]? g = null;
        foreach (var x in Guards) if (x.T <= t + 1e-9) g = x.G;
        return g;
    }
    private ShotClock? _shotClock;
    /// <summary>Run 542: the shot clock at <paramref name="t"/>, or null while it is switched off.</summary>
    public double? ShotClockAt(double t) => (_shotClock ??= new ShotClock(this)).At(t);
    /// <summary>Run 291 (B2): a defender's hand is up over [From, To] (a closeout or a contest).</summary>
    public List<(int Slot, double From, double To)> Contests { get; } = new();
    /// <summary>Run 291 (B2): when the defence stops being the defence this trip: the first steal, turnover or defensive
    /// rebound, or a make landing. After it the side runs the other way and faces where it runs.</summary>
    public double DefenceUntil => _defenceUntil ?? DefenceEnd();
    private double? _defenceUntil;
    private double DefenceEnd() => Moments
        .Where(m => m.E.Kind is PlayKind.Steal or PlayKind.Turnover or PlayKind.DefensiveRebound || m.E.Kind == PlayKind.Shot && m.E.Made)
        .Select(m => m.T).DefaultIfEmpty(Length).Min();
    /// <summary>Run 283: the path each marker actually runs, sampled every <see cref="Motion.Step"/> s: the keys above
    /// steered at believable speeds, with acceleration and spacing (no marker on top of another).</summary>
    public Spot[][]? Paths { get; private set; }

    /// <summary>Run 283: turn the keys into the paths the markers run (see <see cref="Motion"/>). Presentation only: no
    /// draw, so the same keys always give the same paths.</summary>
    public void Bake()
    {
        _defenceUntil = DefenceEnd();   // review (run 291): read once, not on every frame
        BakePaths();
    }

    /// <summary>Run 553: forget the baked paths (they were read while the trip was still being written).</summary>
    public void Unbake() => Paths = null;

    /// <summary>Run 559 (MV4): the ball as it is drawn, from its segments and the paths, once the trip is written.</summary>
    public BallPath? Drawn { get; private set; }
    /// <summary>Run 566: who was told to close out, and each trip to the line that has to be drawn again (by its number in the possession): how much longer the walk is, how much longer they stand there before the shot (s), and where the ten really stood at the whistle.</summary>
    internal sealed record LineUpPlan(double Walk, double Hold, Spot[] From);
    internal IReadOnlyDictionary<int, int>? Closers { get; init; }
    internal IReadOnlyDictionary<int, LineUpPlan> LineUpWaits { get; init; } = new Dictionary<int, LineUpPlan>();
    internal Dictionary<int, LineUpPlan> LateToTheLine { get; } = new();
    /// <summary>Run 559: how much further off than asked the worst closeout of the trip came (ft), and who was nearer, by play.</summary>
    internal double Short { get; set; }
    internal Dictionary<int, int> Nearer { get; } = new();
    public void LayBall() => Drawn = new BallPath(this);

    private void BakePaths() => Paths = Motion.Run10(Tracks, HardKeys, TopSpeed, Math.Max(Length, Tracks.Max(k => k.Count == 0 ? 0 : k[^1].T)) + Motion.Settle,
        Carries && Input.StartVelocity is { } v ? Players.Select(p => v.TryGetValue(p, out var pv) ? pv : (0, 0)).ToList() : null,
        FollowKeys, ChopKeys,
        CarryKeys.Select(ck => (ck.Slot, Tracks[ck.Slot].FindIndex(k => Math.Abs(k.T - ck.T) < 1e-9))).Where(ck => ck.Item2 >= 0).ToHashSet(),
        ByKey(KeyCaps), KeyQuick.Count == 0 ? null : ByKey(KeyQuick), HomeOffense ? 5 : 0);

    private Dictionary<(int Slot, int Key), double> ByKey(Dictionary<(int Slot, double T), double> at) =>
        at.Select(kc => (Key: (kc.Key.Slot, Tracks[kc.Key.Slot].FindIndex(k => Math.Abs(k.T - kc.Key.T) < 1e-9)), kc.Value))
            .Where(kc => kc.Key.Item2 >= 0).GroupBy(kc => kc.Key).ToDictionary(g => g.Key, g => g.Min(x => x.Value));

    /// <summary>Run 290 (B1; review): a trip carries the last one's speeds only when the ball changed hands in live play
    /// (after a stop or a make) with no stoppage said first (a timeout, a change): a new period, a dead ball or a timeout
    /// starts everyone still.</summary>
    public bool Carries => Input.StartVelocity != null && Input.Start != null && Input.How is PossessionStart.AfterStop or PossessionStart.AfterMake
        && Input.Notes.Count == 0;

    public Spot PositionOf(int slot, double t)
    {
        if (Paths is { } paths)
        {
            var p = paths[slot];
            double x = Math.Max(0, t) / Motion.Step;
            int i = (int)x;
            if (i >= p.Length - 1) return p[^1];
            return Spot.Lerp(p[i], p[i + 1], x - i);
        }
        var k = Tracks[slot];
        if (k.Count == 0) return new Spot(47, 25);
        if (t <= k[0].T) return k[0].P;
        for (int i = 1; i < k.Count; i++)
        {
            if (t > k[i].T) continue;
            double span = k[i].T - k[i - 1].T;
            double u = span <= 1e-9 ? 1 : (t - k[i - 1].T) / span;
            return Spot.Lerp(k[i - 1].P, k[i].P, Ease(u));
        }
        return k[^1].P;
    }

    private static double Ease(double u) => u < 0.5 ? 2 * u * u : 1 - Math.Pow(-2 * u + 2, 2) / 2;

    /// <summary>Where everyone stands when the possession ends (the next one starts from here).</summary>
    public Dictionary<Player, Spot> FinalSpots()
    {
        var d = new Dictionary<Player, Spot>();
        for (int i = 0; i < 10; i++) d[Players[i]] = PositionOf(i, Length);
        return d;
    }

    /// <summary>Run 541: where a flash is drawn.</summary>
    public Spot FlashSpot(Flash f) => f.At ?? PositionOf(f.Slot, Math.Max(0, f.T));

    /// <summary>Run 541: where a man was at <paramref name="t"/>, which may be before the possession began: a trip that
    /// carries the last one's speeds is read back along them.</summary>
    public Spot PositionBack(int slot, double t)
    {
        var p = PositionOf(slot, Math.Max(0, t));
        return t < 0 && Carries && Input.StartVelocity!.TryGetValue(Players[slot], out var v) ? new Spot(p.X + v.X * t, p.Y + v.Y * t) : p;
    }

    /// <summary>Run 541: who guards the man with the ball: his own man by <see cref="Guards"/>, if he is within
    /// <see cref="GuardReach"/>; nobody while the clock is stopped or once the ball has changed hands.</summary>
    private int GuardOf(double t, int holder, Spot[] pos)
    {
        int offBase = HomeOffense ? 0 : 5, defBase = 5 - offBase, o = holder - offBase;
        if (holder < 0 || o < 0 || o > 4 || t >= DefenceUntil || ClockAt(t) - ClockAt(t + 0.1) <= 1e-6) return -1;
        int[]? g = null;
        foreach (var x in Guards) if (x.T <= t + 1e-9) g = x.G;
        if (g == null) return -1;
        int best = -1; double near = GuardReach;
        for (int k = 0; k < 5; k++)
        {
            double d = pos[defBase + k].DistanceTo(pos[holder]);
            if (g[k] == o && d < near) { near = d; best = defBase + k; }
        }
        return best;
    }

    /// <summary>Run 290 (B1): how each player is running as the possession ends (ft/s), for the next one to carry on.</summary>
    public Dictionary<Player, (double X, double Y)> FinalVelocities()
    {
        var d = new Dictionary<Player, (double X, double Y)>();
        for (int i = 0; i < 10; i++) d[Players[i]] = VelocityOf(i, Length);
        return d;
    }

    /// <summary>Run 290 (B1): a marker's velocity at <paramref name="t"/> (ft/s), from the baked path.</summary>
    public (double X, double Y) VelocityOf(int slot, double t)
    {
        double a = Math.Max(0, t - Motion.Step), b = a + Motion.Step;
        var p0 = PositionOf(slot, a); var p1 = PositionOf(slot, b);
        return ((p1.X - p0.X) / Motion.Step, (p1.Y - p0.Y) / Motion.Step);
    }

    public double ClockAt(double t)
    {
        var c = ClockPoints;
        if (c.Count == 0) return Input.StartClock;
        if (t <= c[0].T) return c[0].Clock;
        for (int i = 1; i < c.Count; i++)
        {
            if (t > c[i].T) continue;
            double span = c[i].T - c[i - 1].T;
            double u = span <= 1e-9 ? 1 : (t - c[i - 1].T) / span;
            return c[i - 1].Clock + (c[i].Clock - c[i - 1].Clock) * u;
        }
        return c[^1].Clock;
    }

    public ChoreoFrame Sample(double t)
    {
        t = Math.Clamp(t, 0, Length);
        var (pos, moving, ball, z, holder) = Pose(t, out var head, out var speeds);
        // Run 291 (B2): nobody spins on the spot: a heading turns at most TurnRate, read from where it pointed over the
        // last 0.4 s (no state kept, so a frame is the same however it is reached).
        if (t > 0)
        {
            double from = Math.Max(0, t - TurnWindow);
            Pose(from, out var h, out _);
            // Review (run 291): a trip that carries the last one's speeds starts each man facing the way he was running,
            // so the side that just lost the ball turns to it instead of snapping round at the seam.
            if (from <= 0 && Carries && Input.StartVelocity is { } sv)
                for (int i = 0; i < 10; i++)
                    if (sv.TryGetValue(Players[i], out var v) && v.X * v.X + v.Y * v.Y > 4) h[i] = Math.Atan2(v.Y, v.X);
            double prev = from;
            while (prev < t - 1e-9)
            {
                double u = Math.Min(t, prev + Motion.Step);
                double[] target;
                if (u >= t - 1e-9) target = head; else Pose(u, out target, out _);
                double lim = TurnRate * (u - prev);
                for (int i = 0; i < 10; i++)
                {
                    double d = Math.IEEERemainder(target[i] - h[i], 2 * Math.PI);
                    h[i] += Math.Clamp(d, -lim, lim);
                }
                prev = u;
            }
            head = h;
        }
        var hands = new bool[10];
        double until = DefenceUntil;
        foreach (var (slot, from, to) in Contests) if (t >= from && t <= to && t < until + 0.6) hands[slot] = true;
        int hs = Input.StartHomeScore, aws = Input.StartAwayScore;
        foreach (var s in Scores) if (s.T <= t) { hs = s.Home; aws = s.Away; }
        string line = ""; bool big = false;
        foreach (var l in Lines) if (l.T <= t) { line = l.Text; big = l.Big; }
        Burst? burst = null; double age = 0;
        foreach (var bu in Bursts) if (bu.T <= t && t - bu.T < 0.7) { burst = bu; age = (t - bu.T) / 0.7; }
        IReadOnlyList<ExitingPlayer> exits = Array.Empty<ExitingPlayer>();
        if (Leaving.Count > 0 && t < ExitTime)
        {
            double u = ExitTime <= 0 ? 1 : t / ExitTime;
            exits = Leaving.Select(l => new ExitingPlayer(l.Who, l.Home, Spot.Lerp(l.From, Input.ByBench(PossessionChoreographer.ScorersTable), Ease(u)))).ToList();
        }
        Flash? shot = null, stop = null;
        foreach (var x in Flashes)
            if (x.T <= t && t - x.T < (x.Kind == FlashKind.Shot ? ShotFlash : StopFlash)) { if (x.Kind == FlashKind.Shot) shot = x; else stop = x; }
        string call = Call != null && t >= CallFrom && t < Math.Min(CallTo, until) ? Call : "";
        return new ChoreoFrame(pos, head, moving, ball, z, holder, ClockAt(t), hs, aws, line, big, burst, age, HomeOffense, Players) 
        {
            Exits = exits, HandsUp = hands, Call = call, Guard = GuardOf(t, holder, pos), Speeds = speeds, Script = this, Time = t,
            Shot = shot, ShotAt = shot == null ? default : FlashSpot(shot), ShotAge = shot == null ? 0 : t - shot.T,
            Stop = stop, StopAt = stop == null ? default : FlashSpot(stop), StopAge = stop == null ? 0 : t - stop.T,
        };
    }

    /// <summary>Run 291 (B2): the fastest a marker's heading turns (rad/s, about 720°/s: a full spin in half a second),
    /// and how far back a frame reads it from.</summary>
    public const double TurnRate = 4 * Math.PI, TurnWindow = 0.4;

    /// <summary>Where everyone is at <paramref name="t"/>, which way each would face with no turning limit, and the ball.</summary>
    private (Spot[] Pos, bool[] Moving, Spot Ball, double Z, int Holder) Pose(double t, out double[] head, out double[] speed)
    {
        var pos = new Spot[10]; head = new double[10]; var moving = new bool[10]; speed = new double[10];
        for (int i = 0; i < 10; i++)
        {
            pos[i] = PositionOf(i, t);
            var a = PositionOf(i, Math.Max(0, t - 0.08)); var b = PositionOf(i, Math.Min(Length, t + 0.08));
            double dx = b.X - a.X, dy = b.Y - a.Y;
            moving[i] = dx * dx + dy * dy > 0.0004;
            speed[i] = Math.Sqrt(dx * dx + dy * dy) / Math.Max(1e-6, Math.Min(Length, t + 0.08) - Math.Max(0, t - 0.08));
            // Standing players face the end the offence attacks (run 291: the defence faces its man and the ball below).
            head[i] = moving[i] ? Math.Atan2(dy, dx) : (HomeOffense ? 0 : Math.PI);
        }
        var (ball, z, holder) = BallAt(t, pos);
        if (t < DefenceUntil) FaceTheBall(t, pos, head, moving, speed, ball);
        return (pos, moving, ball, z, holder);
    }

    /// <summary>Run 291 (Danny's Dec 2 note, B2: the defence's feet). A defender faces his man and the ball, not the way
    /// he runs: sliding with the ball is a shuffle, getting back is a backpedal. He looks between his man and the ball (at
    /// the ball when he guards it), never more than 80° off the ball. Only a sprint away from the ball (faster than 12
    /// ft/s, turned fully by 18) or a run far from it (beyond 20 ft, fully by 26) turns him to face where he runs.</summary>
    private void FaceTheBall(double t, Spot[] pos, double[] head, bool[] moving, double[] speed, Spot ball)
    {
        int offBase = HomeOffense ? 0 : 5, defBase = 5 - offBase;
        var rim = new Spot(HomeOffense ? PossessionChoreographer.RimRight : PossessionChoreographer.RimLeft, 25);
        int[]? g = null;
        foreach (var x in Guards) if (x.T <= t + 1e-9) g = x.G;
        static double Wrap(double a) => Math.IEEERemainder(a, 2 * Math.PI);
        for (int k = 0; k < 5; k++)
        {
            int i = defBase + k;
            double bx = ball.X - pos[i].X, by = ball.Y - pos[i].Y, bd = Math.Sqrt(bx * bx + by * by);
            // Close to the ball its angle swings with every bounce and pass: there he faces out from his basket (his
            // stance between the ball and the rim), blending into the ball's direction by 7 ft.
            double ox = pos[i].X - rim.X, oy = pos[i].Y - rim.Y, od = Math.Sqrt(ox * ox + oy * oy);
            double aOut = od < 0.5 ? (HomeOffense ? Math.PI : 0) : Math.Atan2(oy, ox);
            double aBall = bd < 0.3 ? aOut : Math.Atan2(by, bx), aLook = aBall;
            if (g != null && bd >= 0.3)
            {
                var man = pos[offBase + g[k]];
                if (man.DistanceTo(ball) > 3.5)
                {
                    var look = Spot.Lerp(man, ball, 0.55);
                    double lx = look.X - pos[i].X, ly = look.Y - pos[i].Y;
                    if (lx * lx + ly * ly > 4)
                        aLook = aBall + Math.Clamp(Wrap(Math.Atan2(ly, lx) - aBall), -80 * Math.PI / 180, 80 * Math.PI / 180);
                }
            }
            // ... but never with the ball behind him (at most 90° off it).
            if (bd >= 0.3) aOut = aBall + Math.Clamp(Wrap(aOut - aBall), -Math.PI / 2, Math.PI / 2);
            double wNear = Math.Clamp((bd - 2) / 5, 0, 1);
            aLook = aOut + Wrap(aLook - aOut) * wNear;
            double wRun = 0;
            if (moving[i])
            {
                double aRun = head[i];
                double fast = Math.Clamp((speed[i] - 12) / 6, 0, 1);
                // Running away from the ball: from 100° off it he turns, fully by 140°.
                double away = Math.Clamp((Math.Cos(100 * Math.PI / 180) - Math.Cos(Wrap(aRun - aBall))) / (Math.Cos(100 * Math.PI / 180) - Math.Cos(140 * Math.PI / 180)), 0, 1);
                wRun = fast * away;
                // Far from the ball and running, he looks where he runs.
                wRun = Math.Max(wRun, Math.Clamp((bd - 20) / 6, 0, 1) * Math.Clamp((speed[i] - 3) / 5, 0, 1));
            }
            // Turned by angle (not by adding the two directions, which flips when they point opposite ways).
            head[i] = aLook + Wrap(head[i] - aLook) * wRun;
        }
    }

    private (Spot, double, int) BallAt(double t, Spot[] pos)
    {
        if (Drawn is { } drawn) return drawn.At(t);
        BallSegment? seg = null;
        foreach (var s in Ball) { if (t >= s.T0 && t < s.T1) { seg = s; break; } }
        if (seg == null)
        {
            // K93 (run 539): between two moves the ball stays where the last one left it (it was drawn from the trip's first
            // move, run on past its end: off the floor for the second between a period's last basket and the horn's line).
            var last = Ball.LastOrDefault(s => s.T1 <= t);
            if (last == null && Ball.Count == 0) return (new Spot(47, 25), 0, -1);
            if (last == null) { seg = Ball[0]; t = seg.T0; }
            else return last.Mode switch
            {
                BallMode.Held => (Hand(pos[last.Holder]), Bounce(t), last.Holder),
                BallMode.Pass when last.To >= 0 => (Hand(pos[last.To]), 0.3, last.To),
                _ => (last.Dest, 0, -1),
            };
        }
        double span = seg.T1 - seg.T0, u = span <= 1e-9 ? 1 : (t - seg.T0) / span;
        switch (seg.Mode)
        {
            case BallMode.Held: return (Hand(pos[seg.Holder]), Bounce(t), seg.Holder);
            case BallMode.Pass:
            {
                var from = seg.Holder >= 0 ? Hand(PositionOf(seg.Holder, seg.T0)) : seg.From;
                var to = seg.To >= 0 ? Hand(pos[seg.To]) : seg.Dest;
                return (Spot.Lerp(from, to, u), 0.5 + Math.Sin(Math.PI * u) * seg.Arc, -1);
            }
            case BallMode.Shot:
            {
                var from = seg.Holder >= 0 ? Hand(PositionOf(seg.Holder, seg.T0)) : seg.From;
                return (Spot.Lerp(from, seg.Dest, u), 1 + Math.Sin(Math.PI * u) * seg.Arc, -1);
            }
            default:
            {
                // Review (run 283): a loose ball that leaves a player's hands (a turnover, the horn) starts from where his
                // marker is drawn, which can be short of his key now that markers run at a player's speed.
                var from = seg.Holder >= 0 ? Hand(PositionOf(seg.Holder, seg.T0)) : seg.From;
                return (Spot.Lerp(from, seg.Dest, u), Math.Abs(Math.Sin(u * Math.PI * 2)) * seg.Arc, -1);
            }
        }
    }

    private static Spot Hand(Spot p) => new(p.X + 0.9, p.Y + 0.4);
    private static double Bounce(double t) => (Math.Sin(t * 14) + 1) / 4;
}

/// <summary>
/// Turns one possession's engine plays into the moving picture. M1: walk it up, a set, a pass or two, then the engine's
/// play, the rebound or the free throws, and the next side's start. M2 (run 149): the set by offensive system and role
/// (pick-and-roll, motion, post-up, four out, isolation), the defence by scheme (man, switch, the 2-3 zone, drop) and
/// aggression, transition after a stop, substitutions and period ends as dead-ball scenes, and tired players moving slower.
/// Run 285 (V3, #1362): the defence plays its own tactic through the whole trip: it guards the ball and helps off it
/// (man), slides as one (zones), picks up full court (the press), closes out to the catch, meets a drive with the help
/// and a rotation, and boxes out on a miss. It never decides anything:
/// the shooter, zone, make, assister, blocker, stealer, fouler and rebounder all come from the events.
/// </summary>
public static class PossessionChoreographer
{
    /// <summary>Run 561: how long before the shot a man may leave his own to come and block it (seconds).</summary>
    public const double BlockComes = 2.4;

    public const double RimRight = 88.75, RimLeft = 5.25;
    /// <summary>Where substitutes walk on from: the scorer's table at midcourt.</summary>
    public static readonly Spot ScorersTable = new(47, 50.5);

    // Dead-ball and flight times on screen (seconds at 1×). The game clock is stopped for the dead balls; D91 C (run 412):
    // where the engine charges a shot's flight and its rebound to the clock (Engine.LiveBall; every game from run 415), the clock
    // runs through them here too.
    /// <summary>M3: how long each bench-change line stays up on the commentary bar before the next line.</summary>
    public const double NoteTime = 2.0;
    public const double ShotFlight = Engine.LiveBall.Three, ReboundTime = Engine.LiveBall.Rebound, FreeThrowTime = 1.9, LineUpTime = 1.4 /* at least */, FreeThrowHold = 0.9, FoulTime = 1.0, TurnoverTime = 1.0,
        PeriodEndTime = 1.6, Epilogue = 0.8,
        /// <summary>Run 303 (B): a dead ball's flight from the rim (or the block) over the line.</summary>
        OutTime = Engine.LiveBall.OutOfBounds;
    /// <summary>Run 414 (D91 C part 2): the dead balls on the court, with the clock stopped: a jog to the huddle and back,
    /// a walk back after a whistle (ft/s; real players walk at 4–6 and jog at 8–10), the huddle's hold on screen (a real
    /// timeout is 75–100 s; the court gives it a beat) and how far the five stand round its middle (ft).</summary>
    public const double StoppageJog = 8, StoppageWalk = 7, HuddleHold = 2.2, HuddleRadius = 3.0;
    /// <summary>Run 566: how long before a free throw goes up everybody stands still in his place (s).</summary>
    public const double SetBefore = 0.4;
    /// <summary>Run 566: how long a man who went round the others on the lane takes for the last step onto his mark (s).</summary>
    public const double RoundTime = 1.3;
    /// <summary>Run 292 (B3): how long the rebounder holds a defensive rebound before the outlet (he lands and turns).</summary>
    public const double OutletHold = 0.25;

    public static Choreography Build(PossessionInput input)
    {
        var c = WriteOut(input);
        // Run 566: a free throw waits until the ten are in their places. How long the walk takes is worked out before the men are run, so when somebody
        // turns out to be still on his way as the ball would go up, the trip is written again with that much more time.
        for (int again = 0; again < 4 && c.LateToTheLine.Count > 0; again++)
        {
            var waits = new Dictionary<int, Choreography.LineUpPlan>(c.LineUpWaits);
            foreach (var (n, late) in c.LateToTheLine) waits[n] = waits.TryGetValue(n, out var was) ? late with { Walk = was.Walk + 0.4, Hold = was.Hold + 0.2 } : late;
            c = Write(input, c.Closers, waits);
        }
        return c;
    }

    private static Choreography WriteOut(PossessionInput input)
    {
        var c = Write(input, null);
        // Run 559 (MV4): who closes out is picked before the defence is drawn. When the man picked turns out to be nowhere near and another one is nearer,
        // the trip is written again with that one, and kept if it is better (about one trip in twenty).
        if (c.Short > ShortOf && c.Nearer.Count > 0 && Write(input, c.Nearer) is var again && again.Short < c.Short - 0.5) return again;
        return c;
    }

    /// <summary>Run 559: a closeout this much further off than the engine's own contest is looked at again (ft).</summary>
    public const double ShortOf = 2;

    private static Choreography Write(PossessionInput input, IReadOnlyDictionary<int, int>? closers, IReadOnlyDictionary<int, Choreography.LineUpPlan>? waits = null)
    {
        var ev = input.Events;
        var firstBall = ev.FirstOrDefault(e => e.Kind != PlayKind.PeriodEnd);
        bool homeOff = firstBall?.HomeOffense ?? input.HomeBallIfNoEvents;

        // The two fives, ordered PG..C so slot k plays spot k; an engine actor not in them is swapped in (presentation only).
        var home = Order(input.Home); var away = Order(input.Away);
        var actors = ev.SelectMany(e => new[] { e.Actor, e.Other }).OfType<Player>().ToHashSet();
        // Run 547: so is the man a play was called for (the bench may take him off as the trip ends).
        if (input.Called is { } forHim) { actors.Add(forHim.Man); Place(forHim.Man, forHim.Home ? home : away, actors); }
        foreach (var e in ev)
        {
            Place(e.Actor, e.Home ? home : away, actors);
            if (e.Other != null) Place(e.Other, e.Kind is PlayKind.Shot && e.Made ? (e.Home ? home : away) : e.Kind is PlayKind.Shot or PlayKind.Steal or PlayKind.Foul ? (e.Home ? away : home) : (e.Home ? home : away), actors);
        }
        var players = home.Concat(away).ToArray();
        // K25 (run 174): a surname two players share (on the floor, just coming off or, H215, on either bench) is said with a first initial.
        var named = players.Concat(input.Start?.Keys ?? Enumerable.Empty<Player>()).Concat(input.Dressed ?? Array.Empty<Player>()).Distinct().ToList();
        // K76 (run 467): the full name when the initial is shared too ("Jalen Williams" and "Jaylin Williams").
        var calls = CallNames.For(named);
        string N(Player? p) => calls.Of(p);
        var c = new Choreography { Input = input, Players = players, HomeOffense = homeOff, Closers = closers, LineUpWaits = waits ?? new Dictionary<int, Choreography.LineUpPlan>() };
        // Run 553 (MV1), run 555 (MV2): the half-court plays, each planned whole (see HalfCourt), and when each starts. No dice in them.
        var plays = new List<(double From, HalfCourt P)>();
        var closeouts = new List<(int N, double At, int Shooter, double Room, int Closer)>();   // run 559
        HalfCourt? PlayAt(double at) => plays.LastOrDefault(p => p.From <= at + 1e-9).P;
        int Slot(Player? p) => p == null ? -1 : Array.IndexOf(players, p);
        int offBase = homeOff ? 0 : 5, defBase = homeOff ? 5 : 0;
        double bx = homeOff ? RimRight : RimLeft;
        double o = bx > 47 ? -1 : 1;   // from the basket out towards midcourt
        Spot S(double outFt, double y) => new Spot(bx + o * outFt, y).Clamp();
        bool Front(Spot p) => Math.Abs(p.X - bx) < 47;   // run 379: in the half the offence attacks
        var rim = new Spot(bx, 25);
        string offName = homeOff ? input.HomeName : input.AwayName;
        string defName = homeOff ? input.AwayName : input.HomeName;

        // M2: the offence's system (Balanced runs a mix of the others), the defence's scheme, roles, pace and energy.
        var system = homeOff ? input.HomeSystem : input.AwaySystem;
        Role RoleAt(int slot) => input.RoleOf?.Invoke(players[slot]) ?? Roles.Best(players[slot]);
        int offBase0 = homeOff ? 0 : 5;
        // Run 547: a play the coach called is the one the court runs, for the man he called it for.
        int calledMan = input.Called is { } cp && cp.Home == homeOff && Slot(cp.Man) is var cs0 && cs0 / 5 == offBase / 5 && cs0 >= 0 ? cs0 : -1;
        CalledPlay? called = calledMan >= 0 ? input.Called!.Play : null;
        var scheme = homeOff ? input.AwayScheme : input.HomeScheme;
        c.Scheme = scheme;
        // K28 (run 203): the college side down 4 to 10 in the final minute shoots early (LateGame.Hurry), so the trip has no
        // set to run: it was drawn as a slow clear-out. It reads as a hurried trip instead.
        int offMargin = homeOff ? input.StartHomeScore - input.StartAwayScore : input.StartAwayScore - input.StartHomeScore;
        bool hurried = called == null && input.Periods == 2 && (firstBall?.Period ?? 0) >= input.Periods && input.StartClock <= Engine.LateGame.HurryWindowSeconds
            && offMargin is <= -Engine.LateGame.FoulMin and >= -Engine.LateGame.FoulMax;
        c.Hurried = hurried;
        double Tired(int slot) => Math.Clamp((0.9 - (input.EnergyOf?.Invoke(players[slot]) ?? 1.0)) / 0.6, 0, 1);
        // Run 284 (V2): the team's own pace, with its system's lean (the engine's `Tactics.PaceShift`): pace and space
        // runs, a post-up team walks it up.
        double paceK = Math.Clamp(((homeOff ? input.HomePace : input.AwayPace) + Engine.Tactics.PaceShift(system) - 99) / 15, -1, 1);
        double aggression = homeOff ? input.AwayAggression : input.HomeAggression;
        int threes = homeOff ? input.HomeThrees : input.AwayThrees;
        int glass = homeOff ? input.HomeGlass : input.AwayGlass;
        bool doubling = homeOff ? input.AwayDouble : input.HomeDouble;
        void Act(double at, string tag, int slot) => c.Actions.Add(new ChoreoAction(at, tag, slot));
        // Who guards whom: defender k (slot defBase + k) guards the offence's slot offBase + guard[k]. A switch swaps two.
        // Run 542: the coach's own matchups when he has set them, so the court shows them.
        var guard = PairUp((homeOff ? input.AwayGuards : input.HomeGuards)?.Invoke(homeOff ? away : home, homeOff ? home : away), players, offBase, defBase, scheme);
        var guardLog = c.Guards;   // run 291: kept on the choreography, so the view turns each defender to his man
        guardLog.Add((0, (int[])guard.Clone()));
        int DefOf(int offSlot) => defBase + Array.IndexOf(guard, offSlot - offBase);
        // M3: the offence's best scorer (the one a double goes at), and who leaves his man to double him.
        int star = -1, helper = -1;
        if (doubling)
        {
            star = Enumerable.Range(offBase, 5).OrderByDescending(k => players[k].Overall).ThenBy(k => k).First();
            int own = Array.IndexOf(guard, star - offBase);
            helper = Enumerable.Range(0, 5).Where(k => k != own).OrderBy(k => Math.Abs(guard[k] - (star - offBase))).ThenBy(k => k).First();
        }

        // Run 555 (MV2; replaces run 379's draw): the action this trip runs is called, not drawn: by the side's system and the league's mix,
        // the men and the matchups, the look it ends in, and what this side has just run (SetPlay.Choose). A play the coach called is that play.
        var five = Enumerable.Range(offBase, 5).ToList();
        HalfCourt.Ask Asks(PlayEvent e, int from, int to, int assister, double a, double b, Func<int, Spot> at) => new(five.Select(m => players[m]).ToList(), five.Select(m => players[DefOf(m)]).ToList(),
            five.Select(m => new Spot((at(m).X - bx) * o, at(m).Y)).ToList(), five.Select(RoleAt).ToList(),
            from - offBase, to - offBase, assister < 0 ? -1 : assister - offBase, e, a, b, threes, system == OffensiveSystem.Motion ? 1 : 0);
        string action = "";
        // K25 (run 174): after a rebound or a steal, the man who has the ball (the outlet's target, the stealer) pushes it. Run 561: if he went off
        // in the same trip, the man nearest the ball has it (it flew 25 ft in a quarter of a second to the point guard).
        int bringer = offBase;
        if (input.How == PossessionStart.AfterStop && input.BallWith is { } bw)
        {
            if (Slot(bw) is var bs && bs >= offBase && bs < offBase + 5) bringer = bs;
            else if (!input.Timeout && input.DeadBallAt is { } lies && input.Start is { } stood)
                bringer = five.OrderBy(m => stood.TryGetValue(players[m], out var at) ? at.DistanceTo(lies) : double.MaxValue).ThenBy(m => m).First();
        }
        if (firstBall != null)
        {
            // (The time it will have, and about where the five will be, once the ball is up the floor.)
            double clock = Math.Max(0, input.StartClock - firstBall.Clock);
            Spot Usual(int k) => k switch { 0 => new Spot(bx + o * 26, 25), 1 => new Spot(bx + o * 19, 7), 2 => new Spot(bx + o * 19, 43), 3 => new Spot(bx + o * 13, 18), _ => new Spot(bx + o * 4, 32) };
            var family = called is { } cp0 ? PlayCalling.Family(cp0) : OffensiveSystem.Balanced;
            var look = Asks(firstBall, bringer, ShooterOf(firstBall, bringer), AssisterOf(firstBall), 0, Math.Max(0.6 * clock, clock - 7), m => Usual(m - offBase));
            action = called switch
            {
                CalledPlay.PostUp or CalledPlay.OffScreen => ActionsOf(family)[0],
                null => SetPlay.Choose(look, system, homeOff ? input.HomeRan : input.AwayRan, input.Index / 2),
                _ => SetPlay.Choose(look, system, homeOff ? input.HomeRan : input.AwayRan, input.Index / 2, ActionsOf(family)),
            };
        }
        c.Asked = action == "" ? null : action;
        var set = action == "" ? system == OffensiveSystem.Balanced ? OffensiveSystem.PickAndRoll : system : FamilyOf(action);
        c.Set = set; c.Variant = action == "" ? 0 : Math.Max(0, ActionsOf(set).ToList().IndexOf(action));
        // Who the engine's play is for: the shooter, the man who loses it, the man who is fouled.
        int ShooterOf(PlayEvent e, int has)
        {
            int to = e.Kind switch
            {
                PlayKind.Shot or PlayKind.Turnover => Slot(e.Actor),
                PlayKind.Steal => Slot(e.Other),
                _ => Slot(e.Other) >= 0 ? Slot(e.Other) : has,
            };
            return to < 0 || to / 5 != offBase / 5 ? has : to;
        }
        int AssisterOf(PlayEvent e) => e.Kind == PlayKind.Shot && e.Made && e.Other != null && Slot(e.Other) is var a && a >= 0 && a / 5 == offBase / 5 ? a : -1;

        // Run 290 (B1): the ball changed hands and everyone is still on the move from the last trip.
        bool carry = input.StartVelocity != null && input.Start != null && input.How is PossessionStart.AfterStop or PossessionStart.AfterMake
            && input.Notes.Count == 0;   // review: a timeout or a change said first is a stoppage
        // Start: where they stood, or the tip.
        var cur = new Spot[10];
        var entering = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            if (input.Start != null && input.Start.TryGetValue(players[i], out var at)) cur[i] = at;
            else if (input.Start != null) { cur[i] = input.ByBench(ScorersTable); entering.Add(i); }   // a sub walks on
            else cur[i] = TipSpot(i, homeOff);
            c.Tracks[i].Add((0, cur[i]));
        }
        // Keyframing: hold where you are until t0, then move to `to` by t1.
        // Run 283: a Go is a key the play needs (he may run harder for it); a Drift is an off-ball move at his own pace.
        // Run 283: when each marker will really stand on his latest key, at the speeds Motion runs (a move squeezed into
        // too little time arrives late), so the shot can wait for its shooter.
        var ready = new double[10];
        // Run 292 (B3): who has the ball as it changes hands on the run (the outlet's catcher, the stealer): his move at
        // the turn carries straight on from where he caught it.
        var pushOn = new HashSet<int>();
        // Run 285 (V3, #1362): the defence guards the play as it happens. Its keys inside a guarding window (the bring-up,
        // the set and the passes) are drawn last, every half second, from where the ball and the offence are at that
        // moment (`Guarding`). `soft`: defenders' keys that pass may replace; `locks`: a defender sprinting at the play
        // (a closeout, a contest, the help at the rim) whom it leaves alone; `guardLog`: who guards whom over time.
        var soft = new HashSet<(int Slot, double T)>();
        var windows = new List<(double A, double B, bool Full)>();
        // Run 304 (note A): the transition's get-back, guarded (see `GetBack`).
        var backs = new List<(double A, double B, Spot[] Back)>();
        // Run 557 (MV3): the trip up the floor as planned (see UpFloor), and who comes to trap the ball against a press.
        UpFloor? up = null; int trapper = -1;
        double guardingAt = -1;   // run 553: the moment the guarding pass is drawing
        var locks = new List<(int Slot, double From, double To)>();
        void Shade(int slot, double t0, double t1, Spot to, double cap = 0)
        {
            // Review (run 285): only the wait this move adds is movable, never a key already there (a get-back sprint).
            bool hold = t0 > c.Tracks[slot][^1].T;
            Drift(slot, t0, t1, to, cap);
            soft.Add((slot, c.Tracks[slot][^1].T));
            if (hold) soft.Add((slot, t0));
        }
        // A sprint at the play with no wait first (he leaves from wherever the guarding pass has him).
        void Sprint(int slot, double from, double at, Spot to)
        {
            locks.Add((slot, from, at + 1.5));
            Go(slot, Math.Min(from, c.Tracks[slot][^1].T), Math.Max(at, from + 0.3), to);
        }
        void Go(int slot, double t0, double t1, Spot to, bool hard = true, double cap = 0)
        {
            var k = c.Tracks[slot];
            double leave = Math.Max(t0, Math.Min(ready[slot], k[^1].T));
            double dist = cur[slot].DistanceTo(to.Clamp());
            double pace = cap > 0 ? Math.Min(Motion.Sprint, cap * c.TopSpeed[slot] / Motion.Run) : hard ? Motion.HardRun : c.TopSpeed[slot];
            ready[slot] = Math.Max(t1, Math.Max(leave, ready[slot]) + (dist < 0.5 ? 0 : dist / (0.85 * pace) + 0.9));
            // Run 290 (B1): after a change of possession nobody waits where the last trip left him before his first move:
            // he is already running (the carried speed), so he leaves at once and paces himself to arrive on time.
            if (t0 > k[^1].T && !(carry && k.Count == 1))
            {
                // Run 285 (V3): a defender's wait on a spot the guarding pass may move is itself movable.
                if (soft.Contains((slot, k[^1].T))) soft.Add((slot, t0));
                k.Add((t0, k[^1].P));
            }
            k.Add((Math.Max(t1, k[^1].T + 0.05), to.Clamp()));
            if (hard) c.HardKeys.Add((slot, k.Count - 1));
            if (cap > 0) c.KeyCaps[(slot, k[^1].T)] = cap;
            cur[slot] = to.Clamp();
        }
        // An off-ball move: a fresh player gets there with time to spare, a tired one only just (never later than t1,
        // so the picture still meets the engine's play on time).
        void Drift(int slot, double t0, double t1, Spot to, double cap = 0) => Go(slot, t0, t0 + (t1 - t0) * (0.7 + 0.3 * Tired(slot)), to, hard: false, cap: cap);
        for (int i = 0; i < 10; i++) c.TopSpeed[i] = Motion.Run * (1 - Motion.TiredDrop * Tired(i));

        // The offence's half-court spots by slot (PG, SG, SF, PF, C), by system, then by role.
        Spot[] OffSpots()
        {
            Spot[] sp = set switch
            {
                OffensiveSystem.PaceAndSpace => new[] { S(25, 25), S(18, 7), S(3, 47.2), S(18, 43), S(3, 34) },
                OffensiveSystem.Motion => new[] { S(23, 25), S(20, 6), S(20, 44), S(14, 16), S(14, 34) },
                OffensiveSystem.PostCentric => new[] { S(23, 25), S(19, 7), S(19, 43), S(15, 34), S(9, 20) },
                _ => new[] { S(23, 25), S(19, 7), S(19, 43), S(13, 18), S(4, 32) },
            };
            for (int k = 1; k < 5; k++)
            {
                var role = RoleAt(offBase + k);
                bool low = sp[k].Y < 25;
                if (role is Role.SpotUpShooter or Role.ThreeAndD && k <= 2) sp[k] = S(3, low ? 2.8 : 47.2);
                else if (k >= 3 && Unicorns.Playing(players[offBase + k], role) == UnicornGift.Passer) sp[k] = S(17, low ? 18 : 32);   // D99 (run 563): the elbow, where he sees the floor
                else if (role == Role.StretchBig && k >= 3) sp[k] = S(21, low ? 11 : 39);
                else if (role == Role.RimRunner && k >= 3 && set != OffensiveSystem.PaceAndSpace) sp[k] = S(3, low ? 17 : 33);
            }
            // Run 379 (#1677; 2025-26: mid-range is 10% of shots, threes 41.5%): the spacers (the two wings) hold the arc
            // and the corners by default; the lever moves the four out too (Hunt threes) or everyone in (Attack the paint).
            if (threes > 30)
                for (int k = 1; k < 3; k++) { if (sp[k].DistanceTo(rim) < 23.5 && Math.Abs(sp[k].Y - 25) < 22) sp[k] = Toward(rim, sp[k], 24); }
            // M3: Hunt threes spreads the wings and the four to the arc (four out); Attack the paint pulls everyone in.
            if (threes >= 70)
                for (int k = 1; k < 4; k++) { if (sp[k].DistanceTo(rim) < 23.5) sp[k] = Toward(rim, sp[k], 24); }
            else if (threes <= 30)
                for (int k = 1; k < 5; k++) { if (sp[k].DistanceTo(rim) > 15) sp[k] = Toward(rim, sp[k], 14); }
            // Run 305 (note A, "a formation set before the action"): a horns trip walks up into horns, a big at each
            // elbow, so the formation is on the floor before the ball screen comes.
            if (set == OffensiveSystem.PickAndRoll && PlayCalls.Name(ActionsOf(set)[c.Variant % 3]) == "HORNS")
            { sp[3] = S(17, 19); sp[4] = S(17, 31); }
            // Run 547: a ball screen called for anyone but the point guard starts up top, whatever his usual place, with the guard beside him.
            if (called == CalledPlay.BallScreen && calledMan != offBase) { sp[calledMan - offBase] = S(24, 19); sp[0] = S(24, 32); }
            return sp;
        }
        Spot DefSpot(int k, Spot ball) => DefSpotAt(k, ball, s => cur[s], guard, false);
        // Run 285 (V3, #1362): where defender k stands, from the defence's own tactic: its scheme, its aggression, the
        // press and the double, given where the ball and the offence are (`at`) and who guards whom (`g`).
        // `fullCourt`: a pressing side picking up in the backcourt.
        Spot DefSpotAt(int k, Spot ball, Func<int, Spot> at, int[] g, bool fullCourt)
        {
            // M3: the double comes from the defender nearest their best scorer (not his own man's).
            // Run 553 (review): the double lets go as a drive and kick goes at the rim, and he gets back to his own man (run 557: as the driver sets up).
            if (doubling && k == helper && star >= 0 && !fullCourt && !(PlayAt(guardingAt) is { DriveAt: >= 0 } going && guardingAt >= going.DriveAt - 0.9))
            {
                var sp = at(star);
                return Spot.Lerp(sp, rim, 0.12).Clamp() with { Y = Math.Clamp(sp.Y + (sp.Y < 25 ? 2.2 : -2.2), 0.8, 49.2) };
            }
            if (Engine.Tactics.IsZone(scheme) && scheme != DefensiveScheme.MatchUpZone && !fullCourt) return ZoneSpot(k, ball, scheme == DefensiveScheme.Zone23, at);
            double agg = aggression / 100.0;
            var man = at(offBase + g[k]);
            bool onBall = man.DistanceTo(ball) < 3.5;
            Spot s;
            if (onBall)
            {
                // On the ball: between him and the rim. Run 379 (#1677, SportVU): the gap grows with his distance from
                // the rim (2.5 / 4.2 / 5.8 / 7.9 ft inside 15 / 15–23 / 23–30 / beyond 30) and shrinks with aggression
                // (× 1.25 − 0.5 × aggression); a press picks him up tight.
                double gap = fullCourt ? 2.5 : OnBallGap(man.DistanceTo(rim)) * (1.25 - 0.5 * agg);
                // Run 553 (MV1): a shooter pulls his man up to him; a man who can't shoot is given room.
                gap *= 1 - 0.18 * DriveKick.Of(players[offBase + g[k]], Attr.ThreePoint, Attr.ShotCreation);
                if (scheme == DefensiveScheme.SwitchEverything) gap *= 0.9;
                s = Toward(man, rim, Math.Min(gap, man.DistanceTo(rim) * 0.5));
            }
            else
            {
                bool weak = (man.Y - 25) * (ball.Y - 25) < 0 && Math.Abs(man.Y - 25) > 6 || man.DistanceTo(ball) > 30;
                if (fullCourt && k == trapper && up is { ReleaseAt: >= 0 } tr && guardingAt >= tr.ReleaseAt - TrapFrom && guardingAt <= tr.ReleaseAt + 0.5)
                    // Run 557: the trap: he leaves his man and jumps the ball from the middle, so it has nowhere to go but the sideline. (Whoever his man is:
                    // none of the half court's rules below hold him back.)
                    return new Spot(ball.X + o * -1.5, ball.Y + (ball.Y < 25 ? 3 : -3)).Clamp();
                else if (fullCourt) s = Spot.Lerp(man, ball, 0.15);   // the press denies the next pass
                else if (weak)
                {
                    // Help side. Run 379 (SportVU: 9.1 ft off, 7.9 inside his man): about 8 ft inside him towards the
                    // rim, a little towards the middle (it was halfway to the nail: the defence overshifted).
                    s = Toward(man, rim, Math.Min(8 * (1.15 - 0.3 * agg), man.DistanceTo(rim) * 0.6));
                    s = s with { Y = s.Y + (25 - s.Y) * 0.15 };
                }
                else
                {
                    // One pass away. Run 379 (SportVU: 6.3 ft off, 4.9 inside; level with him or above about 10% of the
                    // time): a step inside him, a little towards the ball; denial only at aggression 70+.
                    // Run 553 (MV1), run 555: he denies when he is good enough to stay in front of this man, not on a draw.
                    bool deny = agg >= 0.7 && DriveKick.Of(players[defBase + k], Attr.PerimeterDefense) + (agg - 0.7) * 2 > DriveKick.Of(players[offBase + g[k]], Attr.OffBallMovement) + 0.3;
                    s = deny ? Spot.Lerp(Spot.Lerp(man, ball, 0.22), rim, 0.1)
                        : Spot.Lerp(Toward(man, rim, Math.Min(5 * (1.15 - 0.3 * agg), man.DistanceTo(rim) * 0.45)), ball, 0.08);
                }
                // Run 379 (#1677: about 2 defenders in the paint at a jumper): in a man defence the man guarding their centre
                // stays in the paint while his man is off the ball (one fixed man, so the target never hops between two).
                if (scheme is DefensiveScheme.Man or DefensiveScheme.SwitchEverything && g[k] == 4 && s.DistanceTo(rim) > PaintAnchor)
                    s = Toward(rim, s, PaintAnchor);
                if (scheme == DefensiveScheme.Drop && g[k] >= 3) s = Spot.Lerp(s, rim, 0.3);   // the drop big stays home
                if (scheme == DefensiveScheme.SwitchEverything) s = Spot.Lerp(s, man, 0.15);   // switchers stay attached
            }
            // Run 194: the match-up zone guards a man inside a 2-3's shape: halfway between the two.
            if (scheme == DefensiveScheme.MatchUpZone && !fullCourt) s = Spot.Lerp(s, ZoneSpot(AreaOf(g[k], ball, at), ball, true, null), 0.5);
            // In the half court nobody guards far beyond the arc, except the man on the ball.
            if (!fullCourt) { double lim = onBall ? 34 : 28; if (s.DistanceTo(rim) > lim) s = Toward(rim, s, lim); }
            return s.Clamp();
        }
        // Run 304 (Danny's note A): the get-back in transition. The man whose man has the ball stops it: in front of him,
        // between him and the rim, `StopBall` off (as close as halfway once he is near). The others run to their back
        // spot first and, over the last half of the break, step across to where the defence's own tactic puts them, so
        // the half court starts with everyone already on his man (or in his zone).
        Spot GetBack(int k, Spot ball, Func<int, Spot> at, int[] g, Spot back, double u)
        {
            var man = at(offBase + g[k]);
            if (man.DistanceTo(ball) < 3.5)
                return Toward(man, rim, Math.Min(StopBall, man.DistanceTo(rim) * 0.5)).Clamp();
            // Run 557: while the man who has the ball's own man is behind the play, the nearest one back stops it (not the last man, who has the rim).
            int own = Enumerable.Range(0, 5).OrderBy(d => at(offBase + g[d]).DistanceTo(ball)).ThenBy(d => d).First();
            double ballOut = ball.DistanceTo(rim);
            if (at(defBase + own).DistanceTo(rim) > ballOut + 2)
            {
                var goal = Enumerable.Range(0, 5).Where(d => d != own && at(defBase + d).DistanceTo(rim) < ballOut).OrderBy(d => at(defBase + d).DistanceTo(ball)).ThenBy(d => d).ToList();
                if (goal.Count > 1 && goal[0] == k) return Toward(ball, rim, Math.Min(StopBall + 2, ballOut * 0.5)).Clamp();
            }
            double w = Math.Clamp((u - 0.5) / 0.5, 0, 1);
            if (w <= 0) return back;
            // His tactic's spot, but never further from the rim than the ball (nobody guards a man behind the play).
            var to = DefSpotAt(k, ball, at, g, false);
            if (to.DistanceTo(rim) > ball.DistanceTo(rim)) to = Toward(rim, to, ball.DistanceTo(rim));
            return Spot.Lerp(back, to, w).Clamp();
        }
        // Run 555 (MV2): the area of the 2-3 a man stands in, for the match-up zone: each man to the nearest area nobody nearer has (it was the
        // defender's own number, so a corner shooter's man could be holding the other side of the floor).
        int AreaOf(int man, Spot ball, Func<int, Spot> at)
        {
            var areas = Enumerable.Range(0, 5).Select(z => ZoneSpot(z, ball, true, null)).ToArray();
            var free = new List<int> { 0, 1, 2, 3, 4 }; var men = new List<int> { 0, 1, 2, 3, 4 };
            for (int n = 0; n < 5; n++)
            {
                int bm = -1, bz = -1; double near = double.MaxValue;
                foreach (int m in men) foreach (int z in free) if (at(offBase + m).DistanceTo(areas[z]) is var d && d < near - 1e-9) { near = d; bm = m; bz = z; }
                if (bm == man) return bz;
                men.Remove(bm); free.Remove(bz);
            }
            return man;
        }
        // Run 285 (V3): a zone moves as one: it slides towards the ball's side and sinks when the ball goes below the
        // free-throw line, and the man whose area the ball is in steps up to it.
        Spot ZoneSpot(int k, Spot ball, bool twoThree, Func<int, Spot>? at)
        {
            // Run 194: the 1-3-1 has one man at the top, three across the free-throw line and one on the baseline.
            var zone = twoThree
                ? new[] { S(15, 18), S(15, 32), S(6, 9), S(6, 41), S(4, 25) }
                : new[] { S(24, 25), S(15, 9), S(15, 41), S(13, 25), S(4, 25) };
            double dy = Math.Clamp((ball.Y - 25) * 0.45, -8, 8);
            double sink = Math.Abs(ball.X - bx) < 12 ? 2.5 : 0;
            var p = new Spot[5];
            for (int z = 0; z < 5; z++) p[z] = new Spot(zone[z].X - o * sink * Math.Min(1, Math.Abs(zone[z].X - bx) / 10), zone[z].Y + dy).Clamp();
            int near = Enumerable.Range(0, 5).OrderBy(z => p[z].DistanceTo(ball)).First();
            if (k == near && p[k].DistanceTo(ball) < 15 && ball.DistanceTo(rim) > 3) return Spot.Lerp(p[k], Toward(ball, rim, 3.5), 0.75).Clamp();
            // Run 555 (MV2): a zone guards the men in it. Whoever comes into his area pulls him a step or two towards them, the more the closer they are.
            if (at == null) return p[k];
            double x = 0, y = 0, w = 0;
            for (int m = 0; m < 5; m++)
            {
                var man = at(offBase + m);
                if (man.DistanceTo(ball) < 3.5) continue;
                double pullOf = Math.Max(0, 1 - man.DistanceTo(p[k]) / ZoneArea);
                var on = Toward(man, rim, Math.Min(4.5, man.DistanceTo(rim) * 0.4));
                x += (on.X - p[k].X) * pullOf; y += (on.Y - p[k].Y) * pullOf; w += pullOf;
            }
            if (w <= 0) return p[k];
            double pull = ZonePull / Math.Max(1, w);
            return new Spot(p[k].X + x * pull, p[k].Y + y * pull).Clamp();
        }

        // K93 (run 539): the period's last shot leaves his hand before the horn (the engine lets it go as the clock reads 0:00,
        // so its whole flight was played after it).
        // A whistle at 0:00 with a shot still to come (the engine plays on) leaves that shot a moment.
        double ReleaseClock(int i, double from) => ev[i].Kind == PlayKind.Shot && EndsThePeriod(ev, i)
            ? Math.Max(ev[i].Clock, Math.Min(ReleaseShare * Engine.LiveBall.Flight(ev[i].Zone, ev[i].Blocked), 0.45 * from))
            : ev[i].Kind == PlayKind.Foul && ev.Skip(i + 1).Any(x => x.Kind is PlayKind.Shot or PlayKind.Turnover or PlayKind.Steal or PlayKind.Foul)
                ? Math.Max(ev[i].Clock, Math.Min(2.5, 0.5 * from)) : ev[i].Clock;
        int firstAt = firstBall == null ? -1 : ev.TakeWhile(e => !ReferenceEquals(e, firstBall)).Count();
        double D = Math.Max(0, input.StartClock - (firstBall == null ? input.EndClock : ReleaseClock(firstAt, input.StartClock)));
        if (ev.Count == 0) D = Math.Max(0, input.StartClock - input.EndClock);
        c.ClockPoints.Add((0, input.StartClock));
        double t = 0;
        int handler = bringer;   // the point guard brings it up, or after a stop the man who has it

        // 0. A substitution at the dead ball: those coming off walk to the scorer's table, those coming on walk out
        // (the clock is stopped).
        double lead = 0;
        // K93 (run 539): the last seconds of a period (a shot, with no time for a trip). After a basket or a whistle the ten set
        // up with the clock stopped and it starts on the catch; after a rebound or a steal the ball goes straight up the floor,
        // and a man who can't get to his spot in time throws it up from where he is. These trips were drawn whole (a walk-up, a
        // pass and a shot in up to 12 s) while the clock crawled through its last second.
        bool dead0 = input.Timeout || input.How != PossessionStart.AfterStop;
        bool lastTrip = input.ShowStoppages && input.Start != null && firstBall is { Kind: PlayKind.Shot } && input.How != PossessionStart.PeriodStart
            && input.StartClock <= (dead0 ? LastSet : LastSeconds) && ev.Any(e => e.Kind == PlayKind.PeriodEnd);
        bool lastSet = lastTrip && dead0;
        c.LastPlay = lastTrip;
        int lastShooter = lastTrip ? Slot(firstBall!.Actor) : -1, lastPasser = lastTrip && firstBall!.Made ? Slot(firstBall.Other) : -1;
        bool direct = lastPasser < 0 || D < DirectSeconds;   // the inbound goes straight to the shooter
        Spot lastSpot = default;
        if (input.Start != null && entering.Count > 0)
        {
            var onFloor = players.ToHashSet();
            foreach (var kv in input.Start.OrderBy(kv => kv.Key.Id))
            {
                if (onFloor.Contains(kv.Key)) continue;
                // His side: K85 (run 502) by the home side's dressed roster when the caller gives it (a national team's
                // players carry their clubs' TeamIds, so the club id put the whole home side on the away bench); else by
                // team, or (a test's players with no team) by the side the newcomer joins.
                bool wasHome = input.HomeDressed is { } hd ? hd.Contains(kv.Key)
                    : kv.Key.TeamId != null && home.Count > 0 && home[0].TeamId != null ? kv.Key.TeamId == home[0].TeamId
                    : entering.Any(i => i < 5) && !entering.Any(i => i >= 5);
                c.Leaving.Add((kv.Key, wasHome, kv.Value));
            }
            // Review (run 149): the engine also subs after a live-ball stop, so after a rebound or steal there's no dead
            // ball: the newcomer jogs on as the play runs, the line comes once the push is under way, and the clock runs.
            bool deadBall = input.How != PossessionStart.AfterStop;
            lead = deadBall ? SubTime : 0;
            c.ExitTime = SubTime;
            if (deadBall) foreach (var i in entering) Drift(i, 0, lead, input.ByBench(new Spot(47 + (i < 5 ? -3 : 3), 46)));
            foreach (var i in entering) Act(0, "sub", i);
            // One line for both benches (the bar shows one line at a time).
            var parts = new List<string>();
            foreach (var side in new[] { true, false })
            {
                var ins = entering.Where(i => (i < 5) == side).Select(i => N(players[i])).ToList();
                var outs = c.Leaving.Where(l => l.Home == side).Select(l => N(l.Who)).ToList();
                if (ins.Count == 0) continue;
                string team = side ? input.HomeName : input.AwayName;
                parts.Add(outs.Count > 0 ? $"{team}: {string.Join(" and ", ins)} in for {string.Join(" and ", outs)}" : $"{team}: {string.Join(" and ", ins)} {(ins.Count > 1 ? "check" : "checks")} in");
            }
            // K25 (run 174): in the last two minutes, a sub made while play is live isn't read over the play (the walk-on shows it).
            bool lateLive = !deadBall && firstBall != null && firstBall.Period >= input.Periods && input.StartClock <= LateLiveClock;
            if (!lateLive) c.Lines.Add(new(deadBall ? 0 : 1.0, (parts.Count > 1 ? "Substitutions. " : "Substitution, ") + string.Join("; ", parts), false));
            if (deadBall) c.ClockPoints.Add((lead, input.StartClock));
            t = lead;
        }

        // D91 C part 2 (run 414, Danny's note `danny-d91-c-dec12`): the dead ball is played out, with the game clock stopped.
        // A timeout sends both fives to their huddles in front of their benches; then (and after any dead ball: a turnover out
        // of bounds, a whistle) the ten walk back, a man steps out where the ball went dead and inbounds it, and the clock
        // starts on the catch. Before, the ball appeared in the point guard's hands and the clock ran from the first frame.
        // No draw: nothing here moves the shared stream.
        double sayAt = lead;   // the benches' changes and the timeout's line are read from the whistle, through the huddle
        bool stopped = input.ShowStoppages && input.Start != null && firstBall != null && input.How != PossessionStart.PeriodStart
            && (input.Timeout || input.How == PossessionStart.DeadBall || lastSet);
        if (stopped)
        {
            if (input.Timeout)
            {
                // To the huddle: each side round a point in front of its bench (home left of the scorer's table, as the
                // period-end walk), at a jog.
                double reach = t;
                for (int k = 0; k < 10; k++)
                {
                    var hub = new Spot(47 + (k < 5 ? -12 : 12), 44.0);
                    double ang = Math.PI * (0.15 + 0.175 * (k % 5));   // an arc open to the bench
                    var at = input.ByBench(new Spot(hub.X + HuddleRadius * Math.Cos(ang) * (k < 5 ? 1 : -1), hub.Y - HuddleRadius * Math.Sin(ang) + HuddleRadius * 0.6));
                    double tk = t + 0.3 + cur[k].DistanceTo(at) / StoppageJog;
                    Go(k, t, tk, at, hard: false, cap: StoppageJog);
                    reach = Math.Max(reach, tk);
                }
                Act(t, "huddle", -1);
                c.HuddleAt = reach;
                t = reach + HuddleHold;
            }
            // Where the ball is taken out: under the basket just scored on (after a make), or by a step out over the line
            // nearest where it went dead; with no dead-ball spot (after a timeout on a stop), from the backcourt sideline
            // across from the benches.
            double own = homeOff ? 0 : 94;   // the offence's own baseline
            Spot from;
            bool baselineIn = false;
            if (input.How == PossessionStart.AfterMake) { from = new Spot(homeOff ? 0.8 : 93.2, 22); baselineIn = true; }
            else if (input.How == PossessionStart.DeadBall && input.DeadBallAt is { } dead)
            {
                var d0 = dead.Clamp();
                double toSide = Math.Min(d0.Y, 50 - d0.Y), toBase = Math.Min(d0.X, 94 - d0.X);
                if (toBase < toSide && toBase < 4)
                {
                    // Over the baseline: out of the lane's way (the inbounder stands beside the basket, not under it).
                    double y = Math.Abs(d0.Y - 25) < 7 ? 25 + (d0.Y < 25 ? -7 : 7) : d0.Y;
                    from = new Spot(d0.X < 47 ? 0.8 : 93.2, y);
                    baselineIn = true;
                }
                else from = new Spot(Math.Clamp(d0.X, 4, 90), d0.Y < 25 ? 0.8 : 49.2);
            }
            else from = new Spot(own + (homeOff ? 28 : -28), input.FarBenches ? 49.2 : 0.8);
            // The catch: about 9 ft in from the line, towards the middle of the floor.
            double dx = 47 - from.X, dy = 25 - from.Y, dl = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy));
            var take = new Spot(from.X + dx / dl * 9, from.Y + dy / dl * 9).Clamp();
            // The man nearest the ball takes it out (not the ball-handler, who comes to it).
            if (input.How == PossessionStart.DeadBall && handler != offBase) handler = offBase;
            if (called == CalledPlay.BallScreen) handler = calledMan;   // run 547
            double pace = StoppageWalk;
            int inbr = -1;
            if (lastSet)
            {
                // K93: they jog to the last play's places: the shooter where he'll catch it (as near his spot as the time
                // needs; the assister takes it out when it goes straight to him, else he gets it out top).
                pace = LastPlayJog;
                handler = direct ? lastShooter : lastPasser;
                lastSpot = ShotSpot(firstBall!.Zone, bx, cur[lastShooter]);
                take = direct ? Toward(lastSpot, S(30, lastSpot.Y < 25 ? 18 : 32), Math.Clamp((D - 0.35) * 8, 0, 16)).Clamp() : S(27, lastSpot.Y < 25 ? 33 : 17);
                if (direct && lastPasser >= 0) inbr = lastPasser;
            }
            if (inbr < 0) inbr = Enumerable.Range(offBase, 5).Where(s => s != handler && (!lastTrip || s != lastShooter)).OrderBy(s => cur[s].DistanceTo(from)).ThenBy(s => s).First();
            double tIn = t + (lastSet ? 0.9 : 0.6) + cur[inbr].DistanceTo(from) / pace;
            double tH = t + 0.3 + cur[handler].DistanceTo(take) / pace;
            Go(inbr, t, tIn, from, hard: false, cap: pace);
            Go(handler, t, tH, take, hard: false, cap: pace);
            // The other three walk out to the floor (spread across it, in the half they will attack), the defence to its
            // men as the ball comes in.
            var outSpots = new[] { S(30, 8), S(30, 42), S(22, 18), S(22, 32) };
            // Run 557 (MV3): the shooter of a period's last play comes to his spot off a screen instead of standing on it: up from the block for a
            // jumper, in from the wing for a shot inside. The strongest man left sets it.
            Spot lastFrom = lastSpot; int lastScreen = -1;
            if (lastSet && !direct && D >= 3)
            {
                double side = lastSpot.Y < 25 ? -1 : 1;
                var comes = firstBall!.Zone is ShotZone.Rim or ShotZone.ShortMid ? S(22, 25 + side * 13) : S(5, 25 + side * 5);
                lastFrom = Toward(lastSpot, comes, Math.Min(14, lastSpot.DistanceTo(comes)));
                lastScreen = Enumerable.Range(offBase, 5).Where(s => s != handler && s != inbr && s != lastShooter).OrderByDescending(s => HalfCourt.Of(players[s], Attr.Strength) + 0.3 * (int)players[s].PrimaryPosition).ThenBy(s => s).First();
            }
            double ready0 = Math.Max(tIn, tH);
            foreach (int k in Enumerable.Range(offBase, 5).Where(s => s != handler && s != inbr))
            {
                var sp = outSpots.OrderBy(q => q.DistanceTo(cur[k])).ThenBy(q => q.Y).First();
                if (lastSet && k == lastShooter) sp = lastFrom;
                else if (k == lastScreen) sp = Spot.Lerp(lastFrom, lastSpot, 0.45) is var way ? new Spot(way.X, way.Y + (way.Y < 25 ? 2.6 : -2.6)).Clamp() : way;
                else outSpots = outSpots.Where(q => q != sp).ToArray();
                double tk = t + 0.3 + cur[k].DistanceTo(sp) / pace;
                Go(k, t, tk, sp, hard: false, cap: pace);
                ready0 = Math.Max(ready0, tk - (lastSet && k == lastShooter ? 0 : 0.8));   // the pass goes in as the last of them gets near his spot
            }
            double backAt = t;
            for (int k = 0; k < 5; k++)
            {
                var sp = DefSpotAt(k, take, s => cur[s], guard, false);
                double tk = t + 0.3 + cur[defBase + k].DistanceTo(sp) / pace;
                Go(defBase + k, t, tk, sp, hard: false, cap: pace);
                backAt = Math.Max(backAt, tk);
                ready0 = Math.Max(ready0, tk - 0.8);   // review: the ball goes in once the defence is nearly back too
            }
            // The ball: where it went dead until the inbounder is nearly there, then over to him; he holds it, then passes in.
            // It starts where the last trip left it (through the net after a make, a rebounder's hands before a timeout).
            var ballFrom = input.DeadBallAt ?? from;
            double toHim = Math.Max(t, tIn - 0.8);
            if (toHim > 0) c.Ball.Add(new BallSegment(0, toHim, BallMode.Loose, -1, -1, ballFrom, ballFrom, 0));
            c.Ball.Add(new BallSegment(toHim, Math.Max(tIn, toHim + 0.05), BallMode.Loose, -1, -1, ballFrom, from, 0.4));
            double passAt = Math.Max(Math.Max(tIn, toHim + 0.05) + 0.4, ready0);
            c.Ball.Add(new BallSegment(Math.Max(tIn, toHim + 0.05), passAt, BallMode.Held, inbr, -1, default, default, 0));
            if (lastSet) passAt = Math.Max(passAt, tH + 0.6);   // he's there, and moving, when it comes
            double fly = lastSet ? Math.Clamp(from.DistanceTo(take) / LongPass, 0.6, 1.6) : 0.6;
            c.Ball.Add(new BallSegment(passAt, passAt + fly, BallMode.Pass, inbr, handler, from, default, fly > 0.8 ? 0.5 : 0.2));
            c.Inbounder = inbr; c.InboundFrom = from;
            // Run 557 (MV3): nobody stands and waits for it. The man it is for steps away and comes back to it, two of the others change places as it goes
            // in, and the defence goes with them.
            if (!lastSet && passAt - 1.7 > Math.Max(tH, t))
            {
                var step = Toward(take, S(30, 25), 6.5);
                Go(handler, passAt - 1.7, passAt - 0.8, step, hard: false);
                Go(handler, passAt - 0.8, passAt + fly - 0.05, take, hard: false, cap: Motion.Push);
                var two = Enumerable.Range(offBase, 5).Where(s => s != handler && s != inbr && c.Tracks[s][^1].T < passAt - 0.6).OrderByDescending(s => HalfCourt.Of(players[s], Attr.OffBallMovement, Attr.WorkRate)).ThenBy(s => s).Take(2).ToArray();
                if (two.Length == 2)
                {
                    var (a, b) = (cur[two[0]], cur[two[1]]);
                    Go(two[0], passAt - 0.7, passAt + 1.1, b, hard: false);
                    Go(two[1], passAt - 0.4, passAt + 1.4, a, hard: false);
                }
            }
            if (passAt - backAt > 0.6)
            {
                for (int k = 0; k < 5; k++) Shade(defBase + k, backAt, passAt + fly, DefSpotAt(k, take, s => cur[s], guard, false));
                windows.Add((backAt, passAt + fly, false));
            }
            Act(passAt, baselineIn ? "baseline-in" : "side-in", inbr);
            t = passAt + fly;
            c.InboundCaught = t;
            lead = t;
            c.ClockPoints.Add((lead, input.StartClock));
        }

        // M3: what the benches changed, one line each (2 s apart, so both sides' changes are read), before the bring-up line.
        // Review (run 150): said even when the possession has no plays on the floor, so no change goes unannounced.
        // M5 (run 152): then the calls on the last possession (a run, a lead change, a milestone), one line each.
        var said = input.Said;
        for (int n = 0; n < said.Count; n++) c.Lines.Add(new(sayAt + NoteTime * n, said[n], n >= input.Notes.Count));
        if (input.Notes.Count > 0) Act(sayAt, "change", -1);
        if (input.Calls.Count > 0) Act(sayAt, "call", -1);

        // 1. The start: an inbound after a make, a push after a stop, or a walk up.
        // Run 557 (MV3; run 379 had a rate and a hash): whether this side runs has reasons: how soon its chance comes, how it got the ball, how fast it
        // plays, whose legs are better and who is ahead of the ball (UpFloor.Runs). Run 414: after a timeout or an inbound nobody runs;
        // nor on a trip the coach has called a play for.
        double paceNow = (homeOff ? input.HomePace : input.AwayPace) + Engine.Tactics.PaceShift(system);
        double ballOut0 = cur[handler].DistanceTo(rim);
        bool runs = !stopped && !lastTrip && firstBall != null && called == null && UpFloor.Runs(input.How, input.AfterSteal, D, paceNow, five.Select(m => players[m]).ToList(), Enumerable.Range(defBase, 5).Select(d => players[d]).ToList(),
            five.Count(m => m != handler && cur[m].DistanceTo(rim) < ballOut0 - 2) - Enumerable.Range(defBase, 5).Count(d => cur[d].DistanceTo(rim) < ballOut0));
        bool slow = !runs && input.How == PossessionStart.AfterStop, fast = runs && input.How == PossessionStart.AfterMake;
        if (firstBall != null)
        {
            if (input.How == PossessionStart.AfterMake && D > 3 && !stopped)
            {
                // The inbounder steps out under the basket the other side just scored on.
                var inbAt = new Spot(homeOff ? 1.0 : 93.0, 22);
                // Run 557: a big takes it out if one is about as near (the guards are wanted up the floor), and the man who brings it up comes back
                // for it on the side he is on, from as far up as a pass can reach him: he catches it on the move.
                int inb = Enumerable.Range(offBase, 5).Where(s => s != handler).OrderBy(s => cur[s].DistanceTo(inbAt) - (players[s].PrimaryPosition >= Position.PF ? 6 : 0)).ThenBy(s => s).First();
                bool quick = fast;
                bool pressed = homeOff ? input.AwayPress : input.HomePress;
                double tIn = Math.Clamp(Motion.TimeFor(cur[inb], inbAt), quick ? 0.35 : 0.6, 2.0);
                double reachUp = Math.Clamp(Math.Abs(cur[handler].X - inbAt.X) - 6, 7, pressed ? 13 : 24);   // (pressed: he has to come and get it)
                var takeAt = new Spot(inbAt.X - o * reachUp, 25 + Math.Clamp(cur[handler].Y - 25, -11, 11)).Clamp();
                double tH = Math.Clamp(Motion.TimeFor(cur[handler], takeAt), quick ? 0.5 : 0.7, 2.4);
                double fly = Math.Clamp(inbAt.DistanceTo(takeAt) / 36, 0.4, 0.8);
                double passAt = t + Math.Max(tIn, tH - (fly - 0.15));
                Go(inb, t, t + tIn, inbAt);
                Go(handler, t, passAt + fly - 0.15, takeAt);
                c.Ball.Add(new BallSegment(0, t + tIn, BallMode.Loose, -1, -1, new Spot(homeOff ? 5.25 : 88.75, 25), inbAt, 0.4));
                if (passAt > t + tIn) c.Ball.Add(new BallSegment(t + tIn, passAt, BallMode.Held, inb, -1, default, default, 0));
                c.Ball.Add(new BallSegment(passAt, passAt + fly, BallMode.Pass, inb, handler, inbAt, default, 0.2));
                t = passAt + fly;
                pushOn.Add(handler);
            }
            // Run 557 (MV3): the trip up the floor, planned.
            if (D > 0.5 && !lastTrip) up = PlanUp();
            string bringer2 = N(players[up == null ? handler : offBase + up.Carrier]);
            // K93: the last seconds are said as such, as they set up (or as the ball goes up the floor).
            // With the clock as the bug shows it; left out when the benches' lines would push it onto the shot (review).
            if (lastTrip)
            {
                double says = sayAt + NoteTime * said.Count;
                string left = Engine.GameFlow.ClockText(input.StartClock);
                if (says < lead + D - 0.4) c.Lines.Add(new(says, Vary(input.Index, $"{left} seconds left, {offName} ball", $"{offName} have {left} seconds"), false));
            }
            else c.Lines.Add(new(Math.Max(lead, sayAt + NoteTime * said.Count), input.How switch
            {
                // K25 (run 174): the same walk-up said three ways (by the possession's number, never the random stream),
                // one with the score, so the bar doesn't read the same line every trip.
                // Review (run 284): a fast side pushes after a make too.
                PossessionStart.AfterMake when fast => Vary(input.Index, $"{bringer2} gets it in and goes, {offName} pushing",
                    $"Quick inbound, {offName} push it up"),
                PossessionStart.AfterStop when !slow => Vary(input.Index, $"{bringer2} pushes it up the floor for {offName}",
                    $"{bringer2} pushes the pace", $"{bringer2} out in front, {offName} running"),
                // K32 (run 186): the opening possession is the tip; later periods say which one.
                PossessionStart.PeriodStart => firstBall?.Period is 1 or null ? $"{offName} win the tip"
                    : firstBall.Period > input.Periods ? $"{offName} have the ball to start overtime"
                    : $"{offName} have the ball to start the {(input.Periods == 2 ? "second half" : PeriodWord(firstBall.Period))}",
                // Run 194: against a full-court press the walk-up is the press beaten (or not: a steal follows in the events).
                // Run 557: with a trap still to come it isn't beaten yet.
                _ when up is { ReleaseAt: >= 0 } => Vary(input.Index, $"{offName} get it in against the press, {bringer2} with it",
                    $"{N(players[DefOf(offBase + up.Carrier)])} picks {bringer2} up full court", $"{defName} press, {bringer2} brings it up"),
                _ when (homeOff ? input.AwayPress : input.HomePress) => Vary(input.Index, $"{offName} get it in against the press, {bringer2} with it",
                    $"{bringer2} breaks the pressure in the backcourt", $"{offName} handle the press. {ScoreLine(input, input.StartHomeScore, input.StartAwayScore)}",
                    $"{N(players[DefOf(offBase + (up?.Carrier ?? 0))])} picks {bringer2} up full court",
                    $"{bringer2} beats {N(players[DefOf(offBase + (up?.Carrier ?? 0))])} up the floor against the press"),
                _ => Vary(input.Index, $"{bringer2} brings it up for {offName}",
                    $"{bringer2} walks it up. {ScoreLine(input, input.StartHomeScore, input.StartAwayScore)}",
                    $"{offName} in the half court, {bringer2} with it"),
            }, false));
        }

        // Bring it up (UpFloor), then the set (its signature, then a pass or two), then the play.
        bool transition = runs;
        if (slow) Act(t, "walk-up", handler);
        if (up != null)
        {
            double began = t;
            foreach (var mv in up.Moves)
            {
                int s = offBase + mv.Man;
                // The man who caught it on the run carries straight on.
                bool onIt = pushOn.Contains(s) && c.Tracks[s].Count > 1 && c.Tracks[s][^1].T <= began + 0.01;
                if (onIt) c.CarryKeys.Add((s, c.Tracks[s][^1].T));
                Go(s, onIt ? Math.Min(mv.T0, c.Tracks[s][^1].T) : mv.T0, mv.T1, new Spot(bx + o * mv.To.X, mv.To.Y), hard: false, cap: mv.Cap);
                double kt = c.Tracks[s][^1].T;
                c.KeyQuick[(s, kt)] = HalfCourt.FirstStep(players[s], up.How == UpFloor.Kind.Break);
                if (mv.Carry) c.CarryKeys.Add((s, kt));
            }
            // The ball: with the man who has it, and what passes there are on the way.
            int has = handler;
            foreach (var up1 in up.Passes)
            {
                if (up1.T > LastEnd(c)) c.Ball.Add(new BallSegment(LastEnd(c), up1.T, BallMode.Held, has, -1, default, default, 0));
                double at = Math.Max(up1.T, LastEnd(c));
                c.Ball.Add(new BallSegment(at, at + up1.Fly, BallMode.Pass, has, offBase + up1.To, default, default, 0.25));
                has = offBase + up1.To;
            }
            handler = has;
            double bring = Math.Max(up.Arrive, LastEnd(c) + 0.05);
            c.Ball.Add(new BallSegment(LastEnd(c), bring, BallMode.Held, handler, -1, default, default, 0));
            Spot F(Spot p) => new Spot(bx + o * p.X, p.Y).Clamp();
            if (up.How == UpFloor.Kind.Break)
            {
                // The get-back, guarded (run 304, `GetBack`). Run 557: the first man back has the rim, and the others get between it and their own men,
                // each at his own speed.
                var back = new Spot[5];
                int own = Array.IndexOf(guard, handler - offBase);
                var order = Enumerable.Range(0, 5).Where(k => k != own).OrderBy(k => cur[defBase + k].DistanceTo(rim) / UpFloor.Lane(players[defBase + k])).ThenBy(k => k).ToList();
                foreach (int k in Enumerable.Range(0, 5))
                {
                    var his = F(up.EndOf(guard[k]));
                    back[k] = k == own ? S(16, 25) : k == order[0] ? S(5, 25) : Toward(rim, his, Math.Min(11, his.DistanceTo(rim) * 0.55));
                    Shade(defBase + k, began, bring, back[k], UpFloor.Lane(players[defBase + k]));
                }
                backs.Add((input.How == PossessionStart.AfterMake ? lead + 0.2 : began + 0.1, bring, back));
                Act(began, "lanes", -1); Act(began, "get-back", -1);
                for (int m = 0; m < 5; m++) if (up.Job[m] != "ball") Act(began, up.Job[m], offBase + m);
                c.Pushed = true;
                // K25 (run 174): the push line already says they're running; only a fast side's break gets a second line.
                if (paceK > 0.2 && input.How != PossessionStart.AfterMake) c.Lines.Add(new(said.Count > 0 ? Math.Max(began + 0.3, lead + NoteTime * said.Count + 1.2) : began + 0.3, $"{offName} run, and {defName} scramble back", false));
            }
            else
            {
                // Run 285 (V3): the defence picks the ball up as it comes (a pressing side full court, the rest in the half court), drawn by the guarding pass.
                bool press = homeOff ? input.AwayPress : input.HomePress;
                if (press && up.ReleaseAt >= 0)
                {
                    // Whoever gets there soonest, but the man on their centre only if he is much nearer. (Marked and said once it is seen to come off: `Trap`.)
                    trapper = Enumerable.Range(0, 5).Where(k => guard[k] != up.Carrier && guard[k] != up.Release)
                        .OrderBy(k => cur[defBase + k].DistanceTo(S(54, 25 + up.Side * 11)) / UpFloor.Lane(players[defBase + k]) + (guard[k] == 4 ? 1 : 0)).ThenBy(k => k).First();
                }
                for (int k = 0; k < 5; k++) Shade(defBase + k, began, bring + 0.3, DefSpotAt(k, cur[handler], s => cur[s], guard, false), UpFloor.Lane(players[defBase + k]));
                // After a make the side that scored gets back (or picks up, pressing) while the ball is taken out.
                windows.Add((input.How == PossessionStart.AfterMake ? lead + 0.2 : began + 0.2, bring + 0.3, press));
                if (press) Act(began, "press", DefOf(handler));
                if (up.How == UpFloor.Kind.Hold)
                {
                    Act(began, "hold", handler);
                    double says = Math.Max(began + 2.5, sayAt + NoteTime * (said.Count + 1));
                    if (says < bring - 1.5) c.Lines.Add(new(says, Vary(input.Index, $"{offName} hold for the last shot", $"{N(players[handler])} lets the clock run down"), false));
                }
            }
            // M3: what the levers did to the shape, for tests (the spots above already show it), as the walk-up ends.
            if (threes >= 70) Act(bring, "spread", -1); else if (threes <= 30) Act(bring, "attack-paint", -1);
            if (aggression >= 70) Act(bring, "pressure", DefOf(handler)); else if (aggression <= 30) Act(bring, "pack-paint", -1);
            if (doubling && helper >= 0) Act(bring, "double", defBase + helper);
            t = bring;
        }
        else if (c.Ball.Count == 0)
            c.Ball.Add(new BallSegment(0, Math.Max(0.01, lead), BallMode.Held, handler, -1, default, default, 0));

        // 2. The set and the play, event by event.
        double clockNow = input.StartClock;
        bool firstChance = true;
        bool inFreeThrows = false;
        // Run 566: who stands on the lane for the free throws, and each trip to the line: when the first one goes up and everybody's place.
        var onLane = new HashSet<int>();
        var lineUps = new List<(double Whistle, double Up, Spot[] At)>();
        int passesSaid = 0;   // K25: the first pass of a possession is called, the second folds, the rest go unsaid
        Spot shotFrom = rim;   // run 553: where the last shot was taken
        Spot? landed = null;   // run 295: where an airball came down (its rebound starts there)
        double? releaseAt = null;   // D91 C (run 412): when the last shot from the field left his hand (the clock runs on from there)
        double? rimAt = null;       // D91 C: when a missed last free throw came off the rim (the clock starts there)
        // Run 566: when a man starts his walk to the line-up (the defence a moment later: it was still guarding).
        double SetsOff(int k, double whistle) => whistle + (k / 5 == offBase / 5 ? 0.3 : 0.9);
        // Run 566 (Danny, Dec 27: "send them to proper locations"): the walk to the line. The rebounders take the marks on both sides of the lane, the
        // defence nearest the basket and the shooter's side next to it: three and two in the NBA and under FIBA rules, four and two in college.
        // Everyone else waits behind the three-point line, above the free-throw line. With no time left to play the lane stays empty. Gives how
        // long it takes, from now until the last man is there.
        double LineUp(int at, int shooter, double clock)
        {
            static double FromPath(Spot p, Spot a, Spot b)
            {
                double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy;
                return p.DistanceTo(Spot.Lerp(a, b, l < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l, 0, 1)));
            }
            int last = at;
            while (last + 1 < ev.Count && ev[last + 1].Kind == PlayKind.FreeThrow && ev[last + 1].Actor == ev[at].Actor) last++;
            int gets = last + 1 < ev.Count && ev[last + 1].Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound ? Slot(ev[last + 1].Actor) : -1;
            bool college = input.Periods == 2;
            double edge = college ? 6 : 8;
            var to = new Spot[10];
            for (int k = 0; k < 10; k++) to[k] = cur[k];
            // Where a man is about now: a defender has been following his own man since his last key.
            var plan = waits?.GetValueOrDefault(lineUps.Count);
            Spot Near(int k) => plan != null ? plan.From[k] : k / 5 == offBase / 5 ? cur[k] : cur[offBase + guard[k - defBase]];
            onLane.Clear();
            if (shooter >= 0) to[shooter] = S(15, 25);
            if (clock > 0.01 || gets >= 0)
            {
                // The bigs, and the man who comes down with it if he isn't one of them (a shooter who follows his own shot apart).
                List<int> Bigs(int side, int n)
                {
                    var l = Enumerable.Range(side, 5).Where(k => k != shooter).OrderByDescending(k => k).Take(n).ToList();
                    if (gets >= 0 && gets / 5 == side / 5 && gets != shooter && !l.Contains(gets)) l[^1] = gets;
                    return l;
                }
                // The spaces along the lane begin at the block; each is three feet long.
                Spot Mark(int space, bool low) => S(4.25 + 3 * space, low ? 25 - edge - 1.2 : 25 + edge + 1.2);
                void Pair(int a, int b, int space)
                {
                    bool swap = Near(a).DistanceTo(Mark(space, true)) + Near(b).DistanceTo(Mark(space, false)) > Near(a).DistanceTo(Mark(space, false)) + Near(b).DistanceTo(Mark(space, true));
                    to[a] = Mark(space, !swap); to[b] = Mark(space, swap);
                    onLane.Add(a); onLane.Add(b);
                }
                var d = Bigs(defBase, college ? 4 : 3); var a = Bigs(offBase, 2);
                Pair(d[0], d[1], 0); Pair(a[0], a[1], 1);
                if (college) Pair(d[2], d[3], 2);
                else { to[d[2]] = Mark(2, Near(d[2]).Y < 25); onLane.Add(d[2]); }
            }
            // The rest, spread behind the arc in the order they already stand in, so nobody crosses over.
            foreach (var (side, far, apart) in new[] { (offBase, 25.0, 11.0), (defBase, 30.0, 9.0) })
            {
                var rest = Enumerable.Range(side, 5).Where(k => k != shooter && !onLane.Contains(k)).OrderBy(k => Near(k).Y).ThenBy(k => k).ToList();
                double gap = rest.Count == 2 ? side == offBase ? 30 : 14 : apart;
                for (int n = 0; n < rest.Count; n++) to[rest[n]] = S(far, 25 + (n - (rest.Count - 1) / 2.0) * gap);
            }
            // They set off as the whistle goes (the defence a moment later: it was still guarding) and all get there about together, at a walk or a jog.
            double whistle = c.Moments.Where(m => m.E.Kind == PlayKind.Foul).Select(m => m.T).DefaultIfEmpty(t).Last();
            var from = new double[10]; var pace = new double[10]; var via = new Spot?[10];
            // A man whose way to his mark leads through the others on the lane goes round them, on the side he comes from. (Drawn again and again because two
            // of them met on the way round: straight there.)
            if (plan is not { Hold: > 0.3 }) foreach (int k in onLane)
            {
                if (!onLane.Any(m => m != k && to[m].Y < 25 == to[k].Y < 25 && FromPath(to[m], Near(k), to[k]) < Motion.OppGap)) continue;
                double side = to[k].Y < 25 ? -1 : 1;
                via[k] = new Spot(to[k].X, to[k].Y + side * ((Near(k).Y - to[k].Y) * side > 0 ? 4 : -4));
            }
            double there = t + LineUpTime;
            for (int k = 0; k < 10; k++)
            {
                double far = via[k] is { } v0 ? Near(k).DistanceTo(v0) + v0.DistanceTo(to[k]) : Near(k).DistanceTo(to[k]);
                from[k] = Math.Min(t, SetsOff(k, whistle));
                pace[k] = far > 35 ? Motion.Run : StoppageJog + 1;
                there = Math.Max(there, from[k] + far / (0.85 * pace[k] * c.TopSpeed[k] / Motion.Run) + 0.8);
            }
            there += plan?.Walk ?? 0;
            for (int k = 0; k < 10; k++)
            {
                // Whoever was still on his way somewhere as the whistle went doesn't finish that run first.
                if (plan != null)
                {
                    var keys = c.Tracks[k];
                    while (keys.Count > 1 && keys[^1].T > from[k] - 0.1)
                    {
                        c.HardKeys.Remove((k, keys.Count - 1)); c.ChopKeys.Remove((k, keys.Count - 1)); c.KeyCaps.Remove((k, keys[^1].T));
                        keys.RemoveAt(keys.Count - 1);
                    }
                    keys.Add((from[k] - 0.05, plan.From[k]));
                }
                if (via[k] is { } round) Go(k, from[k], there - RoundTime, round, hard: false, cap: pace[k]);
                Go(k, via[k] == null ? from[k] : there - RoundTime, there, to[k], hard: false, cap: pace[k]);
            }
            double hold = plan?.Hold ?? 0;
            lineUps.Add((whistle, there + hold + FreeThrowHold, to));
            shotFrom = S(15, 25);
            return there + hold - t;
        }
        // Run 303 (Danny's note `danny-playtest-dec3-v0287`, B: "need whistles to be consistent. out of bounds …"): a miss
        // that ends the trip with nobody's rebound (the engine's team rebound: the ball out of play, the other side's
        // ball) goes over the nearest line, and the whistle goes as it crosses. The line (the baseline behind this basket
        // or a sideline) comes from where the shot was taken.
        void OutOfPlay(double at, Spot from)
        {
            bool baseline = Math.Abs(shotFrom.Y - 25) < 12;   // run 553: a shot from straight on runs long
            var to = baseline ? new Spot(bx > 47 ? 93.8 : 0.2, Math.Clamp(from.Y + (from.Y < 25 ? -6 : 6), 3, 47))
                : new Spot(from.X + o * 8, from.Y < 25 ? 0.2 : 49.8);
            c.Ball.Add(new BallSegment(at, at + OutTime, BallMode.Loose, -1, -1, from, to, 0.6));
            // Review (run 303): the miss's call stays up for its hold before the bar says whose ball it is.
            double said = Math.Max(at + OutTime, at + ResultHold);
            c.Lines.Add(new(said, $"Out of bounds. {defName} ball", false));
            c.OutOfBounds.Add(at + OutTime);
            t = Math.Max(t, said);
        }
        for (int i = 0; i < ev.Count; i++)
        {
            var e = ev[i];
            double evClock = ReleaseClock(i, clockNow);
            // Game time to play before this event (the build-up, or a second chance after an offensive board).
            double run = Math.Max(0, clockNow - evClock);
            if (e.Kind is PlayKind.Shot or PlayKind.Turnover or PlayKind.Steal or (PlayKind.Foul) && !inFreeThrows)
            {
                double setEnd = firstChance ? Math.Max(t, D + ExtraBefore(c) + lead) : t + run;
                double setStart = t;
                int target = ShooterOf(e, handler), assister = AssisterOf(e);
                // K93 (run 539): the period's last seconds: at most one pass, then the shot, in the time there is.
                if (lastTrip && firstChance)
                {
                    int has = c.Ball.Count > 0 && c.Ball[^1] is { Mode: BallMode.Held or BallMode.Pass } hb ? (hb.Mode == BallMode.Held ? hb.Holder : hb.To) : handler;
                    if (has < 0 || has / 5 != offBase / 5) has = handler;
                    var spot = lastSet ? lastSpot : ShotSpot(e.Zone, bx, cur[target]);
                    if (!lastSet && !e.Blocked && e.Zone == ShotZone.AboveBreakThree && Motion.TimeFor(cur[target], spot) > D + 0.5)
                    {
                        // He can't get there: a heave from as far as he gets (review: a three from up top only. A two or a corner three
                        // is taken where the box score has it, and the clock waits the moment that needs).
                        var launch = Toward(cur[target], spot, Math.Max(0, D - 0.3) * Motion.Push);
                        spot = launch.DistanceTo(rim) < HeaveFrom ? Toward(rim, launch, HeaveFrom) : launch.Clamp();
                        c.Heave = true;
                    }
                    double got = setStart, passedAt = -1, flies = 0;
                    if (has != target)
                    {
                        // A lead pass to where he'll be.
                        double throwAt = setStart + (lastSet ? Math.Max(0.35, D * 0.45) : Math.Min(0.25, D * 0.3));
                        flies = Math.Clamp(cur[has].DistanceTo(Spot.Lerp(cur[target], spot, 0.4)) / LongPass, 0.35, 1.2);
                        c.Ball.Add(new BallSegment(LastEnd(c), throwAt, BallMode.Held, has, -1, default, default, 0));
                        c.Ball.Add(new BallSegment(throwAt, throwAt + flies, BallMode.Pass, has, target, default, default, flies > 0.8 ? 0.5 : 0.25));
                        if (assister == has) c.Lines.Add(new(throwAt, $"{N(players[has])} finds {N(players[target])}{(c.Heave ? "" : " " + Where(e.Zone))}", false));
                        passedAt = throwAt; got = throwAt + flies;
                    }
                    double shootAt = Math.Max(setStart + D, got + 0.25);
                    if (cur[target].DistanceTo(spot) > 1) shootAt = Math.Max(shootAt, setStart + (lastSet ? cur[target].DistanceTo(spot) / Motion.Drive : Motion.TimeFor(cur[target], spot)));
                    // Run 557 (MV3): with time on the clock he works his man out there and goes late, instead of standing on his spot until the horn.
                    double drive = cur[target].DistanceTo(spot) / 14 + 0.55, works = shootAt - drive - Math.Max(got, setStart);
                    if (works > 0.8)
                    {
                        var h0 = cur[target].DistanceTo(rim) < 20 && spot.DistanceTo(rim) > 20 ? spot : cur[target];
                        double wide = 3.5 + 1.5 * HalfCourt.Of(players[target], Attr.BallHandling), from0 = Math.Max(got, setStart); int n = Math.Max(1, (int)Math.Round(works / 0.8));
                        for (int x = 0; x < n; x++)
                            Go(target, from0 + works * x / n, from0 + works * (x + 1) / n, new Spot(h0.X, h0.Y + ((n - x) % 2 == 0 ? wide : -wide) * (h0.Y < 25 ? 1 : -1)), hard: false);
                        Go(target, shootAt - drive, shootAt - 0.05, spot);
                    }
                    else Go(target, setStart, shootAt - 0.05, spot);
                    foreach (int k in Enumerable.Range(offBase, 5)) if (k != target && !lastSet) Drift(k, setStart, shootAt + 0.5, Toward(cur[k], S(12, cur[k].Y), 14), Motion.Lane);
                    var met = new HashSet<int>();
                    if (!c.Heave) Meet(e, target, spot, assister, passedAt, flies, -1, setStart, shootAt, met);
                    if (lastSet && shootAt - setStart > 1.6)
                    {
                        // Run 557 (MV3): the others give him room: the screener rolls away from him, the man who took it out steps in on the far side, and the
                        // rest clear out to the arc.
                        double far = spot.Y < 25 ? 1 : -1; int n = 0;
                        foreach (int k in Enumerable.Range(offBase, 5).Where(k => k != target && k != has))
                        {
                            bool rolls = Math.Min(cur[k].DistanceTo(rim), 40) < 21 && k != c.Inbounder;
                            var to = rolls ? S(4, 25 + far * 4) : n++ == 0 ? S(4, 25 + far * 21) : S(22, 25 + far * 14);
                            Drift(k, setStart + (rolls ? 1.0 : 0.2), Math.Max(shootAt, setStart + 1.8), to, Motion.Push);
                        }
                    }
                    for (int k = 0; k < 5; k++) if (!met.Contains(defBase + k)) Shade(defBase + k, setStart, shootAt, DefSpot(k, cur[target]), lastSet ? 0 : Motion.Lane);
                    if (lastSet) windows.Add((setStart + 0.05, shootAt - 0.05, false));
                    c.Ball.Add(new BallSegment(LastEnd(c), shootAt, BallMode.Held, target, -1, default, default, 0));
                    c.ClockPoints.Add((shootAt, evClock));
                    clockNow = evClock;
                    t = shootAt; releaseAt = shootAt;
                    firstChance = false;
                    handler = target;
                    goto played;
                }
                // Run 555 (MV2): the trip is planned whole: the action called, or another of its family that fits the time, or (a second chance, a
                // hurried trip, no time left) just the ball to the shot.
                int from = c.Ball.Count > 0 && c.Ball[^1] is { Mode: BallMode.Held, Holder: >= 0 } hold ? hold.Holder : handler;
                if (from < 0 || from / 5 != offBase / 5) from = handler;
                // (From where the men really are by then: on a quick trip some are still on their way up the floor.)
                c.Bake();
                var here = five.ToDictionary(m => m, m => c.PositionOf(m, setStart));
                c.Unbake();
                var play = PlanTrip(Asks(e, from, target, assister, setStart, setEnd, m => here[m]) with { Break = firstChance && c.Pushed }, firstChance && !hurried);
                t = RunPlay(play, e, from, target, assister, setStart);
                if (firstChance && play is SetPlay { Action: null })
                {
                    if (hurried)
                        c.Lines.Add(new(setStart + 0.1, Vary(input.Index, $"{offName} push it up, no time to run a set", $"{offName} in a hurry, looking for a quick shot", $"No time to waste for {offName}: quick ball"), false));
                    else if (!c.Pushed && !transition && firstBall != null && D > 0.5 && e.Kind is PlayKind.Shot or PlayKind.Turnover or PlayKind.Steal)
                    {
                        // Run 305 (note A): a walked-up trip that shoots before a set has time to run still shows what it was:
                        // early offence, off the system's own formation.
                        c.Call = PlayCalls.Early;
                        c.CallFrom = Math.Max(lead, setStart - CallLead);
                        c.CallTo = t + CallHold;
                    }
                }
                c.ClockPoints.Add((t, evClock));
                clockNow = evClock;
                releaseAt = e.Kind == PlayKind.Shot ? t : null;
                firstChance = false;
                handler = target;

            played:
                switch (e.Kind)
                {
                    case PlayKind.Shot:
                    {
                        bool three = e.Zone is ShotZone.CornerThree or ShotZone.AboveBreakThree;
                        c.Lines.Add(new(t, c.Heave && i == firstAt ? $"{N(e.Actor)} throws one up from {HeavePlace(cur[target].DistanceTo(rim))}..." : three ? Vary(input.Index / 2, $"{N(e.Actor)} rises for three...", $"{N(e.Actor)} lets it go from deep...", $"{N(e.Actor)} for three...") : e.Zone == ShotZone.Rim ? $"{N(e.Actor)} goes up at the rim..." : $"{N(e.Actor)} pulls up from {(e.Zone == ShotZone.LongMid ? "the elbow" : "short range")}...", false));
                        c.Flashes.Add(new Flash(t, FlashKind.Shot, target, homeOff, e.Actor));
                        shotFrom = cur[target];
                        if (e.Blocked)
                        {
                            int bl = Slot(e.Other);
                            if (bl >= 0)
                            {
                                // Run 561 (D98): guards and wings block shots now, often from the help side. He leaves his man early enough to be at the
                                // ball as it is let go (he had one second, whatever the distance, and half of them were still on their way).
                                var at = Spot.Lerp(cur[target], rim, 0.15);
                                c.Bake();
                                int his = bl >= defBase && bl < defBase + 5 && !Engine.Tactics.IsZone(scheme) ? offBase + guard[bl - defBase] : bl;
                                double leaves = t - 0.8;
                                while (leaves > t - BlockComes && Motion.TimeFor(c.PositionOf(his, leaves), at) > t + 0.2 - leaves) leaves -= 0.1;
                                c.Unbake();
                                leaves = Math.Max(0, leaves);
                                if (cur[bl].DistanceTo(at) > 4)
                                {
                                    // Whatever else he was sent to do in that time (a rotation, a closeout) he drops: this is where he was.
                                    var k = c.Tracks[bl];
                                    int keep = Math.Max(1, k.FindIndex(x => x.T > leaves) is var n && n < 0 ? k.Count : n);
                                    k.RemoveRange(keep, k.Count - keep);
                                    c.HardKeys.RemoveWhere(h => h.Slot == bl && h.Key >= keep);
                                    c.ChopKeys.RemoveWhere(h => h.Slot == bl && h.Key >= keep);
                                    locks.RemoveAll(l => l.Slot == bl && l.From > leaves);
                                    // Run 566: if that was his place for a free throw, he stands there until he goes.
                                    if (lineUps.Count > 0 && k[^1].P == lineUps[^1].At[bl] && k[^1].T < leaves - 0.05) k.Add((leaves, k[^1].P));
                                }
                                Sprint(bl, leaves, t + 0.2, at);
                            }
                            var deflect = Spot.Lerp(cur[target], rim, 0.3) with { Y = cur[target].Y + (cur[target].Y < 25 ? -4 : 4) };
                            c.Ball.Add(new BallSegment(t, t + 0.3, BallMode.Shot, target, -1, default, Spot.Lerp(cur[target], rim, 0.15), 1.5));
                            c.Ball.Add(new BallSegment(t + 0.3, t + 0.9, BallMode.Loose, -1, -1, Spot.Lerp(cur[target], rim, 0.15), deflect.Clamp(), 0.8));
                            c.Bursts.Add(new Burst(t + 0.3, Spot.Lerp(cur[target], rim, 0.15), false));
                            c.Flashes.Add(new Flash(t + 0.3, FlashKind.Block, bl, !homeOff, e.Other, Spot.Lerp(cur[target], rim, 0.15)));
                            c.Lines.Add(new(t + 0.3, $"REJECTED! {N(e.Other)} blocks {N(e.Actor)}", true));
                            c.Moments.Add((t + 0.3, e));
                            c.Key = true;
                            t += 0.9;
                        }
                        else
                        {
                            // Run 379 (#1677, SportVU: 1.16 s to the rim for a three, 0.96 for a mid-range).
                            bool heave = c.Heave && i == firstAt;
                            double flight = heave ? Math.Clamp(cur[target].DistanceTo(rim) / HeaveSpeed, ShotFlight, 1.5) : three ? ShotFlight : e.Zone == ShotZone.Rim ? 0.45 : MidFlight;
                            bool buzzer = AtTheBuzzer(ev, i);
                            // K93, K62 (run 539): in the last period the horn call is for a shot that ties it, wins it or cuts it to
                            // one possession ("KENNEDY AT THE BUZZER!" at 117-85).
                            bool hornCall = buzzer && (e.Period < input.Periods || BuzzerMatters(e));
                            // Run 295 (A2): now and then a missed three is drawn short (an airball): it lands in front of
                            // the rim and the rebound comes off the floor there. A presentation pick only (the engine has no
                            // airball; a miss is a miss).
                            bool airball = !buzzer && IsAirball(input, ev, i);
                            var dest = rim;
                            if (airball)
                            {
                                // Short of the rim on the line to the shooter, a foot to one side of it.
                                double dx = cur[target].X - rim.X, dy = cur[target].Y - rim.Y, len = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
                                double side = Mix(input.Seed ^ (ulong)(input.Index * 31 + i)) % 2 == 0 ? 1.0 : -1.0;
                                dest = new Spot(rim.X + (dx * AirballShort - dy * side) / len, rim.Y + (dy * AirballShort + dx * side) / len).Clamp();
                                c.Airballs.Add(e);
                                landed = dest;
                            }
                            c.Ball.Add(new BallSegment(t, t + flight, BallMode.Shot, target, -1, default, dest, heave ? 10 : three ? 6 : e.Zone == ShotZone.Rim ? 1.5 : 4));
                            t += flight;
                            c.Moments.Add((t, e));
                            if (e.Made)
                            {
                                c.Scores.Add((t, e.HomeScore, e.AwayScore));
                                c.Bursts.Add(new Burst(t, rim, true));
                                string who = N(e.Actor).ToUpperInvariant();
                                c.Lines.Add(new(t, $"{who}{(hornCall ? " AT THE BUZZER" : "")}! {(heave ? $"It's good from {HeavePlace(cur[target].DistanceTo(rim))}" : three ? $"The {(e.Zone == ShotZone.CornerThree ? "corner " : "")}three is good" : e.Zone == ShotZone.Rim ? (Choreography.IsDunk(e) ? "He throws it down" : "He finishes at the rim") : "The jumper is good")}. {ScoreLine(input, e.HomeScore, e.AwayScore)}", true));
                                c.Key = true;
                                c.Ball.Add(new BallSegment(t, t + 0.5, BallMode.Loose, -1, -1, rim, new Spot(bx + o * 2, 25 + Math.Clamp((25 - cur[target].Y) * 0.1, -2.5, 2.5)), 0.3));
                                c.Next = PossessionStart.AfterMake;
                            }
                            else
                            {
                                if (airball) c.Lines.Add(new(t, $"AIRBALL! {N(e.Actor)}'s three falls short", true));
                                else if (CrunchCalls.Miss(input, e, N(e.Actor), three, buzzer) is { } crunch) c.Lines.Add(new(t, crunch, true));
                                else c.Lines.Add(new(t, heave && !hornCall ? $"{N(e.Actor)}'s heave is no good" : hornCall ? $"{N(e.Actor)}'s {(three ? "three" : "shot")} at the buzzer... no good" : three ? Vary(input.Index / 3, $"{N(e.Actor)}'s three is off the mark", "No good", "Rims out") : Vary(input.Index / 3, $"{N(e.Actor)} misses", "It won't go", $"Off the iron, {N(e.Actor)} can't get it to fall"), buzzer));
                                // Run 303 (B): nobody rebounds it: off the rim and out of bounds.
                                if (i == ev.Count - 1 && !buzzer) OutOfPlay(t, dest);
                            }
                        }
                        // Run 303 (B): a block that ends the trip went out of bounds.
                        if (e.Blocked && i == ev.Count - 1) OutOfPlay(t, c.Ball[^1].Dest);
                        break;
                    }
                    case PlayKind.Turnover:
                    {
                        var outSpot = new Spot(cur[target].X, cur[target].Y < 25 ? 0.2 : 49.8);
                        c.Ball.Add(new BallSegment(t, t + 0.6, BallMode.Loose, target, -1, cur[target], outSpot, 0.5));
                        c.Lines.Add(CrunchCalls.Turnover(input, e, N(e.Actor)) is { } lost ? new(t, lost, true)
                            : new(t, $"{N(e.Actor)} turns it over. {(e.Home ? input.AwayName : input.HomeName)} ball", false));
                        c.Moments.Add((t, e));
                        t += TurnoverTime;
                        c.Next = PossessionStart.DeadBall;
                        break;
                    }
                    case PlayKind.Steal:
                    {
                        c.Lines.Add(new(t, $"Stolen! {N(e.Actor)} picks off {N(e.Other)}", true));
                        c.Moments.Add((t, e));
                        c.Key = true;
                        int st = Slot(e.Actor);
                        if (st >= 0) c.Flashes.Add(new Flash(t, FlashKind.Steal, st, !homeOff, e.Actor));
                        if (st >= 0) c.Ball.Add(new BallSegment(t, t + 0.8, BallMode.Held, st, -1, default, default, 0));
                        // Run 292 (B3): he goes the other way with it at once (he took a step back towards the basket he
                        // was guarding, then turned), and his run carries on into the push.
                        if (st >= 0) { Go(st, t, t + 0.8, new Spot(cur[st].X + o * 9, cur[st].Y)); pushOn.Add(st); }
                        t += 0.8;
                        c.Next = PossessionStart.AfterStop;
                        break;
                    }
                    case PlayKind.Foul:
                    {
                        int fo = Slot(e.Actor);
                        if (fo >= 0) Go(fo, t - 0.4, t + 0.2, Spot.Lerp(cur[fo], cur[target], 0.7));
                        c.Lines.Add(new(t, e.Other != null ? $"Whistle: foul on {N(e.Actor)}, {N(e.Other)} was hit" : $"Whistle: foul on {N(e.Actor)}", false));
                        c.Moments.Add((t, e));
                        c.Ball.Add(new BallSegment(t, t + FoulTime, BallMode.Held, target, -1, default, default, 0));
                        t += FoulTime;
                        c.Next = PossessionStart.DeadBall;
                        break;
                    }
                }
                continue;
            }

            switch (e.Kind)
            {
                case PlayKind.OffensiveRebound:
                case PlayKind.DefensiveRebound:
                {
                    // D91 C (run 412): the engine ran the clock through the flight and the fight for the ball, so it runs
                    // here from the release to the rebound in hand (after a free throw: from when it comes off the rim).
                    // K93 (run 539): when it runs out on the way, it does so at its own rate, and the horn comes before the ball is down.
                    bool expired = evClock <= 0.01 && releaseAt is { } let && let + clockNow < t + ReboundTime && EndsThePeriod(ev, i);
                    // (Run 561: with a hundredth of a second left too. The clock stood at 0.01 until the rebound was down, and the horn with it.)
                    if (run > 0.01 || expired && run > 0)
                    {
                        if (releaseAt == null) c.ClockPoints.Add((t, clockNow));
                        c.ClockPoints.Add((Math.Max(expired ? releaseAt!.Value + clockNow : t + ReboundTime, c.ClockPoints[^1].T + 0.01), evClock));
                        clockNow = evClock;
                    }
                    releaseAt = null;
                    int r = Slot(e.Actor);
                    // Run 553 (MV1): the bounce comes from the shot: the further out it was taken, the longer it
                    // comes off, and to the far side of the rim from the shooter.
                    double dd = Math.Clamp(2.5 + 0.17 * shotFrom.DistanceTo(rim), 3, 7);
                    // Run 566: off a free throw, the men on the lane may go once it has left his hands; the shooter and everybody else only when it
                    // touches the rim. One the shooter gets himself comes a long way back.
                    bool offLine = i > 0 && ev[i - 1].Kind == PlayKind.FreeThrow;
                    double Leaves(int k, double usual) => !offLine ? usual : onLane.Contains(k) ? t - (FreeThrowTime - FreeThrowHold) + 0.15 : t + 0.05;
                    if (offLine && r >= 0 && !onLane.Contains(r)) dd = 9;
                    double jj = Math.Clamp((25 - shotFrom.Y) * 0.3, -6, 6);
                    var at = new Spot(bx + o * dd, 25 + jj).Clamp();
                    // Run 285 (V3): the ball comes off towards the side the rebounder is on (it could land 15 ft from him
                    // with 0.9 s to get there), and he goes for it as the shot comes down.
                    if (r >= 0 && cur[r].DistanceTo(rim) > 1) at = Toward(rim, new Spot(cur[r].X, cur[r].Y + jj * 0.3), dd);
                    if (r >= 0) Go(r, Leaves(r, t - 1.0), t + 0.45, at);
                    // Everyone else crashes or retreats a little. M3: the offence's glass lever decides how many crash
                    // (high: the wings and bigs go to the rim) or sprint back (low: all but the bigs head for half court).
                    // Run 284 (V2, #1362): graded by the lever: how many of the offence go (the bigs first), from none at
                    // 30 or less to all four at 70 or more; the point guard stays back as the safety unless they all go.
                    int crashers = Crashers(glass);
                    var crashing = Enumerable.Range(offBase, 5).Where(k => k != r).OrderByDescending(k => k).Take(crashers).ToHashSet();
                    for (int k = offBase; k < offBase + 5; k++)
                    {
                        if (k == r) continue;
                        if (crashing.Contains(k)) Drift(k, Leaves(k, t - 0.4), t + ReboundTime, Spot.Lerp(cur[k], rim, 0.5));
                        else if (glass <= 30 && k % 5 <= 2) Drift(k, Leaves(k, t - 0.4), t + ReboundTime, new Spot(47 + o * 4, cur[k].Y));
                        else if (k == offBase && crashers < 4 && cur[k].DistanceTo(rim) > 15) Drift(k, Leaves(k, t - 0.4), t + ReboundTime, new Spot(bx + o * 30, 25 + (cur[k].Y - 25) * 0.5));
                        else if (offLine && !onLane.Contains(k)) Drift(k, t + 0.05, t + ReboundTime, cur[k]);   // run 566: he isn't going for it, so he stays out of the way
                        else Drift(k, Leaves(k, t - 0.4), t + ReboundTime, Spot.Lerp(cur[k], rim, 0.15));
                    }
                    // Run 285 (V3): the defence boxes out: each man on a crasher steps between him and the rim (in a zone,
                    // the nearest free man takes him); the rest sink to the paint.
                    bool zoneBox = Engine.Tactics.IsZone(scheme) && scheme != DefensiveScheme.MatchUpZone;
                    var free = Enumerable.Range(defBase, 5).Where(d => d != r).ToList();
                    int boxed = 0;
                    foreach (var m in Enumerable.Range(offBase, 5).Where(m => m != r && cur[m].DistanceTo(rim) < 16).OrderBy(m => cur[m].DistanceTo(rim)).ThenBy(m => m))
                    {
                        int d = zoneBox || offLine ? free.OrderBy(x => cur[x].DistanceTo(cur[m])).ThenBy(x => x).FirstOrDefault(-1) : DefOf(m);
                        if (d < 0 || !free.Contains(d)) continue;
                        free.Remove(d);
                        // He meets the crasher on his way in (about where he'll be as the ball comes down) and holds him there.
                        // Review (run 285): a body's width inside where the crasher ends up (the line to the rim).
                        var meetAt = cur[m];
                        Drift(d, Leaves(d, t - 0.9), t + ReboundTime * 0.8, Toward(rim, meetAt, Math.Max(2.5, meetAt.DistanceTo(rim) - 2.8)), Motion.HardRun);
                        boxed++;
                    }
                    foreach (var d in free) if (offLine || cur[d].DistanceTo(rim) > 10) Drift(d, Leaves(d, t - 0.4), t + ReboundTime, Spot.Lerp(cur[d], rim, 0.15));
                    if (boxed > 0) Act(t, "box-out", -1);
                    Act(t, "crashers:" + crashers, -1);
                    if (glass >= 70) Act(t, "crash", -1); else if (glass <= 30) Act(t, "retreat", -1);
                    // Run 295 (A2): an airball's rebound comes up off the floor where it landed.
                    c.Ball.Add(new BallSegment(t, t + 0.5, BallMode.Loose, -1, -1, landed ?? rim, at, landed != null ? 0.6 : 1.2));
                    landed = null;
                    // K93: nobody has to have it once the horn has gone (he may be half the floor away from it).
                    if (r >= 0 && !expired) c.Ball.Add(new BallSegment(t + 0.5, t + ReboundTime, BallMode.Held, r, -1, default, default, 0));
                    bool off = e.Kind == PlayKind.OffensiveRebound;
                    if (!expired) c.Lines.Add(new(t + 0.4, off ? $"Offensive board, {N(e.Actor)}!" : Vary(input.Index, $"{N(e.Actor)} secures the rebound for {(e.Home ? input.HomeName : input.AwayName)}", $"{N(e.Actor)} pulls it down", $"Rebound, {N(e.Actor)}"), off && CrunchCalls.LateBoard(input, e)));   // K90 (run 528): a routine board isn't a big call
                    c.Moments.Add((t + 0.4, e));
                    t += ReboundTime;
                    if (off) { firstChance = false; handler = r >= 0 ? r : handler; if (!expired) c.Ball.Add(new BallSegment(t, t + 0.01, BallMode.Held, handler, -1, default, default, 0)); }
                    else
                    {
                        // The outlet: the rebounder looks for the point guard.
                        int pg = defBase;
                        // K25's leftover (run 186): a rebound at the horn has no outlet; the period's end is the next line.
                        bool horn = i + 1 < ev.Count && ev[i + 1].Kind == PlayKind.PeriodEnd;
                        if (r >= 0 && r != pg && !horn)
                        {
                            // Run 285 (V3): the point guard comes back for it at a run and the outlet goes when he's there
                            // (it was 0.9 s from anywhere); a long way off, he meets it part of the way.
                            var outlet = new Spot(bx + o * 18, cur[r].Y < 25 ? 12 : 38);
                            // Run 292 (B3, the push): the rebounder lands, turns and throws it (he held it up to 1.3 s
                            // while the guard came back), and the guard takes it on the move: a lead pass to where he
                            // will be, which he catches running up the floor (his next move carries straight on).
                            double throwAt = t + OutletHold;
                            // Review (run 292): a long outlet flies longer (about 60 ft/s), never a 90 ft/s laser.
                            double flight = Math.Clamp(cur[r].DistanceTo(outlet) / 60, 0.45, 0.8);
                            double wnd = throwAt + flight - (t - 0.5);
                            double reach = cur[pg].DistanceTo(outlet) / 20 + 0.5;
                            if (reach > wnd) outlet = Toward(cur[pg], outlet, Math.Max(0, (wnd - 0.5) * 20));
                            // He meets it already turned: the catch is a step up the floor from where he came back to,
                            // and (review, run 292) at least 10 ft from where he stood, so he is running when it arrives
                            // (a guard already near the spot walked onto it and caught it standing).
                            outlet = new Spot(outlet.X + o * 2.5, outlet.Y);
                            if (cur[pg].DistanceTo(outlet) < 10) outlet = new Spot(cur[pg].X + o * 10, cur[pg].Y + (outlet.Y - cur[pg].Y) * 0.5).Clamp();
                            Go(pg, t - 0.5, throwAt + flight, outlet);
                            c.Ball.Add(new BallSegment(t, throwAt, BallMode.Held, r, -1, default, default, 0));
                            c.Ball.Add(new BallSegment(throwAt, throwAt + flight, BallMode.Pass, r, pg, default, default, 0.25));
                            c.Lines.Add(new(throwAt + 0.1, Vary(input.Index, $"Outlet to {N(players[pg])}", $"{N(players[r])} finds {N(players[pg])} on the outlet", $"{N(players[pg])} takes the outlet"), false));
                            t = throwAt + flight;
                            pushOn.Add(pg);
                        }
                        // Run 292 (B3): a guard who rebounds it himself pushes it up the floor (he stood under the rim).
                        else if (r >= 0 && r == pg && !horn) pushOn.Add(r);
                        c.Next = PossessionStart.AfterStop;
                    }
                    break;
                }
                case PlayKind.Foul:
                {
                    // A foul inside a free-throw trip (a lane violation is not modelled): just the whistle.
                    c.Lines.Add(new(t, $"Foul on {N(e.Actor)}", false));
                    c.Moments.Add((t, e));
                    t += 0.6;
                    break;
                }
                case PlayKind.FreeThrow:
                {
                    releaseAt = null;
                    int sh = Slot(e.Actor);
                    if (!inFreeThrows)
                    {
                        inFreeThrows = true;
                        if (clockNow - evClock > 0.05) { c.ClockPoints.Add((t, evClock)); clockNow = evClock; }
                        double wait = LineUp(i, sh, evClock);
                        // Review: a college bonus trip may be a one-and-one, whose length would tell the result before the shot:
                        // only the first shot is counted on there.
                        int shots = input.Periods == 2 ? 1 : ev.Skip(i).TakeWhile(x => x.Kind == PlayKind.FreeThrow && x.Actor == e.Actor).Count();
                        c.Lines.Add(new(t, CrunchCalls.ToTheLine(input, e, N(e.Actor), shots) ?? $"{N(e.Actor)} goes to the line", CrunchCalls.On(input, e)));
                        Act(t, "line-up", sh);
                        if (sh >= 0) c.Ball.Add(new BallSegment(t, t + wait, BallMode.Held, sh, -1, default, default, 0));
                        t += wait;
                    }
                    if (sh >= 0) c.Ball.Add(new BallSegment(t, t + FreeThrowHold, BallMode.Held, sh, -1, default, default, 0));
                    c.Ball.Add(new BallSegment(t + FreeThrowHold, t + FreeThrowTime, BallMode.Shot, sh, -1, S(15, 25), rim, 3.5, FreeThrow: true));
                    t += FreeThrowTime;
                    c.Moments.Add((t, e));
                    if (e.Made) { c.Scores.Add((t, e.HomeScore, e.AwayScore)); c.Bursts.Add(new Burst(t, rim, true)); }
                    bool more = i + 1 < ev.Count && ev[i + 1].Kind == PlayKind.FreeThrow && ev[i + 1].Actor == e.Actor;
                    c.Lines.Add(new(t, e.Made ? (more ? $"{N(e.Actor)} makes the first" : $"{N(e.Actor)} knocks it down. {ScoreLine(input, e.HomeScore, e.AwayScore)}") : $"{N(e.Actor)} misses from the line{(CrunchCalls.On(input, e) ? $". {ScoreLine(input, e.HomeScore, e.AwayScore)}" : "")}", CrunchCalls.On(input, e)));
                    if (!more)
                    {
                        inFreeThrows = false;
                        if (!e.Made) rimAt = t;   // D91 C: the clock starts as it comes off the rim
                        if (e.Made) { c.Next = PossessionStart.AfterMake; c.Ball.Add(new BallSegment(t, t + 0.5, BallMode.Loose, -1, -1, rim, new Spot(bx + o * 2, 25), 0.3)); }
                        // Run 303 (B): a missed last free throw nobody rebounds goes out of bounds.
                        else if (i == ev.Count - 1) OutOfPlay(t, rim);
                    }
                    break;
                }
                case PlayKind.PeriodEnd:
                {
                    // K25 (run 174): the last shot's result stays up before the horn's line (the bar shows one line at a time).
                    // D91 C (run 412): a shot whose flight ran the clock out reaches 0 as the ball gets there, not after the hold.
                    if (releaseAt is { } relEnd && run > 0.01 && clockNow > 0 && relEnd + clockNow < t - 0.01)
                        c.ClockPoints.Add((Math.Max(relEnd + clockNow, c.ClockPoints[^1].T + 0.01), 0));
                    if (c.Lines.Count > 0 && c.Lines.Max(l => l.T) > t - ResultHold) t = c.Lines.Max(l => l.T) + ResultHold;
                    c.ClockPoints.Add((Math.Max(t, c.ClockPoints[^1].T), 0));
                    c.HornAt = c.ClockPoints.First(p => p.Clock <= 1e-6).T;   // K93: the horn, as the clock gets there
                    clockNow = 0;
                    string name = PeriodName(e.Period, input.Periods);
                    c.Lines.Add(new(t, $"That's the end of {name}: {input.AwayName} {e.AwayScore}, {input.HomeName} {e.HomeScore}", true));
                    c.Moments.Add((t, e));
                    c.Length = t;   // review (run 148): Sample clamps to Length, so set it before reading where the ball is
                    // Review (run 283): if someone holds it at the horn, it leaves from his drawn hand (the paths are baked later).
                    int hornHolder = c.Ball.Count == 0 ? -1 : c.Ball[^1] is { Mode: BallMode.Held } hh ? hh.Holder
                        : c.Ball[^1] is { Mode: BallMode.Pass, To: >= 0 } hp && hp.T1 <= t + 0.01 ? hp.To : -1;
                    c.Ball.Add(new BallSegment(t, t + PeriodEndTime, BallMode.Loose, hornHolder, -1, BallAt(c, t), new Spot(47, 25), 0.2));
                    // M2: both fives head for their benches, in front of the scorer's table.
                    for (int k = 0; k < 10; k++) Drift(k, t, t + PeriodEndTime, input.ByBench(BenchSpot(k)));
                    Act(t, "to-bench", -1);
                    t += PeriodEndTime;
                    c.Next = PossessionStart.PeriodStart;
                    break;
                }
            }
        }
        // Run 379: a trip that ends on a steal (the next one's break is likelier).
        c.EndedOnSteal = c.Next == PossessionStart.AfterStop && ev.Count > 0 && ev.LastOrDefault(e => e.Kind != PlayKind.PeriodEnd)?.Kind == PlayKind.Steal;
        // K25: who has the ball as the possession ends (the next push starts with him).
        c.EndHolder = c.Ball.Count == 0 ? null
            : c.Ball[^1] is { Mode: BallMode.Pass, To: >= 0 } pass ? players[pass.To]
            : c.Ball[^1] is { Mode: BallMode.Held, Holder: >= 0 } held ? players[held.Holder] : null;
        // D91 C (run 412): a make's flight (or a miss that went out of bounds) ran the clock past the last play: it runs on
        // from the release at the clock's own rate to where the engine left it.
        if (c.ClockPoints.Count > 1 && c.ClockPoints[^1].Clock > input.EndClock + 0.01 && c.Next != PossessionStart.PeriodStart)
        {
            double lastT = c.ClockPoints[^1].T, left = c.ClockPoints[^1].Clock - input.EndClock;
            // Review (run 412): after a missed free throw that went out, the clock stood through the line and starts off the rim.
            if (releaseAt == null && rimAt is { } rim0 && rim0 > lastT + 0.01) { c.ClockPoints.Add((rim0, c.ClockPoints[^1].Clock)); lastT = rim0; }
            double at = Math.Max(releaseAt is { } rel ? rel + left : rimAt is { } rim1 ? rim1 + left : t, lastT + 0.01);
            c.ClockPoints.Add((at, input.EndClock));
            t = Math.Max(t, at);
        }
        // If nothing happened on the floor (the clock ran out), let the clock run anyway.
        // Review (run 414): a sub and an inbound before it hold the clock at two points; any number of holds counts.
        if (c.ClockPoints.Count == 1 || (lead > 0 && c.ClockPoints.All(p => p.Clock == input.StartClock) && c.ClockPoints[^1].T == lead)) { c.ClockPoints.Add((Math.Max(t, D + lead), input.EndClock)); t = Math.Max(t, D + lead); }
        // Run 290 (Danny's Dec 2 note, B1: "change of possession there is an odd pause"): when the ball changes hands,
        // everyone turns and runs the other way as it happens, instead of standing through the epilogue and starting
        // the next trip from a stand. The side that lost it gets back (a pressing side after a make picks up instead);
        // the side that won it fills its lanes, and after a make its nearest man heads for the baseline to take it out.
        // The moves end after the possession does, so they are mid-run at the seam and the next trip carries them on.
        if (c.Next is PossessionStart.AfterStop or PossessionStart.AfterMake && !ev.Any(e => e.Kind == PlayKind.PeriodEnd))
        {
            double far = o;   // towards the other end of the floor (o points from this basket out to midcourt)
            double runTo = t + Epilogue + 1.4;
            // Run 557 (MV3): from the moment it happened (the ball secured, stolen or through the net), not once the outlet has been thrown, and each man at
            // his own speed: getting back is a sprint, how hard says his work rate.
            double turnAt = c.Moments.Where(m => m.E.Kind is PlayKind.Steal or PlayKind.DefensiveRebound || m.E.Made).Select(m => m.T + 0.1).DefaultIfEmpty(t).Last();
            bool made = c.Next == PossessionStart.AfterMake, turned = false;
            bool pressBack = made && (homeOff ? input.HomePress : input.AwayPress);
            var baseline = new Spot(bx > 47 ? 92.5 : 1.5, 22);
            int taker = made ? Enumerable.Range(defBase, 5).OrderBy(s => cur[s].DistanceTo(baseline)).ThenBy(s => s).First() : -1;
            for (int k = 0; k < 10; k++)
            {
                if (c.Tracks[k][^1].T > t + 0.05) continue;   // already on a move
                bool wonIt = k / 5 == defBase / 5;
                Spot to;
                // Run 292 (B3, the push): the man with the ball after a stop (the outlet's catcher, the stealer) runs
                // straight on up the floor at a push's speed, without stopping where he caught it; a slow side jogs.
                if (wonIt && pushOn.Contains(k) && !made)
                {
                    bool slowSide = Math.Clamp(((homeOff ? input.AwayPace : input.HomePace) + Engine.Tactics.PaceShift(homeOff ? input.AwaySystem : input.HomeSystem) - 99) / 15, -1, 1) <= -SlowPace;
                    to = new Spot(cur[k].X + far * (slowSide ? 14 : 30), 25 + (cur[k].Y - 25) * 0.6);
                    // Review (run 292): the next key within Motion.Through of his catch, so Motion runs through it
                    // (a key 2.2 s on let him brake to a stand on the catch spot first).
                    double lastT = c.Tracks[k][^1].T;
                    c.CarryKeys.Add((k, lastT));
                    Go(k, lastT, Math.Min(runTo, lastT + Motion.Through - 0.1), to.Clamp(), hard: false);
                    turned = true;
                    continue;
                }
                if (wonIt && k == taker) to = Toward(cur[k], baseline, Math.Min(cur[k].DistanceTo(baseline), 12));
                else if (wonIt) to = new Spot(cur[k].X + far * (made ? 9 : 15), 25 + (cur[k].Y - 25) * (made ? 0.9 : 1.15));
                else if (pressBack) to = new Spot(cur[k].X + far * 4, cur[k].Y);
                else to = new Spot(cur[k].X + far * (made ? 18 : 24) * (1 + 0.25 * HalfCourt.Of(players[k], Attr.WorkRate, Attr.Speed)), 25 + (cur[k].Y - 25) * 0.7);
                Go(k, Math.Max(turnAt, Math.Min(t, c.Tracks[k][^1].T)), runTo, to.Clamp(), hard: false, cap: UpFloor.Lane(players[k]));
                turned = true;
            }
            if (turned) Act(t, "turn", -1);
        }
        t += Epilogue;
        // Everybody turns for the other end as the possession ends (the next one moves them).
        c.Length = t;
        if (input.LateAndClose) c.Key = true;
        // M5: a possession that opens with a call (a run, a lead change, a milestone) is watched at Key moments too.
        if (input.Calls.Count > 0) c.Key = true;
        // Run 553 (MV1): the defence reacts to where the men really are, so their runs are worked out first.
        if (plays.Count > 0) c.Bake();
        // Run 285 (V3): the defence's keys through the bring-up and the sets, from where the play actually is.
        Guarding();
        Trap();
        // K25's leftover (run 237): the commentary hears the crowd, from the same moments and rules as its sounds.
        CrowdCalls.AddLines(c);
        // Run 283: the markers run the keys at believable speeds, keeping their spacing.
        c.Bake();
        foreach (var (n, at, shooter, room, closer) in closeouts)
        {
            var spot = c.PositionOf(shooter, at);
            int near = Enumerable.Range(defBase, 5).OrderBy(d => c.PositionOf(d, at).DistanceTo(spot)).ThenBy(d => d).First();
            double off = c.PositionOf(near, at).DistanceTo(spot) - room;
            c.Short = Math.Max(c.Short, off);
            if (off > ShortOf && near != closer) c.Nearer[n] = near;
        }
        // Run 566: is everybody set as the free throw goes up?
        for (int n = 0; n < lineUps.Count; n++)
        {
            var (whistled, up2, at) = lineUps[n];
            double late = Enumerable.Range(0, 10).Max(k => c.PositionOf(k, up2 - SetBefore).DistanceTo(at[k]));
            bool moves = Enumerable.Range(0, 10).Any(k => c.PositionOf(k, up2 - 0.15).DistanceTo(c.PositionOf(k, up2)) > 0.1);
            if (late > 0.5 || moves) c.LateToTheLine[n] = new(0.2, 0, Enumerable.Range(0, 10).Select(k => c.PositionOf(k, SetsOff(k, whistled))).ToArray());
        }
        c.LayBall();
        // The commentary reads in time order (the set's lines are written before the passes', at earlier times).
        var sorted = c.Lines.OrderBy(l => l.T).ToList();
        c.Lines.Clear(); c.Lines.AddRange(sorted);
        return c;

        // Run 557 (MV3): the trap against a press is marked and said only when the second man is there as the ball reaches it.
        void Trap()
        {
            if (trapper < 0 || up is not { ReleaseAt: >= 0 } u) return;
            c.Bake();
            double near = Enumerable.Range(-2, 6).Select(k => u.ReleaseAt + 0.1 * k).Min(at => c.PositionOf(defBase + trapper, at).DistanceTo(c.PositionOf(offBase + u.Carrier, at)));
            if (near > TrapReach) return;
            Act(u.ReleaseAt, "trap", defBase + trapper);
            string who = N(players[offBase + u.Carrier]), out1 = u.Release < 0 ? "" : N(players[offBase + u.Release]);
            if (u.ReleaseAt > c.Lines.Where(l => l.T <= u.ReleaseAt).Select(l => l.T).DefaultIfEmpty(0).Max() + 1.8)
                c.Lines.Add(new(u.ReleaseAt + 0.2, u.Release >= 0 ? Vary(input.Index, $"Trapped, {who} finds {out1} in the middle", $"{N(players[defBase + trapper])} jumps him, out to {out1}")
                    : Vary(input.Index, $"{who} splits the trap", $"{who} dribbles through two of them"), false));
        }

        // Run 557 (MV3): how the ball comes up the floor: a break, against a press, holding for the period's last shot, or a walk.
        UpFloor PlanUp()
        {
            var spots = OffSpots();
            var e = firstBall!;
            double ends = lead + D + ExtraBefore(c);
            // A period's last trip, with the shot clock off: they hold it and go late (not a side more than a basket down at the end of the game).
            bool lastOne = e.Kind == PlayKind.Shot && e.Clock < 4 && input.StartClock <= input.ShotClock.Full + 2 && EndsThePeriod(ev, firstAt) && (e.Period < input.Periods || offMargin >= -2);
            bool press = homeOff ? input.AwayPress : input.HomePress;
            var kind = runs ? UpFloor.Kind.Break : lastOne && D > HoldFrom ? UpFloor.Kind.Hold : press && !stopped && !Front(cur[handler]) ? UpFloor.Kind.Press : UpFloor.Kind.Walk;
            bool screened = called == CalledPlay.BallScreen && calledMan != offBase;   // run 547: the man it is for starts up top
            var at = five.Select(m => cur[m]).ToArray();
            var ask = Asks(e, handler, ShooterOf(e, handler), AssisterOf(e), t, ends, m => at[m - offBase]);
            Spot In(Spot p) => new((p.X - bx) * o, p.Y);
            var mine = spots.Select(In).ToArray();
            // (A period's first line, and the notes before it, get their own beat.)
            double early = input.How == PossessionStart.PeriodStart ? Math.Max(lead + Math.Min(4, D * 0.3), lead + NoteTime * (said.Count + 1)) : stopped ? t + Math.Min(3, D * 0.25) : input.How == PossessionStart.DeadBall ? lead + Math.Min(7, D * 0.4) : 0;
            return UpFloor.Plan(ask, new UpFloor.Trip(kind, mine, screened ? mine[0] : new Spot(26, 25), Math.Max(t + 0.8, ends - Math.Clamp((called != null ? 0.5 : 0.3) * D, runs ? 2.2 : 1.5, called != null ? 6 : 4)), early, paceK,
                kind == UpFloor.Kind.Hold ? ends - HoldGo : -1, hurried || called != null ? 4 : input.How != PossessionStart.AfterStop || stopped ? 0 : input.AfterSteal ? 6 : 3.5, called != null || input.How != PossessionStart.AfterStop || stopped, press && aggression >= 45, five.Select(m => c.TopSpeed[m] / Motion.Run).ToArray()));
        }

        // Run 555 (MV2): the plan of a half-court play: the action called, else another of its family there is time for, else no action.
        HalfCourt PlanTrip(HalfCourt.Ask ask, bool sets)
        {
            if (sets && action != "")
            {
                int man = calledMan >= 0 ? calledMan - offBase : -1;
                // (The one this side has just run comes last.)
                string? justRan = (homeOff ? input.HomeRan : input.AwayRan)?.LastOrDefault().Action;
                foreach (string a in called is CalledPlay.PostUp or CalledPlay.OffScreen ? new[] { action } : ActionsOf(set).OrderBy(a => a == action ? 0 : a == justRan ? 2 : 1).ToArray())
                {
                    // Horns is called with a big at each elbow, so not when they haven't got there (a push).
                    if (a == "pnr-horns" && new[] { 19.0, 31.0 }.Any(y => ask.At.Min(p => p.DistanceTo(new Spot(17, y))) > 5)) continue;
                    // A drive and kick straight from the break comes off an early drag screen instead.
                    HalfCourt? p = a == "drive-kick" && !transition ? DriveKick.Plan(ask) : SetPlay.Plan(ask, a, drag: a == "drive-kick", man: man);
                    if (p == null) continue;
                    action = a; c.Variant = Math.Max(0, ActionsOf(set).ToList().IndexOf(a));
                    return p;
                }
            }
            return SetPlay.Plan(ask, null)!;
        }

        // How far behind the play defender k is at a moment: his own reading of it, and further while a screen or a move has him beaten.
        double Behind(int k, double at, HalfCourt p)
        {
            double late = HalfCourt.Late(players[defBase + k]);
            int man = GuardAt(at)[k];
            if (p is DriveKick && man == p.Driver)
                late += (0.12 + 0.3 * Math.Max(0, p.Beat)) * Math.Clamp((at - p.DriveAt) / 0.5, 0, 1) * Math.Clamp((p.DriveEnd + 0.9 - at) / 0.6, 0, 1);
            if (p is SetPlay sp)
                late += sp.Held.Where(h => GuardAt(h.From)[k] == h.Man).Select(h => h.By * Math.Clamp((at - h.From) / 0.5, 0, 1) * Math.Clamp((h.To - at) / 0.6, 0, 1)).DefaultIfEmpty(0).Max();
            return late;
        }

        // Run 553 (MV1), run 555 (MV2): a planned play as keys (the plan is in the basket's own frame), with the defence's answer to it.
        // Returns when the engine's play happens.
        double RunPlay(HalfCourt d, PlayEvent e, int from, int target, int assister, double w0)
        {
            Spot F(Spot p) => new Spot(bx + o * p.X, p.Y).Clamp();
            int driver = offBase + d.Driver;
            var sp = d as SetPlay;
            plays.Add((w0, d));
            c.Play ??= d;
            if (d is DriveKick dk) c.Plan = dk;
            string? run = sp == null ? "drive-kick" : sp.Action;
            string who = N(players[sp != null && run != null ? offBase + sp.User : driver]);   // (the man it is run for; a set's driver is whoever made the last pass)
            if (run != null)
            {
                bool drag = sp != null && run == "drive-kick";
                c.SetAction = run; Act(w0, run, sp == null ? driver : offBase + sp.User);
                c.Call = PlayCalls.Name(run, drag);
                c.CallFrom = Math.Max(lead, w0 - CallLead); c.CallTo = Math.Max(d.DriveEnd, d.PlayAt - 1) + CallHold;
                if (set == OffensiveSystem.PaceAndSpace)
                {
                    Act(w0, "four-out", -1);
                    c.Lines.Add(new(w0 + 0.05, Vary(input.Index, $"{offName} spread the floor, four out", $"Four out for {offName}, {N(players[from])} up top",
                        $"{offName} space it out for {who}", $"{offName} spaced around {who}", $"Shooters in the corners for {offName}", $"{who} with room to work, four out"), false));
                }
                else if (run == "pnr-horns")
                    c.Lines.Add(new(w0 + 0.05, Vary(input.Index / 3, $"{offName} set up in horns, a big at each elbow", $"Horns for {offName}", $"{offName} go to horns, bigs at the elbows"), false));   // run 351: college systems now repeat
            }
            foreach (var mv in d.Moves)
            {
                int s = offBase + mv.Man;
                Go(s, mv.T0, mv.T1, F(mv.To), mv.Hard, mv.Cap);
                c.KeyQuick[(s, c.Tracks[s][^1].T)] = HalfCourt.FirstStep(players[s], mv.Burst);
            }
            if (sp != null)
            {
                foreach (var m in sp.Marks) Act(m.T, m.Tag, offBase + m.Man);
                foreach (var l in sp.Says) c.Lines.Add(new(l.T, Said(l.What, N(players[offBase + l.A]), l.B < 0 ? "" : N(players[offBase + l.B])), false));
                // The coach's play is for a man the engine didn't give the shot: said long enough before the pass to be read.
                if (called != null && run != null && e.Kind == PlayKind.Shot && target != calledMan)
                    c.Lines.Add(new(Math.Max(w0 + 0.5, d.DriveEnd - 1.0), Vary(input.Index / 2, $"{N(players[calledMan])} is covered", $"Nothing there for {N(players[calledMan])}", $"{defName} are ready for {N(players[calledMan])}"), false));
            }
            // The ball: held between the passes.
            int has = from;
            double lastPass = -1, flight = 0;
            for (int x = 0; x < d.Passes.Count; x++)
            {
                var pass = d.Passes[x];
                int to = offBase + pass.To;
                bool last = x == d.Passes.Count - 1;
                if (pass.T > LastEnd(c)) c.Ball.Add(new BallSegment(LastEnd(c), pass.T, BallMode.Held, has, -1, default, default, 0));
                if (d.End == HalfCourt.Finish.PickedOff && last)
                {
                    // The thief steps into the lane.
                    int st = Slot(e.Actor);
                    var mid = Spot.Lerp(F(d.Deep), cur[to], 0.55);
                    if (st >= 0) { Go(st, pass.T - 0.6, d.PlayAt, mid); locks.Add((st, pass.T - 0.6, double.MaxValue)); }
                    c.Ball.Add(new BallSegment(pass.T, d.PlayAt, BallMode.Pass, has, st, cur[has], mid, 0.1));
                    break;
                }
                c.Ball.Add(new BallSegment(pass.T, pass.T + pass.Fly, BallMode.Pass, has, to, default, default, 0.25));
                bool off = pass.T >= d.DriveEnd - 1e-6 && (sp == null || sp.Drove);
                if (last && assister == has && to == target) c.Lines.Add(new(pass.T, $"{N(players[has])} finds {N(players[to])} {Where(e.Zone)}", false));
                else if (off && d.End is HalfCourt.Finish.Dump or HalfCourt.Finish.Cut) c.Lines.Add(new(pass.T, Vary(input.Index / 2, $"{N(players[has])} drops it off to {N(players[to])}", $"{N(players[has])} slips it to {N(players[to])} inside"), false));
                else if (off) c.Lines.Add(new(pass.T, Vary(input.Index / 2, $"{N(players[has])} kicks it out to {N(players[to])}", $"Out to {N(players[to])}"), false));
                else if (PassCall(passesSaid++, input.Index, N(players[has]), N(players[to]), offName) is { } call) c.Lines.Add(new(pass.T, call, false));
                has = to; lastPass = pass.T; flight = pass.Fly;
                if (off) Act(pass.T, "kick", to);
            }
            if (sp == null)
            {
                Act(d.DriveAt, "drive", driver);
                c.Lines.Add(new(d.DriveAt, d.End == HalfCourt.Finish.Own
                    ? Vary(input.Index / 2, $"{who} drives to the basket", $"{who} puts it on the floor and goes", $"{who} gets downhill")
                    : Vary(input.Index / 2, $"{who} attacks the gap", $"{who} beats his man off the dribble", $"{who} looks to get to the rim"), false));
            }
            // How the defence plays the ball screen: the big drops back, or they switch, or he shows and gets back.
            if (sp?.Screen is { } bs)
            {
                int dS = DefOf(offBase + bs.Screener), dH = DefOf(offBase + bs.User);
                var round = F(bs.Round);
                if (scheme == DefensiveScheme.Drop)
                {
                    Go(dS, bs.T - 0.6, bs.T + 0.3, S(11, 25 + (round.Y - 25) * 0.4));
                    locks.Add((dS, bs.T - 0.6, bs.T + 0.5));
                    Act(bs.T, "drop", dS);
                    c.Lines.Add(new(bs.T + 0.05, $"{N(players[dS])} drops back into the paint", false));
                }
                else if (scheme == DefensiveScheme.SwitchEverything)
                {
                    int a = dS - defBase, b = dH - defBase;
                    (guard[a], guard[b]) = (guard[b], guard[a]);
                    guardLog.Add((bs.T + SwitchAfter, (int[])guard.Clone()));
                    Act(bs.T + SwitchAfter, "switch", dS);
                    c.Lines.Add(new(bs.T + SwitchAfter, $"{defName} switch it: {N(players[dS])} picks up {N(players[offBase + bs.User])}", false));
                }
                else if (scheme == DefensiveScheme.Man)
                {
                    Go(dS, bs.T - 0.2, bs.T + 0.55, Toward(round, rim, 4.5));
                    locks.Add((dS, bs.T - 0.2, bs.T + 0.7));
                    Act(bs.T, "hedge", dS);
                }
            }
            double playAt = d.PlayAt;
            var shot = e.Kind == PlayKind.Shot ? F(d.Shot) : cur[target];
            if (e.Kind == PlayKind.Shot)
            {
                // The shot waits for its shooter: when he is really there, by the run he is drawn with (the clock keeps time).
                c.Bake();
                double there = playAt;
                // Review (run 553): on his spot and set, for a jumper (they went up at a run, some of them from inside the line).
                bool Set(double at) => c.PositionOf(target, at).DistanceTo(shot) <= (e.Zone == ShotZone.Rim ? 1.2 : 0.6)
                    && (e.Zone == ShotZone.Rim || c.VelocityOf(target, at) is var v && v.X * v.X + v.Y * v.Y < 9);
                // (Run 559: and still there a moment later: a man stepping back stands still for an instant as he turns.)
                while (there < playAt + 4 && !(Set(there) && (e.Zone == ShotZone.Rim || Set(there + 0.15)))) there += Motion.Step;
                playAt = there;
                c.Unbake();
            }
            // His spot is a key up to the release (H453).
            if (e.Kind == PlayKind.Shot && c.Tracks[target] is { } sk && sk[^1].T < playAt - 0.1)
            {
                sk.Add((playAt - 0.05, shot)); c.HardKeys.Add((target, sk.Count - 1));
                c.KeyCaps[(target, sk[^1].T)] = HalfCourt.Burst(players[target]);
            }

            // The defence. The man on the driver trails him; one man steps in; the engine's own defender gets to the shot, as close as the
            // engine says he was.
            var locked = new HashSet<int>();
            bool zone = Engine.Tactics.IsZone(scheme) && scheme != DefensiveScheme.MatchUpZone;
            double open = HalfCourt.Openness(e), asked = -1;
            int own = DefOf(driver);
            int by = Slot(e.Defender); if (by < defBase || by >= defBase + 5) by = -1;
            if (e.Kind == PlayKind.Shot && target != driver)
            {
                bool close = e.Zone == ShotZone.Rim, driven = sp == null || sp.Drove;
                // Where each defender will be as the ball is kicked: in his part of the zone, or by his man.
                bool matchUp = scheme == DefensiveScheme.MatchUpZone;
                Spot Then(int s)
                {
                    var man = c.PositionOf(offBase + guard[s - defBase], d.DriveEnd);
                    return zone ? ZoneSpot(s - defBase, F(d.Deep), scheme == DefensiveScheme.Zone23, null)
                        : matchUp ? Spot.Lerp(ZoneSpot(AreaOf(guard[s - defBase], F(d.Deep), m => c.PositionOf(m, d.DriveEnd)), F(d.Deep), true, null), man, 0.5) : man;
                }
                int his = zone || matchUp ? Enumerable.Range(defBase, 5).Where(s => s != own).OrderBy(s => Then(s).DistanceTo(shot)).ThenBy(s => s).First() : DefOf(target);
                double room = close ? 1.9 + 2.6 * open : Math.Max(2.4, 3.1 + 5.8 * open + (CloseoutShort(aggression) - CloseoutShort(50)) * 0.8);
                // The engine's own defender takes the shot if he is near enough to get there; else the man who is (review: he was sent from
                // across the floor and the shooter was left alone).
                int closer = by >= 0 && by != own && (by == his || Then(by).DistanceTo(shot) < room + 4) ? by : his;
                if (closers != null && closers.TryGetValue(plays.Count, out int nearer) && nearer != own) closer = nearer;
                if (!close) { asked = room; closeouts.Add((plays.Count, playAt, target, room, closer)); }
                if (driven)
                {
                    // Who stops the ball: the shooter's man when the shot was open (that is why it was), else the lowest man free.
                    int help = open > 0.35 ? his : Enumerable.Range(defBase, 5).Where(s => s != own && s != closer).OrderBy(s => cur[offBase + guard[s - defBase]].DistanceTo(rim)).ThenBy(s => s).First();
                    var deep = F(d.Deep);
                    var stop = Toward(deep, rim, Math.Min(3.4, deep.DistanceTo(rim) * 0.5));
                    double see = HalfCourt.Late(players[help]), left = playAt - 0.05 - (d.DriveEnd + see);
                    // He goes only as far as he can still get back from in the time he has.
                    if (help == closer) { double can = room + 3.5 * Math.Max(0.3, left); if (stop.DistanceTo(shot) > can) stop = Toward(shot, stop, can); }
                    double hFrom = Math.Max(d.DriveAt, d.DriveEnd - 1.65) + see + 0.25;
                    locks.Add((help, hFrom, d.DriveEnd + see));
                    // He steps in, gets set and holds it until the ball goes (still running, he would fly past the shooter on the way back).
                    double sets = Math.Clamp(hFrom + cur[help].DistanceTo(stop) / 13 + 0.45, hFrom + 0.3, Math.Max(d.DriveEnd - 0.05, hFrom + 0.3));
                    Go(help, Math.Min(hFrom, c.Tracks[help][^1].T), sets, stop);
                    Go(help, sets, Math.Max(sets + 0.05, d.DriveEnd + see), stop);
                    Act(hFrom, "help", help);
                    locked.Add(help);
                }
                double leave = lastPass + HalfCourt.Late(players[closer]);
                if (close)
                {
                    var beside = Toward(shot, rim, Math.Min(1.2, shot.DistanceTo(rim) * 0.5));
                    Sprint(closer, leave, playAt - 0.02, beside with { Y = beside.Y + (cur[closer].Y < beside.Y ? -room : room) });
                    c.Contests.Add((closer, playAt - 0.3, playAt + 0.4));
                    Act(leave, "contest", closer);
                    locked.Add(closer);
                }
                else Meet(e, target, shot, assister, leave, lastPass + flight - leave, -1, w0, playAt, locked, closer, room);
            }
            else if (e.Kind == PlayKind.Shot)
                Meet(e, target, shot, assister, -1, 0, d.DriveAt, w0, playAt, locked, e.Zone == ShotZone.Rim ? own : by >= 0 ? by : own, e.Zone == ShotZone.Rim ? d.DriveAt < 0 ? 2.1 + 2.6 * open : -1 : 2.6 + 4.2 * open);
            else Meet(e, target, shot, assister, -1, 0, d.DriveAt, w0, playAt, locked);
            foreach (int s in locked) c.KeyQuick[(s, c.Tracks[s][^1].T)] = Math.Max(14, HalfCourt.FirstStep(players[s], true));
            // (Where the guarding pass leaves the others is where they go to the boards from: they ran back to where the trip began first.)
            for (int k = 0; k < 5; k++) if (!locked.Contains(defBase + k)) Shade(defBase + k, playAt - 0.3, playAt - 0.06, DefSpot(k, cur[target]));
            d.Room = asked;
            windows.Add((w0, playAt - 0.05, false));
            if (Engine.Tactics.IsZone(scheme)) Act(w0, "zone", -1);
            if (LastEnd(c) < playAt) c.Ball.Add(new BallSegment(LastEnd(c), playAt, BallMode.Held, has, -1, default, default, 0));
            return playAt;
        }

        // What the commentary says of an action (a: the man doing it, b: the other man in it).
        string Said(string what, string a, string b) => what switch
        {
            "ball" => Vary(input.Index / 2, $"{a} comes up to set the ball screen for {b}", $"{a} up to screen for {b}", $"{a} sets the screen for {b}", $"{b} calls {a} up for the screen"),
            "side" => Vary(input.Index / 2, $"{a} comes out to set a side ball screen for {b}", $"{a} sets a side screen for {b}"),
            "drag" => $"Early drag screen from {a}",
            "pop" => Vary(input.Index / 2, $"{a} pops out for the jumper", $"{a} pops to the arc", $"{a} flares out after the screen"),
            "roll" => Vary(input.Index / 2, $"{a} rolls hard to the rim", $"{a} dives to the basket", $"{a} slips to the rim", $"{a} rolls to the paint"),
            "down" => Vary(input.Index / 3, $"{a} comes off a down screen from {b}", $"{b} screens for {a}", $"{a} curls off {b}"),
            "through" => Vary(input.Index / 2, $"{a} cuts through the lane", $"{a} slashes through", $"Cut from {a}"),
            "backdoor" => Vary(input.Index / 2, $"{a} goes backdoor", $"Back cut from {a}", $"{a} beats his man backdoor"),
            "flare" => $"{a} sets a flare screen for {b}",
            "ucla" => Vary(input.Index / 2, $"{a} cuts off {b} at the high post", $"UCLA cut from {a}", $"{a} rubs off the high post to the rim"),
            "baseline" => Vary(input.Index / 2, $"{a} turns the corner on the baseline", $"{a} goes baseline", $"{a} drives the baseline"),
            "hammer" => $"{a} sets the hammer screen for {b}",
            "handoff" => Vary(input.Index / 2, $"{a} hands it off to {b}", $"Handoff, {a} to {b}, who curls into the middle"),
            "handoff-on" => Vary(input.Index / 2, $"{a} hands it off to {b}", $"Handoff, {a} to {b}, who turns the corner"),
            "clear" => action == "iso-top" ? $"{offName} clear out both sides for {a} up top" : action == "iso-elbow" ? $"{a} wants it at the elbow, {offName} clear out" : $"{offName} clear out for {a}",
            "post" => $"{a} posts up on the block",
            "high" => $"{a} flashes to the high post, high-low with {b}",
            "split" => $"{a} and {b} split the post",
            _ => Vary(input.Index / 2, $"{a} drives to the basket", $"{a} puts it on the floor and goes", $"{a} gets downhill"),
        };

        // Run 285 (V3, #1362): the shooter's (or fouler's) man meets the play; on a drive the help and the rotation.
        void Meet(PlayEvent e, int target, Spot shotSpot, int assister, double lastPass, double passTime, double driveAt, double setStart, double playAt, HashSet<int> locked, int closer = -1, double room = -1)
        {
            double agg = aggression / 100.0;
            bool zone = Engine.Tactics.IsZone(scheme) && scheme != DefensiveScheme.MatchUpZone;
            int Nearest(Spot p, int not = -1) => Enumerable.Range(defBase, 5).Where(d => d != not).OrderBy(d => cur[d].DistanceTo(p)).ThenBy(d => d).First();
            if (e.Kind == PlayKind.Foul)
            {
                int fo = Slot(e.Actor);
                if (fo < defBase || fo >= defBase + 5) return;
                double from = Math.Max(setStart + 0.3, playAt - 1.6);
                if (playAt - 0.2 - from < 0.4) return;
                Sprint(fo, from, playAt - 0.2, Toward(cur[target], rim, 2.8));
                Act(from, "on-ball", fo);
                locked.Add(fo);
                return;
            }
            if (e.Kind != PlayKind.Shot) return;
            int man = closer >= 0 ? closer : zone ? Nearest(shotSpot) : DefOf(target);
            // The gap he gives a shooter. Run 379 (#1677, SportVU: the nearest defender at a catch-and-shoot jumper is 6.0
            // ft, p25–p75 4.8–7.6): he pulls up 7.5 − 3.5 × aggression short (about 5.7 at 50; it was 3.6).
            double gap = room >= 0 ? room : CloseoutShort(aggression);
            // Review (run 285): any catch-and-shoot (a miss has no assister, but the ball still came to him).
            if (lastPass >= 0 && e.Zone != ShotZone.Rim)
            {
                // The closeout: he leaves as the ball is thrown and sprints at the catch, pulling up short of the shooter.
                double catchAt = lastPass + passTime;
                double arrive = Math.Min(playAt - 0.05, catchAt + 0.35);
                bool flies = aggression >= ChopBelow;
                Sprint(man, lastPass, arrive, Toward(shotSpot, rim, flies ? gap * 0.85 : gap));
                // Run 291 (B2): the last 6 ft are a chop (short, braking steps under control), with a hand up. An
                // aggressive defence (65+) flies at the shooter instead: tighter, and easier to drive past.
                if (!flies) c.ChopKeys.Add((man, c.Tracks[man].Count - 1));
                c.Contests.Add((man, Math.Max(lastPass, arrive - 0.5), playAt + 0.4));
                Act(lastPass, "closeout", man);
                locked.Add(man);
                return;
            }
            double go = driveAt >= 0 ? driveAt : Math.Max(setStart + 0.3, playAt - 1.5);
            if (playAt - go < 0.5) return;
            if (e.Zone == ShotZone.Rim && driveAt >= 0)
            {
                // Beaten off the dribble: he trails the driver; the help comes from the man nearest the rim, and the next
                // man rotates to the helper's man.
                Sprint(man, go, playAt - 0.1, Toward(shotSpot, rim, -3.2));
                locked.Add(man);
                if (playAt - go < SetPlay.HelpTime) return;
                int help = zone ? Nearest(rim, man)
                    : Enumerable.Range(defBase, 5).Where(d => d != man).OrderBy(d => cur[offBase + guard[d - defBase]].DistanceTo(rim)).ThenBy(d => d).First();
                double hFrom = go + 0.2 * (playAt - go);
                // He meets the driver at the rim, a step to his own side.
                var mid = Spot.Lerp(shotSpot, rim, 0.5);
                double px = -(rim.Y - shotSpot.Y), py = rim.X - shotSpot.X, pl = Math.Max(1e-6, Math.Sqrt(px * px + py * py));
                if ((cur[help].X - mid.X) * px + (cur[help].Y - mid.Y) * py < 0) { px = -px; py = -py; }
                var meet = pl < 0.5 ? new Spot(mid.X, mid.Y + (cur[help].Y >= mid.Y ? 3 : -3)).Clamp() : new Spot(mid.X + px / pl * 3, mid.Y + py / pl * 3).Clamp();
                Sprint(help, hFrom, playAt - 0.1, meet);
                locked.Add(help);
                Act(hFrom, "help", help);
                if (!zone)
                {
                    int hm = offBase + guard[help - defBase];
                    int rot = Enumerable.Range(defBase, 5).Where(d => d != man && d != help).OrderBy(d => cur[d].DistanceTo(cur[hm])).ThenBy(d => d).First();
                    Sprint(rot, hFrom + 0.2, playAt, Spot.Lerp(cur[hm], rim, 0.3));
                    locked.Add(rot);
                    Act(hFrom + 0.2, "rotate", rot);
                }
                if (playAt - go >= 1.8)
                    c.Lines.Add(new(hFrom + 0.1, Vary(input.Index / 2, $"{N(players[help])} steps over to help", $"Help from {N(players[help])}", $"{N(players[help])} comes across to meet him"), false));
                return;
            }
            // A pull-up: his man stays with him and contests.
            Sprint(man, go, playAt - 0.05, Toward(shotSpot, rim, gap * 0.9));
            c.Contests.Add((man, Math.Max(go, playAt - 0.5), playAt + 0.4));
            Act(go, "contest", man);
            locked.Add(man);
        }

        // Run 285 (V3): where the ball is at time `at` (in a hand, in the air between two hands, or loose), from the keys.
        Spot BallPos(double at)
        {
            BallSegment? seg = null;
            foreach (var b in c.Ball) if (at >= b.T0 && at < b.T1) { seg = b; break; }
            seg ??= c.Ball.LastOrDefault(b => b.T0 <= at);
            if (seg == null) return c.PositionOf(handler, at);
            double span = seg.T1 - seg.T0, u = span <= 1e-9 ? 1 : Math.Clamp((at - seg.T0) / span, 0, 1);
            if (seg.Mode == BallMode.Held && seg.Holder >= 0) return c.PositionOf(seg.Holder, at);
            if (seg.Mode == BallMode.Pass && seg.Holder >= 0 && seg.To >= 0) return Spot.Lerp(c.PositionOf(seg.Holder, seg.T0), c.PositionOf(seg.To, seg.T1), u);
            if (seg.Holder >= 0) return c.PositionOf(seg.Holder, Math.Min(at, seg.T0));
            return Spot.Lerp(seg.From, seg.Dest, u);
        }
        int[] GuardAt(double at) => guardLog.Last(g => g.T <= at + 1e-9).G;

        // Run 559 (MV4): a screen is a body. The man it is set on runs into it, stands on the screener's hip for as long as it holds him, then goes over it
        // (behind a man who can shoot) or under it, and catches up from there.
        Spot Screened(int k, double at, Spot to)
        {
            if (Engine.Tactics.IsZone(scheme) || PlayAt(at) is not SetPlay sp) return to;
            foreach (var pick in sp.Picks)
            {
                double u = at - pick.T, last = pick.For + ScreenRound + 0.2;
                if (u < -ScreenComes || u > last || GuardAt(pick.T)[k] != pick.Man || GuardAt(at)[k] != pick.Man) continue;
                var s = c.PositionOf(offBase + pick.Screener, at); var man = c.PositionOf(offBase + pick.Man, at);
                double before = pick.T - ScreenComes;
                var came = DefSpotAt(k, BallPos(before), m => c.PositionOf(m, before), GuardAt(before), false);
                if (came.DistanceTo(s) > 9) continue;   // he was never near it
                var body = Toward(s, came, Math.Min(came.DistanceTo(s), ScreenTouch));
                bool under = HalfCourt.Of(players[offBase + pick.Man], Attr.ThreePoint, Attr.CatchAndShoot) < 0 && man.DistanceTo(rim) > 15;
                var round = under ? Toward(s, rim, 2.3) : Toward(s, man, 2.3);
                if (u < 0) return Spot.Lerp(to, body, Math.Min(1, 1.5 * (1 + u / ScreenComes)));
                if (u <= pick.For) return body;
                double w = (u - pick.For) / ScreenRound;
                return w < 1 ? Spot.Lerp(body, round, w) : Spot.Lerp(round, to, Math.Min(1, (u - pick.For - ScreenRound) / 0.2));
            }
            return to;
        }

        // Run 285 (V3): the guarding pass. Inside each window the defenders' movable keys are replaced by one every half
        // second, read from where the ball and the offence are at that moment, so the defence moves with the play (it
        // used to aim once for where the shot would be). It leaves alone a defender's own scripted moves (the hedge,
        // the switch, the drop, the post defender) and a man sprinting at the play.
        void Guarding()
        {
            for (int k = 0; k < 5; k++)
            {
                int slot = defBase + k;
                var tr = c.Tracks[slot];
                var hardKeys = c.HardKeys.Where(h => h.Slot == slot).Select(h => tr[h.Key]).ToList();
                c.HardKeys.RemoveWhere(h => h.Slot == slot);
                var chopKeys = c.ChopKeys.Where(h => h.Slot == slot).Select(h => tr[h.Key]).ToList();
                c.ChopKeys.RemoveWhere(h => h.Slot == slot);
                var follow = new HashSet<(double T, Spot P)>();
                var keys = tr.ToList();
                foreach (var (a, b, full, back) in windows.Select(w => (w.A, w.B, w.Full, (Spot[]?)null)).Concat(backs.Select(w => (w.A, w.B, false, (Spot[]?)w.Back))))
                {
                    if (b - a < 0.4) continue;
                    keys.RemoveAll(kk => kk.T > a && kk.T <= b + 0.01 && soft.Contains((slot, kk.T)) && !hardKeys.Contains(kk));
                    var anchors = keys.Where(kk => kk.T > a - 0.9 && kk.T < b + 0.9).Select(kk => kk.T).ToList();
                    // Run 291 (B2): every 0.1 s instead of every 0.5 s, and each target blended with its neighbours over
                    // ±0.3 s (a triangle average inside the same unbroken run), so the target glides with the play instead
                    // of jumping a few feet every half second (the marker lurched after each jump).
                    var times = new List<double>();
                    for (double at = a + GuardStep; at < b - GuardStep / 2; at += GuardStep) times.Add(at);
                    times.Add(b);
                    var raw = new List<(double T, Spot P)>();
                    foreach (var at in times)
                    {
                        // Run 553 (MV1): in a half-court play he sees it a beat late.
                        guardingAt = at;
                        double see = back == null && PlayAt(at) is { } p ? Math.Max(a, at - Behind(k, at, p)) : back == null ? Math.Max(a, at - HalfCourt.Late(players[slot])) : at;
                        if (locks.Any(l => l.Slot == slot && at >= l.From - 0.05 && at <= l.To)) continue;
                        if (anchors.Any(x => at >= x - 0.9 && at <= x + 0.4)) continue;
                        raw.Add((at, back != null ? GetBack(k, BallPos(at), s => c.PositionOf(s, at), GuardAt(at), back[k], (at - a) / Math.Max(0.1, b - a))
                            : Screened(k, at, DefSpotAt(k, BallPos(see), s => c.PositionOf(s, see), GuardAt(at), full && !Front(BallPos(see))))));
                    }
                    for (int r = 0; r < raw.Count; r++)
                    {
                        double x = 0, y = 0, w = 0;
                        for (int q = r; q >= 0 && raw[r].T - raw[q].T <= GuardBlend + 1e-6 && (q == r || raw[q + 1].T - raw[q].T <= GuardStep * 1.6); q--)
                        { double wq = GuardBlend + GuardStep - (raw[r].T - raw[q].T); x += raw[q].P.X * wq; y += raw[q].P.Y * wq; w += wq; }
                        for (int q = r + 1; q < raw.Count && raw[q].T - raw[r].T <= GuardBlend + 1e-6 && raw[q].T - raw[q - 1].T <= GuardStep * 1.6; q++)
                        { double wq = GuardBlend + GuardStep - (raw[q].T - raw[r].T); x += raw[q].P.X * wq; y += raw[q].P.Y * wq; w += wq; }
                        var key = (raw[r].T, new Spot(x / w, y / w).Clamp());
                        keys.Add(key);
                        follow.Add(key);
                        // Run 557 (MV3): getting back, and picking the ball up as it comes, at his own speed.
                        if (back != null) c.KeyCaps[(slot, key.T)] = UpFloor.Lane(players[slot]);
                        else if (PlayAt(key.T) == null) c.KeyCaps[(slot, key.T)] = Motion.FollowRun + 2.5 * HalfCourt.Of(players[slot], Attr.Speed, Attr.WorkRate);
                    }
                }
                var clean = new List<(double T, Spot P)>();
                foreach (var kk in keys.OrderBy(kk => kk.T))
                {
                    if (clean.Count > 0 && kk.T - clean[^1].T < 0.05 - 1e-6) { if (hardKeys.Contains(kk)) clean[^1] = kk; continue; }
                    clean.Add(kk);
                }
                tr.Clear(); tr.AddRange(clean);
                foreach (var h in hardKeys) { int i = tr.IndexOf(h); if (i >= 0) c.HardKeys.Add((slot, i)); }
                // Run 291: chop keys move with the cleaned track too; a guarding key is followed, not stopped on.
                foreach (var h in chopKeys) { int i = tr.IndexOf(h); if (i >= 0) c.ChopKeys.Add((slot, i)); }
                for (int i = 0; i < tr.Count; i++) if (follow.Contains(tr[i]) && !c.HardKeys.Contains((slot, i))) c.FollowKeys.Add((slot, i));
            }
        }
    }

    /// <summary>Run 284 (V2): how far from the middle a side's pace (scaled −1..1, 15 possessions a 48 to the end) must
    /// be to walk it up after a stop (slow) or push after a make (fast): about 94 or 104 possessions.</summary>
    public const double SlowPace = 0.33;

    /// <summary>Run 379 (#1677; SportVU 2015-16 and NBA.com 2025-26): how often a side at <paramref name="pace"/>
    /// (possessions a 48, its system's lean included) runs after a defensive rebound, a steal or a make: at 100 about 25% /
    /// 40% / 0%; at 104 or faster 40% / 55% / 15%; at 94 or slower 10% / 20% / 0%; linear between. Run 557: a check on <see cref="UpFloor.Runs"/>,
    /// no longer a rate to draw from.</summary>
    public static double RunRate(PossessionStart how, bool steal, double pace)
    {
        (double Slow, double Mid, double Fast) r = how switch
        {
            PossessionStart.AfterStop when steal => (0.20, 0.40, 0.55),
            PossessionStart.AfterStop => (0.10, 0.25, 0.40),
            PossessionStart.AfterMake => (0.0, 0.0, 0.15),
            _ => (0, 0, 0),
        };
        return pace <= 94 ? r.Slow : pace >= 104 ? r.Fast
            : pace <= 100 ? r.Slow + (r.Mid - r.Slow) * (pace - 94) / 6 : r.Mid + (r.Fast - r.Mid) * (pace - 100) / 4;
    }

    /// <summary>Run 291 (B2): how often the guarding pass redraws a defender's target (s), and the half-width of the
    /// blend over its neighbours (s).</summary>
    public const double GuardStep = 0.1, GuardBlend = 0.3;
    /// <summary>Run 304 (note A): how far in front of the ball the man stopping it on a break stands (ft).</summary>
    public const double StopBall = 4.5;
    /// <summary>Run 557 (MV3): how long before the trap the second man leaves for it (s) and how near he has to get (ft); a period's last trip is held when there is more than this left,
    /// and the last play starts this long before its shot (s).</summary>
    public const double TrapFrom = 2.4, TrapReach = 7, HoldFrom = 12, HoldGo = 7;
    /// <summary>Run 555 (MV2): how near a man must come to a zone defender's place to draw him (ft), and how much of the way he goes.</summary>
    public const double ZoneArea = 14, ZonePull = 0.45;
    /// <summary>Run 559 (MV4): how far apart two bodies are on a screen (ft), and how long the man takes to get round it, how long before it is used he is walked into it, and how long after it they switch (s).</summary>
    public const double ScreenTouch = 1.8, ScreenRound = 0.3, ScreenComes = 0.5, SwitchAfter = 0.4;
    /// <summary>Run 291 (B2): a defence less aggressive than this chops its closeouts; at or above it, it flies out.</summary>
    public const int ChopBelow = 65;
    /// <summary>Run 379 (#1677): a pass's flight (s) and a mid-range shot's (s).</summary>
    public const double PassTime = 0.5, MidFlight = Engine.LiveBall.Mid;
    /// <summary>Run 379 (#1677): how far short of a catch-and-shoot jumper the closeout pulls up (ft).</summary>
    public static double CloseoutShort(double aggression) => 7.5 - 3.5 * Math.Clamp(aggression, 0, 100) / 100;
    /// <summary>Run 379: how far from the rim the man defence's anchor in the paint may stand (ft).</summary>
    public const double PaintAnchor = 9;
    /// <summary>Run 379 (#1677, SportVU 2015-16): the on-ball gap at aggression 50 by the handler's distance from the rim
    /// (ft): 2.5 inside 15 ft, 4.2 at 15–23, 5.8 at 23–30, 7.9 beyond 30, joined smoothly between the bands' middles.</summary>
    public static double OnBallGap(double fromRim)
    {
        (double D, double G)[] p = { (10, 2.5), (19, 4.2), (26.5, 5.8), (33, 7.9) };
        if (fromRim <= p[0].D) return p[0].G;
        for (int i = 1; i < p.Length; i++)
            if (fromRim <= p[i].D) return p[i - 1].G + (p[i].G - p[i - 1].G) * (fromRim - p[i - 1].D) / (p[i].D - p[i - 1].D);
        return p[^1].G;
    }

    /// <summary>Run 284 (V2): how many of the offence go to the glass on a shot, by the lever (0–100): none at 30 or
    /// less, all four at 70 or more, one to three between.</summary>
    public static int Crashers(int glass) => glass <= 30 ? 0 : glass >= 70 ? 4 : Math.Clamp((int)Math.Round(glass / 25.0), 1, 3);

    /// <summary>K25 (run 174): how long a shot's result stays on the bar before the horn's line.</summary>
    public const double ResultHold = 1.4;
    /// <summary>K25: a live-ball substitution in the last period's final two minutes isn't read out.</summary>
    public const double LateLiveClock = 120;

    /// <summary>K25 (run 174): the passes of a possession. The first is called (four wordings, chosen by the possession's
    /// number, never the random stream, so the picture doesn't move); the rest go unsaid (the ball on the court shows
    /// them).</summary>
    public static string? PassCall(int said, int index, string from, string to, string offName) => said switch
    {
        0 => (index % 4) switch
        {
            0 => $"{from} swings it to {to}",
            1 => $"{from} kicks it to {to}",
            2 => $"{from} moves it to {to}",
            _ => $"{from} hits {to}",
        },
        _ => null,
    };

    /// <summary>Run 305 (note A): the play call goes up this long before the action starts (as the ball comes over), and
    /// stays up this long after the action's window ends (the pass or drive it set up).</summary>
    public const double CallLead = 1.5, CallHold = 1.0;

    /// <summary>Run 284 (V2, #1362; K50): each system's own half-court actions. A trip runs one of them, so trips vary but
    /// always look like the system the team plays.</summary>
    public static IReadOnlyList<string> ActionsOf(OffensiveSystem s) => s switch
    {
        OffensiveSystem.PickAndRoll => new[] { "pnr-high", "pnr-side", "pnr-horns" },
        OffensiveSystem.Motion => new[] { "down-screen", "back-cut", "ucla-cut" },
        OffensiveSystem.PostCentric => new[] { "post-entry", "high-low", "post-split" },
        OffensiveSystem.PaceAndSpace => new[] { "drive-kick", "hammer", "handoff" },
        OffensiveSystem.Isolation => new[] { "iso-wing", "iso-top", "iso-elbow" },
        _ => Array.Empty<string>(),
    };

    /// <summary>Run 379 (#1678, NBA.com 2025-26 Synergy play types, share of half-court sets: P&amp;R handler 15.3 + roll man
    /// 5.4, spot-up 24.3 + handoff 4.5, isolation 7.2, cut 6.8 + off screen 3.7, post-up 3.4): the action family a trip runs.
    /// A side's own system counts twice; a Balanced side weights each family by the five's roles (<see cref="BalancedSet"/>'s
    /// weights against their base). <paramref name="u"/> is one draw in [0, 1).</summary>
    public static OffensiveSystem TripSet(OffensiveSystem system, IReadOnlyList<Role> roles, double u)
    {
        var w = PlayMix(system, roles);
        double x = Math.Clamp(u, 0, 0.999999) * w.Values.Sum();
        foreach (var (s, wt) in w) { if (x < wt) return s; x -= wt; }
        return w.Keys.Last();
    }

    /// <summary>Run 555 (MV2): the weights themselves. A trip's action is called from them (<see cref="SetPlay.Choose"/>), and over many games the mix
    /// is checked against them; a trip is no longer drawn from them.</summary>
    public static IReadOnlyDictionary<OffensiveSystem, double> PlayMix(OffensiveSystem system, IReadOnlyList<Role> roles)
    {
        int Count(params Role[] r) => roles.Count(r.Contains);
        double Lean(OffensiveSystem s) => system != OffensiveSystem.Balanced ? s == system ? SystemLean : 1 : Math.Min(2, s switch
        {
            OffensiveSystem.PickAndRoll => 1.0 + 0.4 * Count(Role.RimRunner, Role.StretchBig) + 0.2 * Count(Role.FloorGeneral),
            OffensiveSystem.Motion => 1.0 + 0.3 * Count(Role.GlueGuy, Role.PointForward, Role.FloorGeneral),
            OffensiveSystem.PostCentric => 1.0 + 1.0 * Count(Role.PostScorer),
            OffensiveSystem.PaceAndSpace => 1.0 + 0.25 * Count(Role.SpotUpShooter, Role.ThreeAndD, Role.StretchBig),
            _ => 1.0 + 0.5 * Count(Role.ScoringGuard, Role.Slasher),
        });
        var w = new[]
        {
            (S: OffensiveSystem.PickAndRoll, W: 20.7), (S: OffensiveSystem.PaceAndSpace, W: 28.8), (S: OffensiveSystem.Isolation, W: 7.2),
            (S: OffensiveSystem.Motion, W: 10.5), (S: OffensiveSystem.PostCentric, W: 3.4),
        };
        return w.ToDictionary(x => x.S, x => x.W * Lean(x.S));
    }

    /// <summary>The system an action belongs to.</summary>
    public static OffensiveSystem FamilyOf(string action) => Enum.GetValues<OffensiveSystem>().First(s => ActionsOf(s).Contains(action));

    /// <summary>Run 379 (#1678): how much likelier a side's own system makes its actions.</summary>
    public const double SystemLean = 2.0;

    /// <summary>Run 284 (V2): what a Balanced side runs this trip, weighted by the five's roles (<paramref name="u"/> is
    /// one draw in [0, 1)). Every system keeps some weight, so a Balanced side still mixes them.</summary>
    public static OffensiveSystem BalancedSet(IReadOnlyList<Role> roles, double u)
    {
        int Count(params Role[] r) => roles.Count(r.Contains);
        var w = new (OffensiveSystem S, double W)[]
        {
            (OffensiveSystem.PickAndRoll, 1.0 + 0.8 * Count(Role.RimRunner, Role.StretchBig) + 0.4 * Count(Role.FloorGeneral)),
            (OffensiveSystem.Motion, 1.0 + 0.6 * Count(Role.GlueGuy, Role.PointForward, Role.FloorGeneral)),
            (OffensiveSystem.PostCentric, 0.6 + 1.2 * Count(Role.PostScorer)),
            (OffensiveSystem.PaceAndSpace, 0.8 + 0.6 * Count(Role.SpotUpShooter, Role.ThreeAndD, Role.StretchBig)),
            (OffensiveSystem.Isolation, 0.5 + 0.8 * Count(Role.ScoringGuard, Role.Slasher)),
        };
        double x = Math.Clamp(u, 0, 0.999999) * w.Sum(p => p.W);
        foreach (var (s, wt) in w) { if (x < wt) return s; x -= wt; }
        return w[^1].S;
    }

    /// <summary>K25 (run 174): one of a line's wordings, by the possession's number (never the random stream).</summary>
    public static string Vary(int index, params string[] ways) => ways[((index % ways.Length) + ways.Length) % ways.Length];

    /// <summary>K25: the shot at <paramref name="i"/> is the period's last (only a rebound before the horn, with a second
    /// or less left; D91 C, run 412: or no more than its flight, which the 48-minute game's clock runs through).</summary>
    public static bool AtTheBuzzer(IReadOnlyList<PlayEvent> ev, int i) =>
        ev[i].Clock <= Math.Max(1.0, Engine.LiveBall.Flight(ev[i].Zone, ev[i].Blocked) + 0.05) && ev.Skip(i + 1).Any(x => x.Kind == PlayKind.PeriodEnd)
        && ev.Skip(i + 1).TakeWhile(x => x.Kind != PlayKind.PeriodEnd).All(x => x.Kind is PlayKind.OffensiveRebound or PlayKind.DefensiveRebound);

    /// <summary>K93 (run 539): the shot or the rebound at <paramref name="i"/> is the period's last: only rebounds (or, on a shot, the
    /// foul and its free throws) come between it and the end.</summary>
    private static bool EndsThePeriod(IReadOnlyList<PlayEvent> ev, int i)
    {
        for (int k = i + 1; k < ev.Count; k++)
        {
            if (ev[k].Kind == PlayKind.PeriodEnd) return true;
            if (ev[k].Kind is not (PlayKind.OffensiveRebound or PlayKind.DefensiveRebound)
                && !(ev[i].Kind == PlayKind.Shot && ev[k].Kind is PlayKind.Foul or PlayKind.FreeThrow)) return false;
        }
        return false;
    }

    /// <summary>K93, K62: a last-period shot at the horn worth the call: a make that ties it, wins it or leaves one possession
    /// in it; a miss that would have.</summary>
    public static bool BuzzerMatters(PlayEvent e)
    {
        int now = e.Home ? e.HomeScore - e.AwayScore : e.AwayScore - e.HomeScore, worth = e.Zone.IsThree() ? 3 : 2;
        int before = e.Made ? now - worth : now;
        return before <= 0 && before + worth >= -CrunchCalls.OnePossession;
    }

    /// <summary>K93: how long a period's last trip may have to be played as its last seconds (on the run; from a dead ball); under how many the inbound goes
    /// straight to the shooter; how fast the ten jog to their places (ft/s); how fast a long pass and a heave fly (ft/s); the
    /// nearest a heave is thrown from (ft); and the share of its flight a last shot has left on the clock when it goes.</summary>
    public const double LastSeconds = 6, LastSet = 8, DirectSeconds = 2.2, LastPlayJog = 13, LongPass = 60, HeaveSpeed = 38, HeaveFrom = 26, ReleaseShare = 0.6;

    /// <summary>Where a heave came from, by its distance from the rim.</summary>
    public static string HeavePlace(double feet) => feet >= 50 ? "his own half" : feet >= 38 ? "half court" : "way out";

    private static string PeriodWord(int period) => period switch { 2 => "second quarter", 3 => "third quarter", 4 => "fourth quarter", _ => "quarter" };

    /// <summary>A dead ball for a substitution (seconds at 1×, the clock stopped).</summary>
    public const double SubTime = 1.6;

    /// <summary>Where a player stands in front of his bench at a break: home to the left of the scorer's table, away to the right.</summary>
    public static Spot BenchSpot(int slot) => new(47 + (slot < 5 ? -1 : 1) * (7 + (slot % 5) * 2.4), 47.5);

    private static double ExtraBefore(Choreography c) => c.Ball.Count > 0 && c.Ball[0].Mode == BallMode.Loose && c.InboundCaught == null ? 1.2 : 0;

    private static double LastEnd(Choreography c) => c.Ball.Count == 0 ? 0 : c.Ball[^1].T1;

    private static Spot BallAt(Choreography c, double t)
    {
        var f = c.Sample(Math.Min(t, c.Ball.Count == 0 ? 0 : c.Ball[^1].T1));
        return f.Ball;
    }

    /// <summary>A spot inside the engine's shot zone, for the side attacking the basket at <paramref name="bx"/>: the nearest one to
    /// <paramref name="near"/>, where the shooter stands now (run 555; it was drawn, so a man in one corner could be sent to the other).</summary>
    public static Spot ShotSpot(ShotZone zone, double bx, Spot near)
    {
        double o = bx > 47 ? -1 : 1;
        var p = HalfCourt.InZone(zone, new Spot((near.X - bx) * o, near.Y));
        return new Spot(bx + o * p.X, p.Y).Clamp();
    }

    private static Spot TipSpot(int slot, bool homeOff)
    {
        // Around the centre circle for the tip; home on the left half (they attack right), away on the right.
        int k = slot % 5; bool home = slot < 5;
        double side = home ? -1 : 1;
        if (k == 4) return new Spot(47 + side * 1.5, 25);
        double[] ys = { 14, 36, 8, 42 };
        return new Spot(47 + side * (8 + k * 2), ys[k]);
    }

    /// <summary>Run 542: the matchups as the pictures use them (defender k has the offence's man G[k]); by position when none are
    /// given or in a zone. A man they leave out takes whoever is left, his own position
    /// first, so the rest keep theirs.</summary>
    public static int[] PairUp(IReadOnlyDictionary<Player, Player>? guards, IReadOnlyList<Player> players, int offBase, int defBase, DefensiveScheme scheme)
    {
        var byPosition = new[] { 0, 1, 2, 3, 4 };
        if (guards == null || scheme is DefensiveScheme.Zone23 or DefensiveScheme.Zone131 or DefensiveScheme.MatchUpZone) return byPosition;
        var g = new[] { -1, -1, -1, -1, -1 };
        for (int o = 0; o < 5; o++)
            for (int k = 0; k < 5; k++)
                if (g[k] < 0 && guards.TryGetValue(players[offBase + o], out var d) && players[defBase + k] == d) g[k] = o;
        for (int k = 0; k < 5; k++) if (g[k] < 0 && !g.Contains(k)) g[k] = k;
        for (int k = 0; k < 5; k++) if (g[k] < 0) g[k] = byPosition.First(o => !g.Contains(o));
        return g;
    }

    private static List<Player> Order(IReadOnlyList<Player> five)
    {
        var l = five.Take(5).OrderBy(p => (int)p.PrimaryPosition).ToList();
        return l;
    }

    private static void Place(Player? p, List<Player> five, HashSet<Player> actors)
    {
        if (p == null || five.Contains(p) || five.Count == 0) return;
        // Swap out someone who does nothing in this possession: his position first.
        int at = five.FindIndex(x => x.PrimaryPosition == p.PrimaryPosition && !actors.Contains(x));
        if (at < 0) at = five.FindIndex(x => !actors.Contains(x));
        five[at >= 0 ? at : five.Count - 1] = p;
    }

    /// <summary>The point <paramref name="dist"/> feet from <paramref name="from"/> on the line through <paramref name="to"/>.</summary>
    private static Spot Toward(Spot from, Spot to, double dist)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-6) return to;
        return new Spot(from.X + dx / len * dist, from.Y + dy / len * dist).Clamp();
    }

    public static string Last(Player? p) => p?.LastName ?? "";

    private static string Where(ShotZone z) => z switch
    {
        ShotZone.CornerThree => "in the corner",
        ShotZone.AboveBreakThree => "on the wing",
        ShotZone.Rim => "cutting to the rim",
        ShotZone.ShortMid => "in the lane",
        _ => "at the elbow",
    };

    public static string ScoreLine(PossessionInput input, int home, int away) =>
        home == away ? $"All square at {home}-{away}"
        : home > away ? $"{input.HomeName} lead {home}-{away}" : $"{input.AwayName} lead {away}-{home}";

    public static string PeriodName(int period, int periods) =>
        period > periods ? (period - periods == 1 ? "overtime" : $"overtime {period - periods}")
        : periods == 2 ? (period == 1 ? "the first half" : "the second half")
        : period switch { 1 => "the first quarter", 2 => "the second quarter", 3 => "the third quarter", _ => "the fourth quarter" };

    /// <summary>Run 295 (A2): about this share of missed threes are drawn as airballs (real college and NBA: roughly one
    /// three in 40–60 misses everything).</summary>
    public const double AirballShare = 0.035;
    /// <summary>Run 295: an airball lands this far short of the rim (ft).</summary>
    public const double AirballShort = 2.6;

    /// <summary>
    /// Run 295 (A2, Danny's Dec 2 note: "AIR-BALL"): the event at <paramref name="i"/> is drawn as an airball: an
    /// unblocked missed three that the next play rebounds, picked by a hash of the game's seed, the possession and the
    /// play (never the choreography's or the engine's random stream, so nothing else on screen moves).
    /// </summary>
    public static bool IsAirball(PossessionInput input, IReadOnlyList<PlayEvent> ev, int i)
    {
        var e = ev[i];
        if (e.Kind != PlayKind.Shot || e.Made || e.Blocked || e.Zone is not (ShotZone.CornerThree or ShotZone.AboveBreakThree)) return false;
        if (i + 1 >= ev.Count || ev[i + 1].Kind is not (PlayKind.OffensiveRebound or PlayKind.DefensiveRebound)) return false;
        ulong z = Mix(input.Seed ^ 0xA1BA11UL ^ ((ulong)(input.Index + 1) * 0x9E3779B97F4A7C15UL) ^ ((ulong)(i + 3) * 0xD1B54A32D192ED03UL));
        return (z >> 11) * (1.0 / (1UL << 53)) < AirballShare;
    }

    private static ulong Mix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}

/// <summary>Shirt numbers for the match view's discs (presentation only; the game keeps no numbers). Stable for a
/// player within his team, unique on a roster.</summary>
public static class ShirtNumbers
{
    /// <param name="retired">The club's retired numbers (<see cref="Season.GameSession.RetiredShirtsOf"/>): nobody is given one.</param>
    public static Dictionary<Player, int> For(Team team, IReadOnlySet<int>? retired = null)
    {
        var d = new Dictionary<Player, int>();
        var used = new HashSet<int>();
        // Run 537: every man his card's number (the one a club retires) where it's free, then the others the next one free.
        var men = team.Roster.OrderBy(p => p.Id).ToList();
        foreach (var p in men)
            if (Portraits.JerseySpec.NumberFor(p.Id) is var own && retired?.Contains(own) != true && used.Add(own)) d[p] = own;
        foreach (var p in men.Where(p => !d.ContainsKey(p)))
        {
            var pool = Portraits.JerseySpec.From(p.Id).ToList();
            int n = pool.Where(x => !used.Contains(x) && retired?.Contains(x) != true).Concat(pool.Where(x => !used.Contains(x))).Append(pool[0]).First();
            used.Add(n);
            d[p] = n;
        }
        return d;
    }
}
