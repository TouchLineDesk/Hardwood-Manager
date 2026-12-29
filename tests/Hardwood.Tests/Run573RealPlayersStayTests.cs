using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// K1 (run 573; Danny, Dec 21): when a club goes down, any player good enough for the top league can leave for one of its
/// clubs, not only the men with a release clause; and real veterans retire a little later.
/// </summary>
public class Run573RealPlayersStayTests
{
    private readonly ITestOutputHelper _out;
    public Run573RealPlayersStayTests(ITestOutputHelper o) => _out = o;

    private static readonly DateOnly Summer = new(2027, 7, 1);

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

    [Theory]
    [InlineData(31ul)]
    [InlineData(77ul)]
    public void Players_good_enough_for_the_top_league_leave_a_club_going_down(ulong seed)
    {
        var s = ToFreeAgency(seed);
        var o = s.Offseason!;
        var down = s.League.Teams.Where(o.IsGoingDown).ToList();
        Assert.NotEmpty(down);
        foreach (var x in s.RelegationLeft)
            _out.WriteLine($"{x.Player.Name} (CA {x.Player.CurrentAbility}, {x.Player.Age(o.Date)}) {x.From.Abbreviation} → {x.To.Abbreviation}, {Budgets.Money(x.Player.Contract?.Salary ?? 0)}");
        Assert.NotEmpty(s.RelegationLeft);
        foreach (var (p, from, to) in s.RelegationLeft)
        {
            Assert.True(o.IsGoingDown(from));
            Assert.False(o.IsGoingDown(to));
            Assert.NotEqual(s.HumanTeam, to);
            Assert.Contains(p, to.Roster);
            Assert.DoesNotContain(p, from.Roster);
            Assert.Equal(to.Id, p.TeamId);
            Assert.True(p.Contract is { Years: >= 1 } c && c.Salary >= s.League.Finance.MinSalary);
        }
        Assert.All(s.League.Teams, t => Assert.True(t.Roster.Count <= s.League.Finance.RosterMax));
        // Nobody is in two places.
        var everyone = s.League.Teams.SelectMany(t => t.Roster).Concat(s.League.FreeAgents).Select(p => p.Id).ToList();
        Assert.Equal(everyone.Count, everyone.Distinct().Count());
        // Nobody of a starter's level is left behind (Randle, CA 154, and Irving, 135, were).
        double bar = UsaPyramid.RotationBar(s.League.Teams);
        var left = down.SelectMany(t => t.Roster).Where(p => p.CurrentAbility >= bar + 40).ToList();
        _out.WriteLine($"bar {bar}; still there: {string.Join(", ", left.Select(p => $"{p.Name} {p.CurrentAbility}"))}");
        Assert.Empty(left);
    }

    [Fact]
    public void A_club_going_down_keeps_a_core()
    {
        var s = ToFreeAgency(31);
        double below = s.World[UsaPyramid.Tier2].Clubs.Average(Eight);
        foreach (var t in s.League.Teams.Where(s.Offseason!.IsGoingDown))
        {
            _out.WriteLine($"{t.Abbreviation}: {t.Roster.Count} men, best eight {Eight(t):F1}; the league below {below:F1}");
            Assert.True(Eight(t) >= below - 15, $"{t.FullName} was emptied");
        }
        static double Eight(Team t) => t.Roster.Select(p => (double)p.CurrentAbility).OrderByDescending(x => x).Take(8).DefaultIfEmpty(0).Average();
    }

    [Fact]
    public void Real_veterans_retire_a_little_later()
    {
        string real = Hardwood.Core.RealWorld.RealPlayers.Lines[0].Name;
        double Rate(string name, int ca, int age)
        {
            var parts = name.Split(' ', 2);
            var p = new Player { Id = 1, FirstName = parts[0], LastName = parts[1], CurrentAbility = ca, PotentialAbility = ca,
                                 BirthDate = Summer.AddYears(-age).AddDays(-30), Hidden = new HiddenTraits { Ambition = 10 } };
            var dev = new DevelopmentEngine(new Rng(573));
            int n = 0;
            for (int i = 0; i < 6000; i++) if (dev.ShouldRetire(p, Summer, 25)) n++;
            return n / 6000.0;
        }
        const string madeUp = "Zebulon Quillfeather";
        Assert.False(Hardwood.Core.RealWorld.RealNames.IsRealPlayer(madeUp));
        foreach (var (ca, age) in new[] { (110, 35), (110, 36), (110, 38) })
        {
            double r = Rate(real, ca, age), m = Rate(madeUp, ca, age);
            _out.WriteLine($"CA {ca} at {age}: real {r:P0}, made-up {m:P0}");
            Assert.InRange(r / m, 0.42, 0.58);
        }
        Assert.InRange(Rate(real, 110, 40) / Rate(madeUp, 110, 40), 0.97, 1.03);   // 40 is still the end
        Assert.InRange(Rate(real, 78, 32) / Rate(madeUp, 78, 32), 0.9, 1.1);       // not a man who has fallen out of the league
    }
}
