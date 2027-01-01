using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// Possession-by-possession stat-based simulation. No court geometry: each possession is resolved
/// from the ten players on the floor, their tactics, fatigue and a seeded RNG, and produces a full
/// box score plus a short play log.
/// </summary>
public sealed class GameSimulator
{
    /// <summary>H105 (run 113): a soft cap on each player's share of the five's shots, before the system tilt and fatigue
    /// (which can still move a share a few points either way, so it is not a hard ceiling). Above his cap
    /// (<paramref name="caps"/>), only <paramref name="keep"/> of the excess share stays (the real NBA's highest usage
    /// is about 35-37%). Without it, ten seasons of maxed-out stars took the scoring leader past 40 ppg.</summary>
    public static void SoftCapShare(double[] w, double[] caps, double keep)
    {
        // Water-fill: trimming the top player raises everyone else's share, so a second star can go over his own cap.
        // The trimmed players' shares are fixed together; the rest share what is left in their own proportions.
        var target = new double[w.Length];
        var trimmed = new bool[w.Length];
        for (int pass = 0; pass < w.Length; pass++)
        {
            double sum = w.Sum();
            if (sum <= 0) return;
            bool more = false;
            for (int i = 0; i < w.Length; i++)
                if (!trimmed[i] && w[i] / sum > caps[i])
                {
                    trimmed[i] = more = true;
                    target[i] = caps[i] + (w[i] / sum - caps[i]) * keep;
                }
            if (!more) return;
            double fixedShare = 0, rest = 0;
            for (int i = 0; i < w.Length; i++) { if (trimmed[i]) fixedShare += target[i]; else rest += w[i]; }
            if (rest <= 0 || fixedShare >= 0.95) return;
            for (int i = 0; i < w.Length; i++)
                if (trimmed[i]) w[i] = target[i] / (1 - fixedShare) * rest;
        }
    }

    /// <summary>U3 (run 481): the big roles' stretch rule (see Game.RoleZone), and the shooting roles' lean (D100), on one multiplier <paramref name="m"/> of <paramref name="role"/>'s zone mix.</summary>
    public static double StretchZone(EngineConfig _cfg, Role role, double m, int zone, int threeRate)
    {
        // D100 (run 565): a shooter's role and his own three-point rate asked for the same threes twice.
        if (role is Role.SpotUpShooter or Role.ThreeAndD or Role.StretchBig) return 1 + (m - 1) * _cfg.ShooterRoleLean;
        // Review (PR #562): the big roles only; a Slasher's or Scoring Guard's lean away from threes stays as it was.
        if (role is not (Role.PostScorer or Role.RimRunner or Role.RimProtector)) return m;
        if (zone < (int)ShotZone.CornerThree || m >= 1 || threeRate <= _cfg.StretchRateFrom || _cfg.StretchRateSpan <= 0) return m;
        double floor = Math.Min(1, (threeRate - _cfg.StretchRateFrom) / _cfg.StretchRateSpan);
        return Math.Max(m, floor);
    }

    /// <summary>H94 (run 109): how likely a defender is to be the one who blocks a shot inside the arc. D98 (run 561, Danny: guards and wings
    /// block shots): his Block rating alone, a little steeper than the curve the real ratings were set from (<c>RealPlayers.ShapeFromRates</c>). It was also
    /// multiplied by his position (a centre 5.2 times a guard) and his height, which the rating already holds, so guards blocked
    /// 0.05 a 36 minutes (really 0.44) and small forwards 0.2 (0.6). A rating of 10 weighs 1.</summary>
    public static double BlockWeight(Player p) => Math.Pow(Math.Max(1, p.Attributes[Attr.Block]) / 10.0, EngineConfig.BlockRatingPower);

    /// <summary>How readily a player shoots before the system tilt and fatigue (his attributes and tendencies). H453 (run 402): shot creation leads (weight
    /// <see cref="EngineConfig.ShotCreationUsageWeight"/>, was 1.2): measured against real shots per 36 it is the one rating that
    /// tracks real volume (r 0.78), while the others only follow how good he is.</summary>
    private static double BaseUsage(EngineConfig cfg, Player p, bool transition = false)
    {
        var a = p.Attributes;
        double usage = a[Attr.ShotCreation] * cfg.ShotCreationUsageWeight + a[Attr.ThreePoint] * 0.5 + a[Attr.CloseShot] * 0.5 + a[Attr.BallHandling] * 0.4
                       + (100 - p.Tendencies.PassFirst) * 0.08;
        if (transition) usage += a[Attr.Speed] * 0.5;
        return usage;
    }

    /// <summary>A player's shot weight before the system tilt and fatigue. Star usage sharpens or flattens the
    /// distribution; his role tilts it. H105 (run 112): the shot attributes top out at 20, so SGA (all 20s) shared shots evenly with good
    /// teammates while role players on thin teams led the league. A star of the league (CA above the floor) is the go-to
    /// man wherever he plays; it isn't relative to his teammates, so a thin team's best player gains nothing.
    /// H453 (run 402): the role leans the shots (its usage to the power <see cref="EngineConfig.RoleUsagePower"/>, was 1): a big
    /// whose best fit is Rim Protector still takes the shots his own game asks for (Embiid 7 shots per 36 against a real 20).
    /// D100 (run 565): and his own habit (<see cref="Tendencies.ShotHabit"/>): the ratings alone gave Kornet a starter's shots.</summary>
    internal static double ShotWeightOf(EngineConfig cfg, Role role, Player p, bool transition, double star) =>
        Math.Pow(Math.Max(1, BaseUsage(cfg, p, transition)), cfg.UsageSharpness * star)
        * Math.Pow(Roles.Info(role).Usage, cfg.RoleUsagePower)
        * (1 + StarTermOf(cfg, p) * star)
        * ((double)p.Tendencies.ShotHabit / Tendencies.NormalShotHabit);

    /// <summary>H609 + H599 (run 465): one defender's share of a live-ball steal (<see cref="EngineConfig.StealRatingPower"/>).</summary>
    public static double ThiefWeight(Player pl, int stealsTonight, EngineConfig cfg) =>
        Math.Pow(pl.Attributes[Attr.Steal], cfg.StealRatingPower)
        * Math.Pow(1 + pl.Tendencies.GambleSteals / 100.0, cfg.StealGamblePower)
        * Math.Pow(cfg.StealRepeatDecay, stealsTonight);

    /// <summary>H105: how far above the league's star line a player is (0 below it, at most StarAbilityCap).</summary>
    internal static double StarTermOf(EngineConfig cfg, Player p) => StarTermOf(cfg, p.CurrentAbility);
    internal static double StarTermOf(EngineConfig cfg, int ability) =>
        Math.Min(cfg.StarAbilityCap, Math.Max(0, ability - cfg.StarAbilityFloor) / cfg.StarAbilityScale);

    private static readonly EngineConfig DefaultConfig = EngineConfig.Default;

    /// <summary>Run 116: the go-to man's ranking, the same shot weight the engine uses to pick whom a defence keys on
    /// (role, star term and the team's Star usage and system, in the half court). <see cref="CoachAi.TheirStar"/> ranks by it, so
    /// the scouting report, the stopper and the double team name the player who actually takes the shots.</summary>
    /// <param name="system">The system the team will run tonight, when it isn't the one set yet (an AI club picks its own in
    /// <see cref="CoachAi.Prepare"/>, which may run after the other bench's).</param>
    public static double GoToWeight(Player p, Tactic tac, OffensiveSystem? system = null, EngineConfig? cfg = null)
    {
        double star = tac.StarUsage / 50.0 * Tactics.SharpnessFactor(system ?? tac.System);
        return ShotWeightOf(cfg ?? DefaultConfig, tac.RoleOf(p), p, false, star);
    }

    /// <summary>A shooter's skill from a zone. Shared with <see cref="LiveAdvice"/> since run 543, so the bench's advice can't drift from the play.</summary>
    internal static double ShotSkill(Player shooter, ShotZone zone)
    {
        var a = shooter.Attributes;
        return zone switch
        {
            ShotZone.Rim => a[Attr.Layup] * 0.4 + a[Attr.CloseShot] * 0.3 + a[Attr.Dunk] * 0.15 + a[Attr.Strength] * 0.15,
            ShotZone.ShortMid => a[Attr.MidRange] * 0.6 + a[Attr.CloseShot] * 0.2 + a[Attr.ShotCreation] * 0.2,
            ShotZone.LongMid => a[Attr.MidRange] * 0.7 + a[Attr.ShotCreation] * 0.3,
            ShotZone.CornerThree => a[Attr.ThreePoint] * 0.6 + a[Attr.CatchAndShoot] * 0.4,
            _ => a[Attr.ThreePoint] * 0.65 + a[Attr.CatchAndShoot] * 0.2 + a[Attr.ShotCreation] * 0.15,
        };
    }

    /// <summary>Skill as it counts: the part above the knee counts for less (see <see cref="EngineConfig.ShotSkillKnee"/>).</summary>
    internal static double KneedSkill(double skill, ShotZone zone, EngineConfig cfg) =>
        skill <= cfg.ShotSkillKnee ? skill
        : cfg.ShotSkillKnee + (skill - cfg.ShotSkillKnee) * (zone == ShotZone.Rim ? cfg.RimSkillAboveKnee : cfg.ShotSkillAboveKnee);

    /// <summary>What a defender brings against a shot from a zone, on his own.</summary>
    internal static double OnBall(Player defender, ShotZone zone)
    {
        var a = defender.Attributes;
        return zone == ShotZone.Rim ? a[Attr.InteriorDefense] * 0.6 + a[Attr.Block] * 0.4 : a[Attr.PerimeterDefense] * 0.7 + a[Attr.Agility] * 0.3;
    }

    private readonly EngineConfig _cfg;

    /// <summary>S3 (run 504): every man who played carries tonight's minutes into his next game (<see cref="Tiredness"/>).
    /// After the injuries, which read his tiredness at tip-off.</summary>
    internal static void Carry(GameResult result, Rules rules, DateOnly on, EngineConfig cfg)
    {
        foreach (var box in new[] { result.Home, result.Away })
        foreach (var line in box.Lines)
            if (line.Seconds > 0) Tiredness.AfterGame(line.Player, line.Seconds / 60.0, rules.GameMinutes, on, cfg);
    }

    public GameSimulator(EngineConfig? cfg = null) => _cfg = cfg ?? EngineConfig.Default;
    /// <summary>The config this simulator plays with (H616, run 464: the coasting rule reads it).</summary>
    public EngineConfig Config => _cfg;

    /// <summary>W1 (run 583): told of each game about to be simulated (its sides, rules, seed and day), so a replay can stop at one. Null but in a replay.</summary>
    internal Action<Team, Team, Rules, ulong, DateOnly?>? BeforeGame { get; set; }

    /// <param name="tiredOn">S3 part 3 (run 506): for an undated game (a national window or tournament game), the day it is
    /// played for tiredness only: the men start with the tiredness they carry and leave tonight's minutes, but no injury is
    /// rolled and no rest night or injury list reads it. Ignored when <paramref name="date"/> is given (a dated game does both).</param>
    public GameResult Simulate(Team home, Team away, Rules rules, ulong seed, bool keepLog = false, DateOnly? date = null, DateOnly? tiredOn = null)
    {
        BeforeGame?.Invoke(home, away, rules, seed, date ?? tiredOn);
        // H453 review: the benches key on the go-to man this simulator's config makes (unscaled, as the pages read it).
        var bench = _cfg.ForBench(rules.Periods == 2, rules.GameMinutes < 48); CoachAi.Prepare(home, away, date, rules.OneAndOne, bench); CoachAi.Prepare(away, home, date, rules.OneAndOne, bench); CoachAi.Remember(home); CoachAi.Remember(away);
        var rng = new Rng(seed);
        var result = new GameResult
        {
            Home = new TeamBox { Team = home },
            Away = new TeamBox { Team = away },
            Seed = seed,
            Date = date,
            Neutral = rules.NeutralSite,
        };
        var cfg = _cfg.For(rules);
        var h = new Side(home, result.Home, rng, cfg, isHome: true, date, pro: rules.Periods != 2, tiredOn: date ?? tiredOn);
        var a = new Side(away, result.Away, rng, cfg, isHome: false, date, pro: rules.Periods != 2, tiredOn: date ?? tiredOn);
        var game = new GameState(h, a, rules, rng, cfg, result, keepLog);
        game.Run();

        if (date is { } d)
        {
            var injuries = new InjuryEngine(_cfg, college: rules.Periods == 2);   // H357 (run 391)
            foreach (var box in new[] { result.Home, result.Away })
            {
                double shortRisk = InjuryEngine.ShortBenchRisk(box.Team, d);   // H940 (run 572): before tonight's injuries
                foreach (var line in box.Lines)
                {
                    var inj = injuries.Roll(line.Player, line, d, rng, box.Team, shortRisk);
                    if (inj != null) result.Injuries.Add((line.Player, inj));
                }
            }
            Carry(result, rules, d, cfg);
        }
        else if (tiredOn is { } t) Carry(result, rules, t, cfg);   // S3 part 3 (run 506): a national game's minutes carry
        return result;
    }

    /// <summary>Begin a game that the caller steps through; call <see cref="LiveGame.Finish"/> or step to the end, then read Result.</summary>
    /// <param name="tiredOn">S3 part 3 (run 506): as <see cref="Simulate"/>'s, for an undated live game (a national game).</param>
    public LiveGame StartLive(Team home, Team away, Rules rules, ulong seed, DateOnly? date = null, DateOnly? tiredOn = null)
    {
        // H453 review: the benches key on the go-to man this simulator's config makes (unscaled, as the pages read it).
        var bench = _cfg.ForBench(rules.Periods == 2, rules.GameMinutes < 48); CoachAi.Prepare(home, away, date, rules.OneAndOne, bench); CoachAi.Prepare(away, home, date, rules.OneAndOne, bench);
        var film = new[] { new Film(home.Tactic), new Film(away.Tactic) };   // H997 (run 584)
        CoachAi.Remember(home); CoachAi.Remember(away);
        var rng = new Rng(seed);
        var result = new GameResult { Home = new TeamBox { Team = home }, Away = new TeamBox { Team = away }, Seed = seed, Date = date, Neutral = rules.NeutralSite };
        var cfg = _cfg.For(rules);
        var h = new Side(home, result.Home, rng, cfg, isHome: true, date, pro: rules.Periods != 2, tiredOn: date ?? tiredOn);
        var a = new Side(away, result.Away, rng, cfg, isHome: false, date, pro: rules.Periods != 2, tiredOn: date ?? tiredOn);
        var game = new GameState(h, a, rules, rng, cfg, result, log: true) { Interactive = true };
        return new LiveGame(game, result, rng, cfg, date, date == null ? tiredOn : null) { Before = film };
    }

    /// <summary>H997 (run 584): what a side had on film, and how well it knew its plans, before a tip-off added tonight's.</summary>
    internal sealed class Film
    {
        private readonly Tactic _of;
        private List<OffensiveSystem> _systems; private List<DefensiveScheme> _schemes;
        private double[]? _offence, _defence;
        public Film(Tactic t)
        {
            _of = t; _systems = t.RecentSystems.ToList(); _schemes = t.RecentSchemes.ToList();
            _offence = (double[]?)t.SystemFamiliarity?.Clone(); _defence = (double[]?)t.SchemeFamiliarity?.Clone();
        }
        /// <summary>Puts the kept film on the side, and keeps what it had: called again, it puts that back.</summary>
        public void Swap()
        {
            var (systems, schemes) = (_of.RecentSystems.ToList(), _of.RecentSchemes.ToList());
            _of.RecentSystems.Clear(); _of.RecentSystems.AddRange(_systems); _of.RecentSchemes.Clear(); _of.RecentSchemes.AddRange(_schemes);
            (_systems, _schemes) = (systems, schemes);
            (_of.SystemFamiliarity, _offence) = (_offence, _of.SystemFamiliarity);
            (_of.SchemeFamiliarity, _defence) = (_defence, _of.SchemeFamiliarity);
        }
    }

    /// <summary>A game in progress. Step one possession at a time; tactics and depth-chart changes on the Team objects take effect immediately.</summary>
    public sealed class LiveGame
    {
        private readonly GameState _game;
        private readonly Rng _rng;
        private readonly EngineConfig _cfg;
        private readonly DateOnly? _date, _tiredOn;
        private bool _finalised;

        internal LiveGame(GameState game, GameResult result, Rng rng, EngineConfig cfg, DateOnly? date, DateOnly? tiredOn = null)
        {
            _game = game; Result = result; _rng = rng; _cfg = cfg; _date = date; _tiredOn = tiredOn;
        }

        public GameResult Result { get; }
        public bool Complete => _game.Complete;
        public int Period => _game.Period;
        public double Clock => _game.Clock;
        public string ClockText => $"{(int)(_game.Clock / 60):0}:{(int)(_game.Clock % 60):00}";
        /// <summary>Q1-Q4 in the pros, H1-H2 in college (C2: college games showed "Q2" for the second half), then OT.</summary>
        public string PeriodText => _game.Period <= Result.Periods ? $"{(Result.Periods == 2 ? "H" : "Q")}{_game.Period}" : $"OT{_game.Period - Result.Periods}";
        public int HomeScore => _game.HomeScore;
        public int AwayScore => _game.AwayScore;
        public IReadOnlyList<Player> HomeOnCourt => _game.HomeOnCourt;
        public IReadOnlyList<Player> AwayOnCourt => _game.AwayOnCourt;
        public IReadOnlyList<string> Log => Result.PlayLog;
        /// <summary>Team fouls in the current period or half (B2a, run 140: the score bug). Reads state only.</summary>
        public int HomeTeamFouls => _game.HomeTeamFouls;
        public int AwayTeamFouls => _game.AwayTeamFouls;
        /// <summary>Free throws a common foul gives the side with the ball (0, 1 for a one-and-one, 2), from the
        /// defending side's team fouls under this game's rules. Reads state only.</summary>
        public int BonusFor(bool homeShoots) => _game.Rules.BonusShots(homeShoots ? _game.AwayTeamFouls : _game.HomeTeamFouls);
        /// <summary>True under college rules (a one-and-one before the double bonus).</summary>
        public bool OneAndOne => _game.Rules.OneAndOne;
        public int MinutesPerPeriod => _game.Rules.MinutesPerPeriod;
        /// <summary>The competition's rules. Read only (run 542: the shot clock on the score bug).</summary>
        public Rules Rules => _game.Rules;
        /// <summary>B2b (run 141): a player's energy for the "On the floor" panels (0.3–1.0). Reads state only.</summary>
        public double EnergyOf(Player p) => _game.EnergyOf(p);
        /// <summary>Fouls that foul a player out, and the energy below which the engine looks to sub him. Read only.</summary>
        public int FoulsToFoulOut => _game.Rules.FoulsToFoulOut;
        public double SubOutEnergy => _cfg.SubOutEnergy;

        /// <summary>Play one possession. Returns false when the game is over (and finalises injuries).</summary>
        public bool Step()
        {
            bool more = _game.Step();
            if (!more) Finalise();
            return more;
        }

        /// <summary>Run 549: play the dead ball before the next trip on its own: the period opens, the subs asked for go in and a timeout is
        /// taken. <see cref="Step"/> then plays the trip. Split or not, the game is the same.</summary>
        public void OpenTrip() => _game.OpenTrip();
        /// <summary>Whose ball the opened trip is (true: the home side's; null: none is open). Reads state only.</summary>
        public bool? OpenBall => _game.OpenBall;
        /// <summary>The opened trip needs a three, so only <see cref="CalledPlay.OffScreen"/> is run on it. Reads state only.</summary>
        public bool OpenNeedsThree => _game.OpenNeedsThree;

        public void Finish() { while (Step()) { } EndReads(); }

        /// <summary>#1064 (run 168): call a timeout at the next dead ball. False when none are left or the game is over.</summary>
        public bool RequestTimeout(Team team) => _game.RequestTimeout(team == Result.Home.Team);
        /// <summary>True while a requested timeout waits for the next dead ball. Reads state only.</summary>
        public bool TimeoutPending(Team team) => _game.TimeoutPending(team == Result.Home.Team);
        /// <summary>Run 543: call off a timeout, or a five, still waiting for its dead ball.</summary>
        public void CancelTimeout(Team team) => _game.CancelTimeout(team == Result.Home.Team);
        public void CancelLineup(Team team) => _game.CancelLineup(team == Result.Home.Team);
        /// <summary>Run 547: call a play for the side's next half-court trip (a new call takes the last one's place). False when the
        /// game is over or he isn't in uniform. A man who is off the floor by then loses it (<see cref="PlayLost"/>): it isn't refused, since
        /// that would tell of a sixth foul the picture hasn't shown.</summary>
        public bool RequestPlay(Team team, CalledPlay play, Player man) => _game.RequestPlay(team == Result.Home.Team, new PlayRequest(play, man));
        public void CancelPlay(Team team) => _game.CancelPlay(team == Result.Home.Team);
        /// <summary>The play waiting for the next half-court trip, or null. Reads state only.</summary>
        public PlayRequest? PlayPending(Team team) => _game.PlayPending(team == Result.Home.Team);
        /// <summary>Why the side's last call was dropped without being run. Reads state only.</summary>
        public PlayLoss PlayLost(Team team) => _game.PlayLost(team == Result.Home.Team);
        /// <summary>How much of your calls the other side remembers (0: none lately). Reads state only.</summary>
        public double PlayRead(Team team) => _game.PlayRead(team == Result.Home.Team);
        /// <summary>The next trip starts as a fast break, which no called play is run on. Reads state only.</summary>
        public bool BreakNext => _game.BreakNext;
        /// <summary>The settings this game is played with (its league's rules applied). Read only.</summary>
        public EngineConfig Config => _cfg;
        /// <summary>Timeouts a side has left right now. Reads state only.</summary>
        public int TimeoutsLeft(bool home) => _game.TimeoutsLeft(home);

        public void RequestLineup(Team team, IEnumerable<Player> five) => _game.RequestLineup(team == Result.Home.Team, five);
        /// <summary>True while a requested five waits for the next dead ball (H55, run 86). Reads state only.</summary>
        public bool LineupPending(Team team) => _game.LineupPending(team == Result.Home.Team);
        /// <summary>SA1 (run 579): the coach took the game back from his assistant: his own plan now counts as the one he brought, so his own answer
        /// to "Adjust at halftime?" still decides the read.</summary>
        public void PlanTakenBack(Team team) => _game.PlanTakenBack(team == Result.Home.Team);
        public void RefreshTargets(Team team) => _game.RefreshTargets(team == Result.Home.Team);
        /// <summary>
        /// The assistant's halftime read for <paramref name="team"/> (D75 A): the system and scheme that counter what the other
        /// bench is running, worked out exactly as on Continue. A pure read: <see cref="TakeHalftimeRead"/> puts it on.
        /// </summary>
        public (OffensiveSystem system, DefensiveScheme scheme)? HalftimeRead(Team team) => _game.HalftimeRead(team == Result.Home.Team);

        /// <summary>
        /// K65 (run 354): the halftime read takes over now, as Continue would (the halftime card calls it once the half has
        /// played out; with no card the engine does it as the second half opens). False when it isn't due: not halftime, an
        /// auto coach, the read switched off in Tactics, already dealt with, the coach changed his system or scheme on
        /// the live screen, or he is already in the counter.
        /// </summary>
        public bool TakeHalftimeRead(Team team) => _game.TakeRead(team == Result.Home.Team);
        /// <summary>The coach applies a read himself (the halftime card's button): it plays until the game ends.</summary>
        public void ApplyRead(Team team, OffensiveSystem system, DefensiveScheme scheme) => _game.ApplyRead(team == Result.Home.Team, (system, scheme));
        /// <summary>The read in force for <paramref name="team"/> and the coach's own plan under it, or null.</summary>
        public ((OffensiveSystem System, DefensiveScheme Scheme) Own, (OffensiveSystem System, DefensiveScheme Scheme) Read)? ReadInForce(Team team) =>
            _game.ReadInForce(team == Result.Home.Team);
        /// <summary>Take the read off and put the coach's own plan back; it won't come back by itself. What he changed himself
        /// since is kept.</summary>
        public void EndRead(Team team) => _game.EndRead(team == Result.Home.Team);
        /// <summary>Both sides' reads come off: the game is over, or is being left.</summary>
        public void EndReads() { _game.EndRead(true); _game.EndRead(false); }
        internal IReadOnlyList<Film> Before { get; init; } = Array.Empty<Film>();
        /// <summary>The coaches' own plans while <paramref name="work"/> runs (a save made mid-game), then the reads again. H997 (run 584): the
        /// career loads at the tip-off, so an unfinished game isn't on film yet either: played again, it would count twice.</summary>
        internal void WithOwnPlans(Action work)
        {
            var film = Complete ? Array.Empty<Film>() : Before;
            foreach (var f in film) f.Swap();
            try { _game.WithOwnPlans(work); }
            finally { foreach (var f in film) f.Swap(); }
        }

        private void Finalise()
        {
            if (_finalised) return;
            _finalised = true;
            if (_date is { } d)
            {
                var injuries = new InjuryEngine(_cfg, college: _game.Rules.Periods == 2);   // H357 (run 391)
                foreach (var box in new[] { Result.Home, Result.Away })
                {
                    double shortRisk = InjuryEngine.ShortBenchRisk(box.Team, d);   // as Simulate
                    foreach (var line in box.Lines)
                    {
                        var inj = injuries.Roll(line.Player, line, d, _rng, box.Team, shortRisk);
                        if (inj != null) Result.Injuries.Add((line.Player, inj));
                    }
                }
                Carry(Result, _game.Rules, d, _cfg);
            }
            else if (_tiredOn is { } t) Carry(Result, _game.Rules, t, _cfg);   // S3 part 3 (run 506): a national game
        }
    }

    // ------------------------------------------------------------------------------------------
    // Per-team live state
    // ------------------------------------------------------------------------------------------
    internal sealed class Side
    {
        public Team Team { get; }
        public TeamBox Box { get; }
        public bool IsHome { get; }
        public Player[] OnCourt { get; } = new Player[5];
        public List<Player> Rotation { get; } = new();   // ordered by quality
        public List<Player> Starters { get; } = new();
        /// <summary>Target playing time in seconds for a regulation game, by rotation slot.</summary>
        public Dictionary<Player, double> TargetSeconds { get; } = new();
        public Dictionary<Player, double> Energy { get; } = new();
        /// <summary>S3 (run 504): the most energy each man has tonight (below 1 when he's carrying tiredness from earlier games).</summary>
        public Dictionary<Player, double> Ceiling { get; } = new();
        public Dictionary<Player, double> Form { get; } = new();
        /// <summary>K21 (run 163): this side's team-wide shooting night (0 outside March Madness).</summary>
        public double TeamForm { get; }
        /// <summary>Team chemistry's effect on shot quality (logit) and turnovers, fixed for the game.</summary>
        public double ChemLogit { get; }
        public double ChemTurnover { get; }
        /// <summary>Run 194: the rotation's full-court press fit, 0 to 1.</summary>
        public double PressFit { get; }
        public int TeamFouls { get; set; }
        public int Possessions { get; set; }
        /// <summary>Timeouts (#1064, run 168): how many are left, the other side's unanswered points, a drawn-up play waiting
        /// for this side's next possession, the last period this bench called one for the last play, and a coach's request.</summary>
        public int TimeoutsLeft { get; set; }
        public int RunAgainst { get; set; }
        public bool AfterTimeout { get; set; }
        public int LastPlayCallPeriod { get; set; }
        public double LastLateCallClock { get; set; } = double.MaxValue;
        public bool TimeoutRequested { get; set; }
        /// <summary>Run 547: the play called for the next half-court trip, and how much of the calls before it the defence remembers.</summary>
        public PlayRequest? Call { get; set; }
        public double CallRead { get; set; }
        public PlayLoss CallLost { get; set; }
        /// <summary>While the game clock (elapsed seconds) is below this, the coach's hand-picked five stays out there barring fouls.</summary>
        public double ManualHoldUntil { get; set; } = -1;
        /// <summary>The tactics in force this possession (the team's, or its late-game preset).</summary>
        public Tactic Tac { get; set; } = new();
        private Tactic? _clutch;
        /// <summary>The second-half tactics after a halftime adjustment (#268), or null to play the team's own.</summary>
        public Tactic? Adjusted;
        /// <summary>K65 (run 354), a watched game only: the system and scheme this side brought to the game (a change on the live
        /// screen, before the tip or after it, is the coach's own call), whether this halftime's read has been dealt with, and, while the read is on, the coach's own
        /// plan and the read that took its place in <see cref="Team.Tactic"/> (so every live control shows what is played).</summary>
        public (OffensiveSystem System, DefensiveScheme Scheme) TipPlan;
        public bool ReadSettled;
        /// <summary>K52 (run 463): the side's familiarity as it stood at tip-off (copied, so a page that swaps or edits the
        /// team's tactic during a watched game can't move the result).</summary>
        public Tactic Known { get; }
        public ((OffensiveSystem System, DefensiveScheme Scheme) Own, (OffensiveSystem System, DefensiveScheme Scheme) Read)? LiveRead;

        public Tactic ClutchTactic(TacticPreset preset)
        {
            var t = Adjusted ?? Team.Tactic;
            _clutch ??= new Tactic();
            _clutch.Roles = t.Roles; _clutch.StarStopperId = t.StarStopperId;
            _clutch.Levers = t.Levers; _clutch.Assignments = t.Assignments; _clutch.Matchups = t.Matchups;   // TX2 (#1495): a preset doesn't carry levers; the late-game copy keeps the base's
            preset.ApplyTo(_clutch);
            return _clutch;
        }

        public Side(Team team, TeamBox box, Rng rng, EngineConfig cfg, bool isHome, DateOnly? date, bool pro = false, DateOnly? tiredOn = null)
        {
            Tac = team.Tactic;
            TipPlan = (Tac.System, Tac.Scheme);   // after CoachAi.Prepare: the plan he brought
            Known = new Tactic { SystemFamiliarity = (double[]?)team.Tactic.SystemFamiliarity?.Clone(), SchemeFamiliarity = (double[]?)team.Tactic.SchemeFamiliarity?.Clone() };   // K52: fixed at tip-off
            Team = team; Box = box; IsHome = isHome;
            // Injured players are not dressed. Below eight healthy bodies, men with a knock make up the numbers (H940, run 572).
            // H397 (run 336): one rule for every page that shows the five. H357 (run 391): in a pro game a computer coach
            // may also sit a fit man tonight (Lineups.Sits).
            var available = Lineups.Dressed(team, date, pro ? cfg : null);
            Dressed.AddRange(available);
            // K21 (run 163): the team's shooting night (March Madness only). No draw when it's off, so other games keep their stream.
            double night = cfg.TeamFormSd > 0 ? rng.NextGaussian(0, cfg.TeamFormSd) : 0;
            TeamForm = night;
            foreach (var p in available)
            {
                Box.Lines.Add(new PlayerLine { Player = p });
                Energy[p] = Ceiling[p] = Tiredness.EnergyCeiling(p, tiredOn ?? date, cfg);   // S3 (run 504): 1.0 when fresh; run 506: national games too
                double sd = cfg.FormSd * (21 - p.Hidden.Consistency) / 10.0;
                Form[p] = rng.NextGaussian(0, sd) + (p.Morale - People.PeopleEngine.Neutral) / 40.0 * cfg.MoraleLogit + night;
            }
            ChemLogit = (team.Chemistry - People.PeopleEngine.Neutral) / 40.0 * cfg.ChemistryLogit + (team.Coach?.ShotLogit ?? 0);
            ChemTurnover = -(team.Chemistry - People.PeopleEngine.Neutral) / 40.0 * cfg.ChemistryTurnover;
            // Run 194: how well the dressed top nine suit the full-court press (read only when this side presses).
            PressFit = Systems.PressFit(available.OrderByDescending(p => p.CurrentAbility).Take(9).ToList());
            // Players not dressed still get a (zero-minute) line so stats lookups never miss.
            foreach (var p in team.Roster.Except(available)) { Box.Lines.Add(new PlayerLine { Player = p }); Energy[p] = Ceiling[p] = 1.0; Form[p] = 0; }

            var chart = team.DepthChart;
            // Fill gaps (no chart, or chart names an injured player): greedy one-per-position by quality, then best remaining.
            Hurt.UnionWith(available.Where(p => Lineups.MakesUpNumbers(team, p, date)));
            HurtMinutes = Lineups.PlaysHurtMinutes(available.Count - Hurt.Count, Hurt.Count);
            var starters = Lineups.Starters(chart, Lineups.CanStart(team, available, date));
            for (int i = 0; i < 5; i++) { OnCourt[i] = starters[i]; Box.LineFor(starters[i]).Started = true; }
            Starters.AddRange(starters);

            double scale = cfg.RegulationMinutes / 48.0;
            if (chart != null && chart.MinutesTargets.Count > 0)
            {
                // Human rotation: everyone with a minutes target is in the rotation, ordered by target.
                var planned = available.Where(p => chart.MinutesTargets.GetValueOrDefault(p.Id) > 0 && !Hurt.Contains(p))
                    .OrderByDescending(p => chart.MinutesTargets[p.Id]).ToList();
                Rotation.AddRange(starters.OrderByDescending(p => chart.MinutesTargets.GetValueOrDefault(p.Id)));
                Rotation.AddRange(planned.Where(p => !starters.Contains(p)));
                // Minutes lost to injured rotation players are shared out so the targets still add up to 240.
                double total = Rotation.Sum(p => chart.MinutesTargets.GetValueOrDefault(p.Id));
                double fill = total < 1 ? 1 : (240 - HurtMinutes * Hurt.Count) * scale / total;
                foreach (var p in Rotation) TargetSeconds[p] = chart.MinutesTargets.GetValueOrDefault(p.Id) * 60 * scale * fill;
                if (Rotation.Count < 8)
                    foreach (var p in available.Where(p => !Rotation.Contains(p)).Take(8 - Rotation.Count)) { Rotation.Add(p); TargetSeconds[p] = 8 * 60 * scale; }
                foreach (var p in Hurt) TargetSeconds[p] = HurtMinutes * 60 * scale;
            }
            else
            {
                // AI rotation: starters first, then the best of the rest; minutes by slot. (Run 588 tried minutes by ability whoever starts: the
                // clubs with the most talent then won 70 games about three times as often.)
                Rotation.AddRange(Lineups.BestFirst(starters));
                Rotation.AddRange(available.Where(p => !starters.Contains(p)).Take(Math.Max(cfg.RotationSize, 5) - 5));
                for (int i = 0; i < Rotation.Count; i++)
                {
                    double minutes = i < cfg.TargetMinutesBySlot.Length ? cfg.TargetMinutesBySlot[i] : 0;
                    TargetSeconds[Rotation[i]] = minutes * 60 * scale;
                }
                // H940 (run 572): a short side's fit men share out what the missing ones would have played; the ones who play hurt get the least they can.
                int fit = available.Count - Hurt.Count;
                if (fit is >= 1 and < Lineups.FullBench)
                {
                    double had = Rotation.Where(p => !Hurt.Contains(p)).Sum(p => TargetSeconds[p]);
                    double share = (240 - HurtMinutes * Hurt.Count) * 60 * scale / Math.Max(1, had);
                    foreach (var p in Rotation) TargetSeconds[p] = Hurt.Contains(p) ? HurtMinutes * 60 * scale : TargetSeconds[p] * share;
                }
            }
            foreach (var p in team.Roster) TargetSeconds.TryAdd(p, 0);
        }

        public PlayerLine Line(Player p) => Box.LineFor(p);
        /// <summary>Players in uniform tonight (healthy, and on a short night the men who play hurt: <see cref="Lineups.Dressed(Team, DateOnly?)"/>).</summary>
        public List<Player> Dressed { get; } = new();
        /// <summary>H940 (run 572): the dressed men who only make up the numbers.</summary>
        public HashSet<Player> Hurt { get; } = new();
        public double HurtMinutes { get; }
    }

    // ------------------------------------------------------------------------------------------
    // Game state machine
    // ------------------------------------------------------------------------------------------
    internal sealed class GameState
    {
        private readonly Side _home, _away;
        private readonly Rules _rules;
        private readonly Rng _rng;
        private readonly EngineConfig _cfg;
        private readonly GameResult _result;
        private readonly bool _log;
        /// <summary>The commentary (#614): null when the game keeps no log, so a quick game builds no strings at all.</summary>
        private readonly PlayByPlay? _pbp;
        private readonly CallNames? _names;
        private string Nm(Player p) => _names?.Of(p) ?? p.LastName;
        private readonly List<int> _homeByPeriod = new(), _awayByPeriod = new();
        private readonly TimeoutRules _to;
        /// <summary>K38 (run 208): the next media timeout mark of this half (an index into <see cref="TimeoutRules.MediaMarks"/>).</summary>
        private int _mediaNext;

        private int _period;
        private double _clock;        // seconds remaining in period
        private double _elapsed;      // seconds played so far in the game
        private Side _offense, _defense;
        private bool _transition;     // next possession starts in transition (after live-ball turnover)
        private bool _afterRebound;   // D83 A (run 380): next possession follows a defensive rebound the side didn't run out
        private double _breakEdge;    // #1350 (run 405): the trip after a defensive rebound meets a side that crashed (+1 at 100) or got back (−1 at 0)
        private double _breakNow;     // the edge of the possession being played (its first shot only)
        private int _halfCourtTrips, _reboundTrips;   // D83 A: this game's half-court trips, and those after a defensive rebound
        private double _liveCharged;   // D91 C part 3 (run 415): live-ball seconds this game has charged to the clock
        private bool _pressed;        // run 194: this possession comes against a full-court press (until its first shot)

        public GameState(Side home, Side away, Rules rules, Rng rng, EngineConfig cfg, GameResult result, bool log)
        {
            _home = home; _away = away; _rules = rules; _rng = rng; _cfg = cfg; _result = result; _log = log;
            _to = TimeoutRules.For(rules);
            foreach (var side in new[] { home, away }) { side.TimeoutsLeft = _to.AtTip; side.Box.Timeouts = _to.AtTip; }
            if (log)
            {
                // K76 (run 467): the voice's names, worked out once over both rosters ("Jalen Williams" beside "Jaylin Williams").
                _names = CallNames.For(new[] { home, away }.SelectMany(s => s.Team.Roster.Concat(s.Rotation).Concat(s.OnCourt.Where(p => p != null))));
                _pbp = new PlayByPlay(result, rules, _names);
            }
            _offense = home; _defense = away;
            result.Periods = rules.Periods; result.PeriodSeconds = rules.MinutesPerPeriod * 60; result.OvertimeSeconds = cfg.OvertimeMinutes * 60;
            if (log)
            {
                // The pregame line, spread scaled to game length. K112 (run 580): the chance at the tip is the one the Pre-game
                // page shows (the men dressed tonight), put on this game's spread. Display only: nothing in the engine reads it.
                double spread = rules.GameMinutes / 40.0;
                result.MarginSpread = 11 * spread;
                var (margin, sd) = Season.StudioShow.TipLine(home.Team, away.Team, result.Date, rules.Periods == 2, rules.NeutralSite, rules.HomeScale);
                result.PregameEdge = margin / sd * result.MarginSpread;
            }
        }

        private int Score(Side s) => s.Box.Points;

        public bool Complete { get; private set; }
        public int Period => _period;
        public double Clock => _clock;
        public int HomeScore => Score(_home);
        public int AwayScore => Score(_away);
        public IReadOnlyList<Player> HomeOnCourt => _home.OnCourt;
        public IReadOnlyList<Player> AwayOnCourt => _away.OnCourt;
        public int LogCount => _result.PlayLog.Count;
        public int HomeTeamFouls => _home.TeamFouls;
        public int AwayTeamFouls => _away.TeamFouls;
        public Rules Rules => _rules;
        /// <summary>A player's energy (0.3–1.0), 1 for anyone the game doesn't know. Reads state only.</summary>
        public double EnergyOf(Player p) =>
            _home.Energy.TryGetValue(p, out var e) ? e : _away.Energy.TryGetValue(p, out var f) ? f : 1.0;

        private bool _periodOpen;
        private int _periodHomeStart, _periodAwayStart;
        private Player[]? _homeRequest, _awayRequest;

        public void Run() { while (Step()) { } }

        /// <summary>Play one possession (opening a period or closing one when the clock runs out). Returns false once the game is over.</summary>
        public bool Step()
        {
            if (Complete) return false;
            // A five asked for in the timeout goes in now.
            if (_tripOpen) { ApplyLineupRequest(_home, ref _homeRequest); ApplyLineupRequest(_away, ref _awayRequest); }
            else OpenTrip();
            _tripOpen = false;

            RunPossession();
            (_offense, _defense) = (_defense, _offense);
            RecordFlow();

            if (_clock <= 0) ClosePeriod();
            return !Complete;
        }

        /// <summary>Run 549: the dead ball before the next trip has been played (the period opened, the subs asked for, a timeout), the trip not yet.</summary>
        private bool _tripOpen;
        /// <summary>The first half of <see cref="Step"/>: the dead ball. Step does it itself unless it has been done.</summary>
        public void OpenTrip()
        {
            if (Complete || _tripOpen) return;
            if (!_periodOpen) OpenPeriod();
            ApplyLineupRequest(_home, ref _homeRequest);
            ApplyLineupRequest(_away, ref _awayRequest);
            Timeouts();
            _tripOpen = true;
        }
        /// <summary>Whose ball the trip is that has been opened (null: none has).</summary>
        public bool? OpenBall => _tripOpen ? _offense == _home : null;
        /// <summary>The opened trip has to look for a three, so of the called plays only the one for a three is run on it: the same rule as
        /// <see cref="RunPossession"/>'s.</summary>
        public bool OpenNeedsThree => _tripOpen && !_transition && _period >= _rules.Periods && Score(_offense) - Score(_defense) is var diff
            && (_clock <= _rules.ShotClockSeconds + 2 && diff == -3 || LateGame.Hurry(_rules.OneAndOne, true, _clock, diff, 0).NeedThree);

        private Player? _lastScorer;
        private void RecordFlow()
        {
            _result.Elapsed = _elapsed; _result.CurrentPeriod = _period;
            if (!_log) return;
            // K67 (run 539): whose ball it is now; at a period's horn, the side that opens the next one.
            _result.HomeBall = _clock > 0 ? _offense == _home : (_period + 1) % 2 == 1;
            var flow = _result.Flow;
            int h = Score(_home), a = Score(_away);
            if (flow.Count == 0 ? h + a > 0 : flow[^1].Home != h || flow[^1].Away != a)
                flow.Add(new FlowPoint(_elapsed, _period, h, a, _lastScorer));
        }

        private void OpenPeriod()
        {
            if (_period == 0) _period = 1;
            if (Interactive && AtHalftime)
                foreach (var home in new[] { true, false })
                {
                    TakeRead(home);
                    var s = home ? _home : _away;
                    // Review: not when the coach picked something else at the half after the read went on.
                    if (s.LiveRead is { } on && on.Read == (s.Team.Tactic.System, s.Team.Tactic.Scheme)) LogAdjustment(s, on.Read, _period - 1);   // the line Continue's game has, at the same place
                }
            int seconds = _period <= _rules.Periods ? _rules.MinutesPerPeriod * 60 : _cfg.OvertimeMinutes * 60;
            if (_period > _rules.Periods) _result.Overtimes++;
            _clock = seconds;
            // K11: in college, team fouls carry from the second half into overtime.
            if (!(_period > _rules.Periods && _rules.FoulsCarryIntoOvertime)) { _home.TeamFouls = 0; _away.TeamFouls = 0; }
            _periodHomeStart = Score(_home); _periodAwayStart = Score(_away);
            _mediaNext = 0;
            foreach (var side in new[] { _home, _away })
            {
                side.TimeoutsLeft = _to.AtPeriodStart(_period, _rules.Periods, side.TimeoutsLeft);
                side.Box.Timeouts = side.TimeoutsLeft;
                side.TimeoutRequested &= side.TimeoutsLeft > 0;
                side.LastLateCallClock = double.MaxValue;
                side.RunAgainst = 0;   // review (run 168): a break ends a run, so no "10-0 run" timeout early in the third
            }

            // Alternate opening possession by period (jump ball simplified).
            if (_period % 2 == 1) { _offense = _home; _defense = _away; } else { _offense = _away; _defense = _home; }
            _transition = false;
            _afterRebound = false;
            _breakEdge = 0;

            // Fresh legs at period start: substitute tired players at the break.
            CheckSubstitutions(_home, force: true);
            CheckSubstitutions(_away, force: true);
            _periodOpen = true;
        }

        private void ClosePeriod()
        {
            _homeByPeriod.Add(Score(_home) - _periodHomeStart);
            _awayByPeriod.Add(Score(_away) - _periodAwayStart);
            _home.Box.PointsByPeriod = _homeByPeriod.ToArray();
            _away.Box.PointsByPeriod = _awayByPeriod.ToArray();
            if (_log) _result.Plays.Add(new PlayEvent(_period, _clock, PlayKind.PeriodEnd, false, null, null, ShotZone.Rim, false, Score(_home), Score(_away)));
            _pbp?.PeriodEnd(_period, _clock, _home.Team.Abbreviation, _away.Team.Abbreviation, Score(_home), Score(_away),
                            Score(_home) - _periodHomeStart, Score(_away) - _periodAwayStart);
            _periodOpen = false;

            bool regulationDone = _period >= _rules.Periods;
            if (regulationDone && Score(_home) != Score(_away))
            {
                _home.Box.PointsByPeriod = _homeByPeriod.ToArray();
                _away.Box.PointsByPeriod = _awayByPeriod.ToArray();
                _home.Box.Possessions = _home.Possessions;
                _away.Box.Possessions = _away.Possessions;
                Complete = true;
                return;
            }
            if (_period * 2 == _rules.Periods) { HalftimeAdjust(_home, _away); HalftimeAdjust(_away, _home); }
            _period++;
        }

        /// <summary>A game the human is watching live. K65 (run 354): it plays the same halftime read as Continue, unless he
        /// changed his system or scheme himself; but in <see cref="Team.Tactic"/>, so his live changes still count after it.</summary>
        public bool Interactive { get; set; }

        /// <summary>The halftime copy of a tactic (TX3, run 331): the read's system and scheme, the base's roles, presets and levers.</summary>
        internal static Tactic HalftimeTactic(Tactic t, OffensiveSystem sys, DefensiveScheme sch)
        {
            var adj = new Tactic { Auto = false, Roles = t.Roles, StarStopperId = t.StarStopperId, Presets = t.Presets, LateGamePreset = t.LateGamePreset,
                                   Levers = t.Levers, Assignments = t.Assignments, Matchups = t.Matchups };   // TX2: the levers play in the second half too
            TacticPreset.From(t, "halftime").ApplyTo(adj);
            adj.System = sys; adj.Scheme = sch;
            return adj;
        }

        /// <summary>
        /// The halftime read (#268): a manual coach who asked for it gets the counter to what the other bench is really
        /// running, for the second half only. Auto coaches plan before the game and don't adjust.
        /// </summary>
        private void HalftimeAdjust(Side us, Side them)
        {
            if (Interactive) return;   // TakeRead, at the halftime card or as the second half opens
            if (DueRead(us, them) is not { } read) return;
            us.Adjusted = HalftimeTactic(us.Team.Tactic, read.System, read.Scheme);
            LogAdjustment(us, read, _period);
        }

        /// <summary>The read a bench takes at halftime, or null: an auto coach, the read switched off, or already in the counter.</summary>
        private (OffensiveSystem System, DefensiveScheme Scheme)? DueRead(Side us, Side them)
        {
            var t = us.Team.Tactic;
            if (t.Auto || !t.HalftimeAdjust || (t.KeepSystem && !t.AssistantPlans)) return null;   // K52: "keep my system" keeps it all game
            // Both benches read what the other ran in the first half, even when the other's own read is already on.
            if (Read(us, them, them.LiveRead?.Own ?? (them.Team.Tactic.System, them.Team.Tactic.Scheme), _rules.OneAndOne) is not var (sys, sch)) return null;
            return sys == t.System && sch == t.Scheme ? null : (sys, sch);
        }

        private void LogAdjustment(Side us, (OffensiveSystem System, DefensiveScheme Scheme) read, int period) =>
            _pbp?.Line(period, _clock, $"Halftime adjustment: {us.Team.Abbreviation} switch to {Systems.Name(read.System).ToLower()} and {Systems.Name(read.Scheme).ToLower()} defense.");

        /// <summary>The first half is over and the second hasn't opened.</summary>
        private bool AtHalftime => !_periodOpen && !Complete && (_period - 1) * 2 == _rules.Periods;

        public void PlanTakenBack(bool home)
        {
            var us = home ? _home : _away;
            us.TipPlan = (us.Team.Tactic.System, us.Team.Tactic.Scheme);
        }

        public bool TakeRead(bool home)
        {
            var (us, them) = home ? (_home, _away) : (_away, _home);
            if (!Interactive || !AtHalftime || us.ReadSettled) return false;
            us.ReadSettled = true;
            if (us.TipPlan != (us.Team.Tactic.System, us.Team.Tactic.Scheme)) return false;   // he changed the plan: his call
            if (DueRead(us, them) is not { } read) return false;
            ApplyRead(home, read);
            return true;
        }

        public void ApplyRead(bool home, (OffensiveSystem System, DefensiveScheme Scheme) read)
        {
            var us = home ? _home : _away;
            var t = us.Team.Tactic;
            us.ReadSettled = true;
            us.LiveRead = ((t.System, t.Scheme), read);
            (t.System, t.Scheme) = read;
        }

        public ((OffensiveSystem System, DefensiveScheme Scheme) Own, (OffensiveSystem System, DefensiveScheme Scheme) Read)? ReadInForce(bool home) =>
            (home ? _home : _away).LiveRead;

        public void EndRead(bool home)
        {
            var us = home ? _home : _away;
            if (us.LiveRead is not { } on) return;
            var t = us.Team.Tactic;
            if (t.System == on.Read.System) t.System = on.Own.System;
            if (t.Scheme == on.Read.Scheme) t.Scheme = on.Own.Scheme;
            us.LiveRead = null;
        }

        public void WithOwnPlans(Action work)
        {
            var sides = new[] { _home, _away }.Where(s => s.LiveRead != null)
                .Select(s => (Side: s, On: s.LiveRead, Now: (s.Team.Tactic.System, s.Team.Tactic.Scheme))).ToList();
            foreach (var x in sides) EndRead(x.Side == _home);
            try { work(); }
            finally { foreach (var (s, on, now) in sides) { (s.Team.Tactic.System, s.Team.Tactic.Scheme) = now; s.LiveRead = on; } }
        }

        /// <summary>
        /// The assistant's read of the other bench (#268): the counter to what they are really running, for the players
        /// still able to play (the best nine dressed, fouled-out players left out). Null with nobody to play. A pure read.
        /// </summary>
        private static (OffensiveSystem system, DefensiveScheme scheme)? Read(Side us, Side them, (OffensiveSystem System, DefensiveScheme Scheme) theirs, bool college)
        {
            var rot = us.Dressed.Where(p => !us.Line(p).FouledOut).OrderByDescending(p => p.CurrentAbility).Take(9).ToList();
            if (rot.Count == 0) return null;
            return CoachAi.Counter(rot, theirs.System, theirs.Scheme, FitLevel.Between(us.Team, them.Team, college));   // H1077 (run L5): on the scale the game is played on
        }

        /// <summary>The halftime read for one side, the same one Continue applies (D75 A, run 69). Draws no random numbers.</summary>
        public (OffensiveSystem system, DefensiveScheme scheme)? HalftimeRead(bool home) =>
            Read(home ? _home : _away, home ? _away : _home, ((home ? _away : _home).Team.Tactic.System, (home ? _away : _home).Team.Tactic.Scheme), _rules.OneAndOne);

        /// <summary>#1064: the coach watching live asks for a timeout at the next dead ball. False with none left.</summary>
        public bool RequestTimeout(bool home)
        {
            var side = home ? _home : _away;
            if (Complete || side.TimeoutsLeft <= 0) return false;
            side.TimeoutRequested = true;
            return true;
        }

        public bool TimeoutPending(bool home) => (home ? _home : _away).TimeoutRequested;
        public void CancelTimeout(bool home) => (home ? _home : _away).TimeoutRequested = false;
        public void CancelLineup(bool home) { if (home) _homeRequest = null; else _awayRequest = null; }
        public int TimeoutsLeft(bool home) => (home ? _home : _away).TimeoutsLeft;

        public bool RequestPlay(bool home, PlayRequest call)
        {
            var side = home ? _home : _away;
            if (Complete || !side.Dressed.Contains(call.Man)) return false;
            side.Call = call; side.CallLost = PlayLoss.None;
            return true;
        }
        public void CancelPlay(bool home) => (home ? _home : _away).Call = null;
        public PlayLoss PlayLost(bool home) => (home ? _home : _away).CallLost;
        public PlayRequest? PlayPending(bool home) => (home ? _home : _away).Call;
        public bool BreakNext => _transition && _periodOpen;
        public double PlayRead(bool home) => (home ? _home : _away).CallRead;

        /// <summary>Run 547: the play being run on this trip's first shot, whether the ball got to him, and the shot logit it adds.</summary>
        private PlayRequest? _call;
        private bool _callHis;
        private double _callLogit;

        /// <summary>Run 547: take up the side's called play, if it can be run on this trip. A break, or a foul to stop the clock, leaves it
        /// waiting; a man who isn't on the floor any more loses it, and so does any play but the one for a three when only a three will do.</summary>
        private PlayRequest? TakeCall(Side off, bool halfCourt)
        {
            if (!halfCourt || off.Call is not { } call) return null;
            off.Call = null;
            off.CallLost = Array.IndexOf(off.OnCourt, call.Man) < 0 ? PlayLoss.OffTheFloor : _needThree && call.Play != CalledPlay.OffScreen ? PlayLoss.NeedThree : PlayLoss.None;
            return off.CallLost == PlayLoss.None ? call : null;
        }

        /// <summary>
        /// #1064 (run 168): timeouts at the dead ball before a possession. A coach's request first; otherwise a bench calls
        /// one to stop a run of <see cref="TimeoutRules.RunToStop"/> unanswered points (keeping its late-game reserve until
        /// the last 4 minutes; in college, K34 (run 186), keeping one for the last minute of a one-possession game), or, with the ball in the last shot-clock of a close game it trails or is tied in, to set up
        /// the last play (once a period). At most one a dead ball. Rule-based: no random numbers are drawn.
        /// </summary>
        private void Timeouts()
        {
            if (_transition) return;   // a live ball after a steal: no dead ball to call it in
            var off = _offense; var def = _defense;
            foreach (var side in new[] { off, def })
                if (side.TimeoutRequested)
                {
                    side.TimeoutRequested = false;
                    if (side.TimeoutsLeft > 0) { CallTimeout(side, TimeoutReason.Coach, 0); return; }
                }
            bool lateWindow = _period > _rules.Periods || (_period == _rules.Periods && _clock <= 240);
            int full = _period <= _rules.Periods ? _rules.MinutesPerPeriod * 60 : _cfg.OvertimeMinutes * 60;
            if (_clock >= full) return;   // a period just opened: the break was the timeout
            int diff = Score(off) - Score(def);
            // K38 (run 208), college only: the media timeout at the first dead ball under 16, 12, 8 and 4 minutes of each half
            // (a bench's own timeout called under a mark counts as that mark's, as in the real game).
            if (_to.HasMediaTimeouts && _period <= _rules.Periods && _mediaNext < TimeoutRules.MediaMarks.Length
                && _clock < TimeoutRules.MediaMarks[_mediaNext])
            {
                MediaTimeout();
                return;
            }
            // K38: college garbage time. The last two minutes of a 15-point game: neither bench calls one (a coach's own
            // request above still counts).
            if (_rules.Periods == 2 && _period >= _rules.Periods && _clock <= 120 && Math.Abs(diff) >= TimeoutRules.GarbageMargin) return;
            if (_period >= _rules.Periods && _clock <= _rules.ShotClockSeconds + 2 && _clock > 1 && diff is >= -3 and <= 0
                && off.TimeoutsLeft > 0 && off.LastPlayCallPeriod != _period)
            {
                off.LastPlayCallPeriod = _period;
                CallTimeout(off, TimeoutReason.LastPlay, 0);
                return;
            }
            // K34 (run 186): college, the last 4:00 of a one-possession game. A tired five's timeout is about the next play or
            // the clock, not the legs, and the bench keeps one for the last minute.
            bool closeLate = _rules.Periods == 2 && lateWindow && _clock <= 240 && Math.Abs(diff) <= 3;
            int keepForLastMinute = closeLate && _clock > 60 ? 1 : 0;
            // The last two minutes: a side behind by one to six with the ball draws up a play (at most one every 30 s of clock).
            if (_period >= _rules.Periods && _clock <= 120 && diff is >= -6 and <= -1 && off.TimeoutsLeft > keepForLastMinute && off.LastLateCallClock - _clock >= 30)
            {
                off.LastLateCallClock = _clock;
                CallTimeout(off, TimeoutReason.LatePlay, 0);
                return;
            }
            foreach (var side in new[] { off, def })
            {
                int spare = side.TimeoutsLeft - (lateWindow ? keepForLastMinute : _to.Reserve);
                if (side.RunAgainst >= TimeoutRules.RunToStop && spare > 0)
                {
                    CallTimeout(side, TimeoutReason.StopRun, side.RunAgainst);
                    return;
                }
            }
            // A breather: the five on the floor are worn down (below the sub-out line on average) and the bench can spare one.
            foreach (var side in new[] { off, def })
            {
                int spare = side.TimeoutsLeft - (lateWindow ? keepForLastMinute : _to.Reserve);
                if (spare > 0 && side.OnCourt.Average(p => side.Energy[p]) < _cfg.SubOutEnergy + TimeoutRules.BreatherMargin)
                {
                    // K28 (run 177): in the last two minutes a timeout is about the clock and the next play, not the legs
                    // (only the words change; when and whether it is called is as before).
                    var why = TimeoutReason.Breather;
                    if ((_period >= _rules.Periods && _clock <= 120) || closeLate)
                        why = side == off ? TimeoutReason.LatePlay : Score(side) < Score(off) ? TimeoutReason.StopClock : TimeoutReason.SetDefense;
                    CallTimeout(side, why, 0);
                    return;
                }
            }
        }

        /// <summary>Everyone on the floor sits for a stoppage's length (the bench's recovery rate); the clock doesn't move.</summary>
        private void Rest(double seconds)
        {
            double possFraction = seconds / 14.0;
            foreach (var s in new[] { _home, _away })
            foreach (var p in s.OnCourt)
            {
                double rec = _cfg.EnergyRecoverPerPossession * possFraction * (0.7 + p.Attributes[Attr.NaturalFitness] / 20.0);
                s.Energy[p] = Math.Min(s.Ceiling[p], s.Energy[p] + rec);
            }
        }

        /// <summary>K38 (run 208): a college media timeout. Nobody's timeout is used and no run is stopped (a run goes on
        /// after the break); the players rest. No random numbers are drawn.</summary>
        private void MediaTimeout()
        {
            int mark = TimeoutRules.MediaMarks[_mediaNext];
            while (_mediaNext < TimeoutRules.MediaMarks.Length && _clock < TimeoutRules.MediaMarks[_mediaNext]) _mediaNext++;
            Rest(TimeoutRules.MediaSeconds);
            _breakEdge = 0;   // #1350 review: the defence is set after the break
            _result.MediaTimeouts.Add(new MediaTimeoutCall(_period, _clock, mark, Score(_home), Score(_away)));
            if (_pbp != null) Log($"Media timeout (under {mark / 60}:00)");
        }

        private void CallTimeout(Side side, TimeoutReason reason, int run)
        {
            side.TimeoutsLeft--; side.Box.Timeouts = side.TimeoutsLeft; side.Box.TimeoutsUsed++;
            side.RunAgainst = 0; side.AfterTimeout = true;
            _afterRebound = false;   // run 380 review: after a timeout the defence is set, so no quick trip off the rebound
            _breakEdge = 0;          // #1350 review: nor an open first shot off the glass
            Rest(_to.Seconds);
            // K38: a bench's timeout under a media mark is that mark's media timeout.
            if (_to.HasMediaTimeouts && _period <= _rules.Periods)
                while (_mediaNext < TimeoutRules.MediaMarks.Length && _clock < TimeoutRules.MediaMarks[_mediaNext]) _mediaNext++;
            var call = new TimeoutCall(_period, _clock, side.IsHome, reason, run, side.TimeoutsLeft, Score(_home), Score(_away));
            _result.Timeouts.Add(call);
            if (_pbp != null) Log($"Timeout, {side.Team.Abbreviation} ({call.Why}; {call.LeftText})");   // a quick game builds no strings (#614)
        }

        /// <summary>Ask for a specific five at the next dead ball. Players who are hurt, fouled out or not on the roster are ignored.</summary>
        public void RequestLineup(bool home, IEnumerable<Player> five)
        {
            var side = home ? _home : _away;
            var chosen = five.Where(p => side.Dressed.Contains(p) && !side.Line(p).FouledOut).Distinct().Take(5).ToArray();
            if (home) _homeRequest = chosen; else _awayRequest = chosen;
        }

        public bool LineupPending(bool home) => (home ? _homeRequest : _awayRequest) is { Length: > 0 };

        /// <summary>Re-read the team's depth chart for minutes targets (tactics are read live every possession).</summary>
        public void RefreshTargets(bool home)
        {
            var side = home ? _home : _away;
            var chart = side.Team.DepthChart;
            if (chart == null || chart.MinutesTargets.Count == 0) return;
            double scale = _cfg.RegulationMinutes / 48.0;
            // Review (run 579): the minutes of the men who aren't here are shared out, as at the tip.
            double total = side.Dressed.Where(p => !side.Hurt.Contains(p)).Sum(p => chart.MinutesTargets.GetValueOrDefault(p.Id));
            double fill = total < 1 ? 1 : (240 - side.HurtMinutes * side.Hurt.Count) * scale / total;
            foreach (var p in side.Dressed)
                side.TargetSeconds[p] = (side.Hurt.Contains(p) ? side.HurtMinutes : chart.MinutesTargets.GetValueOrDefault(p.Id) * fill) * 60 * scale;
            side.Rotation.Clear();
            side.Rotation.AddRange(side.Dressed.Where(p => side.TargetSeconds[p] > 0).OrderByDescending(p => side.TargetSeconds[p]));
            if (side.Rotation.Count < 8) side.Rotation.AddRange(side.Dressed.Where(p => !side.Rotation.Contains(p)).Take(8 - side.Rotation.Count));
        }

        private void ApplyLineupRequest(Side side, ref Player[]? request)
        {
            if (request == null) return;
            var want = request;
            request = null;
            if (want.Length == 0) return;
            // Put the requested players in; fill any remaining spots with whoever was already out there.
            var current = side.OnCourt.ToList();
            var next = new List<Player>(want);
            foreach (var p in current) { if (next.Count >= 5) break; if (!next.Contains(p)) next.Add(p); }
            for (int i = 0; i < 5 && i < next.Count; i++) side.OnCourt[i] = next[i];
            side.ManualHoldUntil = _elapsed + _cfg.ManualLineupHoldSeconds;
            Log($"Lineup change: {string.Join(", ", want.Select(Nm))}");
        }

        // --------------------------------------------------------------------------------------
        private void RunPossession()
        {
            var off = _offense; var def = _defense;
            off.Possessions++;
            SetTactics(off); SetTactics(def);
            _offStar = Star(off);
            _fitLogit = FitFor(off, def) * (off.Team.Coach?.FitMultiplier ?? 1);
            // #1064: the play drawn up in a timeout this side called.
            if (off.AfterTimeout) { _fitLogit += TimeoutRules.AfterTimeoutLogit; off.AfterTimeout = false; }
            // Fourth-quarter game flow: a team well ahead eases off (rests starters, runs clock, loses focus) and the
            // team behind presses; leads shrink. Without it overtime came in ~3% of games, half the NBA's rate (critic review #2).
            // The last quarter of the game's length: a whole fourth quarter, but only the last 10 minutes of a college
            // second half (C4 step 0, #187: it ran for all 20, which squeezed every college margin).
            if (_period > _rules.Periods || (_period == _rules.Periods && _clock <= _rules.GameMinutes * 60 / 4.0))
            {
                int lead = Score(off) - Score(def);
                // H432 (run 387): only while the game is within reach (6-10 in the pros); a bigger lead is left alone.
                bool college = _rules.Periods == 2;
                double push = college ? _cfg.CollegeCatchUpLogit : _cfg.CatchUpLogit;
                int gap = Math.Abs(lead), most = college ? _cfg.CollegeCatchUpMaxLead : _cfg.CatchUpMaxLead;
                if (gap >= _cfg.CatchUpMinLead && gap <= most)
                    _fitLogit += lead < 0 ? push : -push * _cfg.CatchUpLeaderShare;
            }

            double pace = (off.Tac.Pace + def.Tac.Pace) / 2.0 + Tactics.PaceShift(off.Tac.System)
                          + (def.Tac.FullCourtPress ? Tactics.PressPace : 0); // run 194: a pressing defence speeds the game up
            // Pace is possessions per 48 minutes (Tactic.Pace), so a 40-minute FIBA game has 5/6 as many possessions.
            double meanSeconds = 48 * 60.0 / (2.0 * pace * _rules.PaceScale);
            // D83 A (run 380): a trip after a defensive rebound gets into its offence quicker than one after a make (the
            // defence isn't set); the other half-court trips take up the time it saves, so pace still sets the possessions.
            // The same single draw either way.
            bool afterRebound = _afterRebound;
            _afterRebound = false;
            double r = (_reboundTrips + _cfg.ReboundTripPrior * _cfg.ReboundTripPriorWeight) / (_halfCourtTrips + _cfg.ReboundTripPriorWeight);
            // D84 B (run 409): the pros don't stretch (HalfCourtStretch 0): a trip after a make keeps the pace's own mean
            // trip (real timing), and the game's possessions rise by what the rebound trips save.
            double stretch = 1 + _cfg.HalfCourtStretch * r * (1 - _cfg.ReboundTripShare) / Math.Max(0.2, 1 - r);
            double tripMean = meanSeconds * (afterRebound ? _cfg.ReboundTripShare : stretch);
            // D91 C part 3 (run 415): where the pace is fitted to real possessions (college, 40-minute games) the live-ball
            // seconds the clock now runs through come back off the half-court trip, so the game keeps its possessions.
            if (_cfg.LiveBallTripCredit > 0 && !_transition)
                tripMean = Math.Max(3, tripMean - _cfg.LiveBallTripCredit
                    * (_liveCharged + _cfg.LiveBallCreditPrior * _cfg.ReboundTripPriorWeight) / (_halfCourtTrips + _cfg.ReboundTripPriorWeight));
            if (!_transition) { _halfCourtTrips++; if (afterRebound) _reboundTrips++; }
            double seconds = _transition
                ? Math.Clamp(_rng.NextGaussian(_cfg.TransitionSeconds, 2.0), 2, 12)
                : Math.Clamp(_rng.NextGaussian(tripMean, _cfg.SecondsPerPossessionSd), 3, _rules.ShotClockSeconds);
            bool wasTransition = _transition;
            _transition = false;
            _breakNow = _breakEdge;
            _breakEdge = 0;

            // End of the fourth quarter (and overtime): game management. A team behind by 1-6 in the last 40 seconds
            // fouls straight away to stop the clock; otherwise the team ahead runs the clock. A team that is tied or
            // behind by one to three holds for the last shot so the other side can't answer, and down three it needs a
            // three. Without this, close games rarely ended tied and overtime was a third as common as in the NBA.
            _needThree = false;
            _wantTwo = false;
            bool intentionalFoul = false;
            // K28 (run 177): college benches foul earlier and further back (LateGame). The pros keep the 40-second window.
            bool finalPeriod = _period >= _rules.Periods;
            var lateFoul = wasTransition ? LateGame.Foul.None
                : LateGame.ShouldFoul(_rules.OneAndOne, finalPeriod, _clock, Score(off) - Score(def), _rules.BonusShots(def.TeamFouls + 1) == 1);
            if (finalPeriod && !wasTransition && _rules.OneAndOne && _clock <= LateGame.FoulWindowSeconds && _clock > 2
                && Score(off) - Score(def) is >= LateGame.FoulMin and <= LateGame.FoulMax)
                _result.LateFoulChances++;
            if (lateFoul != LateGame.Foul.None)
            {
                intentionalFoul = true;
                seconds = Math.Min(_clock - 1, 2 + _rng.NextDouble() * 3);
                _result.LateFouls.Add(new LateFoulCall(_period, _clock, !off.IsHome, Score(off) - Score(def), lateFoul));
            }
            else if (_period >= _rules.Periods && _clock <= _rules.ShotClockSeconds + 2 && !wasTransition)
            {
                int diff = Score(off) - Score(def);
                if (diff is >= 1 and <= 6)
                    seconds = Math.Min(_clock, _rules.ShotClockSeconds - _rng.NextDouble() * 3);
                else if (diff is >= -3 and <= 0)
                {
                    seconds = Math.Clamp(_clock - _rng.NextDouble() * 2.5, Math.Min(_clock, 1), _rules.ShotClockSeconds);
                    _needThree = diff == -3;
                    _wantTwo = diff == -2 && _rng.Chance(0.75); // down two: usually play for the tie
                }
            }

            // K28: college, the last minute, down four to ten with the ball: shoot early, and look for a three when it's needed.
            if (!intentionalFoul && !wasTransition)
            {
                var (hurried, three) = LateGame.Hurry(_rules.OneAndOne, finalPeriod, _clock, Score(off) - Score(def), seconds);
                seconds = hurried;
                _needThree |= three;
            }

            // Run 547: a play the coach called. It draws a number only when there is one.
            double read = off.CallRead;
            var ran = _call = TakeCall(off, !wasTransition && !intentionalFoul);
            // It takes its time to set up, but never the last minute's: the hurry, and the hold for the last shot, stand.
            if (ran != null && !(finalPeriod && _clock <= LateGame.HurryWindowSeconds)) seconds = Math.Max(seconds, _cfg.CallMinSeconds);
            if (!wasTransition && (ran != null || read > 0)) off.CallRead = PlayCalling.ReadAfter(read, ran != null, _cfg);
            double callClock = _clock;
            bool callShot = false, callGot = false;

            // Last possession of a period: use whatever time is left.
            seconds = Math.Min(seconds, _clock);
            _clock -= seconds;
            _elapsed += seconds;

            DrainEnergy(off, seconds); DrainEnergy(def, seconds);
            int pointsBefore = Score(off);

            // Run 194: the full-court press, whenever the offence doesn't come in transition (after a basket, a dead ball, and the
            // 82% of defensive rebounds that aren't run out; not on a late foul). It draws no
            // extra random numbers, so a game without a press plays exactly as before.
            _pressed = def.Tac.FullCourtPress && !wasTransition && !intentionalFoul;
            if (_pressed) { _result.PressedPossessions[off.IsHome ? 0 : 1]++; DrainEnergy(def, seconds * (Tactics.PressEnergyDrain - 1), clockless: true); }

            bool possessionLive = true;
            int chanceIndex = 0; // 0 = first shot, 1+ = after offensive rebound
            if (intentionalFoul)
            {
                // Foul the best free-throw shooter's teammate if possible: in practice, whoever has the ball. Two shots.
                var fouler = PickDefender(def, null, ShotZone.ShortMid);
                CommitFoul(def, fouler);
                // K11: under college rules a foul short of the bonus only gives the ball back, so the trailing side keeps
                // fouling (a second or so each time, credited to the players on court) until the shooter goes to the line.
                // If the clock runs out first, nobody shoots.
                bool ranOut = false;
                while (_rules.OneAndOne && def.TeamFouls < _rules.TeamFoulBonusThreshold && _clock > 0)
                {
                    Play(PlayKind.Foul, def, fouler);
                    BurnClock(0.5 + _rng.NextDouble());
                    if (_clock <= 0) { ranOut = true; break; }
                    fouler = PickDefender(def, null, ShotZone.ShortMid);
                    CommitFoul(def, fouler);
                }
                if (!ranOut)
                {
                    var target = off.OnCourt[_rng.Next(5)];
                    Play(PlayKind.Foul, def, fouler, target);
                    ShootBonus(off, def, target);
                    if (_pbp != null)
                    {
                        // K25's leftover (run 186), K76 (run 467): two players who share a surname are told apart.
                        string a = Nm(fouler), b = Nm(target);
                        Log(lateFoul == LateGame.Foul.OneAndOne
                            ? $"{a} fouls {b}, sending him to the one-and-one"
                            : $"{a} fouls {b} to stop the clock");
                    }
                }
                possessionLive = false;
            }
            while (possessionLive)
            {
                // 1. Turnover
                if (chanceIndex == 0 && TryTurnover(off, def)) { possessionLive = false; break; }

                // 2. Non-shooting foul (resets the shot clock; bonus free throws if in penalty)
                if (_rng.Chance(_cfg.NonShootingFoulRate * AggressionFoulScale(def) + (_pressed ? Tactics.PressFoulRate : 0)))
                {
                    var fouler = PickDefender(def, null, ShotZone.ShortMid);
                    CommitFoul(def, fouler);
                    Play(PlayKind.Foul, def, fouler);
                    if (def.TeamFouls >= _rules.TeamFoulBonusThreshold)
                    {
                        var shooter = PickShooter(off, wasTransition, deny: false);   // TX4 review: a Shooter denies catches, not reach-ins
                        ShootBonus(off, def, shooter);
                        possessionLive = false; break;
                    }
                    // Otherwise play on: a little more clock burns.
                    BurnClock(Math.Clamp(_rng.NextGaussian(8, 3), 1, 14));
                    _pressed = false; // run 194's review: the inbound after a reach-in is in the front court
                    continue;
                }

                // 3. Shot
                _callHis = _call != null && _rng.Chance(PlayCalling.Carry(read, _cfg));
                _callLogit = _call == null ? 0 : !_callHis ? PlayCalling.Broken(_call.Man, off.Tac, _cfg)
                    : PlayCalling.Skill(_call.Man, _call.Play, off.OnCourt, _cfg) + PlayCalling.Seen(read, _cfg)
                      + PlayCalling.Against(_call.Play, off.Tac.System, def.Tac.Scheme, _cfg, _rules.OneAndOne);
                if (_call != null) { callShot = true; callGot = _callHis; }
                var shooter2 = _callHis ? _call!.Man : PickShooter(off, wasTransition, covered: _call?.Man);   // covered: one of the other four
                var zone = PickZone(off, shooter2, wasTransition);
                var defender = PickDefender(def, shooter2, zone);
                possessionLive = ResolveShot(off, def, shooter2, defender, zone, wasTransition, ref chanceIndex);
                _call = null; _callHis = false; _callLogit = 0;   // run 547: the first shot only
                wasTransition = false;
                _breakNow = 0;
                _pressed = false; // only the first shot comes against a broken press
            }

            // Plus/minus for everyone on court
            int delta = Score(off) - pointsBefore;
            _call = null;
            if (ran != null) _result.CalledPlays.Add(new CalledPlayResult(_period, callClock, off.IsHome, ran.Play, ran.Man, callGot, callShot, delta));
            if (delta > 0) { def.RunAgainst += delta; off.RunAgainst = 0; }
            if (delta != 0)
            {
                foreach (var p in off.OnCourt) off.Line(p).PlusMinus += delta;
                foreach (var p in def.OnCourt) def.Line(p).PlusMinus -= delta;
            }

            // Dead ball after a possession: substitution window
            CheckSubstitutions(off, false);
            CheckSubstitutions(def, false);
        }

        // --------------------------------------------------------------------------------------
        /// <summary>#1350 (run 405): an aggressive defence reaches and bumps more; a soft one gives fewer fouls.</summary>
        private double AggressionFoulScale(Side def) => Math.Max(0.2, 1 + _cfg.AggressionFouls * (def.Tac.DefensiveAggression - 50) / 50.0);

        private bool TryTurnover(Side off, Side def)
        {
            double security = off.OnCourt.Average(p => (p.Attributes[Attr.BallHandling] + p.Attributes[Attr.Decisions]) / 2.0);
            double pressure = (def.Tac.Assignments == null
                                  ? def.OnCourt.Average(p => (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0)
                                  : PressureWithAssignments(def.Tac, def.OnCourt, _cfg))
                              + (def.Tac.DefensiveAggression - 50) / 25.0;
            double p = _cfg.TurnoverBase - _cfg.TurnoverSkillBeta * (security - pressure)
                       + Tactics.TurnoverShift(off.Tac, def.Tac) + off.ChemTurnover;
            // Run 194: the press. How much it forces depends on how well the pressers suit it (speed, stamina, hands).
            if (_pressed) p += Tactics.PressTurnover + Tactics.PressFitTurnover * (def.PressFit - 0.5);
            p = Math.Clamp(p, 0.04, 0.25 + _rules.TurnoverShift + (_pressed ? Tactics.PressTurnover : 0)); // K11: the college profile lifts the ceiling with the base
            if (!_rng.Chance(p)) return false;

            // Who turned it over: weighted by usage (handlers more often)
            var weights = off.OnCourt.Select(pl => 1.0 + pl.Attributes[Attr.BallHandling] * 0.3 + pl.Attributes[Attr.ShotCreation] * 0.2).ToArray();
            var culprit = off.OnCourt[_rng.WeightedIndex(weights)];
            off.Line(culprit).Turnovers++;

            if (_pressed) _result.PressTurnovers[off.IsHome ? 0 : 1]++;
            if (_rng.Chance(_pressed ? Tactics.PressLiveBallShare : _cfg.LiveBallTurnoverShare))
            {
                var stealWeights = def.OnCourt.Select(pl => ThiefWeight(pl, def.Line(pl).Steals, _cfg)).ToArray();
                var thief = def.OnCourt[_rng.WeightedIndex(stealWeights)];
                def.Line(thief).Steals++;
                _transition = true;
                Log(_pressed ? $"{Nm(thief)} picks it off in the press from {Nm(culprit)}" : $"{Nm(thief)} steals from {Nm(culprit)}");
                Play(PlayKind.Steal, def, thief, culprit);
            }
            else { Log($"Turnover by {Nm(culprit)}"); Play(PlayKind.Turnover, off, culprit); }
            return true;
        }

        /// <summary>TX4: the other side.</summary>
        private Side Opp(Side s) => s == _home ? _away : _home;

        /// <summary>TX4 (run 333): the ball pressure average with a Ball handler-assigned defender counted
        /// <see cref="EngineConfig.BallHandlerPressureWeight"/> times: who you put on the ball matters.</summary>
        internal static double PressureWithAssignments(Tactic tac, IReadOnlyList<Player> five, EngineConfig cfg)
        {
            double sum = 0, n = 0;
            foreach (var p in five)
            {
                double w = tac.AssignmentOf(p.Id) == DefAssignment.BallHandler ? cfg.BallHandlerPressureWeight : 1;
                sum += w * (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0; n += w;
            }
            return n > 0 ? sum / n : 0;
        }

        private Player PickShooter(Side off, bool transition, bool deny = true, Player? covered = null)
        {
            double star = off.Tac.StarUsage / 50.0 * Tactics.SharpnessFactor(off.Tac.System); // 1.0 = neutral
            var weights = new double[5];
            var caps = new double[5];
            for (int i = 0; i < 5; i++)
            {
                var p = off.OnCourt[i];
                weights[i] = ShotWeight(off, p, transition, star);
                // A star of the league may take a bigger share than the best player of a thin team.
                caps[i] = (_cfg.MaxShotShare + _cfg.StarShareBonus * StarTerm(p)) * (0.75 + 0.25 * star);  // the Star usage slider moves the cap too
                // The double team keys on the go-to man and comes before the cap: a doubled role-level scorer loses
                // shots, a capped star only a few (doubling him works mainly through the contest and the open looks).
                if (p == _offStar && _defense.Tac.DoubleStar) weights[i] *= _cfg.DoubleStarUsage;
            }
            TacticLevers.SpreadShots(off.Tac.Levers, weights);   // TX3: Ball movement spreads (or narrows) the shots before the cap, so Heavy cut can't beat it; Normal touches nothing
            SoftCapShare(weights, caps, _cfg.ShotShareOverCap);
            // The system tilt and fatigue come after the cap, so Pace-and-space still feeds its shooters and Post its bigs.
            for (int i = 0; i < 5; i++)
            {
                var p = off.OnCourt[i];
                weights[i] *= Tactics.SystemUsage(off.Tac.System, p) * (0.75 + 0.25 * off.Energy[p]);
                if (off.Tac.Levers is { } lv) weights[i] *= TacticLevers.Usage(lv, p);   // TX3 (run 331): play types lean the shots; Normal = 1
            }
            // TX4 (run 333): a Shooter-assigned defender on the floor denies the marked shooter some catches. None set = untouched.
            var dSide = Opp(off);
            if (deny && dSide.Tac.Assignments != null && dSide.OnCourt.Any(d => dSide.Tac.AssignmentOf(d.Id) == DefAssignment.Shooter)
                && MatchupAssignments.MarkedShooter(off.OnCourt) is { } ms)
                weights[Array.IndexOf(off.OnCourt, ms)] *= _cfg.ShooterDenial;
            if (covered != null) weights[Array.IndexOf(off.OnCourt, covered)] = 0;   // run 547
            return off.OnCourt[_rng.WeightedIndex(weights)];
        }

        /// <summary>The scorer the other team keys on. H105 (run 112): the go-to man is whoever the shot weights favour (role and the star term included, before the system tilt),
        /// so the double team goes to the player who actually takes the shots.</summary>
        private Player Star(Side s)
        {
            double star = s.Tac.StarUsage / 50.0 * Tactics.SharpnessFactor(s.Tac.System);
            return s.OnCourt.MaxBy(p => ShotWeight(s, p, false, star))!;
        }

        /// <summary>A player's shot weight before the system tilt and fatigue. Star usage sharpens or flattens the
        /// distribution; his role tilts it. H105 (run 112): the shot attributes top out at 20, so SGA (all 20s) shared shots evenly with good
        /// teammates while role players on thin teams led the league. A star of the league (CA above the floor) is the go-to
        /// man wherever he plays; it isn't relative to his teammates, so a thin team's best player gains nothing.</summary>
        private double ShotWeight(Side off, Player p, bool transition, double star) =>
            ShotWeightOf(_cfg, off.Tac.RoleOf(p), p, transition, star);

        /// <summary>H105: how far above the league's star line a player is (0 below it, at most StarAbilityCap).</summary>
        private double StarTerm(Player p) => StarTermOf(_cfg, p);
        private Player? _offStar;
        private readonly Dictionary<(long, long, int), double> _fitCache = new();

        /// <summary>Tactics fit for these two fives and their tactics, cached (lineups repeat all game).</summary>
        private double FitFor(Side off, Side def)
        {
            static long Key(Player[] five) { long k = 0; foreach (var p in five) k += (long)p.Id * 2654435761L; return k; }
            int tac = (int)off.Tac.System * 16 + (int)def.Tac.Scheme;
            var key = (Key(off.OnCourt), Key(def.OnCourt), tac);
            if (!_fitCache.TryGetValue(key, out var v))
            {
                double? level = FitLevel.Shared(off.Team.FitLeague, def.Team.FitLeague);   // H1077 (run L5): one scale for both sides
                _fitCache[key] = v = Tactics.FitLogit(off.Tac, def.Tac, off.OnCourt, def.OnCourt, _cfg, _rules.OneAndOne, level, level)
                    + Familiarity.Logit(off.Known, off.Tac.System, def.Known, def.Tac.Scheme, _cfg);   // K52 (run 463)
            }
            return v;
        }
        private double _fitLogit;

        private void SetTactics(Side s)
        {
            var t = s.Adjusted ?? s.Team.Tactic;
            if (t.LateGamePreset is { } name && _period >= _rules.Periods && _clock <= 300 && Math.Abs(HomeScore - AwayScore) <= 6
                && t.Presets.FirstOrDefault(p => p.Name == name) is { } preset)
                s.Tac = s.ClutchTactic(preset);
            else s.Tac = t;
        }

        /// <summary>Set for a possession that must end in a three (down three at the end of the game).</summary>
        private bool _needThree;
        /// <summary>Set for a possession going for a tying two (down two at the end of the game).</summary>
        private bool _wantTwo;

        private ShotZone PickZone(Side off, Player shooter, bool transition)
        {
            if (_needThree) return _rng.Chance(0.35) ? ShotZone.CornerThree : ShotZone.AboveBreakThree;
            if (_callHis) return (ShotZone)_rng.WeightedIndex(PlayCalling.Zones(shooter, _call!.Play, _defense.Tac.Scheme, _cfg));   // run 547
            if (_wantTwo) return _rng.Chance(0.6) ? ShotZone.Rim : ShotZone.ShortMid;
            var t = shooter.Tendencies;
            var baseW = _cfg.ZoneBaseWeight;
            double threeEmphasis = off.Tac.ThreePointEmphasis / 50.0;
            var w = new double[5];
            double rate = t.ThreePointRate <= _cfg.ThreeRateKnee ? t.ThreePointRate
                : _cfg.ThreeRateKnee + (t.ThreePointRate - _cfg.ThreeRateKnee) * _cfg.ThreeRateAboveKnee;
            double threeFactor = (rate / 35.0) * threeEmphasis;
            if (_cfg.ThreeGameKnee > 0 && off.Line(shooter).ThreePA is var tpa && tpa >= _cfg.ThreeGameKnee)
                threeFactor *= Math.Pow(1 - _cfg.ThreeGameDecay, tpa - _cfg.ThreeGameKnee + 1);
            double driveFactor = (t.DriveRate + t.PostUpRate) / 40.0;
            double midFactor = 1.0 + t.IsolationRate / 40.0 - threeFactor * 0.25;

            w[(int)ShotZone.Rim] = baseW[0] * driveFactor * (transition ? 1.6 : 1.0) * (_pressed ? Tactics.PressBrokenRimWeight : 1.0);
            w[(int)ShotZone.ShortMid] = baseW[1] * Math.Max(0.3, midFactor);
            w[(int)ShotZone.LongMid] = baseW[2] * Math.Max(0.3, midFactor);
            w[(int)ShotZone.CornerThree] = baseW[3] * threeFactor * (transition ? 1.2 : 1.0);
            w[(int)ShotZone.AboveBreakThree] = baseW[4] * threeFactor * (transition ? 1.3 : 1.0);
            var roleMix = Roles.Info(off.Tac.RoleOf(shooter)).ZoneMix;
            var sysMix = Tactics.SystemZoneMix(off.Tac.System);
            var defMix = Tactics.SchemeZoneMix(_defense.Tac.Scheme);
            var role = off.Tac.RoleOf(shooter);
            for (int i = 0; i < 5; i++) w[i] *= RoleZone(role, roleMix, i, t.ThreePointRate) * sysMix[i] * defMix[i];
            TacticLevers.ApplyPossession(off.Tac.Levers, w);   // TX3 (run 331): the Possession rows and the P&R card; Normal touches nothing
            TacticLevers.ApplyLocation(off.Tac.Levers, w);   // TX2 (run 330): the Location influence dials; Normal touches nothing
            return (ShotZone)_rng.WeightedIndex(w);
        }

        /// <summary>
        /// U3 (run 481, H666): a role's zone mix, except that a big role (Post Scorer, Rim Runner, Rim Protector)
        /// no longer drowns a shooter's own three-point habit. From a three-point rate of <see cref="EngineConfig.StretchRateFrom"/>
        /// (a share of his shots) the role's three multipliers rise toward 1, reaching it <see cref="EngineConfig.StretchRateSpan"/>
        /// points later: Wembanyama (32) and Jokić (25) took 2.3 and 1.8 threes a game as post scorers (real about 7 and 4.7).
        /// </summary>
        private double RoleZone(Role role, double[] roleMix, int zone, int threeRate) => StretchZone(_cfg, role, roleMix[zone], zone, threeRate);

        private Player PickDefender(Side def, Player? shooter, ShotZone zone)
        {
            // The star stopper takes the other team's best scorer.
            if (shooter != null && shooter == _offStar && def.Tac.StarStopperId is { } sid && def.OnCourt.FirstOrDefault(p => p.Id == sid) is { } stopper && _rng.Chance(0.85))
                return stopper;
            // Run 349 (the Defence tab's MATCHUPS): the defender you put on this man takes him most of the time. None set
            // (null) takes no draw, so every other team's games are what they were.
            if (shooter != null && def.Tac.Matchups is { } mm && mm.TryGetValue(shooter.Id, out var mid)
                && def.OnCourt.FirstOrDefault(p => p.Id == mid) is { } mine && _rng.Chance(_cfg.AssignedGuardShare))
                return mine;
            // TX4 (run 333): matchup assignments. The defender assigned to the shooter's kind of player takes him most of the
            // time. A team with none set (null) takes none of these branches, so its draws and results are what they were (#TX-a).
            var asg = def.Tac.Assignments;
            if (asg != null && shooter != null)
            {
                var offFive = Opp(def).OnCourt;
                // TX4 review: each assigned defender resolves to ONE man, by the rule the page's GUARDS column shows.
                var takes = def.OnCourt.Where(p => MatchupAssignments.Guards(def.Tac.AssignmentOf(p.Id), offFive, MatchupAssignments.Positional(p, offFive)) == shooter).ToList();
                if (takes.Count > 0 && _rng.Chance(_cfg.AssignedGuardShare)) return takes.Count == 1 ? takes[0] : _rng.Pick(takes);
            }
            // Nearest-position defender most of the time, otherwise anyone (help, switches; switching teams more often).
            if (shooter != null && _rng.Chance(def.Tac.Scheme == DefensiveScheme.SwitchEverything ? 0.6 : 0.7))
            {
                var same = def.OnCourt.Where(p => p.PrimaryPosition == shooter.PrimaryPosition || p.SecondaryPosition == shooter.PrimaryPosition).ToList();
                // TX4: a Free safety guards nobody, and a defender assigned elsewhere stays with his own man, while anyone
                // else can (none left: help, below).
                if (asg != null)
                    same = same.Where(p => def.Tac.AssignmentOf(p.Id) == DefAssignment.HeadCoach).ToList();
                if (same.Count > 0) return _rng.Pick(same);
            }
            if (zone == ShotZone.Rim)
            {
                // TX4: the Free safety is the one rotating to the rim; a Shooter stays home.
                var w = def.OnCourt.Select(p => ((double)p.Attributes[Attr.InteriorDefense] + p.Attributes[Attr.Block])
                    * (asg == null ? 1 : def.Tac.AssignmentOf(p.Id) switch { DefAssignment.FreeSafety => 1.5, DefAssignment.Shooter => 0.5, _ => 1 })).ToArray();
                return def.OnCourt[_rng.WeightedIndex(w)];
            }
            return def.OnCourt[_rng.Next(5)];
        }

        /// <summary>TX4 (run 333): the contest the assignments add. On the ball: a Free safety closes out late on jumpers; a
        /// Shooter stays home on the marked shooter's threes. Help: each Free safety on the floor protects the rim (half on short
        /// twos) and each Shooter helps less. 0 for a team with none set.</summary>
        internal static double AssignmentContest(Tactic tac, IReadOnlyList<Player> defFive, Player defender, Player? shooter, Player? marked, ShotZone zone, EngineConfig cfg)
        {
            if (tac.Assignments == null) return 0;
            double c = 0;
            var mine = tac.AssignmentOf(defender.Id);
            if (mine == DefAssignment.FreeSafety && zone != ShotZone.Rim) c -= cfg.FreeSafetyCloseout;
            if (mine == DefAssignment.Shooter && zone.IsThree() && shooter != null && shooter == marked) c += cfg.ShooterStaysHome;
            double help = zone == ShotZone.Rim ? 1 : zone == ShotZone.ShortMid ? 0.5 : 0;
            if (help > 0)
                foreach (var p in defFive)
                {
                    var a = tac.AssignmentOf(p.Id);
                    if (a == DefAssignment.FreeSafety) c += cfg.FreeSafetyRimHelp * help;
                    else if (a == DefAssignment.Shooter && p != defender) c -= cfg.ShooterRimHelp * help;
                }
            return c;
        }

        private double Contest(Side def, Player defender, ShotZone zone, Player? shooter = null)
        {
            double individual = OnBall(defender, zone);
            double help = def.OnCourt.Average(p => (double)p.Attributes[Attr.HelpDefense]);
            double length = (defender.WingspanCm - 210) / 10.0; // ±1 per 10 cm
            double c = individual * 0.7 + help * 0.3 + length * 0.4;
            // Roles: rim protectors on the floor protect the rim; 3-and-D wings and glue guys contest their man harder.
            if (zone == ShotZone.Rim) c += Math.Min(1.5, def.OnCourt.Sum(p => Roles.Info(def.Tac.RoleOf(p)).RimDefense));
            else c += Roles.Info(def.Tac.RoleOf(defender)).PerimeterDefense;
            c += Tactics.SchemeContest(def.Tac.Scheme, zone);
            if (_pressed && zone == ShotZone.Rim) c -= Tactics.PressBrokenRimContest; // run 194: beat the press, and it's a layup
            c += def.Team.Coach?.ContestBonus ?? 0; // the coach's defensive teaching
            // Tired defenders contest worse.
            c -= (1 - def.Energy[defender]) * 4.0;
            if (def.Tac.Assignments != null)   // TX4 (run 333): on-ball and help effects of the assignments; none set = 0
                c += AssignmentContest(def.Tac, def.OnCourt, defender, shooter, shooter == null ? null : MatchupAssignments.MarkedShooter(Opp(def).OnCourt), zone, _cfg);
            return c;
        }

        private double Skill(Player shooter, ShotZone zone) => ShotSkill(shooter, zone);

        /// <summary>H271 + H581 (run 443): shooting skill above <see cref="EngineConfig.ShotSkillKnee"/> counts at
        /// <see cref="EngineConfig.ShotSkillAboveKnee"/>.
        /// H615 (run 464): at the rim the part above the knee counts at <see cref="EngineConfig.RimSkillAboveKnee"/>.</summary>
        private double KneedSkill(double skill, ShotZone zone) => GameSimulator.KneedSkill(skill, zone, _cfg);

        private static double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));

        /// <summary>Returns true if the possession continues (offensive rebound).</summary>
        private bool ResolveShot(Side off, Side def, Player shooter, Player defender, ShotZone zone, bool transition, ref int chanceIndex)
        {
            var line = off.Line(shooter);
            int z = (int)zone;

            // Shooting foul?
            double foulRate = _cfg.ShootingFoulRateByZone[z] * (1 + (21 - defender.Attributes[Attr.Discipline]) / 20.0 * 0.5) * (def.Team.Coach?.FoulMultiplier ?? 1)
                             * AggressionFoulScale(def);
            bool fouled = _rng.Chance(foulRate);

            double contest = Contest(def, defender, zone, shooter);
            if (transition) contest -= 2.5; // open looks in transition
            // #1350 (run 405): the first shot after a defensive rebound is more open against a side that sent men to the glass,
            // less open against one that got back.
            contest -= _cfg.GlassBackEdge * _breakNow;
            contest -= Unicorns.Edge(off.OnCourt, off.Tac, shooter, _cfg);   // D99 (run 563)
            // Doubling the star: he faces two defenders; whoever he finds is open.
            if (def.Tac.DoubleStar && _offStar != null && off.OnCourt.Contains(_offStar))
                contest += shooter == _offStar ? _cfg.DoubleStarContest : -_cfg.DoubleStarOpenLook;
            double logit = _cfg.ZoneBaseLogit[z]
                           + _cfg.SkillBeta * (zone.IsThree() ? _cfg.ThreeSkillShare : 1.0) * (KneedSkill(Skill(shooter, zone), zone) - 11)
                           - _cfg.ContestBeta * (contest - 11)
                           - _cfg.FatigueBeta * (1 - off.Energy[shooter])
                           + (off.IsHome ? _cfg.HomeLogit : _cfg.AwayLogit)
                           + off.Form[shooter]
                           // Score effects: a team well ahead eases off, a team well behind pushes, so big leads shrink.
                           - _cfg.ScoreEffectPerPoint * Math.Clamp(Score(off) - Score(def), -25, 25)
                           // Tactics: how well both sides' players suit their system and scheme, and how the two match up.
                           + _fitLogit + off.ChemLogit + _callLogit
                           // A player in a role he suits plays a little better.
                           + _cfg.RoleFitLogit * (Roles.Stars(shooter, off.Tac.RoleOf(shooter)) - 3);
            double pMake = Sigmoid(logit);

            // A fouled shot is much harder to finish: the contact usually wins (NBA: about 2.5 and-ones a team a game).
            if (fouled) pMake *= _cfg.AndOneRate;

            // Blocks (only on missed shots inside the arc)
            bool made = _rng.Chance(pMake);
            Player? blocker = null;
            if (!made && !zone.IsThree() && !fouled)
            {
                // H94 (run 109): most blocks come from the help, not the man guarding the shooter, so any of the five can
                // block, weighted by his Block rating (D98: no longer by size and position too), the man on the ball a little
                // more (much more on a mid-range pull-up). D98 (run 561): the chance follows what the five add up to, so guards'
                // blocks come on top of the centre's. One draw, always taken.
                var pool = def.OnCourt;
                Span<double> w = stackalloc double[pool.Length];
                double sum = 0;
                for (int i = 0; i < pool.Length; i++)
                {
                    var p = pool[i];
                    w[i] = BlockWeight(p) * (p == defender ? (zone == ShotZone.Rim ? _cfg.BlockOnBallRim : _cfg.BlockOnBallMid) : 1);
                    sum += w[i];
                }
                double blockRate = (zone == ShotZone.Rim ? _cfg.BlockRateRim : _cfg.BlockRateMid)
                                   * Math.Pow(sum / pool.Length, _cfg.BlockTeamSlope);
                double u = _rng.NextDouble();
                if (u < blockRate)
                {
                    // The same draw, scaled back to 0-1, picks who.
                    double pick = u / blockRate * sum;
                    blocker = pool[^1];
                    for (int i = 0; i < pool.Length; i++) { pick -= w[i]; if (pick < 0) { blocker = pool[i]; break; } }
                    def.Line(blocker).Blocks++;
                    Log($"{Nm(blocker)} blocks {Nm(shooter)}");
                }
            }

            if (fouled)
            {
                var foulerLine = def.Line(defender);
                CommitFoul(def, defender);
                if (made)
                {
                    var assister = RecordFieldGoal(off, shooter, zone, made: true, transition);
                    line.AndOnes++;
                    _pbp?.MadeBasket(_period, _clock, off.Team.Abbreviation, Score(off), Score(def), line, shooter, assister, zone, andOne: true);
                    Play(PlayKind.Shot, off, shooter, assister, zone, made: true, defender, contest);
                    Play(PlayKind.Foul, def, defender, shooter, zone);
                    ShootFreeThrows(off, def, shooter, 1);
                }
                else
                {
                    Play(PlayKind.Foul, def, defender, shooter, zone);
                    ShootFreeThrows(off, def, shooter, zone.IsThree() ? 3 : 2);
                }
                return false;
            }

            var assist = RecordFieldGoal(off, shooter, zone, made, transition);
            Play(PlayKind.Shot, off, shooter, made ? assist : blocker, zone, made, defender, contest);
            // D91 C (run 412): the clock runs while the ball is in the air (the shot is logged at its release).
            LiveBallBurn(LiveBall.Flight(zone, blocker != null));
            if (made)
            {
                _pbp?.MadeBasket(_period, _clock, off.Team.Abbreviation, Score(off), Score(def), line, shooter, assist, zone, andOne: false);
                return false;
            }

            // Rebound (D91 C: the clock runs while it is fought for; Rebound charges it)
            return Rebound(off, def, zone, ref chanceIndex, shooter);
        }

        /// <summary>Record a field-goal attempt in the box score. Returns the assister of a made, assisted basket (else null).</summary>
        private Player? RecordFieldGoal(Side off, Player shooter, ShotZone zone, bool made, bool transition)
        {
            var line = off.Line(shooter);
            line.FGA++;
            line.ZoneAttempts[(int)zone]++;
            if (zone.IsThree()) line.ThreePA++;
            if (!made) return null;

            line.FGM++;
            line.ZoneMakes[(int)zone]++;
            _lastScorer = shooter;
            int pts = zone.IsThree() ? 3 : 2;
            line.Points += pts;
            if (zone.IsThree()) line.ThreePM++;

            // Assist
            double assistedShare = _cfg.AssistedShareByZone[(int)zone] * (transition ? 1.1 : 1.0) * Tactics.AssistFactor(off.Tac.System)
                                   * TacticLevers.AssistShare(off.Tac.Levers, zone);   // TX3: exactly 1 at Normal
            if (_callHis) assistedShare = Math.Min(assistedShare * PlayCalling.AssistFactor(_call!.Play), 0.97);   // run 547
            if (off.Tac.Levers is { PossessionNormal: false }) assistedShare = Math.Min(assistedShare, 0.97);   // TX3 review: stacked rows never make every make assisted
            if (_rng.Chance(assistedShare))
            {
                var others = off.OnCourt.Where(p => p != shooter).ToArray();
                var w = others.Select(p => Math.Pow(p.Attributes[Attr.Passing] * 0.6 + p.Attributes[Attr.CourtVision] * 0.4, 2.2) * (0.6 + p.Tendencies.PassFirst / 100.0)
                                             * Roles.Info(off.Tac.RoleOf(p)).Playmaking
                                             * (_call != null && !_callHis && p == _call.Man && PlayCalling.FindsTheOpenMan(p, off.Tac) ? PlayCalling.OutletPull : 1)).ToArray();
                var passer = others[_rng.WeightedIndex(w)];
                off.Line(passer).Assists++;
                return passer;
            }
            return null;
        }

        /// <summary>U3 part 2 (run 482, H666): how much of a three-point shooter's own pull on the offensive glass is left
        /// when he misses from 24 feet: he is behind the play, not in the pack under the rim (a stretch big's three no longer
        /// counts his full rebounding as if he stood in the paint).</summary>
        private double CrashShare(Player p, ShotZone zone, Player? shooter) => shooter != null && p == shooter && zone.IsThree() ? _cfg.ThreeShooterCrashShare : 1.0;

        private bool Rebound(Side off, Side def, ShotZone zone, ref int chanceIndex, Player? shooter = null)
        {
            // Team rebound / out of bounds: possession simply changes hands. D91 C (run 412): the clock runs until the ball
            // is over the line (review: to the whistle, not a full scramble); a rebound taken runs the scramble.
            if (_rng.Chance(_cfg.TeamReboundShare)) { LiveBallBurn(LiveBall.OutOfBounds); return false; }
            LiveBallBurn(LiveBall.Rebound);

            double offStrength = off.OnCourt.Sum(p => (p.Attributes[Attr.OffensiveRebounding] * (0.5 + p.Tendencies.CrashGlass / 100.0) + (p.HeightCm - 200) * 0.08) * CrashShare(p, zone, shooter));
            double defStrength = def.OnCourt.Sum(p => p.Attributes[Attr.DefensiveRebounding] + (p.HeightCm - 200) * 0.08);
            double crash = (off.Tac.CrashGlass - 50) / 50.0 * 0.05;
            double longRebound = zone.IsThree() ? 0.02 : 0.0; // long misses slightly favour the offence
            double pOff = _cfg.OffensiveReboundBase + _cfg.ReboundSkillBeta * (offStrength - defStrength) / 5.0 + crash + longRebound
                          + Tactics.ZoneOffRebound(def.Tac.Scheme); // run 194: nobody boxes out the 1-3-1's weak side
            pOff = Math.Clamp(pOff, 0.12, 0.42);

            if (_rng.Chance(pOff))
            {
                var w = off.OnCourt.Select(p => Math.Pow(Math.Max(0.5, p.Attributes[Attr.OffensiveRebounding] + (p.HeightCm - 195) * 0.1 + p.Attributes[Attr.Vertical] * 0.3), _cfg.ReboundSharePower) * (0.5 + p.Tendencies.CrashGlass / 100.0) * CrashShare(p, zone, shooter)).ToArray();
                var r = off.OnCourt[_rng.WeightedIndex(w)];
                off.Line(r).OReb++;
                chanceIndex++;
                // D91 C (run 412): the board is logged when it is taken (the 2D court runs the clock from the release to
                // it), then the second chance takes its time. A putback chance is quick.
                Log($"Offensive rebound {Nm(r)}");
                Play(PlayKind.OffensiveRebound, off, r);
                BurnClock(Math.Clamp(_rng.NextGaussian(6, 3), 1, 14));
                return _clock > 0;
            }
            else
            {
                var w = def.OnCourt.Select(p => Math.Pow(Math.Max(0.5, p.Attributes[Attr.DefensiveRebounding] + (p.HeightCm - 195) * 0.12 + p.Attributes[Attr.Strength] * 0.2), _cfg.ReboundSharePower)).ToArray();
                var r = def.OnCourt[_rng.WeightedIndex(w)];
                def.Line(r).DReb++;
                Play(PlayKind.DefensiveRebound, def, r);
                // #1350 (run 405): the more the missing side crashed, the fewer men it had back.
                double runOut = Math.Clamp(_cfg.RunOutShare + _cfg.GlassRunOut * (off.Tac.CrashGlass - 50) / 50.0, 0.04, 0.5);
                if (_rng.Chance(runOut)) _transition = true; // outlet and run
                else _afterRebound = true;                 // D83 A: no run-out, but a quick trip into the half court
                _breakEdge = (off.Tac.CrashGlass - 50) / 50.0;
                return false;
            }
        }

        /// <summary>
        /// Free throws for a common foul in the bonus: two shots, or under college rules (K11) a one-and-one from the 7th
        /// team foul in a half (the second shot only if the first goes in) and two from the 10th.
        /// </summary>
        private void ShootBonus(Side off, Side def, Player shooter)
        {
            if (_rules.BonusShots(def.TeamFouls) != 1) { ShootFreeThrows(off, def, shooter, 2); return; }
            int made = off.Line(shooter).FTM;
            ShootFreeThrows(off, def, shooter, 1);
            if (off.Line(shooter).FTM > made) ShootFreeThrows(off, def, shooter, 1);
        }

        private void ShootFreeThrows(Side off, Side def, Player shooter, int count)
        {
            var line = off.Line(shooter);
            double p = Sigmoid(_cfg.FtBaseLogit + _cfg.FtSkillBeta * (shooter.Attributes[Attr.FreeThrow] - 11) + (shooter.Attributes[Attr.Composure] - 11) * 0.02);
            for (int i = 0; i < count; i++)
            {
                line.FTA++;
                if (_rng.Chance(p)) { line.FTM++; line.Points++; _lastScorer = line.Player; _pbp?.FreeThrow(line.Player); Play(PlayKind.FreeThrow, off, shooter, made: true); }
                else
                {
                    Play(PlayKind.FreeThrow, off, shooter);
                    if (i < count - 1) continue;
                    // Missed last free throw: live rebound (D91 C: the clock starts as it comes off the rim; Rebound charges it).
                    int dummy = 0;
                    if (Rebound(off, def, ShotZone.Rim, ref dummy))
                    {
                        // Simplify: offensive board on a FT miss becomes a quick putback attempt.
                        var zone = ShotZone.Rim;
                        var r = off.OnCourt[_rng.Next(5)];
                        var d = PickDefender(def, r, zone);
                        int ci = 1;
                        while (ResolveShot(off, def, r, d, zone, false, ref ci) && _clock > 0) { }
                    }
                }
            }
        }

        private void CommitFoul(Side def, Player fouler)
        {
            _breakNow = 0;   // #1350 review: after any whistle the defence is set (a reach-in's inbound, a putback off a free throw)
            var l = def.Line(fouler);
            l.Fouls++;
            def.TeamFouls++;
            if (l.Fouls >= _rules.FoulsToFoulOut && !l.FouledOut)
            {
                l.FouledOut = true;
                Log($"{Nm(fouler)} fouls out");
                ReplacePlayer(def, fouler, force: true);
            }
        }

        // --------------------------------------------------------------------------------------
        /// <summary>D91 C (run 412): live-ball seconds (a flight, a rebound) on the clock, scaled by
        /// <see cref="EngineConfig.LiveBallClock"/> (every game from run 415). No random draw.</summary>
        private void LiveBallBurn(double seconds)
        {
            if (_cfg.LiveBallClock <= 0) return;
            double before = _clock;
            BurnClock(seconds * _cfg.LiveBallClock);
            _liveCharged += before - _clock;
        }

        /// <summary>Consume extra game clock inside a possession, crediting minutes and fatigue to both sides.</summary>
        private void BurnClock(double seconds)
        {
            seconds = Math.Min(_clock, seconds);
            if (seconds <= 0) return;
            _clock -= seconds;
            _elapsed += seconds;
            DrainEnergy(_home, seconds);
            DrainEnergy(_away, seconds);
        }

        /// <param name="clockless">Run 194: extra legwork only (the press): drains the five on the floor, adds no minutes and rests nobody.</param>
        private void DrainEnergy(Side side, double seconds, bool clockless = false)
        {
            double possFraction = seconds / 14.0;
            foreach (var p in side.OnCourt)
            {
                double drain = _cfg.EnergyDrainPerPossession * possFraction * (1.6 - p.Attributes[Attr.Stamina] / 20.0);
                side.Energy[p] = Math.Max(0.3, side.Energy[p] - drain);
                if (!clockless) side.Line(p).Seconds += seconds;
            }
            if (clockless) return;
            foreach (var p in side.Team.Roster)
            {
                if (Array.IndexOf(side.OnCourt, p) >= 0) continue;
                double rec = _cfg.EnergyRecoverPerPossession * possFraction * (0.7 + p.Attributes[Attr.NaturalFitness] / 20.0);
                side.Energy[p] = Math.Min(side.Ceiling[p], side.Energy[p] + rec);
            }
        }

        private bool IsClosingTime() =>
            _period >= _rules.Periods && _clock < 360 && Math.Abs(Score(_home) - Score(_away)) <= 8;

        /// <summary>Garbage time: the game is decided, so the deep bench plays.</summary>
        private bool IsBlowout()
        {
            int margin = Math.Abs(Score(_home) - Score(_away));
            if (_period < _rules.Periods) return _period == _rules.Periods - 1 && _clock < 180 && margin >= 28;
            return margin >= _cfg.BlowoutMargin + (int)(_clock / 60.0 * 1.5);
        }

        private void CheckSubstitutions(Side side, bool force)
        {
            if (_elapsed < side.ManualHoldUntil) return; // the coach picked this five; leave it alone for a while
            double regulation = _rules.GameMinutes * 60.0;
            double progress = Math.Min(1.0, _elapsed / regulation);
            bool closing = IsClosingTime();

            if (IsBlowout())
            {
                // Rest the rotation: anyone in the top rotation slots who is still out there comes off for the deep bench.
                for (int i = 0; i < 5; i++)
                {
                    var p = side.OnCourt[i];
                    if (side.Rotation.IndexOf(p) is >= 0 and < 8) ReplacePlayer(side, p, force: true, progress, deepBench: true);
                }
                return;
            }

            if (closing)
            {
                // Closing lineup: get the starters back on the floor if they have legs.
                foreach (var starter in side.Starters)
                {
                    if (Array.IndexOf(side.OnCourt, starter) >= 0 || side.Line(starter).FouledOut || side.Energy[starter] < 0.45) continue;
                    // Replace the weakest non-starter on the floor.
                    var weakest = side.OnCourt.Where(p => !side.Starters.Contains(p)).OrderBy(p => p.CurrentAbility).ThenBy(p => p.Overall).FirstOrDefault();
                    if (weakest == null) break;
                    side.OnCourt[Array.IndexOf(side.OnCourt, weakest)] = starter;
                }
                return;
            }

            for (int i = 0; i < 5; i++)
            {
                var p = side.OnCourt[i];
                var line = side.Line(p);
                bool foulTrouble = (_period <= 2 && line.Fouls >= 3) || (_period == 3 && line.Fouls >= 4);
                double aheadOfPace = line.Seconds - side.TargetSeconds[p] * progress;
                bool overMinutes = aheadOfPace > _cfg.MinutesSlackSeconds && progress < 0.97;
                bool tired = side.Energy[p] < _cfg.SubOutEnergy;
                if (tired || foulTrouble || overMinutes || (force && side.Energy[p] < _cfg.SubOutEnergy + 0.08))
                    ReplacePlayer(side, p, force: false, progress);
            }
        }

        private void ReplacePlayer(Side side, Player outgoing, bool force, double progress = 0, bool deepBench = false)
        {
            int slot = Array.IndexOf(side.OnCourt, outgoing);
            if (slot < 0) return;

            IEnumerable<Player> pool = deepBench
                ? side.Dressed.Where(p => side.Rotation.IndexOf(p) is < 0 or >= 8)
                : side.Rotation;
            IEnumerable<Player> candidates = pool
                .Where(p => Array.IndexOf(side.OnCourt, p) < 0 && !side.Line(p).FouledOut);
            if (!force) candidates = candidates.Where(p => side.Energy[p] >= _cfg.SubInMinEnergy || side.Energy[p] > side.Energy[outgoing] + 0.15);

            var list = candidates.ToList();
            if (list.Count == 0 && force)
                list = side.Dressed.Where(p => Array.IndexOf(side.OnCourt, p) < 0 && !side.Line(p).FouledOut).ToList();
            if (list.Count == 0) return;

            // Prefer the player furthest behind his minutes target, with positional fit and quality as tie-breakers.
            double regulation = _rules.GameMinutes * 60.0;
            var pick = list
                .OrderByDescending(p => (side.TargetSeconds[p] * progress - side.Line(p).Seconds) / 60.0 + PositionFit(p, outgoing) * 2.0 + Lineups.Quality(p) * 0.4
                    - (side.Hurt.Contains(p) ? HurtLast : 0))
                .First();
            // H940 (run 572): a man who plays hurt comes on when his minutes are due, not to give a fit man a longer rest.
            if (!force && side.Hurt.Contains(pick) && !side.Hurt.Contains(outgoing) && side.Line(pick).Seconds >= side.TargetSeconds[pick] * progress) return;
            side.OnCourt[slot] = pick;
        }

        /// <summary>H940 (run 572): how far down the bench's queue a man who plays hurt stands, in minutes behind his target.</summary>
        private const double HurtLast = 8;

        private static int PositionFit(Player sub, Player outgoing)
        {
            if (sub.PrimaryPosition == outgoing.PrimaryPosition) return 3;
            if (sub.SecondaryPosition == outgoing.PrimaryPosition || sub.PrimaryPosition == outgoing.SecondaryPosition) return 2;
            return Math.Abs((int)sub.PrimaryPosition - (int)outgoing.PrimaryPosition) <= 1 ? 1 : 0;
        }

        private void Log(string s) => _pbp?.Line(_period, _clock, s);

        /// <summary>Record a play as data for the tracker (logged games only; reads no random numbers, run 80).</summary>
        private void Play(PlayKind kind, Side side, Player? actor, Player? other = null, ShotZone zone = ShotZone.Rim, bool made = false, Player? defender = null, double? contest = null)
        {
            if (_log) _result.Plays.Add(new PlayEvent(_period, _clock, kind, side.IsHome, actor, other, zone, made, Score(_home), Score(_away)) { Defender = defender, Contest = contest });
        }
    }
}
