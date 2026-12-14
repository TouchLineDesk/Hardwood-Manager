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
            if (Environment.GetEnvironmentVariable("HW_YOUTHH2H") == "1")
            {
                var (_, w2) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
                var s2 = GameSession.NewGame(seed, w2.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech")).Id, null);
                var ev2 = YouthCups.EventsIn(2027).Single();
                var f2 = YouthCups.FieldOf(s2, ev2);
                var sim = new Hardwood.Core.Engine.GameSimulator();
                var usa = f2[0];
                foreach (var opp in new[] { f2[1], f2[7], f2[15] })
                {
                    int won = 0; double margin = 0;
                    for (int g = 0; g < 100; g++)
                    {
                        var r = sim.Simulate(usa.Side(-1), opp.Side(-2), Hardwood.Core.Model.Rules.FibaNational, (ulong)(g * 7919 + 13));
                        if (r.Home.Points > r.Away.Points) won++; margin += r.Home.Points - r.Away.Points;
                    }
                    _out.WriteLine($"seed {seed} USA {usa.Strength:0} v {opp.Nation.Code} {opp.Strength:0}: {won}/100, margin {margin / 100:0.0}");
                }
                _out.WriteLine("USA: " + string.Join(", ", usa.Squad.Select(x => $"{x.Player.PrimaryPosition} {x.Player.CurrentAbility}")));
                _out.WriteLine(f2[15].Nation.Code + ": " + string.Join(", ", f2[15].Squad.Select(x => $"{x.Player.PrimaryPosition} {x.Player.CurrentAbility}")));
                continue;
            }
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
