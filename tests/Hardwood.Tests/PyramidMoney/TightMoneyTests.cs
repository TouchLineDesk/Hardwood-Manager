using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.PyramidMoney;

/// <summary>
/// Run 485 (USA depth plan L5, part 1; Danny: "lower-division money: tight, a real struggle"): a US lower-division club (tiers
/// 3-5) earns <see cref="Budgets.TightRevenue"/> of its league market's revenue and its owner lets nearly all of it go on wages,
/// so the books turn on results, the gate and sales; promotion out of tier 3 (the G League isn't tight) is the big money jump.
/// The flag isn't saved: the world sets it from each club's league on load and after every move.
/// </summary>
public class TightMoneyTests
{
    private readonly ITestOutputHelper _out;
    public TightMoneyTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void The_rules_in_numbers()
    {
        Assert.True(UsaPyramid.TightMoney(UsaPyramid.Tier3));
        Assert.True(UsaPyramid.TightMoney(UsaPyramid.Tier4));
        Assert.True(UsaPyramid.TightMoney(UsaPyramid.Tier5));
        Assert.False(UsaPyramid.TightMoney(UsaPyramid.Tier2));
        Assert.False(UsaPyramid.TightMoney("nbl"));
        var careful = new Hardwood.Core.Jobs.Owner { Ambition = 1 };
        var keen = new Hardwood.Core.Jobs.Owner { Ambition = 20 };
        Assert.Equal(0.78, Budgets.TightWageShare(careful), 6);
        Assert.Equal(0.88, Budgets.TightWageShare(keen), 6);
        Assert.True(Budgets.TightWageShare(careful) > Budgets.WageShare(keen));
    }

    private static int ClubIn(ulong seed, string key, int rank)
    {
        var probe = GameSession.NewGame(seed, 1, null);
        return probe.World.Competitions.First(c => c.Key == key).Clubs.OrderByDescending(t => QuickSim.Strength(t)).ThenBy(t => t.Id).ElementAt(rank).Id;
    }

    /// <summary>Day one: every tier 3-5 club is tight and none above; a tight club's revenue is the market's share (its revenue
    /// formula with the tight factor) and its wage budget nearly all of it; a save loads with the flag set again.</summary>
    [Fact]
    public void Lower_divisions_start_tight_and_load_tight()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hw-run485-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = GameSession.NewGame(31, ClubIn(31, UsaPyramid.Tier4, 3), path);
            Assert.True(s.HumanTeam.Money.Tight);
            foreach (var c in s.World.Competitions)
                foreach (var t in c.Clubs) Assert.Equal(UsaPyramid.TightMoney(c.Key), t.Money.Tight);
            Assert.All(s.League.Teams, t => Assert.False(t.Money.Tight));
            var m = s.HumanTeam.Money;
            _out.WriteLine($"{s.HumanTeam.FullName}: revenue {Budgets.Money(m.Revenue)}, budget {Budgets.Money(m.WageBudget)}, payroll {Budgets.Money(Hardwood.Core.Season.ContractMarket.Payroll(s.HumanTeam))}");
            // The owner's share is the tight one (or the payroll floor, if the deals already signed are more).
            Assert.True(m.WageBudget >= m.Revenue * 0.77, $"{m.WageBudget} v {m.Revenue}");
            // The same club's revenue, untight, is about 1 / TightRevenue as much.
            long untight = Budgets.Revenue(s.HumanTeam, 10_000_000, s.HumanTeam.ArenaCapacity, 0.5, tight: false);
            long tight = Budgets.Revenue(s.HumanTeam, 10_000_000, s.HumanTeam.ArenaCapacity, 0.5);
            Assert.InRange(tight / (double)untight, Budgets.TightRevenue - 0.02, Budgets.TightRevenue + 0.02);

            s.SaveNow();
            var back = GameSession.Load(path);
            Assert.True(back.HumanTeam.Money.Tight);
            Assert.Equal(m.Revenue, back.HumanTeam.Money.Revenue);
            Assert.Equal(m.WageBudget, back.HumanTeam.Money.WageBudget);
            Assert.False(back.World.Competitions.First(c => c.Key == UsaPyramid.Tier2).Clubs[0].Money.Tight);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>The promotion and relegation message names the money: revenue and budget against last season's, the jump up,
    /// a parachute going down, and the tight line at the lower level.</summary>
    [Fact]
    public void The_move_message_names_the_money()
    {
        var s = GameSession.NewGame(31, ClubIn(31, UsaPyramid.Tier3, 0), null);
        var m = s.HumanTeam.Money;
        string up = s.MoveMoneyLine(true, m.Revenue / 3, m.WageBudget / 3, "the NBC");
        _out.WriteLine(up);
        Assert.Contains($"The money: revenue {Budgets.Money(m.Revenue)} this season and a wage budget of {Budgets.Money(m.WageBudget)} (in the NBC they'd have been {Budgets.Money(m.Revenue / 3)}", up);
        Assert.Contains("the big money jump", up);
        Assert.Contains("Money is tight down here", up);
        string down = s.MoveMoneyLine(false, m.Revenue * 2, m.WageBudget * 2, "the NBA G League");
        Assert.DoesNotContain("big money jump", down);
        var g = GameSession.NewGame(31, ClubIn(31, UsaPyramid.Tier2, 0), null);
        Assert.DoesNotContain("tight", g.MoveMoneyLine(true, g.HumanTeam.Money.Revenue / 2, g.HumanTeam.Money.WageBudget / 2, "the ABA"));
    }

    /// <summary>Tier 5 on seed 2026 (run 484's January star bids): a bid says what the fee means to tight books.</summary>
    [Fact]
    public void A_star_bid_says_what_the_fee_does_for_the_books()
    {
        var s = GameSession.NewGame(2026, ClubIn(2026, UsaPyramid.Tier5, 0), null);
        int g = 0;
        while (!(s.Today.Month == 2 && s.Today.Day == 1) && g++ < 400) s.AdvanceDay();
        var bids = s.Inbox.Where(m => m.Title.StartsWith("Bid for ") && m.Body.Contains("a step up for him")).ToList();
        Assert.NotEmpty(bids);
        foreach (var b in bids)
        {
            _out.WriteLine(b.Body);
            Assert.Matches(@"Money is tight here: the fee is \d+% of a season's revenue", b.Body);
        }
        // The line itself: a debt cleared, part of a debt, or just the share.
        var mm = s.HumanTeam.Money;
        long was = mm.Balance;
        mm.Balance = -1_000_000;
        Assert.Contains("would clear the club's $1.0M debt", s.SaleBillsLine(2_000_000));
        Assert.Contains("would pay off $0.5M of the club's $1.0M debt", s.SaleBillsLine(500_000));
        mm.Balance = was;
    }

    /// <summary>Review (PR #566): a real promotion out of tier 3 (the first of seed 31's best clubs to go up): the moves happen
    /// at the end of free agency, so the message's "before" money is captured there, and the jump to the G League shows.</summary>
    [Fact]
    public void A_real_promotion_names_the_money_jump()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        GameSession? up = null;
        foreach (var club in world[UsaPyramid.Tier3].Clubs.OrderByDescending(t => QuickSim.Strength(t)).Take(8))   // run 570: any club that goes up will do, not one of two favourites
        {
            var s = GameSession.NewGame(31, club.Id, null);
            int guard = 0;
            while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
            if (s.Phase == SessionPhase.Offseason && s.GoingUp()) { up = s; break; }
        }
        Assert.NotNull(up);
        var g = up!;
        int steps = 0;
        while (!g.Inbox.Any(m => m.Title.StartsWith("Promoted to")) && steps++ < 400)
        {
            if (g.Phase == SessionPhase.Offseason) g.AdvanceOffseason(); else g.AdvanceDay();
        }
        var msg = g.Inbox.First(m => m.Title.StartsWith("Promoted to"));
        Assert.StartsWith("Promoted to the ", msg.Title);   // H954 (bug run B12)
        _out.WriteLine(msg.Body);
        Assert.Contains("The money: revenue", msg.Body);
        Assert.Contains("the big money jump", msg.Body);
        Assert.DoesNotContain("tight down here", msg.Body);   // the G League isn't tight
    }
}
