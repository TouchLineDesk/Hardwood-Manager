using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 315, H355 (Medium, hunt 55): the summer budget was set below the contracts already signed. San Antonio, seeds 77 and
/// 2026, May 2027: "wages committed $178M of a $159M budget ($19.5M over)", until opening night's top-up to $185.7M. The
/// owner set the budget from Wembanyama's rookie wage ($13.8M) just before his rookie extension ($41.25M) came in. A solvent
/// owner now covers the extended deals as the summer starts.
/// </summary>
public class Run315SummerBudgetTests
{
    private readonly ITestOutputHelper _out;
    public Run315SummerBudgetTests(ITestOutputHelper o) => _out = o;

    private static Team Club(long budget, long balance, params (int years, long salary)[] deals)
    {
        var t = new Team { City = "X", Name = "Test", Abbreviation = "X", Division = "X" };
        t.Money.Ready = true; t.Money.WageBudget = budget; t.Money.Balance = balance;
        int id = 1;
        foreach (var (y, s) in deals) t.Roster.Add(new Player { Id = id++, FirstName = "A", LastName = "B", Contract = new Contract { Years = y, Salary = s } });
        return t;
    }

    [Fact]
    public void The_owner_covers_the_deals_that_run_on_and_never_lowers_the_budget()
    {
        // Deals with a season left (Years already ticked down) count; a deal that is up (0) doesn't.
        var t = Club(150_000_000, 10_000_000, (1, 100_000_000), (3, 60_050_000), (0, 30_000_000));
        Assert.Equal(10_100_000, Budgets.CoverExtensions(t, 1, false, (0, 0)));
        Assert.Equal(160_100_000, t.Money.WageBudget);   // rounded up to $0.1M
        // Already covered: nothing moves.
        Assert.Equal(0, Budgets.CoverExtensions(t, 1, false, (0, 0)));
        Assert.Equal(160_100_000, t.Money.WageBudget);
        // A committed college senior counts as signed, as the summer floor does.
        Assert.Equal(2_000_000, Budgets.CoverExtensions(t, 1, false, (2_000_000, 1)));
        // In the real NBA the minimum deals that make up the roster count too.
        var real = Club(10_000_000, 0, (2, 10_000_000));
        Budgets.CoverExtensions(real, 1, true, (0, 0));
        Assert.True(real.Money.WageBudget > 10_000_000 + 11 * 1_000_000L, $"{real.Money.WageBudget}");
        // An owner in debt doesn't.
        var poor = Club(150_000_000, -1, (2, 200_000_000));
        Assert.Equal(0, Budgets.CoverExtensions(poor, 1, false, (0, 0)));
        Assert.Equal(150_000_000, poor.Money.WageBudget);
    }

    [Fact]
    public void The_Spurs_summer_budget_covers_Wembanyamas_extension()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(77);
        var s = GameSession.NewGame(77, probe.Teams.First(t => t.Abbreviation == "SAS").Id, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        _out.WriteLine(s.MyBudgetLine);
        var wemby = s.HumanTeam.Roster.First(p => p.Name == "Victor Wembanyama");
        Assert.True(wemby.Contract!.Salary > 30_000_000, "his extension came in");
        Assert.False(s.OverWageBudget, s.MyBudgetLine);
        Assert.DoesNotContain(" over)", s.MyBudgetLine);
        Assert.Contains("to spend", s.MyBudgetLine);
        // Every solvent NBA club starts the summer inside its budget on the deals it carries.
        foreach (var t in s.League.Teams.Where(t => t.Money.Ready && t.Money.Balance >= 0))
        {
            long carried = t.Roster.Where(p => p.Contract is { Years: > 0 }).Sum(p => p.Contract!.Salary);
            Assert.True(carried <= t.Money.WageBudget, $"{t.Abbreviation}: {Budgets.Money(carried)} of {Budgets.Money(t.Money.WageBudget)}");
        }
    }
}
