using Hardwood.Core.College;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.LowerNights;

/// <summary>
/// Run 494 (USA depth plan L10): a lower-league match night. Tiers 3–5's ordinary games are on the home club's own stream in a
/// smaller, plainer look; the voice knows the table before the tip and at the horn; the score bug carries your place.
/// </summary>
public class LowerNightTests
{
    private readonly ITestOutputHelper _out;
    public LowerNightTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_lower_league_night_is_on_the_clubs_own_stream_and_the_g_league_is_not()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world[UsaPyramid.Tier4].Clubs[4].Id, null);
        var games = s.MyGames().Where(g => g.Stage == ScheduleFilter.Regular).ToList();
        var nights = games.Select(g => (g, n: s.BroadcastFor(g))).ToList();
        var stream = nights.First(x => x.n.Small && x.g.Home);
        _out.WriteLine($"{stream.g.Date} {stream.n.Slot} [{stream.n.Tag}] · {nights.Count(x => x.n.Small)} of {nights.Count} on the stream");
        Assert.Equal(BroadcastKind.Regional, stream.n.Kind);
        Assert.Contains("HOOPS STREAM", stream.n.Slot);
        Assert.EndsWith("· " + s.HumanLeague!.Profile.Short.ToUpperInvariant(), stream.n.Slot);
        Assert.False(stream.n.OnNationalTv);
        // Most nights are the stream's; a weekend's best game can still be national.
        Assert.True(nights.Count(x => x.n.Small) > nights.Count / 2);
        Assert.All(nights.Where(x => x.n.Kind == BroadcastKind.National), x => Assert.False(x.n.Small));
        var p = s.PackageOf(stream.g);
        Assert.True(p.Small);
        Assert.False(p.Rounded);
        Assert.Equal(BroadcastPackage.SmallBug, p.BugTop);
        Assert.StartsWith("LIVE ON ", p.SideTop);
        // The G League's (tier 2) ordinary nights keep the club's regional channel.
        var g2 = GameSession.NewGame(31, world[UsaPyramid.Tier2].Clubs[4].Id, null);
        Assert.DoesNotContain(g2.MyGames().Where(g => g.Stage == ScheduleFilter.Regular), g => g2.BroadcastFor(g).Small);
    }

    [Fact]
    public void The_stream_reads_in_every_lower_clubs_colours_and_an_older_channel_file_still_reads()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026);
        int n = 0;
        foreach (var c in world.Competitions.Where(c => UsaPyramid.BelowSecondTier(c.Key)))
            foreach (var t in c.Clubs)
            {
                var night = new BroadcastNight(BroadcastKind.Regional, Broadcasters.Shipped.LocalOf(t), "S", "T", Small: true);
                var p = BroadcastPackage.For(night, ArenaDress.ForPro(t, t, c.Profile.Short), t);
                foreach (var (ink, back) in new[] { (p.NetInk, p.NetBack), (p.BugTopInk, p.BugTop), (p.Accent, p.ClockBack), ("#E8EBF0", p.TickBack), ("#E8EBF0", p.ClockBack), (p.ApronInk, p.Apron) })
                    Assert.True(BroadcastPackage.Contrast(ink, back) >= 4.5, $"{t.FullName}: {ink} on {back}");
                n++;
            }
        Assert.True(n >= 90, $"{n} clubs");
        // A player's own channel file from before run 494 has no localDefault: it still reads, and the stream falls back.
        var dir = Path.Combine(Path.GetTempPath(), $"hw-run494-{Guid.NewGuid():N}");
        try
        {
            Broadcasters.WriteTo(dir);
            var path = Path.Combine(dir, Broadcasters.FileName);
            var lines = File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith("\"localDefault\"")).ToArray();
            File.WriteAllLines(path, lines);
            Assert.True(Broadcasters.Use(dir));
            var t = world[UsaPyramid.Tier5].Clubs[0];
            Assert.Equal($"{t.City} Hoops Stream", Broadcasters.Current.LocalOf(t).Name);
        }
        finally { Broadcasters.Use(null); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    /// <summary>A tier-3 career with its division scripted: eight games each, then tonight.</summary>
    private static (GameSession S, WorldCompetition C, Team Me, List<Team> Others, DateOnly Night) Scripted(Func<Team, List<Team>, List<(Team H, Team A, bool HomeWins)>> results, Func<Team, List<Team>, (Team H, Team A)> tonight)
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(31);
        var s = GameSession.NewGame(31, world[UsaPyramid.Tier3].Clubs[3].Id, null);
        var c = s.HumanLeague!;
        var me = s.HumanTeam;
        var others = UsaPyramid.Divisions(c.Key, c.Clubs).First(d => d.Teams.Contains(me)).Teams.Where(t => t != me).ToList();
        var day1 = s.Today.AddDays(1);
        var fixtures = new List<Fixture>();
        int day = 0;
        foreach (var (h, a, hw) in results(me, others))
            fixtures.Add(new Fixture { Index = fixtures.Count, Date = day1.AddDays(day++ / 2), HomeId = h.Id, AwayId = a.Id, HomePts = hw ? 90 : 80, AwayPts = hw ? 80 : 90 });
        // Two wins each over a club from another division, so everyone has played eight (the differences don't move).
        var outsider = c.Clubs.First(t => t != me && !others.Contains(t));
        foreach (var t in others.Prepend(me))
            for (int k = 0; k < 2; k++)
                fixtures.Add(new Fixture { Index = fixtures.Count, Date = day1.AddDays(k), HomeId = t.Id, AwayId = outsider.Id, HomePts = 90, AwayPts = 80 });
        var night = day1.AddDays(day / 2 + 1);
        var (th, ta) = tonight(me, others);
        fixtures.Add(new Fixture { Index = fixtures.Count, Date = night, HomeId = th.Id, AwayId = ta.Id });
        // Ten more each to come, so the race is open.
        var all = others.Prepend(me).ToList();
        for (int k = 0; k < 10; k++)
            for (int i = 0; i < all.Count; i++)
                fixtures.Add(new Fixture { Index = fixtures.Count, Date = night.AddDays(2 + k), HomeId = all[i].Id, AwayId = all[(i + 1 + k % (all.Count - 1)) % all.Count].Id });
        c.Season = new CompetitionSeason { Year = c.Season.Year, Participants = c.Season.Participants, Fixtures = fixtures };
        return (s, c, me, others, night);
    }

    /// <summary>Everyone plays everyone else's results by a strength order: lower index wins.</summary>
    private static List<(Team, Team, bool)> ByPower(List<Team> order, int rounds)
    {
        var games = new List<(Team, Team, bool)>();
        for (int r = 0; r < rounds; r++)
            for (int i = 0; i < order.Count; i++)
                for (int j = i + 1; j < order.Count; j++)
                    games.Add(r % 2 == 0 ? (order[i], order[j], true) : (order[j], order[i], false));
        return games;
    }

    [Fact]
    public void The_voice_says_a_win_puts_you_top_and_the_horn_says_it_did()
    {
        // Leader L, then you, a game behind; L beat you in your meetings. Tonight you play L.
        var (s, c, me, others, night) = Scripted(
            (me, o) =>
            {
                var order = new List<Team> { o[0], me }.Concat(o.Skip(1)).ToList();
                var games = ByPower(order, 2);
                // One upset so you're a game back, not two: the leader drops one to the third club.
                int k = games.FindIndex(g => g.Item1 == o[1] && g.Item2 == o[0] || g.Item1 == o[0] && g.Item2 == o[1]);
                var g0 = games[k]; games[k] = (g0.Item1, g0.Item2, !g0.Item3);
                return games;
            },
            (me, o) => (me, o[0]));
        var leader = others[0];
        var t = s.TableBefore(c, leader, night)!.Value;
        _out.WriteLine(string.Join(" | ", t.Race.Order.Select(x => $"{x.Team.Abbreviation} {x.W}-{x.L}")));
        Assert.Equal(2, t.Race.Place);
        Assert.Equal(1.0, t.Race.Back);
        var tip = s.TableTipLines(t.Race, leader, night);
        foreach (var l in tip) _out.WriteLine("tip: " + l);
        Assert.Contains(tip, l => l.StartsWith("A win tonight pulls ") && l.Contains($"level with ") && l.Contains($"the {t.Race.Division}"));
        string? won = s.TableResultLine(t.Race, leader, true, night), lost = s.TableResultLine(t.Race, leader, false, night);
        _out.WriteLine($"won: {won}\nlost: {lost}");
        Assert.StartsWith("That pulls ", won);
        Assert.Null(lost);   // two back after a defeat: nothing to call at the horn
    }

    [Fact]
    public void The_voice_knows_the_bottom_and_the_top_spot_at_stake()
    {
        // You're last, a game behind the club just above (you beat the third-last once), and you play that club tonight.
        var (s, c, me, others, night) = Scripted(
            (me, o) =>
            {
                var order = o.Append(me).ToList();
                var games = ByPower(order, 2);
                int k = games.FindIndex(g => (g.Item1 == me && g.Item2 == o[^2]) || (g.Item1 == o[^2] && g.Item2 == me));
                var g0 = games[k]; games[k] = (g0.Item1, g0.Item2, !g0.Item3);
                return games;
            },
            (me, o) => (o[^1], me));
        var above = others[^1];
        var t = s.TableBefore(c, above, night)!.Value;
        _out.WriteLine(string.Join(" | ", t.Race.Order.Select(x => $"{x.Team.Abbreviation} {x.W}-{x.L}")));
        Assert.True(t.Race.Bottom);
        var tip = s.TableTipLines(t.Race, above, night);
        foreach (var l in tip) _out.WriteLine("tip: " + l);
        Assert.Contains(tip, l => l.StartsWith("A win tonight ") && l.Contains("bottom"));
        Assert.DoesNotContain(tip, l => l.Contains("games back"));   // a night that changes something says only that
        Assert.NotNull(s.TableResultLine(t.Race, above, true, night));

        // The leader's side: you top the division by a game (you dropped one to the third club) and play the second: a defeat draws them level.
        var (s2, c2, me2, others2, night2) = Scripted(
            (me, o) =>
            {
                var order = new List<Team> { me }.Concat(o).ToList();
                var games = ByPower(order, 2);
                int k = games.FindIndex(g => (g.Item1 == me && g.Item2 == o[1]) || (g.Item1 == o[1] && g.Item2 == me));
                var g0 = games[k]; games[k] = (g0.Item1, g0.Item2, !g0.Item3);
                return games;
            },
            (me, o) => (o[0], me));
        var t2 = s2.TableBefore(c2, others2[0], night2)!.Value;
        _out.WriteLine(string.Join(" | ", t2.Race.Order.Select(x => $"{x.Team.Abbreviation} {x.W}-{x.L}")));
        Assert.True(t2.Race.First);
        var tip2 = s2.TableTipLines(t2.Race, others2[0], night2);
        foreach (var l in tip2) _out.WriteLine("tip: " + l);
        Assert.Contains(tip2, l => l.Contains("Lose tonight and ") && l.Contains("draw level at the top"));
        Assert.StartsWith("The ", s2.TableResultLine(t2.Race, others2[0], false, night2));
        Assert.Contains("caught at the top", s2.TableResultLine(t2.Race, others2[0], false, night2));
        Assert.Contains("stay top", s2.TableResultLine(t2.Race, others2[0], true, night2));
    }
}

/// <summary>Run 494's measure (env-gated: HW_RUN494_PROBE=1): over a real lower-league season, how many nights the voice
/// talks about the table before the tip and at the horn.</summary>
public class LowerNightProbe
{
    private readonly ITestOutputHelper _out;
    public LowerNightProbe(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Probe()
    {
        if (Environment.GetEnvironmentVariable("HW_RUN494_PROBE") != "1") return;
        foreach (ulong seed in new ulong[] { 2026, 77 })
        foreach (var key in new[] { UsaPyramid.Tier3, UsaPyramid.Tier4, UsaPyramid.Tier5 })
        {
            var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(seed);
            var s = GameSession.NewGame(seed, world[key].Clubs[7].Id, null);
            var c = s.HumanLeague!;
            var mine = c.Season.Fixtures.Where(f => f.Stage == CompetitionSeason.RegularSeason && (f.HomeId == s.HumanTeam.Id || f.AwayId == s.HumanTeam.Id)).OrderBy(f => f.Date).ToList();
            int nights = 0, tips = 0, results = 0, stream = 0; var samples = new List<string>();
            foreach (var f in mine)
            {
                while (s.Today < f.Date) s.AdvanceDay();
                var opp = s.FindTeam(f.HomeId == s.HumanTeam.Id ? f.AwayId : f.HomeId)!;
                nights++;
                if (s.MyGames().FirstOrDefault(g => g.Date == f.Date) is { } g && s.BroadcastFor(g).Small) stream++;
                if (s.TableBefore(c, opp, f.Date) is not { } t) continue;
                var tip = s.TableTipLines(t.Race, opp, f.Date);
                if (tip.Count > 0) { tips++; if (samples.Count < 6 && tip.Any(l => l.StartsWith("A win") || l.StartsWith("Lose") || l.Contains("Lose tonight"))) samples.Add($"{f.Date} {tip[0]}"); }
                if (s.TableResultLine(t.Race, opp, true, f.Date) != null || s.TableResultLine(t.Race, opp, false, f.Date) != null) results++;
            }
            _out.WriteLine($"== {seed} {key} {s.HumanTeam.FullName}: {nights} league nights, {stream} on the stream, table at the tip {tips}, a result line possible {results}");
            foreach (var x in samples) _out.WriteLine("  " + x);
        }
    }
}
