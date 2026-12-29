using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;

namespace Hardwood.Core.College;

/// <summary>What the trees and the grass look like: the date, and whether it ever snows there.</summary>
public enum CampusTime { Green, Fall, Winter }

/// <summary>One cloth in the row of banners: "3" over "NATIONAL TITLES", with the years in <paramref name="Years"/>. One for each kind, whatever is won, so the row never grows.</summary>
public sealed record CampusBanner(string Count, string What, string Years, bool Best);

/// <summary>
/// Visual run V12 (`danny-campus-dec24`, slice 1): a college program's campus as it stands today, read from the save for the Campus page to draw: each building at its real level, the project under way, how full the building is on an ordinary
/// night and for the next home game, and what hangs in the rafters. It reads only: no random draw, nothing saved, and it never sets up a program's books (a program whose books nobody has opened is at the level they would open at).
/// </summary>
public sealed record CampusRead(Team Program)
{
    public string School { get; init; } = "";
    /// <summary>The building's own name ("Cameron Indoor Stadium"), or "Duke Arena" where none is on file.</summary>
    public string ArenaName { get; init; } = "";
    public int Arena { get; init; } = 1;
    public int Gym { get; init; } = 1;
    /// <summary>The academic-support center, 0 (an empty lot) to <see cref="Academics.MaxCenter"/>.</summary>
    public int Center { get; init; }
    public FacilityKind? Pending { get; init; }
    /// <summary>How far along the project looks, 0 to 1: by the calendar, from the day it was ordered (the season's start where no log has it) to the summer it opens in.</summary>
    public double Progress { get; init; }
    public int Seats { get; init; }
    /// <summary>How full it is on an ordinary night (<see cref="CollegeWorld.CampusFill"/>).</summary>
    public double Fill { get; init; }
    /// <summary>The next game on the campus floor, or null; its crowd; whether it is a rival's or a ranked side's visit.</summary>
    public CollegeGame? Next { get; init; }
    public double NextFill { get; init; }
    /// <summary>The crowd expected at it: the number the recruiting visits give (<see cref="CollegeWorld.CrowdAt"/>), never more than the seats.</summary>
    public int NextCrowd { get; init; }
    public bool BigNight { get; init; }
    /// <summary>The next home game is tonight.</summary>
    public bool Tonight { get; init; }
    /// <summary>TV trucks at the next home game: a Top 25 side at home, or a big night. They are parked there on the day (<see cref="Tonight"/>).</summary>
    public int Trucks { get; init; }
    /// <summary>Students' tents outside for the next home game: it will be full. They go up <see cref="TentDays"/> days before it (<see cref="Camping"/>).</summary>
    public bool Tents { get; init; }
    public bool Camping { get; init; }
    /// <summary>The program is sliding (<see cref="Sliding"/>): paint fades and grass browns. The levels themselves never fall.</summary>
    public bool Fading { get; init; }
    public CampusTime Time { get; init; }
    public (int W, int L) Record { get; init; }
    public int? Rank { get; init; }
    public int PrestigeRank { get; init; }
    public IReadOnlyList<CampusBanner> Banners { get; init; } = Array.Empty<CampusBanner>();
    /// <summary>Visual run V15: how its coach has made it look, the shops of Main Street (none: not known for a day gone by) and the rival week or parade under way.</summary>
    public CampusLook Look { get; init; } = CampusLook.Plain;
    public IReadOnlyList<CampusShop> Street { get; init; } = Array.Empty<CampusShop>();
    public CampusLife Life { get; init; } = CampusLife.Quiet;
    /// <summary>Run 575: how much of a brand-new arena stands (0: none, or only saved for; 1: open). Once it is open <see cref="ArenaName"/> and <see cref="Seats"/> are its own and the old gym has <see cref="OldSeats"/>.</summary>
    public double NewArena { get; init; }
    public int OldSeats { get; init; }
    /// <summary>The seats it will have, and what the old gym is called.</summary>
    public int NewSeats { get; init; }
    public string OldName { get; init; } = "";
    public bool NewOpen => NewArena >= 1;
    /// <summary>Visual run V16: its Hall of Fame and its graduates in the pros.</summary>
    public CampusMemory Memory { get; init; } = CampusMemory.None;

    public const double DownForm = -1.5, FullHouse = 0.95; public const int TentDays = 2;
    /// <summary>Two seasons running that cost it prestige, the last ones bad enough to pull it by <see cref="DownForm"/> or more, and nothing better this season: not one bad year, nor a great one that ended early.</summary>
    public static bool Sliding(IReadOnlyList<double> marks, int won, int lost, int? rank) => marks.Count >= 2 && marks[^1] < 0 && marks[^2] < 0 && CollegeWorld.FormOfMarks(marks) <= DownForm && won <= lost && rank == null;

    /// <summary>States where the leaves turn and the snow stays; everywhere else is green all year.</summary>
    private const string Snowy = " CT DC DE IA ID IL IN KS KY MA MD ME MI MN MO MT ND NE NH NJ NY OH PA RI SD UT VA VT WI WV WY CO ";

    public static CampusTime TimeOf(DateOnly day, string? state) => state == null || !Snowy.Contains($" {state} ", StringComparison.Ordinal) ? CampusTime.Green
        : day.Month is 12 or 1 or 2 ? CampusTime.Winter : day.Month is 10 or 11 ? CampusTime.Fall : CampusTime.Green;

    /// <summary>The part of a project that is up on a day: a start's worth the day it was <paramref name="ordered"/> (null: not known, so from November), whole on the next July 1.</summary>
    public static double ProgressOn(DateOnly day, DateOnly? ordered = null)
    {
        int y = CollegeWorld.SchoolYear(day); var from = ordered ?? new DateOnly(y, 11, 1); var to = new DateOnly(y + 1, 7, 1);
        return Math.Clamp(0.15 + 0.75 * (day.DayNumber - from.DayNumber) / Math.Max(1, to.DayNumber - from.DayNumber), 0.15, 0.9);
    }

    /// <summary>Each building's level today; books nobody has opened are at the level they would open at.</summary>
    internal static (int Arena, int Gym, int Center) LevelsOf(CollegeWorld c, Team t)
    {
        var b = t.Money.Program; int seed = ProgramBuilding.SeedLevel(c.Prestige.GetValueOrDefault(t.Id, 50));
        return (Math.Clamp(b.Ready ? t.Money.Facilities.Arena.Level : seed, 1, 5), Math.Clamp(b.Ready ? t.Money.Facilities.Practice.Level : seed, 1, 5), Math.Clamp(b.AcademicCenter, 0, Academics.MaxCenter));
    }

    public static CampusRead Of(GameSession s, Team t)
    {
        var c = s.World.College!; var b = t.Money.Program; var (arena, gym, center) = LevelsOf(c, t); int? rank = c.Rank(t.Id);
        var next = c.GamesOf(t.Id).Where(g => g.HomeId == t.Id && !g.IsNeutral() && !g.Played && g.Date >= s.Today).OrderBy(g => g.Date).FirstOrDefault();
        double fill = c.CampusFill(t, 0), nextFill = next == null ? fill : c.CampusFill(t, next.AwayId, next); bool big = next != null && c.IsBigNight(next);
        var (w, l) = c.Record(t.Id); var look = b.Look ?? CampusLook.Plain; int standing = c.PrestigeRanks().GetValueOrDefault(t.Id); bool sliding = Sliding(c.Form.GetValueOrDefault(t.Id) ?? new(), w, l, rank);
        return new CampusRead(t)
        {
            School = t.City, ArenaName = CollegeWorld.ArenaInWords(t) ?? $"{t.City} Arena",
            Arena = arena, Gym = gym, Center = center,
            Pending = b.Pending, Progress = b.Pending == null ? 0 : ProgressOn(s.Today, CampusLog.Of(s, t)?.OrderedOn), Seats = t.ArenaCapacity, Fill = fill, Next = next, NextFill = nextFill, NextCrowd = next == null ? 0 : Math.Min(t.ArenaCapacity, c.CrowdAt(next).Count), BigNight = big, Tonight = next?.Date == s.Today,
            Trucks = next == null ? 0 : (rank <= 25 ? 2 : 0) + (big ? 1 : 0), Tents = next != null && nextFill >= FullHouse, Camping = next != null && nextFill >= FullHouse && next.Date.DayNumber - s.Today.DayNumber <= TentDays,
            Fading = sliding, Look = look, Street = CampusShop.Street(standing, c.BestRank(t, CampusLog.Of(s, t), standing), sliding), Life = CampusLife.Of(c, t, s.Today), Memory = CampusMemory.Of(s, t),
            NewArena = b.NewArena is { } site ? site.Stage == ArenaStage.Open ? 1 : College.NewArena.ProgressOn(site, s.Today) : 0, OldSeats = b.NewArena?.OldSeats ?? 0, NewSeats = b.NewArena?.Seats ?? 0, OldName = CollegeWorld.OldGymName(t),
            Time = look.Time ?? TimeOf(s.Today, c.IsReal ? RealColleges.StateOf(t.City) : null), Record = (w, l), Rank = rank, PrestigeRank = standing, Banners = BannersOf(c, t),
        };
    }

    /// <summary>At most four cloths: national titles, Final Fours, NCAA tournaments and retired numbers, each with its count; as it stood after the tournament of <paramref name="march"/>, when given.</summary>
    internal static List<CampusBanner> BannersOf(CollegeWorld c, Team t, int? march = null)
    {
        var p = march is { } y ? c.PastOf(t, y) : c.PastOf(t); var up = c.LegacyOf(t.Id).Rafters.Where(h => march == null || h.Class <= march).ToList(); var x = new List<CampusBanner>(); string N(int n, string one) => n == 1 ? one : one + "S";
        string Of(IReadOnlyList<int> years, int all) => years.Count == 0 ? $"All before {c.FirstListedYear}" : string.Join(", ", years) + (all > years.Count ? $", and {all - years.Count} before {c.FirstListedYear}" : "");
        if (p.Titles > 0) x.Add(new($"{p.Titles}", N(p.Titles, "NATIONAL TITLE"), Of(p.TitleYears, p.Titles), true));
        if (p.FinalFours > 0) x.Add(new($"{p.FinalFours}", N(p.FinalFours, "FINAL FOUR"), Of(p.FinalFourYears, p.FinalFours), p.Titles == 0));
        if (p.Appearances > 0) x.Add(new($"{p.Appearances}", N(p.Appearances, p.Real ? "NCAA TOURNAMENT" : "TOURNAMENT"), "Every time the program has been in the field", false));
        if (up.Count > 0) x.Add(new($"{up.Count}", N(up.Count, "RETIRED NUMBER"), string.Join(", ", up.Select(h => $"No. {h.Jersey} {h.Name}")), false));
        return x;
    }
}
