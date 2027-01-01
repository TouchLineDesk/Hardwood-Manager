using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.RealWorld;
using Hardwood.Core.World;
using Xunit;

namespace Hardwood.Tests;

/// <summary>H1077 (logic run L5): when two leagues meet, both sides' tactics are read on one scale, the stronger league's. Each
/// used to be read on its own league's, which gave the weaker league's club 2 to 3 points for nothing.</summary>
public class LogicL5OneScaleTests
{
    [Fact]
    public void The_stronger_leagues_scale_is_the_games()
    {
        Assert.Null(FitLevel.Shared(null, null));       // the NBA, and nations
        Assert.Null(FitLevel.Shared(95, null));         // a club at home to an NBA club
        Assert.Null(FitLevel.Shared(null, 95));
        Assert.Equal(104, FitLevel.Shared(95, 104));    // the EuroLeague
        Assert.Equal(104, FitLevel.Shared(104, 95));
        Assert.Equal(95, FitLevel.Shared(95, 95));      // a league game: as before
    }

    /// <summary>The engine's own games: a tie between leagues is the game it would be with both clubs set to the stronger league's
    /// level. A game leaves its marks on both clubs (film, what a side knows), so every score starts from a fresh world.</summary>
    [Theory]
    [InlineData("usa3", null)]
    [InlineData("usa2", "usa3")]
    public void A_tie_between_leagues_is_played_on_one_scale(string host, string? guest)
    {
        var asPlayed = Scores(host, guest, null);
        Assert.Equal(Scores(host, guest, (h, a) => h.FitLeague = a.FitLeague = FitLevel.Shared(h.FitLeague, a.FitLeague)), asPlayed);
        Assert.NotEqual(Scores(host, guest, (h, a) => h.FitLeague = a.FitLeague = 80), asPlayed);   // the scale does reach the game
    }

    private static List<(int, int)> Scores(string host, string? guest, Action<Team, Team>? set)
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026);
        world.SyncFitLevels();
        var sim = new GameSimulator(); var scores = new List<(int, int)>();
        for (int i = 0; i < 4; i++)
        {
            var h = world[host]!.Clubs[i]; var a = guest == null ? league.Teams[i] : world[guest]!.Clubs[i];
            Assert.NotEqual(h.FitLeague, a.FitLeague);
            (h.Tactic.Auto, a.Tactic.Auto) = (false, false);
            // Plans that lean on the players, so the scale counts in every possession.
            (h.Tactic.System, h.Tactic.Scheme) = (OffensiveSystem.Motion, DefensiveScheme.Zone23);
            (a.Tactic.System, a.Tactic.Scheme) = (OffensiveSystem.PaceAndSpace, DefensiveScheme.Zone23);
            set?.Invoke(h, a);
            var r = sim.Simulate(h, a, league.Rules, (ulong)(500 + i));
            scores.Add((r.Home.Points, r.Away.Points));
        }
        return scores;
    }

    /// <summary>The live advice measures with the engine's scale, so its points stay true in such a tie.</summary>
    [Fact]
    public void The_live_advice_reads_the_same_scale()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026);
        world.SyncFitLevels();
        var club = world["usa3"]!.Clubs[0]; var mate = world["usa3"]!.Clubs[1]; var nba = league.Teams[0];
        FitLevel Level(Team t, Team against, bool college = false) => FloorSide.Of(t, against, t.Roster.Take(5).ToList(), _ => 1.0, college).Level;
        Assert.Equal(default, Level(club, nba)); Assert.Equal(default, Level(nba, club));
        Assert.Equal(new FitLevel(club.FitLeague), Level(club, mate));
        Assert.Equal(new FitLevel(null, true), Level(club, mate, college: true));
    }

    /// <summary>The coaches plan for the game they will play: each bench's plan for such a tie is the one it makes with both clubs on the
    /// game's scale. (With the engine alone on one scale, a tier-3 club won 13% at home to the NBA instead of 21%: its plan leaned on
    /// players who suit it only by their own league's standard.) For a league game nothing changes.</summary>
    [Fact]
    public void Both_benches_plan_on_the_games_scale()
    {
        var (league, world) = RealWorldData.NewWorld(31, 2026);
        world.SyncFitLevels();
        int differs = 0;
        foreach (var (club, i) in world["usa3"]!.Clubs.Select((t, i) => (t, i)))
        {
            var nba = league.Teams[i % league.Teams.Count];
            var (plan, theirs, setups) = (CoachAi.PlanFor(club, nba, null), CoachAi.PlanFor(nba, club, null), TacticSetups.Suggest(club, nba, null));
            var own = club.FitLeague;
            if (CoachAi.BestSystem(CoachAi.Rotation(club, null), null, FitLevel.Of(club, false)) != plan.system) differs++;
            club.FitLeague = null;
            Assert.Equal(CoachAi.PlanFor(club, nba, null), plan);
            Assert.Equal(CoachAi.PlanFor(nba, club, null), theirs);
            Assert.Equal(TacticSetups.Suggest(club, nba, null).Select(x => (x.System, x.Scheme, x.SystemFit)), setups.Select(x => (x.System, x.Scheme, x.SystemFit)));
            club.FitLeague = own;
        }
        Assert.True(differs > 0, "no club's plan for the NBA differs from its league plan: the test proves nothing");
    }
}
