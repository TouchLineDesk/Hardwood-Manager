using Hardwood.Core.Model;

namespace Hardwood.Core.Engine;

/// <summary>
/// Post-game injury rolls. Risk scales with minutes played, fatigue, age and the hidden Injury Proneness trait.
/// Severe injuries also take a permanent bite out of physical attributes.
/// </summary>
public sealed class InjuryEngine
{
    private readonly EngineConfig _cfg;
    private readonly bool _college;

    /// <param name="college">H357 (run 391): a college game rolls at the college rate with the catalogue's own weights.</param>
    public InjuryEngine(EngineConfig? cfg = null, bool college = false) { _cfg = cfg ?? EngineConfig.Default; _college = college; }

    /// <summary>The per-game rate at 30 minutes for this kind of game.</summary>
    public double BaseRate => _college ? _cfg.CollegeInjuryBaseRate : _cfg.InjuryBaseRate;

    /// <summary>
    /// H940 (run 572): each man's injury chance on a short night, against a full bench's: 1 with eight fit men or more, a quarter less for
    /// each one missing, never under a tenth. Hurt men used to play about half of a short side's minutes and can't be hurt again; now
    /// the fit men play them, and at the full rate a short club kept losing more until one or two were left. This keeps the injuries
    /// a short club picks up about where they were.
    /// </summary>
    public static double ShortBenchRisk(Team team, DateOnly on) => Math.Clamp((team.Roster.Count(p => p.PlaysFor(team, on)) - 4) / 4.0, 0.1, 1);

    /// <param name="shortRisk">H940 (run 572): his side's <see cref="ShortBenchRisk"/> tonight.</param>
    public Injury? Roll(Player p, PlayerLine line, DateOnly gameDate, Rng rng, Team? team = null, double shortRisk = 1)
    {
        if (line.Seconds <= 0 || p.Injury?.IsOut(gameDate) == true) return null;
        double staffRisk = team != null ? StaffEffects.InjuryRiskFactor(team, college: _college) : 1.0;
        double staffRecovery = team != null ? StaffEffects.RecoveryFactor(team) : 1.0;

        int age = p.Age(gameDate);
        double minutesFactor = line.Minutes / 30.0;
        double proneness = 0.6 + p.Hidden.InjuryProneness / 20.0 * 0.8;      // 0.64 .. 1.4
        double ageFactor = age <= 25 ? 0.9 : age <= 30 ? 1.0 : 1.0 + (age - 30) * 0.08;
        double durability = 1.25 - p.Attributes[Attr.Durability] / 20.0 * 0.5; // 1.2 .. 0.75
        double prob = BaseRate * minutesFactor * proneness * ageFactor * durability * staffRisk
                      * Tiredness.InjuryFactor(p, gameDate, _cfg) * shortRisk;   // S3 (run 504): a tired man gets hurt a little more
        if (!rng.Chance(prob)) return null;

        var kinds = InjuryCatalogue.Kinds;
        var weights = new double[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            weights[i] = kinds[i].Weight;
            // Proneness and age tilt toward the serious end.
            if (kinds[i].Severity >= InjurySeverity.Severe) weights[i] *= proneness * (age >= 30 ? 1.3 : 1.0) * (_college ? 1.0 : _cfg.SevereInjuryWeightScale);
        }
        var kind = kinds[rng.WeightedIndex(weights)];
        int drawn = rng.Next(kind.MinDays, kind.MaxDays + 1);
        if (!_college && kind.Severity == InjurySeverity.Severe) drawn = (int)Math.Round(drawn * _cfg.SevereInjuryDaysScale);
        else if (!_college && kind.Severity < InjurySeverity.Severe && _cfg.InjuryDaysScale != 1.0)
            // D90 (run 427): a pro knock or strain lasts longer, but never as long as the shortest Severe kind, so a "Moderate"
            // injury doesn't outlast a "Severe" one (review).
            drawn = Math.Min((int)Math.Round(drawn * _cfg.InjuryDaysScale),
                Math.Max(drawn, (int)Math.Round(InjuryCatalogue.ShortestSevere * _cfg.SevereInjuryDaysScale) - 1));
        int days = Math.Max(_college ? 1 : Math.Max(1, _cfg.InjuryMinDays), (int)Math.Round(drawn * staffRecovery));

        int loss = 0;
        if (kind.Physical)
        {
            // Permanent toll on explosiveness.
            foreach (var a in new[] { Attr.Speed, Attr.Acceleration, Attr.Vertical, Attr.Agility })
            {
                int d = rng.Chance(0.6) ? 1 : 0;
                if (kind.Severity == InjurySeverity.SeasonEnding && rng.Chance(0.5)) d++;
                p.Attributes[a] = p.Attributes[a] - d;
                loss += d;
            }
        }

        var injury = new Injury
        {
            Name = kind.Name,
            Severity = kind.Severity,
            Occurred = gameDate,
            ReturnDate = gameDate.AddDays(days),
            AttributeLoss = loss,
        };
        p.Injury = injury;
        p.InjuryHistory.Add(injury);
        return injury;
    }
}
