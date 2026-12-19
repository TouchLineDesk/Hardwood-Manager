using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.PyramidMoney;

/// <summary>
/// Run 487 (USA depth plan L5, part 2): a lower-division owner has a way with money. A benefactor covers the summer's loss (up
/// to a quarter of a season's revenue) and takes nothing out; a careful owner keeps more in the bank and cuts the wage budget as
/// soon as the club owes money; the rest run the club as a business and take out whatever is above a small cushion. Above tier 3
/// owners keep the old rules. Your summer meeting opens with the season's books as a story.
/// </summary>
public class OwnerMoneyTests
{
    private readonly ITestOutputHelper _out;
    public OwnerMoneyTests(ITestOutputHelper output) => _out = output;

    private static Team Club(GameSession s, string key, int i) => s.World.Competitions.First(c => c.Key == key).Clubs.OrderBy(t => t.Id).ElementAt(i);

    [Fact]
    public void Each_owner_keeps_his_own_bank()
    {
        var s = GameSession.NewGame(31, 1, null);
        long lr = 4_000_000;
        // Clear any project the club is building, so its instalments don't move the bank.
        Team Prep(string key, int i, int ambition, double bank)
        {
            var t = Club(s, key, i);
            t.Owner.Ambition = ambition;
            t.Money.Facilities.Building.Clear();
            t.Money.Embargo = true;   // no new projects either: only the owner's money rules move the bank
            t.Money.Revenue = 4_000_000;
            t.Money.Balance = (long)(t.Money.Revenue * bank);
            return t;
        }
        Assert.Equal(Franchise.MoneyStyle.Benefactor, Franchise.StyleOf(new Hardwood.Core.Jobs.Owner { Ambition = 16 }));
        Assert.Equal(Franchise.MoneyStyle.Careful, Franchise.StyleOf(new Hardwood.Core.Jobs.Owner { Ambition = 5 }));
        Assert.Equal(Franchise.MoneyStyle.Business, Franchise.StyleOf(new Hardwood.Core.Jobs.Owner { Ambition = 11 }));

        // Business: rich after a good season, he takes the money out down to about the cushion (less running costs and any project).
        var biz = Prep(UsaPyramid.Tier4, 0, 11, 1.5);
        Franchise.Summer(biz, lr, biz.ArenaCapacity, 2027);
        _out.WriteLine($"business: bank {biz.Money.Balance / 1e6:0.00}M of revenue {biz.Money.Revenue / 1e6:0.00}M, took {biz.Money.Facilities.LastDistribution / 1e6:0.00}M");
        Assert.True(biz.Money.Facilities.LastDistribution > 0);
        Assert.True(biz.Money.Balance <= biz.Money.Revenue * Franchise.TightKeep + 1, $"{biz.Money.Balance}");

        // Careful: keeps more.
        var careful = Prep(UsaPyramid.Tier4, 1, 4, 1.5);
        Franchise.Summer(careful, lr, careful.ArenaCapacity, 2027);
        Assert.True(careful.Money.Balance > careful.Money.Revenue * (Franchise.CarefulTightKeep - 0.05), $"{careful.Money.Balance}");
        Assert.True(careful.Money.Balance <= careful.Money.Revenue * Franchise.CarefulTightKeep + 1);

        // Benefactor: a loss is covered, up to a quarter of revenue.
        var ben = Prep(UsaPyramid.Tier5, 0, 17, -0.1);
        Franchise.Summer(ben, lr, ben.ArenaCapacity, 2027);
        Assert.True(ben.Money.Facilities.LastOwnerIn > 0);
        Assert.True(ben.Money.Balance >= 0, $"{ben.Money.Balance}");
        var deep = Prep(UsaPyramid.Tier5, 1, 17, -0.6);
        Franchise.Summer(deep, lr, deep.ArenaCapacity, 2027);
        Assert.InRange(deep.Money.Facilities.LastOwnerIn, (long)(deep.Money.Revenue * Franchise.BenefactorCover) - 100_000, (long)(deep.Money.Revenue * Franchise.BenefactorCover) + 100_000);
        Assert.True(deep.Money.Balance < 0);
        Assert.Contains(deep.Money.Facilities.LastNews, n => n.Contains("the most the owner covers"));

        // The G League (not tight): the old rules, a season's revenue kept, nobody covers a loss.
        var g = Prep(UsaPyramid.Tier2, 0, 17, -0.1);
        Assert.False(g.Money.Tight);
        Franchise.Summer(g, lr, g.ArenaCapacity, 2027);
        Assert.Equal(0, g.Money.Facilities.LastOwnerIn);
        Assert.Equal(Franchise.KeepShare, Franchise.KeepShareFor(g));
    }

    /// <summary>A tier-4 career's first summer: the meeting opens with the books (income, wages and staff, running costs, the
    /// result, the owner's answer and the bank), the numbers add up, and the Board's ambition tip names his way with money.</summary>
    [Fact]
    public void The_summer_meeting_tells_the_books()
    {
        var probe = GameSession.NewGame(2026, 1, null);
        int id = probe.World.Competitions.First(c => c.Key == UsaPyramid.Tier4).Clubs.OrderBy(t => t.Id).ElementAt(5).Id;
        var s = GameSession.NewGame(2026, id, null);
        Assert.True(s.HumanTeam.Money.Tight);
        int guard = 0;
        while (!s.Inbox.Any(m => m.Title == "The summer's books and the facilities") && guard++ < 700)
        {
            if (!s.Employed) break;
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
        var msg = s.Inbox.FirstOrDefault(m => m.Title == "The summer's books and the facilities");
        Assert.NotNull(msg);
        _out.WriteLine(msg!.Date + "\n" + msg.Body);
        var f = s.HumanTeam.Money.Facilities;
        Assert.StartsWith("The books for the season: ", msg.Body);
        Assert.Contains(Franchise.Money(f.LastIncome), msg.Body);
        Assert.Contains(s.HumanTeam.Owner.Name, msg.Body);
        Assert.Contains(Franchise.StyleWords(s.HumanTeam), msg.Body);
        long result = f.LastIncome - f.LastWages - f.LastUpkeep;
        Assert.Contains(result >= 0 ? "a profit of" : "a loss of", msg.Body);
        Assert.DoesNotContain("Running costs this season", msg.Body);
        Assert.True(s.BooksStory().Length > 0);
    }
}
