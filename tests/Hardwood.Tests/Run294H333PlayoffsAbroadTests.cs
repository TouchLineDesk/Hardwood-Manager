using Hardwood.Core;
using Hardwood.Core.Generation;
using Hardwood.Core.Season;
using Hardwood.Core.World;
using Xunit;
using Xunit.Abstractions;

namespace Hardwood.Tests;

/// <summary>
/// H333 (run 294): the summer must not start while your club abroad is still alive in its playoffs. Between your series
/// ending (or your regular season ending) and the next round's draw you have no fixture and no open series, so the old
/// "season over" check let <c>BeginOffseason</c> run and the world finished your playoffs in quick results (a score, no box).
/// </summary>
public class Run294H333PlayoffsAbroadTests(ITestOutputHelper output)
{
    private void Log(string line)
    {
        output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("HW_H333_OUT") is { Length: > 0 } f) File.AppendAllText(f, line + "\n");
    }

    private static int ClubNamed(ulong seed, string key, string name)
    {
        var league = new WorldGenerator(new Rng(seed)).Generate("North American Basketball League", 2026, new DateOnly(2026, 10, 1));
        var world = GameWorld.Generate(league, seed, GameSession.DefaultFullSim, new DateOnly(2026, 10, 1));
        return world[key].Clubs.First(c => c.FullName.Contains(name)).Id;
    }

    /// <summary>Plays one season to the summer and returns your games that were played without a box score, and the summer's date.</summary>
    private (List<MyGame> offScreen, DateOnly summer, int playoffGames) PlaySeason(ulong seed, string key, string name)
    {
        var s = GameSession.NewGame(seed, ClubNamed(seed, key, name), null);
        var start = s.Today;
        int guard = 0;
        while (s.Phase != SessionPhase.Offseason && guard++ < 600) s.AdvanceDay();
        Assert.Equal(SessionPhase.Offseason, s.Phase);
        var summer = s.Today;
        var mine = s.MyGames();
        // Games before the career began were played by the world before you arrived: not H333's.
        var offScreen = mine.Where(g => g.Played && g.Result == null && g.Date >= start).ToList();
        int playoffs = mine.Count(g => g.Played && g.Stage != CompetitionSeason.RegularSeason);
        Log($"{name} (seed {seed}): from {start}, summer {summer}, {mine.Count(g => g.Played)} played, {playoffs} past the regular season, {offScreen.Count} without a box: " +
                         string.Join(", ", offScreen.Select(g => $"{g.Date} {g.Stage}")));
        return (offScreen, summer, playoffs);
    }

    [Theory]
    [InlineData(9UL, "Valencia", Competitions.Spain)]
    [InlineData(2026UL, "Barcelona", Competitions.Spain)]
    [InlineData(31UL, "Unicaja", Competitions.Spain)]
    [InlineData(31UL, "Real Madrid", Competitions.Spain)]
    [InlineData(2026UL, "Fenerbah", Competitions.Turkey)]
    public void Your_playoffs_abroad_are_played_on_screen_before_the_summer(ulong seed, string club, string key)
    {
        var (offScreen, _, _) = PlaySeason(seed, key, club);
        Assert.Empty(offScreen);
    }

    /// <summary>The measurement (env-gated: HW_H333_SCAN=1): the top six clubs of Spain, Greece and Turkey on three seeds.</summary>
    [Fact]
    public void Scan()
    {
        if (Environment.GetEnvironmentVariable("HW_H333_SCAN") != "1") return;
        int hit = 0, n = 0, games = 0;
        foreach (var seed in new ulong[] { 9, 31, 2026 })
        foreach (var key in new[] { Competitions.Spain, WorldLeagues.Greece, Competitions.Turkey })
        {
            var league = new WorldGenerator(new Rng(seed)).Generate("North American Basketball League", 2026, new DateOnly(2026, 10, 1));
            var world = GameWorld.Generate(league, seed, GameSession.DefaultFullSim, new DateOnly(2026, 10, 1));
            foreach (var club in world[key].Clubs.OrderByDescending(c => c.Roster.Sum(p => p.CurrentAbility)).Take(2).ToList())
            {
                var (off, _, _) = PlaySeason(seed, key, club.FullName);
                n++; if (off.Count > 0) hit++; games += off.Count;
            }
        }
        Log($"SCAN: {hit} of {n} club-seasons had games played off-screen ({games} games)");
    }

    [Fact]
    public void A_club_still_alive_waits_for_the_next_round()
    {
        var p = new CompetitionSeason { Year = 2026, Participants = [1, 2, 3, 4], Stage = "Semi-finals" };
        p.Series.Add(new SeriesState { Id = 1, Round = "Semi-finals", HighId = 1, LowId = 4, BestOf = 3, HighWins = 2 });
        p.Series.Add(new SeriesState { Id = 2, Round = "Semi-finals", HighId = 2, LowId = 3, BestOf = 3, HighWins = 1 });
        Assert.True(GameWorld.StillIn(p, null, 1));    // won its semi, waits for the final
        Assert.False(GameWorld.StillIn(p, null, 4));   // lost its semi
        Assert.True(GameWorld.StillIn(p, null, 2));    // series still open
        Assert.False(GameWorld.StillIn(p, null, 9));   // not in it

        // The regular season isn't over for everyone yet: a participant may still make the playoffs.
        var reg = new CompetitionSeason { Year = 2026, Participants = [1, 2] };
        Assert.True(GameWorld.StillIn(reg, null, 1));
        reg.Stage = CompetitionSeason.Complete;
        Assert.False(GameWorld.StillIn(reg, null, 1));

        // The play-in: losing 7v8 still leaves the 8th-seed game; losing 9v10 is out.
        var pi = new CompetitionSeason { Year = 2026, Participants = [1, 2, 3, 4], Stage = GameWorld.PlayInStage };
        pi.Series.Add(new SeriesState { Id = 1, Round = GameWorld.PlayInHigh, HighId = 1, LowId = 2, BestOf = 1, HighWins = 1 });
        pi.Series.Add(new SeriesState { Id = 2, Round = GameWorld.PlayInLow, HighId = 3, LowId = 4, BestOf = 1, LowWins = 1 });
        Assert.True(GameWorld.StillIn(pi, null, 2));
        Assert.False(GameWorld.StillIn(pi, null, 3));
        Assert.True(GameWorld.StillIn(pi, null, 4));

        // A third-place final is that bracket's last game: winning it doesn't keep you waiting for the title final.
        var tp = new CompetitionSeason { Year = 2026, Participants = [1, 2, 3, 4], Stage = "Finals" };
        tp.Series.Add(new SeriesState { Id = 1, Round = GameWorld.ThirdFinal, HighId = 3, LowId = 4, BestOf = 3, HighWins = 2 });
        tp.Series.Add(new SeriesState { Id = 2, Round = "Finals", HighId = 1, LowId = 2, BestOf = 7, HighWins = 1 });
        Assert.False(GameWorld.StillIn(tp, null, 3));
        Assert.True(GameWorld.StillIn(tp, null, 1));
    }
}
