using System.Text.RegularExpressions;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.StarSales;

/// <summary>
/// Run 484 (USA depth plan L4, "selling your stars"; the critic's K78 for the pyramid): bigger clubs bid in each window for a
/// lower US club's best players, naming the fee, the wages saved, his pay there and whether he wants to go, with the assistant's
/// framing by the promotion race. The draws are hashed, so the world's stream doesn't move and two sessions make the same bids.
/// Also K78's cap on pro homecomings (two a season, 10+ points each).
/// </summary>
public class StarSalesTests
{
    private readonly ITestOutputHelper _out;
    public StarSalesTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_rules_in_numbers_and_words()
    {
        Assert.Equal(10_000_000, StarBids.Fee(10_000_000, 0));
        Assert.InRange(StarBids.Fee(10_000_000, 0.999), 13_900_000, 14_000_000);
        Assert.True(StarBids.WantsToGo(100_000, 120_000));
        Assert.False(StarBids.WantsToGo(100_000, 110_000));
        Assert.Equal(1_500_000, StarBids.EachOfTwo(2_000_000, 1_000_000));
        Assert.Contains("Keep him for the promotion push", StarBids.Framing(2_000_000, 1_000_000, "We're 2nd in the Great Lakes division, 2 games back.", true, false));
        Assert.Contains("out of reach", StarBids.Framing(2_000_000, 1_000_000, "We're 6th in the Great Lakes division, 12 games back.", false, false));
        Assert.Contains("a long way off", StarBids.Framing(2_000_000, 1_000_000, "We're 4th in the Frontier division, 9 games back.", false, false, alive: true));
        Assert.Contains("next season's push", StarBids.Framing(2_000_000, 1_000_000, null, false, true));
        Assert.Contains("$1.5M each", StarBids.Framing(2_000_000, 1_000_000, null, false, true));
    }

    private static int ClubIn(ulong seed, string key, int rank)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.World.Competitions.First(c => c.Key == key).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(rank).Id;
    }

    private static void To(GameSession s, int month, int day)
    {
        int g = 0;
        while (!(s.Today.Month == month && s.Today.Day == day) && g++ < 400) s.AdvanceDay();
    }

    /// <summary>Tier 3 (the ABA) on seed 31 and the G League on 77: January brings bids from bigger clubs for the best players,
    /// each naming the money and his wish, framed by the race; the window's eve lists what's open; a second session agrees.</summary>
    [Theory]
    [InlineData(31UL, UsaPyramid.Tier3, 0)]
    [InlineData(77UL, UsaPyramid.Tier2, 1)]
    [InlineData(2026UL, UsaPyramid.Tier5, 0)]
    public void Bigger_clubs_bid_for_your_best_in_January(ulong seed, string tier, int rank)
    {
        int id = ClubIn(seed, tier, rank);
        var s = GameSession.NewGame(seed, id, null);
        var twin = GameSession.NewGame(seed, id, null);
        To(s, 2, 1); To(twin, 2, 1);
        double mine = s.MySalaryScale;
        var stars = s.Inbox.Where(m => m.Title.StartsWith("Bid for ") && m.Body.Contains("a step up for him")).ToList();
        _out.WriteLine($"{s.HumanTeam.FullName} ({s.HumanLeagueName}): {stars.Count} star bids");
        foreach (var m in stars) _out.WriteLine($"{m.Date}: {m.Title}\n{m.Body}\n");
        Assert.InRange(stars.Count, 1, 2);
        Assert.Equal(stars.Select(m => (m.Date, m.Title, m.Body)), twin.Inbox.Where(m => m.Body.Contains("a step up for him")).Select(m => (m.Date, m.Title, m.Body)));
        foreach (var m in stars)
        {
            Assert.Equal(1, m.Date.Month);
            Assert.Contains(m.Date.Day, new[] { StarBids.FirstDay, StarBids.SecondDay });
            Assert.Matches(@"have bid \$[\d.]+[MK] for ", m.Body);
            Assert.Matches(@"they'd pay him about \$[\d.]+[MK] a year \(he's on \$[\d.]+[MK] with you\)", m.Body);
            Assert.True(m.Body.Contains("He wants to go.") || m.Body.Contains("He'd listen, but he's settled here."));
            Assert.Contains("Selling saves", m.Body);
            Assert.Contains("Your assistant: \"", m.Body);
            Assert.Contains("two signings at about", m.Body);
            // The buyer is a bigger club, and the player was one of the best three on the day.
            var name = m.Title["Bid for ".Length..];
            var buyer = s.League.Teams.Concat(s.World.Competitions.SelectMany(c => c.Clubs)).First(t => m.Body.StartsWith(t.FullName + " ("));
            Assert.True(s.ScaleOf(buyer) >= mine * StarBids.BiggerBy, $"{buyer.FullName} {s.ScaleOf(buyer)} v {mine}");
            Assert.Matches(@"(your best player|one of your best three) \(CA \d+, \d+\)", m.Body);
        }
        // Review (PR #565): one man never draws a star bid and a veteran bid in one January.
        var vets = s.Inbox.Where(m => m.Title.StartsWith("Bid for ") && m.Body.Contains("ends this summer")).Select(m => m.Title).ToHashSet();
        Assert.DoesNotContain(stars, m => vets.Contains(m.Title));
        // The eve's story lists the bids still waiting.
        var eve = Assert.Single(s.Inbox, m => m.Title == "The window closes on January 31");
        foreach (var b in s.IncomingBids.Where(b => b.Expires >= new DateOnly(s.Today.Year, 1, 31)))
            if (s.HumanTeam.Roster.FirstOrDefault(p => p.Id == b.PlayerId) is { } p) Assert.Contains(p.Name, eve.Body);
    }

    /// <summary>The summer: free agency's first day brings bids for the best players (tier 4 on seed 31), and a pro season tells
    /// at most two homecomings, each 10+ points.</summary>
    [Fact]
    public void The_summer_brings_star_bids_and_homecomings_are_capped()
    {
        int id = ClubIn(31, UsaPyramid.Tier4, 0);
        var s = GameSession.NewGame(31, id, null);
        int g = 0;
        while (s.Phase != SessionPhase.Offseason && g++ < 400) s.AdvanceDay();
        var homes = s.Inbox.Where(m => m.Title.StartsWith("Homecoming: ")).ToList();
        _out.WriteLine($"{s.HumanTeam.FullName}: {homes.Count} homecomings");
        Assert.True(homes.Count <= GameSession.HomecomingsPerSeason);
        foreach (var h in homes)
        {
            _out.WriteLine(h.Body);
            int pts = int.Parse(Regex.Match(h.Body, @"\((\d+) points?\)").Groups[1].Value);
            Assert.True(pts >= GameSession.HomecomingMinPoints, h.Body);
        }
        g = 0;
        int year = s.League.Season + 1;
        while (s.Phase == SessionPhase.Offseason && s.Today < SummerCalendar.FreeAgencyOpens(year) && g++ < 20) s.AdvanceOffseason();
        var summer = s.Inbox.Where(m => m.Body.Contains("a step up for him") && m.Date.Month >= 5).ToList();
        foreach (var m in summer) _out.WriteLine($"{m.Date}: {m.Title}\n{m.Body}\n");
        Assert.InRange(summer.Count, 1, StarBids.SummerBids);
        Assert.All(summer, m => Assert.Contains("next season", m.Body));
    }
}
