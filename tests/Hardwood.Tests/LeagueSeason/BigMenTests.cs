using Hardwood.Core;
using Hardwood.Core.Engine;
using Hardwood.Core.Generation;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests.LeagueSeason;

/// <summary>
/// Run 481 (USA depth plan U3; H664, H666): real awards and big men. A quick result's rebounds and assists follow each man's
/// position and his own rebounding and passing; a league's MVP vote weighs a man against the starters at his position; a real
/// stretch big keeps shooting threes in a big man's role. Run 482 (U3 part 2): the stretch rule in the full engine, and a
/// three-point shooter is out of the pack for his own miss.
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
    public void A_48_minute_quick_game_has_NBA_like_rebounds_and_assists_and_the_same_score()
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

    [Fact]
    public void A_stretch_big_in_a_post_role_keeps_taking_his_threes()
    {
        var league = new WorldGenerator(new Rng(61)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var home = league.Teams[0]; var away = league.Teams[1];
        var big = home.Roster.Where(p => p.PrimaryPosition is Position.C or Position.PF).OrderByDescending(p => p.CurrentAbility).First();
        big.Tendencies.ThreePointRate = 30;
        home.Tactic.Roles[big.Id] = Role.PostScorer;
        // Run 507 (H656): 24 → 60 games. The made-up world's big changed with the steal ratings, and over 24 games his ratio
        // read 1.70 (1.83 → 3.12 3PA) on sampling noise; over 60 it clears 1.8 again.
        const int Games = 60;
        double Threes(EngineConfig cfg)
        {
            var sim = new GameSimulator(cfg);
            int tpa = 0, games = 0;
            for (int i = 0; i < Games; i++)
            {
                var r = sim.Simulate(home, away, Rules.Nba, 700 + (ulong)i);
                if (r.Home.Lines.FirstOrDefault(l => l.Player.Id == big.Id) is { } line && line.Minutes > 0) { tpa += line.ThreePA; games++; }
            }
            return tpa / (double)Math.Max(1, games);
        }
        var before = EngineConfig.Default;
        before.StretchRateFrom = 1000;   // the role's 0.4 on threes, as before run 481
        double was = Threes(before), now = Threes(EngineConfig.Default);
        Assert.True(now > 1.8 * was, $"3PA a game: {was:F2} before, {now:F2} now");
    }

    [Fact]
    public void A_big_with_no_three_habit_is_unchanged_by_the_stretch_rule()
    {
        GameResult Play(EngineConfig cfg)
        {
            var league = new WorldGenerator(new Rng(61)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
            var home = league.Teams[0]; var away = league.Teams[1];
            foreach (var p in home.Roster.Concat(away.Roster)) p.Tendencies.ThreePointRate = Math.Min(p.Tendencies.ThreePointRate, 15);
            return new GameSimulator(cfg).Simulate(home, away, Rules.Nba, 4242);
        }
        var off = EngineConfig.Default;
        off.StretchRateFrom = 1000;
        var a = Play(EngineConfig.Default);
        var b = Play(off);
        Assert.Equal(a.Home.Lines.Select(l => (l.Player.Id, l.Points, l.ThreePA)), b.Home.Lines.Select(l => (l.Player.Id, l.Points, l.ThreePA)));
        Assert.Equal(a.Away.Lines.Select(l => (l.Player.Id, l.Points, l.ThreePA)), b.Away.Lines.Select(l => (l.Player.Id, l.Points, l.ThreePA)));
    }

    [Fact]
    public void A_three_point_shooter_is_not_in_the_pack_for_his_own_miss()
    {
        // Run 482 (H666): once stretch bigs kept their threes, offensive rebounds read 12.5 a team (real 2024-25 about 11.3)
        // because a big's long miss still counted his full pull on the glass, as if he stood under the rim.
        var league = new WorldGenerator(new Rng(61)).Generate("NABL", 2026, new DateOnly(2026, 10, 1));
        var home = league.Teams[0]; var away = league.Teams[1];
        var big = home.Roster.Where(p => p.PrimaryPosition is Position.C or Position.PF).OrderByDescending(p => p.CurrentAbility).First();
        big.Tendencies.ThreePointRate = 40; big.Attributes[Attr.OffensiveRebounding] = 18;
        home.Tactic.Roles[big.Id] = Role.PostScorer;
        (int bigOreb, int teamOreb) Boards(EngineConfig cfg)
        {
            var sim = new GameSimulator(cfg);
            int mine = 0, team = 0;
            for (int i = 0; i < 30; i++)
            {
                var r = sim.Simulate(home, away, Rules.Nba, 900 + (ulong)i);
                mine += r.Home.Lines.Where(l => l.Player.Id == big.Id).Sum(l => l.OReb);
                team += r.Home.Lines.Sum(l => l.OReb);
            }
            return (mine, team);
        }
        var old = EngineConfig.Default;
        old.ThreeShooterCrashShare = 1.0;
        var was = Boards(old); var now = Boards(EngineConfig.Default);
        Assert.InRange(EngineConfig.Default.ThreeShooterCrashShare, 0.0, 0.5);
        // CI (run 482): college keeps the game it was tuned on; FIBA and the NBA take both rules.
        var col = EngineConfig.Default.For(Rules.College);
        Assert.True(col.StretchRateFrom >= 100 && col.ThreeShooterCrashShare == 1.0);
        Assert.Equal(EngineConfig.Default.ThreeShooterCrashShare, EngineConfig.Default.For(Rules.Fiba).ThreeShooterCrashShare);
        Assert.Equal(EngineConfig.Default.StretchRateFrom, EngineConfig.Default.For(Rules.Fiba).StretchRateFrom);
        Assert.True(now.teamOreb < was.teamOreb, $"team offensive rebounds {was.teamOreb} → {now.teamOreb} in 30 games");
        // (The big's own total isn't compared: the games diverge after the first changed board, and he still takes his
        // teammates' misses in the paint.)
    }

    [Fact]
    public void Only_the_big_roles_are_lifted_and_only_for_a_shooter()
    {
        // Review (PR #562): the stretch rule is for the big roles only; a Slasher with a high three rate keeps his 0.7.
        var cfg = EngineConfig.Default;
        int corner = (int)ShotZone.CornerThree, rim = (int)ShotZone.Rim;
        foreach (var r in new[] { Role.Slasher, Role.ScoringGuard, Role.PointForward })   // (a 3-and-D wing's own lean is lighter since run 565: Run565ShotHabitTests)
            Assert.Equal(Roles.Info(r).ZoneMix[corner], GameSimulator.StretchZone(cfg, r, Roles.Info(r).ZoneMix[corner], corner, 40));
        Assert.Equal(0.4, GameSimulator.StretchZone(cfg, Role.PostScorer, 0.4, corner, 15));      // no three habit: as before
        Assert.Equal(0.5, GameSimulator.StretchZone(cfg, Role.PostScorer, 0.4, corner, 20), 3);   // halfway
        Assert.Equal(1.0, GameSimulator.StretchZone(cfg, Role.RimProtector, 0.2, corner, 32));    // a Wembanyama
        Assert.Equal(1.4, GameSimulator.StretchZone(cfg, Role.PostScorer, 1.4, rim, 32));         // the rim is untouched
    }
}
