using Hardwood.Core;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 449 probe (HW_CHEAPPROBE=seeds, HW_CHEAPPROBE_SUMMERS=n): after each summer, the top league's players of CA
/// 120+ on a deal that began that summer at no more than twice the minimum (H315), and what the summer's routes paid.</summary>
public class CheapVeteransProbe
{
    private readonly ITestOutputHelper _out;
    public CheapVeteransProbe(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Probe()
    {
        var env = Environment.GetEnvironmentVariable("HW_CHEAPPROBE");
        if (string.IsNullOrEmpty(env)) return;
        int summers = int.TryParse(Environment.GetEnvironmentVariable("HW_CHEAPPROBE_SUMMERS"), out var n) ? n : 2;
        foreach (var seed in env.Split(',').Select(ulong.Parse))
        {
            var s = GameSession.NewGame(seed, 1, null);
            for (int k = 0; k < summers; k++)
            {
                int season = s.League.Season, guard = 0;
                while (s.League.Season == season && guard++ < 3000) { if (s.Phase == SessionPhase.Offseason) s.AdvanceOffseason(); else s.AdvanceDay(); }
                var fin = s.League.Finance;
                var signed = s.League.Teams.SelectMany(t => t.Roster.Select(p => (t, p)))
                    .Where(x => x.p.Contract is { } c && c.StartSeason == s.League.Season).ToList();
                var cheap = signed.Where(x => x.p.CurrentAbility >= 120 && x.p.Contract!.Salary <= fin.MinSalary * 2).OrderByDescending(x => x.p.CurrentAbility).ToList();
                var mins = signed.Where(x => x.p.Contract!.Salary <= fin.MinSalary * 2).ToList();
                _out.WriteLine($"seed {seed} summer {k + 1} ({s.League.Season}): new deals {signed.Count}; at <= 2x min {mins.Count}; CA 120+ at <= 2x min {cheap.Count} (125+ {cheap.Count(x => x.p.CurrentAbility >= 125)}, 130+ {cheap.Count(x => x.p.CurrentAbility >= 130)})");
                foreach (var (t, p) in cheap.Take(10))
                    _out.WriteLine($"   {p.Name} CA {p.CurrentAbility} age {p.Age(s.Today)} {t.Abbreviation} {Budgets.Money(p.Contract!.Salary)} x{p.Contract.Years} (ask {Budgets.Money(ContractMarket.MarketSalary(p.CurrentAbility, p.Age(s.Today), fin))})");
                var mid = signed.Where(x => x.p.CurrentAbility >= 120).Select(x => x.p.Contract!.Salary).OrderBy(x => x).ToList();
                _out.WriteLine($"   CA 120+ new deals {mid.Count}, median {Budgets.Money(mid.Count == 0 ? 0 : mid[mid.Count / 2])}; unsigned CA 120+ <=34: {s.League.FreeAgents.Count(p => p.CurrentAbility >= 120 && p.Age(s.Today) <= 34)}; NBA mean payroll {Budgets.Money((long)s.League.Teams.Average(t => (double)ContractMarket.Payroll(t)))}");
            }
        }
    }
}
