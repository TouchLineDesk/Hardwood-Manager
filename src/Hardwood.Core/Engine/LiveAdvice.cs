using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>How a choice compares with leaving things as they are, for the next few minutes.</summary>
public enum AdviceTag { Now, Good, Ok, Poor }

/// <summary>One side's five as it stands: the men, what they run, how fresh each is and what the side knows of its plans.</summary>
/// <param name="Known">The side's familiarity with systems and schemes as it stood at tip-off.</param>
public sealed record FloorSide(IReadOnlyList<Player> Five, Tactic Tactic, Func<Player, double> Energy, FitLevel Level, Tactic Known)
{
    /// <param name="against">The other side: the engine reads both on one scale (<see cref="FitLevel.Between"/>, H1077).</param>
    public static FloorSide Of(Team t, Team against, IReadOnlyList<Player> five, Func<Player, double> energy, bool college) =>
        new(five, t.Tactic, energy, FitLevel.Between(t, against, college), t.Tactic);
}

/// <summary>
/// Run 543 (Danny's `danny-match-clarity-dec24`: no choice without a true, measured reason): what a sub, a system, a scheme
/// or a new matchup is worth right now, in points per 100 trips against leaving things alone. It adds up the terms the
/// engine plays a possession with (who shoots, from where, over whom, how tired, the ball lost, the boards, the plan's fit
/// and matchup) for the ten on the floor. A pure read: it draws nothing and changes nothing.
/// <para>Checked against the engine by <c>hardwood liveadvice</c>: at a moment in a game a coin decides whether the coach
/// follows the tag, and the next four minutes are counted (3,500 NBA games a line, points per 100 trips against leaving things
/// alone). Good: offence +4.0 and +4.2, defence +4.3 and +4.8, a sub +3.0. Poor: −4.5 and −6.1, −4.9 and −4.8, −6.4. OK: within
/// 1.2 of nothing. College (14,000 games) agrees: Good +3.2 and +2.9, Poor −4.2 and −4.8; but not on a Good sub (−0.2), which the page doesn't claim there. Run it again after an engine change.</para>
/// </summary>
public static class LiveAdvice
{
    /// <summary>The gain, or loss, in points per 100 trips from which a choice is called Good, or Poor.</summary>
    public const double Notable = 3;
    /// <summary>Shots from the field in 100 trips (second chances in, turnovers and fouls out).</summary>
    private const double Shots = 88;
    /// <summary>What a point of shot logit is worth over 100 trips, for a term that counts on every shot.</summary>
    private const double PerLogit = 0.54 * Shots;
    /// <summary>Misses a rebound decides, in 100 trips.</summary>
    private const double Misses = 0.45 * Shots;
    /// <summary>What a lost ball, and a second chance, are worth in points.</summary>
    private const double PerTurnover = 1.15, PerBoard = 1.05;

    /// <summary>The same for who guards whom, which moves less. Not shown on any page: in 23,500 measured games a switch of this
    /// size did no better than leaving things alone (see <see cref="Guards"/>).</summary>
    public const double NotableGuards = 1.5;

    public static AdviceTag Tag(double gain, bool guards = false)
    {
        double line = guards ? NotableGuards : Notable;
        return gain >= line ? AdviceTag.Good : gain <= -line ? AdviceTag.Poor : AdviceTag.Ok;
    }

    // ---------------------------------------------------------------- the plan
    /// <summary>A change of system or scheme, in points per 100 trips: how much better it suits the five on the floor, how much
    /// better it does against what they run, how much better your side knows it, the shots it makes, and the ball lost (or won).</summary>
    public readonly record struct PlanGain(double Suits, double Against, double Known, double Shots, double Ball)
    {
        public double Total => Suits + Against + Known + Shots + Ball;
        public static PlanGain operator +(PlanGain a, PlanGain b) => new(a.Suits + b.Suits, a.Against + b.Against, a.Known + b.Known, a.Shots + b.Shots, a.Ball + b.Ball);
    }

    private static double Suits(FloorSide us, OffensiveSystem s, EngineConfig cfg, bool college) =>
        s == OffensiveSystem.Balanced ? 0 : PerLogit * cfg.SystemFitLogit * (college ? Tactics.CollegeSystemFitScale : 1) * (Systems.Fit(s, us.Five.ToList(), us.Level) - 0.5);
    private static double Suits(FloorSide us, DefensiveScheme d, EngineConfig cfg, bool college) =>
        d == DefensiveScheme.Man ? 0 : PerLogit * cfg.SchemeFitLogit * (college ? Tactics.CollegeSchemeFitScale : 1) * (Systems.Fit(d, us.Five.ToList(), us.Level) - 0.5);

    /// <summary>What running <paramref name="to"/> is worth against running <paramref name="from"/>, on the scheme they are in.</summary>
    public static PlanGain Offence(FloorSide us, FloorSide them, DefensiveScheme theirs, OffensiveSystem from, OffensiveSystem to, EngineConfig cfg, bool college)
    {
        double k = PerLogit * (college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit);
        double Lost(OffensiveSystem s) => 100 * PerTurnover * Tactics.TurnoverShift(new Tactic { System = s }, Straight);
        return new(Suits(us, to, cfg, college) - Suits(us, from, cfg, college), k * (Tactics.Matchup(to, theirs) - Tactics.Matchup(from, theirs)),
            PerLogit * cfg.FamiliarityLogit * (Familiarity.Of(us.Known, to) - Familiarity.Of(us.Known, from)),
            Scored(us, them, cfg, to, theirs).Shots - Scored(us, them, cfg, from, theirs).Shots, Lost(from) - Lost(to));
    }
    private static readonly Tactic Straight = new() { System = OffensiveSystem.Balanced, Scheme = DefensiveScheme.Man };

    /// <summary>What defending in <paramref name="to"/> is worth against <paramref name="from"/>, on the system they are in.</summary>
    public static PlanGain Defence(FloorSide us, FloorSide them, OffensiveSystem theirs, DefensiveScheme from, DefensiveScheme to, EngineConfig cfg, bool college)
    {
        double k = PerLogit * (college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit);
        double Won(DefensiveScheme d) => 100 * PerTurnover * Tactics.TurnoverShift(Straight, new Tactic { Scheme = d });
        double Second(DefensiveScheme d) => Misses * PerBoard * Tactics.ZoneOffRebound(d);   // their second chances
        return new(Suits(us, to, cfg, college) - Suits(us, from, cfg, college), k * (Tactics.Matchup(theirs, from) - Tactics.Matchup(theirs, to)),
            PerLogit * cfg.FamiliarityLogit * (Familiarity.Of(us.Known, to) - Familiarity.Of(us.Known, from)),
            Scored(them, us, cfg, theirs, from).Shots - Scored(them, us, cfg, theirs, to).Shots + Second(from) - Second(to), Won(to) - Won(from));
    }

    // ---------------------------------------------------------------- the men
    /// <summary>A sub, in points per 100 trips: his side's shooting, its defending, the boards, the ball kept and won, how he suits
    /// what you run, and his fresher (or more tired) legs.</summary>
    public readonly record struct SubGain(double Scoring, double Defending, double Boards, double Ball, double Suits, double Legs)
    {
        public double Total => Scoring + Defending + Boards + Ball + Suits + Legs;
    }

    /// <summary>What <paramref name="p"/> in place of <paramref name="man"/> is worth, at both ends.</summary>
    public static SubGain Sub(FloorSide us, Player man, Player p, FloorSide them, EngineConfig cfg, bool college) =>
        Sub(us, man, p, them, cfg, college, Scored(us, them, cfg), Scored(them, us, cfg));
    private static SubGain Sub(FloorSide us, Player man, Player p, FloorSide them, EngineConfig cfg, bool college, (double Shots, double Ball, double Boards) o, (double Shots, double Ball, double Boards) d)
    {
        var next = us with { Five = us.Five.Select(x => x == man ? p : x).ToList() };
        // His own part is judged with the legs of the man he replaces, so what is left is his legs.
        var level = next with { Energy = x => us.Energy(x == p ? man : x) };
        var (o1, d1) = (Scored(level, them, cfg), Scored(them, level, cfg));
        var (o2, d2) = (Scored(next, them, cfg), Scored(them, next, cfg));
        double suits = Suits(next, us.Tactic.System, cfg, college) - Suits(us, us.Tactic.System, cfg, college) + Suits(next, us.Tactic.Scheme, cfg, college) - Suits(us, us.Tactic.Scheme, cfg, college);
        return new(o1.Shots - o.Shots, d.Shots - d1.Shots, o1.Boards - o.Boards - (d1.Boards - d.Boards), o1.Ball - o.Ball - (d1.Ball - d.Ball), suits, o2.Shots - o1.Shots - (d2.Shots - d1.Shots));
    }

    /// <summary>Run 545: the one change the assistant would make now: a man for a man, an offence or a defence.</summary>
    public sealed record Change(Player? Out, Player? In, OffensiveSystem? System, DefensiveScheme? Scheme, double Gain);

    /// <summary>Trips the assistant keeps quiet about the plan, or about the men, after either has changed: the change gets its chance first.</summary>
    public const int Rest = 12;

    /// <summary>The change worth most now, if one is worth calling Good; else null. The assistant's one-line tip.
    /// Checked by <c>hardwood liveadvice --kind tip</c>: +6.1 points per 100 trips over the next four minutes (standard error 0.7, 2,500
    /// NBA games). Followed all game (<c>--follow</c>, 2,400 games a seed, two seeds): the subs +1.4 and +2.0 (0.6), the plans, from a
    /// plan picked at random, +4.1 and +3.9 (0.6).</summary>
    /// <param name="bench">Who can go in; empty to leave the men alone. Under college rules a Good sub isn't borne out, so none is offered.</param>
    /// <param name="plans">Whether a new offence or defence may be offered.</param>
    public static Change? Best(FloorSide us, FloorSide them, IReadOnlyList<Player> bench, bool plans, EngineConfig cfg, bool college)
    {
        Change? best = null;
        void Try(Change c) { if (Tag(c.Gain) == AdviceTag.Good && (best == null || c.Gain > best.Gain)) best = c; }
        if (!college && bench.Count > 0)
        {
            var (now, theirs) = (Scored(us, them, cfg), Scored(them, us, cfg));
            foreach (var o in us.Five)
            foreach (var p in bench) Try(new(o, p, null, null, Sub(us, o, p, them, cfg, college, now, theirs).Total));
        }
        if (plans)
        {
            foreach (var x in Enum.GetValues<OffensiveSystem>().Where(x => x != us.Tactic.System))
                Try(new(null, null, x, null, Offence(us, them, them.Tactic.Scheme, us.Tactic.System, x, cfg, college).Total));
            foreach (var x in Tactics.Schemes(college).Where(x => x != us.Tactic.Scheme))
                Try(new(null, null, null, x, Defence(us, them, them.Tactic.System, us.Tactic.Scheme, x, cfg, college).Total));
        }
        return best;
    }

    /// <summary>What guarding by <paramref name="next"/> (one of theirs → his defender) is worth against the pairs now. Kept for
    /// <c>hardwood liveadvice --kind matchup</c> only: the measurement doesn't bear it out, so the match screen gives no verdict on a switch.</summary>
    /// <param name="set">The matchups now were set by you: the engine keeps to them more than to the usual pairs by position.</param>
    public static double Guards(FloorSide us, FloorSide them, IReadOnlyDictionary<int, Player> now, IReadOnlyDictionary<int, Player> next, bool set, EngineConfig cfg) =>
        Scored(them, us, cfg, guards: now, share: set ? cfg.AssignedGuardShare : ByPosition).Shots - Scored(them, us, cfg, guards: next, share: cfg.AssignedGuardShare).Shots;
    /// <summary>How often the engine gives a shooter a defender of his own position when no matchups are set.</summary>
    private const double ByPosition = 0.7;

    /// <summary>The points <paramref name="off"/> should score in 100 trips against <paramref name="def"/>, on the engine's own terms:
    /// from its shots, and what the ball kept and the second chances add.</summary>
    private static (double Shots, double Ball, double Boards) Scored(FloorSide off, FloorSide def, EngineConfig cfg, OffensiveSystem? system = null, DefensiveScheme? scheme = null,
        IReadOnlyDictionary<int, Player>? guards = null, double share = ByPosition)
    {
        var (sys, sch) = (system ?? off.Tactic.System, scheme ?? def.Tactic.Scheme);
        var (o, d) = (off.Five, def.Five);
        double star = off.Tactic.StarUsage / 50.0 * Tactics.SharpnessFactor(sys);
        var use = o.Select(p => GameSimulator.ShotWeightOf(cfg, off.Tactic.RoleOf(p), p, false, star) * Tactics.SystemUsage(sys, p) * (0.75 + 0.25 * off.Energy(p))).ToArray();
        double all = use.Sum(), help = d.Average(p => (double)p.Attributes[Attr.HelpDefense]);
        double rim = Math.Min(1.5, d.Sum(p => Roles.Info(def.Tactic.RoleOf(p)).RimDefense)), points = 0;
        // Each defender's part of the contest in each zone, the same whoever shoots.
        var on = new double[5][]; var any = new double[5];
        for (int z = 0; z < 5; z++)
        {
            var zone = (ShotZone)z;
            on[z] = d.Select(x => GameSimulator.OnBall(x, zone) * 0.7 + (x.WingspanCm - 210) / 10.0 * 0.4 - (1 - def.Energy(x)) * 4
                + (zone == ShotZone.Rim ? 0 : Roles.Info(def.Tactic.RoleOf(x)).PerimeterDefense)).ToArray();
            any[z] = on[z].Average();
        }
        for (int i = 0; i < o.Count; i++)
        {
            var p = o[i];
            var zones = ZoneShares(p, off.Tactic, sys, sch, cfg);
            double edge = Unicorns.Edge(o, off.Tactic, p, cfg);   // D99 (run 563)
            double role = cfg.RoleFitLogit * (Roles.Stars(p, off.Tactic.RoleOf(p)) - 3) - cfg.FatigueBeta * (1 - off.Energy(p));
            // Who has him: his own man, else one of his position, else anybody.
            var man = guards != null && guards.TryGetValue(p.Id, out var g) ? new[] { d.ToList().IndexOf(g) }
                : Enumerable.Range(0, d.Count).Where(k => d[k].PrimaryPosition == p.PrimaryPosition || d[k].SecondaryPosition == p.PrimaryPosition).ToArray();
            for (int z = 0; z < 5; z++)
            {
                var zone = (ShotZone)z;
                double contest = (man.Length == 0 ? any[z] : share * man.Average(k => on[z][k]) + (1 - share) * any[z])
                    + help * 0.3 + (zone == ShotZone.Rim ? rim : 0) + Tactics.SchemeContest(sch, zone) - edge;
                double logit = cfg.ZoneBaseLogit[z] + role - cfg.ContestBeta * (contest - 11)
                    + cfg.SkillBeta * (zone.IsThree() ? cfg.ThreeSkillShare : 1) * (GameSimulator.KneedSkill(GameSimulator.ShotSkill(p, zone), zone, cfg) - 11);
                points += use[i] / all * zones[z] * (zone.IsThree() ? 3 : 2) / (1 + Math.Exp(-logit)) * Shots;
            }
        }
        double security = o.Average(p => (p.Attributes[Attr.BallHandling] + p.Attributes[Attr.Decisions]) / 2.0);
        double pressure = d.Average(p => (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0);
        double crash = o.Sum(p => p.Attributes[Attr.OffensiveRebounding] * (0.5 + p.Tendencies.CrashGlass / 100.0) + (p.HeightCm - 200) * 0.08);
        double box = d.Sum(p => p.Attributes[Attr.DefensiveRebounding] + (p.HeightCm - 200) * 0.08);
        return (points, 100 * PerTurnover * cfg.TurnoverSkillBeta * (security - pressure), Misses * PerBoard * cfg.ReboundSkillBeta * (crash - box) / 5.0);
    }

    // ---------------------------------------------------------------- a play
    /// <summary>What a point more from the first shot is worth in 100 half-court trips: 84 of them get to one (the rest are lost balls and
    /// fouls before it), and a shot that goes in gives up the second chance a miss often brings (about an eighth of it).</summary>
    private const double FirstShots = 73;

    /// <summary>Run 547: a called play, in points per 100 trips it is called on, against running what you run: the shots he gets from it
    /// beside your usual ones, how he does with the man on him, how good he is at the play, what it does to their defence,
    /// his legs, and what the defence takes back because it sees it coming (never above 0).</summary>
    /// <param name="Guard">The defender likeliest to have him, or null in a zone.</param>
    public readonly record struct PlayGain(double Shots, double Matchup, double Skill, double Against, double Legs, double Seen, Player? Guard)
    {
        /// <summary>D99 (run 563): what he gives when they take the play away, because he passes like a guard: the man they left is open (0 for anybody else).</summary>
        public double Finds { get; init; }
        public double Total => Shots + Matchup + Skill + Against + Legs + Seen + Finds;
    }

    /// <summary>What calling <paramref name="play"/> for <paramref name="man"/> is worth on the next half-court trip.</summary>
    /// <param name="read">How much of your calls they remember (<see cref="GameSimulator.LiveGame.PlayRead"/>).</param>
    public static PlayGain Play(FloorSide us, FloorSide them, CalledPlay play, Player man, double read, EngineConfig cfg, bool college) =>
        new PlayBench(us, them, cfg, college).Gain(play, man, read);

    /// <summary>The ten on the floor as a called play finds them: the shot you would have had is worked out once, then any play for any man.
    /// <para>Checked by <c>hardwood liveadvice --kind play</c>, a coin deciding trip by trip whether the play is called (12,000 NBA games a seed,
    /// three seeds; points per 100 such trips against leaving it, standard error 0.8, 0.6 and 1.2): Good +3.2, +4.2 and +3.0; OK −0.4, −0.2 and
    /// +0.6; Poor −6.3, −6.3 and −6.8. College (6,000 games): Good +7.8 (1.4), OK −0.1, Poor −4.6. The best play on every trip
    /// (<c>--every</c>) loses 3.6, 3.4 and 2.3 (0.6): they learn to wait for it. Run it again after an engine change.</para>
    /// <para>On the trip out of your own timeout (<c>--timeout</c>, run 549, the same games and seeds): Good +7.0, +2.9 and +3.5 (1.5); OK +0.8, +2.0
    /// and −0.3; Poor −9.4, −2.2 and −7.1 (2.5). College (6,000 games): Good +9.9 (2.8), Poor −5.0 (4.4).</para></summary>
    public sealed class PlayBench
    {
        private readonly FloorSide _us, _them;
        private readonly EngineConfig _cfg;
        private readonly bool _college;
        private readonly Player _star;
        private readonly double _help, _rim, _loose, _usual;
        private readonly double[] _any, _share, _late, _found;

        public PlayBench(FloorSide us, FloorSide them, EngineConfig cfg, bool college)
        {
            (_us, _them, _cfg, _college) = (us, them, cfg, college);
            var (o, d, sch, sys) = (us.Five, them.Five, them.Tactic.Scheme, us.Tactic.System);
            double sharp = us.Tactic.StarUsage / 50.0 * Tactics.SharpnessFactor(sys);
            _star = o.MaxBy(p => GameSimulator.ShotWeightOf(cfg, us.Tactic.RoleOf(p), p, false, sharp))!;
            _help = d.Average(p => (double)p.Attributes[Attr.HelpDefense]);
            _rim = Math.Min(1.5, d.Sum(p => Roles.Info(them.Tactic.RoleOf(p)).RimDefense));
            _loose = 1 + d.Average(p => (21 - p.Attributes[Attr.Discipline]) / 20.0 * 0.5);
            _any = Enumerable.Repeat(1.0 / d.Count, d.Count).ToArray();
            // The shot you would have had: whoever gets it, from where he takes them.
            var use = o.Select(p => GameSimulator.ShotWeightOf(cfg, us.Tactic.RoleOf(p), p, false, sharp) * (p == _star && them.Tactic.DoubleStar ? cfg.DoubleStarUsage : 1)).ToArray();
            GameSimulator.SoftCapShare(use, o.Select(p => (cfg.MaxShotShare + cfg.StarShareBonus * GameSimulator.StarTermOf(cfg, p)) * (0.75 + 0.25 * sharp)).ToArray(), cfg.ShotShareOverCap);
            for (int i = 0; i < use.Length; i++) use[i] *= Tactics.SystemUsage(sys, o[i]) * (0.75 + 0.25 * us.Energy(o[i]));
            double all = use.Sum();
            (_share, _late, _found) = (use.Select(u => u / all).ToArray(), new double[o.Count], new double[o.Count]);
            for (int i = 0; i < o.Count; i++)
            {
                var (zones, guards) = (ZoneShares(o[i], us.Tactic, sys, sch, cfg), GuardsOf(o[i], us, them, _star, cfg));
                _usual += _share[i] * (_found[i] = Of(o[i], zones, guards));
                _late[i] = Of(o[i], zones, guards, -cfg.CallBrokenLogit);
            }
        }

        /// <summary>What a man's shot is worth, from those zones over those defenders, fouls and free throws in.</summary>
        /// <param name="fresh">As if he weren't tired.</param>
        private double Of(Player p, double[] zones, double[] guards, double extra = 0, bool fresh = false)
        {
            var (d, cfg) = (_them.Five, _cfg);
            double add = extra - (fresh ? 0 : cfg.FatigueBeta * (1 - _us.Energy(p))) + cfg.RoleFitLogit * (Roles.Stars(p, _us.Tactic.RoleOf(p)) - 3);
            double edge = Unicorns.Edge(_us.Five, _us.Tactic, p, cfg);
            double ft = 1 / (1 + Math.Exp(-(cfg.FtBaseLogit + cfg.FtSkillBeta * (p.Attributes[Attr.FreeThrow] - 11)))), worth = 0;
            for (int z = 0; z < 5; z++)
            {
                var zone = (ShotZone)z;
                double contest = _help * 0.3 + (zone == ShotZone.Rim ? _rim : 0) + Tactics.SchemeContest(_them.Tactic.Scheme, zone) - edge;
                for (int k = 0; k < d.Count; k++)
                    if (guards[k] > 0)
                        contest += guards[k] * (GameSimulator.OnBall(d[k], zone) * 0.7 + (d[k].WingspanCm - 210) / 10.0 * 0.4 - (1 - _them.Energy(d[k])) * 4
                            + (zone == ShotZone.Rim ? 0 : Roles.Info(_them.Tactic.RoleOf(d[k])).PerimeterDefense));
                if (_them.Tactic.DoubleStar) contest += p == _star ? cfg.DoubleStarContest : -cfg.DoubleStarOpenLook;
                double logit = cfg.ZoneBaseLogit[z] - cfg.ContestBeta * (contest - 11) + add
                    + cfg.SkillBeta * (zone.IsThree() ? cfg.ThreeSkillShare : 1) * (GameSimulator.KneedSkill(GameSimulator.ShotSkill(p, zone), zone, cfg) - 11);
                double make = 1 / (1 + Math.Exp(-logit)), foul = Math.Min(0.9, cfg.ShootingFoulRateByZone[z] * _loose), pts = zone.IsThree() ? 3 : 2;
                worth += zones[z] * ((1 - foul) * make * pts + foul * (make * cfg.AndOneRate * (pts + ft) + (1 - make * cfg.AndOneRate) * pts * ft));
            }
            return worth;
        }

        /// <summary>One reason at a time, so the parts add up to the whole.</summary>
        public PlayGain Gain(CalledPlay play, Player man, double read)
        {
            var sch = _them.Tactic.Scheme;
            var his = PlayCalling.Zones(man, play, sch, _cfg);
            var mine = GuardsOf(man, _us, _them, _star, _cfg);
            double now = PlayCalling.Carry(read, _cfg), k = FirstShots * PlayCalling.Carry(0, _cfg);
            double skill = PlayCalling.Skill(man, play, _us.Five, _cfg), against = PlayCalling.Against(play, _us.Tactic.System, sch, _cfg, _college);
            double shots = Of(man, his, _any, fresh: true), guarded = Of(man, his, mine, fresh: true), skilled = Of(man, his, mine, skill, true), fits = Of(man, his, mine, skill + against, true);
            double tired = Of(man, his, mine, skill + against), seen = Of(man, his, mine, skill + against + PlayCalling.Seen(read, _cfg));
            // Covered: one of the other four has to make something.
            double others = 0, broken = 0, found = 0;
            for (int i = 0; i < _share.Length; i++) if (_us.Five[i] != man) { others += _share[i]; broken += _share[i] * _late[i]; found += _share[i] * _found[i]; }
            broken /= others;
            double finds = PlayCalling.FindsTheOpenMan(man, _us.Tactic) ? FirstShots * (1 - now) * (found / others - broken) : 0;
            double total = FirstShots * (now * seen + (1 - now) * broken - _usual);
            return new(k * (shots - _usual), k * (guarded - shots), k * (skilled - guarded), k * (fits - skilled), k * (tired - fits), total - k * (tired - _usual),
                Tactics.IsZone(sch) ? null : _them.Five[Array.IndexOf(mine, mine.Max())]) { Finds = finds };
        }
    }

    /// <summary>How often each of the defence's five has him, as the engine picks a shot's defender: the stopper on their go-to man, the
    /// matchup set, one of his position, else anybody.</summary>
    private static double[] GuardsOf(Player p, FloorSide off, FloorSide def, Player star, EngineConfig cfg)
    {
        var d = def.Five;
        var w = new double[d.Count];
        double left = 1;
        void Take(Func<Player, bool> who, double share)
        {
            var men = Enumerable.Range(0, d.Count).Where(k => who(d[k])).ToList();
            if (men.Count == 0) return;
            foreach (int k in men) w[k] += left * share / men.Count;
            left *= 1 - share;
        }
        if (p == star && def.Tactic.StarStopperId is { } stop) Take(x => x.Id == stop, 0.85);
        if (def.Tactic.Matchups is { } m && m.TryGetValue(p.Id, out int id)) Take(x => x.Id == id, cfg.AssignedGuardShare);
        Take(x => x.PrimaryPosition == p.PrimaryPosition || x.SecondaryPosition == p.PrimaryPosition, def.Tactic.Scheme == DefensiveScheme.SwitchEverything ? 0.6 : ByPosition);
        Take(_ => true, 1);
        return w;
    }

    /// <summary>Where a man's shots come from in the half court, as the engine weighs them (the usual mix, before a hot night cools).</summary>
    private static double[] ZoneShares(Player p, Tactic off, OffensiveSystem system, DefensiveScheme def, EngineConfig cfg)
    {
        var t = p.Tendencies; var role = off.RoleOf(p);
        double rate = t.ThreePointRate <= cfg.ThreeRateKnee ? t.ThreePointRate : cfg.ThreeRateKnee + (t.ThreePointRate - cfg.ThreeRateKnee) * cfg.ThreeRateAboveKnee;
        double three = rate / 35.0 * off.ThreePointEmphasis / 50.0, drive = (t.DriveRate + t.PostUpRate) / 40.0, mid = Math.Max(0.3, 1 + t.IsolationRate / 40.0 - three * 0.25);
        var (mix, sys, sch) = (Roles.Info(role).ZoneMix, Tactics.SystemZoneMix(system), Tactics.SchemeZoneMix(def));
        var w = new[] { drive, mid, mid, three, three };
        double sum = 0;
        for (int z = 0; z < 5; z++) sum += w[z] *= cfg.ZoneBaseWeight[z] * GameSimulator.StretchZone(cfg, role, mix[z], z, t.ThreePointRate) * sys[z] * sch[z];
        for (int z = 0; z < 5; z++) w[z] /= sum;
        return w;
    }
}
