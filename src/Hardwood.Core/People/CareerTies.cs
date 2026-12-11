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

    /// <summary>A plausible US home state for a player the game knows nothing about, weighted like the recruiting map.</summary>
    public static string HashedState(int playerId) => CollegeWorld.HashedStateOf(RivalCoaches.Hash($"{playerId}|home"));
}
