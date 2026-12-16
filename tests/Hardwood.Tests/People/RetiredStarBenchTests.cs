using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.People;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H364 (run 448, seen 21×): newly retired stars walked straight into head coaches' benches (LeBron James at the Warriors,
/// Kawhi Leonard at the 76ers, Draymond Green at Bursaspor) because the bench queue puts the best careers first. A star now
/// waits <see cref="SecondCareers.StarCoachWait"/> summers and only about one in five ever takes a bench; role players are as before.
/// </summary>
public class RetiredStarBenchTests
{
    private readonly ITestOutputHelper _out;
    public RetiredStarBenchTests(ITestOutputHelper o) => _out = o;

    private static Player Add(League league, string first, string last, int age, DateOnly on, int seasons, int games, int points, int mvps = 0, int allStars = 0)
    {
        var p = new Player { Id = league.NextPlayerId++, FirstName = first, LastName = last, BirthDate = on.AddYears(-age).AddDays(-10), CurrentAbility = 90, PotentialAbility = 90 };
        league.Retired.Add(p);
        league.Careers[p.Id] = new CareerTotals { PlayerId = p.Id, Seasons = seasons, Games = games, Points = points, Mvps = mvps, AllStars = allStars, GamesByTeam = { [7] = games } };
        return p;
    }

    [Fact]
    public void A_retired_star_takes_no_bench_for_five_summers_and_a_role_player_still_does()
    {
        var league = new League { Name = "Test", Season = 2030 };
        var on = new DateOnly(2033, 7, 1);
        var star = Add(league, "Lebrecht", "Jamesworth", 41, on, 20, 1400, 38000, mvps: 4, allStars: 18);
        var role = Add(league, "Corwin", "Tenneby", 39, on, 10, 600, 4800);
        var book = new SecondCareerBook();
        SecondCareers.Enrol(league, book, 2031, _ => "", _ => null);
        Assert.Equal(2, book.People.Count);
        var players = league.Retired.ToDictionary(p => p.Id);

        // Two summers on: before, the star came first in the queue (best career). Now only the role player is offered benches.
        var taken = new List<string>();
        for (int i = 0; i < 200 && taken.Count < 1; i++)
            if (SecondCareers.ForBench(league, book, $"Drawn {i}", 31, on, id => players[id], _ => false) is { } sc) taken.Add(sc.Name);
        Assert.Equal(new[] { role.Name }, taken);
        Assert.Null(book.Of(star.Id)!.Job);

        // Still four summers on, the star waits.
        var later = new DateOnly(2035, 7, 1);
        Assert.All(Enumerable.Range(0, 200), i => Assert.Null(SecondCareers.ForBench(league, book, $"Later {i}", 31, later, id => players[id], _ => false)));
    }

    [Fact]
    public void About_one_star_in_five_ever_coaches_and_the_answer_is_stable()
    {
        var league = new League { Name = "Test", Season = 2030 };
        var on = new DateOnly(2040, 7, 1);
        var book = new SecondCareerBook();
        for (int i = 0; i < 400; i++) Add(league, "Star", $"Number{i}", 45, on, 15, 1000, 20000, allStars: 3);
        SecondCareers.Enrol(league, book, 2030, _ => "", _ => null);
        int ready = book.People.Count(sc => SecondCareers.StarReady(league, sc, 31, on));
        _out.WriteLine($"{ready} of 400 stars would take a bench ten summers on");
        Assert.InRange(ready, 50, 110);
        Assert.Equal(ready, book.People.Count(sc => SecondCareers.StarReady(league, sc, 31, on)));   // a hash, not a draw
        Assert.Equal(0, book.People.Count(sc => SecondCareers.StarReady(league, sc, 31, new DateOnly(2034, 7, 1))));   // four summers: none
        // A role player is always ready (the old two-summer wait and the bench hash still decide).
        var role = Add(league, "Corwin", "Tenneby", 39, on, 10, 600, 4800);
        Assert.True(SecondCareers.StarReady(league, new SecondCareer { PlayerId = role.Id, Retired = 2039 }, 31, on));
    }
}
