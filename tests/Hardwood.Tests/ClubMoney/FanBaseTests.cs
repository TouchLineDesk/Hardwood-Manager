using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.ClubMoney;

/// <summary>
/// H476 (Danny's answer A, Dec 9): a real club's support comes from its market and history, not its arena plus luck. On seed
/// 77 the Knicks and Lakers started at 44 and Portland at 74; FC Barcelona at 27 on seed 31.
/// </summary>
public class FanBaseTests
{
    private static (League league, GameWorld world) NewWorld(ulong seed)
    {
        var (league, world) = RealWorldData.NewWorld(seed, 2026);
        Hardwood.Core.Jobs.Board.EnsureOwnersAndCoaches(league, seed);
        Hardwood.Core.Jobs.Board.EnsureOwnersAndCoaches(world.Clubs, seed);
        var rng = new Rng(seed ^ 0x4D4F4E4559UL);   // the session's money stream
        Budgets.Initialize(league.Teams, 1, rng);
        foreach (var c in world.Competitions.Where(c => c.Clubs.Count > 0)) Budgets.Initialize(c.Clubs, c.Profile.SalaryScale, rng);
        return (league, world);
    }

    private static double Corr(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        double mx = x.Average(), my = y.Average();
        return x.Zip(y).Sum(z => (z.First - mx) * (z.Second - my)) / Math.Sqrt(x.Sum(v => (v - mx) * (v - mx)) * y.Sum(v => (v - my) * (v - my)));
    }

    [Fact]
    public void Every_top_league_franchise_has_a_market_and_the_table_names_no_one_else()
    {
        var abbrs = RealWorldData.Teams.Concat(RealWorldData.Expansion).Select(t => t.Abbr).ToHashSet();
        Assert.Equal(32, abbrs.Count);
        Assert.True(abbrs.SetEquals(FanBases.Markets.Keys), string.Join(",", abbrs.Except(FanBases.Markets.Keys).Concat(FanBases.Markets.Keys.Except(abbrs))));
        Assert.All(FanBases.Markets.Values, m => Assert.InRange(m, 0.5, 25));
    }

    [Theory]
    [InlineData(77ul)]
    [InlineData(31ul)]
    [InlineData(2026ul)]
    public void Big_markets_and_old_winners_lead_on_every_seed(ulong seed)
    {
        var (league, world) = NewWorld(seed);
        var nba = league.Teams.OrderByDescending(t => t.Money.FanBase).ToList();
        double Fans(string abbr) => league.Teams.Single(t => t.Abbreviation == abbr).Money.FanBase;
        Assert.True(Fans("NYK") >= 78 && Fans("LAL") >= 80, $"NYK {Fans("NYK"):0} LAL {Fans("LAL"):0}");
        Assert.True(Fans("MEM") <= 45 && Fans("NOP") <= 45, $"MEM {Fans("MEM"):0} NOP {Fans("NOP"):0}");
        Assert.True(Fans("POR") < Fans("NYK") - 15);
        // The same clubs at the top on every seed (the old rule's luck reshuffled them each world).
        var top = nba.Take(6).Select(t => t.Abbreviation).ToHashSet();
        Assert.Subset(top, new HashSet<string> { "LAL", "NYK", "CHI", "BOS" });
        var real = league.Teams.Where(t => FanBases.MarketOf(t) != null).ToList();
        Assert.True(Corr(real.Select(t => Math.Log(FanBases.MarketOf(t)!.Value)).ToList(), real.Select(t => t.Money.FanBase).ToList()) > 0.85);
        // Real clubs abroad follow their standing; the giants are giants.
        var abroad = world.Competitions.SelectMany(c => c.Clubs).Where(t => RealClubs.Of(t) != null).DistinctBy(t => t.Id).ToList();
        Assert.True(Corr(abroad.Select(t => (double)RealClubs.Of(t)!.Standing).ToList(), abroad.Select(t => t.Money.FanBase).ToList()) > 0.9);
        foreach (var t in abroad.Where(t => RealClubs.Of(t)!.Standing >= 7)) Assert.True(t.Money.FanBase >= 70, $"{t.Name} {t.Money.FanBase:0}");
        // The richer support shows in revenue: the Lakers out-earn the Grizzlies on day one.
        Assert.True(league.Teams.Single(t => t.Abbreviation == "LAL").Money.Revenue > league.Teams.Single(t => t.Abbreviation == "MEM").Money.Revenue);
    }

    [Fact]
    public void A_made_up_club_keeps_the_old_rule()
    {
        var t = new Team { City = "Anchorage", Name = "Lamplighters", Abbreviation = "ANC", Division = "D", ArenaCapacity = 6000 };
        Assert.Null(FanBases.Anchor(t));
        Assert.Equal(50, FanBases.DriftTarget(t));
        Assert.Equal(Math.Clamp(50 + (6000 / 5000.0 - 1) * 60 + 4.0, 15, 95), FanBases.FirstDay(t, 5000, 4.0), 9);
        // A real franchise's day one is its anchor with a fraction of the same luck, inside its band.
        var lal = new Team { City = "Los Angeles", Name = "Lakers", Abbreviation = "LAL", Division = "D", ArenaCapacity = 18997 };
        Assert.Equal(17, FanBases.RealTitles(lal));
        Assert.Equal(FanBases.Anchor(lal)!.Value + FanBases.RealLuck * -10, FanBases.FirstDay(lal, 18000, -10), 9);
    }

    [Fact]
    public void Each_summer_pulls_support_toward_the_club_s_own_anchor()
    {
        var (league, _) = NewWorld(77);
        var nyk = league.Teams.Single(t => t.Abbreviation == "NYK");
        var mem = league.Teams.Single(t => t.Abbreviation == "MEM");
        nyk.Money.FanBase = 40; mem.Money.FanBase = 80;   // a bad decade in New York, a golden one in Memphis
        double nykBefore = nyk.Money.FanBase, memBefore = mem.Money.FanBase;
        Budgets.Summer(league.Teams, 1, _ => 0.5, _ => false);
        Assert.True(nyk.Money.FanBase > nykBefore + 1.5, $"NYK {nykBefore:0.0} -> {nyk.Money.FanBase:0.0}");
        Assert.True(mem.Money.FanBase < memBefore - 1.5, $"MEM {memBefore:0.0} -> {mem.Money.FanBase:0.0}");
        // Winning still moves it: a 60-win season lifts even a club above its anchor.
        var lal = league.Teams.Single(t => t.Abbreviation == "LAL");
        lal.Money.FanBase = FanBases.Anchor(lal)!.Value;
        double at = lal.Money.FanBase;
        Budgets.Summer(new[] { lal }, 1, _ => 0.75, _ => true);
        Assert.True(lal.Money.FanBase > at);
    }
}
