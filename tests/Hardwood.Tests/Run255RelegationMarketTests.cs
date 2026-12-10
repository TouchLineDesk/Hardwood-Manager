using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 255, H129/K47: a top-league club going down bargains for the league it's going to. Its room to spend is the
/// league below's budget less the cut payroll, in that league's money, and a player good enough to ask a floor of a club there
/// asks it after the relegation cut (so Jimmy Butler doesn't join the Aces at $21.7M on their way to the G League).</summary>
public class Run255RelegationMarketTests
{
    private readonly ITestOutputHelper _out;
    public Run255RelegationMarketTests(ITestOutputHelper output) => _out = output;

    private static GameSession ToFreeAgency(ulong seed)
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
        var teamId = probe.Teams.OrderBy(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(seed, teamId, null);
        s.Job.Current!.TargetWins = 0;
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        guard = 0;
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && s.Phase == SessionPhase.Offseason && guard++ < 40) s.AdvanceOffseason();
        Assert.Equal(OffseasonPhase.FreeAgency, s.Offseason.Phase);
        return s;
    }

    [Fact]
    public void Going_down_the_room_is_the_league_below_and_stars_ask_after_the_cut()
    {
        // Run 387 (H432): ask the game, not the seed. With the fourth quarter no longer squeezing leads, seed 31's weakest
        // club finished above the drop; take the first seed whose weakest club goes down.
        GameSession s = null!;
        foreach (var seed in new ulong[] { 31, 77, 9, 2026, 5 })
        {
            s = ToFreeAgency(seed);
            if (s.GoingDown()) break;
        }
        var down = s.RelegationOutlook();
        _out.WriteLine($"{s.HumanTeam.FullName}: going down {s.GoingDown()}, outlook {down}, budget {s.HumanTeam.Money.WageBudget}, summer {s.MySummerBudget}, committed {s.MyCommittedWages}, room {s.MyWageRoom}");
        Assert.True(s.GoingDown());
        var d = down!.Value;
        Assert.True(d.Keep < 1);

        // The room to spend is next season's budget less the cut payroll, at today's wages (a deal signed now is cut too: run 229).
        long gLeagueRoom = (long)(Math.Max(0, d.BudgetAfter - d.PayrollAfter) / d.Keep);
        Assert.True(s.MySummerBudget - s.MyCommittedWages <= gLeagueRoom + 1000, $"to spend {s.MySummerBudget - s.MyCommittedWages} > {gLeagueRoom}");

        // Free agents who'd ask a floor of a club in the league below ask it after the cut, capped at their max deal.
        int stars = 0, roles = 0;
        // Run 265: the summer floor now starts at the top league's bench players (5 under its average), so the best 60 free
        // agents all ask one; the best 150 reach the role players below.
        foreach (var p in s.League.FreeAgents.OrderByDescending(p => p.CurrentAbility).Take(150))
        {
            long below = s.World.SummerAskingFloor(p, s.Offseason!.Date, relegation: true);   // run 271: a relegation summer keeps run 265's ramp
            long ask = s.PeekDemand(p).Wage;
            long floor = s.MyRelegationFloor(p);
            if (below > 0)
            {
                stars++;
                long max = ContractMarket.MaxSalary(p, s.Offseason.Date, s.League.Finance);
                Assert.Equal(Math.Min(max, (long)Math.Round(below / d.Keep / 10_000) * 10_000), floor);
                Assert.True(ask >= floor);
                Assert.True(ask >= max || ask * d.Keep >= below - 10_000, $"{p.Name} asks {ask}: after the cut he's paid at least his floor there");
                long usual = ContractMarket.MarketSalary(p.CurrentAbility, p.Age(s.Offseason.Date), s.League.Finance);
                if (floor > usual) { Assert.NotNull(s.AskingFloorNote(p)); Assert.Contains("going down", s.AskingFloorNote(p)); }
                if (stars == 1) _out.WriteLine($"{p.Name} ({p.Age(s.Offseason.Date)}, CA {p.CurrentAbility}): floor below {below}, asks {ask}: {s.AskingFloorNote(p)}");
            }
            else { roles++; Assert.Equal(0, floor); }
        }
        _out.WriteLine($"stars {stars}, role players {roles}");
        Assert.True(stars > 0);
        Assert.True(roles >= 20, $"the sample still reaches the role players below the floor ({roles})");

        // Review: your sporting director meets the same asks (the computer's free agency with your club in it).
        var floors = s.League.FreeAgents.ToDictionary(p => p.Id, p => s.MyRelegationFloor(p));
        var o = s.Offseason!;
        o.HumanBudgetCap = s.MySummerBudget;
        o.HumanAskFloor = s.MyRelegationFloor;
        int before = o.Report.FreeAgentSignings.Count;
        o.AiFreeAgency(null);
        var ours = o.Report.FreeAgentSignings.Skip(before).Where(x => x.team.Id == s.HumanTeam.Id).ToList();
        foreach (var x in ours) _out.WriteLine($"director signed {x.player.Name} CA {x.player.CurrentAbility} at {x.salary} (floor {floors[x.player.Id]})");
        Assert.All(ours, x => Assert.True(x.salary >= floors[x.player.Id] || x.salary == s.League.Finance.MinSalary));
    }

    [Fact]
    public void A_club_staying_up_pays_the_usual_top_league_asks()
    {
        var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var teamId = probe.Teams.OrderByDescending(t => QuickSim.Strength(t)).First().Id;
        var s = GameSession.NewGame(31, teamId, null);
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 700) s.AdvanceDay();
        guard = 0;
        while (s.Offseason!.Phase != OffseasonPhase.FreeAgency && s.Phase == SessionPhase.Offseason && guard++ < 40) s.AdvanceOffseason();
        Assert.False(s.GoingDown());
        Assert.All(s.League.FreeAgents.Take(40), p => Assert.Equal(0, s.MyRelegationFloor(p)));
        Assert.All(s.League.FreeAgents.Take(40), p => Assert.Equal(0, s.MyAskingFloor(p)));
        Assert.Equal(s.HumanTeam.Money.WageBudget, s.MySummerBudget);
    }
}
