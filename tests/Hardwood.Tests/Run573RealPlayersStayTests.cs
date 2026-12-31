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
    [InlineData(2026ul)]
    public void Players_good_enough_for_the_top_league_leave_a_club_going_down(ulong seed)
    {
        var s = ToFreeAgency(seed);
        var o = s.Offseason!;
        var down = s.League.Teams.Where(o.IsGoingDown).ToList();
        Assert.NotEmpty(down);
        foreach (var x in s.RelegationLeft)
            _out.WriteLine($"{x.Player.Name} (CA {x.Player.CurrentAbility}, {x.Player.Age(o.Date)}) {x.From.Abbreviation} → {x.To.Abbreviation}, {Budgets.Money(x.Player.Contract?.Salary ?? 0)}");
        // Run 577: who goes down depends on the season. On seed 31 Brooklyn now sell their one starter (CA 152) for a fee, so nobody
        // is left to go on a free: they left either way. Run 581: seed 77 sells its four; seed 2026 has men who go on a free.
        Assert.True(s.RelegationSold.Count + s.RelegationLeft.Count > 0);
        if (seed == 2026) Assert.NotEmpty(s.RelegationLeft);
        _out.WriteLine($"seed {seed}: sold {s.RelegationSold.Count}, left {s.RelegationLeft.Count}");
        foreach (var (p, from, to) in s.RelegationLeft)
        {
            Assert.True(o.IsGoingDown(from));
            Assert.False(o.IsGoingDown(to));
            Assert.NotEqual(s.HumanTeam, to);
            Assert.DoesNotContain(p, from.Roster);
            Assert.DoesNotContain(s.League.Teams.Where(o.IsGoingDown), t => t.Roster.Contains(p));   // (his new club may already have sold him on)
        }
        Assert.All(s.League.Teams, t => Assert.True(t.Roster.Count <= s.League.Finance.RosterMax));
        // Nobody is in two places.
        var everyone = s.League.Teams.SelectMany(t => t.Roster).Concat(s.League.FreeAgents).Select(p => p.Id).ToList();
        Assert.Equal(everyone.Count, everyone.Distinct().Count());
        // Nobody of a starter's level is left behind (Randle, CA 154, and Irving, 135, were).
        double bar = UsaPyramid.RotationBar(s.League.Teams);
        var left = down.SelectMany(t => t.Roster).Where(p => p.CurrentAbility >= bar + 25).ToList();
        _out.WriteLine($"bar {bar}; still there: {string.Join(", ", left.Select(p => $"{p.Name} {p.CurrentAbility}"))}");
        Assert.Empty(left);
    }

    /// <summary>Review of #684: a club of seven or eight men passed the first version's check however many left (one man stayed
    /// at one club, seed 77's third summer). Read right after the step, before free agency refills the squad.</summary>
    [Theory]
    [InlineData(77ul, 3)]
    [InlineData(2026ul, 3)]
    public void A_club_going_down_keeps_a_core(ulong seed, int summers)
    {
        var s = ToFreeAgency(seed);
        for (int k = 1; ; k++)
        {
            // Run 594: the NBA's last clubs can all win their promotion playoffs, so some summers nobody goes down (the third, on both seeds).
            var goingDown = s.League.Teams.Where(t => s.Offseason!.IsGoingDown(t) && t != s.HumanTeam).ToList();
            _out.WriteLine($"summer {k}: {goingDown.Count} go down");
            Assert.Equal(goingDown.Select(t => t.Id).Order(), s.RelegationKept.Select(x => x.Club.Id).Order());
            foreach (var x in s.RelegationKept)
            {
                var left = s.RelegationLeft.Where(l => l.From == x.Club).Select(l => l.Player).ToList();
                _out.WriteLine($"summer {k} {x.Club.Abbreviation}: {x.Men} men stay, best eight {x.BestEight:F1} (below {x.Below:F1}); left on a free: {string.Join(", ", left.Select(p => p.CurrentAbility))}");
                // Whoever leaves a thin or weak squad is a starter up there, never its core.
                if (x.Men < GameSession.RelegationSellerFloor || x.BestEight < x.Below)
                    Assert.All(left, p => Assert.True(p.CurrentAbility >= x.Bar + GameSession.RelegationStarMargin, $"{p.Name} {p.CurrentAbility}, bar {x.Bar}"));
            }
            // Nobody sure of a place up there signed a new deal with a club going down.
            // (A man bought from a league below or abroad steps up all the same: Pablo Cortes, 122, from Baskonia to Indiana, run 597. Not one from a club coming up.)
            bool SteppedUp(Player p) => s.TransferLog.LastOrDefault(r => r.PlayerId == p.Id && r.Date.Year == s.Today.Year && r.Date.Month >= 6) is { } r
                && s.FindTeam(r.FromTeamId) is { } from && !s.League.Teams.Contains(from) && !s.SummerGoingUp(from);
            double sure = s.RelegationKept.Select(x => x.Bar).FirstOrDefault(double.MaxValue) + 25;
            Assert.DoesNotContain(s.RelegationKept.SelectMany(x => x.Club.Roster), p => p.CurrentAbility >= sure && p.Contract?.StartSeason == s.League.Season + 1 && !SteppedUp(p));
            if (k == summers) break;
            int year = s.League.Season, guard = 0;
            while ((s.League.Season == year || s.Offseason?.Phase != OffseasonPhase.FreeAgency) && guard++ < 1500)
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
        }
    }

    [Fact]
    public void Your_own_club_going_down_loses_nobody_here()
    {
        foreach (ulong seed in new[] { 31ul, 77ul, 2026ul, 9ul })
        {
            var (probe, _) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var s = GameSession.NewGame(seed, probe.Teams.OrderBy(t => QuickSim.Strength(t)).First().Id, null);
            var mine = s.HumanTeam;
            int guard = 0;
            while ((s.Offseason == null || s.Offseason.Phase != OffseasonPhase.FreeAgency) && guard++ < 800)
                if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay();
            bool down = s.Employed && s.Offseason!.IsGoingDown(mine);
            _out.WriteLine($"seed {seed}: {mine.FullName}, still yours {s.Employed}, going down {down}");
            if (!down) continue;
            Assert.DoesNotContain(s.RelegationLeft, x => x.From == mine);
            Assert.DoesNotContain(s.RelegationSold, x => x.From == mine);
            Assert.DoesNotContain(s.RelegationKept, x => x.Club == mine);
            return;
        }
        Assert.Fail("no seed took your club down: pick a weaker one");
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
            Assert.InRange(r / m, 0.62, 0.78);
        }
        Assert.InRange(Rate(real, 110, 40) / Rate(madeUp, 110, 40), 0.97, 1.03);   // 40 is still the end
        Assert.InRange(Rate(real, 78, 32) / Rate(madeUp, 78, 32), 0.9, 1.1);       // not a man who has fallen out of the league
    }
}
