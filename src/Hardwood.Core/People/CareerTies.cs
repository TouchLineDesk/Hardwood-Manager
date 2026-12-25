using System.Text.Json.Serialization;
using Hardwood.Core.College;
using Hardwood.Core.Model;

namespace Hardwood.Core.People;

/// <summary>
/// Career ties, step 1 (`docs/career-ties-plan.md`): where a player who went through the college game came from and which
/// program he played for, kept for the rest of his career (the college origin and the roster spot are dropped when he
/// turns pro). Saved with the college world as an optional <c>Ties</c>; a save from before v0.382.0 has none and fills
/// what it can from the alumni list. Data only: nothing reads it to decide a result.
/// </summary>
public sealed class PlayerTie
{
    /// <summary>His home state (two-letter code), from his recruitment or his seeded origin; "" when unknown.</summary>
    public string State { get; init; } = "";
    /// <summary>The college program he played for.</summary>
    public int ProgramId { get; init; }
    /// <summary>The summer he enrolled (0: unknown).</summary>
    public int From { get; init; }
    /// <summary>The summer he left (graduated); null while he is still there.</summary>
    public int? To { get; set; }
}

/// <summary>
/// A player's roots as the game shows them: his home (a US state, or his country) and his college, with where each came from.
/// </summary>
/// <param name="State">Two-letter home state, or null when the home is a country or unknown.</param>
/// <param name="Country">His country (his nationality).</param>
/// <param name="College">The college's name, or null.</param>
/// <param name="ProgramId">The college program's id in this world, when it is one of its programs.</param>
/// <param name="From">The summer he enrolled (null: unknown).</param>
/// <param name="To">The summer he left (null: still there, or unknown).</param>
/// <param name="StateKnown">The home state is his real recruitment's (or a seeded college origin's), not a stand-in.</param>
public sealed record Roots(string? State, string Country, string? College, int? ProgramId, int? From, int? To, bool StateKnown)
{
    [JsonIgnore] public string Home => State is { Length: > 0 } s ? CollegeWorld.StateName(s) : Country;

    /// <summary>"2027-31", "since 2027", "until 2027" (an older save kept only the year he left), or "" when unknown.</summary>
    [JsonIgnore] public string Years => From is { } f && f > 0 ? (To is { } t ? $"{f}-{t % 100:00}" : $"since {f}") : To is { } u ? $"until {u}" : "";

    /// <summary>The header's short line beside the flag: "Ohio · Duke Blue Devils". A home that is only a country is left
    /// out (the flag already says it); "" when there is nothing more to say.</summary>
    [JsonIgnore] public string Short =>
        string.Join(" · ", new[] { State != null ? Home : null, College }.Where(x => !string.IsNullOrEmpty(x)));

    /// <summary>The tooltip: "Home: Ohio\nCollege: Duke Blue Devils, 2027-31" (the college line only when one is on record).</summary>
    public string Tip
    {
        get
        {
            var lines = new List<string> { $"Home: {Home}" };
            // Only what the game knows: no college line when it has none on record (a real player missing from the
            // alumni lists did go somewhere; "none" would be a made-up fact).
            if (College != null) lines.Add($"College: {College}" + (Years.Length > 0 ? $", {Years}" : ""));
            return string.Join("\n", lines);
        }
    }
}

/// <summary>Career ties, step 2: the college seasons a player spent under you (<see cref="CareerTies.PlayedForYou"/>).</summary>
/// <param name="Seasons">How many of your finished seasons he was there for.</param>
public sealed record PlayedFor(string Program, int ProgramId, int First, int Last, int Seasons)
{
    /// <summary>"2027-29" for the seasons 2027-28 and 2028-29; "2027-28" for one.</summary>
    [JsonIgnore] public string Years => $"{First}-{(Last + 1) % 100:00}";
    /// <summary>"Played for you at Duke Blue Devils, 2027-29".</summary>
    [JsonIgnore] public string Line => $"Played for you at {Program}, {Years}";
}

/// <summary>Career ties, step 1: works out <see cref="Roots"/> for any player. No random draw, nothing saved here.</summary>
public static class CareerTies
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> _realCollege = new(() =>
        RealWorld.RealCollegeHistory.Alumni.SelectMany(kv => kv.Value.Select(n => (Name: n, School: kv.Key)))
            .GroupBy(x => RealWorld.RealNames.Key(x.Name)).Where(g => g.Select(x => x.School).Distinct().Count() == 1)
            .ToDictionary(g => g.Key, g => g.First().School));

    /// <summary>The real college of a real player, from the real history's alumni lists (null if none or ambiguous).</summary>
    public static string? RealCollegeOf(string name) => _realCollege.Value.GetValueOrDefault(RealWorld.RealNames.Key(name));

    /// <summary>
    /// A player's roots. Home: his college origin or kept tie when he came through the college game; otherwise his country
    /// for a player from abroad or a real player (the real data has no home state), and for anyone else a US state from a
    /// fixed hash of his id. College: his program now, his kept tie, the alumni list, or a real player's real college.
    /// </summary>
    public static Roots Of(Player p, CollegeWorld? college, bool isReal)
    {
        string country = p.Nationality;
        bool us = country == "USA";
        PlayerTie? tie = college?.Ties.GetValueOrDefault(p.Id);
        PlayerOrigin? origin = college?.OriginOf(p.Id);
        Team? now = college?.Programs.FirstOrDefault(t => t.Roster.Contains(p));

        string? state = origin?.State is { Length: > 0 } o ? o : tie?.State is { Length: > 0 } ts ? ts : null;
        if (!us) state = null;   // H813: a recruit from abroad came through an American school; his home is his country
        bool known = state != null;
        if (state == null && us && !isReal) state = HashedState(p.Id);

        string? collegeName = null; int? programId = null, from = null, to = null;
        if (now != null) { programId = now.Id; from = origin?.ClassOf is > 0 ? origin.ClassOf : tie?.From; }
        else if (tie != null) { programId = tie.ProgramId; from = tie.From > 0 ? tie.From : null; to = tie.To; }
        else if (college?.Alumni.GetValueOrDefault(p.Id) is { } a) { programId = a.ProgramId; to = a.Year > 0 ? a.Year : null; } // the enrolment year wasn't kept: no guess
        if (programId is { } pid && college?.Program(pid) is { } prog) collegeName = prog.FullName;
        else programId = null;
        if (collegeName == null && isReal && RealCollegeOf(p.Name) is { } school)
        {
            collegeName = college?.Programs.FirstOrDefault(t => t.City == school)?.FullName ?? school;
            programId = college?.Programs.FirstOrDefault(t => t.City == school)?.Id;
        }
        return new Roots(state, country, collegeName, programId, from, to, known);
    }

    /// <summary>
    /// Career ties, step 2: whether a player played for you in college, from your coaching book (<see cref="CoachBook"/>)
    /// and his roots. Only what the book and his years prove: a season you finished at his program inside his years there
    /// (enrolment summer = his first season; graduation summer = the season after his last). No years on record: null.
    /// </summary>
    public static PlayedFor? PlayedForYou(Roots r, CoachBook book)
    {
        if (r.ProgramId is not { } pid || r.College is null) return null;
        int? lo = r.From is { } f && f > 0 ? f : r.To is { } t0 ? t0 - 1 : null;
        if (lo is not { } first) return null;
        int last = r.To is { } t ? t - 1 : int.MaxValue;
        var years = book.Seasons.Where(s => s.ProgramId == pid && s.Year >= first && s.Year <= last).Select(s => s.Year).Distinct().OrderBy(y => y).ToList();
        return years.Count == 0 ? null : new PlayedFor(r.College, pid, years[0], years[^1], years.Count);
    }

    /// <summary>The US state a pro club plays in, from its city (NBA, G League and the pyramid's bigger towns); null when the
    /// game doesn't know it (a made-up town, or a club outside the US). Nothing is guessed.</summary>
    public static string? StateOfClub(Team club) => ClubState.GetValueOrDefault(club.City);

    private static readonly Dictionary<string, string> ClubState = new(StringComparer.OrdinalIgnoreCase)
    {
        // NBA (the game's city names) and the expansion towns
        ["Atlanta"] = "GA", ["Boston"] = "MA", ["Brooklyn"] = "NY", ["Charlotte"] = "NC", ["Chicago"] = "IL", ["Cleveland"] = "OH",
        ["Dallas"] = "TX", ["Denver"] = "CO", ["Detroit"] = "MI", ["Golden State"] = "CA", ["Houston"] = "TX", ["Indiana"] = "IN",
        ["Los Angeles"] = "CA", ["LA"] = "CA", ["Memphis"] = "TN", ["Miami"] = "FL", ["Milwaukee"] = "WI", ["Minnesota"] = "MN",
        ["New Orleans"] = "LA", ["New York"] = "NY", ["Oklahoma City"] = "OK", ["Orlando"] = "FL", ["Philadelphia"] = "PA",
        ["Phoenix"] = "AZ", ["Portland"] = "OR", ["Sacramento"] = "CA", ["San Antonio"] = "TX", ["Utah"] = "UT", ["Washington"] = "DC",
        ["Seattle"] = "WA", ["Las Vegas"] = "NV",
        // the pyramid's bigger towns (UsaPyramid's map)
        ["Indianapolis"] = "IN", ["Minneapolis"] = "MN", ["Salt Lake City"] = "UT", ["San Francisco"] = "CA", ["Oakland"] = "CA",
        ["Providence"] = "RI", ["Hartford"] = "CT", ["Buffalo"] = "NY", ["Rochester"] = "NY", ["Pittsburgh"] = "PA", ["Baltimore"] = "MD",
        ["Newark"] = "NJ", ["Long Island"] = "NY", ["Raleigh"] = "NC", ["Richmond"] = "VA", ["Norfolk"] = "VA", ["Nashville"] = "TN",
        ["Birmingham"] = "AL", ["Tampa"] = "FL", ["Jacksonville"] = "FL", ["Fort Lauderdale"] = "FL", ["Columbus"] = "OH",
        ["Cincinnati"] = "OH", ["St. Louis"] = "MO", ["Kansas City"] = "MO", ["Omaha"] = "NE", ["Fort Worth"] = "TX", ["Austin"] = "TX",
        ["El Paso"] = "TX", ["Tulsa"] = "OK", ["Little Rock"] = "AR", ["Colorado Springs"] = "CO", ["Boise"] = "ID", ["Tucson"] = "AZ",
        ["Albuquerque"] = "NM", ["San Diego"] = "CA", ["San Jose"] = "CA", ["Long Beach"] = "CA", ["Fresno"] = "CA", ["Spokane"] = "WA",
        ["Tacoma"] = "WA", ["Honolulu"] = "HI", ["Anchorage"] = "AK", ["Vancouver"] = "WA", ["Arlington"] = "TX", ["Plano"] = "TX",
        ["Lubbock"] = "TX", ["Baton Rouge"] = "LA", ["Grand Rapids"] = "MI", ["Toledo"] = "OH", ["Madison"] = "WI", ["Fort Wayne"] = "IN",
        ["Worcester"] = "MA", ["Syracuse"] = "NY", ["Albany"] = "NY", ["Greensboro"] = "NC", ["Durham"] = "NC", ["Knoxville"] = "TN",
        ["Chattanooga"] = "TN", ["St. Petersburg"] = "FL", ["Akron"] = "OH", ["Dayton"] = "OH", ["St. Paul"] = "MN", ["Des Moines"] = "IA",
        ["Wichita"] = "KS", ["Corpus Christi"] = "TX", ["Norman"] = "OK", ["Aurora"] = "CO", ["Mesa"] = "AZ", ["Henderson"] = "NV",
        ["Anaheim"] = "CA", ["Riverside"] = "CA",
        // the G League's towns (GLeagueClubs)
        ["Capital City"] = "DC", ["College Park"] = "GA", ["Delaware"] = "DE", ["Iowa"] = "IA", ["Maine"] = "ME", ["Motor City"] = "MI",
        ["Noblesville"] = "IN", ["Osceola"] = "FL", ["Rio Grande Valley"] = "TX", ["Rip City"] = "OR", ["Santa Cruz"] = "CA",
        ["Sioux Falls"] = "SD", ["South Bay"] = "CA", ["Stockton"] = "CA", ["Texas"] = "TX", ["Valley"] = "AZ", ["Westchester"] = "NY",
        ["Windy City"] = "IL", ["Wisconsin"] = "WI",
    };

    // ------------------------------------------------------------------------------------------
    // Career ties, step 5 (D88 A): capped free-agency pulls. A tiebreaker, never a discount machine.
    // ------------------------------------------------------------------------------------------

    /// <summary>
    /// D88 A: how much a club in a free agent's home state adds to his choice between clubs that can pay him (the summer
    /// choices score each club by last season's win share, a 0–0.35 random lean and a 0.05 need: <see cref="Season.Offseason"/>).
    /// A club in his home region gets half. Smaller than one position of need and a seventh of the random lean, so it only
    /// tips a close call. Settable for the CLI's A/B (<c>audit --homepull</c>); the game never changes it.
    /// </summary>
    public static double HomePull { get; set; } = 0.05;

    /// <summary>D88 A: a former college player of yours asks this much less of your club (opening ask; the league's floors still hold).</summary>
    public const double FormerPlayerShare = 0.05;
    /// <summary>D88 A: a player whose home is where your club plays asks this much less of it.</summary>
    public const double HomeShare = 0.03;
    /// <summary>D88 A: the most the two together take off his ask (the cap).</summary>
    public const double MaxTieShare = 0.06;
    /// <summary>D88 A: morale points a tie adds when he joins your club (the same cap, in points: 5 former player, 3 home, 6 at most).</summary>
    public static int MoraleLift(double share) => (int)Math.Round(share * 100);

    /// <summary>
    /// Whether a place (a US state and a country) is a player's home: his US state when he has one; for a player from abroad,
    /// his country. An American with no state on record (a real player) has no home the game can name, so nowhere is.
    /// </summary>
    public static bool IsHome(Roots r, string? state, string? country) =>
        r.State is { Length: > 0 } s ? state == s
        : r.Country != "USA" && r.Country.Length > 0 && country == r.Country;

    /// <summary>A place in his home region (the recruiting map's regions), not his home state; US homes only.</summary>
    public static bool IsHomeRegion(Roots r, string? state) =>
        r.State is { Length: > 0 } s && state is { Length: > 0 } st && st != s
        && CollegeWorld.RegionOf(s) is { Length: > 0 } reg && CollegeWorld.RegionOf(st) == reg;

    /// <summary>The pull a club in the top league (US clubs and Toronto) has on a free agent: <see cref="HomePull"/> at home,
    /// half in his home region, else 0. A club whose town the game doesn't know pulls nobody.</summary>
    public static double PullOf(Roots r, Team club)
    {
        string? state = StateOfClub(club);
        string country = club.City == "Toronto" ? "Canada" : "USA";
        if (state == null && country == "USA") return 0;
        if (IsHome(r, state, country)) return HomePull;
        return IsHomeRegion(r, state) ? HomePull / 2 : 0;
    }

    /// <summary>A plausible US home state for a player the game knows nothing about, weighted like the recruiting map.</summary>
    public static string HashedState(int playerId) => CollegeWorld.HashedStateOf(RivalCoaches.Hash($"{playerId}|home"));
}
