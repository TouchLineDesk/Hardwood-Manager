using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Season;

namespace Hardwood.Core.Presentation;

/// <summary>Visual run V9: how big a building is, by its seats: a school or town gym, a small hall, an arena.</summary>
public enum HallSize { Gym, Hall, Arena }

/// <summary>Visual run V9 (`claude/danny-pixel-match-view-dec25.md`, PV7): the building itself: its size from the club's seats and how well kept it is, 1 to 5, from the arena's own level in the club's books (the Board
/// page's, the Program page's for a college).</summary>
public sealed record ArenaHall(HallSize Size, int Level)
{
    /// <summary>Fewer seats than this is a gym; fewer than <see cref="HallSeats"/> a small hall.</summary>
    public const int GymSeats = 4000, HallSeats = 8000;
    /// <summary>What is drawn when the game doesn't say: a neutral floor, a national side.</summary>
    public static readonly ArenaHall Plain = new(HallSize.Arena, 3);
    public static HallSize SizeOf(int seats) => seats < GymSeats ? HallSize.Gym : seats < HallSeats ? HallSize.Hall : HallSize.Arena;

    /// <summary>The home club's building. It reads the books and never sets them up: a college whose books nobody has opened is at the level they would open at.</summary>
    public static ArenaHall Of(GameSession s, Team home)
    {
        int level = s.World.College is { } cw && cw.Programs.Contains(home) ? home.Money.Program.Ready ? home.Money.Facilities.Arena.Level : ProgramBuilding.SeedLevel(cw.Prestige.GetValueOrDefault(home.Id, 50))
            : home.Money.Facilities.Ready ? home.Money.Facilities.Arena.Level : 3;
        return new(SizeOf(home.ArenaCapacity), Math.Clamp(level, 1, 5));
    }
}

public sealed partial record ArenaNight
{
    /// <summary>The building tonight's game is in; <see cref="ArenaHall.Plain"/> on a neutral floor.</summary>
    public ArenaHall Hall { get; init; } = ArenaHall.Plain;
    /// <summary>The home side's own name for its wall, whatever the broadcast or a cup has put on the floor.</summary>
    public string HomeName { get; init; } = "";

    /// <summary>A Final Four's semi-finals and final are at one venue, nobody's own building.</summary>
    private static bool AtOneVenue(GameSession s, Team home, Team away) => s.World.FixturesOf(home.Id).Any(x => x.fixture.Date == s.Today && (x.fixture.AwayId == away.Id || x.fixture.HomeId == away.Id) && OneVenue(x.comp.Profile, x.fixture.Stage));
    internal static bool OneVenue(World.CompetitionProfile p, string stage) => p.FinalFour && p.Playoffs.Skip(Math.Max(0, p.Playoffs.Length - 2)).Any(r => r.Name == stage);
}
