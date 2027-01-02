using Hardwood.Core.Model;

namespace Hardwood.Core.Season;

/// <summary>Everything that can tune progression lives here.</summary>
public sealed class DevelopmentConfig
{
    /// <summary>Share of the CA→PA gap closed per offseason, by age.</summary>
    public double GapShare(int age) => age switch
    {
        <= 19 => 0.26,
        20 => 0.24,
        21 => 0.22,
        // CP1 (run 130): ages 22-25 close more of the gap, so a graduate with a big gap reaches most of it by 26-27, as
        // top NBA picks do. Before (0.19/0.16/0.13/0.09/0.06) about half closed by 28 even with full minutes, and in the
        // 25-season audit 94% of PA 165+ graduates fell 15+ short.
        // D92 A (run 413, Danny's note `danny-elite-growth-dec12`): the CP1 curve closed only about two-thirds of the gap by 27-28
        // in play (potential 187-189 graduates peaked at 160-179), so a 50-year save ran out of MVPs. These shares and the talent
        // factor below close about 95% of a potential-188 starter's gap by 27 and about 80% of a potential-168 starter's; bench
        // minutes and low professionalism still fall short. Shares alone at 0.36-0.05 (tried) made 24-25 players 160+ and left
        // 3-5% of potential-165+ prospects as busts. Before: 0.25 / 0.23 / 0.19 / 0.13 / 0.07 / 0.03 / 0.015.
        22 => 0.30,
        23 => 0.28,
        24 => 0.25,
        25 => 0.19,
        26 => 0.12,
        27 => 0.07,
        28 => 0.035,
        _ => 0.0,
    };

    /// <summary>Flat CA decline per offseason for veterans, before fitness adjustment.</summary>
    public double Decline(int age) => age switch
    {
        <= 29 => 0.0,
        30 => 1.0,
        31 => 2.0,
        32 => 3.0,
        33 => 4.5,
        34 => 6.0,
        35 => 7.5,
        36 => 9.0,
        _ => 11.0,
    };

    /// <summary>D92 A (run 413): elite potential grows like elite potential. The gap share is scaled by
    /// 1 + (potential − <see cref="TalentCentre"/>) / <see cref="TalentWidth"/>, kept within [<see cref="TalentFloor"/>,
    /// <see cref="TalentCap"/>]: potential 188 × 1.4, 180 × 1.22, 168 × 0.89, 165 and under × 0.85 (role players grow about as
    /// they did before D92 at 22-24 and a little more at 25-28, where their gaps are small; MVP-level prospects reach their ceiling).</summary>
    public double TalentFactor(int potential) =>
        Math.Clamp(1 + (potential - TalentCentre) / TalentWidth, TalentFloor, TalentCap);
    public double TalentCentre { get; set; } = 172;
    public double TalentWidth { get; set; } = 36;
    public double TalentFloor { get; set; } = 0.85;
    public double TalentCap { get; set; } = 1.4;
    /// <summary>D92 review: the most of the gap one summer can close before luck.</summary>
    public double MaxGapClosed { get; set; } = 0.6;

    public double NoiseSd { get; set; } = 3.0;
    /// <summary>Minutes per game at which the playing-time modifier reaches its maximum.</summary>
    public double FullMinutes { get; set; } = 30.0;
    public double MinMinutesModifier { get; set; } = 0.65;
    public double MaxMinutesModifier { get; set; } = 1.30;
    /// <summary>Physical attributes lose this much per year from age 30 (31+ accelerates).</summary>
    public double PhysicalDeclineBase { get; set; } = 0.45;
    /// <summary>Mental attributes gain this much per year until age 31.</summary>
    public double MentalGrowth { get; set; } = 0.30;
}

/// <summary>One player's year. <paramref name="OldCa"/> is the ability he began the season with (K110 B, run 581), not the day before.</summary>
public sealed record DevelopmentReport(Player Player, int Age, int OldCa, int NewCa, int OldPa, int NewPa, double Mpg);

/// <summary>
/// Offseason progression: CA moves toward PA by age curve, minutes played and training quality,
/// veterans decline, attributes follow CA with group-specific shaping, and PA itself can shift for young players.
/// </summary>
public sealed class DevelopmentEngine
{
    /// <summary>H530 (run 390): from this age a player has no headroom left: his potential is his ability. Growth stops at 29
    /// (`GapShare`) and every page shows ability / potential side by side, so a 41-year-old at 158 / 160 read as still growing.</summary>
    public const int SettledAge = 33;

    /// <summary>H530: a player of <see cref="SettledAge"/> or more is at his ceiling.</summary>
    public static void Settle(Player p, int age)
    {
        if (age >= SettledAge && p.PotentialAbility > p.CurrentAbility) p.PotentialAbility = p.CurrentAbility;
    }

    private readonly DevelopmentConfig _cfg;
    private readonly Rng _rng;
    private AttrGroup? _focus;
    /// <summary>The share of the year spent on the mental and the physical side (0 to 1): the yearly extra each earns.</summary>
    private double _mentalWork, _physicalWork;
    /// <summary>What he works on now, and over the year so far (K110 B: each month counts for its ninth; no record, today's focus is the year's).</summary>
    private void Work(AttrGroup? focus, GrowthYear? year)
    {
        _focus = focus;
        double rest = 1 - (year?.Done ?? 0);
        _mentalWork = (year?.MentalWork ?? 0) + (focus == AttrGroup.Mental ? rest : 0);
        _physicalWork = (year?.PhysicalWork ?? 0) + (focus == AttrGroup.Physical ? rest : 0);
    }

    public DevelopmentEngine(Rng rng, DevelopmentConfig? cfg = null)
    {
        _rng = rng;
        _cfg = cfg ?? new DevelopmentConfig();
    }

    /// <param name="mpg">Minutes per game in the season just finished (0 if unused).</param>
    /// <param name="trainingQuality">Team training quality 1–20 (stub until staff exist; 10 = average).</param>
    public DevelopmentReport Develop(Player p, DateOnly offseasonDate, double mpg, double trainingQuality = 10, AttrGroup? focus = null, double practice = 1)
    {
        int age = p.Age(offseasonDate);
        // K110 B (run 581): what the season's months already paid is part of the year, and so is the luck they went by.
        var year = p.Growth; p.Growth = null;
        Work(focus, year);
        int now = p.CurrentAbility, oldCa = now - (year?.Grown ?? 0), oldPa = p.PotentialAbility;
        var gift = Unicorns.Of(p);

        // Potential is fixed for life, as in FM (Danny, Nov 10): CA grows toward it and declines with age; late bloomers and
        // busts come from minutes, training, professionalism and luck, not from a moving ceiling.

        // --- CA change ---
        var (growth, decline) = Expected(p, age, mpg, trainingQuality, _cfg, oldCa, practice);
        if (year != null) growth = year.Earned + (1 - year.Done) * growth;
        double delta = growth - decline + (year != null ? year.Luck * _cfg.NoiseSd : _rng.NextGaussian(0, _cfg.NoiseSd)) * LuckShare(age);

        double heading = Math.Clamp(oldCa + delta, 20, p.PotentialAbility);
        int newCa = year?.Whole(heading) ?? (int)Math.Round(heading);
        if (age >= 30) newCa = Math.Min(newCa, oldCa + 2); // no late-career leaps
        p.CurrentAbility = newCa;
        KeepShots(p, now);
        if (p.PotentialAbility < p.CurrentAbility) p.PotentialAbility = p.CurrentAbility;
        Settle(p, age);   // H530: from 33 the ceiling is his ability

        ApplyToAttributes(p, newCa - now, age, gift);
        return new DevelopmentReport(p, age, oldCa, newCa, oldPa, p.PotentialAbility, mpg);
    }

    /// <summary>From this age (on July 1) nobody grows: the year is July's alone.</summary>
    public const int GrowsUntil = 30;
    private static double LuckShare(int age) => age <= 24 ? 1.2 : 0.8;

    /// <summary>K110 B (run 581): one month of a pro's year (<see cref="MonthlyGrowth"/>). His ability only rises here; <see cref="Develop"/>
    /// settles the year on July 1 by the same rule, so the total is the one a single summer gave.</summary>
    internal void DevelopMonth(Player p, DateOnly day, DateOnly summer, double mpg, double trainingQuality, AttrGroup? focus, GrowthYear year, double practice)
    {
        int age = p.Age(summer), start = p.CurrentAbility - year.Grown;
        double share = MonthlyGrowth.ShareOn(day, year.Done);
        double earned = year.Earned + share * Expected(p, age, mpg, trainingQuality, _cfg, start, practice).Growth, done = year.Done + share;
        // From 30 only what he worked on is kept for July.
        double soFar = age >= GrowsUntil ? 0 : Math.Min(earned + done * year.Luck * _cfg.NoiseSd * LuckShare(age), p.PotentialAbility - start);
        GrowInSeason(p, year.Next(share, focus) with { Earned = Math.Round(earned, 4) }, soFar, age, focus);
    }

    /// <summary>Bring him up to the whole points <paramref name="soFar"/> comes to, and keep the year's record. Never down.</summary>
    internal void GrowInSeason(Player p, GrowthYear year, double soFar, int age, AttrGroup? focus)
    {
        int more = Math.Min(year.Whole(soFar) - year.Grown, p.PotentialAbility - p.CurrentAbility);
        if (more > 0)
        {
            _focus = focus;
            var gift = Unicorns.Of(p);
            p.CurrentAbility += more;
            ApplyToAttributes(p, more, age, gift, inSeason: true);
            year = year with { Grown = year.Grown + more };
        }
        p.Growth = year;
    }

    /// <summary>D100 (run 565, review): a real star's shot habit was set beside the engine's star bonus, so it is often low. As he declines the
    /// bonus goes; the habit takes back what the bonus loses, up to the usual 100, or he would end up shooting less than an ordinary man of his ratings.
    /// A man who became a star later keeps some of the bonus the same way: once you have been the first option you go on shooting.</summary>
    internal static void KeepShots(Player p, int oldCa)
    {
        if (p.CurrentAbility >= oldCa || p.Tendencies.ShotHabit >= Tendencies.NormalShotHabit) return;
        var cfg = Engine.EngineConfig.Default;
        double lost = (1 + Engine.GameSimulator.StarTermOf(cfg, oldCa)) / (1 + Engine.GameSimulator.StarTermOf(cfg, p.CurrentAbility));
        p.Tendencies.ShotHabit = Math.Min(Tendencies.NormalShotHabit, (int)Math.Round(p.Tendencies.ShotHabit * lost));
    }

    /// <summary>
    /// The change this summer's development is heading for, before luck: growth toward potential (age, minutes, training,
    /// professionalism) and veterans' decline. The Staff page shows it, so training's effect is visible in-season.
    /// </summary>
    /// <param name="practice">H863 (run 609): what the practice load does to growth (<see cref="StaffEffects.LoadGrowth"/>; 1 is a balanced week).</param>
    public static (double Growth, double Decline) Expected(Player p, int age, double mpg, double trainingQuality, DevelopmentConfig? cfg = null, int? from = null, double practice = 1)
    {
        cfg ??= new DevelopmentConfig();
        int gap = p.PotentialAbility - (from ?? p.CurrentAbility);   // K110 B: from the ability he began the season with
        double minutesMod = cfg.MinMinutesModifier + (cfg.MaxMinutesModifier - cfg.MinMinutesModifier) * Math.Clamp(mpg / cfg.FullMinutes, 0, 1);
        double trainingMod = 0.85 + trainingQuality / 20.0 * 0.30;
        double profMod = 0.85 + p.Hidden.Professionalism / 20.0 * 0.30;
        double growth = gap * cfg.GapShare(age) * cfg.TalentFactor(p.PotentialAbility) * minutesMod * trainingMod * profMod * practice
                        * People.Personalities.GrowthFactor(p, age); // W7b (run 253): a late bloomer grows later
        // D92 review (run 413): no summer closes more than MaxGapClosed of the gap, so an elite late bloomer with the best staff
        // (×1.4 talent × 1.6 late growth) doesn't jump straight to his ceiling at 24.
        growth = Math.Min(growth, Math.Max(0, gap) * cfg.MaxGapClosed);
        double fitness = (p.Attributes[Attr.NaturalFitness] + p.Attributes[Attr.Durability]) / 2.0;
        double decline = cfg.Decline(age) * (1.35 - fitness / 20.0 * 0.70) * (2.0 - profMod);
        return (growth, decline);
    }

    /// <summary>Change a player's ability by <paramref name="caDelta"/> and move his attributes to match (college growth uses this).</summary>
    /// <param name="focus">Run 368: what your college player works on (null for everyone else). It moves which attributes grow,
    /// never how much he grows.</param>
    /// <param name="year">K110 B (run 581): the season behind him; the summer still owes the points he gained in it their yearly side.</param>
    public void Nudge(Player p, int caDelta, int age, AttrGroup? focus = null, GrowthYear? year = null)
    {
        if (caDelta == 0 && year is not { Grown: > 0 }) return;
        Work(focus, year);
        var gift = Unicorns.Of(p);
        p.CurrentAbility = Math.Clamp(p.CurrentAbility + caDelta, 20, Math.Max(20, p.PotentialAbility));
        ApplyToAttributes(p, caDelta, age, gift);
    }

    /// <param name="gift">D99 (run 563): the gift he had before his ability moved (<see cref="Unicorns"/>); he keeps it, and nobody grows into one.</param>
    /// <param name="inSeason">K110 B (run 581): a month's points. What comes once a year whatever he gained (mental growth, a young man's body,
    /// a focus on either) and the correction to his ability wait for July, so eight small steps don't pay them eight times.</param>
    private void ApplyToAttributes(Player p, int caDelta, int age, UnicornGift? gift, bool inSeason = false)
    {
        double yearly = inSeason ? 0 : 1;
        var a = p.Attributes;
        // One CA point ≈ 0.07 attribute points on average (200 CA ↔ 14 attribute points).
        double perAttr = caDelta * 14.0 / 200.0;
        // H656 (run 507): hands don't grow with ability past StealAbilityCap. The share of this summer's rise that lands above
        // it adds nothing to the steal rating (a decline still takes it down), so a prospect who grows into a star keeps the
        // hands he had; over eight seasons on seed 77 grown stars at steal 18-20 made 2.0+ steals a game common (2 → 14 men).
        int cap = Generation.PlayerGenerator.StealAbilityCap, oldCa = p.CurrentAbility - caDelta;
        double stealShare = caDelta <= 0 ? 1 : Math.Clamp((cap - oldCa) / (double)caDelta, 0, 1);

        foreach (var attr in AttrInfo.All)
        {
            var group = AttrInfo.GroupOf(attr);
            double d = perAttr;

            switch (group)
            {
                case AttrGroup.Mental:
                    // Mental keeps growing slowly regardless of CA until the early 30s, and never declines fast.
                    d = Math.Max(d, 0) * 0.6 + (age <= 31 ? _cfg.MentalGrowth * yearly : 0) + Math.Min(d, 0) * 0.25;
                    d += 0.25 * _mentalWork * yearly;
                    break;
                case AttrGroup.Physical:
                    // Physical declines with age independently of skill growth; young players gain a bit.
                    if (age >= 30) d = Math.Min(d, 0) * 0.5 - _cfg.PhysicalDeclineBase * (1 + (age - 30) * 0.35);
                    else if (age <= 22) d = Math.Max(d, 0) * 0.8 + 0.15 * yearly;
                    else d = Math.Max(d, 0) * 0.5;
                    d += (age >= 30 ? 0.3 : 0.2) * _physicalWork * yearly;
                    break;
                default:
                    // Skill groups carry most of the CA change; growth is a little uneven across attributes.
                    d = d * 1.25 * (0.6 + _rng.NextDouble() * 0.8);
                    // Training focus tilts skill growth toward one group (the anchor step below keeps the total honest).
                    if (_focus is { } f && f is AttrGroup.Shooting or AttrGroup.Playmaking or AttrGroup.Defense && d > 0)
                        d *= group == f ? 1.6 : 0.8;
                    if (attr == Attr.Steal && d > 0) d *= stealShare;   // H656
                    break;
            }

            a[attr] = a[attr] + StochasticRound(d);
        }

        // Anchor the attribute mean to what the CA implies, so engine strength tracks CA over long careers.
        // Group shaping above moves mental up and physical down; the correction lands on the skill groups.
        double target = Generation.PlayerGenerator.MeanAttributeFor(p.CurrentAbility);
        double actual = AttrInfo.All.Average(x => (double)a[x]);
        double drift = target - actual; // positive: attributes lag CA
        if (!inSeason && Math.Abs(drift) > 0.05)
        {
            var skill = AttrInfo.All.Where(x => AttrInfo.GroupOf(x) is AttrGroup.Shooting or AttrGroup.Playmaking or AttrGroup.Defense).ToList();
            double perSkill = drift * AttrInfo.Count / skill.Count;
            // H656: above the cap the anchor's top-up skips the steal rating (the same draw, so the stream doesn't move).
            foreach (var attr in skill)
                a[attr] = a[attr] + StochasticRound(attr == Attr.Steal && perSkill > 0 && p.CurrentAbility > cap ? 0 : perSkill);
        }
        Unicorns.Settle(p, gift);
    }

    private int StochasticRound(double d)
    {
        int whole = (int)Math.Truncate(d);
        double frac = Math.Abs(d - whole);
        if (_rng.Chance(frac)) whole += Math.Sign(d);
        return whole;
    }

    /// <summary>From this ability a player in his late thirties is far less likely to retire (K1, run 119).</summary>
    public const int StarPlaysOn = 140;

    /// <summary>K1 (run 573): a real veteran's chance to retire, against a made-up one's, from <see cref="RealVeteranLine"/> up.
    /// (Half took the audit's retirements a season from 8-10 to 6, under its range.)</summary>
    public const double RealVeteranStays = 0.7;
    /// <summary>K1 (run 573): the ability from which a real veteran plays on longer (a man at the end of an NBA bench).</summary>
    public const int RealVeteranLine = 85;

    /// <summary>Rule-based retirement decision, evaluated once per offseason.</summary>
    public bool ShouldRetire(Player p, DateOnly offseasonDate, double mpg, bool seasonsLeft = false)
    {
        int age = p.Age(offseasonDate);
        int ca = p.CurrentAbility;
        double prob = 0;
        if (age >= 40) prob = 0.95;
        else if (age >= 38) prob = 0.70;
        else if (age >= 36) prob = ca < 120 ? 0.60 : 0.30;
        else if (age >= 34) prob = ca < 100 ? 0.50 : ca < 125 ? 0.20 : 0.05;
        else if (age >= 31) prob = ca < 80 ? 0.35 : ca < 95 ? 0.10 : 0.0;
        else if (age >= 28 && ca < 65) prob = 0.30;

        // K1 (run 119): stars play on (LeBron James at 41, Stephen Curry and Kevin Durant at 37–38 in 2025-26), and nobody walks
        // away from a deal with seasons left while he's still good. Summer one on seed 31 retired Kawhi Leonard (CA 160, 36,
        // signed to 2028) and Curry (156, signed to 2028). The dice are still rolled, so the stream doesn't move.
        if (age < 40 && ca >= StarPlaysOn) prob *= age >= 38 ? 0.5 : 0.25;
        // seasonsLeft comes from the caller: Contract.Years counts down each summer, so it can't be read from StartSeason here.
        if (age < 40 && ca >= 110 && seasonsLeft) prob *= 0.5;
        // K1 (run 573, Danny, Dec 21): real veterans play a little longer, so the familiar names last. Real players only: they
        // are finite, so the league doesn't grow older over the decades.
        if (age is >= 31 and < 40 && ca >= RealVeteranLine && RealWorld.RealNames.IsRealPlayer(p.Name)) prob *= RealVeteranStays;
        if (mpg < 8 && age >= 30) prob += 0.15;      // nobody is playing him
        prob *= 1.1 - p.Hidden.Ambition / 20.0 * 0.4; // ambitious players hang on
        return _rng.Chance(Math.Clamp(prob, 0, 0.98));
    }
}
