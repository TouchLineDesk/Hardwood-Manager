using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

public class YouthPipelineProbe
{
    private readonly ITestOutputHelper _out;
    public YouthPipelineProbe(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Probe()
    {
        if (Environment.GetEnvironmentVariable("HW_YOUTHPROBE") is not { } seeds) return;
        foreach (var seed in seeds.Split(",").Select(ulong.Parse))
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
            var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
            var s = GameSession.NewGame(seed, me.Id, null);
            foreach (var y in new[] { 2027, 2028 })
                foreach (var ev in YouthCups.EventsIn(y))
                {
                    var ents = YouthCups.Entries(s, ev.Start, YouthCups.LimitOf(ev));
                    _out.WriteLine("  by nation: " + string.Join(", ", ents.GroupBy(e => e.P.Nationality).OrderByDescending(g => g.Count()).Take(25).Select(g => $"{g.Key} {g.Count()} (best {g.Max(e => e.P.CurrentAbility)})")));
                    var u23 = Hardwood.Core.International.WorldCup.Entries(s, ev.Start).Where(e => ev.Start.Year - e.P.BirthDate.Year <= 23).GroupBy(e => e.P.Nationality).Count(g => g.Count() >= 12);
                    _out.WriteLine($"  nations with 12+ under-23s: {u23}");
                    var teams = YouthCups.Teams(s, ev);
                    var field = YouthCups.Field(teams, ev);
                    _out.WriteLine($"seed {seed} {ev.Name}: {teams.Count} nations with 12+, field {field.Count}: " +
                        string.Join(", ", field.Select(t => $"{t.Nation.Code} {t.Strength:0} ({t.Pool.Count})")));
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var rec = YouthCups.Play(s, ev);
                    _out.WriteLine(rec == null ? "  not played" : $"  gold {rec.Gold} silver {rec.Silver} bronze {rec.Bronze}, {rec.Games.Count} games, MVP {rec.Mvp?.Name} {sw.ElapsedMilliseconds} ms");
                    if (rec != null && field.FirstOrDefault(t => t.Nation.Code == "USA") is { } usa)
                        _out.WriteLine("  USA twelve: " + string.Join(", ", usa.Squad.Select(x => $"{x.Player.Name} {x.Age} CA{x.Player.CurrentAbility} {(x.Club?.FullName ?? (x.College ? "HS" : "FA"))}")));
                }
        }
    }
}
