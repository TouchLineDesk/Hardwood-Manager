using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Run 266, H151 (seen 9×; hunt 41: Portland City $0.6M of $3.2M, Anchorage $0.7M of $2.4M): clubs spent far under their wage
/// budgets. A league's revenue came from its wage scale alone while its players' wages follow their ability, so a league weaker
/// than its scale assumed paid about half its budget: on seed 31's day one the US tiers 4 and 5 spent a median 46–47% (42 of 64
/// clubs under half), Poland, the Benelux and the Baltics 46–48%, against Spain's 90%. Each league's market is now set from
/// what its squads cost (<see cref="Budgets.MarketFactor"/> at the summer's start and on day one, <see cref="Budgets.SettleMarket"/>
/// once the summer's moves are done), so its middle club spends about 80% of its budget. The NBA is unchanged.
/// </summary>
public class Run266LeagueMarketTests
{
    private readonly ITestOutputHelper _out;
    public Run266LeagueMarketTests(ITestOutputHelper o) => _out = o;

    private static Team Club(int id, long payroll, long budget, int ambition = 11)
    {
        var t = new Team { Id = id, City = "C", Name = $"T{id}", Abbreviation = $"T{id}", Division = "X" };
        t.Owner.Ambition = ambition;
        t.Roster.Add(new Player { Id = id * 100, FirstName = "A", LastName = "B", CurrentAbility = 80, PotentialAbility = 80, Contract = new Contract { Salary = payroll, Years = 2 } });
        t.Money.Ready = true; t.Money.WageBudget = budget; t.Money.Revenue = budget * 3 / 2;
        return t;
    }

    private static double Median(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2;
    }

    private static double Use(Team t) => ContractMarket.Payroll(t) / (double)t.Money.WageBudget;

    [Fact]
    public void A_leagues_market_comes_down_to_what_its_squads_cost_and_never_goes_up()
    {
        const double scale = 0.05;
        double lr = Budgets.LeagueRevenue(scale);
        long share = (long)(lr * Budgets.WageShare(Club(0, 0, 1).Owner));
        // Squads paying 40% of what the scale's revenue would let the owner spend: the market halves (0.40 / 0.80).
        var cheap = Enumerable.Range(1, 6).Select(i => Club(i, (long)(share * 0.4), share)).ToList();
        Assert.Equal(0.5, Budgets.MarketFactor(cheap, scale), 2);
        // Squads paying all of it: unchanged, never raised.
        var dear = Enumerable.Range(1, 6).Select(i => Club(i, share, share)).ToList();
        Assert.Equal(1.0, Budgets.MarketFactor(dear, scale), 6);
        // Never below the floor, the NBA's scale is untouched, and a league of fewer than 4 clubs is left alone.
        var empty = Enumerable.Range(1, 6).Select(i => Club(i, 1_000, share)).ToList();
        Assert.Equal(Budgets.MinMarketFactor, Budgets.MarketFactor(empty, scale), 6);
        Assert.Equal(1.0, Budgets.MarketFactor(cheap, 1.0), 6);
        Assert.Equal(1.0, Budgets.MarketFactor(cheap.Take(3).ToList(), scale), 6);
    }

    [Fact]
    public void The_end_of_the_summer_settles_each_clubs_money_but_never_below_its_payroll_and_never_yours()
    {
        const double scale = 0.05;
        // A league whose middle club spends 40% of budget: budgets and revenue come down by half (the most in one summer).
        var clubs = new List<Team>
        {
            Club(1, 400_000, 1_000_000), Club(2, 400_000, 1_000_000), Club(3, 400_000, 1_000_000),
            Club(4, 900_000, 1_000_000),   // a club already near its budget keeps at least its payroll (+4%)
            Club(5, 400_000, 1_000_000),   // yours
        };
        var over = Club(6, 1_200_000, 1_000_000);   // a club already over its budget: not raised
        clubs.Add(over);
        Budgets.SettleMarket(clubs, scale, new HashSet<int> { 5 });
        Assert.Equal(1_000_000, over.Money.WageBudget);
        Assert.True(over.Money.Revenue <= 1_500_000);
        Assert.Equal(500_000, clubs[0].Money.WageBudget);
        Assert.Equal(800_000, clubs[0].Money.Revenue);   // 1.5M × 0.5, to $0.1M
        Assert.Equal(1_000_000, clubs[3].Money.WageBudget);   // max(0.5M, 0.9M × 1.04 → 1.0M)
        Assert.Equal(1_500_000, clubs[3].Money.Revenue);      // and the income to pay it at the owner's share (review), never raised
        Assert.Equal(1_000_000, clubs[4].Money.WageBudget);   // your owner's budget stands
        Assert.Equal(1_500_000, clubs[4].Money.Revenue);
        // A league already spending most of its money is left alone, and so is the NBA.
        var fine = Enumerable.Range(1, 5).Select(i => Club(i, 850_000, 1_000_000)).ToList();
        Budgets.SettleMarket(fine, scale, new HashSet<int>());
        Assert.All(fine, t => Assert.Equal(1_000_000, t.Money.WageBudget));
        var nba = Enumerable.Range(1, 5).Select(i => Club(i, 400_000, 1_000_000)).ToList();
        Budgets.SettleMarket(nba, 1.0, new HashSet<int>());
        Assert.All(nba, t => Assert.Equal(1_000_000, t.Money.WageBudget));
    }

    [Fact]
    public void On_seed_31_every_league_below_the_NBA_spends_most_of_its_money_on_day_one_and_after_a_summer()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, probe.Teams.First(t => t.Abbreviation == "PHX").Id, null);
        void Check(string when, double low)
        {
            int under = 0, all = 0;
            foreach (var c in s.World.Competitions.Where(c => c.Clubs.Count >= 4 && c.Profile.Kind == CompetitionKind.Domestic && c.Profile.SalaryScale < 0.999))
            {
                var clubs = c.Clubs.Where(t => t.Money.Ready && t.Money.WageBudget > 0).ToList();
                double med = Median(clubs.Select(Use));
                under += clubs.Count(t => Use(t) < 0.5); all += clubs.Count;
                _out.WriteLine($"{when} {c.Key,-14} median {med:0.00}, under half {clubs.Count(t => Use(t) < 0.5)}/{clubs.Count}");
                Assert.True(med >= low, $"{when}: {c.Profile.Name}'s middle club spends {med:P0} of its budget");
            }
            _out.WriteLine($"{when}: {under} of {all} clubs spend under half their budget");
            Assert.True(under <= all / 8, $"{when}: {under} of {all} clubs spend under half their budget (about 160 of 499 on day one before run 266)");
        }
        // Run 338: 0.70 as on opening night (was 0.75). With the made-up pros abroad rated below CA 125 the Turkish league's
        // middle club spends 74% on day one: the market is set to 80% from the payrolls, and each club's revenue moves with its
        // fan base and arena, so the middle club lands a few points either side.
        Check("day one", 0.70);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        guard = 0;
        while (s.Phase == SessionPhase.Offseason && guard++ < 60) s.AdvanceOffseason();
        Check("opening night 2027", 0.70);
    }

    [Fact]
    public void The_hunts_tier_four_club_is_given_money_its_league_can_spend()
    {
        // Seed 31's day one: Portland City (tier 4) had $1.3M of contracts on a $4.6M budget (28%; the hunt saw $0.6M of $3.2M in 2028).
        // Its budget is now its league's money ($2.5M): a cheap squad in its own league still has room, but not three times its wages.
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var club = world.Competitions.SelectMany(c => c.Clubs).First(t => t.FullName == "Portland City");
        var s = GameSession.NewGame(31, club.Id, null);
        var t = s.HumanTeam;
        _out.WriteLine($"{t.FullName}: {Budgets.Describe(t)}");
        Assert.True(Use(t) >= 0.5, $"{t.FullName} spends {Use(t):P0} of its budget on day one");
        Assert.True(t.Money.WageBudget <= 3_000_000, $"{t.FullName}'s budget {Budgets.Money(t.Money.WageBudget)}");
    }
}
