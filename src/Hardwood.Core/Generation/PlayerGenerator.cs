using Hardwood.Core.Model;

namespace Hardwood.Core.Generation;

/// <summary>
/// Procedurally generates players. Attributes are derived from Current Ability (1–200)
/// through a position profile plus noise, then nudged so the weighted attribute mean
/// matches the CA the player was given.
/// </summary>
public sealed class PlayerGenerator
{
    private readonly Rng _rng;
    private int _nextId = 1;

    /// <summary>H656 (run 507): true for a real player's body (<see cref="RealWorld.RealPlayers.Build"/>), whose steal rating
    /// <see cref="RealWorld.RealPlayers.ShapeDefence"/> takes the ability out of itself, from his real steal rate.</summary>
    public bool StealFollowsAbility { get; init; }

    /// <summary>H656 (run 507): the spread of a made-up player's steal gamble around what his hands imply.</summary>
    public const double GambleSpread = 5.0;

    public PlayerGenerator(Rng rng, int firstId = 1)
    {
        _rng = rng;
        _nextId = firstId;
    }

    public int NextId => _nextId;

    /// <summary>D99 (run 563): a few made-up players are born with a gift (<see cref="Unicorns"/>). Off for a real player, whose ratings come from what he does.</summary>
    public bool Gifts { get; set; } = true;

    /// <summary>Names already in use (D18, run 35). When set, a new player never takes one of them, and his own is added.</summary>
    public NameBook? Names { get; set; }

    /// <summary>Mean visible attribute implied by a CA value. CA 100 → ~11, CA 180 → ~16.6.</summary>
    public static double MeanAttributeFor(int ca) => 4.0 + ca / 200.0 * 14.0;

    /// <summary>H656 (run 507): from this ability a player's steal rating no longer follows his overall ability, for made-up
    /// players as for real ones (<see cref="RealWorld.RealPlayers.DefenceReferenceCa"/>). Over eight seasons on seed 77 the
    /// made-up stars who replaced the real ones were dealt steal 17-20 by their ability and averaged 2.0+ a game (2 → 14 men).</summary>
    public const int StealAbilityCap = RealWorld.RealPlayers.DefenceReferenceCa;

    /// <summary>H656: the attribute mean a steal rating is dealt from: the ability's, up to <see cref="StealAbilityCap"/>,
    /// then minus <see cref="RealWorld.RealPlayers.StealAbilityPull"/> of the gap above it.</summary>
    public static double StealMean(int ca)
    {
        double mean = MeanAttributeFor(ca), cap = MeanAttributeFor(StealAbilityCap);
        return mean <= cap ? mean : mean - RealWorld.RealPlayers.StealAbilityPull * (mean - cap);
    }

    /// <summary>H407 (run 375): how many other surnames a player from outside the USA tries when his is already in use at home.</summary>
    public const int SurnameTries = 8;

    public Player Generate(Position pos, int currentAbility, int age, DateOnly today) => Generate(pos, currentAbility, age, today, null, null);

    /// <summary>
    /// Generate a player of a given heritage (and optionally a fixed nationality), e.g. a local player for a Spanish club.
    /// Without a heritage, one is drawn with the North American intake weights.
    /// </summary>
    public Player Generate(Position pos, int currentAbility, int age, DateOnly today, Heritage? heritageOverride, string? nationality)
    {
        int ca = Math.Clamp(currentAbility, 20, 200);
        int pa = PotentialFor(ca, age);

        var birth = today.AddYears(-age).AddDays(-_rng.Next(0, 365));
        var (height, wingspan, weight) = Body(pos);
        int id = _nextId++;
        // Heritage draws come from a per-player stream so the main sequence (and every rating,
        // result and trade that follows from a seed) is the same as before heritage existed.
        var side = Heritages.StreamFor(_rng.Seed, id);
        var heritage = heritageOverride ?? Heritages.Pick(side);

        // H399 (run 375): the nationality is drawn before the name (the same draw on the same stream), so a country that shares a
        // region's list is named from its own. The name's own re-draws have a stream of their own, as the ones below.
        string nation = nationality ?? side.Pick(heritage.Nationalities);
        string first = _rng.Pick(heritage.FirstNames), last = _rng.Pick(heritage.LastNames);
        var own = CountryNames.For(nation);
        string[] firsts = own?.First ?? heritage.FirstNames, lasts = own?.Last ?? heritage.LastNames;
        var local = Heritages.StreamFor(_rng.Seed ^ 0x434F554E545259UL, id);
        if (own != null && !firsts.Contains(first)) first = local.Pick(firsts);
        if (own != null && !lasts.Contains(last)) last = local.Pick(lasts);
        // H407 (run 375): abroad, the least used of a few surnames, so a national twelve doesn't have three Werners.
        if (Names != null && nation != "USA")
            for (int i = 0; i < SurnameTries && Names.Families(nation, last) > 0; i++)
                if (local.Pick(lasts) is var other && Names.Families(nation, other) < Names.Families(nation, last)) last = other;
        // H190 (run 183): no "Brock Brock". Some names are on both lists; the re-roll has its own stream, as below.
        if (NamePool.SameName(first, last))
        {
            var twin = Heritages.StreamFor(_rng.Seed ^ 0x5457494E53UL, id);
            for (int tries = 0; tries < 12 && NamePool.SameName(first, last); tries++) last = twin.Pick(lasts);
        }
        // No made-up player carries a real NBA player's full name (#263). The re-roll has its own stream, so the main
        // sequence (ratings, results) and the heritage stream don't move.
        if (RealWorld.RealNames.IsReal(first, last))
        {
            var reroll = Heritages.StreamFor(_rng.Seed ^ 0x52454E414D45UL, id);
            for (int tries = 0; tries < 12 && RealWorld.RealNames.IsReal(first, last); tries++) last = reroll.Pick(lasts);
        }
        // No two living players share a full name (D18, run 35): a name already in the book is re-rolled from the same
        // heritage, on a stream of its own, so ratings, results and the heritage stream don't move.
        if (Names != null)
        {
            if (Names.Taken(first, last))
            {
                var unique = Heritages.StreamFor(_rng.Seed ^ 0x554E49515545UL, id);
                for (int tries = 0; tries < 60; tries++)
                {
                    string f = unique.Pick(firsts), l = unique.Pick(lasts);
                    if (Names.Taken(f, l) || RealWorld.RealNames.IsReal(f, l) || NamePool.SameName(f, l)) continue;
                    (first, last) = (f, l);
                    break;
                }
            }
            Names.Add(first, last, nation);
        }

        var player = new Player
        {
            Id = id,
            FirstName = Hardwood.Core.Names.Written.First(nation, first)   /* H275 (run B14): drawn plain, above; written as his country writes it */,
            LastName = Hardwood.Core.Names.Written.Last(nation, last),
            Nationality = nation,
            Ethnicity = Heritages.PickEthnicity(heritage, side),
            BirthDate = birth,
            HeightCm = height,
            WingspanCm = wingspan,
            WeightKg = weight,
            PrimaryPosition = pos,
            SecondaryPosition = Secondary(pos),
            CurrentAbility = ca,
            PotentialAbility = pa,
        };

        FillAttributes(player, ca, age);
        if (Gifts) Unicorns.Give(player, Heritages.StreamFor(_rng.Seed ^ 0x554E49434F524EUL, id));   // D99 (run 563)
        FillHidden(player);
        FillTendencies(player);
        return player;
    }

    private int PotentialFor(int ca, int age)
    {
        // Young players have headroom; veterans have PA ≈ CA (or a touch above, their old peak).
        double headroom = age switch
        {
            <= 20 => _rng.NextGaussian(45, 15),
            <= 23 => _rng.NextGaussian(28, 12),
            <= 26 => _rng.NextGaussian(10, 7),
            _ => _rng.NextGaussian(2, 2),
        };
        // H530 (run 390): from 33 there is no headroom (the draw is still made, so the stream doesn't move).
        if (age >= Season.DevelopmentEngine.SettledAge) return ca;
        return Math.Clamp(ca + (int)Math.Max(0, headroom), ca, 200);
    }

    private Position? Secondary(Position pos) => pos switch
    {
        Position.PG => _rng.Chance(0.5) ? Position.SG : null,
        Position.SG => _rng.Chance(0.6) ? (_rng.Chance(0.5) ? Position.PG : Position.SF) : null,
        Position.SF => _rng.Chance(0.6) ? (_rng.Chance(0.5) ? Position.SG : Position.PF) : null,
        Position.PF => _rng.Chance(0.6) ? (_rng.Chance(0.6) ? Position.C : Position.SF) : null,
        Position.C => _rng.Chance(0.4) ? Position.PF : null,
        _ => null,
    };

    private (int height, int wingspan, int weight) Body(Position pos)
    {
        var (meanH, sdH) = pos switch
        {
            Position.PG => (188.0, 4.5),
            Position.SG => (195.0, 4.0),
            Position.SF => (201.0, 4.0),
            Position.PF => (206.0, 4.0),
            _ => (211.0, 4.5),
        };
        int h = (int)Math.Round(_rng.NextGaussian(meanH, sdH));
        int ws = (int)Math.Round(h * 1.06 + _rng.NextGaussian(0, 4));
        int w = (int)Math.Round((h - 100) * 1.05 + _rng.NextGaussian(0, 7));
        return (h, ws, w);
    }

    /// <summary>Position profile: multiplier on the mean per attribute. 1.0 = average for the CA.</summary>
    private static double Profile(Position pos, Attr a)
    {
        // Baseline by group, then position tweaks.
        double m = 1.0;
        switch (a)
        {
            case Attr.BallHandling: case Attr.Passing: case Attr.CourtVision: case Attr.PickAndRollHandler:
                m = pos switch { Position.PG => 1.30, Position.SG => 1.10, Position.SF => 0.95, Position.PF => 0.80, _ => 0.65 }; break;
            case Attr.ThreePoint: case Attr.CatchAndShoot:
                m = pos switch { Position.PG => 1.10, Position.SG => 1.20, Position.SF => 1.10, Position.PF => 0.95, _ => 0.70 }; break;
            case Attr.MidRange: case Attr.ShotCreation:
                m = pos switch { Position.PG => 1.10, Position.SG => 1.15, Position.SF => 1.05, Position.PF => 0.95, _ => 0.80 }; break;
            case Attr.FreeThrow:
                m = pos switch { Position.PG => 1.12, Position.SG => 1.12, Position.SF => 1.05, Position.PF => 0.95, _ => 0.82 }; break;
            case Attr.CloseShot: case Attr.Layup:
                m = pos switch { Position.PG => 1.00, Position.SG => 1.00, Position.SF => 1.00, Position.PF => 1.05, _ => 1.10 }; break;
            case Attr.Dunk: case Attr.PostMoves:
                m = pos switch { Position.PG => 0.70, Position.SG => 0.85, Position.SF => 1.00, Position.PF => 1.15, _ => 1.30 }; break;
            case Attr.InteriorDefense: case Attr.Block: case Attr.DefensiveRebounding: case Attr.OffensiveRebounding:
                m = pos switch { Position.PG => 0.65, Position.SG => 0.75, Position.SF => 0.95, Position.PF => 1.20, _ => 1.35 }; break;
            case Attr.PerimeterDefense: case Attr.Steal:
                m = pos switch { Position.PG => 1.15, Position.SG => 1.15, Position.SF => 1.10, Position.PF => 0.90, _ => 0.75 }; break;
            case Attr.Speed: case Attr.Acceleration: case Attr.Agility:
                m = pos switch { Position.PG => 1.20, Position.SG => 1.15, Position.SF => 1.05, Position.PF => 0.90, _ => 0.75 }; break;
            case Attr.Strength:
                m = pos switch { Position.PG => 0.75, Position.SG => 0.85, Position.SF => 1.00, Position.PF => 1.15, _ => 1.30 }; break;
            case Attr.Vertical:
                m = pos switch { Position.PG => 1.00, Position.SG => 1.05, Position.SF => 1.05, Position.PF => 1.00, _ => 0.95 }; break;
            default:
                m = 1.0; break; // mental, stamina, fitness, durability, help defense, off-ball
        }
        return m;
    }

    private void FillAttributes(Player p, int ca, int age)
    {
        double mean = MeanAttributeFor(ca);
        var attrs = p.Attributes;

        foreach (var a in AttrInfo.All)
        {
            // H656 (run 507): hands aren't ability. Above CA 130 a made-up player's steal rating stays at CA 130's level, as a
            // real player's does (RealPlayers.StealAbilityPull), so made-up stars don't become the league's thieves.
            double target = (a == Attr.Steal && !StealFollowsAbility ? StealMean(ca) : mean) * Profile(p.PrimaryPosition, a);
            double noise = _rng.NextGaussian(0, 1.6);
            double v = target + noise;

            // Age shaping: young players lower on mental, older lower on physical.
            if (AttrInfo.GroupOf(a) == AttrGroup.Mental) v += (age - 26) * 0.12;
            if (AttrInfo.GroupOf(a) == AttrGroup.Physical) v -= Math.Max(0, age - 29) * 0.35;

            attrs[a] = (int)Math.Round(Math.Clamp(v, 1, 20));
        }

        // Re-centre so the plain mean matches the CA-implied mean (position profiles average ~1.0, noise and clamps drift it).
        double actual = AttrInfo.All.Average(x => (double)attrs[x]);
        double shift = mean - actual;
        if (Math.Abs(shift) > 0.3)
        {
            foreach (var a in AttrInfo.All)
                attrs[a] = (int)Math.Round(Math.Clamp(attrs[a] + shift, 1, 20));
        }
    }

    private void FillHidden(Player p)
    {
        var h = p.Hidden;
        int Gen() => (int)Math.Round(Math.Clamp(_rng.NextGaussian(10.5, 3.2), 1, 20));
        h.Professionalism = Gen(); h.Ambition = Gen(); h.Loyalty = Gen(); h.Temperament = Gen();
        h.Pressure = Gen(); h.Adaptability = Gen(); h.Consistency = Gen(); h.BigGames = Gen();
        h.InjuryProneness = Gen(); h.Ego = Gen();
    }

    private void FillTendencies(Player p)
    {
        var a = p.Attributes;
        var t = p.Tendencies;
        // Shot diet follows skill: good shooters shoot more threes, bigs post more, etc.
        t.ThreePointRate = Math.Clamp((int)Math.Round((a[Attr.ThreePoint] - 8) * 6 + _rng.NextGaussian(20, 8)), 0, 80);
        t.PostUpRate = Math.Clamp((int)Math.Round((a[Attr.PostMoves] - 10) * 4 + _rng.NextGaussian(10, 6)), 0, 60);
        t.DriveRate = Math.Clamp((int)Math.Round((a[Attr.Speed] + a[Attr.BallHandling] - 20) * 2 + _rng.NextGaussian(30, 8)), 5, 70);
        t.IsolationRate = Math.Clamp((int)Math.Round((a[Attr.ShotCreation] - 10) * 3 + _rng.NextGaussian(15, 6)), 0, 50);
        t.PassFirst = Math.Clamp((int)Math.Round((a[Attr.Passing] - a[Attr.ShotCreation]) * 4 + _rng.NextGaussian(50, 12)), 10, 90);
        t.CrashGlass = Math.Clamp((int)Math.Round((a[Attr.OffensiveRebounding] - 10) * 4 + _rng.NextGaussian(40, 10)), 5, 90);
        // H609 (run 465): a real player's gamble comes from his real steal rate (15 + 15 a steal per 36: 31 for a typical
        // 1.1, 52 for a 2.5 specialist). The generator gave a steal-18 guard 54 on average, so made-up players gambled like
        // specialists and, with the thief's pick leaning on gamble, 7-16 men a season averaged 2.0+. Same draw, a lower slope.
        // H656 (run 507): the draw's spread 8 → 5. Real gambles run 15 + 15 a steal per 36 (about 25-52 in the NBA), but with
        // hundreds of made-up men in the league the old tail dealt several 55-60s a season to ordinary hands (steal 13-15),
        // and at gamble power 5 they out-stole the real specialists. Same draw, so the stream doesn't move.
        t.GambleSteals = Math.Clamp((int)Math.Round((a[Attr.Steal] - 10) * 2 + _rng.NextGaussian(28, GambleSpread)), 5, 80);
    }
}
