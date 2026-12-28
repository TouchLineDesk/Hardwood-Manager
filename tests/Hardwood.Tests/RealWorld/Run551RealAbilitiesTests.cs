using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.RealWorld;

/// <summary>
/// Run 551 (H729, H730, H743, H755, H825): a real player's passing, vision, rebounding, blocks and free throws follow his own
/// real rates, not his position and overall ability. Jokić blocked like Gobert, and Luke Kornet led the league in rebounds.
/// </summary>
[Collection(NamePackCollection.Name)]
public class Run551RealAbilitiesTests
{
    private readonly ITestOutputHelper _out;
    public Run551RealAbilitiesTests(ITestOutputHelper output) => _out = output;

    private static Dictionary<string, RealRating> Rated() => RealPlayers.Rate().GroupBy(r => r.Line.Name).ToDictionary(g => g.Key, g => g.First());

    [Theory]
    [InlineData(31UL)]
    [InlineData(2026UL)]
    public void The_ratings_follow_what_each_man_really_does(ulong seed)
    {
        try
        {
            var league = RealCheck.Build(seed);
            var all = league.Teams.SelectMany(t => t.Roster).GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.First());
            int A(string n, Attr a) => all[n].Attributes[a];

            // Jokić passes with the very best and doesn't protect the rim; Gobert and Wembanyama the other way round.
            Assert.True(A("Nikola Jokić", Attr.Passing) >= 19 && A("Nikola Jokić", Attr.CourtVision) >= 18);
            Assert.True(A("Nikola Jokić", Attr.Block) <= 12, $"Jokić block {A("Nikola Jokić", Attr.Block)}");
            Assert.True(A("Rudy Gobert", Attr.Block) > A("Nikola Jokić", Attr.Block));
            Assert.Equal(20, A("Victor Wembanyama", Attr.Block));
            Assert.True(A("Rudy Gobert", Attr.Passing) <= 11);
            // The best rebounders stand clear of a backup centre; a bad free-throw shooter is one.
            Assert.True(A("Nikola Jokić", Attr.DefensiveRebounding) >= A("Luke Kornet", Attr.DefensiveRebounding) + 4);
            Assert.True(A("Rudy Gobert", Attr.FreeThrow) <= 4 && A("Stephen Curry", Attr.FreeThrow) >= 17);

            // Across the league the ratings go with the real rates (a fair sample of minutes).
            var rated = Rated();
            var men = all.Values.Where(p => rated.TryGetValue(p.Name, out var r) && r.Rates["Min"] >= 800).ToList();
            double R(Attr a, string rate) => RealCheck.Correlation(men.Select(p => (double)p.Attributes[a]).ToList(), men.Select(p => rated[p.Name].Rates[rate]).ToList());
            Assert.True(R(Attr.Passing, "AST") >= 0.93, $"passing {R(Attr.Passing, "AST"):F2}");
            Assert.True(R(Attr.Block, "BLK") >= 0.93, $"block {R(Attr.Block, "BLK"):F2}");
            Assert.True(R(Attr.OffensiveRebounding, "ORB") >= 0.9, $"offensive rebounding {R(Attr.OffensiveRebounding, "ORB"):F2}");
            Assert.True(R(Attr.DefensiveRebounding, "DRB") >= 0.8, $"defensive rebounding {R(Attr.DefensiveRebounding, "DRB"):F2}");
            // Top marks are rare: they used to go to every good centre.
            Assert.InRange(men.Count(p => p.PrimaryPosition == Position.C && p.Attributes[Attr.Block] >= 19), 1, 4);
        }
        finally { Brand.Real = false; }
    }

    [Theory]
    [InlineData(31UL)]
    [InlineData(77UL)]
    public void A_man_who_has_hardly_played_is_rated_at_his_own_level(ulong seed)
    {
        // Review of PR #646: with a typical starter's rates as the starting point, two-way guards with a few NBA minutes came
        // out with 16 for passing, level with the league's starters.
        try
        {
            var league = RealCheck.Build(seed);
            var rated = Rated();
            var guards = league.Teams.SelectMany(t => t.Roster).Where(p => p.PrimaryPosition == Position.PG && rated.ContainsKey(p.Name))
                .Select(p => (p, min: rated[p.Name].Rates["Min"])).ToList();
            var fringe = guards.Where(x => x.min <= 100 && x.p.CurrentAbility < 90).Select(x => (double)x.p.Attributes[Attr.Passing]).ToList();
            var regulars = guards.Where(x => x.min >= 600).Select(x => (double)x.p.Attributes[Attr.Passing]).ToList();
            Assert.True(fringe.Count >= 5, $"{fringe.Count} fringe guards");
            Assert.True(fringe.Average() <= regulars.Average() - 3, $"fringe {fringe.Average():F1} v regulars {regulars.Average():F1}");
        }
        finally { Brand.Real = false; }
    }

    [Fact]
    public void Over_a_season_the_right_men_lead_and_the_marks_are_as_rare_as_in_the_real_league()
    {
        try
        {
            const ulong seed = 77;
            var (league, _) = RealWorldData.NewWorld(seed, 2026);
            var rng = new Rng(seed ^ 0xABCDEF);
            var games = new SeasonSimulator(rng, EngineConfig.Default).Run(league, ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng)).RegularSeason;
            var per = games.SelectMany(g => new[] { g.Home, g.Away }).SelectMany(b => b.Lines).Where(l => l.Seconds > 0).GroupBy(l => l.Player)
                .Where(g => g.Count() >= 50).Select(g => (p: g.Key, reb: g.Average(l => (double)l.Rebounds), blk: g.Average(l => (double)l.Blocks), ast: g.Average(l => (double)l.Assists))).ToList();
            int twelve = per.Count(x => x.reb >= 12), two = per.Count(x => x.blk >= 2);
            _out.WriteLine($"12+ rebounds {twelve}, 2.0+ blocks {two}");
            Assert.InRange(twelve, 1, 8);   // was 10 on this seed; now 2 (5 and 6 on seeds 31 and 2026)
            Assert.InRange(two, 1, 10);     // was 19 on this seed; the real 2025-26 had one, and so has one season in three or so here (run 561)
            Assert.NotEqual("Luke Kornet", per.MaxBy(x => x.reb).p.Name);   // he led the league before run 551. (Run 563: third on this seed, in 34 minutes a night; his share is right, his minutes are not.)
            var his = games.SelectMany(g => new[] { g.Home, g.Away }).SelectMany(b => b.Lines).Where(l => l.Seconds > 0 && l.Player.Name == "Nikola Jokić").ToList();   // (however many he was fit for)
            var jokic = (blk: his.Average(l => (double)l.Blocks), ast: his.Average(l => (double)l.Assists));
            Assert.True(jokic.blk < 2 && jokic.ast > 7.5, $"Jokić {jokic.ast:F1} assists, {jokic.blk:F1} blocks");
        }
        finally { Brand.Real = false; }
    }
}
