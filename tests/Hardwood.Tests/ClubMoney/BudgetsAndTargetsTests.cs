using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.ClubMoney;

/// <summary>
/// Run 446: H354 (a top-league budget read its payroll to the $10K), H376 (win targets outran what the squad just did) and
/// H414 (a club going up renewed at the old league's wages).
/// </summary>
public class BudgetsAndTargetsTests
{
    private readonly ITestOutputHelper _out;
    public BudgetsAndTargetsTests(ITestOutputHelper o) => _out = o;

    private static Team Club(long budget, long balance, params long[] wages)
    {
        var t = new Team { City = "X", Name = "Test", Abbreviation = "X", Division = "X" };
        t.Money.Ready = true; t.Money.WageBudget = budget; t.Money.Balance = balance;
        int id = 1;
        foreach (var w in wages) t.Roster.Add(new Player { Id = id++, FirstName = "A", LastName = "B", Contract = new Contract { Years = 2, Salary = w } });
        return t;
    }

    [Fact]
    public void H354_a_solvent_owner_keeps_room_for_one_minimum_deal()
    {
        // Phoenix's line: $187.54M of $187.60M.
        var t = Club(187_600_000, 5_000_000, 100_000_000, 87_540_000);
        long up = Budgets.KeepInjuryRoom(t, 1_270_000);
        Assert.Equal(188_900_000, t.Money.WageBudget);   // payroll + the minimum, rounded up to $0.1M
        Assert.Equal(1_300_000, up);
        Assert.True(Budgets.Room(t) >= 1_270_000);
        // Already room for one: nothing moves (so it can't ratchet).
        Assert.Equal(0, Budgets.KeepInjuryRoom(t, 1_270_000));
        // An owner in debt doesn't.
        var poor = Club(187_600_000, -1, 187_540_000);
        Assert.Equal(0, Budgets.KeepInjuryRoom(poor, 1_270_000));
        Assert.Equal(187_600_000, poor.Money.WageBudget);
    }

    private static League NewLeague() => new WorldGenerator(new Rng(3)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));

    [Fact]
    public void H376_a_missed_target_is_not_raised_and_never_runs_far_past_the_wins_just_managed()
    {
        var league = NewLeague();
        Board.EnsureOwnersAndCoaches(league, 3);
        var ctx = LeagueContext.Nabl(league);
        var best = league.Teams.OrderBy(t => Board.ProjectedRank(league, t)).First();
        // Grant's Boston: 41-41 against 49, but the goal (a playoff round) beaten with a run to the conference finals.
        var boston = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.SecondRound, TargetWins = 49, Wins = 41, Achieved = SeasonGoal.ConferenceFinals };
        var next = Board.NextExpectations(ctx, best, 2027, boston, "nabl", 1, 1);
        _out.WriteLine($"after 41-41 v 49: {next.Goal}, {next.TargetWins}");
        Assert.True(next.TargetWins <= 41 + Board.TargetRiseOverWins, $"target {next.TargetWins}");
        // A target beaten keeps its old rules (rises at most 8, never past the wins + the step).
        var beat = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.SecondRound, TargetWins = 49, Wins = 58, Achieved = SeasonGoal.SecondRound };
        var after = Board.NextExpectations(ctx, best, 2027, beat, "nabl", 1, 1);
        _out.WriteLine($"after 58-24 v 49: {after.Goal}, {after.TargetWins}");
        Assert.InRange(after.TargetWins, 49, 57);
        // Missed by two (47 v 49): the cap alone would allow 53; a missed target isn't raised.
        var close = new Expectations { TeamId = best.Id, League = "nabl", Goal = SeasonGoal.SecondRound, TargetWins = 49, Wins = 47, Achieved = SeasonGoal.ConferenceFinals };
        Assert.True(Board.NextExpectations(ctx, best, 2027, close, "nabl", 1, 1).TargetWins <= 49);
    }

    [Fact]
    public void H414_a_club_going_up_renews_at_the_league_above_s_wages_inside_its_new_budget()
    {
        GameSession? up = null;
        foreach (ulong seed in new ulong[] { 31, 77 })
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            foreach (var club in world[UsaPyramid.Tier3].Clubs.OrderByDescending(t => QuickSim.Strength(t)).Take(2))
            {
                var s = GameSession.NewGame(seed, club.Id, null);
                int guard = 0;
                while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
                _out.WriteLine($"seed {seed} {s.HumanTeam.FullName}: going up {s.GoingUp()}");
                if (s.Phase == SessionPhase.Offseason && s.GoingUp() && s.MyExpiring.Any()) { up = s; break; }
            }
            if (up != null) break;
        }
        Assert.NotNull(up);
        var g = up!;
        var promo = g.MyPromotion();
        Assert.NotNull(promo);
        Assert.Equal(UsaPyramid.Tier2, promo!.Value.Key);
        Assert.True(g.MyTalksScale > g.MySalaryScale, $"{g.MyTalksScale} v {g.MySalaryScale}");
        Assert.True(g.MySummerBudget >= g.HumanTeam.Money.WageBudget);
        var p = g.MyExpiring.OrderByDescending(x => x.CurrentAbility).First();
        long ask = g.DemandOf(p).Wage;
        long oldScaleAsk = ContractTalks.Demand(p, g.HumanTeam, g.Offseason?.Date ?? g.Today, g.MySalaryScale, g.League.Finance, renewal: true, floor: g.MyAskingFloor(p)).Wage;
        _out.WriteLine($"{p.Name} (CA {p.CurrentAbility}): asks {Budgets.Money(ask)} (old league {Budgets.Money(oldScaleAsk)}); budget {Budgets.Money(g.HumanTeam.Money.WageBudget)} → summer {Budgets.Money(g.MySummerBudget)}");
        Assert.True(ask > oldScaleAsk, "priced on the league above");
        Assert.True(g.OwnerAllows(p, ask), "the promoted budget has room for his renewal");
    }
}
