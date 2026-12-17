using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 448 probe (HW_LOWERPROBE=seeds): the levels and wage scales an American sees, and who of the top league's
/// players a lower-tier club could sign, at what wage.</summary>
public class LowerTierProbe
{
    private readonly ITestOutputHelper _out;
    public LowerTierProbe(ITestOutputHelper o) => _out = o;

    private static long Median(List<Player> ps)
    {
        var w = ps.Select(p => p.Contract?.Salary ?? 0).OrderBy(x => x).ToList();
        return w.Count == 0 ? 0 : w[w.Count / 2];
    }

    [Fact]
    public void Probe()
    {
        var env = Environment.GetEnvironmentVariable("HW_LOWERPROBE");
        if (string.IsNullOrEmpty(env)) return;
        bool old = Environment.GetEnvironmentVariable("HW_LOWERPROBE_OLD") == "1";
        if (old) GameWorld.LadderForComputer = false;
        if (Environment.GetEnvironmentVariable("HW_LOWERPROBE_SITOUT") == "1") GameWorld.SignStrandedOn = false;   // #1902's A/B
        bool sim = Environment.GetEnvironmentVariable("HW_LOWERPROBE_SIM") == "1";
        try {
        foreach (var seed in env.Split(',').Select(ulong.Parse))
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var teamId = world[UsaPyramid.Tier5].Clubs.First().Id;
            var s = GameSession.NewGame(seed, teamId, null);
            var w = s.World;
            var am = s.League.Teams.SelectMany(t => t.Roster).First(p => p.Nationality == "USA");
            _out.WriteLine($"seed {seed}: options for USA " + string.Join(", ", w.Options(am).Select(o => $"({o.Level:F1}, {o.Scale})")));
            foreach (var c in w.Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic).OrderByDescending(c => c.Profile.SalaryScale).Take(8))
                _out.WriteLine($"  {c.Key} scale {c.Profile.SalaryScale} level {(w.Levels.TryGetValue(c.Key, out var l) ? l : 0):F1} imports {c.Profile.ForeignLimit}");
            var nba = s.League.Teams.SelectMany(t => t.Roster).Where(p => p.Nationality == "USA").ToList();
            double top = w.Options(am)[0].Level;
            foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
            {
                var comp = w.Competitions.First(c => c.Key == key);
                var come = nba.Where(p => !w.PricedOut(p, comp, s.Today)).ToList();
                _out.WriteLine($"  {key}: {come.Count} of {nba.Count} US NBA players would come; CA>= top-10 {come.Count(p => p.CurrentAbility >= top - 10)}; e.g. "
                    + string.Join("; ", come.OrderByDescending(p => p.CurrentAbility).Take(4).Select(p => $"{p.Name} {p.CurrentAbility} {Budgets.Money(GameWorld.Salary(p, comp.Profile, s.Today))}")));
            }
            foreach (int ca in new[] { 80, 90, 95, 100, 105, 110, 115, 120, 130 })
            {
                var p = new Player { Id = 1, FirstName = "A", LastName = "B", Nationality = "USA", CurrentAbility = ca, PotentialAbility = ca, BirthDate = s.Today.AddYears(-29) };
                _out.WriteLine($"  CA {ca}: floor {Budgets.Money(w.AskingFloor(p, s.Today))}, market {Budgets.Money(ContractMarket.MarketSalary(ca, 29, Finance.HardCapDefault))}");
            }
            // Day one: each league's own players who'd be priced out of renewing there.
            foreach (var c in w.Competitions.Where(c => c.Clubs.Count > 0 && c.Profile.Kind == CompetitionKind.Domestic))
            {
                int n = c.Clubs.SelectMany(t => t.Roster).Count(p => w.PricedOut(p, c, s.Today, renewal: true));
                if (n > 0) _out.WriteLine($"  own players priced out of renewing: {c.Key} {n} of {c.Clubs.Sum(t => t.Roster.Count)}: " + string.Join("; ",
                    c.Clubs.SelectMany(t => t.Roster).Where(p => w.PricedOut(p, c, s.Today, renewal: true)).OrderBy(p => p.CurrentAbility).Take(3)
                        .Select(p => $"{p.Nationality} CA {p.CurrentAbility} age {p.Age(s.Today)} floor {Budgets.Money(w.AskingFloor(p, s.Today))} pays {Budgets.Money(GameWorld.Salary(p, c.Profile, s.Today))}")));
            }
            if (!sim) continue;
            var real = Hardwood.Core.RealWorld.RealPlayers.Lines.Select(l => l.Name).ToHashSet();
            int season = s.League.Season, guard = 0;
            while (s.League.Season == season && guard++ < 2000) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
            guard = 0;
            while ((s.Today.Month < 11 || s.Today.Month > 11) && guard++ < 200 && s.Phase != SessionPhase.Offseason) s.AdvanceDay();
            double topNow = w.Options(am)[0].Level;
            _out.WriteLine($"  after summer one ({s.Today}): top level {topNow:F1}");
            foreach (var key in new[] { UsaPyramid.Tier2, UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
            {
                var comp = w.Competitions.First(c => c.Key == key);
                var ros = comp.Clubs.SelectMany(t => t.Roster).ToList();
                var nbaish = ros.Where(p => p.CurrentAbility >= topNow - 10).ToList();
                var realHere = ros.Where(p => real.Contains(p.Name)).ToList();
                _out.WriteLine($"  {key}: mean CA {ros.Average(p => p.CurrentAbility):F1}, CA >= top-10: {nbaish.Count} (median wage {Budgets.Money(Median(nbaish))}), real players {realHere.Count}: "
                    + string.Join("; ", realHere.OrderByDescending(p => p.CurrentAbility).Take(5).Select(p => $"{p.Name} {p.CurrentAbility} {Budgets.Money(p.Contract?.Salary ?? 0)}")));
            }
            var pool = s.League.FreeAgents.Where(p => p.Age(s.Today) <= 33).ToList();
            _out.WriteLine($"  #1902 signed elsewhere: {w.StrandedSigned.Count}: " + string.Join("; ", w.StrandedSigned.Select(x =>
                $"{x.player.Name} {x.player.CurrentAbility} ({x.player.Age(s.Today)}) {w.Competitions.FirstOrDefault(c => c.Clubs.Contains(x.to))?.Key} {x.to.Abbreviation} "
                + $"{Budgets.Money(x.player.Contract?.Salary ?? 0)} x {x.player.Contract?.Years}")));
            _out.WriteLine($"  pool <=33: {pool.Count}; CA >= top-10: {pool.Count(p => p.CurrentAbility >= topNow - 10)}; CA >= 100: {pool.Count(p => p.CurrentAbility >= 100)}; NBA rosters {s.League.Teams.Sum(t => t.Roster.Count)}");
        }
        } finally { GameWorld.LadderForComputer = true; GameWorld.SignStrandedOn = true; }
    }
}
