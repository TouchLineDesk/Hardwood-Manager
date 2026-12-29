using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Core.Presentation;

/// <summary>
/// Visual run V18 (`claude/danny-pixel-100-ideas-dec28.md`, group 2): the people a pixel house is made of on top of its crowd, read from the save: the one who never misses a home game, who still wears a retired number, whose shirt
/// the stand sells, whose birthday or milestone it is, and how many are in when the game knows it. Nothing here is drawn at random, changes the game or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>The home crowd tonight, where the game counts one (your own club's league nights); null anywhere else: nothing is said then.</summary>
    public int? Attendance { get; init; }
    public bool SoldOut { get; init; }
    /// <summary>The club's painted man, the same one in the same place at every home game; 0: nobody's home floor.</summary>
    public int Superfan { get; init; }
    /// <summary>A number of tonight's own, for who is new in the building; the same whenever the game is opened again.</summary>
    public int Turn { get; init; }
    /// <summary>The numbers the home club has retired: some of its older people still wear them.</summary>
    public IReadOnlyList<int> OldNumbers { get; init; } = Array.Empty<int>();
    /// <summary>Whose shirt the stand sells: the crowd's favourite (<see cref="GameSession.FanFavourite"/>), a college's best man; null on a neutral floor.</summary>
    public Player? Star { get; init; }

    /// <summary>What the board says of the crowd, or "": "SOLD OUT · 19,156".</summary>
    public string CrowdLine => Attendance is not { } n ? "" : $"{(SoldOut ? "SOLD OUT ·" : "ATTENDANCE")} {n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>The crowd at your club's league home game (the number the tip's line gives), or nothing.</summary>
    private static (int? Crowd, bool Full) CrowdOf(GameSession s, Team home, Team away) => s.FanFillTonight(home) is { } fill ? (FanCulture.Crowd(home.ArenaCapacity, fill, home.Id, s.Today, away.Id), FanCulture.SoldOut(fill)) : (null, false);

    private ArenaNight WithGuests(GameSession s, Team home, Team away, bool college, bool nation)
    {
        uint h = 2166136261; foreach (int v in new[] { s.Today.DayNumber, home.Id, away.Id }) for (int b = 0; b < 32; b += 8) h = unchecked((h ^ (uint)(v >> b & 255)) * 16777619); h ^= h >> 15; h = unchecked(h * 2246822519); h ^= h >> 13;
        var night = this with { Turn = (int)(h % 1_000_000) }; if (nation || Shared) return night;
        var (crowd, full) = CrowdOf(s, home, away);
        return night with
        {
            Attendance = crowd, SoldOut = full, Superfan = 1 + ClubIdentity.Pick(home, "superfan", 90_000), OldNumbers = s.RetiredShirtsOf(home).OrderBy(n => n).ToList(),
            Star = college ? Best(s, home) : s.FanFavourite(home) ?? Best(s, home),
        };
        static Player? Best(GameSession s, Team t) => t.Available(s.Today).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).FirstOrDefault();
    }

    /// <summary>A man's name on a card: his last, or his first when that is too long ("GIANNIS"); null when neither fits.</summary>
    internal static string? CardName(Player p) => new[] { p.LastName, p.FirstName }.Select(n => n.ToUpperInvariant()).FirstOrDefault(n => n.Length is > 1 and <= SignLine);

    /// <summary>Signs for the home side's own men: a birthday today, a career mark within reach tonight, a record within reach. Kind ones, and only what the books say.</summary>
    internal static IEnumerable<string> PeopleSigns(GameSession s, Team home, Team away, bool college, bool nation, bool neutral)
    {
        if (nation || neutral) yield break; var fit = home.Available(s.Today).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        foreach (var p in fit.Where(p => p.BirthDate.Month == s.Today.Month && p.BirthDate.Day == s.Today.Day).Take(1)) if (CardName(p) is { } n) yield return $"HAPPY BDAY|{n}";
        // The first of them: the same marks the tip's milestone watch names.
        foreach (var m in s.CareerMarksTonight(home, away).OrderByDescending(m => m.Threshold)) if (fit.FirstOrDefault(p => p.Id == m.PlayerId) is { } p && CardName(p) is { } n && !(m.Lower && s.League.Careers.GetValueOrDefault(p.Id) is { Games: > 0 })) { yield return Mark(n, m.Stat, m.Threshold); break; }   // (a card has no room to say which career, so a man with two has none)
        if (college && s.World.College is { } cw)
        {
            if (s.InCollege && home == s.HumanTeam && s.MilestoneChase() is { } board)
                foreach (var c in board.Others.Prepend(board.Lead).OfType<MilestoneChase.Chase>()) if (c is { In: Season.MilestoneChase.Ledger.College, Player: { } p } && fit.Contains(p) && CareerWatch.InReach("points", c.Need, c.PerGame) && CardName(p) is { } n) { yield return Mark(n, "points", c.At); break; }
            // (A list of its own: what the inbox has told already stays as it is.)
            foreach (var x in ProgramRecordChase.Check(cw.LegacyOf(home.Id), cw.Season, home, new List<string>(), s.Today)) if (x.Key.EndsWith("-watch", StringComparison.Ordinal) && int.TryParse(x.Key.Split('-')[1], out int id) && fit.FirstOrDefault(p => p.Id == id) is { } p && CardName(p) is { } n) { yield return $"CHASE IT|{n}"; break; }   // (a chase of a few games: nobody says it falls tonight)
        }
        else if (s.CountsForCareers(home, away, s.Today))
            foreach (var p in fit) if (CardName(p) is { } n && NearRecord(s, p)) { yield return $"BREAK IT|{n}"; break; }
    }
    private static string Mark(string name, string stat, int at) { string n = at.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); return stat == "games" ? $"{name}|GAME {n}" : $"{name}|TO {n}"; }

    /// <summary>One of his nights could give him the most points, rebounds or assists anybody has had in the top league, and he doesn't hold it already.</summary>
    private static bool NearRecord(GameSession s, Player p)
    {
        if (!s.League.Careers.TryGetValue(p.Id, out var c)) return false; var now = s.Stats.GetValueOrDefault(p.Id);
        int games = c.Games + (now?.Games ?? 0); if (games == 0) return false; foreach (var (key, stat, total) in new[] { ("career-pts", "points", c.Points + (now?.Points ?? 0)), ("career-reb", "rebounds", c.Rebounds + (now == null ? 0 : now.OReb + now.DReb)), ("career-ast", "assists", c.Assists + (now?.Assists ?? 0)) })
            if (s.League.Records.RealMarks.TryGetValue(key, out var m) && m.HolderId != p.Id && total <= m.Value && CareerWatch.InReach(stat, (int)m.Value + 1 - total, (double)total / games)) return true;
        return false;
    }
}
