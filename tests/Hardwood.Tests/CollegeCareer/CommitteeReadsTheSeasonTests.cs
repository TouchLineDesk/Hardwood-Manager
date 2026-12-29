using Hardwood.Core;
using Hardwood.Core.College;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.CollegeCareer;

/// <summary>K107 and H898 (run 574): March was picked on October's ratings, so 27-win teams stayed home and a ranked Gonzaga was left out.</summary>
public class CommitteeReadsTheSeasonTests
{
    private readonly ITestOutputHelper _out;
    public CommitteeReadsTheSeasonTests(ITestOutputHelper o) => _out = o;

    private static (CollegeWorld World, GameSimulator Sim, Rng Rng) World(ulong seed)
    {
        var rng = new Rng(seed);
        var cw = CollegeWorld.Generate(new PlayerGenerator(new Rng(seed ^ 0x51), 2_000_000), rng, new DateOnly(2026, 10, 1), real: true);
        return (cw, new GameSimulator(), rng);
    }

    private static Dictionary<int, double> Ratings(CollegeWorld c) { var r = c.SelectionRating(); return c.Programs.ToDictionary(t => t.Id, t => r(t.Id)); }

    [Fact]
    public void Octobers_rating_sets_the_order_before_a_game_and_none_of_it_by_selection_sunday()
    {
        var (c, sim, rng) = World(77);
        int someone = c.Programs[200].Id;
        double was = Ratings(c)[someone];
        c.Season.Elo[someone] += 300;
        Assert.True(Ratings(c)[someone] > was + 250);   // October: the rating is all there is
        c.Season.Elo[someone] -= 300;

        c.PlayThrough(new DateOnly(2026, 12, 1), sim, rng);
        was = Ratings(c)[someone];
        c.Season.Elo[someone] += 300;
        double part = Ratings(c)[someone] - was;
        Assert.InRange(part, 60, 290);   // December: less of it
        c.Season.Elo[someone] -= 300;

        c.PlayThrough(new DateOnly(2027, 2, 14), sim, rng);
        var before = Ratings(c);
        foreach (var t in c.Programs) c.Season.Elo[t.Id] = 1500;
        Assert.Equal(before, Ratings(c));   // from February: the results alone
        // Nobody gains rating points out of nowhere, and the same results give the same numbers.
        Assert.InRange(before.Values.Average(), 1480, 1520);
        Assert.InRange(before.Values.Max(), 1700, 2300);
    }

    [Fact]
    public void A_win_helps_and_a_loss_hurts_whoever_it_is_against()
    {
        var (c, sim, rng) = World(31);
        c.PlayThrough(new DateOnly(2027, 2, 20), sim, rng);
        var before = Ratings(c);
        var strongest = before.MaxBy(kv => kv.Value).Key;
        foreach (var g in c.Season.Games.Where(g => g.Played && (g.HomeId == strongest || g.AwayId == strongest)).Take(12).ToList())
        {
            // The same season without this one game.
            var (h, a) = (g.HomePts, g.AwayPts);
            int winner = g.WinnerId!.Value, loser = winner == g.HomeId ? g.AwayId : g.HomeId;
            g.HomePts = g.AwayPts = null;
            var without = Ratings(c);
            (g.HomePts, g.AwayPts) = (h, a);
            Assert.True(before[winner] > without[winner], $"a win cost {c.Program(winner)!.FullName}");
            Assert.True(before[loser] < without[loser], $"a defeat helped {c.Program(loser)!.FullName}");
        }
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(118UL)]
    public void Good_seasons_get_in_whatever_the_league_and_the_poll_and_the_bracket_agree(ulong seed)
    {
        var (c, sim, rng) = World(seed);
        c.PlayThrough(c.SelectionDay(), sim, rng);
        var s = c.Season;
        Assert.True(s.Selected);
        var net = c.NetRanks();
        var auto = s.ConferenceChampions.Values.ToHashSet();
        var outside = s.Seeds.Keys.Where(id => !auto.Contains(id) && !CollegeWorld.Conferences.First(x => x.Key == c.ConferenceOf[id]).Power).ToList();
        _out.WriteLine(string.Join("; ", outside.Select(id => $"{c.Program(id)!.City} {c.Record(id)} NET {net[id]}")));
        Assert.InRange(outside.Count, 1, 12);
        // The voters' top 20 are all in, and their top five have a line near the top.
        Assert.All(c.LivePollOrder().Take(20), id => Assert.True(s.Seeds.ContainsKey(id), $"{c.Program(id)!.FullName} {c.Record(id)} left out"));
        Assert.All(c.LivePollOrder().Take(5), id => Assert.True(s.Seeds[id] <= 3, $"{c.Program(id)!.FullName} a {s.Seeds[id]} seed"));
        // The champions of the small leagues still fill the bottom lines.
        Assert.All(s.Seeds.Where(x => x.Value == 16), x => Assert.Contains(x.Key, auto));
    }
}
