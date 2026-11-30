using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 271, H282 (hunt 42; K51's NBA half): Houston Mustangs (G League, seed 9), May 9 2028, with the NBA's free agency open:
/// Ja Morant (CA 116, 28) "would come" for $4.16M × 3, Domantas Sabonis (116) for $4.33M, Anfernee Simons (117) for $4.94M.
/// They are the NBA's average player, and run 265's ramp priced them at about a quarter of their NBA market. A free agent at
/// or above the NBA's average now waits for its offers and won't talk to a club outside it until its free agency ends; the
/// ramp below him reaches most of his market at that level, so its bench players ask NBA-like money too.
/// </summary>
public class Run271WaitsForNbaTests
{
    private readonly ITestOutputHelper _out;
    public Run271WaitsForNbaTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void The_nbas_average_player_waits_and_the_ramp_below_him_reaches_most_of_his_market()
    {
        const double top = 113;
        Assert.False(ContractMarket.WaitsForTopOffers(112, top));
        Assert.True(ContractMarket.WaitsForTopOffers(113, top));
        Assert.True(ContractMarket.WaitsForTopOffers(150, top));
        Assert.False(ContractMarket.WaitsForTopOffers(150, 0));   // the level unknown: no rule
        Assert.Equal(0, ContractMarket.TopLeagueShare(108, top));
        Assert.Equal(0.3, ContractMarket.TopLeagueShare(110, top), 6);
        Assert.Equal(0.75, ContractMarket.TopLeagueShare(113, top), 6);
        // A relegation summer keeps run 265's ramp (review): its floor is divided by the clause's keep.
        Assert.Equal(0.25, ContractMarket.TopLeagueShare(113, top, ContractMarket.TopLeagueMargin), 6);
    }

    private static Player FreeUp(GameSession s, Player p)
    {
        s.League.Teams.Concat(s.World.Competitions.SelectMany(c => c.Clubs)).First(t => t.Roster.Contains(p)).Roster.Remove(p);
        p.TeamId = null; p.Contract = null; s.League.FreeAgents.Add(p);
        return p;
    }

    [Fact]
    public void A_g_league_club_cant_sign_the_nbas_average_player_while_its_free_agency_is_open()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9);
        var club = world[UsaPyramid.Tier2].Clubs.OrderBy(t => QuickSim.Strength(t)).ElementAt(15);
        var s = GameSession.NewGame(9, club.Id, null);
        double top = s.World.Options(s.League.Teams[0].Roster[0])[0].Level;
        var nba = s.League.Teams.SelectMany(t => t.Roster).ToList();
        // The hunt's Morant: a real player at about the NBA's average.
        var star = FreeUp(s, nba.Where(p => p.CurrentAbility >= top + 1 && p.CurrentAbility <= top + 5 && p.Age(s.Today) < 31).OrderBy(p => p.Id).First());
        // One of its bench players, a couple under its average.
        var bench = FreeUp(s, nba.Where(p => p.CurrentAbility >= top - 3 && p.CurrentAbility < top - 1 && p.Age(s.Today) < 31).OrderBy(p => p.Id).First());
        // A fringe player well under it.
        var fringe = FreeUp(s, nba.Where(p => p.CurrentAbility < top - 8 && p.CurrentAbility > top - 20 && p.Age(s.Today) < 30).OrderBy(p => p.Id).First());

        int y = s.World.SummerEnded + 1;
        s.World.SummerStarted = y;
        Assert.True(s.World.TopMarketOpen);
        string? why = s.CannotTalkWithRoom(star);
        _out.WriteLine($"{club.FullName}, NBA level {top:0.0}: {star.Name} CA {star.CurrentAbility}: {why}");
        Assert.NotNull(why);
        Assert.Contains("waiting for its offers", why);
        Assert.Contains("when its free agency ends", why);
        Assert.Contains("he retires", why);
        Assert.Equal("Waits for " + Hardwood.Core.Names.Brand.TopShort, SummerCards.Blocked(why!));
        var refused = s.Offer(star, 5_000_000, 3);
        Assert.False(refused.Accepted);

        long market = ContractMarket.MarketSalary(bench.CurrentAbility, bench.Age(s.Today), Finance.HardCapDefault);
        long benchAsk = s.MyAskingFloor(bench);
        _out.WriteLine($"bench {bench.Name} CA {bench.CurrentAbility}: asks {Budgets.Money(benchAsk)} of {Budgets.Money(market)}; {s.AskingFloorNote(bench)}");
        Assert.Null(s.WaitsForTopOffers(bench));
        Assert.True(benchAsk >= market * 0.3, "an NBA bench player asks NBA-like money of a G League club while its market is open");
        Assert.Contains("could still get a deal", s.AskingFloorNote(bench));
        Assert.Equal(s.World.AskingFloor(fringe, s.Today), s.MyAskingFloor(fringe));   // the fringe player comes at the usual price

        // The NBA's free agency over and nobody there signed him: he listens (#932 "unless no better offer comes").
        s.World.SummerEnded = y;
        Assert.Null(s.WaitsForTopOffers(star));
        Assert.Null(s.CannotTalkWithRoom(star));
    }

    [Fact]
    public void Nba_clubs_and_your_own_players_are_untouched()
    {
        var (league, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, league.Teams[0].Id, null);   // an NBA career
        double top = s.World.Options(s.League.Teams[0].Roster[0])[0].Level;
        var star = FreeUp(s, s.League.Teams.Where(t => t.Id != s.HumanTeam.Id).SelectMany(t => t.Roster).First(p => p.CurrentAbility >= top + 2));
        s.World.SummerStarted = s.World.SummerEnded + 1;
        Assert.True(s.World.WaitsForTopOffers(star));
        Assert.Null(s.WaitsForTopOffers(star));   // an NBA club is the offer he's waiting for
    }
}
