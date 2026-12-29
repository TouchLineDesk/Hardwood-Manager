using System.Globalization;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>Run 561 (D98, Danny, Dec 27: "improve that to get closer to the 4.8"): guards and wings block shots at about their real rates, in the
/// full engine and in a quick result, at every level; and the man who blocks one is drawn at the ball.</summary>
public class Run561BlocksTests
{
    private readonly ITestOutputHelper _out;
    public Run561BlocksTests(ITestOutputHelper o) => _out = o;

    private sealed record Rates(double Team, double[] Per36, int[] At);

    private static Rates Play(IReadOnlyList<Team> clubs, Rules rules, int games)
    {
        var sim = new GameSimulator(); var rng = new Rng(5);
        var min = new double[5]; var blk = new int[5]; int teams = 0;
        for (int i = 0; i < games; i++)
        {
            var h = clubs[i % clubs.Count]; var a = clubs[(i * 7 + 3) % clubs.Count];
            if (h == a) continue;
            foreach (var p in h.Roster.Concat(a.Roster)) p.Injury = null;   // run 572: every game is on one day, so the hurt piled up and clubs ran short
            var r = sim.Simulate(h, a, rules, rng.NextULong(), false, new DateOnly(2026, 11, 3));
            foreach (var l in new[] { r.Home, r.Away }.SelectMany(b => { teams++; return b.Lines; }))
            { int p = (int)l.Player.PrimaryPosition; min[p] += l.Minutes; blk[p] += l.Blocks; }
        }
        return new((double)blk.Sum() / teams, blk.Select((b, p) => b / min[p] * 36).ToArray(), blk);
    }

    private string Say(string name, Rates r) => string.Create(CultureInfo.InvariantCulture, $"{name}: {r.Team:F2} a team; per 36 ")
        + string.Join(" ", r.Per36.Select((x, p) => string.Create(CultureInfo.InvariantCulture, $"{(Position)p} {x:F2}")));

    [Fact]
    public void Every_position_in_the_NBA_blocks_about_what_it_really_does()
    {
        var (league, _) = RealWorldData.NewWorld(2026, 2026);
        var r = Play(league.Teams.OrderBy(t => t.Id).ToList(), Rules.Nba, 300);
        _out.WriteLine(Say("NBA", r));
        // Real 2025-26: 4.8 a team; PG 0.44, SG 0.44, SF 0.59, PF 0.77, C 1.51 per 36 (men with 800+ minutes). Before: 0.05, 0.05, 0.20, 0.6, 1.5.
        Assert.InRange(r.Team, 4.3, 5.4);
        Assert.InRange(r.Per36[(int)Position.PG], 0.28, 0.60);
        Assert.InRange(r.Per36[(int)Position.SG], 0.28, 0.60);
        Assert.InRange(r.Per36[(int)Position.SF], 0.42, 0.78);
        Assert.InRange(r.Per36[(int)Position.PF], 0.60, 1.00);
        Assert.InRange(r.Per36[(int)Position.C], 1.20, 1.80);
    }

    [Fact]
    public void Guards_block_shots_abroad_in_the_lower_leagues_and_in_college_too()
    {
        var (_, world) = RealWorldData.NewWorld(2026, 2026);
        foreach (var (name, clubs, rules, low, high) in new (string, IReadOnlyList<Team>, Rules, double, double)[]
        {
            ("Spain", world["esp"].Clubs, world["esp"].Profile.Rules, 2.6, 4.2),
            ("tier 5", world["usa5"].Clubs, world["usa5"].Profile.Rules, 4.0, 5.9),
            ("college", world.College!.Programs.OrderBy(t => t.Id).ToList(), Rules.College, 2.6, 4.2),
        })
        {
            var r = Play(clubs, rules, 150);
            _out.WriteLine(Say(name, r));
            Assert.InRange(r.Team, low, high);
            foreach (var p in new[] { Position.PG, Position.SG }) Assert.InRange(r.Per36[(int)p], 0.15, 0.75);   // (0.02 to 0.09 before)
            Assert.True(r.Per36[(int)Position.C] > 1.5 * r.Per36[(int)Position.SG], $"{name}: the bigs still block the most");
        }
    }

    [Fact]
    public void A_quick_result_shares_the_blocks_the_same_way()
    {
        var (_, world) = RealWorldData.NewWorld(2026, 2026);
        var clubs = world["esp"].Clubs; var stats = new Dictionary<int, StatLine>(); var rng = new Rng(9);
        for (int i = 0; i < 200; i++)
            if (clubs[i % clubs.Count] is var h && clubs[(i * 7 + 3) % clubs.Count] is var a && h != a)
                QuickSim.Play(h, a, new DateOnly(2026, 11, 3), rng, stats, world["esp"].Profile.Rules);
        double Per36(params Position[] ps)
        {
            var men = clubs.SelectMany(c => c.Roster).Where(p => ps.Contains(p.PrimaryPosition) && stats.ContainsKey(p.Id)).Select(p => stats[p.Id]).ToList();
            return men.Sum(s => s.Blk) / men.Sum(s => s.Min) * 36;
        }
        double guards = Per36(Position.PG, Position.SG), centres = Per36(Position.C);
        _out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"guards {guards:F2}, centres {centres:F2}"));
        Assert.True(guards > 0.15, $"guards {guards:F2}");
        Assert.True(centres > 1.5 * guards, $"centres {centres:F2}, guards {guards:F2}");
    }

    [Fact]
    public void The_man_who_blocks_it_is_at_the_ball()
    {
        foreach (var g in LiveBallProbe.Levels(6).GroupBy(x => x.Level))
        {
            var d = new List<double>(); int guards = 0; ulong seed = 7;
            foreach (var (_, h, a, rules) in g.Concat(g))
                DriveKickProbe.Play(h, a, rules, seed++, c =>
                {
                    foreach (var f in c.Flashes.Where(f => f.Kind == FlashKind.Block && f.Slot >= 0))
                    {
                        d.Add(c.PositionOf(f.Slot, f.T).DistanceTo(f.At!.Value));
                        if (c.Players[f.Slot].PrimaryPosition is Position.PG or Position.SG) guards++;
                    }
                });
            d.Sort();
            _out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{g.Key}: {d.Count} blocks, {guards} by guards; from the ball {d[d.Count / 2]:F1} median, {d[(int)(d.Count * .9)]:F1} 90%, {d[^1]:F1} worst; over 5 ft {d.Count(x => x > 5)}"));
            // Before run 561: a third of them over 5 ft away, one in ten over 9 ft. Now 3 in 100 (a quick trip leaves no time to come).
            Assert.True(d.Count >= 40, $"{g.Key}: {d.Count} blocks");
            Assert.True(d[d.Count / 2] < 2.5, $"{g.Key}: median {d[d.Count / 2]:F1} ft");
            Assert.True(d.Count(x => x > 5) <= 0.12 * d.Count, $"{g.Key}: {d.Count(x => x > 5)} of {d.Count} over 5 ft");
        }
    }
}
