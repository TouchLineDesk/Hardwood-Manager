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

    /// <summary>Review of run 574: the March page's rows are about the end of the season, so October has no say in them, even in January.</summary>
    [Fact]
    public void What_moves_you_is_judged_on_the_results_even_in_January()
    {
        var (c, sim, rng) = World(31);
        c.PlayThrough(new DateOnly(2027, 1, 8), sim, rng);
        int me = c.Programs.First(t => t.City == "Dayton").Id;
        int Reads(MarchSpot m) => m.In ? 100 - m.Seed : m.Cushion;
        var rows = c.MarchScenarios(me);
        _out.WriteLine(string.Join("; ", rows.Select(r => $"{r}")));
        c.Season.Elo[me] -= 300;   // had October thought far less of them
        var doubted = c.MarchScenarios(me);
        c.Season.Elo[me] += 300;
        // Next to nothing: only his league's share of October, in his rivals' ratings today.
        for (int i = 0; i < rows.Count; i++) Assert.InRange(Math.Abs(Reads(rows[i].Best) - Reads(doubted[i].Best)), 0, 5);
        // More wins never read worse.
        for (int i = 1; i < rows.Count; i++) Assert.True(Reads(rows[i - 1].Best) >= Reads(rows[i].Best));
    }

    /// <summary>One program settled against the others is where the whole solve puts it, once October is gone: the rows end at the real rating.</summary>
    [Fact]
    public void A_row_with_every_game_played_is_the_committees_own_rating()
    {
        var (c, sim, rng) = World(77);
        c.PlayThrough(new DateOnly(2027, 2, 20), sim, rng);
        var today = c.SelectionRating();
        foreach (var t in c.Programs.Where((_, i) => i % 40 == 0))
            Assert.Equal(today(t.Id), c.SettledAgainst(t.Id, c.Season.Games, today), 2);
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
        Assert.InRange(outside.Count, 0, 12);   // one season can have none (about one in twelve): the six worlds below must have some between them
        // The voters' top 20 are in, and their top five have a line near the top (one odd team is allowed: they are two different reads).
        Assert.InRange(c.LivePollOrder().Take(20).Count(id => !s.Seeds.ContainsKey(id)), 0, 1);
        Assert.InRange(c.LivePollOrder().Take(5).Count(id => s.Seeds.GetValueOrDefault(id, 17) > 3), 0, 1);
        // The champions of the small leagues still fill the bottom lines.
        Assert.All(s.Seeds.Where(x => x.Value == 16), x => Assert.Contains(x.Key, auto));
    }

    /// <summary>H973 (run 591): the SWAC's champions, 130th in strength, were an 8 seed: every program was held to the division's average, whatever its league.
    /// And K107 stays: good teams of the leagues below the power five still go at large (about two a season; one in five seasons on October's ratings).</summary>
    [Fact]
    public void A_weak_leagues_champions_are_not_a_high_seed()
    {
        int high = 0, weakAtLarge = 0, outside = 0;
        foreach (ulong seed in new ulong[] { 31, 77, 125, 126, 2026, 5 })
        {
            var (c, sim, rng) = World(seed);
            c.PlayThrough(c.SelectionDay(), sim, rng);
            var strength = c.Programs.OrderByDescending(t => Hardwood.Core.World.QuickSim.Strength(t)).ThenBy(t => t.Id).Select((t, i) => (t.Id, i)).ToDictionary(x => x.Id, x => x.i + 1);
            var auto = c.Season.ConferenceChampions.Values.ToHashSet();
            outside += c.Season.Seeds.Keys.Count(id => !auto.Contains(id) && !CollegeWorld.Conferences.First(x => x.Key == c.ConferenceOf[id]).Power);
            foreach (var (id, line) in c.Season.Seeds.Where(x => strength[x.Key] > 90 && x.Value <= 11))
            {
                _out.WriteLine($"{seed}: {c.Program(id)!.City} {c.Record(id)}, {strength[id]} in strength, a {line} seed{(auto.Contains(id) ? "" : " at large")}");
                if (!auto.Contains(id)) weakAtLarge++; else if (line <= 9) high++;
            }
        }
        _out.WriteLine($"at large from outside the power leagues: {outside} in six seasons");
        Assert.InRange(outside, 5, 36);
        Assert.InRange(high, 0, 1);
        Assert.InRange(weakAtLarge, 0, 3);
    }
}
