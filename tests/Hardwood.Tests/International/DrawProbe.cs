using Hardwood.Core.International;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>Run 434's measure (env-gated: HW_DRAWPROBE=31,77,2026): a career played day by day to the World Cup draw (Apr 24,
/// 2027) and on to the summer; does the draw made at the summer from the world as it then is match April's?</summary>
public class DrawProbe
{
    private readonly ITestOutputHelper _out;
    public DrawProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Draw_in_april_against_a_draw_at_the_summer()
    {
        if (Environment.GetEnvironmentVariable("HW_DRAWPROBE") is not { Length: > 0 } seeds) return;
        foreach (var seed in seeds.Split(',').Select(ulong.Parse))
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed, 2026, GameSession.DefaultFullSim);
            var me = world.College!.Programs.First(t => t.FullName.StartsWith("Virginia Tech"));
            var s = GameSession.NewGame(seed, me.Id, null);
            while (s.Today < new DateOnly(2027, 4, 25)) s.AdvanceDay();
            var d = s.UpcomingDraws().Single();
            var msgs = s.Inbox.Count(m => m.Title.Contains("draw")) + s.WorldDigest.Count(x => x.Title.Contains("draw"));
            var last = s.Today;
            for (int i = 0; i < 40 && s.Today < new DateOnly(2027, 5, 31); i++) { s.AdvanceDay(); if (s.Today == last) break; last = s.Today; }
            var set = WorldCup.Setup(s, 2027)!.Value;
            var fresh = WorldCup.Draw(set.Field, set.Rng).Select(g => g.Select(t => t.Nation.Code).ToList()).ToList();
            bool same = fresh.Zip(d.Groups).All(z => z.First.SequenceEqual(z.Second));
            int moved = d.Groups.SelectMany((g, i) => g.Select(c => (c, i))).Count(x => !fresh[x.i].Contains(x.c));
            _out.WriteLine($"seed {seed}: drawn {d.Day}, death {WorldCup.GroupName(d.DeathGroup)} ({d.GroupLine(d.DeathGroup)}); draw messages {msgs}; "
                           + $"at {s.Today}: same groups {same}, teams in another group {moved} of 32");
        }
    }
}
