using System.Text.Json;
using System.Text.Json.Serialization;
using Hardwood.Core.Model;

namespace Hardwood.Core.College;

/// <summary>The floor's wood: light or natural maple, a dark stained floor (Oregon's), a floor stained one colour, or two
/// tones (lighter inside the three-point arcs).</summary>
public enum WoodTone { Light, Natural, Dark, Stained, TwoTone }

/// <summary>What sits at centre court: one big letter, a short word, or only the painted circle.</summary>
public enum CentreMark { Letter, Word, Circle }

/// <summary>
/// C1 of the match-day overhaul (run 297; Danny's note <c>danny-playtest-dec2-match-day</c>, design
/// <c>claude/match-day-overhaul-design.md</c> §C): one college floor, so each school's court looks like its own rather than
/// one template in its colours. Colours are hex; an empty colour means bare wood (lanes, centre circle) or no painted border
/// (the wood runs to the apron's edge). No logo artwork: a logo spot holds a plain letter or word in the school's colours.
/// Pure presentation: it reads names and colours and never draws a random number.
/// </summary>
public sealed record CourtStyle(
    string School, WoodTone Wood, string Stain, string LaneFill, string LaneLine, string Border,
    string CentreFill, CentreMark Centre, string CentreText, string CentreColour,
    string LeftBaseline, string RightBaseline, string Arena, string CourtName, string Sideline, string Lettering)
{
    /// <summary>True for a floor made by <see cref="CourtRecords.Generate"/> (no record for the school yet).</summary>
    public bool Generated { get; init; }
}

/// <summary>The per-school floors (data pack <c>RealWorld/Data/college_courts.json</c>) and the rules that make one for a
/// school without a record.</summary>
public static class CourtRecords
{
    private sealed record Pack(string Checked, string Source, List<CourtStyle> Courts);
    private static readonly Lazy<Pack> _pack = new(Load);
    private static readonly Lazy<Dictionary<string, CourtStyle>> _bySchool = new(() =>
        _pack.Value.Courts.ToDictionary(c => c.School, StringComparer.Ordinal));

    /// <summary>The schools with a floor of their own (the run file says how many).</summary>
    public static IReadOnlyList<CourtStyle> Records => _pack.Value.Courts;

    /// <summary>A program's floor: its record if it has one, else one made from its colours and names.</summary>
    public static CourtStyle For(Team program)
    {
        var c = _bySchool.Value.TryGetValue(program.City, out var own) ? own : Generate(program);
        if (NewArena.IsOpen(program)) c = c with { Arena = (CollegeWorld.ArenaInWords(program) ?? "").ToUpperInvariant() };   // run 575: the new building's own name
        if (CollegeWorld.GivenArena(program) is { } given) c = c with { Arena = given.ToUpperInvariant() };   // visual run V15: the coach's own name for it
        return CollegeWorld.GivenCourt(program) is { } court ? c with { CourtName = court.ToUpperInvariant() } : c;   // V16: the man he named the court after
    }

    /// <summary>True when the school has its own record.</summary>
    public static bool HasRecord(string school) => _bySchool.Value.ContainsKey(school);

    /// <summary>
    /// A floor for a school without a record, from its own colours and names. Three looks, shared out evenly within each
    /// conference (<see cref="Look"/>), so neighbours don't all share one: painted lanes with a painted border;
    /// bare-wood lanes outlined in the school colour on a light floor; painted lanes on a two-tone floor. The centre is the
    /// school's abbreviation (a word when it's short, else its first letter); the arena's name sits above centre court when
    /// the game knows it.
    /// </summary>
    public static CourtStyle Generate(Team p)
    {
        string primary = p.PrimaryColor, second = p.SecondaryColor;
        // A secondary that is near-white or near the primary reads badly as a line: use white then.
        string line = second.Length == 7 && Distance(primary, second) > 90 ? second : "#FFFFFF";
        string school = p.City.ToUpperInvariant(), nick = p.Name.ToUpperInvariant();
        string abbr = p.Abbreviation.ToUpperInvariant();
        bool word = abbr.Length is >= 2 and <= 4;
        string arena = (RealWorld.RealColleges.ArenaOf(p.City) ?? "").ToUpperInvariant();
        int look = Look(p.City);
        var c = look switch
        {
            0 => new CourtStyle(p.City, WoodTone.Natural, "", primary, line, primary, "", word ? CentreMark.Word : CentreMark.Letter,
                word ? abbr : abbr[..Math.Min(1, abbr.Length)], primary, school, school, arena, "", "", "#FFFFFF"),
            1 => new CourtStyle(p.City, WoodTone.Light, "", "", primary, "", primary, CentreMark.Letter,
                abbr[..Math.Min(1, abbr.Length)], line == "#FFFFFF" ? "#FFFFFF" : line, school, nick, arena, "", "", primary),
            _ => new CourtStyle(p.City, WoodTone.TwoTone, "", primary, line, "", "", word ? CentreMark.Word : CentreMark.Letter,
                word ? abbr : abbr[..Math.Min(1, abbr.Length)], primary, school, nick, arena, "", "", primary),
        };
        return c with { Generated = true };
    }

    /// <summary>Which of the three looks a school gets: a real program takes its place in its conference's alphabetical list
    /// (offset by a stable hash of the conference), so a conference's floors share the looks out evenly; any other name, a
    /// stable hash of the name.</summary>
    private static int Look(string school)
    {
        if (_conference.Value.TryGetValue(school, out var place)) return (int)((place.Index + Fnv(place.Conference)) % 3);
        return (int)(Fnv(school) % 3);
    }
    private static readonly Lazy<Dictionary<string, (string Conference, uint Index)>> _conference = new(() =>
        RealWorld.RealColleges.Programs.GroupBy(p => p.Conference)
            .SelectMany(g => g.Select(p => p.School).OrderBy(x => x, StringComparer.Ordinal).Select((school, i) => (school, g.Key, i)))
            .ToDictionary(x => x.school, x => (x.Key, (uint)x.i), StringComparer.Ordinal));

    /// <summary>FNV-1a over the name (stable across runs and machines, unlike <c>string.GetHashCode</c>).</summary>
    private static uint Fnv(string s)
    {
        uint h = 2166136261;
        foreach (char ch in s) { h ^= ch; h *= 16777619; }
        return h;
    }

    private static double Distance(string a, string b)
    {
        static (int R, int G, int B) Rgb(string h) => h.Length == 7
            ? (Convert.ToInt32(h[1..3], 16), Convert.ToInt32(h[3..5], 16), Convert.ToInt32(h[5..7], 16)) : (0, 0, 0);
        var (r1, g1, b1) = Rgb(a); var (r2, g2, b2) = Rgb(b);
        bool white = r2 > 225 && g2 > 225 && b2 > 225;
        return white ? 255 : Math.Sqrt((r1 - r2) * (r1 - r2) + (g1 - g2) * (g1 - g2) + (b1 - b2) * (b1 - b2));
    }

    private static Pack Load()
    {
        var asm = typeof(CourtRecords).Assembly;
        string name = asm.GetManifestResourceNames().Single(n => n.EndsWith("college_courts.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        opts.Converters.Add(new JsonStringEnumConverter());
        return JsonSerializer.Deserialize<Pack>(stream, opts)!;
    }
}
