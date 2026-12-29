using Hardwood.Core.College;
using Hardwood.Core.Graphics;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Presentation;

/// <summary>Visual run V8: what the students come dressed as. The rest of the house keeps its own colours.</summary>
public enum StudentNight { None, Beach, Neon, OldSchool }

/// <summary>
/// Visual run V8 (`claude/danny-pixel-match-view-dec25.md`, PV6): what the fans of the pixel view make of the season: how many travel after a side that is winning, how full and how loud the students' end is, the three nights
/// a season they dress up, the banner they unroll for a rival and whether a win tonight is one to run onto the floor for. Read from the save; nothing here is drawn at random, changes the game or is saved.
/// </summary>
public sealed partial record ArenaNight
{
    /// <summary>How much of their end the students fill and how loud they are in it, 0 to 1 each: the school's tradition and its form.</summary>
    public double StudentSize { get; init; } = 0.6;
    public double StudentSpirit { get; init; } = 0.4;
    public StudentNight Costume { get; init; }
    /// <summary>Visual run V16: the section's name and tradition, on its own floor, or null.</summary>
    public StudentSection? OwnSection { get; init; }
    /// <summary>The visitors' name for the cloth on the rail in front of them.</summary>
    public string AwayName { get; init; } = "";
    /// <summary>The words of the great banner over the students' end before a rivalry game ("|" starts a second line), or "".</summary>
    public string Banner { get; init; } = "";
    /// <summary>An unranked college at home to one of the top ten: if it wins, the students are on the floor after the last horn.</summary>
    public bool Upset { get; init; }

    /// <summary>The visiting side ranked this high or better, by a home side out of the Top 25: a win to run onto the floor for.</summary>
    public const int UpsetRank = 10;

    /// <summary>The extra share of the seats that follows a winning side on the road: a run of three or more, and a winning record once there are ten games to go by. The same rule for every club, yours too.</summary>
    public static double Following(int won, int lost, int run) => (run >= 3 ? 0.006 * (Math.Min(run, 8) - 2) : 0) + (won + lost >= 10 ? 0.02 * Math.Clamp(((double)won / (won + lost) - 0.5) / 0.3, 0, 1) : 0);

    /// <summary>The students' end: mostly the school's tradition fills it, mostly its results make it loud.</summary>
    /// <param name="tradition">0 to 100.</param>
    public static (double Size, double Spirit) Section(double tradition, int won, int lost, int run)
    {
        double past = Math.Clamp(tradition, 0, 100) / 100, form = won + lost >= 4 ? (double)won / (won + lost) : 0.5, streak = Math.Clamp(run, -5, 5) / 5.0;
        return (Math.Round(Math.Clamp(0.08 + 0.72 * past + 0.4 * (form - 0.5) + 0.06 * streak, 0.15, 1), 3), Math.Round(Math.Clamp(0.1 + 0.35 * past + 0.4 * form + 0.15 * streak, 0.1, 1), 3));
    }

    /// <summary>
    /// The three nights a season the students dress up, in an order of the school's own: ordinary home nights only (no rival, no white-out, not the opener, not a day the country keeps), about a fifth, a half and four fifths of
    /// the way through them. Chosen from the fixture list, so the same every time it is asked.
    /// </summary>
    internal static StudentNight CostumeOn(GameSession s, Team home)
    {
        if (s.World.College is not { } cw || !cw.Programs.Contains(home)) return StudentNight.None;
        var all = cw.GamesOf(home.Id).Where(g => g.HomeId == home.Id && !g.IsNeutral() && CollegeWorld.IsRegularSeason(g)).OrderBy(g => g.Date).ThenBy(g => g.AwayId).ToList();
        var loud = NightTheme.OutNight(s, home, Array.Empty<(DateOnly, Team?, bool, bool, int)>());
        var free = all.Skip(1).Where(g => g.Event == null && g.Date != loud && cw.RivalryOf(home.Id, g.AwayId) == null && NightTheme.Winter(g.Date, "USA") == 0 && HolidayLook.On(g.Date) == null).Select(g => g.Date).ToList();
        if (free.Count < 3) return StudentNight.None;
        int first = ClubIdentity.Pick(home, "costume", 3);
        for (int i = 0; i < 3; i++) if (free[(int)((free.Count - 1) * (0.2 + 0.3 * i))] == s.Today) return (StudentNight)(1 + (first + i) % 3);
        return StudentNight.None;
    }

    /// <summary>The section's name on a sign: as it is, or over two lines; null when it doesn't fit.</summary>
    internal static string? SignOf(StudentSection? section)
    {
        if (section == null) return null; var w = section.Name.ToUpperInvariant().Split(' '); if (w.Length > 1 && w[0] == "THE" && string.Join(" ", w).Length > SignLine) w = w[1..];
        string all = string.Join(" ", w); if (all.Length <= SignLine) return all;
        return Enumerable.Range(1, w.Length - 1).Select(i => (A: string.Join(" ", w[..i]), B: string.Join(" ", w[i..]))).Where(x => x.A.Length <= SignLine && x.B.Length <= SignLine).OrderBy(x => Math.Abs(x.A.Length - x.B.Length)).Select(x => $"{x.A}|{x.B}").FirstOrDefault();
    }

    /// <summary>A costume night's name on the board and what they hold up for it.</summary>
    internal static NightTheme Dressed(NightTheme plain, StudentNight as_) => as_ == StudentNight.None ? plain : plain with
    {
        Title = as_ switch { StudentNight.Beach => "BEACH NIGHT", StudentNight.Neon => "NEON NIGHT", _ => "OLD SCHOOL NIGHT" },
        Signs = (as_ switch { StudentNight.Beach => new[] { "LIFE'S A|BEACH", "SURF'S UP" }, StudentNight.Neon => new[] { "GLOW|TEAM", "TOO|BRIGHT" }, _ => new[] { "OLD|SCHOOL", "SHORT|SHORTS" } }).Concat(plain.Signs).ToList(),
    };

    /// <summary>The banner: the visitors' losing run when they are on one, else whose state it is, else the plain wish.</summary>
    internal static string BannerFor(Rivalry feud, string they, int theirRun) => theirRun <= -3 ? $"{-theirRun} LOSSES|MAKE IT {1 - theirRun}" : feud.InState ? "THIS IS|OUR STATE" : $"BEAT|{they}";
}
