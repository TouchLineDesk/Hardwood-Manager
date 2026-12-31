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
        Assert.Equal(48_900_000, ContractTalks.LowestAccepted(held));

        int round = 0;
        for (int i = 0; i < 2; i++)
        {
            var no = ContractTalks.Respond(p, held, 48_500_000, 3, ref round);   // not even the usual 2% short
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
        Assert.True(ContractTalks.LowestAccepted(near) >= free.Wage - 200_000);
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
        Assert.Contains("isn't happy there", s.PresentDealNote(sour));
        sour.TradeRequested = true;
        Assert.Contains("has asked to leave", s.PresentDealNote(sour));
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

    [Fact]
    public void A_wage_cut_to_the_thousand_can_be_matched_as_it_is_printed()
    {
        var (p, t) = Make(75, 27);
        var held = ContractTalks.Demand(p, t, On, 0.1, Finance.HardCapDefault, renewal: false, now: new PresentDeal(612_000, 2));
        Assert.True(held.HeldByDeal);
        Assert.Equal(610_000, ContractTalks.LowestAccepted(held));   // "$0.61M" on the panel
        int round = 0;
        Assert.False(ContractTalks.Respond(p, held, 600_000, 2, ref round).Accepted);
        Assert.True(ContractTalks.Respond(p, held, 610_000, 2, ref round).Accepted);
    }

    [Fact]
    public void An_unhappy_man_never_holds_out_for_more_than_he_is_on()
    {
        var (p, _) = Make(60, 27);
        Assert.Equal(18_000, TransferMarket.PayHeHolds(p, 18_000));
        p.Morale = 40;
        Assert.Equal(18_000, TransferMarket.PayHeHolds(p, 18_000));   // the lowest tier: 90% rounds up past his pay
        Assert.Equal(9_000_000, TransferMarket.PayHeHolds(p, 10_000_000));
    }

    [Fact]
    public void A_computer_club_leaves_a_badly_overpaid_man_alone()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(130, 2026);
        var s = GameSession.NewGame(130, probe.Teams.OrderBy(x => x.Id).First().Id, null);
        while (s.Today.Month != 1) s.AdvanceDay();
        var buyer = s.League.Teams.First(t => t != s.HumanTeam);
        var man = s.HumanTeam.Roster.First(p => p.Age(s.Today) is >= 24 and <= 30 && p.CurrentAbility >= 100);
        man.Morale = 60; man.TradeRequested = false;
        long market = ContractTalks.Demand(man, buyer, s.Today, 1, s.League.Finance, renewal: false).Wage;
        buyer.Money.WageBudget = 1_000_000_000;

        man.Contract = new Contract { Years = 3, Salary = market / 2 };
        Assert.True(s.WorthHisPay(man, buyer));
        man.Contract.Salary = (long)(market * 1.2);
        Assert.True(s.WorthHisPay(man, buyer));
        man.Contract.Salary = market * 2;
        Assert.False(s.WorthHisPay(man, buyer));
        man.Contract.Years = 1;   // the last months of a big deal: worth it for the run-in, if there is room
        Assert.True(s.WorthHisPay(man, buyer));
        buyer.Money.WageBudget = ContractMarket.Payroll(buyer) + market;
        Assert.False(s.WorthHisPay(man, buyer));
        man.Contract.Salary = market;   // at the market's price nothing changed: the room is asked about elsewhere
        Assert.True(s.WorthHisPay(man, buyer));
    }

    [Fact]
    public void The_summer_buyout_keeps_his_pay_too()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(4, 2026);
        var s = GameSession.NewGame(4, probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id, null);
        for (int i = 0; i < 400 && s.Phase != SessionPhase.Offseason; i++) s.AdvanceDay();
        for (int i = 0; i < 12 && s.Offseason!.Phase != OffseasonPhase.FreeAgency; i++) { foreach (var x in s.MyExpiring.ToList()) s.ReleaseExpiring(x); s.AdvanceOffseason(); }
        var o = s.Offseason!;
        var me = s.HumanTeam;
        while (me.Roster.Count > 11) o.Waive(me, me.Roster.OrderBy(p => p.CurrentAbility).First());
        me.Money.WageBudget = 1_000_000_000;

        // A man who went down on a top-league wage: no buyout clause, two years left.
        var man = s.World[UsaPyramid.Tier2].Clubs.Where(t => !o.IsGoingUp(t)).SelectMany(t => t.Roster)
            .Where(p => p.DraftRightsTeamId == null && p.Contract is { Years: >= 1 }).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First();
        long market = ContractMarket.MarketSalary(man.CurrentAbility, man.Age(o.Date), s.League.Finance), pay = market * 2;
        man.Morale = 60;
        man.Contract = new Contract { Years = 2, Salary = pay, StartSeason = s.League.Season };
        var terms = WorldMarket.Terms(s.World, o, me, man);
        Assert.True(terms.Possible, terms.Note);
        Assert.True(terms.Held);
        Assert.Contains("sets his wage", terms.Note);
        Assert.Null(s.BuyOut(man));
        Assert.Equal((pay, 2), (man.Contract!.Salary, man.Contract.Years));
        Assert.Contains(man, me.Roster);
    }
}
