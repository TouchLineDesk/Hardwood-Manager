using Hardwood.Core.Model;

namespace Hardwood.Core.People;

/// <summary>A personality that makes stories (W7b of `claude/world-stories-plan.md`, run 253).</summary>
public enum Personality { Loyal, Mercenary, Mentor, LateBloomer, Homebody }

/// <summary>
/// W7b (run 253): a few named personalities read from a player's hidden traits, each tied to the contract and people
/// engines in one small, measured way. Nothing is saved and no random number is drawn: a personality is worked out from
/// traits every player already has (and, for a late bloomer, a stable FNV-1a hash of his id), so old saves have them
/// at once and asking never moves the world.
/// <list type="bullet">
/// <item><b>Loyal</b> (loyalty 16+): renews at a discount (the existing loyalty discount) and takes
/// <see cref="LoyalExtraWeeks"/> more unhappy weeks before he asks to leave.</item>
/// <item><b>Mercenary</b> (loyalty 6 or less, ambition 14+): asks <see cref="MercenaryPremium"/> more to renew.</item>
/// <item><b>Mentor</b> (29+, professionalism 15+, temperament 11+): his club's players aged 23 and under train
/// <see cref="MentorTraining"/> better (once per club, however many mentors it has).</item>
/// <item><b>Late bloomer</b> (about 1 in <see cref="LateBloomerOneIn"/>): grows less than others up to 22
/// (<see cref="EarlyGrowth"/>) and more from 24 to 27 (<see cref="LateGrowth"/>).</item>
/// <item><b>Homebody</b> (adaptability 5 or less): would rather stay where he is: <see cref="HomebodyDiscount"/> off his
/// renewal ask, and AI clubs' re-signing finds him keener to stay.</item>
/// </list>
/// </summary>
public static class Personalities
{
    public const int LoyalFrom = 16;
    public const int MercenaryLoyaltyAtMost = 6;
    public const int MercenaryAmbitionFrom = 14;
    public const int MentorAge = 29;
    public const int MentorProfessionalismFrom = 15;
    public const int MentorTemperamentFrom = 11;
    public const int HomebodyAdaptabilityAtMost = 5;
    public const int LateBloomerOneIn = 12;
    /// <summary>The last age a late bloomer's label is shown: after it his late growth is behind him.</summary>
    public const int LateBloomerShownTo = 27;

    /// <summary>A mercenary's renewal ask, × (1 + this).</summary>
    public const double MercenaryPremium = 0.06;
    /// <summary>A homebody's renewal ask, × (1 - this).</summary>
    public const double HomebodyDiscount = 0.04;
    /// <summary>Added to an AI club's chance a homebody wants to stay (before the morale factor).</summary>
    public const double HomebodyStay = 0.08;
    /// <summary>More consecutive unhappy weeks a loyal player takes before he decides to ask out.</summary>
    public const int LoyalExtraWeeks = 3;
    /// <summary>Training quality (1–20 scale) a mentor adds for his club's players aged 23 and under.</summary>
    public const double MentorTraining = 0.3;
    /// <summary>A late bloomer's growth multiplier up to age 22.</summary>
    public const double EarlyGrowth = 0.8;
    /// <summary>A late bloomer's growth multiplier from 24 to 27.</summary>
    public const double LateGrowth = 1.6;

    public static bool IsLoyal(Player p) => p.Hidden.Loyalty >= LoyalFrom;
    public static bool IsMercenary(Player p) => p.Hidden.Loyalty <= MercenaryLoyaltyAtMost && p.Hidden.Ambition >= MercenaryAmbitionFrom;
    public static bool IsMentor(Player p, DateOnly on) =>
        p.Age(on) >= MentorAge && p.Hidden.Professionalism >= MentorProfessionalismFrom && p.Hidden.Temperament >= MentorTemperamentFrom;
    public static bool IsHomebody(Player p) => p.Hidden.Adaptability <= HomebodyAdaptabilityAtMost;

    /// <summary>About one player in <see cref="LateBloomerOneIn"/>, by a stable hash of his id (no random number is read).</summary>
    public static bool IsLateBloomer(Player p)
    {
        uint h = 2166136261;
        for (int i = 0; i < 4; i++) { h ^= (byte)(p.Id >> (8 * i)); h *= 16777619; }
        foreach (char c in "late") { h ^= c; h *= 16777619; }
        h ^= h >> 15; h *= 0x2C1B3C6D; h ^= h >> 12;
        return h % LateBloomerOneIn == 0;
    }

    /// <summary>His personalities as a reader would see them today (a late bloomer only while his growth is still ahead).</summary>
    public static IReadOnlyList<Personality> Of(Player p, DateOnly on)
    {
        var list = new List<Personality>(2);
        if (IsLoyal(p)) list.Add(Personality.Loyal);
        if (IsMercenary(p)) list.Add(Personality.Mercenary);
        if (IsMentor(p, on)) list.Add(Personality.Mentor);
        if (IsLateBloomer(p) && p.Age(on) <= LateBloomerShownTo) list.Add(Personality.LateBloomer);
        if (IsHomebody(p)) list.Add(Personality.Homebody);
        return list;
    }

    public static string Word(Personality k) => k switch
    {
        Personality.Loyal => "Loyal",
        Personality.Mercenary => "Mercenary",
        Personality.Mentor => "Mentor",
        Personality.LateBloomer => "Late bloomer",
        Personality.Homebody => "Homebody",
        _ => k.ToString(),
    };

    /// <summary>What it means in the game, in a player's words (one short clause; the player page shows it).</summary>
    public static string Meaning(Personality k, bool college = false) => k switch
    {
        Personality.Loyal => college ? "sticks with his program and is slow to sour" : "gives his club a discount to stay where he can, and is slow to ask out",
        Personality.Mercenary => college ? "will follow the money when he turns pro" : "asks more to stay, up to the league's maximum: he follows the money",
        Personality.Mentor => college ? "helps the young players around him train better" : "his teammates 23 and under train a little better",
        Personality.LateBloomer => college ? "his best years come late: in the pros, more growth than most from 24 to 27" : "grows slowly at first, then more than most from 24 to 27",
        Personality.Homebody => college ? "would rather stay close to home" : "would rather stay where he is: renews a little cheaper where he can",
        _ => "",
    };

    /// <summary>"Loyal (gives his club a discount to stay …) · Mentor (…)", or null if he has none.</summary>
    public static string? Line(Player p, DateOnly on, bool college = false)
    {
        var ks = Of(p, on);
        return ks.Count == 0 ? null : string.Join(" · ", ks.Select(k => $"{Word(k)}: {Meaning(k, college)}"));
    }

    // ---- The effects (each one small; the constants above are the whole of them) ----

    /// <summary>The renewal ask's multiplier for who he is (1 for most players). The loyalty discount itself is in
    /// <see cref="Season.ContractTalks.Demand"/>.</summary>
    public static double RenewalFactor(Player p) =>
        (IsMercenary(p) ? 1 + MercenaryPremium : 1) * (IsHomebody(p) ? 1 - HomebodyDiscount : 1);

    /// <summary>Extra weeks of unhappiness he puts up with before deciding to ask out.</summary>
    public static int ExtraPatienceWeeks(Player p) => IsLoyal(p) ? LoyalExtraWeeks : 0;

    /// <summary>The training a club's mentor adds for this player (23 and under, not the mentor himself), or 0.</summary>
    public static double MentorTilt(Team t, Player p, DateOnly on) =>
        p.Age(on) <= 23 && t.Roster.Any(m => m.Id != p.Id && IsMentor(m, on)) ? MentorTraining : 0;

    /// <summary>A late bloomer's growth multiplier at this age (1 for everyone else).</summary>
    public static double GrowthFactor(Player p, int age) =>
        !IsLateBloomer(p) ? 1 : age <= 22 ? EarlyGrowth : age is >= 24 and <= 27 ? LateGrowth : 1;
}
