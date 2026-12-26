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

    [Fact]
    public void A_rookie_who_has_not_played_keeps_his_generated_ratings()
    {
        var rated = Rated();
        var none = rated.Values.First(r => r.Rates["Min"] <= 0 && r.Line.Pos == "PG");
        var p = RealPlayers.Build(none, 75, 1, new Rng(9), new DateOnly(2027, 2, 1));
        // A bench-level man isn't handed a starting point guard's passing for having no assists on record.
        Assert.True(p.Attributes[Attr.Passing] <= 15, $"{p.Name} passing {p.Attributes[Attr.Passing]}");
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
            Assert.InRange(twelve, 2, 8);   // was 10 on this seed
            Assert.InRange(two, 2, 10);     // was 19 on this seed
            Assert.DoesNotContain("Luke Kornet", per.OrderByDescending(x => x.reb).Take(5).Select(x => x.p.Name));
            var jokic = per.FirstOrDefault(x => x.p.Name == "Nikola Jokić");
            if (jokic.p != null) Assert.True(jokic.blk < 2 && jokic.ast > 5.5, $"Jokić {jokic.ast:F1} assists, {jokic.blk:F1} blocks");
        }
        finally { Brand.Real = false; }
    }
}
