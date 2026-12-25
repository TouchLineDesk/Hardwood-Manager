using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.International;

/// <summary>
/// The youth pipeline, part 1 (Danny's queue `danny-queue-428-437-dec14`: "FIBA youth events (U18 continental / U19 World Cup
/// style, in the summers) with national youth twelves from high-school seniors and college freshmen/sophomores, played and shown
/// like the U23 event"). FIBA's pattern: the U19 World Cup in the odd summers (16 nations), the U18 continental championships in
/// the even ones (the U18 EuroBasket and Asia Cup with 16, the U18 AmeriCup and AfroBasket with 8). Who counts goes by birth year,
/// as FIBA's youth events do, and the pools take the high-school prospects as well as every player a senior team can pick. Every
/// game is the full engine on FIBA national rules; each event draws from its own stream, never a shared one, and writes nothing to
/// players or clubs (no injuries are carried and no morale moves), so a career's other results are the same with or without them.
/// </summary>
public static class YouthCups
{
    public const string U19Kind = "U19", U18Kind = "U18";
    public const int U19Teams = 16;
    /// <summary>A youth pool reaches down to fifteen-year-olds (the senior pools start at <see cref="NationalTeams.MinAge"/>).</summary>
    public const int MinAge = 15;

    /// <summary>The U18 continental championships: zone, name prefix, field size.</summary>
    public static readonly IReadOnlyList<(FibaZone Zone, string Prefix, int Size)> U18Events = new[]
    {
        (FibaZone.Americas, "FIBA U18 AmeriCup", 8),
        (FibaZone.Europe, "FIBA U18 EuroBasket", 16),
        (FibaZone.AsiaPacific, "FIBA U18 Asia Cup", 16),
        (FibaZone.Africa, "FIBA U18 AfroBasket", 8),
    };

    public static bool IsU19Year(int y) => y >= 2027 && y % 2 == 1;
    public static bool IsU18Year(int y) => y >= 2028 && y % 2 == 0;

    /// <summary>The age limit of a youth record's kind (19 or 18), or 0 for any other kind.</summary>
    public static int LimitOf(string kind) => kind switch { U19Kind => 19, U18Kind => 18, _ => 0 };

    /// <summary>Under the event's limit in <paramref name="year"/>, by birth year (born in or after the year minus the limit).</summary>
    public static bool Eligible(Player p, int year, int limit) => year - p.BirthDate.Year <= limit;

    /// <summary>"born in 2008 or later".</summary>
    public static string EligibleLine(int year, int limit) => $"born in {year - limit} or later";

    /// <summary>The youth events of a summer, by the FIBA calendar's dates.</summary>
    public static IEnumerable<FibaEvent> EventsIn(int year) => FibaCalendar.InYear(year).Where(e => e.Kind == FibaEventKind.Youth);

    /// <summary>A youth event's zone (null for the U19 World Cup, which is open to every zone).</summary>
    public static FibaZone? ZoneOf(FibaEvent ev) => U18Events.Where(x => ev.Name.StartsWith(x.Prefix, StringComparison.Ordinal)).Select(x => (FibaZone?)x.Zone).FirstOrDefault();

    public static int LimitOf(FibaEvent ev) => ev.Name.Contains("U19", StringComparison.Ordinal) ? 19 : 18;
    public static string KindOf(FibaEvent ev) => LimitOf(ev) == 19 ? U19Kind : U18Kind;

    /// <summary>The call-up key of a youth event ("U192027", "U18EU2028").</summary>
    public static string KeyOf(FibaEvent ev) => ZoneOf(ev) is { } z ? $"U18{ZoneCode(z)}{ev.Start.Year}" : $"U19{ev.Start.Year}";

    private static string ZoneCode(FibaZone z) => z switch
    {
        FibaZone.Americas => "AM", FibaZone.Europe => "EU", FibaZone.AsiaPacific => "AS", _ => "AF",
    };

    /// <summary>Every player a youth twelve can pick on <paramref name="day"/>, fit that day: the senior entries plus the
    /// high-school prospects, under the limit.</summary>
    public static List<(Player P, Team? Club, bool College)> Entries(GameSession s, DateOnly day, int limit)
    {
        var entries = WorldCup.Entries(s, day).Where(e => Eligible(e.P, day.Year, limit)).ToList();
        var seen = entries.Select(e => e.P.Id).ToHashSet();
        if (s.World.College?.Prospects is { } hs)
            foreach (var p in hs.Where(p => p.IsAvailable(day) && Eligible(p, day.Year, limit) && seen.Add(p.Id)))
                entries.Add((p, null, true));
        return entries;
    }

    /// <summary>The U19 World Cup's places by zone (16 in all; FIBA's usual split). A zone short of teams passes its places on.</summary>
    public static readonly IReadOnlyDictionary<FibaZone, int> U19Quota = new Dictionary<FibaZone, int>
    {
        [FibaZone.Europe] = 6, [FibaZone.Americas] = 4, [FibaZone.AsiaPacific] = 4, [FibaZone.Africa] = 2,
    };

    /// <summary>A nation with fewer real youth players than this has its federation's academy twelve added to its pool (the clubs'
    /// academies, where most of the world's teenagers play, aren't in the game world; the US high schools and colleges are).</summary>
    public const int AcademyBelow = 24;

    /// <summary>H813 (review): a nation whose academy joins its pool: all of them but the USA, whose schools and colleges are the
    /// ones in the game world. By number alone, a nation lost its academy, and got worse, as soon as it had 24 recruits there.</summary>
    private static bool NeedsAcademy(string code, int real) => code != Home || real < AcademyBelow;
    private const string Home = "USA";

    /// <summary>The academy players' level against the best real youth pool's: under it, so the deepest pool keeps its edge (run 430:
    /// at 0.90 the USA won 5 of 8 U19 World Cups and 8 of 8 U18 AmeriCups over eight seeds; at 0.97, 0 of 5).</summary>
    public const double AcademyShare = 0.90;

    /// <summary>How much more the academies differ than the senior teams do (a level goes with senior strength to this power).</summary>
    public const double AcademySpread = 1.5;

    /// <summary>The nations an event takes, by senior strength: the zone's best for a U18 championship, the quotas for the U19 World Cup.</summary>
    public static List<NationalTeam> Nations(IReadOnlyList<NationalTeam> seniors, FibaEvent ev)
    {
        var ranked = seniors.Where(t => t.Rank > 0).OrderByDescending(t => t.Strength).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
        if (ZoneOf(ev) is { } zone)
            return ranked.Where(t => t.Nation.Zone == zone).Take(U18Events.First(x => x.Zone == zone).Size).ToList();
        var list = new List<NationalTeam>();
        foreach (var (z, quota) in U19Quota) list.AddRange(ranked.Where(t => t.Nation.Zone == z).Take(quota));
        foreach (var t in ranked.Where(t => !list.Contains(t)))
        {
            if (list.Count >= U19Teams) break;
            list.Add(t);
        }
        return list.Take(U19Teams).ToList();
    }

    /// <summary>
    /// Every nation's youth team for an event, as the federations would pick them, strongest first: the nations the event takes
    /// (<see cref="Nations"/>), each from its real players under the limit and, where it has few, its academy twelve
    /// (<see cref="Academy"/>). Pure: the academies come from the event's own stream and never join the world.
    /// </summary>
    public static IReadOnlyList<NationalTeam> Teams(GameSession s, FibaEvent ev, IReadOnlyDictionary<string, IReadOnlyCollection<int>>? picks = null)
    {
        var day = ev.Start;
        int limit = LimitOf(ev);
        var entries = Entries(s, day, limit);
        var seniors = NationalTeams.Build(WorldCup.Entries(s, day), day);
        var nations = Nations(seniors, ev);
        var real = entries.GroupBy(e => NationalTeams.NationOf(e.P.Nationality)?.Code ?? "").ToDictionary(g => g.Key, g => g.Count());
        // The academies' level: the deepest real youth pool's twelve, scaled by senior strength (to the power AcademySpread, so a
        // basketball nation's academy stands out from a small one's as its seniors do), a touch under the deep pool itself.
        var deep = NationalTeams.Build(entries, day, minAge: MinAge).Where(t => !NeedsAcademy(t.Nation.Code, t.Pool.Count))
            .Select(t => (Youth: t.Strength, Senior: seniors.FirstOrDefault(x => x.Nation.Code == t.Nation.Code)?.Strength ?? 0))
            .Where(x => x.Senior > 0).OrderByDescending(x => x.Youth / x.Senior).FirstOrDefault();
        if (deep.Senior <= 0) deep = (seniors.Count > 0 ? seniors.Max(x => x.Strength) * 0.66 : 90, seniors.Count > 0 ? seniors.Max(x => x.Strength) : 136);
        foreach (var n in nations.Where(n => NeedsAcademy(n.Nation.Code, real.GetValueOrDefault(n.Nation.Code))))
            foreach (var p in Academy(s.Seed, ev, n.Nation, (int)Math.Round(deep.Youth * AcademyShare * Math.Pow(n.Strength / deep.Senior, AcademySpread))))
                entries.Add((p, null, false));
        var codes = nations.Select(n => n.Nation.Code).ToHashSet();
        var teams = NationalTeams.Build(entries, day, picks, minAge: MinAge).Where(t => codes.Contains(t.Nation.Code))
            .OrderByDescending(t => t.Strength).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
        for (int i = 0; i < teams.Count; i++) teams[i].Rank = i + 1;
        return teams;
    }

    /// <summary>The academy player's id range: negative, by event and nation, so the same twelve comes back on every look.</summary>
    public static int AcademyFirstId(FibaEvent ev, Nation n)
    {
        int zone = ZoneOf(ev) is { } z ? (int)z + 1 : 0;
        int nation = Math.Max(0, NationalTeams.All.ToList().FindIndex(x => x.Code == n.Code));
        return -(20_000_000 + (ev.Start.Year % 100) * 1_000_000 + zone * 200_000 + nation * 100);
    }

    /// <summary>A player of a federation's academy (never in the world), for an event's pool.</summary>
    public static bool IsAcademy(int playerId) => playerId <= -20_000_000;

    private static readonly Position[] AcademyPositions =
        { Position.PG, Position.PG, Position.SG, Position.SG, Position.SG, Position.SF, Position.SF, Position.SF, Position.PF, Position.PF, Position.C, Position.C };

    /// <summary>
    /// A federation's academy twelve for one event: generated from the event's own stream (session seed, event, nation), at about
    /// <paramref name="level"/>, aged so the event's birth-year rule takes them. Same inputs, same twelve; nothing shared draws, and
    /// nothing is added to the world.
    /// </summary>
    public static List<Player> Academy(ulong seed, FibaEvent ev, Nation n, int level)
    {
        int limit = LimitOf(ev);
        ulong h = 14695981039346656037UL;
        foreach (char c in ev.Name + "|" + n.Code) unchecked { h ^= c; h *= 1099511628211UL; }
        var rng = new Rng(seed ^ h ^ 0xAC_AD_E3_19_0430UL);
        var gen = new PlayerGenerator(rng, AcademyFirstId(ev, n));
        // The nation's own home heritage first (weight 0: the wider world's home players), as GameWorld picks for a club abroad.
        var heritage = Heritages.All.Where(x => x.Nationalities.Contains(n.Name)).OrderBy(x => x.Weight > 0).FirstOrDefault();
        var list = new List<Player>();
        foreach (var pos in AcademyPositions)
        {
            int ca = Math.Clamp((int)Math.Round(rng.NextGaussian(level, 7)), 40, 150);
            int age = rng.Next(limit - 2, limit); // born in the year minus the limit or later
            var p = gen.Generate(pos, ca, age, ev.Start, heritage, n.Name);
            list.Add(p);
        }
        return list;
    }

    /// <summary>The event's field: its teams, best first (they are ranked among themselves).</summary>
    public static List<NationalTeam> Field(IReadOnlyList<NationalTeam> teams, FibaEvent ev) =>
        teams.Where(t => t.Rank > 0).OrderBy(t => t.Rank).ToList();

    /// <summary>The field of an event (who's in), as the federations would pick: pure.</summary>
    public static List<NationalTeam> FieldOf(GameSession s, FibaEvent ev) => Field(Teams(s, ev), ev);

    /// <summary>The fewest teams an event is played with (a zone without six nations' twelves has no championship that summer).</summary>
    public const int MinField = 6;

    /// <summary>Play one youth event. <paramref name="picks"/>: the national coach's twelve for it (the field and seeding stay the
    /// federations'); his nation then plays with that twelve.</summary>
    public static WorldCupRecord? Play(GameSession s, FibaEvent ev, GameSimulator? sim = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<int>>? picks = null)
    {
        var field = FieldOf(s, ev);
        if (field.Count < MinField) return null;
        if (picks != null)
        {
            var coached = Teams(s, ev, picks).ToDictionary(t => t.Nation.Code);
            field = field.Select(t => picks.ContainsKey(t.Nation.Code) && coached.TryGetValue(t.Nation.Code, out var c) ? c : t).ToList();
        }
        for (int i = 0; i < field.Count; i++) field[i].Rank = i + 1;
        ulong zoneSalt = ZoneOf(ev) is { } z ? (ulong)((int)z + 1) << 40 : 0UL;
        var rng = new Rng(s.Seed ^ 0xF1BA_0019_0000_0430UL ^ zoneSalt ^ ((ulong)(uint)ev.Start.Year * 0x9E3779B97F4A7C15UL));
        return Tournament.Play(ev.Name, KindOf(ev), field, ev, new TournamentFormat(4, 8), rng, sim);
    }

    /// <summary>"U19 World Cup 2027" / "U18 EuroBasket 2028".</summary>
    public static string ShortName(string name) => name.Replace("FIBA ", "").Replace("Basketball ", "");
}
