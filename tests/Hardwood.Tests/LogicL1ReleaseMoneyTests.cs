using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Logic run L1 (H1042): a man under contract at a club going down leaves it only when the money elsewhere is near what he'd keep
/// after the relegation cut. Before, Tyrese Haliburton (116, two years left at $48.9M) used his release clause and signed for $1.2M.
/// </summary>
public class LogicL1ReleaseMoneyTests
{
    private readonly ITestOutputHelper _out;
    public LogicL1ReleaseMoneyTests(ITestOutputHelper o) => _out = o;

    private static readonly DateOnly On = new(2027, 7, 1);

    private static Player Make(int ca, int age, double morale = 60) =>
        new() { Id = 1, FirstName = "A", LastName = "B", CurrentAbility = ca, PotentialAbility = ca, BirthDate = On.AddYears(-age).AddDays(-30), Morale = morale };

    [Fact]
    public void He_stays_when_he_would_earn_far_less_elsewhere()
    {
        const double bar = 115;
        long kept = UsaPyramid.KeptFromTheTop(48_900_000);
        Assert.Equal(24_450_000, kept);

        var overpaid = UsaPyramid.ReleaseChoice(Make(116, 27), bar, On, kept);
        _out.WriteLine(overpaid.Why);
        Assert.False(overpaid.Leaves);
        Assert.Contains("$24.45M", overpaid.Why);

        // Worth his money (the market pays a 150 about $29M), or on a small deal: he goes as before.
        Assert.True(UsaPyramid.ReleaseChoice(Make(150, 27), bar, On, kept).Leaves);
        Assert.True(UsaPyramid.ReleaseChoice(Make(116, 27), bar, On, UsaPyramid.KeptFromTheTop(10_000_000)).Leaves);
    }

    [Fact]
    public void An_unhappy_man_gives_up_more_but_not_everything()
    {
        const double bar = 115;
        var p = Make(118, 27); var unhappy = Make(118, 27, morale: 20);
        long market = ContractMarket.MarketSalary(118, 27, Finance.HardCapDefault);
        long kept = (long)(market / 0.6);   // elsewhere pays 60% of what he'd keep
        Assert.False(UsaPyramid.ReleaseChoice(p, bar, On, kept).Leaves);
        Assert.True(UsaPyramid.ReleaseChoice(unhappy, bar, On, kept).Leaves);
        var no = UsaPyramid.ReleaseChoice(unhappy, bar, On, market * 3);
        Assert.False(no.Leaves);
        Assert.StartsWith("unhappy, but he stays for the money", no.Why);
    }

    [Fact]
    public void What_he_keeps_is_what_the_summer_leaves_him()
    {
        var t = new Team { Id = 1, City = "C", Name = "D", Abbreviation = "CD", Division = "X", ArenaCapacity = 18000 };
        t.Money.Ready = true; t.Money.Revenue = 245_000_000;
        var p = Make(116, 27); p.Contract = new Contract { Years = 2, Salary = 48_912_345, StartSeason = 2026 };
        t.Roster.Add(p);
        long said = UsaPyramid.KeptFromTheTop(p.Contract.Salary);
        Budgets.Rescale(t, Competitions.Get(UsaPyramid.Tier2).SalaryScale, 6000, 1.0);
        Assert.Equal(said, p.Contract.Salary);
    }

    [Fact]
    public void At_free_agency_the_overpaid_star_of_a_relegated_club_keeps_his_contract()
    {
        var s = GameSession.NewGame(31, 5, null);
        var nabl = s.League;
        var season = new SeasonSummary { Season = nabl.Season };
        var lastOf = nabl.Teams.GroupBy(t => (t.Conference, t.Division)).Select(g => g.OrderBy(t => t.Id).First()).ToHashSet();
        foreach (var t in nabl.Teams.OrderBy(t => lastOf.Contains(t) ? 1 : 0)) season.Records.Add((t.Id, lastOf.Contains(t) ? 20 : 45, lastOf.Contains(t) ? 62 : 37));
        nabl.History.Add(season);
        var club = lastOf.First();
        var date = new DateOnly(nabl.Season + 1, 7, 1);
        var men = club.Roster.Where(p => p.Contract != null && p.Age(date) is >= 23 and < UsaPyramid.ReleaseMaxAge).OrderByDescending(p => p.CurrentAbility).Take(2).ToList();
        foreach (var p in men) { p.Contract!.RelegationRelease = true; p.Morale = 60; }
        var (worth, overpaid) = (men[0], men[1]);
        worth.CurrentAbility = 160; worth.Contract!.Salary = 40_000_000;
        overpaid.CurrentAbility = 118; overpaid.Contract!.Salary = 48_900_000;

        var (_, mine) = UsaPyramid.UseReleaseClauses(s.World, nabl, date, club.Id);
        foreach (var m in mine) _out.WriteLine($"{m.Player.Name}: {m.Left}, {m.Why}");
        Assert.Contains(worth, nabl.FreeAgents);
        Assert.Contains(overpaid, club.Roster);
        Assert.Equal(48_900_000, overpaid.Contract!.Salary);
        Assert.False(overpaid.Contract.RelegationRelease);   // the choice is made: the summer's end doesn't ask again
        Assert.Contains(mine, m => m.Player == overpaid && !m.Left && m.Why.Contains("stays for the money"));
    }
}
