using Hardwood.Core.Season;

namespace Hardwood.Core.International;

/// <summary>A federation's offer of its head coach's job (I6a, run 214, #108). Open until <see cref="Expires"/>.</summary>
public sealed record NationalOffer(string Code, string Name, int Rank, DateOnly Made, DateOnly Expires);

/// <summary>N6b (run 433): your application for an open national job; the federation answers on <see cref="ReplyOn"/>
/// (<see cref="Answer"/> null until then).</summary>
public sealed record NationalApplication(string Code, string Name, int Rank, DateOnly Sent, DateOnly ReplyOn, bool? Answer = null, bool Withdrawn = false);

/// <summary>One finished spell in charge of a national team.</summary>
public sealed record NationalSpell(string Code, string Name, DateOnly From, DateOnly To, bool Sacked = false);

/// <summary>
/// International plan I6a (run 214, #108): the human coach's national-team job, alongside a club (or college) job. Saved inside
/// <see cref="InternationalHistory"/> as an optional field, so older saves load with no job and no offers.
/// </summary>
public sealed class NationalCoaching
{
    /// <summary>The nation you coach (its FIBA code), or null.</summary>
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public DateOnly? Since { get; set; }
    /// <summary>Your twelve, by player id. Empty means the federation's best twelve. A pick who isn't available on a game day
    /// (injured, too young, gone from the world) is replaced by the federation's next best for that event.</summary>
    public List<int> Picks { get; set; } = new();
    public List<NationalOffer> Offers { get; set; } = new();
    /// <summary>The last October the federations were asked (one round of offers a year).</summary>
    public int LastOfferYear { get; set; }
    public List<NationalSpell> Past { get; set; } = new();
    /// <summary>I6b (run 215): your nation's window games played on their day (live or by your assistant), until the window is
    /// played; then they are in its record. Kept for the window being played only.</summary>
    public List<CoachedGame> Games { get; set; } = new();
    /// <summary>I6b: how your national results have moved your reputation, all told (shown on the International page).</summary>
    public double ReputationEarned { get; set; }
    /// <summary>I6b: the federation's verdicts, newest last ("2027 World Cup: out in the quarter-finals, seeded 6th · satisfied").</summary>
    public List<string> Verdicts { get; set; } = new();
    /// <summary>N1 (run 323): your national team's own tactic, rotation and captains, used in every game it plays. Null until you
    /// first open it (older saves too): the federation's default, as before.</summary>
    public NationalSetup? Setup { get; set; }
    /// <summary>N3a (run 326): the summer's own day while the calendar walks your nation's summer tournament (null otherwise; older
    /// saves too). The summer jump starts from it, as it would have without the tournament.</summary>
    public DateOnly? SummerHeldOn { get; set; }
    /// <summary>N3a review (run 326): your club's level and league before the summer's end (promotion and relegation are already
    /// done when the tournament holds the summer), so the summer's last step after a reload still says it and protects a rebuild.</summary>
    public int? SummerLevelBefore { get; set; }
    public string? SummerLeagueBefore { get; set; }
    /// <summary>L5 (run 485): your club's revenue and wage budget before the summer's moves, for the promotion or relegation
    /// message after a held summer (optional; older saves have none and the message leaves the money out).</summary>
    public long? SummerRevenueBefore { get; set; }
    public long? SummerBudgetBefore { get; set; }
    /// <summary>N3a review: the tournament holding the summer and your next game day, for the top bar (no replay to read them).</summary>
    public string? SummerTitle { get; set; }
    public DateOnly? SummerNextDay { get; set; }
    /// <summary>N2 (run 334): the call-up for the event your nation plays next (provisional squad, twelve, deadline), or null.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NationalCallUp? CallUp { get; set; }
    /// <summary>N2: morale lines from call-ups and cuts, by player id (pruned once past).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<CallUpLine> CallUpLines { get; set; } = new();
    /// <summary>N2 review: <see cref="CallUpLines"/> as saved (left out when empty, so a save without them is as before).</summary>
    [System.Text.Json.Serialization.JsonPropertyName("CallUpLines")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<CallUpLine>? CallUpLinesSaved { get => CallUpLines.Count == 0 ? null : CallUpLines; set => CallUpLines = value ?? new(); }

    /// <summary>N4 (run 335): your nation's window games on a day your club or program also plays that you chose to coach
    /// yourself (<see cref="Season.GameSession.ClashId"/>); your assistant takes the club's game. Any other clash is the club's (as
    /// before N4). Pruned once the window is played.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<string> CoachNation { get; set; } = new();
    /// <summary>N4: <see cref="CoachNation"/> as saved (left out when empty, so a save without a choice is as before).</summary>
    [System.Text.Json.Serialization.JsonPropertyName("CoachNation")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? CoachNationSaved { get => CoachNation.Count == 0 ? null : CoachNation; set => CoachNation = value ?? new(); }

    /// <summary>Run 366: clash days you chose to spend with the club (an undecided clash is the club's too, but isn't in here).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? CoachClub { get; set; }
    /// <summary>Run 366: games played for your nation while you've coached it, by player id (the call-up page's Caps).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? Caps { get; set; }
    /// <summary>Run 366: the twelve of your last qualifying window, to start the next one from.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? LastTwelve { get; set; }

    /// <summary>Run 420 (`danny-pick-every-squad-dec12`): your last U23 twelve (the U23 Nations Cup's "Last twelve"). Never the
    /// senior picks. Left out of the save when null (older saves load with none).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? U23Picks { get; set; }
    /// <summary>Run 420: the twelve you named for an event played whole at the summer's jump (an Olympic qualifying tournament,
    /// the U23 Nations Cup), by key ("OQT2028", "U232030": <see cref="CallUps.QualifyingKey"/>, <see cref="CallUps.U23Key"/>), until it is played.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, List<int>>? EventTwelves { get; set; }

    /// <summary>Run 421 (`danny-pick-every-squad-dec12` part 2): your U23 side's own tactic, rotation and captains, apart from
    /// <see cref="Setup"/>. Null until you first change it (older saves too): the engine's own plan, as before.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NationalSetup? U23Setup { get; set; }

    /// <summary>Run 420: the twelve named for one of those events, as the teams' picks (null when none is named).</summary>
    public IReadOnlyDictionary<string, IReadOnlyCollection<int>>? EventPicks(string key) =>
        Code != null && EventTwelves != null && EventTwelves.TryGetValue(key, out var t) && t.Count > 0
            ? new Dictionary<string, IReadOnlyCollection<int>> { [Code] = t } : null;

    /// <summary>Run 366: everything that belongs to one nation's spell.</summary>
    public void ClearSpell() { CoachNation.Clear(); CoachClub = null; Caps = null; LastTwelve = null; U23Picks = null; EventTwelves = null; U23Setup = null; }

    /// <summary>N6b (run 433): your applications for open national jobs this national year (null when none; older saves too).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<NationalApplication>? Applications { get; set; }
    /// <summary>N6b review: the national year's open jobs (FIBA codes), fixed on its first day so the list doesn't move with the
    /// ranking during the year; <see cref="OpenYear"/> is the year they're for. Null on older saves until the next day is played.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? OpenJobs { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int OpenYear { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public bool IsEmpty => Applications == null && OpenJobs == null && Code == null && SummerHeldOn == null && SummerLeagueBefore == null && Offers.Count == 0 && LastOfferYear == 0 && Past.Count == 0;

    /// <summary>The picks to apply when the teams are built: your nation's twelve, or none.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyDictionary<string, IReadOnlyCollection<int>>? Overrides => OverridesFor(window: false);

    /// <summary>N2 (run 334): the picks for a full build (a summer call-up's twelve, else your picks) or a window's build (a window
    /// call-up's twelve, else your picks). A window's call-up never changes the summer twelve, and the reverse.</summary>
    public IReadOnlyCollection<int>? StandbyFor(bool window) =>
        Code != null && CallUp is { Twelve.Count: > 0, Senior: true } c && c.Summer != window ? c.Provisional : null;

    public IReadOnlyDictionary<string, IReadOnlyCollection<int>>? OverridesFor(bool window) =>
        Code == null ? null
        : CallUp is { Twelve.Count: > 0, Senior: true } c && c.Summer != window ? new Dictionary<string, IReadOnlyCollection<int>> { [Code] = c.Twelve }
        : Picks.Count > 0 ? new Dictionary<string, IReadOnlyCollection<int>> { [Code] = Picks } : null;
}

/// <summary>
/// I6a (run 214, #108): who calls, and when. Once a year, from Oct 15 (after the college summer's jump and before the November
/// window), a coach without a national team hears from up to two federations. Your reputation decides how high up the ranking the
/// calls come from: smaller nations first. The draw has its own stream (the seed and the year), so no shared stream moves.
/// </summary>
public static class NationalJob
{
    public const int OfferMonth = 10, OfferDay = 15, OfferDays = 21, MaxOffers = 2;
    /// <summary>How far below the best nation that would call the offers may come from.</summary>
    public const int Band = 12;

    /// <summary>The best world rank whose federation would call a coach of this reputation: 30 (a new coach) → 36th,
    /// 50 → 26th, 70 → 16th, 90 → 6th, 100 → 1st.</summary>
    public static int BestRankFor(double reputation) => Math.Clamp((int)Math.Round(1 + (100 - Math.Clamp(reputation, 0, 100)) * 0.5), 1, 999);

    /// <summary>N6b (run 433): open jobs a national year, applications a year, and the days a federation takes to answer.</summary>
    public const int OpenJobs = 6, MaxApplications = 3, ReplyDays = 7;
    /// <summary>N6b: an application lands up to this many places above where a federation would call you; another
    /// <see cref="ApplyReach"/> places above that, it's a coin the federation tosses (its own hash).</summary>
    public const int ApplyReach = 6;

    /// <summary>N6b: 1 when a federation of this rank takes an applicant whose calls come from <paramref name="bestRank"/> down;
    /// 0.5 a stretch further up; 0 beyond.</summary>
    public static double ApplyChance(int rank, int bestRank) =>
        rank >= bestRank - ApplyReach ? 1.0 : rank >= bestRank - 2 * ApplyReach ? 0.5 : 0.0;

    /// <summary>N6b: the federation's answer, from its own hash of the seed, the nation and the national year (no shared draw).</summary>
    public static bool Accepts(int rank, int bestRank, ulong seed, string code, int year)
    {
        double chance = ApplyChance(rank, bestRank);
        if (chance >= 1.0) return true;
        if (chance <= 0) return false;
        return Hash(seed, code, year, 0xA991) % 1000 < (ulong)(chance * 1000);
    }

    /// <summary>
    /// N6b (run 433): this national year's open jobs: <see cref="OpenJobs"/> ranked nations, a third of them from the world's top
    /// 24 and the rest from below, picked by each nation's own hash of the seed and the year (no shared draw). A nation that sacked
    /// you this year isn't among them.
    /// </summary>
    public static List<NationalTeam> Vacancies(IReadOnlyList<NationalTeam> ranked, ulong seed, int year, string? exclude = null)
    {
        var teams = ranked.Where(t => t.Rank > 0 && t.Nation.Code != exclude).ToList();
        IEnumerable<NationalTeam> Pick(IEnumerable<NationalTeam> from, int n) =>
            from.OrderBy(t => Hash(seed, t.Nation.Code, year, 0x0B3E)).ThenBy(t => t.Rank).Take(n);
        int top = OpenJobs / 3;
        return Pick(teams.Where(t => t.Rank <= 24), top).Concat(Pick(teams.Where(t => t.Rank > 24), OpenJobs - top))
            .OrderBy(t => t.Rank).ToList();
    }

    /// <summary>FNV-1a of the seed, a nation's code, a year and a salt: the same in every process.</summary>
    private static ulong Hash(ulong seed, string code, int year, int salt)
    {
        ulong h = 14695981039346656037UL;
        void Mix(int v) { unchecked { h ^= (uint)v; h *= 1099511628211UL; } }
        Mix(salt); Mix(year);
        foreach (char c in code) Mix(c);
        unchecked { h ^= seed; h *= 1099511628211UL; }
        return h;
    }

    /// <summary>The day the year's offers come.</summary>
    public static DateOnly OfferDate(int year) => new(year, OfferMonth, OfferDay);

    /// <summary>The year's offers for a coach of <paramref name="reputation"/>: up to <see cref="MaxOffers"/> ranked nations from
    /// <see cref="BestRankFor"/> down to <see cref="Band"/> places below it (or the lowest-ranked nations when the world is small).
    /// Deterministic for (seed, year).</summary>
    public static List<NationalOffer> OffersFor(IReadOnlyList<NationalTeam> ranked, double reputation, ulong seed, DateOnly today, string? exclude = null)
    {
        var teams = ranked.Where(t => t.Rank > 0 && t.Nation.Code != exclude).OrderBy(t => t.Rank).ToList();
        if (teams.Count == 0) return new();
        int best = Math.Min(BestRankFor(reputation), teams[^1].Rank);
        var band = teams.Where(t => t.Rank >= best && t.Rank <= best + Band).ToList();
        if (band.Count == 0) band = teams.TakeLast(Band).ToList();
        var rng = new Rng(seed ^ 0x4E41_5449_4F4E_4A42UL ^ ((ulong)(uint)today.Year * 0x9E3779B97F4A7C15UL));
        for (int i = band.Count - 1; i > 0; i--) { int j = rng.Next(0, i + 1); (band[i], band[j]) = (band[j], band[i]); }
        return band.Take(MaxOffers).OrderBy(t => t.Rank)
            .Select(t => new NationalOffer(t.Nation.Code, t.Name, t.Rank, today, today.AddDays(OfferDays))).ToList();
    }
}
