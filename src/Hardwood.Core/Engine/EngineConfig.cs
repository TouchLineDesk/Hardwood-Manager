namespace Hardwood.Core.Engine;

/// <summary>
/// Every tunable number in the match engine lives here so calibration never touches sim logic.
/// Defaults are tuned so a league of average generated players reproduces modern NBA averages.
/// </summary>
public sealed class EngineConfig
{
    // Nov 11 (engine dial-in): fewer rim shots and fouled makes lowered FG% to .451; two-point zones up 0.04-0.05.
    // --- Make probability: logit = ZoneBase + SkillBeta*(skill-11) - ContestBeta*(contest-11) - FatigueBeta*(1-energy) + Home*home
    // Two-point zones down another 0.02-0.03 (Nov 10): the late-game catch-up push lifted FG% to .486-.488 (critic review #3).
    // Lowered 0.065 across the board (Nov 9): roles and fitting systems steer shots to players' strengths, and the
    // players taking most shots are usually the happiest (morale); together FG% +1.2 pts before this.
    // H271 + H581 (run 443): the 48-minute game's two-point zones +0.11, with the shooting knee below, so the league keeps
    // its points while the best shooters come back to earth. College and 40-minute games keep the old bases
    // (OutsideNbaZoneBaseLogit).
    public double[] ZoneBaseLogit { get; set; } =
    {
        0.375,  // Rim           ≈ 65% after shooter selection bias (review #4: the rebalanced systems drive more)
        -0.315, // ShortMid      ≈ 44%
        -0.435, // LongMid       ≈ 41%
        -0.535, // CornerThree   ≈ 39% (run 19, #255: +0.05 with the skill term at 0.75)
        -0.715, // AboveBreak3   ≈ 35%
    };
    /// <summary>H271 + H581 (run 443): the bases college and every 40-minute game (FIBA clubs at full detail, national teams)
    /// were tuned on, kept for them.</summary>
    public double[] OutsideNbaZoneBaseLogit { get; set; } = { 0.265, -0.425, -0.545, -0.535, -0.715 };
    public double SkillBeta { get; set; } = 0.060;
    /// <summary>
    /// Run 19 (#255): the skill term on threes counts this much of <see cref="SkillBeta"/>. The best volume shooters made
    /// .43-.45 on 10-12 attempts a game, and the season threes leader made 424-462 (NBA 240-402).
    /// </summary>
    /// Run 20 (#259, Danny's D15 B): loosened from 0.75 to 0.85, so the leader makes about 350-395 and Curry's 402 falls now and then.
    public double ThreeSkillShare { get; set; } = 0.85;
    /// <summary>
    /// Run 19 (#255): a player's three-point tendency counts in full up to this rate; above it, only
    /// <see cref="ThreeRateAboveKnee"/> of each extra point counts, so the most trigger-happy shooters don't take
    /// three-quarters of their shots from deep at star usage.
    /// </summary>
    public double ThreeRateKnee { get; set; } = 45;
    /// Run 20 (#259, D15 B): 0.4 -> 0.7.
    public double ThreeRateAboveKnee { get; set; } = 0.7;
    /// <summary>
    /// Run 19 (#255): after this many three-point attempts in a game, each further attempt makes another three
    /// <see cref="ThreeGameDecay"/> less likely (multiplicatively), as defences run him off the line. 0 = off.
    /// </summary>
    /// Run 20 (#259, D15 B): 8 -> 9.
    public int ThreeGameKnee { get; set; } = 9;
    /// <summary>U3 (run 481, H666): the three-point rate (a share of his shots) above which a big role's three multipliers start
    /// to rise toward 1, and how many points later they reach it (see <c>GameSimulator.RoleZone</c>).</summary>
    public double StretchRateFrom { get; set; } = 15;
    public double StretchRateSpan { get; set; } = 10;
    /// <summary>U3 part 2 (run 482, H666): the share of a three-point shooter's own offensive-rebounding pull left on his miss
    /// (he is 24 feet out, not in the pack). 1 = the old engine.</summary>
    public double ThreeShooterCrashShare { get; set; } = 0.3;
    /// <summary>Run 482 (CI): college keeps the game it was tuned on (K11's profile; the conference styles' quick-sim scale
    /// reads the full engine, run 96): no stretch rule (a rate can't pass 100) and a college shooter keeps his whole pull on
    /// his own miss. H666 is the pros' and FIBA's; college stretch bigs are a later item.</summary>
    public double CollegeStretchRateFrom { get; set; } = 100;
    public double CollegeThreeShooterCrashShare { get; set; } = 1.0;
    public double ThreeGameDecay { get; set; } = 0.2;
    /// <summary>D100 (run 565): how much of a shooting role's zone mix (Spot-up Shooter, 3-and-D Wing, Stretch Big) counts on top of the player's own
    /// three-point rate. In full, a man who really takes 57% of his shots from three took 70% (seeds 31, 77: 3-and-D wings 66% for a real 51%), and
    /// 19-22 men tried eight a game (13 really). The 48-minute game only; the others keep 1.</summary>
    public double ShooterRoleLean { get; set; } = 0.3;
    /// <summary>H271 + H581 (run 443): shooting skill counts in full up to this rating; above it only
    /// <see cref="ShotSkillAboveKnee"/> of each further point counts (a great shooter is still the best, but the top of
    /// the scale no longer turns volume guards into 55% shooters). 99 = off.</summary>
    /// Measured with `hardwood boxline` (seeds 2026/77/31, main → 13/0.4 with the bases and three rate below and
    /// <see cref="UsageSharpness"/> 1.2): league 3P% 37.1/37.7/36.9 → 35.6/36.0/35.7 (real 2024-25 35.9); 28+ scorers
    /// 10/10/7 → 4/5/6 (real 4); shooters on 5+ threes a game at .400+ 35/37/28 → 12/15/7; 7+ threes a game on .520+ from
    /// the field 3/5/6 → 1/0/0; points 111.3/112.0/111.0 → 111.0/111.2/110.9. College and 40-minute games: off.
    public double ShotSkillKnee { get; set; } = 13;
    public double ShotSkillAboveKnee { get; set; } = 0.4;
    /// <summary>H615 (run 464): at the rim, the share of finishing skill above the knee that counts. 0.4 left the bigs who
    /// grew to CA 180+ at .600–.630 on 22 shots (Duren .633, Jokić .603; real high-volume bigs .55–.60); 0.2 gives .55–.61
    /// with league FG% and points unchanged (audit 4 seasons, seed 77: .475 → .473, 111.0 → 111.0).</summary>
    public double RimSkillAboveKnee { get; set; } = 0.2;
    public double ContestBeta { get; set; } = 0.060;
    public double FatigueBeta { get; set; } = 0.55;
    public double HomeLogit { get; set; } = 0.07;
    /// <summary>What the visitors' shots lose on the road: nothing in the pros, where all of the home edge is <see cref="HomeLogit"/>.</summary>
    public double AwayLogit { get; set; }
    /// <summary>H1080 (run L6): college's home edge, for a building of scale 1 (<see cref="Model.Rules.HomeScale"/>), so that the engine plays the
    /// points the arena's page says (<see cref="Model.Rules.HomePoints"/>, 2.5 at scale 1). <see cref="HomeLogit"/> alone was worth about 1.2. What is
    /// added to it is split between the home side and the visitors, so that the two together score as many points as before. Measured with pairs
    /// of programs drawn at random and played at both places.</summary>
    public double CollegeHomeLogit { get; set; } = 0.1075;
    public double CollegeAwayLogit { get; set; } = -0.0375;
    /// <summary>
    /// Score effects: make-probability logit change per point of lead (minus when ahead, plus when behind; capped at 25).
    /// Real leads shrink (the leader relaxes and rests starters, the trailer pushes); without this, single games were
    /// ~45% more random than the NBA's ±12-13 points around expectation (balance audit, Nov 9).
    /// </summary>
    public double ScoreEffectPerPoint { get; set; } = 0.010;
    /// <summary>Per-game, per-player random form; scaled by (21 - Consistency).</summary>
    public double FormSd { get; set; } = 0.035;
    /// <summary>K21 (run 163): a team-wide shooting night per game, in shot logits (0 = none; set from <see cref="Model.Rules.TeamFormSd"/>).</summary>
    public double TeamFormSd { get; set; }

    // --- Free throws
    public double FtBaseLogit { get; set; } = 1.12; // ≈ 78%
    public double FtSkillBeta { get; set; } = 0.09;

    // --- Possession flow
    /// <summary>H394 (run 389, Danny's approval #1613): 0.118 → 0.134. The NBA turned it over 12.9-13.1 times a team-game
    /// (real 2024-25 about 14.6); now 14.5-14.7 on seeds 2026, 77 and 31. College keeps <see cref="CollegeTurnoverBase"/>.</summary>
    public double TurnoverBase { get; set; } = 0.134;
    public double TurnoverSkillBeta { get; set; } = 0.0085; // per point of (ball security - defence pressure)
    public double LiveBallTurnoverShare { get; set; } = 0.58;
    /// <summary>H609 (run 465): who gets the steal on a live-ball turnover. Each defender on the floor is weighted
    /// steal^<see cref="StealRatingPower"/> × (1 + gamble/100)^<see cref="StealGamblePower"/> × <see cref="StealRepeatDecay"/>^(his
    /// steals so far tonight). Before: 2 / 1 / 1, so a star's steal rating (17-20, dealt by ability) beat a specialist's gamble
    /// and 9-17 men averaged 2.0+ (real 2024-25 about 3), Brunson 2.1 (real under 1). The gamble tendency comes from his real
    /// steal rate, so it now carries more of the choice; the decay (H599) stops one man taking a hot night to 11-12.
    /// College and 40-minute games keep the old weights (<see cref="OutsideNbaStealWeights"/>).</summary>
    public double StealRatingPower { get; set; } = 1.2;
    public double StealGamblePower { get; set; } = 5.0;
    public double StealRepeatDecay { get; set; } = 0.7;
    /// <summary>H609 (run 465): the old thief weights (rating power, gamble power, repeat decay) for college and every 40-minute game.</summary>
    public static readonly (double Rating, double Gamble, double Decay) OutsideNbaStealWeights = (2.0, 1.0, 1.0);
    public double NonShootingFoulRate { get; set; } = 0.065;
    public double[] ShootingFoulRateByZone { get; set; } = { 0.175, 0.065, 0.040, 0.016, 0.016 };
    /// <summary>A fouled shot goes in at this share of its normal chance (Nov 11: and-ones were 4-8 a team a game).</summary>
    public double AndOneRate { get; set; } = 0.45;
    /// <summary>H394 (run 389): 0.205 → 0.245. Offensive rebounds were 9.4-9.7 a team-game (real 2024-25 about 11.3,
    /// defensive 35 against 33); now 11.1-11.3. College keeps <see cref="CollegeOffensiveReboundBase"/>.</summary>
    public double OffensiveReboundBase { get; set; } = 0.245;
    /// <summary>Share of misses that become a team rebound or go out of bounds (no individual credit, possession flips).</summary>
    public double TeamReboundShare { get; set; } = 0.08;
    public double ReboundSkillBeta { get; set; } = 0.012;
    /// <summary>H537 (run 406, D86 A): which man on the floor gets a rebound is drawn by (rebounding + size)^power. At 2
    /// the boards went to the same few bigs (16-18 NBA players at 12+ a game, leader 15+; real 2024-25 about 3-6 and 14).
    /// College keeps <see cref="CollegeReboundSharePower"/>.</summary>
    public double ReboundSharePower { get; set; } = 1.5;
    public double CollegeReboundSharePower { get; set; } = 2.0;
    /// <summary>D98 (run 561): the share of missed, unfouled shots at the rim and from mid-range that are blocked by five men who weigh 1
    /// each (a Block rating of 10). Blocks are only ever drawn on a miss, so they never move a field-goal percentage. Were 0.26 and
    /// 0.06: 3.4-3.5 blocks a team (real 2025-26: 4.8), nearly all by the bigs; now about 4.8.</summary>
    public double BlockRateRim { get; set; } = 0.37;
    public double BlockRateMid { get; set; } = 0.095;
    /// <summary>D98 (run 561): how much of the five's summed weight reaches the team's total. Kept low on purpose: a made-up man's Block
    /// rating runs about a third above a real one's of his level, so at 0.35 the NBA went from 4.8 blocks a team to 5.9 in five
    /// seasons as they came in, and at 1 the leagues abroad block 6 to 7. At 1 the real players fit a little better (r .97, not .94).</summary>
    public double BlockTeamSlope { get; set; } = 0.15;
    /// <summary>D98 (run 561): a man's weight is (his Block rating / 10) to this power. <c>RealPlayers.BlockCurve</c> is close to its
    /// inverse (1 / 0.55 = 1.8); a little steeper, so centres stay where they were beside guards who now block too.</summary>
    public const double BlockRatingPower = 2.2;
    /// <summary>D98 (run 561): both rates times this in college and in the 40-minute game abroad, so the engine blocks about the 3.3 a team
    /// a game that a quick result does (<c>QuickSim</c>).</summary>
    public const double CollegeBlockScale = 0.90, FortyMinuteBlockScale = 0.75;
    /// <summary>H94 (run 109): how much likelier the man on the ball is than a helper to be the blocker (rim, mid-range).</summary>
    public double BlockOnBallRim { get; set; } = 1.5;
    public double BlockOnBallMid { get; set; } = 3.0;

    /// <summary>How strongly shots go to the players best at creating them (exponent on usage). Higher = stars take more shots.</summary>
    // Players as people (decision #64): a delighted player (morale 100) shoots this much better (logit) than a
    // content one (60), a miserable one (20) this much worse; same scale for team chemistry. Kept small: winning makes
    // players happy, so a bigger effect fed dynasties (balance audit, Nov 9: 3 champions in 10 years at 0.04/0.03).
    public double MoraleLogit { get; set; } = 0.02;
    public double ChemistryLogit { get; set; } = 0.015;
    /// <summary>Turnover probability change per 40 points of chemistry above/below 60.</summary>
    public double ChemistryTurnover { get; set; } = 0.002;

    // Tactics (decisions #58-61).
    /// <summary>Logit added to every shot per unit of system fit above 0.5 (offense), and subtracted per unit of scheme fit (defense).
    /// D82 B (run 403, Danny's approval #1611): 0.32 (was 0.16), with <see cref="MatchupLogit"/> 2, so a plan counts about twice
    /// what it did (`hardwood planrange`, seed 2026: the best plan over Balanced/man 1.35 → about 2 net points per 100).</summary>
    public double SystemFitLogit { get; set; } = 0.32;
    public double SchemeFitLogit { get; set; } = 0.32;
    /// <summary>D82 B (run 403): the scale on <see cref="Tactics.Matchup"/>'s table (system v scheme) as shot logit in the pros.
    /// The table keeps its relative values (the labels, thresholds and the AI's sums read it unscaled, and the fit logits went
    /// up by the same factor, so every bench picks the same plan as before); the engine multiplies by this.</summary>
    public double MatchupLogit { get; set; } = 2.0;
    /// <summary>D82 B (run 403): college keeps its old matchup weight (and <see cref="Tactics.CollegeSystemFitScale"/> keeps its
    /// old fit logit): measured with `hardwood planrange --college`, a college bench's best plan is worth no more than
    /// Balanced/man (its plan weighs fit at the pros' rate, run 351's review M1), so raising the stakes there waits on that.</summary>
    public double CollegeMatchupLogit { get; set; } = 1.0;
    /// <summary>K52 (run 463): shot logit per unit of familiarity above the league's usual (<see cref="Familiarity"/>), the
    /// offence's with its system less the defence's with its scheme. Measured with `TacticsLab`.</summary>
    public double FamiliarityLogit { get; set; } = 0.1;
    /// <summary>Logit per role-suitability star above 3 for the shooter.</summary>
    public double RoleFitLogit { get; set; } = 0.015;
    /// <summary>D99 (run 563): a rare player used for his gift (<see cref="Unicorns"/>), in contest points: what a big man who passes like a guard is worth
    /// to each team-mate's shot, and what a man who scores in a way his position isn't guarded for is worth to his own.</summary>
    public double UnicornPassEdge { get; set; } = 1.5;
    public double UnicornOwnEdge { get; set; } = 2.5;
    /// <summary>Doubled star: his shot share is multiplied by this; he faces this much extra contest; his teammates this much less.</summary>
    public double DoubleStarUsage { get; set; } = 0.85; // H105 (run 113): 0.65 → 0.85, applied before the shot-share cap, so a capped star loses only a few shots; at 0.65 after the cap, Gilgeous-Alexander (doubled most nights) fell out of the top 10
    public double DoubleStarContest { get; set; } = 2.0;
    public double DoubleStarOpenLook { get; set; } = 1.2;
    /// <summary>TX4 (run 333): matchup assignments. Off "head coach decides" only; a team with none set plays exactly as before.
    /// The share of a shooter's shots taken on by the defender assigned to his kind of player (the rest: help and switches).</summary>
    public double AssignedGuardShare { get; set; } = 0.85;
    /// <summary>TX4: a Free safety caught on the ball away from the rim closes out late: this much less contest.</summary>
    public double FreeSafetyCloseout { get; set; } = 1.5;
    /// <summary>TX4: each Free safety on the floor adds this much to the rim contest (half on short twos).</summary>
    public double FreeSafetyRimHelp { get; set; } = 0.6;
    /// <summary>TX4: a Shooter-assigned defender on the marked shooter's three stays home: this much more contest.</summary>
    public double ShooterStaysHome { get; set; } = 2.0;   // the double team's extra contest (A/B, run 333: 1.2 moved his 3P% under a point)
    /// <summary>TX4: each Shooter-assigned defender on the floor helps less: this much off the rim contest (half on short twos).</summary>
    public double ShooterRimHelp { get; set; } = 0.3;
    /// <summary>TX4: the marked shooter's shot weight while a Shooter-assigned defender is on the floor (denied catches).</summary>
    public double ShooterDenial { get; set; } = 0.85;
    /// <summary>TX4: a Ball handler-assigned defender counts this many times in the turnover pressure average.</summary>
    public double BallHandlerPressureWeight { get; set; } = 2.0;
    /// <summary>Fourth-quarter catch-up: shot logit for a side trailing by <see cref="CatchUpMinLead"/> to
    /// <see cref="CatchUpMaxLead"/> (and <see cref="CatchUpLeaderShare"/> of it off the side leading).
    /// H432 (run 387, Danny's approval #1613): was 0.40 on every lead of 6+, which squeezed every lead in the fourth
    /// (NBA margin 10.2 after three, 8.3 at the end; 5.9% won by 20+). Now 0.20 on leads of 6-10: 10.2 → 11.2, 15.2%.</summary>
    public double CatchUpLogit { get; set; } = 0.20;
    /// <summary>H432 (run 387): the smallest lead the catch-up works on.</summary>
    public int CatchUpMinLead { get; set; } = 6;
    /// <summary>H432 (run 387): the biggest lead the catch-up works on. Past it the game is slipping away rather than
    /// close: garbage time rests the leader's rotation instead (<see cref="BlowoutMargin"/>).</summary>
    public int CatchUpMaxLead { get; set; } = 10;
    /// <summary>H432 (run 387): the share of the catch-up taken off the side that leads.</summary>
    public double CatchUpLeaderShare { get; set; } = 0.7;
    /// <summary>H432 (run 387): college keeps its own catch-up (the last 10 minutes, every lead of 6+, C4 step 0, #187):
    /// its margins and March were tuned on it, and a livelier March is its own approved slice (K64).</summary>
    public double CollegeCatchUpLogit { get; set; } = 0.40;
    public int CollegeCatchUpMaxLead { get; set; } = 999;
    /// <summary>H105: a star's shot weight is 1 + (CA - floor) / scale above the floor, at most +cap. Absolute, not
    /// relative to teammates, so a thin team's best player gains nothing from being the best of a thin team.</summary>
    public double StarAbilityFloor { get; set; } = 155;
    public double StarAbilityScale { get; set; } = 20;
    /// <summary>The most the star term adds (×1.7 at CA 169+ with the neutral Star usage; the slider scales it): uncapped, ten seasons of development took leaders to 40+ ppg.</summary>
    /// H615 (run 464): 1.0 → 0.7. Bigs who grew to CA 180+ took 23–25 shots and scored 34–38 a game from season two. The
    /// audit's new rows (`audit --seasons 8`, seeds 31/77/2026, main → this with <see cref="RimSkillAboveKnee"/> and the
    /// coasting rule): 33+ scorers a season 1.38/1.25/1.00 → 0.25/0.50/0.25, best big 34.4/34.7/34.2 → 32.1/32.7/31.5,
    /// scoring leader 33.6/34.3/33.4 → 31.8/32.4/31.8. 0.5 left the leaders at 30.6–32.0.
    public double StarAbilityCap { get; set; } = 0.7;
    /// <summary>H105: the soft cap on one player's share of the five's shots (see GameSimulator.SoftCapShare) and the part
    /// of the share above it that he keeps.</summary>
    /// <remarks>H394 (run 389) tried 0.25 with <see cref="StarShareBonus"/> 0.09: first-season 28+ scorers 7 / 10 / 5 →
    /// 3 / 7 / 4 (seeds 2026 / 77 / 31), but over 10 seasons the count was the same (6 a season, 3-9 → 4-8) and the real-wins
    /// correlation fell (seed 77: 0.87 → 0.79). Kept at 0.28 / 0.05.</remarks>
    public double MaxShotShare { get; set; } = 0.28;
    public double ShotShareOverCap { get; set; } = 0.25;
    /// <summary>H105: a star's cap is higher by this much per unit of his star term (so up to +StarAbilityCap times it).</summary>
    public double StarShareBonus { get; set; } = 0.05;

    /// <summary>H394 (run 389): college keeps the box line it was tuned on (K11's `collegebox`, March); the pros'
    /// turnovers and offensive rebounds moved without it.</summary>
    public double CollegeTurnoverBase { get; set; } = 0.118;
    public double CollegeOffensiveReboundBase { get; set; } = 0.205;

    /// <summary>H453 (run 402): the weight of shot creation in a player's own shot volume (was 1.2). With
    /// <see cref="RoleUsagePower"/> 0.5, real-world seasons (seeds 2026/77/31) match real shots per 36 at r 0.76/0.72/0.66
    /// (was 0.67/0.62/0.53), a club's real top two hold its first option at 28/28/28 of 32 (was 27/28/23), and 28+ scorers
    /// go 6/10/8 → 5/5/5 (real 3–7). 2.5–3.0 with lighter three/handle weights measured the same.</summary>
    public double ShotCreationUsageWeight { get; set; } = 2.0;
    /// <summary>H453 (run 402): how hard a role steers the shots: its usage multiplier is raised to this (1 = in full, as
    /// before). At 0 roles stop moving shots (r 0.77) and a coach's role change does nothing; 0.5 keeps it a lever
    /// (Post Scorer v Rim Protector 1.48×, was 2.2×).</summary>
    public double RoleUsagePower { get; set; } = 0.5;
    /// <summary>H537 (run 406, D86 A): 1.4 → 1.3. A real-world first season had 7/9/6 players at 28+ points (seeds 2026, 77,
    /// 31; real 3-7); now 7/7/5. College keeps <see cref="CollegeUsageSharpness"/>.</summary>
    /// H581 (run 443): 1.3 → 1.2 with the shooting knee (28+ scorers had drifted back to 10/10/7; now 4/5/6). 40-minute
    /// games keep <see cref="FortyMinuteUsageSharpness"/>.
    public double UsageSharpness { get; set; } = 1.2; // H105 (run 112): 1.65 → 1.4 with the star term; earlier: 1.75 still gave 36-37 ppg leaders on some seeds (Nov 10, fixed PA); 2.0 gave 36-37 ppg leaders once the world kept its stars (critic review #2, Nov 10); // 1.6 left the best player near 24 ppg; 2.2 gave 37 ppg with the soft cap; audit Nov 9
    public double CollegeUsageSharpness { get; set; } = 1.4;
    public double FortyMinuteUsageSharpness { get; set; } = 1.3;

    // --- Assists: share of made shots that are assisted, by zone
    public double[] AssistedShareByZone { get; set; } = { 0.57, 0.46, 0.49, 0.92, 0.80 };

    // --- Shot zone mix (league baseline, before player tendencies)
    // Run 19 (#255): rim 0.285 ×0.94 and mid-range ×1.06, so the threes the knee takes away don't all become rim shots.
    // H271 + H581 (run 443): the 48-minute game's threes ×1.15 (3PA 31.4 → 33.6 a team, real 37.6), so a cooler league
    // still scores. College and 40-minute games keep OutsideNbaZoneBaseWeight. D100 (run 565): ×1.1 with ShooterRoleLean 0.3, so a team's threes stay
    // where they were (35.6/35.9/35.9 → 35.3/34.8/35.7 a game, seeds 31/77/2026).
    public double[] ZoneBaseWeight { get; set; } = { 0.2679, 0.2014, 0.1272, 0.1265, 0.3795 };
    public double[] OutsideNbaZoneBaseWeight { get; set; } = { 0.2679, 0.2014, 0.1272, 0.10, 0.30 };

    // --- Clock and fatigue
    public double SecondsPerPossessionSd { get; set; } = 5.0;
    public double TransitionSeconds { get; set; } = 7.0;

    /// <summary>The share of defensive rebounds run out in transition when the side that missed crashes the glass at the
    /// middle (50).</summary>
    public double RunOutShare { get; set; } = 0.18;

    /// <summary>#1350 (run 405): crashing the glass leaves fewer men back. The run-out share moves by this much per 50 points
    /// of the missing side's offensive glass slider away from 50 (100: +this, 0: −this).</summary>
    public double GlassRunOut { get; set; } = 0.15;

    /// <summary>#1350 (run 405): an aggressive defence fouls more. Every foul the defence commits (shooting and common) is
    /// scaled by 1 + this × (aggression − 50) / 50.</summary>
    public double AggressionFouls { get; set; } = 0.3;

    /// <summary>#1350 (run 405): the first shot of the trip after a defensive rebound (a run-out or not) is contested this
    /// much less against a side that crashed the glass at 100, and this much more against one that got everyone back (0);
    /// linear in between, nothing at 50.</summary>
    public double GlassBackEdge { get; set; } = 3.0;

    /// <summary>#1350 (run 405): college's <see cref="AggressionFouls"/> and <see cref="GlassBackEdge"/>. College pressure
    /// forces almost twice the turnovers (its talent scale) and its bonus comes sooner, so its prices are set on their own
    /// (`hardwood slidercost --college`).</summary>
    public double CollegeAggressionFouls { get; set; } = 0.45;
    public double CollegeGlassBackEdge { get; set; } = 2.2;
    /// <summary>D83 A (run 380, Danny's chat Dec 9): a half-court trip after a defensive rebound (one the side doesn't run
    /// out) takes this share of the pace's mean trip. Real SportVU 2015-16: the first shot comes 9.5 s after a defensive
    /// rebound (27% inside 7 s) against 14.2 s after a make; the engine had 13.3 s (15%) for both kinds of trip.</summary>
    public double ReboundTripShare { get; set; } = 0.72;
    /// <summary>D83 A: the share of half-court trips that follow a defensive rebound assumed before a game has its own
    /// count (weighted as <see cref="ReboundTripPriorWeight"/> trips). The other half-court trips are stretched by
    /// 1 + r(1 − <see cref="ReboundTripShare"/>)/(1 − r), r the game's share so far, so the game keeps its possessions in
    /// every league: what the rebound trips save is spent in the half court, pace for pace. No random number is drawn.</summary>
    public double ReboundTripPrior { get; set; } = 0.31;
    public double ReboundTripPriorWeight { get; set; } = 20;
    /// <summary>D84 B (Danny's chat Dec 9, built run 409): how much of the D83 stretch the other half-court trips take.
    /// 1 keeps the game's possessions at the pace's (what the rebound trips save is spent in the half court; a trip after a
    /// make then took 16.7 s to its first shot, real SportVU 14.2 s); 0 leaves those trips at the pace's own mean trip, so
    /// both kinds of trip match real timing and the game has about 8% more possessions (and points). The 48-minute game (NBA
    /// rules) plays at 0; college and the 40-minute FIBA games keep 1 (<see cref="CollegeHalfCourtStretch"/>): their paces
    /// are fitted to real possessions (college conferences, run 212's World Cups).</summary>
    public double HalfCourtStretch { get; set; } = 0.0;
    public double CollegeHalfCourtStretch { get; set; } = 1.0;
    /// <summary>D91 C (Danny's notebook `danny-d91-c-dec12`, run 412): the game clock runs while a shot is in the air and
    /// while the rebound is fought for, as it does in a real game (time to the first shot, which the trip draws, stops at the
    /// release). 1 charges <see cref="LiveBall"/>'s flight and rebound to the clock; 0 left them off (the clock stood still
    /// through them, and the 48-minute game played about 108 possessions a side, real ~99). The 48-minute game (NBA rules)
    /// plays at 1; college and the 40-minute FIBA games keep 0 (<see cref="CollegeLiveBallClock"/>) until their paces are
    /// refitted with it. Free throws, timeouts and whistles stop a real clock, so they are never charged. No random draw.</summary>
    public double LiveBallClock { get; set; } = 1.0;
    /// <summary>D91 C part 3 (run 415): college and the 40-minute FIBA games run the live-ball clock too, with
    /// <see cref="LiveBallTripCredit"/> keeping their fitted paces.</summary>
    public double CollegeLiveBallClock { get; set; } = 1.0;
    /// <summary>D91 C part 3 (run 415): how much of the live-ball time a game has charged so far comes back off each
    /// half-court trip's mean (time to the first shot). College and the 40-minute FIBA games are fitted to real possession
    /// counts, so they take it back (0.95, <see cref="CollegeLiveBallTripCredit"/>: 1 overshot their possessions by about
    /// 0.5%, the late-game trips that skip the draw) and keep their paces with the clock running through flights and
    /// rebounds; the 48-minute game takes none (0: D91 C's real NBA pace comes from that clock).
    /// The credit per trip is (live-ball seconds charged + <see cref="LiveBallCreditPrior"/> × w) / (half-court trips + w),
    /// w = <see cref="ReboundTripPriorWeight"/>: transition trips' flights are paid back by the half court too. No random draw.</summary>
    public double LiveBallTripCredit { get; set; } = 0.0;
    public double CollegeLiveBallTripCredit { get; set; } = 0.95;
    /// <summary>D91 C part 3: the live-ball seconds a half-court trip is assumed to carry before a game has its own count
    /// (run 415's measure: about 2.0 in college and the FIBA games).</summary>
    public double LiveBallCreditPrior { get; set; } = 2.0;
    public double EnergyDrainPerPossession { get; set; } = 0.0045;
    public double EnergyRecoverPerPossession { get; set; } = 0.0055;
    public double SubOutEnergy { get; set; } = 0.70;
    public double SubInMinEnergy { get; set; } = 0.85;
    public int RotationSize { get; set; } = 10;
    /// <summary>Target minutes per rotation slot (starters first, best to worst), summing to 240.</summary>
    public double[] TargetMinutesBySlot { get; set; } = { 36, 34, 32, 30, 27, 24, 20, 16, 12, 9 };
    public double RegulationMinutes { get; set; } = 48;
    /// <summary>How far ahead of his minutes pace a player may run before he is pulled.</summary>
    public double MinutesSlackSeconds { get; set; } = 120;
    /// <summary>Fourth-quarter margin (at 0:00, growing 1.5/min earlier) at which the deep bench comes in.</summary>
    public int BlowoutMargin { get; set; } = 18;
    /// <summary>How long a hand-picked live lineup is protected from automatic substitutions (game seconds).</summary>
    public double ManualLineupHoldSeconds { get; set; } = 240;

    // --- Injuries: per player-game probability at 30 minutes for an average player.
    /// <summary>H357 (run 391): the pros' rate. At 0.011 a club had about 7 injuries and lost 34-42 games a season, and 177-189
    /// players played all 82 (real 2024-25: 11 of 569; clubs lost 273-536 games). Pro clubs everywhere (the NBA, its pyramid and
    /// abroad) use this; college keeps <see cref="CollegeInjuryBaseRate"/> and national tournaments the old rate.</summary>
    public double InjuryBaseRate { get; set; } = 0.04;
    /// <summary>H357 (run 391): college keeps the rate it had (about 7 injuries a team over a 30-game season's minutes).</summary>
    public double CollegeInjuryBaseRate { get; set; } = 0.011;
    /// <summary>H357 (run 391): national tournaments' call-up roll (<c>Callups.RollInjuries</c>) keeps the rate it had.</summary>
    public double TournamentInjuryBaseRate { get; set; } = 0.011;
    /// <summary>H357 (run 391): the pros' weight on the Severe and season-ending kinds, so that the extra injuries are mostly
    /// knocks and strains and a career doesn't pick up the attribute loss of every extra roll.</summary>
    public double SevereInjuryWeightScale { get; set; } = 0.6;
    /// <summary>H357 (run 391): a pro injury keeps a man out at least this many days, so a knock costs the next game (games
    /// come every one to three days; a one-day illness used to heal before the next tip-off and cost nothing).</summary>
    public int InjuryMinDays { get; set; } = 3;
    /// <summary>D90 (run 427, Danny's number): a pro knock or strain (Minor and Moderate kinds) keeps a man out this many times
    /// the catalogue's days (with <see cref="SevereInjuryDaysScale"/>), so a club loses about 200 games a season to injury
    /// (it was about 120; real 2024-25 273-536). The count of injuries (and so the lasting attribute loss) and the season-ending kinds are unchanged; college and
    /// national tournaments keep the catalogue's days. Measured with <c>hardwood availability --days</c>.</summary>
    public double InjuryDaysScale { get; set; } = 2.3;
    /// <summary>D90 (run 427): a pro Severe injury (not season-ending) keeps a man out this many times the catalogue's days;
    /// a scaled knock or strain stops a day short of the shortest scaled Severe stay, so the labels keep their order.</summary>
    public double SevereInjuryDaysScale { get; set; } = 1.4;
    /// <summary>H357 (run 391): a computer coach's nights off for fit men (<c>Lineups.Sits</c>), pro games only, October to
    /// March (a coasting club's April nights too, H616). The ninth and tenth men sit this share of nights on a coach's decision.</summary>
    public double CoachDecisionChance { get; set; } = 0.30;
    /// <summary>H357 (run 391): a veteran in the top eight rests 5% of nights at 32, 1.5 points more a year, at most 15%.</summary>
    public double VeteranRestBase { get; set; } = 0.05;
    public double VeteranRestPerYear { get; set; } = 0.015;
    public double VeteranRestMax { get; set; } = 0.15;
    /// <summary>H357 (run 391): a club's two best rest at least this share of nights (load management).</summary>
    public double StarRestChance { get; set; } = 0.03;
    /// <summary>H616 (run 464): computer clubs won 70+ in 5 of 12 real-world seasons (real: once in ten). A club on a pace of
    /// this win share or better after <see cref="CoastFromGames"/> games has the top seed all but won, and its coach rests his
    /// three best <see cref="CoastRestChance"/> of nights to the end of the regular season (April included), as real top
    /// seeds do. Only the 48-minute pro game's computer clubs; your club never. Measured (`audit --seasons 8`, seeds
    /// 31/77/2026, with the star ceiling): .780/55/0.30 left 70+ seasons at 3 of 24 (main 3 of 24); .760/50/0.50 gives 1 of
    /// 24 and the best record 63/62/64 (main 66/67/65).</summary>
    public double CoastPace { get; set; } = 0.76;
    public int CoastFromGames { get; set; } = 50;
    public double CoastRestChance { get; set; } = 0.50;

    // --- S3 (run 504, Danny Dec 21: "Fatigue needs to be a mechanic throughout the game"): tiredness carries between games
    /// <summary>S3 (run 504): tiredness carries from one game to the next (<see cref="Tiredness"/>). Off plays every game fresh,
    /// as before (the A/B's "before").</summary>
    public bool TirednessCarries { get; set; } = true;
    /// <summary>S3: the tiredness a night adds at three-quarters of the game's minutes (36 in the NBA, 30 in FIBA), before his
    /// stamina (a 20 carries 0.7 of it, a 10 the whole, a 1 about 1.27).</summary>
    public double TiredPerGame { get; set; } = 0.16;
    /// <summary>S3: the tiredness a full day off takes away, before his natural fitness (a 20 1.2×, a 10 1.0×, a 1 0.82×) and age
    /// (0.85× from 32, 0.7× from 35). A night's load is gone after about two days off.</summary>
    public double TiredRecoverPerDay { get; set; } = 0.075;
    /// <summary>S3: a tired man starts the game this far below full energy (his tiredness, at most this), and can't get back
    /// above it on the bench: he shoots and defends a little worse, and the bench sits him sooner.</summary>
    public double TiredEnergyCap { get; set; } = 0.15;
    /// <summary>S3: a tired man's injury chance tonight is (1 + this × his tiredness) times the usual.</summary>
    public double TiredInjuryWeight { get; set; } = 2.5;
    /// <summary>S3: a computer coach's rest nights follow tiredness: a man at or above <see cref="TiredRestFrom"/> rests
    /// <see cref="TiredRestBoost"/> times as often as the old rate, a fresh one <see cref="FreshRestCut"/> times (about the same
    /// nights a season, moved onto the second of back-to-backs).</summary>
    public double TiredRestFrom { get; set; } = 0.04;
    public double TiredRestBoost { get; set; } = 3.5;
    public double FreshRestCut { get; set; } = 0.65;
    /// <summary>S3: a quick result's strength loses this share of a tired man's ability per point of tiredness (a 0.1 costs 2%).</summary>
    public double QuickTiredScale { get; set; } = 0.20;

    // --- A play the coach calls on the match screen (run 547, PlayCalling). No play called: none of these is read.
    /// <summary>The chance the trip's first shot is his, what each call the defence remembers takes off it, and the least it can be.</summary>
    public double CallCarry { get; set; } = 0.70;
    public double CallReadCarry { get; set; } = 0.06;
    public double CallCarryFloor { get; set; } = 0.35;
    /// <summary>The shot logit the defence takes back by loading up on him, and what each call it remembers adds to that.</summary>
    public double CallLoadLogit { get; set; } = 0.04;
    public double CallReadLogit { get; set; } = 0.10;
    /// <summary>How much of what it remembers is left a trip later.</summary>
    public double CallReadKeep { get; set; } = 0.75;
    /// <summary>The shot logit lost when it is taken away and somebody else has to make something late.</summary>
    public double CallBrokenLogit { get; set; } = 0.05;
    /// <summary>The shot logit for each point he is better at the play than the five's average.</summary>
    public double CallSkillLogit { get; set; } = 0.02;
    /// <summary>A called play takes at least this long to set up and run (seconds).</summary>
    public double CallMinSeconds { get; set; } = 9;

    // --- Overtime
    public int OvertimeMinutes { get; set; } = 5;

    public static EngineConfig Default => new();

    /// <summary>
    /// A copy in which every player-against-player edge counts <paramref name="k"/> times as much: shooting skill against
    /// the contest, ball security against pressure, rebounding. Each is a difference (or centred on both sides alike), so
    /// even teams score about the same and only the gaps grow. Used for college games (C4 step 0, #185).
    /// </summary>
    public EngineConfig ForTalentScale(double k)
    {
        var c = (EngineConfig)MemberwiseClone();
        c.SkillBeta *= k; c.ContestBeta *= k; c.TurnoverSkillBeta *= k; c.ReboundSkillBeta *= k;
        return c;
    }

    /// <summary>H537 review (run 406): the config the benches rank "their star" by (`GameSimulator.GoToWeight`): unscaled, as
    /// the pages read it, but with the usage sharpness the engine will feed shots by, so in college the double team and the
    /// stopper key on the man the engine actually feeds.</summary>
    /// <param name="fortyMinutes">H581 review (run 443): a game shorter than 48 minutes (FIBA clubs, national teams) feeds
    /// shots at <see cref="FortyMinuteUsageSharpness"/>, so its benches rank by that too.</param>
    public EngineConfig ForBench(bool college, bool fortyMinutes = false)
    {
        double sharp = college ? CollegeUsageSharpness : fortyMinutes ? FortyMinuteUsageSharpness : UsageSharpness;
        if (UsageSharpness == sharp) return this;
        var c = (EngineConfig)MemberwiseClone();
        c.UsageSharpness = sharp;
        return c;
    }

    /// <summary>The settings a game under these rules plays with: talent scaled, and no home edge on a neutral court.</summary>
    public EngineConfig For(Model.Rules rules)
    {
        if (rules.TalentScale == 1.0 && !rules.NeutralSite && rules.HomeScale == 1.0 && rules.ShotLogitShift == 0 && rules.FoulScale == 1.0
            && rules.OffRebShift == 0 && rules.TurnoverShift == 0 && rules.ThreeRateScale == 1.0 && rules.ThreeLogitShift == 0 && rules.CommonFoulScale == 1.0
            && rules.TeamFormSd == 0 && rules.GameMinutes >= 48) return this;
        var c = rules.TalentScale == 1.0 ? (EngineConfig)MemberwiseClone() : ForTalentScale(rules.TalentScale);
        c.TeamFormSd = rules.TeamFormSd; // K21 (run 163)
        bool college = rules.Periods == 2; // H394 (run 389): college keeps its own base (the same test as the catch-up's)
        // C5 part 2: a college arena's home court, on college's own base (H1080, run L6).
        (c.HomeLogit, c.AwayLogit) = rules.NeutralSite ? (0, 0) : college ? (CollegeHomeLogit * rules.HomeScale, CollegeAwayLogit * rules.HomeScale)
            : (HomeLogit * rules.HomeScale, AwayLogit * rules.HomeScale);
        // C5 (run 96): a conference's style. The arrays are copied, never changed in place (the clone shares them).
        // H271 + H581 (run 443): only the 48-minute game takes the new shooting bases, three rate and knee.
        bool outsideNba = college || rules.GameMinutes < 48;
        if (college) c.FamiliarityLogit = 0;   // K52 (run 463): familiarity is the pros' game; N1 (run 577): the 40-minute one too
        var baseLogit = outsideNba ? OutsideNbaZoneBaseLogit : ZoneBaseLogit;
        var baseWeight = outsideNba ? OutsideNbaZoneBaseWeight : ZoneBaseWeight;
        c.ZoneBaseLogit = baseLogit; c.ZoneBaseWeight = baseWeight;
        if (outsideNba) { c.ShotSkillKnee = 99; c.ShotSkillAboveKnee = 1.0; if (!college) c.UsageSharpness = FortyMinuteUsageSharpness; }
        if (outsideNba) c.ShooterRoleLean = 1;   // D100 (run 565): the pros' (48-minute) game only
        if (outsideNba) (c.StealRatingPower, c.StealGamblePower, c.StealRepeatDecay) = OutsideNbaStealWeights;   // H609 (run 465)
        if (outsideNba) { double k = college ? CollegeBlockScale : FortyMinuteBlockScale; c.BlockRateRim *= k; c.BlockRateMid *= k; }   // D98 (run 561)
        if (rules.ShotLogitShift != 0) c.ZoneBaseLogit = baseLogit.Select(x => x + rules.ShotLogitShift).ToArray();
        // K11 (run 134): the college profile. Threes are zones 3 and 4 (corner, above the break).
        if (rules.ThreeLogitShift != 0) c.ZoneBaseLogit = c.ZoneBaseLogit.Select((x, z) => z >= 3 ? x + rules.ThreeLogitShift : x).ToArray();
        if (rules.ThreeRateScale != 1.0) c.ZoneBaseWeight = baseWeight.Select((x, z) => z >= 3 ? x * rules.ThreeRateScale : x).ToArray();
        c.OffensiveReboundBase = (college ? CollegeOffensiveReboundBase : OffensiveReboundBase) + rules.OffRebShift;
        c.TurnoverBase = (college ? CollegeTurnoverBase : TurnoverBase) + rules.TurnoverShift;
        if (college) { c.AggressionFouls = CollegeAggressionFouls; c.GlassBackEdge = CollegeGlassBackEdge; } // #1350 (run 405)
        if (college) { c.ReboundSharePower = CollegeReboundSharePower; c.UsageSharpness = CollegeUsageSharpness; } // H537 (run 406)
        if (college) { c.StretchRateFrom = CollegeStretchRateFrom; c.ThreeShooterCrashShare = CollegeThreeShooterCrashShare; }   // run 482: the pros' and FIBA's rules only
        // D84 B (run 409): only the 48-minute game (the NBA's rules) drops the stretch; college and every 40-minute game
        // (FIBA clubs at full detail, national teams tuned to real World Cups in run 212) keep their pace.
        if (college || rules.GameMinutes < 48) c.HalfCourtStretch = CollegeHalfCourtStretch;
        if (college || rules.GameMinutes < 48) c.LiveBallClock = CollegeLiveBallClock;   // D91 C (run 412; on from run 415)
        if (college || rules.GameMinutes < 48) c.LiveBallTripCredit = CollegeLiveBallTripCredit;   // D91 C part 3 (run 415)
        c.NonShootingFoulRate = NonShootingFoulRate * rules.CommonFoulScale; // college: more reach-ins and holds before the bonus
        if (rules.FoulScale != 1.0)
        {
            c.NonShootingFoulRate = NonShootingFoulRate * rules.CommonFoulScale * rules.FoulScale;
            c.ShootingFoulRateByZone = ShootingFoulRateByZone.Select(x => x * rules.FoulScale).ToArray();
        }
        return c;
    }
}
