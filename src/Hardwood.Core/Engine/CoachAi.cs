using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// The computer's head coach (decisions #58-61): before each game it picks the system and scheme its available players
/// suit best (and that beat the opponent's likely approach), plays everyone in his best natural role, puts its best
/// perimeter defender on the other team's top scorer, and doubles that scorer when he dominates his team.
/// Also writes the scouting report the human sees about his next opponent.
/// </summary>
public static class CoachAi
{
    /// <summary>The players a coach plans around: healthy, best first, top nine.</summary>
    public static List<Player> Rotation(Team t, DateOnly? on) =>
        t.Roster.Where(p => on == null || p.PlaysFor(t, on.Value)).OrderByDescending(p => p.CurrentAbility).Take(9).ToList();

    /// <summary>H357 (run 391 review): <see cref="Rotation"/> without the men a computer coach sits tonight in a pro game
    /// (<see cref="Lineups.Sits"/>), so "their star" and "our stopper" are men who will play.</summary>
    public static List<Player> RotationTonight(Team t, DateOnly? on, bool college)
    {
        if (college || on is not { } d) return Rotation(t, on);
        var dressed = Lineups.Dressed(t, d, EngineConfig.Default).ToHashSet();
        var healthy = t.Roster.Where(p => p.PlaysFor(t, d)).ToList();
        return healthy.Count < 8 ? Rotation(t, on) : healthy.Where(dressed.Contains).OrderByDescending(p => p.CurrentAbility).Take(9).ToList();
    }

    /// <param name="college">Run 351: fit against college rotations.</param>
    /// <param name="lean">Career ties step 6: the system his coaching tree taught him (<see cref="Team.Lean"/>), or null.</param>
    public static OffensiveSystem BestSystem(IReadOnlyCollection<Player> rot, DefensiveScheme? against = null, FitLevel level = default, CoachLean? lean = null) => RankSystems(rot, against, level, lean)[0];

    /// <summary>Run 350: every system, best first, by the sum <see cref="BestSystem"/> maximises (the assistant's second-best
    /// pick is <c>[1]</c>). Career ties step 6: a coach from your tree adds <see cref="TreeLean"/> to the system you taught him.</summary>
    public static List<OffensiveSystem> RankSystems(IReadOnlyCollection<Player> rot, DefensiveScheme? against = null, FitLevel level = default, CoachLean? lean = null) =>
        Enum.GetValues<OffensiveSystem>()
            .OrderByDescending(s => (Systems.Fit(s, rot, level) - 0.5) * 5 + (against is { } d ? Tactics.Matchup(s, d) * 25 : 0) - (s == OffensiveSystem.Balanced ? 0.25 : 0)
                                    + (lean != null && lean.System == s ? TreeLean : 0))
            .ToList();

    /// <summary>Career ties step 6 (`docs/career-ties-plan.md`, "runs your system"): how far a head coach from your coaching
    /// tree, or a former player of yours, leans to the system and scheme you ran, in the units of these sums (a fit step of 0.2
    /// is 1.0; a college bench's lean to man-to-man is 1.0). Half a fit step: measured on seed 9's college programs, Motion
    /// goes from 36% of plans to 74% with the lean, the 2-3 zone from 1% to 6%; a roster that suits something else still
    /// overrules it. No random draw.</summary>
    public const double TreeLean = 0.5;

    /// <param name="college">Run 194: college benches choose from every scheme (<see cref="Tactics.Schemes"/>), fit against
    /// college rotations, and lean further to man-to-man (<see cref="CollegeManLean"/>): most real programs play man.</param>
    public static DefensiveScheme BestScheme(IReadOnlyCollection<Player> rot, OffensiveSystem? against = null, FitLevel level = default, CoachLean? lean = null) =>
        RankSchemes(rot, against, level, lean)[0];

    /// <summary>Run 350: every scheme open to the bench, best first, by the sum <see cref="BestScheme"/> maximises. Career ties
    /// step 6: plus <see cref="TreeLean"/> for the scheme his tree taught him, when it is open to his bench.</summary>
    public static List<DefensiveScheme> RankSchemes(IReadOnlyCollection<Player> rot, OffensiveSystem? against = null, FitLevel level = default, CoachLean? lean = null) =>
        Tactics.Schemes(level.College)
            .OrderByDescending(d => (Systems.Fit(d, rot, level) - 0.5) * 5 - (against is { } s ? Tactics.Matchup(s, d) * 25 : 0)
                                    - (d == DefensiveScheme.Man ? 0.25 : 0) + (level.College ? CollegeLean(d) : 0)
                                    + (lean != null && lean.Scheme == d ? TreeLean : 0))
            .ToList();

    /// <summary>Run 194: how far a college bench leans to man-to-man (in the same units as a fit step of 0.2 = 1.0). Tuned
    /// with `hardwood pressbox` so about two programs in three play man, one in six a 2-3 and a handful the 1-3-1 or the
    /// match-up zone.</summary>
    public const double CollegeManLean = 1.0;

    /// <summary>Run 194: how much a college bench favours each scheme beyond fit (man most, then the 2-3, the common zone;
    /// the 1-3-1 and the match-up are specialist defences).</summary>
    public static double CollegeLean(DefensiveScheme d) => d switch
    {
        DefensiveScheme.Man => CollegeManLean,
        DefensiveScheme.Zone23 => 0.1,
        DefensiveScheme.Drop or DefensiveScheme.SwitchEverything => -0.1,
        _ => -0.35,
    };

    /// <summary>Run 194: a college bench presses full court when its rotation suits it this well (about one program in eight).</summary>
    public const double PressFitToPress = 0.80;

    /// <summary>Run 194: whether a college bench with this rotation presses (never in the pros).</summary>
    public static bool Presses(IReadOnlyCollection<Player> rot, bool college) => college && rot.Count > 0 && Systems.PressFit(rot) >= PressFitToPress;

    /// <summary>The opponent's go-to scorer, and whether he dominates enough to double. Run 116: the go-to man is the
    /// player the engine's shot weights favour (<see cref="GameSimulator.GoToWeight"/>: role, star term, Star usage and
    /// system), the same man the defence keys on in the game, not simply the highest-rated player. He is worth doubling
    /// when he is a star (CA 150+) at least 22 points better than anyone else in the rotation.</summary>
    /// <param name="us">The team they play. Given, an AI opponent is judged in the system it will pick against us
    /// (<see cref="PlanFor"/>, the same choice its own <see cref="Prepare"/> makes, whichever bench is prepared first);
    /// a human-run team in the system it has set.</param>
    /// <param name="cfg">H453 review: the engine config the game plays with, so the bench keys on the man that config makes the go-to man (null = the default, at the college sharpness in college: <see cref="EngineConfig.ForBench"/>).</param>
    public static (Player? star, bool worthDoubling) TheirStar(Team opp, DateOnly? on, Team? us = null, bool college = false, EngineConfig? cfg = null)
    {
        var rot = RotationTonight(opp, on, college);
        if (rot.Count == 0) return (null, false);
        cfg ??= EngineConfig.Default.ForBench(college); // H537 review: college feeds shots at its own sharpness
        var tac = opp.Tactic;
        OffensiveSystem system = us != null && (tac.Auto || tac.AssistantPlans) ? PlanFor(opp, us, on, college).system : tac.System;
        // Highest weight first; a tie goes to the better player.
        var star = rot.OrderByDescending(p => GameSimulator.GoToWeight(p, tac, system, cfg)).ThenByDescending(p => p.CurrentAbility).First();
        if (rot.Count < 2) return (star, false);
        int nextBest = rot.Where(p => p != star).Max(p => p.CurrentAbility);
        return (star, star.CurrentAbility >= 150 && star.CurrentAbility - nextBest >= 22);
    }

    /// <summary>Best defender to put on a scorer.</summary>
    public static Player? Stopper(IReadOnlyCollection<Player> rot) => StopperOrder(rot).FirstOrDefault();

    /// <summary>Run 350: the rotation, best man to put on a scorer first (a weak assistant can pick the second).</summary>
    public static List<Player> StopperOrder(IReadOnlyCollection<Player> rot) =>
        rot.OrderByDescending(p => p.Attributes[Attr.PerimeterDefense] * 2 + p.Attributes[Attr.Agility] + p.Attributes[Attr.Steal]).ToList();

    /// <summary>How many games running a team must use the same system (or scheme) before opponents read it from film.</summary>
    public const int FilmReadGames = 3;
    private const int RecentKept = 5;

    /// <summary>
    /// What another coach expects <paramref name="opp"/> to run (run 21, #267). Every team is scouted the same way, auto
    /// or manual: from film when it has run the same thing <see cref="FilmReadGames"/> games running, otherwise from
    /// its personnel (the system and scheme its players suit). Nobody sees the other bench's game plan before tip-off.
    /// </summary>
    /// <param name="against">H1077 (run L5): who they play, so what suits them is read on that game's scale (<see cref="FitLevel.Between"/>).</param>
    public static (OffensiveSystem system, DefensiveScheme scheme) Expected(Team opp, DateOnly? on, bool college = false, Team? against = null)
    {
        var t = opp.Tactic;
        var oppRot = Rotation(opp, on);
        var sys = Repeated(t.RecentSystems) ?? (oppRot.Count > 0 ? BestSystem(oppRot, null, FitLevel.Between(opp, against, college), opp.Lean) : t.System);
        var sch = Repeated(t.RecentSchemes) ?? (oppRot.Count > 0 ? BestScheme(oppRot, null, FitLevel.Between(opp, against, college), opp.Lean) : t.Scheme);
        return (sys, sch);
    }

    /// <summary>Whether the team has run one thing for the last <see cref="FilmReadGames"/> games (it's on film).</summary>
    public static bool OnFilm<T>(List<T> recent) where T : struct, Enum => Repeated(recent) != null;

    private static T? Repeated<T>(List<T> recent) where T : struct, Enum
    {
        if (recent.Count < FilmReadGames) return null;
        var last = recent[^1];
        for (int i = recent.Count - FilmReadGames; i < recent.Count; i++)
            if (!EqualityComparer<T>.Default.Equals(recent[i], last)) return null;
        return last;
    }

    /// <summary>The game plan an auto coach would use against <paramref name="opp"/>: counter what he expects them to run.</summary>
    /// <remarks>Run 350: for the human's team the plan is his assistant's (<see cref="AssistantEye"/>): a lower Coaching
    /// rating can misread them or take a wrong system or scheme. Every other bench plans as before.</remarks>
    public static (OffensiveSystem system, DefensiveScheme scheme) PlanFor(Team team, Team opp, DateOnly? on, bool college = false)
    {
        var rot = Rotation(team, on);
        if (rot.Count == 0) return (team.Tactic.System, team.Tactic.Scheme);
        var (theirSystem, theirScheme) = TheirPlan(opp, team, on, college);
        var miss = Misses(team, opp, on);
        var lvl = FitLevel.Between(team, opp, college);   // H1077 (run L5): a plan for the scale the game is played on
        var sys = RankSystems(rot, theirScheme, lvl, team.Lean); var sch = RankSchemes(rot, theirSystem, lvl, team.Lean);
        return (sys[miss.WrongSystem ? Pick(sys.Count, miss.SystemPick) : 0], sch[miss.WrongScheme ? Pick(sch.Count, miss.SchemePick) : 0]);
    }

    /// <summary>Run 350: the whole plan a bench writes for a game: <see cref="PlanFor"/>'s system and scheme, the man it puts
    /// on their go-to scorer and whether it doubles him. For the human's team it is his assistant's call, misses and all
    /// (the page, the banner, the scouting report and the game all read this one function).</summary>
    public static (OffensiveSystem System, DefensiveScheme Scheme, int? Stopper, bool Double) HisCall(Team team, Team opp, DateOnly? on, bool college = false, EngineConfig? cfg = null)
    {
        var (sys, sch) = PlanFor(team, opp, on, college);
        var rot = RotationTonight(team, on, college);
        var (star, dbl) = TheirStar(opp, on, team, college, cfg);
        if (star == null || rot.Count == 0) return (sys, sch, null, false);
        var miss = Misses(team, opp, on);
        var stoppers = StopperOrder(rot);
        int? stopper = stoppers.Count == 0 ? null : stoppers[miss.Stopper ? Pick(stoppers.Count, miss.StopperPick) : 0].Id;
        return (sys, sch, stopper, dbl ^ miss.Double);   // a missed call: no double on a dominant star, or a double on one who isn't
    }

    /// <summary>
    /// What <paramref name="opp"/> will most likely run against <paramref name="us"/>, as our assistant scouts it: the
    /// same read every coach makes (<see cref="Expected"/>). The real answer comes at tip-off: the live game and the halftime
    /// adjustment see what they actually run.
    /// </summary>
    /// <remarks>K88 (run 532): a computer bench plays a counter to what it expects of you, so the roster's best fit was wrong
    /// in 84% of games. The human's assistant (<see cref="AssistantEye"/>) now allows for that counter. He never knows it: each
    /// of the two calls (offence, defence) goes wrong on its own die (<see cref="ReadMissChance"/>, less often the better he is,
    /// never zero), and then he says what their roster suits, or its next choice. The page, the report and his own plan all
    /// read this one function.</remarks>
    public static (OffensiveSystem system, DefensiveScheme scheme) TheirPlan(Team opp, Team us, DateOnly? on, bool college = false)
    {
        var lvl = FitLevel.Between(opp, us, college);
        var read = Expected(opp, on, college, us);
        if (us.Eye == null) return read;
        var oppRot = Rotation(opp, on);
        if (oppRot.Count == 0) return read;
        // The counter they plan (what PlanFor picks for a bench without an eye: this team as it is scouted).
        if (opp.Eye == null && (opp.Tactic.Auto || opp.Tactic.AssistantPlans) && Rotation(us, on).Count > 0)
        {
            var (mySystem, myScheme) = Expected(us, on, college, opp);
            read = (RankSystems(oppRot, myScheme, lvl, opp.Lean)[0], RankSchemes(oppRot, mySystem, lvl, opp.Lean)[0]);
        }
        var miss = Misses(us, opp, on);
        if (!miss.Misread) return read;
        var sys = RankSystems(oppRot, null, lvl, opp.Lean); var sch = RankSchemes(oppRot, null, lvl, opp.Lean);
        return (miss.MisreadSystem ? Wrong(sys, read.system, miss.ReadPick) : read.system, miss.MisreadScheme ? Wrong(sch, read.scheme, 1 - miss.ReadPick) : read.scheme);

        // What their roster suits best, or when that is the right answer another of its choices.
        static T Wrong<T>(List<T> ranked, T right, double u) where T : struct, Enum
        {
            if (!EqualityComparer<T>.Default.Equals(ranked[0], right)) return ranked[0];
            return ranked[Pick(ranked.Count, u)];
        }
    }

    /// <summary>K88 (run 532): the chance he gets one side of their plan (the offence or the defence) wrong: 8% at Coaching 20,
    /// 28% at 10, 40% at 4. The best assistant is still guessing: nobody sees the other bench's plan before the tip.</summary>
    public static double ReadMissChance(int coaching) => 0.08 + MissChance(coaching) * 0.65;

    /// <summary>K88 (run 532): how sure your assistant is of their plan, in words ("Fairly sure"); "" for a team with no eye.</summary>
    public static string ReadWord(Team us) => us.Eye == null ? "" : AssistantCoaching(us) switch { >= 16 => "Confident", >= 11 => "Fairly sure", _ => "Best guess" };

    /// <summary>
    /// The counter to what the other team is actually running (the halftime read, #268): the system and scheme our
    /// players suit best against their real system and scheme.
    /// </summary>
    public static (OffensiveSystem system, DefensiveScheme scheme) Counter(IReadOnlyCollection<Player> rot, OffensiveSystem theirSystem, DefensiveScheme theirScheme, FitLevel level = default) =>
        (BestSystem(rot, theirScheme, level), BestScheme(rot, theirSystem, level));

    // ---- Run 350 (danny-assistant-decides-dec5, item 1): the assistant's Coaching rating drives his decisions. ----

    /// <remarks>Run 350 review: a computer bench that reads your plan (<see cref="TheirStar"/> for its double call) reads the
    /// plan you will really play, his misses included. That touches only your own games.</remarks>
    /// <summary>Run 350: marks the human's club team so its plans are his assistant's. Not saved: the session
    /// sets it on the team you coach (<c>GameSession.SyncAssistantEye</c>). <paramref name="Day"/> pins the dice's day for
    /// a projection's copies, which play with no date, so they play the plan the page shows.</summary>
    public sealed record AssistantEye(ulong Seed, DateOnly? Day = null);

    /// <summary>Run 350: the Coaching rating used with no assistant coach hired (Danny's note: "none hired: treat as 8").</summary>
    public const int NoAssistantCoaching = 8;

    /// <summary>Run 350: the chance per call that an assistant of this Coaching rating gets it wrong: (20 − Coaching) × 3%
    /// (0 at 20, 15% at 15, 36% at 8, 45% at 5).</summary>
    public static double MissChance(int coaching) => Math.Clamp((20 - coaching) * 0.03, 0, 1);

    /// <summary>Run 350: the Coaching rating of the man who runs this team's tactics: its best assistant coach, or
    /// <see cref="NoAssistantCoaching"/> with none (a national team has no staff of its own yet).</summary>
    public static int AssistantCoaching(Team team) =>
        team.Staff.Where(x => x.Role == StaffRole.AssistantCoach).Select(x => x.Coaching).DefaultIfEmpty(NoAssistantCoaching).Max();

    /// <summary>Run 350: which calls the human's assistant gets wrong for this game. Each is its own die, seeded from the
    /// career's seed, the two teams and the day (FNV-1a), so the page, the report and the tip-off all see the same misses
    /// and the game's own random stream is never touched. A team without an eye (every computer bench) misses nothing.</summary>
    /// <remarks>A miss is a wrong call, not a near one: the option he takes is any of the others, picked by its own die
    /// (<see cref="Pick"/>): a 200-game A/B showed the second-best system or scheme costs nothing in this engine.</remarks>
    /// <remarks>K88 (run 532): the read of their plan has a die for each side, at its own chance (<see cref="ReadMissChance"/>).</remarks>
    public readonly record struct Miss(bool MisreadSystem, bool MisreadScheme, bool WrongSystem, bool WrongScheme, bool Stopper, bool Double,
                                       double ReadPick = 0, double SystemPick = 0, double SchemePick = 0, double StopperPick = 0)
    {
        /// <summary>He has their offence or their defence wrong.</summary>
        public bool Misread => MisreadSystem || MisreadScheme;
        /// <summary>He makes one of your own calls wrong (the system, the scheme, the stopper or the double-team).</summary>
        public bool WrongCall => WrongSystem || WrongScheme || Stopper || Double;
    }

    /// <summary>Run 350: which of the options after the best a miss takes (1 … n − 1), from a die in [0, 1).</summary>
    public static int Pick(int n, double u) => n <= 1 ? 0 : 1 + Math.Min(n - 2, (int)(u * (n - 1)));

    public static Miss Misses(Team team, Team opp, DateOnly? on)
    {
        if (team.Eye is not { } eye) return default;
        int coaching = AssistantCoaching(team);
        double p = MissChance(coaching), read = ReadMissChance(coaching);
        int day = (eye.Day ?? on)?.DayNumber ?? 0;
        bool Roll(int salt) => Die(eye.Seed, team.Id, opp.Id, day, salt) < p;
        double U(int salt) => Die(eye.Seed, team.Id, opp.Id, day, salt);
        return new Miss(U(1) < read, U(6) < read, Roll(2), Roll(3), Roll(4), Roll(5), U(11), U(12), U(13), U(14));
    }

    /// <summary>A number in [0, 1) from the inputs (FNV-1a over the bytes, then a splitmix finish).</summary>
    internal static double Die(ulong seed, int team, int opp, int day, int salt)
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v) { for (int i = 0; i < 8; i++) { h ^= (v >> (8 * i)) & 0xFF; h *= 1099511628211UL; } }
        Mix(seed); Mix((ulong)(uint)team); Mix((ulong)(uint)opp); Mix((ulong)(uint)day); Mix((ulong)(uint)salt);
        h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL; h ^= h >> 31;
        return (h >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>Run 350: the Staff card's line for an assistant coach: how well he runs your tactics when you let him.</summary>
    public static string CoachingWord(int coaching) => coaching switch
    {
        >= 20 => "always makes the right call, rarely misreads",
        >= 15 => "solid, rarely misreads",
        >= 12 => "solid, sometimes misreads",
        >= 8 => "patchy, often misreads",
        _ => "poor, misreads a lot",
    };

    /// <summary>Set up an AI team's tactics for a game against <paramref name="opp"/>. Leaves human-run teams alone.</summary>
    /// <param name="college">Run 194: college rules (the zones and the press are open to the bench).</param>
    public static void Prepare(Team team, Team opp, DateOnly? on, bool college = false, EngineConfig? cfg = null)
    {
        var t = team.Tactic;
        if (!t.Auto && !t.AssistantPlans)
        {
            // K52 (run 463): "keep my system, adjust per opponent": his system and scheme stay; the assistant sets the
            // star matchup and the double for tonight's opponent (his misses and all, as for every call he makes). Review:
            // only the two calls are taken from HisCall, so the assistant's suggestion elsewhere stays his own counter.
            if (t.AssistantMatches && Rotation(team, on).Count > 0) 
            {
                (_, _, t.StarStopperId, t.DoubleStar) = HisCall(team, opp, on, college, cfg);
                if (t.StarStopperId is { } stopper && TheirStar(opp, on, team, college, cfg).star is { } star) OneManEach(t, star.Id, stopper, opp);
            }
            return;
        }
        var rot = Rotation(team, on);
        if (rot.Count == 0) return;
        (t.System, t.Scheme) = PlanFor(team, opp, on, college);
        // The press is the auto coach's own call; a manual coach whose assistant plans keeps his own press setting.
        // SA1 (run 579): an assistant who runs the games calls the press and the roles as well.
        if (t.BenchCalls) t.FullCourtPress = Presses(rot, college);
        if (t.BenchCalls) t.Roles.Clear();
        t.Matchups = null;   // run 349 review: his matchups are by position, with his stopper on their star (the page shows them so)
        (_, _, t.StarStopperId, t.DoubleStar) = HisCall(team, opp, on, college, cfg);   // run 350: the same call the page shows
        if (team.Coach != null) { t.AssistantsMatchups = true; if (t.Auto) t.OwnMatchups = false; }   // run 578: your side's, so a coach who takes the plan back hasn't chosen them
    }

    /// <summary>Run 578 (577's review): the stopper takes their star, so whoever the matchups had on the star takes the stopper's man there: no
    /// defender is left on two men. Only tonight's opponents: the matchups kept for other clubs stay as they are.</summary>
    internal static void OneManEach(Tactic t, int star, int stopper, Team opp)
    {
        if (t.Matchups is not { Count: > 0 } m || m.TryGetValue(star, out int was) && was == stopper) return;
        bool had = m.TryGetValue(star, out int instead);
        foreach (int man in m.Where(x => x.Key != star && x.Value == stopper && opp.Roster.Any(p => p.Id == x.Key)).Select(x => x.Key).ToList())
            if (had) m[man] = instead; else m.Remove(man);
        if (had) m[star] = stopper;
    }

    /// <summary>Put what both teams ran at tip-off on film. Call after both <see cref="Prepare"/> calls.</summary>
    public static void Remember(Team team)
    {
        var t = team.Tactic;
        t.RecentSystems.Add(t.System);
        t.RecentSchemes.Add(t.Scheme);
        if (t.RecentSystems.Count > RecentKept) t.RecentSystems.RemoveRange(0, t.RecentSystems.Count - RecentKept);
        if (t.RecentSchemes.Count > RecentKept) t.RecentSchemes.RemoveRange(0, t.RecentSchemes.Count - RecentKept);
        Familiarity.Record(t);   // K52 (run 463): running a plan is practising it
    }

    /// <summary>
    /// The assistant sets up a human-run team: the system and scheme that suit the roster, everyone in his best role,
    /// no special matchups. The human takes it from there (Auto stays off so nothing changes behind his back).
    /// </summary>
    public static void AssistantSetup(Team team, bool college = false)
    {
        var rot = Rotation(team, null);
        var t = team.Tactic;
        t.System = BestSystem(rot, null, FitLevel.Of(team, college));
        t.Scheme = BestScheme(rot, null, FitLevel.Of(team, college));
        t.FullCourtPress = Presses(rot, college);
        t.Roles.Clear();
        t.StarStopperId = null;
        t.DoubleStar = false;
        t.Matchups = null;   // run 349: "no special matchups"
        t.Auto = false;
    }

    /// <summary>The pressure an assistant plays (every computer coach's: Balanced). His pace is the league's normal (H437).</summary>
    public const int AssistantPressure = 50;

    /// <summary>
    /// Run 347 (danny-assistant-decides-dec5): the head coach hands the plan to his assistant. His own set-up is kept
    /// (<see cref="Tactic.Own"/>, once: a second hand-over keeps the first), then the assistant's plan for
    /// <paramref name="opp"/> is written into the tactic, so every control shows what will be played: the system and
    /// scheme <see cref="PlanFor"/> picks, the system's own plays (every lever Normal), Normal pace, Balanced pressure,
    /// the head coach's matchups (no assignments) and his star call (<see cref="TheirStar"/>). Roles and the press stay
    /// the head coach's. With no game ahead he sets up for the roster (<see cref="BestSystem"/>, <see cref="BestScheme"/>).
    /// Before each game <see cref="Prepare"/> keeps writing the plan for that night's opponent, as before.
    /// </summary>
    public static void HandOver(Team team, Team? opp, DateOnly? on, bool college = false, double paceNormal = Paces.Nba)
    {
        var t = team.Tactic;
        t.Own ??= OwnSetup.Of(t);
        t.AssistantPlans = true;
        WriteHisPlan(team, opp, on, college);
        t.Levers = null;
        t.Assignments = null;
        t.Matchups = null;   // run 349: his matchups are by position, with his stopper on their star
        t.Pace = paceNormal;
        t.DefensiveAggression = AssistantPressure;
    }

    /// <summary>
    /// Run 347: the head coach takes control back. <paramref name="keepHis"/>: the assistant's plan for the next game
    /// stays as his starting point; otherwise his own set-up from before the hand-over comes back. Either way the
    /// kept set-up is dropped.
    /// </summary>
    public static void TakeBack(Team team, Team? opp, DateOnly? on, bool keepHis, bool college = false)
    {
        var t = team.Tactic;
        if (t.AssistantPlans && keepHis) { WriteHisPlan(team, opp, on, college); t.OwnMatchups = false; }   // run 578: his calls for one night aren't the coach's for good
        t.AssistantPlans = false;
        if (!keepHis && t.Own != null) { t.Own.ApplyTo(t); t.AssistantsMatchups = false; }
        t.Own = null;
    }

    /// <summary>
    /// SA1 (run 579, Danny: "is there currently a way to have my assistant handle everything tactical?"): the assistant runs the games. The plan is handed
    /// over as <see cref="HandOver"/> does; the lineup, the roles, the press, halftime and the late game go with it, and the
    /// coach's own are kept (<see cref="OwnSetup.Games"/>) until <see cref="TakeBackGames"/>. Subs and timeouts are the bench's already.
    /// </summary>
    public static void HandOverGames(Team team, Team? opp, DateOnly? on, bool college = false, double paceNormal = Paces.Nba)
    {
        var t = team.Tactic;
        if (team.AssistantRunsGames) return;
        // Already running all but the rotation (the coach set one since): only that is new.
        var games = t.AssistantRuns ? t.Own?.Games : null;
        if (games == null) { games = OwnGames.Of(t); games.HePlanned = t.AssistantPlans && !t.AssistantRuns; }
        if (team.DepthChart is { } chart) { games.Depth = chart; games.Roster = team.Roster.Select(p => p.Id).ToList(); }
        HandOver(team, opp, on, college, paceNormal);
        t.Own!.Games = games;
        t.AssistantRuns = true;
        team.DepthChart = null;
        t.Roles = new();
        var rot = Rotation(team, on);
        if (rot.Count > 0) t.FullCourtPress = Presses(rot, college);
        t.HalftimeAdjust = true;
        t.LateGamePreset = null;
        t.ThreePointEmphasis = t.CrashGlass = t.StarUsage = 50;
    }

    /// <summary>SA1 (run 579): the coach takes his games back. His rotation, roles, press and the rest are as he left them, and so is his plan;
    /// with <paramref name="planToo"/> false the assistant goes on setting the plan for each opponent (null: as it was before the switch). A
    /// rotation he has set since stays.</summary>
    public static void TakeBackGames(Team team, DateOnly? on, bool? planToo = null)
    {
        var t = team.Tactic;
        if (!t.AssistantRuns) return;
        bool plan = planToo ?? t.Own?.Games?.HePlanned != true;
        t.AssistantRuns = false;
        if (t.Own?.Games is { } games)
        {
            games.ApplyTo(t);
            if (team.DepthChart == null && games.Depth is { } chart) Lineups.Restore(team, chart, games.Roster, on);
            t.Own.Games = null;
        }
        if (plan) TakeBack(team, null, on, keepHis: false);
    }

    private static void WriteHisPlan(Team team, Team? opp, DateOnly? on, bool college)
    {
        var t = team.Tactic;
        var rot = Rotation(team, on);
        if (rot.Count == 0) return;
        t.AssistantsMatchups = true;
        if (opp != null)
            (t.System, t.Scheme, t.StarStopperId, t.DoubleStar) = HisCall(team, opp, on, college);
        else
        {
            t.System = BestSystem(rot, null, FitLevel.Of(team, college));
            t.Scheme = BestScheme(rot, null, FitLevel.Of(team, college));
            t.StarStopperId = null;
            t.DoubleStar = false;
        }
    }

    /// <summary>A short scouting report on the next opponent, with what the assistant coach would do about it.</summary>
    public static string ScoutingReport(Team us, Team opp, DateOnly? on, bool college = false, Season.OpponentRead? read = null) => string.Join(" ", ScoutingLines(us, opp, on, college, read));

    /// <summary>H101 (run 112): the report's first sentence, for Home's next-game card. Splitting the joined report on
    /// ". " cut "St. Louis FC" to "St."; the headline is the first line as built.</summary>
    public static string ScoutingHeadline(Team us, Team opp, DateOnly? on, bool college = false) => ScoutingLines(us, opp, on, college, null).FirstOrDefault() ?? "";

    static List<string> ScoutingLines(Team us, Team opp, DateOnly? on, bool college, Season.OpponentRead? seen)
    {
        var oppRot = Rotation(opp, on);
        var ourRot = Rotation(us, on);
        if (oppRot.Count == 0) return new();
        var (theirSystem, theirScheme) = TheirPlan(opp, us, on, college);
        var (star, _) = TheirStar(opp, on, us, college);
        // Run 350: the suggestion is his call (PlanFor/HisCall), so a weak assistant's report carries his misses.
        var (ourSystem, ourScheme, stopperId, dbl) = HisCall(us, opp, on, college);
        var stopper = stopperId is int sid ? ourRot.FirstOrDefault(p => p.Id == sid) : null;
        var lines = new List<string>
        {
            $"{opp.FullName} will likely run {Systems.Name(theirSystem).ToLower()} and play {Systems.Name(theirScheme).ToLower()} defense against us.",
        };
        // K88 (run 532): how sure he is of it.
        if (ReadWord(us) is { Length: > 0 } sure) lines.Add(sure == "Best guess" ? "That's my best guess: I can't be sure until the tip." : $"I'm {sure.ToLowerInvariant()} of that, but they can change it by the tip.");
        // K108 (run 580): with a read, their scorer is the man who has scored; the stopper and the double go to the man their
        // plan runs through, who is named when he is somebody else.
        if (star != null && (seen?.Scorer is not { } top || top == star))
            lines.Add((seen?.Ppg != null ? $"{star.Name} ({star.PrimaryPosition}) is {seen.ScorerIs}. " : $"Their go-to scorer is {star.Name} ({star.PrimaryPosition}). ")
                      + (dbl ? "He dominates their offense: consider doubling him." : "He isn't dominant enough to double; put a stopper on him.")
                      + (stopper != null ? $" Best stopper: {stopper.Name}." : ""));
        else if (star != null)
            lines.Add($"{seen!.Scorer!.Name} ({seen.Scorer.PrimaryPosition}) is {seen.ScorerIs}, but their plan should run through {star.Name} ({star.PrimaryPosition}). "
                      + (dbl ? $"Consider doubling {star.LastName}." : $"Put a stopper on {star.LastName}.") + (stopper != null ? $" Best stopper: {stopper.Name}." : ""));
        // D99 (run 563): a man who plays in a way his position doesn't, and is used for it.
        if (oppRot.FirstOrDefault(p => Unicorns.Playing(p, opp.Tactic.Auto ? Roles.Best(p) : opp.Tactic.RoleOf(p)) != null) is { } rare)
        {
            var gift = Unicorns.Of(rare)!.Value;
            lines.Add($"{rare.Name} ({rare.PrimaryPosition}) {Unicorns.Words(gift)}: " + (gift == UnicornGift.Passer ? "his team-mates get open shots while he is on the floor." : "nobody at his position is used to guarding it."));
        }
        // Run 194: a pressing college opponent is named in the report (the press is chosen from the roster, so it's scoutable).
        if (college && (opp.Tactic.BenchCalls ? Presses(oppRot, true) : opp.Tactic.FullCourtPress))
            lines.Add("Expect them to press full court after every basket: take care of the ball, and a broken press means layups.");
        lines.Add($"Assistant's suggestion: {Systems.Name(ourSystem).ToLower()} on offense, {Systems.Name(ourScheme).ToLower()} on defense"
                  + (college && Presses(ourRot, true) ? ", and press them full court." : "."));
        // K2: the same matchup model as the Tactics page; a poor side says why it's still his pick.
        var read = new MatchupRead(theirSystem, theirScheme, college);
        if (read.Defence(ourScheme) >= MatchupRead.Notable) lines.Add($"{Systems.Name(ourScheme)} is a good answer to {Systems.Name(theirSystem).ToLower()}.");
        if (read.WhySystem(ourSystem) is { Length: > 0 } ws) lines.Add(ws);
        if (read.WhyScheme(ourScheme) is { Length: > 0 } wd) lines.Add(wd);
        // Being predictable has a cost (#267): after three games of the same thing, the other bench has it on film.
        if (!us.Tactic.Auto && (OnFilm(us.Tactic.RecentSystems) || OnFilm(us.Tactic.RecentSchemes)))
            lines.Add($"They've seen us run {Systems.Name(us.Tactic.RecentSystems[^1]).ToLower()} and {Systems.Name(us.Tactic.RecentSchemes[^1]).ToLower()} defense {FilmReadGames} games running and will plan for it; a change would catch them out.");
        return lines;
    }
}

/// <summary>Career ties step 6 (`docs/career-ties-plan.md`): the system and scheme a computer head coach learned from you, and
/// why: he was your assistant (your coaching tree) or he played for you. Not saved: the session sets it each day on his bench
/// (<c>GameSession.SyncTreeLeans</c>) from what the save keeps (the tree's branches and the second-career book).</summary>
public sealed record CoachLean(OffensiveSystem System, DefensiveScheme Scheme, string Coach, string Why);
