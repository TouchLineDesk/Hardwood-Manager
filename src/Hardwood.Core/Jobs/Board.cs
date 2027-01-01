using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Jobs;

/// <summary>A club owner (decision #71): patience (how long he waits) and ambition (how much he wants, and spends).</summary>
public sealed class Owner
{
    public string Name { get; set; } = "";
    public int Patience { get; set; } = 10;
    public int Ambition { get; set; } = 10;

    /// <summary>H169 (run 172): one set of lines for every word about an owner or AD (the style, the scale words and the
    /// confidence panel's "impatient" line), so the words never disagree with each other or with the bars.</summary>
    public const int ImpatientLine = 6, PatientLine = 15, CarefulLine = 6, WinNowLine = 15;

    public string Style => (Patience, Ambition) switch
    {
        ( <= ImpatientLine, >= WinNowLine) => "Ruthless and demanding",
        ( <= ImpatientLine, _) => "Impatient",
        ( >= PatientLine, <= CarefulLine) => "Patient and careful with money",
        ( >= PatientLine, _) => "Patient",
        (_, >= WinNowLine) => "Wants to win now",
        (_, <= CarefulLine) => "Careful with money",
        _ => "Reasonable",
    };

    /// <summary>H169: the patience bar's word (out of 20).</summary>
    public string PatienceWord => Patience <= ImpatientLine ? "impatient" : Patience >= PatientLine ? "patient" : "average";
    /// <summary>H169: the ambition bar's word (out of 20).</summary>
    public string AmbitionWord => Ambition >= WinNowLine ? "wants to win now" : Ambition <= CarefulLine ? "careful" : "average";
    public bool Impatient => Patience <= ImpatientLine;
    public bool IsPatient => Patience >= PatientLine;
}

/// <summary>How far a team got: also the scale for season goals.</summary>
public enum SeasonGoal { Develop, PlayIn, Playoffs, SecondRound, ConferenceFinals, Finals, Title }
public enum Demand { StayUnderTax, PlayYoungsters, MakePlayoffs }

/// <summary>K91 (run 569): what a college AD asks for once the program has been to March Madness under this coach: to be there again, then to win a game there.</summary>
public enum MarchStep { Return = 1, WinAGame = 2 }

/// <summary>K91 (run 569): your place in the conference table against where the program's prestige puts it (<see cref="GameSession.MyConferenceRace"/>).</summary>
public sealed record ConferenceRace(string Name, int Place, int Of, int Wins, int Losses, int Expected);

public sealed class Expectations
{
    public int Season { get; set; }
    public SeasonGoal Goal { get; set; }
    public int TargetWins { get; set; }
    /// <summary>Run 192: the wins the AD added (+1) or allowed (−1) for the season's non-conference plan; taken back out
    /// before next season's target is set, so the shift never compounds.</summary>
    public int ScheduleShift { get; set; }
    public List<Demand> Demands { get; set; } = new();
    /// <summary>The club and league the goal was set for (to tell a promotion from a normal summer).</summary>
    public int TeamId { get; set; }
    public string League { get; set; } = "";
    /// <summary>Newly promoted, or (K7, run 115) projected last in a division that sends its last club down: the aim is to stay up.</summary>
    public bool Survive { get; set; }
    /// <summary>
    /// K7 (run 115): what "stay up" means for this club ("finish above last in the Mojave division, or win the promotion playoff
    /// to keep your place"). Null in older saves and for a promoted club that isn't projected last (<see cref="Board.SurviveText"/>).
    /// </summary>
    public string? SurviveNote { get; set; }
    /// <summary>
    /// Run 339 (H343, danny-world-rules-dec5 #7): a club just relegated is asked to bounce back: "win the Atlantic division and
    /// go straight back up" (goal <see cref="SeasonGoal.SecondRound"/>, which a division winner reaches) or a top finish ("finish
    /// in the Atlantic division's top two and push for promotion", <see cref="SeasonGoal.Playoffs"/>). The goal's words; null
    /// for every other season and in older saves (left out of the save while null).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? PromoteNote { get; set; }
    /// <summary>Run 339: the bounce-back goal is promotion itself (not only a top finish).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PromotionGoal => PromoteNote != null && Goal == SeasonGoal.SecondRound;
    /// <summary>K91 (run 569): the step a college goal of <see cref="SeasonGoal.Playoffs"/> has reached after an earlier bid ("return to
    /// March Madness", "win a game in March Madness"). Null for every other goal and in older saves (left out of the save while null).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MarchStep? March { get; set; }
    /// <summary>K91 (run 569): the goal asks for more than the program's rank does, because of an earlier bid: missing it costs less.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Stretch { get; set; }
    /// <summary>K91 (run 569): the review found the program in March Madness's field, the First Four included (<see cref="Achieved"/>
    /// counts the field of 64 only). Null otherwise and in older saves.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? InField { get; set; }
    /// <summary>What the club actually achieved (set at the season review), so next season's goal can follow it.</summary>
    public SeasonGoal? Achieved { get; set; }
    /// <summary>H70 (run 114): the season's wins, set at the review with <see cref="Achieved"/> (null in older saves).</summary>
    public int? Wins { get; set; }
    /// <summary>K70 (run 336): the review's verdict on the goal (met, or not), as the review judged it (seed, progress,
    /// relegation, going up). Null before the review and in older saves; left out of the save while null.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Met { get; set; }
    /// <summary>H549 (run 417): the review found a college season worse than the last one at this job
    /// (<see cref="Board.CollegeDecline"/>), so it beat nobody's expectations. Null before the review and in older saves.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Declined { get; set; }
    /// <summary>H583 (run 564): the wages already signed on the day the goal was set, when they were over the budget the owner had just
    /// cut (Charlotte Athletic: $4.8M signed, a $3.9M budget). "Keep wages within the budget" is then judged against these: nobody
    /// is marked down for deals the owner approved. Null when the season opened inside the budget and in older saves.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? WagesSigned { get; set; }
}

/// <summary>A job you could apply for while out of work (decision #74).</summary>
public sealed class Vacancy
{
    public int TeamId { get; set; }
    public DateOnly Opened { get; set; }
    /// <summary>open · applied · offered · rejected · filled</summary>
    public string Status { get; set; } = "open";
    public DateOnly? DecideOn { get; set; }
    /// <summary>
    /// The career path (run 61, #651): true when the job opened while you were in work, as a step up from your club. Such
    /// openings close when the new season starts; older saves load without it (false).
    /// </summary>
    public bool WhileEmployed { get; set; }
    /// <summary>The coach the club hires if you don't take the job (drawn when it opened; empty in older saves).</summary>
    public string NextCoach { get; set; } = "";
    /// <summary>True when the club came to you (an approach after a strong season), not after an application.</summary>
    public bool Approach { get; set; }
}

/// <summary>Your job (decisions #71-74): employed or not, the board's confidence, this season's expectations, open jobs.</summary>
public sealed class JobState
{
    public bool Employed { get; set; } = true;
    public double Confidence { get; set; } = 65;
    public Expectations? Current { get; set; }
    public DateOnly HiredOn { get; set; }
    public int HiredSeason { get; set; }
    /// <summary>H225 (run 228): the club's record on the day you were hired, when that was mid-season (null otherwise and in
    /// older saves), so the Almanac can give your own record there.</summary>
    public int? HiredWins { get; set; }
    public int? HiredLosses { get; set; }
    public List<Vacancy> Vacancies { get; set; } = new();
    /// <summary>H652 (run 468): the day each computer club's current coach started, for clubs that changed coach since
    /// v0.454.0 (a club gives a new coach six weeks before it judges him). Older saves load it empty.</summary>
    public Dictionary<int, DateOnly> CoachSince { get; set; } = new();
    public List<ConfidencePoint> History { get; set; } = new();
    /// <summary>The last warning level the board gave (0 none, 1 concerned, 2 under threat), so warnings aren't repeated.</summary>
    public int WarningLevel { get; set; }
    /// <summary>
    /// A season in which the board won't sack you mid-season, or at the end while you're above <see cref="Board.ProtectedFloor"/>
    /// of games won (critic review #5): the season after you beat the win target by 5+, and the first season after relegation.
    /// 0 = none. Older saves load without it.
    /// </summary>
    public int ProtectedSeason { get; set; }
    /// <summary>Why <see cref="ProtectedSeason"/> was granted: "credit" (beat the target) or "rebuild" (relegated).</summary>
    public string ProtectedReason { get; set; } = "";
    /// <summary>
    /// K7 (run 115): the protected rebuild after a relegation is granted once per job. A second relegation is not another free
    /// season. Reset on a new job; older saves load without it (false).
    /// </summary>
    public bool RebuildUsed { get; set; }
    /// <summary>
    /// H70 (run 123): board confidence when this season's judging began (<see cref="SeasonStartSeason"/>), the base for
    /// <see cref="Board.SeasonDropCap"/>. Null in older saves until the next weekly check.
    /// </summary>
    public double? SeasonStartConfidence { get; set; }
    public int SeasonStartSeason { get; set; }
    /// <summary>H70 (run 123): whether the last reviewed season was a winning one (for the mood label before a ball is bounced).</summary>
    public bool? LastSeasonWinning { get; set; }
    /// <summary>
    /// H182 (run 176): the last reviewed season's share of regular-season games won, for the college grace's collapse rule
    /// (<see cref="Board.CollegeGraced"/>). Null in older saves and on a new job.
    /// </summary>
    public double? LastSeasonPct { get; set; }
    /// <summary>H844 (run 552): the league <see cref="LastSeasonPct"/> was won in (null in older saves): a club that went up isn't told
    /// its record is "no better than last season", which it won a tier below.</summary>
    public string? LastSeasonLeague { get; set; }
    /// <summary>
    /// H549 (run 417): a college AD's confidence when the last season review at this job ended, its conference place (1 =
    /// first) and how far March went (<see cref="College.CollegeWorld.MadnessReached"/>, -1 = not in the field). A season worse
    /// on all three never ends above that confidence (<see cref="Board.CollegeDecline"/>). Null on a new job, in the pros and
    /// in older saves (left out of the save while null).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? LastReviewConfidence { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LastConferencePlace { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LastMadnessRound { get; set; }
    /// <summary>
    /// H124 (run 254, #933): out of work after a pro sacking with a low reputation, no club decides on an application
    /// before this day: four weeks after the sacking, or Sep 1 when those weeks would run into the summer (the summer's date
    /// stands still, so the wait is then the whole summer). Null in work, after a resignation, for a high-reputation coach and
    /// in older saves.
    /// </summary>
    public DateOnly? ClubsWaitUntil { get; set; }
    /// <summary>
    /// H305 (run 319): the season whose review ended in "Consider this a final warning" at this job (0 = none). The next
    /// season's review keeps the promise: another failed season ends the job (<see cref="Board.WarningKept"/>). Reset on a
    /// new job; older saves load without it (0), so a warning given before this build is not held against the coach.
    /// </summary>
    public int WarnedSeason { get; set; }
}

public sealed record ConfidencePoint(DateOnly Date, double Confidence);

/// <summary>One thing the board is weighing, and how many points it moves the level confidence heads toward.</summary>
public sealed record BoardDriver(string Label, string Text, double Points);

/// <summary>The level confidence is drifting toward, the share of the gap it closes each week, and why (see <see cref="Board.Outlook"/>).</summary>
public sealed record BoardOutlook(double Level, double Rate, IReadOnlyList<BoardDriver> Drivers);

public static class Board
{
    // H312/H291 (run 500): an American owner or athletic director comes from 48 first names x 96 surnames (was 16 x 16, so
    // "Leonard Merriweather" owned the Spurs, Tucson and Joventut in three worlds). No surname of a real NBA owner.
    private static readonly string[] OwnerFirst =
    {
        "Richard", "Victoria", "Gerald", "Margaret", "Howard", "Diane", "Leonard", "Catherine", "Stanley", "Patricia", "Raymond", "Eleanor",
        "Franklin", "Judith", "Russell", "Sandra", "Douglas", "Barbara", "Lawrence", "Helen", "Arthur", "Joan", "Theodore", "Carolyn",
        "Gordon", "Lorraine", "Harold", "Beverly", "Warren", "Gloria", "Clifford", "Denise", "Malcolm", "Renee", "Vernon", "Yvonne",
        "Preston", "Colleen", "Byron", "Marilyn", "Desmond", "Rosalind", "Clayton", "Felicia", "Everett", "Imogen", "Hiram", "Lucinda",
    };
    private static readonly string[] OwnerLast =
    {
        "Whitmore", "Kessler", "Abernathy", "Lindqvist", "Holloway", "Pemberton", "Castellano", "Ashford", "Delgado", "Thornbury", "Okafor-Hale", "Vance",
        "Merriweather", "Calloway", "Rutherford", "Benedetti", "Ainsworth", "Bancroft", "Carrington", "Dorsey", "Ellsworth", "Fairchild", "Galloway", "Hargrove",
        "Ives-Blake", "Jameson", "Kingsford", "Langford", "Montague", "Northcutt", "Oyelaran", "Prescott", "Quinlan", "Radcliffe", "Sterling", "Treadwell",
        "Underwood", "Van Allen", "Wexler", "Yarborough", "Zeller", "Alvarado", "Beaumont", "Chandler", "Driscoll", "Esposito", "Fleming", "Greenberg",
        "Hightower", "Ingram", "Jacobsen", "Kowalczyk", "Lombardi", "McAllister", "Nakamura", "O'Rourke", "Pacheco", "Rosenthal", "Sandoval", "Templeton",
        "Ueda", "Valdez", "Whitaker", "Ashcroft", "Brennaman", "Coventry", "Delacroix", "Eastwood", "Forsythe", "Gutierrez", "Halvorsen", "Isaacson",
        "Kaplan", "Lancaster", "Marchetti", "Nordstrom", "Osei", "Pennington", "Rockwell", "Saltzman", "Thibodeaux", "Vandermeer", "Winthrop", "Albrecht",
        "Brightwater", "Chamberlain", "Desai", "Engstrom", "Fitzwilliam", "Goldfarb", "Hollister", "Kimura", "Mortimer", "Oduya", "Pryce", "Stroud",
    };
    // H203 (run 200): 64 first names x 80 last names (5,120), so about 600 benches rarely meet the same name, and
    // NewCoachName's check makes sure they never do. The first 16 of each are the old lists.
    private static readonly string[] CoachFirst =
    {
        "Mike", "Steve", "Doc", "Erik", "Rick", "Monty", "Quin", "Nate", "Tyronn", "Dwane", "Jerry", "Larry", "Gregg", "Phil", "Pat", "Chuck",
        "Bobby", "Tom", "Jim", "Bill", "Dave", "Gary", "Ron", "Dan", "Kevin", "Mark", "Scott", "Jeff", "Brad", "Chris", "Matt", "Tony",
        "Lou", "Ed", "Frank", "Joe", "Ray", "Roy", "Ben", "Sam", "Will", "Jay", "Kelvin", "Darnell", "Marcus", "Andre", "Terrence", "Lamont",
        "Shaka", "Mitch", "Wes", "Kyle", "Travis", "Grant", "Bruce", "Dale", "Ken", "Herb", "Lon", "Fran", "Buzz", "Tad", "Porter", "Cuonzo",
    };
    private static readonly string[] CoachLast =
    {
        "Brennan", "Hollis", "Mercer", "Draper", "Fontaine", "Waverly", "Kingsley", "Barlow", "Prentice", "Ashby", "Coleridge", "Danvers", "Ellery", "Garland", "Hartley", "Langston",
        "Whitfield", "Calder", "Pruitt", "Holloway", "Stanton", "Merritt", "Doyle", "Kessler", "Bramlett", "Sutter", "Rowan", "Tillman", "Corbett", "Haskins", "Lowell", "Pendleton",
        "McCall", "Ogden", "Fairbanks", "Royce", "Albright", "Gentry", "Halsey", "Kincaid", "Lockhart", "Mabry", "Norwood", "Paxton", "Quarles", "Radford", "Selby", "Thorne",
        "Underhill", "Vickers", "Wakefield", "Yancey", "Ainsley", "Burkett", "Crowder", "Dunlap", "Easley", "Fenwick", "Gaither", "Harlan", "Ivey", "Jessup", "Kimbrough", "Larkin",
        "Mayfield", "Nesbitt", "Oakes", "Purcell", "Rendell", "Shipley", "Talbert", "Upshaw", "Vaughn", "Winslow", "Abbott", "Benton", "Cartwright", "Delaney", "Everett", "Fitch",
    };

    /// <summary>Give every team an owner and a computer coach if it doesn't have one (new careers and older saves).</summary>
    public static void EnsureOwnersAndCoaches(League league, ulong seed) => EnsureOwnersAndCoaches(league.Teams, seed);

    public static void EnsureOwnersAndCoaches(IEnumerable<Team> teams, ulong seed) => EnsureOwnersAndCoaches(teams, seed, null, null);

    /// <summary>
    /// H312/H291 (run 500): every club's owner (a college program's athletic director) for a whole world, in one order, so the
    /// start screen's preview and the career draw the same names. A club abroad gets an owner from its own country's names
    /// (Žalgiris's owner is Lithuanian, not "Richard Delgado"); no two owners in a world share a name, and owners in one
    /// country share a surname only when its list runs out.
    /// </summary>
    public static void EnsureOwnersAndCoaches(League league, World.GameWorld world, ulong seed)
    {
        var names = new OwnerNames();
        foreach (var t in league.Teams.Concat(world.Clubs).Concat(world.College?.Programs ?? Enumerable.Empty<Team>()))
            names.Hold(t.Owner.Name, OwnerCountry(world, t));
        foreach (var p in league.Teams.Concat(world.Clubs).SelectMany(t => t.Roster).Concat(league.FreeAgents)) names.Players.Add(p.Name);   // H939
        EnsureOwnersAndCoaches(league.Teams, seed, _ => "USA", names);
        EnsureOwnersAndCoaches(world.Clubs, seed, t => OwnerCountry(world, t), names);
        if (world.College != null) EnsureOwnersAndCoaches(world.College.Programs, seed, _ => "USA", names);
    }

    /// <summary>The country whose names a club's owner has: the USA for the NBA, the US pyramid and college; abroad, the club's
    /// own (a club in a league across borders, such as the ABA League's, has its own country's, else the league's first).</summary>
    public static string OwnerCountry(World.GameWorld world, Team t) =>
        world.LeagueOf(t) is { } c && !World.UsaPyramid.IsPyramid(c.Key)
            ? Season.GameSession.CountryOf(t, c.Profile.Country) is { Length: > 0 } own ? own : c.Profile.LocalNationalities.FirstOrDefault() ?? "USA"
            : "USA";

    private static void EnsureOwnersAndCoaches(IEnumerable<Team> teams, ulong seed, Func<Team, string>? countryOf, OwnerNames? names)
    {
        names ??= new OwnerNames();
        foreach (var t in teams)
        {
            var rng = new Rng(seed ^ (ulong)(t.Id * 7919 + 17));
            if (string.IsNullOrEmpty(t.Owner.Name))
                t.Owner = new Owner
                {
                    Name = names.Draw(rng, countryOf?.Invoke(t) ?? "USA", seed, t.Id, t.Roster),
                    Patience = Math.Clamp((int)Math.Round(rng.NextGaussian(10.5, 4)), 1, 20),
                    Ambition = Math.Clamp((int)Math.Round(rng.NextGaussian(11, 4)), 1, 20),
                };
            if (string.IsNullOrEmpty(t.CoachName)) t.CoachName = LocalCoachName(NewCoachName(rng), countryOf?.Invoke(t) ?? "USA", t.Id, names.Taken);
            names.HoldFull(t.CoachName);
        }
    }

    /// <summary>H291 (run 500): an owner's names by country: the country's own list (the players' <see cref="Generation.CountryNames"/>,
    /// else its region's), and the American list for the USA or a country with none.</summary>
    internal static (IReadOnlyList<string> First, IReadOnlyList<string> Last) OwnerPool(string country)
    {
        if (country is "USA" or "") return (OwnerFirst, OwnerLast);
        if (Generation.CountryNames.For(country) is { } own) return (own.First, own.Last);
        if (Generation.Heritages.All.FirstOrDefault(h => h.Nationalities.Contains(country)) is { } h) return (h.FirstNames, h.LastNames);
        return (OwnerFirst, OwnerLast);
    }

    public static string NewCoachName(Rng rng) => $"{rng.Pick(CoachFirst)} {rng.Pick(CoachLast)}";

    /// <summary>
    /// H939 (run 570): a computer coach's name for a club in <paramref name="country"/>. The American name drawn as always (so no stream
    /// moves) stays in the USA and, abroad, on one bench in ten; the other nine get a name from the club's own country, as its owner
    /// does. Every rival coach in Spain was a Kyle Gentry or a Herb Paxton. Never a real NBA name, nor one <paramref name="taken"/>
    /// (a bench's, a player's or an owner's: the lists are the players' own).
    /// </summary>
    public static string LocalCoachName(string drawn, string country, int teamId, Func<string, bool>? taken = null)
    {
        var (firsts, lasts) = OwnerPool(country);
        if (ReferenceEquals(firsts, OwnerFirst)) return drawn;   // the USA, or a country without a list of its own
        var side = new Rng(People.MediaCast.Hash($"coach:{country}:{teamId}:{drawn}"));
        if (side.Chance(ForeignCoachShare)) return drawn;
        for (int k = 0; k < 40; k++)
        {
            string first = side.Pick(firsts), last = side.Pick(lasts), n = $"{first} {last}";
            if (!Generation.NamePool.SameName(first, last) && !RealWorld.RealNames.IsReal(first, last) && taken?.Invoke(n) != true
                && Names.Written.Full(country, first, last) is var written && taken?.Invoke(written) != true) return written;   // H275 (run B14)
        }
        return drawn;
    }
    internal const double ForeignCoachShare = 0.1;

    /// <summary>H203 (run 200): a name nobody on a bench has (<paramref name="taken"/>). Tries the stream a few times, then walks
    /// the lists from the last draw, so it always ends with a free name while there is one.</summary>
    public static string NewCoachName(Rng rng, Func<string, bool> taken)
    {
        string n = NewCoachName(rng);
        for (int k = 0; k < 6 && taken(n); k++) n = NewCoachName(rng);
        if (!taken(n)) return n;
        int f = Array.IndexOf(CoachFirst, n[..n.IndexOf(' ')]), l = Array.IndexOf(CoachLast, n[(n.IndexOf(' ') + 1)..]);
        for (int i = 1; i < CoachFirst.Length * CoachLast.Length; i++)
        {
            int j = (f * CoachLast.Length + l + i) % (CoachFirst.Length * CoachLast.Length);
            string c = $"{CoachFirst[j / CoachLast.Length]} {CoachLast[j % CoachLast.Length]}";
            if (!taken(c)) return c;
        }
        return n;
    }

    /// <summary>H203 (run 200): give every computer coach on a college or club bench his own name. The first holder of a name
    /// (by team id) keeps it; the NBA's real coaches and your own are never renamed. Seeded from the team, no shared draw.</summary>
    public static int UniqueBenchNames(IEnumerable<Team> fixedTeams, IEnumerable<Team> renamable, ulong seed, Func<Team, string>? countryOf = null, Func<string, bool>? other = null)
    {
        var taken = new HashSet<string>(fixedTeams.Select(t => t.Coach?.Name ?? t.CoachName), StringComparer.Ordinal);
        int renamed = 0;
        foreach (var t in renamable.OrderBy(t => t.Id))
        {
            if (t.Coach != null || t.CoachName is "" or "Interim coach") continue;
            if (taken.Add(t.CoachName)) continue;
            t.CoachName = LocalCoachName(NewCoachName(new Rng(seed ^ (ulong)(t.Id * 104729 + 31)), taken.Contains), countryOf?.Invoke(t) ?? "USA", t.Id, n => taken.Contains(n) || other?.Invoke(n) == true);
            taken.Add(t.CoachName);
            renamed++;
        }
        return renamed;
    }

    /// <summary>Where the squad and payroll put a team in the league, 1 = best (squad 70%, spending 30%).</summary>
    public static int ProjectedRank(League league, Team team) => ProjectedRank(LeagueContext.Nabl(league), team);

    public static int ProjectedRank(LeagueContext ctx, Team team)
    {
        double Score(Team t) =>
            t.Roster.OrderByDescending(p => p.CurrentAbility).Take(9).Select(p => (double)p.CurrentAbility).DefaultIfEmpty(0).Average() * 0.7
            + ContractMarket.Payroll(t) / 1e6 * 0.3 * 0.25 * (ctx.IsNabl ? 1 : 8); // overseas wages are ~1/8 of the NABL's
        return ctx.Teams.OrderByDescending(Score).ThenBy(t => t.Id).ToList().IndexOf(team) + 1;
    }

    /// <summary>Run 339: a goal sentence with its first letter raised, for a label ("Win the Atlantic division and go straight back up").</summary>
    public static string Upper(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>A goal inside a sentence: only its first letter lowered, so "Reach the Final Four" reads "reach the Final Four" (H65).</summary>

    public static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    public static string Describe(SeasonGoal g) => g switch
    {
        SeasonGoal.Title => "Win the championship",
        SeasonGoal.Finals => "Reach the Finals",
        SeasonGoal.ConferenceFinals => "Reach the conference finals",
        SeasonGoal.SecondRound => "Win a playoff round",
        SeasonGoal.Playoffs => "Make the playoffs",
        SeasonGoal.PlayIn => "Reach the play-in",
        _ => "Develop the squad and show progress",
    };

    /// <summary>Goal wording for a league: leagues without playoffs are judged on the final table.</summary>
    public static string Describe(SeasonGoal g, LeagueContext ctx) => ctx.IsCollege ? DescribeCollege(g)
        : ctx.DivisionFormat && g == SeasonGoal.PlayIn ? "Finish in your division's top three"
        : ctx.IsNabl || ctx.PlayoffTeams > 1 ? Describe(g) : g switch
    {
        SeasonGoal.Title => "Win the league",
        SeasonGoal.Finals => "Finish in the top two",
        SeasonGoal.ConferenceFinals or SeasonGoal.SecondRound => "Finish in the top three",
        SeasonGoal.Playoffs or SeasonGoal.PlayIn => "Finish in the top half",
        _ => "Stay clear of the bottom and show progress",
    };

    /// <summary>
    /// What a season came to, in the past tense (review #14 bug #16: the review printed the goal's wording for the result,
    /// so a club that missed the playoffs "resulted" in "develop the squad and show progress").
    /// </summary>
    public static string DescribeResult(SeasonGoal achieved, LeagueContext ctx, bool relegated = false, bool wonDivision = false, int madnessRound = -1, bool? goingUp = null)
    {
        if (relegated) return "relegated, last in your division";
        // H65: the round reached, when it's known (a team out in the Round of 32 won a game; one out in the First Four was in the field).
        if (ctx.IsCollege && madnessRound == 0) return "made the First Four, out before the Round of 64";
        if (ctx.IsCollege && achieved == SeasonGoal.Playoffs && madnessRound == 2) return "won a game in March Madness, out in the Round of 32";
        if (ctx.IsCollege && achieved == SeasonGoal.Playoffs && madnessRound == 1) return "made March Madness, out in the Round of 64";
        // CS2 (run 126): the runner-up reached the final, not just the Final Four.
        if (ctx.IsCollege && achieved == SeasonGoal.Finals && madnessRound == 6) return "reached the national final";
        if (ctx.IsCollege) return achieved switch
        {
            SeasonGoal.Title => "won the national championship",
            SeasonGoal.Finals => "reached the Final Four",
            SeasonGoal.ConferenceFinals => "reached the Elite Eight",
            SeasonGoal.SecondRound => "reached the Sweet 16",
            SeasonGoal.Playoffs or SeasonGoal.PlayIn => "made March Madness",
            _ => "missed March Madness",
        };
        // H70: a tier-2 division winner goes up only by winning the promotion playoff (run 102).
        // K99 (run 554): a division win counts as a playoff round won for the judging (#319), but no round was: tier 2's winners don't even
        // play their league's playoffs. The result says what happened.
        if (wonDivision && !ctx.IsNabl && achieved <= SeasonGoal.SecondRound && ctx.PyramidLevel is >= 2 and <= 5)
            return goingUp ?? true ? "won your division and go up" : "won your division but lost the promotion playoff";
        string won = !wonDivision ? "" : goingUp ?? true ? "won your division and go up; " : "won your division but lost the promotion playoff; ";
        // H226 (run 228): a pyramid champion who didn't win its division stays down; the review now says why.
        bool staysDown = !wonDivision && !ctx.IsNabl && ctx.PyramidLevel is >= 2 and <= 4 && ctx.DivisionFormat;
        if (ctx.IsNabl || ctx.PlayoffTeams > 1) return won + achieved switch
        {
            SeasonGoal.Title => staysDown ? "won the championship, but only division winners go up" : "won the championship",
            SeasonGoal.Finals => "reached the Finals",
            SeasonGoal.ConferenceFinals => "reached the conference finals",
            SeasonGoal.SecondRound => "won a playoff round",
            // H527 (run 383): in a division league the goal below the playoffs is "your division's top three", so the result says
            // where in the division the playoffs put you.
            SeasonGoal.Playoffs => ctx.DivisionFormat && !wonDivision ? "made the playoffs, top two in your division" : "made the playoffs",
            // H676 (run 503): the third-place tournament is the top league's; a lower tier's third place is only a place.
            SeasonGoal.PlayIn => ctx.DivisionFormat ? (ctx.IsNabl ? "third in your division (the third-place tournament)" : "third in your division") : "reached the play-in",
            _ => "missed the playoffs",
        };
        return won + achieved switch
        {
            SeasonGoal.Title => "won the league",
            SeasonGoal.Finals => "finished second",
            SeasonGoal.ConferenceFinals or SeasonGoal.SecondRound => "finished in the top three",
            SeasonGoal.Playoffs or SeasonGoal.PlayIn => "finished in the top half",
            _ => "finished in the bottom half",
        };
    }

    /// <summary>College goals are about March Madness (#160).</summary>
    public static string DescribeCollege(SeasonGoal g) => g switch
    {
        SeasonGoal.Title => "Win the national championship",
        SeasonGoal.Finals => "Reach the Final Four",
        SeasonGoal.ConferenceFinals => "Reach the Elite Eight",
        SeasonGoal.SecondRound => "Reach the Sweet 16",
        SeasonGoal.Playoffs or SeasonGoal.PlayIn => "Make March Madness",
        _ => "Build the program and show progress",
    };

    /// <summary>
    /// A goal's place on the college ladder: 0 build, 1 in the field, 2 Sweet 16, 2.5 Elite Eight, 3 Final Four, 4 champion.
    /// The Elite Eight is a half step (C4 part 2, #304), so a Sweet 16 goal reached with an Elite Eight run counts as more
    /// than met without making a 1-seed's early exit any harsher than before.
    /// </summary>
    public static double CollegeStep(SeasonGoal g) => g switch
    {
        SeasonGoal.Title => 4,
        SeasonGoal.Finals => 3,
        SeasonGoal.ConferenceFinals => 2.5,
        SeasonGoal.SecondRound => 2,
        SeasonGoal.Playoffs or SeasonGoal.PlayIn => 1,
        _ => 0,
    };

    /// <summary>How far a program got: champion, Final Four, Elite Eight, Sweet 16, in the field, or not.</summary>
    public static SeasonGoal Achieved(College.CollegeWorld cw, int teamId) => Achieved(cw.MadnessReached(teamId));

    /// <summary>The same for a round on <see cref="College.CollegeWorld.MadnessReached"/>'s scale (run 360: the March page's "what this run is worth").</summary>
    public static SeasonGoal Achieved(int madnessReached) => madnessReached switch
    {
        7 => SeasonGoal.Title,
        >= 5 => SeasonGoal.Finals,
        4 => SeasonGoal.ConferenceFinals,
        >= 3 => SeasonGoal.SecondRound,
        >= 1 => SeasonGoal.Playoffs,
        _ => SeasonGoal.Develop,
    };

    public static string Describe(Demand d) => d switch
    {
        Demand.StayUnderTax => "Keep wages within the budget",
        Demand.PlayYoungsters => "Give the young players real minutes",
        _ => "Make the playoffs, whatever it takes",
    };

    /// <summary>The demand in this season's words (H583: with the wages the season opened on, while they are over the budget).</summary>
    public static string Describe(Demand d, Expectations e, Team team) =>
        d == Demand.StayUnderTax && e.WagesSigned is { } signed && signed > team.Money.WageBudget * 1.01 ? $"Keep wages to the {Budgets.Money(signed)} already signed" : Describe(d);

    /// <summary>
    /// Season expectations (decision #72, "both"): a goal from the squad and the payroll, plus the owner's own demands.
    /// </summary>
    public static Expectations SetExpectations(League league, Team team, int season) => SetExpectations(LeagueContext.Nabl(league), team, season);

    /// <summary>
    /// Next season's goal, reasonably (critic review, Nov 10): a newly promoted club aims to stay up; otherwise the
    /// goal from the squad moves at most one step from last season's, up or down, and the win target at most 8 (of 82) either way.
    /// A 3rd-place finish no longer turns "reach the final" into "win the title" overnight.
    /// </summary>
    public static Expectations NextExpectations(LeagueContext ctx, Team team, int season, Expectations? previous, string leagueKey, int level, int previousLevel,
        bool promotionPlayoff = false, bool topLeagueDrops = true, bool tier2Playoff = false, bool justDown = false)
    {
        var e = NextExpectationsCore(ctx, team, season, previous, leagueKey, level, previousLevel);
        // H427 (run 374): a coach hired by a club that has just gone down inherits its owner's aim; the relegated club's caps come first.
        if (justDown && previous == null) CapRelegated(e, ctx);
        // Run 339 (H343, Danny's #7): in the pyramid the owner of a club that just went down wants it back up, or near the top.
        // The Aces in the G League and Yonkers in tier 5 were set "make the playoffs (around 31 wins)" like anyone else.
        if ((justDown && previous == null || JustRelegated(previous, team, leagueKey, level, previousLevel)) && ctx.PyramidLevel is >= 2 and <= 5) BounceBack(e, ctx, team, tier2Playoff);
        // H205 (run 203): a new college coach (no previous season here) is asked for a deep run, not the title. North
        // Carolina's AD asked a first-year coach to win it all, then gave him a final warning after 23-11 and a bid.
        if (ctx.IsCollege && previous == null && e.Goal == SeasonGoal.Title) e.Goal = SeasonGoal.Finals;
        // K7 (run 115): a club the board expects to finish last in a division that sends its last club down is set to stay up,
        // and told what that takes. The Kings (12-70) were set "develop the squad, around 22 wins" and went down without the
        // stake ever being named.
        // The stake replaces the ladder's one-step rules on purpose: a club that sold its squad is told the truth this summer,
        // and next summer's goal starts again from "develop" (review of #179). A top league with no tier below drops nobody.
        if ((!ctx.IsNabl || topLeagueDrops) && AtRisk(ctx, team))
        {
            bool promoted = e.Survive;
            e.Survive = true;
            e.PromoteNote = null;   // run 339: projected last again, the owner's first worry is staying up
            e.Goal = SeasonGoal.Develop;
            e.Demands.Remove(Demand.MakePlayoffs);
            // Review of #179: an ambitious owner's playoff-level target (43 of 82) doesn't belong to a survival goal.
            e.TargetWins = Math.Min(e.TargetWins, (int)Math.Round(ctx.SeasonGames * 0.4));
            string div = $"the {team.Division} division";
            e.SurviveNote = (promoted ? "newly promoted: " : "")
                + (ctx.IsNabl && promotionPlayoff ? $"finish above last in {div}, or win the promotion playoff to keep your place" : $"finish above last in {div}");
        }
        // K99 (run 554): in tier 2 the division winners play the promotion playoff instead of the league's own, so "win the championship"
        // and "reach the Finals" could only be met by not finishing first: Maine, 36-14 and first, read "disappointed". The best squads are
        // asked to go up instead; the win target stays as it was.
        if (tier2Playoff && ctx.PyramidLevel == 2 && ctx.DivisionFormat && e is { Survive: false, PromoteNote: null, Goal: >= SeasonGoal.Finals })
        {
            e.Goal = SeasonGoal.SecondRound;
            e.PromoteNote = $"win the {team.Division} division, then the promotion playoff, and go up to the {Names.Brand.Top}";
            e.Demands.Remove(Demand.MakePlayoffs);
        }
        MarkWages(e, ctx, team);
        return e;
    }

    /// <summary>H583 (run 564): a budget cut under the wages already signed can't be kept on day one, so the demand is judged against
    /// those. Read when the season's squad stands: a coach hired in the summer has it read again as his season opens, because the
    /// payroll of the summer still holds the deals that are running out.</summary>
    public static void MarkWages(Expectations e, LeagueContext ctx, Team team)
    {
        long signed = ContractMarket.Payroll(team);
        e.WagesSigned = e.Demands.Contains(Demand.StayUnderTax) && ctx.Finance is not { OpenMarket: false } && team.Money.Ready && signed > team.Money.WageBudget * 1.01
            ? (long)Math.Ceiling(signed / 100_000.0) * 100_000 : null;
    }

    /// <summary>H639 (run 462): the goal's win count in words. A "stay up" goal is met by the table (the place above last), not
    /// by a win count, so its number is the owner's hope, not what it takes (Memphis BC won 28 against "takes about 25" and went down).</summary>
    public static string TargetClause(Expectations e, string reckoner, string wins = "wins") =>
        e.Survive ? $"{reckoner} hopes for about {e.TargetWins} {wins}, but only the table decides"
        : $"{reckoner} reckons that takes about {e.TargetWins} {wins}";

    /// <summary>What "stay up" means for a club set to survive (K7): its own note, or the promoted club's general aim.</summary>
    public static string SurviveText(Expectations e) => e.SurviveNote ?? "newly promoted, avoid the relegation places";

    /// <summary>
    /// H653 (run 486): the goal in a few words, for a card's headline ("Stay up", "Go straight back up", "Push for promotion",
    /// "Make the playoffs"); the whole <see cref="GoalText"/> goes under it as body text.
    /// </summary>
    public static string GoalHeadline(Expectations e, LeagueContext ctx) =>
        e.Survive ? "Stay up"
        : e.PromoteNote is { } p ? p.Contains("straight back up", StringComparison.Ordinal) ? "Go straight back up" : p.Contains("promotion", StringComparison.Ordinal) ? "Push for promotion" : Upper(p)
        : e.March is { } march && e.Goal == SeasonGoal.Playoffs ? Upper(MarchText(march))
        : Upper(Describe(e.Goal, ctx)) is var d && d.IndexOf(':') is > 0 and var i ? d[..i] : Upper(Describe(e.Goal, ctx));

    /// <summary>
    /// Run 339: the season goal in a sentence, lower case ("stay up: finish above last in …", "win the Atlantic division and go
    /// straight back up", "make the playoffs"). One function, so the review, the welcome, the Board page and the assistant agree (H392).
    /// </summary>
    public static string GoalText(Expectations e, LeagueContext ctx) =>
        e.Survive ? StayUpText(SurviveText(e)) : e.PromoteNote ?? (e.March is { } march && e.Goal == SeasonGoal.Playoffs ? MarchText(march) : LowerFirst(Describe(e.Goal, ctx)));

    /// <summary>K91 (run 569): the college goals between "make March Madness" and "reach the Sweet 16".</summary>
    public static string MarchText(MarchStep step) => step == MarchStep.WinAGame ? "win a game in March Madness" : "return to March Madness";

    /// <summary>H621 (run 452): "stay up as a newly promoted club: finish above last …", not "stay up: newly promoted: finish …"
    /// (three colons in one goal). Works on older saves' notes, which keep the "newly promoted: " prefix.</summary>
    internal static string StayUpText(string survive)
    {
        foreach (var prefix in new[] { "newly promoted: ", "newly promoted, " })
            if (survive.StartsWith(prefix, StringComparison.Ordinal))
                return "stay up as a newly promoted club: " + survive[prefix.Length..];
        return "stay up: " + survive;
    }

    /// <summary>Run 339: a relegated club's owner goes for promotion when the squad projects first in its new division or he is at
    /// least this ambitious (of 20); otherwise a top finish.</summary>
    public const int BounceBackAmbition = 12;

    /// <summary>H385 (run 374): the most a season saved by the promotion playoff lifts the owner's confidence.</summary>
    public const double SavedByPlayoffRise = 2;

    /// <summary>Run 339: the share of the season a bounce-back target asks for: promotion about 62% (a division winner's record in
    /// the pyramid; only when the squad projects first), a top finish half the games.</summary>
    public const double PromotionShare = 0.62, TopFinishShare = 0.5;

    /// <summary>
    /// Run 339 (H343): the relegated club's goal for its first season in the tier below: promotion or a top finish (Danny's #7),
    /// with the words for it. Only the division's best squad is asked for a promotion-level win target.
    /// </summary>
    internal static void BounceBack(Expectations e, LeagueContext ctx, Team team, bool tier2Playoff)
    {
        e.Survive = false; e.SurviveNote = null;
        bool divisions = ctx.DivisionFormat;
        var div = divisions ? ctx.Teams.Where(t => t.Conference == team.Conference && t.Division == team.Division).ToList() : ctx.Teams.ToList();
        if (!div.Contains(team)) div.Add(team);
        int place = 1 + div.Count(t => t != team && ProjectedRank(ctx, t) < ProjectedRank(ctx, team));
        bool promotion = place == 1 || team.Owner.Ambition >= BounceBackAmbition;
        string where = divisions ? $"the {team.Division} division" : "the league";
        // Tier 2's division winners go up only through the promotion playoff against the top league's last (run 102).
        bool playoff = ctx.PyramidLevel == 2 && tier2Playoff;
        if (promotion)
        {
            e.Goal = SeasonGoal.SecondRound;
            // Review of PR #414: the full promotion target only for the division's best squad; an ambitious owner's promotion goal
            // keeps the relegated club's capped target (the protected rebuild season comes once per job).
            if (place == 1) e.TargetWins = Math.Max(e.TargetWins, (int)Math.Round(ctx.SeasonGames * PromotionShare));
            e.PromoteNote = playoff ? $"win {where}, then the promotion playoff, to go straight back up" : $"win {where} and go straight back up";
        }
        else
        {
            e.Goal = SeasonGoal.Playoffs;
            e.TargetWins = Math.Max(e.TargetWins, (int)Math.Round(ctx.SeasonGames * TopFinishShare));
            e.PromoteNote = divisions ? $"finish in {where}'s top two and push for promotion" : "finish in the top half and push for promotion";
        }
        e.TargetWins = Math.Min(e.TargetWins, (int)Math.Round(ctx.SeasonGames * 0.75));
        e.Demands.Remove(Demand.MakePlayoffs);
    }

    /// <summary>
    /// K7 (run 115): does this league send the last club in each division down? The top league in the division format (to tier 2,
    /// directly or through the promotion playoff) and the national tiers 2-4; nobody goes down from tier 5, college or abroad.
    /// </summary>
    public static bool Relegates(LeagueContext ctx) => ctx.DivisionFormat && (ctx.IsNabl || ctx.PyramidLevel is >= 2 and <= 4);

    /// <summary>
    /// K7 (run 115): projected last in its division (squad and payroll, <see cref="ProjectedRank(LeagueContext, Team)"/>) in a
    /// league that relegates the last club in each division.
    /// </summary>
    public static bool AtRisk(LeagueContext ctx, Team team)
    {
        if (!Relegates(ctx)) return false;
        var div = ctx.Teams.Where(t => t.Conference == team.Conference && t.Division == team.Division).ToList();
        if (div.Count < 2 || !div.Contains(team)) return false;
        return div.OrderBy(t => ProjectedRank(ctx, t)).Last() == team;
    }

    /// <summary>Run 339: the club moved down a level since last season's goal (the same test as <see cref="NextExpectationsCore"/>'s).</summary>
    private static bool JustRelegated(Expectations? previous, Team team, string leagueKey, int level, int previousLevel) =>
        previous != null && previous.TeamId == team.Id && previous.League != leagueKey && level > 0 && previousLevel > 0 && level > previousLevel;

    /// <summary>A relegated club's first season down: at most the playoffs and half its games, before any bounce-back goal.</summary>
    private static void CapRelegated(Expectations e, LeagueContext ctx)
    {
        if ((int)e.Goal > (int)SeasonGoal.Playoffs) e.Goal = SeasonGoal.Playoffs;
        e.TargetWins = Math.Min(e.TargetWins, (int)Math.Round(ctx.SeasonGames * 0.5));
    }

    private static Expectations NextExpectationsCore(LeagueContext ctx, Team team, int season, Expectations? previous, string leagueKey, int level, int previousLevel)
    {
        var e = SetExpectations(ctx, team, season);
        e.TeamId = team.Id; e.League = leagueKey;
        var rankGoal = e.Goal;   // K91 (run 569): before last season moves it
        if (previous == null || previous.TeamId != team.Id) return e;
        bool promoted = previous.League != leagueKey && level > 0 && previousLevel > 0 && level < previousLevel;
        if (promoted)
        {
            e.Survive = true;
            e.Goal = SeasonGoal.Develop;
            e.TargetWins = (int)Math.Round(ctx.SeasonGames * 0.4);
            e.Demands.Remove(Demand.MakePlayoffs);
            return e;
        }
        // Relegated: a rebuild year. The squad may look strong for the tier below, but it just won a fraction of its games
        // (critic review #5: an 11-71 club was set "reach the Finals" in tier 2 and sacked at 17-29).
        bool relegated = previous.League != leagueKey && level > 0 && previousLevel > 0 && level > previousLevel;
        if (relegated)
        {
            CapRelegated(e, ctx);
            return e;
        }
        if (previous.League != leagueKey) return e;
        // H70 (run 114): the league's own ladder. College's Elite Eight and the division format's third place were off the old
        // list, so a goal on them skipped the one-step rules.
        var steps = Ladder(ctx);
        // A result off the ladder (an overseas conference final) counts as the step below it.
        int Idx(SeasonGoal g) { int i = steps.IndexOf(g); return i >= 0 ? i : steps.FindLastIndex(x => x < g); }
        int prevIdx = Idx(previous.Survive ? SeasonGoal.Develop : previous.Goal), idx = Idx(e.Goal);
        if (prevIdx >= 0 && idx > prevIdx + 1) e.Goal = steps[prevIdx + 1];
        // A goal that was missed isn't raised (critic review #4: Japan's goal climbed to "reach the Finals" after a 5th-place
        // finish). The board asks for the same again, or one step past what the club really managed.
        if (previous.Achieved is { } got && !previous.Survive && (int)got < (int)previous.Goal)
        {
            int cap = Math.Max(Idx(got) + 1, 0);
            var capGoal = steps[Math.Min(Math.Min(cap, prevIdx < 0 ? cap : prevIdx), steps.Count - 1)];
            if ((int)e.Goal > (int)capGoal) e.Goal = capGoal;
            if (previous.TargetWins > 0) e.TargetWins = Math.Min(e.TargetWins, previous.TargetWins);
        }
        // ...and a goal that was met isn't cut far below what the club just did (a 64-18 team was set "make the play-in").
        else if (previous.Achieved is { } done && !previous.Survive && Idx(done) > 0)
        {
            // A result off the ladder already maps to the step below it, which is the floor.
            var floor = steps[Math.Max(0, steps.Contains(done) ? Idx(done) - 1 : Idx(done))];
            if ((int)e.Goal < (int)floor) e.Goal = floor;
        }
        // Symmetry (critic review #6, decision #152): a goal falls at most one step a season, as it rises at most one.
        // Milwaukee went 48-34 against "make the playoffs, about 49 wins" and was then set "develop, about 31 wins".
        int nowIdx = Idx(e.Goal);
        if (prevIdx > 0 && nowIdx >= 0 && nowIdx < prevIdx - 1) e.Goal = steps[prevIdx - 1];
        int maxStep = (int)Math.Round(8 * ctx.SeasonGames / 82.0);
        if (previous.TargetWins > 0 && e.TargetWins > previous.TargetWins + maxStep) e.TargetWins = previous.TargetWins + maxStep;
        if (previous.TargetWins > 0 && e.TargetWins < previous.TargetWins - maxStep) e.TargetWins = previous.TargetWins - maxStep;
        // H70: after a goal met or a target beaten, the target falls by at most 3 (of 82). The Spurs' fell after a title, and
        // a patient owner's went 58 → 50 → 42 while the team won 64 and 61.
        int metDrop = (int)Math.Round(3 * ctx.SeasonGames / 82.0);
        bool goalMet = previous.Achieved is { } met && (ctx.IsCollege ? CollegeStep(met) >= CollegeStep(previous.Goal) : (int)met >= (int)previous.Goal);
        bool beatTarget = previous.Wins is { } won && won >= previous.TargetWins;
        if (previous.TargetWins > 0 && !previous.Survive && (goalMet || beatTarget)
            && e.TargetWins < previous.TargetWins - metDrop)
            e.TargetWins = previous.TargetWins - metDrop;
        // H70 (run 123): next season's target is set at the review, before the summer's moves, so the club still has the core
        // that won. It doesn't fall more than 3 (of 82) below the wins it just managed, nor rises past the old target this way
        // (a patient owner asked a 56-26 team for "around 49 wins").
        if (previous.Wins is { } lastWins && previous.TargetWins > 0 && !previous.Survive)
        {
            int floorWins = Math.Min(previous.TargetWins, lastWins - metDrop);
            if (e.TargetWins < floorWins) e.TargetWins = floorWins;
        }
        // H70 (run 117): a contender that keeps winning 60 (of 82) isn't asked for less as its squad ages. The Spurs won 69, 64
        // and 61, reached the conference finals each year, and were set Finals → conference finals → win a round.
        // A goal it met at that pace rises a step; the target never falls.
        if (previous.Wins is { } bigWins && !previous.Survive && bigWins >= ContenderShare * ctx.SeasonGames && previous.Goal > SeasonGoal.Develop)
        {
            int pi = Idx(previous.Goal);
            bool met60 = previous.Achieved is { } a60 && (ctx.IsCollege ? CollegeStep(a60) >= CollegeStep(previous.Goal) : (int)a60 >= (int)previous.Goal);
            var floorGoal = pi >= 0 && met60 ? steps[Math.Min(pi + 1, steps.Count - 1)] : previous.Goal;
            if ((int)e.Goal < (int)floorGoal) e.Goal = floorGoal;
            if (e.TargetWins < previous.TargetWins) e.TargetWins = previous.TargetWins;
        }
        // H376 (run 446): a target follows what the squad just did. Grant's Boston went 41-41 against 49 and reached the
        // conference finals (goal beaten), so the next target took the full 8-win step to 57; Phoenix's ran 41 → 49 → 57 over
        // seasons of 35–41 wins. A target that was missed isn't raised, whatever the playoffs did, and no target runs more
        // than TargetRiseOverWins (of 82) past the wins the club just managed. College keeps its own rule below.
        if (!ctx.IsCollege && previous.Wins is { } justWon && previous.TargetWins > 0 && !previous.Survive)
        {
            if (justWon < previous.TargetWins && e.TargetWins > previous.TargetWins) e.TargetWins = previous.TargetWins;
            int rise = (int)Math.Round(TargetRiseOverWins * ctx.SeasonGames / 82.0);
            // H741 (run 540): after a season far past its target with the goal met, the next one starts from what the team did, not
            // from the old goal. Phoenix went 62-20 and was asked for "top three in the division", then "the playoffs" after 57-25.
            int past = (int)Math.Round(FarPastWins * ctx.SeasonGames / 82.0);
            if (goalMet && justWon >= previous.TargetWins + past)
            {
                var from = justWon >= RoundShare * ctx.SeasonGames ? SeasonGoal.SecondRound : justWon >= PlayoffShare * ctx.SeasonGames ? SeasonGoal.Playoffs : SeasonGoal.Develop;
                if (e.Goal < from) e.Goal = from;
                if (e.TargetWins < justWon - past) e.TargetWins = justWon - past;
            }
            int asked = e.TargetWins;
            if (e.TargetWins > justWon + rise) e.TargetWins = justWon + rise;
            // H624 (run 450): when the cap takes off more than a season's rise, the place the goal names would take far more
            // wins than the target asks (Anchorage, 6-56, was set "top three in the division … about 11 wins"); the goal
            // follows the target: show progress.
            // H633 (run 456): any real cut (PlaceCutWins of 82), not only one past a season's rise; a one-win trim of a near miss keeps its goal (review). Altiri Chiba (17-43) was set "make the playoffs (that
            // takes about 21 wins)" and Anchorage (11-51) "top three in the division (about 16 wins)": the place takes far more.
            if ((!goalMet || previous.Goal == SeasonGoal.Develop) && asked - e.TargetWins >= Math.Max(2, (int)Math.Round(PlaceCutWins * ctx.SeasonGames / 82.0)) && e.Goal > SeasonGoal.Develop && steps.Contains(SeasonGoal.Develop))   // review: never after a place goal met (the finder: 11-51 met "progress", then "top three, about 16 wins")
            {
                // H770 (run 540): one of the league's three best squads, asked for a winning record, is asked for the playoffs: the
                // Spurs, first of 32 on paper, were told to "show progress (about 48 wins)" after one 42-40 season.
                e.Goal = e.TargetWins >= PlayoffShare * ctx.SeasonGames && ProjectedRank(ctx, team) <= 3 ? SeasonGoal.Playoffs : SeasonGoal.Develop;
                e.PromoteNote = null;
                if (e.Goal == SeasonGoal.Develop) e.Demands.Remove(Demand.MakePlayoffs);
            }
        }
        // H806 (run 544): "show progress" is the lowest step, so no place reached falls short of it and the rule on missed goals above
        // never saw it fail. George Mason went 15-16, 15-17 and 14-18, read "the program went backwards", and was asked for March
        // Madness. A season the review found short of progress (in college, or with no verdict kept, also one short of the wins it named) is followed by the same goal, at no more wins than the target just missed.
        // H814 (run 546): the pros too. BC Jonava, 10-26 and last of ten, "just short of the 12-win target", were asked for the playoffs.
        // A pro club whose squad is now one of its league's three best is still asked for more (H770).
        bool shortOfProgress = (ctx.IsCollege || ProjectedRank(ctx, team) > 3) && previous is { Goal: SeasonGoal.Develop, Survive: false, Achieved: SeasonGoal.Develop } && (previous.Met == false
            || previous.Wins < previous.TargetWins && (ctx.IsCollege || previous.Met == null));   // a pro hired mid-season is judged on his own games
        if (shortOfProgress && e.Goal > SeasonGoal.Develop)
        {
            e.Goal = SeasonGoal.Develop;
            e.PromoteNote = null;
            e.Demands.Remove(Demand.MakePlayoffs);
        }
        if (ctx.IsCollege) StepUpAfterMarch(e, ctx, previous, rankGoal);
        // H189 (run 182): a "build the program" target starts from the season just played. Virginia Tech went 14-16 and was
        // asked for 20; Providence 14-15 and 20 again, and was sacked short of it. Progress is last season's regular-season
        // wins and a few more, never below a .400 season nor above what the program's rank would ask.
        if (ctx.IsCollege && e.Goal == SeasonGoal.Develop && !e.Survive && previous.Wins is { } lastRegular)
            e.TargetWins = Math.Min(e.TargetWins, Math.Max(lastRegular + CollegeProgressWins, (int)Math.Round(ctx.SeasonGames * 0.4)));
        if (shortOfProgress && previous.TargetWins > 0) e.TargetWins = Math.Min(e.TargetWins, previous.TargetWins);
        return e;
    }

    /// <summary>
    /// K91 (run 569): a bid raises what the AD asks. Drake went to March Madness three times in four years and was told to "build the
    /// program and show progress" every October. After a bid (the First Four counts) the goal is to be back, and once the goal has been
    /// March itself, to win a game there; the Sweet 16 comes after that, unless the program's rank asks for it anyway
    /// (<paramref name="rankGoal"/>). A year without a bid takes "win a game" back to "return" after a .500 season, else to what the
    /// rank asks. A bid stolen in the conference tournament after a losing regular season asks for nothing more. A run to the Sweet 16
    /// or a higher goal stands.
    /// </summary>
    private static void StepUpAfterMarch(Expectations e, LeagueContext ctx, Expectations previous, SeasonGoal rankGoal)
    {
        if (e.Survive || previous.Achieved is not { } got) return;
        bool wonThere = previous is { March: MarchStep.WinAGame, Met: true };
        // The contender's rule raises a goal at 22 wins of 30, and reads a bid as "win a game" met: it waits for the step between.
        if (e.Goal > SeasonGoal.Playoffs && previous.Goal == SeasonGoal.Playoffs && got <= SeasonGoal.Playoffs
            && (previous.March == MarchStep.WinAGame ? !wonThere : rankGoal <= SeasonGoal.Playoffs))
            e.Goal = SeasonGoal.Playoffs;
        bool bid = got >= SeasonGoal.Playoffs || previous.InField == true, winning = previous.Wins >= ctx.SeasonGames / 2.0;
        MarchStep? step = bid && winning ? previous.Goal >= SeasonGoal.Playoffs ? MarchStep.WinAGame : MarchStep.Return
            : bid ? previous.March
            : winning && (previous.March == MarchStep.WinAGame || previous.Stretch == true && e.Goal == SeasonGoal.Playoffs) ? MarchStep.Return : null;
        // A losing year ends a goal raised past the rank, however high it had climbed.
        if (step == null && !winning && previous.Stretch == true && e.Goal == SeasonGoal.Playoffs) e.Goal = rankGoal;
        if (step != null && e.Goal <= SeasonGoal.Playoffs)
        {
            // The win target stays the rank's. With a higher one the coach of `college-mid` 77 was let go two years after the program's
            // first bid (12-18, then 10-20), and kept without it.
            e.Goal = SeasonGoal.Playoffs;
            e.March = step;
        }
        if (rankGoal < SeasonGoal.Playoffs && e.Goal >= SeasonGoal.Playoffs) e.Stretch = true;
    }

    /// <summary>K91 (run 569): the most confidence the review takes for missing a <see cref="Expectations.Stretch"/> goal, as for a
    /// "build the program" season without progress: success mustn't cost a coach more than none.</summary>
    public const double StretchMissCost = 8;

    /// <summary>H741 (run 540): the wins (of 82) past a target that make a season "far past" it, and the most the next target may
    /// fall short of such a season.</summary>
    public const int FarPastWins = 12;
    /// <summary>Run 540: the shares of a season's games won that go with a playoff place and with winning a round.</summary>
    public const double PlayoffShare = 0.52, RoundShare = 0.67;

    /// <summary>
    /// H784 (run 540): the goal of a coach hired with the season under way is one the table still allows. Maccabi Rishon LeZion,
    /// 2-9 and last, asked a new coach to "make the playoffs (14 wins)". When the target needs clearly more from the games left
    /// than it asked of the season, the goal goes no higher than the record the owner's own pace would still reach. He is judged
    /// on his own games at the target's rate (<see cref="JudgedRecord"/>), so <see cref="Expectations.TargetWins"/> stays a
    /// whole season's number, and "show progress" asks for at most <see cref="LateProgressShare"/>.
    /// Run 548: what the club has shown counts too. Juventus Utena, 4-17 and tenth of ten, still asked for the playoffs because 9
    /// of the last 15 was a rate a good team can manage. The goal also gives way when the games left ask for much more than the
    /// season so far promises (<see cref="LateLeap"/>), or when the club sits at the foot of the table behind its own pace.
    /// </summary>
    /// <param name="foot">The club is among the last in its league (<see cref="AtTheFoot"/>).</param>
    public static void FitToTable(Expectations e, LeagueContext ctx, int wins, int losses, bool foot = false)
    {
        double full = Math.Max(1, ctx.SeasonGames), played = wins + losses, left = Math.Max(0, full - played), pace = e.TargetWins / full;
        if (played == 0 || left == 0 || e.Survive || wins >= e.TargetWins) return;
        // The rate the season so far promises: a few games say little, so it starts at the owner's own pace.
        double shown = (wins + pace * ShownGames) / (played + ShownGames), need = (e.TargetWins - wins) / left;
        bool outOfReach = e.TargetWins - wins > Math.Max(LateRunShare, pace + 0.1) * left;
        if (!outOfReach && need - shown <= LateLeap && !(foot && played >= FootGames && wins <= pace * played - 0.5)) return;
        double reach = (wins + Math.Min(outOfReach ? pace : (pace + shown) / 2, LateRunShare) * left) / full;
        var most = reach >= RoundShare ? SeasonGoal.SecondRound : reach >= PlayoffShare ? SeasonGoal.Playoffs : SeasonGoal.Develop;
        if (e.Goal <= most) return;
        e.Goal = most; e.PromoteNote = null;
        if (most != SeasonGoal.Develop) return;
        e.Demands.Remove(Demand.MakePlayoffs);
        e.TargetWins = Math.Min(e.TargetWins, (int)Math.Round(LateProgressShare * full));
    }

    /// <summary>H784 (run 548): how far the win rate still needed may lie above the one the club has shown; the games that "shown" is
    /// weighed against; and the games played before a place at the foot of the table says anything.</summary>
    public const double LateLeap = 0.22;
    public const int ShownGames = 10, FootGames = 8;

    /// <summary>H784 (run 548): is the club among the last of its league, one in six and at least two?</summary>
    public static bool AtTheFoot(IEnumerable<(int TeamId, int Wins, int Losses)> table, int teamId)
    {
        var rows = table.ToList();
        double Pct((int TeamId, int Wins, int Losses) r) => r.Wins + r.Losses == 0 ? 0.5 : r.Wins / (double)(r.Wins + r.Losses);
        if (rows.All(r => r.TeamId != teamId)) return false;
        double mine = Pct(rows.First(r => r.TeamId == teamId));
        int last = Math.Max(2, rows.Count / 6);
        // A big group level on record isn't the foot: with one club at 0-8, five at 4-4 aren't all "among the last".
        return rows.Count(r => Pct(r) < mine) < last && rows.Count(r => r.TeamId != teamId && Pct(r) <= mine) <= last && rows.Any(r => Pct(r) > mine);
    }

    /// <summary>H784 (run 540): a target that needs this share of the games left or less always stands, and the win rate a coach
    /// hired mid-season is asked for when only progress is left.</summary>
    public const double LateRunShare = 0.65, LateProgressShare = 0.42;

    /// <summary>H784 (run 540): a mid-season hire's target in words: a rate over the games he has, not a total the club can't reach.</summary>
    public static string OwnGamesClause(Expectations e, LeagueContext ctx, int wins, int losses)
    {
        int left = Math.Max(0, ctx.SeasonGames - wins - losses);
        // Run 552 (H631): hired once the regular season is played, he has only the playoffs ahead of him.
        if (left == 0) return "the regular season was played before you came, so its record isn't yours; only the playoffs are ahead";
        return $"about {TargetPace(e.TargetWins, left, ctx)} over the {left} {(left == 1 ? "game" : "games")} left, "
            + $"the pace of a {e.TargetWins}-win season; you're judged on your own games" + (e.Survive ? ", but only the table decides who stays up" : "");
    }

    /// <summary>H633 (run 456): a cut (of 82) this big or bigger turns a place goal into "show progress".</summary>
    public const int PlaceCutWins = 3;

    /// <summary>H376 (run 446): the most (of 82) a pro target asks past the wins the club just managed.</summary>
    public const int TargetRiseOverWins = 6;

    /// <summary>H189 (run 182): the wins past last season that a "build the program" target asks for.</summary>
    public const int CollegeProgressWins = 3;

    /// <summary>K7 (run 115): the least a relegation costs in board confidence, and in a season the board had protected.</summary>
    public const double RelegationCost = 20, RelegationProtectedCost = 30;
    /// <summary>H639 (run 462): the weekly mood's cost of sitting in the relegation place under a "stay up" goal (on top of
    /// losing whatever the win pace was earning).</summary>
    public const double StayUpPlaceCost = 12;
    /// <summary>H372 (run 340): what a continental title (the EuroLeague) adds to the season review's confidence, and to the
    /// coach's reputation before the league weight (a domestic title adds 10).</summary>
    public const double ContinentalCredit = 8, ContinentalReputation = 6;

    /// <summary>H482 (run 372): what a continental run to the last four adds to the review, the most the season then costs, and the
    /// confidence it leaves a coach at least.</summary>
    public const double DeepRunCredit = 4, DeepRunFloor = 30;
    /// <summary>H483 (run 372): a season begun at this confidence or more ends in a warning before a sacking.</summary>
    public const double TrustedLine = 80;

    /// <summary>H70 (run 117): the win share (60 of 82) at which a club is a contender whose goal doesn't fall.</summary>
    public const double ContenderShare = 60 / 82.0;

    /// <summary>H70 (run 117): below this board confidence the verdict never says "delighted" or "satisfied".</summary>
    public const double ContentLine = 40;

    /// <summary>H137 (run 138): the most AD confidence a losing college regular season ends on (below "Secure").</summary>
    public const double LosingCap = 69;

    /// <summary>H346 (run 375): the least confidence a title leaves ("Secure").</summary>
    public const double TitleFloor = 70;
    /// <summary>H920 (run 568): the least a title, and a promotion, lift confidence above where the season began (up to 100).</summary>
    public const double TitleLift = 8, PromotionLift = 5;
    /// <summary>H582 (run 432): the least a pro coach's first season that reached the conference finals (winning record) leaves.</summary>
    public const double FirstSeasonRunFloor = 30;
    /// <summary>H324 (run 375): the most confidence a "disappointed" or "expected more" review ends on (Florida's AD was "disappointed" at 100/100).</summary>
    public const double DisappointedCap = 85;

    /// <summary>Owner patience at or above which the goal is set a step lower (H70).</summary>
    public const int PatientOwner = 15;
    /// <summary>K40 (run 203): the most a college AD's confidence rises over one season.</summary>
    public const double YearRiseCap = 20;
    /// <summary>H629 (run 452): a pro or overseas owner's extra rise per win (of 82) past the target, on top of <see cref="YearRiseCap"/>
    /// (a 66-16 season against 35 may lift 27 to about 73; a 29-31 season five past its target only about 30).</summary>
    public const double ProRisePerWin = 1.5;

    /// <summary>H629 (run 452): the most confidence a season may end on, from where it began. College: <see cref="YearRiseCap"/>
    /// (K40). Pros and abroad: that plus <see cref="ProRisePerWin"/> per win past the target.</summary>
    public static double RiseCeiling(double seasonStart, double winsPastTarget, bool college) =>
        seasonStart + YearRiseCap + (college ? 0 : ProRisePerWin * Math.Max(0, winsPastTarget));

    /// <summary>H205 (run 203): the most a college coach's first season at .500 or better costs the AD's confidence.</summary>
    public const double FirstSeasonDropCap = 20;
    /// <summary>H238 (run 236): below this confidence a second relegation, in the rebuild season after the first, is a sacking
    /// however patient the owner (a final warning is given at 25 or under).</summary>
    public const double DownAgainSackLine = 30;

    /// <summary>H205: the wins (with a tournament bid) that keep a first-year college coach off a final warning.</summary>
    public const int FirstSeasonSafeWins = 20;
    /// <summary>H205: the confidence such a first season never falls below (above the final-warning line of 25).</summary>
    public const double FirstSeasonSafeFloor = 40;

    /// <summary>H179 (run 172): the college rank down to which an ambitious AD asks for the tournament; below it, progress.</summary>
    public const int AmbitiousReach = 120;
    /// <summary>H179: the extra wins an ambitious AD asks of a program below <see cref="AmbitiousReach"/>.</summary>
    public const int AmbitiousExtraWins = 3;

    /// <summary>The goals a league's season can end on, lowest first (the ladder goals move along).</summary>
    public static List<SeasonGoal> Ladder(LeagueContext ctx) =>
        ctx.IsNabl ? Enum.GetValues<SeasonGoal>().ToList()
        : ctx.IsCollege ? new List<SeasonGoal> { SeasonGoal.Develop, SeasonGoal.Playoffs, SeasonGoal.SecondRound, SeasonGoal.ConferenceFinals, SeasonGoal.Finals, SeasonGoal.Title }
        : ctx.DivisionFormat ? new List<SeasonGoal> { SeasonGoal.Develop, SeasonGoal.PlayIn, SeasonGoal.Playoffs, SeasonGoal.SecondRound, SeasonGoal.Finals, SeasonGoal.Title }
        : new List<SeasonGoal> { SeasonGoal.Develop, SeasonGoal.Playoffs, SeasonGoal.SecondRound, SeasonGoal.Finals, SeasonGoal.Title };

    /// <summary>One step down the league's ladder (Develop stays Develop).</summary>
    public static SeasonGoal StepDown(SeasonGoal g, LeagueContext ctx)
    {
        var steps = Ladder(ctx);
        int i = steps.IndexOf(g);
        if (i < 0) i = steps.FindLastIndex(x => x < g) + 1; // a goal not on this ladder sits just above the step below it
        return steps[Math.Max(0, i - 1)];
    }

    /// <summary>
    /// CS2 (run 126): where the athletic director ranks a program: this year's squad and the program's prestige (its standing over
    /// years) count equally, and the programs are ranked on the sum, so the country still has one favourite. The squad alone
    /// churns with every class, so Clemson's goal flipped between "build the program" and "make March Madness" each spring.
    /// Without prestige (older contexts) it is the squad's rank.
    /// </summary>
    public static int CollegeRank(LeagueContext ctx, Team team, int squadRank)
    {
        if (ctx.ProgramPrestige is not { } pr || !pr.ContainsKey(team.Id)) return squadRank;
        double Squad(Team t) => t.Roster.OrderByDescending(p => p.CurrentAbility).Take(9).Select(p => (double)p.CurrentAbility).DefaultIfEmpty(0).Average();
        var squadOrder = ctx.Teams.OrderByDescending(Squad).ThenBy(t => t.Id).Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i + 1);
        var prestigeOrder = ctx.Teams.OrderByDescending(t => pr.GetValueOrDefault(t.Id, 0)).ThenBy(t => t.Id).Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i + 1);
        int Sum(Team t) => squadOrder[t.Id] + prestigeOrder[t.Id];
        int mine = Sum(team);
        // Ties go to the better squad.
        return 1 + ctx.Teams.Count(t => t.Id != team.Id && (Sum(t) < mine || (Sum(t) == mine && squadOrder[t.Id] < squadOrder[team.Id])));
    }

    public static Expectations SetExpectations(LeagueContext ctx, Team team, int season)
    {
        int r = ProjectedRank(ctx, team);
        SeasonGoal goal;
        int target;
        if (ctx.IsCollege)
        {
            r = CollegeRank(ctx, team, r);
            // About 148 programs: the favourite is asked for the title, the top four the Final Four, the top 16 the Sweet 16,
            // roughly the top 45 a tournament bid (the at-large line sits around 45th once the automatic bids are in).
            goal = r == 1 ? SeasonGoal.Title : r <= 4 ? SeasonGoal.Finals : r <= 8 ? SeasonGoal.ConferenceFinals : r <= 16 ? SeasonGoal.SecondRound
                 : r <= 45 ? SeasonGoal.Playoffs : SeasonGoal.Develop;
            // CS2 (run 126): the target follows the rank on a curve, as college records do: the favourite about 88% of its
            // regular season (25 of 28), the 50th program about two in three, the middle of the country about half. The straight
            // line asked a title favourite and a "build the program" side for the same 22 wins.
            target = (int)Math.Round(ctx.SeasonGames * (0.88 - Math.Sqrt(ctx.Fraction(r)) * 0.6));
        }
        else if (ctx.IsNabl)
        {
            goal = r <= 2 ? SeasonGoal.Title : r <= 5 ? SeasonGoal.ConferenceFinals : r <= 10 ? SeasonGoal.SecondRound
                 : r <= 16 ? SeasonGoal.Playoffs : r <= 20 ? SeasonGoal.PlayIn : SeasonGoal.Develop;
            target = Math.Clamp((int)Math.Round(60 - (r - 1) * 1.25), 22, 62);
        }
        else
        {
            // Overseas leagues have one table and a short bracket: favourites chase the title, the top half the playoffs.
            // Without playoffs (the USA pyramid) the goal is a table position: top half instead of "make the playoffs".
            int topHalf = ctx.PlayoffTeams > 1 ? ctx.PlayoffTeams : Math.Max(3, ctx.Teams.Count / 2);
            goal = r == 1 ? SeasonGoal.Title : r <= 2 ? SeasonGoal.Finals : r <= Math.Max(3, ctx.PlayoffTeams / 2) ? SeasonGoal.SecondRound
                 : r <= topHalf ? SeasonGoal.Playoffs : ctx.DivisionFormat && r <= 20 ? SeasonGoal.PlayIn : SeasonGoal.Develop;
            target = (int)Math.Round(ctx.SeasonGames * (0.73 - ctx.Fraction(r) * 0.46));
            // Local and regional owners are modest (critic review #4: a 17-13 first season at tier 5 left the board at 20
            // with a "win the title" goal): favourites aim for the top three, the rest for the top half.
            if (ctx.Grassroots && !ctx.DivisionFormat) // tiers 4-5 in the division format (D39 A) use the goals above
            {
                goal = r <= 3 ? SeasonGoal.SecondRound : r <= topHalf ? SeasonGoal.Playoffs : SeasonGoal.Develop;
                target = (int)Math.Round(ctx.SeasonGames * (0.62 - ctx.Fraction(r) * 0.36));
            }
        }
        var o = team.Owner;
        // H70 (run 114): a patient owner asks one step less than the squad suggests, and a few wins fewer; an impatient one asks
        // for the squad's full worth (ambition, below, can still raise either). A patient tier-5 owner's first goal was "reach the
        // Finals" (Worcester).
        if (o.Patience >= PatientOwner && goal > SeasonGoal.Develop)
        {
            goal = StepDown(goal, ctx);
            target -= (int)Math.Round(3 * ctx.SeasonGames / 82.0);
        }
        var e = new Expectations { Season = season, Goal = goal, TargetWins = target };
        if (ctx.IsCollege)
        {
            // No wages and no veterans in college: an ambitious AD simply wants the tournament (#168)...
            if (o.Ambition >= 15 && goal < SeasonGoal.Playoffs)
            {
                if (r <= AmbitiousReach)
                {
                    e.Goal = SeasonGoal.Playoffs;
                    e.TargetWins = Math.Max(e.TargetWins, (int)Math.Round(ctx.SeasonGames * 0.6));
                }
                else
                {
                    // ...but H179 (run 172): not at a program far from the bubble (Sacred Heart, No. 348, was asked for
                    // March Madness and 19 wins after an 8-23 season). There an ambitious AD asks for progress: a few more wins
                    // than the program's rank suggests, up to a .500 record.
                    e.TargetWins = Math.Min(e.TargetWins + AmbitiousExtraWins, Math.Max(e.TargetWins, (int)Math.Round(ctx.SeasonGames * 0.5)));
                }
            }
            return e;
        }
        // Careful owners want wages kept within the budget (the luxury tax, before the open market).
        if (o.Ambition <= 7 && (ctx.Finance is { SoftCap: true } || ctx.Finance is null or { OpenMarket: true })) e.Demands.Add(Demand.StayUnderTax);
        if (o.Ambition >= 15 && goal < SeasonGoal.Playoffs)
        {
            e.Demands.Add(Demand.MakePlayoffs); e.Goal = SeasonGoal.Playoffs;
            e.TargetWins = Math.Max(e.TargetWins, (int)Math.Round(ctx.SeasonGames * (ctx.IsNabl ? 43 / 82.0 : 0.52)));
        }
        var start = new DateOnly(season, 10, 1);
        if (o.Patience >= 12 && team.Roster.Count(p => p.Age(start) <= 23 && p.PotentialAbility >= 120) >= 2) e.Demands.Add(Demand.PlayYoungsters);
        return e;
    }

    /// <summary>How the board feels about each demand right now (true = being met).</summary>
    public static bool Meeting(Demand d, League league, Team team, IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today, int wins, int games) =>
        Meeting(d, LeagueContext.Nabl(league), team, stats, today, wins, games);

    /// <remarks>
    /// H287 (run 316): during the season "make the playoffs" is read from the pace (a winning record); once the season is
    /// decided (<paramref name="achieved"/>, set at the review) it is read from the result. Granada went 17-17, missed the
    /// playoffs and read "Make the playoffs, whatever it takes: done".
    /// </remarks>
    public static bool Meeting(Demand d, LeagueContext ctx, Team team, IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today, int wins, int games,
        SeasonGoal? achieved = null, long? wagesSigned = null) => d switch
    {
        Demand.StayUnderTax => ctx.Finance is { OpenMarket: false } f ? ContractMarket.Payroll(team) <= f.TaxLine
                               : !team.Money.Ready || ContractMarket.Payroll(team) <= Math.Max(team.Money.WageBudget * 1.01, wagesSigned ?? 0), // a rounding overage isn't defiance
        Demand.PlayYoungsters => team.Roster.Where(p => p.Age(today) <= 23).Sum(p => stats.TryGetValue(p.Id, out var s) && s.TeamId == team.Id ? s.Mpg : 0) >= 25,
        _ => achieved is { } got ? got >= SeasonGoal.Playoffs : games == 0 || wins / (double)games >= 0.5,
    };

    /// <summary>
    /// Weekly: confidence follows your pace against the target, faster with impatient owners; unmet demands chip away.
    /// Returns a message for the inbox when the board's mood crosses a line, and whether you're sacked mid-season.
    /// </summary>
    /// <summary>Win share at or above which the board won't sack you (it can still be disappointed).</summary>
    public const double WinningRecord = 0.58;
    /// <summary>
    /// H182 (run 176): a college coach isn't sacked before the end of his third season at a program (Providence's coach was
    /// let go after 17-13 and 13-16 in the Big East; real programs give four or five years), unless the program collapses:
    /// under <see cref="CollegeCollapse"/> of its games won in this season and the last.
    /// </summary>
    public const int CollegeGraceSeasons = 3;
    public const double CollegeCollapse = 0.30;

    /// <summary>H182: whether a college coach in his first <see cref="CollegeGraceSeasons"/> seasons is safe from the sack.</summary>
    /// The season review that ends the third season may sack (<paramref name="midSeason"/> false: the first two reviews are
    /// graced); a weekly check is graced through the whole third season (the review of PR #245).
    public static bool CollegeGraced(JobState job, LeagueContext ctx, int season, double pct, bool midSeason = false) =>
        ctx.IsCollege && job.HiredSeason != 0 && season - job.HiredSeason < (midSeason ? CollegeGraceSeasons : CollegeGraceSeasons - 1)
        && !(season > job.HiredSeason && pct < CollegeCollapse && job.LastSeasonPct is < CollegeCollapse);
    /// <summary>In a protected season (<see cref="JobState.ProtectedSeason"/>) the board keeps you while you win at least this share.</summary>
    public const double ProtectedFloor = 0.40;
    /// <summary>Wins above the target (per 82 games) that earn the next season's protection on their own; meeting the goal
    /// earns it too unless the record fell this far short of the target.</summary>
    public const double CreditWins = 5;

    /// <summary>K70 (run 336): whether a reviewed season met its goal: the review's own verdict (<see cref="Expectations.Met"/>);
    /// for a save reviewed before it was kept, what was achieved against the goal (college by its March steps), or null for
    /// a "stay up" season. Null before the review.</summary>
    public static bool? GoalMet(Expectations? e, LeagueContext ctx) =>
        e?.Achieved is not { } got ? null
        : e.Met is { } verdict ? verdict
        : e.Survive ? null
        : ctx.IsCollege ? CollegeStep(got) >= CollegeStep(e.Goal) : (int)got >= (int)e.Goal;

    /// <summary>H739 (run 536): the goal counts as met only because the club goes up: what the team did fell short of the goal itself
    /// (a lost final with the championship as the goal). The verdict stands; the words shouldn't say the goal was reached. For the
    /// pros only promotion lifts a result below the goal to "met" (<see cref="Judge"/>), so the review itself says it: the live
    /// league doesn't know it any more in a summer held by your nation's tournament. College meets a goal by its seed too.</summary>
    public static bool MetByGoingUp(Expectations? e, bool college) =>
        !college && e is { Met: true, Survive: false, PromotionGoal: false, Achieved: { } got } && (int)got < (int)e.Goal;

    /// <summary>
    /// What the board is weighing each week (the assistant explains "why", roadmap 4): the level confidence drifts toward,
    /// how fast it gets there, and each thing pushing it up or down. <see cref="Weekly(JobState, LeagueContext, Team, int, int, IReadOnlyDictionary{int, PlayerSeasonStats}, DateOnly, int)"/>
    /// moves confidence with exactly these numbers. Null before the board starts judging (game five).
    /// </summary>
    public static BoardOutlook? Outlook(JobState job, LeagueContext ctx, Team team, int wins, int losses,
        IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today, string? lastInDivision = null, ConferenceRace? race = null)
    {
        var e = job.Current;
        bool own = false;
        if (e != null) (wins, losses, own) = JudgedRecord(job, e.Season, wins, losses);   // H265 (run 375)
        int games = wins + losses;
        if (e == null || games < 5) return null;
        double impatience = (1.3 - team.Owner.Patience / 40.0) * (ctx.Grassroots ? 0.6 : 1);
        double full = Math.Max(1, ctx.SeasonGames);
        double projected = wins / (double)games * full;
        var drivers = new List<BoardDriver>();
        // Confidence drifts toward a level set by the pace: on target ≈ 62, 10 wins short (of 82) ≈ 42, 20 short ≈ 22.
        // Early in the season the record says little, so the board moves slowly; impatient owners move faster.
        double pace = (projected - e.TargetWins) * 2 * (82 / full);
        drivers.Add(new BoardDriver("Pace",
            // H240 (run 240): once the season's games are played the line is a result, not a pace (Kentucky read "On pace
            // for 28 wins" after the season).
            own ? $"{wins}-{losses} under you; the target's pace is {TargetPace(e.TargetWins, games, ctx)}"
            : games >= full
                ? $"Finished with {wins} {(wins == 1 ? "win" : "wins")} against a target of {e.TargetWins}" + (wins == e.TargetWins ? "" : wins > e.TargetWins ? $" ({wins - e.TargetWins} ahead)" : $" ({e.TargetWins - wins} short)")
                : $"On pace for {projected:0} wins against a target of {e.TargetWins}" + (Math.Abs(projected - e.TargetWins) < 0.5 ? "" : projected > e.TargetWins ? $" ({projected - e.TargetWins:0} ahead)" : $" ({e.TargetWins - projected:0} short)"),
            pace));
        foreach (var d in e.Demands)
        {
            bool met = Meeting(d, ctx, team, stats, today, wins, games, wagesSigned: e.WagesSigned);
            drivers.Add(new BoardDriver("Owner's demand", $"{Describe(d, e, team)}: {(met ? "being done" : "not being done")}", met ? 0 : -5));
        }
        // H639 (run 462): a "stay up" goal is met by the table, not the win count. Memphis BC (ABA) was told 25 wins would do,
        // won 28, sat last in its division all spring and kept a 69 at the review. Last in the division costs the pace's credit.
        if (e.Survive && lastInDivision is { Length: > 0 } div)
            drivers.Add(new BoardDriver("Relegation place", $"Last in the {div} division: that place goes down", -StayUpPlaceCost - Math.Max(0, pace)));
        // K91 (run 569): the conference table counts too. Drake's AD read 88 "Secure" at 9-7, eleventh in the league at 1-5.
        if (race != null && !own && ConferencePoints(race, pace) is var table && Math.Abs(table) >= 1)
            drivers.Add(new BoardDriver(TableDriver, $"{Presentation.GameCalls.Ordinal(race.Place)} of {race.Of} in the {race.Name} at {race.Wins}-{race.Losses}; by prestige you're {Presentation.GameCalls.Ordinal(race.Expected)}", table));
        // H305 (run 319): last season's final warning stands, and the Board page says so (no points: the review decides).
        if (WarnedLastSeason(job, e.Season))
            drivers.Add(new BoardDriver("Final warning", "Warned last season: miss the goal and the win target again and you're out", 0));
        double level = Math.Clamp(BaseLevel + drivers.Sum(x => x.Points), 0, 100);
        // H70 (run 117): a team on or ahead of its target with every demand met keeps the board's goodwill. The weekly drift
        // pulled the Suns from 88 to about 70 while they went 53-29 against a target of 49.
        // K91 (run 569): a low place in the conference table takes that goodwill by degrees: all of it at the table's full cost, little of
        // it a place or two below par.
        double low = Math.Max(0, -(drivers.FirstOrDefault(x => x.Label == TableDriver)?.Points ?? 0));
        double hold = (job.Confidence - level) * (1 - low / TableCost);
        if (pace >= 0 && drivers.All(x => x.Points >= 0 || x.Label == TableDriver) && hold > 0)
        {
            drivers.Add(new BoardDriver("On target", low > 0 ? "On target with every demand met, so the table takes only part of the mood" : "On target with every demand met: the board's mood holds", hold));
            level += hold;
        }
        // K40 (run 417): a college AD's mood rises at most YearRiseCap over a season in the weekly drift too. The review's cap
        // never takes back a met goal's drift, so Virginia Tech's AD went 27 → 76 in one season on the weekly numbers alone.
        // H629 (run 452): every league's board, not only a college AD's (Koshigaya's owner 44 → 95 in one losing season). A pro
        // ceiling grows with the wins (per 82) past the target's pace. Before the first weekly check the season starts here.
        double start = job.SeasonStartSeason == e.Season && job.SeasonStartConfidence is { } s0 ? s0 : job.Confidence;
        double ceiling = RiseCeiling(start, wins >= losses ? pace / 2 : 0, ctx.IsCollege);   // a losing record earns no extra
        // The review of #533: the week-by-week ceiling is the review's, so a met goal never falls at the review (H70): a pro losing
        // record never drifts into "Secure", and a winning one on target may reach "content" as the review allows.
        double riseOnly = ceiling;   // H635 (review): the losing record is named only when it is the tighter limit
        if (!ctx.IsCollege && wins < losses) ceiling = Math.Min(ceiling, Math.Max(LosingCap, start));
        else if (!ctx.IsCollege && pace >= 0) ceiling = Math.Max(ceiling, ContentLine + 5);
        if (level > Math.Max(job.Confidence, ceiling))
        {
            double capped = Math.Max(job.Confidence, ceiling);
            // H635 (run 456): say why when the losing record is what holds it.
            drivers.Add(new BoardDriver("A season's rise", !ctx.IsCollege && wins < losses && Math.Max(LosingCap, start) < riseOnly
                ? $"While the record is under .500, the board's mood stays under {Math.Max(LosingCap, start):0}"
                : $"The board's mood rises at most {ceiling - start:0} points over a season like this", capped - level));
            level = capped;
        }
        double rate = Math.Clamp(games / full, 0.1, 1) * 0.18 * impatience;
        return new BoardOutlook(level, rate, drivers);
    }

    /// <summary>K91 (run 569): the most the conference table takes off or adds to the level an AD's confidence heads for, and the
    /// conference games before it says anything (its full weight comes at twice that).</summary>
    public const double TableCost = 15, TableCredit = 6;
    public const string TableDriver = "Conference table";
    public const int TableGames = 4;

    /// <summary>
    /// K91 (run 569): what the conference table is worth: places above or below the program's own (one either way is on par), as a share
    /// of the table. A low place only takes what the pace against the target hasn't taken already, so a bad season isn't charged twice.
    /// </summary>
    public static double ConferencePoints(ConferenceRace r, double pace)
    {
        int games = r.Wins + r.Losses, off = r.Expected - r.Place;
        if (games < TableGames || r.Of < 4 || Math.Abs(off) <= 1) return 0;
        double share = (off - Math.Sign(off)) / (double)(r.Of - 1);
        double points = Math.Clamp(share * 24, -TableCost, TableCredit) * Math.Min(1, games / (2.0 * TableGames));
        return points >= 0 ? points : Math.Min(0, points - Math.Min(0, pace));
    }

    /// <summary>
    /// H70 (run 123): wins (per 82) short of the target within which a playoff team's season costs at most
    /// <see cref="SeasonDropCap"/> of board confidence.
    /// </summary>
    public const double CloseWins = 7;

    /// <summary>
    /// H70 (run 123): extra wins of slack for the in-season pace, which swings more than a finished record (the Spurs were on
    /// pace for 49 in February and finished 52-30 against 57).
    /// </summary>
    public const double InSeasonSlack = 3;

    /// <summary>
    /// H70 (run 123): the most confidence a season can cost a team that made the playoffs within <see cref="CloseWins"/> of its
    /// target (and, in season, a team at .500 or better on that pace): about 19 for a patient owner, 23 for an average one and
    /// 27 for the most impatient. Hunt 13: a patient owner went 85 → 48 after 56-26 and a round won (target 57).
    /// </summary>
    public static double SeasonDropCap(Owner o) => 22 * (1.3 - o.Patience / 40.0);

    /// <summary>
    /// H70 (run 123): the board's mood label. "Critical" needs a losing record (or a relegation): a 54-28 team that went out in
    /// the first round read "Critical". A winning team below 35 reads "Under pressure".
    /// </summary>
    public static (string Label, string Colour) Mood(double c, bool winning) => c switch
    {
        >= 70 => ("Secure", "#3FB950"),
        >= 50 => ("Stable", "#A3D977"),
        >= 35 => ("Under pressure", "#D29922"),
        _ when winning => ("Under pressure", "#D29922"),
        _ => ("Critical", "#F85149"),
    };

    /// <summary>The season review's sack line: below it, a season short of <see cref="WinningRecord"/> can cost the job after your first season. A patient owner's is lower (run 360: the Board draws it).</summary>
    public static double SackLine(Owner owner) => 25 - (owner.Patience - 10);

    /// <summary>The line during a season (after your first).</summary>
    public static double MidSeasonSackLine(Owner owner) => 12 + (10 - owner.Patience) * 0.8;

    /// <summary>Where confidence settles for a team exactly on its target with every demand met.</summary>
    public const double BaseLevel = 62;

    public static (string? title, string? body, bool sacked) Weekly(JobState job, League league, Team team, int wins, int losses,
        IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today) =>
        Weekly(job, LeagueContext.Nabl(league), team, wins, losses, stats, today, league.Season);

    public static (string? title, string? body, bool sacked) Weekly(JobState job, LeagueContext ctx, Team team, int wins, int losses,
        IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today, int season, string? lastInDivision = null, ConferenceRace? race = null)
    {
        var e = job.Current;
        int games = wins + losses;
        // H70 (run 123): the season's starting point for the drop cap, taken at the first weekly check of the season.
        if (job.SeasonStartSeason != season || job.SeasonStartConfidence == null)
        {
            job.SeasonStartConfidence = job.Confidence;
            job.SeasonStartSeason = season;
        }
        var outlook = Outlook(job, ctx, team, wins, losses, stats, today, lastInDivision, race);
        if (e == null || outlook == null) return (null, null, false);
        (wins, losses, bool own) = JudgedRecord(job, e.Season, wins, losses);   // H265 (run 375): as the outlook counts them
        string under = own ? " under you" : "";
        games = wins + losses;
        double full = Math.Max(1, ctx.SeasonGames);
        double before = job.Confidence;
        job.Confidence = Math.Clamp(job.Confidence + (outlook.Level - job.Confidence) * outlook.Rate, 0, 100);
        // H70 (run 123): a team at .500 or better on pace within a few wins of its target doesn't lose more than a season's cap
        // from where the season began (a patient owner's 100 drifted to 56 while his champions went 52-30 against 57).
        double projected = wins / (double)games * full;
        if (job.SeasonStartConfidence is { } startConf && job.SeasonStartSeason == season
            && wins >= losses && (e.TargetWins - projected) * 82 / full <= CloseWins + InSeasonSlack)
            job.Confidence = Math.Max(job.Confidence, Math.Min(before, startConf - SeasonDropCap(team.Owner)));
        job.History.Add(new ConfidencePoint(today, Math.Round(job.Confidence, 1)));
        if (job.History.Count > 200) job.History.RemoveAt(0);

        bool honeymoon = today.DayNumber - job.HiredOn.DayNumber < 60;
        // A new coach is only sacked mid-way through his first season if it's a catastrophe.
        double line = job.HiredSeason == season && job.HiredSeason != 0 ? 3 : MidSeasonSackLine(team.Owner);
        // A winning team isn't sacked mid-season, whatever the target (critic review #3).
        bool winning = wins / (double)games >= WinningRecord;
        // The season after a big overshoot, and a relegated club's first season down, are never mid-season sackings.
        bool shielded = job.ProtectedSeason == season && season != 0;
        // H182 (run 176): a college coach isn't sacked mid-season in his first three seasons unless the program has collapsed.
        bool graced = CollegeGraced(job, ctx, season, wins / (double)games, midSeason: true);
        if (!honeymoon && !winning && !shielded && !graced && games >= full * 30 / 82 && job.Confidence < line)
            return ("You have been sacked", $"{team.Owner.Name} has run out of patience. With the team {wins}-{losses}{under} against a target of {e.TargetWins} wins, you have been relieved of your duties.", true);
        int level = job.Confidence < 20 ? 2 : job.Confidence < 35 ? 1 : 0;
        // H375 (run 324): no "unhappy with how the season is going (5-0)": a team at .500 or better on pace for its target
        // isn't told the owner is unhappy (a final warning's season opens at 21). The level isn't raised, so a later slide
        // still warns; below 20 ("under threat") the warning stands, since the sacking line can be reached (review).
        bool onTrack = wins >= losses && (e.TargetWins - projected) * 82 / full <= CloseWins;
        if (level > job.WarningLevel && !(onTrack && level == 1))
        {
            job.WarningLevel = level;
            return level == 2
                ? ("Your job is under threat", $"{team.Owner.Name} wants to see results immediately. Board confidence: {job.Confidence:0}/100.", false)
                : ("The owner is concerned", $"{team.Owner.Name} is unhappy with how the season is going ({wins}-{losses}{under}). Board confidence: {job.Confidence:0}/100.", false);
        }
        // Warnings ease only once confidence has clearly recovered, so a board hovering at a line doesn't warn every week
        // (critic review #3: 126-135 board messages in three seasons).
        int eased = job.Confidence < 28 ? 2 : job.Confidence < 43 ? 1 : 0;
        if (eased < job.WarningLevel) job.WarningLevel = eased;
        return (null, null, false);
    }

    /// <summary>How far a team got in the postseason.</summary>
    public static SeasonGoal Achieved(Team team, Postseason? post)
    {
        if (post == null) return SeasonGoal.Develop;
        if (post.Champion == team) return SeasonGoal.Title;
        var last = post.Series.LastOrDefault(s => s.Higher == team || s.Lower == team);
        if (last == null) return SeasonGoal.Develop;
        // The bracket names its rounds by conference ("East First Round", "West Semifinals", "East Finals"); only the
        // NABL Finals is plain "Finals". Until v0.48.1 this matched the plain names only, so every exit before the
        // Finals was judged "reach the play-in" (review #7: a 64-18 second seed's season review).
        return RoundReached(last.Round) ?? (post.Series.Any(s => RoundReached(s.Round) == SeasonGoal.Playoffs && (s.Higher == team || s.Lower == team))
            ? SeasonGoal.Playoffs : SeasonGoal.PlayIn);
    }

    /// <summary>The goal a playoff round stands for (null for the play-in).</summary>
    public static SeasonGoal? RoundReached(string round)
    {
        if (round == "Finals") return SeasonGoal.Finals;
        // The third-place tournament (D36) is the division format's step below the playoffs, where the play-in was.
        if (Season.Postseason.IsThirdPlace(round)) return SeasonGoal.PlayIn;
        if (round.Contains("Play-In")) return null;
        if (round.EndsWith("First Round")) return SeasonGoal.Playoffs;
        if (round.EndsWith("Semifinals")) return SeasonGoal.SecondRound;
        if (round.EndsWith("Finals")) return SeasonGoal.ConferenceFinals;
        return null;
    }

    /// <summary>How far a club got in an overseas league's playoffs (title, final, won a round, made them, or not).</summary>
    public static SeasonGoal Achieved(int teamId, World.CompetitionSeason season, World.CompetitionProfile profile)
    {
        if (profile.Playoffs.Length == 0 || (profile.DivisionPlayoffs && season.Series.Count == 0))
        {
            // Judged on the final table (also a pyramid tier's last season before it reaches four divisions of four).
            var table = season.Table();
            int rank = table.FindIndex(r => r.TeamId == teamId) + 1;
            if (rank <= 0) return SeasonGoal.Develop;
            return rank == 1 ? SeasonGoal.Title : rank == 2 ? SeasonGoal.Finals : rank <= 3 ? SeasonGoal.SecondRound
                 : rank <= Math.Max(3, table.Count / 2) ? SeasonGoal.Playoffs : SeasonGoal.Develop;
        }
        if (season.ChampionId == teamId) return SeasonGoal.Title;
        if (season.RunnerUpId == teamId) return SeasonGoal.Finals;
        // A promotion playoff (run 102) isn't a round of the league's own playoffs: a division winner who played one is judged
        // on winning the division (the caller's credit), not as a playoff team.
        var mine = season.Series.Where(x => (x.HighId == teamId || x.LowId == teamId) && !World.UsaPyramid.IsPromotion(x.Round)).ToList();
        if (mine.Count == 0) return SeasonGoal.Develop;
        // The third-place tournament (D36) stands where the play-in did.
        var main = mine.Where(x => !Season.Postseason.IsThirdPlace(x.Round)).ToList();
        if (main.Count == 0) return SeasonGoal.PlayIn;
        int top = main.Max(x => x.RoundIndex);
        // H932 (run 570): a round is won, not reached. Tier 2's clubs (its division winners play the promotion playoff) and a EuroCup
        // group's top two start in the bracket's second round: Stockton, swept in the only series they played, had "won a playoff round".
        return top >= 2 && profile.Playoffs.Length >= 4 ? SeasonGoal.ConferenceFinals
             : top >= 1 && main.Any(x => x.WinnerId == teamId) ? SeasonGoal.SecondRound : SeasonGoal.Playoffs;
    }

    /// <summary>
    /// End of season: the board judges the result against the goal and the demands, then decides your future.
    /// Also moves your reputation.
    /// </summary>
    public static (string title, string body, bool sacked) SeasonReview(JobState job, Coach coach, League league, Team team, SeasonGoal achieved,
        int wins, int losses, IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today) =>
        SeasonReview(job, coach, LeagueContext.Nabl(league), team, achieved, wins, losses, stats, today, league.Season);

    /// <summary>
    /// H70 (run 114): how a season measures up, the one judgement the review, its verdict, the confidence change and the
    /// career path's "overachieved" all read. <paramref name="Steps"/> is the result against the goal in ladder steps (college's
    /// shorter ladder; staying up for a promoted club; going up always meets the goal; going down never does);
    /// <paramref name="WinsVsTarget"/> is wins against the target, per 82 games and pro-rated to the games played.
    /// </summary>
    public readonly record struct SeasonJudgement(double Steps, double WinsVsTarget)
    {
        public bool GoalMet => Steps >= 0;
        /// <summary>The regular season clearly beat the target (the credit line for next season's protection).</summary>
        public bool BeatTarget => WinsVsTarget >= CreditWins;
    }

    /// <summary>
    /// CS2 (run 126): the round a seed is expected to reach in March Madness (<see cref="College.CollegeWorld.MadnessReached"/>'s
    /// scale: 1 = Round of 64, 2 = Round of 32, 3 = Sweet 16, 4 = Elite Eight), roughly what each seed line has done historically.
    /// An 8- or 9-seed is a coin flip in its first game (1.5).
    /// </summary>
    public static double SeedExpectedRound(int seed) => seed switch
    {
        <= 0 => 0,
        1 => 4,
        2 => 3.5,
        <= 4 => 3,
        <= 6 => 2,
        <= 10 => 1.5,
        _ => 1,
    };

    /// <summary>CS2: rounds past what the seed was expected to reach (0 when not in the field or not college).</summary>
    public static double SeedOverachievement(int seed, int madnessRound) =>
        seed <= 0 || madnessRound < 0 ? 0 : Math.Max(madnessRound, 1) - SeedExpectedRound(seed);

    /// <summary>H137 (run 133): confidence for each round short of the seed's expected March (at most two rounds).</summary>
    public const double MarchWeight = 6;

    /// <summary>CS2: for a "build the program" goal, the regular season (wins per 82 below the target, about 2 of a 28-game season) that still shows progress.</summary>
    public const double CollegeProgressSlack = 6;

    /// <summary>H695 (run 516): the rise in win share on last season that counts as clear progress for a college "show progress"
    /// season short of its target (two wins of a 30-game season).</summary>
    public const double ClearRise = 0.06;

    /// <summary>H695 (run 516): how many wins short of the target a college "show progress" season must be before the clear-rise
    /// test applies (one short, at a better record, stays a goal met; CI's AdDeclineTests).</summary>
    public const int CollegeProgressShort = 2;

    /// <summary>
    /// H70 (run 268): a pro "develop the squad and show progress" season shows none when it is a losing season more than this
    /// many wins short of the target (K40's college rule, in season wins). Wichita (tier 5) read "satisfied" after 8-54, 14-48,
    /// 13-49 and 15-47 against targets of 17-18, and its owner's confidence rose every year.
    /// </summary>
    public const int ProgressShortWins = 1;

    /// <summary>H982 (run 580): wins (per 82) short of the target at which a losing season whose goal was met says so.</summary>
    public const int FarShort = 6;

    /// <summary>H607 (run 444): real wins (not per 82) past the target that make a pro season whose goal was met "pleased", not "satisfied".</summary>
    public const int PleasedPastTarget = 6;

    /// <summary>H549 (run 417): the fall in regular-season win share that counts as a worse record (a game in 30 is 0.033).</summary>
    public const double DeclineMargin = 0.01;

    /// <summary>
    /// H549 (run 417): whether a college season at the same job went backwards: a worse regular-season record than the last
    /// reviewed one, a conference place no better (both must be known, so an older save's first spring isn't judged), and March
    /// no further (when last season's is known; otherwise a tournament bid counts as no decline). Virginia Tech went 18-11 (7th in the ACC) then 17-13 (14th),
    /// and its AD rose 66 → 79, "sees progress".
    /// </summary>
    public static bool CollegeDecline(JobState job, LeagueContext ctx, int season, int wins, int losses, int conferencePlace, int madnessRound)
    {
        if (!ctx.IsCollege || job.HiredSeason == season || job.LastSeasonPct is not { } last || wins + losses <= 0) return false;
        if (wins / (double)(wins + losses) >= last - DeclineMargin) return false;
        // Review: a worse record AND a finish no better. With either place unknown (an older save's first spring) it isn't judged.
        if (conferencePlace <= 0 || job.LastConferencePlace is not { } lastPlace || conferencePlace < lastPlace) return false;
        // H603 (run 444): first again isn't backwards. Duke went 40-0 then 30-1, 1st in the conference both years, and read
        // "the program went backwards"; a title defence that ends early in March is judged by March, not called a decline.
        if (conferencePlace == 1 && lastPlace == 1) return false;
        if (job.LastMadnessRound is { } lastMarch ? madnessRound > lastMarch : madnessRound >= 0) return false;
        return true;
    }

    /// <summary>H70 (run 268): the most a losing "show progress" season short of its target lifts confidence.</summary>
    public const double ShortProgressRise = 3;

    /// <summary>H70 (run 268): wins past last season's (scaled to this season's games) that count as progress whatever the target.</summary>
    public const double ProgressGainWins = 3;

    /// <summary>
    /// H70 (run 268): whether a pro "develop" season showed no progress: a losing record more than <see cref="ProgressShortWins"/>
    /// short of the target, and no clear gain (<see cref="ProgressGainWins"/>) on last season's win share when that is known.
    /// </summary>
    public static bool NoProProgress(Expectations e, LeagueContext ctx, SeasonGoal achieved, int wins, int losses, double? lastSeasonPct)
    {
        // H464 (run 373): third in a weak division (the "play-in" rung) isn't progress on its own: Sacramento, 16-66 against 25, read "goal met".
        if (ctx.IsCollege || e.Survive || e.Goal != SeasonGoal.Develop || achieved != SeasonGoal.Develop && !(ctx.DivisionFormat && achieved == SeasonGoal.PlayIn)) return false;
        int games = wins + losses;
        if (games <= 0 || wins >= losses) return false;
        double target = e.TargetWins * games / Math.Max(1.0, ctx.SeasonGames);
        if (target - wins <= ProgressShortWins) return false;
        if (lastSeasonPct is { } last && wins - last * games >= ProgressGainWins) return false;
        return true;
    }

    /// <summary>H265 (run 375): the record a coach is judged on: his own games in a season he joined mid-way (Sacramento's new coach
    /// read "you're well short of the target" on his first day, at the 4-35 he inherited), else the club's.</summary>
    public static (int Wins, int Losses, bool Own) JudgedRecord(JobState job, int season, int wins, int losses) =>
        job.HiredSeason == season && season != 0 && job.HiredWins is { } hw
            ? (Math.Max(0, wins - hw), Math.Max(0, losses - (job.HiredLosses ?? 0)), true) : (wins, losses, false);

    /// <summary>H265: the record a team on its target would have after this many games ("7-3").</summary>
    public static string TargetPace(int target, int games, LeagueContext ctx)
    {
        int w = Math.Clamp((int)Math.Round(target * games / Math.Max(1.0, ctx.SeasonGames)), 0, games);
        return $"{w}-{games - w}";
    }

    /// <summary>H464 (run 373): the fewest games of his own a coach hired mid-season is judged on, of an 82-game season.</summary>
    public const int OwnGamesJudged = 20;
    /// <summary>Review (run 375): the same share of a shorter season (8 of 34 abroad).</summary>
    public static bool EnoughOwnGames(int games, LeagueContext ctx) => games >= Math.Round(OwnGamesJudged * ctx.SeasonGames / 82.0);

    public static SeasonJudgement Judge(Expectations e, LeagueContext ctx, SeasonGoal achieved, int wins, int losses, bool relegated = false, bool goingUp = false,
        int seed = 0, int madnessRound = -1, double? lastSeasonPct = null, bool midSeasonHire = false, (int Wins, int Losses)? own = null, int? marchWins = null)
    {
        // College goals sit on a shorter ladder (in the field, Sweet 16, Final Four, title): a 1-seed set "win it all" who
        // goes out in the round of 32 is three steps short, not four (the college-strong critic career, C2).
        double diff = ctx.IsCollege ? CollegeStep(achieved) - CollegeStep(e.Goal) : (int)achieved - (int)e.Goal;
        // H265 (run 375): against the target, a coach hired mid-season answers for his own games.
        var (jw, jl) = midSeasonHire && own is { } mine ? mine : (wins, losses);
        double winsVsTargetNow = (jw - e.TargetWins * (jw + jl) / Math.Max(1.0, ctx.SeasonGames)) * 82 / Math.Max(1.0, ctx.SeasonGames);
        if (ctx.IsCollege && !e.Survive)
        {
            // CS2 (run 126): March is judged against the seed as well as the goal. An 8-seed in the Sweet 16 has overachieved
            // (Cincinnati, 16-15, read "the record fell short" at confidence 36); a 12-seed that wins a game has done well.
            double over = SeedOverachievement(seed, madnessRound);
            if (over >= 1) diff = Math.Max(diff, 1);
            else if (over >= 0.5) diff = Math.Max(diff, 0);
            // K91 (run 569): "return to March Madness" is met by the First Four too; "win a game in March Madness" by a win there (in the
            // First Four or after), and a bid without one is a near miss.
            if (e is { March: { } step, Goal: SeasonGoal.Playoffs } && achieved <= SeasonGoal.Playoffs && madnessRound >= 0)
                diff = step == MarchStep.Return || (marchWins ?? madnessRound - 1) >= 1 ? Math.Max(diff, 0) : -0.5;
            if (e.Stretch == true && diff < 0) diff = -0.5;
            // A "build the program" goal is met by progress: a regular season near the target. A program that missed the
            // tournament well short of it hasn't shown any (Clemson, 4-11 in the ACC, read "satisfied" and rose 39 → 45).
            if (e.Goal == SeasonGoal.Develop && achieved == SeasonGoal.Develop && winsVsTargetNow < -CollegeProgressSlack)
                diff = Math.Min(diff, -0.5);
            // H695 (run 516): a "show progress" season short of the number the goal names is met only by a clear rise on last
            // season (Portland went 9-21 → 10-20 against a 12-win target, and the AD "accepts that the goal was met"). With no last
            // season in the job (a first season) a shortfall is a miss; the CS2 slack above still decides a season with a clear rise.
            if (e.Goal == SeasonGoal.Develop && achieved == SeasonGoal.Develop && !midSeasonHire && wins <= e.TargetWins - CollegeProgressShort
                && !(lastSeasonPct is { } lsp && wins / Math.Max(1.0, wins + losses) >= lsp + ClearRise))
                diff = Math.Min(diff, -0.5);
        }
        // Review #14 bug #16: "stay up" is judged on staying up (met; more than met with a playoff place), and a relegation is
        // never a goal met (a 25-57 relegated season read "the owner is satisfied").
        // H70 (run 268): the pros' "show progress" is judged as college's is: a losing season well short of the target hasn't
        // shown any, unless it clearly beat last season.
        // The review of #338: a coach hired mid-season inherited most of the record, so it isn't his progress to judge.
        // H464 (run 373): he is judged on his own games instead, once there are enough of them.
        if (midSeasonHire ? own is { } o && EnoughOwnGames(o.Wins + o.Losses, ctx) && NoProProgress(e, ctx, achieved, o.Wins, o.Losses, null)
            : NoProProgress(e, ctx, achieved, wins, losses, lastSeasonPct)) diff = Math.Min(diff, -0.5);
        if (e.Survive) diff = relegated ? -1 : achieved >= SeasonGoal.Playoffs ? 1 : 0;
        else if (relegated) diff = Math.Min(diff, -1);
        // H70: going up is the season a lower-tier owner wants most, so it beats any goal (the Kings went up at 50-12 and read
        // "expected more").
        // Run 339 (H343): "go straight back up" is met only by going up; a top-two finish or a lost promotion playoff is a near
        // miss (half a step), anything less a full step short.
        if (e.PromotionGoal && !goingUp && !relegated) diff = achieved >= SeasonGoal.Playoffs ? -0.5 : Math.Min(diff, -1);
        if (goingUp && !relegated) diff = Math.Max(diff, 1);
        return new SeasonJudgement(diff, winsVsTargetNow);
    }

    public static (string title, string body, bool sacked) SeasonReview(JobState job, Coach coach, LeagueContext ctx, Team team, SeasonGoal achieved,
        int wins, int losses, IReadOnlyDictionary<int, PlayerSeasonStats> stats, DateOnly today, int season, bool relegated = false, bool wonDivision = false, int madnessRound = -1,
        bool? goingUp = null, int seed = 0, (int Wins, int Losses)? overall = null, string? continentalTitle = null, Season.ContinentalRun? continentalRun = null,
        bool savedByPlayoff = false, int conferencePlace = 0, int? marchWins = null, string conferenceTitles = "")
    {
        var e = job.Current ?? SetExpectations(ctx, team, season);
        // H372 (run 340): a continental title ("EuroLeague") won this season. Real Madrid won the EuroLeague and read only
        // "disappointed with the playoff exit", and the coach's reputation didn't move: the review read the domestic postseason only.
        bool continental = continentalTitle != null && !relegated;
        // H482 (run 372): so does a run to the last four (or a top-four place); Valencia lost the EuroLeague final and got a final warning.
        bool deepRun = !continental && !relegated && continentalRun is { LastFour: true };
        e.Achieved = achieved;
        e.Wins = wins;
        e.InField = ctx.IsCollege && madnessRound >= 0 ? true : null;   // K91 (run 569)
        // Older callers pass only wonDivision: a division winner went up before the promotion playoffs (run 102).
        bool up = goingUp ?? wonDivision;
        double impatience = (1.3 - team.Owner.Patience / 40.0) * (ctx.Grassroots ? 0.6 : 1);
        // H70 (run 268): last season's share here, read before this review overwrites it (a new job starts with none).
        double? lastPct = job.LastSeasonPct;
        // H844 (run 552): Memphis, 36-14 and up, then 24-26, read "no better than last season". Words only: the judging is unchanged.
        double? sameLeaguePct = job.LastSeasonLeague is { Length: > 0 } was ? was == e.League ? lastPct : null : e.Survive ? null : lastPct;
        bool midSeasonHire = job.HiredSeason == season && job.HiredWins is not null;
        var (mineW, mineL) = (Math.Max(0, wins - (job.HiredWins ?? 0)), Math.Max(0, losses - (job.HiredLosses ?? 0)));
        var j = Judge(e, ctx, achieved, wins, losses, relegated, up, seed, madnessRound, lastPct, midSeasonHire, midSeasonHire ? (mineW, mineL) : null, marchWins);
        double diff = j.Steps, winsVsTarget = j.WinsVsTarget;
        // H549 (run 417): a college season worse than the last one here is no progress, and never a rise (below).
        // Review: a title or a March run past the seed is never a step back, whatever the record.
        bool declined = CollegeDecline(job, ctx, season, wins, losses, conferencePlace, madnessRound)
            && achieved != SeasonGoal.Title && SeedOverachievement(seed, madnessRound) < 1;
        if (declined && !e.Survive && e.Goal == SeasonGoal.Develop) diff = Math.Min(diff, -0.5);
        e.Declined = ctx.IsCollege ? declined : null;
        int? lastPlace = job.LastConferencePlace;
        // H385 (run 374): last in the division and saved only by the promotion playoff is no goal met, unless the goal was to stay up.
        if (savedByPlayoff && !e.Survive) diff = Math.Min(diff, -0.5);
        // H346 (run 375): champions are never "satisfied" at 46, warned or sacked: the owner is delighted and the job is secure.
        // H580 (run 432): a league champion that stays down (the tier's title, but only division winners go up) is a champion
        // too: the Aces won the G League at 29-33 and were sacked, because the promotion goal had made the title a half step short.
        bool champions = achieved == SeasonGoal.Title && !relegated && (diff >= 0 || (e.PromotionGoal && !up));
        bool titleStaysDown = champions && diff < 0;
        // H265 (run 375): hired too late in the season to be judged on it.
        bool lateHire = midSeasonHire && !EnoughOwnGames(mineW + mineL, ctx);
        e.Met = diff >= 0;   // K70 (run 336): the Board page shows this verdict until next season
        // CS2 (run 126): rounds past the seed's expectation in March (college only; 0 otherwise).
        double seedOver = ctx.IsCollege ? SeedOverachievement(seed, madnessRound) : 0;
        double delta = diff >= 0 ? 10 + 5 * diff : -12 * -diff * impatience;
        // The regular season counts too (critic review: a 70-12 team that lost in the playoffs ended at confidence 20).
        delta += Math.Clamp(winsVsTarget * 0.6, -10, 12);
        // H137 (run 133): in college, March against the seed counts as much as the regular season. Duke's AD read "expected
        // more" (41) after an Elite Eight as a 1-seed, then "pleased with the regular season" (72) after a worse exit in the
        // Round of 32. An exit rounds before the seed's expectation costs up to 12; reaching it is no loss.
        bool earlyExit = ctx.IsCollege && seed > 0 && seedOver <= -1.5;
        bool onPar = ctx.IsCollege && seed > 0 && seedOver >= 0;
        // H188 (run 182): out before the seed's mark, but not early enough to be an early exit.
        // A half round short (a 2-seed out in the Sweet 16) after a regular season past the target still reads "pleased with
        // the regular season"; without that season, or a full round short, it's a disappointment.
        bool shortOfSeed = ctx.IsCollege && seed > 0 && madnessRound >= 0 && !earlyExit && seedOver < 0 && !e.Survive
            && (seedOver <= -1 || !j.BeatTarget);
        // H166 (run 144): what an early exit costs; the floors below keep it, so a 1-seed out in the Round of 32 never lands on
        // the same number as one that reached the Elite Eight (both read 64 once the AD counted the real 31-game season).
        double marchCost = ctx.IsCollege && seed > 0 && !e.Survive ? MarchWeight * -Math.Clamp(seedOver, -2, 0) : 0;
        delta -= marchCost;
        // A strong season with a playoff upset is a disappointment, not a crisis; a near miss on the win target is a warning.
        // (Replayed careers, Nov 10: a 54-28 team set "conference finals" was sacked after a first-round exit.)
        var lines = new List<string>();
        foreach (var d in e.Demands)
        {
            bool met = Meeting(d, ctx, team, stats, today, wins, wins + losses, achieved, e.WagesSigned);
            delta += met ? 4 : -8 * impatience;
            lines.Add($"{Describe(d, e, team)}: {(met ? "done" : "not done")}.");
        }
        // H70: the floors come after the owner's demands, so a "delighted", "satisfied" or "pleased" verdict never comes with a
        // fall in confidence; a regular season that clearly beat the target never lowers it, whatever the playoffs did.
        bool protectedNow = job.ProtectedSeason == season && season != 0;
        bool rebuildYear = protectedNow && job.ProtectedReason == "rebuild";
        if (diff >= 0) delta = Math.Max(delta, 0);
        // K7 (run 115): going down is never softened by the record. It costs at least 20, and at least 30 in a season the board
        // had protected (a second relegation two years after the first left the Kings' owner at 71/100).
        else if (relegated) delta = Math.Min(delta, protectedNow ? -RelegationProtectedCost : -RelegationCost);
        else if (diff < 0 && j.BeatTarget && !earlyExit) delta = Math.Max(delta, 2);
        else if (diff < 0 && j.BeatTarget) delta = Math.Max(delta, -10); // H137: a great regular season softens an early March exit
        else if (diff < 0 && onPar) delta = Math.Max(delta, -6); // H137: March went as far as the seed promised
        else if (diff < 0 && winsVsTarget >= 0) delta = Math.Max(delta, -6 - (earlyExit ? marchCost : 0));
        else if (diff < 0 && winsVsTarget >= -5) delta = Math.Max(delta, -14 - (earlyExit ? marchCost : 0));
        // CS2 (run 126): a "build the program" season with no progress is a warning, not a second punishment on top of the
        // weekly drift that already followed the record (the review's share is at most 8).
        if (ctx.IsCollege && e.Goal == SeasonGoal.Develop && !e.Survive && diff < 0) delta = Math.Max(delta, -8);
        if (e.Stretch == true && diff < 0) delta = Math.Max(delta, -StretchMissCost);
        // H731 (run 532): the pros: how near a missed title came counts. OKC lost the Finals at 61-21 and fell furthest of three
        // seasons (65 to 56), under the same sentence as a first-round exit.
        bool lostFinals = !ctx.IsCollege && !relegated && diff < 0 && achieved == SeasonGoal.Finals;
        bool lastFourExit = !ctx.IsCollege && !relegated && diff < 0 && achieved == SeasonGoal.ConferenceFinals;
        if (lostFinals) delta = Math.Max(delta, winsVsTarget >= 0 ? 0 : -4);
        else if (lastFourExit) delta = Math.Max(delta, winsVsTarget >= 0 ? -3 : -9);
        // H70 (run 268): a pro "show progress" season that counts as progress only because it was a win short (or beat last
        // season) on a losing record lifts confidence a little, not a goal's full 10 (Wichita rose every year on 13-16 wins).
        bool shortProgress = !midSeasonHire && !ctx.IsCollege && e.Goal == SeasonGoal.Develop && !e.Survive && diff == 0 && wins < losses && wins < e.TargetWins;
        if (shortProgress) delta = Math.Min(delta, ShortProgressRise);
        if (savedByPlayoff) delta = Math.Min(delta, SavedByPlayoffRise);   // H385: relief, not credit
        if (lateHire && !relegated) delta = Math.Max(delta, 0);   // H265
        // H372: the title adds to the season's verdict and never comes with a fall, whatever the league's playoffs did.
        if (continental) delta = Math.Max(delta + ContinentalCredit, ContinentalCredit / 2);
        else if (deepRun) delta = Math.Max(delta + DeepRunCredit, -DeepRunCredit);
        string goalText = GoalText(e, ctx);
        string result = DescribeResult(achieved, ctx, relegated, wonDivision, madnessRound, up);
        if (ctx.IsCollege && madnessRound == 1 && marchWins >= 1) result = "won a First Four game in March Madness, out in the Round of 64";   // K91
        if (continental) result += $"; won the {continentalTitle}";
        if (e.Survive && !relegated && !result.Contains("and go up", StringComparison.Ordinal)) result = "stayed up, " + result;
        // CS2 (run 126): in college the target is the regular season's, and the line says so; the overall record (with the
        // conference tournament and March) sits beside it. The seed says what the March run was worth.
        if (ctx.IsCollege && seed > 0) result += $" as {SeedPhrase(seed)}";
        if (ctx.IsCollege && conferenceTitles.Length > 0) result += $"; {conferenceTitles}";   // K106 (run 578): said, not judged
        string record = ctx.IsCollege
            ? $"regular season {wins}-{losses}{(overall is { } all && all.Wins + all.Losses > wins + losses ? $", {all.Wins}-{all.Losses} overall" : "")}; target {e.TargetWins} wins"
            : $"{wins}-{losses}{(midSeasonHire ? $", {mineW}-{mineL} under you" : "")}, target {e.TargetWins} wins";
        lines.Insert(0, $"Goal: {goalText}. Result: {result} ({record}).");
        if (continentalRun != null) lines.Insert(1, continentalRun.Line);
        double beforeReview = job.Confidence;
        job.Confidence = Math.Clamp(job.Confidence + delta, 0, 100);
        // H70 (run 123): a team that made the playoffs within a few wins of its target loses at most the season's cap from
        // where the season began, the weekly drift and the review together (85 → 48 after 56-26 and a round won, target 57).
        bool madePost = achieved >= SeasonGoal.Playoffs;
        if (!relegated && madePost && winsVsTarget >= -CloseWins)
        {
            double start = job.SeasonStartSeason == season && job.SeasonStartConfidence is { } sc ? sc : beforeReview;
            // H166 (run 144): an early exit's March cost stays below the cap too (the review of PR #211: only an early exit,
            // so a mild miss keeps the cap's protection).
            job.Confidence = Math.Max(job.Confidence, Math.Min(beforeReview, start - SeasonDropCap(team.Owner) - (earlyExit ? marchCost : 0)));
        }
        // CS2 (run 126): a March run well past the seed (an 8-seed in the Sweet 16) leaves the AD content, whatever the regular
        // season's drift did (Cincinnati ended such a run at 36).
        if (seedOver >= 1) job.Confidence = Math.Max(job.Confidence, ContentLine + 5);
        // A .500 record isn't a losing one, the same rule as the mood label in season.
        job.LastSeasonWinning = !relegated && wins >= losses;
        // H182: the grace is judged on the season before this one, then this season's share is kept for next year.
        double seasonPct = wins / Math.Max(1.0, wins + losses);
        bool graced = CollegeGraced(job, ctx, season, seasonPct);
        job.LastSeasonPct = seasonPct;
        job.LastSeasonLeague = e.League;
        // Success in a smaller league counts for less with clubs elsewhere.
        double weight = ctx.IsNabl ? 1 : Math.Clamp(1 + ctx.PrestigeOffset / 40, 0.4, 1);
        coach.Reputation = Math.Clamp(coach.Reputation + ((wins / Math.Max(1.0, wins + losses) - 0.5) * 10
            + achieved switch { SeasonGoal.Title => 10, SeasonGoal.Finals => 6, SeasonGoal.ConferenceFinals => 4, SeasonGoal.SecondRound => 2, SeasonGoal.Playoffs => 1, _ => 0 }
            + (continental ? ContinentalReputation : 0)) * weight, 0, 100);
        // A new coach gets his first season: a bad one earns a final warning, not the sack.
        bool firstSeason = job.HiredSeason == season;
        // A clearly winning season is never a sacking: the owner is disappointed, not done (critic review #3: 51-31 a year
        // after 72-10, and 24-22 the season after relegation, were both sacked).
        // K7 (run 115): ...but a relegation is, if the owner's patience has run out (the division rule, not the record, decides it).
        bool winning = !relegated && wins / Math.Max(1.0, wins + losses) >= WinningRecord;
        if (winning) job.Confidence = Math.Max(job.Confidence, 25);
        // Protected seasons (critic review #5: 59-23 then 41-41 was sacked; so was a relegated club 46 games into life
        // in the tier below): the board keeps you unless you fell below the floor.
        // K7 (run 115): the protection covers a poor record, not a relegation.
        bool shielded = protectedNow && !relegated
            && wins / Math.Max(1.0, wins + losses) >= ProtectedFloor;
        double sackLine = SackLine(team.Owner);
        // H238 (run 236): going down again in the season the board gave to rebuild after the last relegation ends the job once
        // confidence is below DownAgainSackLine, whatever the owner's patience (the Aces were told "final warning" at 13-69,
        // went down again at 27-35 with confidence 21 and kept the coach, because a patient owner's sack line was 20). A board
        // that still has real faith (K7's 90 → 60) keeps him and says why it hurts.
        // H250 (run 248): ...but only for a season that also failed on the court. A winning record that met the target, sent down
        // on a tiebreak (the Aces went 32-30 against a 31-win target, last in the West Mojave on point difference), earns the
        // final warning instead.
        bool downAgainEarned = !(wins >= losses && winsVsTarget >= 0);
        bool downAgain = relegated && rebuildYear && !ctx.IsCollege && !firstSeason && job.Confidence < DownAgainSackLine && downAgainEarned;
        bool downOnRecord = relegated && rebuildYear && !ctx.IsCollege && !firstSeason && !downAgainEarned && job.Confidence < DownAgainSackLine; // review: a board with faith gives no warning
        if (downOnRecord) job.Confidence = Math.Max(job.Confidence, 20);
        // H305 (run 319): a final warning is a promise. The Aces were warned after a 21-61 first season, kept after 24-38
        // against 31 in the G League, and kept again after going down a second time, because each review only read the
        // owner's patience. The season after a warning, failing again (short of the goal and the win target on a losing
        // record, or relegated on one) ends the job, whatever the patience or a rebuild year's shield.
        // The review of PR #392: failed means short of the goal, short of the win target and a losing record (a 34-28 season
        // that reached its 31-win target was "failed" under BeatTarget's 5-win margin and the 0.58 winning share).
        bool failed = relegated ? downAgainEarned : !continental && !deepRun && !champions && diff < 0 && winsVsTarget < 0 && wins < losses; // H372 review: a continental title isn't a failed season
        bool warningKept = !downAgain && WarningKept(job, season, firstSeason, graced, failedAgain: failed);
        // H483 (run 372): a coach the board trusted when the season began is warned before he's sacked (two "delighted" reviews,
        // confidence 100, then out at 9-18). Not after a relegation, and not twice running.
        double trustedFrom = job.SeasonStartSeason == season && job.SeasonStartConfidence is { } ts ? ts : beforeReview;
        // H563: nor is a coach the board never warned this season (no "The owner is concerned", no "under threat": Lietkabelis'
        // "reasonable" owner was satisfied at 10-26, raised the goal, and sacked at 10-26 with nothing said in between).
        bool unwarned = job.WarningLevel == 0;
        bool trusted = !relegated && (trustedFrom >= TrustedLine || unwarned) && !WarnedLastSeason(job, season);
        bool trustedForm = trustedFrom >= TrustedLine;
        bool onTheLine = !champions && !firstSeason && !graced && !winning && !continental && !deepRun && !shielded && !downOnRecord && job.Confidence < sackLine;
        bool sacked = downAgain || warningKept || (onTheLine && !trusted);
        bool trustedWarning = !sacked && onTheLine;
        if (trustedWarning) job.Confidence = Math.Max(job.Confidence, 20);
        if (deepRun && !sacked) job.Confidence = Math.Max(job.Confidence, DeepRunFloor);
        // The review of PR #245: the warning is decided before the floor, so a patient AD (sack line 20 or lower) still says it.
        bool graceWarning = !champions && graced && !firstSeason && job.Confidence < sackLine;
        if (graceWarning) job.Confidence = Math.Max(job.Confidence, 20);
        if (shielded && job.Confidence < 25 - (team.Owner.Patience - 10)) job.Confidence = Math.Max(job.Confidence, 20);
        // H567 (run 492): one weaker season after a great one isn't a crisis. The Spurs won the title (79), then reached a
        // conference final at 52-30 and read 25 ("It won't happen twice"); Phoenix went 55-27, then 41-41, and read 22. A pro
        // season the last one earned credit for, on a .500 record or better, ends "Under pressure" at worst, and "Stable"
        // after a conference final or better.
        // Review: eligibility and the verdict are two things. The floor holds whenever the season qualifies (the rise cap below
        // could pull a higher number under it); the verdict names the credit only when the floor is what kept him there.
        bool creditSeason = !sacked && !ctx.IsCollege && !relegated && protectedNow && job.ProtectedReason == "credit" && wins >= losses;
        bool creditFloored = creditSeason && job.Confidence < CreditFloor(achieved);
        if (creditSeason) job.Confidence = Math.Max(job.Confidence, CreditFloor(achieved));
        // Meet the goal, or beat the win target clearly, and next season is protected (critic review #5: a coach who won
        // the title at 59-23 was sacked the next May at 41-41).
        // K7 (run 115): a relegated season earns no protection, whatever the record.
        // H70 (run 268): a losing "show progress" season short of its target earns no shield (Tucson, 16-46 against 17).
        bool earned = !relegated && !savedByPlayoff && (j.BeatTarget || continental || (diff >= 0 && winsVsTarget >= -CreditWins && !shortProgress)
            // CS2 (run 126): in college, a regular season on target and a March run at least as far as the seed earns it too
            // (Kentucky went 25-2 and reached the Elite Eight as a 1-seed, then was sacked at 15-12 the next spring).
            || (ctx.IsCollege && seed > 0 && seedOver >= 0 && winsVsTarget >= 0));
        if (!sacked && earned) { job.ProtectedSeason = season + 1; job.ProtectedReason = "credit"; }
        if (firstSeason && job.Confidence < 25 - (team.Owner.Patience - 10)) job.Confidence = Math.Max(job.Confidence, 20);
        // H205 (run 203): a college coach's first season. A season at .500 or better costs at most FirstSeasonDropCap from
        // where it began, and a 20-win season with a tournament bid never ends in a final warning.
        if (ctx.IsCollege && firstSeason && !relegated)
        {
            double start0 = job.SeasonStartSeason == season && job.SeasonStartConfidence is { } s0 ? s0 : beforeReview;
            if (wins >= losses) job.Confidence = Math.Max(job.Confidence, start0 - FirstSeasonDropCap); // the review of #272: from the season's start, drift included
            if (wins >= FirstSeasonSafeWins && madnessRound >= 0) job.Confidence = Math.Max(job.Confidence, FirstSeasonSafeFloor);
        }
        // H582 (run 432): a pro coach's first season that reached the conference finals on a winning record is a disappointment
        // at most, never a final warning (Tyrell's OKC, 48-34 and a conference final against a title goal, read "final warning").
        // H699 (run 524): so is any first season that made the playoffs on a winning record (Bridgeport, tier 5's strongest,
        // went 28-22, top two in its division, against "win the championship" and read "Consider this a final warning").
        if (!sacked && firstSeason && !ctx.IsCollege && !relegated && madePost && wins > losses)
            job.Confidence = Math.Max(job.Confidence, FirstSeasonRunFloor);
        if (!sacked && firstSeason && !ctx.IsCollege && !relegated && achieved >= SeasonGoal.ConferenceFinals && wins >= losses)
            job.Confidence = Math.Max(job.Confidence, FirstSeasonRunFloor);
        if (champions && !sacked) job.Confidence = Math.Max(job.Confidence, TitleFloor);
        string owner = team.Owner.Name;
        // An exit needs a postseason the club was in (review of #178: a club that missed the playoffs read "playoff exit").
        bool reachedPost = ctx.IsCollege ? achieved >= SeasonGoal.Playoffs || madnessRound >= 0
            : (ctx.IsNabl || ctx.PlayoffTeams > 1) && achieved >= SeasonGoal.Playoffs;
        int ahead = (int)Math.Round(winsVsTarget * Math.Max(1.0, ctx.SeasonGames) / 82);
        // H137 (run 138): in college the words and the number agree with where the season began. A losing regular season is
        // never "Secure" (App State, 12-13, read Secure 95/100); a "delighted" season never ends below its start (Duke won the
        // title as a 1-seed and went 95 → 80); a "disappointed" one or "expected more" never above it (44 → 57).
        double seasonStart = job.SeasonStartSeason == season && job.SeasonStartConfidence is { } ss ? ss : beforeReview;
        // K40 (run 203): a college AD's confidence rises at most YearRiseCap over a season (Arizona State went 39 → 72 on
        // one more win, 15-15 against a 17-win target). A March run past the seed keeps its "content" floor.
        if (ctx.IsCollege && !sacked)
            job.Confidence = Math.Min(job.Confidence, Math.Max(Math.Max(seasonStart + YearRiseCap, champions ? TitleFloor : seedOver >= 1 ? ContentLine + 5 : 0),
                // The review of #272: a goal met never comes with a fall (H70), so the cap never takes back the season's drift.
                diff >= 0 ? beforeReview : 0));
        // H629 (run 452): the pros and clubs abroad too. Koshigaya's owner went 44 → 95 on a 29-31 season ("satisfied", a
        // show-progress goal of 24 wins). A season rises at most YearRiseCap, and a losing one never lifts confidence into
        // "Secure" (it never knocks a coach down to LosingCap either: a pro "satisfied" never comes with a fall, H70). A title,
        // a continental title, a Final Four run or a promotion keep their own floors and aren't capped.
        if (!ctx.IsCollege && !sacked && !champions && !continental && !deepRun && !up)
        {
            // A goal met on a winning record may still reach "content", however low the season began.
            // Nor does the cap pull a kept coach under the floors above (all at 30 or less).
            // H633 (run 456): a missed goal earns no per-win lift (Altiri Chiba 47 → 85 at 30-30, playoffs missed).
            job.Confidence = Math.Min(job.Confidence, Math.Max(Math.Max(RiseCeiling(seasonStart, wins >= losses && diff >= 0 ? winsVsTarget : 0, false), diff >= 0 && wins >= losses ? ContentLine + 5 : 0), 30));
            if (wins < losses) job.Confidence = Math.Min(job.Confidence, Math.Max(LosingCap, seasonStart));
            // H567 (run 492): the rise cap never takes back the credit floor (a season that began low still ends there).
            if (creditSeason) job.Confidence = Math.Max(job.Confidence, CreditFloor(achieved));
        }
        if (ctx.IsCollege && !sacked)
        {
            if (wins < losses) job.Confidence = Math.Min(job.Confidence, LosingCap);
            string first = Verdict();
            if (first.Contains(" is delighted", StringComparison.Ordinal))
                job.Confidence = Math.Max(job.Confidence, wins < losses ? Math.Min(seasonStart, LosingCap) : seasonStart);
            else if (first.Contains(" is disappointed", StringComparison.Ordinal) || first.Contains(" expected more", StringComparison.Ordinal)
                     || first.Contains(" wanted to see progress", StringComparison.Ordinal)
                     || declined && diff < 0 && first.Contains(" is content with ", StringComparison.Ordinal))   // H1047: new words, the same number
            {
                // The review of PR #204: never below the sack line (or the winning floor) once the coach has been kept, so a coach
                // who survived the review isn't left below the line by the words.
                double keep = Math.Min(job.Confidence, Math.Max(sackLine, winning ? 25 : 0));
                job.Confidence = Math.Max(Math.Min(job.Confidence, Math.Min(seasonStart, DisappointedCap)), keep);
            }
        }
        // H324 (run 375): the pros' words and number agree too. Phoenix's owner was "delighted" and went from 99 to 75.
        else if (!sacked)
        {
            string first = Verdict();
            if (first.Contains(" is delighted", StringComparison.Ordinal))
                job.Confidence = Math.Max(job.Confidence, wins < losses ? Math.Min(seasonStart, LosingCap) : seasonStart);
            else if (first.Contains(" is disappointed", StringComparison.Ordinal) || first.Contains(" expected more", StringComparison.Ordinal))
                job.Confidence = Math.Min(job.Confidence, DisappointedCap);
        }
        // H650 (run 492): only a "delighted" season lifts confidence into the top of the band. Juventus Utena went 69 → 92 on
        // "satisfied", Koshigaya 67 → 99 and Memphis BC to 100 on "pleased", Portland's AD 85 → 98 at 16-15. Any other word
        // ends at most at SatisfiedCeiling, or where the season began if that was higher (a goal met never comes with a fall).
        if (!sacked && !champions && !continental && !deepRun && !(up && !relegated) && !Verdict().Contains(" is delighted", StringComparison.Ordinal))
            job.Confidence = Math.Min(job.Confidence, Math.Max(SatisfiedCeiling, seasonStart));
        // H638 (run 501): a missed goal costs something even at the top of the band. BC Jonava (an impatient owner) went 23-13, first
        // in the LKL, lost in the first round with "win a playoff round" set, and stayed at 100. Below the band H70's rule stands
        // (a pro "satisfied" never comes with a fall); above it the season ends a few points under where it began.
        if (!ctx.IsCollege && !sacked && diff < 0 && !lateHire && !shielded && !firstSeason && !champions && !continental && !deepRun && !(up && !relegated) && seasonStart > SatisfiedCeiling)
            job.Confidence = Math.Min(job.Confidence, Math.Max(SatisfiedCeiling, seasonStart - MissedGoalTopCost));
        // H920 (run 568): a title, or going up, is something the owner's number shows: it ends above where the season began. The Spurs
        // lost two Finals and stood at 80, then won one and stood at 80; Fort Collins went up at 65 and stayed at 65.
        if (!sacked && !relegated && !(ctx.IsCollege && wins < losses))
        {
            double lift = champions || achieved == SeasonGoal.Title ? TitleLift : up ? PromotionLift : 0;
            if (lift > 0) job.Confidence = Math.Max(job.Confidence, Math.Min(100, Math.Max(seasonStart, beforeReview) + lift));
        }
        // H549: whatever the floors and the words did, a season that went backwards ends no higher than the last review left
        // the AD (or, in an older save, than this season began).
        // Review: never above where this season began either, and never below the floor a kept coach was just held at.
        double declineCeiling = Math.Min(job.LastReviewConfidence ?? seasonStart, seasonStart);
        if (declined && !sacked)
            job.Confidence = Math.Min(job.Confidence, Math.Max(declineCeiling, Math.Min(job.Confidence, Math.Max(sackLine, winning ? 25 : 0))));
        if (ctx.IsCollege)
        {
            job.LastReviewConfidence = job.Confidence;
            job.LastConferencePlace = conferencePlace > 0 ? conferencePlace : null;
            job.LastMadnessRound = madnessRound;
        }
        string verdict = relegated ? TellsTheDrop(Verdict()) : Verdict();
        // H302 (run 319): a coach kept at a low confidence after a failed season is told where he stands (Eleanor Kessler's
        // relegation review at 27 said nothing about the coach's future, while the first-season twin at 20 read "final warning").
        if (!sacked && !firstSeason && !graced && failed && job.Confidence < FutureLine && !SaysTheFuture(verdict))
            verdict = WithFuture(verdict, job.Confidence <= FinalWarningLine);
        // H562: the season after a final warning that missed the goal and the win target without failing outright (the Aces went
        // 31-31 against 38 in the rebuild year) doesn't wipe the warning: it stands, so the next failed season ends the job
        // (they went 27-35 the year after and read only "Next season has to be better").
        if (!sacked && !champions && !continental && !deepRun && !winning && !(madePost && winsVsTarget >= -CloseWins) // review: a winning or near-target playoff season lets it lapse
            && WarnedLastSeason(job, season) && !failed && diff < 0 && winsVsTarget < 0 && job.Confidence < FutureLine
            && !verdict.Contains("final warning", StringComparison.Ordinal))
            verdict = WarningStands(verdict);
        // H305: the warning given here is the one the next review keeps.
        if (!sacked && verdict.Contains("final warning", StringComparison.Ordinal)) job.WarnedSeason = season;
        lines.Add(verdict);
        return (sacked ? "You have been sacked" : "Season review", string.Join("\n", lines), sacked);

        string Slipped() => conferencePlace > 0 && lastPlace is { } lp0
            ? $", {Presentation.GameCalls.Ordinal(conferencePlace)} in the conference after {Presentation.GameCalls.Ordinal(lp0)} last season"
            : lastPct is { } p0 ? $", after winning {p0 * 100:0}% of the regular season last year" : "";
        string OwnPace() => $"your {mineW}-{mineL} {(winsVsTarget >= 0 ? "kept up with" : OnThePace() ? "matched" : "fell behind")} the target's pace ({TargetPace(e.TargetWins, mineW + mineL, ctx)})";

        // H803 (run 548): the printed pace is a whole number of wins, and your record is that number: "your 5-10 fell just short of
        // the target's pace (5-10)" argued with itself.
        bool OnThePace() => $"{mineW}-{mineL}" == TargetPace(e.TargetWins, mineW + mineL, ctx);

        // The games before you came (the hire's record) against your own.
        bool BetterThanFound() => job.HiredWins is { } bw && job.HiredLosses is { } bl && bw + bl > 0 && mineW + mineL > 0
            && mineW / (double)(mineW + mineL) > bw / (double)(bw + bl);

        string Verdict() => sacked && downAgain ? $"{owner} gave you a season to rebuild after the last relegation, and the club has gone down again. {owner} has decided to make a change. You have been sacked."
            : sacked && warningKept ? $"{owner} gave you a final warning last season, and {(relegated ? "the club has gone down" : TargetPhrase(wins, losses, e.TargetWins))}. {owner} has decided to make a change. You have been sacked."
            // H625 (run 500): a relegation on a losing record is the one sacking the board doesn't warn first (H483), so the
            // verdict says so. The Aces went up "delighted", came straight back down at 28-54, and read only "has decided to make
            // a change", a final warning two seasons old the only one they'd had.
            : sacked && relegated && wins < losses ? $"{owner} won't keep a coach who takes the club down on a losing record ({wins}-{losses}){(unwarned ? "; a relegation isn't warned first" : "")}. {owner} has decided to make a change. You have been sacked."
            : sacked ? $"{owner} has decided to make a change. You have been sacked."
            // H212 (run 212): a college coach can't be sacked after his first or second season (#1129), so the AD doesn't
            // threaten it: Providence's first-year coach read "final warning" at 11-19 and was kept two more seasons.
            : firstSeason && diff < 0 && job.Confidence <= 25 && ctx.IsCollege
                ? $"{owner} expected more from your first season. A new coach gets time to build, but next season has to show real progress. AD confidence: {job.Confidence:0}/100."
            // H580: the title first, then the promotion still owed.
            : titleStaysDown ? $"{owner} is delighted with the title, but the club stays down: go up next season. Board confidence: {job.Confidence:0}/100."
            : firstSeason && diff < 0 && job.Confidence <= 25 && !continental ? $"{owner} is giving you another season, but expects much better. Consider this a final warning."
            // H182 (run 176): a college coach's second season is never his last; the AD says so.
            : graceWarning ? $"{owner} is giving you a third season to turn the program around, but expects much better. Consider this a final warning. AD confidence: {job.Confidence:0}/100."
            : trustedWarning ? $"{owner} expected far more.{(trustedForm ? " What you did before this season has earned you one more." : "")} Consider this a final warning. {(ctx.IsCollege ? "AD" : "Board")} confidence: {job.Confidence:0}/100."
            : creditFloored && diff < 0 && !continental && !deepRun ? $"{owner} hasn't forgotten last season, and that bought you time: {wins}-{losses} is short of what was asked, but not a crisis. Board confidence: {job.Confidence:0}/100."
            : shielded && diff < 0 && job.Confidence <= 25 ? (job.ProtectedReason == "rebuild"
                ? $"{owner} accepts that this was a rebuilding year after relegation, but expects a promotion push next season."
                : $"{owner} hasn't forgotten last season, and that bought you time. It won't happen twice.")
            : downOnRecord ? $"{owner} gave you a season to rebuild after the last relegation, and the club has gone down again, on a winning record that met the target. {owner} is keeping you, but expects a promotion push next season. Consider this a final warning. Board confidence: {job.Confidence:0}/100."
            : relegated && rebuildYear ? $"{owner} gave you a season to rebuild after the last relegation, and the club has gone down again. Board confidence: {job.Confidence:0}/100."
            : relegated && e.Survive ? $"{owner} set one job, to stay up, and the club is going down. Board confidence: {job.Confidence:0}/100."
            : savedByPlayoff ? $"{owner} is relieved, not pleased: last in the division, and only the promotion playoff kept the club up. Board confidence: {job.Confidence:0}/100."
            // H591 (run 450): a continental season at the bottom of the table is never "delighted" (Zalgiris, 20th of 20 in the
            // EuroLeague, read "delighted" with the league). Review: only in place of a "delighted"; the other verdicts stand.
            : continentalRun is { Bottom: true } cr && !relegated && !midSeasonHire && job.Confidence >= ContentLine && (champions || up || diff >= 1)
                ? $"{owner} is pleased with the league{(champions ? " title" : "")}, but not with the {cr.Name} season. Board confidence: {job.Confidence:0}/100."
            : up && !relegated ? $"{owner} is delighted: the club goes up."
            // H372 (run 340): the league goal missed, but the club won its continent: the owner names the title first.
            : continental && diff < 0 ? $"{owner} is pleased with the {continentalTitle} title, though the league goal ({goalText}) wasn't met. Board confidence: {job.Confidence:0}/100."
            : continental ? $"{owner} is delighted: the {continentalTitle} title on top of the league goal."
            : deepRun && diff < 0 ? $"{owner} is proud of the {continentalRun!.Name} season, but the league goal ({goalText}) wasn't met. Board confidence: {job.Confidence:0}/100."
            : seedOver >= 1 ? $"{owner} is delighted with the March run: {SeedPhrase(seed)} {MarchPhrase(madnessRound)}. AD confidence: {job.Confidence:0}/100."
            // H346; H533 (run 390): the verdict names the title only. The result line above already says the rest ("stayed up,
            // won the championship, but only division winners go up"), and the verdict repeated it word for word.
            : champions ? $"{owner} is delighted: the team won the {(ctx.IsCollege ? "national championship" : ctx.IsNabl || ctx.PlayoffTeams > 1 ? "championship" : "league")}. Board confidence: {job.Confidence:0}/100."
            // H265 (run 375): a coach hired mid-season reads about his own games, never "the record was on target" at 29-53.
            : midSeasonHire && !relegated && lateHire && diff < 1 ? $"{owner} won't judge you on this season: you came too late ({mineW}-{mineL}). Board confidence: {job.Confidence:0}/100."
            : midSeasonHire && !relegated && diff < 1 ? (diff >= 0 ? winsVsTarget >= 0 || OnThePace() ? $"{owner} is pleased: the goal was met, and {OwnPace()}."
                // H803 (run 544): "content: the goal was met, and your 9-14 fell behind the target's pace" said two things at once.
                : e.Goal == SeasonGoal.Develop && !e.Survive && BetterThanFound() ? $"{owner} is content: {OwnPace()}, but it is better than the {job.HiredWins}-{job.HiredLosses} you took over."
                : $"{owner} is content: the goal was met, though {OwnPace()}."
                : winsVsTarget >= 0 || OnThePace() ? $"{owner} is encouraged: the goal was missed, but {OwnPace()}." : $"{owner} expected more: the goal was missed, and {OwnPace()}.") + $" Board confidence: {job.Confidence:0}/100."
            // K99 (run 554): first in the division and beaten in the promotion playoff is a near miss, not a "playoff exit".
            : wonDivision && !up && !relegated && diff < 0 && ctx.PyramidLevel == 2 && job.Confidence > FinalWarningLine
                ? $"{owner} is proud of the division title and sore about the promotion playoff: the {Names.Brand.Top} was one series away. Go up next season. Board confidence: {job.Confidence:0}/100."
            // H549 (run 417): a season that went backwards says so, whatever the target did.
            // H603 (run B4): "backwards" is a lower place and no March bid: "3rd in the conference after 1st" as a 1 seed, or "11th after 11th",
            // is a record that slipped.
            // H1047 (bug run B10): nor after the win target was beaten. Western Kentucky, 18-12 against 15 with prestige up, read "went backwards".
            : declined && diff < 0 && wins > e.TargetWins && job.Confidence >= ContentLine
                ? $"{owner} is content with {wins - e.TargetWins} {(wins - e.TargetWins == 1 ? "win" : "wins")} past the target, though the goal was missed and the record slipped: {wins}-{losses}{Slipped()}. AD confidence: {job.Confidence:0}/100."
            : declined && diff < 0 && (reachedPost || conferencePlace <= lastPlace || wins >= e.TargetWins)
                ? $"{owner} {(e.Goal == SeasonGoal.Develop ? "wanted to see progress" : "expected more")}, and the record slipped: {wins}-{losses}{Slipped()}{(wins >= e.TargetWins ? "" : $", short of the {e.TargetWins}-win target")}. AD confidence: {job.Confidence:0}/100."
            : declined && diff < 0
                ? $"{owner} {(e.Goal == SeasonGoal.Develop ? "wanted to see progress" : "expected more")}, and the program went backwards: {wins}-{losses}{Slipped()}{(wins >= e.TargetWins ? "" : $", short of the {e.TargetWins}-win target")}. AD confidence: {job.Confidence:0}/100."
            : declined && diff >= 0
                ? $"{owner} accepts the result, but the record slipped from last season: {wins}-{losses}{Slipped()}. AD confidence: {job.Confidence:0}/100."
            // CS2: a "build the program" season that missed the tournament well short of the target showed no progress.
            : ctx.IsCollege && e.Goal == SeasonGoal.Develop && diff < 0 && !reachedPost
                ? $"{owner} wanted to see progress, and {TargetPhrase(wins, losses, e.TargetWins)}{(wins >= e.TargetWins ? ", but the program missed the tournament" : "")}. AD confidence: {job.Confidence:0}/100."
            // H70 (run 268): the pros' "show progress" season that showed none says so, not "expected more".
            : !ctx.IsCollege && e.Goal == SeasonGoal.Develop && !e.Survive && diff < 0 && !relegated
                ? $"{owner} wanted to see progress, and {TargetPhrase(wins, losses, e.TargetWins)}{(sameLeaguePct is { } lp && wins / Math.Max(1.0, wins + losses) <= lp + 0.005 ? ", no better than last season" : "")}. Board confidence: {job.Confidence:0}/100."
            // H70 (run 117): the word follows the confidence. Cincinnati went 14-14 against a 21-win target and read "satisfied" at 32.
            // Run 188 (run 182's review, finding 3): at low confidence a goal met with a regular season past the target still
            // credits that season, so a 9-seed's Round of 32 never reads below the same team's Round of 64 exit ("pleased with
            // the regular season … hoped to go further").
            : diff >= 0 && job.Confidence < ContentLine && ctx.IsCollege && !e.Survive && j.BeatTarget
                ? $"{owner} is pleased with the regular season ({ahead} {(ahead == 1 ? "win" : "wins")} past the target), and {(seed > 0 && madnessRound >= 0 && seedOver > 0 ? $"{(MarchPhrase(madnessRound) is var mp && mp.StartsWith("in the ", StringComparison.Ordinal) ? "reaching " + mp[3..] : mp)} as {SeedPhrase(seed)} beat expectations" : "the goal was met")}, but there is ground to make up. AD confidence: {job.Confidence:0}/100."
            : diff >= 0 && job.Confidence < ContentLine ? (winsVsTarget < 0
                ? $"{owner} accepts that the goal was met, but the record fell short of the {e.TargetWins}-win target. Board confidence: {job.Confidence:0}/100."
                : $"{owner} accepts the result, but there is ground to make up. Board confidence: {job.Confidence:0}/100.")
            // H607 (run 444): past the goal but short of the win target is "pleased", not "delighted" (Phoenix 37-45 against 39).
            : diff >= 1 && !relegated && !ctx.IsCollege && winsVsTarget < 0
                ? $"{owner} is pleased the goal was beaten, though the record fell short of the {e.TargetWins}-win target. Board confidence: {job.Confidence:0}/100."
            // H634 (run 456): a losing record that only met its win target isn't a delight (Charlotte, 34-48 twice, target 34).
            : diff >= 1 && !relegated && !ctx.IsCollege && wins < losses && ahead < PleasedPastTarget   // review: per 82, as the rest of the verdicts
                ? $"{owner} is satisfied: the goal was met, but {wins}-{losses} is still a losing record{(sameLeaguePct is { } lp2 && wins / Math.Max(1.0, wins + losses) <= lp2 + 0.005 ? ", no better than last season" : "")}. Board confidence: {job.Confidence:0}/100."
            : diff >= 1 && !relegated ? $"{owner} is delighted."
            // H188 (run 182): half a college step past the goal (the Elite Eight against a Sweet 16 goal) is a goal beaten,
            // not "about what the seed promised" (Florida, a 2-seed, read "hoped for more").
            : diff > 0 && ctx.IsCollege ? $"{owner} is pleased: {result}, past the goal ({goalText}). AD confidence: {job.Confidence:0}/100."
            // H137 (run 138): Miami missed its 20-win target and March at 18-11 and read "satisfied" with nothing else.
            // H188 (run 182): the goal met with a regular season clearly past the target is better than "satisfied" (a 2-seed's
            // Elite Eight read "satisfied" while a round less read "pleased with the regular season").
            // H618 (run 492): the reason first. Wofford read "pleased: missed March Madness, and the regular season was 4 wins past the target".
            : diff == 0 && ctx.IsCollege && j.BeatTarget && !reachedPost ? $"{owner} is pleased: the regular season was {ahead} {(ahead == 1 ? "win" : "wins")} past the target, though the team missed March Madness. AD confidence: {job.Confidence:0}/100."
            : diff == 0 && ctx.IsCollege && j.BeatTarget ? $"{owner} is pleased: {result}, and the regular season was {ahead} {(ahead == 1 ? "win" : "wins")} past the target. AD confidence: {job.Confidence:0}/100."
            // K40 (run 203): "satisfied" short of the target needs a winning record or a miss of a win at most; otherwise the
            // AD wanted to see progress (Arizona State, 15-15 against 17, 5-14 in the Big 12, read "satisfied" at 72).
            : diff == 0 && ctx.IsCollege && wins < e.TargetWins && wins <= losses && e.TargetWins - wins > 1
                ? $"{owner} wanted to see progress, and {TargetPhrase(wins, losses, e.TargetWins)}{(reachedPost ? "" : " and the team missed the tournament")}. AD confidence: {job.Confidence:0}/100."
            // H695 (run B4): a goal met in March is met: Creighton made it and read "sees progress, but wants more".
            : diff == 0 && ctx.IsCollege && reachedPost && e.Goal != SeasonGoal.Develop && wins < e.TargetWins && wins > losses
                ? $"{owner} is satisfied: the goal was met, though {TargetPhrase(wins, losses, e.TargetWins)}. AD confidence: {job.Confidence:0}/100."
            : diff == 0 && ctx.IsCollege && wins < e.TargetWins ? $"{owner} sees progress, but wants more: {TargetPhrase(wins, losses, e.TargetWins)}{(reachedPost ? "" : " and the team missed the tournament")}. AD confidence: {job.Confidence:0}/100."
            // H70 (run 268): a pro "develop" season a win short is progress, and the verdict names the target it missed.
            : diff == 0 && !relegated && !ctx.IsCollege && e.Goal == SeasonGoal.Develop && !e.Survive && wins < e.TargetWins
                ? $"{owner} sees progress{(lastPct is { } gp && wins - gp * (wins + losses) is var gainRaw && gainRaw >= ProgressGainWins && (int)Math.Floor(gainRaw) is var gain ? $" ({gain} more wins than last season)" : "")}, but wants more: {TargetPhrase(wins, losses, e.TargetWins)}."
            // H607 (run 444): the goal met with the record well past the target is "pleased" (Phoenix 52-30 against 46 read "satisfied").
            : diff == 0 && !relegated && !ctx.IsCollege && wins - e.TargetWins >= PleasedPastTarget   // review: real wins, not per 82
                ? $"{owner} is pleased: the goal was met, and the record beat the {e.TargetWins}-win target by {wins - e.TargetWins}. Board confidence: {job.Confidence:0}/100."
            // H982 (run 580): the pros' twin of K40: 28-54 against 44 met "top three in the division" and read a bare "satisfied".
            : diff == 0 && !relegated && !ctx.IsCollege && !e.Survive && winsVsTarget <= -FarShort && wins < losses
                ? $"{owner} accepts that the goal was met, but {wins}-{losses} is {e.TargetWins - wins} wins short of the target. Board confidence: {job.Confidence:0}/100."
            : diff == 0 && !relegated ? $"{owner} is satisfied."
            // H70: the verdict follows the whole season, so a record well past the target isn't met with "expected more".
            : relegated && wins > losses ? $"{owner} is disappointed: a winning record wasn't enough to stay up, last in the division. Board confidence: {job.Confidence:0}/100."
            // H137: a college season is told by March as well. An early exit for the seed is a disappointment, however good
            // the regular season; a run as far as the seed promised is close to par.
            : earlyExit && !relegated ? $"{owner} is disappointed: {SeedPhrase(seed)} {ExitPhrase(madnessRound)} is well short of what the seed promised{(j.BeatTarget ? ", whatever the regular season did" : "")}. AD confidence: {job.Confidence:0}/100."
            // H188 (run 182): an exit a round before the seed's mark is short of it, and never reads better than a run as far as
            // the seed promised (Duke, a 1-seed out in the Sweet 16, read "pleased"; North Carolina, out in the Elite Eight,
            // "hoped for more"). The regular season is still credited in the line.
            : shortOfSeed && !relegated ? $"{owner} is disappointed: {SeedPhrase(seed)} {ExitPhrase(madnessRound)} falls short of what the seed promised{(j.BeatTarget ? $", though the regular season was {ahead} {(ahead == 1 ? "win" : "wins")} past the target" : "")}. AD confidence: {job.Confidence:0}/100."
            : onPar && !relegated && j.BeatTarget ? $"{owner} is pleased with the regular season ({ahead} {(ahead == 1 ? "win" : "wins")} past the target), and {SeedPhrase(seed)} {ExitPhrase(madnessRound)} is about what the seed promised, though the goal was to {goalText}. AD confidence: {job.Confidence:0}/100."
            : onPar && !relegated ? $"{owner} hoped for more, but {SeedPhrase(seed)} {ExitPhrase(madnessRound)} is about what the seed promised{(e.March == null && e.Stretch != true ? "" : $", though the goal was to {goalText}")}. AD confidence: {job.Confidence:0}/100."
            // H622 (run 450): the goal was missed, so the regular season is "satisfied" at most, and the verdict names the goal.
            // H731 (run 532): a lost Finals isn't a "playoff exit".
            : lostFinals && winsVsTarget >= 0 ? $"{owner} is proud of the run and sore about the end: one series short of the title, {(j.BeatTarget ? $"with the regular season {ahead} {(ahead == 1 ? "win" : "wins")} past the target" : "with the regular season on target")}. Board confidence: {job.Confidence:0}/100."
            : lostFinals && winsVsTarget >= -5 ? $"{owner} is proud of the run: one series short of the title, though {wins}-{losses} fell short of the {e.TargetWins}-win target. Board confidence: {job.Confidence:0}/100."
            : !relegated && j.BeatTarget ? $"{owner} is satisfied with the regular season ({ahead} {(ahead == 1 ? "win" : "wins")} past the target), but the goal was to {goalText}. Board confidence: {job.Confidence:0}/100."
            : lastFourExit && winsVsTarget >= 0 ? $"{owner} is disappointed to go out one round from the final; the regular season was on target. Board confidence: {job.Confidence:0}/100."
            : !relegated && winsVsTarget >= 0 ? (reachedPost
                ? $"{owner} is disappointed with the {(ctx.IsCollege ? "tournament" : "playoff")} exit; the regular season was on target. Board confidence: {job.Confidence:0}/100."
                : $"{owner} is disappointed to fall short of the goal, though the record was on target. Board confidence: {job.Confidence:0}/100.")
            // H70 (run 123): a playoff team close to its target keeps the board's backing, and the verdict says so. H612 (run 503):
            // the words follow the run ("made the playoffs" undersold a conference final).
            : !relegated && madePost && winsVsTarget >= -CloseWins && job.Confidence >= 50
                ? $"{owner} hoped for more, but the team {(ctx.IsCollege ? "made the tournament" : !reachedPost ? "finished in the top half" : achieved >= SeasonGoal.ConferenceFinals ? "went deep in the playoffs" : achieved >= SeasonGoal.SecondRound ? "won a playoff round" : "made the playoffs")}, {(e.TargetWins - wins >= 1 ? $"{e.TargetWins - wins} {(e.TargetWins - wins == 1 ? "win" : "wins")} short of" : "close to")} the {e.TargetWins}-win target and still has the {(ctx.IsCollege ? "AD's" : "board's")} backing. Board confidence: {job.Confidence:0}/100."
            : $"{owner} expected more. Board confidence: {job.Confidence:0}/100.";
    }

    /// <summary>H302 (run 319): at or below this confidence a coach kept after a failed season gets a final warning (the
    /// first-season rule's 25).</summary>
    public const double FinalWarningLine = 25;

    /// <summary>H650 (run 492): the most a season whose verdict isn't "delighted" ends on, unless it began higher ("Secure", short of the top).</summary>
    public const double SatisfiedCeiling = 80;
    /// <summary>H638 (run 501): what a missed goal costs a coach whose season began above <see cref="SatisfiedCeiling"/>.</summary>
    public const double MissedGoalTopCost = 8;

    /// <summary>H567 (run 492): the least confidence a winning season after a season of credit leaves: "Stable" after a
    /// conference final or better, "Under pressure" otherwise.</summary>
    public static double CreditFloor(SeasonGoal achieved) => achieved >= SeasonGoal.ConferenceFinals ? 50 : 35;

    /// <summary>H305 (run 319): whether last season's review at this job gave a final warning.</summary>
    public static bool WarnedLastSeason(JobState job, int season) => job.WarnedSeason != 0 && job.WarnedSeason == season - 1;

    /// <summary>
    /// H305 (run 319): the review after a final warning keeps it. A season that failed again ends the job; a new coach's
    /// first season and a college coach's protected years (<see cref="CollegeGraced"/>) never do.
    /// </summary>
    public static bool WarningKept(JobState job, int season, bool firstSeason, bool graced, bool failedAgain) =>
        failedAgain && !firstSeason && !graced && WarnedLastSeason(job, season);

    /// <summary>H302: whether a verdict already says what the coach's future is.</summary>
    public static bool SaysTheFuture(string verdict) =>
        verdict.Contains("final warning", StringComparison.Ordinal) || verdict.Contains("won't happen twice", StringComparison.Ordinal)
        || verdict.Contains("next season", StringComparison.Ordinal) || verdict.Contains("third season", StringComparison.Ordinal)
        || verdict.Contains("sacked", StringComparison.Ordinal);

    /// <summary>H302: below this confidence a kept coach after a failed season is told his future (a final warning at
    /// <see cref="FinalWarningLine"/> or under; above it, that next season has to be better).</summary>
    public const double FutureLine = 40;

    /// <summary>H562: "… The final warning stands." before the confidence line.</summary>
    public static string WarningStands(string verdict)
    {
        const string stands = " The final warning stands.";
        foreach (var mark in new[] { " Board confidence:", " AD confidence:" })
        {
            int at = verdict.IndexOf(mark, StringComparison.Ordinal);
            if (at >= 0) return verdict[..at] + stands + verdict[at..];
        }
        return verdict + stands;
    }

    /// <summary>H302: "… Consider this a final warning." (or "… Next season has to be better.") before the confidence line.</summary>
    public static string WithFuture(string verdict, bool finalWarning)
    {
        string warn = finalWarning ? " Consider this a final warning." : " Next season has to be better.";
        foreach (var mark in new[] { " Board confidence:", " AD confidence:" })
        {
            int at = verdict.IndexOf(mark, StringComparison.Ordinal);
            if (at >= 0) return verdict[..at] + warn + verdict[at..];
        }
        return verdict + warn;
    }

    /// <summary>H243 (run 240): every relegation says the club is going down. A .500 season (the Aces, 31-31, last in the
    /// division) fell through to a bare "expected more" with nothing about the drop.</summary>
    public static string TellsTheDrop(string verdict)
    {
        if (verdict.Contains("going down", StringComparison.Ordinal) || verdict.Contains("gone down", StringComparison.Ordinal)
            || verdict.Contains("stay up", StringComparison.Ordinal) || verdict.Contains("relegat", StringComparison.OrdinalIgnoreCase))
            return verdict;
        foreach (var mark in new[] { " Board confidence:", " AD confidence:", " You have been sacked." })
        {
            int at = verdict.IndexOf(mark, StringComparison.Ordinal);
            if (at >= 0) return verdict[..at] + " The club is going down." + verdict[at..];
        }
        return verdict + " The club is going down.";
    }

    /// <summary>K20 (run 144): a record against the win target, worded by the margin: "reached" at or past it, "just short"
    /// within two wins, "well short" beyond (Providence read "15-17 is well short of the 15-win target").</summary>
    public static string TargetPhrase(int wins, int losses, int target) =>
        wins >= target ? $"{wins}-{losses} reached the {target}-win target"
        : target - wins <= 2 ? $"{wins}-{losses} is just short of the {target}-win target"
        // H185 (run 176): 3-4 wins short is short, not "well short" (Virginia Tech's 16-14 against 19).
        : target - wins <= 4 ? $"{wins}-{losses} is {target - wins} wins short of the {target}-win target"
        : $"{wins}-{losses} is well short of the {target}-win target";

    /// <summary>CS2: "an 8-seed", "an 11-seed", "a 1-seed".</summary>
    public static string SeedPhrase(int seed) => (seed is 8 or 11 or 18 ? "an " : "a ") + $"{seed}-seed";

    /// <summary>H137 (run 133): where a March run ended, as an exit ("a 1-seed out in the Round of 32").</summary>
    public static string ExitPhrase(int madnessRound) => madnessRound switch
    {
        >= 7 => "winning the national championship",
        6 => "beaten in the national final",
        5 => "out in the Final Four",
        4 => "out in the Elite Eight",
        3 => "out in the Sweet 16",
        2 => "out in the Round of 32",
        0 => "out in the First Four",
        _ => "out in the Round of 64",
    };

    /// <summary>CS2: where a March run ended, after the seed ("an 8-seed in the Sweet 16").</summary>
    public static string MarchPhrase(int madnessRound) => madnessRound switch
    {
        7 => "winning the national championship",
        6 => "in the national final",
        5 => "in the Final Four",
        4 => "in the Elite Eight",
        3 => "in the Sweet 16",
        2 => "winning a game",
        _ => "in the field",
    };

    /// <summary>A club's standing when hiring: the better the squad and the bigger the spending, the higher the bar; overseas leagues are easier to get into.</summary>
    public static double Prestige(League league, Team team) => Prestige(LeagueContext.Nabl(league), team);
    public static double Prestige(LeagueContext ctx, Team team) => 25 + (1 - ctx.Fraction(ProjectedRank(ctx, team))) * 45 + ctx.PrestigeOffset;

    /// <summary>Chance a club hires you: your reputation against its prestige.</summary>
    public static double HireChance(Coach coach, League league, Team team) => HireChance(coach, LeagueContext.Nabl(league), team);
    public static double HireChance(Coach coach, LeagueContext ctx, Team team) => 1 / (1 + Math.Exp(-(coach.Reputation - Prestige(ctx, team) + 8) / 7));

    /// <summary>H490 (run 375): the chance a computer club drops a coach who met his target with a clearly winning record.</summary>
    public const double WinnerSackChance = 0.005;

    /// <summary>CS9 (run 191): a college coach who met his win target is let go only rarely (an AD's change of direction).</summary>
    public const double CollegeBaseSackChance = 0.015;

    /// <summary>
    /// The coaching carousel for computer-run teams at the end of a season: owners who expected more may fire their
    /// coach (impatient owners more readily). Returns the teams that changed coach.
    /// </summary>
    public static List<Team> AiSeasonChanges(League league, Standings standings, Rng rng, int? humanTeamId, Func<Team, bool>? champion = null) =>
        AiSeasonChanges(LeagueContext.Nabl(league), t => standings[t].Wins, rng, humanTeamId, league.Season, champion: champion);

    /// <param name="baseChance">The chance a coach who met his target is let go anyway (CS9, run 191: college passes
    /// <see cref="CollegeBaseSackChance"/>, so a 23-9 coach is rarely fired; the pros keep 4%).</param>
    /// <param name="champion">H876 (run 558): whether a club won a title this season. A champion's coach is never let go, as in your own review
    /// (one champion in eight changed coach the day it won); the draw is still taken.</param>
    public static List<Team> AiSeasonChanges(LeagueContext ctx, Func<Team, int> wins, Rng rng, int? humanTeamId, int season, double baseChance = 0.04, Func<Team, bool>? champion = null)
    {
        var fired = new List<Team>();
        foreach (var t in ctx.Teams.Where(t => t.Id != humanTeamId))
        {
            var e = SetExpectations(ctx, t, season);
            if (rng.Chance(champion?.Invoke(t) == true ? 0 : SeasonSackChance(ctx, t, e.TargetWins, wins(t), baseChance))) fired.Add(t);
        }
        return fired;
    }

    /// <summary>The chance a computer club lets its coach go at the season's end, from its wins against its target (run 527: moved out
    /// of <see cref="AiSeasonChanges(LeagueContext, Func{Team, int}, Rng, int?, int, double)"/> unchanged, so the hot seat board shows the rule itself).</summary>
    public static double SeasonSackChance(LeagueContext ctx, Team t, int targetWins, double wins, double baseChance = 0.04)
    {
        double shortfall = Math.Max(0, targetWins - wins) * 82.0 / Math.Max(1, ctx.SeasonGames);
        // H490 (run 375): a winning coach who met his target isn't let go by lot (58-win Detroit's was); the draw itself stays.
        double lot = shortfall <= 0 && wins >= WinningRecord * ctx.SeasonGames ? Math.Min(baseChance, WinnerSackChance) : baseChance;
        return Math.Clamp(lot + shortfall * 0.025 * (1.3 - t.Owner.Patience / 40.0), 0, 0.7);
    }
}

/// <summary>
/// H312/H291 (run 500): owners' names for one world. The first and last name are the two draws the owner always took from his
/// club's stream (so his patience, ambition and the coach drawn after them are unchanged); a clash re-draws from a stream of
/// its own.
/// </summary>
internal sealed class OwnerNames
{
    private readonly HashSet<string> _full = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _lastByCountry = new(StringComparer.Ordinal);
    private const int Tries = 24;
    /// <summary>H939 (run 570): today's professionals, whose names a coach doesn't share.</summary>
    public HashSet<string> Players { get; } = new(StringComparer.Ordinal);
    /// <summary>H939: a name an owner or a player has.</summary>
    public bool Taken(string name) => _full.Contains(name) || Players.Contains(name);

    public void Hold(string? name, string country)
    {
        if (string.IsNullOrEmpty(name)) return;
        _full.Add(name);
        int sp = name.IndexOf(' ');
        if (sp > 0) Lasts(country).Add(Names.Written.Plain(name[(sp + 1)..]));
    }

    /// <summary>H939: a coach's name: no later owner takes the whole of it (his surname stays free).</summary>
    public void HoldFull(string name) => _full.Add(name);

    private HashSet<string> Lasts(string country) =>
        _lastByCountry.TryGetValue(country, out var l) ? l : _lastByCountry[country] = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>H721 (run 528): nor a name one of the club's own players has (<paramref name="squad"/>).</summary>
    public string Draw(Rng rng, string country, ulong seed, int teamId, IEnumerable<Player> squad)
    {
        var players = squad.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var (firsts, lasts) = Board.OwnerPool(country);
        string first = rng.Pick(firsts), last = rng.Pick(lasts);
        var taken = Lasts(country);
        bool Used(string f, string l) => $"{f} {l}" is var n && (_full.Contains(n) || players.Contains(n)) || Names.Written.Full(country, f, l) is var w && (_full.Contains(w) || players.Contains(w));
        var side = new Rng(seed ^ 0x4F574E45524EUL ^ (ulong)(uint)teamId * 0x9E3779B97F4A7C15UL);
        for (int k = 0; k < Tries && (taken.Contains(last) || Used(first, last) || Generation.NamePool.SameName(first, last)); k++)
        {
            last = side.Pick(lasts);
            if (k % 3 == 2) first = side.Pick(firsts);
        }
        for (int k = 0; k < Tries && (Used(first, last) || Generation.NamePool.SameName(first, last)); k++)
            (first, last) = (side.Pick(firsts), side.Pick(lasts));
        string name = Names.Written.Full(country, first, last);   // H275 (run B14): drawn plain, written as his country writes it
        _full.Add(name);
        taken.Add(last);
        return name;
    }
}

