using Hardwood.Core.Engine;
using Hardwood.Core.Model;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests.Engine;

/// <summary>H517 (approved by Danny, Dec 9): outside the NBA and college a club's system and scheme fits were measured
/// against NBA rotations, so a club abroad or in the pyramid fitted nearly nothing (the Go-Go: Pick-and-roll 0 stars,
/// Motion 1) and paid the engine's fit price for anything but Balanced and man-to-man. Each club now measures against its
/// own league's rotations (<see cref="FitLevel"/>, <see cref="Team.FitLeague"/>, <see cref="GameWorld.SyncFitLevels"/>).
/// The NBA, college and national teams read as before.</summary>
public sealed class LeagueFitTests
{
    private readonly ITestOutputHelper _out;
    public LeagueFitTests(ITestOutputHelper output) => _out = output;

    private static readonly OffensiveSystem[] Offences = Enum.GetValues<OffensiveSystem>().Where(s => s != OffensiveSystem.Balanced).ToArray();
    private static readonly DefensiveScheme[] Defences = Tactics.Schemes(false).Where(d => d != DefensiveScheme.Man).ToArray();

    private static double MeanFit(IEnumerable<Team> clubs, Func<Team, FitLevel> level)
    {
        var rots = clubs.Where(t => t.Roster.Count >= 5).Select(t => (Team: t, Rot: (IReadOnlyCollection<Player>)CoachAi.Rotation(t, null))).ToList();
        return rots.Average(x => Offences.Select(s => Systems.Fit(s, x.Rot, level(x.Team))).Concat(Defences.Select(d => Systems.Fit(d, x.Rot, level(x.Team)))).Average());
    }

    [Fact]
    public void Every_league_outside_the_NBA_fits_its_own_rotations_and_the_NBA_and_college_read_as_before()
    {
        var s = GameSession.NewGame(77, 5, null);   // seed 77 was not used to fit the line
        var w = s.World;
        Assert.All(w.Nabl.Teams, t => Assert.Null(t.FitLeague));
        var leagues = w.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Count >= 8).ToList();
        Assert.True(leagues.Count >= 20, $"{leagues.Count} leagues");
        foreach (var c in leagues)
        {
            Assert.All(c.Clubs, t => Assert.Equal(FitLevel.LevelOf(c.Profile.StrengthOffset), t.FitLeague));
            double now = MeanFit(c.Clubs, t => FitLevel.Of(t, false));
            double before = MeanFit(c.Clubs, _ => default);
            _out.WriteLine($"{c.Key,-5} offset {c.Profile.StrengthOffset,4} level {FitLevel.LevelOf(c.Profile.StrengthOffset),6:0.0}: mean fit {before:0.00} -> {now:0.00}");
            Assert.InRange(now, 0.33, 0.67);
            Assert.True(before < 0.3, $"{c.Key}: {before:0.00} on the NBA's scale");
        }
        // The NBA: the old scale exactly (a default level is the old "not college").
        var rot = CoachAi.Rotation(w.Nabl.Teams[0], null);
        foreach (var o in Offences) Assert.Equal(Systems.Fit(o, rot, false), Systems.Fit(o, rot, FitLevel.Of(w.Nabl.Teams[0], false)), 12);
        // College: the college scale, whatever the team carries.
        var prog = w.College!.Programs[0]; var prot = CoachAi.Rotation(prog, null);
        prog.FitLeague = 90;
        foreach (var o in Offences) Assert.Equal(Systems.Fit(o, prot, true), Systems.Fit(o, prot, FitLevel.Of(prog, true)), 12);
    }

    [Fact]
    public void Benches_abroad_choose_systems_again_and_the_engine_reads_each_sides_own_league()
    {
        var s = GameSession.NewGame(2026, 5, null);
        var w = s.World;
        var clubs = w.Competitions.Where(c => c.Profile.Kind == CompetitionKind.Domestic && c.Clubs.Count >= 8).SelectMany(c => c.Clubs).Where(t => t.Roster.Count >= 5).ToList();
        int Balanced(Func<Team, FitLevel> lvl) => clubs.Count(t => CoachAi.BestSystem(CoachAi.Rotation(t, null), null, lvl(t)) == OffensiveSystem.Balanced);
        int ManD(Func<Team, FitLevel> lvl) => clubs.Count(t => CoachAi.BestScheme(CoachAi.Rotation(t, null), null, lvl(t)) == DefensiveScheme.Man);
        int b0 = Balanced(_ => default), b1 = Balanced(t => FitLevel.Of(t, false)), m0 = ManD(_ => default), m1 = ManD(t => FitLevel.Of(t, false));
        _out.WriteLine($"{clubs.Count} clubs: Balanced {b0} -> {b1}, man-to-man {m0} -> {m1}");
        Assert.True(b0 > clubs.Count * 0.9 && m0 > clubs.Count * 0.9, "on the NBA's scale nearly every bench runs the baseline");
        Assert.True(b1 < clubs.Count * 0.5 && m1 < clubs.Count * 0.5, "against its own league a bench picks what its roster suits");

        // The engine: a club's fit logit reads its own league, and a side with no league (an NBA club) the NBA's.
        var esp = w.Competitions.First(c => c.Key == "esp").Clubs.First(t => t.Roster.Count >= 5);
        var five = CoachAi.Rotation(esp, null).Take(5).ToList();
        var opp = CoachAi.Rotation(w.Nabl.Teams[1], null).Take(5).ToList();
        var off = new Tactic { System = OffensiveSystem.Motion }; var def = new Tactic { Scheme = DefensiveScheme.Man };
        double cfgK = EngineConfig.Default.SystemFitLogit;
        double own = Tactics.FitLogit(off, def, five, opp, EngineConfig.Default, false, esp.FitLeague, null) - EngineConfig.Default.MatchupLogit * Tactics.Matchup(off.System, def.Scheme);
        Assert.Equal(cfgK * (Systems.Fit(OffensiveSystem.Motion, five, new FitLevel(esp.FitLeague)) - 0.5), own, 12);
        double nba = Tactics.FitLogit(off, def, five, opp, EngineConfig.Default) - EngineConfig.Default.MatchupLogit * Tactics.Matchup(off.System, def.Scheme);
        Assert.True(own > nba, $"{own:0.000} v {nba:0.000}");
    }

    [Fact]
    public void A_club_that_changes_leagues_takes_its_new_leagues_level_and_a_projection_keeps_it()
    {
        var s = GameSession.NewGame(9, 5, null);
        var w = s.World;
        var usa2 = w.Competitions.First(c => c.Key == "usa2"); var usa3 = w.Competitions.First(c => c.Key == "usa3");
        var club = usa3.Clubs[0];
        Assert.Equal(FitLevel.LevelOf(usa3.Profile.StrengthOffset), club.FitLeague);
        usa3.Clubs.Remove(club); usa2.Clubs.Add(club);
        w.SyncFitLevels();
        Assert.Equal(FitLevel.LevelOf(usa2.Profile.StrengthOffset), club.FitLeague);
        Assert.True(FitLevel.LevelOf(usa2.Profile.StrengthOffset) > FitLevel.LevelOf(usa3.Profile.StrengthOffset));
        // A projection of the club (the Tactics page's and the assistant's) measures as the club does.
        var copy = TacticProjection.Copy(club, club.Tactic, club.Roster);
        Assert.Equal(club.FitLeague, copy.FitLeague);
        // Not saved: the property is ignored by the JSON writer.
        Assert.NotNull(typeof(Team).GetProperty(nameof(Team.FitLeague))!.GetCustomAttributes(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), false).SingleOrDefault());
    }

    [Fact]
    public void A_new_career_abroad_opens_on_the_setup_its_own_league_suits_and_a_reload_keeps_every_level()
    {
        var league = new Hardwood.Core.Generation.WorldGenerator(new Hardwood.Core.Rng(3)).Generate("North American Basketball League", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(league, 3, GameSession.DefaultFullSim, new DateOnly(2026, 10, 1));
        int id = world["esp"].Clubs[3].Id;
        var dir = Path.Combine(Path.GetTempPath(), "hw-h517-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "career.hwsave");
            var s = GameSession.NewGame(3, id, path);
            var me = s.HumanTeam; var rot = CoachAi.Rotation(me, null);
            Assert.NotNull(me.FitLeague);
            Assert.Equal(CoachAi.BestSystem(rot, null, FitLevel.Of(me, false)), me.Tactic.System);
            Assert.Equal(CoachAi.BestScheme(rot, null, FitLevel.Of(me, false)), me.Tactic.Scheme);
            s.SaveNow();
            var levels = s.World.Clubs.DistinctBy(t => t.Id).ToDictionary(t => t.Id, t => t.FitLeague);
            var back = GameSession.Load(path);
            Assert.All(back.World.Clubs, t => Assert.Equal(levels[t.Id], t.FitLeague));
            Assert.All(back.League.Teams.Where(t => back.World.Nabl.Teams.Contains(t)), t => Assert.Null(t.FitLeague));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
