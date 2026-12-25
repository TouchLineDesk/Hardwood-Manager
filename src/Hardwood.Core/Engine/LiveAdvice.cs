using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>How a choice compares with leaving things as they are, for the next few minutes.</summary>
public enum AdviceTag { Now, Good, Ok, Poor }

/// <summary>One side's five as it stands: the men, what they run, how fresh each is and what the side knows of its plans.</summary>
/// <param name="Known">The side's familiarity with systems and schemes as it stood at tip-off.</param>
public sealed record FloorSide(IReadOnlyList<Player> Five, Tactic Tactic, Func<Player, double> Energy, FitLevel Level, Tactic Known)
{
    public static FloorSide Of(Team t, IReadOnlyList<Player> five, Func<Player, double> energy, bool college) => new(five, t.Tactic, energy, FitLevel.Of(t, college), t.Tactic);
}

/// <summary>
/// Run 543 (Danny's `danny-match-clarity-dec24`: no choice without a true, measured reason): what a sub, a system, a scheme
/// or a new matchup is worth right now, in points per 100 trips against leaving things alone. It adds up the terms the
/// engine plays a possession with (who shoots, from where, over whom, how tired, the ball lost, the boards, the plan's fit
/// and matchup) for the ten on the floor. A pure read: it draws nothing and changes nothing.
/// <para>Checked against the engine by <c>hardwood liveadvice</c>: at a moment in a game a coin decides whether the coach
/// follows the tag, and the next four minutes are counted. The numbers are in the run file and under each constant.</para>
/// </summary>
public static class LiveAdvice
{
    /// <summary>The gain, or loss, in points per 100 trips from which a choice is called Good, or Poor.</summary>
    public const double Notable = 3;
    /// <summary>Shots from the field in 100 trips (second chances in, turnovers and fouls out).</summary>
    private const double Shots = 88;
    /// <summary>What a point of shot logit is worth over 100 trips, for a term that counts on every shot.</summary>
    private const double PerLogit = 0.54 * Shots;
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
    /// better it does against what they run, and how much better your side knows it.</summary>
    public readonly record struct PlanGain(double Suits, double Against, double Known)
    {
        public double Total => Suits + Against + Known;
    }

    /// <summary>What running <paramref name="to"/> is worth against running <paramref name="from"/>, on their scheme as it is.</summary>
    public static PlanGain Offence(FloorSide us, DefensiveScheme theirs, OffensiveSystem from, OffensiveSystem to, EngineConfig cfg, bool college)
    {
        double Suits(OffensiveSystem s) => s == OffensiveSystem.Balanced ? 0 : cfg.SystemFitLogit * (college ? Tactics.CollegeSystemFitScale : 1) * (Systems.Fit(s, us.Five.ToList(), us.Level) - 0.5);
        double k = college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit;
        return new(PerLogit * (Suits(to) - Suits(from)), PerLogit * k * (Tactics.Matchup(to, theirs) - Tactics.Matchup(from, theirs)),
            PerLogit * cfg.FamiliarityLogit * (Familiarity.Of(us.Known, to) - Familiarity.Of(us.Known, from)));
    }

    /// <summary>What defending in <paramref name="to"/> is worth against <paramref name="from"/>, on their system as it is.</summary>
    public static PlanGain Defence(FloorSide us, OffensiveSystem theirs, DefensiveScheme from, DefensiveScheme to, EngineConfig cfg, bool college)
    {
        double Suits(DefensiveScheme d) => d == DefensiveScheme.Man ? 0 : cfg.SchemeFitLogit * (college ? Tactics.CollegeSchemeFitScale : 1) * (Systems.Fit(d, us.Five.ToList(), us.Level) - 0.5);
        double k = college ? cfg.CollegeMatchupLogit : cfg.MatchupLogit;
        return new(PerLogit * (Suits(to) - Suits(from)), PerLogit * k * (Tactics.Matchup(theirs, from) - Tactics.Matchup(theirs, to)),
            PerLogit * cfg.FamiliarityLogit * (Familiarity.Of(us.Known, to) - Familiarity.Of(us.Known, from)));
    }

    // ---------------------------------------------------------------- the men
    /// <summary>A man's shooting, and his defending, from a zone, on the engine's own scales (about 1 to 20).</summary>
    public static double Shooting(Player p, ShotZone z) => GameSimulator.ShotSkill(p, z);
    public static double Defending(Player p, ShotZone z) => GameSimulator.OnBall(p, z);

    /// <summary>What <paramref name="next"/> in place of the five on the floor is worth, at both ends.</summary>
    public static double Lineup(FloorSide us, IReadOnlyList<Player> next, FloorSide them, EngineConfig cfg)
    {
        var then = us with { Five = next };
        return Scored(then, them, cfg) - Scored(us, them, cfg) - (Scored(them, then, cfg) - Scored(them, us, cfg));
    }

    /// <summary>What guarding by <paramref name="next"/> (one of theirs → his defender) is worth against the pairs now. Kept for
    /// <c>hardwood liveadvice --kind matchup</c> only: the measurement doesn't bear it out, so the match screen gives no verdict on a switch.</summary>
    /// <param name="set">The matchups now were set by you: the engine keeps to them more than to the usual pairs by position.</param>
    public static double Guards(FloorSide us, FloorSide them, IReadOnlyDictionary<int, Player> now, IReadOnlyDictionary<int, Player> next, bool set, EngineConfig cfg) =>
        Scored(them, us, cfg, now, set ? cfg.AssignedGuardShare : ByPosition) - Scored(them, us, cfg, next, cfg.AssignedGuardShare);
    /// <summary>How often the engine gives a shooter a defender of his own position when no matchups are set.</summary>
    private const double ByPosition = 0.7;

    /// <summary>The points <paramref name="off"/> should score in 100 trips against <paramref name="def"/>, on the engine's own terms.</summary>
    private static double Scored(FloorSide off, FloorSide def, EngineConfig cfg, IReadOnlyDictionary<int, Player>? guards = null, double share = ByPosition)
    {
        var (o, d) = (off.Five, def.Five);
        double star = off.Tactic.StarUsage / 50.0 * Tactics.SharpnessFactor(off.Tactic.System);
        var use = o.Select(p => GameSimulator.ShotWeightOf(cfg, off.Tactic.RoleOf(p), p, false, star) * Tactics.SystemUsage(off.Tactic.System, p) * (0.75 + 0.25 * off.Energy(p))).ToArray();
        double all = use.Sum(), help = d.Average(p => (double)p.Attributes[Attr.HelpDefense]);
        double rim = Math.Min(1.5, d.Sum(p => Roles.Info(def.Tactic.RoleOf(p)).RimDefense)), points = 0;
        for (int i = 0; i < o.Count; i++)
        {
            var p = o[i];
            var zones = ZoneShares(p, off.Tactic, def.Tactic.Scheme, cfg);
            double role = cfg.RoleFitLogit * (Roles.Stars(p, off.Tactic.RoleOf(p)) - 3) - cfg.FatigueBeta * (1 - off.Energy(p));
            // Who has him: his own man, else one of his position, else anybody.
            var same = d.Where(x => x.PrimaryPosition == p.PrimaryPosition || x.SecondaryPosition == p.PrimaryPosition).ToList();
            var man = guards != null && guards.TryGetValue(p.Id, out var g) ? new List<Player> { g } : same;
            for (int z = 0; z < 5; z++)
            {
                var zone = (ShotZone)z;
                double On(Player x) => GameSimulator.OnBall(x, zone) * 0.7 + (x.WingspanCm - 210) / 10.0 * 0.4 - (1 - def.Energy(x)) * 4
                    + (zone == ShotZone.Rim ? 0 : Roles.Info(def.Tactic.RoleOf(x)).PerimeterDefense);
                double any = d.Average(On), contest = (man.Count == 0 ? any : share * man.Average(On) + (1 - share) * any)
                    + help * 0.3 + (zone == ShotZone.Rim ? rim : 0) + Tactics.SchemeContest(def.Tactic.Scheme, zone);
                double logit = cfg.ZoneBaseLogit[z] + role - cfg.ContestBeta * (contest - 11)
                    + cfg.SkillBeta * (zone.IsThree() ? cfg.ThreeSkillShare : 1) * (GameSimulator.KneedSkill(GameSimulator.ShotSkill(p, zone), zone, cfg) - 11);
                points += use[i] / all * zones[z] * (zone.IsThree() ? 3 : 2) / (1 + Math.Exp(-logit)) * Shots;
            }
        }
        double security = o.Average(p => (p.Attributes[Attr.BallHandling] + p.Attributes[Attr.Decisions]) / 2.0);
        double pressure = d.Average(p => (p.Attributes[Attr.Steal] + p.Attributes[Attr.PerimeterDefense]) / 2.0);
        points += 100 * PerTurnover * cfg.TurnoverSkillBeta * (security - pressure);
        double crash = o.Sum(p => p.Attributes[Attr.OffensiveRebounding] * (0.5 + p.Tendencies.CrashGlass / 100.0) + (p.HeightCm - 200) * 0.08);
        double box = d.Sum(p => p.Attributes[Attr.DefensiveRebounding] + (p.HeightCm - 200) * 0.08);
        return points + 0.45 * Shots * PerBoard * cfg.ReboundSkillBeta * (crash - box) / 5.0;
    }

    /// <summary>Where a man's shots come from in the half court, as the engine weighs them (the usual mix, before a hot night cools).</summary>
    private static double[] ZoneShares(Player p, Tactic off, DefensiveScheme def, EngineConfig cfg)
    {
        var t = p.Tendencies; var role = off.RoleOf(p);
        double rate = t.ThreePointRate <= cfg.ThreeRateKnee ? t.ThreePointRate : cfg.ThreeRateKnee + (t.ThreePointRate - cfg.ThreeRateKnee) * cfg.ThreeRateAboveKnee;
        double three = rate / 35.0 * off.ThreePointEmphasis / 50.0, drive = (t.DriveRate + t.PostUpRate) / 40.0, mid = Math.Max(0.3, 1 + t.IsolationRate / 40.0 - three * 0.25);
        var (mix, sys, sch) = (Roles.Info(role).ZoneMix, Tactics.SystemZoneMix(off.System), Tactics.SchemeZoneMix(def));
        var w = new[] { drive, mid, mid, three, three };
        double sum = 0;
        for (int z = 0; z < 5; z++) sum += w[z] *= cfg.ZoneBaseWeight[z] * GameSimulator.StretchZone(cfg, role, mix[z], z, t.ThreePointRate) * sys[z] * sch[z];
        for (int z = 0; z < 5; z++) w[z] /= sum;
        return w;
    }
}
