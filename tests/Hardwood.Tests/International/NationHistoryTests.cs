using Hardwood.Core.International;
using Hardwood.Core.Persistence;
using Hardwood.Core.Season;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.International;

/// <summary>Run 435 (`danny-queue-428-437-dec14`): the national history page. Medals by year, every tournament's placing and
/// record, the qualifying cycles, caps and all-time leaders (from every player's tournament line, now kept), your record as the
/// nation's coach and its legends, all read from the saved records.</summary>
public class NationHistoryTests
{
    private readonly ITestOutputHelper _out;
    public NationHistoryTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A_played_world_cup_keeps_every_line_and_the_champion_history_adds_up()
    {
        var s = FederationTests.NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        DrawAndCeremonyTests.SetToday(s, new DateOnly(2027, 10, 14));
        var rec = s.World.International.WorldCups.Single();
        Assert.NotNull(rec.Lines);
        // Every player who played is kept, and the nation's lines add up to its points.
        foreach (var t in rec.Teams)
        {
            int teamPts = rec.Games.Where(g => g.Home == t.Code).Sum(g => g.HomePts) + rec.Games.Where(g => g.Away == t.Code).Sum(g => g.AwayPts);
            Assert.Equal(teamPts, rec.Lines!.Where(p => p.Code == t.Code).Sum(p => p.Pts));
        }
        // The saved JSON keeps the lines.
        var back = SaveFile.FromJson<InternationalHistory>(SaveFile.ToJson(s.World.International))!;
        Assert.Equal(rec.Lines!.Count, back.WorldCups.Single().Lines!.Count);

        var h = s.NationHistoryOf(rec.Gold);
        Assert.Equal(1, h.Gold);
        Assert.Equal(0, h.Silver + h.Bronze);
        var t0 = Assert.Single(h.Tournaments, t => t.Level == "Senior");
        Assert.Equal("World Cup 2027", t0.Event);
        Assert.Equal("gold", t0.Medal);
        Assert.Equal("gold", t0.Placing);
        int games = rec.Games.Count(g => g.Home == rec.Gold || g.Away == rec.Gold);
        Assert.Equal(games, t0.Won + t0.Lost);
        Assert.Contains(h.Medals, m => m.Year == 2027 && m.Medal == "gold" && m.Senior);
        // Caps and points: the leaders are the players' own lines, best first, all exact.
        Assert.NotEmpty(h.Caps);
        Assert.All(h.Caps, c => { Assert.True(c.Exact); Assert.InRange(c.Games, 1, games); Assert.Equal(1, c.Golds); });
        Assert.Equal(h.Caps.Select(c => c.Games).OrderByDescending(x => x), h.Caps.Select(c => c.Games));
        Assert.Equal(h.Scorers.Select(c => c.Pts).OrderByDescending(x => x), h.Scorers.Select(c => c.Pts));
        Assert.Equal(rec.Lines!.Where(p => p.Code == rec.Gold).Max(p => p.Pts), h.Scorers[0].Pts);
        if (rec.Mvp is { } mvp) Assert.Contains("MVP", h.Scorers.Concat(h.Caps).First(x => x.PlayerId == mvp.PlayerId).Awards);
        Assert.False(h.Partial);
        Assert.Empty(h.Spells); // never coached it
        Assert.Contains(s.NationsWithHistory(), n => n.Code == rec.Gold);
        _out.WriteLine($"{h.Name}: {h.Gold}-{h.Silver}-{h.Bronze} · {h.Record} · caps {h.Caps[0].Name} {h.Caps[0].Games} · points {h.Scorers[0].Name} {h.Scorers[0].Pts}");

        // A nation out in the group: no medal, the placing says so.
        var out1 = rec.Teams.First(t => !rec.Games.Any(g => g.Round != "" && !g.Round.StartsWith("Group", StringComparison.Ordinal) && (g.Home == t.Code || g.Away == t.Code)));
        var ho = s.NationHistoryOf(out1.Code);
        Assert.Equal(0, ho.Gold + ho.Silver + ho.Bronze);
        Assert.Equal("out in the group", Assert.Single(ho.Tournaments, t => t.Level == "Senior").Placing);
    }

    [Fact]
    public void An_older_record_without_lines_is_counted_from_its_twelve_and_marked_partial()
    {
        var s = FederationTests.NewCareer();
        s.PlayInternationalOverSummer(new DateOnly(2027, 5, 8), new DateOnly(2027, 10, 14));
        DrawAndCeremonyTests.SetToday(s, new DateOnly(2027, 10, 14));
        var rec = s.World.International.WorldCups.Single();
        rec.Lines = null; // as a v0.419 save
        var team = rec.Teams.First(t => t.Code == rec.Gold);
        var h = s.NationHistoryOf(rec.Gold);
        Assert.True(h.Partial);
        int named = team.Squad.Count(id => s.AnyPlayer(id) != null || rec.TopScorers.Any(p => p.PlayerId == id));
        Assert.Equal(Math.Min(GameSession.HistoryLeaders, named), h.Caps.Count);
        // The top scorers' lines are exact; the others carry the team's games and no points.
        int games = rec.Games.Count(g => g.Home == rec.Gold || g.Away == rec.Gold);
        Assert.All(h.Caps.Where(c => !c.Exact), c => { Assert.Equal(games, c.Games); Assert.Equal(0, c.Pts); });
        Assert.Contains(h.Caps.Concat(h.Scorers), c => c.Exact);
    }

    [Fact]
    public void Your_spells_are_your_record_and_retired_leaders_are_legends()
    {
        var s = FederationTests.NewCareer();
        string code = FederationTests.Hire(s);
        FederationTests.AddWindow(s, code, 3, 1);
        var rec = FederationTests.GroupExitAsTopSeed(s, code);
        rec.Lines = new() { new CupPlayer(-501, "Old Legend", code, 3, 40, 10, 5), new CupPlayer(-502, "Young Gun", code, 2, 12, 3, 1) };
        rec.TopScorers = rec.Lines.ToList();
        rec.Teams[0] = rec.Teams[0] with { Squad = new() { -501, -502 } };
        s.World.International.WorldCups.Add(rec);

        // Review: an Olympic qualifier won is "qualified", never the spell's gold.
        var oqt = FederationTests.GroupExitAsTopSeed(s, code);
        oqt.Kind = "Olympic qualifying"; oqt.Name = "FIBA Olympic qualifying tournament Test";
        oqt.Games.Add(new CupGame(WorldCup.FinalRound, code, oqt.Teams[1].Code, 90, 80, oqt.Games[^1].Day));
        oqt.Gold = code; oqt.Silver = oqt.Teams[1].Code;
        s.World.International.OlympicQualifiers.Add(oqt);
        var h = s.NationHistoryOf(code, playing: new HashSet<int> { -502 });
        Assert.Equal("qualified for the Olympics", Assert.Single(h.Tournaments, t => t.Event.StartsWith("Olympic qualifying", StringComparison.Ordinal)).Placing);
        Assert.Equal(0, h.Gold);
        Assert.DoesNotContain("qualifying", Assert.Single(h.Spells).Best);
        s.World.International.OlympicQualifiers.Clear();
        h = s.NationHistoryOf(code, playing: new HashSet<int> { -502 });
        var sp = Assert.Single(h.Spells);
        Assert.Null(sp.To);
        Assert.Equal(3, sp.Won);
        Assert.Equal(1 + 3, sp.Lost); // the window's loss and the three group games
        Assert.True(Assert.Single(h.Tournaments, t => t.Level == "Senior").Coached);
        Assert.Equal("out in the group", h.Tournaments[0].Placing);
        Assert.Equal($"{s.Today.Year + 1} World Cup", Assert.Single(h.Cycles).Target);
        Assert.Equal("3-4", h.Record);
        Assert.Equal(new[] { "Old Legend", "Young Gun" }, h.Caps.Select(c => c.Name));
        // A legend needs a medal, an award or two tournaments: one group exit isn't enough.
        Assert.Empty(h.Legends);
        rec.Mvp = rec.Lines[0];
        h = s.NationHistoryOf(code, playing: new HashSet<int> { -502 });
        var legend = Assert.Single(h.Legends);
        Assert.Equal("Old Legend", legend.Name);
        Assert.False(legend.Playing);
        Assert.Equal("MVP", legend.Awards);
    }
}
