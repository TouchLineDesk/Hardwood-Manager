using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;

namespace Hardwood.Tests;

/// <summary>
/// H1025 (run 590): a star past 30 whom no NBA club has wage room for stays in the NBA for a season, instead of turning up in
/// Spain, Greece or the G League (Luka Dončić, 172 at 31, at Joventut for $5.0M).
/// </summary>
public class Run590StarVeteransTests
{
    /// <summary>A summer at free agency, with no NBA club holding any wage room.</summary>
    private static GameSession MarketWithNoRoom()
    {
        var s = GameSession.NewGame(2026, 1, null);
        for (int guard = 0; guard < 3000 && s.Offseason?.Phase != OffseasonPhase.FreeAgency; guard++)
            if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason!.Phase);
        s.League.FreeAgents.Clear();
        foreach (var t in s.League.Teams) t.Money.WageBudget = ContractMarket.Payroll(t);
        s.Offseason!.NewcomerBudget = _ => 0;   // run 597 (H804): the clubs going up shop too, so they have no room either
        return s;
    }

    /// <summary>A computer club's man of this ability and age, out of contract.</summary>
    private static Player Free(GameSession s, int ability, int age, string? name = null)
    {
        var club = s.League.Teams.Where(t => t.Id != s.HumanTeam.Id && !s.Offseason!.IsGoingDown(t)).OrderByDescending(t => t.Roster.Count).ThenBy(t => t.Id).First();
        var p = club.Roster.OrderBy(x => x.CurrentAbility).ThenBy(x => x.Id).First();
        club.Roster.Remove(p);
        club.Money.WageBudget = ContractMarket.Payroll(club);   // his wage leaves no room behind
        p.TeamId = null; p.Contract = null; p.DraftRightsTeamId = null;
        p.CurrentAbility = ability; p.PotentialAbility = ability;
        void Set(string property, object value) => typeof(Player).GetProperty(property)!.SetValue(p, value);   // init-only
        Set(nameof(Player.BirthDate), s.Offseason!.Date.AddYears(-age).AddDays(-30));
        if (name != null) { Set(nameof(Player.FirstName), name); Set(nameof(Player.LastName), "Madeup"); }
        s.League.FreeAgents.Add(p);
        return p;
    }

    [Theory]
    [InlineData(172, 31, null)]        // Dončić
    [InlineData(153, 33, null)]        // Murray
    [InlineData(136, 38, null)]        // the edges: one over the minimum-deal line, the oldest who settles
    [InlineData(160, 32, "Invented")]  // a made-up star the same
    public void A_star_past_thirty_stays_in_the_nba_for_one_season(int ability, int age, string? name)
    {
        var s = MarketWithNoRoom();
        var p = Free(s, ability, age, name);
        s.Offseason!.AiSettle(s.HumanTeam.Id);

        var club = s.League.Teams.Single(t => t.Roster.Contains(p));
        Assert.NotEqual(s.HumanTeam.Id, club.Id);
        Assert.False(s.Offseason.IsGoingDown(club));
        Assert.Equal(1, p.Contract!.Years);
        long ask = ContractMarket.MarketSalary(ability, age, s.League.Finance);
        Assert.InRange(p.Contract.Salary, (long)(ask * Offseason.SettleShare) - 10_000, ask);
        Assert.True(club.Roster.Count <= s.League.Finance.RosterMax);
        Assert.True(ContractMarket.Payroll(club) <= club.Money.WageBudget, "the owner covers it");
        Assert.DoesNotContain(p, s.League.FreeAgents);
    }

    [Theory]
    [InlineData(172, 39)]   // too old
    [InlineData(130, 32)]   // a made-up man who isn't a star: the leagues abroad are where he goes
    public void Nobody_else_past_thirty_is_kept(int ability, int age)
    {
        var s = MarketWithNoRoom();
        var p = Free(s, ability, age, "Invented");
        s.Offseason!.AiSettle(s.HumanTeam.Id);
        Assert.Contains(p, s.League.FreeAgents);
    }

    [Fact]
    public void With_no_club_able_to_pay_he_never_goes_to_one_in_debt_that_would_let_him_down()
    {
        var s = MarketWithNoRoom();
        var p = Free(s, 172, 31);
        foreach (var t in s.League.Teams) foreach (var x in t.Roster) if (x.Contract is { } c) c.Salary *= 3;   // far over every club's means
        foreach (var t in s.League.Teams) { t.Money.WageBudget = ContractMarket.Payroll(t); t.Money.Balance = 1_000_000; }
        var first = s.League.Teams.Where(t => t.Id != s.HumanTeam.Id && !s.Offseason!.IsGoingDown(t)).OrderBy(t => t.Id).First();
        first.Money.Balance = -1;
        s.Offseason!.AiSettle(s.HumanTeam.Id);
        Assert.True(s.League.Teams.Single(t => t.Roster.Contains(p)).Money.Balance >= 0);
    }

    [Fact]
    public void Who_counts_as_a_star_veteran()
    {
        var on = new DateOnly(2030, 7, 1);
        Player P(int ca, int age) => new() { FirstName = "A", LastName = "B", CurrentAbility = ca, PotentialAbility = ca, BirthDate = on.AddYears(-age) };
        Assert.True(ContractMarket.IsPrime(P(172, 30), on));
        Assert.False(ContractMarket.IsStarVeteran(P(172, 30), on));   // one rule or the other, never both
        Assert.True(ContractMarket.IsStarVeteran(P(172, 31), on));
        Assert.True(ContractMarket.IsStarVeteran(P(ContractMarket.StarVeteranLine, Offseason.SettleOldestAge), on));
        Assert.False(ContractMarket.IsPrime(P(172, 31), on));
        Assert.False(ContractMarket.IsStarVeteran(P(Offseason.SettleMinimumCap, 31), on));   // he takes a small deal (AiSettle)
        Assert.False(ContractMarket.IsStarVeteran(P(172, Offseason.SettleOldestAge + 1), on));
    }
}
