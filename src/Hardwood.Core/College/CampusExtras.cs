using System.Text;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Core.College;

/// <summary>What the campus is built of (the number is saved).</summary>
public enum CampusStyle { Brick = 0, Stone = 1, Modern = 2 }
/// <summary>What stands on the green (the number is saved).</summary>
public enum CampusGreen { Fountain = 0, Statue = 1, Gardens = 2 }

/// <summary>
/// Visual run V15 (`danny-campus-extras-dec24`): how a coach has made the campus his own. Kept with the program's books (<see cref="ProgramBooks.Look"/>, optional: none is the campus as it always was), so it stays when he leaves. All for show: the
/// name goes wherever the arena's name is shown, and nothing that decides a result, a crowd, a recruit or a dollar reads any of it.
/// </summary>
/// <param name="Time">Always this time of year, or null to follow the date.</param>
/// <param name="Arena">The arena's new name, or "" for its own.</param>
public sealed record CampusLook(CampusStyle Style = CampusStyle.Brick, CampusGreen Green = CampusGreen.Fountain, CampusTime? Time = null, string Arena = "")
{
    /// <summary>Visual run V16 (each missing in an older look: ""/none): the man the court and the practice gym are named after, and the student section's name and tradition.</summary>
    public string Court { get; init; } = "";
    public string Gym { get; init; } = "";
    public string Section { get; init; } = "";
    public StudentTradition Tradition { get; init; }

    public static readonly CampusLook Plain = new();
    public const int NameMax = 40;

    /// <summary>A typed name as it can be painted on a floor: Latin letters, digits and plain marks, single spaces, at most <paramref name="most"/> long; "" when nothing with a letter or a digit is left.</summary>
    public static string Clean(string? typed, int most = NameMax)
    {
        var b = new StringBuilder();
        foreach (char ch in typed ?? "")
        {
            char c = ch is '’' or '‘' ? '\'' : ch;
            if (char.IsWhiteSpace(c)) { if (b.Length > 0 && b[^1] != ' ') b.Append(' '); }
            else if (c < 0x250 && char.IsLetterOrDigit(c) || c is '\'' or '.' or ',' or '&' or '-' or '!') b.Append(c);
            if (b.Length >= most) break;
        }
        string s = b.ToString().Trim(); return s.Any(char.IsLetterOrDigit) ? s : "";
    }
}

public enum ShopState { Lot, Open, Closed }

/// <summary>A place on Main Street: it opens when the program is among the best <paramref name="Gate"/> in the country by prestige.</summary>
public sealed record CampusShop(string Name, string Sign, int Gate, ShopState State)
{
    private static readonly (string Name, string Sign, int Gate)[] All = { ("coffee shop", "COFFEE", 250), ("grill", "GRILL", 160), ("bookshop", "BOOKS", 100), ("team shop", "TEAM SHOP", 60), ("hotel", "HOTEL", 30) };
    /// <summary>A place that is open stays open until the program is this far past its mark, so a rank or two never shuts it.</summary>
    public const double Slack = 1.2;
    /// <summary>The rank it is open at today: a new place at its gate, one that has stood before a little earlier.</summary>
    public int OpensAt => State == ShopState.Lot ? Gate : (int)(Gate * Slack);

    /// <summary>
    /// Main Street for a program ranked <paramref name="now"/> whose best rank on record is <paramref name="best"/>. A place it once opened stands empty when the program has fallen too far, and a sliding program loses its grandest open one.
    /// </summary>
    public static IReadOnlyList<CampusShop> Street(int now, int best, bool fading)
    {
        best = Math.Min(now, best); var x = All.Select(a => new CampusShop(a.Name, a.Sign, a.Gate, best > a.Gate ? ShopState.Lot : now <= a.Gate * Slack ? ShopState.Open : ShopState.Closed)).ToArray();
        if (fading && Array.FindLastIndex(x, s => s.State == ShopState.Open) is > 0 and var i) x[i] = x[i] with { State = ShopState.Closed };
        return x;
    }
}

/// <summary>Visual run V15: the small life of a campus, a few days a season. Read from the fixtures; nothing is drawn at random.</summary>
/// <param name="Rival">The program's first rival, when they meet within the week: its colours are on the green.</param>
/// <param name="RivalDay">The day of that game.</param>
/// <param name="Parade">The title a parade is for, or "".</param>
public sealed record CampusLife(Team? Rival = null, DateOnly? RivalDay = null, string Parade = "")
{
    public static readonly CampusLife Quiet = new();
    public const int RivalDays = 6, TitleDays = 7, ConferenceDays = 2;
    public const string NationalTitle = "the national title";

    public static CampusLife Of(CollegeWorld c, Team t, DateOnly today)
    {
        var games = c.GamesOf(t.Id).ToList(); int? rival = c.RivalsOf(t.Id) is { Count: > 0 } all ? all[0].RivalId : null;
        var g = rival == null ? null : games.Where(g => !g.Played && g.Date >= today && g.Date.DayNumber - today.DayNumber <= RivalDays && (g.HomeId == rival || g.AwayId == rival)).MinBy(g => g.Date);
        bool Won(string ev, int days) => c.Season.EventWinners.TryGetValue(ev, out int w) && w == t.Id && games.Where(g => g.Event == ev && g.Played).Select(g => g.Date).DefaultIfEmpty(today.AddDays(-99)).Max() is var d && today.DayNumber - d.DayNumber is var n && n >= 0 && n <= days;
        string conf = CollegeWorld.Conferences.FirstOrDefault(x => x.Key == c.ConferenceOf.GetValueOrDefault(t.Id))?.Short ?? "";
        return new(g == null ? null : c.Program(rival!.Value), g?.Date, Won(CollegeWorld.Madness, TitleDays) ? NationalTitle : conf.Length > 0 && Won($"{conf} tournament", ConferenceDays) ? $"the {conf} title" : "");
    }
}

public sealed partial class CollegeWorld
{
    /// <summary>The name the program's coach has given its arena, or null.</summary>
    public static string? GivenArena(Team program) => program.Money.Program.Look is { Arena.Length: > 0 } look ? look.Arena : null;

    /// <summary>The best prestige rank the save can vouch for: its long-run standing (<see cref="Tradition"/>) and this spell's log.</summary>
    internal int BestRank(Team t, CampusLog? log, int now)
    {
        int best = now; if (Tradition.TryGetValue(t.Id, out double mine)) best = Math.Min(best, 1 + Tradition.Values.Count(x => x > mine));
        return log == null ? best : log.Seasons.Where(x => x.PrestigeRank > 0).Select(x => x.PrestigeRank).Append(best).Append(log.BestRank ?? best).Min();
    }
}
