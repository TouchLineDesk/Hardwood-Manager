using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.NbaTalent;

/// <summary>
/// U4 part 1 (run 483; `claude/usa-depth-plan.md`, K1 and H320): real players stay in the top league. A club going down sells
/// its rotation players to top-league clubs at the start of free agency; a veteran still good enough to start settles in the
/// top league up to 38; and a free agent of the top league's calibre won't drop below the G League.
/// </summary>
public class NbaTalentTests
{
    private readonly ITestOutputHelper _out;
    public NbaTalentTests(ITestOutputHelper o) => _out = o;

    private static GameSession ToFreeAgency(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var teamId = probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id;   // a club that won't go down
        var s = GameSession.NewGame(seed, teamId, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        guard = 0;
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && s.Phase == SessionPhase.Offseason && guard++ < 40) s.AdvanceOffseason();
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
        return s;
    }

    [Fact]
    public void A_club_going_down_sells_its_rotation_players_to_the_top_league()
    {
        var s = ToFreeAgency(31);
        var o = s.Offseason!;
        var down = s.League.Teams.Where(o.IsGoingDown).ToList();
        _out.WriteLine($"going down: {string.Join(", ", down.Select(t => t.FullName))}");
        Assert.NotEmpty(down);
        foreach (var x in s.RelegationSold)
            _out.WriteLine($"{x.Player.Name} (CA {x.Player.CurrentAbility}, {x.Player.Age(o.Date)}) {x.From.Abbreviation} → {x.To.Abbreviation} for {Budgets.Money(x.Fee)}, ${x.Player.Contract!.Salary / 1e6:F2}M × {x.Player.Contract.Years}");
        Assert.NotEmpty(s.RelegationSold);
        double bar = UsaPyramid.RotationBar(s.League.Teams);
        foreach (var g in s.RelegationSold.GroupBy(x => x.From)) Assert.True(g.Count() <= GameSession.RelegationSalesMax);
        foreach (var (p, from, to, fee) in s.RelegationSold)
        {
            Assert.True(o.IsGoingDown(from));
            Assert.False(o.IsGoingDown(to));
            Assert.NotEqual(s.HumanTeam, to);
            Assert.Contains(p, to.Roster);
            Assert.DoesNotContain(p, from.Roster);
            Assert.Equal(to.Id, p.TeamId);
            Assert.True(p.Age(o.Date) < UsaPyramid.ReleaseMaxAge);
            Assert.True(to.Roster.Count <= s.League.Finance.RosterMax);
            Assert.True(fee >= 0);
        }
    }

    [Fact]
    public void A_free_agent_of_top_league_calibre_wont_drop_below_the_G_League()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(9);
        int bottom = world[UsaPyramid.Tier5].Clubs.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(9, bottom, null);
        Assert.True(UsaPyramid.BelowSecondTier(s.HumanLeague!.Key));
        // An NBA veteran past 31 (the old rule let anyone 31+ drop to any tier).
        var vet = s.League.Teams.SelectMany(t => t.Roster).Where(p => p.CurrentAbility >= ContractMarket.TopCalibreLine && p.Age(s.Today) >= 33)
            .OrderBy(p => p.CurrentAbility).First();
        var club = s.League.Teams.First(t => t.Roster.Contains(vet));
        club.Roster.Remove(vet); vet.TeamId = null; vet.Contract = null; s.League.FreeAgents.Add(vet);
        _out.WriteLine(s.AimsHigher(vet));
        Assert.Contains("aiming higher", s.AimsHigher(vet));
        Assert.Contains("aiming higher", s.CannotTalk(vet) ?? "");
        // The computer's clubs in tiers 3–5 can't sign him either; the G League can (at its ladder floor).
        var date = s.Today;
        Assert.True(s.World.FloorIn(vet, Competitions.Get(UsaPyramid.Tier4), date) > 1_000_000_000_000L);
        Assert.True(s.World.FloorIn(vet, Competitions.Get(UsaPyramid.Tier2), date) < 1_000_000_000L);
        // Just under the line, a veteran past 31 may drop as before.
        vet.CurrentAbility = ContractMarket.TopCalibreLine - 1;
        Assert.Null(s.AimsHigher(vet));
        // A top-calibre player already at this level (one of the league's own) isn't aiming higher than it.
        var own = s.HumanLeague!.Clubs.First(t => t != s.HumanTeam).Roster.OrderByDescending(p => p.CurrentAbility).First();
        own.CurrentAbility = ContractMarket.TopCalibreLine + 5;
        Assert.Null(s.AimsHigher(own));
    }

    /// <summary>H665 (hunt 91, Tyrell): OKC at 27-9 in January could buy nobody better than its fifth man.</summary>
    /// <remarks>H1043 (run L2): a man keeps his pay when he moves. OKC's one man over its fifth was Paul George, on $54.1M and asking $20.7M; at
    /// his real wage the push buys OKC a better rotation man (over its eighth), and Denver, less loaded, one over its fifth.</remarks>
    [Theory]
    [InlineData(9UL, "OKC", 8)]
    [InlineData(31UL, "DEN", 5)]
    public void A_contenders_owner_funds_one_upgrade_in_January(ulong seed, string club, int better)
    {
        var path = Path.Combine(Path.GetTempPath(), $"hw483-{Guid.NewGuid():N}.hwsave");
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var s = GameSession.NewGame(seed, probe.Teams.First(t => t.Abbreviation == club).Id, path);
        int guard = 0;
        while (!(s.Today.Month == 1 && s.Today.Day >= 2) && guard++ < 200) s.AdvanceDay();
        Assert.True(s.WindowOpen);
        // The hunt's OKC was 27-9; if this season went another way, give the club a contender's record.
        if (!s.Contender) { var r = s.Standings[s.HumanTeam]; r.Wins += r.Losses; r.Losses = 0; r.PointsFor = r.PointsAgainst + 300; }
        Assert.True(s.Contender);
        long fund = s.ContenderFund;
        _out.WriteLine($"{s.Today}: revenue {Budgets.Money(s.HumanTeam.Money.Revenue)}, bank {Budgets.Money(s.HumanTeam.Money.Balance)}, transfer budget {Budgets.Money(s.HumanTeam.Money.TransferBudget)}, push {Budgets.Money(fund)}");
        Assert.True(fund > 0);
        Assert.Equal(s.HumanTeam.Money.TransferBudget + fund, s.TransferBudgetLeft());

        // The best man over that line, at a club that can spare him, who would come and whom only the push can pay for (a fee past the bank balance would leave the owner in debt, and he covers no wage then).
        var fin = s.League.Finance;
        int line = s.HumanTeam.Roster.Select(p => p.CurrentAbility).OrderByDescending(x => x).ElementAt(better - 1);
        var target = s.League.Teams.Where(t => t != s.HumanTeam && t.Roster.Count > fin.RosterMin)
            .SelectMany(t => t.Roster.Select(p => (p, t))).Where(x => x.p.CurrentAbility > line && s.WontCome(x.p) == null)
            .Select(x => (x.p, x.t, ask: TransferMarket.Ask(x.p, x.t, s.Today, s.ScaleOf(x.t), fin, s.PaidFor(x.p))))
            .Where(x => (x.ask > s.HumanTeam.Money.TransferBudget || s.PeekDemand(x.p).Wage > s.MyWageRoom) && x.ask <= s.TransferBudgetLeft(x.p) && x.ask <= s.HumanTeam.Money.Balance && s.WagesWontFit(x.p) == null && s.FeeLeavesNoWage(x.p, x.ask) == null)
            .OrderByDescending(x => x.p.CurrentAbility).ThenBy(x => x.p.Id).First();
        _out.WriteLine($"man number {better}: {line}; target {target.p.Name} (CA {target.p.CurrentAbility}, {target.t.Abbreviation}) asking {Budgets.Money(target.ask)}, wage ask {Budgets.Money(s.PeekDemand(target.p).Wage)}, wage room {Budgets.Money(s.MyWageRoom)}");
        Assert.True(target.ask <= s.TransferBudgetLeft(target.p));
        Assert.Null(s.WagesWontFit(target.p));
        var bid = s.Bid(target.p, target.ask);
        _out.WriteLine(bid.Text);
        Assert.Equal(BidAnswer.Accepted, bid.Answer);
        var ask = s.DemandOf(target.p);
        var reply = s.Offer(target.p, ask.Wage, ask.Years);
        _out.WriteLine(reply.Text);
        Assert.True(reply.Accepted);
        Assert.Contains(target.p, s.HumanTeam.Roster);
        // One upgrade: the push is spent for the season, the owner covered the wage, and it's saved.
        Assert.Equal(s.League.Season, s.ContenderPushSeason);
        Assert.Equal(0, s.ContenderFund);
        Assert.Equal(Math.Max(0, s.HumanTeam.Money.TransferBudget), s.TransferBudgetLeft());   // the pot isn't there for a second fee
        Assert.True(ContractMarket.Payroll(s.HumanTeam) <= s.HumanTeam.Money.WageBudget);
        Assert.Contains(s.Inbox, m => m.Title.StartsWith("The owner backs the push"));
        s.SaveNow();
        var again = GameSession.Load(path);
        Assert.Equal(s.League.Season, again.ContenderPushSeason);
        Assert.Equal(0, again.ContenderFund);
    }
}
