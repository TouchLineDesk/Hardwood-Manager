using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.People;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// Career ties, step 5 (D88 A, `docs/career-ties-plan.md`): capped free-agency pulls. A computer club where a free agent grew
/// up gets a small lean in his choice (a tiebreaker); a former college player of yours, or one whose home is where your club
/// plays, asks a little less of you (5% and 3%, 6% at most), with a line saying why; the league's floors still hold.
/// </summary>
public class CareerTiesFreeAgencyPullTests
{
    private readonly ITestOutputHelper _out;
    public CareerTiesFreeAgencyPullTests(ITestOutputHelper output) => _out = output;

    private static Team Club(string city) => new() { City = city, Name = "Club", Abbreviation = city[..3].ToUpperInvariant(), Division = "" };

    [Fact]
    public void A_clubs_pull_is_home_state_region_or_nothing_and_never_a_guess()
    {
        var ohio = new Roots("OH", "USA", null, null, null, null, true);
        Assert.Equal(CareerTies.HomePull, CareerTies.PullOf(ohio, Club("Cleveland")));
        Assert.Equal(CareerTies.HomePull / 2, CareerTies.PullOf(ohio, Club("Detroit")), 9);      // Michigan: the same region
        Assert.Equal(0, CareerTies.PullOf(ohio, Club("Phoenix")));
        Assert.Equal(0, CareerTies.PullOf(ohio, Club("Riverbend")));                               // a town the game doesn't know
        var canada = new Roots(null, "Canada", null, null, null, null, false);
        Assert.Equal(CareerTies.HomePull, CareerTies.PullOf(canada, Club("Toronto")));
        Assert.Equal(0, CareerTies.PullOf(canada, Club("Boston")));
        var realAmerican = new Roots(null, "USA", null, null, null, null, false);                  // no state on record
        Assert.Equal(0, CareerTies.PullOf(realAmerican, Club("Boston")));
        Assert.Equal(0, CareerTies.PullOf(realAmerican, Club("Toronto")));
        // A tiebreaker: below one position of need (0.05) plus a seventh of the random lean (0.35).
        Assert.True(CareerTies.HomePull <= 0.05);
    }

    [Fact]
    public void A_tie_lowers_the_opening_ask_by_its_share_up_to_the_cap_and_the_floor_holds()
    {
        var league = new WorldGenerator(new Rng(11)).Generate("Test League", 2026, new DateOnly(2026, 10, 1));
        var club = league.Teams[0];
        var p = league.AllActivePlayers.Where(x => x.CurrentAbility >= 110).OrderBy(x => x.Id).First();
        var on = new DateOnly(2026, 10, 1);
        long none = ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false).Wage;
        long home = ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false, tie: CareerTies.HomeShare).Wage;
        long both = ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false, tie: 0.08).Wage;
        long capped = ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false, tie: CareerTies.MaxTieShare).Wage;
        Assert.InRange(home, (long)(none * 0.965), (long)(none * 0.975) + 10_000);
        Assert.Equal(capped, both);                                                               // never more than 6% off
        Assert.True(capped < home);
        // A floor above his ask: the tie takes nothing off it.
        long floor = none * 2;
        Assert.Equal(floor, ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false, floor: floor, tie: CareerTies.MaxTieShare).Wage);
        // No tie: the ask is the same as before step 5.
        Assert.Equal(none, ContractTalks.Demand(p, club, on, 1, league.Finance, renewal: false, tie: 0).Wage);
    }

    /// <summary>A Boston career: a made-up free agent from Massachusetts asks 3% less with a line saying why; one who also
    /// played for you in college asks the capped 6%; a player from elsewhere has no line; your own player has none.</summary>
    [Fact]
    public void Your_club_gets_the_tie_share_with_a_line_and_he_is_glad_to_join()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        var s = GameSession.NewGame(2026, probe.Teams.First(t => t.Abbreviation == "BOS").Id, null);
        var cw = s.World.College!;
        // Day one has no free agents: free a few made-up players from clubs abroad.
        foreach (var club in s.World.Clubs.Take(6))
            foreach (var x in club.Roster.Where(x => !SecondCareers.IsReal(x)).OrderByDescending(x => x.CurrentAbility).Take(3).ToList())
            { club.Roster.Remove(x); x.TeamId = null; x.Contract = null; s.League.FreeAgents.Add(x); }
        var pool = s.League.FreeAgents.Where(p => s.CannotTalkWithRoom(p) == null).OrderByDescending(p => p.CurrentAbility).ThenBy(p => p.Id).ToList();
        _out.WriteLine($"free agents {s.League.FreeAgents.Count}, talkable {pool.Count}");
        var other = pool.First(p => s.RootsOf(p).State != "MA" && cw.Ties.GetValueOrDefault(p.Id) == null);
        // A free agent who grew up in Massachusetts (kept on his college tie, as the college game keeps it).
        var local = pool.First(p => p != other && p.Nationality == "USA" && cw.Ties.GetValueOrDefault(p.Id) == null);
        var program = cw.Programs.First();
        cw.Ties[local.Id] = new PlayerTie { State = "MA", ProgramId = program.Id, From = 2022, To = 2025 };
        Assert.Equal("MA", s.RootsOf(local).State);
        _out.WriteLine($"local {local.Name} CA {local.CurrentAbility}, other {other.Name}");

        var (share, line) = s.TieShare(local);
        Assert.Equal(CareerTies.HomeShare, share);
        Assert.Contains("grew up in Massachusetts", line);
        Assert.Contains("3% less", s.TieNote(local));
        long plain = ContractTalks.Demand(local, s.HumanTeam, s.Today, s.MySalaryScale, s.League.Finance, false, s.MyAskingFloor(local)).Wage;
        Assert.True(s.PeekDemand(local).Wage < plain, $"{s.PeekDemand(local).Wage} v {plain}");

        Assert.Equal((0.0, (string?)null), s.TieShare(other));
        Assert.Null(s.TieNote(other));
        Assert.All(s.HumanTeam.Roster, p => Assert.Equal(0, s.TieShare(p).Share));

        // He played for you at a program in your book: 5% + 3% is capped at 6%.
        cw.MyCareer.Seasons.Add(new CoachSeason { Year = 2023, ProgramId = program.Id, Program = program.FullName });
        Assert.NotNull(s.PlayedForYou(local));
        var both = s.TieShare(local);
        Assert.Equal(CareerTies.MaxTieShare, both.Share);
        Assert.Contains($"played for you at {program.FullName}", both.Line);
        Assert.Contains("6% less", both.Line);
        _out.WriteLine(both.Line);

        // He signs at his ask and joins in a better mood than a plain signing.
        while (s.RosterFull) Assert.Null(s.Waive(s.HumanTeam.Roster.OrderBy(x => x.Contract?.Salary ?? 0).ThenBy(x => x.Id).First(), ignoreMinimum: true));
        s.HumanTeam.Money.WageBudget += 60_000_000;   // the owner's room isn't what this test is about
        var d = s.DemandOf(local);
        var reply = s.Offer(local, d.Wage, d.Years);
        Assert.True(reply.Accepted, reply.Text);
        Assert.True(local.Morale >= 58 + CareerTies.MoraleLift(CareerTies.MaxTieShare) - 0.001, $"morale {local.Morale}");
        Assert.Equal(0, s.TieShare(local).Share);   // he's yours now: renewals use the loyalty rule
    }

    /// <summary>The computer clubs' choice: with a pull wired, a club that pulls every free agent hard gets the best one
    /// (it didn't without); with no pull the choices are the old ones (the same league, same seed, same signings).</summary>
    [Fact]
    public void The_summer_choice_reads_the_pull_and_without_one_nothing_moves()
    {
        int target = -1;
        List<int>? byRoom = null;
        (League league, Offseason off) Summer(Func<Player, Team, double>? pull)
        {
            var league = new WorldGenerator(new Rng(11)).Generate("Test League", 2026, new DateOnly(2026, 10, 1));
            var rng = new Rng(11);
            var schedule = ScheduleBuilder.Build(league, new DateOnly(2026, 10, 21), rng);
            var outcome = new SeasonSimulator(rng).Run(league, schedule);
            var off = new Offseason(league, outcome, new Dictionary<int, PlayerSeasonStats>(), rng) { HomePullOf = pull };
            off.Begin();
            off.AdvanceToDraft();
            off.AdvanceToFreeAgency();
            byRoom ??= league.Teams.OrderByDescending(off.Room).ThenBy(t => t.Id).Select(t => t.Id).ToList();
            off.AiFreeAgency(null);
            return (league, off);
        }
        var (_, a) = Summer(null);
        // Run 524 (H707's morale moved seed 11's season): the club with the most room that didn't already get the best free
        // agent without a pull, so the pull is what moves him.
        target = byRoom!.First(id => id != a.Report.FreeAgentSignings[0].team.Id);
        var (_, b) = Summer((p, t) => 0);
        Assert.Equal(a.Report.FreeAgentSignings.Select(x => (x.player.Id, x.team.Id)), b.Report.FreeAgentSignings.Select(x => (x.player.Id, x.team.Id)));
        var (_, c) = Summer((p, t) => t.Id == target ? 1.0 : 0);
        int Got(Offseason o) => o.Report.FreeAgentSignings.Count(x => x.team.Id == target && ContractMarket.Value(x.player, o.Date) >= 120);
        _out.WriteLine($"target club's top signings: no pull {Got(a)}, pulled {Got(c)}");
        // The best free agent goes where the money and the lean say; pulled hard, he goes to the club with the most room.
        Assert.NotEqual(target, a.Report.FreeAgentSignings[0].team.Id);
        Assert.Equal(target, c.Report.FreeAgentSignings[0].team.Id);
        // H271 + H581 (run 443): a club pulled hard spends its room on the best first, so it may sign fewer men of 120+
        // (seed 11: 6 → 3 once the season's results moved); what it gets is better, not more.
        double Best(Offseason o) => o.Report.FreeAgentSignings.Where(x => x.team.Id == target).Select(x => ContractMarket.Value(x.player, o.Date)).DefaultIfEmpty(0.0).Max();
        _out.WriteLine($"target club's best signing: no pull {Best(a)}, pulled {Best(c)}");
        Assert.True(Best(c) >= Best(a));
    }
}
