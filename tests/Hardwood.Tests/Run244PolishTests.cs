using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.International;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests;

/// <summary>Run 244, a polish run: H246 (college conference play ran ten road games, then ten home) and H247 (a star who
/// retired without a club never reached the Hall of Fame).</summary>
public class Run244PolishTests
{
    private static int Longest(List<bool> venues)
    {
        int run = venues.Count > 0 ? 1 : 0, longest = run;
        for (int i = 1; i < venues.Count; i++) { run = venues[i] == venues[i - 1] ? run + 1 : 1; longest = Math.Max(longest, run); }
        return longest;
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(2026UL)]
    public void H246_every_program_alternates_home_and_away_through_conference_play(ulong seed)
    {
        var (_, world) = RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
        var c = world.College!;
        c.StartSeason(2026, new Rng(seed));
        var games = c.Season.Games.Where(g => g.Stage == "Conference").ToList();
        int programs = 0, worst = 0;
        foreach (var conf in c.Active)
            foreach (var id in c.InConference(conf.Key).Select(t => t.Id))
            {
                var venues = games.Where(g => g.HomeId == id || g.AwayId == id).OrderBy(g => g.Date).Select(g => g.HomeId == id).ToList();
                int longest = Longest(venues);
                worst = Math.Max(worst, longest);
                Assert.True(longest <= 3, $"{conf.Key}: program {id} plays {longest} conference games in a row at one end");
                int home = venues.Count(v => v);
                Assert.InRange(home, venues.Count() / 2 - 1, (venues.Count() + 1) / 2 + 1);
                programs++;
            }
        Assert.True(programs > 300, $"{programs} programs");
        // Wofford (SoCon) in hunt 34 played eight in a row away from home.
        var wofford = c.Programs.First(t => t.City == "Wofford");
        var w = games.Where(g => g.HomeId == wofford.Id || g.AwayId == wofford.Id).OrderBy(g => g.Date).Select(g => g.HomeId == wofford.Id).ToList();
        Assert.True(Longest(w) <= 3, $"Wofford {Longest(w)}");
    }

    private static void MakeGreat(League league, Player p)
    {
        league.Careers[p.Id] = new CareerTotals
        {
            PlayerId = p.Id, Seasons = 15, Games = 1100, Points = 25_000, Rebounds = 8_000, Assists = 5_000, AllStars = 8, AllLeague = 5,
        };
    }

    [Fact]
    public void H247_a_star_who_retires_without_a_club_is_considered_for_the_hall()
    {
        var league = Legacy.Rules(new WorldGenerator(new Rng(77)).Generate("L", 2026, new DateOnly(2026, 10, 1)));
        int season = league.Season;
        // One who retired off the market already (a fading star, the summer's unsigned, or a retirement abroad).
        var gone = league.Teams[0].Roster[0];
        league.Teams[0].Roster.Remove(gone); gone.TeamId = null; gone.Contract = null;
        league.Retired.Add(gone);
        MakeGreat(league, gone);
        // One on the market who will retire there this summer (CA under 60), not a rostered retirement.
        var fading = league.Teams[1].Roster[0];
        league.Teams[1].Roster.Remove(fading); fading.TeamId = null; fading.Contract = null;
        fading.CurrentAbility = 40; fading.PotentialAbility = 40;
        league.FreeAgents.Add(fading);
        MakeGreat(league, fading);
        Assert.Empty(league.HallPending);

        new Career(new Rng(9)).PlaySeason(league);

        Assert.Contains(fading, league.Retired);
        Assert.True(league.HallPending.TryGetValue(gone.Id, out int goneClass), "the earlier retiree was never considered");
        Assert.Equal(season + Offseason.HallWaitSeasons, goneClass);
        Assert.True(league.HallPending.TryGetValue(fading.Id, out int fadingClass), "the free agent who retired was never considered");
        Assert.Equal(season + 1 + Offseason.HallWaitSeasons, fadingClass);
        Assert.DoesNotContain(league.HallOfFame, h => h.PlayerId == gone.Id || h.PlayerId == fading.Id);
    }

    [Theory]
    [InlineData(1)] [InlineData(0)]
    public void H224_a_team_plays_once_a_day_and_at_most_three_games_a_window(int plan)
    {
        var nov = FibaCalendar.InYear(2026).Single(e => e.Kind == FibaEventKind.Window && e.Start.Month == 11);
        var feb = FibaCalendar.InYear(2027).Single(e => e.Kind == FibaEventKind.Window && e.Start.Month == 2);
        var cycle = new QualifyingCycle
        {
            Target = "2027 World Cup", FirstWindow = "2026-11", Plan = plan,
            Groups = new() { ["Europe A"] = new() { "FRA", "ISR", "LAT", "NED", "POR" }, ["Europe B"] = new() { "ESP", "ITA", "GRE", "TUR" } },
        };
        var games = Qualifying.FixturesOf(cycle, nov).Concat(Qualifying.FixturesOf(cycle, feb)).ToList();
        var five = games.Where(g => g.Group == "Europe A").ToList();
        if (plan == 0)
        {
            // An older save's cycle, already part played, keeps run 210's plan: the double round robin, no pairing twice.
            Assert.Equal(20, five.Count);
            Assert.Equal(five.Count, five.Select(g => (g.Home, g.Away)).Distinct().Count());
            return;
        }
        foreach (var w in new[] { "2026-11", "2027-02" })
            foreach (var code in cycle.Groups.Values.SelectMany(c => c))
            {
                var mine = games.Where(g => g.Key == w && (g.Home == code || g.Away == code)).ToList();
                Assert.InRange(mine.Count, 1, Qualifying.MaxRoundsPerWindow);
                Assert.Equal(mine.Count, mine.Select(g => g.Day).Distinct().Count()); // once a day
            }
        // The five-team group meets each pairing once (four games each, two at home give or take one); the four-team group
        // still plays home and away.
        Assert.Equal(10, five.Count);
        Assert.Equal(10, five.Select(g => string.CompareOrdinal(g.Home, g.Away) < 0 ? (g.Home, g.Away) : (g.Away, g.Home)).Distinct().Count());
        foreach (var code in cycle.Groups["Europe A"]) Assert.InRange(five.Count(g => g.Home == code), 1, 3);
        Assert.Equal(12, games.Count(g => g.Group == "Europe B"));
    }
}
