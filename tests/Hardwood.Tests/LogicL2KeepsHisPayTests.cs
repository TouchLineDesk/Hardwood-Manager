using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Logic run L2 (H1043): a man bought with years left on his deal keeps at least the pay he is on. Before, he asked the market's
/// price whatever he earned: Ace Bailey ($9.5M in Utah) signed for $4.54M, and Tyrese Haliburton ($48.9M) asked $11.7M.
/// </summary>
public class LogicL2KeepsHisPayTests
{
    private readonly ITestOutputHelper _out;
    public LogicL2KeepsHisPayTests(ITestOutputHelper o) => _out = o;

    private static readonly DateOnly On = new(2027, 1, 10);

    private static (Player P, Team Club) Make(int ca, int age, int club = 100)
    {
        var p = new Player { Id = 1, FirstName = "A", LastName = "B", CurrentAbility = ca, PotentialAbility = ca, BirthDate = On.AddYears(-age).AddDays(-30), Morale = 60 };
        var t = new Team { Id = 9, City = "C", Name = "N", Abbreviation = "CN", Division = "D" };
        for (int i = 0; i < 9; i++) t.Roster.Add(new Player { Id = 10 + i, FirstName = "X", LastName = "Y", CurrentAbility = club, PotentialAbility = club, BirthDate = On.AddYears(-27) });
        return (p, t);
    }

    private static ContractDemand Ask(Player p, Team t, PresentDeal? now) => ContractTalks.Demand(p, t, On, 1, Finance.HardCapDefault, renewal: false, now: now);

    [Fact]
    public void An_overpaid_man_asks_for_the_deal_he_is_on_and_doesnt_come_down()
    {
        var (p, t) = Make(116, 27);
        var free = Ask(p, t, null);
        Assert.True(free.Wage < 15_000_000);
        Assert.Equal(0, free.Least);

        var held = Ask(p, t, new PresentDeal(48_900_000, 3));
        Assert.Equal((48_900_000L, 3), (held.Wage, held.Years));
        Assert.True(held.HeldByDeal);
        Assert.True(ContractTalks.LowestAccepted(held) >= 48_900_000 * 0.97);

        int round = 0;
        for (int i = 0; i < 2; i++)
        {
            var no = ContractTalks.Respond(p, held, 43_000_000, 3, ref round);
            Assert.False(no.Accepted);
            Assert.Equal(48_900_000, no.Ask.Wage);
            Assert.True(no.Ask.HeldByDeal);   // the counter still says why
        }
        Assert.False(ContractTalks.Respond(p, held, 48_900_000, 2, ref round).Accepted);   // a year's money short
        Assert.True(ContractTalks.Respond(p, held, 48_900_000, 3, ref round).Accepted);
    }

    [Fact]
    public void An_underpaid_man_asks_what_he_did_but_never_less_than_he_is_on()
    {
        var (p, t) = Make(130, 27);
        var free = Ask(p, t, null);
        var small = Ask(p, t, new PresentDeal(2_000_000, 1));
        Assert.Equal((free.Wage, free.Years), (small.Wage, small.Years));
        Assert.False(small.HeldByDeal);

        // Just under his ask: talks bring him down only to his present pay. And he never gives up a year he already has.
        var near = Ask(p, t, new PresentDeal(free.Wage - 200_000, 5));
        Assert.Equal((free.Wage, 5), (near.Wage, near.Years));
        int round = 2;
        Assert.False(ContractTalks.Respond(p, near, (long)(free.Wage * 0.9), 5, ref round).Accepted);
        Assert.True(ContractTalks.LowestAccepted(near) >= (free.Wage - 200_000) * 0.97);
    }

    [Fact]
    public void Nobody_under_contract_at_another_club_asks_you_for_a_pay_cut()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(130, 2026);
        var s = GameSession.NewGame(130, probe.Teams.OrderBy(x => x.Id).First().Id, null);
        var men = s.League.Teams.Where(t => t != s.HumanTeam).SelectMany(t => t.Roster.Select(p => (p, t)))
            .Where(x => x.p.Contract is { Years: >= 2, Salary: >= 6_000_000 }).ToList();
        Assert.True(men.Count > 100);
        int held = 0;
        foreach (var (p, t) in men)
        {
            var d = s.PeekDemand(p);
            Assert.True(d.Wage >= p.Contract!.Salary, $"{p.Name}: {d.Wage} v {p.Contract.Salary}");
            Assert.True(d.Years >= Math.Min(5, p.Contract.Years));   // an offer runs five years at most
            Assert.Equal(d.HeldByDeal, s.PresentDealNote(p) != null);
            if (d.HeldByDeal) { held++; Assert.Contains(t.TheFullName, s.AskingFloorNote(p)); }
        }
        _out.WriteLine($"{held} of {men.Count} held by their deal");
        Assert.InRange(held, men.Count / 3, men.Count);

        // One who wants out takes a little less, and says so.
        var sour = men.First(x => s.PeekDemand(x.p).HeldByDeal && s.PeekDemand(x.p).Wage > ContractMarket.MarketSalary(x.p.CurrentAbility, 27, s.League.Finance) * 2).p;
        long pay = sour.Contract!.Salary;
        sour.Morale = 40;
        Assert.InRange(s.PeekDemand(sour).Wage, (long)(pay * 0.9), (long)(pay * 0.9) + 10_000);
        Assert.Contains("wants to leave", s.PresentDealNote(sour));
        _out.WriteLine(s.PresentDealNote(sour));

        // Your own man and a free agent have no deal elsewhere to give up.
        Assert.Null(s.PresentDealOf(s.HumanTeam.Roster[0], s.HumanTeam));
        if (s.League.FreeAgents.FirstOrDefault() is { } fa) Assert.Null(s.PresentDealOf(fa, s.HumanTeam));
    }

    [Fact]
    public void A_man_you_sell_keeps_his_pay_there()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(130, 2026);
        var s = GameSession.NewGame(130, probe.Teams.OrderBy(x => x.Id).First().Id, null);
        while (s.Today.Month != 1) s.AdvanceDay();
        int sold = 0;
        foreach (var p in s.HumanTeam.Roster.Where(p => p.Contract is { Years: >= 2 }).OrderByDescending(p => p.Contract!.Salary).Take(8).ToList())
        {
            if (s.SaleBlocked() != null) break;
            long pay = p.Contract!.Salary; int years = p.Contract.Years;
            bool wantsOut = TransferMarket.Unsettled(p);
            var buyer = s.League.Teams.First(t => t != s.HumanTeam);
            var bid = new IncomingBid { PlayerId = p.Id, FromTeamId = buyer.Id, Fee = 1_000_000, Expires = new DateOnly(s.Today.Year, 1, 31) };
            s.IncomingBids.Add(bid);
            s.AcceptBid(bid);
            if (!buyer.Roster.Contains(p)) continue;   // couldn't agree terms
            sold++;
            Assert.True(p.Contract!.Salary >= (long)(pay * (wantsOut ? 0.9 : 1)), $"{p.Name}: {pay} to {p.Contract.Salary}");
            Assert.True(p.Contract.Years >= years);
        }
        Assert.True(sold > 0);
    }
}
