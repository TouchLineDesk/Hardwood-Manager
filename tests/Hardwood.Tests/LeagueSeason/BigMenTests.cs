using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.LeagueSeason;

/// <summary>
/// Run 481 (USA depth plan U3; H664, H666): real awards and big men. A quick result's rebounds and assists follow each man's
/// position and his own rebounding and passing; a league's MVP vote weighs a man against the starters at his position. (H666,
/// stretch bigs' threes in the full engine, is its own run.)
/// </summary>
public class BigMenTests
{
    private static Player Man(Position pos, int dreb, int oreb, int pass, int vision)
    {
        var p = new Player { Id = 1, FirstName = "Test", LastName = "Man", PrimaryPosition = pos };
        foreach (var a in AttrInfo.All) p.Attributes[a] = 10;
        p.Attributes[Attr.DefensiveRebounding] = dreb; p.Attributes[Attr.OffensiveRebounding] = oreb;
        p.Attributes[Attr.Passing] = pass; p.Attributes[Attr.CourtVision] = vision;
        return p;
    }

    [Fact]
    public void Quick_box_lines_follow_position_and_the_mans_own_rebounding_and_passing()
    {
        var boardingCentre = Man(Position.C, 17, 15, 6, 6);
        var poorCentre = Man(Position.C, 7, 6, 6, 6);
        var guard = Man(Position.PG, 7, 5, 16, 16);
        var passingCentre = Man(Position.C, 15, 13, 16, 17);   // a Jokić
        Assert.True(QuickSim.ReboundWeight(boardingCentre) > 2.8 * QuickSim.ReboundWeight(guard));
        Assert.True(QuickSim.ReboundWeight(boardingCentre) > 1.6 * QuickSim.ReboundWeight(poorCentre));
        Assert.True(QuickSim.AssistWeight(guard) > 3 * QuickSim.AssistWeight(boardingCentre));
        Assert.True(QuickSim.AssistWeight(passingCentre) > 2.5 * QuickSim.AssistWeight(boardingCentre));
    }

    [Fact]
    public void A_48_minute_quick_game_has_NBA_like_rebounds_and_assists()
    {
        var league = new WorldGenerator(new Rng(77)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var home = league.Teams[0]; var away = league.Teams[1];
        int reb = 0, ast = 0, games = 40;
        for (int i = 0; i < games; i++)
        {
            var stats = new Dictionary<int, StatLine>();
            QuickSim.Play(home, away, new DateOnly(2026, 11, 1).AddDays(i), new Rng(900 + (ulong)i), stats, Rules.Nba);
            reb += stats.Values.Sum(x => x.Reb); ast += stats.Values.Sum(x => x.Ast);
        }
        double rebTeam = reb / (2.0 * games), astTeam = ast / (2.0 * games);
        Assert.InRange(rebTeam, 41, 45);
        Assert.InRange(astTeam, 22.5, 26);
    }

    [Fact]
    public void The_vote_weighs_a_man_against_the_starters_at_his_position()
    {
        var world = GameSession.NewGame(31, humanTeamId: 1, savePath: null).World;
        var c = world.Competitions.First(x => x.Key == UsaPyramid.Tier5);
        c.Season.Stats.Clear();
        StatLine Line(int team, int pts, int reb, int ast, int blk = 0) => new() { TeamId = team, G = 30, Pts = pts * 30, Reb = reb * 30, Ast = ast * 30, Blk = blk * 30 };
        int? star = null, big = null;
        foreach (var t in c.Clubs)
            foreach (var p in t.Roster)
            {
                bool isGuard = p.PrimaryPosition is Position.PG or Position.SG;
                bool isBig = p.PrimaryPosition is Position.PF or Position.C;
                // Every guard in the league is good and every big plain, so the guards' bar sits far above the bigs'.
                var line = isGuard ? Line(t.Id, 18, 4, 6) : Line(t.Id, 8, 6, 1);
                if (isGuard && star == null) { star = p.Id; line = Line(t.Id, 22, 5, 7); }
                else if (isBig && big == null) { big = p.Id; line = Line(t.Id, 15, 12, 1, 2); }
                c.Season.Stats[p.Id] = line;
            }
        Assert.NotNull(star); Assert.NotNull(big);
        // By the raw line alone the star guard leads (22-5-7 against 15-12-1 with 2 blocks) ...
        Assert.True(LeagueHonours.MvpScore(c.Season.Stats[star!.Value], 0.5) > LeagueHonours.MvpScore(c.Season.Stats[big!.Value], 0.5));
        // ... but he is one of many good guards, while the big dominates the bigs: the vote puts the big first.
        var ranked = LeagueHonours.Ranked(c);
        Assert.NotNull(ranked);
        Assert.Equal(big, ranked!.Value.Lines[0].PlayerId);
        Assert.Equal(star, ranked.Value.Lines[1].PlayerId);
    }

}
