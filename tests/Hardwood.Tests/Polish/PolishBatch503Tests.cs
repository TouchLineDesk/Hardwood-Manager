using System.Reflection;
using Hardwood.Core.Jobs;
using Hardwood.Core.Model;
using Hardwood.Core.Presentation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Polish;

/// <summary>
/// Run 503 (bug-fix and polish): awards abroad, a continental series on the bug, and words.
/// H671: a league's MVP is usually a top scorer; a low-scoring centre no longer wins on rebounds alone, a dominant big still does.
/// K82: a continental series game's bug carries the game and the series score.
/// H674: the recruiting news and the world's stories are two messages. H676: a lower tier's third place isn't the
/// third-place tournament.
/// </summary>
public class PolishBatch503Tests
{
    private readonly ITestOutputHelper _out;
    public PolishBatch503Tests(ITestOutputHelper output) => _out = output;

    // ------------------------------------------------------------------ H671

    private static StatLine Line(int team, double pts, double reb, double ast, double blk = 0, int g = 30) => new()
    {
        TeamId = team, G = g, Pts = (int)(pts * g), Reb = (int)(reb * g), Ast = (int)(ast * g), Blk = (int)(blk * g),
        Fga = (int)(pts * g * 0.8), Fgm = (int)(pts * g * 0.4),
    };

    /// <summary>A low-scoring league abroad as hunt 92 saw it: guards at 15-16 points, plain bigs at 9-10; one guard scores
    /// 17.5 with 6 assists and one centre has 12.5 and 10 boards.</summary>
    private static (WorldCompetition c, int guard, int big) LowScoringLeague(double bigPts, double bigReb, double bigBlk)
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var c = world.Competitions.First(x => x.Profile.Kind == CompetitionKind.Domestic && !UsaPyramid.IsPyramid(x.Key) && x.Clubs.Count >= 10);
        c.Season.Stats.Clear();
        int? guard = null, big = null;
        foreach (var t in c.Clubs)
            foreach (var p in t.Roster)
            {
                bool isGuard = p.PrimaryPosition is Position.PG or Position.SG, isBig = p.PrimaryPosition is Position.PF or Position.C;
                var line = isGuard ? Line(t.Id, 15, 3.5, 5) : isBig ? Line(t.Id, 9.5, 7.5, 1) : Line(t.Id, 11, 5, 2);
                if (isGuard && guard == null) { guard = p.Id; line = Line(t.Id, 17.5, 4, 6); }
                else if (isBig && big == null) { big = p.Id; line = Line(t.Id, bigPts, bigReb, 1, bigBlk); }
                c.Season.Stats[p.Id] = line;
            }
        return (c, guard!.Value, big!.Value);
    }

    [Fact]
    public void H671_a_low_scoring_centre_doesnt_beat_the_leagues_best_scoring_guard()
    {
        var (c, guard, big) = LowScoringLeague(12.5, 10, 1);
        var r = LeagueHonours.Ranked(c)!.Value;
        _out.WriteLine(string.Join("\n", r.Lines.Take(3).Select(l => $"{l.Name} {LeagueHonours.LineOf(l.Stats)} {l.Score:F1}")));
        Assert.Equal(guard, r.Lines[0].PlayerId);
    }

    [Fact]
    public void H671_a_dominant_big_still_wins_it()
    {
        var (c, guard, big) = LowScoringLeague(17, 12, 2);
        var r = LeagueHonours.Ranked(c)!.Value;
        _out.WriteLine(string.Join("\n", r.Lines.Take(3).Select(l => $"{l.Name} {LeagueHonours.LineOf(l.Stats)} {l.Score:F1}")));
        Assert.Equal(big, r.Lines[0].PlayerId);
    }

    // ------------------------------------------------------------------ H676

    [Fact]
    public void H676_a_lower_tiers_third_place_isnt_the_third_place_tournament()
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var tier5 = LeagueContext.Of(world.Competitions.First(x => x.Key == UsaPyramid.Tier5));
        Assert.True(tier5.DivisionFormat);
        Assert.Equal("third in your division", Board.DescribeResult(SeasonGoal.PlayIn, tier5));
    }

    // ------------------------------------------------------------------ H674

    [Fact]
    public void H674_recruiting_news_and_the_worlds_stories_are_two_messages()
    {
        var (_, world) = Hardwood.Core.RealWorld.RealWorldData.NewWorld(2026, 2026, GameSession.DefaultFullSim);
        int id = world.College!.Programs.First(p => p.FullName.StartsWith("Appalachian State")).Id;
        var s = GameSession.NewGame(2026, id, null);
        s.WeekRecruiting.Add("Joe Smith (PG, Texas), whom you were recruiting, has committed to Duke Blue Devils. Interest in you was 41.");
        s.WorldDigest.Add(new DigestItem(s.Today, "Somebody wins something", ""));
        s.WorldDigest.Add(new DigestItem(s.Today, "Somebody else loses", ""));
        int before = s.Inbox.Count;
        typeof(GameSession).GetMethod("MaybePostDigest", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(s, new object[] { true });
        var added = s.Inbox.Take(s.Inbox.Count - before).ToList();
        foreach (var m in added) _out.WriteLine($"{m.Category}: {m.Title}");
        var rec = Assert.Single(added, m => m.Title.StartsWith("Recruiting:"));
        Assert.Equal("Recruiting: a target chose another school", rec.Title);
        Assert.DoesNotContain("around the world", rec.Title, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Somebody wins something", rec.Body);
        var digest = Assert.Single(added, m => m.Title.StartsWith("Around the world"));
        Assert.Equal("World", digest.Category);
        Assert.Contains("Somebody wins something", digest.Body);
        Assert.DoesNotContain("Duke Blue Devils", digest.Body);
    }

    // ------------------------------------------------------------------ K82

    [Fact]
    public void K82_a_continental_series_game_carries_the_game_and_the_score_on_the_bug()
    {
        var s = GameSession.NewGame(31, humanTeamId: 1, savePath: null);
        var cup = s.World.Competitions.First(x => x.Profile.Kind == CompetitionKind.Continental && x.Profile.Name == "EuroLeague");
        int guard = 0;
        Fixture? next = null;
        while (s.Today < new DateOnly(2027, 6, 15) && guard++ < 400)
        {
            // A series game with at least one game of its series played.
            next = cup.Season.Fixtures.FirstOrDefault(f => !f.Played && f.SeriesId != null && f.Date == s.Today
                && cup.Season.Fixtures.Any(g => g.SeriesId == f.SeriesId && g.Played));
            if (next != null) break;
            s.AdvanceDay();
        }
        Assert.NotNull(next);
        var clubs = s.World.Competitions.SelectMany(x => x.Clubs).ToList();
        var home = clubs.First(t => t.Id == next!.HomeId); var away = clubs.First(t => t.Id == next.AwayId);
        var night = (BroadcastNight)typeof(GameSession).GetMethod("WorldNight", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(s, new object[] { cup, home, away, s.Today, next!.Stage })!;
        _out.WriteLine(night.Slot);
        Assert.StartsWith($"EUROLEAGUE · {next.Stage.ToUpperInvariant()} · GAME ", night.Slot);
        Assert.Matches(@"· (SERIES \d-\d|[A-Z]{2,4} LEAD \d-\d)$", night.Slot);
    }
}
