using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Hardwood.Desktop.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 597, H804 (Danny, Dec 31): a club promoted to the NBA signs NBA players that summer. Spokane (seed 109, Jul 1 2027) had $143M to
/// spend and every man worth having was "waiting for the NBA's offers", though Spokane would be in the NBA in October. A player now
/// weighs the league the club plays in next season, up and down, and the computer clubs that go up shop on their new budget.
/// </summary>
public class Run597PromotedMarketTests
{
    private readonly ITestOutputHelper _out;
    public Run597PromotedMarketTests(ITestOutputHelper o) => _out = o;

    private static void ToSummer(GameSession s) { int guard = 0; while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay(); }
    internal static void ToFreeAgency(GameSession s) { int guard = 0; while (s.Phase == SessionPhase.Offseason && s.Offseason!.Phase != OffseasonPhase.FreeAgency && guard++ < 40) s.AdvanceOffseason(); }

    /// <summary>A G League club you coach that wins its division and its promotion playoff (its men are made NBA players, so it isn't one lucky seed).</summary>
    internal static GameSession Promoted(string? save = null)
    {
        foreach (ulong seed in new ulong[] { 31, 77, 9 })
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var club = world[UsaPyramid.Tier2].Clubs.OrderByDescending(t => QuickSim.Strength(t)).First();
            var s = GameSession.NewGame(seed, club.Id, save);
            s.Job.Current!.TargetWins = 0;
            foreach (var p in s.HumanTeam.Roster)
                foreach (var a in Enum.GetValues<Attr>()) p.Attributes[a] = Math.Min(20, p.Attributes[a] + 4);
            ToSummer(s);
            if (s.GoingUpToTop) return s;
        }
        throw new InvalidOperationException("no club went up");
    }

    [Fact]
    public void A_club_going_up_signs_nba_players_on_nba_deals()
    {
        var s = Promoted();
        var club = s.HumanTeam;
        Assert.False(s.InNabl);
        Assert.Contains(s.Inbox, m => m.Title == "Summer: contract decisions" && m.Body.Contains("its free agents will talk to you once free agency opens"));
        // Before free agency opens it waits like every other club of next season's league (or it would pick first).
        var early = s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).First();
        Assert.Equal(GameSession.FreeAgencyShut, s.CannotTalkWithRoom(early));
        ToFreeAgency(s);
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason!.Phase);

        var best = s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).Take(25).ToList();
        _out.WriteLine($"{club.FullName}: {s.MyBudgetLine}; best {string.Join(", ", best.Take(5).Select(p => $"{p.Name} {p.CurrentAbility}"))}");
        Assert.All(best, p => Assert.Null(s.CannotTalkWithRoom(p)));
        // Under contract at an NBA club that stays up: he'd come to an NBA club.
        var there = s.League.Teams.Where(t => !s.SummerGoingDown(t)).SelectMany(t => t.Roster).Where(p => p.CurrentAbility is >= 110 and <= 130 && p.Age(s.Today) < 31).ToList();
        Assert.All(there, p => Assert.Null(s.WontCome(p)));

        while (s.HumanTeam.Roster.Count > 9) Assert.Null(s.Waive(s.HumanTeam.Roster.OrderBy(p => p.CurrentAbility).First(), ignoreMinimum: true));
        var man = best.First(p => s.PeekDemand(p).Wage <= s.MyWageRoom && s.World.WaitsForTopOffers(p));
        var ask = s.DemandOf(man);
        long market = ContractMarket.MarketSalary(man.CurrentAbility, man.Age(s.Today), s.League.Finance);
        Assert.InRange(ask.Wage, market / 2, market * 2);
        Assert.True(s.Offer(man, ask.Wage, ask.Years).Accepted);
        Assert.Contains(man, club.Roster);
        Assert.Equal(0, man.Contract!.Buyout);
        long wage = man.Contract.Salary;
        _out.WriteLine($"{man.Name} ({man.CurrentAbility}) signs for {wage}");

        s.Delegated.Signings = true;   // the sporting director makes up the numbers
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 200) s.AdvanceOffseason();
        Assert.True(s.InNabl);
        Assert.Contains(man, club.Roster);
        Assert.Equal(wage, man.Contract!.Salary);   // your deals don't grow with promotion
        Assert.InRange(club.Roster.Count, s.League.Finance.RosterMin, s.League.Finance.RosterMax);
        // He shopped on next season's budget too, and stayed inside it.
        long bill = ContractMarket.Payroll(club);
        _out.WriteLine($"opens on {bill / 1e6:F1}M of {club.Money.WageBudget / 1e6:F1}M: {string.Join(", ", club.Roster.OrderByDescending(p => p.CurrentAbility).Select(p => $"{p.CurrentAbility} {p.Contract!.Salary / 1e6:F1}"))}");
        Assert.True(bill <= club.Money.WageBudget * 1.01);
        Assert.True(bill > club.Money.WageBudget * 0.4, "the sporting director spent next to nothing of an NBA budget");
    }

    [Fact]
    public void Leaving_a_club_on_its_way_up_keeps_each_mans_wage()
    {
        var s = Promoted();
        var club = s.HumanTeam;
        ToFreeAgency(s);
        while (club.Roster.Count > 9) s.Waive(club.Roster.OrderBy(p => p.CurrentAbility).First(), ignoreMinimum: true);
        var man = s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).First(p => s.PeekDemand(p).Wage <= s.MyWageRoom && s.CannotTalkWithRoom(p) == null);
        var ask = s.DemandOf(man);
        Assert.True(s.Offer(man, ask.Wage, Math.Max(2, ask.Years)).Accepted);
        long wage = man.Contract!.Salary;
        Assert.Null(s.Resign());
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 200) s.AdvanceOffseason();
        Assert.Contains(club, s.League.Teams);
        Assert.InRange(man.Contract!.Salary, wage - 1000, wage + 1000);
    }

    [Fact]
    public void The_computers_promoted_clubs_shop_on_their_new_budget()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id, null);
        ToSummer(s);
        ToFreeAgency(s);
        var o = s.Offseason!;
        var up = o.Newcomers.ToList();
        Assert.NotEmpty(up);
        Assert.All(up, t => Assert.True(s.SummerGoingUp(t) && !s.League.Teams.Contains(t) && s.ScaleOf(t) == 1));
        var signed = o.Report.FreeAgentSignings.Where(x => up.Contains(x.team)).ToList();
        foreach (var x in signed) _out.WriteLine($"{x.team.FullName}: {x.player.Name} {x.player.CurrentAbility}, {x.salary / 1e6:F2}M x{x.years}, on the books at {x.player.Contract!.Salary / 1e6:F2}M");
        Assert.NotEmpty(signed);
        Assert.All(signed, x => Assert.Equal(x.salary, x.player.Contract!.Salary));   // the real wage on every page all summer (review of #729)
        Assert.All(up, t => Assert.True(s.WageBudgetOf(t) > t.Money.WageBudget && s.WageBudgetOf(t) > ContractMarket.Payroll(t)));   // its page isn't "over the budget"
        // The tracker shows the wage he signed for and names the club that comes up in full (review of #729).
        var board = s.FreeAgencyBoard()!;
        foreach (var row in board.Rows.Where(r => signed.Any(x => x.player == r.Player)))
        {
            var deal = signed.First(x => x.player == row.Player);
            Assert.Equal(deal.salary, row.Salary);
            Assert.StartsWith(deal.team.FullName, row.Line);
        }
        // Nobody buys him out of a "contract abroad" for nothing, or at a tenth of his price.
        var man = signed.OrderByDescending(x => x.player.CurrentAbility).First();
        Assert.False(WorldMarket.Terms(s.World, o, s.HumanTeam, man.player).Possible);
        Assert.Equal(TransferMarket.Ask(man.player, man.team, s.Today, 1, s.League.Finance), s.AskingPrice(man.player));

        var wages = signed.ToDictionary(x => x.player.Id, x => x.salary);
        s.Delegated.Signings = true;
        int guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 200) s.AdvanceOffseason();
        Assert.All(up, t => Assert.Contains(t, s.League.Teams));
        // Going up raises the deals the club had below, not these.
        var kept = up.SelectMany(t => t.Roster).Where(p => wages.ContainsKey(p.Id)).ToList();
        Assert.NotEmpty(kept);
        Assert.All(kept, p => { Assert.InRange(p.Contract!.Salary, wages[p.Id] - 1000, wages[p.Id] + 1000); Assert.Equal(0, p.Contract.Buyout); });
        Assert.All(up, t => Assert.InRange(t.Roster.Count, s.League.Finance.RosterMin, s.League.Finance.RosterMax));
        Assert.All(up, t => Assert.True(ContractMarket.Payroll(t) <= t.Money.WageBudget * 1.05, $"{t.FullName} {ContractMarket.Payroll(t)} of {t.Money.WageBudget}"));
    }

    [Fact]
    public void A_star_wont_sign_for_a_club_on_its_way_down()
    {
        foreach (var seed in new ulong[] { 31, 77, 9, 2026, 5 })
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var s = GameSession.NewGame(seed, probe.Teams.OrderBy(t => QuickSim.Strength(t)).First().Id, null);
            s.Job.Current!.TargetWins = 0;
            ToSummer(s);
            ToFreeAgency(s);
            if (!s.GoingDown()) continue;
            Assert.Equal(UsaPyramid.Tier2, s.MyNextLeague().Key);
            // One of the league's best, made a free agent.
            var star = s.League.Teams.Where(t => t != s.HumanTeam && !s.SummerGoingDown(t)).SelectMany(t => t.Roster).Where(p => p.Age(s.Today) <= 29).OrderByDescending(p => p.CurrentAbility).First();
            Assert.Contains("weaker league", s.WontCome(star));
            var from = s.FindTeam(star.TeamId!.Value)!;
            from.Roster.Remove(star); star.TeamId = null; star.Contract = null; s.League.FreeAgents.Add(star);
            string? why = s.CannotTalkWithRoom(star);
            _out.WriteLine($"{s.HumanTeam.FullName}: {why}");
            Assert.Contains("on its way down", why);
            Assert.Equal("Won't go down", SummerCards.Blocked(why!));
            // A role player still talks, at his ask for the way down (run 255).
            Assert.Contains(s.League.FreeAgents.Where(p => p.CurrentAbility is >= 90 and < 115), p => s.CannotTalkWithRoom(p) == null);
            return;
        }
        Assert.Fail("no weakest club went down on five seeds");
    }
}
