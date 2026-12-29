using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;

namespace Hardwood.Core.Season;

/// <summary>How big the place round a club's arena is: it follows the league the club plays in, so going up or down shows.</summary>
public enum BlockTown { Village, Town, Downtown, City }

/// <summary>One building project of a pro club: how far along it looks (0 to 1) and the summers still to go.</summary>
public sealed record BlockWork(FacilityKind Kind, int ToLevel, bool Renewal, double Progress, int SummersLeft, int Seats);

/// <summary>
/// Visual run V14 (`danny-campus-dec24`, slice 3): a pro club's city block as it stands today, read from the save for the block page to draw: its buildings at their real levels, the projects under way, a new arena rising on its own lot, the
/// crowd, and whether the club went up or down last summer. It reads only: no random draw, nothing saved, and it never sets up a club's books.
/// </summary>
public sealed record BlockRead(Team Club)
{
    public string ArenaName { get; init; } = "";
    public int Arena { get; init; } = 3;
    public int Practice { get; init; } = 3;
    public int Medical { get; init; } = 3;
    /// <summary>The books are open: levels are the save's own. False for a club the game has not set up (drawn plain, and the page says so).</summary>
    public bool Known { get; init; }
    /// <summary>Buildings that lose a level next summer unless they are renewed.</summary>
    public IReadOnlyList<FacilityKind> Dated { get; init; } = Array.Empty<FacilityKind>();
    public IReadOnlyList<BlockWork> Works { get; init; } = Array.Empty<BlockWork>();
    public BlockWork? NewArena => Works.FirstOrDefault(w => w.Kind == FacilityKind.NewArena);
    /// <summary>Arenas opened since the career began: each one stands on the lot across the street from the last.</summary>
    public int ArenasBuilt { get; init; }
    public int ArenaYears { get; init; }
    public BlockTown Town { get; init; }
    public string League { get; init; } = "";
    /// <summary>1 the club went up to its league last summer, -1 it went down, 0 neither.</summary>
    public int Moved { get; init; }
    public int Seats { get; init; }
    /// <summary>How full the arena is on an ordinary league night now.</summary>
    public double Fill { get; init; }
    /// <summary>The next game here (your club's next home game; on a visit, your next game at theirs), or null.</summary>
    public MyGame? Next { get; init; }
    public double NextFill { get; init; }
    public bool Tonight { get; init; }
    /// <summary>TV trucks on the day of the next game: one for a local channel, three for a national one.</summary>
    public int Trucks { get; init; }
    public CampusTime Time { get; init; }
    public (int W, int L) Record { get; init; }
    /// <summary>The businesses on the corner: invented ones, the same as on the arena's boards (<see cref="TownBoard.Shops"/>).</summary>
    public IReadOnlyList<string> Shops { get; init; } = Array.Empty<string>();
    /// <summary>Statues outside the arena (<see cref="HonourBook.Statues"/>).</summary>
    public int Statues { get; init; }
    public IReadOnlyList<CampusBanner> Banners { get; init; } = Array.Empty<CampusBanner>();

    public BlockWork? WorkOn(FacilityKind k) => Works.FirstOrDefault(w => w.Kind == k);

    /// <summary>The place round the arena: the US tiers by their level, a club abroad (<paramref name="level"/> 0) by its arena.</summary>
    public static BlockTown TownOf(int level, int seats) => level switch
    {
        1 => BlockTown.City, 2 => BlockTown.Downtown, 3 => BlockTown.Town, >= 4 => BlockTown.Village,
        _ => seats >= 12000 ? BlockTown.City : seats >= 7000 ? BlockTown.Downtown : seats >= 3500 ? BlockTown.Town : BlockTown.Village,
    };

    /// <summary>How much of a project is up: its finished summers and the part of this year gone since July 1, of all its summers. Something always shows, and it is never whole before it opens.</summary>
    /// <param name="closed">The summer's books have closed. That is in June, when the summers left are counted down and new projects are approved: until July 1 the new year has not begun.</param>
    public static double ProgressOn(DateOnly day, int summersLeft, int summers, bool closed = false)
    {
        var from = new DateOnly(day.Month >= 7 ? day.Year : day.Year - 1, 7, 1); double year = closed && day.Month < 7 ? 0 : (day.DayNumber - from.DayNumber) / 365.0;
        return Math.Clamp((summers - summersLeft + year) / Math.Max(1, summers), .12, .92);
    }

    /// <summary>Leaves turn and snow stays in the northern states and countries; everywhere else is green all year.</summary>
    public static CampusTime TimeOf(DateOnly day, string? state, string country) =>
        state != null ? CampusRead.TimeOf(day, state) : TownBoard.Place(null, country) is "cold" or "west" ? CampusRead.TimeOf(day, "MN") : CampusTime.Green;
}

public sealed partial class GameSession
{
    /// <summary>A pro club has a block to draw: not a college program, and not a national side.</summary>
    public bool HasBlock(Team t) => t.Division != "FIBA" && !IsCollegeProgram(t) && (League.Teams.Contains(t) || World.LeagueOf(t) != null);

    /// <summary>Visual run V14: a pro club's block today (<see cref="BlockRead"/>).</summary>
    public BlockRead BlockOf(Team t)
    {
        bool mine = Employed && !InCollege && t == HumanTeam; var f = t.Money.Facilities; int level = PyramidLevelOf(t);
        int Level(FacilityKind k) => f.Ready ? Math.Clamp(f.Get(k).Level, 1, 5) : 3;
        var works = f.Building.Where(p => p.Kind is FacilityKind.Practice or FacilityKind.Medical or FacilityKind.Arena or FacilityKind.NewArena).Select(p =>
        {
            int all = Math.Max(Franchise.Info(p.Kind).BuildSeasons, p.SeasonsLeft); return new BlockWork(p.Kind, p.ToLevel, p.Renewal, BlockRead.ProgressOn(Today, p.SeasonsLeft, all, Phase == SessionPhase.Offseason), p.SeasonsLeft, p.Capacity);
        }).ToList();
        // The top league's playoff games to come are in the series, not in MyGames.
        var next = Employed && !InCollege ? MyGames().Concat(SeriesGamesAhead()).Where(g => !g.Played && !g.Neutral && g.Date >= Today && (mine ? g.Home : !g.Home && g.Opponent == t)).OrderBy(g => g.Date).FirstOrDefault() : null;
        double usual = FanCulture.Fill(t.Money.FanBase, mine && MyFanMood() is { } mood ? mood : 50);
        bool first = League.Teams.Contains(t); var league = first ? null : World.LeagueOf(t); string? state = level > 0 ? Derbies.State(t) : null;
        // As the arena itself draws them (ArenaDress.ForPro): a playoff house is full, a cup night at least 85%.
        double house = next == null ? usual : next.Group == ScheduleFilter.Playoffs ? 1 : next.Group == ScheduleFilter.Regular ? usual : Math.Max(usual, .85);
        if (next is { Group: ScheduleFilter.Regular } && DerbyOf(t, mine ? next.Opponent : HumanTeam) != null) house = Math.Min(1, house + .1);   // a derby's house, as the live game draws it
        return new BlockRead(t)
        {
            ArenaName = ArenaNameOf(t), Arena = Level(FacilityKind.Arena), Practice = Level(FacilityKind.Practice), Medical = Level(FacilityKind.Medical), Known = f.Ready,
            Dated = !f.Ready ? Array.Empty<FacilityKind>() : Franchise.Kept(true).Where(k => !f.IsBuilding(k) && Franchise.Lifespan(k, f.Get(k).Level) - f.Get(k).Age <= 1).ToList(),
            Works = works, ArenasBuilt = f.ArenasBuilt, ArenaYears = f.ArenaYears,
            Town = BlockRead.TownOf(level, t.ArenaCapacity), League = first ? Names.Brand.TopShort : league?.Profile.Name ?? "", Moved = level == 0 ? 0 : FirstSeasonUp(t) ? 1 : JustWentDown(t) ? -1 : 0,
            Seats = t.ArenaCapacity, Fill = usual, Next = next, NextFill = house, Tonight = next?.Date == Today, Trucks = next == null ? 0 : BroadcastFor(next).Kind == BroadcastKind.Regional ? 1 : 3,
            Time = BlockRead.TimeOf(Today, state, level > 0 && state != null ? "" : CountryOf(t, level > 0 ? "USA" : league?.Profile.Country ?? "")),
            Record = (RecordOf(t).Wins, RecordOf(t).Losses), Shops = TownBoard.Shops(t, state, state != null ? "" : TownBoard.CountryOf(t), false), Statues = League.Honours.Statues.TryGetValue(t.Id, out var st) ? st.Count : 0, Banners = BlockBanners(t),
        };
    }

    /// <summary>The building's own name, whatever league an NBA club has gone down to, or "Tulsa Arena" where none is on file.</summary>
    private string ArenaNameOf(Team t) => (RealWorldData.IsReal(League) ? RealWorldData.Teams.Concat(RealWorldData.Expansion).FirstOrDefault(r => r.City == t.City && r.Name == t.Name)?.Arena : null) ?? RealClubs.ArenaOf(t) ?? $"{t.City} Arena";

    /// <summary>At most four cloths, however much is won: the top league's titles, every other title, promotions and retired numbers, each with its count.</summary>
    private List<CampusBanner> BlockBanners(Team t)
    {
        var x = new List<CampusBanner>(); string N(int n, string one) => n == 1 ? one : one + "S"; string Year(int y) => Jobs.JobRecords.Season(y);
        var top = League.History.Where(h => h.ChampionTeamId == t.Id).Select(h => h.Season).OrderBy(y => y).ToList();
        int before = RealWorldData.IsReal(League) && RealWorldData.Teams.Any(r => r.Abbr == t.Abbreviation && r.City == t.City) ? RealWorldData.Titles(t.Abbreviation) : 0;
        if (top.Count + before > 0) x.Add(new($"{top.Count + before}", N(top.Count + before, $"{Names.Brand.TopShort} TITLE"), string.Join(", ", top.Select(Year)) + (before > 0 ? (top.Count > 0 ? ", and " : "") + $"{before} before this career" : ""), true));
        var other = World.Competitions.SelectMany(c => c.History.Where(h => h.ChampionId == t.Id).Select(h => (h.Season, c.Profile.Name))).OrderBy(h => h.Season).ToList();
        if (other.Count > 0) x.Add(new($"{other.Count}", N(other.Count, top.Count + before > 0 ? "OTHER TITLE" : "TITLE"), string.Join(", ", other.Select(h => $"{h.Name} {Year(h.Season)}")), top.Count + before == 0));
        var ups = World.Competitions.Where(c => UsaPyramid.IsPyramid(c.Key)).SelectMany(c => c.History.Where(h => h.Book?.Up.Any(u => u.Id == t.Id) == true).Select(h => (h.Season, c.Profile.Name))).OrderBy(h => h.Season).ToList();
        if (ups.Count > 0) x.Add(new($"{ups.Count}", N(ups.Count, "PROMOTION"), string.Join(", ", ups.Select(h => $"From {h.Name} {Year(h.Season)}")), false));
        var up = RetiredNumbersOf(t).Select(id => AnyPlayer(id)?.Name).OfType<string>().ToList();
        if (up.Count > 0) x.Add(new($"{up.Count}", N(up.Count, "RETIRED NUMBER"), string.Join(", ", up), false));
        return x;
    }
}
