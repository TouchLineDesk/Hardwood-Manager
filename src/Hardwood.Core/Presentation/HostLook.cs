using Hardwood.Core.Graphics;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Presentation;

/// <summary>What runs along the edge of a host country's floor.</summary>
public enum HostEdge { Teeth, Stars, Waves, Lozenges, Steps, Chevrons, Checks, Braid, Dots, Bars }
/// <summary>How light the wood is.</summary>
public enum HostWood { Light, Natural, Dark }
/// <summary>What is stained into the wood of a tournament whose host the calendar names: a general picture of the place, of no building.</summary>
public enum HostScene { None, Dunes, Palms, River }

/// <summary>
/// Visual run V21 (`claude/danny-pixel-100-ideas-dec28.md`, I2): the building of the country a national game is played in: its colours, the edge of its floor, the pattern in its wood and how light that is. A qualifier is at the home
/// nation's; a summer tournament's host is the one the FIBA calendar names (Qatar 2027, Los Angeles 2028, Brisbane 2032). Where the game knows no host there is no look, and the hall stays the neutral one. No real venue is named
/// or copied. A pure lookup: nothing drawn at random, nothing saved.
/// </summary>
public sealed record HostLook(Nation Nation, string City, HostEdge Edge, FloorPattern Pattern, HostWood Wood, HostScene Scene = HostScene.None)
{
    public string Colour => NationColours.Of(Nation.Code).Primary;
    public string Trim => NationColours.Of(Nation.Code).Secondary;
    /// <summary>"QATAR", "BRISBANE · AUSTRALIA".</summary>
    public string Place => (City.Length == 0 ? Nation.Name : $"{City} · {Nation.Name}").ToUpperInvariant();

    // By hand, a nation at a time: the edge, the pattern (its first letter; "-": plain) and the wood. No two are alike. (Sunburst is kept from the countries of East Asia, where it is the flag of an occupation.)
    private const string All = "USA Stars r l|CAN Chevrons d l|ARG Bars u l|BRA Lozenges d l|URU Bars u n|DOM Checks s n|PUR Stars s l|MEX Steps d n|BAH Waves t l|JAM Lozenges c l|HAI Lozenges k n|VEN Stars t n|COL Bars t n|CHI Chevrons s l|PAN Checks r l|CUB Stars c n|PAR Braid r n|" +
        "PER Steps s n|ECU Steps t l|TTO Waves s n|ISV Waves r l|NCA Waves d l|CRC Bars s l|HON Dots t l|SRB Lozenges c n|CRO Checks k l|SLO Chevrons t l|BIH Stars s n|MNE Braid d d|MKD Bars u d|FRA Bars - l|GER Bars k d|AUT Bars r n|ESP Lozenges r n|ITA Bars d n|GRE Steps k l|TUR Stars r n|" +
        "ISR Bars c l|FIN Checks - l|SWE Checks d l|NOR Braid c n|DEN Checks s l|LTU Braid t n|LAT Braid s n|EST Lozenges t l|UKR Braid k l|GEO Checks d n|BEL Chevrons k d|NED Dots - l|POL Lozenges - l|CZE Chevrons - n|POR Waves c d|SUI Checks r n|GBR Bars s d|IRL Braid r l|HUN Braid - n|SVK Chevrons r n|" +
        "BUL Lozenges s n|ROU Lozenges d d|ISL Chevrons t d|CYP Dots r n|RUS Braid - l|BLR Braid d n|SEN Teeth c n|CMR Steps c d|NGR Chevrons d n|MLI Steps k n|COD Teeth s n|EGY Steps t d|TUN Dots d l|MAR Stars d n|ANG Teeth t d|RWA Steps u l|RSA Chevrons c d|CIV Teeth k n|SSD Teeth r d|SUD Teeth - n|GUI Checks c d|" +
        "CPV Waves t n|GAB Teeth d d|GHA Checks c n|KEN Lozenges t d|UGA Bars c d|CGO Teeth s d|CAF Dots k n|AUS Waves r n|NZL Waves c n|JPN Waves r d|CHN Stars - n|PHI Dots c l|KOR Bars r l|LBN Chevrons - l|IND Dots r l|PAK Stars d d|KAZ Braid u n|IRI Lozenges r d|JOR Teeth c l|TPE Dots d n|QAT Teeth t l|KSA Lozenges - d|" +
        "INA Waves k n|SYR Stars k l|BRN Teeth - l|GUM Waves - l";
    private static readonly Dictionary<string, (HostEdge Edge, FloorPattern Pattern, HostWood Wood)> ByCode = All.Split('|').Select(x => x.Split(' ')).ToDictionary(x => x[0], x => (Enum.Parse<HostEdge>(x[1]), x[2] switch
    {
        "r" => FloorPattern.Rings, "s" => FloorPattern.Sash, "t" => FloorPattern.Strata, "c" => FloorPattern.Chevrons, "d" => FloorPattern.Diamonds, "k" => FloorPattern.Checks, "u" => FloorPattern.Sunburst, _ => FloorPattern.Plain,
    }, x[3] switch { "l" => HostWood.Light, "d" => HostWood.Dark, _ => HostWood.Natural }), StringComparer.OrdinalIgnoreCase);

    /// <summary>A nation's own building, or null for one the game has no look for.</summary>
    public static HostLook? Of(string? code, string city = "", HostScene scene = HostScene.None) => code != null && NationalTeams.ByCode(code) is { } n && ByCode.TryGetValue(n.Code, out var x) ? new(n, city, x.Edge, x.Pattern, x.Wood, scene) : null;

    /// <summary>The host as the calendar writes it: a country ("Qatar") or an Olympic city ("Los Angeles"); null for one it doesn't name.</summary>
    public static HostLook? OfHost(string where)
    {
        if (where.Length == 0 || where == FibaCalendar.NoHost) return null; string country = Olympics.HostNation(where); bool city = country.Length > 0;
        return NationalTeams.NationOf(city ? country : where) is not { } n ? null : Of(n.Code, city ? where : "", where switch { "Qatar" => HostScene.Dunes, "Los Angeles" => HostScene.Palms, "Brisbane" => HostScene.River, _ => HostScene.None });
    }

    /// <summary>Where tonight's national game is played, as far as the game knows.</summary>
    internal static HostLook? Tonight(GameSession s, Team home) => s.LiveNational == null ? null : s.LiveTournamentTitle != null ? OfHost(s.LiveTournamentSoFar?.Host ?? "") : Of(home.Abbreviation);
}

/// <summary>Visual run V21: the nation that won the game for third place, and the five of its men who stand on the step.</summary>
public sealed record ThirdPlace(string Code, string Name, string Colour, string Trim, IReadOnlyList<(Player Who, int Number)> Men);

/// <summary>Visual run V21: a national game's night in the pixel view: the host, the nations at the tournament, and the Olympic Games' own look and medals.</summary>
public sealed partial record ArenaNight
{
    /// <summary>The country tonight's national game is in; null: the game doesn't know it (a neutral hall).</summary>
    public HostLook? Host { get; init; }
    /// <summary>The nations of the tournament, in the order the game ranks them, by code; empty for a qualifier.</summary>
    public IReadOnlyList<string> Nations { get; init; } = Array.Empty<string>();
    /// <summary>The year of the Olympic Games this is a game of; 0: another event.</summary>
    public int Games { get; init; }
    /// <summary>Before an Olympic final: who won the bronze medal the day before; null when no such game was played.</summary>
    public ThirdPlace? Third { get; init; }

    private ArenaNight WithNations(GameSession s, Team home, Team away)
    {
        if (!Nation) return this; var rec = s.LiveTournamentSoFar; var host = HostLook.Tonight(s, home); int games = rec is { Kind: "Olympics" } ? rec.Year : 0; bool final = HomePrize.Length > 0; var board = Board.ToList();
        if (s.LiveTournamentTitle != null && host != null) { string place = new[] { host.Place, host.City.ToUpperInvariant(), host.Nation.Name.ToUpperInvariant() }.First(p => p.Length is > 0 and <= PanelChars); if (!board.Contains(place)) board.Insert(Math.Min(1, board.Count), place); }
        // (At the Games medals are given, not a cup.)
        return this with { Host = host, Nations = rec?.Teams.Select(t => t.Code).ToList() ?? new(), Games = games, Board = board, Theme = games > 0 ? Theme with { Trophy = false } : Theme, Third = games > 0 && final ? ThirdOf(s, rec!) : null };
    }

    /// <summary>The winner of the game for third place as the record has it, and five of its men: its two best guards and the best three of the rest. (A man hurt since then still comes for his medal.)</summary>
    internal static ThirdPlace? ThirdOf(GameSession s, WorldCupRecord rec)
    {
        if (rec.Games.LastOrDefault(g => g.Round == WorldCup.BronzeRound) is not { } g || rec.Teams.FirstOrDefault(t => t.Code == g.Winner) is not { } side) return null;
        var (colour, trim) = NationColours.Of(side.Code); var squad = new Team { Id = -920_000, City = side.Name, Name = "", Abbreviation = side.Code, Division = "FIBA", PrimaryColor = colour, SecondaryColor = trim }; var ids = side.Squad.ToHashSet();
        foreach (var p in WorldCup.Entries(s, s.Today.AddYears(5)).Select(e => e.P).Where(p => ids.Contains(p.Id)).OrderBy(p => side.Squad.IndexOf(p.Id))) squad.Roster.Add(p);
        var numbers = ShirtNumbers.For(squad, new HashSet<int>()); return new(side.Code, side.Name, colour, trim, squad.Roster.Where(p => p.PrimaryPosition is Position.PG or Position.SG).Take(2).Concat(squad.Roster).Distinct().Take(5).Select(p => (p, numbers[p])).ToList());
    }
}
