using System.Text.RegularExpressions;
using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Names;
using Hardwood.Core.Presentation;
using Hardwood.Core.RealWorld;
using Hardwood.Tests.RealWorld;
using Xunit;

namespace Hardwood.Tests.Engine;

/// <summary>K76 (run 467): OKC's Jalen Williams and Jaylin Williams were both "J. Williams" in the voice, the ticker, the
/// box score's play-by-play and on Squad/Rotation ("J. Williams swings it to J. Williams"); Portland's Zach Hunt and
/// Auburn's Clay Hunt were both "Hunt" on the markers. A game's names are now worked out once over both rosters
/// (<see cref="CallNames"/>): a surname, an initial when the surname is shared, the full name when the initial is too.</summary>
[Collection(NamePackCollection.Name)]
public sealed class SharedNamesTests
{
    [Fact]
    public void Oklahoma_Citys_two_Williams_are_never_one_J_Williams()
    {
        try
        {
            var league = RealCheck.Build(2026);
            var okc = league.Teams.First(t => t.Roster.Count(p => p.Name is "Jalen Williams" or "Jaylin Williams") == 2);
            var opp = league.Teams.First(t => t != okc && t.Roster.Count > 0);
            okc.Tactic ??= new Tactic(); opp.Tactic ??= new Tactic();
            var r = new GameSimulator().Simulate(okc, opp, Rules.Nba, 31, keepLog: true);
            string[] twins = { "Jalen Williams", "Jaylin Williams" };
            Assert.DoesNotContain(r.PlayLog, l => l.Contains("J. Williams"));
            int named = r.PlayLog.Count(l => twins.Any(l.Contains));
            Assert.True(named >= 10, $"{named} lines name a Williams in full");
            Console.WriteLine($"K76 OKC v {opp.Abbreviation}: {named} lines name Jalen or Jaylin Williams in full, 0 'J. Williams'");
        }
        finally { Brand.Real = false; }
    }

    private static Player P(int id, string f, string l) => new() { Id = id, FirstName = f, LastName = l };

    [Fact]
    public void Two_J_Williams_are_called_by_their_full_names_and_a_shared_surname_across_the_floor_by_initial()
    {
        var jalen = P(1, "Jalen", "Williams"); var jaylin = P(2, "Jaylin", "Williams"); var kenrich = P(3, "Kenrich", "Williams");
        var zach = P(4, "Zach", "Hunt"); var clay = P(5, "Clay", "Hunt"); var shai = P(6, "Shai", "Gilgeous-Alexander");
        var names = CallNames.For(new[] { jalen, jaylin, kenrich, zach, clay, shai, jalen });
        Assert.Equal("Jalen Williams", names.Of(jalen));
        Assert.Equal("Jaylin Williams", names.Of(jaylin));
        Assert.Equal("K. Williams", names.Of(kenrich));
        Assert.Equal("Z. Hunt", names.Of(zach));
        Assert.Equal("C. Hunt", names.Of(clay));
        Assert.Equal("Gilgeous-Alexander", names.Of(shai));
        Assert.Equal("Smith", names.Of(P(9, "Lee", "Smith")));   // not in the game: his surname
        // A dressed copy of one man (same id) is not his own namesake.
        Assert.Equal("Gilgeous-Alexander", CallNames.For(new[] { shai, P(6, "Shai", "Gilgeous-Alexander") }).Of(shai));

        // Squad and Rotation always show an initial, and the full name only for the two J. Williams.
        var roster = new[] { jalen, jaylin, kenrich, shai };
        Assert.Equal("Jalen Williams", Lineups.Initialled(jalen, roster));
        Assert.Equal("K. Williams", Lineups.Initialled(kenrich, roster));
        Assert.Equal("S. Gilgeous-Alexander", Lineups.Initialled(shai, roster));
    }

    /// <summary>A generated world's first two clubs, with the best pair of home men who share an initial renamed Williams
    /// (two "J. Williams" in all but the letter), one other home man and the away side's best renamed Hunt.</summary>
    private static (Team home, Team away, string[] twins) Twins()
    {
        var l = new WorldGenerator(new Rng(467)).Generate("L", 2026, new DateOnly(2026, 10, 1));
        var h = l.Teams[0]; var a = l.Teams[1];
        h.Tactic = new Tactic(); a.Tactic = new Tactic();
        var pair = h.Roster.GroupBy(p => p.FirstName[0]).Where(g => g.Count() > 1)
            .Select(g => g.OrderByDescending(p => p.CurrentAbility).Take(2).ToList()).OrderByDescending(g => g.Sum(p => p.CurrentAbility)).First();
        foreach (var p in pair) p.LastName = "Williams";
        var top = a.Roster.OrderByDescending(p => p.CurrentAbility).First();
        var hunt = h.Roster.Where(p => !pair.Contains(p) && p.FirstName[0] != top.FirstName[0]).OrderByDescending(p => p.CurrentAbility).First();
        hunt.LastName = "Hunt"; top.LastName = "Hunt";
        foreach (var p in h.Roster.Concat(a.Roster).Where(p => !pair.Contains(p) && p != hunt && p != top && p.LastName is "Williams" or "Hunt")) p.LastName = "Other";
        return (h, a, pair.Select(p => p.Name).ToArray());
    }

    private static string Strip(string line, string[] twins) =>
        twins.Aggregate(line, (s, n) => s.Replace(n, "").Replace(n.ToUpperInvariant(), ""));

    private static readonly Regex Ambiguous = new(@"\bWilliams\b|(?<![A-Z]\. )\bHunt\b", RegexOptions.IgnoreCase);

    [Fact]
    public void The_box_score_play_by_play_never_says_J_Williams_for_either_man()
    {
        var (h, a, twins) = Twins();
        var r = new GameSimulator().Simulate(h, a, Rules.Nba, 4671, keepLog: true);
        var bad = r.PlayLog.Where(l => Ambiguous.IsMatch(Strip(l, twins))).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(8)));
        Assert.Contains(r.PlayLog, l => twins.Any(l.Contains));
        Assert.Contains(r.PlayLog, l => l.Contains(". Hunt"));
    }

    [Fact]
    public void The_watched_game_voice_tells_them_apart()
    {
        var (home, away, twins) = Twins();
        var live = new GameSimulator().StartLive(home, away, Rules.Nba, 4672);
        var lines = new List<string>();
        Dictionary<Player, Spot>? spots = null;
        var next = PossessionStart.PeriodStart;
        int index = 0, hs = 0, aws = 0;
        while (!live.Complete)
        {
            int before = live.Result.Plays.Count; double elapsed = live.Result.Elapsed;
            live.Step();
            var ev = live.Result.Plays.Skip(before).ToList();
            double dur = live.Result.Elapsed - elapsed;
            double end = ev.Count > 0 && ev[^1].Kind == PlayKind.PeriodEnd ? ev[^1].Clock : live.Clock;
            var c = PossessionChoreographer.Build(new PossessionInput(index++, 4672, ev, end + dur, end, live.HomeOnCourt.ToList(), live.AwayOnCourt.ToList(),
                spots, hs, aws, true, home.Name, away.Name, home.Tactic.Scheme, away.Tactic.Scheme, next, live.Result.Periods, false)
                { Dressed = home.Roster.Concat(away.Roster).ToList() });
            lines.AddRange(c.Lines.Select(x => x.Text));
            spots = c.FinalSpots(); next = c.Next;
            var f = c.Sample(c.Length); hs = f.HomeScore; aws = f.AwayScore;
        }
        var bad = lines.Where(l => Ambiguous.IsMatch(Strip(l, twins))).ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(8)));
        Assert.Contains(lines, l => twins.Any(l.Contains));
    }
}
